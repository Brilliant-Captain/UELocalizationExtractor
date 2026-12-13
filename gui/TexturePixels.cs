using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BCnEncoder.Decoder;
using BCnEncoder.Encoder;
using BCnEncoder.Shared;

namespace ExtractorGui;

internal static class TexturePixels {
    internal static int Size(string format,int w,int h)=>checked(format switch{
        "PF_DXT1" or "PF_BC4"=>((w+3)/4)*((h+3)/4)*8,
        "PF_DXT3" or "PF_DXT5" or "PF_BC5" or "PF_BC7"=>((w+3)/4)*((h+3)/4)*16,
        "PF_B8G8R8A8" or "PF_R8G8B8A8"=>w*h*4,
        "PF_G8" or "PF_R8"=>w*h,
        _=>throw new IOException(CookedTexture.L("暂未支持的图片像素格式：","Unsupported image pixel format: ")+format)
    });
    private static CompressionFormat Compression(string format)=>format switch{"PF_DXT1"=>CompressionFormat.Bc1WithAlpha,"PF_DXT3"=>CompressionFormat.Bc2,"PF_DXT5"=>CompressionFormat.Bc3,"PF_BC4"=>CompressionFormat.Bc4,"PF_BC5"=>CompressionFormat.Bc5,"PF_BC7"=>CompressionFormat.Bc7,_=>throw new IOException("Unknown block compression.")};
    internal static byte[] Decode(byte[] bytes,int w,int h,string format){
        if(bytes.Length!=Size(format,w,h))throw new IOException("Texture pixel length differs.");
        if(format.StartsWith("PF_DXT")||format.StartsWith("PF_BC"))return MemoryMarshal.AsBytes(new BcDecoder().DecodeRaw(bytes,w,h,Compression(format)).AsSpan()).ToArray();
        if(format=="PF_R8G8B8A8")return bytes;
        var rgba=new byte[checked(w*h*4)];
        for(int i=0;i<w*h;i++){if(format=="PF_B8G8R8A8"){rgba[i*4]=bytes[i*4+2];rgba[i*4+1]=bytes[i*4+1];rgba[i*4+2]=bytes[i*4];rgba[i*4+3]=bytes[i*4+3];}else{rgba[i*4]=rgba[i*4+1]=rgba[i*4+2]=bytes[i];rgba[i*4+3]=255;}}
        return rgba;
    }
    internal static async Task<byte[]> Encode(byte[] rgba,int w,int h,string format,CancellationToken token){
        token.ThrowIfCancellationRequested();if(rgba.Length!=checked(w*h*4))throw new IOException("Image pixel length differs.");
        if(format.StartsWith("PF_DXT")||format.StartsWith("PF_BC")){
            var encoder=new BcEncoder(Compression(format));encoder.OutputOptions.GenerateMipMaps=false;encoder.OutputOptions.Quality=CompressionQuality.Balanced;
            var result=await encoder.EncodeToRawBytesAsync(rgba,w,h,BCnEncoder.Encoder.PixelFormat.Rgba32,token);return result.Single();
        }
        if(format=="PF_R8G8B8A8")return rgba;
        var bytes=new byte[Size(format,w,h)];
        for(int i=0;i<w*h;i++){if(format=="PF_B8G8R8A8"){bytes[i*4]=rgba[i*4+2];bytes[i*4+1]=rgba[i*4+1];bytes[i*4+2]=rgba[i*4];bytes[i*4+3]=rgba[i*4+3];}else bytes[i]=rgba[i*4];}
        return bytes;
    }
    internal static BitmapSource Bitmap(byte[] rgba,int w,int h){
        var bgra=new byte[rgba.Length];for(int i=0;i<rgba.Length;i+=4){bgra[i]=rgba[i+2];bgra[i+1]=rgba[i+1];bgra[i+2]=rgba[i];bgra[i+3]=rgba[i+3];}
        var image=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,bgra,w*4);image.Freeze();return image;
    }
    internal static byte[] Png(byte[] rgba,int w,int h,int max=0){
        BitmapSource bitmap=Bitmap(rgba,w,h);
        if(max>0&&Math.Max(w,h)>max){double factor=(double)max/Math.Max(w,h);bitmap=new TransformedBitmap(bitmap,new ScaleTransform(factor,factor));}
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var stream=new MemoryStream();encoder.Save(stream);return stream.ToArray();
    }
    internal static byte[] LoadPng(string path,int width,int height){
        ProjectFiles.Plain(path);if(new FileInfo(path).Length>256L*1024*1024)throw new IOException(CookedTexture.L("PNG 文件超过 256 MiB。","The PNG file exceeds 256 MiB."));
        using var stream=System.IO.File.OpenRead(path);var decoder=new PngBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat|BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad);
        var frame=decoder.Frames.Single();if(frame.PixelWidth!=width||frame.PixelHeight!=height)throw new IOException(CookedTexture.L("PNG 尺寸必须与原图相同：","PNG dimensions must match the original: ")+width+" × "+height);
        var bitmap=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);var bytes=new byte[checked(width*height*4)];bitmap.CopyPixels(bytes,width*4,0);
        for(int i=0;i<bytes.Length;i+=4)(bytes[i],bytes[i+2])=(bytes[i+2],bytes[i]);return bytes;
    }
    // Alpha-weighted box filtering prevents transparent edge colors leaking into lower mip levels.
    internal static byte[] Resize(byte[] rgba,int width,int height,int w,int h,CancellationToken token){
        if(w==width&&h==height)return rgba;var result=new byte[checked(w*h*4)];
        for(int y=0;y<h;y++){token.ThrowIfCancellationRequested();int y0=y*height/h,y1=Math.Max(y0+1,(y+1)*height/h);
            for(int x=0;x<w;x++){int x0=x*width/w,x1=Math.Max(x0+1,(x+1)*width/w);long r=0,g=0,b=0,a=0;int count=0;
                for(int yy=y0;yy<y1;yy++)for(int xx=x0;xx<x1;xx++){int i=(yy*width+xx)*4,alpha=rgba[i+3];r+=rgba[i]*alpha;g+=rgba[i+1]*alpha;b+=rgba[i+2]*alpha;a+=alpha;count++;}
                int p=(y*w+x)*4;if(a>0){result[p]=(byte)(r/a);result[p+1]=(byte)(g/a);result[p+2]=(byte)(b/a);}result[p+3]=(byte)(a/count);
            }
        }return result;
    }
}
