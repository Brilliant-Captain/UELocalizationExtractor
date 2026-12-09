using System.IO;
using System.Text.Json;
namespace ExtractorGui;
internal static class UiLanguage {
 public static string Current {get;set;}="zh-CN";
 public static string Pick(string zh,string en)=>Current=="en"?en:zh;
 public static string Load(string path){
  try{using var d=JsonDocument.Parse(File.ReadAllText(path));return d.RootElement.GetProperty("language").GetString()=="en"?"en":"zh-CN";}catch(IOException){}catch(UnauthorizedAccessException){}catch(JsonException){}catch(KeyNotFoundException){}
  return "zh-CN";
 }
 public static void Save(string path,string language){
  if(language is not ("zh-CN" or "en"))throw new ArgumentException("无效语言。");
  Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
  var temp=path+".tmp."+Guid.NewGuid().ToString("N");
  try{File.WriteAllText(temp,JsonSerializer.Serialize(new{language}));File.Move(temp,path,true);}
  finally{if(File.Exists(temp))File.Delete(temp);}
 }
}
