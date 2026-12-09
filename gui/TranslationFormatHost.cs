using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace ExtractorGui;
public partial class MainWindow {
    private string? _translationOutput;
    private void PickTranslationFormat(JsonElement message) {
        var field=message.GetProperty("field").GetString();
        var mode=message.GetProperty("mode").GetString()??"csvToPo";
        if(field is not ("input" or "output")||mode is not ("csvToPo" or "normalizePo"))throw new ArgumentException("Invalid format picker");
        var current=message.TryGetProperty("current",out var p)?p.GetString()??"":"";
        var input=message.TryGetProperty("input",out var source)?source.GetString()??"":"";
        string? selected=null;
        var initial=File.Exists(current)?Path.GetDirectoryName(Path.GetFullPath(current)):"";
        if(field=="input"){
            var picker=new OpenFileDialog{CheckFileExists=true,InitialDirectory=initial??"",Title=UiLanguage.Pick("选择待转换文件","Choose file to convert"),Filter=mode=="csvToPo"?"CSV (*.csv)|*.csv":"PO (*.po)|*.po"};
            if(picker.ShowDialog(this)==true)selected=picker.FileName;
        }else{
            var suggested=string.IsNullOrWhiteSpace(current)?TranslationFormats.SuggestOutput(input,mode):Path.GetFullPath(current);
            var picker=new SaveFileDialog{Filter="PO (*.po)|*.po",DefaultExt=".po",AddExtension=true,OverwritePrompt=false,Title=UiLanguage.Pick("另存 PO 文件","Save PO as"),FileName=Path.GetFileName(suggested),InitialDirectory=Path.GetDirectoryName(suggested)??""};
            if(picker.ShowDialog(this)==true)selected=picker.FileName;
        }
        if(selected!=null)Send(new{type="translationPicked",field,path=selected});
    }
    private async Task RunTranslationFormat(JsonElement message) {
        var config=message.GetProperty("config").Deserialize<TranslationFormatConfig>(Json)??new();
        _running=true;_translationOutput=null;_cancellation=new();var token=_cancellation.Token;
        Send(new{type="translationBusy"});
        try {
            var result=await Task.Run(()=>TranslationFormats.Run(config,token),token);
            _translationOutput=result.Output;Send(new{type="translationComplete",result});
        }catch(OperationCanceledException){Send(new{type="translationCancelled"});}
        catch(Exception ex){Send(new{type="translationError",text=ex.Message});}
        finally{_running=false;_cancellation.Dispose();_cancellation=null;Send(new{type="translationIdle"});}
    }
}
