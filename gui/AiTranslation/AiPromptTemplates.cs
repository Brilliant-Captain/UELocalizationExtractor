using System.IO;
using System.Text.Json;
namespace ExtractorGui;
internal sealed class AiPromptTemplate {
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Kind {get;set;}="translation";
    public string Name {get;set;}="";
    public string EnglishName {get;set;}="";
    public string Text {get;set;}="";
    public bool BuiltIn=>Id.StartsWith("builtin:",StringComparison.Ordinal);
}
internal static class AiPromptTemplates {
    internal const string EnglishPrompt="Translate accurately for the game, preserving meaning, tone, numbers and all protected tokens. Apply the supplied project rules and terminology. Return only a JSON object mapping every requested ID to its translation.";
    internal const string EnglishReview="Review the existing translation for omissions, negation, terminology and tone. Return an improved translation for every requested ID as a JSON object. Keep accurate wording unchanged.";
    internal const string HyMtPrompt="将用户 JSON 中每个 source 字段的英文翻译成简体中文。输出必须重新构造成扁平 JSON 对象，以原来的数字 ID 为键，以译文字符串为值。每个值只能是字符串，严禁输出嵌套对象，丢弃 source、key、ns 字段。保留原文中的每个 ⟦…⟧ 标记，标记内容逐字保留。\n输入示例：{\"10\":{\"source\":\"Start Game\",\"key\":\"START\"},\"11\":{\"source\":\"Health: ⟦P0⟧\",\"key\":\"HP\"}}\n正确输出：{\"10\":\"开始游戏\",\"11\":\"生命值：⟦P0⟧\"}\n仅输出这样的 JSON 对象。";
    internal static List<AiPromptTemplate> BuiltIns()=>[
        new(){Id="builtin:translation-zh",Kind="translation",Name="通用游戏翻译（中文指令）",EnglishName="General game translation (Chinese prompt)",Text=AiAppSettings.ChinesePrompt},
        new(){Id="builtin:translation-en",Kind="translation",Name="通用游戏翻译（英文指令）",EnglishName="General game translation (English prompt)",Text=EnglishPrompt},
        new(){Id="builtin:translation-hymt",Kind="translation",Name="Hy-MT 英译简中",EnglishName="Hy-MT English to Simplified Chinese",Text=HyMtPrompt},
        new(){Id="builtin:review-zh",Kind="review",Name="通用译文审校（中文指令）",EnglishName="General translation review (Chinese prompt)",Text=AiAppSettings.ChineseReviewPrompt},
        new(){Id="builtin:review-en",Kind="review",Name="通用译文审校（英文指令）",EnglishName="General translation review (English prompt)",Text=EnglishReview}
    ];
    internal static void Normalize(AiAppSettings app,bool migrate) {
        app.PromptTemplates=BuiltIns().Concat(app.PromptTemplates.Where(t=>!t.BuiltIn)).ToList();
        if(app.PromptTemplates.Count>200||app.PromptTemplates.Select(t=>t.Id).Distinct().Count()!=app.PromptTemplates.Count)throw new IOException("Invalid prompt template library.");
        foreach(var t in app.PromptTemplates)Validate(t);
        string Match(string kind,string text)=>app.PromptTemplates.FirstOrDefault(t=>t.Kind==kind&&t.Text==text)?.Id??"";
        if(migrate) {
            foreach(var pair in new[]{("translation",app.DefaultPrompt),("review",app.DefaultReviewPrompt)})if(Match(pair.Item1,pair.Item2).Length==0&&!string.IsNullOrWhiteSpace(pair.Item2))app.PromptTemplates.Add(new(){Kind=pair.Item1,Name=pair.Item1=="translation"?"迁移的翻译提示词":"迁移的审校提示词",Text=pair.Item2});
        }
        if(app.DefaultTranslationTemplateId.Length==0)app.DefaultTranslationTemplateId=Match("translation",app.DefaultPrompt);
        if(app.DefaultReviewTemplateId.Length==0)app.DefaultReviewTemplateId=Match("review",app.DefaultReviewPrompt);
    }
    private static void Validate(AiPromptTemplate t) {
        if(t.Kind is not ("translation" or "review")||string.IsNullOrWhiteSpace(t.Name)||t.Name.Length>80||string.IsNullOrWhiteSpace(t.Text)||t.Text.Length>262144||(!t.BuiltIn&&!Guid.TryParseExact(t.Id,"N",out _)))throw new IOException("Invalid prompt template.");
    }
    internal static AiPromptTemplate Save(AiAppSettings app,JsonElement m) {
        string id=AiActions.S(m,"id"),kind=AiActions.S(m,"kind"),name=AiActions.S(m,"name").Trim(),text=AiActions.S(m,"text");
        var existing=id.Length==0?null:app.PromptTemplates.FirstOrDefault(t=>t.Id==id)??throw new IOException("Unknown prompt template.");
        if(existing?.BuiltIn==true)throw new IOException("Built-in templates are read-only. Save a copy.");
        if(existing!=null&&existing.Kind!=kind)throw new IOException("Invalid prompt template.");
        var value=new AiPromptTemplate{Id=existing?.Id??Guid.NewGuid().ToString("N"),Kind=kind,Name=name,Text=text};Validate(value);
        if(app.PromptTemplates.Any(t=>t.Kind==kind&&t.Id!=value.Id&&t.Name.Equals(name,StringComparison.OrdinalIgnoreCase)))throw new IOException("A prompt template with this name already exists.");
        if(existing==null){if(app.PromptTemplates.Count>=200)throw new IOException("Prompt template library is full.");app.PromptTemplates.Add(value);}else app.PromptTemplates[app.PromptTemplates.IndexOf(existing)]=value;
        if(app.DefaultTranslationTemplateId==value.Id)app.DefaultPrompt=text;
        if(app.DefaultReviewTemplateId==value.Id)app.DefaultReviewPrompt=text;
        return value;
    }
    internal static void Delete(AiAppSettings app,string id) {
        var value=app.PromptTemplates.FirstOrDefault(t=>t.Id==id)??throw new IOException("Unknown prompt template.");
        if(value.BuiltIn)throw new IOException("Built-in templates are read-only. Save a copy.");
        app.PromptTemplates.Remove(value);
        if(app.DefaultTranslationTemplateId==id){app.DefaultTranslationTemplateId="builtin:translation-zh";app.DefaultPrompt=AiAppSettings.ChinesePrompt;}
        if(app.DefaultReviewTemplateId==id){app.DefaultReviewTemplateId="builtin:review-zh";app.DefaultReviewPrompt=AiAppSettings.ChineseReviewPrompt;}
    }
}
