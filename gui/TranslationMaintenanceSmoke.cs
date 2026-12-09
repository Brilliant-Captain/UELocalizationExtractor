using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
namespace ExtractorGui;
public partial class MainWindow {
    private async Task VerifyTranslationMaintenance() {
        _finishing=true;
        try {
            string root=_args[1],current=Path.Combine(root,"current.locres"),old=Path.Combine(root,"old.locres"),filter=Path.Combine(root,"filter.json");
            await File.WriteAllTextAsync(filter,JsonSerializer.Serialize(new{entries=new[]{new{@namespace="N",key="A",text="旧译文"},new{@namespace="N",key="B",text="Same"}}}));
            async Task Wait(string js){for(int i=0;i<500;i++){if(JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync(js)))return;await Task.Delay(25);}throw new TimeoutException(js);}
            async Task Set(string selector,string value,string kind="HTMLInputElement")=>await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector("+JsonSerializer.Serialize(selector)+");Object.getOwnPropertyDescriptor("+kind+".prototype,'value').set.call(n,"+JsonSerializer.Serialize(value)+");n.dispatchEvent(new Event('input',{bubbles:true}));n.dispatchEvent(new Event('change',{bubbles:true}));})()");
            async Task Click(string selector)=>await Browser.ExecuteScriptAsync("document.querySelector("+JsonSerializer.Serialize(selector)+").click()");
            async Task Drop(string selector,string path) {
                await Browser.ExecuteScriptAsync("(()=>{document.querySelector('#maintenance-file')?.remove();const n=document.createElement('input');n.id='maintenance-file';n.type='file';n.style.display='none';document.body.appendChild(n);})()");
                using var tree=JsonDocument.Parse(await Browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.getDocument","{}"));
                using var node=JsonDocument.Parse(await Browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.querySelector",JsonSerializer.Serialize(new{nodeId=tree.RootElement.GetProperty("root").GetProperty("nodeId").GetInt32(),selector="#maintenance-file"})));
                await Browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.setFileInputFiles",JsonSerializer.Serialize(new{nodeId=node.RootElement.GetProperty("nodeId").GetInt32(),files=new[]{path}}));
                await Browser.ExecuteScriptAsync("(()=>{const d=new DataTransfer();d.items.add(document.querySelector('#maintenance-file').files[0]);document.querySelector("+JsonSerializer.Serialize(selector)+").dispatchEvent(new DragEvent('drop',{dataTransfer:d,bubbles:true,cancelable:true}));})()");
            }
            async Task Apply() {
                bool handled=false;var owner=new WindowInteropHelper(this).Handle;var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(75)};
                timer.Tick+=(_,_)=>{var w=PathSmokeNative.GetWindow(owner,6);var name=new StringBuilder(64);PathSmokeNative.GetClassName(w,name,64);PathSmokeNative.GetWindowThreadProcessId(w,out uint pid);if(w!=owner&&name.ToString()=="#32770"&&pid==Environment.ProcessId){handled=true;timer.Stop();PathSmokeNative.SendMessage(w,0x111,6,0);}};
                timer.Start();try{await Click("#text-apply-plan");for(int i=0;i<100&&!handled;i++)await Task.Delay(50);if(!handled)throw new IOException("Missing confirmation.");await Wait("!document.querySelector('#text-open').disabled&&document.querySelector('#text-change-preview')===null");}finally{timer.Stop();}
            }
            await Task.Delay(200);await Click("#text-navigation");await Browser.ExecuteScriptAsync("window.chrome.webview.postMessage({type:'textWorkbench',op:'open',path:"+JsonSerializer.Serialize(current)+"})");
            await Wait("document.querySelectorAll('#text-entry-table tbody tr').length===4&&!document.querySelector('#text-open').disabled");
            await Click("#text-entry-table tr[data-entry-id='2'] button");await Set("#text-edit-value","Earlier manual edit");await Click("#text-apply");await Wait("!document.querySelector('#text-open').disabled");
            await Browser.ExecuteScriptAsync("document.querySelector('#text-merge-file').closest('details').open=true");await Drop("#text-merge-file",old);await Wait("document.querySelector('#text-merge-file').value.length>0");
            await Set("#text-merge-mode","textAndHash","HTMLSelectElement");await Click("#text-preview-merge");await Wait("document.querySelector('#text-apply-plan')!==null&&!document.querySelector('#text-apply-plan').disabled");await Apply();
            var entry=_workbench!.Entries.Single(e=>e.Id==0);if(entry.Text!="旧译文"||entry.SourceHash!=77||entry.NamespaceHash!=10||entry.KeyHash!=20)throw new IOException("Text/hash overwrite differs from selection.");
            await Wait("document.querySelector('#text-difference-count').textContent==='1'");await Click("#text-preview-keep");await Wait("document.querySelector('#text-apply-plan')!==null");await Apply();
            if(_workbench.Entries.Count!=1||_workbench.Entries[0].Key!="A")throw new IOException("Cleanup retained an unrelated manual edit.");
            await Click("#text-undo");await Wait("document.querySelectorAll('#text-entry-table tbody tr').length===4");
            await Browser.ExecuteScriptAsync("document.querySelector('#text-filter-file').closest('details').open=true");await Drop("#text-filter-file",filter);await Wait("document.querySelector('#text-filter-file').value.length>0");
            await Set("#text-filter-limit","1");await Click("#text-preview-filter");await Wait("document.querySelector('#text-apply-plan')!==null");
            if(_textPlan!.Matched!=2||_textPlan.Removed!=1)throw new IOException("Filter deletion limit mismatch.");await Apply();
            if(_workbench.Entries.Any(e=>e.Id==0)||_workbench.Entries.Count!=3)throw new IOException("Filter removed the wrong rows.");
            await Click("#text-undo");await Wait("document.querySelectorAll('#text-entry-table tbody tr').length===4&&document.querySelector('#text-difference-count').textContent==='1'&&document.querySelector('#text-maintenance-result')===null");
            var isolated=TextWorkbench.Open(current);var stale=isolated.PlanMerge(old,"text");isolated.Edit(isolated.Entries[2] with{Text="changed"});bool rejected=false;try{isolated.ApplyPlan(stale);}catch(IOException){rejected=true;}if(!rejected||isolated.Entries[0].Text!="New source")throw new IOException("Stale preview applied.");
            string oldCsv=Path.Combine(root,"old.csv"),newCsv=Path.Combine(root,"new.csv"),output=Path.Combine(root,"csv-output");Directory.CreateDirectory(output);
            await File.WriteAllTextAsync(oldCsv,"key,source,Translation\r\nA,复用译文,unused\r\n");await File.WriteAllTextAsync(newCsv,"key,source,Translation,source_hash\r\nA,新A,,001\r\nX,新X,,002\r\n");
            await Click("#translation-navigation");await Click("#translation-csvReuse");await Drop("#translation-input",newCsv);await Drop("#translation-reference",oldCsv);await Drop("#translation-output",output);
            await Wait("document.querySelector('#translation-reference').value.length>0&&document.querySelector('#translation-output').value.length>0&&!document.querySelector('#translation-run').disabled");await Click("#translation-fill-empty");await Click("#translation-run");
            await Wait("document.querySelector('#translation-result')!==null&&document.querySelector('#translation-cancel').disabled");
            var resultPath=JsonSerializer.Deserialize<string>(await Browser.ExecuteScriptAsync("document.querySelector('#translation-result-path').textContent"))!;var csv=CsvTable.Read(resultPath,CancellationToken.None,"key","source","translation");if(csv.Rows[0][2]!="复用译文"||csv.Rows[1][2]!="新X"||csv.Rows[0][3]!="001")throw new IOException("GUI reuse did not preserve the expected data.");
            await Click("#text-navigation");await Click("#text-preview-keep");await Wait("document.querySelector('#text-change-preview')!==null");
            int checks=0;
            foreach(double width in new[]{980d,1260d})foreach(double zoom in new[]{1d,1.25d})foreach(string language in new[]{"zh-CN","en"}) {
                Width=width;Height=900;Browser.ZoomFactor=zoom;await Set("#language-select",language,"HTMLSelectElement");await Task.Delay(150);
                foreach(string page in new[]{"translation","text"}){await Click("#"+page+"-navigation");await Task.Delay(70);if(!JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("document.documentElement.scrollWidth<=innerWidth+2")))throw new IOException("Maintenance layout overflow.");checks++;}
            }
            Width=1600;Height=1000;Browser.ZoomFactor=1;await Set("#language-select","zh-CN","HTMLSelectElement");await Browser.ExecuteScriptAsync("document.querySelector('.text-maintenance').scrollIntoView({block:'start'})");await Task.Delay(150);
            using(var file=File.Create(_args[2]+".maintenance-ui.png"))await Browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
            await File.WriteAllTextAsync(_args[2]+".maintenance-test.json",JsonSerializer.Serialize(new{success=true,textAndHash=true,keepOnlyLastDifferences=true,filterLimit=true,undoMetadata=true,stalePreviewRejected=true,csvReuse=true,layoutChecks=checks}));Application.Current.Shutdown(0);
        }catch(Exception ex){await File.WriteAllTextAsync(_args[2]+".maintenance-error.txt",ex.ToString());Application.Current.Shutdown(1);}
    }
}
