# UELocalizationExtractor integration
Vendored retoc 0.1.5 code with UE5.8 support and the integration changes listed below. This modified source is not an unmodified upstream release.
- repak pinned local source from Cargo.lock git commit 71d0664.
- oozextract 0.5.7 MIT: built-in Oodle decompression; no runtime download.
- stdin AES input, fallback key for GUID-tagged containers.
- PAK inspection and extraction, entry encryption discovery.
- PAK v12 recognition and UTF-8 directory writing; unknown footer versions remain rejected.
- Additional standard PAK directory/trailer versions, frozen and nonencoded indexes, bounded flat directory parsing and AES-CTR reading.
- Additional IoStore header versions, block IVs and encrypted TOC sections; deletion patches requiring base merging report their dependency.
- encrypted primary index SHA1 validation and bounded index range.
- output path validation, explicit nonzero partial-conversion failure, machine-readable progress.
- IoStore conversion runs with --no-compres-shaders (no Oodle compression DLL required).
Original sources and licenses retained. Backend is an internal payload; public CLI is UELocalizationExtractor.
- Workbench UCAS partition reader: fixed-size virtual offsets map to main and _sN files.
- Encrypted directory bounds validation and fatal ContainerHeader parse errors.

## Asset and font workflows
- Added batch FString preflight/rebuild: supported Zen export maps and unversioned-property Legacy uasset/uexp layouts, offset/size reconstruction, source checks and reverse reconstruction.
- Added verified ordinary PAK writing through repak.
- Added Zen patch writing with original package IDs, dependencies, payload companions, and readback verification; unsupported container redirect/optional/soft metadata is rejected.
- Frontend and C# support sibling font workspaces, SFNT/OTF and length-wrapped UE UFONT, batch font replacement and PAK creation.
- Combined locres/font MOD sets use a verified companion PAK with version-matched IoStore metadata. Unpacking a set without asset packages or a ScriptObjects chunk skips the optional script-object export; asset-bearing sets retain dependency validation.
