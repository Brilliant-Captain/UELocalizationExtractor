using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace ExtractorGui;
public sealed record AudioConfig(string Input="",string Waves="",string Output="",string Prefix="",string Name="LocalizedAudio_P",string SourceAes="",string Encryption="none",string EncryptionKey="",string KeyGuid="00000000000000000000000000000000",string Selected="",string Library="",string Catalog="",Dictionary<string,string>? Picks=null,Dictionary<string,string>? Assignments=null);
public sealed class AudioItem {
    public string Wav {get;set;}="";public string Path {get;set;}="";public string Error {get;set;}="";
    public int Channels {get;set;}public int Rate {get;set;}public double OriginalSeconds {get;set;}public double Seconds {get;set;}public int WavRate {get;set;}public int WavChannels {get;set;}
    public string SourceHash {get;set;}="";public string BulkHash {get;set;}="";public string WavHash {get;set;}="";
    public double? Correlation {get;set;}
}
public sealed class AudioPlan {
    public List<AudioItem> Items {get;set;}=[];public List<string> Errors {get;set;}=[];
    public string Encryption {get;set;}="none";public int Matched=>Items.Count(i=>i.Error.Length==0);public int Total=>Items.Count;public bool Ready=>Total>0&&Matched==Total&&Errors.Count==0;
}
internal static class AudioProject {
    private static string L(string zh,string en)=>UiLanguage.Pick(zh,en);
    private static void Validate(AudioConfig c){
        ProjectFiles.Plain(c.Input);if(c.Assignments==null)ProjectFiles.Plain(c.Waves);
        if(!Directory.Exists(c.Input)&&(!File.Exists(c.Input)||!Path.GetExtension(c.Input).Equals(".utoc",StringComparison.OrdinalIgnoreCase)))throw new IOException(L("请选择原始 UTOC 或 Paks 目录。","Choose an original UTOC or Paks folder."));
        if(c.Assignments==null&&!Directory.Exists(c.Waves))throw new IOException(L("请选择替换 WAV 目录。","Choose the replacement WAV folder."));
        if(!Regex.IsMatch(c.Name,@"^[A-Za-z0-9_-]+_P$"))throw new IOException(L("补丁名称应以 _P 结尾，仅使用字母、数字、下划线和横线。","Patch name must end in _P and use letters, digits, underscores or hyphens."));
        ContainerUnpacker.Key(c.SourceAes);NativeProtection.Validate(c.Encryption,c.EncryptionKey,c.KeyGuid);
        if(c.Prefix.Length>0)ProjectFiles.Relative(c.Prefix.Trim('/','\\'));
    }
    private static string WavePath(AudioConfig c,string name)=>c.Assignments!=null?c.Assignments[ProjectFiles.Relative(Path.ChangeExtension(name,".uasset"))]:Path.Combine(c.Waves,ProjectFiles.Relative(name));
    private static async Task<AudioPlan> Prepare(AudioConfig c,string work,Action<string> log,CancellationToken token){
        Validate(c);var names=(c.Assignments!=null?c.Assignments.Keys.Select(p=>ProjectFiles.Relative(Path.ChangeExtension(p,".wav"))):ProjectFiles.Files(c.Waves).Where(p=>Path.GetExtension(p).Equals(".wav",StringComparison.OrdinalIgnoreCase)).Select(p=>ProjectFiles.Relative(Path.GetRelativePath(c.Waves,p)))).Order(StringComparer.OrdinalIgnoreCase).Take(5001).ToArray();
        if(names.Length is 0 or >5000)throw new IOException(L("请选择包含 1–5000 个 WAV 的目录。","Choose a folder containing 1–5000 WAV files."));
        Directory.CreateDirectory(work);string original=Path.Combine(work,"originals"),request=Path.Combine(work,"request.json");
        await ProjectFiles.Save(request,new{input=Path.GetFullPath(c.Input),output=original,filter=c.Prefix.Replace('\\','/').Trim('/'),waves=names},token);
        log(L("正在匹配原始音频路径…","Matching original audio paths…"));
        await ContainerUnpacker.Backend(["workbench-audio-extract",request],ContainerUnpacker.Key(c.SourceAes),null,token);
        var items=JsonSerializer.Deserialize<List<AudioItem>>(await File.ReadAllTextAsync(Path.Combine(original,"audio-plan.json"),token),ProjectFiles.Json)??throw new IOException("Invalid audio match plan.");
        if(items.Count!=names.Length||!items.Select(i=>i.Wav).SequenceEqual(names))throw new IOException("Audio match list differs.");
        foreach(var item in items){token.ThrowIfCancellationRequested();if(item.Error.Length>0)continue;
            try{string relative=ProjectFiles.Relative(item.Path),asset=Path.Combine(original,relative),bulk=Path.ChangeExtension(asset,".ubulk");var sound=BinkSound.Read(await File.ReadAllBytesAsync(asset,token),await File.ReadAllBytesAsync(bulk,token));var wav=WaveAudio.Read(WavePath(c,item.Wav));
                item.Channels=sound.Channels;item.Rate=sound.Rate;item.OriginalSeconds=(double)sound.SampleFrames/sound.Rate;item.Seconds=wav.Seconds;item.WavRate=wav.Rate;item.WavChannels=wav.Channels;item.SourceHash=ProjectFiles.Hash(asset);item.BulkHash=ProjectFiles.Hash(bulk);item.WavHash=wav.Sha256;
            }catch(Exception ex)when(ex is IOException or ArgumentException or OverflowException){item.Error=ex.Message;}
        }
        return new(){Items=items,Encryption=c.Encryption};
    }
    internal static async Task<AudioPlan> Inspect(AudioConfig c,Action<string> log,CancellationToken token){
        c=AudioLibrary.Resolve(c);
        string work=Path.Combine(Path.GetTempPath(),"ue-audio-inspect-"+Guid.NewGuid().ToString("N"));
        try{return await Prepare(c,work,log,token);}catch(OperationCanceledException){throw;}catch(Exception ex)when(ex is IOException or ArgumentException){return new(){Errors=[ContainerUnpacker.Redact(ex.Message,"")]};}
        finally{if(Directory.Exists(work))Directory.Delete(work,true);}
    }
    internal static object Preview(AudioConfig c){
        if(!Directory.Exists(c.Waves))throw new IOException("Choose the WAV folder first.");string path=Path.Combine(Path.GetFullPath(c.Waves),ProjectFiles.Relative(c.Selected));ProjectFiles.Plain(path);
        if(!Path.GetExtension(path).Equals(".wav",StringComparison.OrdinalIgnoreCase)||new FileInfo(path).Length>32*1024*1024)throw new IOException("Preview accepts WAV files up to 32 MiB.");
        return new{selected=c.Selected,data=Convert.ToBase64String(File.ReadAllBytes(path))};
    }
    internal static async Task<object> Build(AudioConfig c,Action<string> log,CancellationToken token){
        c=AudioLibrary.Resolve(c);Validate(c);string source=Directory.Exists(c.Input)?c.Input:Path.GetDirectoryName(Path.GetFullPath(c.Input))!;
        string output=ProjectFiles.NewOutput(c.Output,new[]{source}.Concat((IEnumerable<string>?)c.Assignments?.Values??new[]{c.Waves}).ToArray()),parent=Path.GetDirectoryName(output)!;Directory.CreateDirectory(parent);string work=Path.Combine(parent,".audio-build-"+Guid.NewGuid().ToString("N"));
        try{
            var plan=await Prepare(c,work,log,token);if(!plan.Ready)throw new IOException(string.Join("\n",plan.Errors.Concat(plan.Items.Where(i=>i.Error.Length>0).Select(i=>i.Wav+": "+i.Error))));
            string originals=Path.Combine(work,"originals"),assets=Path.Combine(work,"assets"),mod=Path.Combine(work,"mod");Directory.CreateDirectory(mod);var codec=new BinkCodec();int done=0;
            foreach(var item in plan.Items){token.ThrowIfCancellationRequested();string path=ProjectFiles.Relative(item.Path),original=Path.Combine(originals,path),bulkPath=Path.ChangeExtension(original,".ubulk"),wavPath=WavePath(c,item.Wav);
                byte[] asset=await File.ReadAllBytesAsync(original,token),bulk=await File.ReadAllBytesAsync(bulkPath,token);var profile=BinkSound.Read(asset,bulk);var wav=WaveAudio.Read(wavPath);
                if(wav.Sha256!=item.WavHash)throw new IOException("WAV changed after matching: "+item.Wav);
                byte[] pcm=wav.ToPcm(profile.Rate,profile.Channels,token),encoded=codec.Encode(pcm,profile.Rate,profile.Channels);item.Correlation=codec.Verify(encoded,pcm,profile.Rate,profile.Channels,token);
                var cooked=profile.Replace(asset,bulk,encoded);string target=Path.Combine(assets,path);Directory.CreateDirectory(Path.GetDirectoryName(target)!);await File.WriteAllBytesAsync(target,cooked.Asset,token);await File.WriteAllBytesAsync(Path.ChangeExtension(target,".ubulk"),cooked.Bulk,token);
                if(ProjectFiles.Hash(wavPath)!=item.WavHash)throw new IOException("WAV changed during encoding: "+item.Wav);log($"{++done}/{plan.Total} · {item.Wav}");
            }
            await ContainerUnpacker.Backend(["workbench-zen-pack",c.Input,assets,originals,Path.Combine(mod,c.Name+".utoc")],ContainerUnpacker.Key(c.SourceAes),log,token);
            await NativeProtection.Apply(mod,c.Encryption,c.EncryptionKey,c.KeyGuid,"V11",log,token);
            foreach(var item in plan.Items)if(ProjectFiles.Hash(WavePath(c,item.Wav))!=item.WavHash)throw new IOException("WAV changed before completion.");
            var packages=Directory.GetFiles(mod).Order().Select(p=>new{name=Path.GetFileName(p),bytes=new FileInfo(p).Length,sha256=ProjectFiles.Hash(p)}).ToArray();
            var result=new{input=c.Input,output,packageDirectory=Path.Combine(output,"mod"),audioCount=plan.Total,package="iostore",encryption=c.Encryption,keyGuid=c.Encryption=="none"?"":c.KeyGuid.Replace("-","").ToUpperInvariant(),packages,readbackVerified=true,originalsUnchanged=true,items=plan.Items};
            await ProjectFiles.Save(Path.Combine(work,"audio.json"),result,token);
            await File.WriteAllTextAsync(Path.Combine(work,"INSTALL.txt"),"音频 MOD / Audio MOD\n\n将 mod 目录中的同名 PAK、UTOC、UCAS 一起复制到客户端的 Content/Paks/~mods。客户端需支持 MOD。\nCopy the same-name PAK, UTOC and UCAS files from mod into the client's Content/Paks/~mods folder. The client must support mods.\n\n仅分发 mod 目录；assets 和 originals 是本地工作文件。\nDistribute only mod; assets and originals are local workspace files.\n"+NativeProtection.Notice(c.Encryption,c.KeyGuid),token);
            File.Delete(Path.Combine(work,"request.json"));token.ThrowIfCancellationRequested();Directory.Move(work,output);return result;
        }finally{if(Directory.Exists(work))Directory.Delete(work,true);}
    }
}
