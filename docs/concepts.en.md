# Formats and dependencies

[简体中文](concepts.zh-CN.md) · [Documentation](index.en.md)

## Containers and assets

| File | Purpose | Handling |
| --- | --- | --- |
| `.pak` | Path index and file contents | May stand alone or accompany an IoStore container |
| `.utoc` | IoStore index | Requires matching UCAS data and all partitions |
| `.ucas` | IoStore data | Keep its UTOC; do not mix files from different builds |
| `.uasset` / `.umap` | Asset or map structure | Keep associated UEXP, UBULK and other companions |
| `.uexp` | Exported object data | Process together with the asset header |
| `.ubulk` / `.uptnl` | Bulk or optional data | May be required by textures and other assets |
| `.locres` | Localization entries | Preserve namespaces, keys and source hashes |
| `.ufont` | Runtime font data | Preserve original paths and filenames |

Container versions describe index layouts; engine versions affect asset serialization. Reading a directory does not imply conversion support for every asset. See [container support](container-support.md).

## Why dependencies matter

A patch may contain only changed assets while those assets still reference objects in base content or other containers. Converting IoStore assets into editable resources may require those referenced objects to reconstruct imports.

Select the complete `Content/Paks` directory, keeping base containers, `global` when present, required patches and partitions. `global` supplies script objects and related metadata; it does not contain all content dependencies. Copying a small patch and `global` into a new directory is not a complete dependency set.

If the result contains unresolved imports or placeholders such as `UnknownPackage`, supply the dependencies and extract again. Successful packaging does not repair unresolved references.

## Localization identity and displayed text

Locres entries are generally matched through namespace, key and source hash. Identical text may have different identities, and an identity may refer to changed source text in another version. Normally preserve source hashes while translating, and compare sources when updating versions.

Unkeyed strings may be stored directly in properties or blueprints and need asset-aware rebuilding. Text drawn into images needs texture editing. Dynamic text can originate from variables, composition, saved data or external inputs; adding a matching Locres string does not automatically redirect those sources.

## Two font workflows

Runtime fonts supply glyph data to the text rendering system. Offline fonts store pre-rendered glyph atlases with coordinates, page references and spacing. Replacing a UFONT does not rebuild offline atlases, and generating an atlas does not change a widget's rendering mode.

Offline coverage depends on the included character set. New characters may require rebuilding; compressed package size does not describe atlas memory usage. See [font workflows](fonts.en.md).

## Paths, overrides and backups

Patch paths must match the originals, for example `SampleProject/Content/Localization/Game/en/Game.locres`. The translation language and loaded culture directory may differ; follow the target application's localization configuration.

Patches containing the same paths override one another according to the application's loading rules. Separating components simplifies maintenance, but avoid redundant path copies. Write each output into a separate directory and retain each IoStore triple as a single version. See [packaging and maintenance](packaging.en.md).
