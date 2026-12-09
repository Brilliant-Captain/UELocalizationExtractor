"""Regression coverage for difference batches, filter deletion and CSV translation reuse."""
import argparse,csv,importlib.util,io,json,subprocess,tempfile,unittest
from pathlib import Path
P=argparse.ArgumentParser();P.add_argument('--exe',required=True);P.add_argument('--artifacts',required=True);P.add_argument('--gui',action='store_true');ARGS,EXTRA=P.parse_known_args()
EXE=Path(ARGS.exe).resolve();BASE=Path(ARGS.artifacts).resolve();BASE.mkdir(parents=True,exist_ok=True);RUN=Path(tempfile.mkdtemp(prefix='maintenance-',dir=BASE))
spec=importlib.util.spec_from_file_location('fixtures',Path(__file__).with_name('test_text_workbench.py'));f=importlib.util.module_from_spec(spec);spec.loader.exec_module(f)
ROWS=[('N','A','New source',10,20,30),('N','B','Same',10,21,31),('N','C','Manual',10,22,32),('Other','A','New source',100,200,300)]
class MaintenanceTests(unittest.TestCase):
 def setUp(self):
  self.root=RUN/self._testMethodName;self.root.mkdir();self.current=self.root/'current.locres';self.old=self.root/'old.locres';self.output=self.root/'result.locres';f.fixture(self.current,3,ROWS);f.fixture(self.old,3,[('N','A','旧译文',99,88,77),('N','B','Same',99,81,71)]);self.n=0
 def run_doc(self,commands=None,ok=True,**options):
  self.n+=1;config={'input':str(self.current),'commands':commands or [],**options};path=self.root/f'request{self.n}.json';path.write_text(json.dumps(config),encoding='utf-8');before=self.current.read_bytes();p=subprocess.run([str(EXE),'--text-workbench',str(path)],capture_output=True,text=True,encoding='utf-8',timeout=60);self.assertEqual(self.current.read_bytes(),before)
  if not ok:self.assertNotEqual(p.returncode,0);return p.stderr
  self.assertEqual(p.returncode,0,p.stderr);return json.loads(p.stdout)
 def merge(self,mode='text',**options):return dict(op='merge',path=str(self.old),mode=mode,**options)
 def filter(self,entries):
  path=self.root/'filter.json';path.write_text(json.dumps({'entries':[dict(namespace=n,key=k,text=t) for n,k,t in entries]}),encoding='utf-8');return str(path)
 def test_existing_text_only_keeps_every_hash(self):
  r=self.run_doc([self.merge()]);a=r['rows'][0];self.assertEqual((a['text'],a['namespaceHash'],a['keyHash'],a['sourceHash']),('旧译文',10,20,30));self.assertEqual(r['rows'][3]['text'],'New source')
 def test_new_text_and_source_hash_mode(self):
  r=self.run_doc([self.merge('textAndHash')],output=str(self.output));self.assertEqual(f.decode(self.output)[1][0],('N','A','旧译文',10,20,77));self.assertEqual(r['differenceCount'],1)
 def test_strict_translation_matches_all_hashes(self):
  f.fixture(self.old,3,[('N','A','bad',10,99,30),('N','B','译文B',10,21,31)]);r=self.run_doc([self.merge('translation')]);self.assertEqual([x['text'] for x in r['rows'][:2]],['New source','译文B']);self.assertEqual(r['differenceCount'],1)
 def test_source_hash_match_supports_cross_versions(self):
  f.fixture(self.old,1,[('N','A','译文',0,0,30)]);r=self.run_doc([self.merge('translation',hashPolicy='source')]);self.assertEqual(r['rows'][0]['text'],'译文');self.assertEqual(r['rows'][0]['namespaceHash'],10)
 def test_source_hash_mismatch_is_skipped(self):
  r=self.run_doc([self.merge('translation',hashPolicy='source')]);self.assertEqual(r['differenceCount'],0);self.assertEqual(r['rows'][0]['text'],'New source')
 def test_keep_excludes_earlier_manual_changes(self):
  r=self.run_doc([self.merge(),dict(op='keepDifferences')],edits=[dict(id=2,text='Previously edited')]);self.assertEqual([(x['namespace'],x['key']) for x in r['rows']],[('N','A')])
 def test_combined_overwrite_cleanup_is_one_undo(self):
  r=self.run_doc([self.merge(keepDifferences=True),dict(op='undo')]);self.assertEqual(r['total'],4);self.assertEqual(r['rows'][0]['text'],'New source');self.assertEqual(r['differenceCount'],0)
 def test_redo_restores_batch_metadata(self):
  r=self.run_doc([self.merge(keepDifferences=True),dict(op='undo'),dict(op='redo')]);self.assertEqual((r['total'],r['differenceCount']),(1,1))
 def test_undo_cleanup_keeps_overwrite(self):
  r=self.run_doc([self.merge(),dict(op='keepDifferences'),dict(op='undo')]);self.assertEqual((r['total'],r['differenceCount']),(4,1));self.assertEqual(r['rows'][0]['text'],'旧译文')
 def test_zero_difference_does_not_delete_document(self):
  f.fixture(self.old,3,[ROWS[1]]);r=self.run_doc([self.merge(keepDifferences=True)]);self.assertEqual((r['total'],r['differenceCount']),(4,0));self.run_doc([dict(op='keepDifferences')],ok=False)
 def test_last_batch_replaces_previous_batch(self):
  second=self.root/'second.locres';f.fixture(second,3,[('N','B','Second translation',10,21,31)]);r=self.run_doc([self.merge(),dict(op='merge',path=str(second),mode='text'),dict(op='keepDifferences')]);self.assertEqual([x['key'] for x in r['rows']],['B'])
 def test_filter_exact_name_text_and_limit(self):
  path=self.filter([('N','A','New source'),('N','A','New source'),('N','B','Same'),('N','C','Different')]);r=self.run_doc([dict(op='filterDelete',path=path,limit=1)]);self.assertEqual([x['id'] for x in r['rows']],[1,2,3]);r=self.run_doc([dict(op='filterDelete',path=path,limit=0)]);self.assertEqual([x['id'] for x in r['rows']],[2,3])
 def test_filter_does_not_delete_same_text_other_name(self):
  path=self.filter([('N','A','New source')]);r=self.run_doc([dict(op='filterDelete',path=path)]);self.assertEqual(r['rows'][-1]['namespace'],'Other')
 def test_filter_does_not_delete_translated_text(self):
  path=self.filter([('N','A','New source')]);r=self.run_doc([self.merge(),dict(op='filterDelete',path=path)]);self.assertEqual(r['total'],4)
 def test_filter_can_use_locres(self):
  f.fixture(self.old,3,[ROWS[0]]);r=self.run_doc([dict(op='filterDelete',path=str(self.old))]);self.assertEqual(r['total'],3)
 def test_filter_csv_column_choice(self):
  path=self.root/'filter.csv';path.write_text('key,source,Translation\nN::A,New source,Other value\n',encoding='utf-8');r=self.run_doc([dict(op='filterDelete',path=str(path))]);self.assertEqual(r['total'],3);r=self.run_doc([dict(op='filterDelete',path=str(path),column='translation')]);self.assertEqual(r['total'],4)
 def test_filter_csv_namespace_identity(self):
  path=self.root/'filter.csv';path.write_text('namespace,key,text\nN,A,New source\n',encoding='utf-8');r=self.run_doc([dict(op='filterDelete',path=str(path))]);self.assertEqual([x['id'] for x in r['rows']],[1,2,3])
 def test_filter_rejects_invalid_limit_without_output(self):
  path=self.filter([('N','A','New source')]);self.run_doc([dict(op='filterDelete',path=path,limit=-1)],ok=False,output=str(self.output));self.assertFalse(self.output.exists())
 def test_deleted_batch_id_is_not_reused_by_new_row(self):
  f.fixture(self.old,3,[('Other','A','Translated',100,200,300)]);path=self.filter([('Other','A','Translated')]);r=self.run_doc([self.merge(),dict(op='filterDelete',path=path),dict(op='add',namespace='N',key='NEW',text='New')]);self.assertEqual(r['differenceCount'],0)
 def write_csv(self,path,rows,encoding='utf-8-sig',delimiter=',',quote='"'):
  with path.open('w',encoding=encoding,newline='') as stream:csv.writer(stream,delimiter=delimiter,quotechar=quote).writerows(rows)
 def reuse(self,oldrows,newrows,fill=False,encoding='utf-8-sig',delimiter=',',quote='"',**options):
  old=self.root/'old.csv';new=self.root/'new.csv';self.write_csv(old,oldrows,encoding,delimiter,quote);self.write_csv(new,newrows,encoding,delimiter,quote);a,b=old.read_bytes(),new.read_bytes();self.n+=1;p=self.root/f'reuse{self.n}.json';p.write_text(json.dumps(dict(mode='csvReuse',reference=str(old),input=str(new),output=str(self.root/'output'),fillEmpty=fill,**options)),encoding='utf-8');r=subprocess.run([str(EXE),'--translation-format',str(p)],capture_output=True,text=True,encoding='utf-8',timeout=60);self.assertEqual(r.returncode,0,r.stderr);self.assertEqual((old.read_bytes(),new.read_bytes()),(a,b));result=json.loads(r.stdout)
  with Path(result['output']).open(encoding='utf-8-sig',newline='') as stream:
   sample=stream.read(4096);stream.seek(0);dialect=csv.Sniffer().sniff(sample,delimiters=',;\t');rows=list(csv.DictReader(stream,dialect=dialect))
  return result,rows
 def test_csv_reuse_original_source_rule_and_other_columns(self):
  r,rows=self.reuse([['key','source','Translation'],['A','旧译文','WRONG']],[['extra','key','source','Translation','source_hash'],['keep','A','New source','Existing','0x001'],['stay','X','Source','Unmatched','0x002']]);self.assertEqual(rows[0],dict(extra='keep',key='A',source='New source',Translation='旧译文',source_hash='0x001'));self.assertEqual(rows[1]['Translation'],'Unmatched');self.assertEqual(r['translated'],1)
 def test_csv_reuse_fill_empty_after_overwrite(self):
  r,rows=self.reuse([['key','source','Translation'],['A','','']],[['key','source','Translation'],['A','New A','Existing'],['B','New B','  '],['C','','']],True);self.assertEqual([x['Translation'] for x in rows],['New A','New B','']);self.assertEqual(r['filled'],2)
 def test_csv_reuse_exact_keys_duplicate_last_wins(self):
  r,rows=self.reuse([['key','source','Translation'],['A','first',''],['A','last',''],['','ignored','']],[['key','source','Translation'],['A','x',''],['a','y','keep'],['','z','blank']]);self.assertEqual([x['Translation'] for x in rows],['last','keep','blank']);self.assertEqual(r['duplicates'],1)
 def test_csv_reuse_optional_old_translation_column(self):
  _,rows=self.reuse([['key','source','Translation'],['A','English','中文']],[['key','source','translation'],['A','Source','']],reuseSource='translation');self.assertEqual(rows[0]['translation'],'中文')
 def test_csv_reuse_encodings_and_dialects(self):
  paths=[]
  for encoding,delimiter,quote in [('utf-8-sig',',','"'),('gb18030',';','"'),('utf-16','\t','"'),('utf-16-be',';','\'')]:
   text='中文'+delimiter+' value\r\n下一行';r,rows=self.reuse([['key','source','Translation'],['K',text,'']],[['key','source','Translation'],['K','original','']],encoding=encoding,delimiter=delimiter,quote=quote);self.assertEqual(rows[0]['Translation'],text);paths.append(r['output'])
  self.assertEqual(len(set(paths)),4)
 @unittest.skipUnless(ARGS.gui,'GUI not requested')
 def test_gui_maintenance_and_reuse(self):
  out=self.root/'gui';p=subprocess.run([str(EXE),'--smoke-maintenance',str(self.root),str(out)],capture_output=True,timeout=120);errors=[x.read_text(encoding='utf-8-sig') for x in self.root.glob('*error.txt')];self.assertEqual(p.returncode,0,'\n'.join(errors));result=json.loads(Path(str(out)+'.maintenance-test.json').read_text());self.assertTrue(result['success'])

if __name__=='__main__':
 result=unittest.main(argv=['test_translation_maintenance.py',*EXTRA],exit=False).result
 (RUN/'results.json').write_text(json.dumps(dict(tests=result.testsRun,failures=len(result.failures),errors=len(result.errors),skipped=len(result.skipped),success=result.wasSuccessful()),indent=2),encoding='utf-8');raise SystemExit(0 if result.wasSuccessful() else 1)
