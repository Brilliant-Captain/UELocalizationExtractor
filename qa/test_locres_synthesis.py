"""TXT/JSON -> Locres: independent binary readback, identity preservation and failures."""
import argparse,hashlib,importlib.util,json,subprocess,tempfile,unittest
from pathlib import Path
P=argparse.ArgumentParser();P.add_argument('--exe',required=True);P.add_argument('--artifacts',required=True);P.add_argument('--gui',action='store_true')
ARGS,EXTRA=P.parse_known_args();EXE=Path(ARGS.exe).resolve();BASE=Path(ARGS.artifacts).resolve();BASE.mkdir(parents=True,exist_ok=True);RUN=Path(tempfile.mkdtemp(prefix='synthesis-',dir=BASE))
spec=importlib.util.spec_from_file_location('text_fixtures',Path(__file__).with_name('test_text_workbench.py'));fixtures=importlib.util.module_from_spec(spec);spec.loader.exec_module(fixtures)

class SynthesisTests(unittest.TestCase):
    def setUp(self):
        self.root=RUN/self._testMethodName;self.root.mkdir();self.reference=self.root/'原始 reference.locres';fixtures.fixture(self.reference);self.input=self.root/'译文.txt';self.output=self.root/'Game.locres';self.counter=0
    def call(self,ok=True,**options):
        self.counter+=1;config={**dict(mode='textToLocres',input=str(self.input),output=str(self.output),reference=str(self.reference)),**options}
        settings=self.root/f'request-{self.counter}.json';settings.write_text(json.dumps(config),encoding='utf-8')
        before={p:p.read_bytes() for p in [self.input,self.reference,self.output] if p.exists()}
        result=subprocess.run([str(EXE),'--translation-format',str(settings)],capture_output=True,text=True,encoding='utf-8',timeout=60)
        for p,value in before.items():self.assertEqual(p.read_bytes(),value,'Existing file changed')
        self.assertFalse(list(self.root.glob('*.tmp.*')),'Staging leak')
        if ok:self.assertEqual(result.returncode,0,result.stderr);return json.loads(result.stdout)
        self.assertNotEqual(result.returncode,0,result.stdout);self.assertFalse(self.output.exists() and self.output not in before);return result.stderr
    def export(self,fmt):
        self.input=self.root/('export.json' if fmt=='json' else 'export.txt');request=self.root/'export-config.json';request.write_text(json.dumps(dict(input=str(self.reference),export=dict(path=str(self.input),format=fmt))),encoding='utf-8')
        result=subprocess.run([str(EXE),'--text-workbench',str(request)],capture_output=True,text=True,encoding='utf-8',timeout=60);self.assertEqual(result.returncode,0,result.stderr)
    def test_plain_txt_roundtrip_all_versions(self):
        for version in range(4):
            fixtures.fixture(self.reference,version);self.export('txt');self.output=self.root/f'v{version}.locres';self.call();self.assertEqual(fixtures.decode(self.output),fixtures.decode(self.reference))
    def test_named_txt_roundtrip(self):
        self.export('txtNames');self.call();self.assertEqual(fixtures.decode(self.output),fixtures.decode(self.reference))
    def test_json_roundtrip_all_versions(self):
        for version in range(4):
            fixtures.fixture(self.reference,version);self.export('json');self.output=self.root/f'v{version}.locres';self.call(reference='');self.assertEqual(fixtures.decode(self.output),fixtures.decode(self.reference))
    def test_plain_txt_keeps_hashes(self):
        self.input.write_text('译文 {0}\n第二句\n多行<cf>下一行\n',encoding='utf-8');r=self.call();rows=fixtures.decode(self.output)[1];self.assertEqual([x[5] for x in rows],[0,456,567]);self.assertEqual(rows[2][2],'多行\r\n下一行');self.assertEqual(r['changed'],3)
    def test_named_subset_keeps_deletion_and_reference_hash(self):
        self.input.write_text('[~NAMES-INCLUDED~]\nUI::OTHER=翻译后\n',encoding='utf-8');self.call();self.assertEqual(fixtures.decode(self.output)[1],[('UI','OTHER','翻译后',0,123,456)])
    def test_named_reordered_text(self):
        self.input.write_text('[~NAMES-INCLUDED~]\nUI::OTHER=Second\nUI::HELLO=First\n',encoding='utf-8');self.call();self.assertEqual([r[1:3] for r in fixtures.decode(self.output)[1]],[('OTHER','Second'),('HELLO','First')])
    def test_json_preserves_literal_markers_and_empty_text(self):
        self.export('json');data=json.loads(self.input.read_text(encoding='utf-8'));data['entries'][0]['text']=' literal <lf>\r\n😀 ';data['entries'][1]['text']='';self.input.write_text(json.dumps(data),encoding='utf-8');self.call(reference='');rows=fixtures.decode(self.output)[1];self.assertEqual(rows[0][2],' literal <lf>\r\n😀 ');self.assertEqual(rows[1][2],'');self.assertEqual(rows[0][5],0)
    def test_json_reference_supplies_hashes_and_subset(self):
        self.input=self.root/'subset.json';self.input.write_text(json.dumps({'kind':'locres','entries':[{'namespace':'UI','key':'OTHER','text':'New'}]}));self.call();self.assertEqual(fixtures.decode(self.output)[1],[('UI','OTHER','New',0,123,456)])
    def test_txt_requires_reference(self):
        self.export('txt');self.call(ok=False,reference='')
    def test_plain_row_count_mismatch(self):
        self.input.write_text('one\n',encoding='utf-8');self.call(ok=False)
    def test_named_unknown_key(self):
        self.input.write_text('[~NAMES-INCLUDED~]\nMissing=Value\n',encoding='utf-8');self.call(ok=False)
    def test_named_duplicate_key(self):
        self.input.write_text('[~NAMES-INCLUDED~]\nUI::HELLO=A\nUI::HELLO=B\n',encoding='utf-8');self.call(ok=False)
    def test_named_ambiguous_identity(self):
        fixtures.fixture(self.reference,3,[('A::B','C','one',1,2,3),('A','B::C','two',4,5,6)]);self.input.write_text('[~NAMES-INCLUDED~]\nA::B::C=new\n',encoding='utf-8');self.call(ok=False)
    def test_named_line_breaks_in_identity(self):
        fixtures.fixture(self.reference,3,[('N\nS','K\rY','Hello\nWorld',1,2,3)]);self.export('txtNames');self.call();self.assertEqual(fixtures.decode(self.output),fixtures.decode(self.reference))
    def test_named_equals_in_key(self):
        fixtures.fixture(self.reference,3,[('N','A=B','old',1,2,3)]);self.input.write_text('[~NAMES-INCLUDED~]\nN::A=B=new=value\n',encoding='utf-8');self.call();self.assertEqual(fixtures.decode(self.output)[1][0][2],'new=value')
    def test_encoding_bom_and_gb18030(self):
        for encoding in ['utf-8-sig','utf-16','gb18030']:
            self.output=self.root/(encoding+'.locres');self.input.write_text('中文\n第二条\n第三条\n',encoding=encoding);self.call(csvEncoding='gb18030' if encoding=='gb18030' else 'utf-8');self.assertEqual(fixtures.decode(self.output)[1][0][2],'中文')
    def test_empty_translation_line_is_kept(self):
        self.input.write_text('\nSecond\nThird\n',encoding='utf-8');self.call();self.assertEqual(fixtures.decode(self.output)[1][0][2],'')
    def test_output_existing_is_preserved(self):
        self.export('json');self.output.write_bytes(b'KEEP');self.call(ok=False,reference='')
    def test_json_missing_hashes(self):
        self.export('json');data=json.loads(self.input.read_text(encoding='utf-8'));del data['entries'][0]['sourceHash'];self.input.write_text(json.dumps(data));self.call(ok=False,reference='')
    def test_json_bad_version(self):
        self.export('json');data=json.loads(self.input.read_text(encoding='utf-8'));data['locresVersion']=4;self.input.write_text(json.dumps(data));self.call(ok=False,reference='')
    def test_json_duplicate_identity(self):
        self.export('json');data=json.loads(self.input.read_text(encoding='utf-8'));data['entries'].append(data['entries'][0]);self.input.write_text(json.dumps(data));self.call(ok=False,reference='')
    def test_json_nul_rejected(self):
        self.export('json');data=json.loads(self.input.read_text(encoding='utf-8'));data['entries'][0]['text']='bad\0text';self.input.write_text(json.dumps(data));self.call(ok=False,reference='')
    def test_json_asset_identity_rejected(self):
        self.export('json');data=json.loads(self.input.read_text(encoding='utf-8'));data['kind']='asset';self.input.write_text(json.dumps(data));self.call(ok=False,reference='')
    def test_empty_locres(self):
        fixtures.fixture(self.reference,3,[]);self.export('json');self.call(reference='');self.assertEqual(fixtures.decode(self.output),(3,[]))
    @unittest.skipUnless(ARGS.gui,'GUI not requested')
    def test_workflow_pages_native_paths_rows_and_about(self):
        output=self.root/'gui';result=subprocess.run([str(EXE),'--smoke-paths',str(self.reference),str(output)],capture_output=True,timeout=120)
        errors=[p.read_text(encoding='utf-8-sig') for p in self.root.glob('*error.txt')];self.assertEqual(result.returncode,0,'\n'.join(errors));report=json.loads(Path(str(output)+'.paths-test.json').read_text(encoding='utf-8-sig'));self.assertTrue(report['success']);self.assertGreaterEqual(report['pathChecks'],20)

if __name__=='__main__':
    result=unittest.main(argv=['test_locres_synthesis.py',*EXTRA],exit=False).result
    (RUN/'results.json').write_text(json.dumps(dict(tests=result.testsRun,failures=len(result.failures),errors=len(result.errors),skipped=len(result.skipped),success=result.wasSuccessful()),indent=2),encoding='utf-8')
    raise SystemExit(0 if result.wasSuccessful() else 1)
