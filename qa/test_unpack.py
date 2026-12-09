"""Public single-EXE black-box unpack regressions using upstream UnrealPak fixtures."""
import argparse,base64,hashlib,json,shutil,struct,subprocess,tempfile,unittest
from pathlib import Path
P=argparse.ArgumentParser();P.add_argument("--exe",required=True);P.add_argument("--artifacts",required=True);P.add_argument("--gui",action="store_true")
ARGS,EXTRA=P.parse_known_args();EXE=Path(ARGS.exe).resolve();ROOT=Path(__file__).resolve().parents[1]
BASE=Path(ARGS.artifacts).resolve();BASE.mkdir(parents=True,exist_ok=True);RUN=Path(tempfile.mkdtemp(prefix="unpack-",dir=BASE))
PACKS=ROOT/"third_party/repak/repak/tests/packs";EXPECTED=PACKS.parent/"pack/root"
KEY=base64.b64decode("lNJbw660IOC+kU7cnVQ1oeqrXyhk4J6UAZrCBbcnp94=").hex()
def fstring(s):
 b=s.encode()+b"\0";return struct.pack("<i",len(b))+b
def make_pak(path,entry="Fixture/hello.txt",payload=b"Hello from PAK"):
 # UE PAK v3, uncompressed, independently constructed.
 meta=struct.pack("<QQQI",0,len(payload),len(payload),0)+hashlib.sha1(payload).digest()+b"\0"+struct.pack("<I",0)
 data=meta+payload;index=fstring("../../../")+struct.pack("<I",1)+fstring(entry)+meta
 path.write_bytes(data+index+struct.pack("<IIQQ",0x5a6f12e1,3,len(data),len(index))+hashlib.sha1(index).digest())
def toc(path,encrypted=False,partitions=1):
 b=bytearray(144);b[:16]=b"-==--==--==--==-";b[16]=8;struct.pack_into("<I",b,20,144);struct.pack_into("<I",b,52,partitions);b[80]=2 if encrypted else 0;path.write_bytes(b)
class UnpackTests(unittest.TestCase):
 def setUp(self):
  self.root=RUN/self._testMethodName;self.root.mkdir();self.output=self.root/"output"
 def call(self,*args,key=None,exe=EXE):
  return subprocess.run([str(exe),*map(str,args)],input=None if key is None else key+"\n",capture_output=True,text=True,encoding="utf-8",timeout=90)
 def inspect(self,path,**kwargs):
  p=self.call("--inspect-containers",path,**kwargs);return p,json.loads(p.stdout) if p.stdout else None
 def test_pak_matrix(self):
  results=[]
  for pak in sorted(PACKS.glob("*.pak")):
   with self.subTest(pak=pak.name):
    p,report=self.inspect(pak);self.assertEqual(p.returncode,0,p.stderr+str(report));self.assertTrue(report["ready"])
    encrypted="encrypt" in pak.stem;self.assertEqual(report["needsAes"],encrypted)
    output=self.root/pak.stem
    p=self.call("--unpack",pak,output,"--aes-stdin",key=KEY if encrypted else "")
    self.assertEqual(p.returncode,0,p.stderr)
    files={f.relative_to(output).as_posix():f.read_bytes() for f in output.rglob("*") if f.is_file() and f.name!="unpack-report.json"}
    expected={"mount/point/root/"+f.relative_to(EXPECTED).as_posix():f.read_bytes() for f in EXPECTED.rglob("*") if f.is_file()}
    self.assertEqual(files,expected);results.append(pak.name)
  (self.root/"matrix.json").write_text(json.dumps(results,indent=2))
 def test_missing_aes_blocks_output(self):
  p=self.call("--unpack",PACKS/"pack_v11_encryptindex.pak",self.output)
  self.assertNotEqual(p.returncode,0);self.assertIn("AES",p.stderr);self.assertFalse(self.output.exists());self.assertEqual(list(self.root.glob(".*.unpack-*")),[])
 def test_wrong_aes_rejected(self):
  for pak in ["pack_v11_encryptindex.pak","pack_v11_compress_encrypt.pak"]:
   with self.subTest(pak=pak):
    p=self.call("--unpack",PACKS/pak,self.output,"--aes-stdin",key="01"*32)
    self.assertNotEqual(p.returncode,0);self.assertFalse(self.output.exists());self.assertNotIn("01"*32,p.stderr+p.stdout)
 def test_invalid_aes_format(self):
  p=self.call("--unpack",PACKS/"pack_v11_encrypt.pak",self.output,"--aes-stdin",key="not-a-key")
  self.assertNotEqual(p.returncode,0);self.assertFalse(self.output.exists())
 def test_plain_pak_and_output_protection(self):
  source=self.root/"input";source.mkdir();pak=source/"fixture.pak";make_pak(pak)
  p=self.call("--unpack",pak,self.output);self.assertEqual(p.returncode,0,p.stderr);self.assertEqual((self.output/"Fixture/hello.txt").read_bytes(),b"Hello from PAK")
  before=(self.output/"Fixture/hello.txt").read_bytes();p=self.call("--unpack",pak,self.output);self.assertNotEqual(p.returncode,0);self.assertEqual((self.output/"Fixture/hello.txt").read_bytes(),before)
  p=self.call("--unpack",pak,source/"out");self.assertNotEqual(p.returncode,0);self.assertFalse((source/"out").exists())
 def test_directory_traversal(self):
  source=self.root/"input";source.mkdir()
  for i,name in enumerate(["Fixture/../../escaped.txt","Fixture/file:stream","Fixture/CON.txt"]):
   pak=source/("bad"+str(i)+".pak");make_pak(pak,name)
   p=self.call("--unpack",pak,self.output);self.assertNotEqual(p.returncode,0);self.assertFalse(self.output.exists())
  self.assertFalse((self.root/"escaped.txt").exists())
 def test_truncated_and_empty_input(self):
  source=self.root/"input";source.mkdir();p,d=self.inspect(source);self.assertNotEqual(p.returncode,0);self.assertFalse(d["ready"])
  pak=source/"broken.pak";pak.write_bytes(b"broken");p,d=self.inspect(pak);self.assertNotEqual(p.returncode,0);self.assertFalse(d["ready"])
 def test_iostore_encryption_and_partitions(self):
  source=self.root/"input";source.mkdir();toc(source/"game.utoc",True,2);(source/"game.ucas").write_bytes(b"")
  p,d=self.inspect(source/"game.ucas");self.assertNotEqual(p.returncode,0);self.assertTrue(d["needsAes"]);self.assertIn("game_s1.ucas"," ".join(d["errors"]))
  (source/"game_s1.ucas").write_bytes(b"");p,d=self.inspect(source/"game_s1.ucas");self.assertEqual(p.returncode,0,p.stderr);self.assertTrue(d["needsAes"])
  p=self.call("--unpack",source,self.output);self.assertNotEqual(p.returncode,0);self.assertIn("AES",p.stderr);self.assertFalse(self.output.exists())
 def test_encrypted_iostore_second_partition_and_guid(self):
  source=ROOT/"qa/fixtures/iostore-encrypted-partitioned"
  p,d=self.inspect(source);self.assertEqual(p.returncode,0,p.stderr);self.assertTrue(d["needsAes"]);self.assertEqual(d["containers"][0]["partitions"],2);self.assertNotEqual(d["containers"][0]["keyGuid"],"0"*32)
  p=self.call("--unpack",source,self.output,"--aes-stdin",key="01"*32);self.assertNotEqual(p.returncode,0);self.assertFalse(self.output.exists())
  p=self.call("--unpack",source,self.output,"--aes-stdin",key=bytes(range(32)).hex());self.assertEqual(p.returncode,0,p.stderr);self.assertEqual((self.output/"scriptobjects.bin").read_bytes(),bytes(8))
 def test_numeric_patch_priority(self):
  source=self.root/"input";source.mkdir()
  for name,value in [("game.pak",b"base"),("game_2_P.pak",b"two"),("game_10_P.pak",b"ten")]:make_pak(source/name,payload=value)
  p=self.call("--unpack",source,self.output);self.assertEqual(p.returncode,0,p.stderr);self.assertEqual((self.output/"Fixture/hello.txt").read_bytes(),b"ten")
 def test_missing_utoc(self):
  p=self.root/"input.ucas";p.write_bytes(b"abc");r=self.call("--inspect-containers",p);self.assertNotEqual(r.returncode,0);self.assertIn("UTOC",r.stderr)
 def test_auto_scope_and_single_pak_override(self):
  source=self.root/"input";source.mkdir();pak=source/"game.pak";make_pak(pak);toc(source/"game.utoc");(source/"game.ucas").write_bytes(b"")
  p,d=self.inspect(pak);self.assertEqual(len(d["containers"]),2);self.assertEqual(d["mode"],"directory")
  p=self.call("--inspect-containers",pak,"--mode","pak");self.assertEqual(len(json.loads(p.stdout)["containers"]),1)
 def test_single_exe_isolated_unpack(self):
  isolated=self.root/"isolated";isolated.mkdir();exe=isolated/EXE.name;shutil.copy2(EXE,exe)
  source=self.root/"input";source.mkdir();pak=source/"input.pak";make_pak(pak)
  p=self.call("--unpack",pak,self.output,exe=exe);self.assertEqual(p.returncode,0,p.stderr);self.assertEqual([f.name for f in isolated.iterdir()],[exe.name])
 @unittest.skipUnless(ARGS.gui,"GUI not selected")
 def test_gui_aes_gate_and_bilingual_unpack(self):
  p=self.call("--smoke-unpack",PACKS/"pack_v11_encrypt_encryptindex.pak",self.output)
  error=Path(str(self.output)+".unpack-error.txt")
  self.assertEqual(p.returncode,0,error.read_text(encoding="utf-8-sig") if error.exists() else p.stderr)
  report=json.loads(Path(str(self.output)+".unpack-test.json").read_text(encoding="utf-8-sig"));self.assertTrue(report["success"])
  for f in EXPECTED.rglob("*"):
   if f.is_file():self.assertEqual((self.output/"mount/point/root"/f.relative_to(EXPECTED)).read_bytes(),f.read_bytes())
 @unittest.skipUnless(ARGS.gui,"GUI not selected")
 def test_gui_cancel_cleanup(self):
  source=self.root/"input";source.mkdir()
  for i in range(100):shutil.copy2(PACKS/"pack_v11_compress.pak",source/("part"+str(i)+".pak"))
  p=self.call("--smoke-unpack-cancel",source,self.output);error=Path(str(self.output)+".unpack-error.txt")
  self.assertEqual(p.returncode,0,error.read_text(encoding="utf-8-sig") if error.exists() else p.stderr)
  self.assertFalse(self.output.exists());self.assertEqual(list(self.root.glob(".*.unpack-*")),[])
if __name__=="__main__":
 print("ARTIFACTS="+str(RUN),flush=True)
 suite=unittest.defaultTestLoader.loadTestsFromNames(EXTRA,UnpackTests) if EXTRA else unittest.defaultTestLoader.loadTestsFromTestCase(UnpackTests)
 result=unittest.TextTestRunner(verbosity=2).run(suite)
 (RUN/"results.json").write_text(json.dumps({"tests":result.testsRun,"failures":len(result.failures),"errors":len(result.errors),"skipped":len(result.skipped),"success":result.wasSuccessful()},indent=2))
 raise SystemExit(0 if result.wasSuccessful() else 1)
