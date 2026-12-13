using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

namespace ExtractorGui;

public record OfflineFontConfig(string Input="",string Output="",string Replacement="",string TextFile="",string Characters="",string Version="",string[]? TargetAssets=null,int AtlasSize=4096,int FontSize=0,string RenderMode="auto",string Package="none",string Name="Fonts_P",bool SkipSupplementary=true);
public record OfflineFontItem(string Path,bool Supported,string Format,string Mode,int Height,int Pages,int Glyphs,string Sha256,string Error);
public sealed class OfflineFontPreview {
    public List<OfflineFontItem> Fonts {get;set;}=[];
    public List<string> Errors {get;set;}=[];
    public int Characters {get;set;}
    public string[] SkippedCharacters {get;set;}=[];
    public bool Ready=>Fonts.Any(f=>f.Supported)&&Errors.Count==0;
}
internal static class OfflineFontProject {
    private static string CachedTypeface(string source){
        var bytes=FontProject.FontBytes(File.ReadAllBytes(source),out _);var hash=Convert.ToHexString(SHA256.HashData(bytes));
        var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UE4TextWorkbench","font-cache");ProjectFiles.Plain(folder);Directory.CreateDirectory(folder);
        var path=Path.Combine(folder,hash+(bytes.AsSpan(0,4).SequenceEqual("OTTO"u8)?".otf":".ttf"));ProjectFiles.Plain(path);
        if(File.Exists(path)){if(!SHA256.HashData(File.ReadAllBytes(path)).SequenceEqual(SHA256.HashData(bytes)))throw new IOException("Cached font content differs.");return path;}
        var temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";File.WriteAllBytes(temporary,bytes);File.Move(temporary,path,true);return path;
    }
    private static string MountPath(string root,string relative){
        var parts=relative.Replace('\\','/').Split('/');if(parts.Length>=3&&parts[1].Equals("Content",StringComparison.OrdinalIgnoreCase))return ProjectFiles.Relative(relative);
        var directory=new DirectoryInfo(Path.GetFullPath(root));
        if(directory.Name.Equals("Content",StringComparison.OrdinalIgnoreCase)&&directory.Parent!=null)return ProjectFiles.Relative(directory.Parent.Name+"/Content/"+relative);
        if(parts.Length>=2&&parts[0].Equals("Content",StringComparison.OrdinalIgnoreCase))return ProjectFiles.Relative(directory.Name+"/"+relative);
        throw new IOException(UiLanguage.Pick("资源目录需要保留顶层目录与 Content 层级，或直接选择 Content 目录。","Retain the project root and Content hierarchy, or select the Content folder."));
    }
    internal static OfflineFontPreview Scan(OfflineFontConfig config,Action<string> log,CancellationToken token){
        StructuredAssets.Version(config.Version);var root=Path.GetFullPath(config.Input);ProjectFiles.Plain(root);if(!Directory.Exists(root))throw new DirectoryNotFoundException(root);
        var result=new OfflineFontPreview();int scanned=0;
        IEnumerable<string> Files()=>config.TargetAssets==null?ProjectFiles.Files(root).Where(p=>Path.GetExtension(p).Equals(".uasset",StringComparison.OrdinalIgnoreCase)):config.TargetAssets.Distinct(StringComparer.OrdinalIgnoreCase).Select(p=>Path.Combine(root,ProjectFiles.Relative(p)));
        foreach(var file in Files()){
            token.ThrowIfCancellationRequested();ProjectFiles.Plain(file);var relative=Path.GetRelativePath(root,file).Replace('\\','/');
            try{
                if(!OfflineFontAsset.IsFontHeader(file,config.Version))continue;
                var font=OfflineFontAsset.Open(file,config.Version);var characters=(UAssetAPI.PropertyTypes.Objects.ArrayPropertyData)OfflineFontAsset.Get(font.Font,"Characters")!;
                MountPath(root,relative);
                result.Fonts.Add(new(relative,true,font.Target.Format,font.Mode,font.PixelHeight,font.Textures.Count,characters.Value.Length,StructuredAssets.Hashes(file),""));log(relative);
            }catch(OperationCanceledException){throw;}catch(Exception ex){result.Fonts.Add(new(relative,false,"","",0,0,0,"",ex.Message));}
            if(++scanned%100==0)log(UiLanguage.Pick("已检查资源：","Inspected assets: ")+scanned);
        }
        if(!result.Fonts.Any(f=>f.Supported))result.Errors.Add(UiLanguage.Pick("未发现可处理的离线字库，请检查资源目录和引擎版本。","No supported offline fonts were found. Check the asset folder and engine version."));
        return result;
    }
    private static HashSet<char> Characters(OfflineFontConfig config,HashSet<string>? skipped=null){
        var result=new HashSet<char>(Enumerable.Range(32,95).Select(i=>(char)i));
        void Add(string text){foreach(var rune in text.EnumerateRunes()){if(rune.Value>65535){if(!config.SkipSupplementary)throw new IOException(UiLanguage.Pick("离线 Font 字符映射支持 BMP 范围，请移除补充平面字符。","Offline Font character maps support BMP characters. Remove supplementary-plane characters."));skipped?.Add(rune.ToString());continue;}char c=(char)rune.Value;if(!char.IsControl(c)&&c is not ('\uFE0E' or '\uFE0F'))result.Add(c);}}
        Add(config.Characters);
        if(config.TextFile.Length>0){
            ProjectFiles.Plain(config.TextFile);if(new FileInfo(config.TextFile).Length>64*1024*1024)throw new IOException("Character input exceeds 64 MiB.");
            switch(Path.GetExtension(config.TextFile).ToLowerInvariant()){
                case ".locres":foreach(var entry in LocresDocument.Read(config.TextFile).Entries)Add(entry.Text);break;
                case ".csv":using(var rows=CsvRecords.Read(config.TextFile).GetEnumerator()){
                    if(!rows.MoveNext())throw new IOException("Character CSV is empty.");var headers=rows.Current;int column=Array.FindIndex(headers,h=>h.Equals("translation",StringComparison.OrdinalIgnoreCase));if(column<0)column=Array.FindIndex(headers,h=>h.Equals("text",StringComparison.OrdinalIgnoreCase)||h.Equals("source",StringComparison.OrdinalIgnoreCase));if(column<0)throw new IOException("Character CSV needs translation, text, or source.");while(rows.MoveNext()){if(rows.Current.Length!=headers.Length)throw new IOException("Character CSV column count differs.");Add(rows.Current[column]);}}
                    break;
                case ".txt":Add(File.ReadAllText(config.TextFile));break;
                default:throw new IOException("Choose a Locres, CSV, or UTF-8 text file for the character set.");
            }
        }
        return result;
    }
    internal static async Task<OfflineFontPreview> Inspect(OfflineFontConfig config,Action<string> log,CancellationToken token){
        var result=Scan(config,log,token);
        try{
            if(config.TargetAssets is {Length:0})throw new IOException("Select at least one offline font.");
            if(config.TargetAssets!=null&&result.Fonts.Any(f=>!f.Supported))throw new IOException("One or more selected fonts need a different asset layout.");
            ProjectFiles.NewOutput(config.Output,config.Input);
            ProjectFiles.Plain(config.Replacement);var format=FontProject.Format(config.Replacement);if(!format.Supported)throw new IOException(format.Format);
            if(config.AtlasSize is <256 or >8192||(config.AtlasSize&(config.AtlasSize-1))!=0||config.FontSize is <0 or >128||(config.FontSize is >0 and <8))throw new IOException("Invalid atlas or font size.");
            if(config.Package is not ("none" or "pak" or "iostore")||config.RenderMode is not ("auto" or "alpha" or "gray" or "distance-field"))throw new IOException("Unknown font output mode.");
            if(!Regex.IsMatch(config.Name,@"^[A-Za-z0-9_-]+_P$"))throw new IOException("Patch name must end in _P.");
            var skipped=new HashSet<string>();var chars=Characters(config,skipped);result.Characters=chars.Count;result.SkippedCharacters=skipped.Order(StringComparer.Ordinal).ToArray();
            var typeface=CachedTypeface(config.Replacement);foreach(var size in result.Fonts.Where(f=>f.Supported).Select(f=>config.FontSize==0?f.Height:config.FontSize).Distinct()){await OfflineFontRasterizer.Render(typeface,chars,size,config.AtlasSize,token);}
        }catch(OperationCanceledException){throw;}catch(Exception ex){result.Errors.Add(ex.Message);}
        return result;
    }
    internal static async Task<object> Build(OfflineFontConfig config,Action<string> log,CancellationToken token){
        var output=ProjectFiles.NewOutput(config.Output,config.Input);var preview=await Inspect(config,log,token);if(!preview.Ready)throw new IOException(string.Join("\n",preview.Errors));
        var parent=Path.GetDirectoryName(output)!;Directory.CreateDirectory(parent);var stage=Path.Combine(parent,".offline-font-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
        string sourceHash=ProjectFiles.Hash(config.Replacement),textHash=config.TextFile.Length>0?ProjectFiles.Hash(config.TextFile):"";var chars=Characters(config);
        try{
            var ttf=CachedTypeface(config.Replacement);var cache=new Dictionary<int,OfflineFontRasterizer.Atlas>();var results=new List<object>();
            foreach(var item in preview.Fonts.Where(f=>f.Supported)){
                token.ThrowIfCancellationRequested();string source=Path.Combine(config.Input,item.Path);if(StructuredAssets.Hashes(source)!=item.Sha256)throw new IOException("Source font resource changed after preflight.");
                var asset=OfflineFontAsset.Open(source,config.Version);int height=config.FontSize==0?item.Height:config.FontSize;
                if(!cache.TryGetValue(height,out var atlas)){log(UiLanguage.Pick("正在绘制字体图集…","Rendering font atlas…"));atlas=await OfflineFontRasterizer.Render(ttf,chars,height,config.AtlasSize,token);cache[height]=atlas;}
                var mount=MountPath(config.Input,item.Path);var dest=Path.Combine(stage,"assets",mount);asset.Replace(atlas,config.RenderMode,dest,config.Package=="iostore");
                foreach(var suffix in new[]{".uasset",".uexp",".ubulk",".uptnl"}){var peer=Path.ChangeExtension(source,suffix);if(File.Exists(peer)){ProjectFiles.Copy(peer,Path.Combine(stage,"originals",Path.ChangeExtension(mount,suffix)));if(suffix is ".ubulk" or ".uptnl")ProjectFiles.Copy(peer,Path.ChangeExtension(dest,suffix));}}
                var image=Path.Combine(stage,"atlases",Path.ChangeExtension(mount,".png"));Directory.CreateDirectory(Path.GetDirectoryName(image)!);OfflineFontRasterizer.SavePreview(atlas,image);
                if(StructuredAssets.Hashes(source)!=item.Sha256)throw new IOException("Source font resource changed during generation.");results.Add(new{asset=item.Path,characters=atlas.Glyphs.Count,width=atlas.Width,height=atlas.Height,mode=config.RenderMode=="auto"?item.Mode:config.RenderMode,sourceSha256=item.Sha256});log(item.Path);
            }
            string? package=null;
            if(config.Package!="none"){
                var mod=Path.Combine(stage,"mod");Directory.CreateDirectory(mod);package=Path.Combine(mod,config.Name+(config.Package=="pak"?".pak":".utoc"));
                if(config.Package=="pak")await ContainerUnpacker.Backend(["workbench-pack",Path.Combine(stage,"assets"),package,"--version",config.Version.StartsWith("UE4_",StringComparison.Ordinal)?"V9":"V11"],"",log,token);
                else{await ContainerUnpacker.Backend(["to-zen",Path.Combine(stage,"assets"),package,"--version",config.Version],"",log,token);await ContainerUnpacker.Backend(["verify",package],"",log,token);var empty=Path.Combine(stage,".companion");Directory.CreateDirectory(empty);var pak=Path.Combine(stage,"companion.pak");await ContainerUnpacker.Backend(["workbench-pack",empty,pak],"",log,token);File.Move(pak,Path.ChangeExtension(package,".pak"),true);Directory.Delete(empty);}
            }
            if(ProjectFiles.Hash(config.Replacement)!=sourceHash||(config.TextFile.Length>0&&ProjectFiles.Hash(config.TextFile)!=textHash))throw new IOException("Font or character input changed during generation.");
            var result=new{status="complete",output,fonts=results.Count,items=results,characters=chars.Count,skippedCharacters=preview.SkippedCharacters,package=package==null?null:Path.Combine(output,"mod",Path.GetFileName(package)),sourceFilesUnchanged=true,mode="offline"};
            await ProjectFiles.Save(Path.Combine(stage,"font-build.json"),result,token);token.ThrowIfCancellationRequested();Directory.Move(stage,output);return result;
        }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
    }
}
