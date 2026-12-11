# Build from source / 从源码构建

This page is for contributors. End users should download the Windows runtime ZIP from [Releases](https://github.com/Brilliant-Captain/UELocalizationExtractor/releases).
本页面向开发者；日常使用请下载 Releases 中的 win-x64 运行包。

## Requirements / 环境

Windows x64, Visual Studio 2022 C++ tools, .NET 9 SDK, Node 22, stable Rust, Python 3 with pefile.

~~~powershell
python -m pip install pefile
powershell -NoProfile -ExecutionPolicy Bypass -File tools/build.ps1
~~~

VERSION defines the package version. The build uses pinned dependency hashes and Cargo/npm lockfiles. UELE_DEPENDENCY_CACHE may point to a folder containing the pinned ICU release libraries; hashes are checked before use.

Output / 输出：release/<VERSION>/UELocalizationExtractor.exe、UELocalizationExtractor-<VERSION>-win-x64.zip、SHA256SUMS.txt。

Debug ICU libraries are not included by the release dependency bootstrap. Use the Release build configuration for the documented build.

Optional external-asset tests use `UELE_STRUCTURED_FIXTURE` for the asset root and `UELE_STRUCTURED_MANIFEST` for a local JSON manifest. The manifest supplies table, textWidget, displayWidget, structWidget and menuOwner paths, plus expected structFunctions. Fixture content and manifests remain outside published source.
