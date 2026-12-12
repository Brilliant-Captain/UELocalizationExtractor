import {useEffect,useRef,useState} from 'react';
import {Button} from './ui/button';
import {Dialog,DialogContent,DialogDescription,DialogFooter,DialogHeader,DialogTitle} from './ui/dialog';
import {useI18n} from '../i18n';
const bridge=(window as any).chrome?.webview;
const send=(action:string)=>bridge?.postMessage({type:'applicationUpdate',action});
type Release={version:string;notes:string;archiveName:string;bytes:number};
export function SoftwareUpdate({manualRequest,busy,otherDialog}:{manualRequest:number;busy:boolean;otherDialog:boolean}){
 const {language,t}=useI18n();const tx=(zh:string,en:string)=>language==='en'?en:zh;
 const [state,setState]=useState<{status:string;release?:Release;manual?:boolean;text?:string;path?:string}>({status:'idle'}),[open,setOpen]=useState(false),[aiBusy,setAiBusy]=useState(false),[progress,setProgress]=useState({received:0,total:0});
 const dismissed=useRef('');const blocked=busy||aiBusy||otherDialog;
 useEffect(()=>{const receive=(event:any)=>{const m=event.data;if(m.type==='aiState'||m.type==='aiOperation')setAiBusy(!!m.busy);if(m.type==='updateProgress')setProgress(m);if(m.type==='updateState'){setState(previous=>({...m,release:m.release??previous.release}));if(m.status==='downloading')setProgress({received:0,total:m.release?.bytes??0});if(m.status==='skipped'){setOpen(false);dismissed.current=m.version;}if(m.manual){dismissed.current='';setOpen(true);}}};bridge?.addEventListener('message',receive);return()=>bridge?.removeEventListener('message',receive)},[]);
 useEffect(()=>{if(manualRequest>0){dismissed.current='';send('check')}},[manualRequest]);
 useEffect(()=>{if(state.status==='available'&&state.release&&dismissed.current!==state.release.version&&!blocked)setOpen(true)},[state,blocked]);
 const downloading=state.status==='downloading';
 const close=()=>{dismissed.current=state.release?.version??'';if(downloading)send('cancel');setOpen(false)};
 return <Dialog open={open&&!otherDialog} onOpenChange={value=>value?setOpen(true):close()}><DialogContent id="software-update-dialog" className="max-w-xl max-h-[85vh] overflow-y-auto"><DialogHeader>
  <DialogTitle>{state.status==='current'?tx('当前已是最新版本','You are up to date'):state.status==='checking'?tx('正在检查更新','Checking for updates'):state.release?tx('发现新版本','New version available')+' '+state.release.version:tx('软件更新','Application update')}</DialogTitle>
  <DialogDescription>{tx('更新由你选择。跳过此版本后，后续新版本仍会提示。','Updating is optional. Skipping this version still allows notifications for future versions.')}</DialogDescription>
 </DialogHeader>
 {state.release&&state.status!=='current'&&<><p className="text-sm break-all">{state.release.archiveName} · {(state.release.bytes/1048576).toFixed(1)} MiB</p><p className="text-xs text-muted-foreground">{tx('下载后解压运行新版本；当前程序和项目保持原样。','Extract the download and run the new version. Your current application and projects remain in place.')}</p>{state.release.notes&&<details><summary className="text-sm cursor-pointer">{tx('版本说明','Release notes')}</summary><pre className="mt-2 text-xs whitespace-pre-wrap break-words">{state.release.notes}</pre></details>}</>}
 {downloading&&<div role="status"><progress className="w-full" value={progress.received} max={progress.total||1}/><p className="text-xs">{tx('正在下载','Downloading')} {progress.total?Math.min(100,progress.received/progress.total*100).toFixed(0):0}%</p></div>}
 {state.status==='downloaded'&&<p id="update-download-complete" className="text-sm break-all" role="status">{tx('下载完成：','Downloaded: ')}{state.path}</p>}
 {state.status==='cancelled'&&<p role="status">{tx('已取消下载。','Download cancelled.')}</p>}
 {state.text&&<p className="text-sm" role="status">{t(state.text)}</p>}
 <DialogFooter className="flex-wrap gap-2">
  {downloading?<Button id="update-cancel" variant="outline" onClick={()=>send('cancel')}>{tx('取消下载','Cancel download')}</Button>:state.status==='downloaded'?<Button id="update-open-folder" onClick={()=>send('folder')}>{tx('打开下载目录','Open download folder')}</Button>:state.release&&state.status!=='current'&&state.status!=='checking'&&<Button id="update-download" onClick={()=>send('download')}>{tx('下载更新','Download update')}</Button>}
  <Button id="update-github" variant="outline" onClick={()=>send('github')}>{tx('前往 GitHub','Open GitHub')}</Button>
  {state.release&&state.status!=='current'&&!downloading?<Button id="update-skip" variant="ghost" onClick={()=>send('skip')}>{tx('跳过此版本','Skip this version')}</Button>:!downloading&&<Button variant="ghost" onClick={close}>{tx('关闭','Close')}</Button>}
 </DialogFooter></DialogContent></Dialog>;
}
