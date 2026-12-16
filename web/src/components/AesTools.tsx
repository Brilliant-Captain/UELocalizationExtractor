import {useEffect,useState} from "react";
import {ExternalLink,FolderOpen,KeyRound,Search,Square} from "lucide-react";
import {Button} from "@/components/ui/button";
import {Input} from "@/components/ui/input";
import {Label} from "@/components/ui/label";
import {useI18n} from "../i18n";
const bridge=(window as any).chrome?.webview;
const send=(data:any)=>bridge?.postMessage(data);
type Candidate={key:string;entropy:number;occurrences:number;status:string;locations:{offset:number;pattern:number}[];checks:{path:string;status:string}[]};
type Result={source:string;bytesScanned:number;truncated:boolean;validationLimited:boolean;validationNote:string;elapsedSeconds:number;candidates:Candidate[]};
export function AesTools({containers,mode,disabled,onUse}:{containers:string;mode:string;disabled:boolean;onUse:(key:string)=>void}){
 const {t}=useI18n();
 const [path,setPath]=useState(""),[busy,setBusy]=useState(false),[result,setResult]=useState<Result|null>(null),[error,setError]=useState(""),[progress,setProgress]=useState<any>(null),[used,setUsed]=useState<number|null>(null);
 useEffect(()=>{setResult(null);setUsed(null)},[containers,mode]);
 useEffect(()=>{const listener=(event:any)=>{const m=event.data;
  if(m.type==="aesPicked"||m.type==="aesConfig"){setPath(m.path);setResult(null);setUsed(null)}
  if(m.type==="aesBusy"){setBusy(true);setResult(null);setError("");setProgress(null);setUsed(null)}
  if(m.type==="aesProgress")setProgress(m.progress);
  if(m.type==="aesComplete")setResult(m.result);
  if(m.type==="aesError")setError(m.text);
  if(m.type==="aesCancelled"){setError("");setProgress(null)}
  if(m.type==="aesIdle")setBusy(false);
 };bridge?.addEventListener("message",listener);return()=>bridge?.removeEventListener("message",listener)},[]);
 const status=(value:string)=>t(({verified:"容器校验通过",partial:"部分容器通过",rejected:"容器校验未通过",unverified:"尚未验证",passed:"通过",failed:"未通过",not_checked:"未检查"} as Record<string,string>)[value]??value);
 return <section id="aes-tools" className="mt-5 rounded-lg border bg-muted/20 p-4">
 <div className="flex items-center justify-between gap-2"><Label className="text-sm font-semibold"><KeyRound size={15}/>{t("AES 密钥工具")}</Label><span className="text-[10px] text-muted-foreground">UELocalizationExtractor · AES</span></div>
 <p className="help">{t("本地扫描游戏 EXE/DLL，候选将与当前容器校验。扫描不会启动游戏或上传文件。")}</p>
 <fieldset disabled={disabled||busy} className="mt-3 border-0 p-0 min-w-0">
 <Label htmlFor="aes-program" className="text-xs">{t("游戏程序（Shipping.exe / DLL）")}</Label>
 <div className="field-row mt-2"><Input data-path-drop="aes.program" id="aes-program" value={path} onChange={e=>{setPath(e.target.value);setResult(null);setUsed(null)}} placeholder="Game-Win64-Shipping.exe"/><Button id="pick-aes-program" size="icon" variant="outline" title={t("选择 AES 扫描程序")} onClick={()=>send({type:"pickAesProgram",current:path})}><FolderOpen size={14}/></Button></div>
 </fieldset>
 <div className="flex flex-wrap gap-2 mt-3"><Button id="scan-aes" size="sm" variant="outline" disabled={disabled||busy||!path.trim()} onClick={()=>send({type:"scanAes",path,containers,mode})}><Search size={13}/>{t("扫描本地 AES")}</Button><Button id="cancel-aes" size="sm" variant="outline" disabled={!busy} onClick={()=>send({type:"cancel"})}><Square size={11}/>{t("取消")}</Button></div>
 {busy&&<p id="aes-progress" className="help">{progress?.stage==="validating"?t("正在校验候选密钥"):t("正在扫描本地程序")} {progress&&<span className="mono">{progress.stage==="validating"?progress.completed+"/"+progress.total:Math.min(100,100*progress.completed/Math.max(1,progress.total)).toFixed(1)+"%"}</span>}</p>}
 {error&&<p id="aes-scan-error" className="error text-xs mt-3 break-all whitespace-pre-wrap">{t(error)}</p>}
 {result&&<div id="aes-result" className="mt-3"><p className="help">{t("候选数量")}：{result.candidates.length} · {result.elapsedSeconds.toFixed(1)} s</p>{result.validationNote&&<p className="help">{t(result.validationNote)}</p>}
 {result.truncated&&<p className="help">{t("候选达到 256 项上限，扫描已停止；这不是完整扫描结果。")}</p>}
 {result.validationLimited&&<p className="help">{t("自动校验仅处理前 32 个候选，其余保持未验证。")}</p>}
 {result.candidates.length===0&&<p className="help">{t("未找到符合特征的候选，可使用下方网站查询。")}</p>}
 <div className="max-h-64 overflow-auto space-y-2">{result.candidates.map((c,i)=><div key={c.key} className="rounded border bg-white p-3" data-aes-status={c.status}>
 <div className="flex flex-wrap items-center justify-between gap-2"><span className="text-xs font-medium">{t("候选")} {i+1} · {status(c.status)}</span><Button id={"use-aes-"+i} size="sm" variant="outline" disabled={disabled||busy||c.status==="rejected"} onClick={()=>{onUse(c.key);setUsed(i)}}>{used===i?t("已填入"):t("填入 AES 密钥")}</Button></div>
 <p data-aes-key className="help mono break-all select-text">0x{c.key}</p><p className="help">{t("熵值")} {c.entropy.toFixed(3)}</p>
 <p className="help mono">{t("偏移")} 0x{c.locations[0]?.offset.toString(16).toUpperCase()} · {t("命中次数")} {c.occurrences}</p>
 {c.checks.map(check=><p key={check.path} className="help break-all">{check.path.split(/[\\/]/).pop()} · {status(check.status)}</p>)}
 </div>)}</div><p className="help">{t("熵值只用于排列候选；容器校验通过才有匹配证据。")}</p></div>}
 <div className="mt-4 border-t pt-3"><p className="text-xs font-medium">{t("其他 AES 获取途径")}</p>
 <div className="flex flex-col gap-2 mt-2">
 <a id="aes-dumpster-site" className="text-xs underline underline-offset-4 inline-flex items-center gap-1" href="https://illusory.dev/aesdumpster/" onClick={e=>{e.preventDefault();send({type:"openAesWebsite",id:"dumpster"})}}>AES Dumpster – {t("在线扫描器")}<ExternalLink size={12}/></a>
 <a id="aes-collection-site" className="text-xs underline underline-offset-4 inline-flex items-center gap-1" href="https://cs.rin.ru/forum/viewtopic.php?f=10&t=100672" onClick={e=>{e.preventDefault();send({type:"openAesWebsite",id:"collection"})}}>{t("UE4/5 游戏 AES 密钥集合")}<ExternalLink size={12}/></a>
 </div><p className="help">{t("在系统浏览器打开；查询到的密钥可粘贴到上方 AES 输入框。")}</p></div>
 </section>
}

