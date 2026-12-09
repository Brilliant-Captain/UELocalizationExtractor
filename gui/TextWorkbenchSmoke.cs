using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
namespace ExtractorGui;
public partial class MainWindow {
    private async Task VerifyTextWorkbench() {
        _finishing = true;
        try {
            async Task Wait(string js) { for (int n = 0; n < 400; n++) { if (JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync(js))) return; await Task.Delay(30); } throw new TimeoutException(js); }
            async Task Set(string selector, string value, string kind = "HTMLInputElement") {
                await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector("+JsonSerializer.Serialize(selector)+");Object.getOwnPropertyDescriptor("+kind+".prototype,'value').set.call(n,"+JsonSerializer.Serialize(value)+");n.dispatchEvent(new Event('input',{bubbles:true}));n.dispatchEvent(new Event('change',{bubbles:true}));})()");
            }
            await Task.Delay(200);
            await Browser.ExecuteScriptAsync("document.querySelector('#text-navigation').click()");
            await Wait("document.querySelector('#text-empty')!==null");
            await Browser.ExecuteScriptAsync("window.chrome.webview.postMessage({type:'textWorkbench',op:'open',path:"+JsonSerializer.Serialize(_args[1])+"})");
            await Wait("document.querySelectorAll('#text-entry-table tbody tr').length===3&&!document.querySelector('#text-open').disabled");
            await Browser.ExecuteScriptAsync("document.querySelector('#text-entry-table tbody tr button').click()");
            await Wait("document.querySelector('#text-edit-value')!==null");
            await Set("#text-edit-value", "工作台译文 {0}", "HTMLTextAreaElement");
            await Wait("!document.querySelector('#text-apply').disabled");
            await Browser.ExecuteScriptAsync("document.querySelector('#text-apply').click()");
            await Wait("document.querySelector('#text-entry-table tbody tr .text-cell-value').textContent==='工作台译文 {0}'&&!document.querySelector('#text-undo').disabled");
            await Browser.ExecuteScriptAsync("document.querySelector('#text-undo').click()");
            await Wait("document.querySelector('#text-entry-table tbody tr .text-cell-value').textContent==='Hello {0}'&&!document.querySelector('#text-redo').disabled");
            await Browser.ExecuteScriptAsync("document.querySelector('#text-redo').click()");
            await Wait("document.querySelector('#text-entry-table tbody tr .text-cell-value').textContent==='工作台译文 {0}'&&!document.querySelector('#text-open').disabled");
            await Set("#text-search", "OTHER"); await Wait("document.querySelectorAll('#text-entry-table tbody tr').length===1");
            await Set("#text-search", ""); await Wait("document.querySelectorAll('#text-entry-table tbody tr').length===3");
            if (_workbench!.Entries[0].SourceHash != 0) throw new IOException("Editing changed the source hash.");
            var saved = _workbench.Save(_args[2] + ".saved.locres"); SendTextView();
            await Wait("document.querySelector('#text-output')!==null");
            await Browser.ExecuteScriptAsync("document.querySelector('#text-output button:last-child').click()");
            await Wait("document.querySelector('#mod-locres').value.length>0");
            string actual = JsonSerializer.Deserialize<string>(await Browser.ExecuteScriptAsync("document.querySelector('#mod-locres').value")) ?? "";
            if (actual != saved) throw new IOException("Packaging handoff lost the saved path.");
            await Browser.ExecuteScriptAsync("document.querySelector('#text-navigation').click()");
            int checks = 0;
            foreach (double width in new[] { 980d, 1260d }) foreach (double zoom in new[] { 1d, 1.25d }) foreach (string language in new[] { "zh-CN", "en" }) {
                Width=width;Height=900;Browser.ZoomFactor=zoom;
                await Set("#language-select", language, "HTMLSelectElement"); await Task.Delay(150);
                await Wait("document.documentElement.lang==="+JsonSerializer.Serialize(language));
                string title=JsonSerializer.Deserialize<string>(await Browser.ExecuteScriptAsync("document.querySelector('.page-title').textContent"))??"";
                if(title!=(language=="en"?"Text workbench":"文本工作台"))throw new IOException("Workbench title language mismatch.");
                bool fits=JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("document.documentElement.scrollWidth<=innerWidth+2 && [...document.querySelectorAll('#text-workbench .text-panel')].every(n=>n.scrollWidth<=n.clientWidth+2)"));
                if(!fits)throw new IOException($"Workbench overflow: {width}, {zoom}, {language}");
                checks++;
            }
            Width=1600;Height=1000;Browser.ZoomFactor=1;
            await Set("#language-select", "zh-CN", "HTMLSelectElement"); await Task.Delay(200);
            using(var image=File.Create(_args[2]+".text-ui.png"))await Browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
            await File.WriteAllTextAsync(_args[2]+".text-test.json",JsonSerializer.Serialize(new{success=true,layoutChecks=checks,edited=true,undo=true,redo=true,sourceHashPreserved=true,packagingHandoff=true}));
            Application.Current.Shutdown(0);
        }catch(Exception ex){await File.WriteAllTextAsync(_args[2]+".text-error.txt",ex.ToString());Application.Current.Shutdown(1);}
    }
}
