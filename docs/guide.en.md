# User guide (English)

Download the win-x64 runtime ZIP from [Releases](https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/latest), extract all files, and run the EXE or 启动.cmd. Source code archives need a build or, from 1.9.2, the launcher's verified runtime download.

Select **Interface language** in the sidebar to switch Chinese/English immediately. The preference persists. Source strings, keys and paths remain unchanged. **User guide** is also bilingual.

On **Batch translation**, select an unpacked resource root and a new worksheet folder, then **Extract all text candidates**. The generated Game.fixed-text.csv contains asset paths, FString offsets, original text, blank translations, storage categories and source SHA256. It is automatically selected for the rebuild step. Fill translation only, review ordinary strings, preflight and build.

Keyed resources, configuration and native text stay in separate locres outputs. Native scanning covers binaries in the input; use the resource extraction page for an additional game executable. Reports identify budgets and unsupported structures. Detection is based on supported static formats, not an assurance that all runtime/image text has been located.

Choose PAK, IoStore or project-only output. Source text, positions, placeholders and hashes are checked again. Originals are backed up, outputs are independent and partial work is not committed after failure/cancellation.

Unpacking creates a sibling <output>.fonts directory. Originals preserve every .ufont path and name. Load this project, choose one TTF/OTF/UFONT, and generate replacements under a new files/ tree, optionally with Fonts_P.pak. SFNT/OTF and the supported UFONT length envelope are recognized; TTC collections need a single-face conversion.

CLI: --project batchExtract SETTINGS.json, where input and output identify resources and a new output folder. Use batchInspect/batchBuild after translation. A direct core scan can request --all-strings; without it the existing conservative mode remains.

## Translation formats

The separate **Translation formats** page includes CSV / PO conversion. Python and Translate Toolkit are not required.

1. Choose **CSV to PO** and open a CSV exported by UnrealLocres. Headerless CSV uses three columns: Key, SourceString, TranslationString. Named headers are detected automatically, including Context/Source/Target aliases and an optional separate Namespace column.
2. By default, bare keys become ,Key and Namespace::Key becomes Namespace,Key. Existing comma contexts stay intact. Clear the normalization option to retain the original contexts.
3. Leave output blank to save beside the input using an unused filename, or choose a new .po path. Output is UTF-8 without BOM; quoted CSV, multiline text, Unicode and empty translations are supported.
4. Choose **Normalize PO contexts** for an existing PO. Only active msgctxt values are adjusted; the original BOM, line endings, comments, plurals and translations are preserved. Output defaults to .normalized.po.

The result shows entry, normalization, translation, duplicate and empty-source counts, with an option to open the output folder. Exact duplicate CSV entries are merged. Conflicting content under one Key or identities colliding after PO normalization produce an error. Invalid data or encoding leaves no partial output. Inputs are limited to 256 MiB and CSV to one million entries.

This page handles localization tables with Unreal keys. Continue using the batch page for offset worksheets. Conversion does not translate text automatically or generate locres directly.

The same module is available from the CLI:

~~~powershell
.\UELocalizationExtractor.exe --translation-format settings.json
~~~

Example settings.json:

~~~json
{
  "mode": "csvToPo",
  "input": "C:/Localization/Game.csv",
  "output": "",
  "header": "auto",
  "normalize": true
}
~~~

mode accepts csvToPo or normalizePo; header accepts auto, present or absent. Results are returned as JSON. Ctrl+C cancels the operation.

CSV input defaults to UTF-8. Choose GB18030 for legacy Chinese CSV, or set csvEncoding to "gb18030" in CLI settings. PO normalization uses UTF-8 and converted output is always UTF-8.

## Translation and font MOD packaging

The separate **Patch packaging** page combines a translated locres with batch-replaced fonts.

1. After font replacement, click **Use for patch packaging**, or choose its output folder (or the files subfolder) on the new page.
2. Select the translated locres and a new, separate output folder.
3. The game root is detected from font paths, excluding Engine. If several roots exist, or only Engine fonts exist, enter the original game root. For complete font hierarchies, this determines the translation path; existing font paths remain intact.
4. The default translation destination is **GameRoot/Content/Localization/Game/en/Game.locres**. The input can have a different filename. Adjust the language folder and output filename to match the original game.
5. Choose **Single PAK** or **IoStore package set**. IoStore requires the game's engine version. Preview the hierarchy and font list, then build.

The output contains files (the combined hierarchy), mod (installable patch files), patch.json (paths and SHA256 hashes), and INSTALL.txt. Single PAK produces one patch PAK. IoStore produces matching PAK, UTOC and UCAS files: loose locres and ufont files are stored in the companion PAK, and the IoStore container carries version-matched container metadata. Copy all patch files from mod together into the game's Content/Paks/~mods. Loading depends on the game's MOD support and matching paths, language and version.

Original translations and fonts remain intact. Each build repeats preflight and verifies copies and package readback. Failures or cancellation remove the staging workspace. Original fonts.json workspaces must undergo font replacement first.

CLI: --project modInspect settings.json for preflight; --project modBuild settings.json to build.

~~~json
{
  "fonts": "D:/Localization/FontOutput",
  "locres": "D:/Localization/translated.locres",
  "output": "D:/Localization/MyMod",
  "package": "pak",
  "version": "",
  "name": "LocalizationFonts_P",
  "gameRoot": "",
  "culture": "en",
  "locresName": "Game.locres"
}
~~~

For IoStore, use package iostore and the game's version, such as UE5_3. Patch names use letters, digits, underscores or hyphens and end in _P. UE4_25/UE4_26 use the compatible older PAK index format.

If the replacement files folder starts directly with Content, enter the original game root. It is prepended to Content; the wrapper folder name files is never guessed as the game name.


## Text workbench (1.9.5)

Open `.locres`, `.uasset` or `.umap`, keeping companion `.uexp` files beside assets. Filter on the left, select in the paged table and edit in the inspector. Apply the edit (Ctrl+Enter), then Save as. Originals are preserved; asset sidecars are included and saved results are read back for verification. Partially parsed assets are view/export only.

Includes case-sensitive and regex/inverted search, row-number selection, batch replace, 20-step undo/redo and Locres entry creation/deletion. CSV uses `id,namespace,key,source,translation,source_hash`; import validates identity and original text. Empty translations clear text. AI projects, provider settings and request previews are available in the separate AI Translation page.

Merge tools append missing entries, replace differing text or sync hashes conditionally. Namespace hashes apply to the whole namespace. Cross-version merges regenerate identity hashes for the target version. Normal translation edits retain source hashes; recalculate all hashes only when source matching is intentionally changed.

Send saved Locres files to Patch packaging. For text-only patches leave fonts empty and enter the game root. CSV-to-PO remains in Translation formats.

Asset compatibility follows the integrated UE4LocalizationsTool parser. Newer UE5 versions and custom game layouts may fail to load. Supported resources are saved separately and verified by reading back.


## Text workbench: export, paging and file drop (1.9.6)

- Choose CSV, TXT (text only), TXT (with names) or JSON, then Export all. The whole document is exported with current edits, independently of filters and the visible page.
- TXT follows the upstream line format. Named TXT starts with `[~NAMES-INCLUDED~]` and uses `name=text`. Newlines become `<cf>` (CRLF), `<cr>` (CR) or `<lf>` (LF). Use JSON to distinguish literal markers and preserve exact text, original line breaks, identities and all hashes.
- Pages default to 150 rows. Enter a page and click Go / press Enter. Set Rows per page (1–5000) and click Apply / press Enter. Changing the filter or row count returns to the first page; opening another document keeps the selected row count.
- Drop a single `.locres`, `.uasset` or `.umap` anywhere in the application to open Text workbench. Unsaved and unapplied edits require confirmation; loading failures preserve the current document. Keep companion Uexp files beside assets.


## Range deletion, Locres synthesis and path dropping (1.9.7)

Enter a range such as `1-20,25,30-40`, select the rows and use Delete selected rows beside the range field. Selection spans pages; confirmation shows the actual count and deletion can be undone. Entry deletion applies to Locres; asset editing preserves the resource structure.

Translation formats → TXT / JSON to Locres saves a new file and verifies it by reading back. Plain TXT must match reference row count and order. Named TXT matches reference names. TXT uses the upstream `<cf>/<cr>/<lf>` markers; use JSON when literal markers must be preserved exactly. JSON exported from Text workbench can restore its version, identities and hashes directly. With a reference, reference identities/hashes are retained. Named TXT / JSON emit only supplied entries, retaining deletions; plain TXT needs the corresponding reference after deleting rows.

Drop a file or folder onto any browseable path field. Folder fields accept folders or a file's parent. File fields accept matching files or a folder with exactly one match. Batch/font/MOD outputs generate new subdirectories; output-file fields suggest filenames when given folders. Text resources dropped outside fields open the editor; other paths use the current page's primary input.

About and licenses includes clickable source-repository and Discord links.


## Translation overwrite, cleanup and CSV reuse (1.9.8)

Text workbench retains the existing text-only overwrite and adds an option to copy the old source hash with changed text. Namespace/key hashes stay current. Translation reuse matches exact identities and all three hashes by default; source-hash-only matching supports cross-version Locres reuse.

Difference cleanup retains only text changed by the last effective overwrite, excluding earlier manual edits/additions. It can run with the overwrite or afterwards. No-match overwrites never empty a document. Undo/redo restores both rows and difference tracking.

Filter lists accept Locres, JSON or CSV. Delete only exact identity/text matches in document order; 0 means all matches and positive limits cap deletions. CSV can use namespace/key/text or combined Namespace::Key; auto text selection prefers text, source, then Translation. Preview before applying; document changes invalidate previews.

Translation formats → Reuse CSV translations follows the original standalone tool: exact key matches copy old source into new Translation. An optional old Translation source column is also available. Duplicate old keys use the last value; unmatched rows stay unchanged. Optional blank fill runs afterwards using the new source. Other columns and all rows are retained, common encodings/delimiters detected, and a new UTF-8 BOM CSV is saved without overwriting inputs.


## AI translation

Use the separate AI Translation workspace for source Locres, game background, rules, terminology, previous translations and model requests. See the [AI translation guide](ai-translation.en.md) for setup, bulk actions, request limits, reasoning controls and exports.
