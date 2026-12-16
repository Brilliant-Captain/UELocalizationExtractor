"""Native package protection and embedded audio workflow contracts."""
import hashlib,importlib.util,json,subprocess,unittest
from pathlib import Path
spec=importlib.util.spec_from_file_location('fixture',Path(__file__).with_name('test_text_workbench.py'));f=importlib.util.module_from_spec(spec);spec.loader.exec_module(f)
class NativeTests(unittest.TestCase):
 def setUp(self):
  self.root=f.RUN/self._testMethodName;self.root.mkdir();self.source=self.root/'Source.locres';f.fixture(self.source);self.serial=0;self.key=bytes(range(32)).hex();self.guid='0102030405060708090A0B0C0D0E0F10'
 def run_cli(self,args,stdin='',ok=True):
  p=subprocess.run([str(f.EXE),*map(str,args)],input=stdin,capture_output=True,text=True,encoding='utf-8',timeout=120)
  self.assertNotIn(self.key,p.stdout+p.stderr)
  if ok:self.assertEqual(p.returncode,0,p.stderr)
  else:self.assertNotEqual(p.returncode,0)
  return p
 def config(self,**values):
  self.serial+=1;p=self.root/f'config-{self.serial}.json';p.write_text(json.dumps(values),encoding='utf-8');return p
 def test_native_pak_versions_and_secret_exclusion(self):
  for version in ['UE4_25','UE5_6']:
   with self.subTest(version=version):
    out=self.root/version;settings=self.config(locres=str(self.source),output=str(out),package='pak',name='AudioProtected_P',gameRoot='SampleProject',version=version,encryption='aes256',keyGuid=self.guid)
    before=self.source.read_bytes();p=self.run_cli(['--project','modBuild',settings,'--encryption-key-stdin'],self.key+'\n');result=json.loads(p.stdout)
    self.assertEqual(result['encryption'],'aes256');self.assertEqual(self.source.read_bytes(),before)
    pak=out/'mod/AudioProtected_P.pak';raw=pak.read_bytes();self.assertNotIn(b'Game.locres',raw)
    for doc in [out/'patch.json',out/'INSTALL.txt']:self.assertNotIn(self.key,doc.read_text(encoding='utf-8'))
    header=json.loads(self.run_cli(['--inspect-containers',pak,'--mode','pak']).stdout);self.assertTrue(header['containers'][0]['encrypted'])
    extracted=self.root/(version+'-extracted');self.run_cli(['--unpack',pak,extracted,'--mode','pak','--aes-stdin'],self.key+'\n')
    files=list(extracted.rglob('*.locres'));self.assertEqual(len(files),1);self.assertEqual(files[0].read_bytes(),before)
    wrong=self.root/(version+'-wrong');self.run_cli(['--unpack',pak,wrong,'--mode','pak','--aes-stdin'],'ff'*32+'\n',ok=False);self.assertFalse(wrong.exists())
 def test_invalid_key_and_guid_do_not_create_output(self):
  out=self.root/'output'
  for key,guid in [('bad',self.guid),(self.key,'bad')]:
   settings=self.config(locres=str(self.source),output=str(out),package='pak',name='Protected_P',gameRoot='SampleProject',encryption='aes256',keyGuid=guid)
   self.run_cli(['--project','modBuild',settings,'--encryption-key-stdin'],key+'\n',ok=False);self.assertFalse(out.exists())
 def test_audio_paths_and_limits(self):
  settings=self.config(input=str(self.root/'missing.utoc'),waves=str(self.root),output=str(self.root/'out'))
  self.run_cli(['--project','audioInspect',settings],ok=False);self.assertFalse((self.root/'out').exists())
  settings=self.config(waves=str(self.root),selected='../Source.locres');self.run_cli(['--project','audioPreview',settings],ok=False)
 @unittest.skipUnless(f.ARGS.gui,'GUI disabled')
 def test_embedded_audio_codec_and_page(self):
  settings=self.config();output=self.root/'gui';p=self.run_cli(['--smoke-audio',settings,output]);errors=list(self.root.glob('*audio-error.txt'))
  self.assertFalse(errors,'\n'.join(x.read_text(encoding='utf-8') for x in errors));result=json.loads(Path(str(output)+'.audio-test.json').read_text(encoding='utf-8'));self.assertTrue(result['success']);self.assertEqual(result['layoutChecks'],8)
if __name__=='__main__':
 result=unittest.main(argv=['test_audio_native.py',*f.EXTRA],exit=False).result
 (f.RUN/'audio-results.json').write_text(json.dumps(dict(tests=result.testsRun,failures=len(result.failures),errors=len(result.errors),success=result.wasSuccessful())),encoding='utf-8')
 raise SystemExit(0 if result.wasSuccessful() else 1)
