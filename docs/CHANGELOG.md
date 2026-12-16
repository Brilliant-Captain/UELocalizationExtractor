# 更新记录 / Changelog

[中文目录](index.zh-CN.md) · [English index](index.en.md)

## 2.3.0 — 2026-12-16

### 简体中文

- 新增音频库：自动扫描目录与容器、搜索筛选、原声与替换试听、WAV 指派和批量匹配，内置 Bink 回填与 IoStore MOD。
- 输出加密统一到补丁打包页，音频结果可一键转入；侧边栏按工作流程重排，补齐提示、诊断与日志双语。
- 选择游戏程序自动扫描并验证客户端密钥，从原始容器读取 GUID；移除随机密钥生成入口。
- 新增 UE 原生 AES-256 加密，覆盖 PAK 资源与索引，以及 IoStore 数据与目录索引；支持密钥和 GUID 设置。
- 音频与加密流程支持拖放和 CLI，密钥可通过标准输入传入。
- 音频编码与容器处理内置于同一个 Windows x64 EXE。

### English

- Add an audio library with folder/container discovery, filtering, original/replacement playback, WAV assignment and batch matching, plus embedded Bink rebuilding and IoStore mods.
- Centralize output encryption on packaging with audio handoff, reorder navigation and expand bilingual diagnostics and logs.
- Detect and independently validate client keys from the game executable, read original-container GUIDs, and remove random key generation.
- Add UE native AES-256 for PAK data/index and IoStore data/directory indexes, with key and GUID settings.
- Support drag and drop, CLI audio actions and key input through stdin.
- Embed audio encoding and container handling in one Windows x64 executable.

## 2.2.2

### 简体中文

- 增加“导入全部文本”，支持旧版三列 CSV、纯 TXT、含名称 TXT 和工作台 JSON；兼容缺少 namespace 的词表。
- AI 请求记录增加工程累计与本轮 Token（词元）、金额总计。
- 补齐文本导入拖放、AI 工程文件识别和拖到 EXE 打开。
- 增加 CLI 帮助、直接文本导入/导出与 AI 用量查询。
- Windows x64 单 EXE，GUI 与 CLI 共用。

### English

- Add Import all text for legacy three-column CSV, plain/named TXT and workbench JSON, including tables without namespace.
- Show complete-project and current-run token and estimated cost totals.
- Extend drag and drop for text imports, AI project files and opening inputs with the EXE.
- Add CLI help, direct text import/export and AI usage queries.
- One Windows x64 executable for both GUI and CLI.



## 2.2.1 — 2026-12-14

支持带预处理字形几何数据的 UFONT，替换字体时处理旧几何缓存；旧字体工程自动重新识别格式，错误信息列出具体文件。补齐双语操作与打包维护说明。

Support UFONT with preprocessed glyph geometry and handle outdated geometry caches during replacement. Refresh format recognition in existing font workspaces and identify unsupported files individually. Expand bilingual workflow and packaging documentation.

## 2.2.0 — 2026-12-13

图片扫描、PNG 导出与回填、纹理格式保留，以及独立或组合图片补丁。

Image discovery, PNG export/rebuilding, preservation of texture formats, and separate or combined image patches.

## 2.1.9 — 2026-12-13

动态 BMP 字符覆盖、多页字库、自动图集规划与像素预算，以及双语字体提示。

Dynamic BMP coverage, multi-page fonts, automatic atlas planning and pixel budgets, with bilingual font messages.

## 2.1.8 — 2026-12-13

统一软件版本信息，扩展字体、AI 项目与工作台的文件和目录拖放。

Consistent version information and expanded file/folder drag-and-drop for fonts, AI projects and Text workbench.

## 2.1.7

内置离线字形生成与资源重建，保留材质通道并同步图集尺寸和字形坐标。

Built-in offline glyph rendering and resource rebuilding, preserving material channels and synchronizing atlas dimensions and glyph coordinates.

## 2.1.5 — 2026-12-12

保存项目术语检查选项，统一采用、复用和导出行为；优化翻译页面与术语任务续跑。

Persist project glossary-check preferences across acceptance, reuse and export; improve translation pages and terminology-task continuation.

## 2.1.4

后台处理译文与术语操作，显示状态与耗时，优化匹配并在关闭前完成保存。

Process translation/glossary operations in the background with visible status, optimize matching and complete saves before closing.

## 2.1.3

术语跨页选择、批量状态修改和整批撤销。

Cross-page terminology selection, bulk status changes and batch undo.

## 2.1.2

逐条保存合格术语结果，仅重试未完成条目，显示等待时间并支持暂停。

Save valid terminology entries independently, retry unresolved entries, display request time and support pause.

## 2.1.1

术语提取按上下文独立组批，截断或格式错误时缩批，并保留手工及导入词条。

Size terminology batches independently by context, shrink after truncation/format errors and preserve manual/imported entries.

## 2.1.0 — 2026-12-12

可选软件更新与结构化术语提取，保留进度并处理术语重复和冲突。

Optional software updates and structured terminology extraction with retained progress and duplicate/conflict handling.

## 2.0.12 — 2026-12-12

新增可选更新提示与手动检查，术语提取区分原文和译名并保留进度。

Optional update notifications and manual checks; terminology extraction separates source/target terms while retaining progress.

## 2.0.11 — 2026-12-12

扩展 PAK/IoStore 读取、人工采用状态和日期比较，改进术语格式错误处理。

Expanded PAK/IoStore reading, explicit acceptance states and date comparison, with improved terminology format-error handling.

## 2.0.10 — 2026-12-11

术语提取遵循项目规则，增加分页和批量操作，提供匹配的双语补丁安装说明。

Apply project rules to term extraction, add paging/bulk operations and provide matching bilingual patch-installation instructions.

## 2.0.9 — 2026-12-11

支持 PAK v12 与 UTF-8 目录，包括压缩和加密内容。

Support PAK v12 and UTF-8 paths, including compressed and encrypted entries.

## 2.0.8 — 2026-12-11

结构化资产文本提取与回填、显示目标发现、范围映射及保留定位字段的 AI CSV 工作流。

Structured text extraction/rebuilding, display-target discovery, scoped mappings and AI CSV workflows retaining locator fields.

## 2.0.3 — 2026-12-11

按有效上下文推荐输入、输出和批次，支持逐项锁定与能力来源显示。

Recommend input/output/batch budgets from effective context, with per-field locks and capability provenance.

## 2.0.2 — 2026-12-11

自动输出格式选择、配置删除、草稿管理和可复用提示词与模型设置。

Automatic output-format selection, profile deletion, draft management and reusable prompt/model settings.

## 2.0.1 — 2026-12-10

修复自定义提示词模板删除，使用应用内确认并保留已有项目提示词。

Fix custom prompt-template deletion using in-app confirmation while preserving prompts in existing projects.

## 2.0.0 — 2026-12-10

全局翻译与审校模板、复用模型配置、结构化输出设置和稳定请求布局。

Global translation/review templates, reusable model profiles, structured-output settings and stable request layout.

## 1.9.9 — 2026-12-10

持久化 AI 项目、术语与旧译复用、自适应批次、暂停恢复、预算和工作台衔接。

Persistent AI projects, terminology/translation reuse, adaptive batches, pause/resume, budgets and workbench handoff.

## 1.9.8 — 2026-12-10

按身份与哈希复用译文、精确过滤删除、实际差异保留和 CSV 译文复用。

Identity/hash-based reuse, exact filter deletion, effective-difference retention and CSV translation reuse.

## 1.9.7 — 2026-12-09

跨页范围删除、TXT/JSON 合成 Locres、路径拖放和保存译文的打包入口。

Cross-page range deletion, TXT/JSON-to-Locres synthesis, path drag-and-drop and packaging handoff for saved translations.

## 1.9.6 — 2026-12-09

增加 TXT 与 JSON 导出、可调整分页，以及拖入资源打开。

Add TXT/JSON export, configurable pagination and resource drop-to-open.

## 1.9.5 — 2026-12-09

新增文本工作台：编辑、查找替换、撤销、CSV、Locres 合并与哈希管理。

Add Text workbench: editing, search/replace, undo, CSV, Locres merging and hash management.

## 1.9.4

独立补丁打包页，合并 Locres 与替换字体，支持 PAK 和 IoStore。

Separate patch-packaging page combining Locres and replacement fonts as PAK or IoStore.

## 1.9.3

CSV 转 PO、Unreal 上下文修正、独立输出和双语操作入口。

CSV-to-PO conversion, Unreal context normalization, separate outputs and bilingual controls.

## 1.9.2

单 EXE Windows 运行包、源码目录启动脚本、双语说明和标题布局改进。

Single-EXE Windows runtime package, source-directory launcher, bilingual instructions and title-layout improvements.

## 1.9.1

候选词表生成、批量回填、容器解包、字体工程和双语界面。

Candidate worksheets, batch rebuilding, container unpacking, font workspaces and a bilingual interface.
