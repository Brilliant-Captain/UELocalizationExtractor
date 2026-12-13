using System.IO;
using System.Security.Cryptography;
using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.PropertyTypes.Objects;
using UAssetAPI.PropertyTypes.Structs;
using UAssetAPI.UnrealTypes;

namespace ExtractorGui;

internal sealed class OfflineFontAsset {
    internal UAsset Asset;
    internal NormalExport Font;
    internal List<OfflineFontTexture> Textures=[];
    internal OfflineFontTexture Target;
    internal string Mode;
    internal int PixelHeight;
    private readonly string file;
    private readonly string version;
    private OfflineFontAsset(string path,string version){
        file=path;this.version=version;ProjectFiles.Plain(path);Asset=new UAsset(path,StructuredAssets.Version(version),OfflineFontSchema.Create());
        var fonts=Asset.Exports.Where(e=>OfflineFontTexture.Class(Asset,e)=="Font").ToList();
        if(fonts.Count!=1||fonts[0] is not NormalExport font)throw new IOException(UiLanguage.Pick("离线 Font 属性布局尚未适配。","The offline Font property layout is not supported."));
        Font=font;
        if(Get(font,"Characters") is not ArrayPropertyData chars||chars.Value.Length==0||Get(font,"Textures") is not ArrayPropertyData pages||pages.Value.Length==0)throw new IOException(UiLanguage.Pick("此资源使用运行时字体，请使用 UFONT 模式。","This resource uses runtime fonts. Use UFONT mode."));
        foreach(var page in pages.Value){
            if(page is not ObjectPropertyData reference||reference.Value.Index<=0)throw new IOException(UiLanguage.Pick("独立外部图集布局尚未适配。","Separate external font atlas packages are not supported."));
            int index=reference.Value.Index-1;if(index>=Asset.Exports.Count||OfflineFontTexture.Class(Asset,Asset.Exports[index])!="Texture2D")throw new IOException("Invalid font texture reference.");
            if(Textures.Any(t=>t.ExportIndex==index))throw new IOException("Shared font atlas references need a dedicated layout.");
            Textures.Add(OfflineFontTexture.Read(Asset,index));
        }
        if(Textures.Count>256)throw new IOException("Offline fonts support at most 256 atlas page references.");
        Target=Textures[0];Mode=Target.Gray?"gray":"alpha";
        if(Get(font,"ImportOptions") is StructPropertyData options){
            if(Get(options,"bUseDistanceFieldAlpha") is BoolPropertyData distance&&distance.Value&&Target.Gray)Mode="distance-field";
            if(Get(options,"Height") is FloatPropertyData height)PixelHeight=(int)Math.Round(height.Value*4/3);
        }
        if(PixelHeight is <8 or >128)PixelHeight=Math.Clamp(chars.Value.OfType<StructPropertyData>().SelectMany(s=>s.Value).OfType<FontCharacterPropertyData>().Select(p=>p.Value.VSize).DefaultIfEmpty(48).Max(),8,128);
        if(Font.Extras.Length<4)throw new IOException("Font character map is truncated.");
        int count=BitConverter.ToInt32(Font.Extras);if(count<0||count>65536||Font.Extras.Length!=4+count*4)throw new IOException("Unsupported font character map layout.");
    }
    internal static PropertyData? Get(NormalExport value,string name)=>value.Data.FirstOrDefault(p=>p.Name.ToString()==name);
    private static PropertyData? Get(StructPropertyData value,string name)=>value.Value.FirstOrDefault(p=>p.Name.ToString()==name);
    internal static OfflineFontAsset Open(string path,string version)=>new(path,version);
    internal static bool IsFontHeader(string path,string version){
        using(var file=File.OpenRead(path)){if(file.Length<64)return false;var bytes=new byte[(int)Math.Min(file.Length,4*1024*1024)];file.ReadExactly(bytes);if(bytes.AsSpan().IndexOf("Font\0"u8)<0)return false;}
        var header=new UAsset(path,false,StructuredAssets.Version(version),null,CustomSerializationFlags.SkipLoadingExports|CustomSerializationFlags.SkipPreloadDependencyLoading);
        return header.Exports.Any(e=>OfflineFontTexture.Class(header,e)=="Font");
    }
    internal HashSet<char> ExistingCharacters(){
        var array=((ArrayPropertyData)Get(Font,"Characters")!).Value;
        bool remapped=Get(Font,"IsRemapped") is IntPropertyData value&&value.Value!=0;
        var mapping=new Dictionary<ushort,int>();
        if(remapped){int count=BitConverter.ToInt32(Font.Extras);for(int i=0;i<count;i++){
            ushort code=BitConverter.ToUInt16(Font.Extras,4+i*4),index=BitConverter.ToUInt16(Font.Extras,6+i*4);
            if(index>=array.Length||!mapping.TryAdd(code,index))throw new IOException("Invalid or duplicate offline font character mapping.");
        }}else{if(array.Length>65536)throw new IOException("Offline font character array exceeds BMP capacity.");for(int i=0;i<array.Length;i++)mapping.Add((ushort)i,i);}
        var result=new HashSet<char>();
        foreach(var pair in mapping){
            if(array[pair.Value] is not StructPropertyData item||item.Value.OfType<FontCharacterPropertyData>().SingleOrDefault() is not {} glyph)throw new IOException("Unsupported font character record.");
            var g=glyph.Value;if(g.USize<0||g.VSize<0)throw new IOException("Invalid font glyph dimensions.");if(g.TextureIndex>=Textures.Count)throw new IOException("Font character references an invalid atlas page.");
            if(OfflineFontRasterizer.Usable((char)pair.Key)&&(g.USize>0||g.VSize>0))result.Add((char)pair.Key);
        }
        return result;
    }
    internal void ValidateWritable(int generatedPages){
        if(!Asset.VerifyBinaryEquality())throw new IOException(UiLanguage.Pick("原字体资源存在未覆盖的序列化差异。","The source font contains unsupported serialization differences."));
        if(generatedPages>Textures.Count&&Asset.DependsMap is {Count:>0}&&Asset.DependsMap.Count!=Asset.Exports.Count)throw new IOException("Font export dependency table differs from export count.");
        foreach(var page in Textures.Take(generatedPages))if(Asset.Exports[page.ExportIndex] is RawExport&&page.ImportedSizeOffset<0)throw new IOException(UiLanguage.Pick("图集尺寸属性尚未适配，请保留此资源并使用其他布局适配器。","The atlas dimension properties need a different layout adapter."));
    }
    internal void Replace(OfflineFontRasterizer.AtlasSet atlases,string mode,string destination,bool split=false,CancellationToken token=default){
        if(!Asset.VerifyBinaryEquality())throw new IOException(UiLanguage.Pick("原字体资源存在未覆盖的序列化差异。","The source font contains unsupported serialization differences."));
        ValidateWritable(atlases.Pages.Count);
        if(atlases.Pages.Count is <1 or >256)throw new IOException("Invalid font atlas page count.");
        if(split)Asset.UseSeparateBulkDataFiles=true;
        if(mode=="auto")mode=Mode;if(mode is not ("alpha" or "gray" or "distance-field"))throw new IOException("Unknown font rendering mode.");
        var pages=(ArrayPropertyData)Get(Font,"Textures")!;var references=pages.Value.ToList();int originalTexture=Target.ExportIndex+1;
        var names=Asset.Exports.Select(e=>e.ObjectName.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        while(Textures.Count<atlases.Pages.Count){
            token.ThrowIfCancellationRequested();string prefix=Font.ObjectName+"_AtlasPage"+(Textures.Count+1).ToString("D3"),name=prefix;for(int n=2;!names.Add(name);n++)name=prefix+"_"+n;
            var texture=Target.Duplicate(Asset,name);Textures.Add(texture);var reference=(ObjectPropertyData)pages.Value[0].Clone();reference.Value=new FPackageIndex(texture.ExportIndex+1);references.Add(reference);
            void Add(List<FPackageIndex>? list){if(list?.Any(p=>p.Index==originalTexture)==true)list.Add(new FPackageIndex(texture.ExportIndex+1));}
            Add(Font.SerializationBeforeSerializationDependencies);Add(Font.CreateBeforeSerializationDependencies);Add(Font.SerializationBeforeCreateDependencies);Add(Font.CreateBeforeCreateDependencies);
            int fontIndex=Asset.Exports.IndexOf(Font);
            if(Asset.DependsMap is {Count:>0}&&Asset.DependsMap[fontIndex].Contains(originalTexture))Asset.DependsMap[fontIndex]=Asset.DependsMap[fontIndex].Append(texture.ExportIndex+1).ToArray();
        }
        pages.Value=references.ToArray();pages.IsZero=false;
        var array=(ArrayPropertyData)Get(Font,"Characters")!;var prototype=(StructPropertyData)array.Value[0];var character=(FontCharacterPropertyData)prototype.Value[0];
        array.Value=atlases.Glyphs.Select(g=>{
            var p=(StructPropertyData)prototype.Clone();var c=(FontCharacterPropertyData)character.Clone();
            c.Value=new FFontCharacter{StartU=g.X,StartV=g.Y,USize=g.Width,VSize=g.Height,TextureIndex=checked((byte)g.Page),VerticalOffset=g.VerticalOffset};p.Value=[c];p.IsZero=false;return (PropertyData)p;
        }).ToArray();array.IsZero=false;
        using(var stream=new MemoryStream()){
            using var writer=new BinaryWriter(stream);writer.Write(atlases.Glyphs.Count);for(int i=0;i<atlases.Glyphs.Count;i++){writer.Write(atlases.Glyphs[i].Code);writer.Write(checked((ushort)i));}Font.Extras=stream.ToArray();
        }
        if(Get(Font,"IsRemapped") is IntPropertyData mapped){mapped.Value=1;mapped.IsZero=false;}else Font["IsRemapped"]=new IntPropertyData(new FName(Asset,"IsRemapped")){Value=1};
        if(Get(Font,"ImportOptions") is StructPropertyData options){
            if(Get(options,"Height") is FloatPropertyData fontHeight&&Math.Round(fontHeight.Value*4/3)!=atlases.PixelHeight){fontHeight.Value=atlases.PixelHeight*0.75f;fontHeight.IsZero=false;}
            if(Get(options,"FontName") is StrPropertyData name){name.Value=new FString(atlases.Family);name.IsZero=false;}
            if(Get(options,"bUseDistanceFieldAlpha") is BoolPropertyData distance){distance.Value=mode=="distance-field";distance.IsZero=false;}else if(mode=="distance-field")options["bUseDistanceFieldAlpha"]=new BoolPropertyData(new FName(Asset,"bUseDistanceFieldAlpha")){Value=true};
            void Dimension(string name,int value){if(Get(options,name) is IntPropertyData property){property.Value=value;property.IsZero=false;}else options[name]=new IntPropertyData(new FName(Asset,name)){Value=value};}
            Dimension("TexturePageWidth",atlases.Pages.Max(p=>p.Width));Dimension("TexturePageMaxHeight",atlases.Pages.Max(p=>p.Height));
        }
        var hashes=new List<byte[]>();
        for(int i=0;i<atlases.Pages.Count;i++){
            token.ThrowIfCancellationRequested();var atlas=atlases.Pages[i];var pixels=OfflineFontRasterizer.Pixels(atlas,mode!="alpha",mode=="distance-field",token);hashes.Add(SHA256.HashData(pixels));Textures[i].Replace(Asset,atlas.Width,atlas.Height,pixels,mode!="alpha");
        }
        // Retain unused original exports and references; existing material references remain valid.
        using(Asset.WriteData()){}foreach(var texture in Textures)texture.Commit(Asset);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);Asset.Write(destination);
        var after=Open(destination,version);if(!after.Asset.VerifyBinaryEquality())throw new IOException("Font resource readback differs.");
        for(int i=0;i<atlases.Pages.Count;i++){
            token.ThrowIfCancellationRequested();var atlas=atlases.Pages[i];var block=after.Textures[i];
            if(block.Width!=atlas.Width||block.Height!=atlas.Height||!SHA256.HashData(block.Bytes.AsSpan(block.DataOffset,block.DataSize)).SequenceEqual(hashes[i]))throw new IOException("Font atlas readback differs.");
            if(after.Asset.Exports[block.ExportIndex] is RawExport&&block.ImportedSizeOffset<0)throw new IOException("Imported texture dimensions differ from the atlas dimensions.");
            if(mode=="alpha"&&block.Format!="PF_B8G8R8A8")throw new IOException("The atlas Alpha channel was not preserved.");
        }
        var glyphs=((ArrayPropertyData)Get(after.Font,"Characters")!).Value;if(glyphs.Length!=atlases.Glyphs.Count||!after.Font.Extras.SequenceEqual(Font.Extras))throw new IOException("Font character map readback differs.");
        foreach(var glyph in glyphs.Cast<StructPropertyData>().SelectMany(p=>p.Value).OfType<FontCharacterPropertyData>()){
            var value=glyph.Value;if(value.TextureIndex>=atlases.Pages.Count)throw new IOException("Invalid rebuilt font atlas page reference.");var block=after.Textures[value.TextureIndex];
            if(value.StartU<0||value.StartV<0||value.USize<0||value.VSize<0||(long)value.StartU+value.USize>block.Width||(long)value.StartV+value.VSize>block.Height)throw new IOException("Font glyph UV bounds differ from the atlas dimensions.");
        }
    }
}
