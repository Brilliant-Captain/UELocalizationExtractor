namespace ExtractorGui;

internal sealed class AiTermBatching {
    private int adaptiveLimit,stableBatches;

    internal List<AiRow> Plan(AiProject project,List<AiRow> remaining,out string reason,CancellationToken token) {
        var provider=project.Provider;
        int ceiling=adaptiveLimit>0?Math.Min(remaining.Count,adaptiveLimit):remaining.Count;
        bool Fits(int count,out string limit) {
            token.ThrowIfCancellationRequested();
            var rows=remaining.GetRange(0,count);
            AiParameterBudget.Apply(provider,rows,false,"terms");
            if(AiRequestSizing.Input(AiTermExtraction.Messages(project,rows),provider,rows.Select(r=>r.Entry.Id),action:"terms").Estimate>AiParameterBudget.InputLimit(provider)){limit="input";return false;}
            if(AiParameterBudget.OutputEstimate(provider,rows,"terms")>AiParameterBudget.TranslationCapacity(provider)){limit="output";return false;}
            limit=adaptiveLimit>0?"adaptive":"automatic";return true;
        }
        int low=0,high=1;reason="automatic";
        while(Fits(high,out reason)) {
            low=high;if(high==ceiling)break;
            high=(int)Math.Min(ceiling,(long)high*2);
        }
        while(high-low>1) {
            int middle=low+(high-low)/2;
            if(Fits(middle,out _))low=middle;else high=middle;
        }
        var selected=remaining.GetRange(0,Math.Max(1,low));
        AiParameterBudget.Apply(provider,selected,false,"terms");
        return selected;
    }

    internal bool Reduce(int count) {
        stableBatches=0;
        if(count<=1)return false;
        adaptiveLimit=Math.Max(1,count/2);return true;
    }

    internal void Succeeded(int count) {
        if(adaptiveLimit<=0||count<adaptiveLimit)return;
        if(++stableBatches<2)return;
        adaptiveLimit=(int)Math.Min(int.MaxValue,Math.Max((long)adaptiveLimit+1,(long)adaptiveLimit*3/2));
        stableBatches=0;
    }
}
