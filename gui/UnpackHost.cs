using System.IO;
using System.Text.Json;
namespace ExtractorGui;
public partial class MainWindow {
    private string? _unpackOutput;
    private void PickUnpack(string type,JsonElement message) {
        var current=message.TryGetProperty("current",out var value)?value.GetString():"";
        if(type=="pickUnpackFile") {
            var picker=_directoryHistory.CreateUnpackFileDialog(current);
            if(picker.ShowDialog(this)==true){_directoryHistory.RememberUnpack(picker.FileName,false);Send(new{type="unpackPicked",field="input",path=picker.FileName});}
        } else {
            bool output=type=="pickUnpackOutput";var picker=_directoryHistory.CreateUnpackFolderDialog(output,current);
            if(picker.ShowDialog(this)==true){_directoryHistory.RememberUnpack(picker.FolderName,output);Send(new{type="unpackPicked",field=output?"output":"input",path=picker.FolderName});}
        }
    }
    private async Task RunUnpack(UnpackConfig config,bool inspectOnly) {
        _running=true;_cancellation=new();var token=_cancellation.Token;
        Send(new{type="unpackBusy",inspectOnly});
        try {
            if(inspectOnly) {var result=await ContainerUnpacker.Inspect(config,token);Send(new{type="unpackInspection",result});}
            else {
                _unpackOutput=null;
                var report=await ContainerUnpacker.Extract(config,line=>Dispatcher.Invoke(()=>Send(new{type="unpackLog",text=line})),token);
                _unpackOutput=Path.GetFullPath(config.Output);Send(new{type="unpackComplete",report});
            }
        } catch(OperationCanceledException){Send(new{type="unpackCancelled"});}
        catch(Exception ex){Send(new{type="unpackError",text=ContainerUnpacker.Redact(ex.Message,config.Aes.Trim().Replace("0x","",StringComparison.OrdinalIgnoreCase))});}
        finally{_running=false;_cancellation.Dispose();_cancellation=null;Send(new{type="unpackIdle"});}
    }
}
