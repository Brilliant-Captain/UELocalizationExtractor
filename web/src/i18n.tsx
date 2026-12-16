import {createContext,useCallback,useContext,useEffect,useState,type ReactNode} from "react";
import english from "./locales/en.json";
import messages from "./locales/messages.json";
export type Language="zh-CN"|"en";
type Variables=Record<string,string|number>;
const bridge=(window as any).chrome?.webview;
const chinese:Record<string,string>={matched:"已识别",no_supported_call_patterns:"未发现受支持的调用结构",candidates_need_review:"候选待复核"};
const toChinese:Record<string,string>={...Object.fromEntries(Object.entries(english).map(([zh,en])=>[en,zh])),...messages,...chinese};
const toEnglish:Record<string,string>={...Object.fromEntries(Object.entries(messages).map(([en,zh])=>[zh,en])),...english};
const dictionaries={en:toEnglish,'zh-CN':toChinese};
const prefixes=Object.fromEntries(Object.entries(dictionaries).map(([language,dictionary])=>[language,Object.keys(dictionary).filter(k=>k.length>4&&!/\{\w+\}/.test(k)).sort((a,b)=>b.length-a.length)])) as Record<Language,string[]>;
const escapePattern=(value:string)=>value.replace(/[.*+?^${}()|[\]\\]/g,"\\$&");
const templates=Object.fromEntries(Object.entries(dictionaries).map(([language,dictionary])=>[language,Object.entries(dictionary).flatMap(([source,target])=>{
 const matches=[...source.matchAll(/\{(\w+)\}/g)];if(!matches.length||source.replace(/\{\w+\}/g,'').length<4)return [];
 let pattern='',cursor=0;const names:string[]=[];for(const match of matches){pattern+=escapePattern(source.slice(cursor,match.index))+'(.*?)';names.push(match[1]);cursor=match.index!+match[0].length;}
 pattern+=escapePattern(source.slice(cursor));return [{pattern:new RegExp('^'+pattern+'$'),names,target,specificity:source.length-matches.length*3}];
 }).sort((a,b)=>b.specificity-a.specificity)])) as Record<Language,{pattern:RegExp;names:string[];target:string;specificity:number}[]>;
export function translate(language:Language,key:string,values:Variables={}){
 const dictionary=dictionaries[language];
 const direct=(s:string,depth=0):string=>{
  const spacing=/^(\s+)(\S[\s\S]*)$/.exec(s);if(spacing&&depth<4)return spacing[1]+direct(spacing[2],depth+1);
  const wrapper=prefixes[language].find(k=>/^(ERROR|Error|错误|Unpack backend validation or processing failed|解包引擎检测或处理失败)[:：]\s*$/.test(k)&&s.startsWith(k));
  if(wrapper&&depth<4)return dictionary[wrapper].replace(/\\n/g,"\n")+direct(s.slice(wrapper.length),depth+1);
  const file=/^(.*\.(?:uasset|umap|uexp|ubulk|wav|ogg|mp3|flac|binka|csv|json|pak|utoc|ucas))(:\s+|：)(.+)$/i.exec(s);
  if(file&&depth<4)return file[1]+file[2]+direct(file[3],depth+1);
  if(dictionary[s])return dictionary[s].replace(/\\n/g,"\n");
  for(const template of templates[language]){const match=template.pattern.exec(s);if(match)return template.target.replace(/\\n/g,"\n").replace(/\{(\w+)\}/g,(token,name)=>{const i=template.names.indexOf(name);return i<0?token:match[i+1]});}
  const prefix=prefixes[language].find(k=>s.startsWith(k)&&(/[:：\s]$/.test(k)||/^[\s:：—(]/.test(s.slice(k.length))));if(!prefix)return s;const tail=s.slice(prefix.length);const nested=/^(ERROR|Error|错误|Unpack backend validation or processing failed|解包引擎检测或处理失败)[:：]\s*$/.test(prefix);return dictionary[prefix].replace(/\\n/g,"\n")+(nested&&depth<4?direct(tail,depth+1):tail);
 };
 const line=(s:string)=>{const result=direct(s);if(result!==s)return result;const asset=/^(.*\.(?:uasset|umap|uexp|ubulk|wav|ogg|mp3|flac|binka|csv|json|pak|utoc|ucas))(:\s+|：)(.+)$/i.exec(s);return asset?asset[1]+asset[2]+direct(asset[3]):s;};
 let value=key.split('\n').map(line).join('\n');
 if(key.startsWith("skipped: "))value=language==="en"?key:"已跳过："+key.slice(9);
 return value.replace(/\{(\w+)\}/g,(match,k)=>values[k]===undefined?match:String(values[k]));
}
const Context=createContext({language:"zh-CN" as Language,setLanguage:(_language:Language)=>{},t:(key:string,values?:Variables)=>translate("zh-CN",key,values)});
export function I18nProvider({children}:{children:ReactNode}){
 const [language,setCurrent]=useState<Language>("zh-CN");
 useEffect(()=>{const receive=(event:any)=>{if(event.data?.type==="language")setCurrent(event.data.language==="en"?"en":"zh-CN")};bridge?.addEventListener("message",receive);return()=>bridge?.removeEventListener("message",receive)},[]);
 useEffect(()=>{document.documentElement.lang=language;document.title=translate(language,"虚幻引擎本地化提取器")},[language]);
 const setLanguage=useCallback((next:Language)=>{if(next!=="zh-CN"&&next!=="en")return;setCurrent(next);bridge?.postMessage({type:"setLanguage",language:next})},[]);
 const t=useCallback((key:string,values?:Variables)=>translate(language,key,values),[language]);
 return <Context.Provider value={{language,setLanguage,t}}>{children}</Context.Provider>;
}
export const useI18n=()=>useContext(Context);
