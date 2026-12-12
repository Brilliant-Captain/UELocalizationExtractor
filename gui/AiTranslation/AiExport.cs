using System.IO;
using System.Text;
using System.Text.Json;

namespace ExtractorGui;
internal static class AiExport {
    internal static string WriteTerms(AiProject p,List<AiTerm> terms,string path,bool overwrite=false) {
        path=Path.GetFullPath(path);string extension=Path.GetExtension(path).ToLowerInvariant();
        if(extension is not (".json" or ".csv"))throw new IOException("Choose a JSON or CSV glossary file.");
        if(path.Equals(Path.GetFullPath(p.Input),StringComparison.OrdinalIgnoreCase))throw new IOException("Choose a glossary path different from the source file.");
        if(terms.Count>50000)throw new IOException("Invalid glossary.");
        string content;
        if(extension==".json")content=JsonSerializer.Serialize(terms,AiProject.Json);
        else {
            static string Cell(string value)=>"\""+value.Replace("\"","\"\"")+"\"";
            var columns=JsonSerializer.SerializeToElement(new AiTerm(),AiProject.Json).EnumerateObject().Select(v=>v.Name).ToArray();
            var csv=new StringBuilder(string.Join(",",columns)+"\r\n");
            foreach(var term in terms){var row=JsonSerializer.SerializeToElement(term,AiProject.Json);csv.Append(string.Join(",",columns.Select(name=>Cell(row.GetProperty(name).ValueKind==JsonValueKind.String?row.GetProperty(name).GetString()??"":row.GetProperty(name).GetRawText())))).Append("\r\n");}
            content=csv.ToString();
        }
        if(Encoding.UTF8.GetByteCount(content)>8_000_000)throw new IOException("Glossary exceeds 8 MiB.");
        string folder=Path.GetDirectoryName(path)!;Directory.CreateDirectory(folder);string temp=Path.Combine(folder,".glossary-"+Guid.NewGuid().ToString("N")+".tmp");
        try{File.WriteAllText(temp,content,new UTF8Encoding(extension==".csv"));File.Move(temp,path,overwrite);}
        finally{if(File.Exists(temp))File.Delete(temp);}
        return path;
    }
    internal static string Run(AiProject p,bool draft=false) {
        p.CheckSource();
        foreach(var r in p.Rows.Where(r=>r.Status=="accepted")){var issues=AiQuality.Check(r.Entry.Original,r.Translation,p.Terms,r,p.TargetLanguage);if(issues.Count>0&&!AiQuality.Approved(r,r.Translation,issues))throw new IOException("Resolve validation issues before export: "+r.Entry.Key+" / "+string.Join(", ",issues));}
        if(!draft&&p.Rows.Any(r=>r.Status is not ("accepted" or "blank_intentional" or "keep_original")))throw new IOException("Unresolved entries remain. Review them or export a draft snapshot.");
        string id=DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..6];string parent=Path.Combine(p.Directory,"exports"),stage=Path.Combine(parent,".tmp-"+id),output=Path.Combine(parent,(draft?"draft-":"")+id);Directory.CreateDirectory(stage);
        try {
            var doc=AiStructuredCsv.Read(p.Input);var entries=p.Rows.Select(r=>r.Entry with {Text=r.Status=="blank_intentional"?"":r.Status=="accepted"?r.Translation:r.Entry.Original}).ToList();
            if(!AiStructuredCsv.IsSource(p.Input)){
            string file=Path.Combine(stage,"Game."+string.Concat(p.TargetLanguage.Where(c=>char.IsAsciiLetterOrDigit(c)||c=='-'))+".locres");doc.Write(file,entries);var back=LocresDocument.Read(file).Entries.ToDictionary(e=>(e.Namespace,e.Key));
            if(back.Count!=entries.Count||entries.Any(e=>!back.TryGetValue((e.Namespace,e.Key),out var a)||a.Text!=e.Text||a.SourceHash!=e.SourceHash||a.NamespaceHash!=e.NamespaceHash||a.KeyHash!=e.KeyHash))throw new IOException("Locres readback failed.");
            }
            static string Cell(string s)=>"\""+s.Replace("\"","\"\"")+"\"";
            var csv=new StringBuilder("namespace,key,source,translation,source_hash,status,blank_reason,locked,origin\r\n");
            foreach(var r in p.Rows)csv.AppendLine(string.Join(",",new[]{r.Entry.Namespace,r.Entry.Key,r.Entry.Original,r.Status=="blank_intentional"?"":r.Translation,r.Entry.SourceHash.ToString(),r.Status,r.Note,r.Locked.ToString(),r.Origin}.Select(Cell)));
            if(AiStructuredCsv.IsSource(p.Input))AiStructuredCsv.Write(p,Path.Combine(stage,"translations.csv"));
            else File.WriteAllText(Path.Combine(stage,"translations.csv"),csv.ToString(),new UTF8Encoding(true));
            File.WriteAllText(Path.Combine(stage,"glossary.json"),JsonSerializer.Serialize(p.Terms,AiProject.Json));
            var terms=new StringBuilder("# "+p.Name+" · 术语表 / Glossary\n\n| Source | Target | Status | Context |\n|---|---|---|---|\n");
            static string Md(string s)=>s.Replace("|","\\|").Replace("\r","").Replace("\n","<br>");
            foreach(var t in p.Terms.Where(t=>p.Rows.Any(r=>AiQuality.Matches(r.Entry.Original,t.Source))))terms.AppendLine($"| {Md(t.Source)} | {Md(t.Target)} | {t.Status} | {Md(t.Context)} |");
            File.WriteAllText(Path.Combine(stage,"术语表.md"),terms.ToString());
            File.WriteAllText(Path.Combine(stage,"校验报告.json"),JsonSerializer.Serialize(new {draft,p.Input,p.Fingerprint,p.Run,counts=p.Rows.GroupBy(r=>r.Status).ToDictionary(g=>g.Key,g=>g.Count()),issues=p.Rows.Where(r=>r.Issues.Count>0).Select(r=>new{r.Entry.Id,r.Entry.Key,r.Issues}),logs=p.Logs},AiProject.Json));
            File.WriteAllText(Path.Combine(stage,"翻译报告.md"),$"# {p.Name}\n\nState: {(draft?"Draft":"Complete")}\n\nEntries: {p.Rows.Count}\n\nSource SHA256: {p.Fingerprint}\n\nSettings snapshot: {p.Snapshot}\n\nOriginal identities and hashes preserved; output readback verified.\n");
            p.CheckSource();Directory.Move(stage,output);return output;
        }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
    }
    internal static List<AiTerm> ReadTerms(string path,string language) {
        string text=File.ReadAllText(path);if(text.Length>8_000_000)throw new IOException("Glossary exceeds 8 MiB.");
        if(Path.GetExtension(path).Equals(".json",StringComparison.OrdinalIgnoreCase))return JsonSerializer.Deserialize<List<AiTerm>>(text,AiProject.Json)??[];
        var result=new List<AiTerm>();
        if(Path.GetExtension(path).Equals(".csv",StringComparison.OrdinalIgnoreCase)) {
            var rows=CsvRecords.Read(path).ToList();if(rows.Count<1)return result;
            int Col(params string[] names)=>Array.FindIndex(rows[0],h=>names.Contains(h,StringComparer.OrdinalIgnoreCase));int s=Col("source","term [en]","原文","英文"),t=Col("target","translation","term [zh-CN]","译文","中文"),n=Col("note","context","说明");
            if(s<0||t<0)throw new IOException("Glossary CSV requires source and target columns.");
            foreach(var row in rows.Skip(1)){
                if(row.Length!=rows[0].Length)throw new IOException("Glossary column count mismatch.");
                var item=new AiTerm{Source=row[s],Target=row[t],Language=language,Note=n>=0?row[n]:""};
                var fields=JsonSerializer.SerializeToElement(item,AiProject.Json).EnumerateObject().ToArray();
                var values=new Dictionary<string,object?>();
                foreach(var field in fields){int at=Col(field.Name);if(at<0)continue;string value=row[at];if(field.Value.ValueKind is JsonValueKind.True or JsonValueKind.False){if(value.Length==0)continue;if(!bool.TryParse(value,out bool flag))throw new IOException("Invalid glossary.");values[field.Name]=flag;}else values[field.Name]=value;}
                values.TryAdd("source",item.Source);values.TryAdd("target",item.Target);values.TryAdd("language",item.Language);values.TryAdd("note",item.Note);
                result.Add(JsonSerializer.Deserialize<AiTerm>(JsonSerializer.Serialize(values),AiProject.Json)!);
            }
            if(Col("id")>=0&&Col("status")>=0)return result;
        } else foreach(var line in text.Split('\n')) {
            var value=line.Trim();if(value.StartsWith('|')){var cells=value.Trim('|').Split('|').Select(c=>c.Trim()).ToArray();if(cells.Length>=2&&!cells[0].All(c=>c is '-' or ':' or ' ')&&cells[0] is not ("英文" or "原文" or "Source"))result.Add(new(){Source=cells[0],Target=cells[1],Language=language,Note=cells.Length>2?cells[2]:""});}
            else {int at=value.IndexOf('=');if(at>0)result.Add(new(){Source=value[..at].Trim(),Target=value[(at+1)..].Trim(),Language=language});}
        }
        var expanded=new List<AiTerm>();
        foreach(var t in result.Where(t=>!string.IsNullOrWhiteSpace(t.Source)&&!string.IsNullOrWhiteSpace(t.Target))) {
            var sources=t.Source.Split(" / ",StringSplitOptions.TrimEntries);var targets=t.Target.Split(" / ",StringSplitOptions.TrimEntries);
            if(sources.Length>1&&(targets.Length==1||targets.Length==sources.Length))for(int i=0;i<sources.Length;i++)expanded.Add(new(){Concept=sources[0],Source=sources[i],Target=targets.Length==1?t.Target:targets[i],Language=t.Language,Note=t.Note});
            else expanded.Add(t);
        }
        return expanded;
    }
}
