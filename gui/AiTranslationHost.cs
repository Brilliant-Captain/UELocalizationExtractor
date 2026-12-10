using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32;
namespace ExtractorGui;
public partial class MainWindow {
    private AiProject? _aiProject;
    private CancellationTokenSource? _aiCancel;
    private bool _aiActive;
    private string _aiSearch="",_aiFilter="";
    private int _aiPage;
    private AiAppSettings? _aiApp;
    private string AiSettingsPath=>_smoke?_args[2]+".ai-settings.json":AiAppSettings.DefaultPath;
    private void EnsureAiSettings() {
        if(_aiApp!=null)return;_aiApp=AiAppSettings.Load(AiSettingsPath);
        if(_aiProject==null&&File.Exists(Path.Combine(_aiApp.LastProject,"project.db"))){_aiProject=AiProject.Load(_aiApp.LastProject);_aiApp.Bind(_aiProject);}
    }
    private void BindAiProject(bool fresh=false) {
        EnsureAiSettings();var p=_aiProject!;
        if(!_aiApp!.Providers.Any(v=>v.Model.Length>0)&&p.Providers.Any(v=>v.Model.Length>0))_aiApp.Import(p);
        _aiApp.Bind(p,fresh);_aiApp.LastProject=p.Directory;_aiApp.Save(AiSettingsPath);p.Save();
    }
    private void SendAi() {
        EnsureAiSettings();
        if(_aiProject==null){var config=_aiApp!.Config();Send(new {type="aiState",project=(object?)null,config,busy=_aiActive,hasKey=AiCredentials.Has(config.Provider),counts=new Dictionary<string,int>()});return;}
        var p=_aiProject;var rows=AiActions.FilterRows(p,_aiSearch,_aiFilter).ToList();int page=Math.Clamp(_aiPage,0,Math.Max(0,(rows.Count-1)/100));
        var view=new {directory=p.Directory,p.Schema,p.Name,p.SourceLanguage,p.TargetLanguage,p.Input,p.Background,p.Rules,p.Prompt,p.ReviewPrompt,p.Spacing,p.Review,p.Noise,p.Whitelist,p.Providers,p.ProviderId,p.Terms,p.Run,p.RunState,p.Snapshot,p.Revision,p.AdaptiveBatchSize,p.LastMessage,p.WorkbenchInput,p.WorkbenchRevision,queueCount=p.Queue.Count,rows=rows.Skip(page*100).Take(100),logs=p.Logs.TakeLast(100).Reverse()};
        Send(new {type="aiState",project=view,busy=_aiActive,total=p.Rows.Count,matched=rows.Count,page,search=_aiSearch,filter=_aiFilter,counts=p.Rows.GroupBy(r=>r.Status).ToDictionary(g=>g.Key,g=>g.Count()),hasKey=AiCredentials.Has(p.Provider),cost=p.Logs.Sum(l=>l.Cost)});
    }
    private async Task HandleAi(JsonElement m) {
        string op=AiActions.S(m,"op");
        try {
            EnsureAiSettings();
            if(op=="credential"){var provider=_aiApp!.Providers.FirstOrDefault(v=>v.Id==AiActions.S(m,"providerId"));string value=provider!=null&&provider.BaseUrl.TrimEnd('/')==AiActions.S(m,"baseUrl").TrimEnd('/')?AiCredentials.Get(provider):"";Send(new{type="aiCredential",providerId=AiActions.S(m,"providerId"),baseUrl=AiActions.S(m,"baseUrl"),value});return;}
            if(op=="query"){_aiSearch=AiActions.S(m,"search");_aiFilter=AiActions.S(m,"filter");_aiPage=AiActions.N(m,"page");SendAi();return;}
            if(op=="pause"){_aiCancel?.Cancel();return;}
            if(_aiActive)throw new IOException("Pause the AI task before changing project data.");
            if(op=="pick") {
                string field=AiActions.S(m,"field"),path="";
                if(field is "project" or "open"){var dialog=new OpenFolderDialog {Title=UiLanguage.Pick("选择 AI 项目文件夹","Choose AI project folder")};if(dialog.ShowDialog(this)==true)path=dialog.FolderName;}
                else {var dialog=new OpenFileDialog {CheckFileExists=true,Filter=field is "input" or "sourceUpdate"?"LOCRES (*.locres)|*.locres":field=="reuse"?"Locres / CSV (*.locres;*.csv)|*.locres;*.csv":field=="terms"?"Glossary (*.json;*.csv;*.md;*.txt)|*.json;*.csv;*.md;*.txt":"Text (*.txt;*.md)|*.txt;*.md"};if(dialog.ShowDialog(this)==true)path=dialog.FileName;}
                if(path.Length>0){if(field=="open"){_aiProject=AiProject.Load(path);BindAiProject();SendAi();}else Send(new {type="aiPicked",field,path,text=field is "background" or "rules"?AiActions.ReadContext(path):""});}return;
            }
            if(op=="create"){_aiProject=AiProject.Create(AiActions.S(m,"project"),AiActions.S(m,"input"),AiActions.S(m,"background"),AiActions.S(m,"rules"));BindAiProject(true);_aiPage=0;SendAi();return;}
            if(op=="open"){_aiProject=AiProject.Load(AiActions.S(m,"path"));BindAiProject();SendAi();return;}
            if(op=="fromWorkbench") {
                var doc=_workbench??throw new IOException("Open a source locres in the text workbench first.");
                if(_running||!doc.IsLocres||_textDraftDirty)throw new IOException("Finish the current workbench edit first.");
                var ids=m.TryGetProperty("ids",out var list)?list.EnumerateArray().Select(v=>v.GetInt32()).ToHashSet():new HashSet<int>();
                var entries=(ids.Count>0?doc.Entries.Where(e=>ids.Contains(e.Id)):doc.Filter(_textQuery)).Select(e=>e with{Text=e.Text}).ToList();
                if(entries.Count==0)throw new IOException("No source entries selected.");
                var dialog=new OpenFolderDialog{Title=UiLanguage.Pick("选择 AI 项目保存位置","Choose AI project location")};if(dialog.ShowDialog(this)!=true)return;
                string folder=Path.Combine(dialog.FolderName,"AI-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..6]);Directory.CreateDirectory(folder);
                string source=Path.Combine(folder,"source.locres");LocresDocument.Read(doc.Input).Write(source,entries);
                _aiProject=AiProject.Create(folder,source);_aiProject.Name=Path.GetFileNameWithoutExtension(doc.Input);_aiProject.WorkbenchInput=doc.Input;_aiProject.WorkbenchRevision=doc.Revision;BindAiProject(true);Send(new{type="aiOpened"});SendAi();return;
            }
            if(op=="settings") {
                var config=m.GetProperty("config").Deserialize<AiProject>(AiProject.Json)??throw new IOException("Invalid settings.");AiActions.ValidateSettings(config);
                if(_aiProject!=null&&!AiActions.B(m,"globalOnly"))AiActions.Apply(_aiProject,m);
                else if(m.TryGetProperty("apiKey",out var key)&&AiActions.B(m,"apiKeyChanged"))AiCredentials.Set(config.Provider,key.GetString()??"");
                _aiApp!.Import(config);if(_aiProject!=null&&AiActions.B(m,"globalOnly")){_aiApp.Bind(_aiProject);_aiProject.Save();}_aiApp.Save(AiSettingsPath);Send(new{type="aiResult",op,result=new{success=true}});SendAi();return;
            }
            if(_aiProject==null&&(op=="test"||op=="models")) {
                var config=_aiApp!.Config();config.Directory=Path.Combine(Path.GetDirectoryName(AiSettingsPath)!,"connection-tests");_aiActive=true;_aiCancel=new();SendAi();
                try{using var runner=new AiRunner(config);if(op=="models"){var names=await runner.Models(_aiCancel.Token);_aiApp!.Import(config);_aiApp.Save(AiSettingsPath);Send(new{type="aiResult",op,result=names});}else{await runner.Test(_aiCancel.Token);Send(new{type="aiResult",op,result="Connection succeeded"});}}
                finally{_aiActive=false;_aiCancel.Dispose();_aiCancel=null;SendAi();}return;
            }
            var p=_aiProject??throw new IOException("Create or open an AI project first.");
            if(op=="select"){var ids=AiActions.Apply(p,m);Send(new{type="aiSelection",ids,revision=p.Revision,project=p.Directory,search=AiActions.S(m,"search"),filter=AiActions.S(m,"filter")});return;}
            if(op=="run"||op=="models"||op=="test"||op=="extractTerms") {
                _aiActive=true;_aiCancel=new();SendAi();
                try {using var runner=new AiRunner(p,SendAi);
                    if(op=="run")await runner.Run(AiActions.N(m,"limit"),AiActions.S(m,"scope"),AiActions.B(m,"resume"),_aiCancel.Token);
                    else if(op=="models"){var names=await runner.Models(_aiCancel.Token);p.Save();_aiApp!.Import(p);_aiApp.Save(AiSettingsPath);Send(new {type="aiResult",op,result=names});}
                    else if(op=="test"){await runner.Test(_aiCancel.Token);Send(new {type="aiResult",op,result="Connection succeeded"});}
                    else await runner.ExtractTerms(_aiCancel.Token);
                }finally{_aiActive=false;_aiCancel.Dispose();_aiCancel=null;SendAi();}return;
            }
            if(op=="requestLog") {string id=AiActions.S(m,"id");if(!p.Logs.Any(l=>l.Id==id))throw new IOException("Unknown request.");Send(new{type="aiResult",op="preview",result=File.ReadAllText(Path.Combine(p.Directory,"requests",id+".json"))+(File.Exists(Path.Combine(p.Directory,"requests",id+".response.json"))?"\n\n"+File.ReadAllText(Path.Combine(p.Directory,"requests",id+".response.json")):"")});return;}
            if(op=="applyWorkbench") {if(_running||_textDraftDirty)throw new IOException("Finish the workbench edit first.");int count=(_workbench??throw new IOException("Open the source workbench first.")).ApplyAi(p);SendTextView();Send(new{type="textOpened"});Send(new{type="textNotice",text="AI: "+count});return;}
            if(op=="preview"){Send(new {type="aiResult",op,result=new AiRunner(p).Preview(p.Rows.Where(r=>r.Status=="pending").Take(3).ToList())});return;}
            if(op=="toWorkbench"||op=="toMod") {
                if(_running||_workbench?.Dirty==true||_textDraftDirty)throw new IOException("Save the current text workbench before opening the AI output.");
                string output=AiExport.Run(p,AiActions.B(m,"draft"));string file=Directory.GetFiles(output,"*.locres").Single();
                if(op=="toWorkbench"){_workbench=TextWorkbench.Open(file);_textQuery=new();Send(new{type="textOpened"});SendTextView();}else Send(new{type="aiModFile",path=file});return;
            }
            var result=AiActions.Apply(p,m);Send(new {type="aiResult",op,result});SendAi();
        }catch(Exception e){Send(new {type="aiError",text=e.Message});SendAi();}
    }
}
