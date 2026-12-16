using System.IO;
using System.Text.Json;
namespace ExtractorGui;
internal static class NativeProtection {
    internal static string Validate(string mode,string key,string guid){
        if(mode is not ("none" or "aes256"))throw new IOException("Unknown container encryption mode.");
        if(mode=="none")return "";
        if(ContainerUnpacker.Key(key).Length!=64)throw new IOException(UiLanguage.Pick("请输入 64 位十六进制 AES 密钥。","Enter a 64-digit hexadecimal AES key."));
        guid=guid.Replace("-","");if(guid.Length!=32||!guid.All(Uri.IsHexDigit))throw new IOException(UiLanguage.Pick("密钥 GUID 应包含 32 位十六进制字符。","Key GUID must contain 32 hexadecimal digits."));return guid.ToUpperInvariant();
    }
    internal static async Task Apply(string directory,string mode,string key,string guid,string pakVersion,Action<string> log,CancellationToken token){
        guid=Validate(mode,key,guid);if(mode=="none")return;key=ContainerUnpacker.Key(key);
        string work=Path.Combine(Path.GetDirectoryName(directory)!,".encrypt-"+Guid.NewGuid().ToString("N")),output=Path.Combine(work,"output");Directory.CreateDirectory(output);
        try{
            foreach(var file in Directory.GetFiles(directory,"*.pak")){
                token.ThrowIfCancellationRequested();string input=Path.Combine(work,Path.GetFileNameWithoutExtension(file));Directory.CreateDirectory(input);
                string details=await ContainerUnpacker.Backend(["workbench-inspect",file],"",null,token);
                using var metadata=JsonDocument.Parse(details.Split('\n').Last(l=>l.TrimStart().StartsWith('{')));string sourceVersion=metadata.RootElement.GetProperty("version").GetString()??pakVersion;
                await ContainerUnpacker.Backend(["workbench-pak",file,input],"",null,token);
                string report=await ContainerUnpacker.Backend(["workbench-pack",input,Path.Combine(output,Path.GetFileName(file)),"--version",sourceVersion,"--encrypt","--key-guid",guid],key,null,token);
                Check(report);log(UiLanguage.Pick("PAK 资源与索引已加密：","Encrypted PAK data and index: ")+Path.GetFileName(file));
            }
            foreach(var file in Directory.GetFiles(directory,"*.utoc")){
                string report=await ContainerUnpacker.Backend(["workbench-protect",file,Path.Combine(output,Path.GetFileName(file)),"--key-guid",guid],key,null,token);
                Check(report);log(UiLanguage.Pick("IoStore 数据与索引已加密：","Encrypted IoStore data and index: ")+Path.GetFileName(file));
            }
            var original=Directory.GetFiles(directory).Select(Path.GetFileName).Order().ToArray();var encrypted=Directory.GetFiles(output).Select(Path.GetFileName).Order().ToArray();
            if(!original.SequenceEqual(encrypted))throw new IOException("Encrypted package file set differs.");
            token.ThrowIfCancellationRequested();foreach(var name in encrypted)File.Move(Path.Combine(output,name!),Path.Combine(directory,name!),true);
        }finally{if(Directory.Exists(work))Directory.Delete(work,true);}
    }
    private static void Check(string report){using var json=JsonDocument.Parse(report.Trim().Split('\n').Last());if(!json.RootElement.GetProperty("encrypted").GetBoolean()||!json.RootElement.GetProperty("readbackVerified").GetBoolean())throw new IOException("Encrypted container readback failed.");}
    internal static string Notice(string mode,string guid)=>mode=="none"?"":
        "\n原生 AES-256 加密 / Native AES-256 encryption\nKey GUID: "+guid.Replace("-","").ToUpperInvariant()+"\n客户端需注册匹配的 AES 密钥与 GUID。请单独保管密钥；运行时可访问密钥的客户端仍可提取资源。\nThe client must register the matching AES key and GUID. Keep the key separately; a client with runtime key access can still extract resources.\n";
}
