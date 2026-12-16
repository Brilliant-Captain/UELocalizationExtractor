using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace ExtractorGui;

public record UnpackConfig(string Input="",string Output="",string Mode="auto",string Aes="",string Version="",string Filter="");
public sealed class ContainerEntry {
    public string Path {get;set;}="";
    public string Kind {get;set;}="";
    public int Version {get;set;}
    public bool Encrypted {get;set;}
    public string Encryption {get;set;}="none";
    public string KeyGuid {get;set;}="";
    public bool CanValidateKey {get;set;}
    public int Partitions {get;set;}
    public long Bytes {get;set;}
    public int? Files {get;set;}
    public string Error {get;set;}="";
}
public sealed class ContainerInspection {
    public string Input {get;set;}="";
    public string Directory {get;set;}="";
    public string Mode {get;set;}="";
    public bool NeedsAes => Containers.Any(c=>c.Encrypted);
    public bool Ready => Containers.Count>0&&Errors.Count==0;
    public List<ContainerEntry> Containers {get;set;}=[];
    public List<string> Errors {get;set;}=[];
    public List<string> Notes {get;set;}=[];
}
internal static class ContainerUnpacker {
    internal static readonly JsonSerializerOptions Json=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase,PropertyNameCaseInsensitive=true,WriteIndented=false};
    private static string Say(string zh,string en)=>UiLanguage.Pick(zh,en);
    internal static string Key(string value) {
        var key=value.Trim();
        if(key.StartsWith("0x",StringComparison.OrdinalIgnoreCase))key=key[2..];
        if(key.Length!=0&&(key.Length!=64||!key.All(Uri.IsHexDigit)))throw new ArgumentException(Say("AES 密钥应为 64 位十六进制字符，可带 0x 前缀。","AES must contain 64 hexadecimal characters, with an optional 0x prefix."));
        return key;
    }
    internal static string Redact(string text,string key) {
        if(key.Length>0)text=text.Replace(key,"[AES]",StringComparison.OrdinalIgnoreCase);
        return Regex.Replace(text,@"(?i)(?:0x)?[0-9a-f]{64}","[HEX-REDACTED]");
    }
    private static long PakPriority(string path) {
        var name=Path.GetFileNameWithoutExtension(path);
        var match=Regex.Match(name,@"_(\d+)_P$",RegexOptions.IgnoreCase);
        if(match.Success&&uint.TryParse(match.Groups[1].Value,out var number))return (long)number+2;
        return name.EndsWith("_P",StringComparison.OrdinalIgnoreCase)?1:0;
    }
    private static bool Within(string child,string parent)=>child.Equals(parent,StringComparison.OrdinalIgnoreCase)||child.StartsWith(parent.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    private static void PlainPath(string path) {
        for(var p=new DirectoryInfo(path);p!=null;p=p.Parent)
            if(p.Exists&&(p.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException(Say("请选择不经过链接或联接点的输出目录。","Choose an output path without symlinks or junctions."));
    }
    private static (string Directory,string? Single) Resolve(UnpackConfig config) {
        if(config.Mode is not ("auto" or "pak" or "directory"))throw new ArgumentException("Invalid container mode.");
        var input=Path.GetFullPath(config.Input);
        if(System.IO.Directory.Exists(input)){if(config.Mode=="pak")throw new ArgumentException(Say("单 PAK 模式需要选择一个 .pak 文件。","Single PAK mode requires selecting one .pak file."));return(input,null);}
        if(!File.Exists(input))throw new FileNotFoundException(Say("请选择存在的 PAK、UTOC、UCAS 文件或 Paks 目录。","Choose an existing PAK, UTOC, UCAS file or Paks folder."));
        var ext=Path.GetExtension(input).ToLowerInvariant();
        if(ext is not (".pak" or ".utoc" or ".ucas"))throw new ArgumentException(Say("输入需要为 .pak、.utoc 或 .ucas。","Input must be .pak, .utoc or .ucas."));
        if(config.Mode=="pak"&&ext!=".pak")throw new ArgumentException(Say("单 PAK 模式需要选择 .pak 文件。","Single PAK mode requires a .pak file."));
        var directory=Path.GetDirectoryName(input)!;
        if(ext==".pak"&&(config.Mode=="pak"||(config.Mode=="auto"&&!File.Exists(Path.ChangeExtension(input,".utoc")))))return(directory,input);
        if(ext==".ucas") {
            var stem=Regex.Replace(Path.GetFileNameWithoutExtension(input),@"_s\d+$","");
            if(!File.Exists(Path.Combine(directory,stem+".utoc")))throw new IOException(Say("缺少 UCAS 对应的 UTOC 索引：","Missing UTOC index for UCAS: ")+stem+".utoc");
        }
        return(directory,null);
    }
    internal static ContainerEntry Header(string path) {
        var entry=new ContainerEntry{Path=path,Bytes=new FileInfo(path).Length,Kind=Path.GetExtension(path).Equals(".utoc",StringComparison.OrdinalIgnoreCase)?"IoStore":"PAK"};
        using var file=File.OpenRead(path);
        if(entry.Kind=="IoStore") {
            var h=new byte[144];file.ReadExactly(h);
            if(!h.AsSpan(0,16).SequenceEqual("-==--==--==--==-"u8))throw new IOException("Invalid UTOC magic.");
            entry.Version=h[16];
            var size=BinaryPrimitives.ReadUInt32LittleEndian(h.AsSpan(20));
            if(entry.Version is <1 or >12)throw new IOException("Unsupported IoStore version: "+entry.Version);
            if(size!=144||size>file.Length)throw new IOException("Truncated or custom UTOC header.");
            if(entry.Version>=10&&h[81]>2)throw new IOException("Unsupported IoStore encryption method: "+h[81]);
            var count=BinaryPrimitives.ReadUInt32LittleEndian(h.AsSpan(24));
            if(count>5_000_000||size+(long)count*22>file.Length)throw new IOException("Invalid UTOC entry count.");
            entry.Encrypted=(h[80]&2)!=0;entry.Encryption=entry.Encrypted?"container":"none";
            entry.CanValidateKey=entry.Encrypted&&BinaryPrimitives.ReadUInt32LittleEndian(h.AsSpan(48))>0;
            entry.KeyGuid=Convert.ToHexString(h.AsSpan(64,16));
            var partitions=BinaryPrimitives.ReadUInt32LittleEndian(h.AsSpan(52));
            if(partitions>4096)throw new IOException("Invalid UCAS partition count.");
            entry.Partitions=(int)Math.Max(1,partitions);
        } else {
            var length=(int)Math.Min(file.Length,512);var tail=new byte[length];file.Position=file.Length-length;file.ReadExactly(tail);
            var found=false;
            for(var at=0;at+44<=length;++at) {
                if(BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(at))!=0x5A6F12E1)continue;
                var version=BinaryPrimitives.ReadInt32LittleEndian(tail.AsSpan(at+4));
                if(version<1)continue;
                if(version>15)throw new IOException("PAK v"+version+" uses a newer footer layout. Update the extractor.");
                var extra=(version>=8?160:0)+(version>=14?4:0)+(version>=15?37:0);
                if(length-at!=44+extra+(version==9?1:0)&&!(version==8&&length-at==44+128))continue;
                var prefix=(version>=7?16:0)+(version>=4?1:0);
                if(at<prefix)continue;
                var offset=BinaryPrimitives.ReadInt64LittleEndian(tail.AsSpan(at+8));
                var size=BinaryPrimitives.ReadInt64LittleEndian(tail.AsSpan(at+16));
                var footer=file.Length-length+at-prefix;
                if(offset<0||size<0||offset>footer||size>footer-offset)continue;
                entry.Version=version;entry.Encrypted=version>=4&&tail[at-1]!=0;entry.Encryption=entry.Encrypted?"index":"none";
                if(version>=7)entry.KeyGuid=Convert.ToHexString(tail.AsSpan(at-17,16));
                entry.CanValidateKey=entry.Encrypted;found=true;break;
            }
            if(!found)throw new IOException("PAK footer not recognized: check that the download is complete and the file is an original PAK. Custom trailers need a dedicated adapter.");
        }
        return entry;
    }
    internal static async Task<ContainerInspection> Inspect(UnpackConfig config,CancellationToken token) {
        var (directory,single)=Resolve(config);var result=new ContainerInspection{Input=Path.GetFullPath(config.Input),Directory=directory,Mode=single!=null?"pak":"directory"};
        var paths=single!=null?new[]{single}:System.IO.Directory.EnumerateFiles(directory).Where(p=>new[]{".pak",".utoc"}.Contains(Path.GetExtension(p).ToLowerInvariant())).Order(StringComparer.OrdinalIgnoreCase).ToArray();
        if(paths.Length==0)result.Errors.Add(Say("目录中没有 PAK 或 UTOC，请选择游戏的 Content/Paks 目录。","No PAK or UTOC files found; select the game's Content/Paks folder."));
        if(single==null&&!System.IO.Directory.Exists(config.Input))result.Notes.Add(Say("已按配套容器处理整个同级目录，包含 global 和补丁包。","The entire sibling folder is selected, including global and patch containers."));
        foreach(var path in paths) {
            token.ThrowIfCancellationRequested();ContainerEntry entry;
            try {
                entry=Header(path);result.Containers.Add(entry);
                if(entry.Kind=="IoStore") {
                    for(var i=0;i<entry.Partitions;i++) {
                        var part=Path.Combine(directory,Path.GetFileNameWithoutExtension(path)+(i==0?"":"_s"+i)+".ucas");
                        if(!File.Exists(part))result.Errors.Add(Say("缺少分卷：","Missing partition: ")+Path.GetFileName(part));
                    }
                } else if(!entry.Encrypted) {
                    var output=await Backend(["workbench-inspect",path],"",null,token);
                    using var doc=JsonDocument.Parse(output.Trim().Split('\n').Last());
                    entry.Files=doc.RootElement.GetProperty("files").GetInt32();
                    if(doc.RootElement.GetProperty("encryptedData").GetBoolean()){entry.Encrypted=true;entry.Encryption="data";}
                }
            } catch(OperationCanceledException){throw;}
            catch(Exception ex) {result.Errors.Add(Path.GetFileName(path)+": "+ex.Message);}
        }
        if(result.Containers.Any(c=>c.Encryption=="data"))result.Notes.Add(Say("部分 PAK 仅数据加密；未压缩文件的密文校验值不能证明 AES 密钥正确，请核对解包内容。","Some PAK files encrypt data only. Ciphertext hashes of uncompressed entries do not authenticate the AES key; check extracted contents."));
        if(single==null)foreach(var cas in System.IO.Directory.EnumerateFiles(directory).Where(p=>Path.GetExtension(p).Equals(".ucas",StringComparison.OrdinalIgnoreCase))){
            var stem=Regex.Replace(Path.GetFileNameWithoutExtension(cas),@"_s\d+$","");
            if(!File.Exists(Path.Combine(directory,stem+".utoc")))result.Errors.Add(Say("缺少 UTOC 索引：","Missing UTOC index: ")+stem+".utoc");
        }
        if(result.Containers.Any(c=>c.Kind=="IoStore")&&!File.Exists(Path.Combine(directory,"global.utoc")))
            result.Notes.Add(Say("未发现 global.utoc；涉及脚本对象的资产转换可能需要该文件。","global.utoc was not found; asset conversion may require its script objects."));
        return result;
    }
    private static string DisplayBackendLog(string line){
        if(!line.TrimStart().StartsWith('{'))return line;
        try{using var json=JsonDocument.Parse(line);var root=json.RootElement;
            if(root.TryGetProperty("scanned",out var scanned)&&root.TryGetProperty("audio",out var audio))return "Audio metadata scanned: "+scanned.GetRawText()+" assets; found "+audio.GetRawText()+" audio entries.";
            if(root.TryGetProperty("readbackVerified",out var verified)&&verified.ValueKind==JsonValueKind.True){foreach(var name in new[]{"files","assets","chunks"})if(root.TryGetProperty(name,out var count))return "Readback verified: "+count.GetRawText()+" "+name;}
            if(root.TryGetProperty("reverseIdentical",out var reverse)&&reverse.ValueKind==JsonValueKind.True&&root.TryGetProperty("edits",out var edits))return "Text rebuild verified: "+edits.GetRawText()+" edits";
        }catch(JsonException){}return line;
    }
    internal static async Task<string> Backend(IEnumerable<string> args,string key,Action<string>? log,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        var start=new ProcessStartInfo(Path.Combine(Bundle.Root,"unpack","retoc.exe")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        start.ArgumentList.Add("--aes-stdin");foreach(var arg in args)start.ArgumentList.Add(arg);
        start.Environment["RAYON_NUM_THREADS"]=Math.Min(Environment.ProcessorCount,8).ToString();
        using var process=Process.Start(start)??throw new IOException("Unpack backend did not start.");
        using var cancel=token.Register(()=>{try{if(!process.HasExited)process.Kill(true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}});
        var capture=new StringBuilder();var gate=new object();
        async Task Read(StreamReader reader){while(await reader.ReadLineAsync() is string line){line=Redact(line,key);lock(gate){capture.AppendLine(line);if(capture.Length>131072)capture.Remove(0,capture.Length-65536);}log?.Invoke(DisplayBackendLog(line));}}
        var stdout=Read(process.StandardOutput);var stderr=Read(process.StandardError);
        await process.StandardInput.WriteLineAsync(key);process.StandardInput.Close();
        await Task.WhenAll(stdout,stderr,process.WaitForExitAsync());token.ThrowIfCancellationRequested();
        if(process.ExitCode!=0)throw new IOException(Say("解包引擎检测或处理失败：","Unpack backend validation or processing failed: ")+capture.ToString()[..Math.Min(capture.Length,5000)]);
        return capture.ToString();
    }
    internal static async Task<object> Extract(UnpackConfig config,Action<string> log,CancellationToken token) {
        var key=Key(config.Aes);var inspect=await Inspect(config,token);
        if(!inspect.Ready)throw new IOException(string.Join("\n",inspect.Errors));
        if(inspect.NeedsAes&&key.Length==0)throw new ArgumentException(Say("检测到加密内容，请填写 AES 密钥后解包。","Encrypted content detected. Enter the AES key before unpacking."));
        if(!string.IsNullOrEmpty(config.Version)&&!Regex.IsMatch(config.Version,@"^UE(?:4_2[5-7]|5_[0-8])$"))throw new ArgumentException("Invalid engine version override.");
        if(string.IsNullOrWhiteSpace(config.Output))throw new ArgumentException(Say("请选择独立的空输出目录。","Choose a separate empty output folder."));
        var output=Path.GetFullPath(config.Output).TrimEnd(Path.DirectorySeparatorChar);
        if(Within(output,inspect.Directory)||Within(inspect.Directory,output))throw new IOException(Say("输出目录需要与游戏容器目录分开。","The output folder must be separate from the game container folder."));
        PlainPath(output);
        var fontOutput=ProjectFiles.NewOutput(output+".fonts",inspect.Directory);
        if(File.Exists(output)||(System.IO.Directory.Exists(output)&&System.IO.Directory.EnumerateFileSystemEntries(output).Any()))throw new IOException(Say("输出目录已有内容，请选择空目录或新目录。","Output already contains files. Choose an empty or new folder."));
        // Validate all encrypted indexes before creating the staging directory.
        foreach(var entry in inspect.Containers.Where(c=>c.Encrypted&&c.Kind=="PAK"))await Backend(["workbench-inspect",entry.Path],key,log,token);
        var io=inspect.Containers.Any(c=>c.Kind=="IoStore");
        if(io)await Backend(["info",inspect.Directory],key,log,token);
        var parent=Path.GetDirectoryName(output)??throw new IOException("Invalid output root.");System.IO.Directory.CreateDirectory(parent);
        var staging=Path.Combine(parent,"."+Path.GetFileName(output)+".unpack-"+Guid.NewGuid().ToString("N"));
        var fontStaging=staging+".fonts";
        System.IO.Directory.CreateDirectory(staging);var watch=Stopwatch.StartNew();bool committed=false;
        try {
            foreach(var entry in inspect.Containers.Where(c=>c.Kind=="PAK").OrderBy(c=>PakPriority(c.Path)).ThenBy(c=>c.Path,StringComparer.OrdinalIgnoreCase)) {
                log("PAK: "+Path.GetFileName(entry.Path));
                await Backend(["workbench-pak",entry.Path,staging],key,log,token);
            }
            if(io) {
                log("IoStore → uasset / uexp / ubulk");
                var args=new List<string>{"to-legacy",inspect.Directory,staging,"--no-compres-shaders"};
                if(config.Version.Length>0){args.Add("--version");args.Add(config.Version);}
                if(config.Filter.Length>0){args.Add("--filter");args.Add(config.Filter);}
                await Backend(args,key,log,token);
            }
            token.ThrowIfCancellationRequested();
            var files=System.IO.Directory.EnumerateFiles(staging,"*",SearchOption.AllDirectories).Select(p=>new FileInfo(p)).ToArray();
            var fonts=await Task.Run(()=>FontProject.Collect(staging,fontStaging,log,token,output),token);
            var report=new{status="complete",input=inspect.Input,output,fontProject=fontOutput,fontCount=fonts.Fonts.Count,containers=inspect.Containers,notes=inspect.Notes,files=files.Length,bytes=files.Sum(f=>f.Length),elapsedSeconds=watch.Elapsed.TotalSeconds,engine="retoc 0.1.5 + repak 0.2.2 + oozextract 0.5.7",filter=config.Filter,versionOverride=config.Version};
            await File.WriteAllTextAsync(Path.Combine(staging,"unpack-report.json"),JsonSerializer.Serialize(report,Json),token);
            token.ThrowIfCancellationRequested();PlainPath(output);
            if(System.IO.Directory.Exists(output))System.IO.Directory.Delete(output,false);
            System.IO.Directory.Move(staging,output);
            try{System.IO.Directory.Move(fontStaging,fontOutput);}catch{System.IO.Directory.Move(output,staging);throw;}
            committed=true;return report;
        } finally {
            if(!committed&&System.IO.Directory.Exists(fontStaging))System.IO.Directory.Delete(fontStaging,true);
            if(!committed&&System.IO.Directory.Exists(staging)) {
                try{System.IO.Directory.Delete(staging,true);}
                catch(IOException){log(Say("临时目录清理待完成：","Temporary folder cleanup pending: ")+staging);}
                catch(UnauthorizedAccessException){log(Say("临时目录清理待完成：","Temporary folder cleanup pending: ")+staging);}
            }
        }
    }
    internal static int Cli(string[] args) {
        Console.OutputEncoding=new UTF8Encoding(false);Console.InputEncoding=new UTF8Encoding(false);Console.SetError(new StreamWriter(Console.OpenStandardError(),new UTF8Encoding(false)){AutoFlush=true});
        using var cancellation=new CancellationTokenSource();
        Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;cancellation.Cancel();};
        try {
            if(args.Length<2)throw new ArgumentException("Usage: --inspect-containers INPUT [--mode auto|pak|directory] | --unpack INPUT OUTPUT [--aes-stdin] [--version UE5_6] [--filter PATH] [--language en]");
            bool extract=args[0]=="--unpack";string mode="auto",version="",filter="",key="";var at=extract?3:2;
            if(extract&&args.Length<3)throw new ArgumentException("Output folder required.");
            for(int i=at;i<args.Length;i++) {
                if(args[i]=="--aes-stdin"){key=Console.ReadLine()??"";continue;}
                if(i+1>=args.Length)throw new ArgumentException("Missing option value.");
                switch(args[i]) {case "--mode":mode=args[++i];break;case "--version":version=args[++i];break;case "--filter":filter=args[++i];break;case "--language":UiLanguage.Current=args[++i];break;default:throw new ArgumentException("Unknown unpack option.");}
            }
            var config=new UnpackConfig(args[1],extract?args[2]:"",mode,key,version,filter);
            if(extract){var report=Extract(config,line=>Console.Error.WriteLine(line),cancellation.Token).GetAwaiter().GetResult();Console.WriteLine(JsonSerializer.Serialize(report,Json));return 0;}
            var inspection=Inspect(config,cancellation.Token).GetAwaiter().GetResult();Console.WriteLine(JsonSerializer.Serialize(inspection,Json));return inspection.Ready?0:1;
        }catch(OperationCanceledException){Console.Error.WriteLine("Cancelled.");return 130;}
        catch(Exception ex){Console.Error.WriteLine(Redact(ex.Message,""));return 1;}
    }
}
