using System.IO;
namespace ExtractorGui;
internal sealed class AiTermExtraction {
    public string Status {get;set;}="running";
    public int Processed {get;set;}
    public int Added {get;set;}
    public int Duplicates {get;set;}
    public int Empty {get;set;}
    public int Excluded {get;set;}
    public int Remaining {get;set;}
    public string Detail {get;set;}="";
    internal static (string Source,string Target)? Decode(string value,AiRow row) {
        if(string.IsNullOrWhiteSpace(value))return null;
        int at=value.IndexOf('=');if(at<0)at=value.IndexOf('＝');
        if(at<=0||at==value.Length-1)throw new FormatException("Expected source=target, received a translation or invalid term.");
        string source=value[..at].Trim(),target=value[(at+1)..].Trim();
        if(source.Length is 0 or >1000||target.Length is 0 or >1000||source.Contains('\0')||target.Contains('\0')||!AiQuality.Matches(row.Entry.Original,source))throw new FormatException("The extracted source term does not match its source entry.");
        return(source,target);
    }
}
