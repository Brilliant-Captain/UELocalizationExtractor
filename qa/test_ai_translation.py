"""AI translation integration: deterministic local provider, persisted jobs, locres roundtrip."""
import argparse,copy,csv,importlib.util,json,re,sqlite3,subprocess,tempfile,threading,unittest
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
from pathlib import Path
P=argparse.ArgumentParser();P.add_argument('--exe',required=True);P.add_argument('--artifacts',required=True);P.add_argument('--gui',action='store_true');ARGS,EXTRA=P.parse_known_args()
EXE=Path(ARGS.exe).resolve();BASE=Path(ARGS.artifacts).resolve();BASE.mkdir(parents=True,exist_ok=True);RUN=Path(tempfile.mkdtemp(prefix='ai-',dir=BASE))
spec=importlib.util.spec_from_file_location('locres_fixture',Path(__file__).with_name('test_text_workbench.py'));f=importlib.util.module_from_spec(spec);spec.loader.exec_module(f)
class Provider(BaseHTTPRequestHandler):
 calls=[]
 auth=[]
 def log_message(self,*a):pass
 def do_GET(self):
  data={'data':[{'id':'fixture','reasoning':{'supported_efforts':['low','high'],'mandatory':True}},{'id':'plain'}]};raw=json.dumps(data).encode();self.send_response(200);self.send_header('Content-Length',str(len(raw)));self.end_headers();self.wfile.write(raw)
 def do_POST(self):
  body=json.loads(self.rfile.read(int(self.headers['Content-Length'])));Provider.calls.append((self.path,body));Provider.auth.append(self.headers.get('Authorization',''));mode=self.path.split('/')[1]
  fmt=body.get('response_format',{}).get('type','prompt')
  if mode in ['auto_object','auto_prompt','auto_context']:
   rejected=mode=='auto_context' or mode=='auto_object' and fmt=='json_schema' or mode=='auto_prompt' and fmt!='prompt'
   if rejected:
    message='context_length exceeded' if mode=='auto_context' else 'response_format '+fmt+' is not supported'
    raw=json.dumps({'error':{'message':message,'param':'max_tokens' if mode=='auto_context' else 'response_format'}}).encode();self.send_response(400);self.send_header('Content-Type','application/json');self.send_header('Content-Length',str(len(raw)));self.end_headers();self.wfile.write(raw);return
  if mode=='auth':self.send_response(401);self.end_headers();return
  if mode=='retry' and sum(p==self.path for p,b in Provider.calls)==1:self.send_response(429);self.send_header('Retry-After','0');self.end_headers();return
  data=json.loads(body['messages'][-1]['content']);reply={k:'译文 '+v['source'] for k,v in reversed(list(data.items()))}
  if 'TERM EXTRACTION TASK' in body['messages'][0]['content']:reply={k:([{'source':'Leather','target':'皮制'}] if 'Leather' in v['source'] else []) for k,v in data.items()}
  if mode=='missing':reply.pop(next(iter(reply)))
  if mode=='extra':reply['99999']='Unexpected'
  if mode=='drop':reply={k:re.sub(r'⟦[^⟧]+⟧','',v) for k,v in reply.items()}
  content=json.dumps(reply,ensure_ascii=False)
  if mode=='auto_invalid' or mode=='auto_split' and len(data)>1:content='not valid JSON'
  if mode=='fenced':content='```json\n'+content+'\n```'
  if mode=='duplicate':k=next(iter(reply));content='{"'+k+'":"a","'+k+'":"b"}'
  truncated=mode=='truncated' or mode=='split' and len(data)>1 or mode=='grow' and body['max_tokens']<8192 or mode=='reviewgrow' and 'Review the existing' in body['messages'][0]['content'] and body['max_tokens']<8192
  payload={'choices':[{'finish_reason':'length' if truncated else 'stop','message':{'content':content}}]}
  if mode!='nousage':payload['usage']={'prompt_tokens':90,'completion_tokens':body['max_tokens'] if truncated else 30,'completion_tokens_details':{'reasoning_tokens':body['max_tokens']-16 if truncated else 0}}
  if mode=='cache':payload['usage']['prompt_cache_hit_tokens']=60
  raw=json.dumps(payload,ensure_ascii=False).encode();self.send_response(200);self.send_header('Content-Type','application/json');self.send_header('Content-Length',str(len(raw)));self.end_headers();self.wfile.write(raw)
SERVER=ThreadingHTTPServer(('127.0.0.1',0),Provider);threading.Thread(target=SERVER.serve_forever,daemon=True).start()
class AiTests(unittest.TestCase):
 def setUp(self):
  self.root=RUN/self._testMethodName;self.root.mkdir();self.source=self.root/'Game.locres';self.project=self.root/'project';self.n=0
  f.fixture(self.source,3,[('Game','A','Health {0} 50%<cf>\r\nNext</>',10,20,0),('Game','B','Leather Glove',10,21,33),('Other','A','Warning__Audio',100,200,34)]);self.original=self.source.read_bytes();self.state=self.call()['project'];self.configure()
 def call(self,commands=None,ok=True,**extra):
  self.n+=1;path=self.root/f'request-{self.n}.json';path.write_text(json.dumps({'project':str(self.project),'input':str(self.source),'commands':commands or [],**extra}),encoding='utf-8');p=subprocess.run([str(EXE),'--ai-translation',str(path)],capture_output=True,text=True,encoding='utf-8',timeout=90)
  if not ok:self.assertNotEqual(p.returncode,0);return p.stderr
  self.assertEqual(p.returncode,0,p.stderr);return json.loads(p.stdout)
 def configure(self,mode='ok',**options):
  cfg=copy.deepcopy(self.call()['project']);cfg.update(options);cfg['providers'][0].update(baseUrl=f'http://127.0.0.1:{SERVER.server_port}/{mode}',model='fixture',requestsPerMinute=600,retries=1,batchSize=10);self.state=self.call([{'op':'settings','config':cfg}])['project']
 def run_job(self,**kw):return self.call([dict(op='run',**kw)])['project']
 def test_json_schema_exact_ids_and_string_values(self):
  cfg=self.call()['project'];cfg['providers'][0].update(jsonMode=True,jsonSchema=True);self.call([{'op':'settings','config':cfg}]);p=self.run_job();payload=Provider.calls[-1][1];fmt=payload['response_format'];schema=fmt['json_schema']['schema']
  self.assertEqual(fmt['type'],'json_schema');self.assertTrue(fmt['json_schema']['strict']);self.assertEqual(set(schema['required']),{'0','1','2'});self.assertEqual(set(schema['properties']),{'0','1','2'});self.assertFalse(schema['additionalProperties']);self.assertTrue(all(v=={'type':'string'} for v in schema['properties'].values()));self.assertTrue(all(r['status']=='candidate' for r in p['rows']))
 def test_legacy_json_object_mode_is_preserved(self):
  cfg=self.call()['project'];cfg['providers'][0].update(jsonMode=True);self.call([{'op':'settings','config':cfg}]);self.run_job();self.assertEqual(Provider.calls[-1][1]['response_format'],{'type':'json_object'})
 def test_json_schema_applies_to_glossary_requests(self):
  cfg=self.call()['project'];cfg['providers'][0].update(jsonMode=True,jsonSchema=True);self.call([{'op':'settings','config':cfg}]);self.call([{'op':'extractTerms'}]);schema=Provider.calls[-1][1]['response_format']['json_schema']['schema'];self.assertEqual(set(schema['required']),{'0','1','2'});self.assertEqual(schema['properties']['0']['type'],'array');self.assertEqual(set(schema['properties']['0']['items']['required']),{'source','target'})
 def test_schema_setting_changes_resume_only_when_enabled(self):
  self.run_job(limit=1);cfg=self.call()['project'];cfg['providers'][0].update(jsonMode=False,jsonSchema=True);self.call([{'op':'settings','config':cfg}]);self.run_job(resume=True);cfg=self.call()['project'];cfg['providers'][0]['jsonMode']=True;self.call([{'op':'settings','config':cfg}]);self.call([{'op':'run','resume':True}],ok=False)
 def set_auto(self,mode='ok'):
  self.configure(mode);cfg=self.call()['project'];cfg['providers'][0]['outputMode']='auto';self.call([{'op':'settings','config':cfg}])
 def test_auto_detects_schema_and_caches_across_runner_instances(self):
  self.set_auto();p=self.run_job(limit=1);self.assertEqual(p['providers'][0]['detectedOutputMode'],'json_schema');self.assertEqual(sum(l['action']=='format_probe' for l in p['logs']),1);p=self.run_job();self.assertEqual(sum(l['action']=='format_probe' for l in p['logs']),1);self.assertTrue(all(r['status']=='candidate' for r in p['rows']))
 def test_auto_falls_back_only_for_explicit_unsupported_format(self):
  self.set_auto('auto_object');p=self.run_job();self.assertEqual(p['providers'][0]['detectedOutputMode'],'json_object');self.assertEqual([l['outputFormat'] for l in p['logs'] if l['action']=='format_probe'],['json_schema','json_object']);self.assertIn('unsupported',p['providers'][0]['outputDetectionNote'])
 def test_auto_prompt_fallback_and_logged_probe_usage(self):
  self.set_auto('auto_prompt');p=self.run_job();self.assertEqual(p['providers'][0]['detectedOutputMode'],'prompt');self.assertEqual(sum(l['action']=='format_probe' for l in p['logs']),3);self.assertNotIn('response_format',Provider.calls[-1][1]);self.assertTrue(all(r['status']=='candidate' for r in p['rows']))
 def test_auto_auth_and_unrelated_400_do_not_fall_back(self):
  for mode in ['auth','auto_context']:
   self.set_auto(mode);before=len(Provider.calls);self.call([{'op':'run'}],ok=False);self.assertEqual(len(Provider.calls)-before,1);p=self.call()['project'];self.assertEqual(p['providers'][0]['detectedOutputMode'],'');self.assertTrue(all(r['status']=='pending' for r in p['rows']))
 def test_auto_rejects_invalid_probe_output_without_translation(self):
  self.set_auto('auto_invalid');self.call([{'op':'run'}],ok=False);p=self.call()['project'];self.assertEqual(len(p['logs']),3);self.assertTrue(all(l['action']=='format_probe' for l in p['logs']));self.assertEqual(p['providers'][0]['detectedOutputMode'],'')
 def test_auto_invalid_batch_splits_without_guessing_ids(self):
  self.set_auto('auto_split');p=self.run_job();self.assertTrue(all(r['status']=='candidate' for r in p['rows']));self.assertTrue(any(l['items']==1 and l['action']=='translate' for l in p['logs']))
 def test_auto_redetects_after_model_change(self):
  self.set_auto();p=self.run_job(limit=1);cfg=self.call()['project'];cfg['providers'][0]['model']='another-model';self.call([{'op':'settings','config':cfg}]);p=self.run_job();self.assertEqual(sum(l['action']=='format_probe' for l in p['logs']),2)
 def test_manual_output_does_not_probe_or_fall_back(self):
  self.configure('auto_object');cfg=self.call()['project'];cfg['providers'][0]['outputMode']='json_schema';self.call([{'op':'settings','config':cfg}]);before=len(Provider.calls);self.call([{'op':'run'}],ok=False);self.assertEqual(len(Provider.calls)-before,1)
 def test_request_context_id_order_and_hashes(self):
  self.configure(background='Napoleonic Europe',rules='Keep original tags');p=self.run_job();self.assertTrue(all(r['status']=='candidate' for r in p['rows']));self.assertTrue(p['rows'][0]['candidate'].startswith('译文 Health'));self.assertIn('Napoleonic Europe',Provider.calls[-1][1]['messages'][0]['content']);self.assertEqual(self.source.read_bytes(),self.original);self.assertTrue(p['logs'][-1]['estimated'] is False)
 def test_full_export_readback_and_terms_document(self):
  self.run_job();r=self.call([{'op':'accept'},{'op':'export'}]);out=Path(r['results'][-1]);version,rows=f.decode(next(out.glob('*.locres')));self.assertEqual(version,3);self.assertEqual([r[5] for r in rows],[0,33,34]);self.assertTrue((out/'术语表.md').exists());self.assertTrue((out/'translations.csv').exists());self.assertEqual(self.source.read_bytes(),self.original)
 def test_draft_export_does_not_accept_candidates(self):
  self.run_job();self.call([{'op':'export'}],ok=False);r=self.call([{'op':'export','draft':True}]);out=Path(r['results'][0]);self.assertEqual(f.decode(next(out.glob('*.locres')))[1],f.decode(self.source)[1]);self.assertTrue(out.name.startswith('draft-'))
 def test_blank_state_survives_reuse(self):
  self.call([{'op':'row','id':2,'action':'blank'}]);self.run_job();self.call([{'op':'accept'}]);r=self.call([{'op':'export'}]);out=Path(r['results'][0]);self.assertEqual(f.decode(next(out.glob('*.locres')))[1][2][2],'');self.call([{'op':'row','id':2,'action':'pending'}]);r=self.call([{'op':'reuse','path':str(out/'translations.csv')}]);self.assertEqual(r['project']['rows'][2]['status'],'blank_intentional')
 def test_noise_whitelist(self):
  self.configure(noise=['Warning__*','Leather*'],whitelist=['Leather Glove']);p=self.run_job();self.assertEqual([r['status'] for r in p['rows']],['candidate','candidate','blank_intentional'])
 def test_manual_lock_undo(self):
  self.call([{'op':'row','id':1,'action':'edit','text':'皮制手套'}]);p=self.run_job();self.assertEqual(p['rows'][1]['translation'],'皮制手套');self.assertTrue(p['rows'][1]['locked']);p=self.call([{'op':'row','id':1,'action':'blank'},{'op':'undo'}])['project'];self.assertEqual(p['rows'][1]['translation'],'皮制手套')
 def test_failed_token_never_becomes_translation(self):
  self.configure('drop');p=self.run_job();self.assertEqual(p['rows'][0]['status'],'review');self.assertEqual(p['rows'][0]['translation'],'')
 def test_unknown_id_rejects_batch(self):
  self.configure('extra');p=self.run_job();self.assertTrue(all(r['status']=='failed' for r in p['rows']))
 def test_duplicate_id_rejects_batch(self):
  self.configure('duplicate');p=self.run_job();self.assertTrue(all(r['status']=='failed' for r in p['rows']))
 def test_missing_id_only_fails_missing_entry(self):
  self.configure('missing');p=self.run_job();self.assertEqual(sum(r['status']=='candidate' for r in p['rows']),2);self.assertEqual(sum(r['status']=='failed' for r in p['rows']),1)
 def test_usage_estimate(self):
  self.configure('nousage');p=self.run_job();self.assertTrue(p['logs'][-1]['estimated']);self.assertGreater(p['logs'][-1]['outputTokens'],0)
 def test_rate_limit_retry_logged(self):
  self.configure('retry');p=self.run_job();self.assertEqual([l['status'] for l in p['logs']],['error','success'])
 def test_auth_failure_is_resumable(self):
  self.configure('auth');self.call([{'op':'run'}],ok=False);p=self.call()['project'];self.assertEqual(p['runState'],'paused');self.assertEqual(len(p['queue']),3)
 def test_truncation_is_resumable(self):
  self.configure('truncated');self.call([{'op':'run'}],ok=False);p=self.call()['project'];self.assertEqual(p['runState'],'paused');self.assertTrue(all(r['translation']=='' for r in p['rows']))
 def test_settings_drift_blocks_resume(self):
  self.run_job(limit=1);self.configure(rules='changed');self.call([{'op':'run','resume':True}],ok=False)
 def test_recovered_running_job(self):
  self.run_job(limit=1)
  with sqlite3.connect(self.project/'project.db') as c:
   p=json.loads(c.execute('select json from state').fetchone()[0]);p['runState']='running';p['queue']=[1,2];c.execute('update state set json=?',(json.dumps(p),))
  p=self.call()['project'];self.assertEqual(p['runState'],'paused');p=self.run_job(resume=True);self.assertEqual(len(p['logs']),2);self.assertTrue(all(r['status']=='candidate' for r in p['rows']))
 def test_source_drift_blocks_export(self):
  self.source.write_bytes(self.original+b'changed');self.call([{'op':'export','draft':True}],ok=False)
 def test_old_locres_matches_namespace_key_and_hash(self):
  old=self.root/'old.locres';f.fixture(old,1,[('Game','A','旧译',0,0,999),('Game','B','皮制手套',0,0,33),('Other','A','资源项',0,0,34)]);p=self.call([{'op':'reuse','path':str(old)}])['project'];self.assertEqual(p['rows'][0]['status'],'pending');self.assertEqual(p['rows'][1]['translation'],'皮制手套');self.assertEqual(p['rows'][2]['translation'],'资源项')
 def test_glossary_markdown_alias_import(self):
  path=self.root/'terms.md';path.write_text('| 英文 | 中文 |\n|---|---|\n| SAMPLE_APP / Focus | 饥饿者 |\n| Empire / Emperor | 帝国 / 皇帝 |',encoding='utf-8');r=self.call([{'op':'importTerms','path':str(path)}]);terms=r['results'][0];self.assertEqual(len(terms),4);self.assertEqual([t['target'] for t in terms],['饥饿者','饥饿者','帝国','皇帝'])
 def test_term_violation_requires_review(self):
  self.call([{'op':'term','term':dict(source='Leather',target='皮制',language='zh-CN',status='preferred')}]);p=self.run_job();self.assertEqual(p['rows'][1]['status'],'review')
 def test_stale_revision(self):self.call([{'op':'row','revision':0,'id':1,'action':'blank'}],ok=False)
 def test_spacing_preserves_all_protected_tokens(self):
  self.configure(spacing=True);p=self.run_job();self.assertEqual(p['rows'][0]['status'],'candidate');self.assertIn('{0}',p['rows'][0]['candidate']);self.assertIn('<cf>',p['rows'][0]['candidate'])
 def test_budget_stops_before_request(self):
  cfg=copy.deepcopy(self.state);cfg['providers'][0].update(inputPrice=100,outputPrice=100,budget=.00001);self.call([{'op':'settings','config':cfg}]);before=len(Provider.calls);self.call([{'op':'run'}],ok=False);self.assertEqual(len(Provider.calls),before)
 def test_versions_zero_to_three(self):
  for version in range(4):
   self.project=self.root/f'p{version}';f.fixture(self.source,version,[('N','K','Hello {0}',10,20,0)]);self.state=self.call()['project'];self.configure();self.run_job();r=self.call([{'op':'accept'},{'op':'export'}]);v,rows=f.decode(next(Path(r['results'][-1]).glob('*.locres')));self.assertEqual(v,version);self.assertEqual(rows[0][5],0)
 def test_review_is_logged_and_validated(self):
  self.configure(review=True);p=self.run_job();self.assertEqual([x['action'] for x in p['logs']],['translate','review']);self.assertTrue(all(r['status']=='candidate' for r in p['rows']))
 def test_terms_resume_and_draft(self):
  self.call([{'op':'extractTerms'}]);p=self.call()['project'];self.assertEqual(len(p['termsExtracted']),3);self.assertEqual(p['terms'][0]['status'],'draft');before=len(Provider.calls);self.call([{'op':'extractTerms'}]);self.assertEqual(len(Provider.calls),before)
 def test_credentials_bound_to_endpoint_and_absent_from_project(self):
  import os,hashlib
  cfg=copy.deepcopy(self.state);key='fixture-only-key';provider=cfg['providers'][0];saved=Path(os.environ['LOCALAPPDATA'])/'UE4TextWorkbench/ai-credentials'/ (provider['id']+'-'+hashlib.sha256((provider['baseUrl']+'/chat/completions').encode()).hexdigest().upper()[:16]+'.bin')
  try:
   self.call([{'op':'settings','config':cfg,'apiKey':key}]);p=self.run_job();self.assertEqual(Provider.auth[-1],'Bearer '+key);self.assertNotIn(key,json.dumps(p));self.assertTrue(saved.exists());self.configure('alternate');self.call([{'op':'row','id':0,'action':'pending'}]);self.run_job();self.assertEqual(Provider.auth[-1],'')
  finally:saved.unlink(missing_ok=True)
 def test_update_source_reorders_and_preserves_project(self):
  self.configure(background='SAMPLE_APP context',rules='Project rules');self.run_job();self.call([{'op':'accept'},{'op':'row','id':1,'action':'edit','text':'皮制手套'}]);new=self.root/'new.locres';f.fixture(new,3,[('Game','B','Leather Glove',10,21,33),('Game','A','Health {0} 70%<cf>\r\nNext</>',10,20,99),('New','C','New entry',100,200,88)]);p=self.call([{'op':'updateSource','path':str(new)}])['project'];self.assertEqual(p['background'],'SAMPLE_APP context');self.assertEqual(p['rules'],'Project rules');self.assertEqual(p['rows'][0]['translation'],'皮制手套');self.assertTrue(p['rows'][0]['locked']);self.assertEqual(p['rows'][1]['status'],'pending');self.assertTrue(p['rows'][1]['previousTranslation']);self.assertEqual(p['rows'][2]['status'],'pending');self.assertTrue(list((self.project/'versions').glob('*.json')))
 def test_truncated_batch_splits_without_losing_entries(self):
  self.configure('split');p=self.run_job();self.assertEqual(p['runState'],'complete');self.assertTrue(all(r['status']=='candidate' for r in p['rows']));self.assertEqual(p['logs'][0]['status'],'truncated');self.assertEqual([l['items'] for l in p['logs']],[3,1,1,1]);self.assertEqual(p['logs'][0]['outputLimit'],4096);self.assertEqual(p['logs'][0]['reasoningTokens'],4080)
 def test_output_limit_change_can_resume(self):
  self.configure('grow');self.call([{'op':'run'}],ok=False);cfg=self.call()['project'];run=cfg['run'];cfg['providers'][0]['outputBudget']=8192;self.call([{'op':'settings','config':cfg}]);p=self.run_job(resume=True);self.assertEqual(p['run'],run);self.assertTrue(all(r['status']=='candidate' for r in p['rows']));self.assertEqual(p['runState'],'complete')
 def test_runtime_limits_can_resume_but_model_change_cannot(self):
  self.run_job(limit=1);cfg=self.call()['project'];cfg['providers'][0].update(batchSize=2,inputBudget=15000,outputBudget=8192,requestsPerMinute=300,retries=2);self.call([{'op':'settings','config':cfg}]);self.run_job(resume=True);cfg=self.call()['project'];cfg['providers'][0]['model']='different';self.call([{'op':'settings','config':cfg}]);self.call([{'op':'run','resume':True}],ok=False)
 def test_review_resume_keeps_translation_checkpoint(self):
  self.configure('reviewgrow',review=True,reviewPrompt='Review the existing translation.');self.call([{'op':'run'}],ok=False);cfg=self.call()['project'];self.assertTrue(all(r['status']=='review_pending' for r in cfg['rows']));cfg['providers'][0]['outputBudget']=8192;self.call([{'op':'settings','config':cfg}]);p=self.run_job(resume=True);self.assertEqual(sum(x['action']=='translate' for x in p['logs']),1);self.assertTrue(all(r['status']=='candidate' for r in p['rows']))
 def test_truncation_retry_respects_cost_budget(self):
  self.configure('split');cfg=self.call()['project'];cfg['providers'][0].update(inputPrice=.001,outputPrice=.2,budget=.001);self.call([{'op':'settings','config':cfg}]);before=len(Provider.calls);self.call([{'op':'run'}],ok=False);self.assertEqual(len(Provider.calls),before+1);self.assertEqual(self.call()['project']['runState'],'paused')
 def test_global_settings_follow_new_project_across_processes(self):
  settings=self.root/'app-settings.json'
  def app(op,project):
   path=self.root/'app-request.json';path.write_text(json.dumps(dict(settingsPath=str(settings),op=op,project=str(project))),encoding='utf-8');r=subprocess.run([str(EXE),'--ai-settings',str(path)],capture_output=True,text=True,encoding='utf-8',timeout=30);self.assertEqual(r.returncode,0,r.stderr);return json.loads(r.stdout)
  first=app('importProject',self.project);self.project=self.root/'second-project';self.call();app('bindProject',self.project);p=self.call()['project'];self.assertEqual(p['providers'][0]['model'],'fixture');self.assertEqual(p['providerId'],first['config']['providerId']);self.assertEqual(json.loads(settings.read_text())['lastProject'],str(self.project));self.assertEqual(p['providers'][0]['outputBudget'],4096)
 def test_bulk_all_filtered_and_undo(self):
  p=self.call()['project'];r=self.call([{'op':'select','search':'','filter':'pending','revision':p['revision']}]);ids=r['results'][0];self.assertEqual(ids,[0,1,2]);r=self.call([{'op':'bulk','project':str(self.project),'revision':r['project']['revision'],'ids':ids,'action':'blank'}]);self.assertTrue(all(x['status']=='blank_intentional' and x['locked'] for x in r['project']['rows']));p=self.call([{'op':'undo'}])['project'];self.assertTrue(all(x['status']=='pending' and not x['locked'] for x in p['rows']))
 def test_bulk_keeps_namespace_identity_and_selected_scope(self):
  p=self.call()['project'];r=self.call([{'op':'bulk','project':str(self.project),'revision':p['revision'],'ids':[1,2],'action':'keep'}]);self.assertEqual([x['status'] for x in r['project']['rows']],['pending','keep_original','keep_original']);self.assertEqual(r['project']['rows'][2]['translation'],'Warning__Audio');p=r['project'];r=self.call([{'op':'bulk','project':str(self.project),'revision':p['revision'],'ids':[2],'action':'pending'}]);self.assertFalse(r['project']['rows'][2]['locked']);self.assertEqual(r['project']['rows'][1]['status'],'keep_original')
 def test_bulk_rejects_stale_or_foreign_selection(self):
  p=self.call()['project'];self.call([{'op':'bulk','project':str(self.project),'revision':0,'ids':[0],'action':'blank'}],ok=False);self.call([{'op':'bulk','project':'other','revision':p['revision'],'ids':[0],'action':'blank'}],ok=False);self.call([{'op':'bulk','project':str(self.project),'revision':p['revision'],'ids':[99999],'action':'blank'}],ok=False);self.assertEqual(self.call()['project']['rows'][0]['status'],'pending')
 def test_select_search_filters_all_pages(self):
  self.project=self.root/'large';f.fixture(self.source,3,[('N',str(i),'Target' if i%2==0 else 'Other',1,i,0) for i in range(240)]);p=self.call()['project'];r=self.call([{'op':'select','search':'Target','filter':'pending','revision':p['revision']}]);self.assertEqual(len(r['results'][0]),120);self.assertIn(238,r['results'][0])
 def test_bulk_pending_undo_restores_paused_queue(self):
  self.call([{'op':'row','id':1,'action':'keep'}]);self.configure('auth');self.call([{'op':'run'}],ok=False);p=self.call()['project'];old=p['queue'];self.assertNotIn(1,old);r=self.call([{'op':'bulk','project':str(self.project),'revision':p['revision'],'ids':[1],'action':'pending'}]);self.assertIn(1,r['project']['queue']);p=self.call([{'op':'undo'}])['project'];self.assertEqual(p['queue'],old);self.assertEqual(p['rows'][1]['status'],'keep_original')
 def test_batch_above_one_hundred_is_sent(self):
  self.project=self.root/'large';f.fixture(self.source,3,[('N',str(i),'Hello',1,i,0) for i in range(150)]);self.call();self.configure();cfg=self.call()['project'];cfg['providers'][0].update(batchSize=500,inputBudget=200000,outputBudget=32768);self.call([{'op':'settings','config':cfg}]);p=self.run_job();self.assertEqual(len(p['logs']),1);self.assertEqual(p['logs'][0]['items'],150);self.assertEqual(p['logs'][0]['requestedItems'],500)
 def test_five_decimal_amounts_persist(self):
  cfg=self.call()['project'];cfg['providers'][0].update(inputPrice=.00001,outputPrice=.12345,budget=.00002,cachedInputPrice=.00003);p=self.call([{'op':'settings','config':cfg}])['project'];v=p['providers'][0];self.assertEqual((v['inputPrice'],v['outputPrice'],v['budget'],v['cachedInputPrice']),(.00001,.12345,.00002,.00003))
 def test_thinking_toggle_is_explicit_and_persisted(self):
  cfg=self.call()['project'];cfg['providers'][0].update(thinkingMode='disabled',reasoningProtocol='deepseek');self.call([{'op':'settings','config':cfg}]);p=self.run_job();self.assertEqual(Provider.calls[-1][1]['thinking'],{'type':'disabled'});self.assertNotIn('reasoning_effort',Provider.calls[-1][1]);self.assertEqual(p['logs'][-1]['thinkingMode'],'disabled');self.assertGreater(p['logs'][-1]['durationMs'],0)
 def test_low_reasoning_uses_documented_parameters(self):
  cfg=self.call()['project'];cfg['providers'][0].update(thinkingMode='low',reasoningProtocol='deepseek');self.call([{'op':'settings','config':cfg}]);self.run_job();self.assertEqual(Provider.calls[-1][1]['thinking'],{'type':'enabled'});self.assertEqual(Provider.calls[-1][1]['reasoning_effort'],'low')
 def test_default_thinking_sends_no_provider_extension(self):
  self.run_job();self.assertNotIn('thinking',Provider.calls[-1][1]);self.assertNotIn('reasoning_effort',Provider.calls[-1][1])
 def test_cache_usage_and_discounted_cost(self):
  self.configure('cache');cfg=self.call()['project'];cfg['providers'][0].update(inputPrice=1,cachedInputPrice=.1,outputPrice=2);self.call([{'op':'settings','config':cfg}]);p=self.run_job();log=p['logs'][-1];self.assertEqual(log['cachedInputTokens'],60);self.assertAlmostEqual(log['cost'],.000096);self.assertFalse(log['estimated'])
 def test_compact_prompt_preserves_unicode_and_context(self):
  self.configure(background='中文背景',rules='保留格式');r=self.call([{'op':'preview'}]);messages=json.loads(r['results'][0]);self.assertIn('中文背景',messages[0]['content']);self.assertNotIn('\\u27e6',messages[1]['content'].lower());self.assertNotIn('"reference":""',messages[1]['content']);self.assertIn('COMMON NAMESPACE',messages[0]['content']) if len({x['entry']['namespace'] for x in r['project']['rows']})==1 else None
 def test_fenced_json_does_not_require_paid_retry(self):
  self.configure('fenced');p=self.run_job();self.assertTrue(all(r['status']=='candidate' for r in p['rows']));self.assertEqual(len(p['logs']),1)
 def test_new_provider_fields_keep_existing_resume_compatible(self):
  self.run_job(limit=1);cfg=self.call()['project'];cfg['providers'][0]['cachedInputPrice']=.00001;self.call([{'op':'settings','config':cfg}]);self.run_job(resume=True);cfg=self.call()['project'];cfg['providers'][0].update(thinkingMode='disabled',reasoningProtocol='deepseek');self.call([{'op':'settings','config':cfg}]);self.call([{'op':'run','resume':True}],ok=False)
 def test_openai_reasoning_uses_its_own_parameter(self):
  cfg=self.call()['project'];cfg['providers'][0].update(reasoningProtocol='openai',thinkingMode='medium');self.call([{'op':'settings','config':cfg}]);self.run_job();payload=Provider.calls[-1][1];self.assertEqual(payload['reasoning_effort'],'medium');self.assertNotIn('thinking',payload);self.assertNotIn('reasoning',payload)
 def test_openrouter_reasoning_uses_normalized_object(self):
  cfg=self.call()['project'];cfg['providers'][0].update(reasoningProtocol='openrouter',thinkingMode='disabled');self.call([{'op':'settings','config':cfg}]);self.run_job();payload=Provider.calls[-1][1];self.assertEqual(payload['reasoning'],{'enabled':False});self.assertNotIn('thinking',payload);self.assertNotIn('reasoning_effort',payload)
 def test_unknown_endpoint_does_not_guess_reasoning_support(self):
  cfg=self.call()['project'];cfg['providers'][0]['thinkingMode']='high';before=len(Provider.calls);self.call([{'op':'settings','config':cfg}],ok=False);self.assertEqual(len(Provider.calls),before)
 def test_known_openai_mandatory_reasoning_is_checked_locally(self):
  cfg=self.call()['project'];cfg['providers'][0].update(reasoningProtocol='openai',thinkingMode='disabled',model='gpt-6.1-sol');before=len(Provider.calls);self.call([{'op':'settings','config':cfg}],ok=False);self.assertEqual(len(Provider.calls),before)
 def test_reported_model_efforts_override_generic_choices(self):
  cfg=self.call()['project'];cfg['providers'][0].update(reasoningProtocol='openrouter',thinkingMode='high',modelCapabilities=[{'id':'fixture','reported':True,'efforts':['low'],'canDisable':False}]);before=len(Provider.calls);self.call([{'op':'settings','config':cfg}],ok=False);self.assertEqual(len(Provider.calls),before)
 def test_model_listing_records_real_reasoning_capabilities(self):
  cfg=self.call()['project'];cfg['providers'][0]['reasoningProtocol']='openrouter';self.call([{'op':'settings','config':cfg}]);p=self.call([{'op':'models'}])['project'];caps=p['providers'][0]['modelCapabilities'];self.assertEqual(caps[0]['efforts'],['low','high']);self.assertFalse(caps[0]['canDisable']);self.assertEqual(caps[1]['efforts'],[])
 def test_disabling_review_preserves_candidates_without_extra_requests(self):
  self.configure('reviewgrow',review=True,reviewPrompt='Review the existing translation.');self.call([{'op':'run'}],ok=False);cfg=self.call()['project'];self.assertTrue(all(r['reviewPending'] for r in cfg['rows']));cfg['review']=False;self.call([{'op':'settings','config':cfg}]);before=len(Provider.calls);p=self.run_job();self.assertEqual(len(Provider.calls),before);self.assertTrue(all(r['status']=='candidate' and not r['reviewPending'] for r in p['rows']))
 @unittest.skipUnless(ARGS.gui,'GUI not requested')
 def test_gui(self):
  config=self.root/'ui.json';config.write_text(json.dumps(dict(input=str(self.source),endpoint=f'http://127.0.0.1:{SERVER.server_port}/ok')),encoding='utf-8');out=self.root/'ui';p=subprocess.run([str(EXE),'--smoke-ai',str(config),str(out)],capture_output=True,timeout=180);errors=[x.read_text(encoding='utf-8-sig') for x in self.root.glob('*error.txt')];self.assertEqual(p.returncode,0,'\n'.join(errors));r=json.loads(Path(str(out)+'.ai-test.json').read_text());self.assertTrue(r['success'])
if __name__=='__main__':
 result=unittest.main(argv=['test_ai_translation.py',*EXTRA],exit=False).result;SERVER.shutdown();(RUN/'results.json').write_text(json.dumps(dict(tests=result.testsRun,failures=len(result.failures),errors=len(result.errors),skipped=len(result.skipped),success=result.wasSuccessful()),indent=2));raise SystemExit(0 if result.wasSuccessful() else 1)
