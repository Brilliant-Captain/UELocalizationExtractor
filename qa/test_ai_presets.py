"""Global prompt libraries and reusable endpoint/model profiles."""
import argparse, hashlib, importlib.util, json, sqlite3, subprocess, tempfile, unittest
from pathlib import Path

parser=argparse.ArgumentParser()
parser.add_argument('--exe',required=True)
parser.add_argument('--artifacts',required=True)
args,extra=parser.parse_known_args()
EXE=Path(args.exe).resolve()
BASE=Path(args.artifacts).resolve();BASE.mkdir(parents=True,exist_ok=True)
RUN=Path(tempfile.mkdtemp(prefix='ai-presets-',dir=BASE))
spec=importlib.util.spec_from_file_location('locres_fixture',Path(__file__).with_name('test_text_workbench.py'))
fixture=importlib.util.module_from_spec(spec);spec.loader.exec_module(fixture)

class PresetTests(unittest.TestCase):
 def setUp(self):
  self.root=RUN/self._testMethodName;self.root.mkdir();self.settings=self.root/'settings.json';self.source=self.root/'source.locres';self.project=self.root/'project';self.sequence=0
  fixture.fixture(self.source,3,[('Game','A','Health {0}',10,20,0)])
 def invoke(self,flag,data,ok=True):
  self.sequence+=1;path=self.root/f'command-{self.sequence}.json';path.write_text(json.dumps(data,ensure_ascii=False),encoding='utf-8')
  result=subprocess.run([str(EXE),flag,str(path)],capture_output=True,text=True,encoding='utf-8',timeout=40)
  if not ok:self.assertNotEqual(result.returncode,0);return result.stderr
  self.assertEqual(result.returncode,0,result.stderr);return json.loads(result.stdout)
 def app(self,op='',ok=True,**data):return self.invoke('--ai-settings',dict(settingsPath=str(self.settings),op=op,**data),ok)
 def project_call(self,commands=None,project=None):return self.invoke('--ai-translation',dict(project=str(project or self.project),input=str(self.source),commands=commands or []))['project']
 def configure(self):
  p=self.project_call();p['providers'][0].update(baseUrl='http://127.0.0.1:9/v1',model='fixture',batchSize=7,jsonMode=True,jsonSchema=True)
  return self.project_call([{'op':'settings','config':p}])
 def test_builtins_and_custom_template_survive_restart(self):
  initial=self.app();self.assertTrue(any(t['id']=='builtin:translation-hymt' for t in initial['promptTemplates']));self.assertTrue(any(t['kind']=='review' and t['builtIn'] for t in initial['promptTemplates']))
  saved=self.app('saveTemplate',kind='translation',name='Project voice',text='Preserve the voice and return JSON.')['result'];self.assertFalse(saved['builtIn']);self.assertIn(saved['id'],[t['id'] for t in self.app()['promptTemplates']])
 def test_update_delete_and_builtin_protection(self):
  item=self.app('saveTemplate',kind='review',name='Review custom',text='Review meaning.')['result'];id=item['id']
  updated=self.app('saveTemplate',id=id,kind='review',name='Review revised',text='Review meaning and digits.')['result'];self.assertEqual(updated['text'],'Review meaning and digits.')
  self.app('deleteTemplate',id=id);self.assertNotIn(id,[t['id'] for t in self.app()['promptTemplates']])
  before=self.settings.read_bytes();self.app('deleteTemplate',id='builtin:review-zh',ok=False);self.app('saveTemplate',id='builtin:translation-hymt',kind='translation',name='Changed',text='Changed',ok=False);self.assertEqual(before,self.settings.read_bytes())
 def test_legacy_migration_is_backed_up_and_stable(self):
  initial=self.app();old={'schema':1,'providers':initial['config']['providers'],'providerId':initial['config']['providerId'],'defaultPrompt':'Legacy translation','defaultReviewPrompt':'Legacy review'}
  self.settings.write_text(json.dumps(old),encoding='utf-8');before=self.settings.read_bytes();first=self.app();second=self.app()
  self.assertEqual(Path(str(self.settings)+'.before-2.0.0').read_bytes(),before);self.assertEqual(first['config']['translationTemplateId'],second['config']['translationTemplateId']);self.assertEqual(first['config']['prompt'],'Legacy translation');self.assertTrue(any(t['text']=='Legacy review' for t in second['promptTemplates']))
 def test_new_provider_starts_with_generic_api_defaults(self):
  self.configure();self.app('importProject',project=str(self.project));fresh=self.app('providerCreate')['result']
  self.assertFalse(fresh['jsonMode']);self.assertFalse(fresh['jsonSchema']);self.assertEqual(fresh['model'],'');self.assertEqual(fresh['baseUrl'],'https://api.openai.com/v1');self.assertEqual(fresh['thinkingMode'],'default');self.assertEqual(fresh['outputMode'],'auto')
 def test_duplicate_profile_preserves_settings_and_protected_key(self):
  p=self.configure();self.project_call([{'op':'settings','config':p,'apiKey':'preset-test-key','apiKeyChanged':True}]);self.app('importProject',project=str(self.project));cloned=self.app('providerClone',providerId=p['providerId']);copy=cloned['result']
  try:
   self.assertNotEqual(copy['id'],p['providerId']);self.assertEqual(copy['batchSize'],7);self.assertTrue(copy['jsonSchema']);self.assertTrue(next(v for v in cloned['credentials'] if v['id']==copy['id'])['configured']);self.assertNotIn('preset-test-key',json.dumps(cloned));self.assertNotIn('preset-test-key',self.settings.read_text())
  finally:
   for profile in [p['providers'][0],copy]:
    clean=self.project_call();clean['providers']=[profile];clean['providerId']=profile['id'];self.project_call([{'op':'settings','config':clean,'apiKey':'','apiKeyChanged':True}])
 def test_existing_projects_remember_profiles_and_new_projects_reuse_defaults(self):
  initial=self.configure();self.app('importProject',project=str(self.project));new_id=self.app('providerCreate')['result']['id'];self.app('bindProject',project=str(self.project));self.assertEqual(self.project_call()['providerId'],initial['providerId']);self.assertEqual(len(self.project_call()['providers']),2)
  other=self.root/'other';self.project_call(project=other);self.app('bindProject',project=str(other));self.assertEqual(self.project_call(project=other)['providerId'],new_id)
 def test_deleted_provider_does_not_return_from_old_project(self):
  initial=self.configure();self.app('importProject',project=str(self.project));removed=initial['providerId'];self.app('providerDelete',providerId=removed);self.app('bindProject',project=str(self.project));p=self.project_call();self.assertNotIn(removed,[v['id'] for v in p['providers']]);self.assertEqual(len(p['providers']),1);self.assertEqual(p['providers'][0]['outputMode'],'auto');self.assertNotEqual(p['providerId'],removed)
 def test_provider_delete_removes_protected_key(self):
  initial=self.configure();self.project_call([{'op':'settings','config':initial,'apiKey':'delete-fixture','apiKeyChanged':True}]);self.app('importProject',project=str(self.project));self.app('providerDelete',providerId=initial['providerId']);self.app('bindProject',project=str(self.project));self.assertTrue(all(not v['configured'] for v in self.app()['credentials']));self.assertNotIn(initial['providerId'],[v['id'] for v in self.app()['config']['providers']])
 def test_template_selection_and_text_are_preserved_separately(self):
  item=self.app('saveTemplate',kind='translation',name='Shared voice',text='Original shared prompt.')['result'];p=self.configure();p.update(prompt=item['text'],translationTemplateId=item['id']);self.project_call([{'op':'settings','config':p}]);self.app('importProject',project=str(self.project));self.app('saveTemplate',id=item['id'],kind='translation',name='Shared voice',text='Updated shared prompt.')
  self.app('bindProject',project=str(self.project));old=self.project_call();self.assertEqual(old['prompt'],'Original shared prompt.');self.assertEqual(old['translationTemplateId'],item['id']);self.assertEqual(self.app()['config']['prompt'],'Updated shared prompt.')

if __name__=='__main__':
 result=unittest.main(argv=['test_ai_presets.py',*extra],exit=False).result
 (RUN/'results.json').write_text(json.dumps(dict(tests=result.testsRun,failures=len(result.failures),errors=len(result.errors),success=result.wasSuccessful()),indent=2))
 print('ARTIFACTS='+str(RUN));raise SystemExit(0 if result.wasSuccessful() else 1)
