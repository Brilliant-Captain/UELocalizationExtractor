using System.IO;
using System.Text;
using UE4localizationsTool.Core.Hash;
namespace ExtractorGui;

internal static class AiStructuredCsv {
    internal static bool IsSource(string path)=>Path.GetExtension(path).Equals(".csv",StringComparison.OrdinalIgnoreCase)&&StructuredAssets.IsCsv(path);
    internal static LocresDocument Read(string path){
        if(!IsSource(path))return LocresDocument.Read(path);
        var (header,rows)=Table(path);int Col(string name)=>Array.IndexOf(header,name);
        var doc=new LocresDocument();var identities=new HashSet<(string,string)>();
        foreach(var row in rows){
            string ns=row[Col("namespace")],key=row[Col("key")],source=row[Col("source")];
            if(row[Col("category")]!="display")throw new IOException("AI structured input must contain reviewed display rows only");
            if(!identities.Add((ns,key)))throw new IOException("Duplicate structured CSV identity");
            doc.Entries.Add(new(doc.Entries.Count,ns,key,source,source,SourceHash:source.StrCrc32()));
        }
        return doc;
    }
    private static (string[] Header,List<string[]> Rows) Table(string path){
        var all=CsvRecords.Read(path).ToList();if(all.Count==0)throw new IOException("CSV header missing");var header=all[0];
        if(header.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=header.Length)throw new IOException("Duplicate CSV columns");
        foreach(var name in new[]{"namespace","key","source","translation","structured_id","locator","category","context"})if(!header.Contains(name))throw new IOException("Structured CSV column missing: "+name);
        var rows=all.Skip(1).Where(r=>!(r.Length==1&&r[0]=="")).ToList();if(rows.Any(r=>r.Length!=header.Length))throw new IOException("CSV field count differs");
        return(header,rows);
    }
    internal static void AddContext(AiProject project){
        if(!IsSource(project.Input))return;var (header,rows)=Table(project.Input);int Col(string name)=>Array.IndexOf(header,name);
        var lookup=rows.ToDictionary(r=>(r[Col("namespace")],r[Col("key")]),r=>r[Col("context")]);
        foreach(var row in project.Rows)row.SourceContext=lookup[(row.Entry.Namespace,row.Entry.Key)];
    }
    internal static void Write(AiProject project,string target){
        var (header,rows)=Table(project.Input);int Col(string name)=>Array.IndexOf(header,name);
        var lookup=project.Rows.ToDictionary(r=>(r.Entry.Namespace,r.Entry.Key));
        foreach(var record in rows){
            var row=lookup[(record[Col("namespace")],record[Col("key")])];
            if(record[Col("source")]!=row.Entry.Original)throw new IOException("Structured CSV source differs at export");
            record[Col("translation")]=row.Status=="accepted"?row.Translation:row.Status=="keep_original"?row.Entry.Original:"";
        }
        static string Quote(string value)=>"\""+value.Replace("\"","\"\"")+"\"";
        using(var writer=new StreamWriter(target,false,new UTF8Encoding(true))){writer.WriteLine(string.Join(",",header.Select(Quote)));foreach(var row in rows)writer.WriteLine(string.Join(",",row.Select(Quote)));}
        var back=CsvRecords.Read(target).ToList();if(!back[0].SequenceEqual(header)||back.Count!=rows.Count+1||rows.Where((r,i)=>!r.SequenceEqual(back[i+1])).Any())throw new IOException("Structured CSV readback differs");
    }
}
