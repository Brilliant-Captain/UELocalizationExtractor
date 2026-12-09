# Changelog / 更新记录

## 1.9.4

- 新增独立补丁打包页，自动识别游戏顶层名并合并已翻译 locres 与替换字体。
- 支持单 PAK 或匹配引擎版本的 IoStore 三件套，预览路径、回读校验及取消清理。
- 字体替换结果可一键带入，中英文界面和操作说明同步更新。

- Adds a MOD packaging page combining translated locres and replaced fonts with automatic game-root detection.
- Supports single PAK and version-matched IoStore package sets, path previews, readback verification and cancellation cleanup.
- Includes direct handoff from font replacement and bilingual UI and guides.

## 1.9.3

- 新增独立“翻译格式”页，内置 CSV 转 PO 和 Unreal PO 上下文修正。
- 自动处理 CSV 表头、UTF-8、多行文本与重复条目，输出另存并保留原文件。
- 提供中英文界面、操作说明、命令行入口和取消支持。

- Adds a separate Translation formats page with built-in CSV to PO and Unreal PO context normalization.
- Handles CSV headers, UTF-8, multiline text and duplicates while preserving original files.
- Includes Chinese/English UI and guides, a CLI entry point and cancellation.

## 1.9.2

- 提供包含 EXE、启动脚本和双语说明的 Windows 运行包，附 SHA256 校验。
- 源码包启动脚本在缺少 EXE 时获取、校验并缓存相同版本的官方运行程序。
- 修复长产品名称在侧栏、页标题和页脚的溢出，兼顾中英文及界面缩放。
- 首页明确区分运行包与源码包，使用说明改为面向使用者的内容。

- Adds a Windows runtime ZIP containing the EXE, launcher and bilingual instructions, with SHA256 checksums.
- The source-archive launcher downloads, verifies and caches the matching official runtime when no EXE is present.
- Fixes long product names in the sidebar, headings and footer across languages and zoom levels.
- Clarifies runtime versus source downloads and improves user-facing documentation.

## 1.9.1

- Automatic CSV worksheet generation with asset paths, offsets, source text and hashes.
- Streaming CSV parsing with quoted CRLF preserved.
- Batch asset rebuilding and PAK/IoStore packaging.
- PAK/IoStore unpacking, AES candidate validation and independent font workspaces.
- Chinese/English UI and built-in guides.
