<h1 align="center">虚幻引擎本地化提取器</h1>

<p align="center">
  <a href="README.en.md">English</a> ·
  <a href="docs/index.zh-CN.md">操作说明</a> ·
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

1. 从 [Releases](https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/latest) 下载 `UELocalizationExtractor-版本号-win-x64.zip`。
2. 完整解压，双击 **UELocalizationExtractor.exe**；也可使用 `启动.cmd`。
3. 图形界面需要 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。日常使用无需安装 Python、Rust、Node、.NET SDK 或虚幻引擎编辑器。

GUI 与 CLI 共用一个 EXE。程序会自动释放内置运行组件到本机缓存，无需单独配置解包、字体或纹理工具。提取、编辑和打包可离线使用；在线 AI 翻译访问你配置的模型服务，并按提供商规则计费。

GitHub 的 `Source code` 压缩包是源码。需要直接运行时请选择 `win-x64.zip`；源码目录的启动脚本也可联网下载对应版本运行包。

## 按任务使用

| 目标 | 入口 | 操作说明 |
| --- | --- | --- |
| 读取 PAK / IoStore、生成待译文本 | 解包、资源提取、批量回填 | [操作指南](docs/guide.zh-CN.md) |
| 编辑 Locres、复用旧译文、转换词表 | 文本工作台、翻译格式 | [文本编辑与格式](docs/text.zh-CN.md) |
| 使用模型翻译和管理术语 | AI 翻译 | [AI 翻译](docs/ai-translation.zh-CN.md) |
| 处理属性、数据表和显示映射 | 批量回填与打包 | [结构化资产](docs/structured-assets.zh-CN.md) |
| 替换运行时字体或生成离线图集 | 字体工程 | [字体选择](docs/fonts.zh-CN.md) · [离线字库](docs/offline-fonts.zh-CN.md) |
| 修改图片内的文字 | 图片汉化 | [图片操作](docs/images.zh-CN.md) |
| 生成安装包并独立维护各组件 | 补丁打包 | [打包与维护](docs/packaging.zh-CN.md) |

建议先保留完整容器依赖并解包，再提取和处理文本；按需要补齐字体与图片，最后选择适合目标程序的补丁格式。已拥有译文或替换资源时，可直接进入补丁打包。

普通字符串候选可能用于标识、比较或参数，不一定是显示文字。静态扫描也不覆盖所有运行时拼接、图片文字和自定义资源布局。详见 [格式与依赖知识](docs/concepts.zh-CN.md) 和 [常见问题](docs/troubleshooting.zh-CN.md)。

## 文档导航

- [完整中文目录](docs/index.zh-CN.md) · [English documentation](docs/index.en.md)
- [命令行参考](docs/cli.zh-CN.md) · [容器支持范围](docs/container-support.md)
- [更新记录](docs/CHANGELOG.md) · [从源码构建](docs/build.md) · [参与维护](CONTRIBUTING.md)
- [许可范围](docs/LICENSE-NOTES.md) · [第三方组件](THIRD_PARTY.md)

## 许可与联系

项目保留上游 [MIT NON-AI License](LICENSE)，含 AI 训练用途限制，不等同于标准 MIT 或 OSI 认可的许可。依赖组件遵循各自许可。

毕星索汉化组 / Bistarso Localization Team · [Discord](https://discord.gg/2cWbAahVsn) · QQ 群：1080203709 · [B站](https://space.bilibili.com/261836236)

## 音频与原生加密

内置 WAV → Bink 音频替换与 IoStore MOD 生成；支持 UE 原生 PAK / IoStore AES-256 加密。详见[音频说明](docs/audio.zh-CN.md)与[加密说明](docs/protection.zh-CN.md)。
