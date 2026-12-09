# UELocalizationExtractor

[简体中文](README.md) · [English guide](docs/guide.en.md) · [中文说明](docs/guide.zh-CN.md)

Windows Unreal Engine localization tooling maintained by **Bistarso Localization Team**. Version **1.9.1** continues the requested 1.9 product line while retaining the previous experimental 1.10 functionality.

## Automatic extraction to patch

1. Unpack PAK/IoStore containers after AES detection.
2. On **Batch translation**, select resources and a worksheet output folder, then choose **Extract all text candidates**.
3. Paths, FString offsets, source text, storage types and source SHA256 are generated automatically in Game.fixed-text.csv. Fill only the translation column.
4. Preflight the translated CSV, then rebuild and package in bulk. Original copies are retained.

Keyed resource/config/native text remains in separate locres outputs. Unkeyed FText and ordinary FString candidates go to CSV. Ordinary strings may be identifiers and require review. Runtime-generated text, image text and unknown formats are not guaranteed to be discoverable by static scanning.

Features include partition-aware PAK/IoStore unpacking, visible AES candidates and validation, bilingual UI with a built-in guide, independent font workspaces preserving UFONT paths/names, uniform replacement fonts, verified packaging, and GUI/CLI in one EXE. WebView2 is a system GUI dependency; embedded payloads are cached locally.

Build on Windows x64 with VS2022 C++, .NET 9, Node 22, stable Rust and Python 3:

~~~powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/build.ps1
~~~

ICU release libraries are fetched using pinned SHA256 values. Cargo and npm lockfiles are retained. Release output: release/1.9.1/UELocalizationExtractor.exe. Generated files are ignored by Git.

Format-specific limits apply: inspected Zen exports and unversioned-property Legacy uasset/uexp are supported; tagged properties, bulk/cell payloads and customized container metadata may require an adapter. PAK output is V11. TTC collections need conversion to a single font face. No automatic game deployment.

## Licensing

The extraction core derives from [VD42/UE4TextExtractor](https://github.com/VD42/UE4TextExtractor) and retains its [MIT NON-AI License](LICENSE). This includes AI-training use restrictions and is **not standard MIT or an OSI-approved open-source license**. This project is accurately described as source-available. Dependency notices are in [THIRD_PARTY.md](THIRD_PARTY.md).

The local AES scanner is an independently implemented x64 instruction-structure scanner; unlicensed AESDumpster source/signature data is excluded from the published tree. Website links remain available. No game assets, real keys, private translations or personal work records are included.

Bistarso Localization Team · QQ 1080203709 · https://space.bilibili.com/261836236

GitHub publishing after login: python tools/publish_github.py (public repository named UELocalizationExtractor under the authenticated account; no force push).

Offline builds may set UELE_DEPENDENCY_CACHE to a folder containing the pinned ICU .lib files; SHA256 is still verified.
