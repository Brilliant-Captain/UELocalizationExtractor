using System.IO;
using System.Text.Json;
using System.Windows;
namespace ExtractorGui;
public partial class MainWindow {
    private async Task VerifyTitleLayout(){
        _finishing=true;
        try{
            var snapshots=new List<JsonElement>();
            foreach(var width in new[]{980d,1260d})foreach(var zoom in new[]{1d,1.25d})foreach(var language in new[]{"zh-CN","en"}){
                Width=width;Height=800;Browser.ZoomFactor=zoom;await Task.Delay(150);
                await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector('#language-select');Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype,'value').set.call(n,"+JsonSerializer.Serialize(language)+");n.dispatchEvent(new Event('change',{bubbles:true}));})()");
                await Task.Delay(120);
                foreach(var page in new[]{"extract","unpack","batch","text","translation","font","mod","report","guide","ai"}){
                    var selector=page=="extract"?".nav":"#"+page+"-navigation";
                    await Browser.ExecuteScriptAsync("document.querySelector("+JsonSerializer.Serialize(selector)+").click()");await Task.Delay(70);
                    var raw=await Browser.ExecuteScriptAsync("""
                        JSON.stringify((()=>{
                          const sidebar=document.querySelector('.sidebar').getBoundingClientRect();
                          const selectors=['.brand strong span:first-child','.brand strong span:last-child','.sidebar-footer strong','.page-title','.bottomline'];
                          const elements=selectors.map(selector=>{
                            const n=document.querySelector(selector),r=n.getBoundingClientRect();
                            return {selector,text:n.textContent,width:r.width,scroll:n.scrollWidth,client:n.clientWidth,right:r.right,left:r.left,insideSidebar:!selector.startsWith('.brand')&&!selector.startsWith('.sidebar-footer')||(r.left>=sidebar.left&&r.right<=sidebar.right+1)};
                          });
                          return {language:document.documentElement.lang,viewport:innerWidth,pageWidth:document.documentElement.scrollWidth,elements,sidebarScroll:document.querySelector('.sidebar').scrollHeight,sidebarHeight:document.querySelector('.sidebar').clientHeight,brandLines:document.querySelectorAll('.brand strong span').length};
                        })())
                        """);
                    using var doc=JsonDocument.Parse(JsonSerializer.Deserialize<string>(raw)??"{}");var snapshot=doc.RootElement;
                    if(snapshot.GetProperty("language").GetString()!=language)throw new IOException("Language not updated.");
                    if(snapshot.GetProperty("pageWidth").GetDouble()>snapshot.GetProperty("viewport").GetDouble()+2)throw new IOException("Horizontal page overflow: "+snapshot.GetRawText());
                    foreach(var e in snapshot.GetProperty("elements").EnumerateArray()){
                        if(e.GetProperty("scroll").GetDouble()>e.GetProperty("client").GetDouble()+2||!e.GetProperty("insideSidebar").GetBoolean())throw new IOException("Title overflow: "+snapshot.GetRawText());
                    }
                    if(snapshot.GetProperty("sidebarScroll").GetDouble()>snapshot.GetProperty("sidebarHeight").GetDouble()+2||snapshot.GetProperty("brandLines").GetInt32()!=2)throw new IOException("Sidebar is not compact: "+snapshot.GetRawText());
                    snapshots.Add(snapshot.Clone());
                }
            }
            await File.WriteAllTextAsync(_args[2]+".layout-test.json",JsonSerializer.Serialize(new{success=true,checks=snapshots.Count,snapshots},new JsonSerializerOptions{WriteIndented=true}));
            Application.Current.Shutdown(0);
        }catch(Exception ex){await File.WriteAllTextAsync(_args[2]+".layout-error.txt",ex.ToString());Application.Current.Shutdown(1);}
    }
}

