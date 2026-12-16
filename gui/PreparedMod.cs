using System.IO;
namespace ExtractorGui;
internal static class PreparedMod {
    private static string Root(string path){path=Path.GetFullPath(path);if(Directory.Exists(Path.Combine(path,"mod")))path=Path.Combine(path,"mod");if(!Directory.Exists(path))throw new IOException("Choose an existing MOD folder.");ProjectFiles.Plain(path);return path;}
    internal static ModPatchPreview Inspect(ModPatchConfig c,CancellationToken token){var preview=new ModPatchPreview();
        try{string root=Root(c.Packages);if(c.Fonts.Length+c.Locres.Length+c.Assets.Length>0)throw new IOException("Choose either resource inputs or an existing MOD folder.");NativeProtection.Validate(c.Encryption,c.EncryptionKey,c.KeyGuid);
            var info=ContainerUnpacker.Inspect(new UnpackConfig(Input:root,Mode:"directory"),token).GetAwaiter().GetResult();if(!info.Ready)throw new IOException(string.Join("\n",info.Errors));
            if(info.NeedsAes)throw new IOException("This entry accepts unencrypted MOD output. Keep existing encrypted packages with their original key settings.");
            if(c.Encryption!="none"&&info.Containers.Any(e=>e.Partitions>1))throw new IOException("Rebuild partitioned MOD containers before changing encryption.");
            preview.Package=info.Containers.Any(e=>e.Kind=="IoStore")?"iostore":"pak";
            var names=Directory.GetFiles(root).Where(p=>Path.GetExtension(p).ToLowerInvariant() is ".pak" or ".utoc" or ".ucas" or ".sig").ToArray();if(c.Encryption!="none"&&names.Any(p=>Path.GetExtension(p).Equals(".sig",StringComparison.OrdinalIgnoreCase)))throw new IOException("Signed MOD packages need signing support before encryption changes.");if(names.Length>512)throw new IOException("Choose a MOD output folder with at most 512 container files.");
            foreach(var file in names){token.ThrowIfCancellationRequested();ProjectFiles.Plain(file);preview.Files.Add(new(file,ProjectFiles.Relative(Path.GetFileName(file)),"container",new FileInfo(file).Length,ProjectFiles.Hash(file)));}
            if(preview.Package=="iostore")foreach(var toc in names.Where(p=>Path.GetExtension(p).Equals(".utoc",StringComparison.OrdinalIgnoreCase)))if(!File.Exists(Path.ChangeExtension(toc,".pak")))throw new IOException("Keep the companion PAK beside each UTOC.");
            if(c.Output.Length>0)ProjectFiles.NewOutput(c.Output,c.Packages);
        }catch(OperationCanceledException){throw;}catch(Exception ex)when(ex is IOException or ArgumentException){preview.Errors.Add(ex.Message);}return preview;
    }
    internal static async Task<object> Build(ModPatchConfig c,Action<string> log,CancellationToken token){string output=ProjectFiles.NewOutput(c.Output,c.Packages);var preview=Inspect(c,token);if(!preview.Ready)throw new IOException(string.Join("\n",preview.Errors));
        string parent=Path.GetDirectoryName(output)!;Directory.CreateDirectory(parent);string staging=Path.Combine(parent,".mod-copy-"+Guid.NewGuid().ToString("N")),mod=Path.Combine(staging,"mod");Directory.CreateDirectory(mod);
        try{foreach(var file in preview.Files){token.ThrowIfCancellationRequested();if(ProjectFiles.Hash(file.Source)!=file.Sha256)throw new IOException("MOD input changed after inspection.");ProjectFiles.Copy(file.Source,Path.Combine(mod,file.Path));}
            await NativeProtection.Apply(mod,c.Encryption,c.EncryptionKey,c.KeyGuid,"V11",log,token);
            foreach(var file in preview.Files)if(ProjectFiles.Hash(file.Source)!=file.Sha256)throw new IOException("MOD input changed during packaging.");
            var packages=Directory.GetFiles(mod).Order().Select(p=>new{name=Path.GetFileName(p),path=Path.Combine(output,"mod",Path.GetFileName(p)),bytes=new FileInfo(p).Length,sha256=ProjectFiles.Hash(p)}).ToArray();
            var result=new{output,packageDirectory=Path.Combine(output,"mod"),package=preview.Package,encryption=c.Encryption,keyGuid=c.Encryption=="none"?"":c.KeyGuid.Replace("-","").ToUpperInvariant(),fontCount=0,assetCount=0,fileCount=packages.Length,locresTarget="",packages,originalsUnchanged=true,readbackVerified=true};
            await ProjectFiles.Save(Path.Combine(staging,"patch.json"),result,token);await File.WriteAllTextAsync(Path.Combine(staging,"INSTALL.txt"),"MOD 安装 / Installation\n\n将 mod 目录内的全部容器文件一起放入客户端 Content/Paks/~mods，保留文件名。客户端需支持此类 MOD。\nCopy every container from mod into the client's Content/Paks/~mods, preserving filenames. The client must support these mods.\n"+NativeProtection.Notice(c.Encryption,c.KeyGuid),token);
            token.ThrowIfCancellationRequested();Directory.Move(staging,output);return result;
        }finally{if(Directory.Exists(staging))Directory.Delete(staging,true);}
    }
}
