"""Structured legacy asset regression. Supply a local Sample Project extraction; game data stays external."""
import argparse,csv,hashlib,json,shutil,subprocess,tempfile,unittest
from pathlib import Path
P=argparse.ArgumentParser();P.add_argument('--exe',required=True);P.add_argument('--assets',required=True);P.add_argument('--artifacts',required=True);P.add_argument('--gui',action='store_true');A,EXTRA=P.parse_known_args()
EXE=Path(A.exe).resolve();ASSETS=Path(A.assets).resolve();BASE=Path(A.artifacts).resolve();BASE.mkdir(parents=True,exist_ok=True);RUN=Path(tempfile.mkdtemp(prefix='structured-',dir=BASE))
SCENE='SampleProject/Content/SourceControl/LocalizationFramework/Scenes/DialogueTable.uasset'
WIDGET='SampleProject/Content/SourceControl/LocalizationFramework/Blueprints/Widgets/UI_TextPanel.uasset'
MENU='SampleProject/Content/SourceControl/LocalizationFramework/Blueprints/Widgets/SmallWidgets/UI_DisplayLabel.uasset'
BOOK='SampleProject/Content/SourceControl/LocalizationFramework/Blueprints/Widgets/UI_StructReader.uasset'
def rows(path):
 with Path(path).open(encoding='utf-8-sig',newline='') as f:return list(csv.DictReader(f))
def save(path,data):
 with Path(path).open('w',encoding='utf-8-sig',newline='') as f:w=csv.DictWriter(f,fieldnames=list(data[0]));w.writeheader();w.writerows(data)
def hashes(root):return {p.relative_to(root).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in root.rglob('*') if p.is_file()}
class StructuredTests(unittest.TestCase):
 def setUp(self):
  self.root=RUN/self._testMethodName;self.root.mkdir();self.input=self.root/'input';self.n=0
  for name in [SCENE,WIDGET,MENU,BOOK,'SampleProject/Content/SourceControl/LocalizationFramework/Blueprints/Widgets/UI_MainPanel.uasset']:
   for ext in ['.uasset','.uexp']:
    src=(ASSETS/name).with_suffix(ext);dst=(self.input/name).with_suffix(ext);dst.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(src,dst)
  self.config=dict(input=str(self.input),output=str(self.root/'extract'),textMode='structured',version='UE4_25',assetFilter='Scenes/',package='none',name='Structured_P')
 def runop(self,action,config=None):
  self.n+=1;settings=self.root/f'settings-{self.n}.json';settings.write_text(json.dumps(config or self.config),encoding='utf-8');before=hashes(self.input)
  p=subprocess.run([str(EXE),'--project',action,str(settings)],capture_output=True,text=True,encoding='utf-8',timeout=120)
  self.assertEqual(hashes(self.input),before,'Original files modified');self.assertFalse(list(self.root.glob('.structured-*')),'Staging leaked')
  return p,json.loads(p.stdout) if p.stdout.strip() else None
 def extract(self,filter='Scenes/'):
  p,r=self.runop('batchExtract',{**self.config,'assetFilter':filter,'output':str(self.root/f'extract-{self.n}')});self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(r['failedAssets'],[]);self.csv=Path(r['csv']);self.data=rows(self.csv);self.config.update(csv=str(self.csv),output=str(self.root/'build'));return r
 def translate(self,kind=None):
  self.extract('Widgets/UI_TextPanel' if kind else 'Scenes/');r=next((r for r in self.data if r['storage']==kind),self.data[0]);r['translation']='中文验证：这是一段明显更长的译文，用于检查资源重建和完整读回。';save(self.csv,self.data);return r
 def test_table_context_and_punctuation(self):
  r=self.extract();self.assertTrue(any(x['source']=='...?' for x in self.data));self.assertTrue(all(x['row'] and 'Speaker=' in x['context'] for x in self.data));self.assertTrue(all('.uexp=' in x['companion_sha256'] for x in self.data));self.assertGreater(r['controlRecords'],0)
 def test_scene_variable_length_rebuild(self):
  row=self.translate();p,r=self.runop('batchBuild');self.assertEqual(p.returncode,0,p.stderr);self.assertTrue(r['reverseVerified']);self.assertIn(row['translation'].encode('utf-16le'),(self.root/'build/assets'/SCENE).with_suffix('.uexp').read_bytes())
 def test_blueprint_literal_relocation(self):
  self.translate('Blueprint display text');p,r=self.runop('batchBuild');self.assertEqual(p.returncode,0,p.stderr);self.assertTrue(r['reverseVerified'])
 def test_static_ftext_rebuild(self):
  self.translate('Structured FText');p,r=self.runop('batchBuild');self.assertEqual(p.returncode,0,p.stderr)
 def test_changed_companion_rejected(self):
  self.translate();p=(self.input/SCENE).with_suffix('.uexp');p.write_bytes(p.read_bytes()+b'changed');p,r=self.runop('batchInspect');self.assertEqual(p.returncode,2);self.assertIn('SHA256',str(r['errors']))
 def test_forged_header_hash_column_rejected(self):
  r=self.translate();r['source_sha256']='0'*64;save(self.csv,self.data);p,r=self.runop('batchInspect');self.assertEqual(p.returncode,2)
 def test_ai_key_and_namespaces_present(self):
  self.extract();self.assertTrue(all(r['key']==r['structured_id'] and r['namespace']==r['asset'] for r in self.data))
 def test_changed_header_rejected(self):
  self.translate();p=self.input/SCENE;p.write_bytes(p.read_bytes()+b'changed');p,r=self.runop('batchInspect');self.assertEqual(p.returncode,2)
 def test_forged_source_rejected(self):
  r=self.translate();r['source']='forged original';save(self.csv,self.data);p,r=self.runop('batchInspect');self.assertEqual(p.returncode,2)
 def test_duplicate_locator_rejected(self):
  r=self.translate();self.data.append(dict(r));save(self.csv,self.data);p,r=self.runop('batchInspect');self.assertEqual(p.returncode,2)
 def test_forged_locator_rejected(self):
  r=self.translate();r['locator']='Exports[0].ObjectName';r['structured_id']=r['asset']+'|'+r['locator'];save(self.csv,self.data);p,r=self.runop('batchInspect');self.assertEqual(p.returncode,2)
 def test_control_field_rejected_even_with_review(self):
  r=self.extract();review=rows(r['reviewCsv']);control=next(x for x in review if x['category']=='control');control['translation']='不要改变控制用途';save(self.csv,[control]);p,r=self.runop('batchInspect',{**self.config,'reviewed':True});self.assertEqual(p.returncode,2);self.assertIn('Control field',str(r['errors']))
 def test_placeholder_change_rejected(self):
  r=self.translate();r['translation']+=' {added}';save(self.csv,self.data);p,r=self.runop('batchInspect');self.assertEqual(p.returncode,2)
 def test_engine_version_mismatch_rejected(self):
  self.translate();p,r=self.runop('batchInspect',{**self.config,'version':'UE4_27'});self.assertEqual(p.returncode,2)
 def test_output_overlap_rejected(self):
  self.translate();p,r=self.runop('batchBuild',{**self.config,'output':str(self.input/'inside')});self.assertNotEqual(p.returncode,0)
 def test_existing_output_preserved(self):
  self.translate();out=self.root/'build';out.mkdir();(out/'keep').write_text('original');p,r=self.runop('batchBuild');self.assertNotEqual(p.returncode,0);self.assertEqual((out/'keep').read_text(),'original')
 def test_partial_asset_error_reported(self):
  (self.input/'Bad.uasset').write_bytes(b'bad');p,r=self.runop('batchExtract',{**self.config,'assetFilter':''});self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(r['status'],'completed_with_errors');self.assertEqual(len(r['failedAssets']),1)
 def test_empty_filter_result_reported(self):
  p,r=self.runop('batchExtract',{**self.config,'assetFilter':'not-present'});self.assertNotEqual(p.returncode,0)
 def test_pak_roundtrip(self):
  self.translate();p,r=self.runop('batchBuild',{**self.config,'package':'pak'});self.assertEqual(p.returncode,0,p.stderr);dest=self.root/'unpacked';p=subprocess.run([str(EXE),'--unpack',r['package'],str(dest)],capture_output=True,text=True,encoding='utf-8',timeout=120);self.assertEqual(p.returncode,0,p.stderr)
  for name,digest in hashes(self.root/'build/assets').items():self.assertEqual(hashlib.sha256((dest/name).read_bytes()).hexdigest(),digest)
 def mapconfig(self):
  file=self.root/'mapping.csv';save(file,[dict(source='CONTINUE',translation='继续游戏'),dict(source='Autosave',translation='自动存档')]);return {**self.config,'textMode':'display-map','csv':str(file),'output':str(self.root/'mapped'),'assetFilter':'SmallWidgets/UI_DisplayLabel'}
 def test_display_map_rebuild(self):
  c=self.mapconfig();p,r=self.runop('batchBuild',c);self.assertEqual(p.returncode,0,p.stderr);self.assertTrue(r['reverseVerified']);data=(Path(c['output'])/'assets'/MENU).with_suffix('.uexp').read_bytes();self.assertIn('继续游戏'.encode('utf-16le'),data);self.assertIn('CONTINUE'.encode('utf-16le'),data)
 def test_display_map_auto_targets_without_filter(self):
  c=self.mapconfig();c['assetFilter']='';p,r=self.runop('batchInspect',c);self.assertEqual(p.returncode,0,p.stderr);self.assertGreaterEqual(len(r['files']),3)
 def test_display_map_more_than_64_labels(self):
  c=self.mapconfig();save(c['csv'],[dict(source=f'Menu label {i}',translation=f'菜单文字 {i}') for i in range(128)]);p,r=self.runop('batchBuild',c);self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(r['edits'],128);self.assertTrue(r['reverseVerified'])
 def test_display_map_code_budget_has_specific_error(self):
  c=self.mapconfig();save(c['csv'],[dict(source=f'Menu {i} '+('A'*900),translation=f'菜单 {i} '+('中'*1800)) for i in range(300)]);p,r=self.runop('batchInspect',c);self.assertEqual(p.returncode,2);self.assertIn('budget',str(r['errors']))
 def test_display_discovery_finds_targets_and_labels(self):
  p,r=self.runop('batchExtract',{**self.config,'assetFilter':'','textMode':'display-map'});self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(r['failedAssets'],[]);self.assertGreaterEqual(len(r['targetAssets']),3)
  labels={r['source'] for r in rows(r['csv'])};self.assertTrue({'CONTINUE','NEW GAME','LOAD GAME'}<=labels);self.assertTrue(all(r['source_assets'] and r['review_required']=='true' for r in rows(r['csv'])));self.assertTrue(Path(r['output'],'display-targets.json').exists())
 def test_display_map_target_selection(self):
  c=self.mapconfig();c.update(assetFilter='',targetAssets=[MENU]);p,r=self.runop('batchBuild',c);self.assertEqual(p.returncode,0,p.stderr);self.assertEqual([f['asset'] for f in r['files']],[MENU])
 def test_display_map_empty_selection_rejected(self):
  c=self.mapconfig();c['targetAssets']=[];p,r=self.runop('batchInspect',c);self.assertEqual(p.returncode,2)
 def test_display_discovery_no_compatible_target_reported(self):
  p,r=self.runop('batchExtract',{**self.config,'assetFilter':'Scenes/','textMode':'display-map'});self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(r['status'],'no_display_targets');self.assertEqual(r['targetAssets'],[])
 def ordinary(self):
  self.extract();candidate=self.data[0];file=(self.input/SCENE).with_suffix('.uexp');text=candidate['source'];raw=text.encode('utf-8')+b'\0';import struct
  needle=struct.pack('<i',len(raw))+raw;offset=file.read_bytes().index(needle);row=dict(asset=str(Path(SCENE).with_suffix('.uexp')).replace('\\','/'),offset=str(offset),source=text,translation='普通候选变长中文验证。',storage='FString candidate (review)',source_sha256=hashlib.sha256(file.read_bytes()).hexdigest());p=self.root/'ordinary.csv';save(p,[row]);return {**self.config,'csv':str(p),'reviewed':True,'textMode':'strings'},row
 def test_ordinary_tagged_candidate_rebuild(self):
  c,row=self.ordinary();p,r=self.runop('batchBuild',c);self.assertEqual(p.returncode,0,p.stderr);self.assertTrue(r['reverseVerified']);self.assertTrue((Path(c['output'])/'ordinary-input.csv').is_file())
 def test_ordinary_wrong_offset_rejected(self):
  c,row=self.ordinary();row['offset']=str(int(row['offset'])+1);save(c['csv'],[row]);p,r=self.runop('batchInspect',c);self.assertEqual(p.returncode,2)
 def test_ordinary_duplicate_offset_rejected(self):
  c,row=self.ordinary();save(c['csv'],[row,dict(row)]);p,r=self.runop('batchInspect',c);self.assertEqual(p.returncode,2)
 def test_book_struct_fields_discovered(self):
  p,r=self.runop('batchExtract',{**self.config,'textMode':'display-map','assetFilter':'Widgets/UI_StructReader'});self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(r['unsupportedTargets'],[]);self.assertEqual(r['failedAssets'],[]);self.assertEqual(len(r['targetAssets']),1);target=r['targetAssets'][0];self.assertEqual(target['asset'],BOOK);self.assertEqual(target['sites'],4);self.assertEqual(set(target['functions']),{'GetText_0','GetText_2'})
 def test_book_struct_field_mapping_rebuild_and_pack(self):
  c=self.mapconfig();c.update(assetFilter='',targetAssets=[BOOK],package='pak');p,r=self.runop('batchBuild',c);self.assertEqual(p.returncode,0,p.stderr);self.assertTrue(r['reverseVerified']);self.assertEqual([f['asset'] for f in r['files']],[BOOK]);dest=self.root/'book-unpacked';p=subprocess.run([str(EXE),'--unpack',r['package'],str(dest)],capture_output=True,text=True,encoding='utf-8',timeout=120);self.assertEqual(p.returncode,0,p.stderr)
  for suffix in ['.uasset','.uexp']:self.assertEqual((Path(c['output'])/'assets'/BOOK).with_suffix(suffix).read_bytes(),(dest/BOOK).with_suffix(suffix).read_bytes())
 def test_display_map_duplicates_rejected(self):
  c=self.mapconfig();data=rows(c['csv']);data.append(dict(data[0]));save(c['csv'],data);p,r=self.runop('batchInspect',c);self.assertEqual(p.returncode,2)
 def test_ai_csv_export_keeps_structural_columns_and_rebuilds(self):
  self.extract();project=self.root/'ai';request=self.root/'ai.json'
  def call(commands):
   request.write_text(json.dumps(dict(project=str(project),input=str(self.csv),commands=commands)),encoding='utf-8');p=subprocess.run([str(EXE),'--ai-translation',str(request)],capture_output=True,text=True,encoding='utf-8',timeout=90);self.assertEqual(p.returncode,0,p.stderr);return json.loads(p.stdout)
  state=call([])['project'];self.assertEqual(len(state['rows']),len(self.data));self.assertIn('Speaker=',state['rows'][0]['sourceContext'])
  result=call([dict(op='row',id=0,action='edit',text='人工中文验证句子。'),dict(op='export',draft=True)])
  exported=Path(result['results'][-1])/'translations.csv';data=rows(exported);self.assertEqual(list(data[0]),list(self.data[0]));self.assertEqual(data[0]['translation'],'人工中文验证句子。')
  for before,after in zip(self.data,data):self.assertEqual({k:v for k,v in before.items() if k!='translation'},{k:v for k,v in after.items() if k!='translation'})
  p,r=self.runop('batchBuild',{**self.config,'csv':str(exported)});self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(r['edits'],1)
 @unittest.skipUnless(A.gui,'GUI not selected')
 def test_gui_display_discovery_select_and_build(self):
  c={**self.config,'textMode':'display-map','assetFilter':'','extractOutput':str(self.root/'ui-extract'),'reviewed':True};settings=self.root/'gui.json';settings.write_text(json.dumps(dict(kind='batch',autoExtract=True,displayDiscovery=True,config=c)),encoding='utf-8');target=self.root/'ui';p=subprocess.run([str(EXE),'--smoke-project',str(settings),str(target)],capture_output=True,timeout=120);error=Path(str(target)+'.project-error.txt');self.assertEqual(p.returncode,0,error.read_text(encoding='utf-8-sig') if error.exists() else p.stderr)
 @unittest.skipUnless(A.gui,'GUI not selected')
 def test_gui_structured_extract_build(self):
  c={**self.config,'extractOutput':str(self.root/'ui-extract'),'reviewed':True};settings=self.root/'gui.json';settings.write_text(json.dumps(dict(kind='batch',autoExtract=True,structured=True,config=c)),encoding='utf-8');target=self.root/'ui';p=subprocess.run([str(EXE),'--smoke-project',str(settings),str(target)],capture_output=True,timeout=120);error=Path(str(target)+'.project-error.txt');self.assertEqual(p.returncode,0,error.read_text(encoding='utf-8-sig') if error.exists() else p.stderr)
if __name__=='__main__':
 print('ARTIFACTS='+str(RUN),flush=True);suite=unittest.defaultTestLoader.loadTestsFromNames(EXTRA,StructuredTests) if EXTRA else unittest.defaultTestLoader.loadTestsFromTestCase(StructuredTests);r=unittest.TextTestRunner(verbosity=2).run(suite);(RUN/'results.json').write_text(json.dumps(dict(tests=r.testsRun,failures=len(r.failures),errors=len(r.errors),skipped=len(r.skipped),success=r.wasSuccessful()),indent=2));raise SystemExit(0 if r.wasSuccessful() else 1)
