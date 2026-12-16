using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace ExtractorGui;
internal sealed partial class TextWorkbench {
    private static IOException ImportError(string zh,string en)=>new(UiLanguage.Pick(zh,en));
    private static string ImportName(TextEntry entry)=>entry.Namespace.Length==0?entry.Key:entry.Namespace+"::"+entry.Key;
    private static string EncodeLine(string text)=>text.Replace("\r\n","<cf>").Replace("\r","<cr>").Replace("\n","<lf>");
    private static string DecodeLine(string text,string original)=>text==EncodeLine(original)?original:text.Replace("<cf>","\r\n").Replace("<cr>","\r").Replace("<lf>","\n");
    internal TextChangePlan PlanImport(string path,bool clearEmpty=false) {
        path=Path.GetFullPath(path);
        if(!File.Exists(path)||new FileInfo(path).Length>256L*1024*1024)throw ImportError("请选择不超过 256 MiB 的文本文件。","Choose a text file up to 256 MiB.");
        var changes=new Dictionary<int,string>();var seen=new HashSet<int>();int matched=0;
        var byId=Entries.ToDictionary(e=>e.Id);
        var byIdentity=Entries.ToLookup(e=>(e.Namespace,e.Key));
        var byName=Entries.SelectMany(e=>new[]{e.Key,ImportName(e)}.Distinct().Select(name=>(name,e))).ToLookup(x=>x.name,x=>x.e,StringComparer.Ordinal);
        var bySource=Entries.ToLookup(e=>e.Original,StringComparer.Ordinal);
        TextEntry Find(string? ns,string? key,string? source,int? id,bool legacy=false) {
            IEnumerable<TextEntry> candidates=id.HasValue?(byId.TryGetValue(id.Value,out var row)?new[]{row}:Array.Empty<TextEntry>())
                :ns!=null&&key!=null?byIdentity[(ns,key)]:key!=null?byName[key]:source!=null?bySource[source]:Array.Empty<TextEntry>();
            candidates=candidates.Where(e=>(ns==null||e.Namespace==ns)&&(key==null||e.Key==key||ns==null&&ImportName(e)==key));
            if(source!=null)candidates=candidates.Where(e=>e.Original==source||legacy&&EncodeLine(e.Original)==source);
            var found=candidates.Take(2).ToArray();
            if(found.Length==0)throw ImportError("导入条目的名称或原文与当前文件不匹配："+(key??id?.ToString()??source),"Import identity or source mismatch: "+(key??id?.ToString()??source));
            if(found.Length!=1)throw ImportError("导入名称有歧义，请补充 namespace 或 id 列："+key,"Ambiguous import identity. Include namespace or id: "+key);
            return found[0];
        }
        void Add(TextEntry entry,string text,bool skipEmpty=false) {
            if(!seen.Add(entry.Id))throw ImportError("导入文件包含重复条目。","Duplicate import identity.");
            matched++;if(skipEmpty&&text.Length==0)return;
            if(!entry.Editable&&entry.Text!=text)throw ImportError("导入内容修改了只读字段。","Import changes a read-only field.");
            changes.Add(entry.Id,text);
        }
        switch(Path.GetExtension(path).ToLowerInvariant()) {
            case ".csv": {
                var table=CsvTable.Read(path,default);
                int ns=table.OptionalColumn("namespace","命名空间"),key=table.OptionalColumn("key","name","名称"),id=table.OptionalColumn("id");
                int source=table.OptionalColumn("source","SourceString","原文"),value=table.Column("translation","TranslationString","target","译文","text","Text value","value","文本值");
                if(key<0&&id<0&&source<0)throw ImportError("CSV 需要 key、id 或 source 列来匹配条目。","CSV needs a key, id or source column to match entries.");
                bool legacy=ns<0;
                foreach(var cells in table.Rows) {
                    int? rowId=null;
                    if(id>=0&&(!IsLocres||ns<0||key<0)){if(!int.TryParse(cells[id],NumberStyles.None,CultureInfo.InvariantCulture,out int parsed))throw ImportError("CSV id 应为非负整数。","CSV id must be a nonnegative integer.");rowId=parsed;}
                    var entry=Find(ns<0?null:cells[ns],key<0?null:cells[key],source<0?null:cells[source],rowId,legacy);
                    Add(entry,cells[value],legacy&&!clearEmpty);
                }
                break;
            }
            case ".txt": {
                var lines=File.ReadAllLines(path,new UTF8Encoding(false,true));
                if(lines.Length>0&&lines[0].StartsWith("[~NAMES-INCLUDED~]",StringComparison.OrdinalIgnoreCase)) {
                    var names=Entries.SelectMany(e=>new[]{EncodeLine(e.Key),EncodeLine(ImportName(e))}.Distinct().Select(name=>(name,e))).ToLookup(x=>x.name,x=>x.e,StringComparer.Ordinal);
                    var nameLengths=names.Select(g=>g.Key.Length).Distinct().Order().ToArray();
                    foreach(var line in lines.Skip(1)) {
                        var matches=new List<(TextEntry Entry,int Split)>();
                        foreach(int i in nameLengths) {
                            if(i>=line.Length)break;if(line[i]!='=')continue;
                            foreach(var entry in names[line[..i]])matches.Add((entry,i));
                            if(matches.Count>1)break;
                        }
                        if(matches.Count!=1)throw ImportError("TXT 名称未匹配或有歧义，请保留完整名称或使用 CSV/JSON。","TXT name is unknown or ambiguous. Keep full names or use CSV/JSON.");
                        var match=matches[0];Add(match.Entry,DecodeLine(line[(match.Split+1)..],match.Entry.Text));
                    }
                } else {
                    if(lines.Length!=Entries.Count)throw ImportError("纯 TXT 的行数必须与当前文件全部条目数相同。","Plain TXT line count must match the entire document.");
                    for(int i=0;i<lines.Length;i++)Add(Entries[i],DecodeLine(lines[i],Entries[i].Text));
                }
                break;
            }
            case ".json": {
                using var reader=new StreamReader(path,new UTF8Encoding(false,true),true);
                using var json=JsonDocument.Parse(reader.ReadToEnd());var root=json.RootElement;
                if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("entries",out var rows)||rows.ValueKind!=JsonValueKind.Array)throw ImportError("JSON 需要 entries 词条数组。","JSON needs an entries array.");
                if(rows.GetArrayLength()>1_000_000)throw new IOException("Too many import entries.");
                if(root.TryGetProperty("kind",out var kind)&&kind.GetString()!=(IsLocres?"locres":"asset"))throw ImportError("JSON 资源类型与当前文件不匹配。","JSON document kind does not match.");
                foreach(var item in rows.EnumerateArray()) {
                    string? Read(string name)=>item.TryGetProperty(name,out var value)?value.GetString():null;
                    int? id=!IsLocres&&item.TryGetProperty("id",out var value)?value.GetInt32():null;
                    var entry=Find(Read("namespace"),Read("key"),Read("original")??Read("source"),id);
                    Add(entry,Read("text")??throw ImportError("JSON 条目缺少 text。","JSON entry is missing text."));
                }
                break;
            }
            default:throw ImportError("请选择 CSV、TXT 或 JSON 文本文件。","Choose a CSV, TXT or JSON text file.");
        }
        var next=Entries.Select(e=>changes.TryGetValue(e.Id,out var text)&&e.Text!=text?e with{Text=text,Mark="text"}:e).ToList();
        Validate(next);
        return new(this,Revision,next,next.Where((e,i)=>e.Text!=Entries[i].Text).Count(),0,matched,0,null,path,"import");
    }
    internal int ImportText(string path,bool apply,bool clearEmpty=false) {
        var plan=PlanImport(path,clearEmpty);if(apply)ApplyPlan(plan);return plan.Changed;
    }
}
