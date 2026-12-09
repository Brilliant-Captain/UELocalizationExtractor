using System.Text.Json;
namespace ExtractorGui;
public partial class MainWindow {
    private void PickAesProgram(JsonElement message) {
        var current=message.TryGetProperty("current",out var value)?value.GetString():null;
        var picker=_directoryHistory.CreateAesDialog(current);
        if(picker.ShowDialog(this)==true){_directoryHistory.RememberAes(picker.FileName);Send(new{type="aesPicked",path=picker.FileName});}
    }
    private async Task ScanAesProgram(JsonElement message) {
        _running=true;_cancellation=new();var token=_cancellation.Token;
        Send(new{type="aesBusy"});
        try {
            var path=message.GetProperty("path").GetString()??"";
            var input=message.TryGetProperty("containers",out var containers)?containers.GetString()??"":"";
            var mode=message.TryGetProperty("mode",out var selected)?selected.GetString()??"auto":"auto";
            var result=await AesScanner.Run(path,input,mode,p=>Dispatcher.Invoke(()=>Send(new{type="aesProgress",progress=p})),token);
            Send(new{type="aesComplete",result});
        }catch(OperationCanceledException){Send(new{type="aesCancelled"});}
        catch(Exception ex){Send(new{type="aesError",text=ContainerUnpacker.Redact(ex.Message,"")});}
        finally{_running=false;_cancellation.Dispose();_cancellation=null;Send(new{type="aesIdle"});}
    }
}

