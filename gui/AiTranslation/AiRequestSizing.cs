using System.Text;
using System.Text.Json;
using System.Text.Encodings.Web;
using System.Text.Json.Serialization;

namespace ExtractorGui;
internal static class AiRequestSizing {
    internal static readonly JsonSerializerOptions Compact=new() {PropertyNamingPolicy=JsonNamingPolicy.CamelCase,Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping,DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull};
    internal static long Tokens(string text) {
        // Approximation for planning, not the provider's billable tokenizer.
        double result=0;int ascii=0;
        foreach(var rune in text.EnumerateRunes()) {if(rune.IsAscii)ascii++;else {result+=ascii/3.5;ascii=0;result+=rune.Value>=0x2E80?1.25:1;}}
        return (long)Math.Ceiling((result+ascii/3.5)*1.15);
    }
    internal static (long Estimate,long Upper) Input(object messages,AiProvider? provider=null,IEnumerable<int>? responseIds=null,string? formatOverride=null,string action="translate") {
        using var doc=JsonDocument.Parse(JsonSerializer.Serialize(messages,Compact));long estimated=16,upper=32;
        foreach(var message in doc.RootElement.EnumerateArray()){string text=message.GetProperty("content").GetString()??"";estimated+=Tokens(text)+8;upper+=Encoding.UTF8.GetByteCount(text)+16;}
        if(provider!=null&&(formatOverride??AiStructuredOutput.Mode(provider))=="json_schema"){string schema=JsonSerializer.Serialize(AiStructuredOutput.Format(provider,responseIds,formatOverride,action),Compact);estimated+=Tokens(schema);upper+=Encoding.UTF8.GetByteCount(schema);}
        if(provider?.ParameterMode=="auto"){estimated=(long)Math.Ceiling(estimated*provider.InputTokenScale);upper=Math.Max(upper,estimated);}
        return (estimated,upper);
    }
    internal static long Output(IEnumerable<AiRow> rows,string action="translate")=>action=="terms"
        ?rows.Sum(r=>12+48*Math.Clamp((Tokens(r.Entry.Original)+7)/8,1,8))
        :rows.Sum(r=>Math.Max(12,(long)Math.Ceiling(Tokens(r.Entry.Original)*1.4)+10));
    internal static int Fit(List<AiRow> rows,Func<List<AiRow>,object> messages,AiProvider provider,out string reason,string action="translate") {
        reason="configured";bool Fits(int count,out string limit){var subset=rows.Take(count).ToList();if(Input(messages(subset),provider,subset.Select(r=>r.Entry.Id),action:action).Estimate>AiParameterBudget.InputLimit(provider)){limit="input";return false;}if(AiParameterBudget.OutputEstimate(provider,subset,action)>AiParameterBudget.TranslationCapacity(provider)){limit="output";return false;}limit="configured";return true;}
        if(Fits(rows.Count,out reason))return rows.Count;
        int low=1,high=rows.Count;
        while(low<high){int middle=(low+high+1)/2;if(Fits(middle,out _))low=middle;else high=middle-1;}
        return low;
    }
}
