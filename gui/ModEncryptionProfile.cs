using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace ExtractorGui;
public sealed record ClientEncryptionProfile(string Id,string Exe,string Reference,string Key,string Guid,string ExeHash,string ReferenceHash);
public sealed class ClientEncryptionDetection {
    public string Exe {get;set;}="";public string Directory {get;set;}="";public int Candidates {get;set;}public bool Complete {get;set;}=true;
    public List<ClientEncryptionProfile> Profiles {get;set;}=[];public List<string> Notes {get;set;}=[];
    public string Status=>Profiles.Count==0?"unverified":Profiles.Count==1&&Complete?"verified":"choose";
}
internal static class ModEncryptionProfile {
    private static string GuidText(ContainerEntry entry){if(entry.KeyGuid.Length==0)return new string('0',32);byte[] bytes=Convert.FromHexString(entry.KeyGuid);if(bytes.Length!=16)throw new IOException("Original container GUID is invalid.");return string.Concat(Enumerable.Range(0,4).Select(i=>BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i*4,4)).ToString("X8")));}
    private static string LocatePaks(string executable){
        for(var dir=new DirectoryInfo(Path.GetDirectoryName(executable)!);dir!=null&&dir.Parent!=null;dir=dir.Parent){
            string direct=Path.Combine(dir.FullName,"Content","Paks");if(Directory.Exists(direct))return direct;
            var found=Directory.EnumerateDirectories(dir.FullName).Where(d=>(File.GetAttributes(d)&FileAttributes.ReparsePoint)==0).Select(d=>Path.Combine(d,"Content","Paks")).Where(Directory.Exists).Take(2).ToArray();
            if(found.Length==1)return found[0];if(found.Length>1)throw new IOException("Multiple game folders found. Select the original container explicitly.");
            if(dir.Name.Equals("Binaries",StringComparison.OrdinalIgnoreCase))continue;
            if(dir.Parent.Parent==null)break;
        }
        throw new IOException("Original containers were not located. Select the original PAK or UTOC.");
    }
    private static string ResolveExe(string selected,string paks){
        selected=Path.GetFullPath(selected);ProjectFiles.Plain(selected);if(!File.Exists(selected)||!Path.GetExtension(selected).Equals(".exe",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose an existing game executable.");
        if(Path.GetFileNameWithoutExtension(selected).EndsWith("-Shipping",StringComparison.OrdinalIgnoreCase))return selected;
        string project=Directory.GetParent(paks)?.Parent?.FullName??"";string binaries=Path.Combine(project,"Binaries","Win64");
        if(Directory.Exists(binaries)){var found=Directory.GetFiles(binaries,"*-Shipping.exe").Where(p=>!Path.GetFileName(p).Contains("Server",StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();if(found.Length==1)return found[0];if(found.Length>1)throw new IOException("Multiple Shipping programs found. Select the intended executable.");}
        return selected;
    }
    private static async Task<ContainerEntry?> Reference(string path,CancellationToken token){
        ProjectFiles.Plain(path);if(Path.GetExtension(path).Equals(".pak",StringComparison.OrdinalIgnoreCase)){
            var scan=await ContainerUnpacker.Inspect(new(Input:path,Mode:"pak"),token);return scan.Ready?scan.Containers.SingleOrDefault():null;
        }
        if(Path.GetExtension(path).Equals(".utoc",StringComparison.OrdinalIgnoreCase))return ContainerUnpacker.Header(path);
        return null;
    }
    internal static async Task<ClientEncryptionDetection> Detect(ModPatchConfig c,Action<string> log,CancellationToken token){
        if(string.IsNullOrWhiteSpace(c.KeyExe))throw new IOException("Select a game executable to detect its encryption profile.");string selected=Path.GetFullPath(c.KeyExe);ProjectFiles.Plain(selected);if(!File.Exists(selected))throw new IOException("Choose an existing game executable.");
        string paks=c.KeyReference.Length>0?(Directory.Exists(c.KeyReference)?Path.GetFullPath(c.KeyReference):Path.GetDirectoryName(Path.GetFullPath(c.KeyReference))!):LocatePaks(selected);ProjectFiles.Plain(paks);
        string executable=ResolveExe(selected,paks);var result=new ClientEncryptionDetection{Exe=executable,Directory=paks};
        string[] paths=c.KeyReference.Length>0&&File.Exists(c.KeyReference)?new[]{Path.GetFullPath(c.KeyReference)}:Directory.GetFiles(paks).Where(p=>Path.GetExtension(p).ToLowerInvariant() is ".pak" or ".utoc").Where(p=>!Path.GetFileNameWithoutExtension(p).EndsWith("_P",StringComparison.OrdinalIgnoreCase)).OrderBy(p=>Path.GetExtension(p).Equals(".pak",StringComparison.OrdinalIgnoreCase)?0:1).ThenBy(p=>p,StringComparer.OrdinalIgnoreCase).ToArray();
        var references=new List<ContainerEntry>();foreach(string path in paths){token.ThrowIfCancellationRequested();try{var entry=await Reference(path,token);if(entry is {Encrypted:true,CanValidateKey:true})references.Add(entry);}catch(IOException){}}
        if(references.Count==0)throw new IOException("No independently verifiable encrypted original container was found. Choose an original encrypted PAK or UTOC.");
        if(references.Count>8){result.Complete=false;result.Notes.Add("Container validation was limited. Select the intended original container explicitly.");references=references.Take(8).ToList();}
        string exeHash=ProjectFiles.Hash(executable);var fingerprints=references.ToDictionary(r=>r.Path,r=>ProjectFiles.Hash(r.Path),StringComparer.OrdinalIgnoreCase);
        log("Scanning the client for AES candidates…");int last=-1;
        var scan=await Task.Run(()=>AesScanner.Scan(executable,p=>{int percent=(int)(100*p.Completed/Math.Max(1,p.Total));if(percent/10!=last){last=percent/10;log("Client key scan: "+percent+"%");}},token),token);result.Candidates=scan.Candidates.Count;
        if(scan.Truncated||scan.Candidates.Count>32){result.Complete=false;result.Notes.Add("Candidate validation was limited; no profile was selected automatically.");}
        foreach(var candidate in scan.Candidates.Take(32))foreach(var reference in references){
            token.ThrowIfCancellationRequested();using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(15));
            try{await ContainerUnpacker.Backend(reference.Kind=="PAK"?["workbench-inspect",reference.Path]:["info",reference.Path],candidate.Key,null,timeout.Token);
                string guid=GuidText(reference);if(result.Profiles.Any(p=>p.Key==candidate.Key&&p.Guid==guid))continue;
                string id=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(exeHash+fingerprints[reference.Path]+guid+candidate.Key)))[..24];
                result.Profiles.Add(new(id,executable,reference.Path,candidate.Key,guid,exeHash,fingerprints[reference.Path]));log("Client key validated against: "+Path.GetFileName(reference.Path));
            }catch(OperationCanceledException)when(!token.IsCancellationRequested){result.Complete=false;result.Notes.Add("One container validation timed out.");}catch(IOException){}
        }
        if(ProjectFiles.Hash(executable)!=exeHash||references.Any(r=>ProjectFiles.Hash(r.Path)!=fingerprints[r.Path]))throw new IOException("Client files changed during detection. Detect the profile again.");
        if(result.Profiles.Count==0)result.Notes.Add("No AES candidate passed independent container validation.");return result;
    }
    internal static async Task<ModPatchConfig> Ensure(ModPatchConfig c,Action<string> log,CancellationToken token){
        if(c.Encryption!="aes256")return c;
        if(c.KeyMode is not ("auto" or "manual"))throw new IOException("Unknown encryption key source.");
        if(c.KeyMode=="auto"&&(c.KeyExeHash.Length==0||c.KeyReferenceHash.Length==0||c.EncryptionKey.Length==0)){
            var detected=await Detect(c,log,token);if(detected.Status!="verified")throw new IOException("Select one independently validated client encryption profile.");var p=detected.Profiles[0];
            c=c with{KeyExe=p.Exe,KeyReference=p.Reference,EncryptionKey=p.Key,KeyGuid=p.Guid,KeyExeHash=p.ExeHash,KeyReferenceHash=p.ReferenceHash};
        }
        if(c.KeyMode=="auto"){
            if(!File.Exists(c.KeyExe)||!File.Exists(c.KeyReference)||ProjectFiles.Hash(c.KeyExe)!=c.KeyExeHash||ProjectFiles.Hash(c.KeyReference)!=c.KeyReferenceHash)throw new IOException("The client or reference container changed. Detect the encryption profile again.");
            var reference=await Reference(c.KeyReference,token);if(reference is not {Encrypted:true,CanValidateKey:true})throw new IOException("The selected reference no longer supports independent key validation.");
            if(GuidText(reference)!=c.KeyGuid.Replace("-","").ToUpperInvariant())throw new IOException("Key GUID differs from the original container.");
            try{await ContainerUnpacker.Backend(reference.Kind=="PAK"?["workbench-inspect",reference.Path]:["info",reference.Path],ContainerUnpacker.Key(c.EncryptionKey),null,token);}catch(IOException){throw new IOException("The selected key no longer validates against the original container.");}
        }
        return c;
    }
}
