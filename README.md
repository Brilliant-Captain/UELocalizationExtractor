<h1 align="center">虚幻引擎本地化提取器</h1>

<p align="center">
  <a href="README.en.md">English</a> ·
  <a href="docs/index.zh-CN.md">操作说明</a> ·
  <a href="https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/latest">下载 Windows 运行包</a> ·
  <a href="https://discord.gg/2cWbAahVsn">Discord</a>
</p>

<p align="center">
  适用于 Windows x64 的虚幻引擎本地化工具，集成资源解包、文本与 AI 翻译、字体替换、图片和音频汉化，以及补丁打包。<br />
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

GUI 与 CLI 共用一个 EXE。程序会自动释放内置运行组件到本机缓存，无需单独配置解包、字体、纹理或音频工具。提取、编辑和打包可离线使用；在线 AI 翻译访问你配置的模型服务，并按提供商规则计费。

GitHub 的 `Source code` 压缩包是源码。需要直接运行时请选择 `win-x64.zip`；源码目录的启动脚本也可联网下载对应版本运行包。

## 功能与操作入口

| 目标 | 应用入口 | 操作说明 |
| --- | --- | --- |
| 读取 PAK / IoStore，保留容器依赖 | 游戏解包 | [操作指南](docs/guide.zh-CN.md) · [容器支持](docs/container-support.md) |
| 替换运行时字体或生成离线图集 | 字体工程 | [字体选择](docs/fonts.zh-CN.md) · [离线字库](docs/offline-fonts.zh-CN.md) |
| 提取带身份文本和普通字符串候选 | 资源提取、批量回填 | [操作指南](docs/guide.zh-CN.md) · [结构化资产](docs/structured-assets.zh-CN.md) |
| 编辑、导入、合并和复用译文 | 文本工作台、翻译格式 | [文本编辑与格式](docs/text.zh-CN.md) |
| 使用模型翻译、术语表和用量统计 | AI 翻译 | [AI 翻译](docs/ai-translation.zh-CN.md) |
| 修改图片内的文字并回填资源 | 图片汉化 | [图片操作](docs/images.zh-CN.md) |
| 浏览原声、试听并替换配音 | 音频汉化 | [音频库与替换](docs/audio.zh-CN.md) |
| 生成补丁、维护组件和设置原生加密 | 补丁打包 | [打包与维护](docs/packaging.zh-CN.md) · [密钥识别与加密](docs/protection.zh-CN.md) |

## 推荐工作流程

1. 保留完整原始容器，解包到独立目录。
2. 提取、翻译并回填文本，按需处理字体、图片和音频。
3. 将结果交给补丁打包，选择目标客户端支持的 PAK 或 IoStore 格式。
4. 只安装输出中的 MOD 文件，保留源资源与回退副本。

已有译文、替换资源或音频 MOD 时，可直接进入对应页面或补丁打包。操作步骤和输出目录说明见[操作指南](docs/guide.zh-CN.md)。

## 支持范围

原生加密需要客户端已支持匹配的密钥和 GUID。推荐选择游戏 EXE 自动识别，并以原始加密容器校验结果为准；详见[原生加密](docs/protection.zh-CN.md)。

普通字符串候选可能用于标识、比较或参数，不一定是显示文字。静态扫描也不覆盖所有运行时拼接、图片文字和自定义资源布局。详见 [格式与依赖知识](docs/concepts.zh-CN.md) 和 [常见问题](docs/troubleshooting.zh-CN.md)。

## 文档导航

- [完整中文目录](docs/index.zh-CN.md) · [English documentation](docs/index.en.md)
- [命令行参考](docs/cli.zh-CN.md) · [容器支持范围](docs/container-support.md)
- [更新记录](docs/CHANGELOG.md) · [从源码构建](docs/build.md) · [参与维护](CONTRIBUTING.md)
- [许可范围](docs/LICENSE-NOTES.md) · [第三方组件](THIRD_PARTY.md)

## 许可与联系

项目保留上游 [MIT NON-AI License](LICENSE)，含 AI 训练用途限制，不等同于标准 MIT 或 OSI 认可的许可。依赖组件遵循各自许可。

毕星索汉化组 / Bistarso Localization Team · [Discord](https://discord.gg/2cWbAahVsn) · QQ 群：1080203709 · [B站](https://space.bilibili.com/261836236)
