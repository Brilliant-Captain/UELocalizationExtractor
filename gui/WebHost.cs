using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
namespace ExtractorGui;
public record ScanConfig(string Input="",string Output="",string Format="locres",string Policy="skip",string Scan="all",string Signatures="",bool Standalone=true,bool Sources=true,string Baseline="",bool NativeEnabled=true,string NativeFile="",bool ConfigEnabled=true);
public partial class MainWindow : Window {
    private readonly string[] _args;
    private readonly bool _smoke;
    private readonly string _languagePath;
    private readonly DialogDirectoryHistory _directoryHistory;
    private const string TeamBilibiliUrl="https://space.bilibili.com/261836236";
    private bool _ready,_finishing,_running;
    private CancellationTokenSource? _cancellation;
    private string? _output;
    private int _exitCode=1;
    private JsonElement? _report;
    private double _elapsed;
    private readonly Stopwatch _watch=new();
    private static readonly JsonSerializerOptions Json=new(){PropertyNameCaseInsensitive=true,PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
    public MainWindow(string[] args){
        _args=args;_smoke=args.Length>=3&&args[0].StartsWith("--smoke-",StringComparison.Ordinal);
        _directoryHistory=new DialogDirectoryHistory(_smoke?_args[2]+".dialog-history.json":Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UE4TextWorkbench","dialog-history.json"));
        _languagePath=_smoke?_args[2]+".language.json":Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UE4TextWorkbench","preferences.json");
        UiLanguage.Current=UiLanguage.Load(_languagePath);
        InitializeComponent();Title=UiLanguage.Pick("虚幻引擎本地化提取器","UELocalizationExtractor");Loading.Text=UiLanguage.Pick("正在加载本地工作台…","Loading local workbench…");
        if(_smoke){ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.Manual;Left=-12000;Top=-12000;}
        Closing+=(_,e)=>{if(_aiWorker){e.Cancel=true;_closeAfterAi=true;_aiCancel?.Cancel();return;}if(!_smoke&&(_workbench?.Dirty==true||_textDraftDirty)&&!ConfirmText("文本工作台有尚未另存的修改，仍要关闭？","Text workbench has unsaved changes. Close anyway?"))e.Cancel=true;};
        Loaded+=InitializeBrowser;Closing+=(_,_)=>_cancellation?.Cancel();Closed+=(_,_)=>{CloseUpdateChecks();_aiCancel?.Cancel();Browser.Dispose();};
    }
    private async void InitializeBrowser(object sender,RoutedEventArgs e){
        try{
            var userData=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UE4TextWorkbench","WebView2");
            var env=await CoreWebView2Environment.CreateAsync(null,userData);
            await Browser.EnsureCoreWebView2Async(env);
            Browser.CoreWebView2.SetVirtualHostNameToFolderMapping("workbench.local",Path.Combine(Bundle.Root,"web"),CoreWebView2HostResourceAccessKind.DenyCors);
            Browser.CoreWebView2.Settings.AreDevToolsEnabled=false;
            Browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled=false;
            Browser.CoreWebView2.Settings.IsStatusBarEnabled=false;
            Browser.CoreWebView2.Settings.AreDefaultScriptDialogsEnabled=false;
            Browser.CoreWebView2.PermissionRequested+=(_,a)=>a.State=CoreWebView2PermissionState.Deny;
            Browser.CoreWebView2.NewWindowRequested+=(_,a)=>a.Handled=true;
            Browser.CoreWebView2.NavigationStarting+=(_,a)=>{if(!IsLocal(a.Uri))a.Cancel=true;};
            Browser.CoreWebView2.WebMessageReceived+=OnMessage;
            Browser.CoreWebView2.Navigate("https://workbench.local/index.html?v="+Path.GetFileName(Bundle.Root));
            if(_smoke){await Task.Delay(TimeSpan.FromSeconds(50));if(!_finishing){File.WriteAllText(_args[2]+".gui-test-error.txt","WebView smoke timed out. ready="+_ready);Application.Current.Shutdown(1);}}
        }catch(Exception ex){
            Loading.Text=UiLanguage.Pick("界面需要 Microsoft Edge WebView2 Runtime。请安装后重试。\n","Microsoft Edge WebView2 Runtime is required. Install it and try again.\n")+ex.Message;
            if(_smoke){File.WriteAllText(_args[2]+".gui-test-error.txt",ex.ToString());Application.Current.Shutdown(1);}
        }
    }
    private static bool IsLocal(string uri)=>Uri.TryCreate(uri,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.Host=="workbench.local";
    private void Send(object data){
        string json=JsonSerializer.Serialize(data,Json);
        if(_aiWorker&&data.GetType().GetProperty("type")?.GetValue(data) is string type){
            if(type=="aiLibrary")return;
            if(type is "aiResult" or "aiPicked" or "aiSelection"){_aiMessages.Enqueue(json);return;}
        }
        SendJson(json);
    }
    private void SendJson(string json){
        void Post(){if(!_updatesClosed&&Browser.CoreWebView2!=null)Browser.CoreWebView2.PostWebMessageAsJson(json);}
        if(Dispatcher.CheckAccess())Post();else if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke((Action)Post);
    }
    private async void OnMessage(object? sender,CoreWebView2WebMessageReceivedEventArgs e){
        if(!IsLocal(e.Source))return;
        try{
            using var document=JsonDocument.Parse(e.WebMessageAsJson);var message=document.RootElement;var type=message.GetProperty("type").GetString();
            switch(type){
                case "ai": await HandleAi(message); break;
                case "applicationUpdate": await HandleApplicationUpdate(message); break;
                case "ready":
                    if(_ready)return;_ready=true;Loading.Visibility=Visibility.Collapsed;Send(new{type="language",language=UiLanguage.Current});
                    if(!_smoke){StartUpdateChecks();await OpenStartupPath();}
                    if(_smoke&&_args[0]=="--smoke-mod-key"){await VerifyModKey();return;}
                    if(_smoke&&_args[0]=="--smoke-ui-messages"){await VerifyUiMessages();return;}
                    if(_smoke&&_args[0]=="--smoke-audio"){await VerifyAudioPage();return;}
                    if(_smoke&&_args[0]=="--smoke-ai"){await VerifyAiTranslation();return;}
                    if(_smoke&&_args[0]=="--smoke-maintenance"){await VerifyTranslationMaintenance();return;}
                    if(_smoke&&_args[0]=="--smoke-paths"){await VerifyPathWorkflow();return;}
                    if(_smoke&&_args[0]=="--smoke-text-ux"){await VerifyTextUsability();return;}
                    if(_smoke&&_args[0]=="--smoke-text"){await VerifyTextWorkbench();return;}
                    if(_smoke&&_args[0]=="--smoke-translation"){await VerifyTranslationFormat();return;}
                    if(_smoke&&_args[0]=="--smoke-layout"){await VerifyTitleLayout();return;}
                    if(_smoke&&_args[0]=="--smoke-mod"){await VerifyModPatch();return;}
                    if(_smoke&&_args[0]=="--smoke-project"){await VerifyProject();return;}
                    if(_smoke&&_args[0].StartsWith("--smoke-aes",StringComparison.Ordinal)){await VerifyAes();return;}
                    if(_smoke&&_args[0].StartsWith("--smoke-unpack",StringComparison.Ordinal)){await VerifyUnpack();return;}
                    if(_smoke&&_args[0].StartsWith("--smoke-language",StringComparison.Ordinal)){await VerifyLanguage();return;}
                    if(_smoke&&_args[0]=="--smoke-scroll"){await VerifyLogScroll();return;}
                    if(_smoke&&_args[0]=="--smoke-preferences"){await VerifyPreferences();return;}
                    if(_smoke){Send(new{type="config",config=new ScanConfig(_args[1],_args[2],Baseline:_args.Length>3?_args[3]:"",NativeFile:_args.Length>4?_args[4]:"")});await Task.Delay(350);await Browser.ExecuteScriptAsync("document.querySelector('#start-extraction').click()");}
                    break;
                case "setLanguage":
                    var language=message.GetProperty("language").GetString()??"zh-CN";
                    if(language is not ("zh-CN" or "en"))throw new ArgumentException("无效语言。");
                    try{UiLanguage.Save(_languagePath,language);}catch(IOException){throw new IOException("语言设置保存失败。");}catch(UnauthorizedAccessException){throw new IOException("语言设置保存失败。");}
                    UiLanguage.Current=language;Title=UiLanguage.Pick("虚幻引擎本地化提取器","UELocalizationExtractor");Send(new{type="language",language});break;
                case "pickInput":
                    if(_running)return;var folder=_directoryHistory.CreateInputDialog(message.TryGetProperty("current",out var inputCurrent)?inputCurrent.GetString():null);
                    if(folder.ShowDialog(this)==true){_directoryHistory.RememberInput(folder.FolderName);Send(new{type="picked",field="input",path=folder.FolderName});}break;
                case "pickOutput":
                    if(_running)return;bool txt=message.TryGetProperty("format",out var format)&&format.GetString()=="txt";
                    var file=_directoryHistory.CreateOutputDialog(txt,message.TryGetProperty("current",out var outputCurrent)?outputCurrent.GetString():null);
                    if(file.ShowDialog(this)==true){_directoryHistory.RememberOutput(file.FileName);Send(new{type="picked",field="output",path=file.FileName});}break;
                case "start":
                    if(_running)return;var config=message.GetProperty("config").Deserialize<ScanConfig>(Json)??throw new ArgumentException("缺少提取设置。");await Run(config);break;
                case "pickBaseline":
                    if(_running)return;
                    var baselineFile=_directoryHistory.CreateBaselineDialog(message.TryGetProperty("current",out var baselineCurrent)?baselineCurrent.GetString():null);
                    if(baselineFile.ShowDialog(this)==true){_directoryHistory.RememberBaseline(baselineFile.FileName);Send(new{type="picked",field="baseline",path=baselineFile.FileName});}break;
                case "pickNative":
                    if(_running)return;
                    var nativeDialog=_directoryHistory.CreateNativeDialog(message.TryGetProperty("current",out var nativeCurrent)?nativeCurrent.GetString():null);
                    if(nativeDialog.ShowDialog(this)==true){_directoryHistory.RememberNative(nativeDialog.FileName);Send(new{type="picked",field="nativeFile",path=nativeDialog.FileName});}break;
                case "pickUnpackFile": case "pickUnpackFolder": case "pickUnpackOutput":
                    if(!_running)PickUnpack(type,message);break;
                case "unpackInspect":case "unpackStart":
                    if(!_running)await RunUnpack(message.GetProperty("config").Deserialize<UnpackConfig>(Json)??new(),type=="unpackInspect");break;
                case "openUnpackOutput":if(_unpackOutput!=null)OpenFolder(_unpackOutput);break;
                case "openAesWebsite":OpenAesWebsite(message.GetProperty("id").GetString()??"");break;
                case "pickAesProgram":if(!_running)PickAesProgram(message);break;
                case "scanAes":if(!_running)await ScanAesProgram(message);break;
                case "projectPick":if(!_running)PickProject(message);break;
                case "projectRun":if(!_running)await RunProject(message);break;
                case "projectOpen":if(_projectOutputs.TryGetValue(message.GetProperty("kind").GetString()??"",out var projectFolder)&&Directory.Exists(projectFolder))OpenFolder(projectFolder);break;
                case "pathDrop": await HandlePathDrop(e,message); break;
                case "textDrop": await HandleTextDrop(e); break;
                case "textDraft": _textDraftDirty=message.GetProperty("dirty").GetBoolean(); break;
                case "textWorkbench": await HandleTextWorkbench(message); break;
                case "translationPick":
                    if(!_running){try{PickTranslationFormat(message);}catch(Exception ex){Send(new{type="translationError",text=ex.Message});}}break;
                case "translationRun":if(!_running)await RunTranslationFormat(message);break;
                case "translationOpen":if(_translationOutput!=null&&File.Exists(_translationOutput))OpenFolder(Path.GetDirectoryName(_translationOutput)!);break;
                case "cancel":_cancellation?.Cancel();break;
                case "openOutput":if(_output!=null)OpenFolder(Path.GetDirectoryName(_output)!);break;
                case "openLicenses":OpenFolder(Path.Combine(Bundle.Root,"licenses"));break;
                case "openProjectGithub":Process.Start(new ProcessStartInfo("https://github.com/Brilliant-Captain/UELocalizationExtractor"){UseShellExecute=true})?.Dispose();break;
                case "openDiscord":Process.Start(new ProcessStartInfo("https://discord.com/invite/2cWbAahVsn"){UseShellExecute=true})?.Dispose();break;
                case "openTeamBilibili":Process.Start(new ProcessStartInfo(TeamBilibiliUrl){UseShellExecute=true})?.Dispose();break;
                case "rendered":if(_smoke&&!_running&&!_args[0].StartsWith("--smoke-language"))await FinishSmoke();break;
            }
        }catch(Exception ex){Send(new{type="error",text=ex.Message});_exitCode=1;if(_smoke&&!_args[0].StartsWith("--smoke-language"))await FinishSmoke();}
    }
    private static void OpenFolder(string path){var start=new ProcessStartInfo("explorer.exe"){UseShellExecute=false};start.ArgumentList.Add(path);Process.Start(start)?.Dispose();}
    private async Task Run(ScanConfig config){
        if(!Directory.Exists(config.Input))throw new ArgumentException("请选择存在的已解包资源目录。");
        if(string.IsNullOrWhiteSpace(config.Output))throw new ArgumentException("请选择输出文件。");
        var input=Path.GetFullPath(config.Input);var output=Path.GetFullPath(config.Output);var ext=Path.GetExtension(output).ToLowerInvariant();
        if(ext!=".locres"&&ext!=".txt")throw new ArgumentException("输出文件需要使用 .locres 或 .txt 后缀。");
        if(config.Policy is not ("skip" or "error"))throw new ArgumentException("未知的冲突处理方式。");
        if(config.Scan is not ("normal" or "signature" or "all"))throw new ArgumentException("未知的扫描方式。");
        if(config.Scan=="signature"&&string.IsNullOrWhiteSpace(config.Signatures))throw new ArgumentException("请填写资产签名。");
        if(!string.IsNullOrWhiteSpace(config.Baseline)&&!File.Exists(config.Baseline))throw new ArgumentException("参考旧词表不存在，请重新选择。");
        if(!string.IsNullOrWhiteSpace(config.NativeFile)&&!File.Exists(config.NativeFile))throw new ArgumentException("附加游戏程序不存在，请重新选择。");
        _running=true;_report=null;_output=null;_watch.Restart();_cancellation=new();var token=_cancellation.Token;
        Send(new{type="started",input,output});
        try{
            var start=new ProcessStartInfo(Bundle.Engine){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            start.ArgumentList.Add(input);start.ArgumentList.Add(output);start.ArgumentList.Add("--json-progress");start.ArgumentList.Add("--conflict-policy="+config.Policy);
            if(!config.ConfigEnabled)start.ArgumentList.Add("--no-config");
            if(config.NativeEnabled)start.ArgumentList.Add("--native");
            if(!string.IsNullOrWhiteSpace(config.NativeFile)){start.ArgumentList.Add("--native-file");start.ArgumentList.Add(Path.GetFullPath(config.NativeFile));}
            if(config.Standalone)start.ArgumentList.Add("-all-uexps");if(config.Sources)start.ArgumentList.Add("-src");
            if(!string.IsNullOrWhiteSpace(config.Baseline)){start.ArgumentList.Add("--baseline");start.ArgumentList.Add(Path.GetFullPath(config.Baseline));}
            if(config.Scan=="all")start.ArgumentList.Add("-raw-text-signatures=all");if(config.Scan=="signature")start.ArgumentList.Add("-raw-text-signatures="+config.Signatures.Trim());
            using var process=Process.Start(start)??throw new IOException("提取引擎启动失败。");
            using var registration=token.Register(()=>{try{if(!process.HasExited)process.Kill(true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}});
            async Task ReadOutput(){while(await process.StandardOutput.ReadLineAsync() is string line){
                try{using var doc=JsonDocument.Parse(line);var m=doc.RootElement;
                    if(m.TryGetProperty("type",out var type)&&type.GetString()=="progress"){
                        Send(m);
                        if(_smoke&&_args[0]=="--smoke-cancel"&&m.TryGetProperty("asset",out var asset)&&!string.IsNullOrEmpty(asset.GetString()))
                            await Browser.ExecuteScriptAsync("document.querySelector('#cancel-extraction').click()");
                    }
                }catch(JsonException){Send(new{type="log",text=line});}
            }}
            async Task ReadError(){while(await process.StandardError.ReadLineAsync() is string line)Send(new{type="log",text=line});}
            await Task.WhenAll(ReadOutput(),ReadError(),process.WaitForExitAsync());token.ThrowIfCancellationRequested();_exitCode=process.ExitCode;
            if(_exitCode is not (0 or 2 or 3))throw new IOException("提取程序返回错误，请查看运行日志。");
            using var report=JsonDocument.Parse(await File.ReadAllTextAsync(output+".report.json",Encoding.UTF8));_report=report.RootElement.Clone();_output=output;_elapsed=_watch.Elapsed.TotalSeconds;
            Send(new{type="complete",report=_report,elapsed_seconds=_elapsed});
        }catch(OperationCanceledException){_exitCode=130;_elapsed=_watch.Elapsed.TotalSeconds;Send(new{type="cancelled",elapsed_seconds=_elapsed});}
        catch(Exception ex){_exitCode=1;Send(new{type="error",text=ex.Message});}
        finally{_watch.Stop();_running=false;_cancellation.Dispose();_cancellation=null;}
    }
    private async Task FinishSmoke(){
        if(_finishing)return;_finishing=true;
        try{
            await Task.Delay(500);
            var state=await Browser.ExecuteScriptAsync("JSON.stringify({status:document.querySelector('#status-title').textContent,elapsed:document.querySelector('#elapsed-time').textContent,remaining:document.querySelector('#remaining-time').textContent,run_enabled:!document.querySelector('#start-extraction').disabled,cancel_enabled:!document.querySelector('#cancel-extraction').disabled})");
            var inner=JsonSerializer.Deserialize<string>(state)??"{}";using var ui=JsonDocument.Parse(inner);
            string? comparisonUiChanged=null;
            if(_report?.GetProperty("comparison").ValueKind==JsonValueKind.Object){
                await Browser.ExecuteScriptAsync("document.querySelector('#report-navigation').click()");
                await Task.Delay(300);
                comparisonUiChanged=JsonSerializer.Deserialize<string>(await Browser.ExecuteScriptAsync("document.querySelector('[data-comparison-count=source_changed]').textContent"));
            }
            using(var image=File.Create(_args[2]+".ui.png"))await Browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
            var stats=_report?.GetProperty("stats");
            await File.WriteAllTextAsync(_args[2]+".gui-test.json",JsonSerializer.Serialize(new{
                exit_code=_exitCode,status=ui.RootElement.GetProperty("status").GetString(),exported=stats?.GetProperty("exported_entries").GetInt32().ToString()??"0",conflicts=stats?.GetProperty("conflicts").GetInt32().ToString()??"0",
                conflict_files=_report?.GetProperty("conflict_outputs").GetArrayLength()??0,report_exists=_output!=null,output_exists=File.Exists(_args[2]),
                run_enabled=ui.RootElement.GetProperty("run_enabled").GetBoolean(),cancel_enabled=ui.RootElement.GetProperty("cancel_enabled").GetBoolean(),
                elapsed=ui.RootElement.GetProperty("elapsed").GetString(),remaining=ui.RootElement.GetProperty("remaining").GetString(),elapsed_seconds=_elapsed,frontend="react-shadcn-webview2",engine=Bundle.Engine,
                comparison=_report?.GetProperty("comparison"),comparison_ui_changed=comparisonUiChanged,native_scan=_report?.GetProperty("native_scan"),config_scan=_report?.GetProperty("config_scan")
            },new JsonSerializerOptions{WriteIndented=true}),Encoding.UTF8);
        }catch(Exception ex){await File.WriteAllTextAsync(_args[2]+".gui-test-error.txt",ex.ToString());_exitCode=1;}
        Application.Current.Shutdown(_exitCode);
    }
}
