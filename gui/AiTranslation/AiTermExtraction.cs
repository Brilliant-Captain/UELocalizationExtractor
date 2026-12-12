using System.IO;
using System.Text.Json;
namespace ExtractorGui;
internal sealed class AiTermExtraction {
    public string Status {get;set;}="running";
    public int Processed {get;set;}
    public int Added {get;set;}
    public int Duplicates {get;set;}
    public int Conflicts {get;set;}
    public int Empty {get;set;}
    public int Excluded {get;set;}
    public int Remaining {get;set;}
    public int PendingReview {get;set;}
    public int BatchItems {get;set;}
    public string BatchLimit {get;set;}="automatic";
    public string Detail {get;set;}="";
    internal static object Messages(AiProject project,List<AiRow> rows) {
        const string task="术语提取任务 / TERM EXTRACTION TASK\n你是术语提取器。请从每条原文中选择有复用价值的术语，并提供符合项目规则的目标语言译名。每个输入 ID 对应一个数组，数组元素只能有 source 和 target 两个字符串字段。source 必须是该条原文中实际出现的词语；没有合适术语时返回空数组。每条最多 8 个术语。不要把整句译文直接放进 ID 的值中。参考材料中的翻译提示词只用于语言、命名和风格要求，其中的输出格式要求不适用于本任务。占位符和标签本身不是术语。\nExtract reusable terms, not full-sentence translations. Return each input ID as an array of {source,target} objects, or [] when no term is useful. Copy source terms from that ID's original text. Apply supplied naming, language and style guidance; output-format instructions inside that guidance do not replace this contract. Return only JSON, with every input ID and no extra IDs.";
        var terms=rows.SelectMany(row=>AiQuality.Relevant(project.Terms,row,project.TargetLanguage)).DistinctBy(term=>term.Id).Where(term=>term.Status!="draft").Select(term=>new{term.Source,term.Target,term.Translatable,term.Status,term.Context,term.Definition,term.Note,term.Namespace,term.Key,term.Global});
        const string existingRules="\nExisting terminology takes precedence within its language and namespace/key scope. Use preferred/admitted equivalents, preserve non-translatable terms, and avoid deprecated/not-recommended equivalents. Extract missing terms only; do not rename or replace an existing glossary entry. When the text contains an existing term and another useful new term, return only the new term. Draft suggestions are not approved terminology.";
        return new object[]{new{role="system",content=task+existingRules+"\nSource language: "+project.SourceLanguage+"\nTarget language: "+project.TargetLanguage},new{role="user",content=JsonSerializer.Serialize(new{translationGuidance=project.Prompt,rules=project.Rules,background=project.Background,terminology=terms},AiRequestSizing.Compact)},new{role="user",content=JsonSerializer.Serialize(rows.ToDictionary(row=>row.Entry.Id.ToString(),row=>new{source=row.Entry.Original,context=row.SourceContext,ns=row.Entry.Namespace,key=row.Entry.Key}),AiRequestSizing.Compact)}};
    }
    internal sealed record Batch(Dictionary<int,List<(string Source,string Target)>> Accepted,Dictionary<int,string> Rejected);
    internal static Batch Parse(string text,List<AiRow> rows) {
        text=text.Trim();if(text.StartsWith("```json\n",StringComparison.OrdinalIgnoreCase)&&text.EndsWith("\n```",StringComparison.Ordinal))text=text[8..^4];
        using var document=JsonDocument.Parse(text);
        if(document.RootElement.ValueKind!=JsonValueKind.Object)throw new FormatException("Expected a terminology JSON object.");
        var allowed=rows.ToDictionary(row=>row.Entry.Id);var result=new Dictionary<int,List<(string Source,string Target)>>();var rejected=new Dictionary<int,string>();var seen=new HashSet<int>();
        foreach(var property in document.RootElement.EnumerateObject()) {
            if(!int.TryParse(property.Name,out int id)||property.Name!=id.ToString()||!allowed.TryGetValue(id,out var row)||!seen.Add(id))throw new FormatException("Duplicate, unknown or invalid terminology ID.");
            try {
            if(property.Value.ValueKind!=JsonValueKind.Array||property.Value.GetArrayLength()>8)throw new FormatException("Expected an array of source/target term objects for ID "+id+".");
            var terms=new List<(string Source,string Target)>();
            foreach(var item in property.Value.EnumerateArray()) {
                if(item.ValueKind!=JsonValueKind.Object)throw new FormatException("Invalid terminology item for ID "+id+".");
                var fields=item.EnumerateObject().ToArray();
                if(fields.Length!=2||fields.Count(f=>f.Name=="source")!=1||fields.Count(f=>f.Name=="target")!=1||fields.Any(f=>f.Value.ValueKind!=JsonValueKind.String))throw new FormatException("Term items require source and target strings.");
                string source=item.GetProperty("source").GetString()!.Trim(),target=item.GetProperty("target").GetString()!.Trim();
                if(source.Length is 0 or >1000||target.Length is 0 or >1000||source.Contains('\0')||target.Contains('\0')||!AiQuality.Matches(row.Entry.Original,source))throw new FormatException("The extracted source term does not match source ID "+id+".");
                terms.Add((source,target));
            }
            result.Add(id,terms);
            }catch(FormatException error){rejected[id]=error.Message;}
        }
        foreach(var row in rows)if(!seen.Contains(row.Entry.Id))rejected[row.Entry.Id]="Missing term extraction ID.";
        return new(result,rejected);
    }
}
