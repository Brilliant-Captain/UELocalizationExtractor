# Changelog / 更新记录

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
