using System.Globalization;
using System.Text.Json;
namespace ExtractorGui;
internal static class AiStructuredOutput {
    internal static string Key(AiProvider p)=>AiProject.Digest(AiRunner.Endpoint(p).AbsoluteUri+"|"+p.Model+"|"+p.ReasoningProtocol+"|"+p.ThinkingMode);
    internal static bool Cached(AiProvider p)=>p.OutputDetectionKey==Key(p)&&p.DetectedOutputMode is "prompt" or "json_object" or "json_schema"&&DateTimeOffset.TryParse(p.OutputDetectionTime,out var time)&&time<=DateTimeOffset.UtcNow&&time>DateTimeOffset.UtcNow.AddDays(-7);
    internal static string Mode(AiProvider p)=>p.OutputMode switch {"legacy"=>p.JsonMode?(p.JsonSchema?"json_schema":"json_object"):"prompt","auto"=>Cached(p)?p.DetectedOutputMode:"json_schema",_=>p.OutputMode};
    internal static void Reset(AiProvider p){p.DetectedOutputMode="";p.OutputDetectionKey="";p.OutputDetectionTime="";p.OutputDetectionNote="";}
    internal static object? Format(AiProvider p,IEnumerable<int>? ids=null,string? mode=null,string action="translate") {
        mode??=Mode(p);if(mode=="prompt")return null;
        if(mode=="json_object")return new {type="json_object"};
        string[] keys=ids?.Select(id=>id.ToString(CultureInfo.InvariantCulture)).ToArray()??["ok"];
        if(action=="terms")return new {type="json_schema",json_schema=new {name="terminology",strict=true,schema=new {type="object",properties=keys.ToDictionary(key=>key,key=>new {type="array",maxItems=8,items=new {type="object",properties=new {source=new {type="string"},target=new {type="string"}},required=new[]{"source","target"},additionalProperties=false}}),required=keys,additionalProperties=false}}};
        return new {type="json_schema",json_schema=new {name="translations",strict=true,schema=new {type="object",properties=keys.ToDictionary(key=>key,key=>new {type="string"}),required=keys,additionalProperties=false}}};
    }
    internal static bool ExplicitlyUnsupported(string body) {
        string error=body;
        try{using var doc=JsonDocument.Parse(body);if(doc.RootElement.TryGetProperty("error",out var e))error=e.ToString();}catch(JsonException){}
        error=error.ToLowerInvariant();
        bool parameter=error.Contains("response_format")||error.Contains("json_schema")||error.Contains("json_object")||error.Contains("structured output");
        bool unsupported=new[]{"not support","unsupported","not available","not allowed","not permitted","unrecognized","unknown parameter","unknown field","invalid value","must be one of","expected one of","supported values"}.Any(error.Contains);
        return parameter&&unsupported;
    }
}
