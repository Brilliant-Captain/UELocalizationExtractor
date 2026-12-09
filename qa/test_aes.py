"""AES scanner black-box tests. Fixtures are data files, never executed."""
import argparse,base64,hashlib,json,shutil,struct,subprocess,tempfile,unittest
from pathlib import Path
P=argparse.ArgumentParser();P.add_argument("--exe",required=True);P.add_argument("--artifacts",required=True);P.add_argument("--gui",action="store_true")
ARGS,EXTRA=P.parse_known_args();EXE=Path(ARGS.exe).resolve();ROOT=Path(__file__).resolve().parents[1]
BASE=Path(ARGS.artifacts).resolve();BASE.mkdir(parents=True,exist_ok=True);RUN=Path(tempfile.mkdtemp(prefix="aes-",dir=BASE))
KEY=base64.b64decode("lNJbw660IOC+kU7cnVQ1oeqrXyhk4J6UAZrCBbcnp94=")
PAK=ROOT/"third_party/repak/repak/tests/packs/pack_v11_encrypt_encryptindex.pak"
def instructions(key,mode=0):
 words=[key[i:i+4] for i in range(0,32,4)]
 normal=lambda i,word:b"\xc7\x40"+bytes([i*4])+word
 if mode==0:return b"".join(normal(i,w) for i,w in enumerate(words[:4]))+b"\x48\x83\xc0\x20"+b"".join(normal(i,w) for i,w in enumerate(words[4:],4))
 if mode==1:return b"\xc7\x00"+words[0]+b"".join(normal(i,w) for i,w in enumerate(words[1:],1))
 if mode==2:return b"".join(normal(i,w) for i,w in enumerate(words[:2]))+b"\x48\x8b\xd9\x90"+b"".join(normal(i,w) for i,w in enumerate(words[2:],2))
 return b"".join(normal(7-i,w) for i,w in enumerate(reversed(words[1:])))+b"\xc7\x00"+words[0]+b"\xc3"
def fixture(path,records=(),size=2048,tail=b""):
 b=bytearray(size);b[:2]=b"MZ";struct.pack_into("<I",b,60,0x80);b[0x80:0x84]=b"PE\0\0";struct.pack_into("<HH",b,0x84,0x8664,1);struct.pack_into("<H",b,0x94,240);struct.pack_into("<H",b,0x98,0x20b)
 for offset,key,mode in records:b[offset:offset+len(instructions(key,mode))]=instructions(key,mode)
 if tail:b[-len(tail):]=tail
 path.write_bytes(b);return path
class AesTests(unittest.TestCase):
 def setUp(self):
  self.root=RUN/self._testMethodName;self.root.mkdir();self.binary=self.root/"游戏程序.exe"
 def scan(self,*args,exe=EXE):
  p=subprocess.run([str(exe),"--scan-aes",str(self.binary),*map(str,args)],capture_output=True,text=True,encoding="utf-8",timeout=90)
  return p,json.loads(p.stdout) if p.returncode==0 else None
 def test_four_patterns_and_dedup(self):
  records=[(512+i*128,KEY,i) for i in range(4)];fixture(self.binary,records)
  p,r=self.scan();self.assertEqual(p.returncode,0,p.stderr)
  found=[c for c in r["candidates"] if c["key"]==KEY.hex().upper()];self.assertEqual(len(found),1)
  locations={(v["offset"],v["pattern"]) for v in found[0]["locations"]}
  self.assertTrue(all((o,1) in locations for o,k,m in records));self.assertEqual(found[0]["status"],"unverified")
 def test_chunk_boundary_and_truncated_tail(self):
  offset=1024*1024-25;fixture(self.binary,[(offset,KEY,0)],1024*1024+200,tail=instructions(KEY,0)[:20])
  p,r=self.scan();self.assertEqual(p.returncode,0,p.stderr)
  c=next(c for c in r["candidates"] if c["key"]==KEY.hex().upper());self.assertEqual(c["occurrences"],1);self.assertEqual(c["locations"][0]["offset"],offset)
 def test_low_entropy_and_known_constants_filtered(self):
  constant=bytes.fromhex("67E6096A85AE67BB72F36E3C3AF54FA57F520E518C68059BABD9831F19CDE05B")
  fixture(self.binary,[(512,bytes(32),0),(640,constant,1)])
  p,r=self.scan();self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(r["candidates"],[])
 def test_invalid_binary_rejected(self):
  for data in [b"bad",b"\0"*1024]:
   self.binary.write_bytes(data);p,r=self.scan();self.assertNotEqual(p.returncode,0)
  fixture(self.binary);b=bytearray(self.binary.read_bytes());struct.pack_into("<H",b,0x84,0x14c);self.binary.write_bytes(b);p,r=self.scan();self.assertNotEqual(p.returncode,0)
 def test_candidate_limit_is_explicit(self):
  records=[(512+i*128,hashlib.sha256(str(i).encode()).digest(),0) for i in range(300)];fixture(self.binary,records,512+300*128)
  p,r=self.scan();self.assertEqual(p.returncode,0,p.stderr);self.assertTrue(r["truncated"]);self.assertEqual(len(r["candidates"]),256);self.assertLess(r["bytesScanned"],r["bytes"])
 def test_validation_and_summary_omit_keys(self):
  other=hashlib.sha256(b"incorrect").digest();fixture(self.binary,[(512,KEY,0),(640,other,1)])
  p,r=self.scan("--containers",PAK);self.assertEqual(p.returncode,0,p.stderr)
  valid=next(c for c in r["candidates"] if c["key"]==KEY.hex().upper());self.assertEqual(valid["status"],"verified")
  wrong=next(c for c in r["candidates"] if c["key"]==other.hex().upper());self.assertEqual(wrong["status"],"rejected")
  p,r=self.scan("--containers",PAK,"--summary");self.assertEqual(p.returncode,0,p.stderr);self.assertTrue(all(c["key"]=="[omitted]" for c in r["candidates"]));self.assertNotIn(KEY.hex().upper(),p.stdout+p.stderr)
 def test_incomplete_container_keeps_unverified_candidates(self):
  fixture(self.binary,[(512,KEY,0)]);p,r=self.scan("--containers",self.root/"missing.pak");self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(r["candidates"][0]["status"],"unverified");self.assertTrue(r["validationNote"])
 def test_source_unchanged_and_single_exe(self):
  fixture(self.binary,[(512,KEY,0)]);before=hashlib.sha256(self.binary.read_bytes()).hexdigest();isolated=self.root/"isolated";isolated.mkdir();exe=isolated/EXE.name;shutil.copy2(EXE,exe)
  p,r=self.scan(exe=exe);self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(before,hashlib.sha256(self.binary.read_bytes()).hexdigest());self.assertEqual([p.name for p in isolated.iterdir()],[exe.name])
 @unittest.skipUnless(ARGS.gui,"GUI not selected")
 def test_gui_links_scan_apply_and_language(self):
  fixture(self.binary,[(512,KEY,0)]);out=self.root/"gui"
  p=subprocess.run([str(EXE),"--smoke-aes",str(self.binary),str(out),str(PAK)],capture_output=True,timeout=90)
  error=Path(str(out)+".aes-error.txt");self.assertEqual(p.returncode,0,error.read_text(encoding="utf-8-sig") if error.exists() else p.stderr)
  data=json.loads(Path(str(out)+".aes-test.json").read_text(encoding="utf-8-sig"));self.assertTrue(data["success"]);self.assertTrue(data["links"]);self.assertTrue(data["key_applied"])
 @unittest.skipUnless(ARGS.gui,"GUI not selected")
 def test_gui_cancel_scan(self):
  fixture(self.binary,[],size=1024)
  with self.binary.open("ab") as f:f.write(b"\xc7"*(8*1024*1024))
  out=self.root/"gui";p=subprocess.run([str(EXE),"--smoke-aes-cancel",str(self.binary),str(out)],capture_output=True,timeout=90)
  error=Path(str(out)+".aes-error.txt");self.assertEqual(p.returncode,0,error.read_text(encoding="utf-8-sig") if error.exists() else p.stderr)
if __name__=="__main__":
 print("ARTIFACTS="+str(RUN),flush=True)
 suite=unittest.defaultTestLoader.loadTestsFromNames(EXTRA,AesTests) if EXTRA else unittest.defaultTestLoader.loadTestsFromTestCase(AesTests)
 result=unittest.TextTestRunner(verbosity=2).run(suite)
 (RUN/"results.json").write_text(json.dumps({"tests":result.testsRun,"failures":len(result.failures),"errors":len(result.errors),"skipped":len(result.skipped),"success":result.wasSuccessful()},indent=2))
 raise SystemExit(0 if result.wasSuccessful() else 1)

