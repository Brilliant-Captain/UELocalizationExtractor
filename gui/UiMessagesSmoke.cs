using System.IO;
using System.Text.Json;
using System.Windows;
namespace ExtractorGui;
public partial class MainWindow {
    private async Task VerifyUiMessages(){
        _finishing=true;
        try{
            async Task Wait(string js){for(int i=0;i<300;i++){if(JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync(js)))return;await Task.Delay(25);}throw new TimeoutException(js);}
            async Task Language(string lang){await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector('#language-select');Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype,'value').set.call(n,"+JsonSerializer.Serialize(lang)+");n.dispatchEvent(new Event('change',{bubbles:true}));})()");await Task.Delay(80);}
            async Task Page(string page){await Wait("!document.querySelector('#"+page+"-navigation').disabled");await Browser.ExecuteScriptAsync("document.querySelector('#"+page+"-navigation').click()");await Task.Delay(80);}
            var cases=new[]{
                ("unpack","","unpackError","Unsupported IoStore version: 999","暂未支持的 IoStore 版本：999"),
                ("font","font","projectError","Invalid font atlas page count.","字体图集页数量无效。"),
                ("batch","batch","projectError","CSV missing column: translation","CSV 缺少列：translation"),
                ("texture","texture","projectError","Texture pixel length differs.","纹理像素数据长度不一致。"),
                ("audio","audio","projectError","ERROR: C:/Sample/Voice.wav: Invalid WAV chunk.","WAV 数据块无效。"),
                ("mod","mod","projectError","Encrypted container readback failed.","加密容器回读失败。"),
                ("translation","","translationError","Missing CSV column: source","CSV 缺少列：source"),
                ("text","","textError","Missing CSV column: namespace","CSV 缺少列：namespace"),
                ("ai","","aiError","Provider returned HTTP 429","请求频率或额度已达限制"),
                ("extract","","error","Invalid asset path: sample/../bad","资源路径无效：sample/../bad")
            };int checks=0;
            foreach(var (page,kind,type,text,zh) in cases){await Page(page);Send(new{type,kind,text});await Task.Delay(70);
                foreach(string lang in new[]{"zh-CN","en"}){await Language(lang);string expected=lang=="en"?(page=="audio"?"Invalid WAV chunk.":text):zh;await Wait("document.body.innerText.includes("+JsonSerializer.Serialize(expected)+")");checks++;}
            }
            await Page("audio");Send(new{type="projectLog",kind="audio",text="Scanning audio assets: 125"});Send(new{type="projectLog",kind="audio",text="Readback verified: 84 assets"});
            await Language("zh-CN");await Wait("document.querySelector('#audio-log').textContent.includes('正在扫描音频资源：125')&&document.querySelector('#audio-log').textContent.includes('已回读核对：84 个资源')");
            await Language("en");await Wait("document.querySelector('#audio-log').textContent.includes('Scanning audio assets: 125')&&document.querySelector('#audio-log').textContent.includes('Readback verified: 84 assets')");checks+=2;
            await Page("unpack");Send(new{type="unpackLog",text="Readback verified: 2 files"});await Language("zh-CN");await Wait("document.querySelector('#unpack-log').textContent.includes('已回读核对：2 个文件')");await Language("en");await Wait("document.querySelector('#unpack-log').textContent.includes('Readback verified: 2 files')");checks+=2;
            await Page("unpack");Send(new{type="aesComplete",result=new{source="",bytesScanned=0,truncated=false,validationLimited=false,validationNote="Containers are incomplete; candidates remain unverified.",elapsedSeconds=0,candidates=Array.Empty<object>()}});
            await Language("zh-CN");await Wait("document.querySelector('#aes-result').textContent.includes('容器不完整，候选尚未校验。')");await Language("en");await Wait("document.querySelector('#aes-result').textContent.includes('Containers are incomplete; candidates remain unverified.')");checks+=2;
            await Page("batch");Send(new{type="projectComplete",kind="batch",action="batchInspect",result=new{ready=false,rows=0,skipped=0,errors=new[]{"CSV missing column: translation"},files=Array.Empty<object>()}});
            await Language("zh-CN");await Wait("document.querySelector('#batch-preview').textContent.includes('CSV 缺少列：translation')");await Language("en");await Wait("document.querySelector('#batch-preview').textContent.includes('CSV missing column: translation')");checks+=2;
            var expectedIds=new[]{"unpack-navigation","font-navigation","extract-navigation","mod-navigation","texture-navigation","audio-navigation","batch-navigation","translation-navigation","ai-navigation","text-navigation","report-navigation"};
            string actual=JsonSerializer.Deserialize<string>(await Browser.ExecuteScriptAsync("JSON.stringify([...document.querySelectorAll('.sidebar .nav')].slice(0,11).map(n=>n.id))"))??"";if(actual!=JsonSerializer.Serialize(expectedIds))throw new IOException("Navigation order differs.");
            await File.WriteAllTextAsync(_args[2]+".ui-messages.json",JsonSerializer.Serialize(new{success=true,checks,navigationOrder=true,retainedLogs=true,nestedErrors=true}));Application.Current.Shutdown(0);
        }catch(Exception ex){await File.WriteAllTextAsync(_args[2]+".ui-messages-error.txt",ex.ToString());Application.Current.Shutdown(1);}
    }
}
