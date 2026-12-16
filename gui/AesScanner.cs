using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
namespace ExtractorGui;
public record AesLocation(long Offset,int Pattern);
public record AesContainerCheck(string Path,string Status);
public record AesProgress(string Stage,long Completed,long Total,int Candidates);
public sealed class AesCandidate {
    public string Key {get;set;}="";
    public double Entropy {get;set;}
    public int Occurrences {get;set;}
    public List<AesLocation> Locations {get;set;}=[];
    public List<AesContainerCheck> Checks {get;set;}=[];
    public string Status {get;set;}="unverified";
}
public sealed class AesScanResult {
    public string Source {get;set;}="";
    public long Bytes {get;set;}
    public long BytesScanned {get;set;}
    public bool Truncated {get;set;}
    public bool ValidationLimited {get;set;}
    public string ValidationNote {get;set;}="";
    public double ElapsedSeconds {get;set;}
    public List<AesCandidate> Candidates {get;set;}=[];
    public string Scanner {get;set;}="UELocalizationExtractor instruction scanner";
}
internal static class AesScanner {
    private static string Say(string zh,string en)=>UiLanguage.Pick(zh,en);
    private const int Block=1024*1024, CandidateLimit=256, ValidationLimit=32;
    // x64 instruction-structure scan: eight immediate DWORD memory stores
    // into a contiguous 32-byte region. No external signature or key database.
    private static byte[]? StoredWords(byte[] buffer,int begin,int count){
        var words=new SortedDictionary<int,uint>();int at=begin,baseRegister=-1;int gaps=0;
        while(at<count&&at-begin<128&&words.Count<8){
            int origin=at;
            if(buffer[at]!=0xC7){
                if(buffer[at] is 0xC3 or 0xC2 or 0xE8 or 0xE9 or 0xEB||++gaps>4)return null;
                at++;continue;
            }
            if(at+2>=count)return null;
            int modrm=buffer[at+1],mod=modrm>>6,reg=(modrm>>3)&7,rm=modrm&7;
            if(reg!=0||mod>=2||mod==0&&rm==5)return null;
            at+=2;int baseId=rm;
            if(rm==4){if(at>=count)return null;int sib=buffer[at++];if(((sib>>3)&7)!=4||mod==0&&(sib&7)==5)return null;baseId=sib&7;}
            if(baseRegister<0)baseRegister=baseId;if(baseRegister!=baseId)return null;
            int disp=0;if(mod==1){if(at>=count)return null;disp=(sbyte)buffer[at++];}
            else if(mod==2){if(at+4>count)return null;disp=BinaryPrimitives.ReadInt32LittleEndian(buffer.AsSpan(at,4));at+=4;}
            if(at+4>count||!words.TryAdd(disp,BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(at,4))))return null;
            at+=4;
        }
        if(words.Count!=8)return null;
        var positions=words.Keys.ToArray();
        if(at+3<count&&buffer[at]==0xC7){
            int m=buffer[at+1];
            if((m&0x38)==0&&(m&7)==baseRegister&&(m>>6)==1){
                int next=(sbyte)buffer[at+2];
                if(next==positions[7]+4||next==positions[0]-4)return null;
            }
        }
        if(begin>=7&&buffer[begin-7]==0xC7){
            int m=buffer[begin-6];
            if((m&0x38)==0&&(m&7)==baseRegister&&(m>>6)==1){
                int previous=(sbyte)buffer[begin-5];
                if(previous==positions[0]-4||previous==positions[7]+4)return null;
            }
        }for(int i=1;i<8;i++)if(positions[i]!=positions[0]+4*i)return null;
        var bytes=new byte[32];int index=0;foreach(var word in words.Values){BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(index,4),word);index+=4;}
        // SHA-256 initial state, derived from sqrt(first eight primes), is not an AES key.
        int[] primes=[2,3,5,7,11,13,17,19];var iv=new byte[32];
        for(int i=0;i<8;i++){double v=Math.Sqrt(primes[i]);BinaryPrimitives.WriteUInt32LittleEndian(iv.AsSpan(i*4,4),(uint)((v-Math.Floor(v))*4294967296d));}
        return bytes.SequenceEqual(iv)?null:bytes;
    }
    private static void CheckPe(FileStream file) {
        if(file.Length<256)throw new IOException(Say("文件过短，请选择游戏的 Windows x64 EXE/DLL。","File is too short. Select a Windows x64 game EXE/DLL."));
        Span<byte> header=stackalloc byte[64];file.ReadExactly(header);
        if(header[0]!='M'||header[1]!='Z')throw new IOException(Say("请选择有效的 Windows PE 程序。","Select a valid Windows PE binary."));
        var offset=BinaryPrimitives.ReadInt32LittleEndian(header[60..]);
        if(offset<64||offset>file.Length-26)throw new IOException("Invalid PE header offset.");
        file.Position=offset;Span<byte> pe=stackalloc byte[26];file.ReadExactly(pe);
        if(!pe[..4].SequenceEqual("PE\0\0"u8)||BinaryPrimitives.ReadUInt16LittleEndian(pe[4..])!=0x8664||BinaryPrimitives.ReadUInt16LittleEndian(pe[24..])!=0x20b)
            throw new IOException(Say("内置扫描支持 Windows x64 PE 程序。","The built-in scanner supports Windows x64 PE binaries."));
        file.Position=0;
    }
    private static double Entropy(string key) {
        Span<int> frequency=stackalloc int[128];frequency.Clear();
        foreach(var ch in key)frequency[ch]++;
        double sum=0;foreach(var n in frequency)if(n>0){double p=(double)n/key.Length;sum-=p*Math.Log2(p);}
        return sum;
    }
    internal static AesScanResult Scan(string input,Action<AesProgress>? progress,CancellationToken token) {
        token.ThrowIfCancellationRequested();var path=Path.GetFullPath(input);
        if(!File.Exists(path))throw new FileNotFoundException(Say("请选择存在的游戏 EXE/DLL。","Choose an existing game EXE/DLL."));
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,Block,FileOptions.SequentialScan);
        CheckPe(file);
        const int overlap=128;
        var result=new AesScanResult{Source=path,Bytes=file.Length};
        var candidates=new Dictionary<string,AesCandidate>(StringComparer.OrdinalIgnoreCase);
        var buffer=new byte[Block+overlap];int carry=0;long baseOffset=0;var notify=Stopwatch.StartNew();
        progress?.Invoke(new("scanning",0,file.Length,0));
        while(true) {
            token.ThrowIfCancellationRequested();
            int read=file.Read(buffer,carry,Block);int count=carry+read;
            bool final=read==0||file.Position==file.Length;int limit=final?count:count-overlap;int at=0;
            while(at<limit) {
                token.ThrowIfCancellationRequested();
                int next=buffer.AsSpan(at,limit-at).IndexOf((byte)0xC7);if(next<0)break;at+=next;
                var bytes=StoredWords(buffer,at,count);
                if(bytes!=null){
                    var key=Convert.ToHexString(bytes);var entropy=Entropy(key);
                    if(entropy>=3.3){
                        if(!candidates.TryGetValue(key,out var candidate)){
                            if(candidates.Count>=CandidateLimit){result.Truncated=true;break;}
                            candidate=new(){Key=key,Entropy=Math.Round(entropy,6)};candidates.Add(key,candidate);
                        }
                        candidate.Occurrences++;if(candidate.Locations.Count<16)candidate.Locations.Add(new(baseOffset+at,1));
                    }
                }
                at++;if(result.Truncated)break;
            }
            result.BytesScanned=result.Truncated?baseOffset+at:file.Position;
            if(notify.ElapsedMilliseconds>=100||final||result.Truncated){progress?.Invoke(new("scanning",result.BytesScanned,file.Length,candidates.Count));notify.Restart();}
            if(final||result.Truncated)break;
            carry=count-limit;Buffer.BlockCopy(buffer,limit,buffer,0,carry);baseOffset+=limit;
        }
        result.Candidates=candidates.Values.OrderByDescending(c=>c.Entropy).ThenBy(c=>c.Locations[0].Offset).ToList();return result;
    }
    internal static async Task<AesScanResult> Run(string input,string containers,string mode,Action<AesProgress>? progress,CancellationToken token) {
        var watch=Stopwatch.StartNew();var result=await Task.Run(()=>Scan(input,progress,token),token);
        if(!string.IsNullOrWhiteSpace(containers)&&result.Candidates.Count>0) {
            ContainerInspection? inspection=null;
            try{inspection=await ContainerUnpacker.Inspect(new(Input:containers,Mode:mode),token);}
            catch(OperationCanceledException){throw;}
            catch(Exception){result.ValidationNote=Say("容器检测未通过，候选尚未校验。","Container inspection failed; candidates remain unverified.");}
            if(inspection is {Ready:true}) {
                var targets=inspection.Containers.Where(c=>c.Encrypted).ToArray();
                result.ValidationLimited=result.Candidates.Count>ValidationLimit&&targets.Length>0;
                if(targets.Length==0)result.ValidationNote=Say("当前容器未检测到加密，候选无需填入。","No encrypted containers detected; no key is required for this input.");
                for(int i=0;i<Math.Min(result.Candidates.Count,ValidationLimit)&&targets.Length>0;i++) {
                    token.ThrowIfCancellationRequested();var candidate=result.Candidates[i];progress?.Invoke(new("validating",i,Math.Min(result.Candidates.Count,ValidationLimit),result.Candidates.Count));
                    foreach(var target in targets) {
                        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(15));
                        try {
                            await ContainerUnpacker.Backend(target.Kind=="PAK"?["workbench-inspect",target.Path]:["info",target.Path],candidate.Key,null,timeout.Token);
                            candidate.Checks.Add(new(target.Path,target.CanValidateKey?"passed":"unverified"));
                        }catch(OperationCanceledException) when(!token.IsCancellationRequested){candidate.Checks.Add(new(target.Path,"not_checked"));}
                        catch(OperationCanceledException){throw;}
                        catch(IOException){candidate.Checks.Add(new(target.Path,"failed"));}
                    }
                    bool passed=candidate.Checks.Any(c=>c.Status=="passed");
                    candidate.Status=candidate.Checks.All(c=>c.Status=="passed")?"verified":passed?"partial":candidate.Checks.Any(c=>c.Status=="failed")?"rejected":"unverified";
                }
                result.Candidates=result.Candidates.OrderBy(c=>c.Status switch{"verified"=>0,"partial"=>1,"unverified"=>2,_=>3}).ThenByDescending(c=>c.Entropy).ToList();
            }else if(inspection!=null)result.ValidationNote=Say("容器不完整，候选尚未校验。","Containers are incomplete; candidates remain unverified.");
        }
        token.ThrowIfCancellationRequested();result.ElapsedSeconds=watch.Elapsed.TotalSeconds;return result;
    }
    internal static int Cli(string[] args) {
        Console.OutputEncoding=new UTF8Encoding(false);
        Console.SetError(new StreamWriter(Console.OpenStandardError(),new UTF8Encoding(false)){AutoFlush=true});
        using var cancellation=new CancellationTokenSource();Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;cancellation.Cancel();};
        try {
            if(args.Length<2)throw new ArgumentException("Usage: --scan-aes GAME.exe [--containers PAK_OR_FOLDER] [--mode auto|pak|directory] [--summary] [--language en]");
            string containers="",mode="auto";bool summary=false;
            for(int i=2;i<args.Length;i++) {
                if(args[i]=="--summary"){summary=true;continue;}if(i+1>=args.Length)throw new ArgumentException("Missing option value.");
                switch(args[i]){case "--containers":containers=args[++i];break;case "--mode":mode=args[++i];break;case "--language":UiLanguage.Current=args[++i];break;default:throw new ArgumentException("Unknown AES scan option.");}
            }
            var result=Run(args[1],containers,mode,null,cancellation.Token).GetAwaiter().GetResult();
            if(summary)foreach(var candidate in result.Candidates)candidate.Key="[omitted]";
            Console.WriteLine(JsonSerializer.Serialize(result,ContainerUnpacker.Json));return 0;
        }catch(OperationCanceledException){Console.Error.WriteLine("Cancelled.");return 130;}
        catch(Exception ex){Console.Error.WriteLine(ContainerUnpacker.Redact(ex.Message,""));return 1;}
    }
}

