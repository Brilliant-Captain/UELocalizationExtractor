using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;
namespace ExtractorGui;

internal sealed class AiAppSettings {
    internal const string ChinesePrompt="你是一名游戏本地化译者。准确翻译游戏文本，保留原意、语气、数字和全部受保护标记。遵循提供的项目规则与术语。仅返回 JSON 对象，将每个请求 ID 映射到对应译文。";
    internal const string ChineseReviewPrompt="检查已有译文的漏译、否定关系、术语和语气。准确的内容保持原样，仅修正有问题的表达。保留全部受保护标记，仅返回以请求 ID 为键、修订译文为值的 JSON 对象。";
    internal static string DefaultPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UE4TextWorkbench","ai","settings.json");
    public int Schema {get;set;}=1;
    public List<AiProvider> Providers {get;set;}=[new()];
    public string ProviderId {get;set;}="";
    public string LastProject {get;set;}="";
    public string DefaultPrompt {get;set;}=ChinesePrompt;
    public string DefaultReviewPrompt {get;set;}=ChineseReviewPrompt;
    internal AiProject Config()=>new(){Providers=CloneProviders(Providers),ProviderId=ProviderId.Length>0?ProviderId:Providers[0].Id,Prompt=DefaultPrompt,ReviewPrompt=DefaultReviewPrompt};
    private static List<AiProvider> CloneProviders(List<AiProvider> source)=>JsonSerializer.Deserialize<List<AiProvider>>(JsonSerializer.Serialize(source,AiProject.Json),AiProject.Json)!;
    internal static AiAppSettings Load(string path) {
        if(!File.Exists(path))return new();
        var settings=JsonSerializer.Deserialize<AiAppSettings>(File.ReadAllText(path),AiProject.Json)??throw new IOException("Invalid application AI settings.");
        if(settings.Schema!=1||settings.Providers.Count==0)throw new IOException("Invalid application AI settings.");return settings;
    }
    internal void Save(string path) {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(temp,JsonSerializer.Serialize(this,AiProject.Json));File.Move(temp,path,true);}finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal void Import(AiProject p) {Providers=CloneProviders(p.Providers);ProviderId=p.Provider.Id;DefaultPrompt=p.Prompt;DefaultReviewPrompt=p.ReviewPrompt;}
    internal void Bind(AiProject p,bool newProject=false) {p.Providers=CloneProviders(Providers);p.ProviderId=ProviderId.Length>0?ProviderId:Providers[0].Id;if(newProject){p.Prompt=DefaultPrompt;p.ReviewPrompt=DefaultReviewPrompt;}}
    internal static int Cli(string[] args) {
        using var doc=JsonDocument.Parse(File.ReadAllText(args[1]));var m=doc.RootElement;string path=AiActions.S(m,"settingsPath",DefaultPath);var app=Load(path);
        if(AiActions.S(m,"op")=="importProject") {
            string folder=Path.GetFullPath(AiActions.S(m,"project"));using var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=Path.Combine(folder,"project.db"),Mode=SqliteOpenMode.ReadOnly,Pooling=false}.ToString());db.Open();using var command=db.CreateCommand();command.CommandText="SELECT json FROM state WHERE id=1";
            var p=JsonSerializer.Deserialize<AiProject>((string)command.ExecuteScalar()!,AiProject.Json)!;AiActions.ValidateSettings(p);
            if(File.Exists(path))File.Copy(path,path+".backup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"),false);
            app.Import(p);app.LastProject=folder;app.Save(path);
        }else if(AiActions.S(m,"op")=="bindProject") {
            var p=AiProject.Load(AiActions.S(m,"project"));app.Bind(p);p.Save();app.LastProject=p.Directory;app.Save(path);
        }
        Console.WriteLine(JsonSerializer.Serialize(new {path,app.LastProject,config=app.Config(),credentials=app.Providers.Select(p=>new{p.Id,configured=AiCredentials.Has(p)})},AiProject.Json));return 0;
    }
}
