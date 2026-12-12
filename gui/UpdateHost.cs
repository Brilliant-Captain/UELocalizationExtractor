using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using Microsoft.Win32;
namespace ExtractorGui;
public partial class MainWindow {
    private ApplicationUpdates? _updates;
    private ApplicationRelease? _availableUpdate;
    private readonly CancellationTokenSource _updateLifetime=new();
    private CancellationTokenSource? _updateDownload;
    private DispatcherTimer? _updateTimer;
    private bool _checkingUpdate,_manualUpdateCheck,_updatesClosed;
    private string? _downloadedUpdate;
    private ApplicationUpdates Updates=>_updates??=new(_smoke?_args[2]+".updates.json":Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UE4TextWorkbench","updates.json"));
    private void SendUpdate(object value){if(!_updatesClosed)Send(value);}
    private void StartUpdateChecks(){if(_smoke)return;_updateTimer=new DispatcherTimer{Interval=TimeSpan.FromHours(6)};_updateTimer.Tick+=async(_,_)=>await CheckApplicationUpdate(false);_updateTimer.Start();_ = CheckApplicationUpdate(false);}
    private void CloseUpdateChecks(){_updatesClosed=true;_updateTimer?.Stop();_updateLifetime.Cancel();_updateDownload?.Cancel();_updates?.Dispose();}
    private async Task CheckApplicationUpdate(bool manual){
        if(_updateDownload!=null){if(manual)SendUpdate(new{type="updateState",status="downloading",release=_availableUpdate,manual=true});return;}
        _manualUpdateCheck|=manual;if(_checkingUpdate){if(manual)SendUpdate(new{type="updateState",status="checking",manual=true});return;}_checkingUpdate=true;
        SendUpdate(new{type="updateState",status="checking",manual});
        try{var release=await Updates.Check(true,_updateLifetime.Token);if(!_manualUpdateCheck&&release!=null&&Updates.IsSkipped(release.Version))release=null;_availableUpdate=release;SendUpdate(new{type="updateState",status=release==null?"current":"available",release,manual=_manualUpdateCheck});}
        catch(OperationCanceledException){if(!_updatesClosed)SendUpdate(new{type="updateState",status="error",manual=_manualUpdateCheck,text=UiLanguage.Pick("检查更新超时，可稍后重试或前往 GitHub。","Update check timed out. Retry later or visit GitHub.")});}
        catch(Exception){SendUpdate(new{type="updateState",status="error",manual=_manualUpdateCheck,text=UiLanguage.Pick("暂时未能检查更新，可稍后重试或前往 GitHub。","Update check did not finish. Retry later or visit GitHub.")});}
        finally{_checkingUpdate=false;_manualUpdateCheck=false;}
    }
    private async Task HandleApplicationUpdate(JsonElement message){
        string action=message.GetProperty("action").GetString()??"";
        try{
            switch(action){
                case "check":await CheckApplicationUpdate(true);break;
                case "github":Process.Start(new ProcessStartInfo(_availableUpdate?.PageUrl??ApplicationUpdates.LatestPage){UseShellExecute=true})?.Dispose();break;
                case "skip":if(_availableUpdate!=null){Updates.Skip(_availableUpdate.Version);SendUpdate(new{type="updateState",status="skipped",version=_availableUpdate.Version});}break;
                case "cancel":_updateDownload?.Cancel();break;
                case "folder":if(_downloadedUpdate!=null&&File.Exists(_downloadedUpdate))OpenFolder(Path.GetDirectoryName(_downloadedUpdate)!);break;
                case "download":
                    if(_availableUpdate==null||_updateDownload!=null)return;
                    var release=_availableUpdate;
                    var dialog=new SaveFileDialog{Title=UiLanguage.Pick("下载软件更新","Download application update"),Filter="ZIP (*.zip)|*.zip",FileName=release.ArchiveName,DefaultExt=".zip",AddExtension=true,OverwritePrompt=true};
                    if(dialog.ShowDialog(this)!=true)return;
                    _updateDownload=CancellationTokenSource.CreateLinkedTokenSource(_updateLifetime.Token);SendUpdate(new{type="updateState",status="downloading",release});
                    try{await Updates.Download(release,dialog.FileName,(received,total)=>SendUpdate(new{type="updateProgress",received,total}),_updateDownload.Token);_downloadedUpdate=dialog.FileName;SendUpdate(new{type="updateState",status="downloaded",release,path=dialog.FileName});}
                    catch(OperationCanceledException){SendUpdate(new{type="updateState",status="cancelled",release});}
                    catch(Exception){SendUpdate(new{type="updateState",status="downloadError",release,text=UiLanguage.Pick("下载未完成或文件校验失败，请重试或前往 GitHub 下载。","The download did not finish or its checksum differs. Retry or download from GitHub.")});}
                    finally{_updateDownload.Dispose();_updateDownload=null;}
                    break;
            }
        }catch(Exception){SendUpdate(new{type="updateState",status="error",manual=true,text=UiLanguage.Pick("更新操作未完成，请重试。","The update action did not finish. Please retry.")});}
    }
}
