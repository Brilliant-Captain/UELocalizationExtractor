using System.IO;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace ExtractorGui;
internal record PathDropRequest(string Target="",string Current="",string Mode="",string Input="",string Format="");
internal static class PathDrops {
    private static IOException Error(string zh,string en)=>new(UiLanguage.Pick(zh,en));
    internal static string ProjectOutput(string parent,string kind,string field) {
        string prefix=field=="extractOutput"?"TranslationTables-":kind=="batch"?"TranslationProject-":kind=="mod"?"ModPatch-":kind=="texture"?"ImageOutput-":kind=="audio"?"AudioOutput-":"FontOutput-";
        string name=Path.Combine(parent,prefix+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")),path=name;
        for(int n=2;Directory.Exists(path)||File.Exists(path);n++)path=name+"-"+n;
        return path;
    }
    internal static string Resolve(string dropped,PathDropRequest request) {
        string path=Path.GetFullPath(dropped);bool directory=Directory.Exists(path);
        if(!directory&&!File.Exists(path))throw Error("拖入的路径不存在。","The dropped path does not exist.");
        string Folder()=>directory?path:Path.GetDirectoryName(path)!;
        string FileOf(params string[] extensions) {
            string candidate=path;
            if(directory) {
                var matches=Directory.EnumerateFiles(path).Where(f=>extensions.Contains(Path.GetExtension(f),StringComparer.OrdinalIgnoreCase)).Take(2).ToArray();
                if(matches.Length!=1)throw Error("目录中应只有一个匹配文件；请直接拖入目标文件。","The folder must contain exactly one matching file. Drop the target file directly.");
                candidate=matches[0];
            }
            if(!extensions.Contains(Path.GetExtension(candidate),StringComparer.OrdinalIgnoreCase))throw Error("文件类型与该输入框不匹配。","File type does not match this field.");
            return candidate;
        }
        switch(request.Target) {
            case "texture.input":case "texture.workspace":case "scan.input":case "unpack.output":case "batch.input":case "batch.container":case "font.input":case "mod.fonts":case "mod.assets":return Folder();
            case "mod.keyExe":return FileOf(".exe");
            case "mod.keyReference":return directory?path:FileOf(".pak",".utoc");
            case "mod.packages":return Folder();
            case "audio.library":return directory?path:FileOf(".utoc");
            case "audio.replacement":return FileOf(".wav");
            case "audio.input":return directory?path:FileOf(".utoc");
            case "audio.waves":if(!directory)throw Error("请选择 WAV 目录。","Choose a WAV folder.");return path;
            case "audio.output":return ProjectOutput(Folder(),"audio","output");
            case "font.textFile":return FileOf(".locres",".csv",".txt");
            case "texture.output":case "batch.output":case "batch.extractOutput":case "font.output":case "mod.output":
                var parts=request.Target.Split('.');return ProjectOutput(Folder(),parts[0],parts[1]);
            case "scan.baseline":case "text.reference":case "mod.locres":return FileOf(".locres");
            case "ai.input":case "ai.sourceUpdate":return FileOf(".locres",".csv");
            case "ai.background":case "ai.rules":case "ai.prompt":case "ai.reviewPrompt":return FileOf(".txt",".md");
            case "ai.open":
                string project=Folder();
                if(!File.Exists(Path.Combine(project,"project.db")))throw Error("请选择包含 project.db 的 AI 项目文件夹。","Choose an AI project folder containing project.db.");
                return project;
            case "text.open":return FileOf(".locres",".uasset",".umap");
            case "text.import":return FileOf(".csv");
            case "text.importAll":return FileOf(".csv",".txt",".json");
            case "ai.project":return Folder();
            case "ai.reuse":return FileOf(".locres",".csv");
            case "ai.terms":return FileOf(".json",".csv",".md",".txt");
            case "translation.reference":return FileOf(request.Mode=="csvReuse"?".csv":".locres");
            case "text.filter":return FileOf(".locres",".json",".csv");
            case "scan.nativeFile":case "aes.program":return FileOf(".exe",".dll");
            case "batch.csv":return FileOf(".csv");
            case "font.replacement":return FileOf(".ttf",".otf",".ufont");
            case "unpack.input":
                if(directory)return path;
                var container=FileOf(".pak",".utoc",".ucas");
                if(Path.GetExtension(container).Equals(".ucas",StringComparison.OrdinalIgnoreCase)) {
                    container=Path.ChangeExtension(container,".utoc");if(!File.Exists(container))throw Error("UCAS 旁需要有同名 UTOC。","UCAS needs its matching UTOC beside it.");
                }
                return container;
            case "translation.input":return request.Mode switch {"textToLocres"=>FileOf(".txt",".json"),"csvToPo" or "csvReuse"=>FileOf(".csv"),"normalizePo"=>FileOf(".po"),_=>throw new IOException("Invalid conversion mode.")};
            case "scan.output":
                string ext=request.Format=="txt"?".txt":".locres";
                if(!directory)return FileOf(ext);
                string name=Path.GetExtension(request.Current).Equals(ext,StringComparison.OrdinalIgnoreCase)?Path.GetFileName(request.Current):"Game"+ext;
                return Path.Combine(path,name);
            case "translation.output":
                if(request.Mode=="csvReuse")return Folder();
                if(request.Mode is not ("textToLocres" or "csvToPo" or "normalizePo"))throw new IOException("Invalid conversion mode.");
                if(!directory)return FileOf(request.Mode=="textToLocres"?".locres":".po");
                string source=string.IsNullOrWhiteSpace(request.Input)?"Translation.txt":Path.GetFileName(request.Input);
                return TranslationFormats.SuggestOutput(Path.Combine(path,source),request.Mode);
            default:throw new IOException("Unknown path field.");
        }
    }
}
public partial class MainWindow {
    private async Task HandlePathDrop(CoreWebView2WebMessageReceivedEventArgs args,JsonElement message) {
        try {
            if(_running||_aiActive||_aiWorker)throw new IOException(UiLanguage.Pick("请等待当前任务完成后再拖入文件。","Wait for the current task before dropping a file."));
            if(args.AdditionalObjects.Count!=1)throw new IOException(UiLanguage.Pick("请每次拖入一个文件或文件夹。","Drop one file or folder at a time."));
            string dropped=args.AdditionalObjects[0] switch {CoreWebView2File f=>f.Path,CoreWebView2FileSystemHandle h=>h.Path,_=>""};
            if(string.IsNullOrWhiteSpace(dropped))throw new IOException("Missing native file or folder path.");
            var request=message.Deserialize<PathDropRequest>(Json)??new();
            string path=await Task.Run(()=>PathDrops.Resolve(dropped,request));
            if(_running||_aiActive||_aiWorker)throw new IOException(UiLanguage.Pick("请等待当前任务完成后再拖入文件。","Wait for the current task before dropping a file."));
            if(request.Target.StartsWith("scan.")) {
                string field=request.Target[5..];
                if(field=="input")_directoryHistory.RememberInput(path);else if(field=="output")_directoryHistory.RememberOutput(path);else if(field=="baseline")_directoryHistory.RememberBaseline(path);else if(field=="nativeFile")_directoryHistory.RememberNative(path);
                Send(new{type="picked",field,path});
            } else if(request.Target.StartsWith("unpack.")){string field=request.Target[7..];_directoryHistory.RememberUnpack(path,field=="output");Send(new{type="unpackPicked",field,path});}
            else if(request.Target=="aes.program"){_directoryHistory.RememberAes(path);Send(new{type="aesPicked",path});}
            else if(request.Target.StartsWith("ai."))await AcceptAiPath(request.Target[3..],path);
            else if(request.Target is "text.open" or "text.import" or "text.importAll")await HandleTextWorkbench(JsonSerializer.SerializeToElement(new{op=request.Target[5..]}),path);
            else if(request.Target.StartsWith("translation."))Send(new{type="translationPicked",field=request.Target[12..],path});
            else if(request.Target=="text.reference"){_textMerge=path;_textPlan=null;Send(new{type="textMergeFile",path});}
            else if(request.Target=="text.filter"){_textFilter=path;_textPlan=null;Send(new{type="textFilterFile",path});}
            else if(request.Target=="audio.replacement")Send(new{type="projectPicked",kind="audio",field="replacement",path,audioId=request.Input});
            else {var parts=request.Target.Split('.');Send(new{type="projectPicked",kind=parts[0],field=parts[1],path});}
            Send(new{type="pathDropComplete",target=request.Target,path});
        }catch(Exception ex){Send(new{type="textDropError",text=ex.Message});}
    }
}
