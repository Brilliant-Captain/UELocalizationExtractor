using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UAssetAPI;
using UAssetAPI.ExportTypes;
namespace ExtractorGui;

internal static class DisplayMapDiscovery {
    internal static bool HeaderHas(string path,string name){
        using var file=File.OpenRead(path);var bytes=new byte[(int)Math.Min(file.Length,16*1024*1024)];file.ReadExactly(bytes);
        return bytes.AsSpan().IndexOf(Encoding.ASCII.GetBytes(name))>=0||bytes.AsSpan().IndexOf(Encoding.Unicode.GetBytes(name))>=0;
    }
    internal static IEnumerable<string> TargetFiles(BatchConfig config,CancellationToken token){
        if(config.TargetAssets!=null){
            foreach(var relative in config.TargetAssets.Distinct(StringComparer.OrdinalIgnoreCase)){
                token.ThrowIfCancellationRequested();var rel=ProjectFiles.Relative(relative);
                if(Path.GetExtension(rel).ToLowerInvariant() is not (".uasset" or ".umap"))throw new IOException("Invalid target asset extension");
                var file=Path.Combine(config.Input,rel);ProjectFiles.Plain(file);if(!File.Exists(file))throw new IOException("Discovered target missing: "+rel);
                if(rel.Contains(config.AssetFilter.Replace('\\','/'),StringComparison.OrdinalIgnoreCase))yield return file;
            }
            yield break;
        }
        foreach(var file in ProjectFiles.Files(config.Input)){
            token.ThrowIfCancellationRequested();if(Path.GetExtension(file).ToLowerInvariant() is not (".uasset" or ".umap"))continue;
            if(!Path.GetRelativePath(config.Input,file).Replace('\\','/').Contains(config.AssetFilter.Replace('\\','/'),StringComparison.OrdinalIgnoreCase))continue;
            if(HeaderHas(file,"Conv_StringToText"))yield return file;
        }
    }
    private static IEnumerable<JObject> Objects(JToken token){if(token is JObject obj)yield return obj;foreach(var child in token.Children())foreach(var item in Objects(child))yield return item;}
    private static bool Label(string text)=>text.Length is >0 and <=300&&text.Any(char.IsLetter)&&!text.Contains('\n')&&!text.Contains('\r')&&!text.Contains('\0')
        &&!text.StartsWith('/')&&!text.Contains("::")&&!text.Contains('_')&&!text.Contains("/Game/")&&!text.Contains("/Script/")&&!Regex.IsMatch(text,@"^[0-9A-Fa-f]{20,}$");
    private static bool SourceLiteral(JObject node){
        var ancestors=node.Ancestors().OfType<JObject>();
        if(ancestors.Any(a=>((string?)a["$type"]??"").Contains("EX_TextConst")))return node.Path.Contains("LocalizedSource")||node.Path.Contains("LiteralString");
        return true;
    }
    internal static async Task<object> Extract(BatchConfig config,Action<string> log,CancellationToken token){
        var version=StructuredAssets.Version(config.Version);var input=Path.GetFullPath(config.Input);var output=ProjectFiles.NewOutput(config.Output,input);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);var stage=Path.Combine(Path.GetDirectoryName(output)!,".map-discovery-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
        var labels=new SortedDictionary<string,SortedSet<string>>(StringComparer.Ordinal);var kinds=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);
        var targets=new List<object>();var failures=new List<object>();var unsupported=new List<object>();var coverageIssues=new List<AssetParseCoverage.Issue>();int inspected=0,scanned=0;
        void Add(string value,string asset,string kind){if(!Label(value))return;if(!labels.TryGetValue(value,out var sources)){sources=new(StringComparer.Ordinal);labels[value]=sources;kinds[value]=[];}sources.Add(asset);kinds[value].Add(kind);}
        try{
            foreach(var file in ProjectFiles.Files(input)){
                token.ThrowIfCancellationRequested();if(Path.GetExtension(file).ToLowerInvariant() is not (".uasset" or ".umap"))continue;scanned++;
                var rel=Path.GetRelativePath(input,file).Replace('\\','/');if(!rel.Contains(config.AssetFilter.Replace('\\','/'),StringComparison.OrdinalIgnoreCase))continue;
                bool conversion=HeaderHas(file,"Conv_StringToText"),widget=HeaderHas(file,"WidgetBlueprintGeneratedClass");if(!conversion&&!widget)continue;
                try{
                    var hash=StructuredAssets.Hashes(file);var asset=new UAsset(file,version);var coverage=AssetParseCoverage.Inspect(asset,rel);var data=StructuredAssets.Json(asset);var sites=BlueprintDisplayMap.Sites(asset);
                    if(sites.Count>0){
                        var functions=asset.Exports.OfType<FunctionExport>().Where(f=>BlueprintRelocation.Locate(asset,f).Nodes.Any(n=>sites.Any(s=>ReferenceEquals(s,n.Node)))).Select(f=>f.ObjectName.ToString()).ToArray();
                        targets.Add(new{asset=rel,sites=sites.Count,functions,companionSha256=hash});
                    }else if(conversion)unsupported.Add(new{asset=rel,reason=coverage?.Reason??"No supported pure string-to-text input; runtime expressions need a dedicated adapter"});
                    foreach(var entry in StructuredAssets.Entries(data).Where(e=>e.Category=="display"))Add(entry.Source,rel,entry.Kind);
                    // These are candidates, not proven reaching definitions. Include widget literals used by custom menu builders.
                    if(widget)foreach(var node in Objects(data["Exports"]!)){
                        string type=(string?)node["$type"]??"";
                        if((type.Contains(".EX_StringConst,")||type.Contains(".EX_UnicodeStringConst,"))&&SourceLiteral(node)&&node["Value"]?.Type==JTokenType.String)Add((string)node["Value"]!,rel,"Widget string literal (review)");
                    }
                    if(StructuredAssets.Hashes(file)!=hash)throw new IOException("Source changed during discovery");
                    if(coverage!=null){coverageIssues.Add(coverage);log(rel+": "+coverage.Reason);}
                    inspected++;
                }catch(OperationCanceledException){throw;}catch(Exception ex){failures.Add(new{asset=rel,error=ex.Message});log(rel+": "+ex.Message);}
                if(inspected%20==0)log($"{scanned} headers, {inspected} widgets, {targets.Count} display targets, {labels.Count} label candidates");
            }
            static string Quote(string s)=>"\""+s.Replace("\"","\"\"")+"\"";
            using(var writer=new StreamWriter(Path.Combine(stage,"Game.display-map.csv"),false,new UTF8Encoding(true))){
                await writer.WriteLineAsync("source,translation,source_assets,source_kind,review_required");
                foreach(var pair in labels){token.ThrowIfCancellationRequested();await writer.WriteLineAsync(string.Join(",",new[]{pair.Key,"",string.Join("\n",pair.Value),string.Join("; ",kinds[pair.Key].Order(StringComparer.Ordinal)),"true"}.Select(Quote)));}
            }
            var result=new{status=failures.Count>0?"completed_with_errors":coverageIssues.Count>0?"completed_with_warnings":targets.Count==0?"no_display_targets":"complete",input,output,csv=Path.Combine(output,"Game.display-map.csv"),records=labels.Count,targetAssets=targets,unsupportedTargets=unsupported,unsupportedAssets=coverageIssues,failedAssets=failures,scannedAssets=scanned,parsedAssets=inspected,fullyParsedAssets=inspected-coverageIssues.Count,textMode="display-map",engineVersion=config.Version,sourceFilesUnchanged=true,
                limitations="Static candidates need review. Constructed, save-dependent and network-provided strings may be absent. Target list identifies compatible conversion sites, not proof that each label reaches each target."};
            await ProjectFiles.Save(Path.Combine(stage,"display-targets.json"),result,token);await ProjectFiles.Save(Path.Combine(stage,"extraction.json"),result,token);
            token.ThrowIfCancellationRequested();Directory.Move(stage,output);return result;
        }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
    }
}
