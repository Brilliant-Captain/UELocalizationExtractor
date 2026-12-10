using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;
namespace ExtractorGui;

internal sealed class AiAppSettings {
    internal const string ChinesePrompt="你是一名游戏本地化译者。准确翻译游戏文本，保留原意、语气、数字和全部受保护标记。遵循提供的项目规则与术语。仅返回 JSON 对象，将每个请求 ID 映射到对应译文。";
    internal const string ChineseReviewPrompt="检查已有译文的漏译、否定关系、术语和语气。准确的内容保持原样，仅修正有问题的表达。保留全部受保护标记，仅返回以请求 ID 为键、修订译文为值的 JSON 对象。";
    internal static string DefaultPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UE4TextWorkbench","ai","settings.json");
    public int Schema {get;set;}=1;
    public List<AiProvider> Providers {get;set;}=[new(){OutputMode="auto",ParameterMode="auto"}];
    public List<string> DeletedProviderIds {get;set;}=[];
    public string ProviderId {get;set;}="";
    public string LastProject {get;set;}="";
    public List<AiPromptTemplate> PromptTemplates {get;set;}=AiPromptTemplates.BuiltIns();
    public string DefaultTranslationTemplateId {get;set;}="";
    public string DefaultReviewTemplateId {get;set;}="";
    public string DefaultPrompt {get;set;}=ChinesePrompt;
    public string DefaultReviewPrompt {get;set;}=ChineseReviewPrompt;
    internal AiProject Config()=>new(){Providers=CloneProviders(Providers),ProviderId=ProviderId.Length>0?ProviderId:Providers[0].Id,Prompt=DefaultPrompt,ReviewPrompt=DefaultReviewPrompt,TranslationTemplateId=DefaultTranslationTemplateId,ReviewTemplateId=DefaultReviewTemplateId};
    private static List<AiProvider> CloneProviders(List<AiProvider> source)=>JsonSerializer.Deserialize<List<AiProvider>>(JsonSerializer.Serialize(source,AiProject.Json),AiProject.Json)!;
    internal static AiAppSettings Load(string path) {
        if(!File.Exists(path)){var fresh=new AiAppSettings();AiPromptTemplates.Normalize(fresh,false);return fresh;}
        string raw=File.ReadAllText(path);using var document=JsonDocument.Parse(raw);
        var settings=JsonSerializer.Deserialize<AiAppSettings>(raw,AiProject.Json)??throw new IOException("Invalid application AI settings.");
        if(settings.Schema!=1||settings.Providers.Count==0)throw new IOException("Invalid application AI settings.");bool migrate=!document.RootElement.TryGetProperty("promptTemplates",out _);AiPromptTemplates.Normalize(settings,migrate);if(migrate){string backup=path+".before-2.0.0";if(!File.Exists(backup))File.Copy(path,backup);settings.Save(path);}return settings;
    }
    internal void Save(string path) {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(temp,JsonSerializer.Serialize(this,AiProject.Json));File.Move(temp,path,true);}finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal void Import(AiProject p,bool includePrompts=true) {
        Providers=CloneProviders(p.Providers.Where(v=>!DeletedProviderIds.Contains(v.Id)).ToList());if(Providers.Count==0)Providers.Add(new(){OutputMode="auto",ParameterMode="auto"});ProviderId=Providers.Any(v=>v.Id==p.ProviderId)?p.ProviderId:Providers[0].Id;
        if(includePrompts){DefaultPrompt=p.Prompt;DefaultReviewPrompt=p.ReviewPrompt;DefaultTranslationTemplateId=PromptTemplates.Any(t=>t.Id==p.TranslationTemplateId)?p.TranslationTemplateId:"";DefaultReviewTemplateId=PromptTemplates.Any(t=>t.Id==p.ReviewTemplateId)?p.ReviewTemplateId:"";}
    }
    internal void Bind(AiProject p,bool newProject=false) {
        if(!newProject)foreach(var provider in p.Providers)if(!DeletedProviderIds.Contains(provider.Id)&&!Providers.Any(v=>v.Id==provider.Id)&&(provider.Model.Length>0||provider.BaseUrl!="https://api.openai.com/v1"||provider.Name!="OpenAI compatible"||AiCredentials.Has(provider))){if(Providers.Count>=30)throw new IOException("Provider profile limit reached.");Providers.Add(CloneProviders([provider])[0]);}
        string selected=p.ProviderId;p.Providers=CloneProviders(Providers);
        p.ProviderId=!newProject&&Providers.Any(v=>v.Id==selected)?selected:Providers.Any(v=>v.Id==ProviderId)?ProviderId:Providers[0].Id;
        if(newProject){p.Prompt=DefaultPrompt;p.ReviewPrompt=DefaultReviewPrompt;p.TranslationTemplateId=DefaultTranslationTemplateId;p.ReviewTemplateId=DefaultReviewTemplateId;}
        if(!PromptTemplates.Any(t=>t.Id==p.TranslationTemplateId))p.TranslationTemplateId=PromptTemplates.FirstOrDefault(t=>t.Kind=="translation"&&t.Text==p.Prompt)?.Id??"";
        if(!PromptTemplates.Any(t=>t.Id==p.ReviewTemplateId))p.ReviewTemplateId=PromptTemplates.FirstOrDefault(t=>t.Kind=="review"&&t.Text==p.ReviewPrompt)?.Id??"";
    }
    internal AiProvider AddProvider(string sourceId="") {
        if(Providers.Count>=30)throw new IOException("Provider profile limit reached.");
        var source=sourceId.Length==0?null:Providers.FirstOrDefault(p=>p.Id==sourceId)??throw new IOException("Unknown provider profile.");
        var provider=source==null?new AiProvider{OutputMode="auto",ParameterMode="auto"}:CloneProviders([source])[0];provider.Id=Guid.NewGuid().ToString("N");
        string name=source==null?UiLanguage.Pick("新 API 配置","New API profile"):source.Name+UiLanguage.Pick(" 副本"," copy");string candidate=name;int suffix=2;while(Providers.Any(p=>p.Name==candidate))candidate=name+" "+suffix++;provider.Name=candidate;
        if(source!=null)AiCredentials.Set(provider,AiCredentials.Get(source));Providers.Add(provider);ProviderId=provider.Id;return provider;
    }
    internal void RemoveProvider(string id) {
        var provider=Providers.FirstOrDefault(p=>p.Id==id)??throw new IOException("Unknown provider profile.");
        AiCredentials.Delete(provider);Providers.Remove(provider);if(!DeletedProviderIds.Contains(id))DeletedProviderIds.Add(id);
        if(Providers.Count==0)Providers.Add(new(){OutputMode="auto",ParameterMode="auto"});
        if(ProviderId==id||!Providers.Any(p=>p.Id==ProviderId))ProviderId=Providers[0].Id;
    }
    internal void SyncParameters(AiProject p) {
        foreach(var source in p.Providers){var target=Providers.FirstOrDefault(v=>v.Id==source.Id);if(target==null||AiModelDiscovery.Key(target)!=AiModelDiscovery.Key(source))continue;
            target.Limits=source.Limits;target.InputTokenScale=source.InputTokenScale;target.OutputTokenScale=source.OutputTokenScale;target.EffectiveContext=source.EffectiveContext;target.EffectiveInputBudget=source.EffectiveInputBudget;target.EffectiveMargin=source.EffectiveMargin;
            if(target.ParameterMode=="auto"){if(!target.LockBatchSize)target.BatchSize=source.BatchSize;if(!target.LockInputBudget)target.InputBudget=source.InputBudget;if(!target.LockOutputBudget)target.OutputBudget=source.OutputBudget;}
        }
    }
    internal void SyncDetection(AiProject p) {
        foreach(var source in p.Providers){var target=Providers.FirstOrDefault(v=>v.Id==source.Id);if(target==null||AiStructuredOutput.Key(target)!=AiStructuredOutput.Key(source))continue;target.DetectedOutputMode=source.DetectedOutputMode;target.OutputDetectionKey=source.OutputDetectionKey;target.OutputDetectionTime=source.OutputDetectionTime;target.OutputDetectionNote=source.OutputDetectionNote;}
    }
    internal static int Cli(string[] args) {
        using var doc=JsonDocument.Parse(File.ReadAllText(args[1]));var m=doc.RootElement;string path=AiActions.S(m,"settingsPath",DefaultPath);var app=Load(path);
        object? result=null;
        string operation=AiActions.S(m,"op");
        if(operation=="saveTemplate"){result=AiPromptTemplates.Save(app,m);app.Save(path);}
        else if(operation=="deleteTemplate"){AiPromptTemplates.Delete(app,AiActions.S(m,"id"));app.Save(path);}
        else if(operation is "providerCreate" or "providerClone"){result=app.AddProvider(operation=="providerClone"?AiActions.S(m,"providerId"):"");app.Save(path);}
        else if(operation=="providerDelete"){app.RemoveProvider(AiActions.S(m,"providerId"));app.Save(path);}
        else if(operation=="importProject") {
            string folder=Path.GetFullPath(AiActions.S(m,"project"));using var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=Path.Combine(folder,"project.db"),Mode=SqliteOpenMode.ReadOnly,Pooling=false}.ToString());db.Open();using var command=db.CreateCommand();command.CommandText="SELECT json FROM state WHERE id=1";
            var p=JsonSerializer.Deserialize<AiProject>((string)command.ExecuteScalar()!,AiProject.Json)!;AiActions.ValidateSettings(p);
            if(File.Exists(path))File.Copy(path,path+".backup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"),false);
            app.Import(p);app.LastProject=folder;app.Save(path);
        }else if(AiActions.S(m,"op")=="bindProject") {
            var p=AiProject.Load(AiActions.S(m,"project"));app.Bind(p);p.Save();app.LastProject=p.Directory;app.Save(path);
        }
        Console.WriteLine(JsonSerializer.Serialize(new {path,app.LastProject,config=app.Config(),promptTemplates=app.PromptTemplates,result,credentials=app.Providers.Select(p=>new{p.Id,configured=AiCredentials.Has(p)})},AiProject.Json));return 0;
    }
}
