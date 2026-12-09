using System.IO;
using System.Text.Json;
using System.Windows;
namespace ExtractorGui;
public partial class MainWindow {
    private async Task VerifyModPatch(){
        _finishing=true;
        try{
            void Check(bool value,string message){if(!value)throw new IOException(message);}
            async Task<string> Text(string js)=>JsonSerializer.Deserialize<string>(await Browser.ExecuteScriptAsync(js))??"";
            async Task Wait(string js){for(int n=0;n<1200;n++){if(JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync(js)))return;await Task.Delay(25);}throw new TimeoutException(js);}
            using var doc=JsonDocument.Parse(File.ReadAllText(_args[1]));var settings=doc.RootElement;var config=settings.GetProperty("config");
            await Task.Delay(200);
            if(settings.TryGetProperty("fontResult",out var fonts)){
                await Browser.ExecuteScriptAsync("document.querySelector('#font-navigation').click()");await Task.Delay(80);
                Send(new{type="projectComplete",kind="font",action="fontReplace",result=fonts});
                await Wait("!!document.querySelector('#font-to-mod')");
                await Browser.ExecuteScriptAsync("document.querySelector('#font-to-mod').click()");
                await Wait("document.querySelector('.page-title').textContent==='补丁 MOD 打包'");
                Check(await Text("document.querySelector('#mod-fonts').value")==config.GetProperty("fonts").GetString(),"Font replacement handoff");
            }else{
                await Browser.ExecuteScriptAsync("document.querySelector('#mod-navigation').click()");await Task.Delay(100);
            }
            Check(await Text("document.querySelector('.page-title').textContent")=="补丁 MOD 打包","Chinese MOD page title");
            Send(new{type="projectConfig",kind="mod",config});await Task.Delay(100);
            await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector('#language-select');Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype,'value').set.call(n,'en');n.dispatchEvent(new Event('change',{bubbles:true}));})()");
            await Wait("document.documentElement.lang==='en'");await Task.Delay(50);
            Check(await Text("document.querySelector('.page-title').textContent")=="MOD patch packaging","English MOD page title");
            Check(await Text("document.querySelector('#mod-locres').value")==config.GetProperty("locres").GetString(),"Input retained on language switch");
            await Browser.ExecuteScriptAsync("document.querySelector('#mod-inspect').click()");
            bool cancel=settings.TryGetProperty("cancel",out var c)&&c.GetBoolean();
            bool invalid=settings.TryGetProperty("invalid",out var v)&&v.GetBoolean();
            if(cancel){
                await Wait("!document.querySelector('#mod-cancel').disabled");
                Check(JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("document.querySelector('#batch-navigation').disabled")),"Other operations disabled");
                Check(!JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("document.querySelector('#mod-navigation').disabled")),"MOD page remains reachable");
                await Browser.ExecuteScriptAsync("document.querySelector('#guide-navigation').click()");await Task.Delay(30);
                await Browser.ExecuteScriptAsync("document.querySelector('#mod-navigation').click()");await Task.Delay(30);
                await Browser.ExecuteScriptAsync("document.querySelector('#mod-cancel').click()");
                await Wait("document.querySelector('#mod-status').textContent==='Cancelled' && document.querySelector('#mod-cancel').disabled");
                Check(!Directory.Exists(config.GetProperty("output").GetString()),"Cancelled preflight creates no output");
            }else{
                await Wait("!!document.querySelector('#mod-preview') && document.querySelector('#mod-cancel').disabled");
                if(invalid){
                    Check(JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("document.querySelector('#mod-build').disabled")),"Build blocked by validation");
                    Check((await Text("document.querySelector('#mod-preview').textContent")).Contains("engine version"),"English validation message");
                }else{
                    Check(await Text("document.querySelector('#mod-detected-root').textContent")==settings.GetProperty("expectedRoot").GetString(),"Automatic game root");
                    Check(await Text("document.querySelector('#mod-target-path').textContent")==settings.GetProperty("expectedTarget").GetString(),"Localization hierarchy");
                    Check(!JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("document.querySelector('#mod-build').disabled")),"Build enabled after inspection");
                    await Browser.ExecuteScriptAsync("document.querySelector('#mod-build').click()");
                    await Wait("!!document.querySelector('#mod-result') && document.querySelector('#mod-cancel').disabled");
                    Check(Directory.Exists(await Text("document.querySelector('#mod-result-path').textContent")),"MOD output exists");
                    await Browser.ExecuteScriptAsync("document.querySelector('#guide-navigation').click()");await Task.Delay(70);
                    Check((await Text("document.querySelector('#guide-view').textContent")).Contains("MOD"),"Built-in packaging guide");
                    await Browser.ExecuteScriptAsync("document.querySelector('#mod-navigation').click()");await Task.Delay(70);
                    Check(JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("!!document.querySelector('#mod-result')")),"Result retained across navigation");
                }
            }
            await File.WriteAllTextAsync(_args[2]+".mod-test.json",JsonSerializer.Serialize(new{success=true,cancel,invalid,english=true}));Application.Current.Shutdown(0);
        }catch(Exception ex){await File.WriteAllTextAsync(_args[2]+".mod-error.txt",ex.ToString());Application.Current.Shutdown(1);}
    }
}
