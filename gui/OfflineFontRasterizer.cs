using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ExtractorGui;

internal static class OfflineFontRasterizer {
    internal sealed record Glyph(ushort Code,int X,int Y,int Width,int Height,int VerticalOffset);
    internal sealed record Atlas(int Width,int Height,byte[] Coverage,List<Glyph> Glyphs,string Family);
    private sealed record Shape(ushort Code,Geometry? Outline,int Width,int Height,int Offset,int Left,int Top);
    private static readonly Lazy<Task<Dispatcher>> Worker=new(()=>{
        var ready=new TaskCompletionSource<Dispatcher>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(()=>{ready.SetResult(Dispatcher.CurrentDispatcher);Dispatcher.Run();}){IsBackground=true,Name="Offline font renderer"};thread.SetApartmentState(ApartmentState.STA);thread.Start();return ready.Task;
    });
    internal static async Task<Atlas> Render(string fontFile,IReadOnlyCollection<char> required,int pixelHeight,int atlasSize,CancellationToken token){
        var dispatcher=await Worker.Value;return await dispatcher.InvokeAsync(()=>Create(fontFile,required,pixelHeight,atlasSize,token),DispatcherPriority.Background,token).Task;
    }
    private static Atlas Create(string fontFile,IReadOnlyCollection<char> required,int height,int size,CancellationToken token){
        if(height is <8 or >128||size is <256 or >8192||(size&(size-1))!=0)throw new IOException("Choose a font size from 8 to 128 and a power-of-two atlas from 256 to 8192.");
        var face=new GlyphTypeface(new Uri(Path.GetFullPath(fontFile)));var missing=required.Where(c=>!char.IsControl(c)&&!char.IsWhiteSpace(c)&&(!face.CharacterToGlyphMap.TryGetValue(c,out var index)||index==0)).Distinct().ToArray();
        if(missing.Length>0)throw new IOException(UiLanguage.Pick("所选字体缺少字符：","The selected font is missing characters: ")+new string(missing.Take(60).ToArray()));
        var codes=Enumerable.Range(0,256).Select(i=>(char)i).Concat(required).Distinct().Order().ToArray();
        var shapes=new List<Shape>();int baseline=(int)Math.Ceiling(face.Baseline*height);
        foreach(var c in codes){
            token.ThrowIfCancellationRequested();var actual=c==127?'?':c;
            if((char.IsControl(actual)&&actual!=' ')||!face.CharacterToGlyphMap.TryGetValue(actual,out var glyph)||glyph==0){shapes.Add(new(c,null,0,0,0,0,0));continue;}
            var outline=face.GetGlyphOutline(glyph,height,height);var bounds=outline.Bounds;
            int advance=Math.Max(1,(int)Math.Ceiling(face.AdvanceWidths[glyph]*height));
            if(bounds.IsEmpty||bounds.Width<=0||bounds.Height<=0){shapes.Add(new(c,null,advance,0,0,0,0));continue;}
            int left=(int)Math.Floor(Math.Min(0,bounds.Left)),top=(int)Math.Floor(bounds.Top);
            int width=Math.Max(advance,(int)Math.Ceiling(bounds.Right))-left,h=(int)Math.Ceiling(bounds.Bottom)-top;
            outline.Freeze();shapes.Add(new(c,outline,width,h,baseline+top,left,top));
        }
        var positions=new Dictionary<ushort,(int X,int Y)>();int x=2,y=2,row=0;
        foreach(var shape in shapes.Where(s=>s.Width>0&&s.Height>0).OrderByDescending(s=>s.Height).ThenByDescending(s=>s.Width)){
            if(x+shape.Width+2>size){x=2;y+=row+4;row=0;}
            if(y+shape.Height+2>size)throw new IOException(UiLanguage.Pick("字形超出图集容量，请增大图集或减小字号。","The glyphs exceed atlas capacity. Increase the atlas size or reduce the font size."));
            positions[shape.Code]=(x,y);x+=shape.Width+4;row=Math.Max(row,shape.Height);
        }
        int usedHeight=64;while(usedHeight<y+row+2)usedHeight*=2;
        var visual=new DrawingVisual();
        using(var drawing=visual.RenderOpen())foreach(var shape in shapes){
            token.ThrowIfCancellationRequested();if(shape.Outline==null)continue;var p=positions[shape.Code];drawing.PushTransform(new TranslateTransform(p.X-shape.Left,p.Y-shape.Top));drawing.DrawGeometry(Brushes.White,null,shape.Outline);drawing.Pop();
        }
        var bitmap=new RenderTargetBitmap(size,usedHeight,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
        var bgra=new byte[checked(size*usedHeight*4)];bitmap.CopyPixels(bgra,size*4,0);var mask=new byte[size*usedHeight];for(int i=0;i<mask.Length;i++)mask[i]=bgra[i*4+3];
        var list=shapes.Select(s=>{var p=positions.GetValueOrDefault(s.Code);return new Glyph(s.Code,p.X,p.Y,s.Width,s.Height,s.Offset);}).ToList();
        return new(size,usedHeight,mask,list,face.FamilyNames.Values.FirstOrDefault()??"Font");
    }
    internal static byte[] Pixels(Atlas atlas,bool grayscale,bool distance){
        byte[] mask=distance?DistanceField(atlas.Coverage,atlas.Width,atlas.Height):atlas.Coverage;
        if(grayscale)return mask;
        var pixels=new byte[checked(mask.Length*4)];for(int i=0;i<mask.Length;i++){pixels[i*4]=pixels[i*4+1]=pixels[i*4+2]=255;pixels[i*4+3]=mask[i];}return pixels;
    }
    private static byte[] DistanceField(byte[] mask,int width,int height){
        float[] Transform(bool inside){
            var values=new float[mask.Length];for(int i=0;i<values.Length;i++)values[i]=(mask[i]>=128)==inside?0:1e6f;
            void Pass(bool reverse){int start=reverse?values.Length-1:0,end=reverse?-1:values.Length,step=reverse?-1:1;
                for(int i=start;i!=end;i+=step){int x=i%width,y=i/width;float v=values[i];int px=x-step,py=y-step;if(px>=0&&px<width)v=Math.Min(v,values[i-step]+1);if(py>=0&&py<height){v=Math.Min(v,values[i-step*width]+1);if(px>=0&&px<width)v=Math.Min(v,values[i-step*width-step]+1.414214f);int nx=x+step;if(nx>=0&&nx<width)v=Math.Min(v,values[i-step*width+step]+1.414214f);}values[i]=v;}
            }Pass(false);Pass(true);return values;
        }
        var toInside=Transform(true);var toOutside=Transform(false);var output=new byte[mask.Length];for(int i=0;i<output.Length;i++)output[i]=(byte)Math.Clamp(128+(toOutside[i]-toInside[i])*16,0,255);return output;
    }
    internal static void SavePreview(Atlas atlas,string path){
        var pixels=Pixels(atlas,false,false);var image=BitmapSource.Create(atlas.Width,atlas.Height,96,96,PixelFormats.Bgra32,null,pixels,atlas.Width*4);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using var file=File.Create(path);encoder.Save(file);
    }
}
