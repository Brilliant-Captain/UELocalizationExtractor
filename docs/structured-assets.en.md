# Structured asset text and dynamic menus

Open **Batch translation and packaging → Text extraction mode**.

Use **Structured assets (DataTables / Blueprints)** for legacy packages supported by UAssetAPI. Choose the engine version, an optional asset-path substring and a new extraction directory. Keep the `Game/Content/...` hierarchy. Sample Project uses `UE4_25`; `LocalizationFramework/Scenes/` selects story tables.

Edit `translation` in `Game.structured.csv`, retaining all other columns. The worksheet includes stable keys, table/row/field paths, speaker context and package-companion hashes. It can be imported into the existing AI translation workflow. Punctuation-only dialogue is retained. `Game.structured-review.csv` contains review and control fields; control rows are protected. Classification is a heuristic and still needs contextual review.

Preflight, then build into a new folder. Outputs contain rebuilt assets, originals, the submitted CSV, a report and optional Pak/IoStore packaging. Rebuilt exports and imports are parsed again and checked. Source and companion mutations invalidate the extracted worksheet.

**Dynamic menu display mapping** accepts a `source,translation` CSV and requires an asset-path filter plus engine version. Up to 64 exact, case-sensitive labels are mapped at pure `Conv_StringToText` input sites using `SelectString` and `EqualEqual_StrStr`. Internal identifiers remain unchanged. Complex expressions are excluded to avoid duplicating side effects; unsupported offset forms produce an explicit diagnostic.

Validated against UE4.25 assets. Unversioned assets needing mapping files, original Zen packages and game-specific serialization may need adapters. Fonts, textures and runtime layout/load acceptance remain separate steps. Avoid overlapping assets across separately built patches.

