# UELocalizationExtractor
# 虚幻引擎本地化提取器

[English](README.en.md) · [中文操作说明](docs/guide.zh-CN.md) · [English guide](docs/guide.en.md)

面向 Windows 的虚幻引擎本地化提取与工程工具，由 **毕星索汉化组 / Bistarso Localization Team** 维护。当前产品版本 **1.9.1**：按 1.9 系列重新整理，包含此前实验 1.10 的功能，不是从旧代码回退。

## 自动提取 → 翻译 → 回填 → 打包

1. 在“游戏解包”选择 PAK 或 IoStore 容器，检测是否需要 AES 后解包。
2. 在“批量回填”选择资源目录与待译表输出目录，点击 **自动提取全部文本候选**。
3. 工具自动定位路径、FString 偏移、原文、存储类型和源文件 SHA256，生成 Game.fixed-text.csv；翻译 translation 列即可，无需逐个寻找资产或填写偏移。
4. 选择已译 CSV，预检后批量回填并生成 PAK/IoStore。空译文跳过；原始资产备份保留。

有本地化身份的资源、配置、EXE/DLL 文本独立写入 locres；固定 FText、相邻 FString 和其他普通 FString 候选写入 CSV。普通字符串可能是内部标识，需确认用途。自动化的是定位与处理流程；静态扫描不等于证明游戏所有动态/图片文本都已覆盖。

## 功能

- 明文显示 AES；两个外部 AES 网站入口由用户点击打开。
- 普通字符串全量候选扫描显式启用；每文件 20,000、全局 1,000,000 候选预算，达到预算会在报告中列出。
- 批量 CSV 回填，核对原文/位置/占位符/源哈希，重建受支持资产结构并验证。
- 解包后在旁边创建 .fonts 工程，保持 .ufont 路径与原文件名；统一替换 TTF/OTF/UFONT 并生成字体 PAK。
- 中文/English 即时切换并记住选择；程序内含“使用说明”页。
- 同一个单 EXE 同时提供 GUI 和 CLI。GUI 使用系统 WebView2 Runtime；依赖释放到本机缓存。

## 构建与验证

需要 Windows x64、Visual Studio 2022 C++ 工具、.NET 9、Node 22、Rust stable、Python 3。
构建会按 dependencies.json 下载并验证固定哈希的 ICU release 库，Rust/npm 使用锁文件。

~~~powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/build.ps1
~~~


## 兼容与边界

回填按格式识别：支持已验证 Zen 导出布局、Legacy 无版本属性 uasset/uexp；tagged property、bulk/cell 或特殊容器元数据可能需要专用适配器。PAK 输出 V11。TTC 集合需先转为单字体。报告区分候选、校验通过和不支持；不自动部署游戏文件。

## 源码许可和来源

原提取核心来自 [VD42/UE4TextExtractor](https://github.com/VD42/UE4TextExtractor)，本仓库保留原 [MIT NON-AI License](LICENSE)。该许可带 AI 训练用途限制，**不是标准 MIT 或 OSI 认可的开源许可**；此仓库准确地作为公开源码工程描述。依赖各自保留许可，见 [第三方说明](THIRD_PARTY.md)。

AES 本地实现为本项目的 x64 指令结构扫描，没有复制发布未附许可的 AESDumpster 源码或特征数据库；在线工具仅作为链接保留。仓库不含游戏资产、真实 AES 密钥、用户译文或个人工作记录。

QQ 群：1080203709 · B站：https://space.bilibili.com/261836236

GitHub publishing after login: python tools/publish_github.py (public repository named UELocalizationExtractor under the authenticated account; no force push).

Offline builds may set UELE_DEPENDENCY_CACHE to a folder containing the pinned ICU .lib files; SHA256 is still verified.
