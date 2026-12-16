# User guide

[简体中文](guide.zh-CN.md) · [Documentation](index.en.md)

## 1. Launch and prepare

Download and fully extract the Windows x64 runtime ZIP, then run `UELocalizationExtractor.exe`. The GUI needs WebView2 Runtime; normal extraction, editing and packaging do not require development SDKs. The sidebar switches between Simplified Chinese and English and remembers the selection.

Keep original containers/resources, editable workspaces and package outputs in separate locations. Do not write output into the original container directory. Preserve the project root, `Content` and plugin hierarchy.

## 2. Unpack with dependencies

Select containers or the complete `Content/Paks` directory in Unpacking. IoStore assets need matching UTOC / UCAS files, partitions and referenced base containers. Keep `global` when present. Use the complete directory for assets that depend on several content packages.

Inspect container information, encryption and missing-file messages first. Encrypted content requires the correct key. Unpack into a new directory to obtain editable assets. Fonts are collected into a sibling `<output>.fonts` workspace.

Container reading and asset editing are separate capabilities. For partial parsing, missing dependencies or unknown layouts, read the resource-specific message and see [formats and dependencies](concepts.en.md) and [container support](container-support.md).

## 3. Choose a text workflow

| Available input | Recommended action |
| --- | --- |
| Locres entries | Open in Text workbench, edit directly or send to AI Translation |
| Unpacked assets needing broad discovery | Batch translation → Extract all text candidates |
| Tables and interface properties | Structured asset text mode |
| Text displayed from variables or properties | Dynamic display mapping with selected widgets |
| Text drawn into images | Image localization |

Ordinary string scans may include control values and technical identifiers. Review their purpose before translating; candidates are not automatically visible text.

## 4. Extract and edit worksheets

Extract all text candidates takes an asset root and a new output directory. Typical outputs are:

| Output | Contents |
| --- | --- |
| `Game.locres` and conflict volumes | Resource text with localization identities |
| `Game.config.locres` | Configuration NSLOCTEXT entries |
| `Game.native-all.locres` | Static candidates from supplied executables |
| `Game.fixed-text.csv` | Fixed FText, adjacent FString and ordinary string candidates |
| `Game.locres.report.json` / `extraction.json` | Origins, scope, counts and output inventory |

If executables are outside the resource directory, select an additional executable on the extraction page. Only edit `translation` in offset worksheets. Preserve `asset`, `offset`, `source`, hashes and other locator fields. Empty translations are skipped; this differs from explicitly clearing a Text workbench entry.

Review conflicting sources for the same identity and preserve embedded newlines and placeholders. Ordinary-candidate limits are 20,000 per file and 1,000,000 overall; reaching a limit is recorded in the output information.

See [text editing](text.en.md) for merging, reuse and conversion, or [AI translation](ai-translation.en.md) for models and terminology.

## 5. Rebuild assets

Load the translated CSV into Batch translation. Select the matching mode, engine version and required source containers. Read preflight results before generating a separate workspace.

Output includes original snapshots, rebuilt assets, the submitted worksheet, project metadata and any selected package output. Source changes, mismatched locators and unsupported layouts are reported. Do not apply an old offset worksheet directly to a newer asset version.

For structural worksheets and display mappings, preserve context and target scope as described in [structured assets](structured-assets.en.md).

## 6. Process fonts, images and audio

- Runtime UFONT: open the `.fonts` workspace, choose replacement glyph data and generate a new `files` directory.
- Offline fonts: choose character coverage and atlas layout, then rebuild Font assets and atlases.
- Images: export PNGs, edit them and rebuild replacement assets.
- Audio: scan an unpacked folder or original containers, listen in the library, assign or batch-match WAVs, and build an audio mod.

The two font workflows are independent. See [choosing fonts](fonts.en.md), [offline atlas budgets](offline-fonts.en.md) and [image localization](images.en.md).

[Audio library and replacement](audio.en.md) covers playback formats, rebuilding scope and source-container association.

## 7. Package and maintain

Use Patch packaging to combine translations, runtime fonts and additional resources into a separate installation set. Select PAK or IoStore according to the target's loading behavior. When IoStore is needed, install each matching PAK, UTOC and UCAS together.

Offline fonts, images, audio, blueprint/interface assets, and translation/runtime fonts may be built separately so routine changes affect only the relevant component. Close the target before replacing a complete set, restart to inspect its display, and retain one complete rollback set.

Use Existing MOD on the packaging page for audio output or existing packages; encryption is configured there. For native AES, select the game executable for automatic client-key detection and original-container/GUID validation. See [native encryption](protection.en.md).

Continue with [packaging and maintenance](packaging.en.md), [CLI reference](cli.en.md) or [troubleshooting](troubleshooting.en.md).
