import {useEffect,useLayoutEffect,useRef,useState} from "react";
import {FolderOpen,File,ArrowRight,Square,ExternalLink,KeyRound} from "lucide-react";
import {Button} from "@/components/ui/button";
import {Card,CardContent} from "@/components/ui/card";
import {Input} from "@/components/ui/input";
import {Label} from "@/components/ui/label";
import {AesTools} from "./AesTools";
import {useI18n} from "../i18n";
const bridge=(window as any).chrome?.webview;
const send=(message:any)=>bridge?.postMessage(message);
type Config={input:string;output:string;mode:string;aes:string;version:string};
type Inspection={ready:boolean;needsAes:boolean;mode:string;errors:string[];notes:string[];containers:{path:string;kind:string;version:number;encrypted:boolean;partitions:number}[]};
export function UnpackView({disabled,onBusy,onUse}:{disabled:boolean;onBusy:(v:boolean)=>void;onUse:(path:string)=>void}){
 const {t}=useI18n();
 const [config,setConfig]=useState<Config>({input:"",output:"",mode:"auto",aes:"",version:""});
 const [inspection,setInspection]=useState<Inspection|null>(null),[busy,setBusy]=useState(false),[status,setStatus]=useState("选择容器后先检测"),[error,setError]=useState(""),[logs,setLogs]=useState<string[]>([]),[result,setResult]=useState<any>(null),[elapsed,setElapsed]=useState(0),[follow,setFollow]=useState(true);
 const viewport=useRef<HTMLDivElement>(null),started=useRef(0);
 const update=(key:keyof Config,value:string)=>{setConfig(c=>({...c,[key]:value}));if(key==="input"||key==="mode"){setInspection(null);setResult(null);setError("");setStatus("选择容器后先检测")}};
 useEffect(()=>{const listener=(event:any)=>{const m=event.data;
  if(m.type==="unpackConfig"){setConfig(c=>({...c,...m.config}));setInspection(null)}
  if(m.type==="unpackPicked")update(m.field,m.path);
  if(m.type==="unpackBusy"){setBusy(true);onBusy(true);setError("");setResult(null);setLogs([]);setFollow(true);started.current=Date.now();setElapsed(0);setStatus(m.inspectOnly?"正在检测容器":"正在解包")}
  if(m.type==="unpackInspection"){setInspection(m.result);setStatus(m.result.ready?(m.result.needsAes?"需要 AES 密钥":"检测通过，无需 AES"):"容器检测未通过")}
  if(m.type==="unpackLog")setLogs(l=>[...l.slice(-499),m.text]);
  if(m.type==="unpackComplete"){setResult(m.report);setStatus("解包完成");setConfig(c=>({...c,aes:""}))}
  if(m.type==="unpackError"){setError(m.text);setStatus("解包未完成")}
  if(m.type==="unpackCancelled")setStatus("已取消");
  if(m.type==="aesBusy"){setBusy(true);onBusy(true);started.current=Date.now();setElapsed(0);setError("");setStatus("正在扫描本地 AES")}
  if(m.type==="aesComplete")setStatus("AES 扫描完成");
  if(m.type==="aesError"){setStatus("AES 扫描未完成");setError(m.text)}
  if(m.type==="aesCancelled")setStatus("已取消");
  if(m.type==="aesIdle"){setBusy(false);onBusy(false)}
  if(m.type==="unpackIdle"){setBusy(false);onBusy(false)}
 };bridge?.addEventListener("message",listener);return()=>bridge?.removeEventListener("message",listener)},[]);
 useEffect(()=>{if(!busy)return;const timer=setInterval(()=>setElapsed((Date.now()-started.current)/1000),250);return()=>clearInterval(timer)},[busy]);
 useLayoutEffect(()=>{if(viewport.current&&follow)viewport.current.scrollTop=viewport.current.scrollHeight},[logs,follow]);
 const key=config.aes.trim().replace(/^0x/i,""),keyValid=/^[0-9a-f]{64}$/i.test(key);
 const blocked=disabled||busy;
 return <div className="grid-main" id="unpack-view"><Card className="gap-0 py-0 shadow-none"><CardContent className="p-6"><div className="section-number mono">PAK / IOSTORE</div><div className="card-title">{t("游戏解包")}</div><fieldset disabled={blocked} className="border-0 p-0 m-0 min-w-0">
 <div className="field"><Label className="field-label" htmlFor="unpack-input">{t("容器文件或 Paks 目录")}</Label><div className="field-row"><Input data-path-drop="unpack.input" data-default-path-drop="true" id="unpack-input" value={config.input} onChange={e=>update("input",e.target.value)} placeholder=".pak / .utoc / .ucas / Content/Paks"/><Button variant="outline" size="icon" title={t("选择容器文件")} onClick={()=>send({type:"pickUnpackFile",current:config.input})}><File size={15}/></Button><Button variant="outline" size="icon" title={t("选择容器目录")} onClick={()=>send({type:"pickUnpackFolder",current:config.input})}><FolderOpen size={15}/></Button></div></div>
 <div className="field"><Label className="field-label" htmlFor="unpack-mode">{t("解包范围")}</Label><select id="unpack-mode" className="w-full rounded border p-2 text-xs" value={config.mode} onChange={e=>update("mode",e.target.value)}><option value="auto">{t("自动识别")}</option><option value="pak">{t("仅选中的单 PAK")}</option><option value="directory">{t("整个配套容器目录")}</option></select><p className="help">{t("选择 IoStore 或含同名 UTOC 的 PAK 时，自动包含同级 global、分卷和补丁包。IoStore 转换为传统资产后可继续提取文本。")}</p></div>
 <div className="field"><Label className="field-label" htmlFor="unpack-output">{t("解包输出目录")}</Label><div className="field-row"><Input data-path-drop="unpack.output" id="unpack-output" value={config.output} onChange={e=>update("output",e.target.value)} placeholder={t("新目录或空目录")}/><Button variant="outline" size="icon" title={t("选择解包输出目录")} onClick={()=>send({type:"pickUnpackOutput",current:config.output})}><FolderOpen size={15}/></Button></div><p className="help">{t("完成后提交结果；失败或取消时清理本次临时目录。")}</p></div>
 <div className="field"><Label className="field-label" htmlFor="unpack-version">{t("引擎版本")}</Label><select id="unpack-version" className="w-full rounded border p-2 text-xs" value={config.version} onChange={e=>update("version",e.target.value)}><option value="">{t("自动识别（推荐）")}</option>{["UE4_25","UE4_26","UE4_27",...Array.from({length:9},(_,i)=>"UE5_"+i)].map(v=><option key={v}>{v}</option>)}</select><p className="help">{t("仅在自动识别失败且已知游戏版本时指定。")}</p></div>
 {inspection?.needsAes&&<div className="field rounded border border-amber-300 bg-amber-50 p-3" id="aes-required"><Label className="field-label" htmlFor="unpack-aes"><KeyRound size={14}/>{t("AES 密钥（必填）")}</Label><Input id="unpack-aes" type="text" autoComplete="off" spellCheck={false} value={config.aes} onChange={e=>update("aes",e.target.value)} placeholder="0x + 64 HEX" aria-required="true"/><p className="help">{t("请输入 64 位十六进制密钥。仅用于本次解包，不保存到设置或日志。")}</p></div>}
 </fieldset><AesTools containers={config.input} mode={config.mode} disabled={blocked} onUse={key=>update("aes",key)}/><div className="start-row flex-wrap"><Button id="inspect-containers" variant="outline" disabled={blocked||!config.input.trim()} onClick={()=>send({type:"unpackInspect",config:{...config,aes:""}})}>{t("检测容器 / AES")}</Button><Button id="start-unpack" disabled={blocked||!inspection?.ready||!config.output.trim()||(inspection.needsAes&&!keyValid)} onClick={()=>send({type:"unpackStart",config})}>{t("开始解包")}<ArrowRight size={14}/></Button><Button id="cancel-unpack" variant="outline" disabled={!busy} onClick={()=>send({type:"cancel"})}><Square size={11}/>{t("取消")}</Button></div>
 </CardContent></Card><div className="right-column"><Card className="p-5 shadow-none"><div id="unpack-status" className="status-title">{t(status)}</div><p className="help">{t("已用时间")} <span className="mono">{Math.floor(elapsed/60)}:{Math.floor(elapsed%60).toString().padStart(2,"0")}</span></p>{error&&<p id="unpack-error" className="error text-xs whitespace-pre-wrap break-all mt-3">{t(error)}</p>}{inspection&&<div id="container-inspection"><p className="help">{t("容器数量")}：{inspection.containers.length} · AES：{inspection.needsAes?t("必填"):t("未检测到加密")}</p>{inspection.errors.map((e,i)=><p key={i} className="error text-xs mt-2 break-all">{t(e)}</p>)}{inspection.notes.map((n,i)=><p key={i} className="help">{t(n)}</p>)}<div className="max-h-56 overflow-auto">{inspection.containers.map(c=><div className="file-row" key={c.path}><span className="mono">{c.path.split(/[\\/]/).pop()}</span><br/>{c.kind} v{c.version} · {c.encrypted?t("已加密"):t("未加密")}{c.partitions>0?" · "+c.partitions+" "+t("分卷"):""}</div>)}</div></div>}{result&&<div className="mt-4"><p className="help">{t("已导出文件")}：{result.files}</p><p className="help">{t("字体工程")}：{result.fontCount??0}<br/><span className="mono break-all">{result.fontProject}</span></p><div className="flex gap-2 mt-3"><Button id="use-unpacked" size="sm" onClick={()=>onUse(result.output)}>{t("将结果用于文本提取")}<ArrowRight size={13}/></Button><Button size="sm" variant="outline" onClick={()=>send({type:"openUnpackOutput"})}><ExternalLink size={13}/>{t("输出目录")}</Button></div></div>}</Card>
 <div className="log-card" style={{minHeight:240}}><div className="log-head"><span>{t("解包日志")}</span><button type="button" onClick={()=>setFollow(!follow)}>{follow?t("自动跟随"):t("已暂停跟随 · 点击恢复")}</button></div><div className="log-body"><div id="unpack-log" ref={viewport} className="log-content mono" onScroll={e=>{const n=e.currentTarget;setFollow(n.scrollHeight-n.clientHeight-n.scrollTop<=32)}}>{logs.map(line=>t(line)).join("\n")||t("检测容器后，将在这里显示解包进度与诊断。")}</div></div></div></div></div>
}
