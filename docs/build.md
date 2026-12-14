# 从源码构建 / Build from source

[中文目录](index.zh-CN.md) · [English index](index.en.md)

## 简体中文

本页面向开发者。直接使用请下载 [Windows 运行包](https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/latest)。

构建环境：Windows x64、Visual Studio 2022 C++ 工具、.NET 9 SDK、Node 22、stable Rust、Python 3 与 pefile。命令从仓库根目录执行：

```powershell
python -m pip install pefile
powershell -NoProfile -ExecutionPolicy Bypass -File tools/build.ps1
```

`VERSION` 定义应用和运行包版本。构建使用固定依赖哈希及 Cargo/npm 锁文件。`UELE_DEPENDENCY_CACHE` 可指向缓存的固定版本 ICU Release 库；使用前核对哈希。依赖引导不包含 Debug ICU 库，请使用 Release 配置。

输出位于 `release/<VERSION>/`，包含单个 `UELocalizationExtractor.exe`、运行 ZIP 和 `SHA256SUMS.txt`。GUI 与 CLI 共用该 EXE，内置运行组件由程序释放到本机缓存。源码构建工具并非最终用户的运行依赖。

运行 ZIP 包含 EXE、可选启动脚本、双语文档及许可。生成的缓存、中间文件与发布产物不提交到源码仓库。

## English

This page is for contributors. To use the application, download the [Windows runtime package](https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/latest).

Build requirements are Windows x64, Visual Studio 2022 C++ tools, .NET 9 SDK, Node 22, stable Rust, and Python 3 with pefile. Run the commands above from the repository root.

`VERSION` defines the application and runtime package version. Dependencies use pinned hashes and Cargo/npm lockfiles. `UELE_DEPENDENCY_CACHE` may point to cached pinned ICU Release libraries; hashes are checked before use. The dependency bootstrap does not supply Debug ICU libraries, so use the Release configuration.

Output in `release/<VERSION>/` consists of one `UELocalizationExtractor.exe`, a runtime ZIP and `SHA256SUMS.txt`. GUI and CLI share the same EXE, which extracts embedded components into a local cache. Build tools are not end-user runtime requirements.

The runtime ZIP contains the EXE, optional launcher scripts, bilingual documentation and licenses. Generated caches, intermediates and release artifacts stay outside the source repository.
