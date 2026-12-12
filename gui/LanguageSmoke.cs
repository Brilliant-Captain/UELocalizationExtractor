using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
namespace ExtractorGui;
public partial class MainWindow {
    private async Task VerifyLanguage(){
        _finishing=true;
        try{
            void Check(bool value,string reason){if(!value)throw new InvalidOperationException(reason);}
            async Task<string> Text(string expression)=>JsonSerializer.Deserialize<string>(await Browser.ExecuteScriptAsync(expression))??"";
            async Task WaitForText(string expression,string expected,string reason){
                string actual="";var deadline=DateTime.UtcNow.AddSeconds(10);
                do{actual=await Text(expression);if(actual==expected)return;await Task.Delay(50);}while(DateTime.UtcNow<deadline);
                Check(false,reason+": "+actual);
            }
            async Task Switch(string language){
                await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector('#language-select');Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype,'value').set.call(n,"+JsonSerializer.Serialize(language)+");n.dispatchEvent(new Event('change',{bubbles:true}));})()");
                for(int i=0;i<40&&UiLanguage.Current!=language;++i)await Task.Delay(50);
                await WaitForText("document.documentElement.lang",language,"UI language switch");Check(UiLanguage.Current==language,"Host language switch");Check(UiLanguage.Load(_languagePath)==language,"Language persisted");
            }
            await Task.Delay(300);
            bool restart=_args[0]=="--smoke-language-restart";
            Check(await Text("document.documentElement.lang")== (restart?"en":"zh-CN"),"Initial UI language");
            if(restart){
                Check(await Text("document.querySelector('.page-title').textContent")=="Resource text extraction","Restored English title");
                await File.WriteAllTextAsync(_args[2]+".language-restart.json","{\"success\":true,\"language\":\"en\"}");Application.Current.Shutdown(0);return;
            }
            Send(new{type="config",config=new ScanConfig(_args[1],_args[2])});await Task.Delay(200);
            var inputBefore=await Text("document.querySelector('#input').value");
            await Switch("en");
            Check(await Text("document.querySelector('.page-title').textContent")=="Resource text extraction","English navigation");
            Check(await Text("document.querySelector('#input').value")==inputBefore,"Switch retained input");
            Check(_directoryHistory.CreateInputDialog().Title=="Choose an unpacked game resource folder","English input dialog");
            Check(_directoryHistory.CreateOutputDialog(false).Filter.StartsWith("Localization tables"),"English output filter");
            Check(_directoryHistory.CreateBaselineDialog().Title.StartsWith("Choose a reference"),"English baseline dialog");
            Check(_directoryHistory.CreateNativeDialog().Title=="Choose a native game binary","English native dialog");
            await Browser.ExecuteScriptAsync("document.querySelector('#about-button').click()");await Task.Delay(250);
            var about=await Text("document.querySelector('[role=dialog]').textContent");
            Check(about.Contains("Bistarso Localization Team")&&about.Contains("1080203709")&&about.Contains("MIT License"),"English About and original licenses");
            using(var image=File.Create(_args[2]+".en-about.png"))await Browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
            await Browser.ExecuteScriptAsync("document.querySelector('[data-slot=dialog-close]').click()");await Task.Delay(200);
            Send(new{type="config",config=new ScanConfig("",_args[2])});await Task.Delay(150);
            await Browser.ExecuteScriptAsync("document.querySelector('#start-extraction').click()");await Task.Delay(300);
            Check(await Text("document.querySelector('#status-title').textContent")=="Extraction failed","English error status");
            Check((await Text("document.body.textContent")).Contains("Choose an existing unpacked resource folder."),"English validation message");
            Send(new{type="config",config=new ScanConfig(_args[1],_args[2])});await Task.Delay(200);
            await Browser.ExecuteScriptAsync("document.querySelector('#start-extraction').click()");
            for(int i=0;i<400&&_report==null;++i)await Task.Delay(50);
            Check(_report!=null&&_exitCode==0,"English extraction completed");
            await WaitForText("document.querySelector('#status-title').textContent","Extraction complete","English completed status");
            await Browser.ExecuteScriptAsync("document.querySelector('#report-navigation').click()");await Task.Delay(200);
            Check((await Text("document.body.textContent")).Contains("Reference table comparison"),"English report");
            await Switch("zh-CN");Check((await Text("document.body.textContent")).Contains("旧词表对比"),"Chinese report restored");
            Check(_directoryHistory.CreateInputDialog().Title=="选择已解包的游戏资源目录","Chinese dialog restored");
            await Switch("en");
            await Browser.ExecuteScriptAsync("document.querySelector('.nav').click()");await Task.Delay(200);
            using(var image=File.Create(_args[2]+".en.png"))await Browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
            await File.WriteAllTextAsync(_args[2]+".language-test.json",JsonSerializer.Serialize(new{success=true,language=UiLanguage.Current,language_file=_languagePath,input_retained=true,localized_dialogs=true,validation_localized=true,extraction_completed=true,report_switch_live=true,title=Title}));
            Application.Current.Shutdown(0);
        }catch(Exception ex){await File.WriteAllTextAsync(_args[2]+".language-error.txt",ex.ToString());Application.Current.Shutdown(1);}
    }
}
