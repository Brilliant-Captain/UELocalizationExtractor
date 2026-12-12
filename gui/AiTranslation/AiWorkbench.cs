using System.IO;
namespace ExtractorGui;
internal sealed partial class TextWorkbench {
    internal int ApplyAi(AiProject project) {
        if(!IsLocres||Input!=project.WorkbenchInput||Revision!=project.WorkbenchRevision)throw new IOException("Workbench changed since the AI snapshot. Reopen the source or export the AI result separately.");
        var lookup=project.Rows.ToDictionary(r=>(r.Entry.Namespace,r.Entry.Key));var next=new List<TextEntry>();var ids=new HashSet<int>();
        foreach(var e in Entries) {
            if(!lookup.TryGetValue((e.Namespace,e.Key),out var r)||r.Status is not ("accepted" or "blank_intentional")){next.Add(e);continue;}
            if(e.Text!=r.Entry.Original||e.SourceHash!=r.Entry.SourceHash||e.NamespaceHash!=r.Entry.NamespaceHash||e.KeyHash!=r.Entry.KeyHash)throw new IOException("AI source snapshot differs from workbench.");
            string text=r.Status=="blank_intentional"?"":r.Translation;
            var issues=AiQuality.Check(r.Entry.Original,text,project.Terms,r,project.TargetLanguage);
            if(r.Status=="accepted"&&issues.Count>0&&!AiQuality.Approved(r,text,issues))throw new IOException("Resolve AI validation issues first.");
            if(text!=e.Text){next.Add(e with {Text=text,Mark="text"});ids.Add(e.Id);}else next.Add(e);
        }
        Commit(next,ids,"AI translation");return ids.Count;
    }
}
