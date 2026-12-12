using System.IO;
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace ExtractorGui;

internal sealed class AiRow {
    public TextEntry Entry { get; set; } = new(0,"","","","");
    public string Translation { get; set; } = "";
    public string SourceContext { get; set; } = "";
    public string PreviousTranslation { get; set; } = "";
    public string Candidate { get; set; } = "";
    public string Status { get; set; } = "pending";
    public string Note { get; set; } = "";
    public bool ReviewPending { get; set; }
    public bool Locked { get; set; }
    public string Origin { get; set; } = "";
    public string ManualApproval { get; set; } = "";
    public List<string> Issues { get; set; } = [];
}
internal sealed class AiTerm {
    public string Origin { get; set; } = "";
    internal bool IsAiCandidate => Status=="draft"&&(Origin=="ai"||Origin.Length==0&&Note=="AI suggestion");
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Concept { get; set; } = "";
    public string Source { get; set; } = "";
    public string Target { get; set; } = "";
    public string Language { get; set; } = "zh-CN";
    public string Category { get; set; } = "";
    public string Definition { get; set; } = "";
    public string Context { get; set; } = "";
    public string Namespace { get; set; } = "";
    public string Key { get; set; } = "";
    public string PartOfSpeech { get; set; } = "";
    public string Gender { get; set; } = "";
    public string Form { get; set; } = "full";
    public string Status { get; set; } = "preferred";
    public bool Translatable { get; set; } = true;
    public bool Global { get; set; }
    public string Note { get; set; } = "";
    public string Url { get; set; } = "";
    public string Figure { get; set; } = "";
}
internal sealed class AiModelCapability {
    public string Id {get;set;}="";
    public List<string> Efforts {get;set;}=[];
    public bool CanDisable {get;set;}
    public bool Reported {get;set;}
}
internal sealed class AiProvider {
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "OpenAI compatible";
    public string BaseUrl { get; set; } = "https://api.openai.com/v1";
    public string Model { get; set; } = "";
    public int BatchSize { get; set; } = 12;
    public int InputBudget { get; set; } = 12000;
    public int OutputBudget { get; set; } = 4096;
    public string ParameterMode {get;set;}="manual";
    public bool LockBatchSize {get;set;}
    public bool LockInputBudget {get;set;}
    public bool LockOutputBudget {get;set;}
    public int InputGuard {get;set;}=1_000_000;
    public int OutputGuard {get;set;}=65536;
    public int AutoBatchGuard {get;set;}=100;
    public int ContextMargin {get;set;}=512;
    public int ReasoningReserve {get;set;}=512;
    public int ContextOverride {get;set;}
    public int OutputOverride {get;set;}
    public AiModelLimits Limits {get;set;}=new();
    public double InputTokenScale {get;set;}=1;
    public double OutputTokenScale {get;set;}=1;
    public int EffectiveInputBudget {get;set;}
    public int EffectiveContext {get;set;}
    public int EffectiveMargin {get;set;}
    public int RequestsPerMinute { get; set; } = 20;
    public int Retries { get; set; } = 2;
    public decimal InputPrice { get; set; }
    public decimal OutputPrice { get; set; }
    public decimal Budget { get; set; }
    public List<AiModelCapability> ModelCapabilities { get; set; } = [];
    public string ReasoningProtocol { get; set; } = "auto";
    public string ThinkingMode { get; set; } = "default";
    public decimal? CachedInputPrice { get; set; }
    public bool JsonMode { get; set; }
    public bool JsonSchema { get; set; }
    public string OutputMode {get;set;}="legacy";
    public string DetectedOutputMode {get;set;}="";
    public string OutputDetectionKey {get;set;}="";
    public string OutputDetectionTime {get;set;}="";
    public string OutputDetectionNote {get;set;}="";
}
internal sealed class AiLog {
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Time { get; set; } = DateTimeOffset.Now.ToString("O");
    public string Run { get; set; } = "";
    public string Model { get; set; } = "";
    public string Action { get; set; } = "translate";
    public string Status { get; set; } = "";
    public string Detail { get; set; } = "";
    public int Items { get; set; }
    public int OutputLimit { get; set; }
    public long? ReasoningTokens { get; set; }
    public long DurationMs { get; set; }
    public long? CachedInputTokens { get; set; }
    public int RequestedItems { get; set; }
    public string BatchLimit { get; set; } = "";
    public string ThinkingMode { get; set; } = "default";
    public string OutputFormat {get;set;}="";
    public string FinishReason { get; set; } = "";
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public bool Estimated { get; set; }
    public decimal ReservedCost { get; set; }
    public decimal Cost { get; set; }
}
internal sealed class AiProject {
    internal static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy=JsonNamingPolicy.CamelCase,PropertyNameCaseInsensitive=true,WriteIndented=true };
    public int Schema { get; set; } = 1;
    public string Name { get; set; } = "";
    public string SourceLanguage { get; set; } = "en";
    public string TargetLanguage { get; set; } = "zh-CN";
    public string Input { get; set; } = "";
    public string WorkbenchInput { get; set; } = "";
    public long WorkbenchRevision { get; set; }
    public string Fingerprint { get; set; } = "";
    public string Background { get; set; } = "";
    public string Rules { get; set; } = "";
    public string TranslationTemplateId {get;set;}="";
    public string ReviewTemplateId {get;set;}="";
    public string Prompt { get; set; } = "Translate accurately for the game, preserving meaning, tone, numbers and all protected tokens. Apply the supplied project rules and terminology. Return only a JSON object mapping every requested ID to its translation.";
    public string ReviewPrompt { get; set; } = "Review the existing translation for omissions, negation, terminology and tone. Return an improved translation for every requested ID as a JSON object. Keep accurate wording unchanged.";
    public bool Spacing { get; set; }
    public bool ValidateTerminology { get; set; } = true;
    public bool Review { get; set; }
    public List<string> Noise { get; set; } = [];
    public List<string> Whitelist { get; set; } = [];
    public List<AiProvider> Providers { get; set; } = [new()];
    public string ProviderId { get; set; } = "";
    public List<AiTerm> Terms { get; set; } = [];
    public List<AiRow> Rows { get; set; } = [];
    public List<AiLog> Logs { get; set; } = [];
    public string Run { get; set; } = "";
    public string RunState { get; set; } = "idle";
    public int SnapshotVersion { get; set; }
    public int StableBatches { get; set; }
    public int AdaptiveBatchSize { get; set; }
    public string LastMessage { get; set; } = "";
    public string Snapshot { get; set; } = "";
    public List<int> TermsExtracted { get; set; } = [];
    public string TermsExtractionSnapshot { get; set; } = "";
    public AiTermExtraction? TermExtraction { get; set; }
    public List<int> Queue { get; set; } = [];
    public long Revision { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public string Directory { get; set; } = "";
    internal AiProvider Provider => Providers.FirstOrDefault(p=>p.Id==ProviderId)??Providers.First();
    internal static string Hash(string path) { using var s=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(s)); }
    internal static string Digest(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    internal string LegacySettingsHash(AiProvider? provider=null) {var v=provider??Provider;return Digest(JsonSerializer.Serialize(new {Background,Rules,Prompt,ReviewPrompt,Spacing,Review,TargetLanguage,SourceLanguage,Terms,Noise,Whitelist,provider=new {v.Id,v.Name,v.BaseUrl,v.Model,v.BatchSize,v.InputBudget,v.OutputBudget,v.RequestsPerMinute,v.Retries,v.InputPrice,v.OutputPrice,v.Budget,v.JsonMode}},Json));}
    internal string SettingsHash(AiProvider? provider=null) {var v=provider??Provider;string original=Digest(JsonSerializer.Serialize(new {Background,Rules,Prompt,ReviewPrompt,Spacing,Review,TargetLanguage,SourceLanguage,Terms,Noise,Whitelist,provider=new{v.BaseUrl,v.Model,v.JsonMode}},Json));if(v.OutputMode!="legacy")original=Digest(original+"|output="+v.OutputMode);else if(v.JsonMode&&v.JsonSchema)original=Digest(original+"|output=json_schema");return v.ThinkingMode=="default"?original:Digest(original+"|thinking="+v.ThinkingMode+"|protocol="+AiReasoning.Resolve(v));}
    internal bool UpgradeSnapshot() {
        if(SnapshotVersion!=0||Snapshot.Length==0)return false;
        AiProvider original=Provider;
        if(Snapshot!=LegacySettingsHash()) {
            if(!Guid.TryParseExact(Run,"N",out _))return false;
            string file=Path.Combine(Directory,"runs",Run+".json");if(!File.Exists(file))return false;
            try {using var data=JsonDocument.Parse(File.ReadAllText(file));original=data.RootElement.GetProperty("provider").Deserialize<AiProvider>(Json)!;}
            catch(Exception e)when(e is IOException or JsonException or KeyNotFoundException){return false;}
            if(original==null||Snapshot!=LegacySettingsHash(original)||SettingsHash(original)!=SettingsHash())return false;
        }
        Snapshot=SettingsHash();SnapshotVersion=1;
        if(Review)foreach(var row in Rows.Where(r=>Queue.Contains(r.Entry.Id)&&r.Status=="candidate"&&r.Candidate.Length>0)){row.ReviewPending=true;row.Status="review_pending";}
        return true;
    }
    internal void CheckSource() { if(!File.Exists(Input)||Hash(Input)!=Fingerprint)throw new IOException("Source changed. Import the new source as a new project version."); }
    internal static AiProject Create(string folder,string input,string background="",string rules="") {
        folder=Path.GetFullPath(folder);input=Path.GetFullPath(input);
        if(File.Exists(Path.Combine(folder,"project.db")))throw new IOException("Project exists. Open it to continue.");
        string fingerprint=Hash(input);var doc=AiStructuredCsv.Read(input);if(Hash(input)!=fingerprint)throw new IOException("Source changed during import.");
        var p=new AiProject {Directory=folder,Name=Path.GetFileNameWithoutExtension(input),Input=input,Fingerprint=fingerprint,Background=background,Rules=rules,Rows=doc.Entries.Select(e=>new AiRow {Entry=e}).ToList()};
        AiStructuredCsv.AddContext(p);p.ProviderId=p.Provider.Id;
        if(UiLanguage.Current!="en"){p.Prompt=AiAppSettings.ChinesePrompt;p.ReviewPrompt=AiAppSettings.ChineseReviewPrompt;}p.Save();return p;
    }
    private SqliteConnection Connect() {
        System.IO.Directory.CreateDirectory(Directory);
        var c=new SqliteConnection(new SqliteConnectionStringBuilder {DataSource=Path.Combine(Directory,"project.db"),Pooling=false}.ToString());c.Open();
        using var cmd=c.CreateCommand();cmd.CommandText="PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL; CREATE TABLE IF NOT EXISTS state(id INTEGER PRIMARY KEY, json TEXT NOT NULL); CREATE TABLE IF NOT EXISTS history(id INTEGER PRIMARY KEY AUTOINCREMENT, json TEXT NOT NULL);";cmd.ExecuteNonQuery();return c;
    }
    internal void Save(bool history=false,bool clearHistory=false) {
        using var c=Connect();using var tx=c.BeginTransaction();using var cmd=c.CreateCommand();cmd.Transaction=tx;
        if(clearHistory){cmd.CommandText="DELETE FROM history";cmd.ExecuteNonQuery();}
        if(history){cmd.CommandText="INSERT INTO history(json) SELECT json FROM state WHERE id=1; DELETE FROM history WHERE id NOT IN (SELECT id FROM history ORDER BY id DESC LIMIT 20);";cmd.ExecuteNonQuery();}
        Revision++;cmd.CommandText="INSERT INTO state(id,json) VALUES(1,$json) ON CONFLICT(id) DO UPDATE SET json=$json";cmd.Parameters.AddWithValue("$json",JsonSerializer.Serialize(this,Json));cmd.ExecuteNonQuery();tx.Commit();
    }
    internal static AiProject Load(string folder) {
        folder=Path.GetFullPath(folder);if(!File.Exists(Path.Combine(folder,"project.db")))throw new IOException("Choose an AI project folder.");
        var shell=new AiProject {Directory=folder};using var c=shell.Connect();using var cmd=c.CreateCommand();cmd.CommandText="SELECT json FROM state WHERE id=1";
        var p=JsonSerializer.Deserialize<AiProject>((string?)cmd.ExecuteScalar()??"",Json)??throw new IOException("Invalid project.");
        if(p.Schema!=1||p.Providers.Count==0)throw new IOException("Unsupported project schema.");p.Directory=folder;
        bool upgraded=p.UpgradeSnapshot();if(p.RunState=="running"){p.RunState="paused";upgraded=true;}if(upgraded)p.Save();return p;
    }
    internal void Undo() {
        using var c=Connect();using var tx=c.BeginTransaction();using var cmd=c.CreateCommand();cmd.Transaction=tx;cmd.CommandText="SELECT json FROM history ORDER BY id DESC LIMIT 1";
        if(cmd.ExecuteScalar() is not string s)return;
        var old=JsonSerializer.Deserialize<AiProject>(s,Json)!;Rows=old.Rows;Terms=old.Terms;TermsExtracted=old.TermsExtracted;TermsExtractionSnapshot=old.TermsExtractionSnapshot;if(Run==old.Run)Queue=[..old.Queue];
        cmd.CommandText="DELETE FROM history WHERE id=(SELECT MAX(id) FROM history)";cmd.ExecuteNonQuery();tx.Commit();Save();
    }
    internal int UpdateSource(string path) {
        path=Path.GetFullPath(path);string fingerprint=Hash(path);var document=AiStructuredCsv.Read(path);if(Hash(path)!=fingerprint)throw new IOException("Source changed during import.");
        var old=Rows.ToDictionary(r=>(r.Entry.Namespace,r.Entry.Key));int reused=0;
        string versions=Path.Combine(Directory,"versions");System.IO.Directory.CreateDirectory(versions);
        File.WriteAllText(Path.Combine(versions,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..6]+".json"),JsonSerializer.Serialize(this,Json));
        var next=new List<AiRow>();
        foreach(var entry in document.Entries) {
            if(old.TryGetValue((entry.Namespace,entry.Key),out var prior)) {
                if(prior.Entry.SourceHash==entry.SourceHash&&prior.Entry.Original==entry.Original) {
                    var copy=JsonSerializer.Deserialize<AiRow>(JsonSerializer.Serialize(prior,Json),Json)!;copy.Entry=entry;next.Add(copy);if(copy.Status is "accepted" or "blank_intentional" or "keep_original")reused++;continue;
                }
                next.Add(new(){Entry=entry,PreviousTranslation=prior.Translation.Length>0?prior.Translation:prior.Candidate,Note="Source changed",Origin="previous version"});
            }else next.Add(new(){Entry=entry});
        }
        Rows=next;Input=path;AiStructuredCsv.AddContext(this);Fingerprint=fingerprint;Queue=[];TermsExtracted=[];RunState="idle";Run="";Snapshot="";SnapshotVersion=1;AdaptiveBatchSize=0;LastMessage="";WorkbenchInput="";WorkbenchRevision=0;Save(clearHistory:true);return reused;
    }
    internal int Reuse(string path) {
        var updates=new Dictionary<(string,string), (string Text,uint? Hash,string? Source,string Status)>();
        if(Path.GetExtension(path).Equals(".locres",StringComparison.OrdinalIgnoreCase)) {
            foreach(var e in LocresDocument.Read(path).Entries)updates.Add((e.Namespace,e.Key),(e.Text,e.SourceHash,null,e.Text.Length==0?"pending":"accepted"));
        } else {
            var table=CsvTable.Read(path,default);int n=table.OptionalColumn("namespace"),k=table.Column("key","name","名称"),s=table.Column("source","原文"),t=table.Column("translation","译文"),h=table.OptionalColumn("source_hash"),status=table.OptionalColumn("status");
            foreach(var row in table.Rows){string key=row[k],ns=n>=0?row[n]:"";if(n<0&&key.Contains("::")){int at=key.IndexOf("::",StringComparison.Ordinal);ns=key[..at];key=key[(at+2)..];}
                uint? hash=h>=0&&uint.TryParse(row[h],out var v)?v:null;
                if(!updates.TryAdd((ns,key),(row[t],hash,row[s],status>=0?row[status]:row[t].Length==0?"pending":"accepted")))throw new IOException("Duplicate CSV identity.");}
        }
        int count=0;
        foreach(var row in Rows) if(!row.Locked&&updates.TryGetValue((row.Entry.Namespace,row.Entry.Key),out var value)&&(!value.Hash.HasValue||value.Hash==row.Entry.SourceHash)&&(value.Source==null||value.Source==row.Entry.Original)) {
            if(value.Status=="blank_intentional"){row.Translation="";row.Status="blank_intentional";row.Note="Imported intentional blank";count++;continue;}
            if(value.Text.Length==0||value.Text==row.Entry.Original)continue;
            row.Issues=AiQuality.Check(this,row,value.Text);
            row.Candidate=value.Text;row.Status=row.Issues.Count==0?"accepted":"review";if(row.Status=="accepted")row.Translation=value.Text;row.Origin=Path.GetFileName(path);count++;
        }
        Save(true);return count;
    }
}
internal static class AiCredentials {
    private static string PathFor(AiProvider provider) {
        string id=provider.Id;
        if(!Guid.TryParseExact(id,"N",out _))throw new IOException("Invalid provider ID.");
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UE4TextWorkbench","ai-credentials",id+"-"+AiProject.Digest(AiRunner.Endpoint(provider).AbsoluteUri)[..16]+".bin");
    }
    internal static void Set(AiProvider provider,string key) {string path=PathFor(provider);key=key.Trim();AiStructuredOutput.Reset(provider);provider.Limits=new();provider.InputTokenScale=1;provider.OutputTokenScale=1;if(key.Contains('\r')||key.Contains('\n'))throw new IOException("Invalid API key format.");if(key.Length==0){if(File.Exists(path))File.Delete(path);return;}Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.WriteAllBytes(path,ProtectedData.Protect(Encoding.UTF8.GetBytes(key),null,DataProtectionScope.CurrentUser));}
    internal static string Get(AiProvider provider) {string path=PathFor(provider);return File.Exists(path)?Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser)):"";}
    internal static void Delete(AiProvider provider) {
        string directory=Path.GetDirectoryName(PathFor(provider))!;
        if(Directory.Exists(directory))foreach(string file in Directory.GetFiles(directory,provider.Id+"-*.bin"))File.Delete(file);
    }
    internal static bool Has(AiProvider provider)=>File.Exists(PathFor(provider));
}
