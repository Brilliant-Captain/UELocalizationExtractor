# User guide (English)

Download the win-x64 runtime ZIP from [Releases](https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/latest), extract all files, and run the EXE or 启动.cmd. Source code archives need a build or, from 1.9.2, the launcher's verified runtime download.

Select **Interface language** in the sidebar to switch Chinese/English immediately. The preference persists. Source strings, keys and paths remain unchanged. **User guide** is also bilingual.

On **Batch translation**, select an unpacked resource root and a new worksheet folder, then **Extract all text candidates**. The generated Game.fixed-text.csv contains asset paths, FString offsets, original text, blank translations, storage categories and source SHA256. It is automatically selected for the rebuild step. Fill translation only, review ordinary strings, preflight and build.

Keyed resources, configuration and native text stay in separate locres outputs. Native scanning covers binaries in the input; use the resource extraction page for an additional game executable. Reports identify budgets and unsupported structures. Detection is based on supported static formats, not an assurance that all runtime/image text has been located.

Choose PAK, IoStore or project-only output. Source text, positions, placeholders and hashes are checked again. Originals are backed up, outputs are independent and partial work is not committed after failure/cancellation.

Unpacking creates a sibling <output>.fonts directory. Originals preserve every .ufont path and name. Load this project, choose one TTF/OTF/UFONT, and generate replacements under a new files/ tree, optionally with Fonts_P.pak. SFNT/OTF and the supported UFONT length envelope are recognized; TTC collections need a single-face conversion.

CLI: --project batchExtract SETTINGS.json, where input and output identify resources and a new output folder. Use batchInspect/batchBuild after translation. A direct core scan can request --all-strings; without it the existing conservative mode remains.
