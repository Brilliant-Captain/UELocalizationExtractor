import {useEffect,useRef,useState} from "react";
import {ArrowRight,CheckCircle2,ChevronLeft,ChevronRight,FileText,FolderOpen,Plus,Redo2,Save,Search,Trash2,Undo2} from "lucide-react";
import {Button} from "@/components/ui/button";
import {Input} from "@/components/ui/input";
import {TextPagination} from "./TextPagination";
import {useI18n} from "../i18n";
const bridge=(window as any).chrome?.webview;
const send=(op:string,data:object={})=>bridge?.postMessage({type:"textWorkbench",op,...data});
type Entry={id:number;namespace:string;key:string;text:string;original:string;namespaceHash:number;keyHash:number;sourceHash:number;editable:boolean;mark:string};
type State={input:string;output:string;kind:string;version:number;dirty:boolean;canSave:boolean;undo:boolean;redo:boolean;total:number;changed:number;matched:number;page:number;pageSize:number;namespaces:string[];rows:Entry[]};
const initialQuery={search:"",column:"all",namespace:"",regex:false,caseSensitive:false,invert:false,changed:false,sort:"id",page:0,pageSize:150};
const hashText=(n:number)=>"0x"+n.toString(16).padStart(8,"0").toUpperCase();
export function TextWorkbenchView({disabled,onPackage,onFormats}:{disabled:boolean;onPackage:(path:string)=>void;onFormats:()=>void}){
 const {t}=useI18n();
 const [state,setState]=useState<State|null>(null),[busy,setBusy]=useState(false),[error,setError]=useState(""),[notice,setNotice]=useState("");
 const [query,setQuery]=useState(initialQuery),[active,setActive]=useState<number|null>(null),[selected,setSelected]=useState<Set<number>>(new Set());
 const [draft,setDraft]=useState({namespace:"",key:"",text:""}),[hashes,setHashes]=useState(["0","0","0"]);
 const [find,setFind]=useState(""),[replacement,setReplacement]=useState(""),[reference,setReference]=useState(""),[mergeMode,setMergeMode]=useState("append");
 const [adding,setAdding]=useState(false),[newEntry,setNewEntry]=useState({namespace:"",key:"",text:""}),[ranges,setRanges]=useState("");
 const [exportFormat,setExportFormat]=useState("csv");
 const tableViewport=useRef<HTMLDivElement>(null);
 useEffect(()=>{if(tableViewport.current)tableViewport.current.scrollTop=0},[state?.page,state?.pageSize,state?.input,query.search,query.namespace]);
 const entry=state?.rows.find(e=>e.id===active);
 const draftDirty=!!entry&&(draft.namespace!==entry.namespace||draft.key!==entry.key||draft.text!==entry.text);
 const locked=disabled||busy, actionsLocked=locked||draftDirty;
 useEffect(()=>{bridge?.postMessage({type:"textDraft",dirty:draftDirty})},[draftDirty]);
 const run=(op:string,data:object={})=>{setError("");setNotice("");send(op,data)};
 useEffect(()=>{const listener=(event:any)=>{const m=event.data;
  if(m.type==="textState")setState(m.state);
  if(m.type==="textBusy")setBusy(m.busy);
  if(m.type==="textError")setError(m.text);
  if(m.type==="textNotice")setNotice(m.text);
  if(m.type==="textMergeFile")setReference(m.path);
  if(m.type==="textSelection")setSelected(new Set<number>(m.ids));
  if(m.type==="textOpened"){setActive(null);setSelected(new Set());setQuery(q=>({...initialQuery,pageSize:q.pageSize}));setReference("");setAdding(false);setError("");setNotice("")}
 };bridge?.addEventListener("message",listener);return()=>bridge?.removeEventListener("message",listener)},[]);
 useEffect(()=>{if(entry){setDraft({namespace:entry.namespace,key:entry.key,text:entry.text});setHashes([entry.namespaceHash,entry.keyHash,entry.sourceHash].map(hashText))}},[entry?.id,entry?.text,entry?.namespace,entry?.key,entry?.namespaceHash,entry?.keyHash,entry?.sourceHash]);
 useEffect(()=>{if(!state)return;const id=setTimeout(()=>send("query",{query}),180);return()=>clearTimeout(id)},[query,state?.input]);
 const filter=(patch:Partial<typeof query>)=>setQuery(q=>({...q,...patch,page:0}));
 const toggle=(id:number)=>setSelected(s=>{const next=new Set(s);next.has(id)?next.delete(id):next.add(id);return next});
 const hashSave=()=>{const values=hashes.map(v=>/^(0x[\da-f]+|\d+)$/i.test(v.trim())?Number(v):NaN);if(values.some(v=>!Number.isInteger(v)||v<0||v>0xffffffff)){setError("请输入 0 到 0xFFFFFFFF 之间的哈希值");return}run("hashes",{id:entry!.id,namespaceHash:values[0],keyHash:values[1],sourceHash:values[2]})};
 return <section id="text-workbench" className="text-workbench">
  <div className="text-toolbar">
   <Button id="text-open" disabled={actionsLocked} onClick={()=>run("open")}><FolderOpen size={15}/>{t("打开文本资源")}</Button>
   <Button id="text-save" variant="outline" disabled={actionsLocked||!state?.canSave} onClick={()=>run("save")}><Save size={15}/>{t("另存结果")}</Button>
   <div className="text-toolbar-group"><Button id="text-undo" variant="ghost" size="icon" title={t("撤销")} aria-label={t("撤销")} disabled={actionsLocked||!state?.undo} onClick={()=>run("undo")}><Undo2 size={16}/></Button><Button id="text-redo" variant="ghost" size="icon" title={t("重做")} aria-label={t("重做")} disabled={actionsLocked||!state?.redo} onClick={()=>run("redo")}><Redo2 size={16}/></Button></div>
   <Button variant="outline" disabled={actionsLocked||!state} onClick={()=>run("import")}>{t("导入 CSV")}</Button><div className="text-export-controls"><label className="sr-only" htmlFor="text-export-format">{t("导出格式")}</label><select id="text-export-format" disabled={actionsLocked||!state} value={exportFormat} onChange={e=>setExportFormat(e.target.value)}><option value="csv">CSV</option><option value="txt">{t("TXT（仅文本）")}</option><option value="txtNames">{t("TXT（含名称）")}</option><option value="json">JSON</option></select><Button id="text-export" variant="outline" disabled={actionsLocked||!state} onClick={()=>run("export",{format:exportFormat})}>{t("导出全部")}</Button></div>
   <Button variant="ghost" disabled={actionsLocked} onClick={onFormats}>{t("翻译格式")}<ArrowRight size={13}/></Button>
  </div>
  <div id="text-feedback" aria-live="polite" role="status" className="text-feedback">
   {busy?t("正在处理文本资源…"):draftDirty?t("当前编辑尚未应用，请先应用或还原。"):state?.dirty?t("有修改尚未另存"):notice?t(notice):state?t("文本编辑默认保留原文哈希"):t("本地编辑 · 原文件保留")}
  </div>
  {error&&<div id="text-error" role="alert" className="text-error">{t(error)}</div>}
  {!state?<div id="text-empty" className="text-empty"><div className="text-empty-icon"><FileText size={32}/></div><p className="section-number mono">TEXT / WORKBENCH</p><h2>{t("把文本整理成可用的译文")}</h2><p>{t("拖入 Locres、Uasset 或 Umap，或点击按钮打开。")}</p><div className="text-empty-steps"><span>01 · {t("打开资源")}</span><span>02 · {t("编辑与核对")}</span><span>03 · {t("另存并打包")}</span></div><p className="help">{t("Uasset / Umap 的配套 Uexp 文件需位于同一目录。")}</p></div>:<>
   <div className="text-document"><div><span className="text-type mono">{state.kind==="locres"?`LOCRES V${state.version}`:"ASSET"}</span><strong title={state.input}>{state.input.split(/[\\/]/).pop()}</strong><p className="mono" title={state.input}>{state.input}</p></div><div className="text-counts"><span><b>{state.total.toLocaleString()}</b>{t("全部条目")}</span><span><b>{state.changed.toLocaleString()}</b>{t("已处理")}</span></div></div>
   {!state.canSave&&<p className="text-warning">{t("此资源仅完成部分解析，可查看和导出；另存已停用。")}</p>}
   <div className="text-grid">
    <aside className="text-filters text-panel"><div className="section-number mono">01 / FILTER</div><h2>{t("查找与筛选")}</h2><fieldset disabled={actionsLocked}>
     <label htmlFor="text-search">{t("搜索文本或键")}</label><div className="text-search"><Search size={14}/><Input id="text-search" value={query.search} placeholder={t("输入关键词")} onChange={e=>filter({search:e.target.value})}/></div>
     <label htmlFor="text-column">{t("搜索范围")}</label><select id="text-column" value={query.column} onChange={e=>filter({column:e.target.value})}><option value="all">{t("全部字段")}</option><option value="key">{t("键")}</option><option value="text">{t("文本值")}</option></select>
     {state.kind==="locres"&&<><label htmlFor="text-namespace">{t("命名空间")}</label><select id="text-namespace" value={query.namespace} onChange={e=>filter({namespace:e.target.value})}><option value="">{t("全部命名空间")}</option>{state.namespaces.filter(Boolean).map(ns=><option key={ns}>{ns}</option>)}</select></>}
     {([['caseSensitive','区分大小写'],['regex','正则表达式'],['invert','反向匹配'],['changed','仅已处理条目']] as const).map(([key,label])=><label className="text-check" key={key}><input type="checkbox" checked={query[key]} onChange={e=>filter({[key]:e.target.checked})}/>{t(label)}</label>)}
     <label htmlFor="text-sort">{t("排序")}</label><select id="text-sort" value={query.sort} onChange={e=>filter({sort:e.target.value})}><option value="id">{t("原始顺序")}</option><option value="key">{t("按键排序")}</option><option value="text">{t("按文本排序")}</option></select>
     <details className="text-advanced"><summary>{t("批量替换")}</summary><label htmlFor="text-find">{t("查找内容")}</label><Input id="text-find" value={find} onChange={e=>setFind(e.target.value)}/><label htmlFor="text-replacement">{t("替换为")}</label><textarea id="text-replacement" rows={3} value={replacement} onChange={e=>setReplacement(e.target.value)}/><p className="help">{t("仅作用于当前筛选结果，先显示数量再确认。")}</p><Button variant="outline" disabled={!find} onClick={()=>run("replace",{find,replacement})}>{t("检查并替换")}</Button></details>
    </fieldset></aside>
    <div className="text-table-panel text-panel"><div className="text-table-heading"><div><div className="section-number mono">02 / ENTRIES</div><h2>{t("文本条目")} <span className="mono">{state.matched.toLocaleString()}</span></h2></div><span className="text-selected-count">{t("已选 {count} 条",{count:selected.size})}</span></div>
     <div className="text-table-scroll" ref={tableViewport}><table id="text-entry-table"><colgroup><col className="check-col"/><col className="index-col"/><col className="key-col"/><col/></colgroup><thead><tr><th><input type="checkbox" aria-label={t("选择本页")} disabled={actionsLocked||!state.rows.length} checked={state.rows.length>0&&state.rows.every(e=>selected.has(e.id))} onChange={e=>setSelected(s=>{const next=new Set(s);state.rows.forEach(row=>e.target.checked?next.add(row.id):next.delete(row.id));return next})}/></th><th>#</th><th>{t("键 / 名称")}</th><th>{t("文本值")}</th></tr></thead><tbody>{state.rows.map(row=><tr key={row.id} className={(active===row.id?"is-active ":"")+"mark-"+row.mark} data-entry-id={row.id}><td><input type="checkbox" aria-label={t("选择第 {count} 条",{count:row.id+1})} disabled={actionsLocked} checked={selected.has(row.id)} onChange={()=>toggle(row.id)}/></td><td className="mono">{row.id+1}</td><td><button disabled={actionsLocked} title={row.namespace+" :: "+row.key} onClick={()=>setActive(row.id)}><span>{row.key||"—"}</span><small>{row.namespace}</small></button></td><td><button disabled={actionsLocked} className="text-cell-value" onClick={()=>setActive(row.id)}>{row.text||t("（空文本）")}</button></td></tr>)}</tbody></table>{state.matched===0&&<div className="text-no-results">{t("没有匹配条目，请调整筛选条件。")}</div>}</div>
     <TextPagination page={state.page} pageSize={state.pageSize} matched={state.matched} disabled={actionsLocked} onChange={patch=>setQuery(q=>({...q,...patch}))}/>
     <div className="text-selection">{state.kind==="locres"&&<Button id="text-delete-selected" size="sm" variant="outline" className="text-destructive" disabled={actionsLocked||!selected.size} onClick={()=>run("delete",{ids:[...selected]})}><Trash2 size={14}/>{t("删除所选行")}</Button>}<Input id="text-select-ranges" aria-label={t("按行号选择")} placeholder="1-20,25,30-40" value={ranges} disabled={actionsLocked} onChange={e=>setRanges(e.target.value)}/><Button id="text-select-range" size="sm" variant="outline" disabled={actionsLocked||!ranges} onClick={()=>run("select",{ranges})}>{t("按行号选择")}</Button><Button size="sm" variant="ghost" disabled={actionsLocked||!selected.size} onClick={()=>setSelected(new Set())}>{t("清除选择")}</Button></div>
     <div className="text-legend"><span className="legend-text">{t("文本已改")}</span><span className="legend-added">{t("本次追加")}</span><span className="legend-hash">{t("哈希已改")}</span></div>
    </div>
    <aside className="text-detail text-panel"><div className="section-number mono">03 / EDIT</div><h2>{t("条目详情")}</h2>{entry?<fieldset disabled={locked||!entry.editable||!state.canSave}>
     <label htmlFor="text-edit-namespace">{t("命名空间")}</label><Input id="text-edit-namespace" readOnly={state.kind!=="locres"} value={draft.namespace} onChange={e=>setDraft(d=>({...d,namespace:e.target.value}))}/>
     <label htmlFor="text-edit-key">{t("键")}</label><Input id="text-edit-key" readOnly={state.kind!=="locres"} value={draft.key} onChange={e=>setDraft(d=>({...d,key:e.target.value}))}/>
     <label>{t("打开时的文本")}</label><pre className="text-original">{entry.original||t("（空文本）")}</pre>
     <label htmlFor="text-edit-value">{t("编辑文本")}</label><textarea id="text-edit-value" rows={7} value={draft.text} onChange={e=>setDraft(d=>({...d,text:e.target.value}))} onKeyDown={e=>{if(e.ctrlKey&&e.key==="Enter"){e.preventDefault();run("edit",{entry:{...entry,...draft}})}}}/>
     <div className="text-edit-actions"><Button id="text-apply" disabled={!draftDirty} onClick={()=>run("edit",{entry:{...entry,...draft}})}>{t("应用编辑")}</Button><Button variant="ghost" disabled={!draftDirty} onClick={()=>setDraft({namespace:entry.namespace,key:entry.key,text:entry.text})}>{t("还原编辑")}</Button></div><p className="help">Ctrl + Enter · {t("应用当前编辑")}</p>
     {state.kind==="locres"&&<details className="text-advanced"><summary>{t("查看与编辑哈希")}</summary><p className="help">{t("命名空间哈希修改会同步到同命名空间条目。")}</p>{['命名空间哈希','键哈希','原文哈希'].map((label,i)=><div key={label}><label htmlFor={'text-hash-'+i}>{t(label)}</label><Input id={'text-hash-'+i} className="mono" value={hashes[i]} onChange={e=>setHashes(h=>h.map((v,j)=>i===j?e.target.value:v))}/></div>)}<Button variant="outline" disabled={draftDirty} onClick={hashSave}>{t("应用哈希")}</Button></details>}
    </fieldset>:<p className="text-detail-empty">{t("选择中间的条目，在这里核对原文并编辑。")}</p>}
    {entry&&!entry.editable&&<p className="text-warning">{t("此资源字段为只读。")}</p>}
    {state.kind==="locres"&&<div className="text-entry-actions"><Button variant="outline" size="sm" disabled={actionsLocked} onClick={()=>setAdding(v=>!v)}><Plus size={14}/>{t("新增条目")}</Button></div>}
    {adding&&<fieldset disabled={actionsLocked} className="text-add-form">{(['namespace','key','text'] as const).map((k,i)=><div key={k}><label htmlFor={'text-new-'+k}>{t(['命名空间','键','文本值'][i])}</label><Input id={'text-new-'+k} value={newEntry[k]} onChange={e=>setNewEntry(v=>({...v,[k]:e.target.value}))}/></div>)}<Button disabled={!newEntry.key} onClick={()=>run("add",newEntry)}>{t("添加到词表")}</Button></fieldset>}
    </aside>
   </div>
   {state.kind==="locres"&&<details className="text-merge text-panel"><summary>{t("Locres 合并与哈希管理")}</summary><fieldset disabled={actionsLocked} className="text-merge-grid"><div><label>{t("参考 Locres")}</label><div className="field-row"><Input id="text-merge-file" data-path-drop="text.reference" readOnly value={reference} placeholder={t("选择旧版本或另一份词表")}/><Button variant="outline" onClick={()=>run("pickMerge")}><FolderOpen size={14}/>{t("选择文件")}</Button></div><label htmlFor="text-merge-mode">{t("处理方式")}</label><select id="text-merge-mode" value={mergeMode} onChange={e=>setMergeMode(e.target.value)}>{[['append','追加独有条目'],['text','覆盖差异文本（保留原文哈希）'],['hashSame','同步哈希：文本一致'],['hashDifferent','同步哈希：文本不同'],['hashAll','同步哈希：全部同名条目']].map(([v,k])=><option key={v} value={v}>{t(k)}</option>)}</select><Button variant="outline" disabled={!reference} onClick={()=>run("merge",{mode:mergeMode})}>{t("检查并合并")}</Button></div><div><label>{t("重算哈希")}</label><p className="help">{t("原文哈希用于游戏匹配；普通译文编辑应保留原值。")}</p><div className="text-hash-buttons"><Button variant="outline" onClick={()=>run("rehash",{scope:"identity"})}>{t("仅重算身份哈希")}</Button><Button variant="outline" onClick={()=>run("rehash",{scope:"all"})}>{t("重算全部哈希…")}</Button></div><p className="help">{t("跨版本合并按当前 Locres 版本生成身份哈希。")}</p></div></fieldset></details>}
   {state.output&&<div id="text-output" className="text-output"><CheckCircle2 size={18}/><div><strong>{t("已保存并通过回读校验")}</strong><p className="mono">{state.output}</p></div><Button variant="outline" disabled={actionsLocked} onClick={()=>run("output")}>{t("打开输出目录")}</Button>{state.kind==="locres"&&<Button disabled={actionsLocked} onClick={()=>onPackage(state.output)}>{t("用于补丁打包")}<ArrowRight size={14}/></Button>}</div>}
  </>}
 </section>
}
