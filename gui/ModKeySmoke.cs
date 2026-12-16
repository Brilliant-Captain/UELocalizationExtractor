using System.IO;
using System.Text.Json;
using System.Windows;
namespace ExtractorGui;
public partial class MainWindow {
    private async Task VerifyModKey(){_finishing=true;
        try{
            using var json=JsonDocument.Parse(await File.ReadAllTextAsync(_args[1]));string executable=json.RootElement.GetProperty("keyExe").GetString()!,expected=json.RootElement.GetProperty("expectedKey").GetString()!;
            async Task Wait(string js){for(int i=0;i<600;i++){if(JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync(js)))return;await Task.Delay(25);}throw new TimeoutException(js);}
            async Task Set(string selector,string value,string type="HTMLInputElement"){await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector("+JsonSerializer.Serialize(selector)+");Object.getOwnPropertyDescriptor("+type+".prototype,'value').set.call(n,"+JsonSerializer.Serialize(value)+");n.dispatchEvent(new Event('input',{bubbles:true}));n.dispatchEvent(new Event('change',{bubbles:true}));})()");await Task.Delay(50);}
            await Wait("!document.querySelector('#mod-navigation').disabled");await Browser.ExecuteScriptAsync("document.querySelector('#mod-navigation').click()");await Set("#mod-encryption","aes256","HTMLSelectElement");
            await Wait("document.querySelector('#mod-key-mode')?.value==='auto'");
            Send(new{type="projectPicked",kind="mod",field="keyExe",path=executable});await Wait("document.querySelector('#mod-key-verified')!==null&&!document.querySelector('#mod-detect-key').disabled");
            string key=JsonSerializer.Deserialize<string>(await Browser.ExecuteScriptAsync("document.querySelector('#mod-encryption-key').value"))??"";if(key!=expected)throw new IOException("Detected key differs.");
            if(await Browser.ExecuteScriptAsync("document.querySelector('#mod-encryption-key').type==='password'&&document.querySelector('#mod-encryption-key').readOnly&&document.querySelector('#mod-key-guid').readOnly")!="true")throw new IOException("Auto key fields must be masked and read-only.");
            foreach(string language in new[]{"en","zh-CN"}){await Set("#language-select",language,"HTMLSelectElement");if(await Browser.ExecuteScriptAsync("document.documentElement.scrollWidth<=innerWidth+2")!="true")throw new IOException("Key profile controls overflow.");}
            await Set("#mod-key-exe",executable+".changed");await Wait("document.querySelector('#mod-key-verified')===null&&document.querySelector('#mod-encryption-key').value===''&&document.querySelector('#mod-inspect').disabled");
            await Set("#mod-key-mode","manual","HTMLSelectElement");if(await Browser.ExecuteScriptAsync("!document.querySelector('#mod-encryption-key').readOnly&&!document.querySelector('#mod-key-guid').readOnly")!="true")throw new IOException("Advanced manual fields are not editable.");
            await File.WriteAllTextAsync(_args[2]+".mod-key.json",JsonSerializer.Serialize(new{success=true,automaticShipping=true,validated=true,masked=true,staleReset=true,manualAdvanced=true,bilingual=true}));Application.Current.Shutdown(0);
        }catch(Exception ex){await File.WriteAllTextAsync(_args[2]+".mod-key-error.txt",ex.ToString());Application.Current.Shutdown(1);}
    }
}
