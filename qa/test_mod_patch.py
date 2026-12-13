"""Validate combined localization/font patches through shipped CLI and GUI."""
import argparse,hashlib,json,shutil,struct,subprocess,tempfile,unittest
from pathlib import Path
P=argparse.ArgumentParser();P.add_argument("--exe",required=True);P.add_argument("--artifacts",required=True);P.add_argument("--gui",action="store_true")
ARGS,EXTRA=P.parse_known_args();EXE=Path(ARGS.exe).resolve();BASE=Path(ARGS.artifacts).resolve();BASE.mkdir(parents=True,exist_ok=True)
RUN=Path(tempfile.mkdtemp(prefix="mod-patch-",dir=BASE))

def font(marker=0):
    data=bytearray(100);struct.pack_into(">IHHHH",data,0,0x10000,4,64,2,0)
    for i,name in enumerate([b"head",b"cmap",b"maxp",b"name"]):struct.pack_into(">4sIII",data,12+16*i,name,0,76+4*i,4)
    data[99]=marker;return bytes(data)
def fstring(text):
    data=text.encode("utf-16le")+b"\0\0";return struct.pack("<i",-len(data)//2)+data
def locres():
    return struct.pack("<I",1)+fstring("UI")+struct.pack("<I",1)+fstring("Greeting")+struct.pack("<I",0)+fstring("翻译完成 {0}")
def hashes(root):
    return {p.relative_to(root).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in root.rglob("*") if p.is_file()}

class ModPatchTests(unittest.TestCase):
    def setUp(self):
        self.root=RUN/self._testMethodName;self.root.mkdir();self.fonts=self.root/"已替换字体 output";self.files=self.fonts/"files"
        self.expected={"FixtureGame/Content/UI/Fonts/Original.ufont":font(41),"FixtureGame/Content/UI/Fonts/Nested/Original.ufont":struct.pack("<I",100)+font(42)+bytes(4),"Engine/Content/Slate/Fonts/Shared.UFONT":font(43)}
        for relative,data in self.expected.items():
            p=self.files/relative;p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(data)
        (self.fonts/"replacement.json").write_text('{"status":"complete"}');(self.fonts/"Fonts_P.pak").write_bytes(b"not part of new patch")
        self.locres=self.root/"翻译完成 renamed.locres";self.locres.write_bytes(locres());self.output=self.root/"MOD output";self.counter=0
        self.config={"fonts":str(self.fonts),"locres":str(self.locres),"output":str(self.output),"package":"pak","name":"LocalizationFonts_P"}
    def project(self,action,config=None):
        self.counter+=1;settings=self.root/f"settings-{self.counter}.json";settings.write_text(json.dumps(config or self.config),encoding="utf-8")
        before=hashes(self.fonts);original=self.locres.read_bytes()
        p=subprocess.run([str(EXE),"--project",action,str(settings)],capture_output=True,text=True,encoding="utf-8",timeout=120)
        self.assertEqual(hashes(self.fonts),before,"Source fonts modified");self.assertEqual(self.locres.read_bytes(),original,"Translated source modified")
        self.assertFalse(list(self.root.glob(".mod-patch-*")),"Staging workspace leaked")
        return p,json.loads(p.stdout) if p.stdout.strip() else None
    def inspect(self,**options):
        return self.project("modInspect",{**self.config,**options})
    def build(self,**options):
        p,r=self.project("modBuild",{**self.config,**options});self.assertEqual(p.returncode,0,p.stderr);self.assertTrue(r["readbackVerified"]);return r
    def roundtrip(self,result):
        package=next(Path(p["path"]) for p in result["packages"] if p["name"].endswith(".pak"))
        output=self.root/f"roundtrip-{self.counter}"
        p=subprocess.run([str(EXE),"--unpack",str(package),str(output)],capture_output=True,text=True,encoding="utf-8",timeout=120)
        self.assertEqual(p.returncode,0,p.stderr)
        actual={f.relative_to(output).as_posix():f.read_bytes() for f in output.rglob("*") if f.is_file() and f.relative_to(output).as_posix()!="unpack-report.json"}
        expected={**self.expected,result["locresTarget"]:self.locres.read_bytes()};self.assertEqual(actual,expected)
        for package in result["packages"]:self.assertEqual(hashlib.sha256(Path(package["path"]).read_bytes()).hexdigest(),package["sha256"])
    def test_detect_root_and_localization_destination(self):
        p,r=self.inspect();self.assertEqual(p.returncode,0,p.stderr);self.assertTrue(r["ready"]);self.assertEqual(r["gameRoot"],"FixtureGame")
        self.assertEqual(r["gameRoots"],["FixtureGame"]);self.assertEqual(r["fontCount"],3);self.assertEqual(r["locresTarget"],"FixtureGame/Content/Localization/Game/en/Game.locres")
        self.assertFalse(self.output.exists())
    def test_files_folder_as_input(self):
        p,r=self.inspect(fonts=str(self.files));self.assertEqual(p.returncode,0,p.stderr);self.assertEqual({f["path"] for f in r["files"] if f["kind"]=="font"},set(self.expected))
    def test_game_and_content_subfolders_recover_root(self):
        for folder in [self.files/"FixtureGame",self.files/"FixtureGame/Content"]:
            with self.subTest(folder=folder):
                p,r=self.inspect(fonts=str(folder));self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(r["gameRoot"],"FixtureGame");self.assertEqual(r["fontCount"],2)
                self.assertTrue(all(f["path"].startswith("FixtureGame/Content/") for f in r["files"]))
    def test_engine_only_requires_explicit_root(self):
        folder=self.root/"engine-only";p=folder/"Engine/Content/Slate/Fonts/Only.ufont";p.parent.mkdir(parents=True);p.write_bytes(font())
        p,r=self.inspect(fonts=str(folder));self.assertEqual(p.returncode,2);self.assertFalse(r["ready"])
        p,r=self.inspect(fonts=str(folder),gameRoot="MyGame");self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(r["locresTarget"],"MyGame/Content/Localization/Game/en/Game.locres")
    def test_ambiguous_root_requires_selection(self):
        other=self.files/"SecondGame/Content/Fonts/A.ufont";other.parent.mkdir(parents=True);other.write_bytes(font())
        p,r=self.inspect();self.assertEqual(p.returncode,2);self.assertEqual(r["gameRoots"],["FixtureGame","SecondGame"])
        p,r=self.inspect(gameRoot="FixtureGame");self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(r["fontCount"],4)
    def test_original_font_workspace_requires_replacement(self):
        project=self.root/"original.fonts";project.mkdir();(project/"fonts.json").write_text("{}");(project/"originals").mkdir()
        p,r=self.inspect(fonts=str(project));self.assertEqual(p.returncode,2);self.assertTrue(r["errors"])
    def test_content_only_replacement_requires_original_game_root(self):
        folder=self.root/"content-only";path=folder/"files/Content/Fonts/A.ufont";path.parent.mkdir(parents=True);path.write_bytes(font())
        for selected in [folder,folder/"files",folder/"files/Content"]:
            with self.subTest(selected=selected):
                p,r=self.inspect(fonts=str(selected));self.assertEqual(p.returncode,2)
                p,r=self.inspect(fonts=str(selected),gameRoot="OriginalGame");self.assertEqual(p.returncode,0,p.stderr)
                self.assertEqual(r["files"][0]["path"],"OriginalGame/Content/Fonts/A.ufont")
                self.assertEqual(r["locresTarget"],"OriginalGame/Content/Localization/Game/en/Game.locres")
    def test_missing_empty_and_invalid_inputs(self):
        empty=self.root/"empty";empty.mkdir();bad=self.root/"wrong.txt";bad.write_text("wrong")
        for options in [{"fonts":""},{"fonts":str(empty)},{"fonts":"","locres":"","assets":""},{"locres":str(bad)}]:
            with self.subTest(options=options):
                p,r=self.inspect(**options);self.assertEqual(p.returncode,2);self.assertFalse(r["ready"])
        self.locres.write_bytes(b"");p,r=self.inspect();self.assertEqual(p.returncode,2);self.assertFalse(self.output.exists())
    def test_font_only_patch_accepts_omitted_locres(self):
        p,r=self.inspect(locres="");self.assertEqual(p.returncode,0,p.stderr);self.assertTrue(r["ready"])
        self.assertEqual(r["locresTarget"],"");self.assertEqual(r["fontCount"],3)
        self.assertFalse(any(f["kind"]=="locres" for f in r["files"]))
    def test_invalid_font_is_reported(self):
        (self.files/"FixtureGame/Content/UI/Fonts/Original.ufont").write_bytes(b"ttcf"+bytes(96))
        p,r=self.inspect();self.assertEqual(p.returncode,2);self.assertTrue(r["errors"])
    def test_unsafe_paths_and_invalid_options(self):
        for options in [{"gameRoot":"../Other"},{"culture":"../en"},{"locresName":"../Game.locres"},{"locresName":"Game.csv"},{"name":"bad.pak"},{"name":"../bad_P"},{"package":"unknown"},{"version":"UE5_999"}]:
            with self.subTest(options=options):
                p,r=self.inspect(**options);self.assertEqual(p.returncode,2);self.assertFalse(r["ready"])
    def test_iostore_requires_version(self):
        p,r=self.inspect(package="iostore");self.assertEqual(p.returncode,2);self.assertFalse(r["ready"])
    def test_existing_and_overlapping_output_preserved(self):
        self.output.mkdir();keep=self.output/"keep";keep.write_bytes(b"existing")
        p,r=self.project("modBuild");self.assertNotEqual(p.returncode,0);self.assertEqual(keep.read_bytes(),b"existing")
        for output in [str(self.fonts/"inside"),str(self.root),str(self.files)]:
            p,r=self.inspect(output=output);self.assertEqual(p.returncode,2)
    def test_translation_only_patch(self):
        p,r=self.inspect(fonts="",gameRoot="TextOnlyGame")
        self.assertEqual(p.returncode,0,p.stderr);self.assertTrue(r["ready"]);self.assertEqual(r["fontCount"],0)
        self.assertEqual(r["locresTarget"],"TextOnlyGame/Content/Localization/Game/en/Game.locres")

    def test_pak_combines_fonts_and_renamed_translation_with_readback(self):
        r=self.build();self.assertEqual(r["fontCount"],3);self.assertEqual(r["fileCount"],4);self.assertEqual(len(r["packages"]),1)
        self.assertEqual(Path(r["packages"][0]["path"]).name,"LocalizationFonts_P.pak");self.roundtrip(r)
        self.assertEqual((self.output/"files"/r["locresTarget"]).read_bytes(),self.locres.read_bytes())
        self.assertTrue((self.output/"patch.json").is_file());self.assertTrue((self.output/"INSTALL.txt").is_file())
    def test_custom_language_and_translation_filename(self):
        r=self.build(culture="zh-Hans",locresName="Custom.locres")
        self.assertEqual(r["locresTarget"],"FixtureGame/Content/Localization/Game/zh-Hans/Custom.locres");self.roundtrip(r)
    def test_iostore_version_matrix_and_payload_readback(self):
        for version in ["UE4_25","UE4_27","UE5_3","UE5_6"]:
            with self.subTest(version=version):
                r=self.build(package="iostore",version=version,output=str(self.root/version))
                self.assertEqual({Path(p["path"]).suffix for p in r["packages"]},{".pak",".utoc",".ucas"})
                p=subprocess.run([str(EXE),"--inspect-containers",r["packageDirectory"]],capture_output=True,text=True,encoding="utf-8",timeout=90)
                self.assertEqual(p.returncode,0,p.stderr);report=json.loads(p.stdout);self.assertEqual(report["errors"],[])
                self.assertEqual({c["kind"] for c in report["containers"]},{"PAK","IoStore"});self.roundtrip(r)
    def test_build_rechecks_changed_translation(self):
        p,r=self.inspect();self.assertEqual(p.returncode,0,p.stderr)
        self.locres.write_bytes(locres()+b"new data");r=self.build();self.roundtrip(r)
    def test_flat_font_folder_reports_missing_hierarchy(self):
        flat=self.root/"flat";flat.mkdir();(flat/"Only.ufont").write_bytes(font())
        p,r=self.inspect(fonts=str(flat));self.assertEqual(p.returncode,2);self.assertFalse(r["ready"])
    def smoke(self,**options):
        settings=self.root/"gui.json";settings.write_text(json.dumps({"config":self.config,"expectedRoot":"FixtureGame","expectedTarget":"FixtureGame/Content/Localization/Game/en/Game.locres",**options}),encoding="utf-8")
        target=self.root/"ui";p=subprocess.run([str(EXE),"--smoke-mod",str(settings),str(target)],capture_output=True,timeout=80)
        error=Path(str(target)+".mod-error.txt")
        self.assertEqual(p.returncode,0,error.read_text(encoding="utf-8-sig") if error.exists() else p.stderr)
        self.assertTrue(json.loads(Path(str(target)+".mod-test.json").read_text())["success"])
    @unittest.skipUnless(ARGS.gui,"GUI not selected")
    def test_gui_pak_bilingual_preview_build_and_navigation(self):
        self.smoke();self.roundtrip(json.loads((self.output/"patch.json").read_text()))
    @unittest.skipUnless(ARGS.gui,"GUI not selected")
    def test_gui_iostore_bilingual_build(self):
        self.config.update(package="iostore",version="UE5_3");self.smoke()
        r=json.loads((self.output/"patch.json").read_text());self.assertEqual(len(r["packages"]),3);self.roundtrip(r)
    @unittest.skipUnless(ARGS.gui,"GUI not selected")
    def test_gui_iostore_missing_version_disables_build(self):
        self.config.update(package="iostore");self.smoke(invalid=True);self.assertFalse(self.output.exists())
    @unittest.skipUnless(ARGS.gui,"GUI not selected")
    def test_gui_cancel_and_return_from_guide(self):
        for n in range(1500):(self.files/f"FixtureGame/Content/UI/Fonts/Test{n}.ufont").write_bytes(font())
        self.smoke(cancel=True);self.assertFalse(self.output.exists());self.assertFalse(list(self.root.glob(".mod-patch-*")))
    @unittest.skipUnless(ARGS.gui,"GUI not selected")
    def test_font_replacement_handoff_into_mod_page(self):
        workspace=self.root/"collected.fonts";replacement=self.root/"Replacement.ttf";replacement.write_bytes(font(99));replaced=self.root/"replaced-new"
        p,r=self.project("fontCollect",{"input":str(self.files),"output":str(workspace)});self.assertEqual(p.returncode,0,p.stderr)
        p,r=self.project("fontReplace",{"input":str(workspace),"output":str(replaced),"replacement":str(replacement),"pack":False});self.assertEqual(p.returncode,0,p.stderr)
        self.config["fonts"]=str(replaced);self.smoke(fontResult=r)
        report=json.loads((self.output/"patch.json").read_text());self.assertEqual(report["fontCount"],3)
        for relative in self.expected:self.assertEqual((self.output/"files"/relative).read_bytes(),(replaced/"files"/relative).read_bytes())

if __name__=="__main__":
    print("ARTIFACTS="+str(RUN),flush=True)
    suite=unittest.defaultTestLoader.loadTestsFromNames(EXTRA,ModPatchTests) if EXTRA else unittest.defaultTestLoader.loadTestsFromTestCase(ModPatchTests)
    result=unittest.TextTestRunner(verbosity=2).run(suite)
    (RUN/"results.json").write_text(json.dumps({"tests":result.testsRun,"failures":len(result.failures),"errors":len(result.errors),"skipped":len(result.skipped),"success":result.wasSuccessful()},indent=2))
    raise SystemExit(0 if result.wasSuccessful() else 1)
