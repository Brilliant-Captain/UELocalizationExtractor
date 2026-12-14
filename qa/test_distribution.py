"""User-facing distribution checks: title layout, portable ZIP and source launcher."""
import argparse,hashlib,json,os,shutil,subprocess,tempfile,time,unittest,zipfile
from pathlib import Path
P=argparse.ArgumentParser();P.add_argument("--exe",required=True);P.add_argument("--artifacts",required=True);P.add_argument("--gui",action="store_true")
ARGS,EXTRA=P.parse_known_args();ROOT=Path(__file__).resolve().parents[1];EXE=Path(ARGS.exe).resolve()
BASE=Path(ARGS.artifacts).resolve();BASE.mkdir(parents=True,exist_ok=True);RUN=Path(tempfile.mkdtemp(prefix="distribution-",dir=BASE));VERSION=(ROOT/"VERSION").read_text().strip()
class DistributionTests(unittest.TestCase):
 def setUp(self):
  self.root=RUN/self._testMethodName;self.root.mkdir()
 def source(self):
  root=self.root/"source folder 中文";(root/"tools").mkdir(parents=True);shutil.copy2(ROOT/"启动.cmd",root/"启动.cmd");shutil.copy2(ROOT/"tools/launch.ps1",root/"tools/launch.ps1");shutil.copy2(ROOT/"VERSION",root/"VERSION");return root
 def launch(self,root,*args,cmd=False):
  prefix=["cmd.exe","/d","/c",str(root/"启动.cmd")] if cmd else ["powershell.exe","-NoProfile","-ExecutionPolicy","Bypass","-File",str(root/"tools/launch.ps1")]
  return subprocess.run([*prefix,*map(str,args)],input="\n",capture_output=True,text=True,encoding="utf-8",errors="replace",timeout=60)
 def test_source_without_binary_explains_download(self):
  root=self.source();p=self.launch(root,"-ResolveOnly","-NoDownload","-CacheRoot",self.root/"cache")
  self.assertNotEqual(p.returncode,0);self.assertIn("releases/tag/v"+VERSION,p.stdout+p.stderr)
 def test_source_cache_is_verified_before_launch(self):
  root=self.source();cache=self.root/"cache"/VERSION;cache.mkdir(parents=True)
  target=cache/EXE.name;target.write_bytes(b"test executable bytes");hash=hashlib.sha256(target.read_bytes()).hexdigest();(cache/"SHA256SUMS.txt").write_text(hash+"  "+EXE.name+"\n")
  p=self.launch(root,"-ResolveOnly","-NoDownload","-CacheRoot",cache.parent);self.assertEqual(p.returncode,0,p.stderr);self.assertIn(str(target),p.stdout)
  target.write_bytes(b"tampered")
  p=self.launch(root,"-ResolveOnly","-NoDownload","-CacheRoot",cache.parent);self.assertNotEqual(p.returncode,0);self.assertIn("checksum",p.stderr.lower())
 def test_portable_zip_contains_launchable_executable(self):
  sys_path=str(ROOT/"tools");import sys;sys.path.insert(0,sys_path);import package_release
  archive=package_release.package(EXE,self.root/"packages")
  checksums={line.split(None,1)[1].strip():line.split(None,1)[0] for line in (archive.parent/'SHA256SUMS.txt').read_text().splitlines()}
  self.assertEqual(set(checksums),{EXE.name,archive.name})
  self.assertEqual(checksums[archive.name],hashlib.sha256(archive.read_bytes()).hexdigest())
  self.assertEqual(checksums[EXE.name],hashlib.sha256(EXE.read_bytes()).hexdigest())
  folder=self.root/"解压运行 with spaces";folder.mkdir()
  with zipfile.ZipFile(archive) as z:z.extractall(folder)
  self.assertEqual(hashlib.sha256((folder/EXE.name).read_bytes()).hexdigest(),hashlib.sha256(EXE.read_bytes()).hexdigest())
  p=self.launch(folder,"-ResolveOnly","-NoDownload",cmd=True);self.assertEqual(p.returncode,0,p.stderr);self.assertIn(str(folder/EXE.name),p.stdout)
  # Exercise the extracted binary from the downloaded-package layout.
  settings=self.root/"font-settings.json";empty=self.root/"empty";empty.mkdir()
  settings.write_text(json.dumps({"input":str(empty),"output":str(self.root/"font-output")}))
  p=subprocess.run([str(folder/EXE.name),"--project","fontCollect",str(settings)],capture_output=True,text=True,encoding="utf-8",timeout=60);self.assertEqual(p.returncode,0,p.stderr)
 @unittest.skipUnless(ARGS.gui,"GUI not selected")
 def test_long_product_titles_at_supported_sizes_and_zoom(self):
  output=self.root/"layout";p=subprocess.run([str(EXE),"--smoke-layout",str(self.root),str(output)],capture_output=True,timeout=80)
  error=Path(str(output)+".layout-error.txt")
  self.assertEqual(p.returncode,0,error.read_text(encoding="utf-8-sig") if error.exists() else p.stderr)
  state=json.loads(Path(str(output)+".layout-test.json").read_text(encoding="utf-8-sig"));self.assertTrue(state["success"]);self.assertEqual(state["checks"],2*2*2*10);self.assertEqual(len(state["snapshots"]),state["checks"])
 def test_public_markdown_has_no_private_workflow_notes(self):
  files=[ROOT/"README.md",ROOT/"README.en.md",ROOT/"docs/CHANGELOG.md",ROOT/"docs/guide.zh-CN.md",ROOT/"docs/guide.en.md",ROOT/"third_party/retoc/WORKBENCH-CHANGES.md"]
  for file in files:
   text=file.read_text(encoding="utf-8")
   for phrase in ["private development archive","requested 1.9","此前实验","私人归档","旧资料与已验证工程","GitHub publishing after login","452 historical"]:
    self.assertNotIn(phrase,text,str(file))
if __name__=="__main__":
 print("ARTIFACTS="+str(RUN),flush=True)
 suite=unittest.defaultTestLoader.loadTestsFromNames(EXTRA,DistributionTests) if EXTRA else unittest.defaultTestLoader.loadTestsFromTestCase(DistributionTests)
 result=unittest.TextTestRunner(verbosity=2).run(suite)
 (RUN/"results.json").write_text(json.dumps({"tests":result.testsRun,"failures":len(result.failures),"errors":len(result.errors),"skipped":len(result.skipped),"success":result.wasSuccessful()},indent=2))
 raise SystemExit(0 if result.wasSuccessful() else 1)

