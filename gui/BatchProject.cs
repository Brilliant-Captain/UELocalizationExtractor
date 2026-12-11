using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.VisualBasic.FileIO;
namespace ExtractorGui;
public record BatchConfig(string Input="",string Csv="",string Output="",string Container="",string Version="",string Package="none",string Name="Localization_P",string Aes="",bool Reviewed=false,string TextMode="strings",string AssetFilter="",string[]? TargetAssets=null);
public record BatchRow(int Line,string Asset,long Offset,string Source,string Translation,string Storage,string Sha256);
public record BatchFile(string Asset,string Format,int Edits,string Sha256,string Error);
public sealed class BatchPreview {
    public int Rows {get;set;} public int Skipped {get;set;}
    public List<BatchFile> Files {get;set;}=[];
    public List<string> Errors {get;set;}=[];
    public bool Ready=>Files.Count>0&&Errors.Count==0;
}
internal static class BatchProject {
    private static readonly Regex Tokens=new(@"__[A-Za-z0-9_]+?__|\{[^{}\r\n]+\}|</?[^<>\r\n]+>|%\d*\$?[sdif]|\\[nrt]",RegexOptions.CultureInvariant);
    internal static (List<BatchRow> Rows,int Skipped) Load(BatchConfig config){
        ProjectFiles.Plain(config.Input);ProjectFiles.Plain(config.Csv);
        if(!Directory.Exists(config.Input))throw new DirectoryNotFoundException(config.Input);
        using var reader=CsvRecords.Read(config.Csv).GetEnumerator();
        if(!reader.MoveNext())throw new IOException("CSV header missing");
        var fields=reader.Current;
        if(fields.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=fields.Length)throw new IOException("Duplicate CSV columns");
        var indices=fields.Select((v,i)=>(v,i)).ToDictionary(x=>x.v,x=>x.i,StringComparer.OrdinalIgnoreCase);
        foreach(var name in new[]{"asset","offset","source","translation"})if(!indices.ContainsKey(name))throw new IOException("CSV missing column: "+name);
        var result=new List<BatchRow>();int skipped=0,line=1;
        while(reader.MoveNext()){
            var record=reader.Current;line++;if(record.Length==1&&record[0].Length==0)continue;
            if(record.Length!=fields.Length)throw new IOException("CSV field count differs on record "+line);
            string Get(string name)=>indices.TryGetValue(name,out var i)?record[i]:"";
            var translation=Get("translation");if(string.IsNullOrWhiteSpace(translation)){skipped++;continue;}
            var asset=ProjectFiles.Relative(Get("asset"));var raw=Get("offset");var offset=raw.StartsWith("0x",StringComparison.OrdinalIgnoreCase)?long.Parse(raw[2..],NumberStyles.HexNumber):long.Parse(raw,CultureInfo.InvariantCulture);
            if(offset<0||translation.Contains('\0'))throw new IOException("Invalid offset or translation on record "+line);
            var source=Get("source");var storage=Get("storage");
            if(storage!="Invariant FText"&&!config.Reviewed)throw new IOException(UiLanguage.Pick("CSV 包含普通字符串，请先确认已复核用途。","CSV contains ordinary strings. Confirm their purpose has been reviewed."));
            var originalTokens=Tokens.Matches(source).Select(m=>m.Value).Order(StringComparer.Ordinal);
            var translatedTokens=Tokens.Matches(translation).Select(m=>m.Value).Order(StringComparer.Ordinal);
            if(!originalTokens.SequenceEqual(translatedTokens))throw new IOException(UiLanguage.Pick("占位符或标签发生变化，记录：","Placeholders or tags changed on record: ")+line);
            if(Path.GetExtension(asset).ToLowerInvariant() is not (".uasset" or ".umap" or ".uexp"))throw new IOException("Unsupported asset extension: "+asset);
            var expected=Get("source_sha256");if(expected.Length>0&&(expected.Length!=64||!expected.All(Uri.IsHexDigit)))throw new IOException("Invalid source_sha256");
            result.Add(new(line,asset,offset,source,translation,storage,expected));
        }
        if(result.Count>50000)throw new IOException("CSV exceeds 50,000 translated rows");
        return(result,skipped);
    }
    private static async Task<JsonElement> Rebuild(BatchConfig config,string asset,IEnumerable<BatchRow> rows,string? output,CancellationToken token){
        var request=new{input=Path.GetFullPath(Path.Combine(config.Input,asset)),output,version=config.Version,edits=rows.Select(r=>new{r.Offset,r.Source,r.Translation})};
        var temp=Path.Combine(Path.GetTempPath(),"workbench-rebuild-"+Guid.NewGuid().ToString("N")+".json");
        try{
            await ProjectFiles.Save(temp,request,token);
            var text=await ContainerUnpacker.Backend(["workbench-rebuild",temp],"",null,token);
            using var doc=JsonDocument.Parse(text.Trim().Split('\n').Last());return doc.RootElement.Clone();
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static async Task<BatchPreview> Inspect(BatchConfig config,Action<string> log,CancellationToken token){
        if(config.TextMode=="display-map"||StructuredAssets.IsCsv(config.Csv))return await StructuredAssets.Inspect(config,log,token);
        if(OrdinaryTaggedAdapter.Needs(config)){try{return (BatchPreview)await OrdinaryTaggedAdapter.Run(config,false,log,token);}catch(Exception ex)when(ex is not OperationCanceledException){var failed=new BatchPreview();failed.Errors.Add(ex.Message);return failed;}}
        var preview=new BatchPreview();List<BatchRow> rows;
        try{var loaded=Load(config);rows=loaded.Rows;preview.Rows=rows.Count;preview.Skipped=loaded.Skipped;}
        catch(Exception ex){preview.Errors.Add(ex.Message);return preview;}
        foreach(var group in rows.GroupBy(x=>x.Asset,StringComparer.OrdinalIgnoreCase)){
            token.ThrowIfCancellationRequested();string format="",hash="",error="";
            try{
                var file=Path.GetFullPath(Path.Combine(config.Input,group.Key));ProjectFiles.Plain(file);hash=ProjectFiles.Hash(file);
                if(group.Any(r=>r.Sha256.Length>0&&!hash.Equals(r.Sha256,StringComparison.OrdinalIgnoreCase)))throw new IOException("Source SHA256 differs");
                if(group.Select(r=>r.Offset).Distinct().Count()!=group.Count())throw new IOException("Duplicate offsets");
                foreach(var row in group.Where(r=>r.Storage=="Invariant FText")){
                    using var stream=File.OpenRead(file);if(row.Offset<9||row.Offset>stream.Length)throw new IOException("Invariant FText offset");
                    stream.Position=row.Offset-9;var h=new byte[9];stream.ReadExactly(h);
                    if(!h.SequenceEqual(Convert.FromHexString("02000000FF01000000")))throw new IOException("Invariant FText signature differs");
                }
                var result=await Rebuild(config,group.Key,group,null,token);format=result.GetProperty("format").GetString()??"";
            }catch(OperationCanceledException){throw;}catch(Exception ex){error=ex.Message;preview.Errors.Add(group.Key+": "+error);}
            preview.Files.Add(new(group.Key,format,group.Count(),hash,error));log(group.Key);
        }
        if(rows.Count==0)preview.Errors.Add(UiLanguage.Pick("CSV 中没有已填写的译文。","No translated rows in CSV."));
        if(config.Package is not ("none" or "pak" or "iostore"))preview.Errors.Add("Unknown package type");
        if(config.Package=="pak"&&preview.Files.Any(f=>f.Format.StartsWith("Zen")))preview.Errors.Add(UiLanguage.Pick("Zen 资产请选择 IoStore 打包。","Choose IoStore packaging for Zen assets."));
        if(config.Package=="iostore"){
            bool zen=preview.Files.Any(f=>f.Format.StartsWith("Zen")),legacy=preview.Files.Any(f=>f.Format.StartsWith("Legacy"));
            if(zen&&legacy)preview.Errors.Add("Mixed Zen and Legacy inputs need separate projects");
            if(zen&&!File.Exists(config.Container)&&!Directory.Exists(config.Container))preview.Errors.Add(UiLanguage.Pick("Zen 打包需要选择原始 UTOC 或 Paks 目录。","Zen packaging needs the original UTOC or Paks folder."));
            if(legacy&&!Regex.IsMatch(config.Version,@"^UE(?:4_2[5-7]|5_[0-8])$"))preview.Errors.Add(UiLanguage.Pick("Legacy 转 IoStore 需要指定游戏引擎版本。","Legacy to IoStore needs an engine version."));
        }
        if(!Regex.IsMatch(config.Name,@"^[A-Za-z0-9_-]+_P$"))preview.Errors.Add(UiLanguage.Pick("补丁名称需以 _P 结尾，仅使用字母、数字、下划线和横线。","Patch name must end in _P and contain letters, digits, underscores or hyphens."));
        return preview;
    }
    internal static async Task<object> Build(BatchConfig config,Action<string> log,CancellationToken token){
        if(config.TextMode=="display-map"||StructuredAssets.IsCsv(config.Csv))return await StructuredAssets.Build(config,log,token);
        if(OrdinaryTaggedAdapter.Needs(config))return await OrdinaryTaggedAdapter.Run(config,true,log,token);
        var output=ProjectFiles.NewOutput(config.Output,config.Input,File.Exists(config.Container)?Path.GetDirectoryName(config.Container)!:config.Container);
        var csvHash=ProjectFiles.Hash(config.Csv);
        var preview=await Inspect(config,log,token);if(!preview.Ready)throw new IOException(string.Join("\n",preview.Errors));
        var loaded=Load(config);var rows=loaded.Rows;
        if(rows.Count!=preview.Rows||ProjectFiles.Hash(config.Csv)!=csvHash)throw new IOException("CSV changed after preflight");
        var parent=Path.GetDirectoryName(output)!;Directory.CreateDirectory(parent);var staging=Path.Combine(parent,".batch-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(staging);
        try{
            foreach(var group in rows.GroupBy(x=>x.Asset,StringComparer.OrdinalIgnoreCase)){
                token.ThrowIfCancellationRequested();
                var file=Path.Combine(config.Input,group.Key);var expected=preview.Files.Single(f=>f.Asset.Equals(group.Key,StringComparison.OrdinalIgnoreCase)).Sha256;
                if(ProjectFiles.Hash(file)!=expected)throw new IOException("Source changed after preflight");
                ProjectFiles.Copy(file,Path.Combine(staging,"originals",group.Key));
                if(Path.GetExtension(file).Equals(".uexp",StringComparison.OrdinalIgnoreCase)){
                    var peer=Path.ChangeExtension(file,".uasset");if(!File.Exists(peer))peer=Path.ChangeExtension(file,".umap");
                    ProjectFiles.Copy(peer,Path.Combine(staging,"originals",Path.ChangeExtension(group.Key,Path.GetExtension(peer))));
                }
                await Rebuild(config,group.Key,group,Path.Combine(staging,"assets",group.Key),token);
                log(UiLanguage.Pick("已回填：","Rebuilt: ")+group.Key);
            }
            string? package=null;
            if(config.Package!="none"){
                var dir=Path.Combine(staging,"package");Directory.CreateDirectory(dir);package=Path.Combine(dir,config.Name+(config.Package=="pak"?".pak":".utoc"));
                if(config.Package=="pak")await ContainerUnpacker.Backend(["workbench-pack",Path.Combine(staging,"assets"),package],"",log,token);
                else if(preview.Files.All(f=>f.Format.StartsWith("Zen")))await ContainerUnpacker.Backend(["workbench-zen-pack",config.Container,Path.Combine(staging,"assets"),Path.Combine(staging,"originals"),package],ContainerUnpacker.Key(config.Aes),log,token);
                else {
                    await ContainerUnpacker.Backend(["to-zen",Path.Combine(staging,"assets"),package,"--version",config.Version],"",log,token);
                    await ContainerUnpacker.Backend(["verify",package],"",log,token);
                }
            }
            foreach(var file in preview.Files)if(ProjectFiles.Hash(Path.Combine(config.Input,file.Asset))!=file.Sha256)throw new IOException("Source changed during build");
            if(ProjectFiles.Hash(config.Csv)!=csvHash)throw new IOException("CSV changed during build");
            ProjectFiles.Copy(config.Csv,Path.Combine(staging,"translations.csv"));
            var report=new{status="complete",output,edits=rows.Count,files=preview.Files,skipped=loaded.Skipped,package=package==null?null:Path.Combine(output,"package",Path.GetFileName(package)),sourceFilesUnchanged=true,reverseVerified=true};
            await ProjectFiles.Save(Path.Combine(staging,"project.json"),report,token);
            token.ThrowIfCancellationRequested();Directory.Move(staging,output);return report;
        }finally{if(Directory.Exists(staging))Directory.Delete(staging,true);}
    }
}

