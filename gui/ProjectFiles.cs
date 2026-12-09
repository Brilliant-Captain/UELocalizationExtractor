using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
namespace ExtractorGui;
internal static class ProjectFiles {
    internal static readonly JsonSerializerOptions Json=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase,PropertyNameCaseInsensitive=true,WriteIndented=true};
    internal static string Hash(string file){using var stream=File.OpenRead(file);return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();}
    internal static bool Within(string child,string parent)=>Path.GetFullPath(child).Equals(Path.GetFullPath(parent),StringComparison.OrdinalIgnoreCase)||Path.GetFullPath(child).StartsWith(Path.GetFullPath(parent).TrimEnd('\\','/')+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    internal static void Plain(string path){
        var full=Path.GetFullPath(path);
        for(var p=full;!string.IsNullOrEmpty(p);p=Path.GetDirectoryName(p)??""){
            if((File.Exists(p)||Directory.Exists(p))&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked paths are not supported: "+p);
            var parent=Path.GetDirectoryName(p);if(parent==p)break;
        }
    }
    internal static string Relative(string name){
        name=name.Replace('\\','/');
        if(name.StartsWith('/')||name.Split('/').Any(p=>p.Length==0||p is "." or ".."||p.EndsWith(' ')||p.EndsWith('.')||p.Any(c=>c<32||"<>:\"|?*".Contains(c))||System.Text.RegularExpressions.Regex.IsMatch(p.Split('.')[0],@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)$",System.Text.RegularExpressions.RegexOptions.IgnoreCase)))throw new IOException("Invalid asset path: "+name);
        return name;
    }
    internal static IEnumerable<string> Files(string root){
        Plain(root);
        foreach(var file in Directory.EnumerateFiles(root)){Plain(file);yield return file;}
        foreach(var dir in Directory.EnumerateDirectories(root)){Plain(dir);foreach(var file in Files(dir))yield return file;}
    }
    internal static string NewOutput(string output,params string[] inputs){
        if(string.IsNullOrWhiteSpace(output))throw new IOException(UiLanguage.Pick("请选择新的输出目录。","Choose a new output folder."));
        var path=Path.GetFullPath(output).TrimEnd('\\','/');Plain(path);
        if(Directory.Exists(path)||File.Exists(path))throw new IOException(UiLanguage.Pick("输出已存在，请选择新的目录。","Output exists. Choose a new folder."));
        foreach(var input in inputs.Where(s=>!string.IsNullOrWhiteSpace(s))){var full=Path.GetFullPath(input);if(Within(path,full)||Within(full,path))throw new IOException(UiLanguage.Pick("输出目录需要与输入分开。","Output must be separate from input."));}
        return path;
    }
    internal static async Task Save(string path,object value,CancellationToken token)=>await File.WriteAllTextAsync(path,JsonSerializer.Serialize(value,Json),token);
    internal static void Copy(string input,string target){Plain(input);Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.Copy(input,target,false);if(Hash(input)!=Hash(target))throw new IOException("Copy readback failed.");}
}

