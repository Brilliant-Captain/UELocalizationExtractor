using System.IO;
using System.Text;
namespace ExtractorGui;
internal sealed record CsvTable(string[] Headers,List<string[]> Rows,char Delimiter,char Quote) {
    internal int OptionalColumn(params string[] aliases) {
        foreach(var alias in aliases){int index=Array.FindIndex(Headers,h=>h.Equals(alias,StringComparison.OrdinalIgnoreCase));if(index>=0)return index;}return -1;
    }
    internal int Column(params string[] aliases)=>OptionalColumn(aliases) is int n&&n>=0?n:throw new IOException("Missing CSV column: "+string.Join(" / ",aliases));
    internal static CsvTable Read(string path,CancellationToken token,params string[] required) {
        if(!File.Exists(path)||new FileInfo(path).Length>256L*1024*1024)throw new IOException("Choose a CSV file up to 256 MiB.");
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var encodings=new Encoding[]{new UTF8Encoding(false,true),Encoding.GetEncoding("gb18030",EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback),new UnicodeEncoding(false,false,true),new UnicodeEncoding(true,false,true)};
        string[] known=["id","key","name","namespace","source","sourcestring","translation","translationstring","target","text","value","text value","名称","文本值","命名空间","原文","译文"];
        foreach(var encoding in encodings)foreach(char delimiter in new[]{',',';','\t'})foreach(char quote in new[]{'"','\''}) {
            token.ThrowIfCancellationRequested();
            try {
                using var rows=CsvRecords.Read(path,encoding,true,delimiter,quote).GetEnumerator();if(!rows.MoveNext())continue;
                var header=rows.Current.Select(h=>h.Trim().TrimStart('\ufeff')).ToArray();
                if(header.Length<2||header.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=header.Length||header.Count(h=>known.Contains(h,StringComparer.OrdinalIgnoreCase))<2||required.Any(k=>!header.Contains(k,StringComparer.OrdinalIgnoreCase)))continue;
                var records=new List<string[]>();bool valid=true;
                while(rows.MoveNext()){token.ThrowIfCancellationRequested();var row=rows.Current;if(row.Length==1&&row[0].Length==0)continue;if(row.Length!=header.Length){valid=false;break;}records.Add(row);if(records.Count>1_000_000)throw new InvalidOperationException("CSV exceeds one million rows.");}
                if(valid)return new(header,records,delimiter,quote);
            }catch(Exception ex)when(ex is DecoderFallbackException or IOException){ }
        }
        throw new IOException(UiLanguage.Pick("CSV 表头、编码或列数无效，请核对 key、source、Translation 等列。","Invalid CSV headers, encoding or column count. Check key, source and Translation columns."));
    }
    internal void Write(string path,IEnumerable<string[]> rows,CancellationToken token) {
        string Cell(string value)=>Quote+value.Replace(Quote.ToString(),new string(Quote,2))+Quote;
        using var writer=new StreamWriter(path,false,new UTF8Encoding(true));writer.WriteLine(string.Join(Delimiter,Headers.Select(Cell)));
        foreach(var row in rows){token.ThrowIfCancellationRequested();writer.WriteLine(string.Join(Delimiter,row.Select(Cell)));}
    }
}
internal static class CsvReuse {
    internal static TranslationFormatResult Run(TranslationFormatConfig config,CancellationToken token) {
        if(config.ReuseSource is not ("source" or "translation"))throw new IOException("Invalid reuse source column.");
        if(!Path.GetExtension(config.Input).Equals(".csv",StringComparison.OrdinalIgnoreCase)||!Path.GetExtension(config.Reference).Equals(".csv",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose old and new CSV files.");
        var old=CsvTable.Read(config.Reference,token,"key",config.ReuseSource);var current=CsvTable.Read(config.Input,token,"key","source","translation");
        int oldKey=old.Column("key"),oldText=old.Column(config.ReuseSource),key=current.Column("key"),source=current.Column("source"),target=current.Column("translation");
        var lookup=new Dictionary<string,string>(StringComparer.Ordinal);int duplicates=0;
        foreach(var row in old.Rows){token.ThrowIfCancellationRequested();if(row[oldKey].Length==0)continue;if(lookup.ContainsKey(row[oldKey]))duplicates++;lookup[row[oldKey]]=row[oldText];}
        var rows=current.Rows.Select(r=>r.ToArray()).ToList();int matched=0,filled=0,changed=0;
        foreach(var row in rows) {
            token.ThrowIfCancellationRequested();string before=row[target];
            if(lookup.TryGetValue(row[key],out var text)){row[target]=text;matched++;}
            if(config.FillEmpty&&string.IsNullOrWhiteSpace(row[target])&&row[source].Length>0){row[target]=row[source];filled++;}
            if(before!=row[target])changed++;
        }
        string folder=string.IsNullOrWhiteSpace(config.Output)?Path.GetDirectoryName(Path.GetFullPath(config.Input))!:Path.GetFullPath(config.Output);
        if(File.Exists(folder))throw new IOException("Choose an output folder.");Directory.CreateDirectory(folder);
        string stem=Path.GetFileNameWithoutExtension(config.Input)+"_processed",output=Path.Combine(folder,stem+".csv");
        for(int n=2;File.Exists(output)||Directory.Exists(output);n++)output=Path.Combine(folder,stem+"_"+n+".csv");
        string temp=Path.Combine(folder,".csv-reuse-"+Guid.NewGuid().ToString("N")+".csv");
        try {
            current.Write(temp,rows,token);var readback=CsvRecords.Read(temp,new UTF8Encoding(false,true),true,current.Delimiter,current.Quote).ToList();
            if(readback.Count!=rows.Count+1||!readback[0].SequenceEqual(current.Headers)||rows.Where((row,i)=>!row.SequenceEqual(readback[i+1])).Any())throw new IOException("CSV reuse readback failed.");
            token.ThrowIfCancellationRequested();File.Move(temp,output,false);
        }finally{if(File.Exists(temp))File.Delete(temp);}
        return new("csvReuse",Path.GetFullPath(config.Input),output,rows.Count,changed,matched,rows.Count-matched,duplicates,true,true,filled);
    }
}
