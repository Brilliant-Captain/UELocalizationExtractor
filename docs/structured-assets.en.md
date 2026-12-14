# Structured asset text and display mappings

[简体中文](structured-assets.zh-CN.md) · [Documentation](index.en.md)

Open Batch translation and packaging → Processing mode.

Choose an extracted asset root, engine version and new output directory. Preserve the `Project/Content/...` hierarchy. Optional path filters such as `Tables/` or `Widgets/` narrow the scan.

Edit only translation in the structured CSV, retaining source text, structural locators and companion hashes. Review candidates and control fields are separated. Punctuation text is preserved. AI translation exports retain the original columns.

Dynamic display discovery lists label candidates and compatible targets. Review candidates, select targets and preflight before building. Existing source/translation CSVs are also supported. Matching is case-sensitive; blank translations are skipped and unmatched text is retained.

Pure variable, property and struct-member reads are supported. Calls and unsupported offset forms need dedicated adapters. Runtime-composed, saved or network-provided text may be absent from static discovery.

Grouped expressions limit nesting growth. Generated-code budgets are 1 MiB per display site and 4 MiB per asset; split labels by target scope when needed.

Outputs contain rebuilt resources, original backups, input worksheets and verification reports. Resources are parsed again and companion hashes are checked. Packaging readback does not establish display compatibility in every runtime environment.


## Parsing coverage

Reading a package header does not prove that its properties and Blueprint bytecode were parsed. Raw exports produce a visible coverage warning. The report lists affected assets, reasons, export counts and sample names under `unsupportedAssets`; `fullyParsedAssets` excludes packages containing raw exports. Unversioned properties generally require matching schema mappings. Zero rows do not prove that an asset has no text.

Use **Extract all text candidates** to collect ordinary dropdown strings in `Game.fixed-text.csv`. These strings have no localization identity and are not included in Locres. They may also be used by comparisons, defaults or network parameters. Runtime enum names, class names and text baked into images need separate handling; a matching Locres phrase does not prove that every display uses that entry.

[Packaging and component maintenance](packaging.en.md) · [Troubleshooting](troubleshooting.en.md)
