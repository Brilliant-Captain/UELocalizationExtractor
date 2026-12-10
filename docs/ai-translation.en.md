# AI translation

AI Translation creates local projects for source Locres, game background, translation rules, terminology, candidates and resumable jobs. The desktop application sends selected text and context to the provider you configure.

## Setup

1. Open **Model & connection settings** and enter an OpenAI-compatible endpoint, model and API key. Save the settings. These settings persist across projects and application restarts.
2. Create an AI project with a source-language `.locres` and a new project directory. Import or paste the game background and translation rules.
3. Import a glossary and optional previous translations. A translated Locres usually does not contain a separate copy of the source text, so use the original table as the source.
4. Preview a sample prompt and try 20 entries. Inspect candidates before translating the remaining entries.
5. Accept candidates that pass validation, resolve review items and export the result.

Saved keys are shown in the local input field by default and can be hidden temporarily. At rest they are protected for the current Windows user and bound to the provider profile and endpoint. Project exports and request logs exclude authorization headers. Re-enter credentials when moving to a different Windows account or endpoint.

## States and bulk editing

Pending, candidate, accepted, review, failed, intentional blank and keep-source are distinct states. Manual edits and explicit blank/keep actions lock entries. A pending-review state preserves an initial translation while optional AI review is unfinished.

The table checkbox selects the current page. **Select all matching entries** selects the entire filtered result across pages. Bulk blank, keep-source and requeue actions form one undoable change. Switching projects or filters clears the selection, and stale selections are rejected.

Intentional blanks remain empty in exports. Unclassified empty cells in imported CSV are treated as pending. Noise patterns match whole source strings using `*` and `?`; whitelist patterns take priority. Review broad noise filters before exporting.

## Glossaries and translation memory

Terms support concepts, variants, languages, definitions, context, namespace/key scope, part of speech, gender, form, status and notes. Project terms take priority over global terms; specific scopes take priority over general ones. Ambiguities require review.

Import CSV, JSON, Markdown tables or `source=target` text with a preview. JSON retains complete metadata. CSV supports source/target columns and common Crowdin column names. AI-extracted terms start as drafts and completed extraction batches are saved for continuation.

Previous Locres translations match namespace, key and source hash. CSV also checks source text. Locked translations are preserved. **Update source** keeps project settings and carries forward unchanged identities/text/hashes; changed source entries become pending with the previous translation retained as reference.

## Requests, reasoning and cost

Batch size is a configurable ceiling from 1 to 10000. Input/output budgets, remaining entries and truncation recovery can reduce the actual count. Logs show requested/actual counts, the limiting factor, duration, usage and cache hits when the API supplies them.

Prices and task budgets support five decimal places. Use one currency consistently for uncached input, cached input, output and budget. Leave cached input price empty to use the ordinary input price conservatively. Estimates are based on configured prices; the provider's bill is authoritative. A zero task budget disables the cost limit.

Reasoning controls use protocol-specific parameters:

| Endpoint | Mapping |
| --- | --- |
| DeepSeek | `thinking.type` and `reasoning_effort` |
| OpenAI Chat Completions | `reasoning_effort`; available levels depend on the model |
| OpenRouter | `reasoning` with model capabilities from the models endpoint when available |

**Provider default** sends no additional reasoning controls. Unknown endpoints require an explicit protocol selection. Model capabilities can be incomplete; verify unsupported or manually configured levels in the model's documentation. Native Claude and Gemini APIs require their own transports; compatible gateways follow gateway rules.

For ordinary UI strings, try disabled or low reasoning first. Use higher effort selectively for difficult context. Higher effort usually adds latency and output usage; it does not guarantee a better translation. The economy action reduces reasoning and disables the additional review pass. Existing valid initial translations are retained when review is disabled.

Prompts keep stable rules/background prefixes and use compact JSON without empty fields or opaque hash keys. Cache availability is controlled by the provider. Batch results are applied after complete JSON parsing and validation, so display timing differs from a streaming chat interface.

## Pause, resume and export

Jobs save completed batches in SQLite. Pause cancels in-flight work and preserves committed results. Source/rule/term/model changes require a new task; batch sizes, output limits, retry counts and monetary budgets may be changed before resuming.

Truncated batches split automatically. If a single entry still truncates, the task pauses with its identity and output limit; increase the limit within the model's supported range, save and continue. Network timeouts or cancellation may occur after the provider has started billing; logs mark uncertain outcomes.

Validation checks original tags, placeholders, numbers and line breaks. Semantic accuracy and tone still need review. Complete export requires final states for all entries; draft exports retain source text for unresolved entries and are labeled as drafts.

Exports include verified Locres, bilingual CSV, glossary Markdown/JSON and reports. Source identities and hashes are preserved. The text workbench can send selected or filtered entries into an AI project and apply accepted translations back as one undoable change, provided its source revision still matches.

Keep the project directory together, including `project.db`, SQLite journal files, `runs/`, `requests/`, `versions/` and `exports/`. Close active jobs before copying the directory.
