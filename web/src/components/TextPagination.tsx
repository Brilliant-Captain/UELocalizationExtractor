import {useEffect,useState} from "react";
import {ChevronLeft,ChevronRight} from "lucide-react";
import {Button} from "@/components/ui/button";
import {Input} from "@/components/ui/input";
import {useI18n} from "../i18n";
export function TextPagination({page,pageSize,matched,disabled,onChange}:{page:number;pageSize:number;matched:number;disabled:boolean;onChange:(value:{page:number;pageSize:number})=>void}){
 const {t}=useI18n(),pages=Math.max(1,Math.ceil(matched/pageSize));
 const [pageInput,setPageInput]=useState(String(page+1)),[sizeInput,setSizeInput]=useState(String(pageSize));
 useEffect(()=>setPageInput(String(page+1)),[page,matched,pageSize]);
 useEffect(()=>setSizeInput(String(pageSize)),[pageSize]);
 const jump=()=>{const n=Number(pageInput);if(!pageInput||!Number.isInteger(n)){setPageInput(String(page+1));return}const target=Math.max(0,Math.min(pages-1,n-1));setPageInput(String(target+1));if(target!==page)onChange({page:target,pageSize})};
 const resize=()=>{const n=Number(sizeInput);if(!sizeInput||!Number.isInteger(n)){setSizeInput(String(pageSize));return}const count=Math.max(1,Math.min(5000,n));setSizeInput(String(count));if(count!==pageSize)onChange({page:0,pageSize:count})};
 return <div className="text-pagination">
  <span id="text-visible-range">{t("显示 {start}–{end} / {total} 条",{start:matched?page*pageSize+1:0,end:Math.min(matched,(page+1)*pageSize),total:matched})}</span>
  <div className="text-page-size"><label htmlFor="text-page-size">{t("每页数量")}</label><Input id="text-page-size" type="number" min={1} max={5000} step={1} value={sizeInput} disabled={disabled} onChange={e=>setSizeInput(e.target.value)} onKeyDown={e=>{if(e.key==="Enter"){e.preventDefault();resize()}}}/><Button id="text-page-size-apply" size="sm" variant="outline" disabled={disabled} onClick={resize}>{t("应用")}</Button></div>
  <div className="text-page-jump"><Button id="text-previous-page" size="icon" variant="ghost" aria-label={t("上一页")} disabled={disabled||page===0} onClick={()=>onChange({page:page-1,pageSize})}><ChevronLeft size={16}/></Button><label htmlFor="text-page-number">{t("页码")}</label><Input id="text-page-number" type="number" min={1} max={pages} step={1} value={pageInput} disabled={disabled} onChange={e=>setPageInput(e.target.value)} onKeyDown={e=>{if(e.key==="Enter"){e.preventDefault();jump()}}}/><span>/ {pages}</span><Button id="text-page-go" size="sm" variant="outline" disabled={disabled} onClick={jump}>{t("跳转")}</Button><Button id="text-next-page" size="icon" variant="ghost" aria-label={t("下一页")} disabled={disabled||(page+1)>=pages} onClick={()=>onChange({page:page+1,pageSize})}><ChevronRight size={16}/></Button></div>
 </div>
}
