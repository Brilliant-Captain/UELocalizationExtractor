"""Exercise the shipped CSV/PO converter and its WebView page using independent fixtures."""
import argparse, ast, csv, hashlib, json, subprocess, tempfile, unittest
from pathlib import Path

P=argparse.ArgumentParser()
P.add_argument("--exe",required=True)
P.add_argument("--artifacts",required=True)
P.add_argument("--gui",action="store_true")
ARGS,EXTRA=P.parse_known_args()
EXE=Path(ARGS.exe).resolve()
BASE=Path(ARGS.artifacts).resolve();BASE.mkdir(parents=True,exist_ok=True)
RUN=Path(tempfile.mkdtemp(prefix="translation-",dir=BASE))

def read_po(path):
    # Independently decode the emitted singular records, including escaped controls.
    records=[];entry={};field=None
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        if not line:
            if entry:records.append(entry);entry={}
            field=None
        elif line.startswith('"'):
            entry[field]+=ast.literal_eval(line)
        elif line.startswith(("msgctxt ","msgid ","msgstr ")):
            field,value=line.split(" ",1);entry[field]=ast.literal_eval(value)
    if entry:records.append(entry)
    return [r for r in records if "msgctxt" in r]

class TranslationTests(unittest.TestCase):
    def setUp(self):
        self.root=RUN/self._testMethodName;self.root.mkdir()
        self.source=self.root/"输入 with spaces.csv"
        self.output=self.root/"结果 output.po"
        self.counter=0
    def csv(self,rows,bom=False):
        with self.source.open("w",encoding="utf-8-sig" if bom else "utf-8",newline="") as f:
            csv.writer(f).writerows(rows)
    def convert(self,mode="csvToPo",**options):
        self.counter+=1
        config={"mode":mode,"input":str(self.source),"output":str(self.output),**options}
        settings=self.root/f"settings-{self.counter}.json"
        settings.write_text(json.dumps(config,ensure_ascii=False),encoding="utf-8")
        before=hashlib.sha256(self.source.read_bytes()).digest() if self.source.exists() else None
        p=subprocess.run([str(EXE),"--translation-format",str(settings)],capture_output=True,text=True,encoding="utf-8",timeout=60)
        if before is not None:self.assertEqual(before,hashlib.sha256(self.source.read_bytes()).digest(),"Input modified")
        self.assertFalse(list(self.root.glob("*.tmp")),"Temporary files leaked")
        return p,json.loads(p.stdout) if p.stdout.strip() else None
    def ok(self,**options):
        p,result=self.convert(**options);self.assertEqual(p.returncode,0,p.stderr);return result
    def bad(self,**options):
        p,result=self.convert(**options);self.assertNotEqual(p.returncode,0,p.stdout);self.assertIsNone(result);self.assertFalse(self.output.exists());return p
    def po(self,text,bom=False):
        self.source=self.root/"原始文件.po"
        self.source.write_bytes((b"\xef\xbb\xbf" if bom else b"")+text.encode())
    def test_headerless_escaped_multiline_roundtrip(self):
        rows=[["KEY1",'Hello, "{0}"\r\nNext\tline\\path',"你好，世界\r\n下一行"],["NS::KEY2","Other\nline",""]]
        self.csv(rows,True);r=self.ok()
        self.assertEqual((r["entries"],r["changed"],r["translated"],r["headerDetected"]),(2,2,1,False))
        self.assertFalse(self.output.read_bytes().startswith(b"\xef\xbb\xbf"))
        for actual,row,context in zip(read_po(self.output),rows,[",KEY1","NS,KEY2"]):
            self.assertEqual(actual,dict(msgctxt=context,msgid=row[1],msgstr=row[2]))
    def test_standard_header_is_not_an_entry(self):
        self.csv([["Key","SourceString","TranslationString"],["A","Source","译文"]],True)
        r=self.ok();self.assertTrue(r["headerDetected"]);self.assertEqual(r["entries"],1)
        self.assertEqual(read_po(self.output)[0]["msgid"],"Source")
    def test_reordered_alias_header_and_namespace(self):
        self.csv([["Target","Namespace","Key","Source","Note"],["目标","菜单","Start","Start {name}","extra"]])
        self.ok(header="present")
        self.assertEqual(read_po(self.output),[dict(msgctxt="菜单,Start",msgid="Start {name}",msgstr="目标")])
    def test_localized_string_header(self):
        self.csv([["Key","SourceString","LocalizedString"],["A","Source","Target"]])
        self.assertTrue(self.ok()["headerDetected"])
    def test_force_no_header_preserves_header_like_data(self):
        self.csv([["Key","SourceString","TranslationString"]]);r=self.ok(header="absent")
        self.assertFalse(r["headerDetected"]);self.assertEqual(read_po(self.output)[0]["msgid"],"SourceString")
    def test_optional_context_normalization(self):
        self.csv([["NS::A","Source","Target"]]);r=self.ok(normalize=False)
        self.assertEqual(r["changed"],0);self.assertEqual(read_po(self.output)[0]["msgctxt"],"NS::A")
    def test_same_source_different_keys_preserved(self):
        self.csv([["A","Same","相同"],["B","Same","一样"]]);self.assertEqual(self.ok()["entries"],2)
    def test_legacy_unquoted_literal_quotes(self):
        self.source.write_text('A,Press "Enter",按 "回车"\n',encoding="utf-8")
        self.ok()
        self.assertEqual(read_po(self.output),[dict(msgctxt=",A",msgid='Press "Enter"',msgstr='按 "回车"')])
    def test_exact_duplicate_is_counted(self):
        self.csv([["A","Hello","你好"],["A","Hello","你好"]]);r=self.ok()
        self.assertEqual((r["entries"],r["duplicates"]),(1,1))
    def test_conflicting_source_or_translation_rejected(self):
        for second in [["A","Other","你好"],[",A","Hello","其他"]]:
            with self.subTest(second=second):
                self.csv([["A","Hello","你好"],second]);self.bad()
    def test_empty_source_skipped_and_counted(self):
        self.csv([["A","",""],["B","Source",""]]);r=self.ok()
        self.assertEqual((r["entries"],r["skipped"]),(1,1))
    def test_empty_or_malformed_csv_rejected_without_output(self):
        for content in ["","Key,SourceString,TranslationString\n","A,,\n",",Hello,你好\n","A,B\n",'A,"unclosed,C\n','A,"closed"x,C\n',"A,B,C,D\n"]:
            with self.subTest(content=content):
                self.source.write_text(content,encoding="utf-8");self.bad()
    def test_invalid_utf8_rejected(self):
        self.source.write_bytes(b"A,\xff,C\n");self.bad()
    def test_gb18030_csv_to_utf8(self):
        self.source.write_bytes('Key,SourceString,TranslationString\r\nA,你好,中文译文\r\n'.encode("gb18030"))
        self.ok(csvEncoding="gb18030")
        self.assertEqual(read_po(self.output),[dict(msgctxt=",A",msgid="你好",msgstr="中文译文")])
    def test_po_octal_utf8_context(self):
        self.po('msgctxt "NS::caf\\303\\251"\nmsgid "Source"\nmsgstr ""\n')
        self.ok(mode="normalizePo");self.assertEqual(read_po(self.output)[0]["msgctxt"],"NS,café")
    def test_explicit_header_requires_column_names(self):
        self.csv([["A","B","C"]]);self.bad(header="present")
    def test_existing_output_preserved(self):
        self.csv([["A","B","C"]]);self.output.write_bytes(b"keep this output")
        p,_=self.convert();self.assertNotEqual(p.returncode,0);self.assertEqual(self.output.read_bytes(),b"keep this output")
    def test_suggested_filename_avoids_existing_files(self):
        self.csv([["A","B","C"]])
        self.source.with_suffix(".po").write_bytes(b"keep")
        self.source.with_suffix(".converted.po").write_bytes(b"keep too")
        r=self.ok(output="");self.assertTrue(r["output"].endswith(".converted-2.po"))
        self.assertTrue(Path(r["output"]).exists())
    def test_extension_and_mode_validation(self):
        self.csv([["A","B","C"]])
        for options in [{"mode":"unknown"},{"header":"unknown"},{"output":str(self.root/"bad.csv")},{"mode":"normalizePo"}]:
            with self.subTest(options=options):self.bad(**options)
    def test_po_normalization_preserves_bom_comments_plural_and_newlines(self):
        original='# Translator note\r\nmsgid ""\r\nmsgstr "Content-Type: text/plain; charset=UTF-8\\n"\r\n\r\n#, fuzzy\r\nmsgctxt "NS::Key"\r\nmsgid "apple"\r\nmsgid_plural "apples"\r\nmsgstr[0] "苹果"\r\nmsgstr[1] "苹果们"\r\n\r\n#~ msgctxt "Old::Key"\r\n#~ msgid "old"\r\n#~ msgstr "旧"\r\n'
        self.po(original,True);r=self.ok(mode="normalizePo")
        self.assertEqual((r["entries"],r["changed"],r["bom"]),(1,1,True))
        self.assertEqual(self.output.read_bytes(),b"\xef\xbb\xbf"+original.replace('msgctxt "NS::Key"','msgctxt "NS,Key"').encode())
    def test_multiline_po_context_and_final_newline(self):
        self.po('msgctxt ""\n"NS::"\n"Key\\"quoted"\nmsgid "source"\nmsgstr "译文"\n\nmsgctxt "BARE"')
        r=self.ok(mode="normalizePo");self.assertEqual(r["changed"],2)
        content=self.output.read_bytes()
        self.assertIn(b'msgctxt "NS,Key\\"quoted"\n',content);self.assertTrue(content.endswith(b'msgctxt ",BARE"'))
    def test_already_normalized_po_is_byte_identical(self):
        original='msgctxt ""\r\n"NS,Key"\r\nmsgid "Source"\r\nmsgstr "Target"'
        self.po(original,True);self.assertEqual(self.ok(mode="normalizePo")["changed"],0)
        self.assertEqual(self.source.read_bytes(),self.output.read_bytes())
    def test_invalid_po_context_rejected(self):
        for context in ['msgctxt ""','msgctxt nope','msgctxt "bad\\q"','msgctxt "unclosed','msgctxt "a" trailing']:
            with self.subTest(context=context):
                self.po(context+'\nmsgid "Source"\nmsgstr ""\n');self.bad(mode="normalizePo")
    def test_po_normalization_collision_rejected(self):
        self.po('msgctxt "A"\nmsgid "Source"\nmsgstr ""\n\nmsgctxt ",A"\nmsgid "Other"\nmsgstr ""\n');self.bad(mode="normalizePo")
    def test_po_without_context_rejected(self):
        self.po('msgid "Source"\nmsgstr "译文"\n');self.bad(mode="normalizePo")
    def test_input_output_same_path_preserved(self):
        self.po('msgctxt "A"\nmsgid "Source"\nmsgstr ""\n');self.bad(mode="normalizePo",output=str(self.source))
    def test_normalized_suggested_path(self):
        self.po('msgctxt "A"\nmsgid "Source"\nmsgstr ""\n')
        r=self.ok(mode="normalizePo",output="");self.assertEqual(Path(r["output"]),self.source.with_suffix(".normalized.po"))
    def smoke(self,config,**options):
        settings=self.root/"gui.json";settings.write_text(json.dumps({"config":config,**options}),encoding="utf-8")
        output=self.root/"ui"
        p=subprocess.run([str(EXE),"--smoke-translation",str(settings),str(output)],capture_output=True,timeout=70)
        error=Path(str(output)+".translation-error.txt")
        self.assertEqual(p.returncode,0,error.read_text(encoding="utf-8-sig") if error.exists() else p.stderr)
        state=json.loads(Path(str(output)+".translation-test.json").read_text());self.assertTrue(state["success"])
    @unittest.skipUnless(ARGS.gui,"GUI not selected")
    def test_gui_csv_language_navigation_and_result(self):
        self.csv([["A","Hello","你好"]])
        self.smoke({"mode":"csvToPo","input":str(self.source),"output":str(self.output)})
        self.assertEqual(read_po(self.output)[0]["msgstr"],"你好")
    @unittest.skipUnless(ARGS.gui,"GUI not selected")
    def test_gui_po_language_navigation_and_result(self):
        self.po('msgctxt "NS::A"\nmsgid "Hello"\nmsgstr "你好"\n')
        self.smoke({"mode":"normalizePo","input":str(self.source),"output":str(self.output)})
        self.assertEqual(read_po(self.output)[0]["msgctxt"],"NS,A")
    @unittest.skipUnless(ARGS.gui,"GUI not selected")
    def test_gui_validation_error_is_localized(self):
        self.smoke({"mode":"csvToPo","input":str(self.source),"output":str(self.output)},error=True)
    @unittest.skipUnless(ARGS.gui,"GUI not selected")
    def test_gui_cancel_leaves_no_partial_file(self):
        self.csv(([str(n),"Source text {0} "*20,"译文"] for n in range(150000)))
        self.smoke({"mode":"csvToPo","input":str(self.source),"output":str(self.output)},cancel=True)
        self.assertFalse(self.output.exists());self.assertFalse(list(self.root.glob("*.tmp")))

if __name__=="__main__":
    print("ARTIFACTS="+str(RUN),flush=True)
    suite=unittest.defaultTestLoader.loadTestsFromNames(EXTRA,TranslationTests) if EXTRA else unittest.defaultTestLoader.loadTestsFromTestCase(TranslationTests)
    result=unittest.TextTestRunner(verbosity=2).run(suite)
    (RUN/"results.json").write_text(json.dumps({"tests":result.testsRun,"failures":len(result.failures),"errors":len(result.errors),"skipped":len(result.skipped),"success":result.wasSuccessful()},indent=2))
    raise SystemExit(0 if result.wasSuccessful() else 1)
