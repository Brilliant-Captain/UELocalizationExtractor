using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;

namespace ExtractorGui;
public partial class MainWindow {
    private async Task VerifyPreferences() {
        _finishing=true;
        try {
            var root=Path.GetFullPath(_args[2]+".history");
            var inputA=Path.Combine(root,"input-a");var inputB=Path.Combine(root,"input-b");
            var outputA=Path.Combine(root,"output-a");var outputB=Path.Combine(root,"output-b");
            foreach(var directory in new[]{inputA,inputB,outputA,outputB})Directory.CreateDirectory(directory);
            void Check(bool condition,string name){if(!condition)throw new InvalidOperationException(name);}
            _directoryHistory.RememberInput(inputA);_directoryHistory.RememberOutput(Path.Combine(outputA,"Game.locres"));
            var inputDialog=_directoryHistory.CreateInputDialog();var outputDialog=_directoryHistory.CreateOutputDialog(false);
            Check(inputDialog.InitialDirectory==inputA && outputDialog.InitialDirectory==outputA,"Initial picker paths");
            Check(inputDialog.ClientGuid!=outputDialog.ClientGuid,"Independent Windows history identifiers");
            _directoryHistory.RememberOutput(Path.Combine(outputB,"Game.locres"));
            Check(_directoryHistory.CreateInputDialog().InitialDirectory==inputA,"Output picker polluted input history");
            var reloaded=new DialogDirectoryHistory(_args[2]+".dialog-history.json");
            Check(reloaded.CreateInputDialog().InitialDirectory==inputA && reloaded.CreateOutputDialog(false).InitialDirectory==outputB,"History not restored after reload");
            reloaded.RememberInput(inputB);
            Check(reloaded.CreateOutputDialog(false).InitialDirectory==outputB,"Input picker polluted output history");
            Check(reloaded.CreateInputDialog(inputA).InitialDirectory==inputA,"Current input path not preferred");
            Check(reloaded.CreateOutputDialog(true,Path.Combine(outputA,"Text.txt")).InitialDirectory==outputA,"Current output path not preferred");
            Check(reloaded.CreateInputDialog(Path.Combine(root,"missing")).InitialDirectory==inputB,"Missing directory fallback");
            var baselineDirectory=Path.Combine(root,"baseline");Directory.CreateDirectory(baselineDirectory);
            reloaded.RememberBaseline(Path.Combine(baselineDirectory,"Old.locres"));
            var baselineDialog=new DialogDirectoryHistory(_args[2]+".dialog-history.json").CreateBaselineDialog();
            Check(baselineDialog.InitialDirectory==baselineDirectory,"Baseline history reload");
            Check(baselineDialog.ClientGuid!=inputDialog.ClientGuid&&baselineDialog.ClientGuid!=outputDialog.ClientGuid,"Baseline history identifier");
            Check(reloaded.CreateInputDialog().InitialDirectory==inputB&&reloaded.CreateOutputDialog(false).InitialDirectory==outputB,"Baseline picker polluted existing histories");
            Check(new ScanConfig().Scan=="all","Host scan default");
            var scanJson=await Browser.ExecuteScriptAsync("document.querySelector('#scan-mode').textContent");
            var scanText=JsonSerializer.Deserialize<string>(scanJson)??"";
            Check(scanText.Contains("全部资产扩展扫描"),"React scan default");
            await Browser.ExecuteScriptAsync("document.querySelector('#about-button').click()");
            await Task.Delay(300);
            var raw=await Browser.ExecuteScriptAsync("JSON.stringify({team:document.querySelector('#team-info').textContent,bilibili:document.querySelector('#team-bilibili').href,hasLicense:document.querySelector('[role=dialog]').textContent.includes('MIT License')})");
            using var ui=JsonDocument.Parse(JsonSerializer.Deserialize<string>(raw)??"{}");
            Check(ui.RootElement.GetProperty("team").GetString()!.Contains("毕星索汉化组"),"Team credit");
            Check(ui.RootElement.GetProperty("team").GetString()!.Contains("1080203709"),"QQ group");
            Check(ui.RootElement.GetProperty("bilibili").GetString()==TeamBilibiliUrl,"Bilibili profile link");
            Check(ui.RootElement.GetProperty("hasLicense").GetBoolean(),"MIT license retained");
            using(var image=File.Create(_args[2]+".about.png"))await Browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
            await File.WriteAllTextAsync(_args[2]+".preferences-test.json",JsonSerializer.Serialize(new{
                success=true,default_scan=scanText,team=ui.RootElement.GetProperty("team").GetString(),bilibili=TeamBilibiliUrl,
                input_guid=inputDialog.ClientGuid,output_guid=outputDialog.ClientGuid,
                input_after_reload=reloaded.CreateInputDialog().InitialDirectory,output_after_reload=reloaded.CreateOutputDialog(false).InitialDirectory,
                independent_history=true,restart_persistence=true,current_field_precedence=true,missing_path_fallback=true,license_preserved=true
            },new JsonSerializerOptions{WriteIndented=true}));
            Application.Current.Shutdown(0);
        }catch(Exception ex){await File.WriteAllTextAsync(_args[2]+".preferences-error.txt",ex.ToString());Application.Current.Shutdown(1);}
    }
}
