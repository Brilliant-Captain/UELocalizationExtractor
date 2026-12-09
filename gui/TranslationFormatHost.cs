using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace ExtractorGui;
public partial class MainWindow {
    private string? _translationOutput;
    private void PickTranslationFormat(JsonElement message) {
        var field=message.GetProperty("field").GetString();
        var mode=message.GetProperty("mode").GetString()??"csvToPo";
        if(field is not ("input" or "output" or "reference")||mode is not ("csvToPo" or "normalizePo" or "textToLocres" or "csvReuse"))throw new ArgumentException("Invalid format picker");
        var current=message.TryGetProperty("current",out var p)?p.GetString()??"":"";
        var input=message.TryGetProperty("input",out var source)?source.GetString()??"":"";
        string? selected=null;
        var initial=File.Exists(current)?Path.GetDirectoryName(Path.GetFullPath(current)):"";
        if(mode=="csvReuse"&&field=="output"){
            var folder=new OpenFolderDialog{Title=UiLanguage.Pick("选择 CSV 输出文件夹","Choose CSV output folder"),InitialDirectory=Directory.Exists(current)?current:""};
            if(folder.ShowDialog(this)==true)selected=folder.FolderName;
        }else if(field is "input" or "reference"){
            string filter=mode=="csvReuse"?"CSV (*.csv)|*.csv":field=="reference"?"Locres (*.locres)|*.locres":mode=="textToLocres"?"TXT / JSON (*.txt;*.json)|*.txt;*.json":mode=="csvToPo"?"CSV (*.csv)|*.csv":"PO (*.po)|*.po";
            var picker=new OpenFileDialog{CheckFileExists=true,InitialDirectory=initial??"",Title=UiLanguage.Pick("选择输入或参考文件","Choose input or reference file"),Filter=filter};
            if(picker.ShowDialog(this)==true)selected=picker.FileName;
        }else{
            var suggested=string.IsNullOrWhiteSpace(current)?TranslationFormats.SuggestOutput(input,mode):Path.GetFullPath(current);
            string ext=mode=="textToLocres"?".locres":".po";
            var picker=new SaveFileDialog{Filter=ext+" (*"+ext+")|*"+ext,DefaultExt=ext,AddExtension=true,OverwritePrompt=false,Title=UiLanguage.Pick("选择转换输出文件","Choose conversion output file"),FileName=Path.GetFileName(suggested),InitialDirectory=Path.GetDirectoryName(suggested)??""};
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
