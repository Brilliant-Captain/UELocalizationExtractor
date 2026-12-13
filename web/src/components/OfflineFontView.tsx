import {useEffect,useState} from "react";
import {FolderOpen,ExternalLink,Square} from "lucide-react";
import {Button} from "@/components/ui/button";
import {Card} from "@/components/ui/card";
import {Input} from "@/components/ui/input";
import {Label} from "@/components/ui/label";
import {useI18n} from "../i18n";

const bridge=(window as any).chrome?.webview;
const send=(value:any)=>bridge?.postMessage(value);
type FontItem={path:string;supported:boolean;format:string;mode:string;height:number;pages:number;glyphs:number;error:string};
const initial={input:"",output:"",replacement:"",textFile:"",characters:"",version:"",targetAssets:[] as string[],atlasSize:4096,fontSize:0,renderMode:"auto",skipSupplementary:true,package:"iostore",name:"Fonts_P"};

export function OfflineFontView({disabled,onRuntime,onPackage}:{disabled:boolean;onRuntime:()=>void;onPackage?:(path:string)=>void}){
 const {t}=useI18n();const [config,setConfig]=useState(initial),[busy,setBusy]=useState(false),[fonts,setFonts]=useState<FontItem[]>([]),[preview,setPreview]=useState<any>(null),[result,setResult]=useState<any>(null),[error,setError]=useState(""),[logs,setLogs]=useState<string[]>([]);
 const change=(key:keyof typeof initial,value:any)=>{setConfig(c=>({...c,[key]:value,...(["input","version"].includes(key)?{targetAssets:[]}: {})}));setPreview(null);setResult(null);setError("");if(["input","version"].includes(key))setFonts([]);};
 useEffect(()=>{
  const receive=(event:any)=>{const m=event.data;
   if(m.type==="unpackComplete"&&m.report?.output)change("input",m.report.output);
   if(m.kind!=="font")return;
   if(m.type==="projectConfig"&&m.config){setConfig(c=>({...c,...m.config,targetAssets:Array.isArray(m.config.targetAssets)?m.config.targetAssets:c.targetAssets}));setPreview(null);}
   if(m.type==="projectPicked"&&m.field in initial)change(m.field,m.path);
   if(m.type==="projectBusy"&&String(m.action).startsWith("offlineFont")){setBusy(true);setError("");setLogs([]);setResult(null);}
   if(m.type==="projectLog")setLogs(v=>[...v.slice(-299),m.text]);
   if(m.type==="projectComplete"&&m.action==="offlineFontScan"){setFonts(m.result.fonts);setConfig(c=>({...c,targetAssets:m.result.fonts.filter((f:FontItem)=>f.supported).map((f:FontItem)=>f.path)}));setPreview(null);setError((m.result.errors??[]).join("\n"));}
   if(m.type==="projectComplete"&&m.action==="offlineFontInspect")setPreview(m.result);
   if(m.type==="projectComplete"&&m.action==="offlineFontBuild")setResult(m.result);
   if(m.type==="projectError")setError(m.text);
   if(m.type==="projectCancelled")setError(t("已取消"));
   if(m.type==="projectIdle")setBusy(false);
  };bridge?.addEventListener("message",receive);return()=>bridge?.removeEventListener("message",receive);
 },[t]);
 const blocked=disabled||busy;
 const run=(action:string)=>send({type:"projectRun",action,config:action==="offlineFontScan"?{...config,targetAssets:null}:config});
 const path=(key:"input"|"output"|"replacement"|"textFile",label:string)=><div className="field"><Label htmlFor={"offline-font-"+key}>{t(label)}</Label><div className="field-row"><Input data-path-drop={"font."+key} data-default-path-drop={key==="input"?"true":undefined} id={"offline-font-"+key} value={config[key]} onChange={e=>change(key,e.target.value)}/><Button variant="outline" size="icon" title={t(label)} onClick={()=>send({type:"projectPick",kind:"font",field:key,current:config[key]})}><FolderOpen size={14}/></Button></div></div>;
 const mode=(value:string)=>t(value==="alpha"?"Alpha 透明度":value==="distance-field"?"距离场（灰度）":"灰度覆盖");
 const ready=!!config.input&&!!config.version&&!!config.output&&!!config.replacement&&config.targetAssets.length>0&&!!(config.textFile||config.characters.trim());
 return <div className="grid-main" id="offline-font-view"><Card className="p-6 gap-0 shadow-none"><div className="section-number mono">FONT / ASSETS</div><div className="card-title">{t("离线字库")}</div>
  <fieldset disabled={blocked} className="border-0 p-0 min-w-0"><div className="field"><Label>{t("字体处理方式")}</Label><select id="font-mode" className="w-full rounded border p-2 text-xs" value="offline" onChange={e=>{if(e.target.value==="runtime")onRuntime();}}><option value="runtime">{t("运行时字体（UFONT）")}</option><option value="offline">{t("离线字库（Font / 图集）")}</option></select><p className="help">{t("软件内置字形生成与资源重建，无需安装虚幻引擎。")}</p></div>
  {path("input","原始解包资源目录")}
  <div className="field"><Label htmlFor="offline-font-version">{t("引擎版本")}</Label><select id="offline-font-version" className="w-full rounded border p-2 text-xs" value={config.version} onChange={e=>change("version",e.target.value)}><option value="">{t("请选择引擎版本")}</option>{["UE4_25","UE4_26","UE4_27",...Array.from({length:9},(_,i)=>"UE5_"+i)].map(v=><option key={v}>{v}</option>)}</select></div>
  <Button id="offline-font-scan" variant="outline" disabled={blocked||!config.input||!config.version} onClick={()=>run("offlineFontScan")}>{t("扫描离线字库")}</Button>
  {path("replacement","替换字体（TTF / OTF / UFONT）")}{path("textFile","字符来源（Locres / CSV / TXT）")}
  <div className="field"><Label htmlFor="offline-font-characters">{t("附加字符")}</Label><textarea id="offline-font-characters" className="w-full rounded border p-2 text-xs min-h-20" value={config.characters} onChange={e=>change("characters",e.target.value)}/><p className="help">{t("从译文收集所需字符，或直接输入文字。基础西文字符会自动保留。")}</p></div>
  <label className="option-line"><input id="offline-font-skip" type="checkbox" checked={config.skipSupplementary} onChange={e=>change("skipSupplementary",e.target.checked)}/>{t("跳过离线格式不支持的补充平面字符")}</label>
  {path("output","新建字体输出目录")}
  <div className="two-fields"><div className="field"><Label>{t("图集大小")}</Label><select id="offline-font-atlas" className="w-full rounded border p-2 text-xs" value={config.atlasSize} onChange={e=>change("atlasSize",Number(e.target.value))}>{[1024,2048,4096,8192].map(v=><option key={v} value={v}>{v} × {v}</option>)}</select></div><div className="field"><Label htmlFor="offline-font-size">{t("字号（像素，0 保留原字号）")}</Label><Input id="offline-font-size" type="number" min={0} max={128} value={config.fontSize} onChange={e=>change("fontSize",Number(e.target.value))}/></div></div>
  <div className="field"><Label>{t("图集采样方式")}</Label><select id="offline-font-render-mode" className="w-full rounded border p-2 text-xs" value={config.renderMode} onChange={e=>change("renderMode",e.target.value)}><option value="auto">{t("自动保留原材质通道")}</option><option value="alpha">{mode("alpha")}</option><option value="gray">{mode("gray")}</option><option value="distance-field">{mode("distance-field")}</option></select></div>
  <div className="two-fields"><div className="field"><Label>{t("打包方式")}</Label><select id="offline-font-package" className="w-full rounded border p-2 text-xs" value={config.package} onChange={e=>change("package",e.target.value)}><option value="none">{t("仅生成资源")}</option><option value="pak">PAK</option><option value="iostore">IoStore</option></select></div><div className="field"><Label>{t("补丁文件名")}</Label><Input id="offline-font-name" value={config.name} onChange={e=>change("name",e.target.value)}/></div></div>
  </fieldset><div className="start-row flex-wrap"><Button id="offline-font-inspect" variant="outline" disabled={blocked||!ready} onClick={()=>run("offlineFontInspect")}>{t("预检字库")}</Button><Button id="offline-font-build" disabled={blocked||!ready||!preview?.ready} onClick={()=>run("offlineFontBuild")}>{t("生成离线字体补丁")}</Button><Button id="offline-font-cancel" variant="outline" disabled={!busy} onClick={()=>send({type:"cancel"})}><Square size={12}/>{t("取消")}</Button></div>
 </Card><div className="right-column"><Card className="p-5 shadow-none"><div className="card-title">{t("选择需要重建的字库")} · {config.targetAssets.length}</div><div className="max-h-80 overflow-auto">{fonts.map(f=><label className="file-row block" key={f.path}><input type="checkbox" disabled={blocked||!f.supported} checked={config.targetAssets.includes(f.path)} onChange={e=>change("targetAssets",e.target.checked?[...config.targetAssets,f.path]:config.targetAssets.filter(x=>x!==f.path))}/><span className="mono break-all"> {f.path}</span><p className="help">{f.supported?`${mode(f.mode)} · ${f.height}px · ${f.glyphs} ${t("字符")}`:t(f.error)}</p></label>)}</div></Card>
 <Card className="p-5 shadow-none"><div className="status-title">{t(busy?"处理中":result?"处理完成":preview?.ready?"可以生成":"准备就绪")}</div>{error&&<p id="offline-font-error" className="error text-xs whitespace-pre-wrap break-all">{t(error)}</p>}{preview&&<div id="offline-font-preview"><p className="help">{t("所需字符")}：{preview.characters}</p>{preview.skippedCharacters?.length>0&&<p className="help">{t("已跳过补充平面字符")}：{preview.skippedCharacters.join(" ")}</p>}{preview.errors?.map((e:string,i:number)=><p className="error text-xs" key={i}>{t(e)}</p>)}</div>}{result&&<div id="offline-font-result"><p>{t("字库数量")}：{result.fonts}</p><p className="help mono break-all">{result.output}</p><p className="help">{t("原始备份、重建资源、图集预览和补丁已写入输出目录。")}</p>{onPackage&&<Button variant="outline" onClick={()=>onPackage(result.output)}>{t("用于补丁打包")}</Button>}<Button variant="outline" onClick={()=>send({type:"projectOpen",kind:"font"})}><ExternalLink size={14}/>{t("打开输出目录")}</Button></div>}</Card>
 <div className="log-card" style={{minHeight:180}}><div className="log-head">{t("运行日志")}</div><div className="log-body"><div className="log-content mono">{logs.map(line=>t(line)).join("\n")}</div></div></div></div></div>;
}
