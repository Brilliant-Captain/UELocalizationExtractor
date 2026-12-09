using System.IO;
using System.Text;
namespace ExtractorGui;
internal static class CsvRecords {
    // Preserve CR/LF inside quoted fields; TextFieldParser normalizes these.
    internal static IEnumerable<string[]> Read(string path,Encoding? encoding=null,bool allowUnquotedQuotes=false,char delimiter=',',char quote='"'){
        if(new FileInfo(path).Length>4L*1024*1024*1024)throw new IOException("CSV exceeds 4 GB");
        using var stream=new StreamReader(path,encoding??new UTF8Encoding(false,true),true);
        var fields=new List<string>();var value=new StringBuilder();
        bool quoted=false,closed=false,started=false;
        while(stream.Read() is int code && code>=0){
            char ch=(char)code;
            if(value.Length>2*1024*1024)throw new IOException("CSV field exceeds 2 million characters");
            if(quoted){
                if(ch==quote){if(stream.Peek()==quote){value.Append(quote);stream.Read();}else{quoted=false;closed=true;}}
                else value.Append(ch);
                continue;
            }
            if(ch==delimiter){fields.Add(value.ToString());value.Clear();closed=false;started=false;continue;}
            if(ch is '\r' or '\n'){
                fields.Add(value.ToString());yield return fields.ToArray();fields.Clear();value.Clear();closed=false;started=false;
                if(ch=='\r'&&stream.Peek()=='\n')stream.Read();continue;
            }
            if(closed)throw new IOException("Unexpected character after quoted CSV field");
            if(ch==quote){
                if(started){if(allowUnquotedQuotes){value.Append(ch);continue;}throw new IOException("Unexpected quote in CSV field");}
                quoted=true;started=true;continue;
            }
            started=true;value.Append(ch);
        }
        if(quoted)throw new IOException("Unterminated quoted CSV field");
        if(started||closed||fields.Count>0||value.Length>0){fields.Add(value.ToString());yield return fields.ToArray();}
    }
}

