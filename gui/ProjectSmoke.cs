using System.IO;
using System.Text.Json;
using System.Windows;
namespace ExtractorGui;
public partial class MainWindow {
    private async Task VerifyProject(){
        _finishing=true;
        try{
            void Check(bool pass,string why){if(!pass)throw new IOException(why);}
            async Task<string> Text(string js)=>JsonSerializer.Deserialize<string>(await Browser.ExecuteScriptAsync(js))??"";
            async Task Wait(string js){for(int i=0;i<1200;i++){if(JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync(js)))return;await Task.Delay(25);}throw new TimeoutException(js);}
            using var settings=JsonDocument.Parse(File.ReadAllText(_args[1]));var kind=settings.RootElement.GetProperty("kind").GetString()!;
            await Task.Delay(200);await Browser.ExecuteScriptAsync("document.querySelector('#"+kind+"-navigation').click()");await Task.Delay(150);
            Send(new{type="projectConfig",kind,config=settings.RootElement.GetProperty("config")});await Task.Delay(150);
            if(settings.RootElement.TryGetProperty("autoExtract",out var automatic)&&automatic.GetBoolean()){
                await Browser.ExecuteScriptAsync("document.querySelector('#batch-extract').click()");
                await Wait("!!document.querySelector('#batch-result') && document.querySelector('#batch-cancel').disabled");
                var csv=await Text("document.querySelector('#batch-csv').value");
                var records=CsvRecords.Read(csv).ToList();var source=Array.IndexOf(records[0],"source");var translation=Array.IndexOf(records[0],"translation");
                bool structured=settings.RootElement.TryGetProperty("structured",out var structuredFlag)&&structuredFlag.GetBoolean();
                if(structured){Check(records[0].Contains("locator")&&records[0].Contains("key"),"Structured CSV metadata");Check((await Text("document.querySelector('#batch-text-mode').value"))=="structured","Structured mode selected");records[1][translation]="自动界面回归测试中文句子。";}
                else foreach(var row in records.Skip(1))if(row[source]=="Automatic title")row[translation]="自动标题";
                await File.WriteAllTextAsync(csv,string.Join("\r\n",records.Select(row=>string.Join(",",row.Select(v=>"\""+v.Replace("\"","\"\"")+"\""))))+"\r\n",new System.Text.UTF8Encoding(true));
            }
            var inspect=kind=="batch"?"batch-inspect":"font-read";var build=kind=="batch"?"batch-build":"font-replace";
            await Browser.ExecuteScriptAsync("document.querySelector('#"+inspect+"').click()");
            if(settings.RootElement.TryGetProperty("cancel",out var cancel)&&cancel.GetBoolean()){
                await Wait("!document.querySelector('#"+kind+"-cancel').disabled");
                await Browser.ExecuteScriptAsync("document.querySelector('#"+kind+"-cancel').click()");
                await Wait("document.querySelector('#"+kind+"-cancel').disabled && document.querySelector('#"+kind+"-status').textContent==='已取消'");
            await File.WriteAllTextAsync(_args[2]+".project-test.json","{\"success\":true,\"cancelled\":true}");Application.Current.Shutdown(0);return;
            }
            await Wait("!!document.querySelector('#"+kind+"-preview') && document.querySelector('#"+kind+"-cancel').disabled");
            Check(!JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("document.querySelector('#"+build+"').disabled")),"Build enabled after preflight");
            await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector('#language-select');Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype,'value').set.call(n,'en');n.dispatchEvent(new Event('change',{bubbles:true}));})()");
            await Wait("document.documentElement.lang==='en'");
            Check((await Text("document.querySelector('.page-title').textContent"))==(kind=="batch"?"Batch translation and packaging":"Font workspace"),"English title");
            await Browser.ExecuteScriptAsync("document.querySelector('#"+build+"').click()");
            await Wait("!!document.querySelector('#"+kind+"-result') && document.querySelector('#"+kind+"-cancel').disabled");
            Check(!Directory.Exists(Path.Combine(settings.RootElement.GetProperty("config").GetProperty("input").GetString()!,"package")),"Input not modified");
            await Browser.ExecuteScriptAsync("document.querySelector('#guide-navigation').click()");await Task.Delay(100);
            Check((await Text("document.querySelector('#guide-view').textContent")).Contains("From extraction to patch"),"English workflow guide");
            await File.WriteAllTextAsync(_args[2]+".project-test.json",JsonSerializer.Serialize(new{success=true,kind,english=true}));Application.Current.Shutdown(0);
        }catch(Exception ex){await File.WriteAllTextAsync(_args[2]+".project-error.txt",ex.ToString());Application.Current.Shutdown(1);}
    }
}

