using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace ExtractorGui;
internal sealed record WaveAudio(int Rate,int Channels,short[] Samples,string Sha256) {
    internal int Frames=>Samples.Length/Channels;
    internal double Seconds=>(double)Frames/Rate;
    internal static WaveAudio Read(string path) {
        if(new FileInfo(path).Length>256L*1024*1024)throw new IOException("WAV exceeds 256 MiB.");
        byte[] data=File.ReadAllBytes(path);if(data.Length<44||!data.AsSpan(0,4).SequenceEqual("RIFF"u8)||!data.AsSpan(8,4).SequenceEqual("WAVE"u8))throw new IOException("Choose a RIFF WAV file.");
        long end=BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(4))+8L;if(end>data.Length)throw new IOException("Truncated WAV.");
        int format=0,channels=0,rate=0,bits=0,align=0;byte[]? pcm=null;
        for(int p=12;p+8<=end;) {
            uint length=BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(p+4));if(length>int.MaxValue||(long)p+8+length>end)throw new IOException("Invalid WAV chunk.");
            var chunk=data.AsSpan(p+8,(int)length);
            if(data.AsSpan(p,4).SequenceEqual("fmt "u8)) {
                if(chunk.Length<16)throw new IOException("Truncated WAV format.");
                format=BinaryPrimitives.ReadUInt16LittleEndian(chunk);channels=BinaryPrimitives.ReadUInt16LittleEndian(chunk[2..]);rate=BinaryPrimitives.ReadInt32LittleEndian(chunk[4..]);align=BinaryPrimitives.ReadUInt16LittleEndian(chunk[12..]);bits=BinaryPrimitives.ReadUInt16LittleEndian(chunk[14..]);
                if(format==65534){if(chunk.Length<40)throw new IOException("Truncated extensible WAV.");format=BinaryPrimitives.ReadUInt16LittleEndian(chunk[24..]);}
            } else if(data.AsSpan(p,4).SequenceEqual("data"u8)){if(pcm!=null)throw new IOException("Multiple WAV data chunks are unsupported.");pcm=chunk.ToArray();}
            p=checked(p+8+(int)length+((int)length&1));
        }
        if(pcm==null||channels is not (1 or 2)||rate<2000||rate>192000||format is not (1 or 3)||bits is not (8 or 16 or 24 or 32)||format==3&&bits!=32||align!=channels*(bits/8)||pcm.Length==0||pcm.Length%align!=0)throw new IOException("Use mono/stereo PCM or float32 WAV.");
        if((double)pcm.Length/align/rate>600)throw new IOException("WAV duration exceeds 10 minutes.");
        int width=bits/8;var samples=new short[pcm.Length/width];
        for(int i=0;i<samples.Length;i++) {
            var s=pcm.AsSpan(i*width,width);double value=format==3?BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(s))*32768:bits switch {8=>(s[0]-128)*256,16=>BinaryPrimitives.ReadInt16LittleEndian(s),24=>((s[0]|s[1]<<8|s[2]<<16)<<8>>8)/256d,32=>BinaryPrimitives.ReadInt32LittleEndian(s)/65536d,_=>0};
            if(!double.IsFinite(value))throw new IOException("WAV contains non-finite samples.");samples[i]=(short)Math.Clamp(Math.Round(value),short.MinValue,short.MaxValue);
        }
        return new(rate,channels,samples,Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant());
    }
    internal byte[] ToPcm(int rate,int channels,CancellationToken token) {
        int count=checked((int)Math.Round((double)Frames*rate/Rate));if(count<1)throw new IOException("Audio is too short.");var result=new byte[checked(count*channels*2)];
        double At(int frame,int channel)=>channels==1&&Channels==2?(Samples[frame*2]+Samples[frame*2+1])/2d:Samples[frame*Channels+(Channels==1?0:channel)];
        for(int i=0;i<count;i++){if((i&65535)==0)token.ThrowIfCancellationRequested();double position=(double)i*Rate/rate;int left=Math.Min((int)position,Frames-1),right=Math.Min(left+1,Frames-1);double mix=position-left;
            for(int c=0;c<channels;c++){short value=(short)Math.Clamp(Math.Round(At(left,c)*(1-mix)+At(right,c)*mix),short.MinValue,short.MaxValue);BinaryPrimitives.WriteInt16LittleEndian(result.AsSpan((i*channels+c)*2),value);}}
        return result;
    }
}

internal sealed class BinkCodec {
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]private delegate int EncodeFn(IntPtr pcm,uint bytes,uint rate,byte channels,out IntPtr output,out uint size);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]private delegate void FreeFn(IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]private delegate IntPtr ApiFn();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]private delegate uint MemoryFn(uint rate,uint channels);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]private delegate uint StartFn(IntPtr state,uint rate,uint channels,byte interleaved,byte wide);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]private delegate uint DecodeFn(IntPtr state,IntPtr output,uint length,ref IntPtr input,IntPtr end);
    private readonly EncodeFn encode;private readonly FreeFn free;private readonly MemoryFn memory;private readonly StartFn start;private readonly DecodeFn decode;
    internal BinkCodec(){var module=NativeLibrary.Load(Path.Combine(Bundle.Root,"audio","BinkAudioCodec.dll"));
        T Get<T>(string name)where T:Delegate=>Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(module,name));
        encode=Get<EncodeFn>("encode_pcm");free=Get<FreeFn>("free_encoded");var api=Get<ApiFn>("decoder_api")();memory=Marshal.GetDelegateForFunctionPointer<MemoryFn>(Marshal.ReadIntPtr(api));start=Marshal.GetDelegateForFunctionPointer<StartFn>(Marshal.ReadIntPtr(api,IntPtr.Size));decode=Marshal.GetDelegateForFunctionPointer<DecodeFn>(Marshal.ReadIntPtr(api,IntPtr.Size*2));}
    internal byte[] Encode(byte[] pcm,int rate,int channels){var pin=GCHandle.Alloc(pcm,GCHandleType.Pinned);IntPtr output=IntPtr.Zero;
        try{int status=encode(pin.AddrOfPinnedObject(),(uint)pcm.Length,(uint)rate,(byte)channels,out output,out uint size);if(status!=0||output==IntPtr.Zero||size<28||size>256*1024*1024)throw new IOException("Audio encoder failed: "+status);var data=new byte[size];Marshal.Copy(output,data,0,data.Length);return data;}
        finally{if(output!=IntPtr.Zero)free(output);pin.Free();}}
    internal byte[] PreviewWave(byte[] encoded,int seconds,CancellationToken token){
        if(encoded.Length<28||!encoded.AsSpan(0,4).SequenceEqual("ABEU"u8))throw new IOException("Invalid Bink audio source.");
        int rate=checked((int)BinkSound.U32(encoded,8)),channels=encoded[5],frames=checked((int)BinkSound.U32(encoded,12)),skip=28+BinkSound.U16(encoded,24)*2;
        if(rate<2000||rate>192000||channels is not (1 or 2)||frames<1||skip>encoded.Length)throw new IOException("Unsupported Bink preview format.");
        int wanted=checked(Math.Min(frames,rate*seconds)*channels*2);var payload=encoded[skip..];var chain=BinkSound.Frames(payload,BinkSound.U16(encoded,16));
        var input=Marshal.AllocHGlobal(payload.Length+80);var stateBuffer=Marshal.AllocHGlobal(checked((int)memory((uint)rate,(uint)channels)+16));var outputBuffer=Marshal.AllocHGlobal(8224);
        try{Marshal.Copy(payload,0,input,payload.Length);Marshal.Copy(new byte[80],0,input+payload.Length,80);var state=new IntPtr((stateBuffer.ToInt64()+15)&~15L);var output=new IntPtr((outputBuffer.ToInt64()+15)&~15L);
            if(start(state,(uint)rate,(uint)channels,1,1)==0)throw new IOException("Audio decoder initialization failed.");using var pcm=new MemoryStream(wanted);var buffer=new byte[8192];
            foreach(var frame in chain){token.ThrowIfCancellationRequested();var ptr=input+frame.Offset;uint used=decode(state,output,8192,ref ptr,input+frame.Offset+frame.Size);if(ptr!=input+frame.Offset+frame.Size||used==0||used>8192)throw new IOException("Audio decoder bounds differ.");int length=frame.Trim.HasValue?checked(frame.Trim.Value*channels*2):(int)used;if(length>used)throw new IOException("Audio decoded duration differs.");length=Math.Min(length,wanted-(int)pcm.Length);Marshal.Copy(output,buffer,0,length);pcm.Write(buffer,0,length);if(pcm.Length==wanted)break;}
            if(pcm.Length!=wanted)throw new IOException("Audio decoded duration differs.");using var result=new MemoryStream();using(var writer=new BinaryWriter(result,Encoding.UTF8,true)){writer.Write("RIFF"u8);writer.Write(36+wanted);writer.Write("WAVEfmt "u8);writer.Write(16);writer.Write((ushort)1);writer.Write((ushort)channels);writer.Write(rate);writer.Write(rate*channels*2);writer.Write((ushort)(channels*2));writer.Write((ushort)16);writer.Write("data"u8);writer.Write(wanted);pcm.Position=0;pcm.CopyTo(result);}return result.ToArray();
        }finally{Marshal.FreeHGlobal(input);Marshal.FreeHGlobal(stateBuffer);Marshal.FreeHGlobal(outputBuffer);}
    }
    internal double Verify(byte[] encoded,byte[] pcm,int rate,int channels,CancellationToken token){
        int count=BinkSound.U16(encoded,24),offset=checked(28+count*2);var payload=encoded[offset..];var frames=BinkSound.Frames(payload,BinkSound.U16(encoded,16));
        var input=Marshal.AllocHGlobal(payload.Length+80);var stateBuffer=Marshal.AllocHGlobal(checked((int)memory((uint)rate,(uint)channels)+16));var outputBuffer=Marshal.AllocHGlobal(8224);
        try{Marshal.Copy(payload,0,input,payload.Length);Marshal.Copy(new byte[80],0,input+payload.Length,80);var state=new IntPtr((stateBuffer.ToInt64()+15)&~15L);var output=new IntPtr((outputBuffer.ToInt64()+15)&~15L);
            if(start(state,(uint)rate,(uint)channels,1,1)==0)throw new IOException("Audio decoder initialization failed.");int at=0;double xy=0,xx=0,yy=0;var buffer=new byte[8192];
            foreach(var frame in frames){token.ThrowIfCancellationRequested();var ptr=input+frame.Offset;uint used=decode(state,output,8192,ref ptr,input+frame.Offset+frame.Size);if(ptr!=input+frame.Offset+frame.Size||used==0||used>8192)throw new IOException("Audio decoder bounds differ.");int length=frame.Trim.HasValue?checked(frame.Trim.Value*channels*2):(int)used;if(length>used||at+length>pcm.Length||length%2!=0)throw new IOException("Audio decoded duration differs.");Marshal.Copy(output,buffer,0,length);
                for(int i=0;i<length;i+=2){double x=BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(at+i)),y=BinaryPrimitives.ReadInt16LittleEndian(buffer.AsSpan(i));xy+=x*y;xx+=x*x;yy+=y*y;}at+=length;}
            if(at!=pcm.Length)throw new IOException("Audio frame count differs after encoding.");double correlation=xx==0?(yy/Math.Max(1,at/2)<=16?1:0):yy>0?xy/Math.Sqrt(xx*yy):0;if(correlation<0.90)throw new IOException("Audio waveform differs after encoding.");return correlation;
        }finally{Marshal.FreeHGlobal(input);Marshal.FreeHGlobal(stateBuffer);Marshal.FreeHGlobal(outputBuffer);}
    }
}

internal sealed record BinkSound(int Header,int Properties,int Channels,int Rate,int SampleFrames,int BulkMap) {
    internal static ushort U16(byte[] b,int p)=>BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p,2));
    internal static uint U32(byte[] b,int p)=>BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(p,4));
    internal sealed record Frame(int Offset,int Size,int Total,int? Trim);
    internal static List<Frame> Frames(byte[] data,int maximum){var frames=new List<Frame>();int p=0;
        while(p<data.Length){int begin=p;if(p+4>data.Length||U16(data,p)!=0x9999)throw new IOException("Invalid Bink audio frame.");int size=U16(data,p+2);p+=4;int? trim=null;if(size==65535){if(p+4>data.Length)throw new IOException("Truncated Bink frame.");size=U16(data,p);trim=U16(data,p+2);p+=4;}if(size<1||size>maximum||p+size>data.Length)throw new IOException("Bink frame exceeds bounds.");frames.Add(new(p,size,p+size-begin,trim));p+=size;if(frames.Count>65535)throw new IOException("Too many Bink frames.");}return frames;}
    internal static BinkSound Read(byte[] asset,byte[] bulk){
        if(asset.Length<142||U32(asset,0)!=0)throw new IOException("Unsupported SoundWave package layout.");int q=checked((int)U32(asset,4)),h=checked(q+82);
        if(q<64||h+60!=asset.Length||!asset.AsSpan(h,4).SequenceEqual("ABEU"u8)||asset[h+4]!=1||U16(asset,h+18)!=1||U16(asset,h+24)!=0||U16(asset,h+26)!=1)throw new IOException("Supported profile: Bink v1 streamed SoundWave with one payload.");
        int channels=asset[h+5],rate=checked((int)U32(asset,h+8)),frames=checked((int)U32(asset,h+12));if(channels is not (1 or 2)||rate!=48000||frames<1||U32(asset,q+8)!=channels||U32(asset,q+12)!=rate)throw new IOException("Supported profile: 48 kHz mono/stereo Bink SoundWave.");
        if(U32(asset,h+44)!=bulk.Length||U32(asset,h+48)!=bulk.Length||bulk.Length<15||!bulk.AsSpan(0,11).SequenceEqual(new byte[]{0x53,0x45,0x45,0x4b,0,0x80,7,0,0,0,0}))throw new IOException("SoundWave streaming sizes or seek header differ.");
        int count=checked((int)U32(bulk,11));if(count<1||count>65535||15+count*2>bulk.Length)throw new IOException("Invalid streaming seek table.");var payload=bulk[(15+count*2)..];var chain=Frames(payload,U16(asset,h+16));if(chain.Count!=count||U32(asset,h+20)!=28+2*count+payload.Length)throw new IOException("SoundWave seek count differs.");
        for(int i=0;i<count;i++)if(U16(bulk,15+i*2)!=(i==0?0:chain[i-1].Total))throw new IOException("SoundWave seek offsets differ.");
        var markers=new List<int>();for(int i=0;i+16<=q;i++)if(BinaryPrimitives.ReadUInt64LittleEndian(asset.AsSpan(i))==ulong.MaxValue&&BinaryPrimitives.ReadUInt64LittleEndian(asset.AsSpan(i+8))==(ulong)bulk.Length)markers.Add(i+8);
        if(markers.Count!=1)throw new IOException("Unsupported bulk data map.");return new(h,q,channels,rate,frames,markers[0]);
    }
    internal (byte[] Asset,byte[] Bulk) Replace(byte[] original,byte[] bulk,byte[] encoded){
        if(encoded.Length<28||!encoded.AsSpan(0,4).SequenceEqual("ABEU"u8)||encoded[4]!=1||encoded[5]!=Channels||U32(encoded,8)!=Rate||U16(encoded,26)!=1)throw new IOException("Bink encoder format differs.");
        int count=U16(encoded,24),offset=checked(28+count*2);if(offset>encoded.Length)throw new IOException("Truncated encoded audio.");var payload=encoded[offset..];var frames=Frames(payload,U16(encoded,16));if(frames.Count!=count||count==0)throw new IOException("Encoded seek table differs.");
        var nextBulk=new byte[checked(15+2*count+payload.Length)];bulk.AsSpan(0,11).CopyTo(nextBulk);BinaryPrimitives.WriteUInt32LittleEndian(nextBulk.AsSpan(11),(uint)count);
        for(int i=0;i<count;i++){if(U16(encoded,28+i*2)!=frames[i].Total)throw new IOException("Encoded seek deltas differ.");BinaryPrimitives.WriteUInt16LittleEndian(nextBulk.AsSpan(15+i*2),(ushort)(i==0?0:frames[i-1].Total));}payload.CopyTo(nextBulk,15+2*count);
        byte[] next=original.ToArray();BinaryPrimitives.WriteUInt64LittleEndian(next.AsSpan(BulkMap),(ulong)nextBulk.Length);int sampleFrames=checked((int)U32(encoded,12));
        BinaryPrimitives.WriteSingleLittleEndian(next.AsSpan(Properties+16),(float)sampleFrames/Rate);BinaryPrimitives.WriteSingleLittleEndian(next.AsSpan(Properties+20),sampleFrames);
        encoded.AsSpan(0,24).CopyTo(next.AsSpan(Header));BinaryPrimitives.WriteUInt16LittleEndian(next.AsSpan(Header+24),0);BinaryPrimitives.WriteUInt16LittleEndian(next.AsSpan(Header+26),1);
        BinaryPrimitives.WriteUInt32LittleEndian(next.AsSpan(Header+44),(uint)nextBulk.Length);BinaryPrimitives.WriteUInt32LittleEndian(next.AsSpan(Header+48),(uint)nextBulk.Length);Read(next,nextBulk);return(next,nextBulk);
    }
}
