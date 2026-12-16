import {NativeProtection,type EncryptionDetection,type EncryptionProfile} from './NativeProtection';
import './audio.css';
import {useEffect,useLayoutEffect,useRef,useState} from "react";
import {ArrowRight,CheckCircle2,FolderOpen,Package,Square} from "lucide-react";
import {Button} from "@/components/ui/button";
import {Card} from "@/components/ui/card";
import {Input} from "@/components/ui/input";
import {Label} from "@/components/ui/label";
import {useI18n} from "../i18n";
const bridge=(window as any).chrome?.webview;
const send=(message:any)=>bridge?.postMessage(message);
const initial={keyMode:"auto",keyExe:"",keyReference:"",keyExeHash:"",keyReferenceHash:"",packages:"",encryption:"none",encryptionKey:"",keyGuid:"00000000000000000000000000000000",assets:"",fonts:"",locres:"",output:"",package:"pak",version:"",name:"LocalizationFonts_P",gameRoot:"",culture:"en",locresName:"Game.locres"};
type Preview={ready:boolean;fontRoot:string;gameRoot:string;gameRoots:string[];locresTarget:string;fontCount:number;bytes:number;errors:string[];assetCount:number;files:{path:string;kind:string;bytes:number}[]};
type Result={output:string;packageDirectory:string;gameRoot:string;locresTarget:string;fontCount:number;fileCount:number;packages:{name:string;path:string;bytes:number;sha256:string}[]};
export function ModPatchView({disabled,fontDirectory,locresFile,packagesDirectory}:{disabled:boolean;fontDirectory:{path:string;assets?:boolean;version?:string}|null;locresFile?:{path:string}|null;packagesDirectory?:{path:string}|null}){
 const {t}=useI18n();
 const [sourceMode,setSourceMode]=useState("resources");
 const [detection,setDetection]=useState<EncryptionDetection|null>(null);
 const configRef=useRef(initial);
 useEffect(()=>{if(packagesDirectory){setSourceMode("packages");change({packages:packagesDirectory.path,fonts:"",assets:"",locres:"",output:"",encryption:"none",encryptionKey:"",keyGuid:"00000000000000000000000000000000",keyExeHash:"",keyReferenceHash:""})}},[packagesDirectory]);
 const [config,setConfig]=useState(initial),[busy,setBusy]=useState(false),[preview,setPreview]=useState<Preview|null>(null),[result,setResult]=useState<Result|null>(null),[error,setError]=useState(""),[status,setStatus]=useState("准备就绪"),[logs,setLogs]=useState<string[]>([]);
 const viewport=useRef<HTMLDivElement>(null),[follow,setFollow]=useState(true);
 configRef.current=config;
 const change=(patch:Partial<typeof initial>)=>{const reset='keyExe' in patch||'keyReference' in patch||'keyMode' in patch;setConfig(c=>({...c,...patch,...('keyExe' in patch?{keyReference:""}:{}),...(reset?{encryptionKey:"",keyGuid:"00000000000000000000000000000000",keyExeHash:"",keyReferenceHash:""}:{})}));if(reset)setDetection(null);setPreview(null);setResult(null);setError("");setStatus("准备就绪")};
 const useProfile=(p:EncryptionProfile)=>{setConfig(c=>({...c,keyMode:"auto",keyExe:p.exe,keyReference:p.reference,encryptionKey:p.key,keyGuid:p.guid,keyExeHash:p.exeHash,keyReferenceHash:p.referenceHash}));setPreview(null);setResult(null);setError("")};
 const detect=(value= configRef.current)=>send({type:"projectRun",action:"modDetectKey",config:value});
 useEffect(()=>{if(locresFile){setSourceMode("resources");change({packages:"",locres:locresFile.path})}},[locresFile]);
 useEffect(()=>{if(fontDirectory){setSourceMode("resources");change({packages:"",... (fontDirectory.assets?{assets:fontDirectory.path,package:"iostore",...(fontDirectory.version?{version:fontDirectory.version}:{})}:{fonts:fontDirectory.path}),output:""})}},[fontDirectory]);
 useEffect(()=>{
  const receive=(event:any)=>{const m=event.data;if(m.kind!=="mod")return;
   if(m.type==="projectConfig")change(m.config);
   if(m.type==="projectPicked"){
    change({[m.field]:m.path});
    if(m.field==="keyExe"||m.field==="keyReference"){
     const next={...configRef.current,[m.field]:m.path,encryptionKey:"",keyGuid:"00000000000000000000000000000000",keyExeHash:"",keyReferenceHash:"",...(m.field==="keyExe"?{keyReference:""}:{})};setConfig(next);if(next.keyExe)detect(next);
    }
   }
   if(m.type==="projectBusy"){setBusy(true);setResult(null);setError("");setLogs([]);setFollow(true);setStatus("处理中");if(m.action==="modInspect")setPreview(null)}
   if(m.type==="projectLog")setLogs(lines=>[...lines.slice(-499),m.text]);
   if(m.type==="projectComplete"){if(m.action==="modDetectKey"){setDetection(m.result);setPreview(null);setResult(null);setStatus(m.result.status==="verified"?"密钥识别完成":m.result.status==="choose"?"请选择已验证配置":"未找到已验证密钥");if(m.result.status==="verified")useProfile(m.result.profiles[0]);}else if(m.action==="modInspect"){setPreview(m.result);setStatus(m.result.ready?"预检通过":"预检未通过")}else{setResult(m.result);setStatus("补丁生成完成")}}
   if(m.type==="projectError"){setError(m.text);setPreview(null);setStatus("处理未完成")}
   if(m.type==="projectCancelled"){setStatus("已取消");setPreview(null)}
   if(m.type==="projectIdle")setBusy(false);
  };
  bridge?.addEventListener("message",receive);return()=>bridge?.removeEventListener("message",receive);
 },[]);
 useLayoutEffect(()=>{if(follow&&viewport.current)viewport.current.scrollTop=viewport.current.scrollHeight},[logs,follow]);
 const locked=disabled||busy;
 const run=(action:string)=>send({type:"projectRun",action,config});
 const path=(key:"fonts"|"assets"|"locres"|"output"|"packages",label:string,placeholder:string)=><div className="field"><Label className="field-label" htmlFor={"mod-"+key}>{t(label)}</Label><div className="field-row"><Input data-path-drop={"mod."+key} data-default-path-drop={key==="fonts"?"true":undefined} id={"mod-"+key} value={config[key]} placeholder={t(placeholder)} onChange={e=>change({[key]:e.target.value})}/><Button variant="outline" size="icon" aria-label={t(label)} title={t(label)} onClick={()=>send({type:"projectPick",kind:"mod",field:key,current:config[key]})}><FolderOpen size={14}/></Button></div></div>;
 return <div id="mod-view" className="grid-main">
  <Card className="p-6 shadow-none gap-0 min-w-0"><div className="section-number mono">{t("补丁打包")}</div><h2 className="card-title">{t("补丁内容与原生加密")}</h2>
   <fieldset disabled={locked} className="border-0 p-0 min-w-0">
    <div className="field"><Label className="field-label" htmlFor="mod-source-mode">{t("打包来源")}</Label><select id="mod-source-mode" className="w-full rounded border p-2 text-xs" value={sourceMode} onChange={e=>{setSourceMode(e.target.value);change({packages:"",fonts:"",assets:"",locres:""})}}><option value="resources">{t("译文、字体与资源")}</option><option value="packages">{t("已有 MOD（例如音频输出）")}</option></select></div>
    {sourceMode==="packages"?path("packages","已有 MOD 目录","选择音频生成的 mod 目录，或其上级输出目录"):<>
    {path("fonts","替换后的字体目录（可选）","选择字体替换输出目录，或其中的 files 目录")}
    {path("assets","附加资源目录（可选）","选择字库或图片输出目录，或其中的 assets 目录")}
    {path("locres","翻译完成的 locres（可选）","选择最终译文文件")}
    </>}
    {path("output","新建补丁输出目录","选择新的独立输出目录")}
    {sourceMode==="resources"&&<>
    <div className="two-fields"><div className="field"><Label className="field-label" htmlFor="mod-package">{t("打包方式")}</Label><select id="mod-package" className="w-full rounded border p-2 text-xs" value={config.package} onChange={e=>change({package:e.target.value})}><option value="pak">{t("单 PAK 补丁")}</option><option value="iostore">{t("IoStore 三件套")}</option></select></div><div className="field"><Label className="field-label" htmlFor="mod-version">{t("引擎版本")}</Label><select id="mod-version" className="w-full rounded border p-2 text-xs" value={config.version} onChange={e=>change({version:e.target.value})}><option value="">{t(config.package==="iostore"?"请选择游戏引擎版本":"默认 PAK 格式")}</option>{["UE4_25","UE4_26","UE4_27",...Array.from({length:9},(_,n)=>"UE5_"+n)].map(v=><option key={v}>{v}</option>)}</select></div></div>
    <p className="help">{t(config.package==="pak"?"译文和全部替换字体合并到一个 PAK。":"IoStore 输出同名 PAK、UTOC、UCAS，三个文件一起使用；译文与字体保存在配套 PAK。")}</p>
    <div className="field"><Label className="field-label" htmlFor="mod-name">{t("补丁名称（不含扩展名）")}</Label><Input id="mod-name" value={config.name} onChange={e=>change({name:e.target.value})}/></div>
    <div className="field"><Label className="field-label" htmlFor="mod-game-root">{t("游戏顶层名")}</Label><Input id="mod-game-root" list="mod-roots" value={config.gameRoot} placeholder={t("留空，从字体目录自动识别")} onChange={e=>change({gameRoot:e.target.value})}/><datalist id="mod-roots">{preview?.gameRoots.map(root=><option key={root} value={root}/>)}</datalist><p className="help">{t("Engine 字体仍保留原路径；游戏顶层名用于构造译文路径。")}</p></div>
    <div className="two-fields"><div className="field"><Label className="field-label" htmlFor="mod-culture">{t("语言目录")}</Label><Input id="mod-culture" value={config.culture} onChange={e=>change({culture:e.target.value})}/></div><div className="field"><Label className="field-label" htmlFor="mod-locres-name">{t("译文目标文件名")}</Label><Input id="mod-locres-name" value={config.locresName} onChange={e=>change({locresName:e.target.value})}/></div></div>
    </>}
    {sourceMode==="packages"&&<p className="help">{t("保留原 MOD 的容器结构和文件名，仅复制到新输出目录并按需加密。")}</p>}
    <NativeProtection id="mod" value={config} onChange={change} onDetect={()=>detect()} onProfile={useProfile} detection={detection}/>
   </fieldset>
   <div className="start-row flex-wrap"><Button id="mod-inspect" variant="outline" disabled={locked||(config.encryption==="aes256"&&config.keyMode==="auto"&&(!config.keyReferenceHash||!config.encryptionKey))||!(config.locres||config.assets||config.fonts||config.packages)} onClick={()=>run("modInspect")}>{t("预览补丁内容")}</Button><Button id="mod-build" disabled={locked||!preview?.ready||!config.output||(config.encryption==="aes256"&&config.keyMode==="auto"&&(!config.keyReferenceHash||!config.encryptionKey))} onClick={()=>run("modBuild")}>{t("生成补丁 MOD")}<ArrowRight size={14}/></Button><Button id="mod-cancel" variant="outline" disabled={!busy} onClick={()=>send({type:"cancel"})}><Square size={12}/>{t("取消")}</Button></div>
  </Card>
  <div className="space-y-4 min-w-0">
   <Card className="p-6 shadow-none gap-3"><div className="flex items-center gap-2"><Package size={17}/><h2 id="mod-status" className="card-title mb-0" role="status" aria-live="polite">{t(status)}</h2></div>
    {error&&<p id="mod-error" role="alert" className="text-xs text-destructive whitespace-pre-wrap break-words">{t(error)}</p>}
    {!preview&&!result&&!error&&<><p className="help m-0">{t("选择译文、字体或图片资源，再预览补丁内容。")}</p><pre className="text-xs mono whitespace-pre-wrap break-all rounded-md border bg-muted/30 p-3">{"<"+t("游戏顶层名")+">\n└─ Content\n   ├─ Localization/Game/en/Game.locres\n   └─ <"+t("原字体路径")+">"}</pre></>}
    {preview&&!result&&<div id="mod-preview" className="space-y-3">{sourceMode==="packages"?<p className="text-sm">{t("容器文件")} <strong className="mono">{preview.files.length}</strong> · {(preview.bytes/1048576).toFixed(2)} MiB</p>:<><p className="text-sm">{t("字体数量")} <strong className="mono">{preview.fontCount}</strong> · {t("图片与其他资源")} <strong className="mono">{preview.assetCount}</strong> · {(preview.bytes/1048576).toFixed(2)} MiB</p><p className="help">{t("识别到的游戏顶层名")}：<strong id="mod-detected-root" className="text-foreground">{preview.gameRoot||"—"}</strong></p><p className="help">{t("译文在补丁中的路径")}</p><p id="mod-target-path" className="text-xs mono break-all rounded border p-3">{preview.locresTarget||"—"}</p></>}{preview.errors.map((message,index)=><p className="text-xs text-destructive break-words" key={index}>{t(message)}</p>)}<details><summary className="text-xs cursor-pointer">{t("查看资源文件清单")}</summary><div className="max-h-52 overflow-auto mt-2">{preview.files.slice(0,100).map(f=><div className="file-row mono" key={f.path}>{f.path}</div>)}</div>{preview.files.length>100&&<p className="help">{t("显示前 100 项，完整清单随输出保存。")}</p>}</details></div>}
    {result&&<div id="mod-result" className="space-y-3"><div className="flex gap-2 items-center text-sm"><CheckCircle2 size={16}/>{t("补丁已生成并通过回读校验")}</div><p className="help">{sourceMode==="resources"&&<>{t("字体数量")}：{result.fontCount} · </>}{t("文件总数")}：{result.fileCount}</p><p className="text-xs mono break-all">{result.locresTarget}</p>{result.packages.map(file=><div className="file-row" key={file.name}><strong className="mono text-foreground">{file.name}</strong><p className="help m-0">{(file.bytes/1048576).toFixed(2)} MiB</p></div>)}<p id="mod-result-path" className="text-xs mono break-all select-text">{result.packageDirectory}</p><Button id="mod-open" variant="outline" onClick={()=>send({type:"projectOpen",kind:"mod"})}><FolderOpen size={14}/>{t("打开 MOD 目录")}</Button><p className="help">{t("将 MOD 目录中的全部同名补丁文件一起放入游戏的 Content/Paks/~mods。")}</p></div>}
   </Card>
   <Card className="p-4 shadow-none gap-2"><h2 className="text-xs font-semibold">{t("运行日志")}</h2><div id="mod-log" ref={viewport} onScroll={e=>{const node=e.currentTarget;setFollow(node.scrollHeight-node.clientHeight-node.scrollTop<32)}} className="text-xs mono whitespace-pre-wrap break-all overflow-auto max-h-48 min-h-12">{logs.map(line=>t(line)).join("\n")}</div></Card>
  </div>
 </div>;
}
