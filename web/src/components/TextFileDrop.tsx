import {useEffect,useState} from "react";
import {FileText,X} from "lucide-react";
import {useI18n} from "../i18n";
const bridge=(window as any).chrome?.webview;
export function TextFileDrop({busy}:{busy:boolean}){
 const {t}=useI18n();
 const [dragging,setDragging]=useState(false),[error,setError]=useState(""),[pathHint,setPathHint]=useState(""),[dropAction,setDropAction]=useState("path");
 useEffect(()=>{
  const receive=(event:any)=>{if(event.data.type==="textDropError")setError(event.data.text);if(event.data.type==="textOpened"||event.data.type==="pathDropComplete")setError("")};
  bridge?.addEventListener("message",receive);return()=>bridge?.removeEventListener("message",receive);
 },[]);
 useEffect(()=>{
  let depth=0,highlight:HTMLElement|null=null;
  const files=(event:DragEvent)=>Array.from(event.dataTransfer?.types??[]).includes("Files");
  const visible=(node:HTMLElement)=>node.getClientRects().length>0;
  const activeDialog=()=>Array.from(document.querySelectorAll<HTMLElement>('[role=dialog]')).reverse().find(visible);
  const target=(event:DragEvent):HTMLElement|null=>{
   const node=event.target instanceof Element?event.target:null;
   const root=activeDialog()??document;
   const label=node?.closest('label[for]') as HTMLLabelElement|null;
   const direct=node?.closest('[data-path-drop]')??node?.closest('.field-row,.ai-path,.ai-field')?.querySelector('[data-path-drop]')??(label?document.getElementById(label.htmlFor):null);
   if(direct instanceof HTMLElement&&direct.dataset.pathDrop&&root.contains(direct))return direct;
   const name=event.dataTransfer?.files[0]?.name??"";
   let preferred=/\.locres$/i.test(name)?'[data-path-drop="ai.input"],[data-path-drop="font.textFile"],[data-path-drop="mod.locres"],[data-path-drop="translation.reference"]':/\.csv$/i.test(name)?'[data-path-drop="ai.input"],[data-path-drop="font.textFile"],[data-path-drop="batch.csv"]':/\.(ttf|otf|ufont)$/i.test(name)?'[data-path-drop="font.replacement"]':"";
   if(/\.(csv|txt|json)$/i.test(name)&&!activeDialog()){
    const importer=document.querySelector<HTMLElement>('[data-path-drop="text.importAll"]');
    if(importer&&visible(importer))return importer;
   }
   if(name.toLowerCase()==="project.db"){
    const opener=Array.from(root.querySelectorAll<HTMLElement>('[data-path-drop="ai.open"]')).find(visible);if(opener)return opener;
   }
   const match=preferred?Array.from(root.querySelectorAll<HTMLElement>(preferred)).find(visible):null;
   if(match)return match;
   if(/\.(locres|uasset|umap)$/i.test(name))return null;
   return Array.from(root.querySelectorAll<HTMLElement>('[data-default-path-drop]')).find(visible)??null;
  };
  const mark=(event:DragEvent)=>{const n=target(event);if(highlight!==n){highlight?.classList.remove('path-drop-active');highlight=n;highlight?.classList.add('path-drop-active')}setDropAction(n?.dataset.pathDrop==="ai.open"?"project":n?.dataset.pathDrop==="text.open"?"text":n instanceof HTMLButtonElement||n instanceof HTMLTextAreaElement?"import":"path");setPathHint(n?((n instanceof HTMLInputElement||n instanceof HTMLTextAreaElement?n.labels?.[0]?.textContent??n.placeholder:n.getAttribute("aria-label")??n.textContent)??""):"")};
  const enter=(event:DragEvent)=>{if(files(event)){event.preventDefault();depth++;setDragging(true);mark(event)}};
  const over=(event:DragEvent)=>{if(files(event)){event.preventDefault();mark(event);if(event.dataTransfer)event.dataTransfer.dropEffect=busy||highlight?.matches(':disabled')?"none":"copy"}};
  const leave=(event:DragEvent)=>{if(files(event)&&--depth<=0)reset()};
  const reset=()=>{depth=0;setDragging(false);highlight?.classList.remove('path-drop-active');highlight=null};
  const drop=async(event:DragEvent)=>{
   if(!files(event))return;const destination=target(event);event.preventDefault();event.stopPropagation();reset();setError("");
   const selected=Array.from(event.dataTransfer?.files??[]);
   if(busy){setError("请等待当前任务完成后再拖入文件。");return}
   if(selected.length!==1){setError("请每次拖入一个文件或文件夹。");return}
   if(!destination&&activeDialog()){setError("请把文件或文件夹拖到对应路径框。");return}
   if(destination?.matches(':disabled')){setError("此路径输入框当前不可用。");return}
   if(!destination&&!/\.(locres|uasset|umap)$/i.test(selected[0].name)){setError("请把文件或文件夹拖到对应路径框。");return}
   if(!bridge?.postMessageWithAdditionalObjects){setError("请更新 WebView2 Runtime 以启用文件拖放。");return}
   try{
    const native=selected[0];
    const message=destination?{type:"pathDrop",target:destination.dataset.pathDrop,current:destination instanceof HTMLInputElement||destination instanceof HTMLTextAreaElement?destination.value:"",mode:destination.dataset.dropMode??"",input:destination.dataset.dropSource??"",format:destination.dataset.dropFormat??""}:{type:"textDrop",op:"open"};
    bridge.postMessageWithAdditionalObjects(message,[native]);
   }catch{setError("拖入的文件路径无效。")}
  };
  window.addEventListener("dragenter",enter);window.addEventListener("dragover",over);window.addEventListener("dragleave",leave);window.addEventListener("drop",drop);window.addEventListener("blur",reset);window.addEventListener("dragend",reset);
  return()=>{highlight?.classList.remove('path-drop-active');window.removeEventListener("dragenter",enter);window.removeEventListener("dragover",over);window.removeEventListener("dragleave",leave);window.removeEventListener("drop",drop);window.removeEventListener("blur",reset);window.removeEventListener("dragend",reset)};
 },[busy]);
 return <>{dragging&&<div id="text-drop-overlay" className="text-drop-overlay"><FileText size={36}/><strong>{t(busy?"请等待当前任务完成后再拖入文件。":dropAction==="project"?"松开鼠标，打开项目":dropAction==="import"?"松开鼠标，导入文件":dropAction==="text"?"松开鼠标，在文本工作台打开":pathHint?"松开鼠标，自动填写路径":"松开鼠标，在文本工作台打开")}</strong><span>{pathHint||"LOCRES · UASSET · UMAP"}</span></div>}{error&&<div id="text-drop-error" className="text-drop-error" role="alert"><span>{t(error)}</span><button aria-label={t("关闭")} onClick={()=>setError("")}><X size={16}/></button></div>}</>
}
