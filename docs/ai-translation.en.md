# AI translation

[简体中文](ai-translation.zh-CN.md) · [Documentation](index.en.md)

AI Translation creates local projects for source Locres, game background, translation rules, terminology, candidates and resumable jobs. The desktop application sends selected text and context to the provider you configure.

## Set up a project

1. Open **Model & connection settings** and enter an OpenAI-compatible endpoint, model and API key. Save the settings. These settings persist across projects and application restarts.
2. Create an AI project with a source-language `.locres` and a new project directory. Import or paste the game background and translation rules.
3. Import a glossary and optional previous translations. A translated Locres usually does not contain a separate copy of the source text, so use the original table as the source.
4. Preview a sample prompt and try 20 entries. Inspect candidates before translating the remaining entries.
5. Accept candidates that pass validation, resolve review items and export the result.

## Model profiles and output protocols

The application uses OpenAI-compatible Chat Completions. Model catalogs, structured-output support and usage reporting vary by provider. Model names can be entered manually, and new profiles default to automatic output detection. Native-provider transports, Crowdin account synchronization and local model downloads are outside this workflow.

Endpoint/model profiles save connection settings, model choices, limits and protected credentials globally. **New API profile** starts as an unsaved draft in automatic output mode. Switching away discards an untouched draft; edited drafts must be saved or discarded. **Delete profile** removes its saved credentials and prevents old projects from reimporting it. **Duplicate profile** copies settings and the credential bound to the same endpoint. Projects remember their selected profile; new projects use the last saved default.

Translation and review prompts have separate global libraries. Select a template and save settings to apply it to the project and use it as the default for new projects. **Save as template** creates a reusable entry. Custom templates can be updated, renamed or deleted; built-ins can be copied. Library changes do not silently replace prompt text already stored in projects.

The built-in Hy-MT English-to-Simplified-Chinese prompt is a translation template, independent of the output protocol. Automatic output is the default for new API profiles. It sends up to three logged, budgeted probe requests, trying JSON Schema, JSON Object and prompt-only output. A valid mapping is cached for seven days per endpoint, model and reasoning configuration. Changing credentials clears detection; Test connection probes again. Explicit format rejection or invalid probe output permits fallback; authentication, network and unrelated parameter errors do not. A successful probe does not guarantee schema enforcement or translation quality. Invalid automatic batches are split while strict local validation remains enabled. Existing manual selections are preserved. JSON Object and JSON Schema require endpoint support; JSON Schema also requires a compatible model. This is a general structured-output capability, not a Hy-MT-specific switch. Structured-output support depends on the service version, configuration and selected model. Schema overhead is included in input budgeting, and local validation remains enabled.

Saved keys are shown in the local input field by default and can be hidden temporarily. At rest they are protected for the current Windows user and bound to the provider profile and endpoint. Project exports and request logs exclude authorization headers. Re-enter credentials when moving to a different Windows account or endpoint.

Background and rules are sent in full, with applicable terminology selected for each entry. Prompt previews use a small sample; request details show the actual request without authorization headers. These records are stored under `requests/`.

## Translation states and bulk editing

Pending, candidate, accepted, review, failed, intentional blank and keep-source are distinct states. Manual edits and explicit blank/keep actions lock entries. A pending-review state preserves an initial translation while optional AI review is unfinished.

The table checkbox selects the current page. **Select all matching entries** selects the entire filtered result across pages. Bulk blank, keep-source and requeue actions form one undoable change. Switching projects or filters clears the selection, and stale selections are rejected.

Intentional blanks remain empty in exports. Unclassified empty cells in imported CSV are treated as pending. Noise patterns match whole source strings using `*` and `?`; whitelist patterns take priority. Review broad noise filters before exporting.

## Glossaries and translation memory

Terms support concepts, variants, languages, definitions, context, namespace/key scope, part of speech, gender, form, status and notes. Project terms take priority over global terms; specific scopes take priority over general ones. Ambiguities require review.

Import CSV, JSON, Markdown tables or `source=target` text with a preview. JSON retains complete metadata. CSV supports source/target columns and common Crowdin column names. Term extraction automatically sizes batches to context and output capacity, independently of the translation batch setting. Truncated or invalid batch replies shrink the batch; consecutive successful replies allow it to grow. Valid entries are saved and displayed first. Only unresolved entries are retried; after three unsuccessful replies they remain pending review while other entries continue. The glossary shows batch size, request elapsed time and pending review counts, and includes a pause action. AI suggestions start as drafts, existing terms take precedence, and Extract candidates continues unfinished entries.

To approve a batch, choose **Select AI candidates**, set the selected status to **Preferred**, then choose **Apply status and save**. Selection covers matching terms across all pages. You can also select terms manually and apply Admitted, Not recommended, Deprecated or Draft. Preferred and admitted terms guide subsequent translations; drafts remain for review. The entire change is saved immediately and can be undone in one step.

Previous Locres translations match namespace, key and source hash. CSV also checks source text. Locked translations are preserved. **Update source** keeps project settings and carries forward unchanged identities/text/hashes; changed source entries become pending with the previous translation retained as reference.

The glossary separates file management, AI candidates, shared terms and bulk editing, with expandable help. In Translation memory, select an existing translation file and then click “Match & reuse”. Selecting a file does not immediately change translations.

When extraction pauses or stops with unfinished entries, “Extract candidates” becomes “Continue extraction” and shows the remaining count. It continues from saved progress. If extraction rules, the model or applicable terminology have changed, use “Re-extract”; the existing progress and terms are preserved until that action.

## Validation and acceptance

The translation task is organized into Run translation, Review translations, and Accept & export. “Validate translations against glossary” remains available in the bottom acceptance section after the import preview closes. It defaults to on and saves automatically to the current project.

To accept existing translations held for terminology differences, turn this option off, then click “Accept validated translations”. This rechecks candidates and eligible review entries throughout the project. The glossary and translations are preserved, and terms still guide AI requests. Numbers, tags, placeholders and line breaks remain checked. Locked entries and unfinished AI reviews keep their current states.

Export, workbench application and translation reuse follow the same setting. Turning it back on also restores glossary checks during export.

Validation checks original tags, placeholders, numbers and line breaks. Semantic accuracy and tone still need review.

## Batch and context budgets

Batch size is a configurable ceiling from 1 to 10000. Input/output budgets, remaining entries and truncation recovery can reduce the actual count. Logs show requested/actual counts, the limiting factor, duration, usage and cache hits when the API supplies them.

New profiles default to automatic budgets; existing profiles retain their manual values. In Batch & cost, choose Automatic and save, or refresh model limits explicitly. Batch, input and output values can be locked separately.

LM Studio v1/v0 and Ollama adapters read loaded context windows, not advertised training maxima. Compatible model catalogs supply context and separate input/output caps, including OpenRouter top-provider metadata. Missing metadata falls back to a dated official-host/model-ID catalog or an explicitly labeled conservative 8192-token estimate. Current official snapshots cover specific GPT-4.1/GPT-4o IDs and selected DeepSeek IDs; third-party aliases are not treated as official endpoints. Optional manual context/output overrides remain bounded by smaller reported limits.

Local metadata is refreshed after five seconds during active work; cloud metadata is cached for 24 hours. Endpoint/model/reasoning changes invalidate it. Discovery uses metadata reads, not large generation probes.

Output allowance follows the expected batch translation length plus reasoning/format reserves. Input is bounded by context minus output and margin. Generic token estimates include all prompt/context/schema content and are conservatively calibrated using reported usage; exact tokenization is not standardized across these interfaces. Automatic batches start at no more than eight entries and grow after successful batches. The default automatic batch ceiling is 100 and is adjustable.

Software protection caps default to 1000000 input and 65536 output tokens, with engineering ceilings of 4000000 and 1000000 respectively. These are software controls, not model capability claims. Locked input values are preserved while the effective request input cap reflects the actual window; excessive locked output values require adjustment.

### LM Studio memory settings

For short local translation batches, edit the model defaults in LM Studio: disable **Automatic Optimize Based on Hardware**, set **Context Length** to **8192** and **Max Concurrent Predictions** to **1**, then reload. Save each quantized model file separately. Context caches and concurrency consume memory beyond model weights; request budgets and model-load context are different settings.

## Reasoning controls

Reasoning controls use protocol-specific parameters:

| Endpoint | Mapping |
| --- | --- |
| DeepSeek | `thinking.type` and `reasoning_effort` |
| OpenAI Chat Completions | `reasoning_effort`; available levels depend on the model |
| OpenRouter | `reasoning` with model capabilities from the models endpoint when available |

**Provider default** sends no additional reasoning controls. Unknown endpoints require an explicit protocol selection. Model capabilities can be incomplete; verify unsupported or manually configured levels in the model's documentation. Native Claude and Gemini APIs require their own transports; compatible gateways follow gateway rules.

For ordinary UI strings, try disabled or low reasoning first. Use higher effort selectively for difficult context. Higher effort usually adds latency and output usage; it does not guarantee a better translation. The economy action reduces reasoning and disables the additional review pass. Existing valid initial translations are retained when review is disabled.

Prompts keep stable rules/background prefixes and use compact JSON without empty fields or opaque hash keys. Cache availability is controlled by the provider. Batch results are applied after complete JSON parsing and validation, so display timing differs from a streaming chat interface.

## Cost and usage totals

Prices and task budgets support five decimal places. Use one currency consistently for uncached input, cached input, output and budget. Leave cached input price empty to use the ordinary input price conservatively. Estimates are based on configured prices; the provider's bill is authoritative. A zero task budget disables the cost limit.

Zero or unset prices contribute zero to the estimate; this does not imply that the provider is free. Enable a cost budget only after setting input and output prices. The budget reserves an allowance for requests in flight.

### Project history and current-run totals

**Request usage & task history** shows complete-project total tokens, input/output tokens and total estimated cost, plus current-run tokens and cost. The table displays the latest 100 records; totals include translation, review, terminology extraction, retries and estimated requests.

Cached input and reasoning tokens are already included in input or output and are not added twice. Cost sums each request's stored amount, without repricing history when the model or prices change. Use one currency throughout. Estimated request counts indicate missing API usage; consult your provider for final billing.

`UELocalizationExtractor.exe --ai-usage "D:/Localization/AIProject"` returns the same totals as JSON without changing the project's task state.

## Pause and resume

Jobs save completed batches in SQLite. Pause cancels in-flight work and preserves committed results. Source/rule/term/model changes require a new task; batch sizes, output limits, retry counts and monetary budgets may be changed before resuming.

Translation acceptance, bulk glossary changes, imports, undo and exports run in the background with visible status and elapsed time. Bulk acceptance also shows checked entry counts; entries requiring review remain available for inspection. Project editing resumes after the current operation finishes, and closing the window waits for it to finish saving.

Truncated batches split automatically. If a single entry still truncates, the task pauses with its identity and output limit; increase the limit within the model's supported range, save and continue. Network timeouts or cancellation may occur after the provider has started billing; logs mark uncertain outcomes.

## Export and project storage

Complete export requires final states for all entries; draft exports retain source text for unresolved entries and are labeled as drafts.

Exports include verified Locres, bilingual CSV, glossary Markdown/JSON and reports. Source identities and hashes are preserved. The text workbench can send selected or filtered entries into an AI project and apply accepted translations back as one undoable change, provided its source revision still matches.

Keep the project directory together, including `project.db`, SQLite journal files, `runs/`, `requests/`, `versions/` and `exports/`. Close active jobs before copying the directory.
