using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
namespace ExtractorGui;
public partial class MainWindow {
    private async Task VerifyAiTranslation() {
        _finishing=true;
        try {
            async Task Wait(string expression) {for(int i=0;i<350;i++){if(await Browser.ExecuteScriptAsync(expression)=="true")return;await Task.Delay(40);}throw new IOException("AI UI timed out: "+expression);}
            async Task Click(string id){await Wait("(()=>{const n=document.querySelector("+JsonSerializer.Serialize(id)+");return !!n&&!n.matches(':disabled');})()");await Browser.ExecuteScriptAsync("document.querySelector("+JsonSerializer.Serialize(id)+").click()");await Task.Delay(70);}
            foreach(var expected in new[]{("gpt-4.1",1047576,32768),("gpt-4o",128000,16384)}) {
                var official=AiModelDiscovery.Official(new(){BaseUrl="https://api.openai.com/v1",Model=expected.Item1});
                if(official?.Context!=expected.Item2||official.MaxOutput!=expected.Item3||official.VerifiedDate.Length==0)throw new IOException("Official model snapshot was not embedded correctly.");
            }
            if(AiModelDiscovery.Official(new(){BaseUrl="https://gateway.example/v1",Model="gpt-4.1"})!=null)throw new IOException("Official limits were applied to a third-party alias.");
            await Click("#ai-navigation");await Click("#ai-global-settings");await Wait("document.querySelector('#ai-api-key')?.type==='text'");
            using var settings=JsonDocument.Parse(File.ReadAllText(_args[1]));var c=settings.RootElement;
            _aiProject=AiProject.Create(_args[2]+".project",c.GetProperty("input").GetString()!,"Napoleonic Europe","Preserve all original formatting.");
            _aiProject.Name="SAMPLE_APP · AI 翻译";_aiProject.Provider.BaseUrl=c.GetProperty("endpoint").GetString()!;_aiProject.Provider.Model="fixture";_aiProject.Provider.RequestsPerMinute=600;_aiProject.Save();
            _aiApp!.Import(_aiProject);_aiApp.LastProject=_aiProject.Directory;_aiApp.Save(AiSettingsPath);
            AiCredentials.Set(_aiProject.Provider,"fixture-visible-key");
            SendAi();await Wait("document.querySelector('#ai-api-key')?.value==='fixture-visible-key'");
            _aiApp=null;_aiProject=null;EnsureAiSettings();if(_aiProject?.Provider.Model!="fixture"||AiCredentials.Get(_aiProject.Provider)!="fixture-visible-key")throw new IOException("Global AI settings did not restore.");
            AiCredentials.Set(_aiProject.Provider,"");SendAi();await Click("#ai-tab-task");await Wait("document.querySelectorAll('#ai-entry-table tbody tr').length===3");
            await Click("#ai-trial");await Wait("!document.querySelector('#ai-accept').disabled&&document.querySelectorAll('#ai-entry-table .candidate').length===3");
            await Click("#ai-accept");await Wait("document.querySelectorAll('#ai-entry-table .accepted').length===3");
            await Click("#ai-export");await Wait("document.querySelector('.ai-notice')?.textContent.includes('exports')===true");
            if(_aiProject.Rows.Any(r=>r.Status!="accepted"))throw new IOException("UI did not adopt translations.");
            _workbench=TextWorkbench.Open(_aiProject.Input);_aiProject.WorkbenchInput=_workbench.Input;_aiProject.WorkbenchRevision=_workbench.Revision;_aiProject.Save();SendAi();await Task.Delay(100);
            await Click("#ai-apply-workbench");await Wait("document.querySelector('#text-undo')?.disabled===false");
            if(_workbench.Entries[0].Text==_workbench.Entries[0].Original)throw new IOException("AI workbench handoff did not apply.");
            await Click("#text-undo");await Task.Delay(100);if(_workbench.Entries.Any(e=>e.Text!=e.Original))throw new IOException("AI undo failed.");
            await Click("#ai-navigation");
            var originalProject=_aiProject;
            string bulkSource=_args[2]+".bulk.locres";
            LocresDocument.Read(_aiProject.Input).Write(bulkSource,Enumerable.Range(0,205).Select(i=>new TextEntry(i,"Bulk","K"+i,"Line "+i,"Line "+i,10,(uint)i,0)).ToList());
            _aiProject=AiProject.Create(_args[2]+".bulk-project",bulkSource);BindAiProject(true);_aiSearch="";_aiFilter="";_aiPage=0;SendAi();
            await Wait("document.querySelectorAll('#ai-entry-table tbody tr').length===100");
            await Click("#ai-select-page");await Wait("document.querySelector('#ai-selection-count').textContent.includes('100')");
            await Click(".ai-pagination button:last-child");await Wait("document.querySelector('#ai-entry-table tbody tr').textContent.includes('K100')");
            await Click("#ai-select-page");await Wait("document.querySelector('#ai-selection-count').textContent.includes('200')");
            await Click("#ai-select-filtered");await Wait("document.querySelector('#ai-selection-count').textContent.includes('205')");
            await Click("#ai-bulk-blank");await Wait("document.querySelectorAll('#ai-entry-table .blank_intentional').length===100");
            if(_aiProject.Rows.Any(r=>r.Status!="blank_intentional"))throw new IOException("Cross-page blank selection lost rows.");
            await Click("#ai-undo");await Wait("document.querySelectorAll('#ai-entry-table .pending').length===100");
            if(_aiProject.Rows.Any(r=>r.Status!="pending"))throw new IOException("Bulk undo failed.");
            await Click("#ai-select-filtered");await Wait("!document.querySelector('#ai-bulk-keep').disabled");await Click("#ai-bulk-keep");await Wait("document.querySelectorAll('#ai-entry-table .keep_original').length===100");
            if(_aiProject.Rows.Any(r=>r.Translation!=r.Entry.Original))throw new IOException("Bulk keep source failed.");
            await Click("#ai-select-filtered");await Wait("!document.querySelector('#ai-bulk-pending').disabled");await Click("#ai-bulk-pending");await Wait("document.querySelectorAll('#ai-entry-table .pending').length===100");
            if(_aiProject.Rows.Any(r=>r.Locked))throw new IOException("Bulk requeue did not unlock entries.");
            await Click("#ai-tab-models");
            async Task Input(string selector,string value){await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector("+JsonSerializer.Serialize(selector)+");Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(n,"+JsonSerializer.Serialize(value)+");n.dispatchEvent(new Event('input',{bubbles:true}));})()");await Task.Delay(60);}
            if(await Browser.ExecuteScriptAsync("document.querySelectorAll('.ai-settings-section').length===4&&!document.querySelector('#ai-cost-details').open")!="true")throw new IOException("Model settings sections or collapsed pricing differ.");
            await Click("#ai-cost-details summary");
            foreach(string value in new[]{"0","0.","0.0","0.00","0.000","0.0000","0.00001"}){await Input("#ai-number-budget",value);await Wait("document.querySelector('#ai-number-budget').value==="+JsonSerializer.Serialize(value));}
            await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector('#ai-output-format');Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype,'value').set.call(n,'json_schema');n.dispatchEvent(new Event('change',{bubbles:true}));})()");await Task.Delay(60);
            await Input("#ai-number-batchSize","500");await Click("#ai-save");await Wait("document.querySelector('#ai-save').disabled");
            if(!_aiProject.Provider.JsonMode||!_aiProject.Provider.JsonSchema)throw new IOException("JSON Schema selection did not persist.");
            if(_aiProject.Provider.Budget!=0.00001m||_aiProject.Provider.BatchSize!=500||_aiProject.Rows.Count!=205)throw new IOException("Numeric settings did not persist exactly.");
            _aiProject.Provider.Budget=0;_aiProject.Provider.BatchSize=12;_aiApp!.Import(_aiProject);_aiApp.Save(AiSettingsPath);
            _aiProject=originalProject;BindAiProject();_aiPage=0;SendAi();await Click("#ai-tab-task");await Wait("document.querySelectorAll('#ai-entry-table tbody tr').length===3");
            await Click("#ai-tab-models");
            async Task Select(string selector,string value){await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector("+JsonSerializer.Serialize(selector)+");Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype,'value').set.call(n,"+JsonSerializer.Serialize(value)+");n.dispatchEvent(new Event('change',{bubbles:true}));})()");await Task.Delay(70);}
            async Task PromptText(string selector,string value){await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector("+JsonSerializer.Serialize(selector)+");Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype,'value').set.call(n,"+JsonSerializer.Serialize(value)+");n.dispatchEvent(new Event('input',{bubbles:true}));})()");await Task.Delay(70);}
            string initialPrompt=_aiProject.Prompt,initialReview=_aiProject.ReviewPrompt,initialProvider=_aiProject.ProviderId;
            await Wait("document.querySelectorAll('#ai-template-translation-select option').length>=4");
            await Select("#ai-output-format","prompt");await Click("#ai-save");await Wait("document.querySelector('#ai-save').disabled");
            await Select("#ai-template-translation-select","builtin:translation-hymt");
            await Wait("document.querySelector('#ai-translation-prompt').value==="+JsonSerializer.Serialize(AiPromptTemplates.HyMtPrompt));
            await Click("#ai-save");await Wait("document.querySelector('#ai-save').disabled");
            if(_aiProject.Provider.JsonMode)throw new IOException("Choosing a prompt changed the API output protocol.");
            await PromptText("#ai-translation-prompt","Shared translation fixture. Return JSON.");await Input("#ai-template-translation-name","Shared translation");await Click("#ai-template-translation-copy");
            await Wait("document.querySelector('#ai-template-translation-select').value.length===32");
            string translationTemplate=_aiApp!.PromptTemplates.Single(t=>t.Name=="Shared translation").Id;
            await Click("#ai-save");await Wait("document.querySelector('#ai-save').disabled");
            await PromptText("#ai-review-prompt","Shared review fixture. Return JSON.");await Input("#ai-template-review-name","Shared review");await Click("#ai-template-review-copy");
            await Wait("document.querySelector('#ai-template-review-select').value.length===32");
            string reviewTemplate=_aiApp.PromptTemplates.Single(t=>t.Name=="Shared review").Id;
            await Click("#ai-save");await Wait("document.querySelector('#ai-save').disabled");
            await PromptText("#ai-translation-prompt","Updated shared translation. Return JSON.");await Click("#ai-template-translation-save");await Click("#ai-save");await Wait("document.querySelector('#ai-save').disabled");
            if(AiAppSettings.Load(AiSettingsPath).PromptTemplates.Single(t=>t.Id==translationTemplate).Text!="Updated shared translation. Return JSON.")throw new IOException("Global template update was not persisted.");
            var templateProject=AiProject.Create(_args[2]+".template-project",_aiProject.Input);_aiApp.Bind(templateProject,true);
            if(templateProject.TranslationTemplateId!=translationTemplate||templateProject.ReviewTemplateId!=reviewTemplate)throw new IOException("New project did not reuse global prompt choices.");
            _aiProject=templateProject;BindAiProject();SendAi();await Wait("document.querySelector('#ai-template-review-select').value==="+JsonSerializer.Serialize(reviewTemplate));
            await PromptText("#ai-translation-prompt","Project-specific prompt.");await Click("#ai-save");await Wait("document.querySelector('#ai-save').disabled");
            _aiProject=originalProject;BindAiProject();SendAi();await Wait("document.querySelector('#ai-translation-prompt').value==='Updated shared translation. Return JSON.'");
            int savedProviderCount=_aiApp!.Providers.Count;
            await Click("#ai-provider-new");await Wait("document.querySelector('#ai-provider-draft-note')!==null");
            if(_aiApp.Providers.Count!=savedProviderCount||AiAppSettings.Load(AiSettingsPath).Providers.Count!=savedProviderCount)throw new IOException("Untouched provider draft was persisted.");
            await Select("#ai-provider-select",initialProvider);await Wait("document.querySelector('#ai-provider-draft-note')===null");
            if(await Browser.ExecuteScriptAsync("document.querySelector('#ai-provider-select').options.length")== (savedProviderCount+1).ToString())throw new IOException("Untouched draft survived profile switching.");
            await Click("#ai-provider-new");await Wait("document.querySelector('#ai-model').value===''");
            if(await Browser.ExecuteScriptAsync("document.querySelector('#ai-output-format').value==='auto'&&document.querySelector('#ai-base-url').value==='https://api.openai.com/v1'")!="true")throw new IOException("New API profile did not start as automatic draft.");
            await Input("#ai-provider-name","Second API");await Input("#ai-base-url",c.GetProperty("endpoint").GetString()!);await Input("#ai-model","fixture");await Input("#ai-api-key","profile-fixture-key");await Click("#ai-save");await Wait("document.querySelector('#ai-save').disabled");
            var secondProfile=_aiProject.Provider;await Click("#ai-provider-copy");await Wait("document.querySelector('#ai-provider-select').value!=="+JsonSerializer.Serialize(secondProfile.Id));
            var copiedProfile=_aiProject.Provider;if(copiedProfile.Model!="fixture"||AiCredentials.Get(copiedProfile)!="profile-fixture-key")throw new IOException("Duplicated profile lost parameters or its encrypted credential.");
            _aiProject=templateProject;BindAiProject();SendAi();await Wait("document.querySelector('#ai-provider-select').value==="+JsonSerializer.Serialize(initialProvider));
            _aiProject=originalProject;BindAiProject();SendAi();await Wait("document.querySelector('#ai-provider-select').value==="+JsonSerializer.Serialize(copiedProfile.Id));
            if(Browser.CoreWebView2.Settings.AreDefaultScriptDialogsEnabled)throw new IOException("Deletion must be verified with native script dialogs disabled.");
            foreach(string kind in new[]{"translation","review"}) {
                string templateId=kind=="translation"?translationTemplate:reviewTemplate;
                string retainedPrompt=kind=="translation"?_aiProject.Prompt:_aiProject.ReviewPrompt;
                string prefix="#ai-template-"+kind;
                await Click(prefix+"-delete");await Wait("document.querySelector("+JsonSerializer.Serialize(prefix+"-delete-dialog")+")!==null");
                await Click(prefix+"-delete-cancel");await Wait("document.querySelector("+JsonSerializer.Serialize(prefix+"-delete-dialog")+")===null");
                if(!_aiApp!.PromptTemplates.Any(t=>t.Id==templateId))throw new IOException("Cancel deleted a prompt template.");
                await Click(prefix+"-delete");await Wait("document.querySelector("+JsonSerializer.Serialize(prefix+"-delete-confirm")+")!==null");await Click(prefix+"-delete-confirm");
                await Wait("![...document.querySelector("+JsonSerializer.Serialize(prefix+"-select")+").options].some(o=>o.value==="+JsonSerializer.Serialize(templateId)+")");
                await Click("#ai-save");await Wait("document.querySelector('#ai-save').disabled");
                if((kind=="translation"?_aiProject.Prompt:_aiProject.ReviewPrompt)!=retainedPrompt)throw new IOException("Deleting a template changed project prompt text.");
                if(AiAppSettings.Load(AiSettingsPath).PromptTemplates.Any(t=>t.Id==templateId))throw new IOException("Deleted prompt template returned after reload.");
            }
            await Click("#ai-provider-delete");await Wait("document.querySelector('#ai-provider-delete-dialog')!==null");await Click("#ai-provider-delete-cancel");await Wait("document.querySelector('#ai-provider-delete-dialog')===null");
            if(!_aiApp!.Providers.Any(v=>v.Id==copiedProfile.Id))throw new IOException("Cancel deleted a provider profile.");
            await Click("#ai-provider-delete");await Wait("document.querySelector('#ai-provider-delete-confirm')!==null");await Click("#ai-provider-delete-confirm");
            await Wait("![...document.querySelector('#ai-provider-select').options].some(o=>o.value==="+JsonSerializer.Serialize(copiedProfile.Id)+")");
            if(AiCredentials.Has(copiedProfile)||AiAppSettings.Load(AiSettingsPath).Providers.Any(v=>v.Id==copiedProfile.Id))throw new IOException("Profile deletion was not persisted or retained credentials.");
            AiCredentials.Set(secondProfile,"");AiCredentials.Set(copiedProfile,"");
            _aiProject.ProviderId=initialProvider;_aiProject.Prompt=initialPrompt;_aiProject.ReviewPrompt=initialReview;_aiProject.TranslationTemplateId="";_aiProject.ReviewTemplateId="";_aiProject.Provider.JsonMode=true;_aiProject.Provider.JsonSchema=true;_aiApp.Import(_aiProject);_aiApp.Save(AiSettingsPath);_aiProject.Save();SendAiLibrary();SendAi();await Click("#ai-tab-task");
            if(await Browser.ExecuteScriptAsync("document.querySelector('.sidebar-footer strong').textContent.includes("+JsonSerializer.Serialize(System.Reflection.Assembly.GetExecutingAssembly().GetName().Version!.ToString(3))+")")!="true")throw new IOException("Visible version differs from executable version.");
            await Click("#ai-tab-models");await Select("#ai-parameter-mode","auto");await Click("#ai-save");
            await Wait("document.querySelector('#ai-number-inputBudget').readOnly&&document.querySelector('#ai-limit-summary').textContent.includes('8192')");
            await Wait("!document.querySelector('#ai-detect-limits').disabled");
            await Click("#ai-lock-batchSize");await Input("#ai-number-batchSize","9");await Click("#ai-save");
            await Wait("!document.querySelector('#ai-detect-limits').disabled");await Click("#ai-detect-limits");await Wait("!document.querySelector('#ai-detect-limits').disabled");
            if(_aiProject!.Provider.BatchSize!=9||!_aiProject.Provider.LockBatchSize)throw new IOException("Automatic detection changed a locked batch size.");
            await Select("#ai-parameter-mode","manual");await Click("#ai-save");await Wait("document.querySelector('#ai-save').disabled");
            if(await Browser.ExecuteScriptAsync("document.querySelector('#ai-number-inputBudget').readOnly")!="false")throw new IOException("Manual budget remained read-only.");
            await Click("#ai-tab-task");
            int progressLayoutChecks=0;
            async Task CheckProgressLayout() {
                var pending=new AiLog{Status="pending",Items=5,Time=DateTimeOffset.Now.ToString("O")};
                string candidate=_aiProject!.Rows[0].Candidate;
                double[] bounds=[Left,Top,ActualWidth,ActualHeight];
                _aiActive=true;_aiProject.Logs.Add(pending);SendAi();await Task.Delay(80);
                await Browser.ExecuteScriptAsync("(()=>{const s=document.querySelector('.ai-table-scroll');s.scrollTop=40;window.__aiStable={top:document.querySelector('.ai-review').getBoundingClientRect().top,height:s.getBoundingClientRect().height,scroll:s.scrollTop};})()");
                try {
                    for(int phase=0;phase<6;phase++) {
                        pending.Status=phase%2==0?"success":"pending";
                        _aiProject.Rows[0].Candidate=phase%2==0?string.Concat(Enumerable.Repeat("Long translated line\n",25)):candidate;
                        SendAi();await Task.Delay(60);
                        if(await Browser.ExecuteScriptAsync("(()=>{const b=window.__aiStable,s=document.querySelector('.ai-table-scroll');return Math.abs(document.querySelector('.ai-review').getBoundingClientRect().top-b.top)<1.1&&Math.abs(s.getBoundingClientRect().height-b.height)<1.1&&Math.abs(s.scrollTop-b.scroll)<1.1;})()")!="true")throw new IOException("AI progress changed page geometry or scroll position.");
                        if(Left!=bounds[0]||Top!=bounds[1]||ActualWidth!=bounds[2]||ActualHeight!=bounds[3])throw new IOException("AI progress moved the native window.");
                        progressLayoutChecks++;
                    }
                }finally{_aiProject.Rows[0].Candidate=candidate;_aiProject.Logs.Remove(pending);_aiActive=false;SendAi();await Task.Delay(60);}
            }
            int checks=0;
            foreach(double width in new[]{980d,1260d})foreach(double height in new[]{760d,900d})foreach(double zoom in new[]{1d,1.25d})foreach(string language in new[]{"zh-CN","en"}) {
                Width=width;Height=height;Browser.ZoomFactor=zoom;
                await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector('#language-select');Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype,'value').set.call(n,"+JsonSerializer.Serialize(language)+");n.dispatchEvent(new Event('change',{bubbles:true}));})()");await Task.Delay(100);
                foreach(string tab in new[]{"task","terms","rules","memory","models","logs"}) {
                    await Click("#ai-tab-"+tab);
                    if(tab=="task")await CheckProgressLayout();
                    if(tab=="logs") {
                        var usage=AiUsage.Summarize(_aiProject!.Logs);
                        string expectedTokens=usage.TotalTokens.ToString(System.Globalization.CultureInfo.InvariantCulture),expectedCost=usage.TotalCost.ToString("F6",System.Globalization.CultureInfo.InvariantCulture);
                        if(await Browser.ExecuteScriptAsync("document.querySelector('#ai-total-tokens').textContent.replace(/[^0-9]/g,'')==="+JsonSerializer.Serialize(expectedTokens)+"&&document.querySelector('#ai-total-cost').textContent==="+JsonSerializer.Serialize(expectedCost))!="true")throw new IOException("Usage summary differs from stored history.");
                    }
                    if(await Browser.ExecuteScriptAsync("document.querySelector('.sidebar').scrollHeight<=document.querySelector('.sidebar').clientHeight+2")!="true")throw new IOException("Sidebar overflow at "+height+" / "+zoom);
                    if(await Browser.ExecuteScriptAsync("(()=>{const n=document.querySelector('.sidebar-footer strong'),r=document.createRange();r.selectNodeContents(n);const a=r.getBoundingClientRect(),b=n.getBoundingClientRect();return Math.abs((a.left+a.right)-(b.left+b.right))<3})()")!="true")throw new IOException("Footer version is not centered.");
                    if(language=="zh-CN"&&tab=="task"&&await Browser.ExecuteScriptAsync("document.querySelector('#ai-run-state').textContent==='已完成'")!="true")throw new IOException("Run state not localized.");
                    if(language=="zh-CN"&&tab=="logs"&&await Browser.ExecuteScriptAsync("!(/\\b(success|translate|complete)\\b/.test(document.querySelector('#ai-workspace').innerText))")!="true")throw new IOException("AI log not localized.");
                    if(await Browser.ExecuteScriptAsync("document.documentElement.scrollWidth<=innerWidth+2")!="true")throw new IOException("AI page overflow: "+width+" / "+zoom+" / "+language+" / "+tab);checks++;
                }
            }
            Width=1260;Height=900;Browser.ZoomFactor=1;
            await Browser.ExecuteScriptAsync("chrome.webview.postMessage({type:'setLanguage',language:'zh-CN'})");await Click("#ai-tab-task");await Click("#ai-entry-table tbody tr");await Task.Delay(200);
            await Click("#ai-tab-models");await Task.Delay(150);
            using(var modelImage=File.Create(_args[2]+".ai-models.png"))await Browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,modelImage);
            await Click("#ai-tab-task");
            using(var image=File.Create(_args[2]+".ai-page.png"))await Browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
            await File.WriteAllTextAsync(_args[2]+".ai-test.json",JsonSerializer.Serialize(new {success=true,layoutChecks=checks,progressLayoutChecks,translated=true,adopted=true,exported=true,workbenchApplied=true,workbenchUndo=true,crossPageBulkEntries=205,bulkUndo=true,fiveDecimalInput=true,batchSize500=true,footerCentered=true,globalSettingsRestored=true,globalPromptTemplates=true,templateDeletionConfirmedAndPersisted=true,templateDeletionCancelSafe=true,templateDeletionKeepsProjectText=true,providerPresets=true,projectProfileSelection=true,genericApiDefaults=true,untouchedProviderDraftDiscarded=true,providerDeletionPersisted=true,officialLimitCatalogVerified=true,automaticParameterControls=true,individualBudgetLock=true,settingsGrouped=true,pricingCollapsedByDefault=true,promptProtocolIndependent=true,keyVisible=true,sidebarCompact=true,localized=true,originalsUnchanged=true}));
            Application.Current.Shutdown(0);
        }catch(Exception e){await File.WriteAllTextAsync(_args[2]+".ai-error.txt",e.ToString());Application.Current.Shutdown(1);}
    }
}
