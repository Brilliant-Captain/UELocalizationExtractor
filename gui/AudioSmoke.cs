using System.Buffers.Binary;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
namespace ExtractorGui;
public partial class MainWindow {
    private async Task VerifyAudioPage(){
        _finishing=true;
        try{
            Browser.CoreWebView2.IsMuted=true;
            string root=Path.GetFullPath(_args[2]+".audio-work");Directory.CreateDirectory(root);string wave=Path.Combine(root,"Sample.wav");
            int rate=44100,frames=8820;using(var stream=File.Create(wave))using(var w=new BinaryWriter(stream)){
                w.Write("RIFF"u8);w.Write(36+frames*4);w.Write("WAVEfmt "u8);w.Write(16);w.Write((ushort)1);w.Write((ushort)2);w.Write(rate);w.Write(rate*4);w.Write((ushort)4);w.Write((ushort)16);w.Write("data"u8);w.Write(frames*4);
                for(int i=0;i<frames;i++){short sample=(short)(Math.Sin(i*440*2*Math.PI/rate)*10000);w.Write(sample);w.Write(sample);}
            }
            var wav=WaveAudio.Read(wave);byte[] pcm=wav.ToPcm(48000,1,default);if(pcm.Length!=19200)throw new IOException("WAV resampling duration differs.");
            var codec=new BinkCodec();byte[] encoded=codec.Encode(pcm,48000,1);double correlation=codec.Verify(encoded,pcm,48000,1,default);
            int count=BinkSound.U16(encoded,24),q=64,h=q+82;byte[] bulk=new byte[15+2*count+encoded.Length-28-2*count];new byte[]{0x53,0x45,0x45,0x4b,0,0x80,7,0,0,0,0}.AsSpan(0,11).CopyTo(bulk);
            BinaryPrimitives.WriteUInt32LittleEndian(bulk.AsSpan(11),(uint)count);for(int i=0;i<count;i++)BinaryPrimitives.WriteUInt16LittleEndian(bulk.AsSpan(15+2*i),(ushort)(i==0?0:BinkSound.U16(encoded,28+(i-1)*2)));encoded.AsSpan(28+2*count).CopyTo(bulk.AsSpan(15+2*count));
            byte[] asset=new byte[h+60];BinaryPrimitives.WriteUInt32LittleEndian(asset.AsSpan(4),(uint)q);BinaryPrimitives.WriteUInt64LittleEndian(asset.AsSpan(16),ulong.MaxValue);BinaryPrimitives.WriteUInt64LittleEndian(asset.AsSpan(24),(ulong)bulk.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(asset.AsSpan(q+8),1);BinaryPrimitives.WriteUInt32LittleEndian(asset.AsSpan(q+12),48000);encoded.AsSpan(0,24).CopyTo(asset.AsSpan(h));BinaryPrimitives.WriteUInt16LittleEndian(asset.AsSpan(h+26),1);BinaryPrimitives.WriteUInt32LittleEndian(asset.AsSpan(h+44),(uint)bulk.Length);BinaryPrimitives.WriteUInt32LittleEndian(asset.AsSpan(h+48),(uint)bulk.Length);
            var profile=BinkSound.Read(asset,bulk);var cooked=profile.Replace(asset,bulk,encoded);if(BinkSound.Read(cooked.Asset,cooked.Bulk).SampleFrames!=9600)throw new IOException("SoundWave frame count differs.");
            async Task Wait(string script){for(int i=0;i<400;i++){if(JsonSerializer.Deserialize<bool>(await Browser.ExecuteScriptAsync(script)))return;await Task.Delay(25);}throw new TimeoutException(script);}
            async Task Set(string selector,string value,string kind="HTMLInputElement")=>await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector("+JsonSerializer.Serialize(selector)+");Object.getOwnPropertyDescriptor("+kind+".prototype,'value').set.call(n,"+JsonSerializer.Serialize(value)+");n.dispatchEvent(new Event('input',{bubbles:true}));n.dispatchEvent(new Event('change',{bubbles:true}));})()");
            string sourceAsset=Path.Combine(root,"SampleProject","Content","Audio","LibraryVoice.uasset");Directory.CreateDirectory(Path.GetDirectoryName(sourceAsset)!);await File.WriteAllBytesAsync(sourceAsset,cooked.Asset);await File.WriteAllBytesAsync(Path.ChangeExtension(sourceAsset,".ubulk"),cooked.Bulk);
            await Wait("!document.querySelector('#audio-navigation').disabled");
            await Browser.ExecuteScriptAsync("document.querySelector('#audio-navigation').click()");await Wait("document.querySelector('#audio-view').getClientRects().length>0");
            await Set("#audio-library",root);await Browser.ExecuteScriptAsync("document.querySelector('#audio-scan').click()");await Wait("document.querySelector('#audio-table tbody tr')!==null&&!document.querySelector('#audio-scan').disabled");
            if(await Browser.ExecuteScriptAsync("document.querySelector('#audio-encryption')===null&&document.querySelector('#audio-library').dataset.pathDrop==='audio.library'")!="true")throw new IOException("Audio workflow controls differ.");
            string rowId=JsonSerializer.Deserialize<string>(await Browser.ExecuteScriptAsync("[...document.querySelectorAll('#audio-table tbody tr')].find(r=>r.textContent.includes('LibraryVoice.uasset')).dataset.audioId"))!;
            await Browser.ExecuteScriptAsync("document.querySelector('tr[data-audio-id=\""+rowId+"\"] button[aria-label]').click()");await Wait("document.querySelector('#audio-view audio')?.src.startsWith('data:audio/wav;base64,')===true");
            await Wait("document.querySelector('#audio-view audio').readyState>=2&&document.querySelector('#audio-view audio').error===null");
            await Browser.ExecuteScriptAsync("(()=>{const a=document.querySelector('#audio-view audio');a.muted=true;a.currentTime=0;a.play().catch(e=>document.body.dataset.audioPlayError=e.message)})()");
            await Wait("document.querySelector('#audio-view audio').currentTime>0.05&&document.querySelector('#audio-view audio').error===null");
            Send(new{type="projectPicked",kind="audio",field="replacement",audioId=rowId,path=wave});await Wait("!document.querySelector('#audio-inspect').disabled");
            int layouts=0;foreach(double width in new[]{980d,1260d})foreach(double zoom in new[]{1d,1.25d})foreach(string language in new[]{"zh-CN","en"}){
                Width=width;Height=760;Browser.ZoomFactor=zoom;await Set("#language-select",language,"HTMLSelectElement");await Task.Delay(100);
                if(await Browser.ExecuteScriptAsync("document.documentElement.scrollWidth<=innerWidth+2")!="true")throw new IOException("Audio library page overflow.");layouts++;
            }
            Width=1260;Browser.ZoomFactor=1;
            string mod=Path.Combine(root,"mod");Directory.CreateDirectory(mod);string files=Path.Combine(root,"package-files");Directory.CreateDirectory(files);await File.WriteAllTextAsync(Path.Combine(files,"Sample.txt"),"Sample");
            await ContainerUnpacker.Backend(["workbench-pack",files,Path.Combine(mod,"AudioSample_P.pak")],"",null,default);
            Send(new{type="projectComplete",kind="audio",action="audioBuild",result=new{packageDirectory=mod,audioCount=1,packages=Array.Empty<object>()}});await Wait("document.querySelector('#audio-package')!==null");await Browser.ExecuteScriptAsync("document.querySelector('#audio-package').click()");
            await Wait("document.querySelector('#mod-source-mode').value==='packages'&&document.querySelector('#mod-packages').value.length>0");
            await Browser.ExecuteScriptAsync("document.querySelector('#mod-inspect').click()");await Wait("document.querySelector('#mod-preview')!==null&&!document.querySelector('#mod-inspect').disabled");
            if(await Browser.ExecuteScriptAsync("document.querySelector('#audio-encryption')===null&&document.querySelector('#mod-encryption')!==null")!="true")throw new IOException("Encryption must have one UI entry point.");
            await File.WriteAllTextAsync(_args[2]+".audio-test.json",JsonSerializer.Serialize(new{success=true,builtInCodec=true,correlation,resampled=true,soundWave=true,preview=true,actualPlayback=true,sourceLibrary=true,replacementAssigned=true,unifiedPackaging=true,layoutChecks=layouts}));Application.Current.Shutdown(0);
        }catch(Exception ex){try{await File.WriteAllTextAsync(_args[2]+".audio-dom.json",await Browser.ExecuteScriptAsync("JSON.stringify({nav:document.querySelector('#audio-navigation')?.outerHTML,title:document.querySelector('.page-title')?.textContent,body:document.body.innerText.slice(-2500)})"));}catch{}await File.WriteAllTextAsync(_args[2]+".audio-error.txt",ex.ToString());Application.Current.Shutdown(1);}
    }
}
