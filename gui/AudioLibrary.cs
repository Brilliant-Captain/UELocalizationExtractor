using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace ExtractorGui;
public sealed class AudioLibraryEntry {
    public string Id {get;set;}="";public string Path {get;set;}="";public string File {get;set;}="";public string Codec {get;set;}="Unknown";public string Storage {get;set;}="";public string Note {get;set;}="";
    public int Header {get;set;}public int Rate {get;set;}public int Channels {get;set;}public double Seconds {get;set;}public long Bytes {get;set;}public bool Playable {get;set;}public bool Replaceable {get;set;}
    public string Stamp {get;set;}="";
}
public sealed class AudioCatalog {
    public int Schema {get;set;}=1;public string Catalog {get;set;}="";public string Source {get;set;}="";public string Root {get;set;}="";public string Container {get;set;}="";public string Mode {get;set;}="directory";public string Stamp {get;set;}="";
    public int Scanned {get;set;}public List<AudioLibraryEntry> Entries {get;set;}=[];public List<string> Notes {get;set;}=[];
    public int Total=>Entries.Count;public int Playable=>Entries.Count(e=>e.Playable);public int Replaceable=>Entries.Count(e=>e.Replaceable);
}
internal static class AudioLibrary {
    private static string CacheRoot=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UE4TextWorkbench","audio-library");
    private static readonly HashSet<string> Loose=new(StringComparer.OrdinalIgnoreCase){".wav",".ogg",".opus",".mp3",".flac",".binka",".wem",".bnk"};
    private static string Hash(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    private static string Stamp(string path){if(!File.Exists(path))return "";var f=new FileInfo(path);return f.Length+":"+f.LastWriteTimeUtc.Ticks;}
    private static string ContainerStamp(string input){string root=Directory.Exists(input)?input:Path.GetDirectoryName(input)!;return Hash(string.Join("\n",Directory.EnumerateFiles(root).Where(p=>Path.GetExtension(p).ToLowerInvariant() is ".utoc" or ".ucas").Order().Select(p=>Path.GetFileName(p)+":"+Stamp(p))));}
    private static byte[] Prefix(string path,int max=1024*1024){using var stream=File.OpenRead(path);var b=new byte[(int)Math.Min(stream.Length,max)];stream.ReadExactly(b);return b;}
    private static string VirtualPath(string root,string file){var relative=ProjectFiles.Relative(Path.GetRelativePath(root,file));if(relative.Contains("/Content/",StringComparison.OrdinalIgnoreCase))return relative;
        string full=Path.GetFullPath(file).Replace('\\','/');int index=full.IndexOf("/Content/",StringComparison.OrdinalIgnoreCase);if(index>0){int before=full.LastIndexOf('/',index-1);if(before>=0)return ProjectFiles.Relative(full[(before+1)..]);}return relative;}
    private static string Reference(string root){for(int i=0;i<4&&root.Length>0;i++,root=Path.GetDirectoryName(root)??"")foreach(string name in new[]{"unpack-report.json","audio.json"}){string path=Path.Combine(root,name);if(!File.Exists(path)||new FileInfo(path).Length>32*1024*1024)continue;
        try{using var json=JsonDocument.Parse(File.ReadAllText(path));if(json.RootElement.TryGetProperty("input",out var field)&&field.ValueKind==JsonValueKind.String){string value=field.GetString()??"";if(Directory.Exists(value)||File.Exists(value)&&Path.GetExtension(value).Equals(".utoc",StringComparison.OrdinalIgnoreCase))return Path.GetFullPath(value);}}catch(JsonException){}catch(IOException){}}return "";}
    private static AudioLibraryEntry? Probe(string root,string virtualPath,string file,long bytes,long bulkBytes){
        var data=Prefix(file);string extension=Path.GetExtension(virtualPath).ToLowerInvariant();var e=new AudioLibraryEntry{Id=Hash(virtualPath)[..24],Path=virtualPath,File=ProjectFiles.Relative(Path.GetRelativePath(root,file)),Bytes=bytes};
        int h=data.AsSpan().IndexOf("ABEU"u8);
        if(h>=0&&h+28<=data.Length&&data[h+4]==1){int ch=data[h+5],rate=checked((int)BinkSound.U32(data,h+8));uint frames=BinkSound.U32(data,h+12);
            if(ch>0&&ch<=16&&rate>=2000&&rate<=256000&&frames>0){e.Codec="Bink";e.Header=h;e.Channels=ch;e.Rate=rate;e.Seconds=(double)frames/rate;int payload=h+28+BinkSound.U16(data,h+24)*2;
                e.Storage=bulkBytes>15&&BinkSound.U16(data,h+24)==0?"bink-stream":payload+4<=data.Length&&BinkSound.U16(data,payload)==0x9999?"bink-inline":"unknown";
                e.Playable=ch<=2&&e.Storage!="unknown";e.Replaceable=extension==".uasset"&&e.Storage=="bink-stream"&&rate==48000&&ch<=2;
                e.Note=e.Replaceable?"Bink SoundWave replacement supported.":e.Playable?"Playback supported; this layout is not supported for replacement.":"This audio layout needs an additional decoder adapter.";return e;
            }
        }
        int ogg=data.AsSpan().IndexOf("OggS"u8);
        if(ogg<0&&extension==".uasset"){string bulk=Path.ChangeExtension(file,".ubulk");if(File.Exists(bulk)){var other=Prefix(bulk);int at=other.AsSpan().IndexOf("OggS"u8);if(at>=0){data=other;ogg=at;e.File=ProjectFiles.Relative(Path.GetRelativePath(root,bulk));e.Bytes=new FileInfo(bulk).Length;}}}
        if(ogg>=0&&ogg+27<data.Length&&data[ogg+4]==0){int body=ogg+27+data[ogg+26];if(body+19<=data.Length){
            if(data.AsSpan(body,8).SequenceEqual("OpusHead"u8)){e.Codec="Opus";e.Channels=data[body+9];e.Rate=48000;}
            else if(data[body]==1&&data.AsSpan(body+1,6).SequenceEqual("vorbis"u8)){e.Codec="Vorbis";e.Channels=data[body+11];e.Rate=checked((int)BinkSound.U32(data,body+12));}
            if(e.Rate>0){e.Header=ogg;e.Storage="ogg";e.Playable=true;e.Note="Playback supported; this codec is not supported for replacement.";return e;}
        }}
        if(Loose.Contains(extension)){
            e.Codec=extension.TrimStart('.').ToUpperInvariant();e.Storage="file";e.Playable=extension is ".wav" or ".ogg" or ".opus" or ".mp3" or ".flac";
            if(extension==".wav"&&data.Length>=44&&data.AsSpan(0,4).SequenceEqual("RIFF"u8)){
                int align=0;for(int p=12;p+8<=data.Length;){uint n=BinkSound.U32(data,p+4);if(data.AsSpan(p,4).SequenceEqual("fmt "u8)&&n>=16&&p+24<=data.Length){e.Channels=BinkSound.U16(data,p+10);e.Rate=checked((int)BinkSound.U32(data,p+12));align=BinkSound.U16(data,p+20);}
                    if(data.AsSpan(p,4).SequenceEqual("data"u8)&&align>0&&e.Rate>0){e.Seconds=(double)n/align/e.Rate;break;}if(n>int.MaxValue||(long)p+8+n>data.Length)break;p+=8+(int)n+((int)n&1);}
            }
            e.Note=e.Playable?"Standalone audio: playback is available.":"This codec is listed but playback is not supported yet.";return e;
        }
        if(data.AsSpan().IndexOf("SoundWave"u8)>=0||data.AsSpan().IndexOf("BINKA"u8)>=0){e.Note="Unrecognized SoundWave layout; playback and replacement need an adapter.";return e;}return null;
    }
    internal static async Task<AudioCatalog> Scan(AudioConfig c,Action<string> log,CancellationToken token){
        if(string.IsNullOrWhiteSpace(c.Library)&&string.IsNullOrWhiteSpace(c.Input))throw new IOException("Choose an unpacked audio folder or UTOC container.");
        string source=Path.GetFullPath(c.Library.Length>0?c.Library:c.Input);ProjectFiles.Plain(source);if(!File.Exists(source)&&!Directory.Exists(source))throw new IOException("Choose an unpacked audio folder or UTOC container.");
        string cache=Path.Combine(CacheRoot,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(cache);var catalog=new AudioCatalog{Source=source,Root=source,Catalog=Path.Combine(cache,"catalog.json")};bool success=false;
        try{
            bool container=File.Exists(source)||Directory.EnumerateFiles(source,"*.utoc").Any();
            if(container){catalog.Mode="container";catalog.Container=source;catalog.Root=Path.Combine(cache,"metadata");catalog.Stamp=ContainerStamp(source);
                log("Scanning container audio metadata…");string summary=await ContainerUnpacker.Backend(["workbench-audio-index",source,catalog.Root,"--prefix",c.Prefix],ContainerUnpacker.Key(c.SourceAes),log,token);
                using var index=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(catalog.Root,"index.json"),token));foreach(var row in index.RootElement.EnumerateArray()){
                    token.ThrowIfCancellationRequested();string path=ProjectFiles.Relative(row.GetProperty("path").GetString()!);var e=Probe(catalog.Root,path,Path.Combine(catalog.Root,path),row.GetProperty("bytes").GetInt64(),row.GetProperty("bulkBytes").GetInt64());if(e!=null)catalog.Entries.Add(e);catalog.Scanned++;
                }
                using(var report=JsonDocument.Parse(summary.Trim().Split('\n').Last()))catalog.Scanned=report.RootElement.GetProperty("scanned").GetInt32();
            }else{
                catalog.Container=c.Input.Length>0?c.Input:Reference(source);if(File.Exists(Path.Combine(source,"audio.json"))&&Directory.Exists(Path.Combine(source,"originals")))catalog.Root=Path.Combine(source,"originals");
                foreach(string file in ProjectFiles.Files(catalog.Root)){
                    token.ThrowIfCancellationRequested();string ext=Path.GetExtension(file).ToLowerInvariant();if(ext is not (".uasset" or ".uexp")&&!Loose.Contains(ext))continue;if(ext==".uexp"&&File.Exists(Path.ChangeExtension(file,".uasset")))continue;
                    string logical=ext==".uexp"?Path.ChangeExtension(file,".uasset"):file;string relative=VirtualPath(catalog.Root,logical);if(c.Prefix.Length>0&&!relative.StartsWith(c.Prefix.Trim('/','\\'),StringComparison.OrdinalIgnoreCase))continue;
                    string data=ext==".uasset"&&File.Exists(Path.ChangeExtension(file,".uexp"))?Path.ChangeExtension(file,".uexp"):file;string bulk=Path.ChangeExtension(file,".ubulk");
                    try{var entry=Probe(catalog.Root,relative,data,new FileInfo(data).Length,File.Exists(bulk)?new FileInfo(bulk).Length:0);if(entry!=null){entry.Stamp=Stamp(Path.Combine(catalog.Root,entry.File))+"|"+Stamp(bulk);catalog.Entries.Add(entry);}}
                    catch(Exception ex)when(ex is IOException or ArgumentException or OverflowException){catalog.Notes.Add("Audio metadata could not be read: "+relative+" · "+ex.Message);}
                    catalog.Scanned++;if(catalog.Scanned%200==0)log("Scanning audio assets: "+catalog.Scanned);if(catalog.Entries.Count>20000)throw new IOException("Audio library exceeds 20000 entries; narrow the source folder or prefix.");
                }
            }
            if(catalog.Entries.Select(e=>e.Id).Distinct().Count()!=catalog.Total)throw new IOException("Duplicate audio library paths.");catalog.Entries=catalog.Entries.OrderBy(e=>e.Path,StringComparer.OrdinalIgnoreCase).ToList();await ProjectFiles.Save(catalog.Catalog,catalog,token);success=true;log("Audio library ready: "+catalog.Total);return catalog;
        }finally{if(!success&&Directory.Exists(cache))Directory.Delete(cache,true);}
    }
    private static AudioCatalog Load(string path){path=Path.GetFullPath(path);if(!ProjectFiles.Within(path,CacheRoot)||Path.GetFileName(path)!="catalog.json"||!File.Exists(path)||new FileInfo(path).Length>64*1024*1024)throw new IOException("Invalid audio library. Scan the source again.");ProjectFiles.Plain(path);
        var catalog=JsonSerializer.Deserialize<AudioCatalog>(File.ReadAllText(path),ProjectFiles.Json)??throw new IOException("Invalid audio library.");if(catalog.Schema!=1||catalog.Total>20000||catalog.Mode is not ("directory" or "container"))throw new IOException("Unsupported audio library.");return catalog;
    }
    internal static AudioConfig Resolve(AudioConfig c){if(c.Catalog.Length==0)return c;
        var library=Load(c.Catalog);if(c.Picks==null||c.Picks.Count==0)throw new IOException("Assign replacement WAV files first.");string input=c.Input.Length>0?c.Input:library.Container;if(input.Length==0)throw new IOException("Choose the original container to preserve package dependencies.");
        var entries=library.Entries.ToDictionary(e=>e.Id);var assignments=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var (id,path) in c.Picks){if(!entries.TryGetValue(id,out var entry)||!entry.Replaceable)throw new IOException("Selected audio does not support replacement.");if(!File.Exists(path)||!Path.GetExtension(path).Equals(".wav",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose an existing replacement WAV.");ProjectFiles.Plain(path);assignments.Add(ProjectFiles.Relative(entry.Path),Path.GetFullPath(path));}
        return c with{Input=input,Assignments=assignments,Catalog=""};
    }
    internal static object Match(AudioConfig c){var catalog=Load(c.Catalog);if(!Directory.Exists(c.Waves))throw new IOException("Choose the replacement WAV folder.");var picks=new Dictionary<string,string>();var unmatched=new List<string>();
        foreach(var file in ProjectFiles.Files(c.Waves).Where(p=>Path.GetExtension(p).Equals(".wav",StringComparison.OrdinalIgnoreCase))){string relative=ProjectFiles.Relative(Path.ChangeExtension(Path.GetRelativePath(c.Waves,file),".uasset"));var found=catalog.Entries.Where(e=>e.Replaceable&&(e.Path.Equals(relative,StringComparison.OrdinalIgnoreCase)||e.Path.EndsWith("/"+relative,StringComparison.OrdinalIgnoreCase))).Take(2).ToArray();
            if(found.Length==1&&!picks.ContainsKey(found[0].Id))picks.Add(found[0].Id,file);else unmatched.Add(relative);
        }return new{picks,matched=picks.Count,unmatched};
    }
    internal static async Task<object> Listen(AudioConfig c,bool replacement,CancellationToken token){var catalog=Load(c.Catalog);var entry=catalog.Entries.SingleOrDefault(e=>e.Id==c.Selected)??throw new IOException("Select an audio library entry.");
        if(replacement){if(c.Picks==null||!c.Picks.TryGetValue(entry.Id,out var wav))throw new IOException("Assign a replacement WAV first.");return AudioProject.Preview(c with{Waves=Path.GetDirectoryName(wav)!,Selected=Path.GetFileName(wav)});}
        if(!entry.Playable)throw new IOException(entry.Note);string root=catalog.Root,temp="";
        try{
            if(catalog.Mode=="container"){if(ContainerStamp(catalog.Container)!=catalog.Stamp)throw new IOException("Audio source changed. Scan again.");temp=Path.Combine(Path.GetTempPath(),"ue-audio-listen-"+Guid.NewGuid().ToString("N"));await ContainerUnpacker.Backend(["workbench-audio-read",catalog.Container,temp,"--path",entry.Path],ContainerUnpacker.Key(c.SourceAes),null,token);root=temp;}
            string file=Path.Combine(root,ProjectFiles.Relative(entry.File));ProjectFiles.Plain(file);string bulkFile=Path.ChangeExtension(file,".ubulk");
            if(catalog.Mode=="directory"&&entry.Stamp!=Stamp(file)+"|"+Stamp(bulkFile))throw new IOException("Audio source changed. Scan again.");
            if(new FileInfo(file).Length>256*1024*1024)throw new IOException("Audio source exceeds 256 MiB.");byte[] data=await File.ReadAllBytesAsync(file,token);string mime="audio/wav";bool clipped=false;
            if(entry.Storage.StartsWith("bink",StringComparison.Ordinal)){
                byte[] encoded;if(entry.Storage=="bink-stream"){
                    if(!File.Exists(bulkFile)||new FileInfo(bulkFile).Length>256*1024*1024)throw new IOException("Audio streaming payload is missing or too large.");byte[] bulk=await File.ReadAllBytesAsync(bulkFile,token);
                    if(bulk.Length<15||!bulk.AsSpan(0,4).SequenceEqual("SEEK"u8))throw new IOException("Unsupported audio seek payload.");int offset=checked(15+(int)BinkSound.U32(bulk,11)*2);if(offset>bulk.Length)throw new IOException("Truncated audio seek payload.");encoded=new byte[28+bulk.Length-offset];data.AsSpan(entry.Header,24).CopyTo(encoded);BinaryPrimitives.WriteUInt32LittleEndian(encoded.AsSpan(20),(uint)encoded.Length);BinaryPrimitives.WriteUInt16LittleEndian(encoded.AsSpan(26),1);bulk.AsSpan(offset).CopyTo(encoded.AsSpan(28));
                }else{int size=checked((int)BinkSound.U32(data,entry.Header+20));if(size<28||entry.Header+size>data.Length)throw new IOException("Truncated Bink audio source.");encoded=data.AsSpan(entry.Header,size).ToArray();}
                data=new BinkCodec().PreviewWave(encoded,120,token);clipped=entry.Seconds>120;
            }else if(entry.Storage=="ogg"){
                int start=entry.Header,pos=start;bool end=false;while(pos+27<=data.Length&&data.AsSpan(pos,4).SequenceEqual("OggS"u8)){int n=data[pos+26];if(pos+27+n>data.Length)break;int size=27+n;for(int i=0;i<n;i++)size+=data[pos+27+i];if(pos+size>data.Length)break;end=(data[pos+5]&4)!=0;pos+=size;if(end)break;}if(!end)throw new IOException("Ogg audio is split or incomplete.");data=data.AsSpan(start,pos-start).ToArray();mime="audio/ogg";
            }else{mime=Path.GetExtension(file).ToLowerInvariant() switch{".ogg" or ".opus"=>"audio/ogg",".mp3"=>"audio/mpeg",".flac"=>"audio/flac",_=>"audio/wav"};}
            if(data.Length>32*1024*1024)throw new IOException("Preview audio exceeds 32 MiB.");return new{selected=entry.Path,id=entry.Id,mime,clipped,data=Convert.ToBase64String(data)};
        }finally{if(temp.Length>0&&Directory.Exists(temp))Directory.Delete(temp,true);}
    }
}
