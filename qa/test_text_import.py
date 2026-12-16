"""Text interchange and project usage contracts for the single executable."""
import csv, hashlib, importlib.util, json, sqlite3, subprocess, unittest
from pathlib import Path

spec=importlib.util.spec_from_file_location('text_fixture',Path(__file__).with_name('test_text_workbench.py'))
f=importlib.util.module_from_spec(spec);spec.loader.exec_module(f)

class ImportTests(unittest.TestCase):
    def setUp(self):
        self.root=f.RUN/self._testMethodName;self.root.mkdir()
        self.source=self.root/'original.locres';self.output=self.root/'translated.locres';self.serial=0
        self.rows=f.fixture(self.source)

    def cli(self,*args,ok=True):
        before=self.source.read_bytes()
        p=subprocess.run([str(f.EXE),*map(str,args)],capture_output=True,text=True,encoding='utf-8',timeout=60)
        self.assertEqual(before,self.source.read_bytes())
        if ok:self.assertEqual(p.returncode,0,p.stderr);return json.loads(p.stdout)
        self.assertNotEqual(p.returncode,0,p.stdout);return p.stderr

    def doc(self,ok=True,**options):
        self.serial+=1;config=self.root/f'options-{self.serial}.json'
        config.write_text(json.dumps(dict(input=str(self.source),**options),ensure_ascii=False),encoding='utf-8')
        return self.cli('--text-workbench',config,ok=ok)

    def csv(self,rows,encoding='utf-8-sig',delimiter=','):
        path=self.root/'translation.csv'
        with path.open('w',encoding=encoding,newline='') as stream:csv.writer(stream,delimiter=delimiter).writerows(rows)
        return path

    def saved(self,path,**options):
        self.doc(importText=str(path),output=str(self.output),**options)
        return f.decode(self.output)[1]

    def test_legacy_csv_reordered_and_empty_skipped(self):
        path=self.csv([['key','source','Translation'],['OTHER','Hello {0}',''],['HELLO','Hello {0}','译文,"引号"\r\nNext']])
        rows=self.saved(path);self.assertEqual(rows[0][2],'译文,"引号"\r\nNext');self.assertEqual(rows[1],self.rows[1])
        self.assertEqual([r[3:] for r in rows],[r[3:] for r in self.rows])

    def test_legacy_csv_original_import_alias(self):
        path=self.csv([['key','source','Translation'],['HELLO','Hello {0}','你好']])
        result=self.doc(importCsv=str(path));self.assertEqual(result['rows'][0]['text'],'你好')

    def test_legacy_csv_explicit_clear(self):
        path=self.csv([['key','source','Translation'],['HELLO','Hello {0}','']])
        self.assertEqual(self.saved(path,clearEmpty=True)[0][2],'')

    def test_standard_csv_empty_clears(self):
        path=self.csv([['namespace','key','source','translation'],['UI','HELLO','Hello {0}','']])
        self.assertEqual(self.saved(path)[0][2],'')

    def test_locres_identity_survives_changed_row_ids(self):
        path=self.csv([['id','namespace','key','source','translation'],[99,'UI','HELLO','Hello {0}','Identity match']])
        self.assertEqual(self.saved(path)[0][2],'Identity match')

    def test_qualified_name_and_aliases(self):
        path=self.csv([['名称','原文','译文'],['UI::Quest::A::B',self.rows[2][2],'内容']])
        self.assertEqual(self.saved(path)[2][2],'内容')

    def test_encodings_and_separators(self):
        for encoding,delimiter in [('gb18030',';'),('utf-16','\t'),('utf-8-sig',',')]:
            with self.subTest(encoding=encoding):
                path=self.csv([['key','source','Translation'],['HELLO','Hello {0}','中文']],encoding,delimiter)
                self.assertEqual(self.saved(path)[0][2],'中文')

    def test_unique_source_without_key(self):
        path=self.csv([['source','Translation'],[self.rows[2][2],'唯一文本']])
        self.assertEqual(self.saved(path)[2][2],'唯一文本')

    def test_duplicate_keys_require_identity(self):
        f.fixture(self.source,3,[('N1','A','Same',1,2,3),('N2','A','Same',4,5,6)])
        path=self.csv([['key','source','Translation'],['A','Same','译文']])
        self.doc(ok=False,importText=str(path),output=str(self.output));self.assertFalse(self.output.exists())
        path=self.csv([['namespace','key','translation'],['N2','A','译文']])
        self.assertEqual(self.saved(path)[1][2],'译文')

    def test_invalid_rows_are_atomic(self):
        for bad in [['UNKNOWN','Hello {0}','Bad'],['OTHER','Wrong source','Bad'],['HELLO','Hello {0}','Duplicate'],['OTHER','Hello {0}','NUL\0']]:
            with self.subTest(bad=bad):
                path=self.csv([['key','source','Translation'],['HELLO','Hello {0}','Good'],bad])
                self.doc(ok=False,importText=str(path),output=str(self.output));self.assertFalse(self.output.exists())

    def test_txt_roundtrip_preserves_literal_markers_and_newlines(self):
        path=self.root/'text.txt';self.cli('--text-export',self.source,path)
        self.assertEqual(self.saved(path),self.rows)

    def test_plain_txt_uses_full_original_order(self):
        path=self.root/'text.txt';path.write_text('一<lf>二\n\n三\n',encoding='utf-8')
        rows=self.saved(path,query={'search':'OTHER','sort':'text','pageSize':1})
        self.assertEqual([r[2] for r in rows],['一\n二','','三'])

    def test_plain_txt_requires_exact_count(self):
        for content in ['Only one\n','a\nb\nc\nd\n']:
            path=self.root/'text.txt';path.write_text(content,encoding='utf-8')
            self.doc(ok=False,importText=str(path),output=str(self.output));self.assertFalse(self.output.exists())

    def test_named_txt_reordered_and_equals_in_name(self):
        self.rows=f.fixture(self.source,3,[('N','a=b','Old',1,2,3),('N','C','Other',1,3,4)])
        path=self.root/'text.txt';path.write_text('[~NAMES-INCLUDED~]\nN::C=第二\nN::a=b=第一=内容\n',encoding='utf-8')
        rows=self.saved(path);self.assertEqual([r[2] for r in rows],['第一=内容','第二'])

    def test_json_import_preserves_hashes_and_metadata(self):
        path=self.root/'text.json';self.cli('--text-export',self.source,path)
        data=json.loads(path.read_text(encoding='utf-8'));data['entries'].reverse();data['entries'][0]['text']='\r\n<lf>内容';data['entries'][0]['sourceHash']=999
        path.write_text(json.dumps(data),encoding='utf-8');rows=self.saved(path)
        self.assertEqual(rows[2][2],'\r\n<lf>内容');self.assertEqual(rows[2][3:],self.rows[2][3:])

    def test_import_is_undoable(self):
        path=self.csv([['key','source','Translation'],['HELLO','Hello {0}','Changed']])
        result=self.doc(commands=[dict(op='importAll',path=str(path)),dict(op='undo')]);self.assertFalse(result['dirty'])
        result=self.doc(commands=[dict(op='importAll',path=str(path)),dict(op='undo'),dict(op='redo')]);self.assertEqual(result['rows'][0]['text'],'Changed')

    def test_direct_cli_preview_and_apply(self):
        path=self.csv([['key','source','Translation'],['HELLO','Hello {0}','Changed']])
        result=self.cli('--text-import',self.source,path,self.output,'--dry-run');self.assertEqual(result['changed'],1);self.assertFalse(self.output.exists())
        self.cli('--text-import',self.source,path,self.output);self.assertEqual(f.decode(self.output)[1][0][2],'Changed')
        self.cli('--text-import',self.source,path,self.source,ok=False)
        self.cli('--text-import',self.source,path,self.output,'--unknown',ok=False)

    def test_asset_id_and_source_import(self):
        self.source=self.root/'resource.uasset';f.asset_fixture(self.source)
        view=self.doc();row=view['rows'][0]
        path=self.csv([['id','key','source','translation'],[row['id'],row['key'],row['original'],'资产文本']])
        self.assertEqual(self.doc(importText=str(path))['rows'][0]['text'],'资产文本')

    def test_usage_history_and_read_only_query(self):
        project=self.root/'project';settings=self.root/'ai.json';settings.write_text(json.dumps(dict(project=str(project),input=str(self.source))),encoding='utf-8')
        created=self.cli('--ai-translation',settings);self.assertEqual(created['usage']['totalTokens'],0)
        database=project/'project.db';state=created['project'];state['run']='current';state['runState']='running'
        state['logs']=[dict(id=f'log-{i}',run='current' if i>=100 else 'old',inputTokens=90,outputTokens=30,cachedInputTokens=60,reasoningTokens=10,cost=0.00003,estimated=i%2==0,status='success') for i in range(105)]
        with sqlite3.connect(database) as c:c.execute('UPDATE state SET json=? WHERE id=1',(json.dumps(state),))
        before=hashlib.sha256(database.read_bytes()).digest()
        result=self.cli('--ai-usage',project);usage=result['usage']
        self.assertEqual(usage['totalTokens'],12600);self.assertEqual(usage['inputTokens'],9450);self.assertEqual(usage['outputTokens'],3150)
        self.assertAlmostEqual(usage['totalCost'],0.00315);self.assertEqual(usage['requests'],105);self.assertEqual(usage['estimatedRequests'],53)
        self.assertEqual(result['runUsage']['totalTokens'],600);self.assertEqual(result['runState'],'running')
        self.assertEqual(hashlib.sha256(database.read_bytes()).digest(),before)
        old=self.cli('--ai-usage',database,'--run','old');self.assertEqual(old['runUsage']['totalTokens'],12000)
        self.assertEqual(hashlib.sha256(database.read_bytes()).digest(),before)

if __name__=='__main__':
    result=unittest.main(argv=['test_text_import.py',*f.EXTRA],exit=False).result
    (f.RUN/'import-results.json').write_text(json.dumps(dict(tests=result.testsRun,failures=len(result.failures),errors=len(result.errors),success=result.wasSuccessful()),indent=2),encoding='utf-8')
    raise SystemExit(0 if result.wasSuccessful() else 1)
