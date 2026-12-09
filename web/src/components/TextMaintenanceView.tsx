import {useEffect,useRef,useState} from "react";
import {FolderOpen,Trash2} from "lucide-react";
import {Button} from "@/components/ui/button";
import {Input} from "@/components/ui/input";
import {useI18n} from "../i18n";
const bridge=(window as any).chrome?.webview;
type Plan={id:string;operation:string;source:string;changed:number;removed:number;matched:number;hashSkipped:number;differences:number;remaining:number};
export function TextMaintenanceView({disabled,revision,differenceCount,differenceSource}:{disabled:boolean;revision:number;differenceCount:number;differenceSource:string}){
 const {t}=useI18n();
 const [reference,setReference]=useState(""),[mode,setMode]=useState("append"),[hashPolicy,setHashPolicy]=useState("all"),[keep,setKeep]=useState(false);
 const [filter,setFilter]=useState(""),[limit,setLimit]=useState("0"),[column,setColumn]=useState("auto"),[plan,setPlan]=useState<Plan|null>(null),[error,setError]=useState(""),[outcome,setOutcome]=useState<{changed:number;removed:number}|null>(null);
 const seenRevision=useRef(revision),applied=useRef(false);
 const send=(op:string,data:object={})=>{setError("");setOutcome(null);if(op.startsWith("preview"))setPlan(null);bridge?.postMessage({type:"textWorkbench",op,...data})};
 const invalidate=()=>{setPlan(null);setOutcome(null);setError("")};
 useEffect(()=>setPlan(null),[revision]);
 useEffect(()=>{const receive=(e:any)=>{const m=e.data;
  if(m.type==="textMergeFile"){setReference(m.path);setPlan(null)}
  if(m.type==="textFilterFile"){setFilter(m.path);setPlan(null)}
  if(m.type==="textPlan")setPlan(m.plan);
  if(m.type==="textPlanApplied"){applied.current=true;setPlan(null);setOutcome({changed:m.changed,removed:m.removed})}
  if(m.type==="textState"&&m.state.revision!==seenRevision.current){if(!applied.current)setOutcome(null);applied.current=false;seenRevision.current=m.state.revision}
  if(m.type==="textError")setError(m.text);
  if(m.type==="textOpened"){setReference("");setPlan(null);setOutcome(null);setError("")}
 };bridge?.addEventListener("message",receive);return()=>bridge?.removeEventListener("message",receive)},[]);
 const textMode=["text","textAndHash","translation"].includes(mode);
 const validLimit=/^\d+$/.test(limit)&&Number(limit)<=1000000;
 return <div className="text-maintenance">
  <details className="text-merge text-panel"><summary>{t("Locres 合并、覆盖与清理")}</summary><fieldset disabled={disabled} className="text-merge-grid">
   <div><label htmlFor="text-merge-file">{t("参考 Locres")}</label><div className="field-row"><Input id="text-merge-file" data-path-drop="text.reference" readOnly value={reference} placeholder={t("选择旧版本或另一份词表")}/><Button variant="outline" onClick={()=>send("pickMerge")}><FolderOpen size={14}/>{t("选择文件")}</Button></div>
    <label htmlFor="text-merge-mode">{t("处理方式")}</label><select id="text-merge-mode" value={mode} onChange={e=>{setMode(e.target.value);invalidate()}}>{[["append","追加独有条目"],["text","覆盖差异文本（保留原文哈希）"],["textAndHash","覆盖差异文本（同时覆盖原文哈希）"],["translation","覆盖翻译文件（名称与哈希一致）"],["hashSame","同步哈希：文本一致"],["hashDifferent","同步哈希：文本不同"],["hashAll","同步哈希：全部同名条目"]].map(([v,k])=><option key={v} value={v}>{t(k)}</option>)}</select>
    {mode==="textAndHash"&&<p className="help">{t("同时复制旧文件的原文哈希；命名空间与键哈希保留当前值。")}</p>}
    {mode==="translation"&&<><label htmlFor="text-hash-policy">{t("哈希匹配范围")}</label><select id="text-hash-policy" value={hashPolicy} onChange={e=>{setHashPolicy(e.target.value);invalidate()}}><option value="all">{t("全部三项哈希（严格）")}</option><option value="source">{t("仅原文哈希（跨版本）")}</option></select><p className="help">{t("仅复制匹配条目的译文，当前词表的哈希保持原值。")}</p></>}
    {textMode&&<label className="text-check"><input id="text-keep-after-merge" type="checkbox" checked={keep} onChange={e=>{setKeep(e.target.checked);invalidate()}}/>{t("覆盖后仅保留本次实际生效的差异条目")}</label>}
    <Button id="text-preview-merge" variant="outline" disabled={!reference} onClick={()=>send("previewMerge",{mode,hashPolicy,keepDifferences:textMode&&keep})}>{t("预览合并与覆盖")}</Button>
   </div>
   <div><label>{t("最近一次差异覆盖")}</label><p className="help">{differenceSource.split(/[\\/]/).pop()||"—"} · <strong id="text-difference-count">{differenceCount}</strong> {t("条")}</p><p className="help">{t("只记录该次覆盖真正改变文本的条目，不包含此前手工修改或追加的行。")}</p><Button id="text-preview-keep" variant="outline" disabled={!differenceCount} onClick={()=>send("previewKeep")}><Trash2 size={14}/>{t("删除除此差异记录以外的所有行")}</Button>
    <details className="text-advanced"><summary>{t("重算哈希")}</summary><p className="help">{t("原文哈希用于游戏匹配；普通译文编辑应保留原值。")}</p><div className="text-hash-buttons"><Button variant="outline" onClick={()=>send("rehash",{scope:"identity"})}>{t("仅重算身份哈希")}</Button><Button variant="outline" onClick={()=>send("rehash",{scope:"all"})}>{t("重算全部哈希…")}</Button></div></details>
   </div>
  </fieldset></details>
  <details className="text-merge text-panel"><summary>{t("按过滤清单删除重复条目")}</summary><fieldset disabled={disabled} className="text-merge-grid">
   <div><label htmlFor="text-filter-file">{t("过滤文件（Locres / JSON / CSV）")}</label><div className="field-row"><Input id="text-filter-file" data-path-drop="text.filter" readOnly value={filter}/><Button variant="outline" onClick={()=>send("pickFilter")}><FolderOpen size={14}/>{t("选择文件")}</Button></div><p className="help">{t("名称和当前文本必须完全一致才会删除；同文不同名、同名不同文均保留。")}</p>
    {filter.toLowerCase().endsWith(".csv")&&<><label htmlFor="text-filter-column">{t("CSV 匹配文本列")}</label><select id="text-filter-column" value={column} onChange={e=>{setColumn(e.target.value);invalidate()}}><option value="auto">{t("自动：text / source / Translation")}</option><option value="source">source</option><option value="translation">Translation</option></select></>}
   </div><div><label htmlFor="text-filter-limit">{t("最多删除条数（0 表示全部匹配）")}</label><Input id="text-filter-limit" type="number" min={0} max={1000000} value={limit} onChange={e=>{setLimit(e.target.value);invalidate()}}/><Button id="text-preview-filter" variant="outline" disabled={!filter||!validLimit} onClick={()=>send("previewFilter",{limit:Number(limit),column})}>{t("预览筛选结果")}</Button><p className="help">{t("按当前词表原始顺序选择待删除行，支持跨页，可撤销。")}</p></div>
  </fieldset></details>
  {error&&<p role="alert" className="text-error">{t(error)}</p>}
  {plan&&<div id="text-change-preview" className="text-panel text-change-preview"><strong>{t("操作预览")}</strong><p className="help mono">{plan.source}</p><div className="text-preview-counts">{[["匹配条目",plan.matched],["实际修改",plan.changed],["即将删除",plan.removed],["最终保留",plan.remaining],["哈希不一致跳过",plan.hashSkipped]].map(([key,value])=><span key={key}><small>{t(String(key))}</small><b>{value}</b></span>)}</div><p className="help">{t("确认后一次性应用；撤销会同时恢复文本、删除行和差异记录。")}</p><Button id="text-apply-plan" disabled={disabled||plan.changed+plan.removed===0} onClick={()=>send("applyPlan",{id:plan.id})}>{t("确认执行此预览")}</Button>{plan.changed+plan.removed===0&&<p className="help">{t("没有实际变化，当前词表保持原样。")}</p>}</div>}
  {outcome&&<p id="text-maintenance-result" role="status" className="text-feedback">{t("已修改 {changed} 条，删除 {removed} 条；可撤销。",outcome)}</p>}
 </div>
}
