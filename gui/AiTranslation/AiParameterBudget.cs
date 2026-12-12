using System.IO;
namespace ExtractorGui;
internal static class AiParameterBudget {
    internal static int Context(AiProvider p) {
        int reported=AiModelDiscovery.Matches(p)?p.Limits.Context:0;
        if(p.ContextOverride>0)return reported>0?Math.Min(reported,p.ContextOverride):p.ContextOverride;
        return reported>0?reported:8192;
    }
    internal static int Margin(AiProvider p)=>Math.Max(p.ContextMargin,Math.Min(4096,(int)Math.Ceiling(Context(p)*.03)));
    internal static int Reasoning(AiProvider p)=>p.ThinkingMode=="disabled"?0:Math.Min(p.ReasoningReserve,Math.Max(0,p.OutputBudget/2));
    internal static int OutputCeiling(AiProvider p) {
        int limit=p.OutputGuard;if(AiModelDiscovery.Matches(p)&&p.Limits.MaxOutput>0)limit=Math.Min(limit,p.Limits.MaxOutput);
        if(p.OutputOverride>0)limit=Math.Min(limit,p.OutputOverride);
        return p.ParameterMode=="auto"||p.ContextOverride>0||AiModelDiscovery.Matches(p)&&p.Limits.Context>0?Math.Min(limit,Context(p)-Margin(p)-512):limit;
    }
    internal static int InputCeiling(AiProvider p) {
        int limit=p.InputGuard;if(p.ParameterMode=="auto"||p.ContextOverride>0||AiModelDiscovery.Matches(p)&&p.Limits.Context>0)limit=Math.Min(limit,Context(p)-Margin(p)-p.OutputBudget);
        if(AiModelDiscovery.Matches(p)&&p.Limits.MaxInput>0)limit=Math.Min(limit,p.Limits.MaxInput);
        return limit;
    }
    internal static void Validate(AiProvider p) {
        if(p.Limits==null||p.ParameterMode is not ("auto" or "manual")||p.InputGuard<512||p.InputGuard>AiModelDiscovery.AbsoluteInputLimit||p.OutputGuard<128||p.OutputGuard>AiModelDiscovery.AbsoluteOutputLimit||p.AutoBatchGuard<1||p.AutoBatchGuard>10000||p.ContextMargin<0||p.ContextMargin>65536||p.ReasoningReserve<0||p.ReasoningReserve>262144||p.ContextOverride<0||p.ContextOverride>AiModelDiscovery.AbsoluteInputLimit||p.OutputOverride<0||p.OutputOverride>AiModelDiscovery.AbsoluteOutputLimit||!double.IsFinite(p.InputTokenScale)||p.InputTokenScale<1||p.InputTokenScale>8||!double.IsFinite(p.OutputTokenScale)||p.OutputTokenScale<1||p.OutputTokenScale>8)throw new IOException("Invalid automatic parameter settings.");
        if(p.ParameterMode=="manual"&&p.OutputBudget>OutputCeiling(p))throw new IOException("Output budget exceeds the known model limit.");
        if(p.ParameterMode=="manual"&&(p.InputBudget>p.InputGuard||p.OutputBudget>p.OutputGuard))throw new IOException("Request budgets exceed the software protection limits.");
    }
    internal static void Apply(AiProvider p,IEnumerable<AiRow> rows,bool batchRecommendation,string action="translate") {
        if(p.ParameterMode!="auto"){p.EffectiveInputBudget=Math.Max(0,Math.Min(p.InputBudget,InputCeiling(p)));p.EffectiveContext=AiModelDiscovery.Matches(p)?p.Limits.Context:p.ContextOverride;p.EffectiveMargin=p.EffectiveContext>0?Margin(p):0;return;}
        var sample=rows.Take(action=="terms"?int.MaxValue:batchRecommendation?100:10000).ToArray();int outputMax=OutputCeiling(p);if(outputMax<128)throw new IOException("The context window is too small for the reserved budget.");
        if(batchRecommendation&&!p.LockBatchSize) {
            double typical=sample.Length==0?128:sample.Average(r=>Math.Max(24,AiRequestSizing.Tokens(r.Entry.Original)*p.InputTokenScale*3+32));
            p.BatchSize=Math.Clamp((int)((Context(p)-Margin(p))*.6/typical),1,p.AutoBatchGuard);
        }
        if(!p.LockOutputBudget) {
            var planning=sample.Take(batchRecommendation?Math.Min(8,p.BatchSize):Math.Max(1,sample.Length));
            long translated=sample.Length==0?512:AiRequestSizing.Output(planning,action);
            long contentAllowance=(long)Math.Ceiling(translated*p.OutputTokenScale/0.8)+128;
            long reasoning=p.ThinkingMode=="disabled"?0:Math.Min(p.ReasoningReserve,contentAllowance);
            p.OutputBudget=(int)Math.Clamp(contentAllowance+reasoning,512,Math.Max(512,outputMax));
            p.OutputBudget=Math.Min(p.OutputBudget,outputMax);
        }
        if(p.OutputBudget>outputMax)throw new IOException("Locked output budget exceeds the model or software limit.");
        int inputMax=InputCeiling(p);if(inputMax<128)throw new IOException("The context window is too small for the reserved budget.");
        if(!p.LockInputBudget)p.InputBudget=Math.Max(512,inputMax);
        p.EffectiveInputBudget=Math.Min(p.InputBudget,inputMax);p.EffectiveContext=Context(p);p.EffectiveMargin=Margin(p);
    }
    internal static int InputLimit(AiProvider p)=>Math.Min(p.InputBudget,InputCeiling(p));
    internal static double OutputEstimate(AiProvider p,IEnumerable<AiRow> rows,string action="translate")=>AiRequestSizing.Output(rows,action)*(p.ParameterMode=="auto"?p.OutputTokenScale:1);
    internal static double TranslationCapacity(AiProvider p)=>p.ParameterMode=="auto"?Math.Max(0,p.OutputBudget-Reasoning(p))*.8:p.OutputBudget*.8;
    internal static void Observe(AiProvider p,long estimated,long actual) {
        if(p.ParameterMode!="auto"||estimated<=0||actual<=0)return;
        p.InputTokenScale=Math.Clamp(Math.Max(p.InputTokenScale,p.InputTokenScale*actual/estimated*1.1),1,8);
    }
}
