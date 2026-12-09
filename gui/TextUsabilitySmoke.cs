using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;

namespace ExtractorGui;
public partial class MainWindow {
    private async Task VerifyTextUsability() {
        _finishing = true;
        try {
            async Task Wait(string js) { for (int n=0;n<400;n++) { if(JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync(js)))return;await Task.Delay(25); } throw new TimeoutException(js); }
            async Task Set(string selector,string value,string kind="HTMLInputElement") => await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector("+JsonSerializer.Serialize(selector)+");Object.getOwnPropertyDescriptor("+kind+".prototype,'value').set.call(n,"+JsonSerializer.Serialize(value)+");n.dispatchEvent(new Event('input',{bubbles:true}));n.dispatchEvent(new Event('change',{bubbles:true}));})()");
            async Task Drop(params string[] paths) {
                await Browser.ExecuteScriptAsync("(()=>{document.querySelector('#smoke-drop-input')?.remove();const n=document.createElement('input');n.id='smoke-drop-input';n.type='file';n.multiple=true;n.style.display='none';document.body.appendChild(n);})()");
                using var tree=JsonDocument.Parse(await Browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.getDocument","{}"));
                int root=tree.RootElement.GetProperty("root").GetProperty("nodeId").GetInt32();
                using var selected=JsonDocument.Parse(await Browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.querySelector",JsonSerializer.Serialize(new{nodeId=root,selector="#smoke-drop-input"})));
                int node=selected.RootElement.GetProperty("nodeId").GetInt32();
                await Browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.setFileInputFiles",JsonSerializer.Serialize(new{nodeId=node,files=paths}));
                await Browser.ExecuteScriptAsync("(()=>{window.smokeTransfer=new DataTransfer();for(const f of document.querySelector('#smoke-drop-input').files)window.smokeTransfer.items.add(f);window.dispatchEvent(new DragEvent('dragenter',{dataTransfer:window.smokeTransfer,bubbles:true,cancelable:true}));})()");
                await Wait("document.querySelector('#text-drop-overlay')!==null");
                await Browser.ExecuteScriptAsync("window.dispatchEvent(new DragEvent('drop',{dataTransfer:window.smokeTransfer,bubbles:true,cancelable:true}))");
            }
            await Task.Delay(200);
            await Drop(_args[1]);
            await Wait("document.querySelector('.page-title').textContent==='文本工作台'&&document.querySelectorAll('#text-entry-table tbody tr').length===150&&!document.querySelector('#text-open').disabled");
            if(_workbench?.Input!=Path.GetFullPath(_args[1]))throw new IOException("Native drop lost the actual file path.");
            await Wait("document.querySelector('#text-page-size').value==='150'");
            await Set("#text-page-number","3");await Browser.ExecuteScriptAsync("document.querySelector('#text-page-go').click()");
            await Wait("document.querySelector('#text-entry-table tbody tr').dataset.entryId==='300'&&document.querySelectorAll('#text-entry-table tbody tr').length===50");
            await Set("#text-page-size","75");await Browser.ExecuteScriptAsync("document.querySelector('#text-page-size-apply').click()");
            await Wait("document.querySelector('#text-page-number').value==='1'&&document.querySelectorAll('#text-entry-table tbody tr').length===75");
            await Set("#text-page-number","999");await Browser.ExecuteScriptAsync("document.querySelector('#text-page-go').click()");
            await Wait("document.querySelector('#text-page-number').value==='5'&&document.querySelector('#text-entry-table tbody tr').dataset.entryId==='300'");
            await Set("#text-search","K0000");await Wait("document.querySelectorAll('#text-entry-table tbody tr').length===1&&document.querySelector('#text-page-number').value==='1'");
            await Set("#text-search","");await Wait("document.querySelectorAll('#text-entry-table tbody tr').length===75");
            await Set("#text-export-format","txtNames","HTMLSelectElement");
            await Wait("document.querySelector('#text-export-format').value==='txtNames'&&document.querySelectorAll('#text-export-format option').length===4");
            // Reject forged JSON paths: the native File object is required.
            await Browser.ExecuteScriptAsync("window.chrome.webview.postMessage({type:'textDrop',op:'open',path:"+JsonSerializer.Serialize(_args[1])+"})");
            await Wait("document.querySelector('#text-drop-error')!==null");
            await Browser.ExecuteScriptAsync("document.querySelector('#text-drop-error button').click()");
            var invalid=_args[2]+".invalid.locres";await File.WriteAllBytesAsync(invalid,[1,2]);
            await Drop(invalid);await Wait("document.querySelector('#text-drop-error')!==null&&!document.querySelector('#text-open').disabled");
            if(_workbench!.Input!=Path.GetFullPath(_args[1]))throw new IOException("Failed drop replaced the current document.");
            await Browser.ExecuteScriptAsync("document.querySelector('#text-drop-error button').click()");
            await Drop(_args[1],invalid);await Wait("document.querySelector('#text-drop-error')!==null");
            if(_workbench!.Input!=Path.GetFullPath(_args[1]))throw new IOException("Multiple drop replaced the current document.");
            await Browser.ExecuteScriptAsync("document.querySelector('#text-drop-error button').click()");
            await Drop(_args[1]);await Wait("document.querySelectorAll('#text-entry-table tbody tr').length===75&&!document.querySelector('#text-open').disabled");
            int checks=0;
            foreach(double width in new[]{980d,1260d})foreach(double zoom in new[]{1d,1.25d})foreach(string language in new[]{"zh-CN","en"}) {
                Width=width;Height=900;Browser.ZoomFactor=zoom;
                await Set("#language-select",language,"HTMLSelectElement");await Task.Delay(150);
                await Wait("document.documentElement.lang==="+JsonSerializer.Serialize(language));
                bool fits=JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("document.documentElement.scrollWidth<=innerWidth+2&&[...document.querySelectorAll('#text-workbench .text-panel')].every(n=>n.scrollWidth<=n.clientWidth+2)"));
                if(!fits)throw new IOException($"Pagination overflow: {width}, {zoom}, {language}");checks++;
            }
            Width=1600;Height=1000;Browser.ZoomFactor=1;await Set("#language-select","zh-CN","HTMLSelectElement");await Task.Delay(150);
            using(var image=File.Create(_args[2]+".text-ux.png"))await Browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
            await File.WriteAllTextAsync(_args[2]+".text-ux.json",JsonSerializer.Serialize(new{success=true,nativeFileDrop=true,defaultPageSize=150,customPageSize=75,pageJump=true,invalidDropPreservesDocument=true,layoutChecks=checks}));
            Application.Current.Shutdown(0);
        }catch(Exception ex){await File.WriteAllTextAsync(_args[2]+".text-ux-error.txt",ex.ToString());Application.Current.Shutdown(1);}
    }
}
