<h1 align="center">UELocalizationExtractor</h1>

<p align="center">
  <a href="README.md">简体中文</a> ·
  <a href="docs/guide.en.md">User guide</a> ·
  <a href="https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/latest">Download for Windows</a> ·
  <a href="https://discord.gg/2cWbAahVsn">Discord</a>
</p>

<p align="center">
  Windows x64 tooling for Unreal Engine unpacking, localization extraction, AI translation, batch rebuilding and font replacement.<br />
  Maintained by <strong>Bistarso Localization Team</strong>.
</p>

<!-- badges:start -->
<p align="center">
  <a href="https://github.com/Brilliant-Captain/UELocalizationExtractor/releases"><img alt="Total release downloads" src="https://img.shields.io/github/downloads/Brilliant-Captain/UELocalizationExtractor/total?style=plastic" /></a>
  <a href="https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/Brilliant-Captain/UELocalizationExtractor?style=plastic&amp;color=orange" /></a>
  <a href="https://github.com/Brilliant-Captain/UELocalizationExtractor/stargazers"><img alt="GitHub Stars" src="https://img.shields.io/github/stars/Brilliant-Captain/UELocalizationExtractor?style=plastic" /></a>
  <a href="https://github.com/Brilliant-Captain/UELocalizationExtractor/actions/workflows/build.yml"><img alt="Windows build status" src="https://img.shields.io/github/actions/workflow/status/Brilliant-Captain/UELocalizationExtractor/build.yml?branch=main&amp;style=plastic&amp;label=build" /></a>
  <a href="LICENSE"><img alt="License: MIT NON-AI" src="https://img.shields.io/badge/license-MIT_NON--AI-yellow?style=plastic" /></a>
  <a href="https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/latest"><img alt="Platform: Windows x64" src="https://img.shields.io/badge/platform-Windows_x64-0078D4?style=plastic" /></a>
</p>
<!-- badges:end -->

## Download and run

1. Open [Releases](https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/latest) and download **UELocalizationExtractor-VERSION-win-x64.zip**.
2. Extract the entire ZIP into a folder.
3. Double-click **UELocalizationExtractor.exe** or **启动.cmd**.

The runtime package includes the application. Python, Rust, Node and the .NET SDK are not required. The GUI needs [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).

GitHub's automatically generated **Source code (zip/tar.gz)** files contain development sources, without a compiled EXE. Starting with 1.9.2, the source archive's launcher can download and verify the matching official runtime. This requires internet access the first time. For offline use, download the win-x64 runtime package.

## Workflow

1. **Game unpacking:** select PAK or IoStore containers and detect AES requirements. Fonts are collected into a sibling .fonts workspace.
2. **Batch translation → Extract all text candidates:** generate CSV worksheets with paths, offsets, source text and file hashes.
3. **Translate:** fill the CSV translation column and preserve other fields, or open source Locres in **AI Translation** with game context, rules, a glossary and an optional previous translation.
4. **Preflight and generate:** rebuild assets into an independent project and package as PAK or IoStore.

Keyed resource, configuration and native text remain in separate locres outputs. Unkeyed FText and ordinary FString candidates go to CSV. Review ordinary strings before translating: some are internal identifiers.

The single executable supports GUI/CLI, cancellation, source backups, visible AES candidates, bilingual UI and font replacement preserving paths and filenames. Static scanning does not guarantee discovery of runtime-generated text, images or unknown layouts. Ordinary-candidate limits are 20,000 per file and 1,000,000 overall; limits are reported explicitly.

Text workbench: edit Locres / Uasset / Umap, find and replace, undo/redo, merge entries and manage hashes. Saved results are verified by reading back and can be sent to patch packaging. Asset compatibility follows the integrated parser; newer or custom layouts may be unsupported.

## AI translation

Local projects keep source strings, rules, terminology, candidates and resumable jobs together. Providers, model selections, credentials and request limits are application settings shared across projects. The workspace includes bulk actions, explicit intentional blanks, reasoning adapters, cache usage, request logs and verified exports.

Online translation uses your configured API and its billing. Existing local OpenAI-compatible services are supported. Native provider protocols and reasoning capabilities vary by endpoint and model.

## Documentation

- Image localization: discover and preview Texture2D assets, export PNGs, and rebuild edited images without Unreal Editor. See the [image guide](docs/images.en.md).

- [User guide](docs/guide.en.md) / [中文使用说明](docs/guide.zh-CN.md)
- [AI translation guide](docs/ai-translation.en.md) / [AI 翻译说明](docs/ai-translation.zh-CN.md)
- [Changelog](docs/CHANGELOG.md)
- [Build from source](docs/build.md)
- [Contributing](CONTRIBUTING.md)
- [License scope](docs/LICENSE-NOTES.md) / [Third-party components](THIRD_PARTY.md)

The inherited [MIT NON-AI License](LICENSE) includes AI-training restrictions. It is not standard MIT or an OSI-approved license. Dependencies retain their own licenses.

Bistarso Localization Team · QQ 1080203709 · https://space.bilibili.com/261836236

Translation formats: a separate page converts UnrealLocres CSV to PO and normalizes Unreal PO contexts, without Python. See the [guide](docs/guide.en.md#translation-formats).

- Separate MOD packaging page combines translated locres and replaced fonts with automatic game paths, as single PAK or IoStore.

[Structured assets and dynamic menus](docs/structured-assets.en.md)

Offline font rendering and rebuilding are built in, without an Unreal Engine installation. See the [offline font guide](docs/offline-fonts.en.md).
