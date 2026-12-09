"""Black-box CLI and GUI regression tests; no production parser imports."""
import argparse,json,os,struct,subprocess,tempfile,unittest,zlib,math,shutil,csv,hashlib
from pathlib import Path
P=argparse.ArgumentParser();P.add_argument('--cli',required=True);P.add_argument('--gui');P.add_argument('--artifacts',required=True)
ARGS,EXTRA=P.parse_known_args();CLI=Path(ARGS.cli).resolve();GUI=Path(ARGS.gui).resolve() if ARGS.gui else None
BASE=Path(ARGS.artifacts).resolve();BASE.mkdir(parents=True,exist_ok=True)
RUN=Path(tempfile.mkdtemp(prefix='run-',dir=BASE));MAGIC=bytes.fromhex('0e147475674a03fc4a15909dc3377f1b')
K='0123456789ABCDEF0123456789ABCDEF';K2='FEDCBA9876543210FEDCBA9876543210'
def fstring(s,utf8=False):
    if not s:return struct.pack('<i',0)
    if utf8 or s.isascii():
        b=s.encode('utf-8')+b'\0';return struct.pack('<i',len(b))+b
    b=s.encode('utf-16le')+b'\0\0';return struct.pack('<i',-len(b)//2)+b
def ftext(ns,key,source,utf8=False):return struct.pack('<IB',0,0)+fstring(ns,utf8)+fstring(key,utf8)+fstring(source,utf8)
def fixture(path,records,utf8=False):path.write_bytes(b'\0'*64+(b'\0'*64).join(ftext(*row,utf8=utf8) for row in records)+b'\0'*64)
def source_crc(s):
    raw=s.encode('utf-16le');return zlib.crc32(b''.join(raw[i:i+2]+b'\0\0' for i in range(0,len(raw),2)))
def read_locres(path):
    b=path.read_bytes()
    def string(p):
        n=struct.unpack_from('<i',b,p)[0];p+=4
        if not n:return '',p
        width=1 if n>0 else 2;end=p+abs(n)*width
        assert b[end-width:end]==bytes(width)
        return b[p:end-width].decode('utf-8' if n>0 else 'utf-16le'),end
    version=b[16] if b.startswith(MAGIC) else 0;pool=[]
    if version:
        assert version==1;p=struct.unpack_from('<q',b,17)[0];count=struct.unpack_from('<i',b,p)[0];p+=4
        for _ in range(count):s,p=string(p);pool.append(s)
        p=25
    else:p=0
    count=struct.unpack_from('<I',b,p)[0];p+=4;out={}
    for _ in range(count):
        ns,p=string(p);size=struct.unpack_from('<I',b,p)[0];p+=4
        for _ in range(size):
            key,p=string(p);h=struct.unpack_from('<I',b,p)[0];p+=4
            if version:idx=struct.unpack_from('<i',b,p)[0];p+=4;s=pool[idx]
            else:s,p=string(p)
            assert (ns,key) not in out;out[ns,key]=(h,s)
    return out
def write_reference(path,records,version=1):
    groups={};pool=[]
    for ns,key,h,text in records:
        if text not in pool:pool.append(text)
        item=(struct.pack('<I',0) if version>=2 else b'')+fstring(key)+struct.pack('<I',h)
        item+=struct.pack('<i',pool.index(text)) if version else fstring(text)
        groups.setdefault(ns,[]).append(item)
    body=(struct.pack('<I',len(records)) if version>=2 else b'')+struct.pack('<I',len(groups))
    for ns,entries in groups.items():body+=(struct.pack('<I',0) if version>=2 else b'')+fstring(ns)+struct.pack('<I',len(entries))+b''.join(entries)
    if not version:blob=body
    else:
        strings=struct.pack('<I',len(pool))+b''.join(fstring(text)+(struct.pack('<i',1) if version>=2 else b'') for text in pool)
        blob=MAGIC+bytes([version])+struct.pack('<q',25+len(body))+body+strings
    path.write_bytes(blob)
def write_native_pe(path,records,mode='textkey',machine=0x8664,clobber=False,branch=False):
    # Minimal on-disk PE fixture. It is only decoded, never executed.
    image=bytearray(0x2400);image[:2]=b'MZ';struct.pack_into('<I',image,0x3c,0x80);image[0x80:0x84]=b'PE\0\0'
    struct.pack_into('<HHIIIHH',image,0x84,machine,3,0,0,0,240,0x2022)
    optional=0x98;struct.pack_into('<H',image,optional,0x20b);struct.pack_into('<Q',image,optional+24,0x140000000)
    struct.pack_into('<II',image,optional+32,0x1000,0x200);struct.pack_into('<II',image,optional+56,0x6000,0x200);struct.pack_into('<I',image,optional+108,16)
    sections=[(b'.text',0x1000,0x1000,0x200,0x60000020),(b'.rdata',0x1000,0x3000,0x1200,0x40000040),(b'.pdata',0x200,0x5000,0x2200,0x40000040)]
    for n,(name,size,va,off,flags) in enumerate(sections):struct.pack_into('<8sIIIIIIHHI',image,0x188+n*40,name,size,va,size,off,0,0,0,0,flags)
    image[0x200:0x1200]=b'\xcc'*0x1000;image[0x1000]=0xc3;image[0x1010]=0xc3
    strings={};cursor=0
    def address(text):
        nonlocal cursor
        if text not in strings:
            raw=(text+'\0').encode('utf-16le');strings[text]=0x3000+cursor;image[0x1200+cursor:0x1200+cursor+len(raw)]=raw;cursor+=len(raw)
        return strings[text]
    code_at=0;functions=[]
    for ns,key,source in records:
        start=0x1000+code_at;code=bytearray()
        def lea(prefix,target):code.extend(prefix+struct.pack('<i',target-(start+len(code)+7)))
        def call(target):code.extend(b'\xe8'+struct.pack('<i',target-(start+len(code)+5)))
        code.extend(b'\x48\x83\xec\x58')
        if mode=='textkey':
            lea(b'\x48\x8d\x15',address(key));code.extend(b'\x48\x8d\x4c\x24\x20');call(0x1e00)
            lea(b'\x48\x8d\x15',address(ns));code.extend(b'\x48\x8d\x4c\x24\x28');call(0x1e00)
            lea(b'\x4c\x8d\x0d',address(source));code.extend(b'\x4c\x8d\x44\x24\x20\x48\x8d\x54\x24\x28')
        else:
            lea(b'\x4c\x8d\x0d',address(key));lea(b'\x4c\x8d\x05',address(ns));lea(b'\x48\x8d\x15',address(source))
        code.extend(b'\x48\x8d\x4c\x24\x30')
        if clobber:code.extend(b'\x45\x31\xc0')
        if branch:code.extend(b'\x75\x00')
        call(0x1e10);code.extend(b'\x48\x83\xc4\x58\xc3')
        image[0x200+code_at:0x200+code_at+len(code)]=code;functions.append((start,start+len(code)));code_at=(code_at+len(code)+15)//16*16
    assert cursor<0x1000 and code_at<0xe00
    for i,(a,b) in enumerate(functions):struct.pack_into('<III',image,0x2200+i*12,a,b,0)
    struct.pack_into('<II',image,optional+112+3*8,0x5000,len(functions)*12)
    path.write_bytes(image)
def write_flow_pe(path,mode):
    write_native_pe(path,[('Seed','First','First'),('Seed','Second','Second')])
    image=bytearray(path.read_bytes());cursor=0x3400;strings={};code=bytearray();start=0x1600;labels={};fixups=[]
    def addr(text):
        nonlocal cursor
        if text not in strings:
            raw=(text+'\0').encode('utf-16le');strings[text]=cursor;off=cursor-0x3000+0x1200;image[off:off+len(raw)]=raw;cursor+=len(raw)
        return strings[text]
    def lea(prefix,text):code.extend(prefix+struct.pack('<i',addr(text)-(start+len(code)+7)))
    def call(target):code.extend(b'\xe8'+struct.pack('<i',target-(start+len(code)+5)))
    def jump(label,conditional=False):
        prefix=b'\x0f\x84' if conditional else b'\xe9';code.extend(prefix);fixups.append((len(code),label));code.extend(bytes(4))
    def key_and_namespace(key):
        lea(b'\x48\x8d\x15',key);code.extend(b'\x48\x8d\x4c\x24\x20');call(0x1e00)
        lea(b'\x48\x8d\x15','Interaction');code.extend(b'\x48\x8d\x4c\x24\x28');call(0x1e00)
    code.extend(b'\x48\x83\xec\x58')
    if mode=='conditional':
        code.extend(b'\x45\x84\xe4');lea(b'\x48\x8d\x15','Gather.Loot');lea(b'\x48\x8d\x05','Gather.Allowed');code.extend(b'\x48\x0f\x44\xd0\x48\x8d\x4c\x24\x20');call(0x1e00)
        lea(b'\x48\x8d\x15','Interaction');code.extend(b'\x48\x8d\x4c\x24\x28');call(0x1e00)
        lea(b'\x4c\x8d\x0d','Loot');lea(b'\x48\x8d\x05','Gather');code.extend(b'\x45\x84\xe4\x4c\x0f\x44\xc8')
    else:
        code.extend(b'\x85\xdb');jump('other',True);key_and_namespace('Branch.A');lea(b'\x4c\x8d\x0d','Source A');jump('merge')
        labels['other']=len(code);key_and_namespace('Branch.B');lea(b'\x4c\x8d\x0d','Source B');labels['merge']=len(code)
    code.extend(b'\x4c\x8d\x44\x24\x20\x48\x8d\x54\x24\x28\x48\x8d\x4c\x24\x30');call(0x1e10);code.extend(b'\x48\x83\xc4\x58\xc3')
    for off,label in fixups:struct.pack_into('<i',code,off,labels[label]-(off+4))
    assert len(code)<0x800;image[0x800:0x800+len(code)]=code;struct.pack_into('<III',image,0x2218,start,start+len(code),0);struct.pack_into('<I',image,0x98+112+3*8+4,36);path.write_bytes(image)
class ExtractionTests(unittest.TestCase):
    def setUp(self):
        self.root=RUN/self._testMethodName;self.root.mkdir();self.assets=self.root/'资源 输入';self.assets.mkdir();self.output=self.root/'输出 结果.locres'
    def call(self,*extra,code=0,output=None):
        out=output or self.output
        result=subprocess.run([str(CLI),str(self.assets),str(out),'-all-uexps','--json-progress',*extra],capture_output=True,timeout=30)
        self.assertEqual(result.returncode,code,(result.stdout+result.stderr).decode('utf-8',errors='replace'))
        return json.loads(Path(str(out)+'.report.json').read_text(encoding='utf-8'))
    def test_namespaces_and_duplicate_origins(self):
        fixture(self.assets/'sample.uexp',[('A',K,'Same source'),('B',K,'Other source'),('A',K,'Same source')])
        report=self.call();table=read_locres(self.output)
        self.assertEqual(set(table),{('A',K),('B',K)});self.assertEqual(report['stats']['duplicates_removed'],1)
        self.assertEqual(len(report['entries'][0]['variants'][0]['origins']),2)
        self.assertEqual(report['conflict_outputs'],[])
    def test_conflict_skip_keeps_other_entries(self):
        fixture(self.assets/'sample.uexp',[('',K,'Old source'),('',K,'New source'),('',K2,'Unambiguous')])
        report=self.call(code=2);self.assertEqual(set(read_locres(self.output)),{('',K2)})
        self.assertEqual(report['stats']['conflicts'],1)
        self.assertEqual({v['source'] for v in report['conflicts'][0]['variants']},{'Old source','New source'})
        for v in report['conflicts'][0]['variants']:self.assertEqual(int(v['source_hash'],16),source_crc(v['source']))
    def test_conflict_order_does_not_choose_source(self):
        reports=[];candidate_bytes=None
        for order in [('Old source','New source'),('New source','Old source')]:
            fixture(self.assets/'sample.uexp',[('',K,s) for s in order]);reports.append(self.call(code=2))
            self.assertFalse(self.output.exists())
            current=[Path(f['path']).read_bytes() for f in reports[-1]['conflict_outputs']]
            if candidate_bytes is not None:self.assertEqual(current,candidate_bytes)
            candidate_bytes=current
        self.assertEqual([[v['source'] for v in x['conflicts'][0]['variants']] for x in reports],[['New source','Old source']]*2)
    def test_strict_preserves_previous_output(self):
        fixture(self.assets/'sample.uexp',[('',K,'Old source'),('',K,'New source'),('',K2,'Unique')]);self.output.write_bytes(b'PREVIOUS')
        report=self.call('--conflict-policy=error',code=2)
        self.assertEqual(self.output.read_bytes(),b'PREVIOUS');self.assertFalse(report['output_written']);self.assertEqual(report['stats']['exported_entries'],0)
    def test_utf16_text_and_crc_are_preserved(self):
        source='Café, "原文"\r\n第二行 🚀'
        fixture(self.assets/'中文.uexp',[('界面',K,source)])
        self.call();self.assertEqual(read_locres(self.output),{('界面',K):(source_crc(source),source)})
    def test_utf8_fstring_is_preserved(self):
        source='Café — 中文'
        fixture(self.assets/'utf8.uexp',[('UI',K,source)],utf8=True)
        self.call();self.assertEqual(read_locres(self.output)[('UI',K)],(source_crc(source),source))
    def test_blueprint_utf8_text(self):
        source='Café 蓝图 — 原文'
        def literal(s):return b'\x1f'+s.encode('utf-8')+b'\0'
        (self.assets/'blueprint.uexp').write_bytes(b'\x7f'*64+b'\x29\x01'+literal(source)+literal(K)+literal('UI')+b'\x7f'*64)
        self.call();self.assertEqual(read_locres(self.output)[('UI',K)],(source_crc(source),source))
    def test_raw_signature_scope_for_standalone_uexp(self):
        body=b'FixtureSignature'+b'\x7f'*64+fstring('')+fstring(K)+fstring('Raw source')+b'\x7f'*64
        (self.assets/'raw.uexp').write_bytes(body)
        self.call('-raw-text-signatures=MissingSignature',code=3)
        self.call('-raw-text-signatures=FixtureSignature')
        self.assertEqual(read_locres(self.output)[('',K)][1],'Raw source')
    def test_conflict_locres_contains_every_variant(self):
        records=[('UI',K,'Old source'),('UI',K,'New source'),('Quest',K,'Alpha'),('Quest',K,'Beta'),('Quest',K,'Gamma'),('Main',K2,'Normal')]
        fixture(self.assets/'sample.uexp',records)
        output=self.root/'Game.en.locres';report=self.call(output=output,code=2)
        self.assertEqual(read_locres(output),{('Main',K2):(source_crc('Normal'),'Normal')})
        outputs=report['conflict_outputs'];self.assertEqual(len(outputs),3)
        self.assertEqual([Path(f['path']).name for f in outputs],['Game.en.conflicts.locres','Game.en.conflicts.2.locres','Game.en.conflicts.3.locres'])
        actual=set()
        for f in outputs:
            table=read_locres(Path(f['path']));self.assertEqual(len(table),f['entries'])
            for (ns,key),(crc,source) in table.items():
                self.assertEqual(crc,source_crc(source));actual.add((ns,key,source))
        self.assertEqual(actual,set(records[:-1]));self.assertEqual(report['stats']['conflict_entries_exported'],5)
        for group in report['conflicts']:
            for variant in group['variants']:
                candidate=read_locres(Path(variant['candidate_file']))
                self.assertEqual(candidate[group['namespace'],group['key']],(int(variant['source_hash'],16),variant['source']))
    def test_txt_normal_output_has_conflict_locres(self):
        fixture(self.assets/'sample.uexp',[('',K,'Old source'),('',K,'New source'),('',K2,'Normal')])
        output=self.root/'Game.txt';report=self.call(output=output,code=2)
        self.assertTrue(output.exists());self.assertIn('Normal',output.read_text(encoding='utf-8'))
        self.assertEqual(len(report['conflict_outputs']),2)
        self.assertEqual({read_locres(Path(f['path']))['',K][1] for f in report['conflict_outputs']},{'Old source','New source'})
    def test_conflict_locres_legacy_roundtrip(self):
        fixture(self.assets/'sample.uexp',[('UI',K,'Café 中文'),('UI',K,'Another\r\nsource')])
        report=self.call(code=2)
        for n,entry in enumerate(report['conflict_outputs']):
            candidate=Path(entry['path']);txt=self.root/f'candidate-{n}.txt';again=self.root/f'candidate-{n}.locres'
            for args in [(candidate,txt),(txt,again)]:
                p=subprocess.run([str(CLI),*map(str,args)],capture_output=True,timeout=15);self.assertEqual(p.returncode,0,p.stderr)
            self.assertEqual(read_locres(candidate),read_locres(again))
    def test_all_conflicts_strict_still_exports_candidates(self):
        fixture(self.assets/'sample.uexp',[('',K,'Old source'),('',K,'New source')]);self.output.write_bytes(b'PREVIOUS')
        report=self.call('--conflict-policy=error',code=2)
        self.assertEqual(self.output.read_bytes(),b'PREVIOUS');self.assertFalse(report['output_written'])
        self.assertEqual(len(report['conflict_outputs']),2);self.assertEqual(report['stats']['conflict_entries_exported'],2)
        self.assertEqual({read_locres(Path(f['path']))['',K][1] for f in report['conflict_outputs']},{'Old source','New source'})
    def test_conflict_locres_old_format(self):
        fixture(self.assets/'sample.uexp',[('',K,'Old source'),('',K,'New source')]);report=self.call('-old',code=2)
        for entry in report['conflict_outputs']:
            p=Path(entry['path']);self.assertFalse(p.read_bytes().startswith(MAGIC));self.assertEqual(len(read_locres(p)),1)
    def test_utf8_rejects_binary_without_losing_valid_text(self):
        # Nonzero separators avoid creating unrelated valid FText headers.
        records=[('UI',K,'Café — 中文'),('UI',K2,'Tabs\tline\r\nnext\x1c')]
        body=(b'\x7f'*64)+ftext('UI','BADZERO','embedded\0zero',utf8=True)+(b'\x7f'*64)
        body+=ftext('UI','BADCTRL','binary\x02payload',utf8=True)+(b'\x7f'*64)
        body+=ftext('UI','BADDEL','binary\x7fpayload',utf8=True)+(b'\x7f'*64)
        body+=ftext('UI','BADUTF8','bad!',utf8=True).replace(b'bad!',b'bad\xff')+(b'\x7f'*64)
        body+=b''.join(ftext(*row,utf8=True)+(b'\x7f'*64) for row in records)
        (self.assets/'mixed.uexp').write_bytes(body)
        self.call()
        table=read_locres(self.output)
        self.assertEqual(table,{(ns,key):(source_crc(source),source) for ns,key,source in records})
    def test_baseline_categories_and_translation_reference(self):
        reference=self.root/'旧词表.locres'
        records=[('UI',K,source_crc('Original'),'旧译文, "保留"'),('UI',K2,source_crc('Same'),'已有中文'),('Missing','Removed',source_crc('Absent'),'旧记录')]
        write_reference(reference,records)
        fixture(self.assets/'sample.uexp',[('UI',K,'Updated'),('UI',K2,'Same'),('Other',K,'New entry')])
        report=self.call('--baseline',str(reference));comparison=report['comparison']
        self.assertEqual(comparison['counts'],{'baseline_entries':3,'added':1,'source_changed':1,'unchanged':1,'not_scanned':1,'scan_conflict_groups':0})
        changed=next(x for x in comparison['rows'] if x['status']=='source_changed')
        self.assertEqual(changed['baseline']['text'],'旧译文, "保留"');self.assertEqual(changed['current']['variants'][0]['source'],'Updated')
        outputs={Path(x['path']).name:read_locres(Path(x['path'])) for x in comparison['locres_outputs']}
        self.assertEqual(outputs[self.output.stem+'.changed.locres'],{('UI',K):(source_crc('Updated'),'Updated')})
        self.assertEqual(outputs[self.output.stem+'.added.locres'],{('Other',K):(source_crc('New entry'),'New entry')})
        with Path(comparison['csv']).open(encoding='utf-8-sig',newline='') as f:rows=list(csv.DictReader(f))
        self.assertEqual(len(rows),4);self.assertEqual(next(x for x in rows if x['status']=='source_changed')['baseline_text'],'旧译文, "保留"')
        self.assertEqual(read_locres(reference),{(ns,key):(h,text) for ns,key,h,text in records})
    def test_baseline_supported_versions(self):
        fixture(self.assets/'sample.uexp',[('命名空间',K,'Café 中文')])
        for version in [0,1,2,3]:
            with self.subTest(version=version):
                reference=self.root/f'old-v{version}.locres';write_reference(reference,[('命名空间',K,source_crc('Café 中文'),'原有译文')],version)
                report=self.call('--baseline='+str(reference))
                self.assertEqual(report['comparison']['baseline_version'],version)
                self.assertEqual(report['comparison']['counts']['unchanged'],1)
                self.assertEqual(report['comparison']['locres_outputs'],[])
    def test_baseline_and_scan_conflicts_remain_separate(self):
        reference=self.root/'old.locres';write_reference(reference,[('UI',K,source_crc('Old source'),'旧译文'),('UI',K2,source_crc('Previous'),'另一译文')])
        fixture(self.assets/'sample.uexp',[('UI',K,'Old source'),('UI',K,'New source'),('UI',K2,'Alpha'),('UI',K2,'Beta')])
        report=self.call('--baseline',str(reference),code=2)
        self.assertEqual(report['stats']['conflicts'],2)
        counts=report['comparison']['counts'];self.assertEqual(counts['unchanged'],1);self.assertEqual(counts['source_changed'],1);self.assertEqual(counts['scan_conflict_groups'],2)
        self.assertEqual(report['comparison']['locres_outputs'],[])
        self.assertTrue(all(x['has_scan_conflict'] for x in report['comparison']['rows']))
    def test_baseline_invalid_input_preserves_output(self):
        fixture(self.assets/'sample.uexp',[('UI',K,'Current')]);self.output.write_bytes(b'PREVIOUS')
        reference=self.root/'bad.locres'
        for data in [b'',b'bad',MAGIC+b'\x04'+bytes(30),MAGIC+b'\x01'+struct.pack('<q',99999)+bytes(8)]:
            reference.write_bytes(data)
            p=subprocess.run([str(CLI),str(self.assets),str(self.output),'-all-uexps','--baseline',str(reference)],capture_output=True,timeout=15)
            self.assertEqual(p.returncode,1,p.stderr);self.assertEqual(self.output.read_bytes(),b'PREVIOUS')
        write_reference(reference,[('UI',K,source_crc('A'),'A'),('UI',K,source_crc('B'),'B')])
        p=subprocess.run([str(CLI),str(self.assets),str(self.output),'-all-uexps','--baseline',str(reference)],capture_output=True,timeout=15)
        self.assertEqual(p.returncode,1);self.assertEqual(self.output.read_bytes(),b'PREVIOUS')
    def test_baseline_file_is_never_overwritten(self):
        fixture(self.assets/'sample.uexp',[('UI',K,'New source'),('UI',K,'Other source')])
        for reference in [self.output,self.root/(self.output.stem+'.conflicts.locres'),self.root/(self.output.stem+'.changed.locres')]:
            write_reference(reference,[('UI',K,source_crc('Old source'),'旧译文')]);before=reference.read_bytes()
            p=subprocess.run([str(CLI),str(self.assets),str(self.output),'-all-uexps','--baseline',str(reference)],capture_output=True,timeout=15)
            self.assertEqual(p.returncode,1,p.stderr);self.assertEqual(reference.read_bytes(),before)
    def test_baseline_omitted_does_not_compare(self):
        fixture(self.assets/'sample.uexp',[('UI',K,'Current')]);report=self.call();self.assertIsNone(report['comparison'])
    @unittest.skipUnless(GUI,'GUI not selected')
    def test_gui_baseline_comparison(self):
        reference=self.root/'旧表.locres';write_reference(reference,[('UI',K,source_crc('Old source'),'旧译文')])
        fixture(self.assets/'sample.uexp',[('UI',K,'New source'),('UI',K2,'Added')])
        p=subprocess.run([str(GUI),'--smoke-test',str(self.assets),str(self.output),str(reference)],capture_output=True,timeout=65)
        self.assertEqual(p.returncode,0,p.stderr)
        state=json.loads(Path(str(self.output)+'.gui-test.json').read_text(encoding='utf-8-sig'))
        self.assertEqual(state['comparison']['counts']['source_changed'],1);self.assertEqual(state['comparison']['counts']['added'],1)
        self.assertTrue(Path(state['comparison']['csv']).exists());self.assertEqual(state['comparison_ui_changed'],'1')
    def test_native_textkey_exe_preserves_identity_and_crc(self):
        program=self.root/'游戏程序.exe';records=[('GameSettingValueDiscreteDynamic','OFF','OFF'),('LevelIntro','MapName.Chateau','The Chateau'),('ConditionalAreaGate','Cross to the','Cross to the')]
        write_native_pe(program,records);before=hashlib.sha256(program.read_bytes()).hexdigest()
        report=self.call('--native-file',str(program));table=read_locres(Path(report['native_scan']['locres_outputs'][0]['path']))
        self.assertFalse(self.output.exists());self.assertFalse(report['native_scan']['merged_into_main'])
        self.assertEqual(table,{(ns,key):(source_crc(text),text) for ns,key,text in records})
        self.assertEqual(hashlib.sha256(program.read_bytes()).hexdigest(),before)
        self.assertEqual(report['native_scan']['files'][0]['status'],'matched')
        with Path(report['native_scan']['candidates_csv']).open(encoding='utf-8-sig',newline='') as f:self.assertTrue(all(int(x['call_rva']) and int(x['target_rva']) for x in csv.DictReader(f)))
    def test_native_dll_in_input_directory(self):
        write_native_pe(self.assets/'module.dll',[('UI','A','First'),('UI','B','Second')])
        report=self.call('--native');self.assertFalse(self.output.exists());self.assertEqual(len(read_locres(Path(report['native_scan']['locres_outputs'][0]['path']))),2);self.assertEqual(len(report['native_scan']['files']),1)
    def test_native_is_separate_from_asset_and_baseline(self):
        fixture(self.assets/'sample.uexp',[('UI',K,'Asset source')])
        program=self.root/'native.exe';write_native_pe(program,[('UI',K,'Native source'),('UI',K2,'Second')])
        reference=self.root/'old.locres';write_reference(reference,[('UI',K,source_crc('Native source'),'旧译文')])
        report=self.call('--native-file',str(program),'--baseline',str(reference),'--conflict-policy=error')
        self.assertEqual(read_locres(self.output),{('UI',K):(source_crc('Asset source'),'Asset source')})
        self.assertEqual(report['stats']['conflicts'],0);self.assertEqual(report['comparison']['counts']['source_changed'],1)
        self.assertEqual(report['comparison']['counts']['added'],0);self.assertEqual(report['stats']['unique_keys'],1)
        native=read_locres(Path(report['native_scan']['locres_outputs'][0]['path']))
        self.assertEqual(set(native),{('UI',K),('UI',K2)});self.assertEqual(native['UI',K][1],'Native source')
        self.assertFalse(report['native_scan']['merged_into_main'])
    def test_native_only_preserves_existing_game(self):
        program=self.root/'game.exe';write_native_pe(program,[('UI','A','One'),('UI','B','Two')])
        self.output.write_bytes(b'USER-MERGED-TABLE')
        report=self.call('--native-file',str(program))
        self.assertEqual(self.output.read_bytes(),b'USER-MERGED-TABLE');self.assertFalse(report['output_written'])
        self.assertEqual(report['status'],'native_exported');self.assertEqual(report['entries'],[])
        self.assertEqual(report['stats']['exported_entries'],0)
    def test_native_unconfirmed_direct_calls_are_candidates(self):
        write_native_pe(self.root/'formatting.exe',[('EOS','A','%s%s'),('EOS','B','%s%s%s')],mode='direct')
        report=self.call('--native-file',str(self.root/'formatting.exe'),code=2)
        info=report['native_scan']['files'][0];self.assertEqual(info['accepted_occurrences'],0);self.assertEqual(info['candidate_occurrences'],2)
        with Path(report['native_scan']['candidates_csv']).open(encoding='utf-8-sig',newline='') as f:self.assertTrue(all(r['accepted']=='false' for r in csv.DictReader(f)))
    def test_native_requires_multiple_distinct_identities(self):
        write_native_pe(self.root/'single.exe',[('UI','Only','One')]);report=self.call('--native-file',str(self.root/'single.exe'),code=2)
        self.assertEqual(report['native_scan']['files'][0]['status'],'candidates_need_review')
    def test_native_register_and_branch_clobbers(self):
        for keyword in ['clobber','branch']:
            write_native_pe(self.root/'invalid.exe',[('UI','A','One'),('UI','B','Two')],**{keyword:True})
            report=self.call('--native-file',str(self.root/'invalid.exe'),code=3)
            self.assertEqual(report['native_scan']['files'][0]['accepted_occurrences'],0)
    def test_native_unsupported_machine_reported(self):
        write_native_pe(self.root/'x86.exe',[('UI','A','One'),('UI','B','Two')],machine=0x14c)
        report=self.call('--native-file',str(self.root/'x86.exe'),code=3)
        self.assertIn('Only Windows x64',report['native_scan']['files'][0]['status'])
    @unittest.skipUnless(GUI,'GUI not selected')
    def test_gui_additional_native_file(self):
        program=self.root/'game.exe';write_native_pe(program,[('UI','ON','ON'),('UI','OFF','OFF')])
        p=subprocess.run([str(GUI),'--smoke-test',str(self.assets),str(self.output),'',str(program)],capture_output=True,timeout=65)
        self.assertEqual(p.returncode,0,p.stderr);self.assertFalse(self.output.exists())
        report=json.loads(Path(str(self.output)+'.report.json').read_text(encoding='utf-8'))
        self.assertEqual(set(read_locres(Path(report['native_scan']['locres_outputs'][0]['path']))),{('UI','ON'),('UI','OFF')})
        state=json.loads(Path(str(self.output)+'.gui-test.json').read_text(encoding='utf-8-sig'));self.assertEqual(state['native_scan']['files'][0]['accepted_occurrences'],2)
    def test_all_native_candidates_export_as_locres(self):
        program=self.root/'candidates.exe'
        records=[('EOS','A','First'),('EOS','A','Second'),('EOS','B','Third')]
        write_native_pe(program,records,mode='direct');report=self.call('--native-file',str(program),code=2)
        self.assertEqual(report['status'],'native_exported');self.assertFalse(self.output.exists())
        outputs=report['native_scan']['locres_outputs'];self.assertEqual(len(outputs),2)
        self.assertEqual([Path(x['path']).name for x in outputs],[self.output.stem+'.native-all.locres',self.output.stem+'.native-all.2.locres'])
        found=set()
        for item in outputs:
            table=read_locres(Path(item['path']));self.assertEqual(len(table),item['entries'])
            for (ns,key),(crc,text) in table.items():self.assertEqual(crc,source_crc(text));found.add((ns,key,text))
        self.assertEqual(found,set(records));self.assertEqual(report['native_scan']['all_candidate_variants'],3)
        self.assertEqual(report['native_scan']['files'][0]['accepted_occurrences'],0)
    @unittest.skipUnless(GUI,'GUI not selected')
    def test_gui_log_scroll_isolated_and_panel_filled(self):
        p=subprocess.run([str(GUI),'--smoke-scroll',str(self.assets),str(self.output)],capture_output=True,timeout=65)
        error=Path(str(self.output)+'.scroll-error.txt')
        self.assertEqual(p.returncode,0,error.read_text(encoding='utf-8-sig') if error.exists() else p.stderr)
        state=json.loads(Path(str(self.output)+'.scroll-test.json').read_text(encoding='utf-8-sig'));self.assertTrue(state['success'])
        self.assertGreater(state['before']['page'],10);self.assertLess(abs(state['auto']['body']-state['auto']['available']),5)
        self.assertEqual(state['paused']['following'],'false');self.assertLess(state['resumed']['remaining'],3)
    def test_named_ftext_without_name_table_hint(self):
        fixture(self.assets/'chest.uasset',[('LootableChest','Chest.CompartmentName','Chest')])
        report=self.call('-raw-text-signatures=all')
        self.assertEqual(read_locres(self.output),{('LootableChest','Chest.CompartmentName'):(source_crc('Chest'),'Chest')})
        self.assertEqual(report['entries'][0]['variants'][0]['origins'][0]['method'],'ftext_extended_named')
    def test_config_nsloctext_text_binary_and_utf16(self):
        macro='NSLOCTEXT("[/Script/Focus]", "Quality", "Fair")'
        (self.assets/'DefaultGame.ini').write_text('; '+macro.replace('Quality','Comment')+'\nQuality='+macro,encoding='utf-8-sig')
        (self.assets/'BinaryConfig.ini').write_bytes(bytes(23)+fstring('Text='+macro)+bytes(30)+fstring('Text='+macro))
        (self.assets/'Utf16.ini').write_text('Text='+macro,encoding='utf-16')
        (self.assets/'BigEndian.ini').write_bytes(b'\xfe\xff'+('Text='+macro).encode('utf-16be'))
        before={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in self.assets.iterdir()}
        report=self.call();config=report['config_scan'];self.assertEqual(report['status'],'config_exported');self.assertFalse(self.output.exists())
        self.assertEqual(config['identities'],1);self.assertEqual(config['source_variants'],1)
        self.assertEqual(read_locres(Path(config['locres_outputs'][0]['path'])),{('[/Script/Focus]','Quality'):(source_crc('Fair'),'Fair')})
        self.assertEqual(len(config['entries'][0]['variants'][0]['origins']),5)
        self.assertEqual(before,{p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in self.assets.iterdir()})
    def test_config_escaping_conflicts_and_scope(self):
        (self.assets/'One.ini').write_text(r'Value=NSLOCTEXT("UI", "Key", "Café 中文\nQuote: \"x\" {0}")'+'\n'+r'Bad=NSLOCTEXT("UI","Broken","bad\q")',encoding='utf-8')
        (self.assets/'Two.ini').write_text('Value=NSLOCTEXT("UI", "Key", "Other")',encoding='utf-8')
        report=self.call(code=2);self.assertEqual(report['stats']['conflicts'],0);self.assertEqual(report['config_scan']['conflicts'],1)
        values={v for item in report['config_scan']['locres_outputs'] for v in read_locres(Path(item['path'])).values()}
        text='Café 中文\nQuote: "x" {0}';self.assertEqual(values,{(source_crc(text),text),(source_crc('Other'),'Other')})
        self.call('--no-config',code=3)
    def test_config_and_asset_do_not_merge(self):
        fixture(self.assets/'sample.uexp',[('UI',K,'Asset')]);(self.assets/'DefaultGame.ini').write_text('X=NSLOCTEXT("UI","'+K+'","Config")',encoding='utf-8')
        report=self.call();self.assertEqual(read_locres(self.output)['UI',K][1],'Asset');self.assertEqual(report['stats']['conflicts'],0)
        self.assertEqual(read_locres(Path(report['config_scan']['locres_outputs'][0]['path']))['UI',K][1],'Config')
    def test_native_correlated_conditional_sources(self):
        program=self.root/'conditional.exe';write_flow_pe(program,'conditional');report=self.call('--native-file',str(program))
        values={(ns,key,text) for item in report['native_scan']['locres_outputs'] for (ns,key),(h,text) in read_locres(Path(item['path'])).items() if ns=='Interaction'}
        self.assertEqual(values,{('Interaction','Gather.Allowed','Gather'),('Interaction','Gather.Loot','Loot')})
    def test_native_branch_join_keeps_arguments(self):
        program=self.root/'branches.exe';write_flow_pe(program,'branch');report=self.call('--native-file',str(program))
        values={(ns,key,text) for item in report['native_scan']['locres_outputs'] for (ns,key),(h,text) in read_locres(Path(item['path'])).items() if ns=='Interaction'}
        self.assertEqual(values,{('Interaction','Branch.A','Source A'),('Interaction','Branch.B','Source B')})
    @unittest.skipUnless(GUI,'GUI not selected')
    def test_gui_config_extraction(self):
        (self.assets/'DefaultGame.ini').write_text('Value=NSLOCTEXT("[/Script/Focus]", "Quality", "Fair")',encoding='utf-8')
        p=subprocess.run([str(GUI),'--smoke-test',str(self.assets),str(self.output)],capture_output=True,timeout=65)
        self.assertEqual(p.returncode,0,p.stderr);self.assertFalse(self.output.exists())
        state=json.loads(Path(str(self.output)+'.gui-test.json').read_text(encoding='utf-8-sig'))
        self.assertEqual(state['config_scan']['identities'],1);self.assertIn('配置词表',state['status'])
        self.assertEqual(read_locres(Path(state['config_scan']['locres_outputs'][0]['path']))['[/Script/Focus]','Quality'][1],'Fair')
    def test_config_output_protects_reference(self):
        (self.assets/'Config.ini').write_text('Value=NSLOCTEXT("UI","Key","Original")',encoding='utf-8')
        reference=self.root/(self.output.stem+'.config.locres');write_reference(reference,[('Old','Key',source_crc('Old'),'Old')]);before=reference.read_bytes()
        p=subprocess.run([str(CLI),str(self.assets),str(self.output),'--baseline',str(reference)],capture_output=True,timeout=15)
        self.assertEqual(p.returncode,1);self.assertEqual(reference.read_bytes(),before);self.assertFalse(self.output.exists())
    def test_repeat_and_filename_order_stable(self):
        fixture(self.assets/'a.uexp',[('UI',K2,'Second')]);fixture(self.assets/'z.uexp',[('UI',K,'First')]);self.call();before=self.output.read_bytes()
        (self.assets/'a.uexp').rename(self.assets/'zz.uexp');self.call();self.assertEqual(self.output.read_bytes(),before)
    def test_legacy_locres_txt_roundtrip(self):
        fixture(self.assets/'sample.uexp',[('UI',K,'First, "quoted"\r\n第二行')]);self.call()
        txt=self.root/'convert.txt';again=self.root/'again.locres'
        for args in [(self.output,txt),(txt,again)]:
            r=subprocess.run([str(CLI),*map(str,args)],capture_output=True,timeout=15);self.assertEqual(r.returncode,0,r.stderr)
        self.assertEqual(read_locres(self.output),read_locres(again))
    def test_old_locres_format(self):
        fixture(self.assets/'sample.uexp',[('',K,'Alpha source')]);self.call('-old');self.assertEqual(read_locres(self.output)[('',K)],(source_crc('Alpha source'),'Alpha source'))
    def test_empty_input_preserves_existing_output(self):
        self.output.write_bytes(b'PREVIOUS');report=self.call(code=3);self.assertEqual(self.output.read_bytes(),b'PREVIOUS');self.assertEqual(report['status'],'no_text')
    def test_errors_return_failure(self):
        for source,opts in [(self.root/'missing',[]),(self.assets,['--conflict-policy=typo'])]:
            p=subprocess.run([str(CLI),str(source),str(self.output),*opts],capture_output=True,timeout=15);self.assertEqual(p.returncode,1)
        self.assertFalse(self.output.exists())
    def test_output_failure_is_reported(self):
        fixture(self.assets/'sample.uexp',[('',K,'A source')]);self.output.mkdir()
        p=subprocess.run([str(CLI),str(self.assets),str(self.output),'-all-uexps'],capture_output=True,timeout=15);self.assertEqual(p.returncode,1);self.assertTrue(self.output.is_dir())
    def test_progress_has_elapsed_and_remaining(self):
        body=bytes(12*1024*1024)+ftext('UI',K,'Timing sample')+bytes(64)
        (self.assets/'large.uexp').write_bytes(body)
        fixture(self.assets/'small.uexp',[('UI',K2,'Small sample')])
        p=subprocess.run([str(CLI),str(self.assets),str(self.output),'-all-uexps','--json-progress'],capture_output=True,timeout=45)
        self.assertEqual(p.returncode,0,p.stderr)
        events=[json.loads(line) for line in p.stdout.decode('utf-8').splitlines() if line.startswith('{')]
        progress=[e for e in events if e.get('stage')=='scanning']
        self.assertTrue(progress);self.assertTrue(all(e['files_total']==2 for e in progress))
        self.assertEqual([e['scan_percent'] for e in progress],sorted(e['scan_percent'] for e in progress))
        self.assertTrue(any(e['eta_seconds'] is not None for e in progress))
        for e in progress:
            self.assertGreaterEqual(e['elapsed_seconds'],0)
            if e['eta_seconds'] is not None:self.assertTrue(math.isfinite(e['eta_seconds']) and e['eta_seconds']>=0)
        self.assertEqual(events[-1]['eta_seconds'],0);self.assertEqual(events[-1]['scan_percent'],100)
        report=json.loads(Path(str(self.output)+'.report.json').read_text(encoding='utf-8'))
        self.assertGreater(report['elapsed_seconds'],0);self.assertEqual(report['files_total'],2)
    def test_single_exe_cli_from_empty_folder(self):
        isolated=self.root/'isolated';isolated.mkdir();exe=isolated/'UELocalizationExtractor.exe';shutil.copy2(CLI,exe)
        fixture(self.assets/'sample.uexp',[('UI',K,'Standalone executable')])
        p=subprocess.run([str(exe),str(self.assets),str(self.output),'-all-uexps'],cwd=isolated,capture_output=True,timeout=30)
        self.assertEqual(p.returncode,0,p.stderr);self.assertEqual(read_locres(self.output)['UI',K][1],'Standalone executable')
        self.assertEqual([f.name for f in isolated.iterdir()],['UELocalizationExtractor.exe'])
    def test_windows_executable_has_icon(self):
        import pefile
        pe=pefile.PE(str(CLI));ids={e.id for e in pe.DIRECTORY_ENTRY_RESOURCE.entries};pe.close()
        self.assertIn(3,ids);self.assertIn(14,ids)
    @unittest.skipUnless(GUI,'GUI not selected')
    def test_gui_clean_extraction(self):
        fixture(self.assets/'sample.uexp',[('UI',K,'界面启动的提取')]);self.call();expected=self.output.read_bytes();other=self.root/'gui.locres'
        p=subprocess.run([str(GUI),'--smoke-test',str(self.assets),str(other)],capture_output=True,timeout=45);self.assertEqual(p.returncode,0)
        self.assertEqual(other.read_bytes(),expected);state=json.loads(Path(str(other)+'.gui-test.json').read_text(encoding='utf-8-sig'));self.assertTrue(state['run_enabled']);self.assertFalse(state['cancel_enabled']);self.assertEqual(state['exported'],'1');self.assertEqual(state['frontend'],'react-shadcn-webview2');self.assertGreater(state['elapsed_seconds'],0);self.assertRegex(state['elapsed'],r'^\d{2}:\d{2}:\d{2}$')
    @unittest.skipUnless(GUI,'GUI not selected')
    def test_gui_conflict_state(self):
        fixture(self.assets/'sample.uexp',[('',K,'Old source'),('',K,'New source'),('',K2,'Unambiguous')])
        p=subprocess.run([str(GUI),'--smoke-test',str(self.assets),str(self.output)],capture_output=True,timeout=45);self.assertEqual(p.returncode,2)
        state=json.loads(Path(str(self.output)+'.gui-test.json').read_text(encoding='utf-8-sig'));self.assertEqual(state['conflicts'],'1');self.assertEqual(state['exported'],'1');self.assertTrue(state['report_exists']);self.assertEqual(state['conflict_files'],2)
        report=json.loads(Path(str(self.output)+'.report.json').read_text(encoding='utf-8'))
        self.assertTrue(all(Path(f['path']).exists() for f in report['conflict_outputs']))
    @unittest.skipUnless(GUI,'GUI not selected')
    def test_gui_single_file_isolated(self):
        isolated=self.root/'single-file';isolated.mkdir();exe=isolated/'UELocalizationExtractor.exe';shutil.copy2(GUI,exe)
        fixture(self.assets/'sample.uexp',[('UI',K,'Portable UI')])
        p=subprocess.run([str(exe),'--smoke-test',str(self.assets),str(self.output)],cwd=isolated,capture_output=True,timeout=65)
        self.assertEqual(p.returncode,0,p.stderr)
        self.assertEqual([f.name for f in isolated.iterdir()],['UELocalizationExtractor.exe'])
        self.assertEqual(read_locres(self.output)['UI',K][1],'Portable UI')
        state=json.loads(Path(str(self.output)+'.gui-test.json').read_text(encoding='utf-8-sig'))
        self.assertEqual(state['frontend'],'react-shadcn-webview2');self.assertEqual(state['remaining'],'00:00:00')
    @unittest.skipUnless(GUI,'GUI not selected')
    def test_gui_team_default_and_independent_picker_history(self):
        p=subprocess.run([str(GUI),'--smoke-preferences',str(self.assets),str(self.output)],capture_output=True,timeout=65)
        error=Path(str(self.output)+'.preferences-error.txt')
        self.assertEqual(p.returncode,0,error.read_text(encoding='utf-8-sig') if error.exists() else p.stderr)
        state=json.loads(Path(str(self.output)+'.preferences-test.json').read_text(encoding='utf-8-sig'))
        self.assertTrue(state['success']);self.assertIn('全部资产扩展扫描',state['default_scan'])
        self.assertIn('毕星索汉化组',state['team']);self.assertIn('1080203709',state['team'])
        self.assertEqual(state['bilibili'],'https://space.bilibili.com/261836236')
        self.assertNotEqual(state['input_guid'],state['output_guid'])
        self.assertNotEqual(state['input_after_reload'],state['output_after_reload'])
        for key in ['independent_history','restart_persistence','current_field_precedence','missing_path_fallback','license_preserved']:self.assertTrue(state[key])
    @unittest.skipUnless(GUI,'GUI not selected')
    def test_gui_language_switch_and_restart(self):
        fixture(self.assets/'sample.uexp',[('UI',K,'English UI keeps 中文 source')])
        for mode in ['--smoke-language','--smoke-language-restart']:
            p=subprocess.run([str(GUI),mode,str(self.assets),str(self.output)],capture_output=True,timeout=65)
            error=Path(str(self.output)+'.language-error.txt')
            self.assertEqual(p.returncode,0,error.read_text(encoding='utf-8-sig') if error.exists() else p.stderr)
        state=json.loads(Path(str(self.output)+'.language-test.json').read_text(encoding='utf-8-sig'))
        self.assertEqual(state['language'],'en');self.assertTrue(state['localized_dialogs']);self.assertTrue(state['input_retained'])
        self.assertEqual(state['title'],'UELocalizationExtractor');self.assertTrue(state['report_switch_live'])
        again=json.loads(Path(str(self.output)+'.language-restart.json').read_text(encoding='utf-8-sig'));self.assertTrue(again['success'])
        self.assertEqual(read_locres(self.output)['UI',K][1],'English UI keeps 中文 source')
    @unittest.skipUnless(GUI,'GUI not selected')
    def test_gui_cancellation(self):
        (self.assets/'large.uexp').write_bytes(bytes(30*1024*1024))
        p=subprocess.run([str(GUI),'--smoke-cancel',str(self.assets),str(self.output)],capture_output=True,timeout=65);self.assertEqual(p.returncode,130)
        state=json.loads(Path(str(self.output)+'.gui-test.json').read_text(encoding='utf-8-sig'));self.assertTrue(state['run_enabled']);self.assertFalse(state['cancel_enabled']);self.assertFalse(self.output.exists())

    def test_fixed_text_unicode_separate_and_source_preserved(self):
        values=['Unkeyed title','中文😀','Café — UTF8']
        prefix=bytes.fromhex('02000000ff01000000')
        data=bytes(64)+b''.join(prefix+fstring(v,utf8=i==2)+bytes(32) for i,v in enumerate(values))
        file=self.assets/'fixed.uexp';file.write_bytes(data)
        report=self.call();self.assertEqual(report['status'],'fixed_text_exported');self.assertFalse(self.output.exists())
        fixed=report['fixed_text_scan'];self.assertEqual(fixed['invariant_records'],3);self.assertEqual(fixed['adjacent_records'],0);self.assertFalse(fixed['merged_into_locres'])
        rows=list(csv.DictReader(Path(fixed['csv']).open(encoding='utf-8-sig',newline='')))
        self.assertEqual([r['source'] for r in rows],values);self.assertTrue(all(r['translation']=='' and r['review_required']=='true' for r in rows))
        self.assertEqual(file.read_bytes(),data)
        for row in rows:self.assertEqual(int(row['source_crc'],16),source_crc(row['source']))
    def test_adjacent_string_is_review_candidate_without_invented_key(self):
        title=ftext('Mastery',K,'Lockpick')
        (self.assets/'sample.uexp').write_bytes(bytes(64)+title+fstring('Unlock the ability to use Lockpicks.')+bytes(64))
        report=self.call();self.assertEqual(read_locres(self.output),{('Mastery',K):(source_crc('Lockpick'),'Lockpick')})
        rows=list(csv.DictReader(Path(report['fixed_text_scan']['csv']).open(encoding='utf-8-sig')))
        self.assertEqual(len(rows),1);self.assertEqual(rows[0]['source'],'Unlock the ability to use Lockpicks.')
        self.assertEqual(rows[0]['context'],'Lockpick');self.assertEqual(rows[0]['context_key'],K);self.assertEqual(rows[0]['storage'],'Adjacent FString (review)')
    def test_fixed_text_truncated_invalid_and_plain_strings_rejected(self):
        prefix=bytes.fromhex('02000000ff01000000')
        (self.assets/'invalid.uexp').write_bytes(bytes(64)+prefix+struct.pack('<i',2147483647)+b'bad'+bytes(64)+prefix+struct.pack('<i',-2147483648)+bytes(64)+prefix+struct.pack('<i',6)+b'abcdef'+bytes(64)+fstring('ordinary unanchored string')+bytes(64))
        report=self.call(code=3);self.assertEqual(report['fixed_text_scan']['records'],0);self.assertIsNone(report['fixed_text_scan']['csv'])
    def test_fixed_text_paired_asset_and_duplicate_positions(self):
        (self.assets/'paired.uasset').write_bytes(b'header without named text properties')
        value=bytes.fromhex('02000000ff01000000')+fstring('Repeated title')
        (self.assets/'paired.uexp').write_bytes(bytes(64)+value+bytes(64)+value)
        report=self.call();rows=list(csv.DictReader(Path(report['fixed_text_scan']['csv']).open(encoding='utf-8-sig')))
        self.assertEqual(len(rows),2);self.assertEqual({r['asset'] for r in rows},{'paired.uexp'});self.assertEqual(len({r['offset'] for r in rows}),2)
    @unittest.skipUnless(GUI,'GUI not selected')
    def test_gui_fixed_text_only_completes(self):
        (self.assets/'fixed.uexp').write_bytes(bytes(64)+bytes.fromhex('02000000ff01000000')+fstring('Asset-only title')+bytes(64))
        p=subprocess.run([str(GUI),'--smoke-test',str(self.assets),str(self.output)],capture_output=True,timeout=65);self.assertEqual(p.returncode,0,p.stderr)
        state=json.loads(Path(str(self.output)+'.gui-test.json').read_text(encoding='utf-8-sig'))
        self.assertIn('固定文本',state['status']);self.assertTrue(state['run_enabled']);self.assertFalse(self.output.exists())
        report=json.loads(Path(str(self.output)+'.report.json').read_text(encoding='utf-8'));self.assertEqual(report['fixed_text_scan']['records'],1)


    def test_all_strings_excludes_recognized_identity_and_keeps_plain_candidates(self):
        record=ftext('Namespace',K,'Keyed source')
        (self.assets/'all.uexp').write_bytes(bytes(64)+record+bytes(20)+fstring('Region display name')+bytes(64)+fstring('Default__Object')+bytes(64)+fstring('Widget_123')+bytes(64))
        report=self.call('--all-strings')
        rows=list(csv.DictReader(Path(report['fixed_text_scan']['csv']).open(encoding='utf-8-sig',newline='')))
        sources={r['source'] for r in rows}
        self.assertNotIn('Default__Object',sources);self.assertNotIn('Widget_123',sources);self.assertIn('Region display name',sources);self.assertNotIn('Namespace',sources);self.assertNotIn(K,sources);self.assertNotIn('Keyed source',sources)
        self.assertTrue(report['fixed_text_scan']['all_strings_requested'])

if __name__=='__main__':
    print('ARTIFACTS='+str(RUN),flush=True)
    suite=unittest.defaultTestLoader.loadTestsFromNames(EXTRA,ExtractionTests) if EXTRA else unittest.defaultTestLoader.loadTestsFromTestCase(ExtractionTests);result=unittest.TextTestRunner(verbosity=2).run(suite)
    (RUN/'results.json').write_text(json.dumps({'tests':result.testsRun,'failures':len(result.failures),'errors':len(result.errors),'skipped':len(result.skipped),'success':result.wasSuccessful()},indent=2),encoding='utf-8')
    raise SystemExit(0 if result.wasSuccessful() else 1)
