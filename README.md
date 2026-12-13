<h1 align="center">虚幻引擎本地化提取器</h1>

<p align="center">
  <a href="README.en.md">English</a> ·
  <a href="docs/guide.zh-CN.md">操作说明</a> ·
  <a href="https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/latest">下载 Windows 运行包</a> ·
  <a href="https://discord.gg/2cWbAahVsn">Discord</a>
</p>

<p align="center">
  适用于 Windows x64 的虚幻引擎本地化工具，支持资源解包、文本提取、AI 翻译、批量回填打包和字体替换。<br />
  维护：<strong>毕星索汉化组 / Bistarso Localization Team</strong>。
</p>

<!-- badges:start -->
<p align="center">
  <a href="https://github.com/Brilliant-Captain/UELocalizationExtractor/releases"><img alt="Release 累计下载量" src="https://img.shields.io/github/downloads/Brilliant-Captain/UELocalizationExtractor/total?style=plastic" /></a>
  <a href="https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/latest"><img alt="最新发布版本" src="https://img.shields.io/github/v/release/Brilliant-Captain/UELocalizationExtractor?style=plastic&amp;color=orange" /></a>
  <a href="https://github.com/Brilliant-Captain/UELocalizationExtractor/stargazers"><img alt="GitHub Stars" src="https://img.shields.io/github/stars/Brilliant-Captain/UELocalizationExtractor?style=plastic" /></a>
  <a href="https://github.com/Brilliant-Captain/UELocalizationExtractor/actions/workflows/build.yml"><img alt="Windows 构建状态" src="https://img.shields.io/github/actions/workflow/status/Brilliant-Captain/UELocalizationExtractor/build.yml?branch=main&amp;style=plastic&amp;label=build" /></a>
  <a href="LICENSE"><img alt="许可：MIT NON-AI" src="https://img.shields.io/badge/license-MIT_NON--AI-yellow?style=plastic" /></a>
  <a href="https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/latest"><img alt="运行平台：Windows x64" src="https://img.shields.io/badge/platform-Windows_x64-0078D4?style=plastic" /></a>
</p>
<!-- badges:end -->

## 下载与启动

1. 打开 [Releases](https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/latest)，下载 **UELocalizationExtractor-版本号-win-x64.zip**。
2. 将 ZIP 完整解压到一个文件夹。
3. 双击 **UELocalizationExtractor.exe** 或 **启动.cmd**。

运行包已包含程序，日常使用无需安装 Python、Rust、Node 或 .NET SDK。图形界面需要 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。

## 使用流程

1. **游戏解包**：选择 PAK 或 IoStore 容器，检测 AES 后解包；字体自动收集到同级 .fonts 工程。
2. **批量回填 → 自动提取全部文本候选**：生成含路径、偏移、原文和文件哈希的 CSV。
3. **翻译**：填写 CSV 的 translation 列，保留其他列；或在 **AI 翻译** 页载入原文 Locres、简介和规则，使用术语库、旧译文和模型服务完成翻译。
4. **预检并生成**：批量回填到独立工程，按所选格式输出 PAK 或 IoStore。

有本地化身份的资源、配置和 EXE/DLL 文本分别输出 locres。无键固定文本、相邻 FString 和普通字符串候选输出 CSV。普通字符串可能是内部标识，填写译文前请核对用途。

## 主要功能

- 图片汉化：扫描 Texture2D、预览并导出 PNG，编辑后直接生成替换资源；无需安装虚幻引擎编辑器。详见 [图片汉化说明](docs/images.zh-CN.md)。

- **AI 翻译**：本地项目、简介与规则、术语库、旧译复用、暂停恢复、批量留空/保留原文/重新待译，以及回读验证的 Locres / CSV / 术语报告导出。
- **软件级模型配置**：模型、接口、密钥和调用参数跨项目恢复；支持推理协议适配、缓存用量、请求日志、五位小数预算与动态批次。详见 [AI 翻译说明](docs/ai-translation.zh-CN.md)。

- 文本工作台：直接编辑 Locres / Uasset / Umap，支持查找替换、撤销重做、合并与哈希管理；另存校验后接入补丁打包。

- 补丁打包独立页：合并译文 locres 与替换字体，自动构造游戏目录，生成单 PAK 或 IoStore MOD。

- 独立翻译格式页：CSV 转 PO、Unreal PO 上下文修正，免装 Python。

- PAK / UTOC / UCAS 解包、分卷检查、AES 检测和候选校验。
- 自动定位可支持的静态文本，保留源文、身份、偏移、来源和校验值。
- 批量 CSV 回填，验证占位符和原始数据，保存原文件备份。
- .ufont 独立收集与统一替换，保留原路径和原文件名。
- 离线字库：内置字形绘制、图集通道匹配和资源重建，无需安装虚幻引擎；支持与译文合包。
- 中文 / English 即时切换、记住语言选择，内置双语使用说明。
- 单 EXE 提供 GUI 和 CLI，支持取消与独立结果目录。

静态提取不保证覆盖动态生成文字、图片文字或未知序列化结构。普通候选扫描每文件最多 20,000 条、全局最多 1,000,000 条，达到预算会在报告中注明。回填兼容范围和输出文件见 [操作说明](docs/guide.zh-CN.md)。

## 文档

- [中文使用说明](docs/guide.zh-CN.md) / [English guide](docs/guide.en.md)
- [AI 翻译说明](docs/ai-translation.zh-CN.md) / [AI translation guide](docs/ai-translation.en.md)
- [结构化资产与动态菜单说明](docs/structured-assets.zh-CN.md)
- [离线字库说明](docs/offline-fonts.zh-CN.md)
- [更新记录](docs/CHANGELOG.md)
- [从源码构建](docs/build.md)
- [贡献指南](CONTRIBUTING.md)
- [许可范围](docs/LICENSE-NOTES.md) / [第三方组件](THIRD_PARTY.md)

本项目保留上游 [MIT NON-AI License](LICENSE)。该许可包含 AI 训练用途限制，不等同于标准 MIT 或 OSI 认可的许可；依赖组件使用各自许可。

QQ 群：1080203709 · B站：https://space.bilibili.com/261836236
