using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
namespace ExtractorGui;
internal static class PathSmokeNative {
    [DllImport("user32.dll")]internal static extern nint GetWindow(nint window,uint command);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]internal static extern int GetClassName(nint window,StringBuilder text,int maximum);
    [DllImport("user32.dll")]internal static extern uint GetWindowThreadProcessId(nint window,out uint process);
    [DllImport("user32.dll")]internal static extern nint SendMessage(nint window,uint message,nint wparam,nint lparam);
}
public partial class MainWindow {
    private async Task VerifyPathWorkflow() {
        _finishing=true;
        try {
            async Task Wait(string js){for(int i=0;i<500;i++){if(JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync(js)))return;await Task.Delay(25);}throw new TimeoutException(js);}
            async Task<string> Value(string selector)=>JsonSerializer.Deserialize<string>(await Browser.ExecuteScriptAsync("document.querySelector("+JsonSerializer.Serialize(selector)+").value"))??"";
            async Task Set(string selector,string value,string kind="HTMLInputElement")=>await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector("+JsonSerializer.Serialize(selector)+");Object.getOwnPropertyDescriptor("+kind+".prototype,'value').set.call(n,"+JsonSerializer.Serialize(value)+");n.dispatchEvent(new Event('input',{bubbles:true}));n.dispatchEvent(new Event('change',{bubbles:true}));})()");
            async Task Page(string name){await Browser.ExecuteScriptAsync("document.querySelector("+JsonSerializer.Serialize(name=="extract"?"#extract-navigation":"#"+name+"-navigation")+").click()");await Task.Delay(50);}
            async Task Drop(string selector,string path) {
                await Browser.ExecuteScriptAsync("(()=>{document.querySelector('#path-smoke-file')?.remove();const n=document.createElement('input');n.type='file';n.id='path-smoke-file';n.style.display='none';document.body.appendChild(n);})()");
                using var document=JsonDocument.Parse(await Browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.getDocument","{}"));
                using var node=JsonDocument.Parse(await Browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.querySelector",JsonSerializer.Serialize(new{nodeId=document.RootElement.GetProperty("root").GetProperty("nodeId").GetInt32(),selector="#path-smoke-file"})));
                await Browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.setFileInputFiles",JsonSerializer.Serialize(new{nodeId=node.RootElement.GetProperty("nodeId").GetInt32(),files=new[]{path}}));
                await Browser.ExecuteScriptAsync("(()=>{const d=new DataTransfer();for(const f of document.querySelector('#path-smoke-file').files)d.items.add(f);const n="+(selector.Length==0?"window":"document.querySelector("+JsonSerializer.Serialize(selector)+")")+";n.dispatchEvent(new DragEvent('drop',{dataTransfer:d,bubbles:true,cancelable:true}));})()");
            }
            int pathChecks=0;
            async Task CheckPath(string selector,string source,string expected){await Drop(selector,source);await Wait("document.querySelector("+JsonSerializer.Serialize(selector)+").value==="+JsonSerializer.Serialize(expected));pathChecks++;}
            async Task NewDirectory(string selector,string folder){await Drop(selector,folder);await Wait("document.querySelector("+JsonSerializer.Serialize(selector)+").value.length>0");var value=await Value(selector);if(Path.GetDirectoryName(value)!=folder||Directory.Exists(value))throw new IOException("Output folder was not generated separately.");pathChecks++;}
            string root=Path.GetDirectoryName(_args[2])!,folder=Path.Combine(root,"拖放目录"),output=Path.Combine(root,"输出位置"),single=Path.Combine(root,"one-reference");Directory.CreateDirectory(folder);Directory.CreateDirectory(output);Directory.CreateDirectory(single);
            string program=Path.Combine(folder,"program.exe"),csv=Path.Combine(folder,"translated.csv"),pak=Path.Combine(folder,"sample.pak"),font=Path.Combine(folder,"replacement.ttf"),text=Path.Combine(folder,"translation.txt");
            foreach(var path in new[]{program,csv,pak,font})await File.WriteAllTextAsync(path,"fixture");
            File.Copy(_args[1],Path.Combine(single,"Game.locres"),true);
            var original=TextWorkbench.Open(_args[1]);original.Export(text,"txt");
            await Task.Delay(200);
            string navigation=JsonSerializer.Deserialize<string>(await Browser.ExecuteScriptAsync("JSON.stringify([...document.querySelectorAll('.sidebar .nav')].slice(0,11).map(n=>n.textContent.trim()))"))??"";
            if(navigation!=JsonSerializer.Serialize(new[]{"游戏解包","字体工程","资源提取","补丁打包","图片汉化","音频汉化","批量回填","翻译格式","AI 翻译","文本工作台","结果与冲突"},new JsonSerializerOptions{Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping}))throw new IOException("Navigation order mismatch: "+navigation);
            await CheckPath("#input",folder,folder);await CheckPath("#input",program,folder);
            await CheckPath("#output",output,Path.Combine(output,"Game.locres"));await CheckPath("#native-file",program,program);await CheckPath("#baseline",single,Path.Combine(single,"Game.locres"));
            await Page("unpack");await CheckPath("#unpack-input",folder,folder);await CheckPath("#unpack-input",pak,pak);await CheckPath("#unpack-output",output,output);
            await Browser.ExecuteScriptAsync("document.querySelector('#aes-program').closest('details')?.setAttribute('open','')");await CheckPath("#aes-program",program,program);
            await Page("font");await CheckPath("#font-input",folder,folder);await NewDirectory("#font-output",output);await CheckPath("#font-replacement",font,font);
            await Page("batch");await CheckPath("#batch-input",folder,folder);await NewDirectory("#batch-extractOutput",output);await CheckPath("#batch-csv",csv,csv);await NewDirectory("#batch-output",output);
            await Set("#batch-package","iostore","HTMLSelectElement");await Wait("document.querySelector('#batch-container')!==null");await CheckPath("#batch-container",folder,folder);
            await Page("mod");await CheckPath("#mod-fonts",folder,folder);await CheckPath("#mod-locres",_args[1],_args[1]);await NewDirectory("#mod-output",output);
            await Page("translation");await CheckPath("#translation-input",csv,csv);await CheckPath("#translation-output",output,Path.Combine(output,"translated.po"));
            await Browser.ExecuteScriptAsync("document.querySelector('#translation-textToLocres').click()");await CheckPath("#translation-input",text,text);await CheckPath("#translation-reference",_args[1],_args[1]);await CheckPath("#translation-output",output,Path.Combine(output,"translation.locres"));
            await Browser.ExecuteScriptAsync("document.querySelector('#translation-run').click()");await Wait("document.querySelector('#translation-result')!==null&&document.querySelector('#translation-cancel').disabled");
            var generated=LocresDocument.Read(Path.Combine(output,"translation.locres"));if(generated.Entries.Count!=original.Entries.Count)throw new IOException("GUI synthesis lost entries.");
            await Page("text");await Drop("",_args[1]);await Wait("document.querySelectorAll('#text-entry-table tbody tr').length===3&&!document.querySelector('#text-open').disabled");
            await Browser.ExecuteScriptAsync("document.querySelector('#text-merge-file').closest('details').open=true");await CheckPath("#text-merge-file",_args[1],_args[1]);
            await Set("#text-select-ranges","1-2");await Browser.ExecuteScriptAsync("document.querySelector('#text-select-range').click()");await Wait("!document.querySelector('#text-delete-selected').disabled");
            async Task ConfirmDelete(bool accept,Func<Task>? trigger=null) {
                bool handled=false;var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(75)};var owner=new WindowInteropHelper(this).Handle;
                timer.Tick+=(_,_)=>{var popup=PathSmokeNative.GetWindow(owner,6);var title=new StringBuilder(64);PathSmokeNative.GetClassName(popup,title,64);PathSmokeNative.GetWindowThreadProcessId(popup,out uint process);if(popup!=owner&&title.ToString()=="#32770"&&process==Environment.ProcessId){handled=true;timer.Stop();PathSmokeNative.SendMessage(popup,0x111,accept?6:7,0);}};
                timer.Start();try{if(trigger!=null)await trigger();else await Browser.ExecuteScriptAsync("document.querySelector('#text-delete-selected').click()");for(int i=0;i<100&&!handled;i++)await Task.Delay(50);if(!handled)throw new IOException("Delete confirmation was not shown.");await Wait("!document.querySelector('#text-open').disabled");}finally{timer.Stop();}
            }
            await ConfirmDelete(false);if(_workbench!.Entries.Count!=3)throw new IOException("Cancelled delete changed rows.");
            await ConfirmDelete(true);await Wait("document.querySelectorAll('#text-entry-table tbody tr').length===1&&document.querySelector('#text-delete-selected').disabled");
            await Browser.ExecuteScriptAsync("document.querySelector('#text-undo').click()");await Wait("document.querySelectorAll('#text-entry-table tbody tr').length===3");
            string importText=Path.Combine(root,"import.txt");
            var importLines=original.Entries.Select(e=>e.Text.Replace("\r\n","<cf>").Replace("\r","<cr>").Replace("\n","<lf>")).ToArray();importLines[0]="Imported by drop";
            await File.WriteAllLinesAsync(importText,importLines,new UTF8Encoding(false));
            await ConfirmDelete(false,()=>Drop("#text-import-all",importText));
            if(_workbench!.Entries[0].Text!=original.Entries[0].Text)throw new IOException("Cancelled import changed text.");
            await ConfirmDelete(true,()=>Drop("#text-import-all",importText));
            if(_workbench!.Entries[0].Text!="Imported by drop")throw new IOException("Text import drop did not apply.");
            await Browser.ExecuteScriptAsync("document.querySelector('#text-undo').click()");await Wait("!document.querySelector('#text-open').disabled");
            await ConfirmDelete(true,()=>Drop("#text-entry-table",importText));
            if(_workbench!.Entries[0].Text!="Imported by drop")throw new IOException("Workbench import routing did not apply.");
            await Browser.ExecuteScriptAsync("document.querySelector('#text-undo').click()");await Wait("!document.querySelector('#text-open').disabled");
            int layouts=0;await Page("translation");
            foreach(double width in new[]{980d,1260d})foreach(double zoom in new[]{1d,1.25d})foreach(string language in new[]{"zh-CN","en"}) {
                Width=width;Height=850;Browser.ZoomFactor=zoom;await Set("#language-select",language,"HTMLSelectElement");await Task.Delay(150);
                if(!JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("document.documentElement.scrollWidth<=innerWidth+2")))throw new IOException("Conversion page overflow.");
                await Browser.ExecuteScriptAsync("document.querySelector('#about-button').click()");await Wait("document.querySelector('#project-github')!==null");
                bool links=JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("document.querySelector('#project-github').href==='https://github.com/Brilliant-Captain/UELocalizationExtractor'&&document.querySelector('#community-discord').href==='https://discord.com/invite/2cWbAahVsn'"));
                if(!links)throw new IOException("Community links differ from the requested URLs.");
                bool fits=JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector('[role=dialog]'),r=n.getBoundingClientRect();return r.left>=-1&&r.right<=innerWidth+1&&r.height<=innerHeight+1&&n.scrollWidth<=n.clientWidth+2})()"));if(!fits)throw new IOException("About dialog overflow.");
                await Browser.ExecuteScriptAsync("document.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',code:'Escape',bubbles:true}))");await Wait("document.querySelector('[role=dialog]')===null");layouts++;
            }
            await File.WriteAllTextAsync(_args[2]+".paths-test.json",JsonSerializer.Serialize(new{success=true,pathChecks,nativeFolderDrop=true,rangeDelete=true,undo=true,deleteCancel=true,synthesis=true,navigationOrder=true,communityLinks=true,layoutChecks=layouts}));
            Application.Current.Shutdown(0);
        }catch(Exception ex){await File.WriteAllTextAsync(_args[2]+".paths-error.txt",ex.ToString());Application.Current.Shutdown(1);}
    }
}
