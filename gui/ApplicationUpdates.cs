using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ExtractorGui;
internal sealed record ApplicationRelease(string Version,string PageUrl,string Notes,string ArchiveName,string ArchiveUrl,string ChecksumsUrl,long Bytes,string Sha256);
internal sealed class UpdatePreferences {public string SkippedVersion {get;set;}="";}
internal sealed class ApplicationUpdates : IDisposable {
    internal const string Repository="https://github.com/Brilliant-Captain/UELocalizationExtractor";
    internal const string LatestPage=Repository+"/releases/latest";
    internal const string LatestApi="https://api.github.com/repos/Brilliant-Captain/UELocalizationExtractor/releases/latest";
    internal static string CurrentVersion {get {var version=Assembly.GetExecutingAssembly().GetName().Version!;return $"{version.Major}.{version.Minor}.{version.Build}";}}
    private readonly HttpClient client;
    private readonly string preferencesPath;
    internal ApplicationUpdates(string preferencesPath,HttpClient? client=null){this.preferencesPath=preferencesPath;this.client=client??new HttpClient();this.client.Timeout=Timeout.InfiniteTimeSpan;this.client.DefaultRequestHeaders.UserAgent.ParseAdd("UELocalizationExtractor/"+CurrentVersion);}
    public void Dispose()=>client.Dispose();
    internal static Version ParseVersion(string value){if(!Regex.IsMatch(value,@"^\d+\.\d+\.\d+$")||!Version.TryParse(value,out var version))throw new IOException("Invalid release version.");return version;}
    internal static ApplicationRelease? ParseRelease(string json,string current){
        using var document=JsonDocument.Parse(json);var release=document.RootElement;
        if(release.GetProperty("draft").GetBoolean()||release.GetProperty("prerelease").GetBoolean())return null;
        string tag=release.GetProperty("tag_name").GetString()??"";if(!tag.StartsWith('v'))return null;
        string version=tag[1..];if(ParseVersion(version)<=ParseVersion(current))return null;
        string page=release.GetProperty("html_url").GetString()??"";
        if(page!=Repository+"/releases/tag/"+tag)throw new IOException("Unexpected release page.");
        string name="UELocalizationExtractor-"+version+"-win-x64.zip";
        var assets=release.GetProperty("assets").EnumerateArray().ToArray();
        JsonElement Asset(string filename){var matches=assets.Where(a=>a.GetProperty("name").GetString()==filename).ToArray();if(matches.Length!=1)throw new IOException("Release files are incomplete.");return matches[0];}
        string Url(JsonElement asset,string filename){string url=asset.GetProperty("browser_download_url").GetString()??"";if(url!=Repository+"/releases/download/"+tag+"/"+filename)throw new IOException("Unexpected release download URL.");return url;}
        var archive=Asset(name);var checksums=Asset("SHA256SUMS.txt");long size=archive.GetProperty("size").GetInt64();if(size<=0||size>1024L*1024*1024)throw new IOException("Invalid release file size.");
        string digest=archive.TryGetProperty("digest",out var d)&&d.ValueKind==JsonValueKind.String?d.GetString()??"":"";
        if(digest.Length>0&&!Regex.IsMatch(digest,@"^sha256:[0-9a-fA-F]{64}$"))throw new IOException("Invalid release digest.");
        string notes=release.TryGetProperty("body",out var body)?body.GetString()??"":"";if(notes.Length>20000)notes=notes[..20000];
        return new(version,page,notes,name,Url(archive,name),Url(checksums,"SHA256SUMS.txt"),size,digest.Length>0?digest[7..].ToLowerInvariant():"");
    }
    private UpdatePreferences Preferences(){try{return JsonSerializer.Deserialize<UpdatePreferences>(File.ReadAllText(preferencesPath))??new();}catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException){return new();}}
    internal bool IsSkipped(string version)=>Preferences().SkippedVersion==version;
    internal void Skip(string version){ParseVersion(version);Directory.CreateDirectory(Path.GetDirectoryName(preferencesPath)!);string temp=preferencesPath+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(temp,JsonSerializer.Serialize(new UpdatePreferences{SkippedVersion=version}));File.Move(temp,preferencesPath,true);}finally{if(File.Exists(temp))File.Delete(temp);}}
    internal async Task<ApplicationRelease?> Check(bool manual,CancellationToken token){
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(15));
        using var response=await client.GetAsync(LatestApi,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
        if(response.StatusCode==HttpStatusCode.NotFound)return null;
        response.EnsureSuccessStatusCode();string json=await ReadText(response,2*1024*1024,timeout.Token);
        var release=ParseRelease(json,CurrentVersion);return !manual&&release?.Version==Preferences().SkippedVersion?null:release;
    }
    private static async Task<string> ReadText(HttpResponseMessage response,int limit,CancellationToken token){
        using var stream=await response.Content.ReadAsStreamAsync(token);using var result=new MemoryStream();var buffer=new byte[8192];int read;
        while((read=await stream.ReadAsync(buffer,token))>0){if(result.Length+read>limit)throw new IOException("Update response exceeds limit.");result.Write(buffer,0,read);}return System.Text.Encoding.UTF8.GetString(result.ToArray());
    }
    internal static string ExpectedHash(string sums,string filename){var matches=Regex.Matches(sums,@"(?im)^([0-9a-f]{64})[ \t]+\*?"+Regex.Escape(filename)+@"\r?$");if(matches.Count!=1)throw new IOException("Invalid download checksums.");return matches[0].Groups[1].Value.ToLowerInvariant();}
    internal async Task Download(ApplicationRelease release,string destination,Action<long,long>? progress,CancellationToken token){
        destination=Path.GetFullPath(destination);if(!Path.GetExtension(destination).Equals(".zip",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose a ZIP file for the update.");
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromMinutes(10));token=timeout.Token;
        using var sumsResponse=await client.GetAsync(release.ChecksumsUrl,HttpCompletionOption.ResponseHeadersRead,token);sumsResponse.EnsureSuccessStatusCode();string expected=ExpectedHash(await ReadText(sumsResponse,65536,token),release.ArchiveName);
        if(release.Sha256.Length>0&&release.Sha256!=expected)throw new IOException("Release checksums do not match.");
        string folder=Path.GetDirectoryName(destination)!;Directory.CreateDirectory(folder);string temp=Path.Combine(folder,"."+Path.GetFileName(destination)+"."+Guid.NewGuid().ToString("N")+".download");
        try{
            using var response=await client.GetAsync(release.ArchiveUrl,HttpCompletionOption.ResponseHeadersRead,token);response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength is long size&&size!=release.Bytes)throw new IOException("Download size differs from release.");
            using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);long received=0;var clock=System.Diagnostics.Stopwatch.StartNew();
            await using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true)){
                await using var input=await response.Content.ReadAsStreamAsync(token);var buffer=new byte[65536];int read;
                while((read=await input.ReadAsync(buffer,token))>0){received+=read;if(received>release.Bytes)throw new IOException("Download exceeds release size.");digest.AppendData(buffer,0,read);await output.WriteAsync(buffer.AsMemory(0,read),token);if(clock.ElapsedMilliseconds>=200){progress?.Invoke(received,release.Bytes);clock.Restart();}}
                await output.FlushAsync(token);
            }
            if(received!=release.Bytes||Convert.ToHexString(digest.GetHashAndReset()).ToLowerInvariant()!=expected)throw new IOException("Update download checksum mismatch.");
            token.ThrowIfCancellationRequested();File.Move(temp,destination,true);progress?.Invoke(received,release.Bytes);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
