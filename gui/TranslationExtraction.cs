using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
namespace ExtractorGui;
internal static class TranslationExtraction {
    internal static async Task<object> Run(BatchConfig config,Action<string> log,CancellationToken token){
        if(config.TextMode=="display-map")throw new IOException(UiLanguage.Pick("显示映射用于回填；请选择普通字符串或结构化模式提取文本。","Display mapping is a rebuild mode. Select string candidates or structured assets to extract text."));
        if(config.TextMode=="structured")return await StructuredAssets.Extract(config,log,token);
        var input=Path.GetFullPath(config.Input);if(!Directory.Exists(input))throw new DirectoryNotFoundException(input);
        var output=ProjectFiles.NewOutput(config.Output,input);var parent=Path.GetDirectoryName(output)!;Directory.CreateDirectory(parent);
        var stage=Path.Combine(parent,".extract-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
        try{
            var start=new ProcessStartInfo(Bundle.Engine){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            var locres=Path.Combine(stage,"Game.locres");
            foreach(var a in new[]{input,locres,"-all-uexps","-raw-text-signatures=all","--all-strings","--native","--json-progress"})start.ArgumentList.Add(a);
            using var p=Process.Start(start)??throw new IOException("Extraction process failed");
            using var registration=token.Register(()=>{try{if(!p.HasExited)p.Kill(true);}catch(InvalidOperationException){}});
            async Task Read(StreamReader reader){while(await reader.ReadLineAsync() is string line){try{using var d=JsonDocument.Parse(line);if(d.RootElement.TryGetProperty("asset",out var a)&&!string.IsNullOrEmpty(a.GetString()))log(a.GetString()!);}catch(JsonException){log(line);}}}
            await Task.WhenAll(Read(p.StandardOutput),Read(p.StandardError),p.WaitForExitAsync());token.ThrowIfCancellationRequested();
            if(p.ExitCode is not (0 or 2 or 3))throw new IOException("Extraction failed; inspect the log.");
            var reportPath=locres+".report.json";var reportText=await File.ReadAllTextAsync(reportPath,token);
            using var document=JsonDocument.Parse(reportText);var fixedInfo=document.RootElement.GetProperty("fixed_text_scan");
            var table=Path.Combine(stage,"Game.fixed-text.csv");int records=0;
            if(File.Exists(table)){
                using var enumerator=CsvRecords.Read(table).GetEnumerator();if(!enumerator.MoveNext())throw new IOException("Empty CSV");
                var names=enumerator.Current;var ai=Array.IndexOf(names,"asset");var hashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                var bound=table+".bound";
                using(var writer=new StreamWriter(bound,false,new UTF8Encoding(true))){
                    static string Quote(string v)=>"\""+v.Replace("\"","\"\"")+"\"";
                    await writer.WriteLineAsync(string.Join(",",names.Select(Quote))+",source_sha256");
                    while(enumerator.MoveNext()){
                        token.ThrowIfCancellationRequested();var row=enumerator.Current;var asset=ProjectFiles.Relative(row[ai]);var path=Path.Combine(input,asset);ProjectFiles.Plain(path);
                        if(!hashes.TryGetValue(asset,out var hash)){hash=ProjectFiles.Hash(path);hashes[asset]=hash;}
                        await writer.WriteLineAsync(string.Join(",",row.Select(Quote))+","+hash);records++;
                    }
                }
                File.Move(bound,table,true);
            }else await File.WriteAllTextAsync(table,"asset,offset,source,translation,storage,source_sha256\r\n",new UTF8Encoding(true),token);
            // Reports refer to committed paths, never temporary staging paths.
            var escapedOld=JsonSerializer.Serialize(stage,ProjectFiles.Json)[1..^1];var escapedNew=JsonSerializer.Serialize(output,ProjectFiles.Json)[1..^1];
            await File.WriteAllTextAsync(reportPath,reportText.Replace(escapedOld,escapedNew,StringComparison.Ordinal),token);
            var result=new{status="complete",input,output,csv=Path.Combine(output,"Game.fixed-text.csv"),records,
                invariantRecords=fixedInfo.GetProperty("invariant_records").GetInt32(),adjacentRecords=fixedInfo.GetProperty("adjacent_records").GetInt32(),
                ordinaryRecords=fixedInfo.GetProperty("ordinary_records").GetInt32(),limitedAssets=fixedInfo.GetProperty("limited_assets").Clone(),
                localizationReport=Path.Combine(output,"Game.locres.report.json"),sourceFilesUnchanged=true};
            await ProjectFiles.Save(Path.Combine(stage,"extraction.json"),result,token);
            token.ThrowIfCancellationRequested();Directory.Move(stage,output);return result;
        }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
    }
}

