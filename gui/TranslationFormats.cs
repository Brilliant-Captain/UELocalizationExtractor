using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ExtractorGui;

public record TranslationFormatConfig(string Mode="csvToPo", string Input="", string Output="", string Header="auto", bool Normalize=true, string CsvEncoding="utf-8", string Reference="", string TextFormat="auto", bool FillEmpty=false, string ReuseSource="source");
public record TranslationFormatResult(string Mode, string Input, string Output, int Entries, int Changed, int Translated, int Skipped, int Duplicates, bool HeaderDetected, bool Bom, int Filled=0);

// Native implementation of the CSV -> PO / Unreal context workflow. No Python runtime.
internal static class TranslationFormats {
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive=true, PropertyNamingPolicy=JsonNamingPolicy.CamelCase };
    private static string L(string zh, string en) => UiLanguage.Pick(zh, en);
    private static IOException Error(string zh, string en) => new(L(zh,en));

    internal static string NormalizeContext(string value) {
        if(value.Contains(','))return value;
        int split=value.IndexOf("::",StringComparison.Ordinal);
        return split<0 ? ","+value : value[..split]+","+value[(split+2)..];
    }
    internal static string SuggestOutput(string input, string mode) {
        if(string.IsNullOrWhiteSpace(input))return "";
        var full=Path.GetFullPath(input);
        var stem=Path.Combine(Path.GetDirectoryName(full)!,Path.GetFileNameWithoutExtension(full));
        var basis=stem+(mode=="normalizePo"?".normalized":"");
        var extension=mode=="textToLocres"?".locres":".po";
        var path=basis+extension;
        if(!File.Exists(path)&&!Directory.Exists(path))return path;
        if(mode=="csvToPo")basis=stem+".converted";
        path=basis+extension;
        for(int n=2;File.Exists(path)||Directory.Exists(path);n++)path=basis+"-"+n+extension;
        return path;
    }
    internal static TranslationFormatResult Run(TranslationFormatConfig config, CancellationToken token) {
        if(config.Mode=="csvReuse")return CsvReuse.Run(config,token);
        if(config.Mode=="textToLocres")return LocresSynthesis.Run(config,token);
        if(config.Mode is not ("csvToPo" or "normalizePo"))throw Error("请选择 CSV 转 PO 或 PO 上下文修正。","Choose CSV to PO or PO context normalization.");
        if(config.Header is not ("auto" or "present" or "absent"))throw Error("CSV 表头选项无效。","Invalid CSV header option.");
        if(config.CsvEncoding is not ("utf-8" or "gb18030"))throw Error("CSV 编码选项无效。","Invalid CSV encoding option.");
        if(string.IsNullOrWhiteSpace(config.Input)||!File.Exists(config.Input))throw Error("请选择存在的输入文件。","Choose an existing input file.");
        string input=Path.GetFullPath(config.Input);
        string output=string.IsNullOrWhiteSpace(config.Output)?SuggestOutput(input,config.Mode):Path.GetFullPath(config.Output);
        string inputExtension=config.Mode=="csvToPo"?".csv":".po";
        if(!Path.GetExtension(input).Equals(inputExtension,StringComparison.OrdinalIgnoreCase))throw Error("输入文件后缀与操作类型不匹配。","Input extension does not match the operation.");
        if(!Path.GetExtension(output).Equals(".po",StringComparison.OrdinalIgnoreCase))throw Error("输出文件请使用 .po 后缀。","Use the .po extension for output.");
        if(input.Equals(output,StringComparison.OrdinalIgnoreCase))throw Error("请选择与输入不同的输出文件。","Choose an output file different from the input.");
        if(File.Exists(output)||Directory.Exists(output))throw Error("输出路径已存在，请选择新文件名。","Output already exists. Choose a new filename.");
        if(new FileInfo(input).Length>256L*1024*1024)throw Error("输入文件超过 256 MiB，请先拆分。","Input exceeds 256 MiB. Split it first.");
        token.ThrowIfCancellationRequested();
        var parent=Path.GetDirectoryName(output)!;
        Directory.CreateDirectory(parent);
        var temporary=Path.Combine(parent,"."+Path.GetFileName(output)+"."+Guid.NewGuid().ToString("N")+".tmp");
        try {
            TranslationFormatResult result=config.Mode=="csvToPo"
                ? ConvertCsv(config,input,output,temporary,token)
                : NormalizePo(input,output,temporary,token);
            token.ThrowIfCancellationRequested();
            File.Move(temporary,output,false);
            return result;
        } catch(DecoderFallbackException) {
            throw Error("文件编码无效，请核对 CSV 编码选项，或另存为 UTF-8。","Invalid text encoding. Check the CSV encoding option, or save the file as UTF-8.");
        } finally {
            if(File.Exists(temporary))File.Delete(temporary);
        }
    }
    private static string Quote(string value) {
        var text=new StringBuilder("\"");
        foreach(char c in value)text.Append(c switch {
            '\\'=>"\\\\", '"'=>"\\\"", '\n'=>"\\n", '\r'=>"\\r", '\t'=>"\\t",
            '\b'=>"\\b", '\f'=>"\\f", '\v'=>"\\v", '\a'=>"\\a",
            _ when c<' '||c=='\x7f'=>"\\"+Convert.ToString(c,8).PadLeft(3,'0'), _=>c.ToString()
        });
        return text.Append('"').ToString();
    }
    private static int FindColumn(string[] row, params string[] names) =>
        Array.FindIndex(row,value=>names.Contains(value.Trim(),StringComparer.OrdinalIgnoreCase));
    private static TranslationFormatResult ConvertCsv(TranslationFormatConfig config,string input,string output,string temporary,CancellationToken token) {
        int entries=0,changed=0,translated=0,skipped=0,duplicates=0,rowNumber=0,width=3;
        int key=0,source=1,target=2,ns=-1;
        bool first=true,header=false;
        var seen=new Dictionary<string,(string Source,string Target)>(StringComparer.Ordinal);
        using var writer=new StreamWriter(temporary,false,Utf8){NewLine="\n"};
        writer.Write("msgid \"\"\nmsgstr \"\"\n\"MIME-Version: 1.0\\n\"\n\"Content-Type: text/plain; charset=UTF-8\\n\"\n\"Content-Transfer-Encoding: 8bit\\n\"\n");
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding encoding=config.CsvEncoding=="gb18030"?Encoding.GetEncoding("gb18030",EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback):Utf8;
        foreach(var row in CsvRecords.Read(input,encoding,allowUnquotedQuotes:true)) {
            token.ThrowIfCancellationRequested();rowNumber++;
            if(row.Length==1&&row[0].Length==0)continue;
            if(first) {
                first=false;
                int k=FindColumn(row,"Key","Context","msgctxt");
                int s=FindColumn(row,"SourceString","Source","msgid");
                int t=FindColumn(row,"TranslationString","LocalizedString","Translation","Target","msgstr");
                header=config.Header!="absent"&&k>=0&&s>=0&&t>=0;
                if(config.Header=="present"&&!header)throw Error("表头需要包含 Key、SourceString、TranslationString（或对应别名）。","Header must contain Key, SourceString and TranslationString (or their aliases).");
                if(header){key=k;source=s;target=t;ns=FindColumn(row,"Namespace");width=row.Length;continue;}
            }
            if(row.Length!=width)throw Error($"CSV 第 {rowNumber} 条记录列数不匹配；无表头时需要 Key、原文、译文三列。",$"CSV record {rowNumber} has an unexpected column count; headerless CSV requires Key, source and translation.");
            if(string.IsNullOrWhiteSpace(row[key]))throw Error($"CSV 第 {rowNumber} 条记录缺少 Key。",$"CSV record {rowNumber} has an empty Key.");
            if(row[source].Length==0){skipped++;continue;}
            var original=ns>=0?row[ns]+","+row[key]:row[key];
            var context=config.Normalize?NormalizeContext(original):original;
            if(seen.TryGetValue(context,out var previous)) {
                if(previous.Source!=row[source]||previous.Target!=row[target])throw Error($"CSV 第 {rowNumber} 条记录与已有 Key 冲突；请核对原文和译文。",$"CSV record {rowNumber} conflicts with an existing Key; check source and translation.");
                duplicates++;continue;
            }
            if(entries>=1_000_000)throw Error("条目超过一百万，请拆分 CSV。","More than one million entries. Split the CSV.");
            seen.Add(context,(row[source],row[target]));entries++;
            if(context!=original)changed++;
            if(row[target].Length>0)translated++;
            writer.WriteLine();writer.WriteLine("msgctxt "+Quote(context));
            writer.WriteLine("msgid "+Quote(row[source]));writer.WriteLine("msgstr "+Quote(row[target]));
        }
        if(entries==0)throw Error("没有可转换的非空原文记录。","No records with nonempty source text to convert.");
        return new("csvToPo",input,output,entries,changed,translated,skipped,duplicates,header,false);
    }
    private record PoLine(string Body,string Ending);
    private static List<PoLine> SplitLines(string text) {
        var lines=new List<PoLine>();
        for(int start=0;start<text.Length;) {
            int end=start;
            while(end<text.Length&&text[end]!='\r'&&text[end]!='\n')end++;
            int next=end;
            if(next<text.Length){next++;if(text[end]=='\r'&&next<text.Length&&text[next]=='\n')next++;}
            lines.Add(new(text[start..end],text[end..next]));start=next;
        }
        return lines;
    }
    private static string Decode(string token,int line) {
        IOException Invalid()=>Error($"PO 第 {line} 行的上下文字符串格式无效。",$"Invalid PO context string at line {line}.");
        token=token.Trim();
        if(token.Length<2||token[0]!='"'||token[^1]!='"')throw Invalid();
        var bytes=new List<byte>();
        for(int i=1;i<token.Length-1;i++){
            char c=token[i];
            if(c=='"'||c<' '||c=='\x7f')throw Invalid();
            if(c!='\\'){int length=char.IsHighSurrogate(c)?2:1;bytes.AddRange(Utf8.GetBytes(token.Substring(i,length)));i+=length-1;continue;}
            if(++i>=token.Length-1)throw Invalid();
            c=token[i];
            if(c is >= '0' and <= '7'){
                int number=c-'0',digits=1;
                while(digits<3&&i+1<token.Length-1&&token[i+1] is >= '0' and <= '7'){number=number*8+token[++i]-'0';digits++;}
                if(number>255)throw Invalid();
                bytes.Add((byte)number);continue;
            }
            bytes.Add((byte)(c switch {'\\'=>'\\','"'=>'"','n'=>'\n','r'=>'\r','t'=>'\t','a'=>'\a','b'=>'\b','f'=>'\f','v'=>'\v',_=>throw Invalid()}));
        }
        return Utf8.GetString(bytes.ToArray());
    }
    private static TranslationFormatResult NormalizePo(string input,string output,string temporary,CancellationToken token) {
        byte[] bytes=File.ReadAllBytes(input);
        bool bom=bytes.AsSpan().StartsWith(new byte[]{0xEF,0xBB,0xBF});
        string text=Utf8.GetString(bytes,bom?3:0,bytes.Length-(bom?3:0));
        var lines=SplitLines(text);var result=new StringBuilder(text.Length);int count=0,changed=0;
        var seen=new Dictionary<string,string>(StringComparer.Ordinal);
        for(int i=0;i<lines.Count;) {
            token.ThrowIfCancellationRequested();
            var line=lines[i];var match=Regex.Match(line.Body,@"^([ \t]*)msgctxt(?:[ \t]+|$)");
            if(!match.Success){result.Append(line.Body).Append(line.Ending);i++;continue;}
            int start=i;var value=new StringBuilder(Decode(line.Body[match.Length..],i+1));i++;
            while(i<lines.Count&&lines[i].Body.TrimStart().StartsWith('"')){
                value.Append(Decode(lines[i].Body,i+1));i++;
            }
            string original=value.ToString(),normalized=NormalizeContext(original);count++;
            if(original.Length==0)throw Error($"PO 第 {start+1} 行的 Key 为空。",$"Empty PO Key at line {start+1}.");
            if(seen.TryGetValue(normalized,out var prior)&&prior!=original)throw Error($"PO 第 {start+1} 行的上下文修正后发生重复，请核对 Key。",$"PO context collision after normalization at line {start+1}. Check the keys.");
            seen[normalized]=original;
            if(normalized==original){for(int j=start;j<i;j++)result.Append(lines[j].Body).Append(lines[j].Ending);}
            else {changed++;result.Append(match.Groups[1].Value).Append("msgctxt ").Append(Quote(normalized)).Append(lines[i-1].Ending);}
        }
        if(count==0)throw Error("PO 中没有 msgctxt 上下文条目。","No msgctxt entries found in the PO file.");
        token.ThrowIfCancellationRequested();
        File.WriteAllText(temporary,result.ToString(),new UTF8Encoding(bom,true));
        return new("normalizePo",input,output,count,changed,0,0,0,false,bom);
    }
    internal static int Cli(string[] args) {
        Console.OutputEncoding=new UTF8Encoding(false);
        Console.SetError(new StreamWriter(Console.OpenStandardError(),new UTF8Encoding(false)){AutoFlush=true});
        using var cancellation=new CancellationTokenSource();
        Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;cancellation.Cancel();};
        try {
            if(args.Length!=2)throw new ArgumentException("Usage: --translation-format SETTINGS.json");
            var config=JsonSerializer.Deserialize<TranslationFormatConfig>(File.ReadAllText(args[1]),Json)??throw new ArgumentException("Missing settings");
            Console.WriteLine(JsonSerializer.Serialize(Run(config,cancellation.Token),Json));return 0;
        }catch(OperationCanceledException){Console.Error.WriteLine(L("已取消。","Cancelled."));return 130;}
        catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
    }
}
