using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
namespace ExtractorGui;
internal sealed class AiModelLimits {
    public string Key {get;set;}="";
    public string Source {get;set;}="unknown";
    public string SourceUrl {get;set;}="";
    public string VerifiedDate {get;set;}="";
    public string CheckedAt {get;set;}="";
    public string Note {get;set;}="";
    public int Context {get;set;}
    public int MaxInput {get;set;}
    public int MaxOutput {get;set;}
    public int AdvertisedContext {get;set;}
    public bool RuntimeContext {get;set;}
}
internal static class AiModelDiscovery {
    internal const int AbsoluteInputLimit=4_000_000,AbsoluteOutputLimit=1_000_000;
    internal static string Key(AiProvider p)=>AiProject.Digest(AiRunner.Endpoint(p).AbsoluteUri+"|"+p.Model+"|"+p.ReasoningProtocol+"|"+p.ThinkingMode);
    internal static bool Matches(AiProvider p)=>p.Limits.Key==Key(p);
    internal static bool Fresh(AiProvider p) {
        if(!Matches(p)||!DateTimeOffset.TryParse(p.Limits.CheckedAt,out var time))return false;
        var age=DateTimeOffset.UtcNow-time;return age>=TimeSpan.Zero&&age<(AiRunner.Endpoint(p).IsLoopback?TimeSpan.FromSeconds(5):TimeSpan.FromHours(24));
    }
    private static int Number(JsonElement e,params string[] names) {
        if(e.ValueKind!=JsonValueKind.Object)return 0;
        foreach(string name in names)if(e.TryGetProperty(name,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out int n)&&n>0&&n<=AbsoluteInputLimit)return n;
        return 0;
    }
    private static JsonElement Child(JsonElement e,string name)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(name,out var v)?v:default;
    private static string Text(JsonElement e,string name)=>Child(e,name) is var v&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
    private static IEnumerable<JsonElement> Items(JsonElement e,string name) {var v=Child(e,name);return v.ValueKind==JsonValueKind.Array?v.EnumerateArray().ToArray():[];}
    private static bool Named(JsonElement e,string model)=>new[]{Text(e,"id"),Text(e,"key"),Text(e,"name"),Text(e,"model")}.Any(id=>id==model||id=="models/"+model);
    private static int Minimum(params int[] values)=>values.Where(n=>n>0).DefaultIfEmpty(0).Min();
    internal static AiModelLimits? Native(JsonElement root,string model,string api) {
        if(api=="lmstudio-v1")foreach(var item in Items(root,"models")) {
            var instances=Items(item,"loaded_instances").ToArray();bool named=Named(item,model);
            var contexts=instances.Where(i=>named||Named(i,model)).Select(i=>Number(Child(i,"config"),"context_length")).Where(n=>n>0).ToArray();
            if(contexts.Length>0)return new(){Source="lmstudio",Context=contexts.Min(),AdvertisedContext=Number(item,"max_context_length"),RuntimeContext=true,Note=contexts.Length>1?"multiple_instances_minimum":""};
            if(named)return new(){Source="fallback",AdvertisedContext=Number(item,"max_context_length"),Note="model_not_loaded"};
        }
        if(api=="lmstudio-v0")foreach(var item in Items(root,"data").Where(i=>Named(i,model))) {
            if(Text(item,"state") is not ("loaded" or "not-loaded" or "unloaded"))continue;
            int context=Number(item,"loaded_context_length");
            if(Text(item,"state")=="loaded"&&context>0)return new(){Source="lmstudio",Context=context,RuntimeContext=true,AdvertisedContext=Number(item,"max_context_length")};
            return new(){Source="fallback",AdvertisedContext=Number(item,"max_context_length"),Note="model_not_loaded"};
        }
        if(api=="ollama")foreach(var item in Items(root,"models").Where(i=>Named(i,model)||(!model.Contains(':')&&Text(i,"name")==model+":latest"))) {
            int context=Number(item,"context_length");if(context>0)return new(){Source="ollama",Context=context,RuntimeContext=true};
        }
        return null;
    }
    internal static AiModelLimits? Catalog(JsonElement root,string model) {
        var candidates=Items(root,"data").Concat(Items(root,"models"));
        foreach(var item in candidates.Where(i=>Named(i,model))) {
            var top=Child(item,"top_provider");
            int context=Minimum(Number(item,"context_length","max_context_length","context_window"),Number(top,"context_length"));
            int input=Number(item,"max_input_tokens","input_token_limit","inputTokenLimit");
            int output=Minimum(Number(item,"max_output_tokens","max_completion_tokens","output_token_limit","outputTokenLimit"),Number(top,"max_completion_tokens"));
            if(context>0||input>0||output>0)return new(){Source="api",Context=context,MaxInput=input,MaxOutput=output,Note=context==0?"context_not_reported":""};
        }
        return null;
    }
    internal static AiModelLimits? Official(AiProvider p) {
        // A versioned snapshot, scoped to the exact official host and model ID.
        using var stream=typeof(AiModelDiscovery).Assembly.GetManifestResourceStream("Workbench.ModelLimits");if(stream==null)return null;
        using var doc=JsonDocument.Parse(stream);string host=AiRunner.Endpoint(p).Host;
        foreach(var item in doc.RootElement.EnumerateArray())if(Text(item,"host")==host&&Text(item,"model")==p.Model)
            return new(){Source="official",Context=Number(item,"context"),MaxOutput=Number(item,"maxOutput"),SourceUrl=Text(item,"sourceUrl"),VerifiedDate=Text(item,"verifiedDate"),Note=Text(item,"note")};
        return null;
    }
    internal static async Task<AiModelLimits> Discover(AiProvider p,CancellationToken token) {
        AiRunner.Endpoint(p);if(string.IsNullOrWhiteSpace(p.Model))throw new IOException("Choose a model.");
        using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(6)};
        string note="no_limit_metadata";
        async Task<JsonDocument?> Read(Uri uri) {
            using var request=new HttpRequestMessage(HttpMethod.Get,uri);string key=AiCredentials.Get(p);if(key.Length>0)request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
            try {
                using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);
                if(response.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)throw new IOException("Model capability metadata requires valid credentials.");
                if(!response.IsSuccessStatusCode){note="metadata_http_"+(int)response.StatusCode;return null;}
                using var stream=await response.Content.ReadAsStreamAsync(token);using var memory=new MemoryStream();var buffer=new byte[8192];int count;
                while((count=await stream.ReadAsync(buffer,token))>0){if(memory.Length+count>8*1024*1024)throw new IOException("Model capability metadata exceeds 8 MiB.");memory.Write(buffer,0,count);}
                return JsonDocument.Parse(memory.ToArray());
            }catch(OperationCanceledException)when(!token.IsCancellationRequested){note="metadata_timeout";return null;}
            catch(HttpRequestException){note="metadata_network_error";return null;}
            catch(JsonException){note="invalid_metadata";return null;}
        }
        AiModelLimits Stamp(AiModelLimits value,string url){value.Key=Key(p);value.CheckedAt=DateTimeOffset.UtcNow.ToString("O");if(value.SourceUrl.Length==0)value.SourceUrl=url;return value;}
        var endpoint=AiRunner.Endpoint(p);
        if(endpoint.IsLoopback) {
            var authority=endpoint.GetLeftPart(UriPartial.Authority);
            foreach(var route in new[]{("/api/v1/models","lmstudio-v1"),("/api/v0/models","lmstudio-v0"),("/api/ps","ollama")}) {
                var uri=new Uri(authority+route.Item1);using var doc=await Read(uri);if(doc==null)continue;
                var result=Native(doc.RootElement,p.Model,route.Item2);if(result!=null)return Stamp(result,uri.AbsoluteUri);
            }
        }
        var models=AiRunner.Endpoint(p,"models");using(var doc=await Read(models))if(doc!=null){var result=Catalog(doc.RootElement,p.Model);if(result!=null)return Stamp(result,models.AbsoluteUri);}
        return Stamp(Official(p)??new(){Source="fallback",Note=note},models.AbsoluteUri);
    }
}
