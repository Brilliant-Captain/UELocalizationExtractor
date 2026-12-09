using System.IO;
using System.Text.Json;
namespace ExtractorGui;
internal sealed record TextChangePlan(TextWorkbench Owner,long Revision,List<TextEntry> Rows,int Changed,int Removed,int Matched,int HashSkipped,HashSet<int>? Differences,string Source,string Operation) {
    internal string Id {get;}=Guid.NewGuid().ToString("N");
    internal object Preview()=>new{id=Id,revision=Revision,operation=Operation,source=Source,changed=Changed,removed=Removed,matched=Matched,hashSkipped=HashSkipped,differences=Differences?.Count??0,remaining=Rows.Count};
}
internal sealed partial class TextWorkbench {
    internal void ApplyPlan(TextChangePlan plan) {
        if(!ReferenceEquals(plan.Owner,this)||plan.Revision!=Revision)throw new IOException(UiLanguage.Pick("词表已变化，请重新预览。","The document changed. Preview again."));
        Commit(plan.Rows,plan.Differences,plan.Differences!=null?plan.Source:null);
    }
    internal TextChangePlan PlanKeepDifferences() {
        RequireLocres();
        if(_differenceIds.Count==0)throw new IOException(UiLanguage.Pick("尚无实际生效的差异覆盖记录。","No effective difference overwrite is available."));
        var rows=Entries.Where(e=>_differenceIds.Contains(e.Id)).ToList();
        return new(this,Revision,rows,0,Entries.Count-rows.Count,rows.Count,0,null,_differenceSource,"keepDifferences");
    }
    internal TextChangePlan PlanFilter(string path,int limit=0,string column="auto") {
        RequireLocres();if(limit<0||limit>1_000_000)throw new IOException("Deletion limit must be between 0 and 1000000.");
        if(column is not ("auto" or "source" or "translation"))throw new IOException("Invalid filter text column.");
        if(!File.Exists(path)||new FileInfo(path).Length>256L*1024*1024)throw new IOException("Choose a filter file up to 256 MiB.");
        var list=new HashSet<(string Namespace,string Key,string Text)>();
        switch(Path.GetExtension(path).ToLowerInvariant()) {
            case ".locres":foreach(var e in LocresDocument.Read(path).Entries)list.Add((e.Namespace,e.Key,e.Text));break;
            case ".json":
                using(var json=JsonDocument.Parse(File.ReadAllText(path))) {
                    var rows=json.RootElement.GetProperty("entries");if(rows.GetArrayLength()>1_000_000)throw new IOException("Too many filter entries.");
                    foreach(var e in rows.EnumerateArray())list.Add((e.GetProperty("namespace").GetString()??throw new IOException("Missing namespace."),e.GetProperty("key").GetString()??throw new IOException("Missing key."),e.GetProperty("text").GetString()??throw new IOException("Missing text.")));
                }break;
            case ".csv":
                var csv=CsvTable.Read(path,CancellationToken.None);int key=csv.Column("key","name","名称"),ns=csv.OptionalColumn("namespace","命名空间");
                int value=column switch {"source"=>csv.Column("source","SourceString","原文"),"translation"=>csv.Column("translation","TranslationString","译文"),_=>csv.Column("text","Text value","value","文本值","source","SourceString","translation")};
                var names=Entries.GroupBy(e=>e.Namespace.Length==0?e.Key:e.Namespace+"::"+e.Key).ToDictionary(g=>g.Key,g=>g.ToArray(),StringComparer.Ordinal);
                foreach(var row in csv.Rows) {
                    if(ns>=0)list.Add((row[ns],row[key],row[value]));
                    else if(names.TryGetValue(row[key],out var found)) {
                        if(found.Length!=1)throw new IOException("Ambiguous filter name. Use namespace and key columns.");
                        list.Add((found[0].Namespace,found[0].Key,row[value]));
                    }
                }break;
            default:throw new IOException("Choose a Locres, JSON or CSV filter list.");
        }
        var matches=Entries.Where(e=>list.Contains((e.Namespace,e.Key,e.Text))).ToList();
        var remove=matches.Take(limit==0?int.MaxValue:limit).Select(e=>e.Id).ToHashSet();
        return new(this,Revision,Entries.Where(e=>!remove.Contains(e.Id)).ToList(),0,remove.Count,matches.Count,0,null,Path.GetFullPath(path),"filterDelete");
    }
}
