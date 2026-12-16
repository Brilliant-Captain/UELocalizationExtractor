using System.IO;
using System.Text.Json;
namespace ExtractorGui;
internal static class AiActions {
    internal static string S(JsonElement m,string key,string fallback="")=>m.TryGetProperty(key,out var v)?v.GetString()??fallback:fallback;
    internal static bool B(JsonElement m,string key)=>m.TryGetProperty(key,out var v)&&v.GetBoolean();
    internal static int N(JsonElement m,string key,int fallback=0)=>m.TryGetProperty(key,out var v)?v.GetInt32():fallback;
    internal static string ReadContext(string path) {if(new FileInfo(path).Length>1024*1024)throw new IOException("Context file exceeds 1 MiB.");return File.ReadAllText(path);}
    internal static void ValidateSettings(AiProject c) {
                if(string.IsNullOrWhiteSpace(c.TargetLanguage)||c.TargetLanguage.Length>80||c.Providers.Count==0||c.Providers.Count>30||c.Providers.Any(v=>!Guid.TryParseExact(v.Id,"N",out _))||c.Providers.Select(v=>v.Id).Distinct().Count()!=c.Providers.Count||c.Background.Length+c.Rules.Length+c.Prompt.Length+c.ReviewPrompt.Length>2_000_000||c.Noise.Count+c.Whitelist.Count>5000)throw new IOException("Invalid project settings.");
                foreach(var provider in c.Providers){AiRunner.Endpoint(provider);AiRunner.ValidateProvider(provider);}
    }
    internal static object Apply(AiProject p,JsonElement m,Action<int,int>? progress=null) {
        string op=S(m,"op");
        if(m.TryGetProperty("revision",out var rev)&&rev.GetInt64()!=p.Revision)throw new IOException("Project changed. Refresh before applying this edit.");
        switch(op) {
            case "settings":
                var c=m.GetProperty("config").Deserialize<AiProject>(AiProject.Json)??throw new IOException("Invalid settings.");
                ValidateSettings(c);
                if(c.Provider.BatchSize!=p.Provider.BatchSize||c.Provider.OutputBudget!=p.Provider.OutputBudget){p.AdaptiveBatchSize=0;p.StableBatches=0;}
                p.Name=c.Name;p.SourceLanguage=c.SourceLanguage;p.TargetLanguage=c.TargetLanguage;p.Background=c.Background;p.Rules=c.Rules;p.Prompt=c.Prompt;p.ReviewPrompt=c.ReviewPrompt;p.TranslationTemplateId=c.TranslationTemplateId;p.ReviewTemplateId=c.ReviewTemplateId;p.Spacing=c.Spacing;p.Review=c.Review;p.ValidateTerminology=c.ValidateTerminology;p.Noise=c.Noise;p.Whitelist=c.Whitelist;p.Providers=c.Providers;p.ProviderId=c.ProviderId;
                if(m.TryGetProperty("apiKey",out var apiKey)&&apiKey.GetString() is string key&&(key.Length>0||B(m,"apiKeyChanged")))AiCredentials.Set(p.Provider,key);
                p.Save();break;
            case "select":return FilterRows(p,S(m,"search"),S(m,"filter")).Select(r=>r.Entry.Id).ToArray();
            case "bulk":
                if(!m.TryGetProperty("revision",out _))throw new IOException("Refresh the selection before applying changes.");
                if(S(m,"project")!=p.Directory)throw new IOException("Selection belongs to a different project.");
                string bulkAction=S(m,"action");if(bulkAction is not ("blank" or "keep" or "pending"))throw new IOException("Unknown entry action.");
                var selected=m.GetProperty("ids").EnumerateArray().Select(x=>x.GetInt32()).ToHashSet();if(selected.Count==0)throw new IOException("Select entries first.");
                var targets=p.Rows.Where(r=>selected.Contains(r.Entry.Id)).ToList();if(targets.Count!=selected.Count)throw new IOException("Selection changed. Refresh before applying.");
                foreach(var r in targets){r.ReviewPending=false;r.Issues=[];
                    if(bulkAction=="blank"){r.Status="blank_intentional";r.Translation="";r.Candidate="";r.Note="Manual intentional blank";r.Locked=true;}
                    else if(bulkAction=="keep"){r.Status="keep_original";r.Translation=r.Entry.Original;r.Candidate="";r.Note="";r.Locked=true;}
                    else{r.Status="pending";r.Locked=false;r.Note="";}
                }
                if(bulkAction=="pending"&&p.RunState=="paused")p.Queue=p.Queue.Concat(selected).Distinct().ToList();
                p.Save(true);return "Updated entries: "+targets.Count;
            case "row":
                var row=p.Rows.Single(r=>r.Entry.Id==N(m,"id"));string action=S(m,"action");
                if(action is "edit" or "blank" or "keep" or "pending"){row.ReviewPending=false;row.ManualApproval="";}
                if(action=="edit"){string text=S(m,"text");var issues=AiQuality.Check(p,row,text);row.Candidate=text;row.Issues=issues;row.Status=issues.Count==0?"accepted":"review";if(row.Status=="accepted")row.Translation=text;row.Locked=true;row.Origin="manual";}
                else if(action=="blank"){row.Status="blank_intentional";row.Translation="";row.Candidate="";row.Note="Manual intentional blank";row.Issues=[];row.Locked=true;}
                else if(action=="keep"){row.Status="keep_original";row.Translation=row.Entry.Original;row.Candidate="";row.Note="";row.Issues=[];row.Locked=true;}
                else if(action=="unlock")row.Locked=false;
                else if(action=="pending"){row.Status="pending";row.Locked=false;row.Issues=[];if(p.RunState=="paused"&&!p.Queue.Contains(row.Entry.Id))p.Queue.Add(row.Entry.Id);}
                else if(action=="accept") {
                    string text=S(m,"text",row.Candidate.Length>0?row.Candidate:row.Translation);
                    var issues=AiQuality.Check(p,row,text);
                    if(issues.Any(i=>i is "Empty translation" or "Embedded NUL"))throw new IOException("Enter a nonempty translation without NUL characters, or choose Leave blank.");
                    if(issues.Count>0&&!B(m,"confirm"))return new{needsConfirmation=true,id=row.Entry.Id,text,issues,revision=p.Revision};
                    row.Candidate=text;row.Translation=text;row.Status="accepted";row.Locked=true;row.Origin="manual";row.ReviewPending=false;row.Issues=issues;
                    row.ManualApproval=issues.Count>0?AiQuality.Approval(row,text,issues):"";
                    p.Save(true);return "Translation accepted and locked";
                }
                else throw new IOException("Unknown entry action.");p.Save(true);break;
            case "validation":
                if(S(m,"project")!=p.Directory||!m.TryGetProperty("revision",out _))throw new IOException("Project changed. Refresh before applying this edit.");
                p.ValidateTerminology=m.GetProperty("enabled").GetBoolean();p.Save();return "Terminology validation saved";
            case "accept":
                var candidates=p.Rows.Where(r=>!r.Locked&&!r.ReviewPending&&(r.Status=="candidate"||r.Status=="review"&&r.Candidate.Length>0&&AiQuality.CanRevalidate(r))).ToList();progress?.Invoke(0,candidates.Count);
                for(int i=0;i<candidates.Count;i++){Accept(p,candidates[i]);progress?.Invoke(i+1,candidates.Count);}p.Save(true);
                return $"Accepted translations: {candidates.Count(r=>r.Status=="accepted")}; remaining review: {p.Rows.Count(r=>r.Status=="review")}";
            case "term":
                var term=m.GetProperty("term").Deserialize<AiTerm>(AiProject.Json)??throw new IOException("Invalid term.");
                if(term.Source.Length==0||term.Source.Length>1000||term.Target.Length>1000||!new[]{"preferred","admitted","not_recommended","deprecated","draft"}.Contains(term.Status))throw new IOException("Invalid term text or status.");
                term.Origin="manual";p.Terms.RemoveAll(t=>t.Id==term.Id);p.Terms.Add(term);p.Save(true);break;
            case "deleteTerm":p.Terms.RemoveAll(t=>t.Id==S(m,"id"));p.Save(true);break;
            case "deleteTerms":
                var selectedTerms=SelectTerms(p,m,true);
                var termIds=selectedTerms.Select(t=>t.Id).ToHashSet();p.Terms.RemoveAll(t=>termIds.Contains(t.Id));p.Save(true);return "Deleted terms: "+selectedTerms.Count;
            case "setTermStatus":
                string termStatus=S(m,"status");
                if(termStatus is not ("preferred" or "admitted" or "not_recommended" or "deprecated" or "draft"))throw new IOException("Invalid term text or status.");
                var changedTerms=SelectTerms(p,m,true).Where(t=>t.Status!=termStatus).ToList();
                if(changedTerms.Count>0){foreach(var t in changedTerms)t.Status=termStatus;p.Save(true);}
                return "Updated term statuses: "+changedTerms.Count;
            case "exportTerms":return AiExport.WriteTerms(p,SelectTerms(p,m,false),S(m,"path"),B(m,"overwrite"));
            case "importTerms":return AiExport.ReadTerms(S(m,"path"),p.TargetLanguage);
            case "adoptTerms":
                var terms=m.GetProperty("terms").Deserialize<List<AiTerm>>(AiProject.Json)??[];
                if(terms.Count>50000||terms.Any(t=>t.Source.Length==0||t.Source.Length>1000||t.Target.Length>1000))throw new IOException("Invalid glossary.");
                foreach(var t in terms){
                    var existing=p.Terms.FirstOrDefault(a=>a.Source.Equals(t.Source,StringComparison.OrdinalIgnoreCase)&&a.Target==t.Target&&a.Namespace==t.Namespace&&a.Key==t.Key&&a.Language==t.Language);
                    if(existing!=null){if(existing.IsAiCandidate)existing.Origin="imported";continue;}
                    t.Id=Guid.NewGuid().ToString("N");t.Origin="imported";p.Terms.Add(t);
                }p.Save(true);break;
            case "updateSource":return p.UpdateSource(S(m,"path"));
            case "reuse":return p.Reuse(S(m,"path"));
            case "undo":p.Undo();break;
            case "export":return AiExport.Run(p,B(m,"draft"));
            case "saveGlobal":
                string global=GlobalPath();Directory.CreateDirectory(Path.GetDirectoryName(global)!);string tmp=global+".tmp";var shared=File.Exists(global)?AiExport.ReadTerms(global,p.TargetLanguage):new List<AiTerm>();
                foreach(var sharedTerm in p.Terms.Where(t=>t.Global)){shared.RemoveAll(t=>t.Id==sharedTerm.Id||t.Source==sharedTerm.Source&&t.Target==sharedTerm.Target&&t.Language==sharedTerm.Language&&t.Namespace==sharedTerm.Namespace&&t.Key==sharedTerm.Key);shared.Add(sharedTerm);}
                File.WriteAllText(tmp,JsonSerializer.Serialize(shared,AiProject.Json));File.Move(tmp,global,true);break;
            case "loadGlobal":return File.Exists(GlobalPath())?AiExport.ReadTerms(GlobalPath(),p.TargetLanguage):new List<AiTerm>();
            default:throw new IOException("Unknown AI operation.");
        }
        return new {success=true};
    }
    internal static IEnumerable<AiRow> FilterRows(AiProject p,string search,string filter)=>p.Rows.Where(r=>(filter.Length==0||r.Status==filter)&&(search.Length==0||(r.Entry.Namespace+"\n"+r.Entry.Key+"\n"+r.Entry.Original+"\n"+r.Translation).Contains(search,StringComparison.OrdinalIgnoreCase)));
    internal static List<AiTerm> SelectTerms(AiProject p,JsonElement m,bool requireSelection) {
        if(!m.TryGetProperty("revision",out var revision)||revision.GetInt64()!=p.Revision||S(m,"project")!=p.Directory)throw new IOException("Glossary changed. Refresh the selection before applying changes.");
        if(!m.TryGetProperty("ids",out var ids)){if(requireSelection)throw new IOException("Select terms first.");return p.Terms.ToList();}
        var selected=ids.EnumerateArray().Select(v=>v.GetString()??"").ToHashSet();if(selected.Count==0)throw new IOException("Select terms first.");
        var terms=p.Terms.Where(t=>selected.Contains(t.Id)).ToList();if(terms.Count!=selected.Count)throw new IOException("Glossary changed. Refresh the selection before applying changes.");return terms;
    }
    private static string GlobalPath()=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UE4TextWorkbench","ai","global-terms.json");
    private static void Accept(AiProject p,AiRow r) {if(r.Locked)return;if(r.ReviewPending)throw new IOException("AI review is still pending.");r.Issues=AiQuality.Check(p,r,r.Candidate);if(r.Issues.Count>0){r.Status="review";return;}r.Translation=r.Candidate;r.Status="accepted";}
    internal static int Cli(string[] args) {
        if(args.Length!=2)throw new ArgumentException("Usage: --ai-translation SETTINGS.json");
        using var doc=JsonDocument.Parse(File.ReadAllText(args[1]));var m=doc.RootElement;string folder=S(m,"project");
        var p=File.Exists(Path.Combine(folder,"project.db"))?AiProject.Load(folder):AiProject.Create(folder,S(m,"input"),S(m,"background"),S(m,"rules"));
        var results=new List<object>();if(m.TryGetProperty("commands",out var commands))foreach(var cmd in commands.EnumerateArray()) {
            string op=S(cmd,"op");if(op=="run")new AiRunner(p).Run(N(cmd,"limit"),S(cmd,"scope"),B(cmd,"resume"),default).GetAwaiter().GetResult();
            else if(op=="limits"){using var runner=new AiRunner(p);runner.RefreshParameters(default,true).GetAwaiter().GetResult();results.Add(p.Provider.Limits);}
            else if(op=="models"){using var runner=new AiRunner(p);results.Add(runner.Models(default).GetAwaiter().GetResult());p.Save();}
            else if(op=="extractTerms"){using var runner=new AiRunner(p);results.Add(runner.ExtractTerms(default,B(cmd,"restart"),B(cmd,"resume")).GetAwaiter().GetResult());}
            else if(op=="preview"){var ids=cmd.TryGetProperty("ids",out var selection)?selection.EnumerateArray().Select(x=>x.GetInt32()).ToHashSet():null;using var runner=new AiRunner(p);results.Add(runner.Preview(ids==null?p.Rows.Take(3).ToList():p.Rows.Where(r=>ids.Contains(r.Entry.Id)).ToList()));}else results.Add(Apply(p,cmd));
        }
        Console.WriteLine(JsonSerializer.Serialize(new{project=p,results,usage=AiUsage.Summarize(p.Logs),runUsage=AiUsage.Summarize(p.Logs.Where(l=>l.Run==p.Run))},AiProject.Json));return 0;
    }
}
