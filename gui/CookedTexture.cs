using System.Buffers.Binary;
using System.IO;
using System.Text;
using UAssetAPI;
using UAssetAPI.UnrealTypes;

namespace ExtractorGui;

internal sealed record TextureMip(string Extension,long Offset,int Size,int Width,int Height);

// Texture payloads are edited in place in a separate output copy. Package metadata is never reserialized.
internal sealed class CookedTexture {
    internal string File="",Name="",Format="";
    internal int ExportIndex,Width,Height;
    internal List<TextureMip> Mips=[];
    internal static string L(string zh,string en)=>UiLanguage.Pick(zh,en);
    internal static IEnumerable<string> Peers(string file){
        yield return file;
        foreach(var ext in new[]{".uexp",".ubulk",".uptnl"}){var p=Path.ChangeExtension(file,ext);if(System.IO.File.Exists(p))yield return p;}
    }
    internal static bool MayContain(string file){
        using var s=System.IO.File.OpenRead(file);if(s.Length<64)return false;
        var bytes=new byte[(int)Math.Min(s.Length,4*1024*1024)];s.ReadExactly(bytes);return bytes.AsSpan().IndexOf("Texture2D\0"u8)>=0;
    }
    internal static List<(int Index,string Name)> Exports(string file,string version){
        var a=Header(file,version);return a.Exports.Select((e,i)=>(e,i)).Where(x=>OfflineFontTexture.Class(a,x.e)=="Texture2D").Select(x=>(x.i,x.e.ObjectName.ToString())).ToList();
    }
    private static UAsset Header(string file,string version){
        ProjectFiles.Plain(file);
        return new UAsset(file,false,StructuredAssets.Version(version),null,CustomSerializationFlags.SkipLoadingExports|CustomSerializationFlags.SkipPreloadDependencyLoading);
    }
    internal static CookedTexture Open(string file,string version,int exportIndex){
        var a=Header(file,version);
        if(exportIndex<0||exportIndex>=a.Exports.Count||OfflineFontTexture.Class(a,a.Exports[exportIndex])!="Texture2D")throw new IOException(L("所选资源不是 Texture2D。","The selected resource is not a Texture2D."));
        var e=a.Exports[exportIndex];var split=System.IO.File.Exists(Path.ChangeExtension(file,".uexp"));var ext=split?".uexp":".uasset";
        var dataFile=Path.ChangeExtension(file,ext);ProjectFiles.Plain(dataFile);
        long start=e.SerialOffset-(split?new FileInfo(file).Length:0);
        if(start<0||e.SerialSize<32||start>new FileInfo(dataFile).Length-e.SerialSize)throw new IOException(L("纹理导出范围超出文件。","Texture export lies outside its file."));
        using var stream=System.IO.File.OpenRead(dataFile);stream.Position=start;
        var prefix=new byte[(int)Math.Min(e.SerialSize,65536)];stream.ReadExactly(prefix);
        var names=a.GetNameMapIndexList();int none=names.Select((n,i)=>(n.Value,i)).FirstOrDefault(x=>x.Item1=="None",("",-1)).Item2;
        var matches=new List<CookedTexture>();
        int At(long p){if(p<0||p>e.SerialSize-4)throw new IOException("Texture metadata bounds.");stream.Position=start+p;Span<byte>b=stackalloc byte[4];stream.ReadExactly(b);return BinaryPrimitives.ReadInt32LittleEndian(b);}
        long LongAt(long p){if(p<0||p>e.SerialSize-8)throw new IOException("Texture metadata bounds.");stream.Position=start+p;Span<byte>b=stackalloc byte[8];stream.ReadExactly(b);return BinaryPrimitives.ReadInt64LittleEndian(b);}
        for(int at=16;at+12<prefix.Length;at++){
            if(prefix[at]!='P'||prefix[at+1]!='F'||prefix[at+2]!='_')continue;
            try{
                int length=At(at-4);if(length is <4 or >32||at+length>prefix.Length||prefix[at+length-1]!=0)continue;
                string format=Encoding.ASCII.GetString(prefix,at,length-1);int width=At(at-16),height=At(at-12),slices=At(at-8);
                if(width is <1 or >16384||height is <1 or >16384||(slices&0x3fffffff)!=1)continue;
                TexturePixels.Size(format,width,height);
                int end=at+length,first=At(end),count=At(end+4);
                if(first<0||first>15||count is <1 or >16)continue;
                // Newer packages use data-resource indices; legacy packages serialize bulk headers per mip.
                foreach(int cookedPrefix in a.DataResources is {Count:>0}?new[]{0}:new[]{4,0}){
                    try{
                        var result=new CookedTexture{File=file,Name=e.ObjectName.ToString(),ExportIndex=exportIndex,Format=format,Width=Math.Max(1,width>>first),Height=Math.Max(1,height>>first)};long cursor=end+8;
                        for(int mip=0;mip<count;mip++){
                            int w=Math.Max(1,width>>(mip+first)),h=Math.Max(1,height>>(mip+first)),size=TexturePixels.Size(format,w,h);
                            uint flags;long offset,serialSize,rawSize;
                            if(a.DataResources is {Count:>0}){
                                int index=At(cursor);cursor+=4;if(index<0||index>=a.DataResources.Count)throw new IOException("Texture bulk index.");
                                var r=a.DataResources[index];flags=r.LegacyBulkDataFlags;offset=r.SerialOffset;serialSize=r.SerialSize;rawSize=r.RawSize;
                            }else{
                                if(cookedPrefix>0){if(At(cursor)!=1)throw new IOException("Texture mip is not cooked.");cursor+=4;}
                                flags=unchecked((uint)At(cursor));cursor+=4;bool wide=(flags&0x2000)!=0;
                                rawSize=wide?LongAt(cursor):At(cursor);cursor+=wide?8:4;serialSize=wide?LongAt(cursor):At(cursor);cursor+=wide?8:4;offset=LongAt(cursor);cursor+=8;
                            }
                            if(serialSize!=size||rawSize!=size||(flags&(2u|32u|0x8000u))!=0)throw new IOException("Compressed, unused or duplicated bulk payload.");
                            bool inline=(flags&0x40)!=0;string payloadExt;long position;
                            if(inline){
                                if(a.DataResources is {Count:>0}&&offset!=cursor)throw new IOException("Inline bulk position mismatch.");
                                payloadExt=ext;position=start+cursor;cursor+=size;
                            }else if((flags&0x100)!=0){payloadExt=(flags&0x800)!=0?".uptnl":".ubulk";position=offset;
                                // Relative legacy offsets need the package bulk-data base. Reject ambiguous layouts.
                                if(a.DataResources is not {Count:>0}&&(flags&0x10000)==0)throw new IOException("Legacy relative bulk offsets need a layout adapter.");
                            }else throw new IOException("Unsupported bulk storage layout.");
                            var payload=Path.ChangeExtension(file,payloadExt);ProjectFiles.Plain(payload);
                            if(position<0||!System.IO.File.Exists(payload)||position>new FileInfo(payload).Length-size)throw new IOException("Missing or truncated texture bulk payload.");
                            if(At(cursor)!=w||At(cursor+4)!=h||At(cursor+8)!=1)throw new IOException("Texture mip dimensions differ.");cursor+=12;
                            result.Mips.Add(new(payloadExt,position,size,w,h));
                        }
                        long noneOffset=cursor;
                        if(noneOffset+12==e.SerialSize&&At(noneOffset)==0)noneOffset+=4;
                        if(none<0||noneOffset+8!=e.SerialSize||At(noneOffset)!=none||At(noneOffset+4)!=0)throw new IOException("Virtual or trailing texture data.");
                        int formatName=names.Select((n,i)=>(n.Value,i)).FirstOrDefault(x=>x.Item1==format,("",-1)).Item2;int skipMatches=0;
                        for(int n=Math.Max(0,at-112);n+16<=at-16;n++)if(At(n)==formatName&&At(n+4)==0){long skip=LongAt(n+8);if(skip==noneOffset-(n+8)||skip==e.SerialOffset+noneOffset)skipMatches++;}
                        if(skipMatches!=1)throw new IOException("Texture platform boundary mismatch.");
                        foreach(var group in result.Mips.GroupBy(m=>m.Extension)){long last=-1;foreach(var m in group.OrderBy(m=>m.Offset)){if(m.Offset<last)throw new IOException("Overlapping texture payloads.");last=m.Offset+m.Size;}}
                        matches.Add(result);
                    }catch(Exception ex)when(ex is IOException or ArgumentException or OverflowException){}
                }
            }catch(Exception ex)when(ex is IOException or ArgumentException or OverflowException){}
        }
        if(matches.Count!=1)throw new IOException(L("纹理布局或像素格式尚未适配，或配套数据缺失。","The texture layout or pixel format is not supported, or companion data is missing."));
        return matches[0];
    }
    internal byte[] Read(TextureMip mip){using var stream=System.IO.File.OpenRead(Path.ChangeExtension(File,mip.Extension));stream.Position=mip.Offset;var bytes=new byte[mip.Size];stream.ReadExactly(bytes);return bytes;}
}
