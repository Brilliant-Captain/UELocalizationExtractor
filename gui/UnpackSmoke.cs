using System.IO;
using System.Text.Json;
using System.Windows;
namespace ExtractorGui;
public partial class MainWindow {
    private async Task VerifyUnpack() {
        _finishing=true;
        try {
            void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
            async Task<string> Text(string js)=>JsonSerializer.Deserialize<string>(await Browser.ExecuteScriptAsync(js))??"";
            async Task<bool> Bool(string js)=>JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync(js));
            async Task Wait(string expression){for(int i=0;i<500;i++){if(await Bool(expression))return;await Task.Delay(30);}throw new TimeoutException(expression);}
            async Task Set(string id,string value) {
                await Browser.ExecuteScriptAsync("(()=>{const n=document.getElementById("+JsonSerializer.Serialize(id)+");Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(n,"+JsonSerializer.Serialize(value)+");n.dispatchEvent(new Event('input',{bubbles:true}));})()");
                await Task.Delay(120);
            }
            await Task.Delay(200);await Browser.ExecuteScriptAsync("document.querySelector('#unpack-navigation').click()");await Task.Delay(150);
            Check(await Text("document.querySelector('.page-title').textContent")=="游戏解包","Chinese unpack title");
            Send(new{type="unpackConfig",config=new UnpackConfig(_args[1],_args[2])});await Task.Delay(150);
            Check(await Bool("document.querySelector('#start-unpack').disabled"),"Pre-inspection gate");
            await Browser.ExecuteScriptAsync("document.querySelector('#inspect-containers').click()");
            await Wait("!document.querySelector('#inspect-containers').disabled && !!document.querySelector('#container-inspection')");
            if(_args[0]=="--smoke-unpack-cancel") {
                await Browser.ExecuteScriptAsync("document.querySelector('#start-unpack').click()");
                await Wait("!document.querySelector('#cancel-unpack').disabled");
                await Browser.ExecuteScriptAsync("document.querySelector('#cancel-unpack').click()");
                await Wait("document.querySelector('#unpack-status').textContent==='已取消' && document.querySelector('#cancel-unpack').disabled");
                Check(!Directory.Exists(_args[2]),"Cancellation leaves no committed output");
            } else {
                Check(await Bool("!!document.querySelector('#aes-required') && document.querySelector('#start-unpack').disabled"),"AES gate");
                await Set("unpack-aes","bad");Check(await Bool("document.querySelector('#start-unpack').disabled"),"Invalid key length gate");
                await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector('#language-select');Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype,'value').set.call(n,'en');n.dispatchEvent(new Event('change',{bubbles:true}));})()");
                await Wait("document.querySelector('.page-title').textContent==='Game unpacking'");
                Check((await Text("document.querySelector('#aes-required').textContent")).Contains("AES key (required)"),"English AES label");
                Check(_directoryHistory.CreateUnpackFileDialog().Title=="Choose a game container","English container picker");
                await Set("unpack-aes",new string('1',64));await Browser.ExecuteScriptAsync("document.querySelector('#start-unpack').click()");
                await Wait("!!document.querySelector('#unpack-error') && document.querySelector('#cancel-unpack').disabled");
                Check(!Directory.Exists(_args[2]),"Wrong key creates no output");
                Check(!(await Text("document.querySelector('#unpack-error').textContent")).Contains(new string('1',64)),"Key redaction");
                var key=Convert.ToHexString(Convert.FromBase64String("lNJbw660IOC+kU7cnVQ1oeqrXyhk4J6UAZrCBbcnp94="));
                await Set("unpack-aes",key);await Browser.ExecuteScriptAsync("document.querySelector('#start-unpack').click()");
                await Wait("!!document.querySelector('#use-unpacked') && document.querySelector('#cancel-unpack').disabled");
                Check(await Text("document.querySelector('#unpack-status').textContent")=="Unpacking complete","English completion");
                Check(await Text("document.querySelector('#unpack-aes').value")=="","Key cleared");
                await Browser.ExecuteScriptAsync("document.querySelector('#use-unpacked').click()");await Task.Delay(150);
                Check(await Text("document.querySelector('#input').value")==Path.GetFullPath(_args[2]),"Unpack result transferred to extraction");
            }
            await File.WriteAllTextAsync(_args[2]+".unpack-test.json",JsonSerializer.Serialize(new{success=true,mode=_args[0],aes_gate=true,cancel_cleanup=_args[0]=="--smoke-unpack-cancel"}));
            Application.Current.Shutdown(0);
        }catch(Exception ex){await File.WriteAllTextAsync(_args[2]+".unpack-error.txt",ex.ToString());Application.Current.Shutdown(1);}
    }
}
