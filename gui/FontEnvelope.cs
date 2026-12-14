using System.Buffers.Binary;
using System.IO;

namespace ExtractorGui;

// UFONT stores font bytes followed by an optional array of per-face glyph geometry.
// Geometry is derived from the original font and must not be reused with another font.
internal static class FontEnvelope {
    internal readonly record struct Layout(int Offset,int Length,bool Wrapped,bool HasGeometry);
    private static bool FontMagic(ReadOnlySpan<byte> bytes)=>bytes.Length>=4&&
        (BinaryPrimitives.ReadUInt32BigEndian(bytes)==0x10000||bytes[..4].SequenceEqual("OTTO"u8)||bytes[..4].SequenceEqual("true"u8)||bytes[..4].SequenceEqual("ttcf"u8));

    internal static Layout Read(byte[] data){
        if(FontMagic(data))return new(0,data.Length,false,false);
        if(data.Length<20)return new(0,data.Length,false,false);
        int length=BinaryPrimitives.ReadInt32LittleEndian(data);
        if(length<12||length>data.Length-8||!FontMagic(data.AsSpan(4)))
            return new(0,data.Length,false,false);
        int position=4+length;
        try{
            int faces=ReadInt(data,ref position);
            // Each nonempty face needs a boolean and three collection counts at minimum.
            if(faces<0||faces>1024||faces>(data.Length-position)/16)throw Invalid();
            for(int face=0;face<faces;face++)ReadGeometry(data,ref position);
            if(position!=data.Length)throw Invalid();
            return new(4,length,true,faces>0);
        }catch(IOException){throw Invalid();}
    }

    private static IOException Invalid()=>new(UiLanguage.Pick(
        "UFONT 几何数据格式未知、已截断或范围无效。",
        "Unknown, truncated or invalid UFONT geometry data."));
    private static int ReadInt(byte[] data,ref int position){
        if(position>data.Length-4)throw Invalid();
        int value=BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(position,4));position+=4;return value;
    }
    private static int SkipArray(byte[] data,ref int position,int width){
        int count=ReadInt(data,ref position);
        if(count<0||count>(data.Length-position)/width)throw Invalid();
        position+=count*width;return count;
    }
    private static void ReadGeometry(byte[] data,ref int position){
        int reversed=ReadInt(data,ref position);
        if(reversed is not (0 or 1))throw Invalid();
        int glyphs=ReadInt(data,ref position);
        const int recordSize=25; // glyph index, flags, five signed lengths/offsets
        if(glyphs<0||glyphs>65536||glyphs>(data.Length-position)/recordSize)throw Invalid();
        int records=position;position+=glyphs*recordSize;
        int contours=SkipArray(data,ref position,1),coordinates=SkipArray(data,ref position,2);
        var seen=new HashSet<int>();
        for(int i=0;i<glyphs;i++){
            int cursor=records+i*recordSize;
            int glyph=ReadInt(data,ref cursor);byte flags=data[cursor++];
            int mode=flags&7;
            if(glyph<0||glyph>65535||!seen.Add(glyph)||(flags&~0x17)!=0||mode is not (0 or 1 or 2 or 4))throw Invalid();
            int count=ReadInt(data,ref cursor),start=ReadInt(data,ref cursor),length=ReadInt(data,ref cursor);
            int coordinateStart=ReadInt(data,ref cursor),coordinateLength=ReadInt(data,ref cursor);
            if(count<0||start<0||start>contours||length<0||length>contours-start||
                coordinateStart<0||coordinateStart>coordinates||coordinateLength<0||coordinateLength>coordinates-coordinateStart)throw Invalid();
        }
    }

    internal static byte[] Replace(byte[] original,byte[] font,out bool geometryCleared){
        var layout=Read(original);
        // A no-op retains the original cache and envelope byte for byte.
        if(original.AsSpan(layout.Offset,layout.Length).SequenceEqual(font)){
            geometryCleared=false;return original;
        }
        geometryCleared=layout.HasGeometry;
        if(!layout.Wrapped)return font;
        var result=new byte[checked(font.Length+8)];
        BinaryPrimitives.WriteInt32LittleEndian(result,font.Length);
        font.CopyTo(result,4); // final int32 is the empty geometry-array count
        return result;
    }
}
