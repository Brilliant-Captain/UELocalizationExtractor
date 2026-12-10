using System.IO;
namespace ExtractorGui;
internal static class AiReasoning {
    internal static string Resolve(AiProvider provider) {
        if(provider.ReasoningProtocol!="auto")return provider.ReasoningProtocol;
        string host=AiRunner.Endpoint(provider).Host;
        return host switch {"api.deepseek.com"=>"deepseek","api.openai.com"=>"openai","openrouter.ai"=>"openrouter",_=>"unknown"};
    }
    internal static void Apply(Dictionary<string,object> payload,AiProvider provider) {
        string mode=provider.ThinkingMode;if(mode=="default")return;
        var capability=provider.ModelCapabilities.FirstOrDefault(c=>c.Id==provider.Model&&c.Reported);
        if(capability!=null&&(mode=="disabled"?!capability.CanDisable:!capability.Efforts.Contains(mode)))throw new IOException("The model does not advertise this reasoning level. Choose a supported level or provider default.");
        string model=provider.Model.ToLowerInvariant();
        if(Resolve(provider)=="openai"&&((mode=="disabled"&&(model.StartsWith("gpt-6-astra")||model.StartsWith("gpt-6.1-sol")))||(mode=="minimal"&&model.StartsWith("gpt-6.1-sol"))))throw new IOException("This model requires reasoning. Choose low effort or provider default.");
        switch(Resolve(provider)) {
            case "deepseek":
                if(mode is not ("disabled" or "low" or "high" or "max"))throw new IOException("This reasoning level is not supported by the selected protocol.");
                payload["thinking"]=new{type=mode=="disabled"?"disabled":"enabled"};if(mode!="disabled")payload["reasoning_effort"]=mode;break;
            case "openai":payload["reasoning_effort"]=mode=="disabled"?"none":mode;break;
            case "openrouter":payload["reasoning"]=mode=="disabled"?(object)new{enabled=false}:new{effort=mode};break;
            default:throw new IOException("Choose a reasoning protocol for this endpoint, or use the provider default.");
        }
    }
}
