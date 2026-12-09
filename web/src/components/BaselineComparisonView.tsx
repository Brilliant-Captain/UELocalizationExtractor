import {useI18n} from "@/i18n";
import {useMemo,useState} from "react";
import {Button} from "@/components/ui/button";
import {Card} from "@/components/ui/card";
import {Input} from "@/components/ui/input";
import {Badge} from "@/components/ui/badge";

type Status="added"|"source_changed"|"unchanged"|"not_scanned";
type Row={namespace:string;key:string;status:Status;has_scan_conflict:boolean;baseline:{text:string;source_hash:string}|null;current:{variants:{source:string;source_hash:string;origins:{asset:string;offset:number}[]}[]}|null};
export type BaselineComparison={baseline_path:string;baseline_version:number;counts:{baseline_entries:number;added:number;source_changed:number;unchanged:number;not_scanned:number;scan_conflict_groups:number};csv:string;locres_outputs:{path:string;entries:number}[];rows:Row[]};
const categories:{id:Status;title:string}[]=[{id:"source_changed",title:"原文变化"},{id:"added",title:"新增"},{id:"unchanged",title:"校验一致"},{id:"not_scanned",title:"本次未扫描到"}];
export function BaselineComparisonView({comparison}:{comparison?:BaselineComparison|null}){
 const {t}=useI18n();
 const [status,setStatus]=useState<Status>("source_changed"),[search,setSearch]=useState(""),[page,setPage]=useState(0);
 const rows=useMemo(()=>comparison?.rows.filter(row=>row.status===status&&(!search||[row.namespace,row.key,row.baseline?.text,...(row.current?.variants.map(v=>v.source)??[])].join("\n").toLocaleLowerCase().includes(search.toLocaleLowerCase())))??[],[comparison,status,search]);
 if(!comparison)return <Card className="p-4 mb-5 shadow-none"><div className="card-title">{t("旧词表对比")}</div><p className="help">{t("本次未选择参考旧词表。可在提取设置中选择 .locres，同时查看版本差异和扫描内部冲突。")}</p></Card>;
 const pages=Math.max(1,Math.ceil(rows.length/50)),currentPage=Math.min(page,pages-1);
 return <Card id="baseline-comparison" className="p-5 mb-5 shadow-none gap-3"><div className="card-title">{t("旧词表对比")}</div><p className="help mono break-all m-0">{comparison.baseline_path}</p><p className="help m-0">{t("按命名空间、键和原文校验值对比。旧表文字可能是译文，仅作参考；“未扫描到”不等于已删除。扫描内部冲突仍单独保留。")}</p>
 <div className="grid grid-cols-2 lg:grid-cols-4 gap-2 mt-2">{categories.map(c=><Button key={c.id} variant={status===c.id?"default":"outline"} className="h-auto py-3 flex-col items-start gap-1" onClick={()=>{setStatus(c.id);setPage(0)}}><span className="text-[11px]">{t(c.title)}</span><span className="mono text-xl" data-comparison-count={c.id}>{comparison.counts[c.id].toLocaleString()}</span></Button>)}</div>
 <div className="file-row mono">{t("差异 CSV：")}{comparison.csv}</div>{comparison.locres_outputs.map(file=><div className="file-row mono mt-0" key={file.path}>{file.path} <Badge variant="outline" className="ml-2">{file.entries}{t("条")}</Badge></div>)}
 <p className="help m-0">{t("新增/变化词表只包含原文唯一的条目。若某身份存在多种原文，请先核对冲突候选；校验一致表示至少一个当前候选与旧校验匹配。")}</p>
 <Input aria-label={t("搜索对比结果")} value={search} onChange={e=>{setSearch(e.target.value);setPage(0)}} placeholder={t("搜索键、命名空间或文字")} className="text-xs"/>
 <div className="flex items-center justify-between text-xs text-muted-foreground"><span>{rows.length.toLocaleString()}{t("项 · 第")}{currentPage+1}/{pages}{t("页")}</span><div className="flex gap-2"><Button size="sm" variant="outline" disabled={currentPage===0} onClick={()=>setPage(currentPage-1)}>{t("上一页")}</Button><Button size="sm" variant="outline" disabled={currentPage+1>=pages} onClick={()=>setPage(currentPage+1)}>{t("下一页")}</Button></div></div>
 {rows.slice(currentPage*50,currentPage*50+50).map(row=><div className="rounded-md border p-3" key={JSON.stringify([row.namespace,row.key])}><div className="text-xs mono break-all">{row.namespace||t("空命名空间")} / {row.key} {row.has_scan_conflict&&<Badge variant="outline" className="ml-2">{t("另有扫描内部冲突")}</Badge>}</div>{row.baseline&&<div className="variant"><div className="text-[10px] text-muted-foreground mono mb-2">{t("旧表文字（可能为译文） · CRC")}{row.baseline.source_hash}</div>{row.baseline.text}</div>}{row.current?.variants.map(v=><div className="variant" key={v.source}><div className="text-[10px] text-muted-foreground mono mb-2">{t("当前原文 · CRC")}{v.source_hash}</div>{v.source}<div className="help mono">{v.origins.map(o=>`${o.asset} @ ${o.offset}`).join("\n")}</div></div>)}</div>)}
 {!rows.length&&<p className="help">{t("这一分类没有匹配条目。")}</p>}
 </Card>;
}
