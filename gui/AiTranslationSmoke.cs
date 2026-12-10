using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
namespace ExtractorGui;
public partial class MainWindow {
    private async Task VerifyAiTranslation() {
        _finishing=true;
        try {
            async Task Wait(string expression) {for(int i=0;i<350;i++){if(await Browser.ExecuteScriptAsync(expression)=="true")return;await Task.Delay(40);}throw new IOException("AI UI timed out: "+expression);}
            async Task Click(string id){await Browser.ExecuteScriptAsync("document.querySelector("+JsonSerializer.Serialize(id)+").click()");await Task.Delay(70);}
            await Click("#ai-navigation");await Click("#ai-global-settings");await Wait("document.querySelector('#ai-api-key')?.type==='text'");
            using var settings=JsonDocument.Parse(File.ReadAllText(_args[1]));var c=settings.RootElement;
            _aiProject=AiProject.Create(_args[2]+".project",c.GetProperty("input").GetString()!,"Napoleonic Europe","Preserve all original formatting.");
            _aiProject.Name="SAMPLE_APP · AI 翻译";_aiProject.Provider.BaseUrl=c.GetProperty("endpoint").GetString()!;_aiProject.Provider.Model="fixture";_aiProject.Provider.RequestsPerMinute=600;_aiProject.Save();
            _aiApp!.Import(_aiProject);_aiApp.LastProject=_aiProject.Directory;_aiApp.Save(AiSettingsPath);
            AiCredentials.Set(_aiProject.Provider,"fixture-visible-key");
            SendAi();await Wait("document.querySelector('#ai-api-key')?.value==='fixture-visible-key'");
            _aiApp=null;_aiProject=null;EnsureAiSettings();if(_aiProject?.Provider.Model!="fixture"||AiCredentials.Get(_aiProject.Provider)!="fixture-visible-key")throw new IOException("Global AI settings did not restore.");
            AiCredentials.Set(_aiProject.Provider,"");SendAi();await Click("#ai-tab-task");await Wait("document.querySelectorAll('#ai-entry-table tbody tr').length===3");
            await Click("#ai-trial");await Wait("!document.querySelector('#ai-accept').disabled&&document.querySelectorAll('#ai-entry-table .candidate').length===3");
            await Click("#ai-accept");await Wait("document.querySelectorAll('#ai-entry-table .accepted').length===3");
            await Click("#ai-export");await Wait("document.querySelector('.ai-notice')?.textContent.includes('exports')===true");
            if(_aiProject.Rows.Any(r=>r.Status!="accepted"))throw new IOException("UI did not adopt translations.");
            _workbench=TextWorkbench.Open(_aiProject.Input);_aiProject.WorkbenchInput=_workbench.Input;_aiProject.WorkbenchRevision=_workbench.Revision;_aiProject.Save();SendAi();await Task.Delay(100);
            await Click("#ai-apply-workbench");await Wait("document.querySelector('#text-undo')?.disabled===false");
            if(_workbench.Entries[0].Text==_workbench.Entries[0].Original)throw new IOException("AI workbench handoff did not apply.");
            await Click("#text-undo");await Task.Delay(100);if(_workbench.Entries.Any(e=>e.Text!=e.Original))throw new IOException("AI undo failed.");
            await Click("#ai-navigation");
            var originalProject=_aiProject;
            string bulkSource=_args[2]+".bulk.locres";
            LocresDocument.Read(_aiProject.Input).Write(bulkSource,Enumerable.Range(0,205).Select(i=>new TextEntry(i,"Bulk","K"+i,"Line "+i,"Line "+i,10,(uint)i,0)).ToList());
            _aiProject=AiProject.Create(_args[2]+".bulk-project",bulkSource);BindAiProject(true);_aiSearch="";_aiFilter="";_aiPage=0;SendAi();
            await Wait("document.querySelectorAll('#ai-entry-table tbody tr').length===100");
            await Click("#ai-select-page");await Wait("document.querySelector('#ai-selection-count').textContent.includes('100')");
            await Click(".ai-pagination button:last-child");await Wait("document.querySelector('#ai-entry-table tbody tr').textContent.includes('K100')");
            await Click("#ai-select-page");await Wait("document.querySelector('#ai-selection-count').textContent.includes('200')");
            await Click("#ai-select-filtered");await Wait("document.querySelector('#ai-selection-count').textContent.includes('205')");
            await Click("#ai-bulk-blank");await Wait("document.querySelectorAll('#ai-entry-table .blank_intentional').length===100");
            if(_aiProject.Rows.Any(r=>r.Status!="blank_intentional"))throw new IOException("Cross-page blank selection lost rows.");
            await Click("#ai-undo");await Wait("document.querySelectorAll('#ai-entry-table .pending').length===100");
            if(_aiProject.Rows.Any(r=>r.Status!="pending"))throw new IOException("Bulk undo failed.");
            await Click("#ai-select-filtered");await Wait("!document.querySelector('#ai-bulk-keep').disabled");await Click("#ai-bulk-keep");await Wait("document.querySelectorAll('#ai-entry-table .keep_original').length===100");
            if(_aiProject.Rows.Any(r=>r.Translation!=r.Entry.Original))throw new IOException("Bulk keep source failed.");
            await Click("#ai-select-filtered");await Wait("!document.querySelector('#ai-bulk-pending').disabled");await Click("#ai-bulk-pending");await Wait("document.querySelectorAll('#ai-entry-table .pending').length===100");
            if(_aiProject.Rows.Any(r=>r.Locked))throw new IOException("Bulk requeue did not unlock entries.");
            await Click("#ai-tab-models");
            async Task Input(string selector,string value){await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector("+JsonSerializer.Serialize(selector)+");Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(n,"+JsonSerializer.Serialize(value)+");n.dispatchEvent(new Event('input',{bubbles:true}));})()");await Task.Delay(60);}
            foreach(string value in new[]{"0","0.","0.0","0.00","0.000","0.0000","0.00001"}){await Input("#ai-number-budget",value);await Wait("document.querySelector('#ai-number-budget').value==="+JsonSerializer.Serialize(value));}
            await Input("#ai-number-batchSize","500");await Click("#ai-save");await Wait("document.querySelector('#ai-save').disabled");
            if(_aiProject.Provider.Budget!=0.00001m||_aiProject.Provider.BatchSize!=500||_aiProject.Rows.Count!=205)throw new IOException("Numeric settings did not persist exactly.");
            _aiProject.Provider.Budget=0;_aiProject.Provider.BatchSize=12;_aiApp!.Import(_aiProject);_aiApp.Save(AiSettingsPath);
            _aiProject=originalProject;BindAiProject();_aiPage=0;SendAi();await Click("#ai-tab-task");await Wait("document.querySelectorAll('#ai-entry-table tbody tr').length===3");
            int checks=0;
            foreach(double width in new[]{980d,1260d})foreach(double height in new[]{760d,900d})foreach(double zoom in new[]{1d,1.25d})foreach(string language in new[]{"zh-CN","en"}) {
                Width=width;Height=height;Browser.ZoomFactor=zoom;
                await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector('#language-select');Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype,'value').set.call(n,"+JsonSerializer.Serialize(language)+");n.dispatchEvent(new Event('change',{bubbles:true}));})()");await Task.Delay(100);
                foreach(string tab in new[]{"task","terms","rules","memory","models","logs"}) {
                    await Click("#ai-tab-"+tab);
                    if(await Browser.ExecuteScriptAsync("document.querySelector('.sidebar').scrollHeight<=document.querySelector('.sidebar').clientHeight+2")!="true")throw new IOException("Sidebar overflow at "+height+" / "+zoom);
                    if(await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector('.sidebar-footer strong'),r=document.createRange();r.selectNodeContents(n);const a=r.getBoundingClientRect(),b=n.getBoundingClientRect();return Math.abs((a.left+a.right)-(b.left+b.right))<3})()")!="true")throw new IOException("Footer version is not centered.");
                    if(language=="zh-CN"&&tab=="task"&&await Browser.ExecuteScriptAsync("document.querySelector('#ai-run-state').textContent==='已完成'")!="true")throw new IOException("Run state not localized.");
                    if(language=="zh-CN"&&tab=="logs"&&await Browser.ExecuteScriptAsync("!(/\\b(success|translate|complete)\\b/.test(document.querySelector('#ai-workspace').innerText))")!="true")throw new IOException("AI log not localized.");
                    if(await Browser.ExecuteScriptAsync("document.documentElement.scrollWidth<=innerWidth+2")!="true")throw new IOException("AI page overflow: "+width+" / "+zoom+" / "+language+" / "+tab);checks++;
                }
            }
            Width=1260;Height=900;Browser.ZoomFactor=1;
            await Browser.ExecuteScriptAsync("chrome.webview.postMessage({type:'setLanguage',language:'zh-CN'})");await Click("#ai-tab-task");await Click("#ai-entry-table tbody tr");await Task.Delay(200);
            using(var image=File.Create(_args[2]+".ai-page.png"))await Browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
            await File.WriteAllTextAsync(_args[2]+".ai-test.json",JsonSerializer.Serialize(new {success=true,layoutChecks=checks,translated=true,adopted=true,exported=true,workbenchApplied=true,workbenchUndo=true,crossPageBulkEntries=205,bulkUndo=true,fiveDecimalInput=true,batchSize500=true,footerCentered=true,globalSettingsRestored=true,keyVisible=true,sidebarCompact=true,localized=true,originalsUnchanged=true}));
            Application.Current.Shutdown(0);
        }catch(Exception e){await File.WriteAllTextAsync(_args[2]+".ai-error.txt",e.ToString());Application.Current.Shutdown(1);}
    }
}
