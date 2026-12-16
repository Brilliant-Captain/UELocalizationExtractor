# Text editing and formats

[简体中文](text.zh-CN.md) · [Documentation](index.en.md)

## Open and edit

Text workbench opens Locres and supported Uasset / Umap layouts. Keep companion UEXP files beside their headers. Search, use regular expressions or inverse filters, select row ranges and replace text in batches. Apply edits, then save a separate result. Twenty undo/redo steps are available. Partially parsed assets are limited to viewing and export.

Pages default to 150 rows, adjustable from 1 to 5000 with page navigation. Ranges such as `1-20,25,30-40` select across pages. Locres supports adding/removing entries; asset editing preserves resource structure.

Drop Locres, Uasset or Umap files to open them directly. Other path fields accept the appropriate files or directories. Prefer new, separate output locations.

## Import, export and empty translations

| Format | Purpose | Notes |
| --- | --- | --- |
| CSV | Spreadsheet editing and round trips | Workbench columns include `id,namespace,key,source,translation,source_hash` |
| Plain TXT | Editing while retaining row order | Locres synthesis requires a reference with matching count and order |
| Named TXT | Matching text by identity | Uses `[~NAMES-INCLUDED~]` and name fields |
| JSON | Metadata and exact text | Retains version, namespaces, keys, hashes and original line breaks |

### Import all text

Open the original Locres / Uasset / Umap, then choose **Import all text**, or drop CSV, TXT or JSON onto that button or the text workbench.

- Legacy `key,source,Translation` CSV needs no namespace column. Entries match by name and source, including `Namespace::Key`; empty translations are skipped.
- Standard CSV supports `namespace,key,source,translation`. Asset entries with duplicate keys can use the exported `id`. Empty translations clear the corresponding text.
- Plain TXT must match the full document's entry count and original order, independently of sorting, filtering and pagination.
- Named TXT starts with `[~NAMES-INCLUDED~]` and matches by name, allowing reordered rows. `<cf>`, `<cr>` and `<lf>` encode line breaks.
- Workbench JSON imports `text` by identity and retains the current document's namespaces, keys and hashes.

The application previews the change count before applying, with undo available. Ambiguous names, source mismatches, duplicate entries or changes to read-only fields leave the whole import unapplied. Use **Save as** afterwards. Disambiguate repeated keys with a namespace, full name or exported ID.

### Export all

Export all includes the complete document and current edits, independent of pagination or filters. TXT represents newlines with `<cf>`, `<cr>` and `<lf>`; prefer JSON when those markers are literal text.

### Empty translations

Legacy CSV without namespaces skips empty translations by default. Standard workbench CSV, TXT and JSON apply empty text. Batch offset worksheets skip empty translations, while AI projects distinguish pending entries from intentional blanks. Follow the semantics of the selected workflow.

## Merge, overwrite and update versions

Use the current document as the identity baseline, select previous translations and preview the operation. Options include appending unique entries, replacing differing text, copying old text together with source hashes, and reusing translations by identity/hash.

Overwrite translation file compares identity-related and source hashes by default. When Locres versions differ, the interface can compare source hashes only. Normally preserve source hashes while editing translations; rehash everything only when matching against the current text is explicitly intended.

Keep only actual differences retains rows changed by the latest overwrite, excluding earlier manual edits or appends. A no-change overwrite leaves the document intact. Undo restores the cleanup.

Filter lists accept Locres, JSON and CSV and remove exact name/current-text matches. A limit of 0 selects all matches; positive limits cap the deletion count. Preview before applying.

## Translation formats

### CSV to PO and context normalization

Use localization worksheets containing Unreal keys. Headerless columns are Key, SourceString and TranslationString. Headers also recognize common Context/Source/Target names and a Namespace column.

By default, bare keys become `,Key` and `Namespace::Key` becomes `Namespace,Key`; existing comma contexts stay unchanged. Disable normalization to preserve contexts. Normalizing an existing PO retains comments, plural forms, translations, BOM and line-ending style.

Outputs are separate files. Identical duplicate CSV entries are merged; conflicting identities are reported. CSV defaults to UTF-8 with a GB18030 option; PO uses UTF-8. Input size is limited to 256 MiB and CSV to one million entries.

### TXT / JSON to Locres

Plain TXT requires a reference Locres with the same count and order. Named TXT matches names. JSON exported from Text workbench can supply metadata directly; a selected reference takes precedence for identities and hashes. Named TXT / JSON emit only the supplied entries.

### Reuse CSV translations

Select old and new CSVs and a new output directory. The default matches keys exactly and copies old `source` into new `Translation`; the old `Translation` column can be selected instead. The last duplicate old key wins, unmatched rows keep their values, and optional blank filling runs after overwrite. Other new-file columns are preserved in a separate UTF-8 BOM CSV.

Offset worksheets belong to the batch rebuilding workflow, not identity-based PO conversion. Format conversion does not translate text.

[AI translation](ai-translation.en.md) · [Patch packaging](packaging.en.md) · [CLI](cli.en.md)
