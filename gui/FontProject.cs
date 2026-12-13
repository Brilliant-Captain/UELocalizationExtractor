using System.Buffers.Binary;
using System.IO;
using System.Text;
using System.Text.Json;
namespace ExtractorGui;
public record FontEntry(string Path,string Sha256,long Bytes,string Format,bool Supported);
public record FontManifest(string Source,List<FontEntry> Fonts,int Schema=1);
public record FontConfig(string Input="",string Output="",string Replacement="",bool Pack=true);
internal static class FontProject {
    private static uint U32(byte[] b,int o)=>BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(o,4));
    internal static byte[] FontBytes(byte[] data,out bool wrapped){
        wrapped=data.Length>=20&&BinaryPrimitives.ReadUInt32LittleEndian(data)==data.Length-8&&data.AsSpan(data.Length-4).SequenceEqual(new byte[4]);
        return wrapped?data.AsSpan(4,data.Length-8).ToArray():data;
    }
    internal static (string Format,bool Supported) Format(string path){
        var size=new FileInfo(path).Length;if(size<12||size>256*1024*1024)return("Invalid font size",false);
        var b=FontBytes(File.ReadAllBytes(path),out var wrapped);var magic=Encoding.ASCII.GetString(b,0,4);
        if(magic=="ttcf")return("TTC collection: select/convert one face first",false);
        if(U32(b,0)!=0x10000&&magic!="OTTO"&&magic!="true")return("Unsupported or wrapped font data",false);
        var n=BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(4,2));
        if(n==0||n>4096||12+n*16>b.Length)return("Invalid SFNT directory",false);
        var tags=new HashSet<string>();
        for(int i=0;i<n;i++){
            int at=12+16*i;var tag=Encoding.ASCII.GetString(b,at,4);uint offset=U32(b,at+8),length=U32(b,at+12);
            if(!tags.Add(tag)||offset>b.Length||length>b.Length-offset)return("Invalid SFNT table bounds",false);
        }
        if(!new[]{"head","cmap","maxp","name"}.All(tags.Contains))return("Missing required font tables",false);
        return((wrapped?"UE-UFONT / ":"")+(magic=="OTTO"?"OpenType/CFF":"TrueType/SFNT"),true);
    }
    internal static async Task<FontManifest> Collect(string input,string output,Action<string>? log,CancellationToken token,string? recordedSource=null){
        input=Path.GetFullPath(input);output=ProjectFiles.NewOutput(output,input);
        if(!Directory.Exists(input))throw new DirectoryNotFoundException(input);
        // Recollecting a font workspace must retain manifest paths, not its originals/ backup layer.
        var existing=File.Exists(Path.Combine(input,"fonts.json"))?Read(input):null;
        var files=existing==null
            ?ProjectFiles.Files(input).Where(p=>Path.GetExtension(p).Equals(".ufont",StringComparison.OrdinalIgnoreCase)).Select(p=>(File:p,Relative:ProjectFiles.Relative(Path.GetRelativePath(input,p))))
            :existing.Fonts.Select(f=>(File:Path.Combine(input,"originals",ProjectFiles.Relative(f.Path)),Relative:ProjectFiles.Relative(f.Path)));
        var sources=files.OrderBy(f=>f.Relative,StringComparer.OrdinalIgnoreCase).ToArray();
        var parent=Path.GetDirectoryName(output)!;Directory.CreateDirectory(parent);var staging=Path.Combine(parent,".fonts-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(staging);
        try{
            var entries=new List<FontEntry>();
            foreach(var (file,rel) in sources){token.ThrowIfCancellationRequested();var kind=Format(file);var hash=ProjectFiles.Hash(file);ProjectFiles.Copy(file,Path.Combine(staging,"originals",rel));if(ProjectFiles.Hash(file)!=hash)throw new IOException("Source font changed during collection.");entries.Add(new(rel,hash,new FileInfo(file).Length,kind.Format,kind.Supported));log?.Invoke(rel);}
            var manifest=new FontManifest(recordedSource??existing?.Source??input,entries);await ProjectFiles.Save(Path.Combine(staging,"fonts.json"),manifest,token);
            token.ThrowIfCancellationRequested();Directory.Move(staging,output);return manifest;
        }finally{if(Directory.Exists(staging))Directory.Delete(staging,true);}
    }
    internal static FontManifest Read(string folder){
        ProjectFiles.Plain(folder);var path=Path.Combine(folder,"fonts.json");
        var manifest=JsonSerializer.Deserialize<FontManifest>(File.ReadAllText(path),ProjectFiles.Json)??throw new IOException("Invalid font project");
        if(manifest.Schema!=1)throw new IOException("Unsupported font project");
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var font in manifest.Fonts){var rel=ProjectFiles.Relative(font.Path);if(!seen.Add(rel))throw new IOException("Duplicate font path");var file=Path.Combine(folder,"originals",rel);ProjectFiles.Plain(file);if(ProjectFiles.Hash(file)!=font.Sha256)throw new IOException("Original font hash mismatch: "+rel);}
        return manifest;
    }
    internal static async Task<object> Replace(FontConfig config,Action<string> log,CancellationToken token){
        var source=Path.GetFullPath(config.Input);var manifest=Read(source);var output=ProjectFiles.NewOutput(config.Output,source);
        if(manifest.Fonts.Count==0)throw new IOException(UiLanguage.Pick("字体工程中没有 .ufont 文件。","No .ufont files in this project."));
        ProjectFiles.Plain(config.Replacement);var replacement=Format(config.Replacement);if(!replacement.Supported)throw new IOException(replacement.Format);
        if(manifest.Fonts.Any(f=>!f.Supported))throw new IOException(UiLanguage.Pick("部分原字体不是可直接替换的 SFNT 格式，请先查看清单。","Some original fonts need a format adapter; review the list first."));
        var hash=ProjectFiles.Hash(config.Replacement);
        var replacementData=FontBytes(File.ReadAllBytes(config.Replacement),out _);
        var parent=Path.GetDirectoryName(output)!;Directory.CreateDirectory(parent);var staging=Path.Combine(parent,".font-replace-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(staging);
        try{
            foreach(var font in manifest.Fonts){
                token.ThrowIfCancellationRequested();var original=File.ReadAllBytes(Path.Combine(source,"originals",font.Path));FontBytes(original,out var wrapped);
                var bytes=replacementData;
                if(wrapped){bytes=new byte[replacementData.Length+8];BinaryPrimitives.WriteUInt32LittleEndian(bytes,(uint)replacementData.Length);replacementData.CopyTo(bytes,4);}
                var dest=Path.Combine(staging,"files",font.Path);Directory.CreateDirectory(Path.GetDirectoryName(dest)!);await File.WriteAllBytesAsync(dest,bytes,token);
                if(!Format(dest).Supported||!FontBytes(File.ReadAllBytes(dest),out var outputWrapped).SequenceEqual(replacementData)||outputWrapped!=wrapped)throw new IOException("Font replacement readback differs");
                log(font.Path);
            }
            if(ProjectFiles.Hash(config.Replacement)!=hash)throw new IOException("Replacement font changed during build");
            string? package=null;
            if(config.Pack){package="Fonts_P.pak";await ContainerUnpacker.Backend(["workbench-pack",Path.Combine(staging,"files"),Path.Combine(staging,package)],"",log,token);}
            var result=new{status="complete",output,fonts=manifest.Fonts.Count,replacement=Path.GetFullPath(config.Replacement),replacementSha256=hash,originalNamesPreserved=true,originalsUnchanged=true,package=package==null?null:Path.Combine(output,package)};
            await ProjectFiles.Save(Path.Combine(staging,"replacement.json"),result,token);
            Read(source);token.ThrowIfCancellationRequested();Directory.Move(staging,output);return result;
        }finally{if(Directory.Exists(staging))Directory.Delete(staging,true);}
    }
}

