namespace ExtractorGui;

internal sealed record AiUsage(long InputTokens,long OutputTokens,long TotalTokens,long CachedInputTokens,long ReasoningTokens,decimal TotalCost,int Requests,int EstimatedRequests) {
    internal static AiUsage Summarize(IEnumerable<AiLog> logs) {
        long input=0,output=0,cached=0,reasoning=0;decimal cost=0;int requests=0,estimated=0;
        foreach(var log in logs){input+=log.InputTokens;output+=log.OutputTokens;cached+=log.CachedInputTokens??0;reasoning+=log.ReasoningTokens??0;cost+=log.Cost;requests++;if(log.Estimated)estimated++;}
        return new(input,output,input+output,cached,reasoning,cost,requests,estimated);
    }
}
