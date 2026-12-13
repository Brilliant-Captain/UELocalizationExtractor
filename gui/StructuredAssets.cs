using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UAssetAPI;
using UAssetAPI.UnrealTypes;
namespace ExtractorGui;

internal static class StructuredAssets {
    internal sealed record Entry(string Locator,string Source,string Kind,string Category,string Export,string Row,string Field,string Context);
    internal sealed record Edit(string Asset,string Locator,string Source,string Translation,string Version,string FilesHash);
    private static readonly string[] Columns=["asset","offset","source","translation","storage","structured_id","locator","category","export","row","field","context","engine_version","source_sha256","companion_sha256","key","namespace"];
    private static readonly Regex Placeholders=new(@"__[A-Za-z0-9_]+?__|\{[^{}\r\n]+\}|</?[^<>\r\n]+>|%\d*\$?[sdif]|\\[nrt]",RegexOptions.CultureInvariant);
    internal static bool IsCsv(string path)=>File.Exists(path)&&CsvRecords.Read(path).FirstOrDefault()?.Contains("structured_id")==true;
    internal static EngineVersion Version(string version){
        if(!Enum.TryParse<EngineVersion>("VER_"+version,out var result)||result==EngineVersion.UNKNOWN)throw new IOException(UiLanguage.Pick("结构化模式需要指定受支持的引擎版本。","Choose a supported engine version for structured assets."));
        return result;
    }
    private static IEnumerable<string> Peers(string file){
        yield return file;
        foreach(var ext in new[]{".uexp",".ubulk",".uptnl"}){var p=Path.ChangeExtension(file,ext);if(File.Exists(p))yield return p;}
    }
    internal static string Hashes(string file)=>string.Join(";",Peers(file).Select(p=>{ProjectFiles.Plain(p);return Path.GetExtension(p)+"="+ProjectFiles.Hash(p);}));
    internal static JObject Json(UAsset asset){
        using var reader=new JsonTextReader(new StringReader(asset.SerializeJson(Formatting.None))){MaxDepth=1024};return JObject.Load(reader);
    }
    private static UAsset FromJson(JObject data){using var stream=new MemoryStream(Encoding.UTF8.GetBytes(data.ToString(Formatting.None)));return UAsset.DeserializeJson(stream);}
    private static string Type(JObject node)=>(string?)node["$type"]??"";
    private static IEnumerable<JObject> Objects(JToken token){
        if(token is JObject obj)yield return obj;
        foreach(var child in token.Children())foreach(var next in Objects(child))yield return next;
    }
    private static string FieldName(string name)=>Regex.Replace(name,@"_\d+_[0-9A-Fa-f]{32}$","");
    private static bool DisplayField(string name)=>Regex.IsMatch(FieldName(name),@"^(Text|Dialogue|Dialog|Subtitle|Description|Title|Caption|Label|DisplayName|DisplayLabel|Choice|Content|Prompt|Tooltip|TexttoDisplay)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static bool Technical(string value)=>value.StartsWith('/')||value.Contains("/Game/",StringComparison.Ordinal)||value.Contains("/Script/",StringComparison.Ordinal)
        ||Regex.IsMatch(value,@"^(?:[A-Za-z0-9.*~-]+_[A-Za-z0-9_.*~-]+|[\d.]+(?:_[\d.]+)+)$")||value.Contains('\0');
    private static string FunctionName(JObject asset,JObject node){
        if(node["StackNode"]?.Type!=JTokenType.Integer)return "";int index=(int)node["StackNode"]!;
        return index<0?(string?)asset["Imports"]?[-index-1]?["ObjectName"]??"":index>0?(string?)asset["Exports"]?[index-1]?["ObjectName"]??"":"";
    }
    private static bool DisplayLiteral(JObject asset,JObject literal){
        foreach(var parent in literal.Ancestors().OfType<JObject>()){
            if(Type(parent).Contains("EX_TextConst")){
                var p=literal.Path;return p.Contains("LocalizedSource",StringComparison.Ordinal)||p.Contains("InvariantLiteralString",StringComparison.Ordinal)||p.Contains("LiteralString",StringComparison.Ordinal);
            }
            if(Type(parent).Contains("EX_"))return FunctionName(asset,parent) is "Conv_StringToText" or "MakeLiteralText";
        }
        return false;
    }
    internal static List<Entry> Entries(JObject asset){
        var entries=new List<Entry>();
        foreach(var node in Objects(asset["Exports"]!)){
            var type=Type(node);string? key=null;string kind="",category="review";
            string field=(string?)node["Name"]??"";
            if(type.Contains(".StrPropertyData,")){key="Value";kind="Structured FString";category=DisplayField(field)?"display":"review";}
            else if(type.Contains(".TextPropertyData,")){key="CultureInvariantString";kind="Structured FText";category="display";}
            else if(type.Contains(".EX_StringConst,")||type.Contains(".EX_UnicodeStringConst,")){
                if(!DisplayLiteral(asset,node))continue;key="Value";kind="Blueprint display text";category="display";
            }
            if(key==null||node[key]?.Type!=JTokenType.String)continue;var source=(string)node[key]!;
            if(string.IsNullOrWhiteSpace(source))continue;
            var table=node.Ancestors().OfType<JObject>().FirstOrDefault(x=>Type(x).Contains("DataTableExport"));
            var row=node.Ancestors().OfType<JObject>().FirstOrDefault(x=>x.Parent?.Parent?.Parent is JObject parent&&Type(parent).EndsWith(".UDataTable, UAssetAPI",StringComparison.Ordinal));
            var export=node.AncestorsAndSelf().OfType<JObject>().FirstOrDefault(x=>x["ObjectName"]!=null);
            if(table!=null)kind=kind.Replace("Structured","DataTable",StringComparison.Ordinal);
            if(Technical(source)||Regex.IsMatch(FieldName(field),@"(?:Event|Effect|Command|Path|Asset|Slot|ID|Key)$",RegexOptions.IgnoreCase))category="control";
            string context="";
            if(row?["Value"] is JArray values){
                if(!source.Any(char.IsWhiteSpace)&&values.OfType<JObject>().Any(x=>FieldName((string?)x["Name"]??"")=="SpecialEffect"&&((string?)x["Value"]??"").StartsWith("CGstart",StringComparison.Ordinal)))category="control";
                context=string.Join("; ",values.OfType<JObject>().Where(x=>x!=node&&(x["Value"]?.Type==JTokenType.String||x["EnumValue"]!=null)).Take(12).Select(x=>FieldName((string?)x["Name"]??"")+"="+(string?)(x["EnumValue"]??x["Value"])));
            }
            entries.Add(new(node[key]!.Path,source,kind,category,(string?)export?["ObjectName"]??"",(string?)row?["Name"]??"",FieldName(field),context));
        }
        return entries;
    }
    private static string Quote(string text)=>"\""+text.Replace("\"","\"\"")+"\"";
    internal static async Task<object> Extract(BatchConfig config,Action<string> log,CancellationToken token){
        var version=Version(config.Version);var input=Path.GetFullPath(config.Input);var output=ProjectFiles.NewOutput(config.Output,input);
        var parent=Path.GetDirectoryName(output)!;Directory.CreateDirectory(parent);var stage=Path.Combine(parent,".structured-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
        int records=0,review=0,controls=0,files=0;var failures=new List<object>();var samples=new List<object>();var unsupported=new List<AssetParseCoverage.Issue>();
        try{
            using(var main=new StreamWriter(Path.Combine(stage,"Game.structured.csv"),false,new UTF8Encoding(true)))
            using(var extra=new StreamWriter(Path.Combine(stage,"Game.structured-review.csv"),false,new UTF8Encoding(true))){
                await main.WriteLineAsync(string.Join(",",Columns));await extra.WriteLineAsync(string.Join(",",Columns));
                foreach(var file in ProjectFiles.Files(input).Where(p=>Path.GetExtension(p).ToLowerInvariant() is ".uasset" or ".umap")){
                    token.ThrowIfCancellationRequested();var relative=Path.GetRelativePath(input,file).Replace('\\','/');
                    if(!relative.Contains(config.AssetFilter.Replace('\\','/'),StringComparison.OrdinalIgnoreCase))continue;
                    try{
                        var hash=Hashes(file);var headerHash=ProjectFiles.Hash(file);var asset=new UAsset(file,version);var coverage=AssetParseCoverage.Inspect(asset,relative);
                        var data=Json(asset);var found=Entries(data);if(Hashes(file)!=hash)throw new IOException("Source changed during extraction");
                        int at=0;foreach(var entry in found){
                            var values=new[]{relative,(at++).ToString(System.Globalization.CultureInfo.InvariantCulture),entry.Source,"",entry.Kind,relative+"|"+entry.Locator,entry.Locator,entry.Category,entry.Export,entry.Row,entry.Field,entry.Context,config.Version,headerHash,hash,relative+"|"+entry.Locator,relative};
                            await (entry.Category=="display"?main:extra).WriteLineAsync(string.Join(",",values.Select(Quote)));
                            if(entry.Category=="display"){records++;if(samples.Count<12)samples.Add(new{asset=relative,table=entry.Export,row=entry.Row,field=entry.Field,source=entry.Source,context=entry.Context});}else{review++;if(entry.Category=="control")controls++;}
                        }
                        if(coverage!=null){unsupported.Add(coverage);log(relative+": "+coverage.Reason);}
                        files++;
                    }catch(OperationCanceledException){throw;}catch(Exception ex){failures.Add(new{asset=relative,error=ex.Message});log(relative+": "+ex.Message);}
                    if(files%25==0)log($"{files} assets, {records} display texts, {review} review candidates");
                }
            }
            if(files==0&&failures.Count==0)throw new IOException("No .uasset/.umap files matched the asset filter");
            var result=new{input,status=failures.Count>0?"completed_with_errors":unsupported.Count>0?"completed_with_warnings":"complete",output,csv=Path.Combine(output,"Game.structured.csv"),reviewCsv=Path.Combine(output,"Game.structured-review.csv"),records,reviewRecords=review,controlRecords=controls,files,fullyParsedAssets=files-unsupported.Count,unsupportedAssets=unsupported,failedAssets=failures,sampleEntries=samples,sourceFilesUnchanged=true,engineVersion=config.Version,textMode="structured"};
            await ProjectFiles.Save(Path.Combine(stage,"extraction.json"),result,token);token.ThrowIfCancellationRequested();Directory.Move(stage,output);return result;
        }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
    }
    private static (List<Edit> Rows,int Skipped) Load(BatchConfig config,CancellationToken token){
        ProjectFiles.Plain(config.Input);ProjectFiles.Plain(config.Csv);var list=new List<Edit>();int skipped=0;
        if(config.TextMode=="display-map")return LoadDisplayMap(config,token);
        using var reader=CsvRecords.Read(config.Csv).GetEnumerator();if(!reader.MoveNext())throw new IOException("Missing structured CSV header");
        var headers=reader.Current;if(headers.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=headers.Length)throw new IOException("Duplicate CSV columns");
        var indices=headers.Select((v,i)=>(v,i)).ToDictionary(x=>x.v,x=>x.i,StringComparer.OrdinalIgnoreCase);
        foreach(var required in Columns.Where(c=>c is not ("key" or "namespace")))if(!indices.ContainsKey(required))throw new IOException("Missing structural CSV column: "+required);
        var keys=new HashSet<string>(StringComparer.Ordinal);
        while(reader.MoveNext()){
            token.ThrowIfCancellationRequested();var row=reader.Current;if(row.Length==1&&row[0]=="")continue;if(row.Length!=headers.Length)throw new IOException("CSV field count differs");
            string Get(string name)=>row[indices[name]];var translation=Get("translation");if(string.IsNullOrWhiteSpace(translation)){skipped++;continue;}
            var asset=ProjectFiles.Relative(Get("asset"));if(Path.GetExtension(asset).ToLowerInvariant() is not (".uasset" or ".umap"))throw new IOException("Structured CSV requires a package header asset");
            var locator=Get("locator");if(!keys.Add(asset+"|"+locator))throw new IOException("Duplicate structural locator");
            if(Get("structured_id")!=asset+"|"+locator)throw new IOException("Structural ID differs");
            if(translation.Contains('\0')||translation.Length>100000)throw new IOException("Invalid translation string");
            var source=Get("source");string[] Tokens(string value)=>Placeholders.Matches(value).Select(m=>m.Value).Order(StringComparer.Ordinal).ToArray();
            if(!Tokens(source).SequenceEqual(Tokens(translation)))throw new IOException("Placeholders or tags changed: "+asset+" / "+locator);
            var version=Get("engine_version");Version(version);if(config.Version.Length>0&&config.Version!=version)throw new IOException("Engine version differs from extraction");
            if(!Get("companion_sha256").StartsWith(Path.GetExtension(asset)+"="+Get("source_sha256"),StringComparison.Ordinal)||Get("source_sha256").Length!=64)throw new IOException("Source hashes missing");
            list.Add(new(asset,locator,source,translation,version,Get("companion_sha256")));
        }
        if(list.Count>50000)throw new IOException("CSV exceeds 50,000 translated rows");return(list,skipped);
    }
    private static (List<Edit> Rows,int Skipped) LoadDisplayMap(BatchConfig config,CancellationToken token){
        var version=Version(config.Version);
        if(config.TargetAssets is {Length:0})throw new IOException("Select at least one discovered display target");
        using var reader=CsvRecords.Read(config.Csv).GetEnumerator();if(!reader.MoveNext())throw new IOException("Mapping CSV header missing");
        var header=reader.Current;if(header.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=header.Length)throw new IOException("Duplicate mapping CSV columns");
        int source=Array.FindIndex(header,s=>s.Equals("source",StringComparison.OrdinalIgnoreCase)),target=Array.FindIndex(header,s=>s.Equals("translation",StringComparison.OrdinalIgnoreCase));
        if(source<0||target<0)throw new IOException("Mapping CSV requires source and translation columns");
        var mappings=new Dictionary<string,string>(StringComparer.Ordinal);int skipped=0;
        while(reader.MoveNext()){
            token.ThrowIfCancellationRequested();var row=reader.Current;if(row.Length==1&&row[0]=="")continue;if(row.Length!=header.Length)throw new IOException("Mapping CSV field count differs");
            if(string.IsNullOrWhiteSpace(row[target])){skipped++;continue;}
            if(string.IsNullOrWhiteSpace(row[source])||row[source].Contains('\0')||row[target].Contains('\0')||row[source].Length>1024||row[target].Length>2048)throw new IOException("Invalid display mapping string");
            if(!mappings.TryAdd(row[source],row[target]))throw new IOException("Duplicate display mapping source");
            if(!Placeholders.Matches(row[source]).Select(m=>m.Value).Order(StringComparer.Ordinal).SequenceEqual(Placeholders.Matches(row[target]).Select(m=>m.Value).Order(StringComparer.Ordinal)))throw new IOException("Display mapping placeholders differ");
        }
        if(mappings.Count==0)return(new List<Edit>(),skipped);
        var rows=new List<Edit>();
        foreach(var file in DisplayMapDiscovery.TargetFiles(config,token)){
            token.ThrowIfCancellationRequested();var rel=Path.GetRelativePath(config.Input,file).Replace('\\','/');if(!rel.Contains(config.AssetFilter.Replace('\\','/'),StringComparison.OrdinalIgnoreCase))continue;
            var hash=Hashes(file);var asset=new UAsset(file,version);if(BlueprintDisplayMap.Sites(asset).Count==0)continue;
            foreach(var pair in mappings)rows.Add(new(rel,"display-map",pair.Key,pair.Value,config.Version,hash));
        }
        return(rows,skipped);
    }
    private static (UAsset Asset,string Hash) Prepare(BatchConfig config,List<Edit> edits){
        var file=Path.Combine(config.Input,edits[0].Asset);var hash=Hashes(file);
        if(edits.Any(e=>e.FilesHash!=hash))throw new IOException("Source or companion SHA256 differs");
        if(edits.Select(e=>e.Version).Distinct().Count()!=1)throw new IOException("Mixed engine versions");
        var original=new UAsset(file,Version(edits[0].Version));var data=Json(original);var found=Entries(data).ToDictionary(e=>e.Locator,StringComparer.Ordinal);bool bytecode=false;
        if(edits[0].Locator=="display-map"){
            if(BlueprintDisplayMap.Apply(original,edits.Select(e=>(e.Source,e.Translation)).ToList())==0)throw new IOException("No pure string-to-text display sites in asset");
            return(original,hash);
        }
        foreach(var edit in edits){
            if(!found.TryGetValue(edit.Locator,out var entry)||entry.Source!=edit.Source)throw new IOException("Source text or structural locator differs: "+edit.Locator);
            if(entry.Category=="control")throw new IOException("Control field retained: "+entry.Field);
            if(entry.Category=="review"&&!config.Reviewed)throw new IOException("Review the display purpose of this field: "+entry.Field);
            var target=data.SelectToken(edit.Locator,errorWhenNoMatch:true)!;target.Replace(new JValue(edit.Translation));
            if(entry.Kind=="Blueprint display text"){
                var node=(JObject)data.SelectToken(edit.Locator)!.Parent!.Parent!;
                node["$type"]=Type(node).Replace(".EX_StringConst,",".EX_UnicodeStringConst,",StringComparison.Ordinal);bytecode=true;
            }
        }
        var updated=FromJson(data);if(bytecode)BlueprintRelocation.Apply(original,updated);if(Hashes(file)!=hash)throw new IOException("Source changed during preflight");return(updated,hash);
    }
    internal static async Task<BatchPreview> Inspect(BatchConfig config,Action<string> log,CancellationToken token){
        var preview=new BatchPreview();
        try{
            if(config.Output.Length>0)ProjectFiles.NewOutput(config.Output,config.Input);
            var loaded=Load(config,token);preview.Rows=loaded.Rows.Count;preview.Skipped=loaded.Skipped;
            foreach(var group in loaded.Rows.GroupBy(x=>x.Asset,StringComparer.OrdinalIgnoreCase)){
                token.ThrowIfCancellationRequested();string error="",hash="";
                try{var prepared=Prepare(config,group.ToList());hash=prepared.Hash;}
                catch(Exception ex)when(ex is not OperationCanceledException){error=ex.Message;preview.Errors.Add(group.Key+": "+error);}
                preview.Files.Add(new(group.Key,"Legacy structured",group.Count(),hash,error));log(group.Key);
            }
            if(preview.Rows==0)preview.Errors.Add("No translated rows in CSV");
            if(config.Package is not ("none" or "pak" or "iostore"))preview.Errors.Add("Unknown package type");
            if(!Regex.IsMatch(config.Name,@"^[A-Za-z0-9_-]+_P$"))preview.Errors.Add("Patch name must end in _P");
            if(config.Package=="iostore"&&config.Version.Length==0)preview.Errors.Add("IoStore packaging needs an engine version");
        }catch(OperationCanceledException){throw;}catch(Exception ex){preview.Errors.Add(ex.Message);}
        return await Task.FromResult(preview);
    }
    private static JToken Semantic(UAsset asset){
        var data=Json(asset);var exports=new JObject{["Exports"]=data["Exports"],["Imports"]=data["Imports"]};
        foreach(var node in Objects(exports)){var runtimeType=System.Type.GetType(Type(node),false);if(runtimeType!=null)foreach(var field in runtimeType.GetFields())if(field.FieldType==typeof(FPackageIndex)&&node[field.Name]?.Type==JTokenType.Integer&&(int)node[field.Name]! ==0)node[field.Name]=JValue.CreateNull();}
        foreach(var node in Objects(exports))foreach(var key in new[]{"SerialSize","SerialOffset","ScriptSerializationStartOffset","ScriptSerializationEndOffset","ScriptBytecodeSize"})node.Remove(key);
        return exports;
    }
    private static string Difference(JToken a,JToken b){
        if(a.Type!=b.Type)return a.Path+" type "+a.Type+" -> "+b.Type;
        if(a is JObject obj){foreach(var property in obj.Properties()){var other=b[property.Name];if(other==null)return property.Path+" missing";if(!JToken.DeepEquals(property.Value,other))return Difference(property.Value,other);}}
        if(a is JArray array){if(array.Count!=((JArray)b).Count)return a.Path+" count "+array.Count+" -> "+((JArray)b).Count;for(int i=0;i<array.Count;i++)if(!JToken.DeepEquals(array[i],b[i]))return Difference(array[i],b[i]!);}
        return a.Path+" : "+a.ToString(Formatting.None)+" -> "+b.ToString(Formatting.None);
    }
    internal static async Task<object> Build(BatchConfig config,Action<string> log,CancellationToken token){
        var output=ProjectFiles.NewOutput(config.Output,config.Input);var csvHash=ProjectFiles.Hash(config.Csv);var preview=await Inspect(config,log,token);
        if(!preview.Ready)throw new IOException(string.Join("\n",preview.Errors));var loaded=Load(config,token);
        if(ProjectFiles.Hash(config.Csv)!=csvHash)throw new IOException("CSV changed after preflight");
        var parent=Path.GetDirectoryName(output)!;Directory.CreateDirectory(parent);var stage=Path.Combine(parent,".structured-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
        try{
            foreach(var group in loaded.Rows.GroupBy(e=>e.Asset,StringComparer.OrdinalIgnoreCase)){
                token.ThrowIfCancellationRequested();var edits=group.ToList();var result=Prepare(config,edits);var source=Path.Combine(config.Input,group.Key);
                if(result.Hash!=preview.Files.Single(f=>f.Asset==group.Key).Sha256)throw new IOException("Source changed after preflight");
                foreach(var peer in Peers(source)){var rel=Path.ChangeExtension(group.Key,Path.GetExtension(peer));ProjectFiles.Copy(peer,Path.Combine(stage,"originals",rel));}
                var target=Path.Combine(stage,"assets",group.Key);Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                foreach(var peer in Peers(source).Where(p=>Path.GetExtension(p) is ".ubulk" or ".uptnl"))ProjectFiles.Copy(peer,Path.ChangeExtension(target,Path.GetExtension(peer)));
                var expected=Semantic(result.Asset);result.Asset.Write(target);var readback=new UAsset(target,Version(edits[0].Version));
                if(!JToken.DeepEquals(expected,Semantic(readback)))throw new IOException("Rebuilt asset semantic readback differs: "+group.Key+" / "+Difference(expected,Semantic(readback)));
                var verifiedEntries=Entries(Json(readback)).ToDictionary(e=>e.Locator,StringComparer.Ordinal);
                foreach(var edit in edits.Where(e=>e.Locator!="display-map"))if(!verifiedEntries.TryGetValue(edit.Locator,out var verified)||verified.Source!=edit.Translation)throw new IOException("Translation readback differs");
                log("Verified: "+group.Key);
            }
            string? package=null;
            if(config.Package!="none"){
                Directory.CreateDirectory(Path.Combine(stage,"package"));package=Path.Combine(stage,"package",config.Name+(config.Package=="pak"?".pak":".utoc"));
                if(config.Package=="pak")await ContainerUnpacker.Backend(["workbench-pack",Path.Combine(stage,"assets"),package,"--version",loaded.Rows.All(e=>e.Version.StartsWith("UE4_",StringComparison.Ordinal))?"V9":"V11"],"",log,token);
                else{await ContainerUnpacker.Backend(["to-zen",Path.Combine(stage,"assets"),package,"--version",config.Version],"",log,token);await ContainerUnpacker.Backend(["verify",package],"",log,token);}
            }
            foreach(var file in preview.Files)if(Hashes(Path.Combine(config.Input,file.Asset))!=file.Sha256)throw new IOException("Source changed during build");
            if(ProjectFiles.Hash(config.Csv)!=csvHash)throw new IOException("CSV changed during build");ProjectFiles.Copy(config.Csv,Path.Combine(stage,"translations.csv"));
            var report=new{status="complete",output,edits=loaded.Rows.Count,skipped=loaded.Skipped,files=preview.Files,package=package==null?null:Path.Combine(output,"package",Path.GetFileName(package)),sourceFilesUnchanged=true,reverseVerified=true,textMode="structured"};
            await ProjectFiles.Save(Path.Combine(stage,"project.json"),report,token);token.ThrowIfCancellationRequested();Directory.Move(stage,output);return report;
        }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
    }
}
