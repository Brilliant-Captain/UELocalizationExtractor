import {useEffect,useMemo,useState} from 'react';
import {FolderOpen,Image,Search,Square,ArrowRight,CheckCircle2} from 'lucide-react';
import {Button} from './ui/button';
import {Input} from './ui/input';
import {Label} from './ui/label';
import {Card} from './ui/card';
import {Dialog,DialogContent,DialogHeader,DialogTitle,DialogDescription} from './ui/dialog';
import {useI18n} from '../i18n';
import './textures.css';

type Entry={path:string;exportIndex:number;name:string;width:number;height:number;format:string;mips:number;candidate:boolean;supported:boolean;thumbnail:string;error:string};
type Catalog={input:string;version:string;scanned:number;entries:Entry[];issues:{path:string;error:string}[]};
const bridge=(window as any).chrome?.webview;
const send=(message:object)=>bridge?.postMessage(message);
const key=(image:Entry)=>image.path+'#'+image.exportIndex;
const initial={input:'',output:'',version:'UE5_6'};

export function TextureView({disabled,onPackage,incoming}:{disabled:boolean;onPackage:(path:string,version:string)=>void;incoming?:{path:string}|null}){
 const {t}=useI18n();
 const [config,setConfig]=useState(initial),[catalog,setCatalog]=useState<Catalog|null>(null),[selected,setSelected]=useState<Set<string>>(new Set()),[busy,setBusy]=useState(false),[status,setStatus]=useState('准备就绪'),[error,setError]=useState(''),[logs,setLogs]=useState<string[]>([]);
 const [workspace,setWorkspace]=useState(''),[result,setResult]=useState<any>(null),[query,setQuery]=useState(''),[filter,setFilter]=useState('candidates'),[page,setPage]=useState(0),[focus,setFocus]=useState<Entry|null>(null),[preview,setPreview]=useState('');
 const locked=disabled||busy;
 const change=(patch:Partial<typeof initial>)=>{setConfig(c=>({...c,...patch}));if(patch.input!==undefined||patch.version!==undefined){setCatalog(null);setSelected(new Set());setFocus(null)}setResult(null);setError('')};
 useEffect(()=>{if(incoming)change({input:incoming.path})},[incoming]);
 useEffect(()=>{const receive=(event:any)=>{const m=event.data;if(m.kind!=='texture')return;
  if(m.type==='projectConfig')change(m.config);
  if(m.type==='projectPicked'){if(m.field==='workspace')setWorkspace(m.path);else change({[m.field]:m.path})}
  if(m.type==='projectBusy'){setBusy(true);setError('');setLogs([]);setStatus(m.action==='texturePreview'?'正在加载图片预览':m.action==='textureScan'?'正在扫描图片':m.action==='textureExport'?'正在导出图片':'正在生成图片资源')}
  if(m.type==='projectLog')setLogs(previous=>[...previous.slice(-199),m.text]);
  if(m.type==='projectComplete'){
   if(m.action==='textureScan'){setCatalog(m.result);setSelected(new Set());setPage(0);setStatus('图片扫描完成')}
   else if(m.action==='texturePreview'){setPreview(m.result.preview);setStatus('准备就绪')}
   else if(m.action==='textureExport'){setWorkspace(m.result.output);setConfig(c=>({...c,output:''}));setResult({...m.result,action:m.action});setStatus('PNG 导出完成')}
   else{setResult({...m.result,action:m.action});setStatus('图片资源已生成')}
  }
  if(m.type==='projectError'){setError(m.text);setStatus('操作未完成')}
  if(m.type==='projectCancelled')setStatus('已取消');
  if(m.type==='projectIdle')setBusy(false);
 };bridge?.addEventListener('message',receive);return()=>bridge?.removeEventListener('message',receive)},[]);
 const filtered=useMemo(()=>catalog?.entries.filter(e=>(filter==='all'||filter==='candidates'&&e.candidate||filter==='supported'&&e.supported||filter==='unsupported'&&!e.supported)&&(!query||(e.path+' '+e.name+' '+e.format).toLowerCase().includes(query.toLowerCase())))??[],[catalog,query,filter]);
 const pages=Math.max(1,Math.ceil(filtered.length/48)),current=Math.min(page,pages-1),visible=filtered.slice(current*48,current*48+48);
 const run=(action:string)=>send({type:'projectRun',action,config:{...config,...(action==='textureBuild'?{input:workspace}:{}),selection:catalog?.entries.filter(e=>selected.has(key(e))).map(e=>({path:e.path,exportIndex:e.exportIndex}))}});
 const toggle=(entry:Entry)=>setSelected(before=>{const next=new Set(before);if(next.has(key(entry)))next.delete(key(entry));else if(next.size<2000)next.add(key(entry));return next});
 const folder=(field:'input'|'output'|'workspace',label:string)=><div className="field"><Label className="field-label" htmlFor={'texture-'+field}>{t(label)}</Label><div className="field-row"><Input id={'texture-'+field} value={field==='workspace'?workspace:config[field]} data-path-drop={'texture.'+field} data-default-path-drop={field==='input'?'true':undefined} onChange={e=>field==='workspace'?setWorkspace(e.target.value):change({[field]:e.target.value})}/><Button variant="outline" size="icon" aria-label={t(label)} onClick={()=>send({type:'projectPick',kind:'texture',field,current:field==='workspace'?workspace:config[field]})}><FolderOpen size={14}/></Button></div></div>;
 return <div id="texture-view" className="space-y-4">
  <Card className="p-6 shadow-none gap-3"><div className="flex items-center gap-2"><Image size={18}/><h2 className="card-title mb-0">{t('图片汉化工作台')}</h2></div><p className="help m-0">{t('扫描资源 → 导出 PNG → 用图片编辑器修改 → 生成替换资源 → 打包 MOD。无需虚幻引擎编辑器。')}</p>
   <fieldset disabled={locked} className="border-0 p-0 min-w-0"><div className="texture-settings">{folder('input','已解包的资源目录')}<div className="field"><Label className="field-label" htmlFor="texture-version">{t('引擎版本')}</Label><select id="texture-version" value={config.version} onChange={e=>change({version:e.target.value})}>{['UE4_25','UE4_26','UE4_27',...Array.from({length:9},(_,n)=>'UE5_'+n)].map(v=><option key={v}>{v}</option>)}</select></div></div>{folder('output','新建图片输出目录')}</fieldset>
   <div className="flex flex-wrap gap-2"><Button id="texture-scan" disabled={locked||!config.input} onClick={()=>run('textureScan')}><Search size={14}/>{t('扫描全部图片')}</Button><Button id="texture-export" variant="outline" disabled={locked||!config.output||selected.size===0||!catalog} onClick={()=>run('textureExport')}>{t('导出选中 PNG')} ({selected.size})</Button><Button id="texture-cancel" variant="outline" disabled={!busy} onClick={()=>send({type:'cancel'})}><Square size={12}/>{t('取消')}</Button></div>
   <div id="texture-status" role="status" aria-live="polite" className="text-sm">{t(status)}</div>{error&&<p id="texture-error" role="alert" className="text-xs text-destructive whitespace-pre-wrap">{t(error)}</p>}
  </Card>
  {catalog&&<Card className="p-5 shadow-none gap-3 min-w-0"><div className="texture-toolbar"><Input id="texture-search" placeholder={t('搜索名称、路径或压缩格式')} value={query} onChange={e=>{setQuery(e.target.value);setPage(0)}}/><select id="texture-filter" aria-label={t('图片筛选')} value={filter} onChange={e=>{setFilter(e.target.value);setPage(0)}}><option value="candidates">{t('疑似含字图片')}</option><option value="all">{t('全部图片')}</option><option value="supported">{t('支持替换')}</option><option value="unsupported">{t('其他布局')}</option></select><Button variant="outline" disabled={locked||!filtered.some(e=>e.supported)} onClick={()=>setSelected(new Set(filtered.filter(e=>e.supported).slice(0,2000).map(key)))}>{t('选中筛选结果')}</Button><Button variant="ghost" disabled={locked} onClick={()=>setSelected(new Set())}>{t('清空选择')}</Button></div>
   <p className="help m-0">{t('共 {total} 张，当前筛选 {filtered} 张，已选 {selected} 张。',{total:catalog.entries.length,filtered:filtered.length,selected:selected.size})} {t('疑似含字筛选依据文件名和目录，不执行 OCR。')}</p>
   <div className="texture-grid">{visible.map(entry=><article key={key(entry)} className={'texture-tile '+(selected.has(key(entry))?'selected':'')}><button className="texture-preview" aria-label={t('预览图片')+' '+entry.name} disabled={locked} onClick={()=>{setFocus(entry);setPreview('');if(entry.supported)send({type:'projectRun',action:'texturePreview',config:{input:catalog.input,version:catalog.version,selection:[{path:entry.path,exportIndex:entry.exportIndex}]}})}}>{entry.thumbnail?<img src={entry.thumbnail} alt={entry.name} loading="lazy"/>:<Image size={32}/>}</button><label><input type="checkbox" disabled={locked||!entry.supported} checked={selected.has(key(entry))} onChange={()=>toggle(entry)}/><span title={entry.path}>{entry.name}</span></label><span className="texture-meta">{entry.supported?`${entry.width} × ${entry.height} · ${entry.format.replace('PF_','')}`:t('其他布局')}</span></article>)}</div>
   {!filtered.length&&<p className="help">{t('当前筛选没有图片，请切换到全部图片或调整搜索。')}</p>}
   <div className="flex items-center justify-between"><Button variant="outline" disabled={current===0} onClick={()=>setPage(current-1)}>{t('上一页')}</Button><span className="text-xs mono">{current+1} / {pages}</span><Button variant="outline" disabled={current+1>=pages} onClick={()=>setPage(current+1)}>{t('下一页')}</Button></div>
   <Dialog open={!!focus} onOpenChange={open=>{if(!open)setFocus(null)}}><DialogContent className="texture-dialog"><DialogHeader><DialogTitle>{focus?.name}</DialogTitle><DialogDescription className="break-all">{focus?.path}</DialogDescription></DialogHeader>{focus&&(preview||focus.thumbnail)&&<div className="texture-preview-large"><img src={preview||focus?.thumbnail} alt={focus?.name}/></div>}<p className="help">{focus?.width} × {focus?.height} · {focus?.format} · {t('缩略层级')} {focus?.mips}</p>{focus?.error&&<p className="text-xs text-destructive">{t(focus.error)}</p>}<p className="help">{t('预览最长边为 1600 像素，导出的 PNG 保持原图分辨率。')}</p></DialogContent></Dialog>
   {catalog.issues.length>0&&<details><summary className="text-xs">{t('未读取的资源')} ({catalog.issues.length})</summary><div className="max-h-48 overflow-auto">{catalog.issues.map((issue,i)=><p className="help" key={i}>{issue.path}：{t(issue.error)}</p>)}</div></details>}
  </Card>}
  <Card className="p-6 shadow-none gap-3"><h2 className="card-title mb-0">{t('回写修改后的 PNG')}</h2><p className="help m-0">{t('在图片工程的 png 文件夹中修改并保存原尺寸 PNG，再选择新的输出目录。只生成修改过的图片，原路径、压缩格式和缩略层级保持一致。')}</p><fieldset disabled={locked} className="border-0 p-0">{folder('workspace','图片工程目录')}</fieldset><div className="flex gap-2"><Button id="texture-build" disabled={locked||!workspace||!config.output} onClick={()=>run('textureBuild')}>{t('生成图片替换资源')}<ArrowRight size={14}/></Button></div>
   {result&&<div id="texture-result" className="space-y-3"><p className="flex items-center gap-2 text-sm"><CheckCircle2 size={16}/>{t(result.action==='textureExport'?'PNG 已导出，可用 Photoshop 等工具编辑。':'图片替换资源已生成。')}</p><p id="texture-result-path" className="text-xs mono break-all select-text">{result.output}</p><div className="flex flex-wrap gap-2"><Button variant="outline" onClick={()=>send({type:'projectOpen',kind:'texture'})}><FolderOpen size={14}/>{t('打开输出目录')}</Button>{result.action==='textureBuild'&&<Button id="texture-to-mod" disabled={locked} onClick={()=>onPackage(result.assets,result.version)}>{t('前往补丁打包')}<ArrowRight size={14}/></Button>}</div></div>}
   {logs.length>0&&<details><summary className="text-xs">{t('处理日志')}</summary><div className="texture-logs">{logs.map((line,i)=><div key={i}>{t(line)}</div>)}</div></details>}
  </Card>
 </div>;
}
