using System.Buffers.Binary;
using System.IO;
using System.Text;
namespace ExtractorGui;

// Bind old offset-based candidates to a uniquely identified tagged property before rebuilding.
internal static class OrdinaryTaggedAdapter {
    private static string Header(string file){if(Path.GetExtension(file).Equals(".uexp",StringComparison.OrdinalIgnoreCase)){var head=Path.ChangeExtension(file,".uasset");return File.Exists(head)?head:Path.ChangeExtension(file,".umap");}return file;}
    internal static bool Needs(BatchConfig config){
        if(config.Version.Length==0)return false;
        try{
            foreach(var row in BatchProject.Load(config).Rows.DistinctBy(r=>r.Asset,StringComparer.OrdinalIgnoreCase)){
                var head=Header(Path.Combine(config.Input,row.Asset));ProjectFiles.Plain(head);var tag=File.ReadAllBytes(head);
                if(BinaryPrimitives.ReadUInt32LittleEndian(tag)==0x9e2a83c1&&!new UAssetAPI.UAsset(head,StructuredAssets.Version(config.Version)).HasUnversionedProperties)return true;
            }
        }catch(Exception){return false;}
        return false;
    }
    private static byte[] Encode(string text,bool wide){var data=wide?Encoding.Unicode.GetBytes(text+"\0"):Encoding.UTF8.GetBytes(text+"\0");var result=new byte[data.Length+4];BinaryPrimitives.WriteInt32LittleEndian(result,wide?-data.Length/2:data.Length);data.CopyTo(result,4);return result;}
    internal static async Task<object> Run(BatchConfig config,bool build,Action<string> log,CancellationToken token){
        var sourceCsvHash=ProjectFiles.Hash(config.Csv);var loaded=BatchProject.Load(config);var temp=Path.Combine(Path.GetTempPath(),"tagged-candidates-"+Guid.NewGuid().ToString("N")+".csv");
        try{
            static string Quote(string s)=>"\""+s.Replace("\"","\"\"")+"\"";
            using(var writer=new StreamWriter(temp,false,new UTF8Encoding(true))){
                writer.WriteLine("asset,offset,source,translation,storage,structured_id,locator,category,export,row,field,context,engine_version,source_sha256,companion_sha256");
                foreach(var group in loaded.Rows.GroupBy(r=>r.Asset,StringComparer.OrdinalIgnoreCase)){
                    token.ThrowIfCancellationRequested();var file=Path.Combine(config.Input,group.Key);ProjectFiles.Plain(file);var hash=ProjectFiles.Hash(file);
                    if(group.Any(r=>r.Sha256.Length==0||!r.Sha256.Equals(hash,StringComparison.OrdinalIgnoreCase)))throw new IOException("Original candidate SHA256 missing or changed");
                    var head=Header(file);ProjectFiles.Plain(head);var asset=new UAssetAPI.UAsset(head,StructuredAssets.Version(config.Version));
                    if(asset.HasUnversionedProperties)throw new IOException("Separate tagged and unversioned candidates into different jobs");
                    var entries=StructuredAssets.Entries(StructuredAssets.Json(asset));var data=File.ReadAllBytes(file);var relative=Path.GetRelativePath(config.Input,head).Replace('\\','/');
                    var peerHashes=StructuredAssets.Hashes(head);var seen=new HashSet<long>();
                    foreach(var row in group){
                        if(!seen.Add(row.Offset))throw new IOException("Duplicate candidate offset");
                        if(row.Offset<0||row.Offset>data.Length-4)throw new IOException("Candidate offset out of bounds");
                        bool wide=BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan((int)row.Offset))<0;var encoded=Encode(row.Source,wide);
                        if(!data.AsSpan((int)row.Offset).StartsWith(encoded))throw new IOException("Candidate source or offset differs");
                        var matches=entries.Where(e=>e.Source==row.Source&&e.Kind!="Blueprint display text").ToList();
                        if(matches.Count!=1)throw new IOException("Candidate has multiple or no property matches; use the structured worksheet: "+row.Source);
                        int occurrences=0;
                        foreach(bool representation in new[]{false,true}){var pattern=Encode(row.Source,representation);int at=0;while(at<=data.Length-pattern.Length){int found=data.AsSpan(at).IndexOf(pattern);if(found<0)break;occurrences++;at+=found+pattern.Length;}}
                        if(occurrences!=1)throw new IOException("Candidate serialized value is ambiguous; use the structured worksheet");
                        var e=matches[0];writer.WriteLine(string.Join(",",new[]{relative,row.Offset.ToString(System.Globalization.CultureInfo.InvariantCulture),row.Source,row.Translation,e.Kind,relative+"|"+e.Locator,e.Locator,e.Category,e.Export,e.Row,e.Field,e.Context,config.Version,ProjectFiles.Hash(head),peerHashes}.Select(Quote)));
                    }
                    if(ProjectFiles.Hash(file)!=hash||StructuredAssets.Hashes(head)!=peerHashes)throw new IOException("Source changed while binding candidates");
                }
            }
            var adapted=config with{Csv=temp};log(UiLanguage.Pick("普通候选已绑定到唯一属性，使用结构化重建。","Ordinary candidates bound to unique properties for structural rebuilding."));
            if(!build){var preview=await StructuredAssets.Inspect(adapted,log,token);preview.Skipped=loaded.Skipped;return preview;}
            var result=await StructuredAssets.Build(adapted,log,token);
            if(ProjectFiles.Hash(config.Csv)!=sourceCsvHash)throw new IOException("Original candidate CSV changed during build");
            ProjectFiles.Copy(config.Csv,Path.Combine(config.Output,"ordinary-input.csv"));return result;
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
