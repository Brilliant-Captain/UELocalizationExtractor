# UELocalizationExtractor — Windows runtime package

Extract the entire ZIP, then double-click UELocalizationExtractor.exe or 启动.cmd.
Python, Rust, Node and the .NET SDK are not required. GUI requires Microsoft Edge WebView2 Runtime.

- Language: choose Chinese / English in the sidebar.
- Instructions: User guide in the application, or docs/guide.en.md.
- Checksums: SHA256SUMS.txt is available on the release page.
- The application extracts embedded runtime components to its local cache.
- Extraction, editing and packaging run offline. Online AI translation uses the configured provider and its billing; local compatible services follow their deployment requirements. Website links and the first source-archive download need internet.

Official releases: https://github.com/Brilliant-Captain/UELocalizationExtractor/releases
Maintained by Bistarso Localization Team.

Use the separate Translation formats page to convert UnrealLocres CSV to PO or normalize Unreal PO contexts. No Python installation is needed. See docs/guide.en.md for details.

The Patch packaging page combines translated locres and batch-replaced fonts using the original game hierarchy, producing one PAK or an IoStore package set.

The Text workbench edits and merges Locres / Uasset / Umap, with find/replace, undo/redo and hash tools. Save verified results and send them to Patch packaging. AI Translation is available in its own workspace. See the guide for asset compatibility.

1.9.6 adds CSV / two TXT variants / JSON export, editable page numbers and row counts (150 by default), and file dropping into Text workbench.


## AI translation

Open **AI Translation** for source Locres, background, rules, terminology, translation memory and resumable jobs. Model and credential settings persist across projects. See the bundled `docs/ai-translation.en.md`.
