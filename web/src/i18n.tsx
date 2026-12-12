import {createContext,useCallback,useContext,useEffect,useState,type ReactNode} from "react";
import english from "./locales/en.json";
import messages from "./locales/messages.json";
export type Language="zh-CN"|"en";
type Variables=Record<string,string|number>;
const bridge=(window as any).chrome?.webview;
const chinese:Record<string,string>={matched:"已识别",no_supported_call_patterns:"未发现受支持的调用结构",candidates_need_review:"候选待复核"};
const toChinese:Record<string,string>={...Object.fromEntries(Object.entries(english).map(([zh,en])=>[en,zh])),...messages,...chinese};
const toEnglish:Record<string,string>={...Object.fromEntries(Object.entries(messages).map(([en,zh])=>[zh,en])),...english};
const prefixes={en:Object.keys(toEnglish).filter(k=>k.length>8).sort((a,b)=>b.length-a.length),'zh-CN':Object.keys(toChinese).filter(k=>k.length>8).sort((a,b)=>b.length-a.length)};
export function translate(language:Language,key:string,values:Variables={}){
 const dictionary=language==='en'?toEnglish:toChinese;
 const line=(s:string)=>{if(dictionary[s])return dictionary[s];const prefix=prefixes[language].find(k=>s.startsWith(k)&&/^[\s:：—(]/.test(s.slice(k.length)));return prefix?dictionary[prefix]+s.slice(prefix.length):s;};
 let value=key.split('\n').map(line).join('\n');
 if(key.startsWith("skipped: "))value=language==="en"?key:"已跳过："+key.slice(9);
 return value.replace(/\\n/g,"\n").replace(/\{(\w+)\}/g,(match,k)=>values[k]===undefined?match:String(values[k]));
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
