<h1 align="center">UELocalizationExtractor</h1>

<p align="center">
  <a href="README.md">简体中文</a> ·
  <a href="docs/index.en.md">User guide</a> ·
  <a href="https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/latest">Download for Windows</a> ·
  <a href="https://discord.gg/2cWbAahVsn">Discord</a>
</p>

<p align="center">
  A Windows x64 Unreal Engine localization workbench for unpacking, text and AI translation, fonts, images, audio and mod packaging.<br />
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

1. Download `UELocalizationExtractor-VERSION-win-x64.zip` from [Releases](https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/latest).
2. Extract the entire archive and double-click **UELocalizationExtractor.exe**, or use `启动.cmd`.
3. The GUI requires [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). Normal use needs no Python, Rust, Node, .NET SDK or Unreal Editor installation.

One EXE provides both GUI and CLI. It extracts embedded components into its local cache; separate unpacking, font, texture or audio tools need no setup. Extraction, editing and packaging work offline. Online AI translation uses your configured model service and its billing rules.

GitHub's `Source code` archives contain development sources. Choose `win-x64.zip` to run the application directly. The source launcher can also download its matching runtime version over the internet.

## Features and workflows

| Goal | Application page | Instructions |
| --- | --- | --- |
| Read PAK / IoStore with the required container dependencies | Game unpacking | [User guide](docs/guide.en.md) · [Container support](docs/container-support.md) |
| Replace runtime fonts or generate offline atlases | Font workspace | [Choosing fonts](docs/fonts.en.md) · [Offline fonts](docs/offline-fonts.en.md) |
| Extract localization identities and ordinary string candidates | Resource extraction, batch rebuilding | [User guide](docs/guide.en.md) · [Structured assets](docs/structured-assets.en.md) |
| Edit, import, merge and reuse translations | Text workbench, translation formats | [Text editing and formats](docs/text.en.md) |
| Translate with models, glossaries and usage totals | AI translation | [AI translation](docs/ai-translation.en.md) |
| Edit image lettering and rebuild textures | Image localization | [Image guide](docs/images.en.md) |
| Browse source audio, listen and replace recordings | Audio localization | [Audio library and replacement](docs/audio.en.md) |
| Build patches, maintain components and configure native encryption | Patch packaging | [Packaging and maintenance](docs/packaging.en.md) · [Key detection and encryption](docs/protection.en.md) |

## Recommended workflow

1. Keep the complete original container set and unpack into a separate directory.
2. Extract, translate and rebuild text; process fonts, images and audio as needed.
3. Send the results to packaging and choose the PAK or IoStore format supported by the target client.
4. Install only the output MOD files, retaining sources and rollback copies.

Existing translations, replacement resources or audio mods can go straight to the relevant page or packaging. See the [user guide](docs/guide.en.md) for steps and output directories.

## Supported scope

Native encryption requires the client to support the matching key and GUID. Select the game EXE for automatic detection and rely on validation against an original encrypted container; see [native encryption](docs/protection.en.md).

Ordinary string candidates may be identifiers, comparison values or parameters rather than visible text. Static scanning does not cover all generated text, image lettering or custom layouts. Read [Formats and dependencies](docs/concepts.en.md) and [Troubleshooting](docs/troubleshooting.en.md).

## Documentation

- [Complete English index](docs/index.en.md) · [中文文档目录](docs/index.zh-CN.md)
- [CLI reference](docs/cli.en.md) · [Container support](docs/container-support.md)
- [Changelog](docs/CHANGELOG.md) · [Build from source](docs/build.md) · [Contributing](CONTRIBUTING.md)
- [License scope](docs/LICENSE-NOTES.md) · [Third-party components](THIRD_PARTY.md)

## License and contact

The inherited [MIT NON-AI License](LICENSE) restricts AI-training use. It is not standard MIT or an OSI-approved license. Dependencies retain their own licenses.

Bistarso Localization Team · [Discord](https://discord.gg/2cWbAahVsn) · QQ: 1080203709 · [Bilibili](https://space.bilibili.com/261836236)
