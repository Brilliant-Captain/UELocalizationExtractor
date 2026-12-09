using System.IO;
using System.Text.Json;
using System.Windows;
namespace ExtractorGui;
public partial class MainWindow {
    private async Task VerifyAes() {
        _finishing=true;
        try {
            void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
            async Task<string> Text(string js)=>JsonSerializer.Deserialize<string>(await Browser.ExecuteScriptAsync(js))??"";
            async Task<bool> Bool(string js)=>JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync(js));
            async Task Wait(string js){for(int i=0;i<800;i++){if(await Bool(js))return;await Task.Delay(25);}throw new TimeoutException(js);}
            await Task.Delay(200);await Browser.ExecuteScriptAsync("document.querySelector('#unpack-navigation').click()");await Task.Delay(120);
            Check(await Text("document.querySelector('#aes-dumpster-site').href")==AesWebLinks.GetUrl("dumpster"),"Online URL");
            Check(await Text("document.querySelector('#aes-collection-site').href")==AesWebLinks.GetUrl("collection"),"Collection URL");
            await Browser.ExecuteScriptAsync("document.querySelector('#aes-dumpster-site').click()");await Task.Delay(100);Check(_lastAesWebsite==AesWebLinks.GetUrl("dumpster"),"Open online route");
            await Browser.ExecuteScriptAsync("document.querySelector('#aes-collection-site').click()");await Task.Delay(100);Check(_lastAesWebsite==AesWebLinks.GetUrl("collection"),"Open collection route");
            bool rejected=false;try{AesWebLinks.GetUrl("https://example.com");}catch(ArgumentException){rejected=true;}Check(rejected,"URL allowlist");
            bool cancel=_args[0]=="--smoke-aes-cancel";
            if(!cancel) {
                Send(new{type="unpackConfig",config=new UnpackConfig(_args[3],_args[2]+"-output")});await Task.Delay(120);
                await Browser.ExecuteScriptAsync("document.querySelector('#inspect-containers').click()");
                await Wait("!!document.querySelector('#aes-required') && !document.querySelector('#inspect-containers').disabled");
            }
            Send(new{type="aesConfig",path=_args[1]});await Task.Delay(150);
            await Browser.ExecuteScriptAsync("document.querySelector('#scan-aes').click()");
            if(cancel) {
                await Wait("!document.querySelector('#cancel-aes').disabled");
                await Browser.ExecuteScriptAsync("document.querySelector('#cancel-aes').click()");
                await Wait("document.querySelector('#cancel-aes').disabled && document.querySelector('#unpack-status').textContent==='已取消'");
                Check(await Bool("!document.querySelector('#aes-result')"),"No stale scan result after cancellation");
            } else {
                await Wait("!!document.querySelector('[data-aes-status=verified]') && document.querySelector('#cancel-aes').disabled");
                await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector('#language-select');Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype,'value').set.call(n,'en');n.dispatchEvent(new Event('change',{bubbles:true}));})()");
                await Wait("document.querySelector('#scan-aes').textContent.includes('Scan local AES')");
                Check((await Text("document.querySelector('#aes-collection-site').textContent")).Contains("UE4/5 game AES key collection"),"English collection label");
                Check(_directoryHistory.CreateAesDialog().Title=="Choose a game binary for AES scanning","English picker");
                await Browser.ExecuteScriptAsync("document.querySelector('[data-aes-status=verified] button').click()");await Task.Delay(120);
                var expected=Convert.ToHexString(Convert.FromBase64String("lNJbw660IOC+kU7cnVQ1oeqrXyhk4J6UAZrCBbcnp94="));
                Check(await Text("document.querySelector('#unpack-aes').value")==expected,"Candidate copied to AES field");
                Check(await Text("document.querySelector('#unpack-aes').type")=="text","AES input is plaintext");
                Check((await Text("document.querySelector('[data-aes-status=verified] [data-aes-key]').textContent"))=="0x"+expected,"Full candidate key is visible");
                Check(!await Bool("document.querySelector('#start-unpack').disabled"),"Unpack enabled");
                Check(!(await Text("document.querySelector('#unpack-log').textContent")).Contains(expected),"No key in log");
                Check(!File.ReadAllText(_languagePath).Contains(expected),"No key in preferences");
            }
            await File.WriteAllTextAsync(_args[2]+".aes-test.json",JsonSerializer.Serialize(new{success=true,links=true,key_applied=!cancel,cancelled=cancel}));
            Application.Current.Shutdown(0);
        }catch(Exception ex){await File.WriteAllTextAsync(_args[2]+".aes-error.txt",ContainerUnpacker.Redact(ex.ToString(),""));Application.Current.Shutdown(1);}
    }
}

