using System.IO;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
namespace ExtractorGui;
internal static class ProjectOperations {
    internal static async Task<object> Run(string action,JsonElement settings,Action<string> log,CancellationToken token){
        if(action.StartsWith("audio",StringComparison.Ordinal)){
            var audio=settings.Deserialize<AudioConfig>(ProjectFiles.Json)??new();
            return action switch{"audioScan"=>await AudioLibrary.Scan(audio,log,token),"audioMatch"=>AudioLibrary.Match(audio),"audioListen"=>await AudioLibrary.Listen(audio,false,token),"audioListenReplacement"=>await AudioLibrary.Listen(audio,true,token),"audioInspect"=>await AudioProject.Inspect(audio,log,token),"audioBuild"=>await AudioProject.Build(audio,log,token),"audioPreview"=>AudioProject.Preview(audio),_=>throw new ArgumentException("Unknown audio operation")};
        }
        if(action.StartsWith("texture",StringComparison.Ordinal)){
            var images=settings.Deserialize<TextureConfig>(ProjectFiles.Json)??new();
            return action switch{"textureScan"=>TextureProject.Scan(images,log,token),"texturePreview"=>TextureProject.Preview(images,token),"textureExport"=>await TextureProject.Export(images,log,token),"textureBuild"=>await TextureProject.Build(images,log,token),_=>throw new ArgumentException("Unknown image operation")};
        }
        if(action.StartsWith("offlineFont",StringComparison.Ordinal)){
            var config=settings.Deserialize<OfflineFontConfig>(ProjectFiles.Json)??new();
            return action switch{"offlineFontScan"=>OfflineFontProject.Scan(config,log,token),"offlineFontInspect"=>await OfflineFontProject.Inspect(config,log,token),"offlineFontBuild"=>await OfflineFontProject.Build(config,log,token),_=>throw new ArgumentException("Unknown offline font operation")};
        }
        if(action is "modDetectKey" or "modInspect" or "modBuild"){
            var mod=settings.Deserialize<ModPatchConfig>(ProjectFiles.Json)??new();
            if(action=="modDetectKey")return await ModEncryptionProfile.Detect(mod,log,token);
            mod=await ModEncryptionProfile.Ensure(mod,log,token);
            return action=="modInspect"?ModPatch.Inspect(mod,log,token):await ModPatch.Build(mod,log,token);
        }
        if(action.StartsWith("batch")){
            var config=settings.Deserialize<BatchConfig>(ProjectFiles.Json)??new();
            if(action=="batchExtract")return await TranslationExtraction.Run(config,log,token);
            if(action=="batchInspect")return await BatchProject.Inspect(config,log,token);
            if(action=="batchBuild")return await BatchProject.Build(config,log,token);
        }
        var fonts=settings.Deserialize<FontConfig>(ProjectFiles.Json)??new();
        return action switch {
            "fontCollect"=>await FontProject.Collect(fonts.Input,fonts.Output.Length>0?fonts.Output:fonts.Input.TrimEnd('\\','/')+".fonts",log,token),
            "fontRead"=>FontProject.Read(fonts.Input),
            "fontReplace"=>await FontProject.Replace(fonts,log,token),
            _=>throw new ArgumentException("Unknown project operation")
        };
    }
    internal static int Cli(string[] args){
        Console.OutputEncoding=new UTF8Encoding(false);Console.SetError(new StreamWriter(Console.OpenStandardError(),new UTF8Encoding(false)){AutoFlush=true});
        using var cancel=new CancellationTokenSource();Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;cancel.Cancel();};
        try{
            if(args.Length<3||args.Skip(3).Any(a=>a is not ("--source-aes-stdin" or "--encryption-key-stdin")))throw new ArgumentException("Usage: --project ACTION SETTINGS.json (batchExtract/batchInspect/batchBuild/fontCollect/fontRead/fontReplace/modInspect/modBuild)");
            var settings=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(args[2]))??throw new IOException("Missing project settings.");
            if(args.Contains("--source-aes-stdin"))settings["sourceAes"]=ContainerUnpacker.Key(Console.ReadLine()??"");
            if(args.Contains("--encryption-key-stdin"))settings["encryptionKey"]=ContainerUnpacker.Key(Console.ReadLine()??"");
            using var doc=JsonDocument.Parse(settings.ToJsonString());
            var result=Run(args[1],doc.RootElement,line=>Console.Error.WriteLine(line),cancel.Token).GetAwaiter().GetResult();
            Console.WriteLine(JsonSerializer.Serialize(result,ProjectFiles.Json));
            return (result is AudioPlan audioPreview&&!audioPreview.Ready)||(result is BatchPreview preview&&!preview.Ready)||(result is ModPatchPreview modPreview&&!modPreview.Ready)||(result is OfflineFontPreview fontPreview&&!fontPreview.Ready)?2:0;
        }catch(OperationCanceledException){Console.Error.WriteLine("Cancelled.");return 130;}
        catch(Exception ex){Console.Error.WriteLine(ContainerUnpacker.Redact(ex.Message,""));return 1;}
    }
}
public partial class MainWindow {
    private readonly Dictionary<string,string> _projectOutputs=new();
    private void PickProject(JsonElement message){
        var kind=message.GetProperty("kind").GetString()??"";var field=message.GetProperty("field").GetString()??"";
        if(kind is not ("batch" or "font" or "mod" or "texture" or "audio")||field is not ("input" or "output" or "extractOutput" or "csv" or "container" or "replacement" or "fonts" or "locres" or "textFile" or "assets" or "workspace" or "waves" or "library" or "libraryFile" or "packages" or "keyExe" or "keyReference"))throw new ArgumentException("Unknown picker");
        var current=message.TryGetProperty("current",out var value)?value.GetString()??"":"";
        bool file=field is "keyExe" or "keyReference" or "csv" or "replacement" or "locres" or "textFile" ||kind=="audio"&&(field is "input" or "libraryFile");
        var history=Path.Combine(Path.GetDirectoryName(_languagePath)!,"workflow-directories.json");Dictionary<string,string> dirs=new();
        try{if(File.Exists(history))dirs=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(history))??new();}catch(IOException){}catch(JsonException){}
        var key=kind+"."+field;var initial=Directory.Exists(current)?current:File.Exists(current)?Path.GetDirectoryName(current):dirs.GetValueOrDefault(key);
        string? selected=null;
        var id=new Guid(System.Security.Cryptography.MD5.HashData(Encoding.UTF8.GetBytes("Workbench."+key)));
        if(file){
            var picker=new OpenFileDialog{ClientGuid=id,CheckFileExists=true,InitialDirectory=initial??"",Title=field=="locres"?UiLanguage.Pick("选择翻译完成的 locres","Choose translated locres"):field=="csv"?UiLanguage.Pick("选择已填写译文的 CSV","Choose translated CSV"):UiLanguage.Pick("选择替换字体","Choose replacement font"),Filter=field=="locres"?"LOCRES (*.locres)|*.locres":field=="csv"?"CSV (*.csv)|*.csv":"Fonts (*.ttf;*.otf;*.ufont)|*.ttf;*.otf;*.ufont"};
            if(field=="textFile"){picker.Title=UiLanguage.Pick("选择字符来源","Choose character source");picker.Filter="Text resources (*.locres;*.csv;*.txt)|*.locres;*.csv;*.txt";}
            if(kind=="audio"&&(field is "input" or "libraryFile")){picker.Title=UiLanguage.Pick("选择原始 UTOC","Choose original UTOC");picker.Filter="IoStore (*.utoc)|*.utoc";}
            if(kind=="audio"&&field=="replacement"){picker.Title=UiLanguage.Pick("选择替换 WAV","Choose replacement WAV");picker.Filter="WAV (*.wav)|*.wav";}
            if(field=="keyExe"){picker.Title=UiLanguage.Pick("选择游戏程序","Choose game executable");picker.Filter="EXE (*.exe)|*.exe";}
            if(field=="keyReference"){picker.Title=UiLanguage.Pick("选择原始加密容器","Choose original encrypted container");picker.Filter="Unreal containers (*.pak;*.utoc)|*.pak;*.utoc";}
            if(picker.ShowDialog(this)==true)selected=picker.FileName;
        }else{
            var picker=new OpenFolderDialog{ClientGuid=id,InitialDirectory=initial??"",Title=UiLanguage.Pick("选择目录","Choose folder")};
            if(picker.ShowDialog(this)==true)selected=picker.FolderName;
        }
        if(selected!=null){if(field is "output" or "extractOutput")selected=Path.Combine(selected,(kind=="batch"?"TranslationProject-":kind=="mod"?"ModPatch-":kind=="texture"?"ImageOutput-":kind=="audio"?"AudioOutput-":"FontOutput-")+DateTime.Now.ToString("yyyyMMdd-HHmmss"));dirs[key]=Directory.Exists(selected)?selected:Path.GetDirectoryName(selected)!;File.WriteAllText(history,JsonSerializer.Serialize(dirs));Send(new{type="projectPicked",kind,field=field=="libraryFile"?"library":field,path=selected,audioId=message.TryGetProperty("audioId",out var audioId)?audioId.GetString():null});}
    }
    private async Task RunProject(JsonElement message){
        var action=message.GetProperty("action").GetString()??"";var kind=action.StartsWith("audio")?"audio":action.StartsWith("texture")?"texture":action.StartsWith("batch")?"batch":action.StartsWith("mod")?"mod":"font";var settings=message.GetProperty("config").Clone();
        _running=true;_cancellation=new();var token=_cancellation.Token;Send(new{type="projectBusy",kind,action});
        try{
            var result=await Task.Run(()=>ProjectOperations.Run(action,settings,line=>Dispatcher.Invoke(()=>Send(new{type="projectLog",kind,text=line})),token),token);
            using var parsed=JsonDocument.Parse(JsonSerializer.Serialize(result,ProjectFiles.Json));
            if(parsed.RootElement.TryGetProperty("output",out var output))_projectOutputs[kind]=output.GetString()??"";
            if((kind=="mod"||kind=="audio")&&parsed.RootElement.TryGetProperty("packageDirectory",out var modDirectory))_projectOutputs[kind]=modDirectory.GetString()??"";
            Send(new{type="projectComplete",kind,action,result});
        }catch(OperationCanceledException){Send(new{type="projectCancelled",kind});}
        catch(Exception ex){Send(new{type="projectError",kind,text=ContainerUnpacker.Redact(ex.Message,"")});}
        finally{_running=false;_cancellation.Dispose();_cancellation=null;Send(new{type="projectIdle",kind});}
    }
}

