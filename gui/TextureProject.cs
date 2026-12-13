using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ExtractorGui;

public record TextureChoice(string Path,int ExportIndex=0);
public record TextureConfig(string Input="",string Output="",string Version="UE5_6",List<TextureChoice>? Selection=null);
public record TextureEntry(string Path,int ExportIndex,string Name,int Width,int Height,string Format,int Mips,bool Candidate,bool Supported,string Thumbnail,string Error);
public record TextureSource(string Path,string Sha256);
public record TextureImage(string Path,int ExportIndex,string Png,string PngSha256,int Width,int Height,string Format);
public record TextureManifest(string Source,string Version,List<TextureSource> Sources,List<TextureImage> Images,int Schema=1);

internal static class TextureProject {
    private static string L(string zh,string en)=>UiLanguage.Pick(zh,en);
    private static readonly Regex LikelyText=new(@"sign|poster|board|label|notice|warning|instruction|manual|paper|clue|book|cover|menu|title|logo|text(?!ure)|letter|screen|display|ticket|receipt|banner|newspaper|map|牌|标|纸|菜单",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static string Root(string input){var root=Path.GetFullPath(input);ProjectFiles.Plain(root);if(!Directory.Exists(root))throw new DirectoryNotFoundException(root);return root;}
    private static void Budget(CookedTexture texture){if((long)texture.Width*texture.Height>32L*1024*1024)throw new IOException(L("图片超过 32 百万像素的处理预算。","The image exceeds the 32 megapixel processing budget."));}
    internal static string Mount(string file){
        var path=Path.GetFullPath(file).Replace('\\','/');var parts=path.Split('/');int content=Array.FindIndex(parts,p=>p.Equals("Content",StringComparison.OrdinalIgnoreCase));
        if(content<2)throw new IOException(L("图片资源需要保留项目名和 Content 目录。","Texture resources must retain the project name and Content directory."));
        int first=content-1;int plugins=Array.FindIndex(parts,0,content,p=>p.Equals("Plugins",StringComparison.OrdinalIgnoreCase));if(plugins>=2)first=plugins-1;
        return ProjectFiles.Relative(string.Join('/',parts.Skip(first)));
    }
    internal static object Scan(TextureConfig config,Action<string> log,CancellationToken token){
        var root=Root(config.Input);StructuredAssets.Version(config.Version);var entries=new List<TextureEntry>();var issues=new List<object>();int scanned=0;
        foreach(var file in ProjectFiles.Files(root).Where(p=>Path.GetExtension(p).Equals(".uasset",StringComparison.OrdinalIgnoreCase))){
            token.ThrowIfCancellationRequested();scanned++;if(scanned%100==0)log(L("已扫描资源：","Assets scanned: ")+scanned);
            if(!CookedTexture.MayContain(file))continue;var relative=ProjectFiles.Relative(Path.GetRelativePath(root,file));
            try{
                foreach(var (index,name) in CookedTexture.Exports(file,config.Version)){
                    token.ThrowIfCancellationRequested();bool candidate=!relative.StartsWith("Engine/",StringComparison.OrdinalIgnoreCase)&&LikelyText.IsMatch(relative);
                    try{
                        var texture=CookedTexture.Open(file,config.Version,index);Budget(texture);Mount(file);
                        var mip=texture.Mips.LastOrDefault(m=>Math.Max(m.Width,m.Height)>=128)??texture.Mips[0];
                        var rgba=TexturePixels.Decode(texture.Read(mip),mip.Width,mip.Height,texture.Format);
                        var thumbnail="data:image/png;base64,"+Convert.ToBase64String(TexturePixels.Png(rgba,mip.Width,mip.Height,128));
                        entries.Add(new(relative,index,name,texture.Width,texture.Height,texture.Format,texture.Mips.Count,candidate,true,thumbnail,""));
                    }catch(Exception ex)when(ex is not OperationCanceledException and not OutOfMemoryException){entries.Add(new(relative,index,name,0,0,"",0,candidate,false,"",ex.Message));}
                    if(entries.Count>=10000)throw new IOException(L("图片数量达到 10,000，请缩小扫描目录。","Image count reached 10,000. Choose a smaller folder."));
                }
            }catch(OperationCanceledException){throw;}
            catch(Exception ex)when(ex is not OutOfMemoryException){if(entries.Count>=10000)throw;issues.Add(new{path=relative,error=ex.Message});}
        }
        log(L("图片扫描完成：","Image scan complete: ")+entries.Count);
        return new{input=root,version=config.Version,scanned,entries=entries.OrderByDescending(e=>e.Candidate).ThenBy(e=>e.Path,StringComparer.OrdinalIgnoreCase),issues};
    }
    internal static object Preview(TextureConfig config,CancellationToken token){
        var input=Root(config.Input);var selection=config.Selection??[];if(selection.Count!=1)throw new IOException("Select one image for preview.");
        var item=selection[0];var texture=CookedTexture.Open(Path.Combine(input,ProjectFiles.Relative(item.Path)),config.Version,item.ExportIndex);Budget(texture);token.ThrowIfCancellationRequested();
        var mip=texture.Mips.LastOrDefault(m=>Math.Max(m.Width,m.Height)>=1600)??texture.Mips[0];
        var rgba=TexturePixels.Decode(texture.Read(mip),mip.Width,mip.Height,texture.Format);token.ThrowIfCancellationRequested();
        return new{path=item.Path,exportIndex=item.ExportIndex,preview="data:image/png;base64,"+Convert.ToBase64String(TexturePixels.Png(rgba,mip.Width,mip.Height,1600))};
    }
    internal static async Task<object> Export(TextureConfig config,Action<string> log,CancellationToken token){
        var input=Root(config.Input);var output=ProjectFiles.NewOutput(config.Output,input);var selected=config.Selection??[];
        if(selected.Count is <1 or >2000)throw new IOException(L("请选择 1 至 2,000 张图片。","Select between 1 and 2,000 images."));
        string parent=Path.GetDirectoryName(output)!;Directory.CreateDirectory(parent);var staging=Path.Combine(parent,".textures-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(staging);
        try{
            var sources=new Dictionary<string,TextureSource>(StringComparer.OrdinalIgnoreCase);var images=new List<TextureImage>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var mounted=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var choice in selected){
                token.ThrowIfCancellationRequested();var relative=ProjectFiles.Relative(choice.Path);if(!seen.Add(relative+"#"+choice.ExportIndex))throw new IOException("Duplicate texture selection.");
                var file=Path.Combine(input,relative);var mount=Mount(file);if(!mounted.Add(mount+"#"+choice.ExportIndex))throw new IOException(L("目录中出现相同资源路径，请选择单个解包目录。","Duplicate mounted asset paths. Choose a single unpacked directory."));var texture=CookedTexture.Open(file,config.Version,choice.ExportIndex);Budget(texture);
                foreach(var peer in CookedTexture.Peers(file)){
                    var target=Path.ChangeExtension(mount,Path.GetExtension(peer));var hash=ProjectFiles.Hash(peer);
                    if(sources.TryGetValue(target,out var existing)){if(existing.Sha256!=hash)throw new IOException(L("原资源路径冲突：","Conflicting original asset path: ")+target);}
                    else{ProjectFiles.Copy(peer,Path.Combine(staging,"originals",target));sources.Add(target,new(target,hash));}
                }
                // Decode the immutable snapshot, so a source update cannot mix metadata and pixels.
                texture=CookedTexture.Open(Path.Combine(staging,"originals",mount),config.Version,choice.ExportIndex);
                var mip=texture.Mips[0];var rgba=TexturePixels.Decode(texture.Read(mip),mip.Width,mip.Height,texture.Format);
                var png=Path.ChangeExtension(mount,choice.ExportIndex==0?".png":".export-"+choice.ExportIndex+".png");var destination=Path.Combine(staging,"png",png);Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                await File.WriteAllBytesAsync(destination,TexturePixels.Png(rgba,mip.Width,mip.Height),token);
                images.Add(new(mount,choice.ExportIndex,png,ProjectFiles.Hash(destination),texture.Width,texture.Height,texture.Format));log(mount);
                foreach(var peer in CookedTexture.Peers(file))if(ProjectFiles.Hash(peer)!=sources[Path.ChangeExtension(mount,Path.GetExtension(peer))].Sha256)throw new IOException(L("原资源在导出期间发生变化。","An original asset changed during export."));
            }
            await ProjectFiles.Save(Path.Combine(staging,"textures.json"),new TextureManifest(input,config.Version,sources.Values.ToList(),images),token);
            token.ThrowIfCancellationRequested();Directory.Move(staging,output);return new{output,pngDirectory=Path.Combine(output,"png"),images=images.Count,version=config.Version};
        }finally{if(Directory.Exists(staging))Directory.Delete(staging,true);}
    }
    private static TextureManifest Read(string root,CancellationToken token){
        var file=Path.Combine(root,"textures.json");ProjectFiles.Plain(file);if(new FileInfo(file).Length>8*1024*1024)throw new IOException("Image manifest exceeds its size limit.");
        var manifest=JsonSerializer.Deserialize<TextureManifest>(System.IO.File.ReadAllText(file),ProjectFiles.Json)??throw new IOException("Invalid image project.");
        if(manifest.Schema!=1||manifest.Images==null||manifest.Sources==null||manifest.Images.Count is <1 or >2000||manifest.Sources.Count>8000)throw new IOException("Unsupported image project.");StructuredAssets.Version(manifest.Version);
        var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var source in manifest.Sources){token.ThrowIfCancellationRequested();var relative=ProjectFiles.Relative(source.Path);if(!paths.Add(relative))throw new IOException("Duplicate image source.");var original=Path.Combine(root,"originals",relative);ProjectFiles.Plain(original);if(ProjectFiles.Hash(original)!=source.Sha256)throw new IOException(L("原图片资源副本已变化：","An original texture snapshot has changed: ")+relative);}
        var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var pngs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var image in manifest.Images){
            var relative=ProjectFiles.Relative(image.Path);var png=ProjectFiles.Relative(image.Png);
            if(!paths.Contains(relative)||!ids.Add(relative+"#"+image.ExportIndex)||!pngs.Add(png)||!png.EndsWith(".png",StringComparison.OrdinalIgnoreCase))throw new IOException("Invalid image project entry.");
            ProjectFiles.Plain(Path.Combine(root,"png",png));
            foreach(var peer in CookedTexture.Peers(Path.Combine(root,"originals",relative)))if(!paths.Contains(ProjectFiles.Relative(Path.GetRelativePath(Path.Combine(root,"originals"),peer))))throw new IOException("Untracked texture companion.");
        }
        return manifest;
    }
    internal static async Task<object> Build(TextureConfig config,Action<string> log,CancellationToken token){
        var root=Root(config.Input);var manifest=Read(root,token);var output=ProjectFiles.NewOutput(config.Output,root);
        var edits=manifest.Images.Select(i=>(Image:i,Png:Path.Combine(root,"png",i.Png))).Select(e=>(e.Image,e.Png,Hash:ProjectFiles.Hash(e.Png))).Where(e=>e.Hash!=e.Image.PngSha256).ToArray();
        if(edits.Length==0)throw new IOException(L("没有修改过的 PNG，请先编辑并保存图片。","No PNG files have changed. Edit and save an image first."));
        string parent=Path.GetDirectoryName(output)!;Directory.CreateDirectory(parent);var staging=Path.Combine(parent,".texture-build-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(staging);
        try{
            var ranges=new Dictionary<string,List<(long Offset,int Size,string Hash)>>(StringComparer.OrdinalIgnoreCase);
            foreach(var edit in edits){
                token.ThrowIfCancellationRequested();var image=edit.Image;var original=Path.Combine(root,"originals",image.Path);var target=Path.GetFullPath(Path.Combine(staging,"assets",image.Path));
                var texture=CookedTexture.Open(original,manifest.Version,image.ExportIndex);Budget(texture);
                if(texture.Width!=image.Width||texture.Height!=image.Height||texture.Format!=image.Format)throw new IOException("Image manifest differs from the original resource.");
                foreach(var peer in CookedTexture.Peers(original)){var dest=Path.ChangeExtension(target,Path.GetExtension(peer));if(!System.IO.File.Exists(dest))ProjectFiles.Copy(peer,dest);}
                var pixels=TexturePixels.LoadPng(edit.Png,texture.Width,texture.Height);int width=texture.Width,height=texture.Height;
                foreach(var mip in texture.Mips){
                    pixels=TexturePixels.Resize(pixels,width,height,mip.Width,mip.Height,token);width=mip.Width;height=mip.Height;
                    var encoded=await TexturePixels.Encode(pixels,width,height,texture.Format,token);if(encoded.Length!=mip.Size)throw new IOException("Encoded mip size differs.");
                    var destination=Path.ChangeExtension(target,mip.Extension);if(!ranges.TryGetValue(destination,out var spans))ranges[destination]=spans=[];
                    if(spans.Any(s=>mip.Offset<s.Offset+s.Size&&s.Offset<mip.Offset+mip.Size))throw new IOException("Overlapping replacement textures.");
                    spans.Add((mip.Offset,mip.Size,Convert.ToHexString(SHA256.HashData(encoded))));
                    using var stream=new FileStream(destination,FileMode.Open,FileAccess.Write,FileShare.None);stream.Position=mip.Offset;await stream.WriteAsync(encoded,token);
                }
                var after=CookedTexture.Open(target,manifest.Version,image.ExportIndex);if(after.Format!=texture.Format||!after.Mips.SequenceEqual(texture.Mips))throw new IOException("Texture layout changed during replacement.");
                if(ProjectFiles.Hash(edit.Png)!=edit.Hash)throw new IOException(L("PNG 在生成期间发生变化：","PNG changed during generation: ")+image.Png);log(image.Path);
            }
            // Check both every written block and every untouched byte, including package metadata and other exports.
            foreach(var file in ProjectFiles.Files(Path.Combine(staging,"assets"))){
                token.ThrowIfCancellationRequested();var original=Path.Combine(root,"originals",Path.GetRelativePath(Path.Combine(staging,"assets"),file));
                using var source=System.IO.File.OpenRead(original);using var destination=System.IO.File.OpenRead(file);if(source.Length!=destination.Length)throw new IOException("Texture companion size changed.");
                var changes=ranges.GetValueOrDefault(file,[]).OrderBy(s=>s.Offset).ToArray();long cursor=0;
                foreach(var span in changes){Compare(source,destination,cursor,span.Offset-cursor,token);destination.Position=span.Offset;var bytes=new byte[span.Size];destination.ReadExactly(bytes);if(Convert.ToHexString(SHA256.HashData(bytes))!=span.Hash)throw new IOException("Texture payload readback differs.");cursor=span.Offset+span.Size;}
                Compare(source,destination,cursor,source.Length-cursor,token);
            }
            Read(root,token);foreach(var edit in edits)if(ProjectFiles.Hash(edit.Png)!=edit.Hash)throw new IOException("PNG changed during generation.");
            var result=new{output,assets=Path.Combine(output,"assets"),images=edits.Length,version=manifest.Version};await ProjectFiles.Save(Path.Combine(staging,"images.json"),result,token);
            token.ThrowIfCancellationRequested();Directory.Move(staging,output);return result;
        }finally{if(Directory.Exists(staging))Directory.Delete(staging,true);}
    }
    private static void Compare(Stream a,Stream b,long offset,long count,CancellationToken token){
        a.Position=b.Position=offset;var x=new byte[65536];var y=new byte[65536];while(count>0){token.ThrowIfCancellationRequested();int n=(int)Math.Min(count,x.Length);a.ReadExactly(x.AsSpan(0,n));b.ReadExactly(y.AsSpan(0,n));if(!x.AsSpan(0,n).SequenceEqual(y.AsSpan(0,n)))throw new IOException("Unrelated texture bytes changed.");count-=n;}
    }
}
