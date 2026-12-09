using System.IO;
using System.Text.Json;
using System.Windows;
namespace ExtractorGui;
public partial class MainWindow {
    private async Task VerifyTranslationFormat(){
        _finishing=true;
        try{
            void Check(bool value,string why){if(!value)throw new IOException(why);}
            async Task<string> Text(string js)=>JsonSerializer.Deserialize<string>(await Browser.ExecuteScriptAsync(js))??"";
            async Task Wait(string js){for(int n=0;n<1200;n++){if(JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync(js)))return;await Task.Delay(25);}throw new TimeoutException(js);}
            using var settings=JsonDocument.Parse(File.ReadAllText(_args[1]));var root=settings.RootElement;
            await Task.Delay(200);await Browser.ExecuteScriptAsync("document.querySelector('#translation-navigation').click()");await Task.Delay(100);
            Check(await Text("document.querySelector('.page-title').textContent")=="翻译格式转换","Chinese page title");
            Send(new{type="translationConfig",config=root.GetProperty("config")});await Task.Delay(120);
            await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector('#language-select');Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype,'value').set.call(n,'en');n.dispatchEvent(new Event('change',{bubbles:true}));})()");
            await Wait("document.documentElement.lang==='en'");
            Check(await Text("document.querySelector('.page-title').textContent")=="Translation formats","English title");
            Check(await Text("document.querySelector('#translation-input').value")==root.GetProperty("config").GetProperty("input").GetString(),"Language retains input");
            await Browser.ExecuteScriptAsync("document.querySelector('#translation-run').click()");
            bool cancel=root.TryGetProperty("cancel",out var cancellation)&&cancellation.GetBoolean();
            bool error=root.TryGetProperty("error",out var failure)&&failure.GetBoolean();
            if(cancel){
                await Wait("!document.querySelector('#translation-cancel').disabled");
                Check(JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("document.querySelector('#batch-navigation').disabled")),"Other tasks disabled during conversion");
                Check(!JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("document.querySelector('#translation-navigation').disabled")),"Running conversion remains reachable");
                await Browser.ExecuteScriptAsync("document.querySelector('#guide-navigation').click()");await Task.Delay(50);
                await Browser.ExecuteScriptAsync("document.querySelector('#translation-navigation').click()");await Task.Delay(50);
                Check(await Text("document.querySelector('.page-title').textContent")=="Translation formats","Return from guide during conversion");
                await Browser.ExecuteScriptAsync("document.querySelector('#translation-cancel').click()");
                await Wait("document.querySelector('#translation-status').textContent==='Cancelled' && document.querySelector('#translation-cancel').disabled");
                Check(!File.Exists(root.GetProperty("config").GetProperty("output").GetString()),"Cancellation leaves no output");
            }else if(error){
                await Wait("!!document.querySelector('#translation-error') && document.querySelector('#translation-cancel').disabled");
                Check((await Text("document.querySelector('#translation-error').textContent")).Contains("existing input"),"English error rendered on conversion page");
            }else{
                await Wait("!!document.querySelector('#translation-result') && document.querySelector('#translation-cancel').disabled");
                Check(File.Exists(await Text("document.querySelector('#translation-result-path').textContent")),"Converted file exists");
                await Browser.ExecuteScriptAsync("document.querySelector('#guide-navigation').click()");await Task.Delay(80);
                Check((await Text("document.querySelector('#guide-view').textContent")).Contains("CSV to PO"),"Guide explains conversion");
                await Browser.ExecuteScriptAsync("document.querySelector('#translation-navigation').click()");await Task.Delay(80);
                Check(JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("!!document.querySelector('#translation-result')")),"Result retained after navigation");
            }
            Check(!JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("document.querySelector('#translation-run').disabled")),"Run re-enabled");
            await File.WriteAllTextAsync(_args[2]+".translation-test.json",JsonSerializer.Serialize(new{success=true,cancel,error,english=true}));Application.Current.Shutdown(0);
        }catch(Exception ex){await File.WriteAllTextAsync(_args[2]+".translation-error.txt",ex.ToString());Application.Current.Shutdown(1);}
    }
}
