using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ExtractorGui;

public record ModPatchConfig(string Fonts="",string Locres="",string Output="",string Package="pak",string Version="",string Name="LocalizationFonts_P",string GameRoot="",string Culture="en",string LocresName="Game.locres",string Assets="",string Encryption="none",string EncryptionKey="",string KeyGuid="00000000000000000000000000000000",string Packages="",string KeyMode="manual",string KeyExe="",string KeyReference="",string KeyExeHash="",string KeyReferenceHash="");
public record ModPatchFile(string Source,string Path,string Kind,long Bytes,string Sha256);
public sealed class ModPatchPreview {
    public string FontRoot {get;set;}="";
    public string GameRoot {get;set;}="";
    public List<string> GameRoots {get;set;}=[];
    public string LocresTarget {get;set;}="";
    public string Package {get;set;}="";
    public string Version {get;set;}="";
    public List<ModPatchFile> Files {get;set;}=[];
    public List<string> Errors {get;set;}=[];
    public int FontCount=>Files.Count(f=>f.Kind=="font");
    public int AssetCount=>Files.Count(f=>f.Kind=="asset"&&Path.GetExtension(f.Path).ToLowerInvariant() is ".uasset" or ".umap");
    public long Bytes=>Files.Sum(f=>f.Bytes);
    public bool Ready=>Files.Count>0&&Errors.Count==0;
}

internal static class ModPatch {
    private static string L(string zh,string en)=>UiLanguage.Pick(zh,en);
    private static string Segment(string value,string label) {
        var path=ProjectFiles.Relative(value);
        if(path.Contains('/'))throw new IOException(label+L("应为单个名称。"," must be one name."));
        return path;
    }
    private static (string Root,string Prefix) FontRoot(string selected,string gameRoot) {
        if(string.IsNullOrWhiteSpace(selected)||!Directory.Exists(selected))throw new IOException(L("请选择批量替换后的字体目录。","Choose the folder containing replaced fonts."));
        var input=Path.GetFullPath(selected).TrimEnd('\\','/');ProjectFiles.Plain(input);
        if(File.Exists(Path.Combine(input,"fonts.json"))&&!Directory.Exists(Path.Combine(input,"files")))throw new IOException(L("这是原字体工程，请先批量替换，再选择替换输出目录。","This is an original font workspace. Replace the fonts first and select its output."));
        var root=Directory.Exists(Path.Combine(input,"files"))?Path.Combine(input,"files"):input;
        ProjectFiles.Plain(root);
        var info=new DirectoryInfo(root);
        string OriginalRoot(string name) {
            if(!name.Equals("files",StringComparison.OrdinalIgnoreCase))return Segment(name,"Game");
            if(string.IsNullOrWhiteSpace(gameRoot))throw new IOException(L("字体路径从 Content 开始，请填写原游戏顶层名以补全目录。","Font paths start at Content. Enter the original game root to restore the hierarchy."));
            return Segment(gameRoot,"Game");
        }
        if(info.Name.Equals("Content",StringComparison.OrdinalIgnoreCase))return(root,OriginalRoot(info.Parent?.Name??"")+"/Content/");
        if(Directory.Exists(Path.Combine(root,"Content")))return(root,OriginalRoot(info.Name)+"/");
        return(root,"");
    }
    internal static ModPatchPreview Inspect(ModPatchConfig config,Action<string> log,CancellationToken token) {
        if(config.Packages.Length>0)return PreparedMod.Inspect(config,token);
        var result=new ModPatchPreview{Package=config.Package,Version=config.Version};
        if(config.Package is not ("pak" or "iostore"))result.Errors.Add(L("请选择单 PAK 或 IoStore。","Choose single PAK or IoStore."));
        if(!Regex.IsMatch(config.Name,@"^[A-Za-z0-9_-]+_P$",RegexOptions.CultureInvariant))result.Errors.Add(L("补丁名称需以 _P 结尾，仅使用字母、数字、下划线和横线。","Patch name must end in _P and contain letters, digits, underscores or hyphens."));
        if((config.Package=="iostore"||config.Version.Length>0)&&!Regex.IsMatch(config.Version,@"^(UE4_(25|26|27)|UE5_[0-8])$"))result.Errors.Add(L("请选择游戏对应的引擎版本。","Choose the game's engine version."));
        try {
            NativeProtection.Validate(config.Encryption,config.EncryptionKey,config.KeyGuid);
            token.ThrowIfCancellationRequested();
            var (root,prefix)=string.IsNullOrWhiteSpace(config.Fonts)?("",""):FontRoot(config.Fonts,config.GameRoot);result.FontRoot=root;
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var file in (root.Length==0?Enumerable.Empty<string>():ProjectFiles.Files(root)).Order(StringComparer.OrdinalIgnoreCase)) {
                token.ThrowIfCancellationRequested();
                if(!Path.GetExtension(file).Equals(".ufont",StringComparison.OrdinalIgnoreCase))continue;
                var relative=ProjectFiles.Relative(prefix+Path.GetRelativePath(root,file).Replace('\\','/'));
                if(relative.StartsWith("originals/",StringComparison.OrdinalIgnoreCase)&&!relative.StartsWith("originals/Content/",StringComparison.OrdinalIgnoreCase))throw new IOException(L("字体路径包含多余的 originals 备份层，请从原字体工程重新替换。","Font paths contain an extra originals backup layer. Replace fonts from the original font workspace."));
                if(!relative.Contains('/'))throw new IOException(L("字体目录缺少游戏顶层名称，请选择保留原层级的替换目录。","Font paths are missing the game root. Select the replacement directory with its original hierarchy."));
                if(!seen.Add(relative))throw new IOException(L("字体路径重复：","Duplicate font path: ")+relative);
                var format=FontProject.Format(file);
                if(!format.Supported)throw new IOException(L("字体格式无效：","Invalid font format: ")+relative+" ("+format.Format+")");
                result.Files.Add(new(Path.GetFullPath(file),relative,"font",new FileInfo(file).Length,ProjectFiles.Hash(file)));
                if(result.Files.Count>10000)throw new IOException(L("字体超过 10,000 个，请拆分目录。","More than 10,000 fonts. Split the directory."));
                log(relative);
            }
            if(root.Length>0&&result.FontCount==0)result.Errors.Add(L("所选目录中没有替换后的 .ufont 文件。","No replaced .ufont files found in the selected folder."));
            if(!string.IsNullOrWhiteSpace(config.Assets)){
                var resources=Path.GetFullPath(config.Assets);if(Directory.Exists(Path.Combine(resources,"assets")))resources=Path.Combine(resources,"assets");ProjectFiles.Plain(resources);
                if(!Directory.Exists(resources))throw new DirectoryNotFoundException(resources);
                foreach(var file in ProjectFiles.Files(resources).Order(StringComparer.OrdinalIgnoreCase)){
                    token.ThrowIfCancellationRequested();if(Path.GetExtension(file).ToLowerInvariant() is not (".uasset" or ".umap" or ".uexp" or ".ubulk" or ".uptnl"))continue;
                    var relative=ProjectFiles.Relative(Path.GetRelativePath(resources,file));var parts=relative.Split('/');
                    if(parts.Length<3||!(parts[1].Equals("Content",StringComparison.OrdinalIgnoreCase)||(parts[1].Equals("Plugins",StringComparison.OrdinalIgnoreCase)&&Array.Exists(parts,p=>p.Equals("Content",StringComparison.OrdinalIgnoreCase)))))throw new IOException(L("附加资源需要保留顶层目录与 Content 层级。","Additional resources must retain the project root and Content hierarchy."));
                    if(!seen.Add(relative))throw new IOException("Duplicate resource path: "+relative);
                    if(config.Package=="iostore"&&Path.GetExtension(file).ToLowerInvariant() is ".uasset" or ".umap"&&!File.Exists(Path.ChangeExtension(file,".uexp")))throw new IOException(L("IoStore 资源缺少配套 UEXP。","An IoStore resource is missing its companion UEXP."));
                    result.Files.Add(new(Path.GetFullPath(file),relative,"asset",new FileInfo(file).Length,ProjectFiles.Hash(file)));
                }
                if(result.AssetCount==0)result.Errors.Add(L("附加资源目录中没有 Uasset 或 Umap。","No Uasset or Umap files were found in the additional resource folder."));
                if(string.IsNullOrWhiteSpace(config.Version))result.Errors.Add(L("附加资源需要选择引擎版本。","Choose an engine version for additional resources."));
            }
            result.GameRoots=result.Files.Select(f=>f.Path.Split('/')[0]).Where(s=>!s.Equals("Engine",StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList();
            if(!string.IsNullOrWhiteSpace(config.GameRoot))result.GameRoot=Segment(config.GameRoot,L("游戏顶层名","Game root"));
            else if(result.GameRoots.Count==1)result.GameRoot=result.GameRoots[0];
            else if(!string.IsNullOrWhiteSpace(config.Locres))result.Errors.Add(L("游戏顶层名不唯一或未找到，请根据原目录填写游戏顶层名。","Game root is missing or ambiguous. Enter the game's original root name."));
            if(!string.IsNullOrWhiteSpace(config.Locres)){
            var culture=Segment(config.Culture,L("语言目录","Language folder"));
            var filename=Segment(config.LocresName,L("译文目标文件名","Translation filename"));
            if(!Path.GetExtension(filename).Equals(".locres",StringComparison.OrdinalIgnoreCase))throw new IOException(L("译文目标文件名请使用 .locres 后缀。","Translation filename must end in .locres."));
            if(string.IsNullOrWhiteSpace(config.Locres)||!File.Exists(config.Locres)||!Path.GetExtension(config.Locres).Equals(".locres",StringComparison.OrdinalIgnoreCase))throw new IOException(L("请选择翻译完成的 .locres 文件。","Choose the translated .locres file."));
            ProjectFiles.Plain(config.Locres);
            if(new FileInfo(config.Locres).Length<4)throw new IOException(L("locres 文件为空或已截断。","The locres file is empty or truncated."));
            if(result.GameRoot.Length>0) {
                result.LocresTarget=ProjectFiles.Relative(result.GameRoot+"/Content/Localization/Game/"+culture+"/"+filename);
                result.Files.Add(new(Path.GetFullPath(config.Locres),result.LocresTarget,"locres",new FileInfo(config.Locres).Length,ProjectFiles.Hash(config.Locres)));
            }
            }
            if(result.Files.Count==0)result.Errors.Add(L("请选择译文、字体或图片资源。","Choose translations, fonts or image resources."));
            if(!string.IsNullOrWhiteSpace(config.Output))ProjectFiles.NewOutput(config.Output,config.Fonts,config.Locres,config.Assets);
        }catch(OperationCanceledException){throw;}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){result.Errors.Add(ex.Message);}
        return result;
    }
    internal static async Task<object> Build(ModPatchConfig config,Action<string> log,CancellationToken token) {
        if(config.Packages.Length>0)return await PreparedMod.Build(config,log,token);
        var output=ProjectFiles.NewOutput(config.Output,config.Fonts,config.Locres,config.Assets);
        var preview=Inspect(config,log,token);
        if(!preview.Ready)throw new IOException(string.Join("\n",preview.Errors));
        var parent=Path.GetDirectoryName(output)!;Directory.CreateDirectory(parent);
        var staging=Path.Combine(parent,".mod-patch-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(staging);
        try {
            var files=Path.Combine(staging,"files");var packageDirectory=Path.Combine(staging,"mod");Directory.CreateDirectory(packageDirectory);
            foreach(var file in preview.Files) {
                token.ThrowIfCancellationRequested();
                if(ProjectFiles.Hash(file.Source)!=file.Sha256)throw new IOException(L("输入文件在预检后发生变化：","Input changed after preflight: ")+file.Path);
                var target=Path.Combine(files,file.Path);Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                using(var source=File.OpenRead(file.Source))
                using(var destination=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true))
                    await source.CopyToAsync(destination,token);
                if(ProjectFiles.Hash(target)!=file.Sha256)throw new IOException(L("文件复制校验失败：","Copy verification failed: ")+file.Path);
            }
            token.ThrowIfCancellationRequested();
            var pak=Path.Combine(packageDirectory,config.Name+".pak");
            log(L("正在打包补丁资源…","Packaging patch resources…"));
            var plain=files;
            if(config.Package=="iostore"&&preview.AssetCount>0){plain=Path.Combine(staging,".plain");Directory.CreateDirectory(plain);foreach(var file in preview.Files.Where(f=>f.Kind!="asset"))ProjectFiles.Copy(Path.Combine(files,file.Path),Path.Combine(plain,file.Path));}
            var packArgs=new List<string>{"workbench-pack",plain,pak};
            if(config.Version is "UE4_25" or "UE4_26")packArgs.AddRange(["--version","V8B"]);
            var packed=await ContainerUnpacker.Backend(packArgs,"",log,token);
            using(var report=JsonDocument.Parse(packed.Trim().Split('\n').Last())){
                int expected=config.Package=="iostore"?preview.Files.Count(f=>f.Kind!="asset"):preview.Files.Count;
                if(!report.RootElement.GetProperty("readbackVerified").GetBoolean()||report.RootElement.GetProperty("files").GetInt32()!=expected)throw new IOException("PAK readback verification failed");
            }
            if(config.Package=="iostore") {
                // Loose files remain in the companion PAK; cooked resources use IoStore.
                var utoc=Path.ChangeExtension(pak,".utoc");
                await ContainerUnpacker.Backend(["to-zen",files,utoc,"--version",config.Version],"",log,token);
                await ContainerUnpacker.Backend(["verify",utoc],"",log,token);
                if(!File.Exists(utoc)||!File.Exists(Path.ChangeExtension(utoc,".ucas")))throw new IOException("IoStore companion files are missing");
            }
            await NativeProtection.Apply(packageDirectory,config.Encryption,config.EncryptionKey,config.KeyGuid,config.Version is "UE4_25" or "UE4_26"?"V8B":"V11",log,token);
            if(plain!=files)Directory.Delete(plain,true);
            foreach(var file in preview.Files){token.ThrowIfCancellationRequested();if(ProjectFiles.Hash(file.Source)!=file.Sha256)throw new IOException(L("输入文件在打包时发生变化：","Input changed during packaging: ")+file.Path);}
            var packages=Directory.GetFiles(packageDirectory).Order(StringComparer.OrdinalIgnoreCase).Select(path=>new{name=Path.GetFileName(path),path=Path.Combine(output,"mod",Path.GetFileName(path)),bytes=new FileInfo(path).Length,sha256=ProjectFiles.Hash(path)}).ToArray();
            var result=new{status="complete",output,packageDirectory=Path.Combine(output,"mod"),package=config.Package,encryption=config.Encryption,keyGuid=config.Encryption=="none"?"":config.KeyGuid.Replace("-","").ToUpperInvariant(),version=config.Version,gameRoot=preview.GameRoot,locresTarget=preview.LocresTarget,fontCount=preview.FontCount,assetCount=preview.AssetCount,fileCount=preview.Files.Count,packages,readbackVerified=true,originalsUnchanged=true,files=preview.Files};
            await ProjectFiles.Save(Path.Combine(staging,"patch.json"),result,token);
            string installPath=preview.GameRoot+"/Content/Paks/~mods";
            string install="安装说明 / Installation\n\n"+
                "安装：将 mod 目录中的全部文件一起复制到游戏的 "+installPath+" 目录。\n"+
                "Install: copy all files from the mod folder together into the game's "+installPath+" directory.\n\n";
            install+=config.Package=="pak"
                ?"配套文件：译文 locres 和字体 ufont 保存在此 PAK 中。\nFiles: the PAK contains the locres translations and ufont data.\n\n"
                :"配套文件：IoStore 的同名 .pak、.utoc 和 .ucas 必须一起使用；译文 locres 和字体 ufont 保存在配套 PAK 中。\nFiles: keep the same-name IoStore .pak, .utoc and .ucas together; locres translations and ufont data are in the companion PAK.\n\n";
            install+="卸载：仅移除本补丁的同名文件。\nUninstall: remove only this patch's same-name files.\n\n"+
                "加载条件：游戏需要支持 MOD，并且本地化路径应与游戏实际使用的路径一致。\nLoading requirements: the game must support mods, and the localization paths must match those used by the game.\n";
            await File.WriteAllTextAsync(Path.Combine(staging,"INSTALL.txt"),install+NativeProtection.Notice(config.Encryption,config.KeyGuid),token);
            token.ThrowIfCancellationRequested();Directory.Move(staging,output);return result;
        }finally{if(Directory.Exists(staging))Directory.Delete(staging,true);}
    }
}
