using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ExtractorGui;
internal static class WorkbenchCli {
    internal static bool IsGuiPath(string[] args)=>args.Length==1&&!args[0].StartsWith('-')&&(Path.GetExtension(args[0]).ToLowerInvariant() is ".locres" or ".uasset" or ".umap"||IsAiProject(args[0]));
    internal static bool IsAiProject(string path)=>File.Exists(Path.Combine(path,"project.db"))||File.Exists(path)&&Path.GetFileName(path).Equals("project.db",StringComparison.OrdinalIgnoreCase);
    internal static bool Handles(string command)=>command is "--help" or "-h" or "--text-import" or "--text-export" or "--ai-usage";
    private static void Print(object value)=>Console.WriteLine(JsonSerializer.Serialize(value,AiProject.Json));
    internal static int Run(string[] args) {
        if(args[0] is "--help" or "-h") {Console.WriteLine(Help);return 0;}
        if(args[0]=="--ai-usage") {
            if(args.Length!=2&&(args.Length!=4||args[2]!="--run"))throw new ArgumentException("Usage: --ai-usage PROJECT [--run RUN_ID]");
            string folder=Path.GetFileName(args[1]).Equals("project.db",StringComparison.OrdinalIgnoreCase)?Path.GetDirectoryName(Path.GetFullPath(args[1]))!:args[1];
            if(!File.Exists(Path.Combine(folder,"project.db")))throw new IOException("Choose an existing AI project.");
            using var connection=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=Path.Combine(folder,"project.db"),Mode=SqliteOpenMode.ReadOnly}.ToString());
            connection.Open();using var command=connection.CreateCommand();command.CommandText="SELECT json FROM state WHERE id=1";
            var project=JsonSerializer.Deserialize<AiProject>((string?)command.ExecuteScalar()??"",AiProject.Json)??throw new IOException("Invalid AI project.");
            string run=args.Length==4?args[3]:project.Run;
            Print(new{project=Path.GetFullPath(folder),project.Name,project.RunState,run,usage=AiUsage.Summarize(project.Logs),runUsage=AiUsage.Summarize(project.Logs.Where(l=>l.Run==run))});return 0;
        }
        if(args[0]=="--text-export") {
            if(args.Length!=3&&(args.Length!=5||args[3]!="--format"))throw new ArgumentException("Usage: --text-export INPUT OUTPUT [--format csv|txt|txtNames|json]");
            string format=args.Length==5?args[4]:Path.GetExtension(args[2]).TrimStart('.').ToLowerInvariant();
            var doc=TextWorkbench.Open(args[1]);doc.Export(args[2],format);Print(new{output=Path.GetFullPath(args[2]),format,total=doc.Entries.Count});return 0;
        }
        if(args.Length<4||args.Skip(4).Any(a=>a is not ("--dry-run" or "--clear-empty")))throw new ArgumentException("Usage: --text-import INPUT TRANSLATIONS OUTPUT [--dry-run] [--clear-empty]");
        var document=TextWorkbench.Open(args[1]);var plan=document.PlanImport(args[2],args.Contains("--clear-empty"));bool dryRun=args.Contains("--dry-run");
        string output="";if(!dryRun){document.ApplyPlan(plan);output=document.Save(args[3]);}
        Print(new{dryRun,matched=plan.Matched,changed=plan.Changed,total=document.Entries.Count,output});return 0;
    }
    private const string Help="""
        UELocalizationExtractor — GUI + CLI

        打开工作台 / Open the workbench:
          UELocalizationExtractor.exe [--gui [FILE_OR_AI_PROJECT]]
          UELocalizationExtractor.exe FILE.locres

        文本导入/导出 / Text import/export:
          --text-import INPUT TRANSLATIONS OUTPUT [--dry-run] [--clear-empty]
          --text-export INPUT OUTPUT [--format csv|txt|txtNames|json]
          --text-workbench SETTINGS.json
          --translation-format SETTINGS.json
        TRANSLATIONS: CSV, TXT, named TXT, or workbench JSON.
        Legacy CSV skips empty translations; --clear-empty applies them.
        Plain TXT must contain one line for every entry, in original order.
        --dry-run previews changes without writing an output file.

        AI 项目 / AI projects:
          --ai-usage PROJECT [--run RUN_ID]
          --ai-translation SETTINGS.json
          --ai-settings SETTINGS.json
        Usage totals include all stored requests, including retries and estimates.

        提取与资源 / Extraction and resources:
          --inspect-containers INPUT [--mode auto|pak|directory]
          --unpack INPUT OUTPUT [--aes-stdin] [--version UE5_6] [--filter PATH]
          --project ACTION SETTINGS.json [--source-aes-stdin] [--encryption-key-stdin]
          --scan-aes PROGRAM [--containers PAK_OR_FOLDER] [--summary]
        Project actions: audioScan/audioListen/audioListenReplacement/audioMatch,
          audioInspect/audioBuild/audioPreview,
          batchExtract/batchInspect/batchBuild,
          fontCollect/fontRead/fontReplace,
          offlineFontScan/offlineFontInspect/offlineFontBuild,
          textureScan/texturePreview/textureExport/textureBuild, modDetectKey/modInspect/modBuild.
        Native extraction: --cli INPUT_DIRECTORY OUTPUT.locres [OPTIONS]
        Native help: --cli --help
          --version
        Examples and configuration: docs/cli.zh-CN.md, docs/cli.en.md
        """;
}

public partial class MainWindow {
    private async Task OpenStartupPath() {
        string? path=_args.Length==2&&_args[0]=="--gui"?_args[1]:WorkbenchCli.IsGuiPath(_args)?_args[0]:null;
        if(path==null)return;
        if(WorkbenchCli.IsAiProject(path)){path=PathDrops.Resolve(path,new(Target:"ai.open"));await AcceptAiPath("open",path);SendAi();}
        else await HandleTextWorkbench(JsonSerializer.SerializeToElement(new{op="open"}),path);
    }
}
