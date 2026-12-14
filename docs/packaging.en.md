# Patch packaging and maintenance

[简体中文](packaging.zh-CN.md) · [Documentation](index.en.md)

## Choose an output format

| Format | Output | Requirement |
| --- | --- | --- |
| Single PAK | One `.pak` | The target supports standalone PAK patches |
| IoStore | Matching `.pak`, `.utoc` and `.ucas` | Follow the target's IoStore loading rules |

For an IoStore-based target, prefer the complete triple matching its container workflow. Even a Locres/runtime-font patch may need companion UTOC and UCAS files for the PAK to mount. Do not omit them just because the text lives inside the PAK. Names, engine version, culture path and installation location must also match the target.

## Build from source files

1. Open Patch packaging and select a translated Locres, replaced runtime fonts, additional resources, or a combination. At least one input category is required.
2. Select the font replacement output or its `files` folder. An original workspace containing `fonts.json` must go through font replacement first.
3. Preserve `SampleProject/Content/...` or the original plugin hierarchy for additional resources, including UEXP, UBULK and other companions.
4. Set the project root, culture directory and target Locres filename. The default destination is `Project/Content/Localization/Game/en/Game.locres`.
5. Choose a new output directory, package format and engine version. Patch names use letters, numbers, underscores or hyphens and end in `_P`.
6. Preview the contents, then build. Output contains `files`, `mod`, `patch.json` and `INSTALL.txt`. Install all matching files inside `mod`.

Font paths that already include a project root remain unchanged; the project-root field controls the translation destination. Paths starting at `Content` need the original root. Set the translation project explicitly when fonts only use Engine paths or contain several project roots.

## Maintain separate components

This optional layout uses a separate packaging operation for each component; it is not an automatic split-package feature:

| Component | Source files | Rebuild when |
| --- | --- | --- |
| Offline fonts | Font assets, atlases and companion data | Coverage, size or atlas layout changes |
| Images | Replacement Texture2D assets | Image content changes |
| Blueprints and interface assets | Changed assets and companion files | Properties or fixed display text change |
| Translation and runtime fonts | Locres and UFONT | Translations or runtime glyph data change |

Using IoStore for all four components produces four triples, or twelve installation files. Routine Locres edits only require rebuilding the translation component and replacing all three of its files. New offline glyphs, image lettering or fixed blueprint text still require changes to their respective components.

Assign each resource to one component before splitting. Keep categorized sources and build settings so future outputs come from those sources rather than repeated conversions of old patches.

## Install, update and roll back

Close the target application and back up its current patch set. Use `Content/Paks` or the MOD directory specified by the target. The generated instructions mention `~mods`, a common location that is not universal.

Replace each matching set together and remove conflicting combined patches. Retain base content, `global` and original partitions. Never mix PAK, UTOC and UCAS files from different builds.

Restart and inspect the actual display and resource loading. For missing glyphs, unchanged text or loading errors, see [troubleshooting](troubleshooting.en.md). To roll back, remove the new set and restore a complete previous set.

## What to keep

Retain editable sources, original snapshots, image/font workspaces, build settings, the current installation set and one usable rollback set. Keep AI databases with their associated directories. Once these are intact, remove duplicate exports, obsolete candidates and temporary build directories.

[CLI packaging settings](cli.en.md#patch-packaging) · [Dependencies and overrides](concepts.en.md)
