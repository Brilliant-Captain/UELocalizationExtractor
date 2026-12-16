"""Client profile detection uses independent original-container evidence."""
import importlib.util,json,shutil,subprocess,hashlib,unittest
from pathlib import Path
spec=importlib.util.spec_from_file_location('aes_fixture',Path(__file__).with_name('test_aes.py'));a=importlib.util.module_from_spec(spec);spec.loader.exec_module(a)
spec=importlib.util.spec_from_file_location('text_fixture',Path(__file__).with_name('test_text_workbench.py'));f=importlib.util.module_from_spec(spec);spec.loader.exec_module(f)
class ProfileTests(unittest.TestCase):
 def setUp(self):
  self.root=a.RUN/self._testMethodName;self.root.mkdir();self.paks=self.root/'Sample/Content/Paks';self.paks.mkdir(parents=True);self.shipping=self.root/'Sample/Binaries/Win64/Sample-Win64-Shipping.exe';self.shipping.parent.mkdir(parents=True)
  a.fixture(self.shipping,[(512,a.KEY,0),(640,hashlib.sha256(b'not-a-key').digest(),1)]);self.launcher=self.root/'Sample.exe';a.fixture(self.launcher)
  self.reference=self.paks/'Sample-Windows.pak';shutil.copy2(a.PAK,self.reference);self.n=0
 def call(self,action,config,ok=True):
  self.n+=1;path=self.root/f'config-{self.n}.json';path.write_text(json.dumps(config),encoding='utf-8');p=subprocess.run([str(a.EXE),'--project',action,str(path)],capture_output=True,text=True,encoding='utf-8',timeout=120)
  self.assertNotIn(a.KEY.hex().upper(),p.stderr)
  if ok:self.assertEqual(p.returncode,0,p.stderr);return json.loads(p.stdout)
  self.assertNotEqual(p.returncode,0);return p.stderr
 def detect(self,**extra):return self.call('modDetectKey',{'keyExe':str(self.launcher),**extra})
 def test_launcher_resolves_shipping_and_original_guid(self):
  before=self.shipping.read_bytes();result=self.detect();self.assertEqual(result['status'],'verified');self.assertEqual(Path(result['exe']),self.shipping);self.assertEqual(len(result['profiles']),1)
  profile=result['profiles'][0];self.assertEqual(profile['key'],a.KEY.hex().upper());self.assertEqual(Path(profile['reference']),self.reference);self.assertEqual(len(profile['guid']),32);self.assertEqual(self.shipping.read_bytes(),before)
 def test_mod_only_reference_is_not_automatically_used(self):
  self.reference.rename(self.paks/'Sample_Mod_P.pak');self.call('modDetectKey',{'keyExe':str(self.launcher)},ok=False)
 def test_unverified_candidates_do_not_fill_profile(self):
  a.fixture(self.shipping,[(512,hashlib.sha256(b'unknown').digest(),0)]);result=self.detect();self.assertEqual(result['status'],'unverified');self.assertEqual(result['profiles'],[])
 def test_changed_executable_invalidates_receipt(self):
  profile=self.detect()['profiles'][0];self.shipping.write_bytes(self.shipping.read_bytes()+b'changed');output=self.root/'out'
  config={'encryption':'aes256','keyMode':'auto','keyExe':profile['exe'],'keyReference':profile['reference'],'keyExeHash':profile['exeHash'],'keyReferenceHash':profile['referenceHash'],'encryptionKey':profile['key'],'keyGuid':profile['guid'],'output':str(output)}
  self.call('modBuild',config,ok=False);self.assertFalse(output.exists())
 def test_changed_guid_is_rejected_before_output(self):
  profile=self.detect()['profiles'][0];output=self.root/'out';config={'encryption':'aes256','keyMode':'auto','keyExe':profile['exe'],'keyReference':profile['reference'],'keyExeHash':profile['exeHash'],'keyReferenceHash':profile['referenceHash'],'encryptionKey':profile['key'],'keyGuid':'F'*32,'output':str(output)}
  if config['keyGuid']==profile['guid']:config['keyGuid']='0'*32
  self.call('modBuild',config,ok=False);self.assertFalse(output.exists())
 def test_cli_auto_detection_builds_without_manual_key(self):
  source=self.root/'Source.locres';f.fixture(source);output=self.root/'output';result=self.call('modBuild',{'locres':str(source),'output':str(output),'package':'pak','name':'Verified_P','gameRoot':'Sample','encryption':'aes256','keyMode':'auto','keyExe':str(self.launcher)})
  self.assertEqual(result['encryption'],'aes256');self.assertTrue(result['readbackVerified']);self.assertNotIn(a.KEY.hex().upper(),json.dumps(result));self.assertNotIn(a.KEY.hex().upper(),(output/'patch.json').read_text())
 @unittest.skipUnless(a.ARGS.gui,'GUI disabled')
 def test_detection_fields_and_invalidation(self):
  settings=self.root/'ui.json';settings.write_text(json.dumps({'keyExe':str(self.launcher),'expectedKey':a.KEY.hex().upper()}),encoding='utf-8');output=self.root/'ui'
  p=subprocess.run([str(a.EXE),'--smoke-mod-key',str(settings),str(output)],capture_output=True,timeout=120)
  error=Path(str(output)+'.mod-key-error.txt');self.assertEqual(p.returncode,0,error.read_text(encoding='utf-8') if error.exists() else p.stderr)
  self.assertTrue(json.loads(Path(str(output)+'.mod-key.json').read_text())['success'])
if __name__=='__main__':
 result=unittest.main(argv=['test_mod_encryption_profile.py',*a.EXTRA],exit=False).result
 (a.RUN/'profile-results.json').write_text(json.dumps({'tests':result.testsRun,'success':result.wasSuccessful(),'failures':len(result.failures),'errors':len(result.errors)}),encoding='utf-8')
 raise SystemExit(0 if result.wasSuccessful() else 1)
