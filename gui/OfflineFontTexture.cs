using System.Buffers.Binary;
using System.IO;
using System.Text;
using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.PropertyTypes.Structs;
using UAssetAPI.UnrealTypes;

namespace ExtractorGui;

internal sealed class OfflineFontTexture {
    internal int ExportIndex,Prefix,StringOffset,StringEnd,DataOffset,DataSize,Width,Height,NameOffset,SkipOffset,NoneOffset,ResourceIndex=-1,LegacyCountOffset,LegacyDiskOffset,LegacyOffset;
    internal bool WideBulk,AbsoluteSkip,AbsoluteBulk,RelativeBulk;
    internal string Format="";
    internal int ImportedSizeOffset=-1;
    internal byte[] Bytes=[];
    internal bool Gray=>Format is "PF_G8" or "PF_R8";
    private static int I32(byte[] b,int p)=>BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(p,4));
    private static long I64(byte[] b,int p)=>BinaryPrimitives.ReadInt64LittleEndian(b.AsSpan(p,8));
    private static void Put32(byte[] b,int p,int n)=>BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(p,4),n);
    private static void Put64(byte[] b,int p,long n)=>BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(p,8),n);
    private static int Size(string format,int width,int height)=>checked(format switch{
        "PF_DXT1"=>((width+3)/4)*((height+3)/4)*8,
        "PF_DXT3" or "PF_DXT5" or "PF_BC7"=>((width+3)/4)*((height+3)/4)*16,
        "PF_B8G8R8A8" or "PF_R8G8B8A8"=>width*height*4,
        "PF_G8" or "PF_R8"=>width*height,
        _=>throw new IOException("Unsupported font atlas pixel format: "+format)
    });
    internal static string Class(UAsset asset,Export export)=>export.ClassIndex.Index<0?asset.Imports[-export.ClassIndex.Index-1].ObjectName.ToString():"";
    internal static OfflineFontTexture Read(UAsset asset,int index){
        var export=asset.Exports[index];byte[] bytes=export is RawExport raw?raw.Data:export.Extras;
        int prefix=checked((int)export.SerialSize-bytes.Length);var matches=new List<OfflineFontTexture>();
        var names=asset.GetNameMapIndexList();int none=names.Select((n,i)=>(n.Value,i)).FirstOrDefault(x=>x.Item1=="None",("",-1)).Item2;
        for(int at=16;at+16<Math.Min(bytes.Length,65536);at++){
            if(bytes[at]!='P'||bytes[at+1]!='F'||bytes[at+2]!='_')continue;
            try{
                int length=I32(bytes,at-4);if(length is <4 or >32||at+length>=bytes.Length||bytes[at+length-1]!=0)continue;
                string format=Encoding.ASCII.GetString(bytes,at,length-1);int width=I32(bytes,at-16),height=I32(bytes,at-12),slices=I32(bytes,at-8);
                if(width is <1 or >16384||height is <1 or >16384||slices!=1)continue;
                int count=Size(format,width,height),end=at+length;
                if(I32(bytes,end)!=0||I32(bytes,end+4)!=1)continue;
                var item=new OfflineFontTexture{ExportIndex=index,Prefix=prefix,Bytes=bytes.ToArray(),StringOffset=at-4,StringEnd=end,DataSize=count,Width=width,Height=height,Format=format};
                int header=end+8;
                if(asset.DataResources is {Count:>0}){
                    int resource=I32(bytes,header);if(resource<0||resource>=asset.DataResources.Count)continue;
                    var r=asset.DataResources[resource];if((r.LegacyBulkDataFlags&0x40)==0||r.SerialSize!=count||r.RawSize!=count)continue;
                    item.ResourceIndex=resource;item.DataOffset=header+4;
                    if(r.SerialOffset!=prefix+item.DataOffset)continue;
                }else{
                    uint flags=unchecked((uint)I32(bytes,header));if((flags&0x40)==0||(flags&0x102)!=0)continue;
                    item.WideBulk=(flags&0x2000)!=0;int widthOfCount=item.WideBulk?8:4;
                    item.LegacyCountOffset=header+4;item.LegacyDiskOffset=header+4+widthOfCount;item.LegacyOffset=header+4+widthOfCount*2;item.DataOffset=item.LegacyOffset+8;
                    long elements=item.WideBulk?I64(bytes,item.LegacyCountOffset):I32(bytes,item.LegacyCountOffset),disk=item.WideBulk?I64(bytes,item.LegacyDiskOffset):I32(bytes,item.LegacyDiskOffset);
                    if(elements!=count||disk!=count)continue;
                    long offset=I64(bytes,item.LegacyOffset);item.AbsoluteBulk=offset==export.SerialOffset+prefix+item.DataOffset;item.RelativeBulk=offset==prefix+item.DataOffset;
                    if(!item.AbsoluteBulk&&!item.RelativeBulk&&offset!=0)continue;
                }
                int dimensions=checked(item.DataOffset+count);if(dimensions+24!=bytes.Length||I32(bytes,dimensions)!=width||I32(bytes,dimensions+4)!=height||I32(bytes,dimensions+8)!=1||I32(bytes,dimensions+12)!=0)continue;
                item.NoneOffset=dimensions+16;if(none<0||I32(bytes,item.NoneOffset)!=none||I32(bytes,item.NoneOffset+4)!=0)continue;
                int formatIndex=names.Select((n,i)=>(n.Value,i)).FirstOrDefault(x=>x.Item1==format,("",-1)).Item2;if(formatIndex<0)continue;
                var possible=new List<(int Position,bool Absolute)>();
                for(int n=Math.Max(0,at-100);n+16<=at-16;n++)if(I32(bytes,n)==formatIndex&&I32(bytes,n+4)==0){
                    long skip=I64(bytes,n+8);
                    if(skip==item.NoneOffset-(n+8))possible.Add((n,false));
                    else if(skip==export.SerialOffset+prefix+item.NoneOffset)possible.Add((n,true));
                }
                if(possible.Count!=1)continue;item.NameOffset=possible[0].Position;item.SkipOffset=item.NameOffset+8;item.AbsoluteSkip=possible[0].Absolute;matches.Add(item);
            }catch(Exception ex)when(ex is ArgumentOutOfRangeException or OverflowException or IOException){}
        }
        if(matches.Count!=1)throw new IOException(UiLanguage.Pick("字体图集不是受支持的单层内联纹理：","The font atlas is not a supported single-mip inline texture: ")+export.ObjectName);
        var match=matches[0];
        if(export is RawExport){
            // The raw property stream precedes the cooked platform data. A unique source-size pair
            // identifies its retained ImportedSize without changing unrelated properties.
            var dimensions=new List<int>();
            for(int n=0;n+8<=Math.Max(0,match.NameOffset-12);n++)if(I32(bytes,n)==match.Width&&I32(bytes,n+4)==match.Height)dimensions.Add(n);
            if(dimensions.Count>1)throw new IOException("Ambiguous imported texture dimensions.");
            if(dimensions.Count==1)match.ImportedSizeOffset=dimensions[0];
        }
        return match;
    }
    internal OfflineFontTexture Duplicate(UAsset asset,string name){
        int index=asset.Exports.Count;var source=asset.Exports[ExportIndex];var copy=(Export)source.Clone();copy.Asset=asset;copy.ObjectName=new FName(asset,name);copy.Extras=source.Extras.ToArray();
        if(source is RawExport raw&&copy is RawExport cloned)cloned.Data=raw.Data.ToArray();
        else if(source is NormalExport normal&&copy is NormalExport clonedNormal)clonedNormal.Data=normal.Data.Select(p=>(UAssetAPI.PropertyTypes.Objects.PropertyData)p.Clone()).ToList();
        else throw new IOException("Unsupported font texture export type.");
        FPackageIndex Remap(FPackageIndex value)=>new(value.Index==ExportIndex+1?index+1:value.Index);
        copy.SerializationBeforeSerializationDependencies=(source.SerializationBeforeSerializationDependencies??[]).Select(Remap).ToList();
        copy.CreateBeforeSerializationDependencies=(source.CreateBeforeSerializationDependencies??[]).Select(Remap).ToList();
        copy.SerializationBeforeCreateDependencies=(source.SerializationBeforeCreateDependencies??[]).Select(Remap).ToList();
        copy.CreateBeforeCreateDependencies=(source.CreateBeforeCreateDependencies??[]).Select(Remap).ToList();
        if(asset.DependsMap is {Count:>0}){
            if(asset.DependsMap.Count!=index)throw new IOException("Font export dependency table differs from export count.");
            asset.DependsMap.Add(asset.DependsMap[ExportIndex].Select(v=>v==ExportIndex+1?index+1:v).ToArray());
        }
        if(ResourceIndex>=0){
            var resource=asset.DataResources[ResourceIndex];resource.OuterIndex=Remap(resource.OuterIndex);
            int resourceIndex=asset.DataResources.Count;asset.DataResources.Add(resource);
            var bytes=copy is RawExport rawCopy?rawCopy.Data:copy.Extras;Put32(bytes,DataOffset-4,resourceIndex);
        }
        asset.Exports.Add(copy);return Read(asset,index);
    }
    internal void Replace(UAsset asset,int width,int height,byte[] pixels,bool gray){
        if(asset.Exports[ExportIndex] is NormalExport normal){
            var imported=normal.Data.OfType<StructPropertyData>().FirstOrDefault(p=>p.Name.ToString()=="ImportedSize");
            var point=imported?.Value.OfType<IntPointPropertyData>().SingleOrDefault();
            if(point!=null){point.Value=[width,height];point.IsZero=false;imported!.IsZero=false;}
        }else if(ImportedSizeOffset<0)throw new IOException("Imported texture dimensions need a property-aware adapter.");
        var format=gray?"PF_G8":"PF_B8G8R8A8";if(pixels.Length!=Size(format,width,height))throw new IOException("Font atlas pixel size differs.");
        var name=Encoding.ASCII.GetBytes(format+"\0");int stringDelta=4+name.Length-(StringEnd-StringOffset),delta=stringDelta+pixels.Length-DataSize;
        var updated=new byte[checked(Bytes.Length+delta)];Bytes.AsSpan(0,StringOffset).CopyTo(updated);Put32(updated,StringOffset,name.Length);name.CopyTo(updated,StringOffset+4);
        Bytes.AsSpan(StringEnd,DataOffset-StringEnd).CopyTo(updated.AsSpan(StringEnd+stringDelta));pixels.CopyTo(updated,DataOffset+stringDelta);Bytes.AsSpan(DataOffset+DataSize).CopyTo(updated.AsSpan(DataOffset+stringDelta+pixels.Length));
        Bytes=updated;DataOffset+=stringDelta;StringEnd+=stringDelta;NoneOffset+=delta;LegacyCountOffset+=stringDelta;LegacyDiskOffset+=stringDelta;LegacyOffset+=stringDelta;DataSize=pixels.Length;Width=width;Height=height;Format=format;
        Put32(Bytes,StringOffset-12,width);Put32(Bytes,StringOffset-8,height);Put32(Bytes,DataOffset+DataSize,width);Put32(Bytes,DataOffset+DataSize+4,height);
        if(ImportedSizeOffset>=0){Put32(Bytes,ImportedSizeOffset,width);Put32(Bytes,ImportedSizeOffset+4,height);}
        int ni=asset.AddNameReference(new FString(format));Put32(Bytes,NameOffset,ni);
        if(ResourceIndex>=0){var r=asset.DataResources[ResourceIndex];r.SerialSize=r.RawSize=pixels.Length;r.SerialOffset=Prefix+DataOffset;asset.DataResources[ResourceIndex]=r;}
        else if(WideBulk){Put64(Bytes,LegacyCountOffset,pixels.Length);Put64(Bytes,LegacyDiskOffset,pixels.Length);}
        else{Put32(Bytes,LegacyCountOffset,pixels.Length);Put32(Bytes,LegacyDiskOffset,pixels.Length);}
        Commit(asset);
    }
    internal void Commit(UAsset asset){
        var export=asset.Exports[ExportIndex];Put64(Bytes,SkipOffset,AbsoluteSkip?export.SerialOffset+Prefix+NoneOffset:NoneOffset-SkipOffset);
        if(ResourceIndex<0){if(AbsoluteBulk)Put64(Bytes,LegacyOffset,export.SerialOffset+Prefix+DataOffset);else if(RelativeBulk)Put64(Bytes,LegacyOffset,Prefix+DataOffset);}
        if(export is RawExport raw)raw.Data=Bytes;else export.Extras=Bytes;
    }
}
