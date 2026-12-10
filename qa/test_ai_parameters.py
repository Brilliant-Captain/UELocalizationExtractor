"""Model metadata, loaded context and automatic budget integration checks."""
import argparse, importlib.util, json, sqlite3, subprocess, tempfile, threading, unittest
from pathlib import Path
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

parser=argparse.ArgumentParser();parser.add_argument('--exe',required=True);parser.add_argument('--artifacts',required=True)
ARGS,EXTRA=parser.parse_known_args();EXE=Path(ARGS.exe).resolve();BASE=Path(ARGS.artifacts).resolve();BASE.mkdir(parents=True,exist_ok=True);RUN=Path(tempfile.mkdtemp(prefix='ai-parameters-',dir=BASE))
spec=importlib.util.spec_from_file_location('locres_fixture',Path(__file__).with_name('test_text_workbench.py'));fixture=importlib.util.module_from_spec(spec);spec.loader.exec_module(fixture)

class Endpoint(BaseHTTPRequestHandler):
 def log_message(self,*a):pass
 def respond(self,data,status=200):
  raw=json.dumps(data,ensure_ascii=False).encode();self.send_response(status);self.send_header('Content-Type','application/json');self.send_header('Content-Length',str(len(raw)));self.end_headers();self.wfile.write(raw)
 def do_GET(self):
  state=self.server.state;mode=state['mode'];context=state['context'];self.server.gets.append(self.path)
  if mode=='auth':return self.respond({'error':'Unauthorized'},401)
  if mode in ['lm','unloaded','multi','alias'] and self.path=='/api/v1/models':
   instances=[] if mode=='unloaded' else [{'id':'instance-a','config':{'context_length':context}}]
   if mode in ['multi','alias']:instances.append({'id':'instance-b','config':{'context_length':context//2}})
   return self.respond({'models':[{'key':'fixture','max_context_length':262144,'loaded_instances':instances}]})
  if mode=='v0' and self.path=='/api/v0/models':return self.respond({'data':[{'id':'fixture','state':'loaded','max_context_length':262144,'loaded_context_length':context}]})
  if mode=='ollama' and self.path=='/api/ps':return self.respond({'models':[{'name':'fixture:latest','context_length':context}]})
  if self.path=='/v1/models':
   item={'id':'fixture'}
   if mode=='catalog':item.update(context_length=context,max_input_tokens=state.get('input',100000),top_provider={'context_length':context,'max_completion_tokens':state.get('output',65536)})
   if mode=='bad':item.update(context_length=-10,max_output_tokens=999999999)
   return self.respond({'data':[item]})
  self.respond({'error':'not found'},404)
 def do_POST(self):
  data=json.loads(self.rfile.read(int(self.headers['Content-Length'])));self.server.posts.append(data)
  rows=json.loads(data['messages'][-1]['content']);content=json.dumps({id:'译文 '+row['source'] for id,row in rows.items()},ensure_ascii=False)
  self.respond({'choices':[{'message':{'content':content},'finish_reason':'stop'}],'usage':{'prompt_tokens':self.server.state.get('usage',90),'completion_tokens':60}})

class ParameterTests(unittest.TestCase):
 def setUp(self):
  self.root=RUN/self._testMethodName;self.root.mkdir();self.project=self.root/'project';self.source=self.root/'source.locres';self.n=0
  fixture.fixture(self.source,3,[('Test',str(i),'Line '+str(i),10,100+i,i) for i in range(32)])
  self.server=ThreadingHTTPServer(('127.0.0.1',0),Endpoint);self.server.state={'mode':'lm','context':8192};self.server.posts=[];self.server.gets=[];threading.Thread(target=self.server.serve_forever,daemon=True).start()
  self.configure()
 def tearDown(self):self.server.shutdown();self.server.server_close()
 def call(self,commands=None,ok=True):
  self.n+=1;path=self.root/f'command-{self.n}.json';path.write_text(json.dumps({'project':str(self.project),'input':str(self.source),'commands':commands or []}),encoding='utf-8')
  result=subprocess.run([str(EXE),'--ai-translation',str(path)],capture_output=True,text=True,encoding='utf-8',timeout=90)
  if not ok:self.assertNotEqual(result.returncode,0);return result.stderr
  self.assertEqual(result.returncode,0,result.stderr);return json.loads(result.stdout)['project']
 def configure(self,**values):
  state=self.call();p=state['providers'][0];p.update({'baseUrl':f'http://127.0.0.1:{self.server.server_port}/v1','model':'fixture','parameterMode':'auto','outputMode':'json_schema','requestsPerMinute':600,'retries':0,**values})
  return self.call([{'op':'settings','config':state}])
 def limits(self):return self.call([{'op':'limits'}])['providers'][0]
 def assert_window(self,p):self.assertLessEqual(p['effectiveInputBudget']+p['outputBudget']+p['effectiveMargin'],p['effectiveContext'])
 def test_lm_uses_loaded_window_not_advertised_maximum(self):
  p=self.limits();self.assertEqual(p['limits']['context'],8192);self.assertEqual(p['limits']['advertisedContext'],262144);self.assertTrue(p['limits']['runtimeContext']);self.assert_window(p)
 def test_multiple_instances_use_minimum_and_alias_selects_instance(self):
  self.server.state['mode']='multi';p=self.limits();self.assertEqual(p['limits']['context'],4096)
  self.configure(model='instance-a');p=self.limits();self.assertEqual(p['limits']['context'],8192)
 def test_v0_loaded_context(self):
  self.server.state.update(mode='v0',context=16384);p=self.limits();self.assertEqual(p['limits']['context'],16384);self.assertEqual(p['limits']['source'],'lmstudio')
 def test_ollama_runtime_context(self):
  self.server.state.update(mode='ollama',context=4096);p=self.limits();self.assertEqual(p['limits']['context'],4096);self.assertEqual(p['limits']['source'],'ollama')
 def test_unloaded_model_remains_explicit_fallback(self):
  self.server.state['mode']='unloaded';p=self.limits();self.assertEqual(p['limits']['context'],0);self.assertEqual(p['limits']['source'],'fallback');self.assertEqual(p['limits']['note'],'model_not_loaded');self.assertEqual(p['effectiveContext'],8192)
 def test_api_catalog_separate_input_output_caps(self):
  self.server.state.update(mode='catalog',context=131072,input=64000,output=1000);p=self.limits();self.assertEqual(p['limits']['source'],'api');self.assertEqual(p['limits']['maxOutput'],1000);self.assertLessEqual(p['outputBudget'],1000);self.assertLessEqual(p['inputBudget'],64000);self.assert_window(p)
 def test_unknown_model_is_not_guessed_from_name(self):
  self.server.state['mode']='unknown';self.configure(model='deepseek-flash');p=self.limits();self.assertEqual(p['limits']['source'],'fallback');self.assertEqual(p['effectiveContext'],8192)
 def test_bad_metadata_is_not_used_as_a_limit(self):
  self.server.state['mode']='bad';p=self.limits();self.assertEqual(p['limits']['source'],'fallback');self.assertEqual(p['limits']['context'],0)
 def test_individual_locks_are_preserved_and_effective_input_is_bounded(self):
  self.configure(lockBatchSize=True,lockInputBudget=True,lockOutputBudget=True,batchSize=55,inputBudget=12000,outputBudget=2048);p=self.limits();self.assertEqual((p['batchSize'],p['inputBudget'],p['outputBudget']),(55,12000,2048));self.assertLess(p['effectiveInputBudget'],p['inputBudget']);self.assert_window(p)
 def test_runtime_context_change_refreshes_budgets(self):
  large=self.limits();self.server.state['context']=2048;small=self.limits();self.assertEqual(small['limits']['context'],2048);self.assertLess(small['inputBudget'],large['inputBudget']);self.assert_window(small)
 def test_locked_output_above_window_stops_before_generation(self):
  self.configure(lockOutputBudget=True,outputBudget=20000);self.call([{'op':'limits'}],ok=False);self.assertEqual(self.server.posts,[])
 def test_legacy_manual_values_are_preserved_on_detection(self):
  self.configure(parameterMode='manual',batchSize=10,inputBudget=12000,outputBudget=4096);p=self.limits();self.assertEqual((p['batchSize'],p['inputBudget'],p['outputBudget']),(10,12000,4096));self.assertEqual(p['limits']['context'],8192)
 def test_limits_above_previous_fixed_ceiling_can_be_configured(self):
  p=self.configure(parameterMode='manual',inputBudget=500000,outputBudget=131072,inputGuard=1000000,outputGuard=262144)['providers'][0];self.assertEqual(p['inputBudget'],500000);self.assertEqual(p['outputBudget'],131072)
 def test_metadata_auth_failure_does_not_generate_or_claim_fallback(self):
  self.server.state['mode']='auth';self.call([{'op':'limits'}],ok=False);self.assertEqual(self.server.posts,[])
 def test_automatic_run_starts_small_and_preserves_all_entries(self):
  p=self.call([{'op':'run'}]);self.assertTrue(all(r['status']=='candidate' for r in p['rows']));counts=[len(json.loads(x['messages'][-1]['content'])) for x in self.server.posts];self.assertLessEqual(counts[0],8);self.assertEqual(sum(counts),32);self.assert_window(p['providers'][0])
 def test_reported_usage_calibrates_estimator(self):
  self.server.state['usage']=3000;p=self.call([{'op':'run','limit':8}]);self.assertGreater(p['providers'][0]['inputTokenScale'],1);self.assertLessEqual(p['providers'][0]['inputTokenScale'],8)
 def test_large_auto_batch_has_output_budget_for_all_selected_rows(self):
  self.server.state.update(mode='catalog',context=1000000,input=900000,output=200000)
  source=self.root/'large.locres';fixture.fixture(source,3,[('Large',str(i),'A useful sentence '+str(i),10,100+i,i) for i in range(220)]);self.source=source;self.project=self.root/'large-project'
  self.configure(lockBatchSize=True,batchSize=220,autoBatchGuard=1000,outputGuard=200000);p=self.call([{'op':'run'}]);self.assertTrue(all(r['status']=='candidate' for r in p['rows']));self.assertEqual(len(self.server.posts),1);self.assertGreater(self.server.posts[0]['max_tokens'],6000)
 def test_manual_unknown_context_override(self):
  self.server.state['mode']='unknown';self.configure(contextOverride=32768,outputOverride=4096);p=self.limits();self.assertEqual(p['effectiveContext'],32768);self.assertLessEqual(p['outputBudget'],4096);self.assert_window(p)

if __name__=='__main__':
 result=unittest.main(argv=['test_ai_parameters.py',*EXTRA],exit=False).result
 (RUN/'results.json').write_text(json.dumps(dict(tests=result.testsRun,failures=len(result.failures),errors=len(result.errors),success=result.wasSuccessful()),indent=2));print('ARTIFACTS='+str(RUN));raise SystemExit(0 if result.wasSuccessful() else 1)
