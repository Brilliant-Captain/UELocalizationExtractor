using System.Text.RegularExpressions;
using System.Collections.Concurrent;
namespace ExtractorGui;

internal static class AiQuality {
    private static Regex Rx(string pattern)=>new(pattern,RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(200));
    internal static List<string> Tokens(string text) {
        var result=new List<string>();
        for(int i=0;i<text.Length;i++) {
            int start=i,end=-1;
            if(text[i]=='{') {int depth=1;while(++i<text.Length){if(text[i]=='{')depth++;if(text[i]=='}'&&--depth==0){end=i;break;}}if(end<0)throw new FormatException("Unclosed placeholder.");}
            else if(text[i]=='<'){int close=text.IndexOf('>',i+1);if(close>=0&&close-i<4096){end=close;i=end;}}
            else if(text[i]=='\r'||text[i]=='\n'){if(text[i]=='\r'&&i+1<text.Length&&text[i+1]=='\n')i++;end=i;}
            else if(text[i]=='\\'&&i+1<text.Length&&"nrt\\".Contains(text[i+1])){end=++i;}
            else if(text[i]=='%'){var m=Rx(@"^%(?:\d+\$)?[-+#0 ]?\d*(?:\.\d+)?[sdifuxX]|^%%|^%").Match(text[i..]);end=i+m.Length-1;i=end;}
            else if(text[i]=='_'&&i+1<text.Length&&text[i+1]=='_'){var m=Rx(@"^__\w+__").Match(text[i..]);if(m.Success){end=i+m.Length-1;i=end;}}
            if(end>=start)result.Add(text[start..(end+1)]);
        }
        return result;
    }
    internal sealed record Protected(string Text,string Prefix,List<string> Tokens);
    internal static Protected Protect(string text) {
        var tokens=Tokens(text);string prefix="⟦"+Guid.NewGuid().ToString("N")[..8]+"_";string output="";int offset=0;
        for(int n=0;n<tokens.Count;n++){int at=text.IndexOf(tokens[n],offset,StringComparison.Ordinal);output+=text[offset..at]+prefix+n+"⟧";offset=at+tokens[n].Length;}
        return new(output+text[offset..],prefix,tokens);
    }
    internal static string Remask(string text,Protected original) {
        var indexes=original.Tokens.Select((token,index)=>(token,index)).GroupBy(x=>x.token).ToDictionary(g=>g.Key,g=>new Queue<int>(g.Select(x=>x.index)));
        var tokens=Tokens(text);int offset=0;var result=new System.Text.StringBuilder();
        foreach(string token in tokens){if(!indexes.TryGetValue(token,out var available)||available.Count==0)throw new FormatException("Protected token missing or duplicated.");int at=text.IndexOf(token,offset,StringComparison.Ordinal);result.Append(text[offset..at]).Append(original.Prefix).Append(available.Dequeue()).Append('⟧');offset=at+token.Length;}
        if(indexes.Values.Any(q=>q.Count>0))throw new FormatException("Protected token missing or duplicated.");return result.Append(text[offset..]).ToString();
    }
    internal static string Restore(string text,Protected p) {
        for(int i=0;i<p.Tokens.Count;i++){string marker=p.Prefix+i+"⟧";if(text.Split(marker,StringSplitOptions.None).Length!=2)throw new FormatException("Protected token missing or duplicated.");text=text.Replace(marker,p.Tokens[i],StringComparison.Ordinal);}
        if(text.Contains(p.Prefix,StringComparison.Ordinal))throw new FormatException("Unknown protected token.");return text;
    }
    private static readonly ConcurrentDictionary<string,Regex> Matchers=new(StringComparer.OrdinalIgnoreCase);
    internal static bool Matches(string text,string term) {
        if(string.IsNullOrWhiteSpace(term))return false;
        if(Matchers.Count>8192)Matchers.Clear();
        return Matchers.GetOrAdd(term,value=>{string p=Regex.Escape(value);if(char.IsAsciiLetterOrDigit(value[0]))p=@"(?<![\p{L}\p{N}_])"+p;if(char.IsAsciiLetterOrDigit(value[^1]))p+=@"(?![\p{L}\p{N}_])";return new Regex(p,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));}).IsMatch(text);
    }
    internal static List<AiTerm> Relevant(IEnumerable<AiTerm> terms,AiRow row,string language)=>terms.Where(t=>t.Language==language&&Matches(row.Entry.Original,t.Source)&&(t.Namespace.Length==0||t.Namespace==row.Entry.Namespace)&&(t.Key.Length==0||t.Key==row.Entry.Key)).OrderBy(t=>t.Global).ThenByDescending(t=>t.Source.Length).ToList();
    internal static List<string> Check(string source,string target,IEnumerable<AiTerm> terms,AiRow row,string language) {
        var errors=new List<string>();if(string.IsNullOrWhiteSpace(target)){errors.Add("Empty translation");return errors;}
        if(target.Contains('\0'))errors.Add("Embedded NUL");
        try {
            var a=Tokens(source);var b=Tokens(target);
            if(!a.Order(StringComparer.Ordinal).SequenceEqual(b.Order(StringComparer.Ordinal)))errors.Add("Tags / placeholders / line breaks differ");
            if(!a.Where(t=>t.StartsWith('<')).SequenceEqual(b.Where(t=>t.StartsWith('<'))))errors.Add("Tag sequence differs");
            string Strip(string s){foreach(string t in Tokens(s))s=s.Replace(t," ",StringComparison.Ordinal);return s;}
            var number=Rx(@"\d+(?:[.,]\d+)*");
            if(!number.Matches(Strip(source)).Select(m=>m.Value).Order().SequenceEqual(number.Matches(Strip(target)).Select(m=>m.Value).Order()))errors.Add("Numbers differ");
        }catch(FormatException e){errors.Add(e.Message);}
        foreach(var group in Relevant(terms,row,language).Where(t=>t.Status is "preferred" or "admitted").GroupBy(t=>t.Source,StringComparer.OrdinalIgnoreCase)) {
            var scoped=group.Any(t=>!t.Global)?group.Where(t=>!t.Global):group;int specificity=scoped.Max(t=>(t.Key.Length>0?2:0)+(t.Namespace.Length>0?1:0));var choices=scoped.Where(t=>(t.Key.Length>0?2:0)+(t.Namespace.Length>0?1:0)==specificity).ToList();
            if(choices.Select(t=>t.Target).Distinct().Count()>1){errors.Add("Ambiguous term: "+group.Key);continue;}
            var term=choices[0];var expected=term.Translatable?term.Target:term.Source;
            if(expected.Length>0&&!target.Contains(expected,StringComparison.OrdinalIgnoreCase))errors.Add("Terminology: "+term.Source+" → "+expected);
        }
        foreach(var t in Relevant(terms,row,language).Where(t=>t.Status is "deprecated" or "not_recommended"))if(t.Target.Length>0&&target.Contains(t.Target,StringComparison.OrdinalIgnoreCase))errors.Add("Deprecated term: "+t.Target);
        return errors;
    }
    internal static string Space(string text) {
        var p=Protect(text);var parts=Regex.Split(p.Text,"("+Regex.Escape(p.Prefix)+@"\d+⟧)");
        for(int i=0;i<parts.Length;i++) {
            if(parts[i].StartsWith(p.Prefix,StringComparison.Ordinal)) {int n=int.Parse(parts[i][p.Prefix.Length..^1]);if(p.Tokens[n].StartsWith('{'))parts[i]=" "+parts[i]+" ";}
            else parts[i]=Rx(@"(?<=[\p{L}])(?=\d)|(?<=\d)(?=[\p{L}])").Replace(parts[i]," ");
        }
        return Restore(string.Concat(parts),p).Trim(' ');
    }
    internal static bool NoiseMatch(string source,IEnumerable<string> patterns)=>patterns.Any(p=>p.Length>0&&p.Length<500&&new Regex("\\A"+Regex.Escape(p).Replace("\\*",".*").Replace("\\?",".")+"\\z",RegexOptions.IgnoreCase|RegexOptions.Singleline|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100)).IsMatch(source));
}
