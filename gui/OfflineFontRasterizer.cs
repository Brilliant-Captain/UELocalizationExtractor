using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ExtractorGui;

internal static class OfflineFontRasterizer {
    internal sealed record Glyph(ushort Code,int X,int Y,int Width,int Height,int VerticalOffset,int Page=0);
    internal sealed record Atlas(int Width,int Height,byte[] Coverage,List<Glyph> Glyphs,string Family);
    internal sealed record AtlasSet(List<Atlas> Pages,List<Glyph> Glyphs,string Family,int PixelHeight);
    internal sealed record TypefaceCoverage(HashSet<char> Characters,int SupplementaryCharacters);
    internal sealed record Shape(ushort Code,Geometry? Outline,int Width,int Height,int Offset,int Left,int Top);
    internal sealed record PageLayout(int Width,int Height);
    internal sealed record Plan(List<Shape> Shapes,List<PageLayout> Pages,List<Glyph> Glyphs,string Family,long AtlasBytes,int PixelHeight,long PixelBudget=0,int PageLimit=0,bool Automatic=false);
    private static readonly Lazy<Task<Dispatcher>> Worker=new(()=>{
        var ready=new TaskCompletionSource<Dispatcher>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(()=>{ready.SetResult(Dispatcher.CurrentDispatcher);Dispatcher.Run();}){IsBackground=true,Name="Offline font renderer"};thread.SetApartmentState(ApartmentState.STA);thread.Start();return ready.Task;
    });
    [StructLayout(LayoutKind.Sequential)] private struct MemoryStatus {public uint Length,Load;public ulong TotalPhysical,AvailablePhysical,TotalPageFile,AvailablePageFile,TotalVirtual,AvailableVirtual,AvailableExtendedVirtual;}
    [DllImport("kernel32.dll",SetLastError=true)] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    internal static long AutomaticPixelBudget(){
        var status=new MemoryStatus{Length=(uint)Marshal.SizeOf<MemoryStatus>()};
        long available=GlobalMemoryStatusEx(ref status)?(long)Math.Min(status.AvailablePhysical,(ulong)long.MaxValue):Math.Min(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes,512L*1048576);
        return Math.Clamp(available/8,1048576,1024L*1048576);
    }
    internal static bool Usable(char c)=>!char.IsControl(c)&&!char.IsSurrogate(c)&&c is not ('\uFE0E' or '\uFE0F');
    internal static async Task<TypefaceCoverage> Coverage(string fontFile,CancellationToken token){
        var dispatcher=await Worker.Value;return await dispatcher.InvokeAsync(()=>{
            var face=new GlyphTypeface(new Uri(Path.GetFullPath(fontFile)));var chars=new HashSet<char>();int supplementary=0;
            foreach(var pair in face.CharacterToGlyphMap){token.ThrowIfCancellationRequested();if(pair.Value==0)continue;if(pair.Key>65535){supplementary++;continue;}if(pair.Key>=0&&Usable((char)pair.Key))chars.Add((char)pair.Key);}
            return new TypefaceCoverage(chars,supplementary);
        },DispatcherPriority.Background,token).Task;
    }
    internal static async Task<Plan> Layout(string fontFile,IReadOnlyCollection<char> required,int pixelHeight,int atlasSize,int maxPages,long byteBudget,int pixelBytes,CancellationToken token,bool automatic=false){
        var dispatcher=await Worker.Value;return await dispatcher.InvokeAsync(()=>CreatePlan(fontFile,required,pixelHeight,atlasSize,maxPages,byteBudget,pixelBytes,token,automatic),DispatcherPriority.Background,token).Task;
    }
    private static Plan CreatePlan(string fontFile,IReadOnlyCollection<char> required,int height,int size,int maxPages,long byteBudget,int pixelBytes,CancellationToken token,bool automatic){
        if(automatic){size=8192;maxPages=256;}
        if(height is <8 or >128||size is <256 or >8192||(size&(size-1))!=0||maxPages is <1 or >256||byteBudget<=0||pixelBytes is not (1 or 4))throw new IOException("Invalid font size, atlas size, page limit or pixel budget.");
        var face=new GlyphTypeface(new Uri(Path.GetFullPath(fontFile)));var missing=required.Where(c=>!char.IsControl(c)&&!char.IsWhiteSpace(c)&&(!face.CharacterToGlyphMap.TryGetValue(c,out var index)||index==0)).Distinct().Order().ToArray();
        if(missing.Length>0)throw new IOException(UiLanguage.Pick($"所选字体缺少 {missing.Length} 个所需字符（包含保留的原字符）：",$"The selected font is missing {missing.Length} required characters (including retained characters): ")+string.Join(" ",missing.Take(32).Select(c=>$"{c}(U+{(int)c:X4})")));
        // Keep the first 256 slots stable, including the conventional missing-glyph slot 127.
        var codes=Enumerable.Range(0,256).Select(i=>(char)i).Concat(required).Distinct().Order().ToArray();
        var shapes=new List<Shape>();int baseline=(int)Math.Ceiling(face.Baseline*height);
        foreach(var c in codes){
            token.ThrowIfCancellationRequested();var actual=c==127?'?':c;
            if(char.IsWhiteSpace(actual)&&!face.CharacterToGlyphMap.ContainsKey(actual))actual=' ';
            if((char.IsControl(actual)&&actual!=' ')||!face.CharacterToGlyphMap.TryGetValue(actual,out var glyph)||glyph==0){shapes.Add(new(c,null,0,0,0,0,0));continue;}
            var outline=face.GetGlyphOutline(glyph,height,height);var bounds=outline.Bounds;
            int advance=Math.Max(1,(int)Math.Ceiling(face.AdvanceWidths[glyph]*height));
            if(advance>size)throw new IOException("Glyph advance exceeds atlas width.");
            if(bounds.IsEmpty||bounds.Width<=0||bounds.Height<=0){shapes.Add(new(c,null,advance,0,0,0,0));continue;}
            int left=(int)Math.Floor(Math.Min(0,bounds.Left)),top=(int)Math.Floor(bounds.Top);
            int width=Math.Max(advance,(int)Math.Ceiling(bounds.Right))-left,h=(int)Math.Ceiling(bounds.Bottom)-top;
            if(width+4>size||h+4>size)throw new IOException(UiLanguage.Pick("单个字形超过图集尺寸，请增大图集或减小字号。","A glyph exceeds the atlas dimensions. Increase the atlas size or reduce the font size."));
            outline.Freeze();shapes.Add(new(c,outline,width,h,baseline+top,left,top));
        }
        string family=face.FamilyNames.Values.FirstOrDefault()??"Font";
        if(!automatic)return Pack(shapes,family,height,size,maxPages,byteBudget,pixelBytes,token);
        var candidates=new List<Plan>();
        foreach(int candidateSize in new[]{256,512,1024,2048,4096,8192}){
            token.ThrowIfCancellationRequested();if(shapes.Any(g=>g.Width+4>candidateSize||g.Height+4>candidateSize))continue;
            try{candidates.Add(Pack(shapes,family,height,candidateSize,256,long.MaxValue,pixelBytes,token));}catch(IOException){}
        }
        if(candidates.Count==0)throw new IOException(UiLanguage.Pick("完整字符集超过离线图集的页数或尺寸范围，请减少字符或降低字号。","The full character set exceeds offline atlas page or size limits. Reduce coverage or font size."));
        var fitting=candidates.Where(p=>p.AtlasBytes<=byteBudget).ToList();
        if(fitting.Count==0){long requiredBytes=candidates.Min(p=>p.AtlasBytes);throw new IOException(UiLanguage.Pick($"自动规划需要约 {requiredBytes/1048576d:F1} MiB，超过当前自动预算 {byteBudget/1048576d:F0} MiB。请减少字符、降低字号或释放内存后重试。",$"Automatic planning requires about {requiredBytes/1048576d:F1} MiB, above the current automatic budget of {byteBudget/1048576d:F0} MiB. Reduce coverage or font size, or free memory and try again."));}
        long minimum=fitting.Min(p=>p.AtlasBytes);
        return fitting.Where(p=>p.AtlasBytes<=minimum*1.15).OrderBy(p=>p.Pages.Count).ThenBy(p=>p.AtlasBytes).ThenBy(p=>p.Pages[0].Width).First() with{PixelBudget=byteBudget,PageLimit=256,Automatic=true};
    }
    private static Plan Pack(List<Shape> shapes,string family,int height,int size,int maxPages,long byteBudget,int pixelBytes,CancellationToken token){
        var positions=new Dictionary<ushort,(int Page,int X,int Y)>();var pages=new List<PageLayout>();int x=2,y=2,row=0,page=0,bottom=4;
        void FinishPage(){int used=64;while(used<bottom)used*=2;pages.Add(new(size,used));}
        foreach(var shape in shapes.Where(s=>s.Width>0&&s.Height>0).OrderByDescending(s=>s.Height).ThenByDescending(s=>s.Width).ThenBy(s=>s.Code)){
            token.ThrowIfCancellationRequested();
            if(x+shape.Width+2>size){x=2;y+=row+4;row=0;}
            if(y+shape.Height+2>size){
                FinishPage();if(++page>=maxPages)throw new IOException(UiLanguage.Pick($"字形超过 {maxPages} 页上限，请增大图集、减少字符或调整字号。",$"Glyphs exceed the {maxPages}-page limit. Increase the atlas size, reduce coverage or adjust the font size."));
                x=2;y=2;row=0;bottom=4;
            }
            positions[shape.Code]=(page,x,y);bottom=Math.Max(bottom,y+shape.Height+2);x+=shape.Width+4;row=Math.Max(row,shape.Height);
        }
        FinishPage();long bytes=pages.Sum(p=>checked((long)p.Width*p.Height*pixelBytes));
        if(bytes>byteBudget)throw new IOException(UiLanguage.Pick($"图集需要约 {bytes/1048576d:F1} MiB，超过单字库像素预算 {byteBudget/1048576d:F0} MiB。请减少字符、降低字号或提高预算。",$"Atlases require about {bytes/1048576d:F1} MiB, above the per-font pixel budget of {byteBudget/1048576d:F0} MiB. Reduce coverage or font size, or increase the budget."));
        var glyphs=shapes.Select(s=>{var p=positions.GetValueOrDefault(s.Code);return new Glyph(s.Code,p.X,p.Y,s.Width,s.Height,s.Offset,p.Page);}).ToList();
        return new(shapes,pages,glyphs,family,bytes,height,byteBudget,maxPages);
    }
    internal static async Task<AtlasSet> Render(Plan plan,Action<string> log,CancellationToken token){
        var dispatcher=await Worker.Value;return await dispatcher.InvokeAsync(()=>{
            var pages=new List<Atlas>();var glyphs=plan.Glyphs.ToDictionary(g=>g.Code);
            for(int page=0;page<plan.Pages.Count;page++){
                token.ThrowIfCancellationRequested();var layout=plan.Pages[page];var visual=new DrawingVisual();
                using(var drawing=visual.RenderOpen())foreach(var shape in plan.Shapes){
                    token.ThrowIfCancellationRequested();var g=glyphs[shape.Code];if(shape.Outline==null||g.Page!=page)continue;
                    drawing.PushTransform(new TranslateTransform(g.X-shape.Left,g.Y-shape.Top));drawing.DrawGeometry(Brushes.White,null,shape.Outline);drawing.Pop();
                }
                var bitmap=new RenderTargetBitmap(layout.Width,layout.Height,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
                var bgra=new byte[checked(layout.Width*layout.Height*4)];bitmap.CopyPixels(bgra,layout.Width*4,0);var mask=new byte[layout.Width*layout.Height];for(int i=0;i<mask.Length;i++)mask[i]=bgra[i*4+3];bitmap.Clear();
                pages.Add(new(layout.Width,layout.Height,mask,plan.Glyphs.Where(g=>g.Page==page).ToList(),plan.Family));
                log(UiLanguage.Pick($"已绘制图集 {page+1}/{plan.Pages.Count}",$"Rendered atlas {page+1}/{plan.Pages.Count}"));
            }
            return new AtlasSet(pages,plan.Glyphs,plan.Family,plan.PixelHeight);
        },DispatcherPriority.Background,token).Task;
    }
    internal static byte[] Pixels(Atlas atlas,bool grayscale,bool distance,CancellationToken token=default){
        byte[] mask=distance?DistanceField(atlas.Coverage,atlas.Width,atlas.Height,token):atlas.Coverage;
        if(grayscale)return mask;
        var pixels=new byte[checked(mask.Length*4)];for(int i=0;i<mask.Length;i++){pixels[i*4]=pixels[i*4+1]=pixels[i*4+2]=255;pixels[i*4+3]=mask[i];}return pixels;
    }
    private static byte[] DistanceField(byte[] mask,int width,int height,CancellationToken token){
        float[] Transform(bool inside){
            var values=new float[mask.Length];for(int i=0;i<values.Length;i++)values[i]=(mask[i]>=128)==inside?0:1e6f;
            void Pass(bool reverse){int start=reverse?values.Length-1:0,end=reverse?-1:values.Length,step=reverse?-1:1;
                for(int i=start;i!=end;i+=step){if((i&65535)==0)token.ThrowIfCancellationRequested();int x=i%width,y=i/width;float v=values[i];int px=x-step,py=y-step;if(px>=0&&px<width)v=Math.Min(v,values[i-step]+1);if(py>=0&&py<height){v=Math.Min(v,values[i-step*width]+1);if(px>=0&&px<width)v=Math.Min(v,values[i-step*width-step]+1.414214f);int nx=x+step;if(nx>=0&&nx<width)v=Math.Min(v,values[i-step*width+step]+1.414214f);}values[i]=v;}
            }Pass(false);Pass(true);return values;
        }
        var toInside=Transform(true);var toOutside=Transform(false);var output=new byte[mask.Length];for(int i=0;i<output.Length;i++)output[i]=(byte)Math.Clamp(128+(toOutside[i]-toInside[i])*16,0,255);return output;
    }
    internal static void SavePreview(Atlas atlas,string path){
        var pixels=Pixels(atlas,false,false);var image=BitmapSource.Create(atlas.Width,atlas.Height,96,96,PixelFormats.Bgra32,null,pixels,atlas.Width*4);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using var file=File.Create(path);encoder.Save(file);
    }
}
