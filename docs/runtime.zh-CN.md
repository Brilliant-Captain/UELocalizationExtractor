# 虚幻引擎本地化提取器 — Windows 运行包

将整个 ZIP 解压，再双击 UELocalizationExtractor.exe 或 启动.cmd。
无需 Python、Rust、Node 或 .NET SDK。图形界面需要 Microsoft Edge WebView2 Runtime。

- 语言切换：左侧“界面语言”选择简体中文 / English。
- 操作流程：程序左侧“使用说明”，或 docs/guide.zh-CN.md。
- 校验：Releases 页面提供 SHA256SUMS.txt。
- 首次启动会向本机应用缓存释放运行组件。
- 本包可离线运行；AES 网站链接与首次源码包下载需要联网。

官方发布：https://github.com/Brilliant-Captain/UELocalizationExtractor/releases
维护：毕星索汉化组 / Bistarso Localization Team

左侧“翻译格式”页可将 UnrealLocres CSV 转为 PO，或修正已有 PO 的 Unreal 上下文，无需安装 Python。完整操作见 docs/guide.zh-CN.md。

“补丁打包”页可合并翻译完成的 locres 和批量替换字体，自动保持游戏目录层级，输出单 PAK 或 IoStore 三件套。

「文本工作台」页可编辑、合并 Locres / Uasset / Umap，支持查找替换、撤销重做和哈希管理；另存后可直接转入补丁打包。AI 翻译提供独立的项目、术语、模型配置与任务页面。资源兼容范围见使用说明。

1.9.6：支持 CSV / 两种 TXT / JSON 导出；可输入页码和每页数量（默认 150），可直接拖入文本资源打开。


## AI 翻译

1.9.9 新增 AI 翻译页面，支持原文 locres、简介、翻译规则、术语库、旧译复用、暂停恢复与校验导出。完整操作见运行包内的 `docs/ai-translation.zh-CN.md`。

在线 AI 翻译需要访问配置的模型服务，并按提供商计费；本地兼容服务按其部署条件运行。
