using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;

namespace ExtractorGui;
public partial class MainWindow {
    private async Task VerifyLogScroll(){
        _finishing=true;
        try{
            Height=780;Width=1100;await Task.Delay(300);
            async Task<JsonElement> Snapshot(){
                var raw=await Browser.ExecuteScriptAsync("JSON.stringify((()=>{const n=document.querySelector('#log-viewport'),c=document.querySelector('.log-card'),h=document.querySelector('.log-head');return {page:window.scrollY,logTop:n.scrollTop,remaining:n.scrollHeight-n.clientHeight-n.scrollTop,body:n.clientHeight,scrollHeight:n.scrollHeight,available:c.clientHeight-h.offsetHeight,following:document.querySelector('#follow-log').getAttribute('aria-pressed')}})())");
                using var d=JsonDocument.Parse(JsonSerializer.Deserialize<string>(raw)??"{}");return d.RootElement.Clone();
            }
            void Check(bool condition,string reason){if(!condition)throw new InvalidOperationException(reason);}
            await Browser.ExecuteScriptAsync("window.scrollTo(0,180)");await Task.Delay(100);var before=await Snapshot();
            Check(before.GetProperty("page").GetDouble()>10,"Page did not have a scrollable test area");
            for(int i=0;i<120;i++)Send(new{type="log",text=$"资源扫描 {i:D3} / Content/Blueprints/Widgets/Example_{i:D3}.uasset"});
            await Task.Delay(350);var auto=await Snapshot();
            Check(Math.Abs(auto.GetProperty("page").GetDouble()-before.GetProperty("page").GetDouble())<2,"Log autoscroll moved the page");
            Check(auto.GetProperty("remaining").GetDouble()<3,"Auto-follow did not reach the latest log: "+auto.GetRawText());
            Check(auto.GetProperty("scrollHeight").GetDouble()>auto.GetProperty("body").GetDouble()+50,"Log viewport did not constrain overflow: "+auto.GetRawText());
            Check(Math.Abs(auto.GetProperty("available").GetDouble()-auto.GetProperty("body").GetDouble())<5,"Log content does not fill its panel");
            await Browser.ExecuteScriptAsync("document.querySelector('#log-viewport').scrollTop=0");await Task.Delay(250);var paused=await Snapshot();
            Check(paused.GetProperty("following").GetString()=="false","Manual scroll did not pause following: "+paused.GetRawText());
            for(int i=120;i<140;i++)Send(new{type="log",text=$"资源扫描 {i:D3} / Content/Blueprints/Widgets/Example_{i:D3}.uasset"});
            await Task.Delay(250);var after=await Snapshot();
            Check(Math.Abs(after.GetProperty("logTop").GetDouble()-paused.GetProperty("logTop").GetDouble())<2,"New logs moved the user's log position");
            Check(Math.Abs(after.GetProperty("page").GetDouble()-before.GetProperty("page").GetDouble())<2,"New logs moved the page while paused");
            await Browser.ExecuteScriptAsync("document.querySelector('#follow-log').click()");await Task.Delay(250);var resumed=await Snapshot();
            Check(resumed.GetProperty("remaining").GetDouble()<3,"Resume follow failed");
            Check(Math.Abs(resumed.GetProperty("page").GetDouble()-before.GetProperty("page").GetDouble())<2,"Resuming follow moved the page");
            using(var image=File.Create(_args[2]+".scroll.png"))await Browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
            await File.WriteAllTextAsync(_args[2]+".scroll-test.json",JsonSerializer.Serialize(new{success=true,before,auto,paused,after,resumed},new JsonSerializerOptions{WriteIndented=true}));
            Application.Current.Shutdown(0);
        }catch(Exception ex){await File.WriteAllTextAsync(_args[2]+".scroll-error.txt",ex.ToString());Application.Current.Shutdown(1);}
    }
}
