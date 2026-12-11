# Structured asset text and dynamic menus

Open **Batch translation and packaging → Text extraction mode**.

Use **Structured assets (DataTables / Blueprints)** for legacy packages supported by UAssetAPI. Choose the engine version, an optional asset-path substring and a new extraction directory. Keep the `Game/Content/...` hierarchy. Sample Project uses `UE4_25`; `LocalizationFramework/Scenes/` selects story tables.

Edit `translation` in `Game.structured.csv`, retaining all other columns. The worksheet includes stable keys, table/row/field paths, speaker context and package-companion hashes. It can be imported into the existing AI translation workflow. Punctuation-only dialogue is retained. `Game.structured-review.csv` contains review and control fields; control rows are protected. Classification is a heuristic and still needs contextual review.

Preflight, then build into a new folder. Outputs contain rebuilt assets, originals, the submitted CSV, a report and optional Pak/IoStore packaging. Rebuilt exports and imports are parsed again and checked. Source and companion mutations invalidate the extracted worksheet.

**Dynamic menu display mapping** can discover labels and compatible widgets automatically. Select the root, engine and output folder; leave the target filter empty and choose Discover menu text and widgets. Review the candidate CSV and select targets before building. Static widget literals may include non-display strings; runtime-composed, saved and network text can be absent. Discovery does not prove each label reaches each conversion site.

The fixed 64-label implementation guard is removed. Balanced SelectString/BooleanOR expressions keep nesting approximately logarithmic. Preflight checks actual generated code size (1 MiB per site, 4 MiB per asset); split labels by widget scope if exceeded. These are tool budgets, not Unreal limits. Runtime comparison cost still grows. Pure variable, property and struct-member Conv_StringToText reads are supported; complex expressions and unsupported offset forms need adapters.

Validated against UE4.25 assets. Unversioned assets needing mapping files, original Zen packages and game-specific serialization may need adapters. Fonts, textures and runtime layout/load acceptance remain separate steps. Avoid overlapping assets across separately built patches.


2.0.8 recognizes all four title/body struct-member reads in UI_StructReader. Reads from previously evaluated row variables are cloned; calls inside a struct expression remain excluded.
