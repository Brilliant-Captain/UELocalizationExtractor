import {useEffect,useState} from "react";
import {ArrowRight,CheckCircle2,FileOutput,FolderOpen,Languages,Square} from "lucide-react";
import {Button} from "@/components/ui/button";
import {Card} from "@/components/ui/card";
import {Input} from "@/components/ui/input";
import {Label} from "@/components/ui/label";
import {Checkbox} from "@/components/ui/checkbox";
import {useI18n} from "../i18n";

const bridge=(window as any).chrome?.webview;
const send=(message:any)=>bridge?.postMessage(message);
type Mode="csvToPo"|"normalizePo"|"textToLocres"|"csvReuse";
type Config={mode:Mode;input:string;output:string;header:string;normalize:boolean;csvEncoding:string;reference:string;textFormat:string;fillEmpty:boolean;reuseSource:string};
type Result={mode:Mode;output:string;entries:number;changed:number;translated:number;skipped:number;duplicates:number;headerDetected:boolean;bom:boolean;filled:number};
const initial:Config={mode:"csvToPo",input:"",output:"",header:"auto",normalize:true,csvEncoding:"utf-8",reference:"",textFormat:"auto",fillEmpty:false,reuseSource:"source"};

export function TranslationFormatView({disabled}:{disabled:boolean}){
 const {t}=useI18n();
 const [config,setConfig]=useState(initial),[busy,setBusy]=useState(false),[result,setResult]=useState<Result|null>(null),[error,setError]=useState(""),[status,setStatus]=useState("准备就绪");
 const change=(patch:Partial<Config>)=>{setConfig(c=>({...c,...patch}));setResult(null);setError("");setStatus("准备就绪")};
 useEffect(()=>{
  const receive=(event:any)=>{const m=event.data;
   if(m.type==="translationConfig")change(m.config);
   if(m.type==="translationPicked")change(m.field==="input"?{input:m.path,output:""}:m.field==="reference"?{reference:m.path}:{output:m.path});
   if(m.type==="translationBusy"){setBusy(true);setResult(null);setError("");setStatus("正在转换")}
   if(m.type==="translationComplete"){setResult(m.result);setStatus("转换完成")}
   if(m.type==="translationError"){setError(m.text);setStatus("转换未完成")}
   if(m.type==="translationCancelled")setStatus("已取消");
   if(m.type==="translationIdle")setBusy(false);
  };
  bridge?.addEventListener("message",receive);return()=>bridge?.removeEventListener("message",receive);
 },[]);
 const locked=busy||disabled;
 const pick=(field:"input"|"output"|"reference")=>send({type:"translationPick",field,mode:config.mode,current:config[field],input:config.input});
 return <div id="translation-view" className="grid-main">
  <Card className="p-6 shadow-none gap-4 min-w-0">
   <div><div className="section-number mono">{t("01 / 格式设置")}</div><h2 className="card-title">{t("选择转换操作")}</h2></div>
   <fieldset disabled={locked} className="border-0 p-0 m-0 min-w-0 space-y-5">
    <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
     {([{id:"csvToPo",label:"CSV 转 PO"},{id:"normalizePo",label:"PO 上下文修正"},{id:"textToLocres",label:"TXT / JSON 合成 Locres"},{id:"csvReuse",label:"CSV 翻译复用"}] as const).map(mode=><Button key={mode.id} id={"translation-"+mode.id} type="button" variant={config.mode===mode.id?"default":"outline"} className="h-auto py-3 text-xs whitespace-normal" aria-pressed={config.mode===mode.id} onClick={()=>change({mode:mode.id,input:"",output:"",reference:""})}><Languages size={15}/>{t(mode.label)}</Button>)}
    </div>
    <div><Label className="field-label" htmlFor="translation-input">{t(config.mode==="csvReuse"?"新待处理 CSV":"输入文件")}</Label><div className="field-row"><Input data-path-drop="translation.input" data-default-path-drop="true" data-drop-mode={config.mode} id="translation-input" value={config.input} onChange={e=>change({input:e.target.value,output:""})} placeholder={config.mode==="csvReuse"?t("选择新待处理 CSV"):config.mode==="textToLocres"?t("选择纯文本 TXT、含名称 TXT 或 JSON"):config.mode==="csvToPo"?t("选择 UnrealLocres 导出的 CSV"):t("选择需要修正的 PO")}/><Button variant="outline" size="icon" aria-label={t("选择待转换文件")} title={t("选择待转换文件")} onClick={()=>pick("input")}><FolderOpen size={15}/></Button></div></div>
    <div><Label className="field-label" htmlFor="translation-output">{t(config.mode==="csvReuse"?"输出文件夹":config.mode==="textToLocres"?"输出 Locres 文件":"输出 PO 文件")}</Label><div className="field-row"><Input data-path-drop="translation.output" data-drop-mode={config.mode} data-drop-source={config.input} id="translation-output" value={config.output} onChange={e=>change({output:e.target.value})} placeholder={t("留空自动另存到输入文件旁")}/><Button variant="outline" size="icon" aria-label={t(config.mode==="csvReuse"?"选择输出文件夹":config.mode==="textToLocres"?"输出 Locres 文件":"另存 PO 文件")} title={t(config.mode==="csvReuse"?"选择输出文件夹":config.mode==="textToLocres"?"输出 Locres 文件":"另存 PO 文件")} onClick={()=>pick("output")}><FileOutput size={15}/></Button></div><p className="help">{t("自动避开已有文件名；原文件保持完整。")}</p></div>
    {config.mode==="csvReuse"&&<>
     <div><Label className="field-label" htmlFor="translation-reference">{t("旧翻译 CSV")}</Label><div className="field-row"><Input id="translation-reference" data-path-drop="translation.reference" data-drop-mode={config.mode} value={config.reference} onChange={e=>change({reference:e.target.value})}/><Button variant="outline" size="icon" aria-label={t("选择旧翻译 CSV")} onClick={()=>pick("reference")}><FolderOpen size={15}/></Button></div></div>
     <div><Label className="field-label" htmlFor="translation-reuse-source">{t("从旧文件读取哪一列")}</Label><select id="translation-reuse-source" className="h-9 w-full rounded-md border px-3 text-xs" value={config.reuseSource} onChange={e=>change({reuseSource:e.target.value})}><option value="source">{t("source（原工具规则）")}</option><option value="translation">Translation</option></select></div>
     <Label className="option-line"><Checkbox id="translation-fill-empty" checked={config.fillEmpty} onCheckedChange={v=>change({fillEmpty:v===true})}/>{t("将新文件 source 填入仍为空的 Translation")}</Label>
     <p className="help">{t("按 key 精确匹配后覆盖新 Translation，未匹配保持原值；空白回填最后执行。旧 key 重复时取最后一条。")}</p>
     <p className="help">{t("自动识别常用编码及逗号、分号、制表符。保留新文件其他列，另存 UTF-8 BOM CSV。")}</p>
    </>}
    {config.mode==="textToLocres"&&<>
     <div><Label className="field-label" htmlFor="translation-text-format">{t("输入文本格式")}</Label><select id="translation-text-format" className="h-9 w-full rounded-md border px-3 text-xs" value={config.textFormat} onChange={e=>change({textFormat:e.target.value})}><option value="auto">{t("自动识别")}</option><option value="txt">{t("TXT（仅文本）")}</option><option value="txtNames">{t("TXT（含名称）")}</option><option value="json">JSON</option></select></div>
     <div><Label className="field-label" htmlFor="translation-reference">{t("参考 Locres（TXT 必选）")}</Label><div className="field-row"><Input id="translation-reference" data-path-drop="translation.reference" data-drop-mode={config.mode} value={config.reference} onChange={e=>change({reference:e.target.value})} placeholder={t("选择原始词表，保留命名空间、键和哈希")}/><Button variant="outline" size="icon" aria-label={t("选择参考词表")} onClick={()=>pick("reference")}><FolderOpen size={15}/></Button></div><p className="help">{t("纯 TXT 按参考词表行序回填，含名称 TXT 按名称匹配。JSON 可使用自带的版本与哈希直接合成。")}</p></div>
     <div><Label className="field-label" htmlFor="translation-text-encoding">{t("TXT 输入编码")}</Label><select id="translation-text-encoding" className="h-9 w-full rounded-md border px-3 text-xs" value={config.csvEncoding} onChange={e=>change({csvEncoding:e.target.value})}><option value="utf-8">UTF-8</option><option value="gb18030">GB18030</option></select></div>
    </>}
    {config.mode==="csvToPo"&&<>
     <div><Label className="field-label" htmlFor="translation-header">{t("CSV 表头")}</Label><select id="translation-header" className="h-9 w-full rounded-md border bg-transparent px-3 text-xs" value={config.header} onChange={e=>change({header:e.target.value})}><option value="auto">{t("自动识别表头")}</option><option value="present">{t("第一行为表头")}</option><option value="absent">{t("无表头（三列）")}</option></select></div>
     <Label className="option-line"><Checkbox id="translation-normalize" disabled={locked} checked={config.normalize} onCheckedChange={v=>change({normalize:v===true})}/>{t("同时修正为 Unreal 上下文")}</Label>
     <div><Label className="field-label" htmlFor="translation-encoding">{t("CSV 输入编码")}</Label><select id="translation-encoding" className="h-9 w-full rounded-md border bg-transparent px-3 text-xs" value={config.csvEncoding} onChange={e=>change({csvEncoding:e.target.value})}><option value="utf-8">UTF-8</option><option value="gb18030">{t("GB18030（旧中文 CSV）")}</option></select><p className="help">{t("默认 UTF-8；旧中文 CSV 可选择 GB18030。输出统一为 UTF-8。")}</p></div>
    </>}
   </fieldset>
   <div className="flex flex-wrap gap-2 pt-2"><Button id="translation-run" disabled={locked||!config.input.trim()||(config.mode==="csvReuse"&&!config.reference.trim())||(config.mode==="textToLocres"&&!config.reference.trim()&&(config.textFormat==="txt"||config.textFormat==="txtNames"||(config.textFormat==="auto"&&/\.txt$/i.test(config.input))))} onClick={()=>send({type:"translationRun",config})}>{busy?t("正在转换"):t("开始转换")}<ArrowRight size={14}/></Button><Button id="translation-cancel" disabled={!busy} variant="outline" onClick={()=>send({type:"cancel"})}><Square size={12}/>{t("取消")}</Button></div>
  </Card>
  <div className="space-y-4 min-w-0">
   <Card className="p-6 shadow-none gap-3"><div className="section-number mono">{t("02 / 转换结果")}</div><h2 id="translation-status" className="card-title" role="status" aria-live="polite">{t(status)}</h2>
    {error&&<div id="translation-error" role="alert" className="rounded-md border border-destructive/30 p-3 text-xs text-destructive break-words">{t(error)}</div>}
    {!result&&!error&&<p className="help m-0">{t("转换在本机完成，结果可用于 Poedit 或 Unreal 本地化流程。")}</p>}
    {result&&<div id="translation-result" className="space-y-3">
     <div className="flex items-center gap-2 text-sm"><CheckCircle2 size={16}/>{t(result.mode==="csvReuse"?"CSV 译文复用完成并通过回读校验":result.mode==="textToLocres"?"Locres 已合成并通过回读校验":"PO 文件已保存")}</div>
     <div className="grid grid-cols-2 gap-2">{[{label:"输出条目",value:result.entries},{label:result.mode==="csvReuse"?"实际修改":result.mode==="textToLocres"?"更新文本":"已修正上下文",value:result.changed},...(result.mode==="csvReuse"?[{label:"按 key 匹配",value:result.translated},{label:"空白回填",value:result.filled},{label:"重复旧 key（末条优先）",value:result.duplicates}]:result.mode==="csvToPo"?[{label:"已有译文",value:result.translated},{label:"合并重复条目",value:result.duplicates},{label:"跳过空原文",value:result.skipped}]:[])].map(item=><div key={item.label} className="rounded-md border p-3"><p className="text-xs text-muted-foreground">{t(item.label)}</p><p className="mono text-xl mt-1">{item.value.toLocaleString()}</p></div>)}</div>
     <p className="help">{result.mode==="csvReuse"?t("已保留新文件所有行及其他列，原文件保持完整。"):result.mode==="textToLocres"?t("保留本地化身份与原文哈希，输出文件已回读核对。"):result.mode==="csvToPo"?t(result.headerDetected?"已识别并移除表头；输出 UTF-8 无 BOM。":"按三列数据读取；输出 UTF-8 无 BOM。"):t("保留原 PO 的 BOM、注释、译文和其他条目。")}</p>
     <p id="translation-result-path" className="text-xs mono break-all select-text">{result.output}</p><Button id="translation-open" variant="outline" onClick={()=>send({type:"translationOpen"})}><FolderOpen size={14}/>{t("打开输出目录")}</Button>
    </div>}
   </Card>
   <Card className="p-6 shadow-none gap-3"><h2 className="card-title">{t("格式说明")}</h2><p className="help m-0">{t("TXT 合成需要原始 Locres；JSON 使用文本工作台导出的结构。合成结果另存为新文件。")}</p><p className="help m-0">{t("CSV 三列依次为 Key、SourceString、TranslationString。表头会自动识别，支持引号、多行文本和空译文。")}</p><div className="rounded-md border bg-muted/30 p-3 text-xs mono break-all space-y-2"><p>Key → ,Key</p><p>Namespace::Key → Namespace,Key</p><p>Namespace,Key → Namespace,Key</p></div><p className="help m-0">{t("PO 修正仅调整 msgctxt；已规范的上下文保持原样。")}</p><p className="help m-0">{t("批量回填的偏移工作表继续在原页面处理；本页用于带有 Unreal Key 的词表。")}</p></Card>
  </div>
 </div>;
}
