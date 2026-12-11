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
            if(settings.RootElement.TryGetProperty("modeChecks",out var modeChecks)&&modeChecks.GetBoolean()){
                async Task Set(string id,string value){await Browser.ExecuteScriptAsync("(()=>{const n=document.getElementById("+JsonSerializer.Serialize(id)+");const proto=n.tagName==='SELECT'?HTMLSelectElement.prototype:HTMLInputElement.prototype;Object.getOwnPropertyDescriptor(proto,'value').set.call(n,"+JsonSerializer.Serialize(value)+");n.dispatchEvent(new Event(n.tagName==='SELECT'?'change':'input',{bubbles:true}));})()");await Task.Delay(80);}
                async Task<bool> Bool(string expression)=>JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync(expression));
                foreach(var language in new[]{"zh-CN","en"}){
                    await Set("language-select",language);await Wait("document.documentElement.lang==="+JsonSerializer.Serialize(language));
                    Send(new{type="projectConfig",kind="batch",config=new{input="",extractOutput="",csv="",output="",version="",assetFilter="",textMode="strings"}});await Task.Delay(100);
                    Check(await Bool("document.querySelector('#batch-extract').disabled"),"Missing paths disable normal extraction");
                    Check((await Text("document.querySelector('#batch-extract-requirements').textContent")).Contains(language=="en"?"Required":"提取前"),"Visible missing-field reason");
                    await Set("batch-input","C:\\fixture");await Set("batch-extractOutput","C:\\output");
                    Check(!await Bool("document.querySelector('#batch-extract').disabled"),"Normal extraction accepts automatic engine");
                    await Set("batch-text-mode","structured");Check(await Bool("document.querySelector('#batch-extract').disabled"),"Structured mode requires engine");
                    Check((await Text("document.querySelector('#batch-version option:checked').textContent")).Contains(language=="en"?"Choose":"请选择"),"Explicit engine placeholder");
                    Check(await Bool("!!(document.querySelector('#batch-version').compareDocumentPosition(document.querySelector('#batch-extract')) & Node.DOCUMENT_POSITION_FOLLOWING)"),"Engine appears above extraction");
                    await Set("batch-version","UE4_25");Check(!await Bool("document.querySelector('#batch-extract').disabled"),"Structured extraction becomes enabled");
                    await Set("batch-extractOutput","");Check(await Bool("document.querySelector('#batch-extract').disabled"),"Output requirement remains enforced");await Set("batch-extractOutput","C:\\output");
                    await Set("batch-text-mode","display-map");Check(await Bool("!!document.querySelector('#batch-extract') && !!document.querySelector('#batch-extractOutput') && !document.querySelector('#batch-extract').disabled"),"Mapping discovery enabled with paths and engine");
                    Check(await Bool("!!document.querySelector('#batch-mapping-help') && document.querySelector('#batch-asset-filter').getAttribute('aria-required')==='false'"),"Mapping help and optional scope");
                    var help=await Text("document.querySelector('#batch-csv-help').textContent");Check(help.Contains("source")&&help.Contains("translation")&&!help.Contains("offset"),"Mapping CSV needs only two columns");
                    await Set("batch-csv","C:\\mapping.csv");Check(!await Bool("document.querySelector('#batch-inspect').disabled"),"Mapping auto scope ready");
                    await Set("batch-asset-filter","Widgets/Menu");Check(!await Bool("document.querySelector('#batch-inspect').disabled"),"Mapping ready for preflight");
                    await Set("batch-version","");Check(await Bool("document.querySelector('#batch-inspect').disabled"),"Mapping engine required");
                    await Set("batch-text-mode","strings");Check(!await Bool("document.querySelector('#batch-extract').disabled"),"Mode switch restores normal extraction");
                    Check(await Bool("document.querySelectorAll('#batch-version').length===1"),"Single engine selector");
                }
                await File.WriteAllTextAsync(_args[2]+".project-test.json","{\"success\":true,\"modes\":3,\"languages\":2}");Application.Current.Shutdown(0);return;
            }
            if(settings.RootElement.TryGetProperty("autoExtract",out var automatic)&&automatic.GetBoolean()){
                await Browser.ExecuteScriptAsync("document.querySelector('#batch-extract').click()");
                await Wait("!!document.querySelector('#batch-result') && document.querySelector('#batch-cancel').disabled");
                var csv=await Text("document.querySelector('#batch-csv').value");
                var records=CsvRecords.Read(csv).ToList();var source=Array.IndexOf(records[0],"source");var translation=Array.IndexOf(records[0],"translation");
                bool structured=settings.RootElement.TryGetProperty("structured",out var structuredFlag)&&structuredFlag.GetBoolean();
                bool discovery=settings.RootElement.TryGetProperty("displayDiscovery",out var discoveryFlag)&&discoveryFlag.GetBoolean();
                if(discovery){
                    Check(await Text("document.querySelector('#batch-asset-filter').value")=="","Discovery without path knowledge");
                    Check(JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("document.querySelectorAll('#batch-discovered-targets input[type=checkbox]').length>0")),"Discovered selectable targets");
                    await Browser.ExecuteScriptAsync("document.querySelectorAll('#batch-discovered-targets input[type=checkbox]').forEach(n=>n.click())");await Task.Delay(120);
                    Check(JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync("document.querySelector('#batch-inspect').disabled")),"No targets disables preflight");
                    await Browser.ExecuteScriptAsync("document.querySelector('#batch-discovered-targets input[type=checkbox]').click()");await Task.Delay(120);
                    var label=records.Skip(1).First(r=>r[source]=="CONTINUE");label[translation]="继续游戏";
                }

                if(structured){Check(records[0].Contains("locator")&&records[0].Contains("key"),"Structured CSV metadata");Check((await Text("document.querySelector('#batch-text-mode').value"))=="structured","Structured mode selected");records[1][translation]="自动界面回归测试中文句子。";}
                else if(!discovery)foreach(var row in records.Skip(1))if(row[source]=="Automatic title")row[translation]="自动标题";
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

