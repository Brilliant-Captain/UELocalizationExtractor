"""Single executable batch/font workflows; fixture files are never executed."""
import argparse,csv,hashlib,json,shutil,struct,subprocess,tempfile,unittest
from pathlib import Path
P=argparse.ArgumentParser();P.add_argument("--exe",required=True);P.add_argument("--artifacts",required=True);P.add_argument("--gui",action="store_true")
ARGS,EXTRA=P.parse_known_args();EXE=Path(ARGS.exe).resolve();ROOT=Path(__file__).resolve().parents[1];BASE=Path(ARGS.artifacts).resolve();BASE.mkdir(parents=True,exist_ok=True);RUN=Path(tempfile.mkdtemp(prefix="workflow-",dir=BASE))
def fs(s):
 if s.isascii():b=s.encode()+b"\0";return struct.pack("<i",len(b))+b
 b=s.encode("utf-16le")+b"\0\0";return struct.pack("<i",-len(b)//2)+b
def zen(text="Hello {0}"):
 body=bytes.fromhex("02000000ff01000000")+fs(text);header=bytearray(136);struct.pack_into("<I",header,4,136);struct.pack_into("<I",header,32,64)
 for index in (9,13,14):struct.pack_into("<I",header,index*4,136)
 struct.pack_into("<QQ",header,64,0,len(body));return bytes(header)+body
def font(marker=0):
 b=bytearray(100);struct.pack_into(">IHHHH",b,0,0x10000,4,64,2,0)
 for i,name in enumerate([b"head",b"cmap",b"maxp",b"name"]):struct.pack_into(">4sIII",b,12+16*i,name,0,76+4*i,4)
 b[99]=marker;return bytes(b)

def geometry_font(payload=None):
 data=font() if payload is None else payload
 # One face, one glyph; one closing linear edge with one x/y coordinate pair.
 geometry=struct.pack('<iii',1,0,1)+struct.pack('<iBiiiii',1,4,1,0,1,0,2)+struct.pack('<i',1)+b'\x19'+struct.pack('<ihh',2,10,20)
 return struct.pack('<i',len(data))+data+geometry
def pak(path,entries):
 data=b"";rows=[]
 for name,payload in entries:
  meta=struct.pack("<QQQI",len(data),len(payload),len(payload),0)+hashlib.sha1(payload).digest()+b"\0"+struct.pack("<I",0)
  data+=meta+payload;rows.append(fs(name)+meta)
 index=fs("../../../")+struct.pack("<I",len(rows))+b"".join(rows)
 path.write_bytes(data+index+struct.pack("<IIQQ",0x5a6f12e1,3,len(data),len(index))+hashlib.sha1(index).digest())
class WorkflowTests(unittest.TestCase):
 def setUp(self):
  self.root=RUN/self._testMethodName;self.root.mkdir();self.input=self.root/"input";self.input.mkdir();self.output=self.root/"output";self.counter=0
 def project(self,action,config):
  self.counter+=1;settings=self.root/("settings"+str(self.counter)+".json");settings.write_text(json.dumps(config,ensure_ascii=False),encoding="utf-8")
  p=subprocess.run([str(EXE),"--project",action,str(settings)],capture_output=True,text=True,encoding="utf-8",timeout=120)
  return p,json.loads(p.stdout) if p.stdout else None
 def config(self,source="Hello {0}",translation="你好 {0}",storage="Invariant FText"):
  data=zen();(self.input/"Game").mkdir(exist_ok=True);(self.input/"Game/One.uasset").write_bytes(data);csvfile=self.root/"translations.csv"
  with csvfile.open("w",encoding="utf-8-sig",newline="") as f:
   w=csv.DictWriter(f,fieldnames=["asset","offset","source","translation","storage","source_sha256"]);w.writeheader()
   w.writerow({"asset":"Game/One.uasset","offset":145,"source":source,"translation":translation,"storage":storage,"source_sha256":hashlib.sha256(data).hexdigest()})
   w.writerow({"asset":"Game/ignored.uasset","offset":1,"source":"blank","translation":"","storage":storage})
  return {"input":str(self.input),"csv":str(csvfile),"output":str(self.output),"package":"none","name":"Localization_P"}
 def test_batch_preflight_build_and_backup(self):
  config=self.config();before=(self.input/"Game/One.uasset").read_bytes()
  p,r=self.project("batchInspect",config);self.assertEqual(p.returncode,0,p.stderr);self.assertTrue(r["ready"]);self.assertEqual(r["skipped"],1);self.assertEqual(r["rows"],1)
  p,r=self.project("batchBuild",config);self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(r["edits"],1)
  self.assertEqual((self.output/"originals/Game/One.uasset").read_bytes(),before);self.assertEqual((self.input/"Game/One.uasset").read_bytes(),before)
  self.assertIn("你好 {0}".encode("utf-16le"),(self.output/"assets/Game/One.uasset").read_bytes())
 def test_csv_preserves_quoted_crlf(self):
  config=self.config();original='First, "quoted"\r\nSecond {0}'
  (self.input/"Game/One.uasset").write_bytes(zen(original))
  with Path(config["csv"]).open("w",encoding="utf-8-sig",newline="") as f:
   wr=csv.DictWriter(f,fieldnames=["asset","offset","source","translation","storage"]);wr.writeheader();wr.writerow({"asset":"Game/One.uasset","offset":145,"source":original,"translation":"第一行\r\n第二行 {0}","storage":"Invariant FText"})
  p,r=self.project("batchBuild",config);self.assertEqual(p.returncode,0,p.stderr);self.assertIn("第一行\r\n第二行 {0}".encode("utf-16le"),(self.output/"assets/Game/One.uasset").read_bytes())
 def test_auto_extract_plain_strings_to_hash_bound_rebuild(self):
  body=fs("Area Gate label")+fs("PropertyIdentifier")+bytes(16);header=bytearray(136);struct.pack_into("<I",header,4,136);struct.pack_into("<I",header,32,64)
  for i in (9,13,14):struct.pack_into("<I",header,i*4,136)
  struct.pack_into("<QQ",header,64,0,len(body));data=bytes(header)+body
  file=self.input/"Gate.uasset";file.write_bytes(data)
  extract=self.root/"worksheets";p,result=self.project("batchExtract",{"input":str(self.input),"output":str(extract)})
  self.assertEqual(p.returncode,0,p.stderr);self.assertGreaterEqual(result["ordinaryRecords"],2);self.assertEqual(result["limitedAssets"],[])
  with Path(result["csv"]).open(encoding="utf-8-sig",newline="") as f:reader=csv.DictReader(f);rows=list(reader);fields=reader.fieldnames
  row=next(r for r in rows if r["source"]=="Area Gate label");self.assertEqual(row["asset"],"Gate.uasset");self.assertEqual(int(row["offset"]),136);self.assertEqual(row["source_sha256"],hashlib.sha256(data).hexdigest());row["translation"]="区域入口"
  with Path(result["csv"]).open("w",encoding="utf-8-sig",newline="") as f:writer=csv.DictWriter(f,fieldnames=fields);writer.writeheader();writer.writerows(rows)
  p,report=self.project("batchBuild",{"input":str(self.input),"csv":result["csv"],"output":str(self.output),"package":"none","name":"Translation_P","reviewed":True})
  self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(report["edits"],1);self.assertIn("区域入口".encode("utf-16le"),(self.output/"assets/Gate.uasset").read_bytes());self.assertEqual(file.read_bytes(),data)
 @unittest.skipUnless(ARGS.gui,"GUI not selected")
 def test_gui_auto_extract_translate_rebuild(self):
  (self.input/"Fixture.uasset").write_bytes(zen("Automatic title"))
  settings=self.root/"gui.json";settings.write_text(json.dumps({"kind":"batch","autoExtract":True,"config":{"input":str(self.input),"extractOutput":str(self.root/"worksheets"),"output":str(self.output),"package":"none","reviewed":True}}),encoding="utf-8");self.smoke(settings)
 def test_large_csv_streaming_skips_blank_translations(self):
  config=self.config();path=Path(config["csv"])
  with path.open("a",encoding="utf-8",newline="") as f:
   line='unused.uasset,0,"'+('ordinary label '*700)+'",,Reviewed FString,\r\n'
   for _ in range(7000):f.write(line)
  self.assertGreater(path.stat().st_size,64*1024*1024)
  p,result=self.project("batchInspect",config);self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(result["rows"],1);self.assertEqual(result["skipped"],7001)
 def test_batch_wrong_source_and_placeholders(self):
  for source,translation in [("wrong {0}","你好{0}"),("Hello {0}","你好")]:
   p,r=self.project("batchInspect",self.config(source,translation));self.assertEqual(p.returncode,2);self.assertFalse(r["ready"]);self.assertTrue(r["errors"])
  self.assertFalse(self.output.exists())
 def test_batch_ordinary_strings_require_review(self):
  config=self.config(storage="Adjacent FString (review)")
  p,r=self.project("batchInspect",config);self.assertEqual(p.returncode,2)
  config["reviewed"]=True;p,r=self.project("batchInspect",config);self.assertEqual(p.returncode,0,p.stderr)
 def test_batch_hash_and_path_failures(self):
  config=self.config();path=Path(config["csv"]);s=path.read_text(encoding="utf-8-sig");path.write_text(s.replace("Game/One.uasset","../outside.uasset"),encoding="utf-8")
  p,r=self.project("batchInspect",config);self.assertEqual(p.returncode,2)
  config=self.config();(self.input/"Game/One.uasset").write_bytes(zen()+b"changed")
  p,r=self.project("batchInspect",config);self.assertEqual(p.returncode,2)
 def test_batch_existing_output_and_wrong_pack_mode(self):
  config=self.config();config["package"]="pak";p,r=self.project("batchInspect",config);self.assertEqual(p.returncode,2)
  config["package"]="none";self.output.mkdir();(self.output/"keep").write_text("keep")
  p,r=self.project("batchBuild",config);self.assertEqual(p.returncode,1);self.assertEqual((self.output/"keep").read_text(),"keep")
 def fonts(self):
  for name in ["Game/Fonts/A.ufont","Game/Fonts/Nested/A.ufont","Engine/Fonts/B.UFONT"]:
   p=self.input/name;p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(font())
  return {"input":str(self.input),"output":str(self.root/"workspace.fonts")}
 def test_font_collect_preserves_paths_and_originals(self):
  config=self.fonts();p,r=self.project("fontCollect",config);self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(len(r["fonts"]),3)
  project=Path(config["output"]);self.assertTrue(all((project/"originals"/f["path"]).read_bytes()==font() for f in r["fonts"]))
  p,r=self.project("fontRead",{"input":str(project)});self.assertEqual(p.returncode,0,p.stderr)
 def test_font_batch_replace_and_verified_pak(self):
  config=self.fonts();p,r=self.project("fontCollect",config);self.assertEqual(p.returncode,0,p.stderr)
  replacement=self.root/"chosen.ttf";replacement.write_bytes(font(42))
  p,r=self.project("fontReplace",{"input":config["output"],"output":str(self.output),"replacement":str(replacement),"pack":True});self.assertEqual(p.returncode,0,p.stderr)
  self.assertEqual(r["fonts"],3);self.assertTrue(r["originalNamesPreserved"]);self.assertTrue(Path(r["package"]).exists())
  originals=Path(config["output"])/"originals";names={p.relative_to(originals) for p in originals.rglob("*") if p.is_file()};actual={p.relative_to(self.output/"files") for p in (self.output/"files").rglob("*") if p.is_file()}
  self.assertEqual(names,actual);self.assertTrue(all((self.output/"files"/p).read_bytes()==font(42) for p in names));self.assertTrue(all((originals/p).read_bytes()==font() for p in names))
 def test_ue_ufont_envelope_rebuilt(self):
  wrapped=struct.pack("<I",len(font()))+font()+bytes(4);p=self.input/"Game/Fonts/Wrapped.ufont";p.parent.mkdir(parents=True);p.write_bytes(wrapped)
  project=self.root/"workspace.fonts";proc,r=self.project("fontCollect",{"input":str(self.input),"output":str(project)});self.assertEqual(proc.returncode,0,proc.stderr);self.assertTrue(r["fonts"][0]["supported"]);self.assertIn("UE-UFONT",r["fonts"][0]["format"])
  replacement=self.root/"New.ttf";replacement.write_bytes(font(55))
  proc,r=self.project("fontReplace",{"input":str(project),"output":str(self.output),"replacement":str(replacement),"pack":True});self.assertEqual(proc.returncode,0,proc.stderr)
  actual=(self.output/"files/Game/Fonts/Wrapped.ufont").read_bytes();self.assertEqual(struct.unpack_from("<I",actual)[0],len(font(55)));self.assertEqual(actual[4:-4],font(55));self.assertEqual(actual[-4:],bytes(4))
  self.assertEqual(p.read_bytes(),wrapped)
 def test_ufont_geometry_and_stale_manifest_are_supported(self):
  original=geometry_font();path=self.input/'Game/Fonts/Geometry.ufont';path.parent.mkdir(parents=True);path.write_bytes(original)
  project=self.root/'fonts';p,r=self.project('fontCollect',{'input':str(self.input),'output':str(project)});self.assertEqual(p.returncode,0,p.stderr);self.assertTrue(r['fonts'][0]['supported'])
  manifest=project/'fonts.json';saved=json.loads(manifest.read_text(encoding='utf-8-sig'));saved['fonts'][0].update(supported=False,format='Unsupported or wrapped font data');manifest.write_text(json.dumps(saved));manifest_before=manifest.read_bytes()
  p,r=self.project('fontRead',{'input':str(project)});self.assertEqual(p.returncode,0,p.stderr);self.assertTrue(r['fonts'][0]['supported']);self.assertEqual(manifest.read_bytes(),manifest_before)
  replacement=self.root/'new.ttf';replacement.write_bytes(font(66))
  p,r=self.project('fontReplace',{'input':str(project),'output':str(self.output),'replacement':str(replacement),'pack':True});self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(r['geometryCachesCleared'],1)
  expected=struct.pack('<i',100)+font(66)+bytes(4)
  self.assertEqual((self.output/'files/Game/Fonts/Geometry.ufont').read_bytes(),expected)
  self.assertEqual((project/'originals/Game/Fonts/Geometry.ufont').read_bytes(),original);self.assertEqual(manifest.read_bytes(),manifest_before)
  unpacked=self.root/'unpacked';p=subprocess.run([str(EXE),'--unpack',r['package'],str(unpacked),'--mode','pak'],capture_output=True,text=True,encoding='utf-8',timeout=120);self.assertEqual(p.returncode,0,p.stderr)
  self.assertEqual((unpacked/'Game/Fonts/Geometry.ufont').read_bytes(),expected)
 def test_ufont_geometry_input_and_noop_preserve_cache(self):
  original=geometry_font();path=self.input/'Game/Fonts/Geometry.ufont';path.parent.mkdir(parents=True);path.write_bytes(original)
  project=self.root/'fonts';p,r=self.project('fontCollect',{'input':str(self.input),'output':str(project)});self.assertEqual(p.returncode,0,p.stderr)
  replacement=self.root/'replacement.ufont';replacement.write_bytes(original)
  p,r=self.project('fontReplace',{'input':str(project),'output':str(self.output),'replacement':str(replacement),'pack':False});self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(r['geometryCachesCleared'],0)
  self.assertEqual((self.output/'files/Game/Fonts/Geometry.ufont').read_bytes(),original)
  replacement.write_bytes(geometry_font(font(77)))
  output=self.root/'second';p,r=self.project('fontReplace',{'input':str(project),'output':str(output),'replacement':str(replacement),'pack':False});self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(r['geometryCachesCleared'],1)
  self.assertEqual((output/'files/Game/Fonts/Geometry.ufont').read_bytes(),struct.pack('<i',100)+font(77)+bytes(4))
 def test_ufont_invalid_geometry_blocks_forged_supported_flag(self):
  original=geometry_font();mutations={'truncated':original[:-1],'trailing':original+b'x','empty_trailing':struct.pack('<i',100)+font()+bytes(4)+b'unknown'}
  for name,at,value in [('faces',104,-1),('face_boolean',108,2),('glyph_count',112,0x7fffffff),('contour_count',121,-1),('contour_start',125,2),('coordinate_length',137,3)]:
   b=bytearray(original);struct.pack_into('<i',b,at,value);mutations[name]=bytes(b)
  b=bytearray(original);b[120]=3;mutations['flags']=bytes(b)
  b=bytearray(original);struct.pack_into('>I',b,24,100);mutations['font_table_escapes_payload']=bytes(b)
  for name,data in mutations.items():
   with self.subTest(name=name):
    source=self.root/name;source.mkdir();path=source/'Game/Fonts/Invalid.ufont';path.parent.mkdir(parents=True);path.write_bytes(data)
    project=self.root/(name+'.fonts');p,r=self.project('fontCollect',{'input':str(source),'output':str(project)});self.assertEqual(p.returncode,0,p.stderr);self.assertFalse(r['fonts'][0]['supported'])
    manifest=project/'fonts.json';saved=json.loads(manifest.read_text(encoding='utf-8-sig'));saved['fonts'][0]['supported']=True;manifest.write_text(json.dumps(saved))
    replacement=self.root/'new.ttf';replacement.write_bytes(font(1));output=self.root/(name+'-output')
    p,r=self.project('fontReplace',{'input':str(project),'output':str(output),'replacement':str(replacement),'pack':False});self.assertEqual(p.returncode,1);self.assertIn('Invalid.ufont',p.stderr);self.assertFalse(output.exists());self.assertEqual(path.read_bytes(),data)
 def test_ufont_multiple_geometry_faces(self):
  one=geometry_font()[108:];data=struct.pack('<i',100)+font()+struct.pack('<i',2)+one+one
  path=self.input/'Game/Fonts/Multiple.ufont';path.parent.mkdir(parents=True);path.write_bytes(data)
  p,r=self.project('fontCollect',{'input':str(self.input),'output':str(self.output)});self.assertEqual(p.returncode,0,p.stderr);self.assertTrue(r['fonts'][0]['supported'])
 def test_font_invalid_ttc_and_tampered_original(self):
  config=self.fonts();p,r=self.project("fontCollect",config);self.assertEqual(p.returncode,0,p.stderr)
  replacement=self.root/"collection.ttf";replacement.write_bytes(b"ttcf"+bytes(96))
  p,r=self.project("fontReplace",{"input":config["output"],"output":str(self.output),"replacement":str(replacement)});self.assertEqual(p.returncode,1);self.assertIn("TTC",p.stderr);self.assertFalse(self.output.exists())
  replacement.write_bytes(font());(Path(config["output"])/"originals/Game/Fonts/A.ufont").write_bytes(font(3))
  p,r=self.project("fontRead",{"input":config["output"]});self.assertEqual(p.returncode,1)
 def test_unpack_automatically_collects_ufont_outside_output(self):
  archive=self.input/"archive.pak";pak(archive,[("Game/Fonts/MyOriginal.ufont",font()),("Game/Config/test.ini",b"[Game]")])
  p=subprocess.run([str(EXE),"--unpack",str(archive),str(self.output)],capture_output=True,text=True,encoding="utf-8",timeout=120);self.assertEqual(p.returncode,0,p.stderr);report=json.loads(p.stdout)
  self.assertEqual(report["fontCount"],1);fonts=Path(report["fontProject"]);self.assertEqual(fonts.parent,self.output.parent);self.assertFalse(fonts.is_relative_to(self.output));self.assertEqual((fonts/"originals/Game/Fonts/MyOriginal.ufont").read_bytes(),font())
 def test_unpack_existing_font_workspace_preserved(self):
  archive=self.input/"archive.pak";pak(archive,[("Game/Fonts/A.ufont",font())]);fonts=Path(str(self.output)+".fonts");fonts.mkdir();(fonts/"keep").write_text("original")
  p=subprocess.run([str(EXE),"--unpack",str(archive),str(self.output)],capture_output=True,timeout=90);self.assertNotEqual(p.returncode,0);self.assertEqual((fonts/"keep").read_text(),"original");self.assertFalse(self.output.exists())
 @unittest.skipUnless(ARGS.gui,"GUI not selected")
 def test_gui_batch_preflight_and_build(self):
  config=self.config();settings=self.root/"gui.json";settings.write_text(json.dumps({"kind":"batch","config":config}),encoding="utf-8");self.smoke(settings)
 @unittest.skipUnless(ARGS.gui,"GUI not selected")
 def test_gui_font_replace_and_language(self):
  config=self.fonts();p,r=self.project("fontCollect",config);self.assertEqual(p.returncode,0,p.stderr);replacement=self.root/"selected.ttf";replacement.write_bytes(font(34))
  settings=self.root/"gui.json";settings.write_text(json.dumps({"kind":"font","config":{"input":config["output"],"output":str(self.output),"replacement":str(replacement),"pack":True}}),encoding="utf-8");self.smoke(settings)
 @unittest.skipUnless(ARGS.gui,"GUI not selected")
 def test_gui_batch_cancel_preflight(self):
  config=self.config()
  with Path(config["csv"]).open("w",encoding="utf-8-sig",newline="") as f:
   wr=csv.DictWriter(f,fieldnames=["asset","offset","source","translation","storage"]);wr.writeheader()
   for i in range(60):
    name="Game/Copy"+str(i)+".uasset";(self.input/name).write_bytes(zen());wr.writerow({"asset":name,"offset":145,"source":"Hello {0}","translation":"你好 {0}","storage":"Invariant FText"})
  settings=self.root/"gui.json";settings.write_text(json.dumps({"kind":"batch","cancel":True,"config":config}),encoding="utf-8");self.smoke(settings);self.assertFalse(self.output.exists())
 @unittest.skipUnless(ARGS.gui,"GUI not selected")
 def test_gui_batch_mode_requirements(self):
  settings=self.root/"modes.json";settings.write_text(json.dumps({"kind":"batch","modeChecks":True,"config":{}}),encoding="utf-8");self.smoke(settings)
 def test_mapping_discovery_requires_engine(self):
  p,r=self.project("batchExtract",{"textMode":"display-map","input":str(self.input),"output":str(self.output)});self.assertNotEqual(p.returncode,0);self.assertFalse(self.output.exists());self.assertTrue("引擎版本" in p.stderr or "engine version" in p.stderr)
 def smoke(self,settings):
  record=self.root/"smoke";p=subprocess.run([str(EXE),"--smoke-project",str(settings),str(record)],capture_output=True,timeout=90)
  error=Path(str(record)+".project-error.txt");self.assertEqual(p.returncode,0,error.read_text(encoding="utf-8-sig") if error.exists() else p.stderr)
if __name__=="__main__":
 print("ARTIFACTS="+str(RUN),flush=True);suite=unittest.defaultTestLoader.loadTestsFromNames(EXTRA,WorkflowTests) if EXTRA else unittest.defaultTestLoader.loadTestsFromTestCase(WorkflowTests);result=unittest.TextTestRunner(verbosity=2).run(suite)
 (RUN/"results.json").write_text(json.dumps({"tests":result.testsRun,"failures":len(result.failures),"errors":len(result.errors),"skipped":len(result.skipped),"success":result.wasSuccessful()},indent=2))
 raise SystemExit(0 if result.wasSuccessful() else 1)

