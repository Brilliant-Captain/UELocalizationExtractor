"""Independent binary fixtures exercise the shipped workbench and WebView editor."""
import argparse, csv, hashlib, io, json, struct, subprocess, tempfile, unittest
from pathlib import Path

parser=argparse.ArgumentParser()
parser.add_argument('--exe',required=True);parser.add_argument('--artifacts',required=True);parser.add_argument('--gui',action='store_true')
ARGS,EXTRA=parser.parse_known_args();EXE=Path(ARGS.exe).resolve();BASE=Path(ARGS.artifacts).resolve();BASE.mkdir(parents=True,exist_ok=True)
RUN=Path(tempfile.mkdtemp(prefix='text-workbench-',dir=BASE));MAGIC=bytes.fromhex('0E147475674A03FC4A15909DC3377F1B')
def fs(text):
    data=text.encode('utf-16-le');return struct.pack('<i',-(len(data)//2+1))+data+b'\0\0'
def fixture(path,version=3,rows=None):
    rows=rows if rows is not None else [('UI','HELLO','Hello {0}',0,0,0),('UI','OTHER','Hello {0}',0,123,456),('UI::Quest','A::B','Line\r\n下一行 <lf> 😀',789,234,567)]
    groups={}
    for row in rows:groups.setdefault(row[0],[]).append(row)
    index=struct.pack('<i',len(rows)) if version>=2 else b'';index+=struct.pack('<i',len(groups));pool=[]
    for ns,entries in groups.items():
        if version>=2:index+=struct.pack('<I',entries[0][3])
        index+=fs(ns)+struct.pack('<i',len(entries))
        for _,key,text,nh,kh,sh in entries:
            if version>=2:index+=struct.pack('<I',kh)
            index+=fs(key)+struct.pack('<I',sh)
            if version==0:index+=fs(text)
            else:
                if text not in pool:pool.append(text)
                index+=struct.pack('<i',pool.index(text))
    if version:
        data=MAGIC+bytes([version])+struct.pack('<q',25+len(index))+index+struct.pack('<i',len(pool))
        for text in pool:
            data+=fs(text)
            if version>=2:data+=struct.pack('<i',sum(r[2]==text for r in rows))
    else:data=index
    path.write_bytes(data);return rows
def decode(path):
    stream=io.BytesIO(path.read_bytes())
    def number(fmt):return struct.unpack(fmt,stream.read(struct.calcsize(fmt)))[0]
    def string():
        size=number('<i')
        return stream.read(-size*2)[:-2].decode('utf-16-le') if size<0 else stream.read(size)[:-1].decode('latin1') if size else ''
    head=stream.read(16);version=number('<B') if head==MAGIC else 0
    if head!=MAGIC:stream.seek(0)
    pool=[]
    if version:
        offset=number('<q');pos=stream.tell();stream.seek(offset)
        for _ in range(number('<i')):
            pool.append(string())
            if version>=2:number('<i')
        stream.seek(pos)
    if version>=2:number('<i')
    rows=[]
    for _ in range(number('<i')):
        nh=number('<I') if version>=2 else 0;ns=string()
        for _ in range(number('<i')):
            kh=number('<I') if version>=2 else 0;key=string();sh=number('<I');text=pool[number('<i')] if version else string()
            rows.append((ns,key,text,nh,kh,sh))
    return version,rows

def asset_fixture(path,split=False,partial=False):
    # UE4.26 package summary, import/export maps and a serialized StringTable.
    def i(n):return struct.pack('<i',n)
    def ansi(t):data=t.encode()+b'\0';return i(len(data))+data
    names=b''.join(ansi(t)+i(0) for t in ['Dummy','None','StringTable','Fixture'])
    imports=struct.pack('<qqiii',0,0,0,2,0)
    payload=i(1)+i(0)+i(0)+ansi('FixtureNamespace')+i(2 if partial else 1)+ansi('Greeting')+ansi('Hello <lf>')
    def header(size,no,eo,io):
        data=struct.pack('<Iiiiii',0x9e2a83c1,-7,0,522,0,0)+i(size)+i(0)+struct.pack('<I',0x80000000)
        data+=i(4)+i(no)+i(0)+i(0)+i(1)+i(eo)+i(1)+i(io)+i(0)+i(0)+i(0)+i(0)+i(0)+bytes(16)+i(0)
        data+=(struct.pack('<HHHi',4,26,0,0)+i(0))*2
        return data+i(0)*4+i(0)+struct.pack('<q',size+len(payload))+i(0)*4
    no=len(header(0,0,0,0));io=no+len(names);eo=io+len(imports);size=eo+104
    exports=struct.pack('<iiiiiiiqq',-1,0,0,0,3,0,0,len(payload),size)+bytes(60)
    data=header(size,no,eo,io)+names+imports+exports
    if split:
        path.write_bytes(data);path.with_suffix('.uexp').write_bytes(payload+struct.pack('<I',0x9e2a83c1))
    else:path.write_bytes(data+payload+struct.pack('<I',0x9e2a83c1))

class WorkbenchTests(unittest.TestCase):
    def setUp(self):
        self.root=RUN/self._testMethodName;self.root.mkdir();self.input=self.root/'原文 with spaces.locres';self.output=self.root/'edited.locres';fixture(self.input);self.serial=0
    def run_doc(self,ok=True,**options):
        self.serial+=1;request=self.root/f'request-{self.serial}.json';request.write_text(json.dumps(dict(input=str(self.input),**options),ensure_ascii=False),encoding='utf-8')
        before=hashlib.sha256(self.input.read_bytes()).digest()
        process=subprocess.run([str(EXE),'--text-workbench',str(request)],capture_output=True,text=True,encoding='utf-8',timeout=60)
        self.assertEqual(hashlib.sha256(self.input.read_bytes()).digest(),before,'Source changed')
        if ok:self.assertEqual(process.returncode,0,process.stderr);return json.loads(process.stdout)
        self.assertNotEqual(process.returncode,0,process.stdout);return process.stderr
    def save(self,**options):return self.run_doc(output=str(self.output),**options)
    def test_all_versions_unicode_zero_hash_shared_strings(self):
        for version in range(4):
            with self.subTest(version=version):
                expected=fixture(self.input,version);self.save(edits=[dict(id=0,text='译文\n{0}\t<lf> 😀')]);v,rows=decode(self.output)
                self.assertEqual(v,version);self.assertEqual(rows[0][2],'译文\n{0}\t<lf> 😀');self.assertEqual(rows[1][2],expected[1][2]);self.assertEqual(rows[2][2],expected[2][2]);self.assertEqual([r[5] for r in rows],[r[5] for r in expected])
                if version>=2:self.assertEqual([(r[3],r[4]) for r in rows],[(r[3],r[4]) for r in expected])
    def test_empty_documents(self):
        for version in range(4):
            fixture(self.input,version,[]);self.assertEqual(self.save()['total'],0);self.assertEqual(decode(self.output),(version,[]))
    def test_legacy_magic_header(self):
        fixture(self.input,0);self.input.write_bytes(MAGIC+b'\0'+self.input.read_bytes());self.save();self.assertTrue(self.output.read_bytes().startswith(MAGIC+b'\0'))
    def test_save_original_rejected(self):self.run_doc(ok=False,output=str(self.input))
    def test_wrong_output_extension(self):self.run_doc(ok=False,output=str(self.root/'wrong.txt'))
    def test_duplicate_identity_rejected(self):
        fixture(self.input,3,[('A','K','One',1,2,3),('A','K','Two',1,2,4)]);self.run_doc(ok=False)
    def test_colon_identity_not_ambiguous(self):
        fixture(self.input,3,[('A::B','C','One',1,2,3),('A','B::C','Two',4,5,6)]);self.assertEqual(self.save()['total'],2)
    def test_truncation(self):
        original=self.input.read_bytes()
        for size in [0,1,4,16,18,24,len(original)-1]:
            with self.subTest(size=size):self.input.write_bytes(original[:size]);self.run_doc(ok=False)
    def test_invalid_pool(self):
        for value in [-2,0,2**40]:
            fixture(self.input);data=bytearray(self.input.read_bytes());struct.pack_into('<q',data,17,value);self.input.write_bytes(data);self.run_doc(ok=False)
    def test_invalid_version(self):
        data=bytearray(self.input.read_bytes());data[16]=4;self.input.write_bytes(data);self.run_doc(ok=False)
    def test_embedded_nul_rejected(self):self.run_doc(ok=False,edits=[dict(id=0,text='bad\0text')])
    def test_undo_redo(self):
        row=self.run_doc(edits=[dict(id=0,text='Edited')],commands=[dict(op='undo')])['rows'][0];self.assertEqual(row['text'],'Hello {0}')
        row=self.run_doc(edits=[dict(id=0,text='Edited')],commands=[dict(op='undo'),dict(op='redo')])['rows'][0];self.assertEqual(row['text'],'Edited')
    def test_add_delete_undo(self):
        commands=[dict(op='add',namespace='UI',key='NEW',text='New'),dict(op='delete',ids=[0]),dict(op='undo')]
        result=self.save(commands=commands);self.assertEqual(result['total'],4);self.assertEqual(decode(self.output)[1][2][3],0)
    def test_add_duplicate_rejected(self):self.run_doc(ok=False,commands=[dict(op='add',namespace='UI',key='HELLO',text='New')])
    def test_filtered_replace(self):
        result=self.run_doc(commands=[dict(op='replace',query=dict(search='OTHER',column='key'),find='Hello',replacement='你好')]);self.assertEqual([r['text'] for r in result['rows'][:2]],['Hello {0}','你好 {0}'])
    def test_literal_replacement_dollar(self):
        result=self.run_doc(commands=[dict(op='replace',query={},find='Hello',replacement='$1')]);self.assertEqual(result['rows'][0]['text'],'$1 {0}')
    def test_invalid_regex(self):self.run_doc(ok=False,query=dict(regex=True,search='['))
    def test_filter_sort_page(self):
        fixture(self.input,3,[('N',f'K{i:04}',f'Text {i}',0,0,i) for i in range(235)])
        result=self.run_doc(query=dict(page=2,pageSize=100));self.assertEqual((result['matched'],len(result['rows'])),(235,35))
        result=self.run_doc(query=dict(search='K000',column='key',invert=True));self.assertEqual(result['matched'],225)
    def test_csv_roundtrip_empty_and_multiline(self):
        path=self.root/'edit.csv';self.run_doc(exportCsv=str(path))
        with path.open(encoding='utf-8-sig',newline='') as f:rows=list(csv.reader(f))
        rows[1][4]='';rows[2][4]='带有,"引号"\r\nNext'
        with path.open('w',encoding='utf-8-sig',newline='') as f:csv.writer(f).writerows(rows)
        self.save(importCsv=str(path));actual=decode(self.output)[1];self.assertEqual(actual[0][2],'');self.assertEqual(actual[1][2],rows[2][4]);self.assertEqual(actual[1][5],456)
    def test_csv_mismatch_atomic(self):
        path=self.root/'edit.csv';self.run_doc(exportCsv=str(path));data=path.read_text(encoding='utf-8-sig');path.write_text(data.replace('Hello {0}','Wrong'),encoding='utf-8');self.run_doc(ok=False,importCsv=str(path),output=str(self.output));self.assertFalse(self.output.exists())
    def test_merge_text_preserves_hashes(self):
        old=self.root/'old.locres';fixture(old,3,[('UI','HELLO','译文',98,97,96)]);self.save(merge=dict(path=str(old),mode='text'));self.assertEqual(decode(self.output)[1][0],('UI','HELLO','译文',0,0,0))
    def test_merge_append_and_version(self):
        old=self.root/'old.locres';fixture(old,2,[('UI','NEW','追加',98,97,96)]);self.save(merge=dict(path=str(old),mode='append'));rows=decode(self.output)[1];new=next(r for r in rows if r[1]=='NEW');self.assertEqual(new[3],0);self.assertEqual(new[5],96);self.assertNotEqual(new[4],97)
    def test_merge_hashes_scope(self):
        old=self.root/'old.locres';fixture(old,3,[('UI','HELLO','Hello {0}',98,97,96),('UI','OTHER','Other',98,88,77)])
        self.save(merge=dict(path=str(old),mode='hashSame'));rows=decode(self.output)[1];self.assertEqual(rows[0][3:],(98,97,96));self.assertEqual(rows[1][3:],(98,123,456))
    def test_previous_hash_mark_does_not_expand_next_merge(self):
        old=self.root/'old.locres';fixture(old,3,[('UI','HELLO','DIFFERENT',98,97,96)])
        self.save(commands=[dict(op='hashes',id=0,namespaceHash=12,keyHash=13,sourceHash=14),dict(op='merge',path=str(old),mode='hashSame')]);self.assertEqual(decode(self.output)[1][0][3:],(12,13,14))
    def test_identity_rehash_keeps_source(self):
        self.save(rehash='identity');rows=decode(self.output)[1];self.assertNotEqual(rows[0][3],0);self.assertEqual([r[5] for r in rows],[0,456,567])
    def test_clear_hashes_exactly(self):
        self.save(commands=[dict(op='hashes',id=1,namespaceHash=0,keyHash=0,sourceHash=0)]);self.assertEqual(decode(self.output)[1][1][3:],(0,0,0))
    def asset_case(self,extension='.uasset',split=False):
        self.input=self.root/('Fixture'+extension);asset_fixture(self.input,split)
        value='中文\r\nNew literal <lf> 😀'
        self.output=self.root/'edited'/self.input.name
        side=self.input.with_suffix('.ubulk');side.write_bytes(b'original bulk sidecar')
        originals={p:p.read_bytes() for p in self.root.glob('Fixture.*')}
        result=self.save(edits=[dict(id=0,text=value)])
        self.assertTrue(result['canSave']);self.assertEqual(result['rows'][0]['text'],value)
        for p,before in originals.items():self.assertEqual(p.read_bytes(),before)
        self.assertEqual(self.output.with_suffix('.ubulk').read_bytes(),side.read_bytes())
        payload=self.output.with_suffix('.uexp') if split else self.output
        self.assertIn(value.encode('utf-16-le'),payload.read_bytes())
    def test_asset_inline_roundtrip(self):self.asset_case()
    def test_asset_split_with_sidecars(self):self.asset_case(split=True)
    def test_umap_roundtrip(self):self.asset_case('.umap',True)
    def test_asset_missing_sidecar(self):
        self.input=self.root/'Fixture.uasset';asset_fixture(self.input,True);self.input.with_suffix('.uexp').unlink();self.run_doc(ok=False)
    def test_partial_asset_is_readonly(self):
        self.input=self.root/'Fixture.uasset';asset_fixture(self.input,partial=True)
        self.assertFalse(self.run_doc()['canSave']);self.run_doc(ok=False,output=str(self.root/'new'/'Fixture.uasset'))
    def test_asset_existing_output_directory_rejected(self):
        self.input=self.root/'Fixture.uasset';asset_fixture(self.input)
        self.run_doc(ok=False,output=str(self.root/'Existing.uasset'));self.assertFalse((self.root/'Existing.uasset').exists())
    def test_default_page_size_150(self):
        fixture(self.input,3,[('N',f'K{i:04}',f'Text {i}',0,0,i) for i in range(350)])
        r=self.run_doc();self.assertEqual((r['pageSize'],len(r['rows'])),(150,150))
        r=self.run_doc(query=dict(page=2));self.assertEqual((r['page'],r['rows'][0]['id'],len(r['rows'])),(2,300,50))
    def test_custom_page_size_and_bounds(self):
        fixture(self.input,3,[('N',f'K{i:04}',f'Text {i}',0,0,i) for i in range(350)])
        r=self.run_doc(query=dict(page=999,pageSize=75));self.assertEqual((r['page'],r['rows'][0]['id'],len(r['rows'])),(4,300,50))
        r=self.run_doc(query=dict(page=-5,pageSize=0));self.assertEqual((r['page'],r['pageSize'],len(r['rows'])),(0,1,1))
        r=self.run_doc(query=dict(pageSize=99999));self.assertEqual(r['pageSize'],5000)
        r=self.run_doc(query=dict(page=999,pageSize=75,search='no matching entry'));self.assertEqual((r['page'],r['matched'],len(r['rows'])),(0,0,0))
    def test_export_plain_txt(self):
        path=self.root/'plain.txt';self.run_doc(export=dict(path=str(path),format='txt'))
        self.assertEqual(path.read_text(encoding='utf-8').splitlines(),['Hello {0}','Hello {0}','Line<cf>下一行 <lf> 😀'])
    def test_export_named_txt(self):
        path=self.root/'names.txt';self.run_doc(export=dict(path=str(path),format='txtNames'))
        lines=path.read_text(encoding='utf-8').splitlines();self.assertTrue(lines[0].startswith('[~NAMES-INCLUDED~]'));self.assertEqual(lines[1],'UI::HELLO=Hello {0}');self.assertEqual(lines[3],'UI::Quest::A::B=Line<cf>下一行 <lf> 😀')
    def test_export_json_keeps_text_hashes_and_dirty_state(self):
        path=self.root/'full.json';r=self.run_doc(edits=[dict(id=0,text='中文\r\n<lf> 😀')],export=dict(path=str(path),format='json'))
        content=json.loads(path.read_text(encoding='utf-8'));self.assertEqual(content['entries'][0]['text'],'中文\r\n<lf> 😀');self.assertEqual(content['entries'][0]['original'],'Hello {0}');self.assertEqual(content['entries'][0]['sourceHash'],0);self.assertTrue(r['dirty']);self.assertNotIn('input',content)
    def test_export_includes_document_beyond_current_page(self):
        fixture(self.input,3,[('N',f'K{i:04}',f'Text {i}',0,0,i) for i in range(350)])
        for fmt,ext in [('csv','csv'),('txt','txt'),('txtNames','txt'),('json','json')]:
            path=self.root/(fmt+'.'+ext);r=self.run_doc(query=dict(page=2,pageSize=75),export=dict(path=str(path),format=fmt));self.assertEqual(len(r['rows']),75)
            if fmt=='json':self.assertEqual(len(json.loads(path.read_text(encoding='utf-8'))['entries']),350)
            elif fmt=='csv':
                with path.open(encoding='utf-8-sig',newline='') as f:self.assertEqual(len(list(csv.reader(f))),351)
            else:self.assertEqual(len(path.read_text(encoding='utf-8').splitlines()),350+(fmt=='txtNames'))
    def test_export_invalid_format_preserves_existing_file(self):
        path=self.root/'existing.txt';path.write_text('KEEP',encoding='utf-8');self.run_doc(ok=False,export=dict(path=str(path),format='bad'));self.assertEqual(path.read_text(),'KEEP');self.run_doc(ok=False,export=dict(path=str(path),format='json'));self.assertEqual(path.read_text(),'KEEP')
    def test_export_atomic_replace_and_cleanup(self):
        path=self.root/'existing.json';path.write_text('OLD',encoding='utf-8');self.run_doc(export=dict(path=str(path),format='json'));self.assertEqual(len(json.loads(path.read_text(encoding='utf-8'))['entries']),3);self.assertFalse(list(self.root.glob('.text-export-*')))
        folder=self.root/'folder.txt';folder.mkdir();self.run_doc(ok=False,export=dict(path=str(folder),format='txt'));self.assertTrue(folder.is_dir());self.assertFalse(list(self.root.glob('.text-export-*')))
    @unittest.skipUnless(ARGS.gui,'GUI not requested')
    def test_webview_native_drop_paging_and_exports(self):
        fixture(self.input,3,[('N',f'K{i:04}',f'Text {i}',0,0,i) for i in range(350)])
        output=self.root/'gui';process=subprocess.run([str(EXE),'--smoke-text-ux',str(self.input),str(output)],capture_output=True,timeout=90)
        errors=[p.read_text(encoding='utf-8-sig') for p in self.root.glob('*error.txt')]
        self.assertEqual(process.returncode,0,'\n'.join(errors));result=json.loads(Path(str(output)+'.text-ux.json').read_text(encoding='utf-8-sig'));self.assertTrue(result['success']);self.assertTrue(result['nativeFileDrop']);self.assertEqual(result['layoutChecks'],8)
    @unittest.skipUnless(ARGS.gui,'GUI not requested')
    def test_webview_edit_filter_undo_and_layout(self):
        output=self.root/'gui';process=subprocess.run([str(EXE),'--smoke-text',str(self.input),str(output)],capture_output=True,timeout=90)
        errors=[p.read_text(encoding='utf-8-sig') for p in self.root.glob('*error.txt')]
        self.assertEqual(process.returncode,0,'\n'.join(errors));result=json.loads(Path(str(output)+'.text-test.json').read_text(encoding='utf-8-sig'));self.assertTrue(result['success']);self.assertEqual(result['layoutChecks'],8)

if __name__=='__main__':
    result=unittest.main(argv=['test_text_workbench.py',*EXTRA],exit=False).result
    (RUN/'results.json').write_text(json.dumps(dict(tests=result.testsRun,failures=len(result.failures),errors=len(result.errors),skipped=len(result.skipped),success=result.wasSuccessful()),indent=2),encoding='utf-8')
    raise SystemExit(0 if result.wasSuccessful() else 1)
