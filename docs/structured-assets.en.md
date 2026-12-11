# Structured asset text and display mappings

Open Batch translation and packaging → Processing mode.

Choose an extracted asset root, engine version and new output directory. Preserve the `Project/Content/...` hierarchy. Optional path filters such as `Tables/` or `Widgets/` narrow the scan.

Edit only translation in the structured CSV, retaining source text, structural locators and companion hashes. Review candidates and control fields are separated. Punctuation text is preserved. AI translation exports retain the original columns.

Dynamic display discovery lists label candidates and compatible targets. Review candidates, select targets and preflight before building. Existing source/translation CSVs are also supported. Matching is case-sensitive; blank translations are skipped and unmatched text is retained.

Pure variable, property and struct-member reads are supported. Calls and unsupported offset forms need dedicated adapters. Runtime-composed, saved or network-provided text may be absent from static discovery.

Grouped expressions limit nesting growth. Generated-code budgets are 1 MiB per display site and 4 MiB per asset; split labels by target scope when needed.

Outputs contain rebuilt resources, original backups, input worksheets and verification reports. Resources are parsed again and companion hashes are checked. Packaging readback does not establish display compatibility in every runtime environment.

External fixture tests use a caller-supplied manifest of resource roles and paths. See the build guide.
