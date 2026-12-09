using System.IO;
using System.Text;
using System.Text.Json;

namespace ExtractorGui;
internal static class LocresSynthesis {
    private static IOException Error(string zh,string en)=>new(UiLanguage.Pick(zh,en));
    private static string Encoded(string text)=>text.Replace("\r\n","<cf>").Replace("\r","<cr>").Replace("\n","<lf>");
    private static string Decode(string text,string original)=>text==Encoded(original)?original:text.Replace("<cf>","\r\n").Replace("<cr>","\r").Replace("<lf>","\n");
    private static string Name(TextEntry row)=>row.Namespace.Length==0?row.Key:row.Namespace+"::"+row.Key;
    internal static TranslationFormatResult Run(TranslationFormatConfig config,CancellationToken token) {
        if(!File.Exists(config.Input))throw Error("请选择存在的 TXT 或 JSON 文件。","Choose an existing TXT or JSON file.");
        string input=Path.GetFullPath(config.Input),extension=Path.GetExtension(input).ToLowerInvariant();
        if(extension is not (".txt" or ".json"))throw Error("输入文件应为 TXT 或 JSON。","Input must be TXT or JSON.");
        if(config.TextFormat is not ("auto" or "txt" or "txtNames" or "json"))throw Error("文本格式选项无效。","Invalid text format.");
        string format=config.TextFormat=="auto"?(extension==".json"?"json":"autoTxt"):config.TextFormat;
        if((format=="json")!=(extension==".json"))throw Error("文件后缀与所选文本格式不匹配。","File extension does not match the selected text format.");
        if(new FileInfo(input).Length>256L*1024*1024)throw Error("输入文件超过 256 MiB。","Input exceeds 256 MiB.");
        string output=string.IsNullOrWhiteSpace(config.Output)?TranslationFormats.SuggestOutput(input,"textToLocres"):Path.GetFullPath(config.Output);
        if(!Path.GetExtension(output).Equals(".locres",StringComparison.OrdinalIgnoreCase))throw Error("输出文件请使用 .locres 后缀。","Use the .locres extension for output.");
        if(File.Exists(output)||Directory.Exists(output))throw Error("输出路径已存在，请选择新文件名。","Output already exists. Choose a new filename.");
        LocresDocument? reference=null;
        if(!string.IsNullOrWhiteSpace(config.Reference)) {
            if(!File.Exists(config.Reference)||!Path.GetExtension(config.Reference).Equals(".locres",StringComparison.OrdinalIgnoreCase))throw Error("请选择存在的参考 Locres。","Choose an existing reference Locres.");
            reference=LocresDocument.Read(config.Reference);
        }
        if(format!="json"&&reference==null)throw Error("TXT 合成需要参考 Locres，以保留命名空间、键和原文哈希。","TXT synthesis needs a reference Locres to preserve namespaces, keys and source hashes.");
        token.ThrowIfCancellationRequested();
        var document=reference??new LocresDocument();
        List<TextEntry> rows;int changed=0,skipped=0;bool header=false;
        if(format=="json") {
            using var reader=new StreamReader(input,new UTF8Encoding(false,true),true);
            using var json=JsonDocument.Parse(reader.ReadToEnd());var root=json.RootElement;
            if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("entries",out var entries)||entries.ValueKind!=JsonValueKind.Array)
                throw Error("JSON 需包含 entries 词条数组。","JSON must contain an entries array.");
            if(root.TryGetProperty("kind",out var kind)&&kind.GetString()!="locres")throw Error("请使用从 Locres 导出的 JSON；资产 JSON 未包含完整本地化身份。","Use JSON exported from Locres; asset JSON lacks full localization identities.");
            if(reference==null) {
                if(!root.TryGetProperty("locresVersion",out var version)||version.ValueKind!=JsonValueKind.Number||!version.TryGetByte(out byte v)||v>3)throw Error("JSON 缺少有效 Locres 版本，请选择参考词表或使用本软件导出的 JSON。","JSON needs a valid Locres version. Choose a reference or use JSON exported by this app.");
                document.Version=v;document.HasHeader=v>0;
            }
            var imported=new List<TextEntry>();var identities=new HashSet<(string,string)>();
            foreach(var item in entries.EnumerateArray()) {
                token.ThrowIfCancellationRequested();
                string Read(string key) { if(!item.TryGetProperty(key,out var p)||p.ValueKind!=JsonValueKind.String)throw Error("JSON 词条缺少文本字段："+key,"Missing JSON text field: "+key);return p.GetString()!; }
                uint Hash(string key) { if(!item.TryGetProperty(key,out var p)||p.ValueKind!=JsonValueKind.Number||!p.TryGetUInt32(out uint h))throw Error("JSON 词条缺少有效哈希："+key,"Missing or invalid JSON hash: "+key);return h; }
                string ns=Read("namespace"),key=Read("key"),value=Read("text");
                if(!identities.Add((ns,key)))throw Error("JSON 包含重复的命名空间与键。","JSON has duplicate namespace/key identities.");
                imported.Add(new(imported.Count,ns,key,value,value,reference==null?Hash("namespaceHash"):0,reference==null?Hash("keyHash"):0,reference==null?Hash("sourceHash"):0));
                if(imported.Count>1_000_000)throw Error("词条超过一百万条。","More than one million entries.");
            }
            if(reference==null){rows=imported;changed=rows.Count;}
            else {
                var originals=reference.Entries.ToDictionary(e=>(e.Namespace,e.Key));
                foreach(var entry in imported)if(!originals.ContainsKey((entry.Namespace,entry.Key)))throw Error("JSON 含有参考词表中不存在的键。","JSON contains an identity missing from the reference.");
                rows=imported.Select(e=>originals[(e.Namespace,e.Key)] with{Text=e.Text}).ToList();
                changed=rows.Count(e=>e.Text!=originals[(e.Namespace,e.Key)].Text);skipped=reference.Entries.Count-rows.Count;
            }
        } else {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            Encoding encoding=config.CsvEncoding switch {"utf-8"=>new UTF8Encoding(false,true),"gb18030"=>Encoding.GetEncoding("gb18030",EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback),_=>throw Error("文本编码选项无效。","Invalid text encoding.")};
            var lines=new List<string>();using(var reader=new StreamReader(input,encoding,true))while(reader.ReadLine() is string line){token.ThrowIfCancellationRequested();if(line.Length>2_000_000||lines.Count>=1_000_001)throw Error("TXT 行数或行长度超出限制。","TXT line count or length exceeds the limit.");lines.Add(line);}
            header=lines.Count>0&&lines[0].StartsWith("[~NAMES-INCLUDED~]",StringComparison.Ordinal);
            bool named=format=="txtNames"||format=="autoTxt"&&header;
            if(named&&header)lines.RemoveAt(0);
            rows=[..reference!.Entries];
            if(!named) {
                if(lines.Count!=rows.Count)throw Error($"纯文本有 {lines.Count} 行，参考 Locres 有 {rows.Count} 条；请保持行数和顺序一致。",$"TXT has {lines.Count} lines, reference has {rows.Count} entries. Keep the original count and order.");
                for(int i=0;i<rows.Count;i++)rows[i]=rows[i] with{Text=Decode(lines[i],rows[i].Text)};
            } else {
                var names=rows.GroupBy(e=>Encoded(Name(e))).ToDictionary(g=>g.Key,g=>g.ToArray(),StringComparer.Ordinal);rows=[];var updated=new HashSet<int>();var lengths=names.Keys.Select(n=>n.Length).Distinct().Order().ToArray();
                foreach(string line in lines) {
                    token.ThrowIfCancellationRequested();var matches=new List<(TextEntry Row,int Split)>();
                    foreach(int i in lengths) { if(i>=line.Length)break;token.ThrowIfCancellationRequested();if(line[i]=='='&&names.TryGetValue(line[..i],out var found))foreach(var row in found)matches.Add((row,i)); }
                    if(matches.Count!=1)throw Error("TXT 名称未匹配或有歧义，请核对参考词表；复杂名称可使用 JSON。","TXT name is unknown or ambiguous. Check the reference; use JSON for complex names.");
                    var match=matches[0];if(!updated.Add(match.Row.Id))throw Error("TXT 包含重复名称。","TXT contains a duplicate name.");
                    rows.Add(match.Row with{Text=Decode(line[(match.Split+1)..],match.Row.Text)});
                }
                skipped=reference.Entries.Count-rows.Count;
            }
            changed=rows.Count(e=>e.Text!=reference.Entries[e.Id].Text);
        }
        if(rows.Any(e=>e.Namespace.Length>100_000||e.Key.Length>100_000||e.Text.Length>2_000_000||e.Namespace.Contains('\0')||e.Key.Contains('\0')||e.Text.Contains('\0')))
            throw Error("词条包含无效长度或空字符。","Entry has an invalid length or embedded NUL.");
        if(document.Version<2&&rows.Any(e=>e.NamespaceHash!=0||e.KeyHash!=0))throw Error("该 Locres 版本不保存命名空间与键哈希，请核对 JSON。","This Locres version does not store namespace/key hashes. Check the JSON.");
        token.ThrowIfCancellationRequested();Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        string temp=output+".tmp."+Guid.NewGuid().ToString("N");
        try {
            document.Write(temp,rows);token.ThrowIfCancellationRequested();var restored=LocresDocument.Read(temp);
            var expected=rows.ToDictionary(e=>(e.Namespace,e.Key));
            if(restored.Version!=document.Version||restored.Entries.Count!=rows.Count||restored.Entries.Any(e=>!expected.TryGetValue((e.Namespace,e.Key),out var r)||r.Text!=e.Text||r.SourceHash!=e.SourceHash||r.NamespaceHash!=e.NamespaceHash||r.KeyHash!=e.KeyHash))throw new IOException("Locres readback verification failed.");
            token.ThrowIfCancellationRequested();File.Move(temp,output,false);
        }finally{if(File.Exists(temp))File.Delete(temp);}
        return new("textToLocres",input,output,rows.Count,changed,rows.Count(e=>e.Text.Length>0),skipped,0,header,false);
    }
}
