# 2.2.0 — 2026-12-13

- Add an image localization workbench with texture discovery, thumbnails, enlarged previews and path search.
- Export full-resolution PNGs with original resource snapshots and path mappings.
- Rebuild edited images with built-in BCn encoding, preserving asset paths, formats and mip chains.
- Package image-only patches or combine images, fonts and translations in PAK or IoStore.
- Add bilingual image guidance and folder drag and drop.

# 2.1.9 — 2026-12-13

- Add dynamic character coverage from the replacement font and retain original characters by default.
- Generate multiple atlas pages with automatic sizing, page counts and memory-aware pixel budgets.
- Keep manual atlas settings available for specific constraints.
- Complete bilingual dynamic font messages and refresh existing messages when switching languages.
- Align offline font labels and controls with the shared form layout.

# 2.1.8 — 2026-12-13

- Keep interface, executable properties and command-line versions synchronized.
- Refresh bundled interface resources when switching application versions.
- Add drag and drop to offline font paths, AI project opening and file imports, prompt text, and workbench CSV imports.
- Improve drop target selection and file type feedback.

# 2.1.5 — 2026-12-12

- Add a persistent, project-specific glossary validation option and recheck eligible review translations during bulk acceptance.
- Apply the same glossary validation setting to translation, reuse, export and workbench handoff.
- Organize translation, glossary and translation memory pages into focused sections.
- Match reused translations only after the user starts the operation.
- Complete bilingual interface labels, dynamic messages and import dialogs.

- Show Continue extraction for unfinished terminology tasks, preserving saved progress.
- Remove the static engine-ready badge.

# 2.1.0 — 2026-12-12

- Preserve imported terminology during AI candidate regeneration, including imported draft suggestions.
- Deduplicate terminology by language and applicable scope; keep existing wording and report conflicting candidates.

# 2.0.12 — 2026-12-12

- Add optional update discovery, downloads, GitHub navigation, persistent version skipping and manual checks in About.
- Use dedicated structured terminology responses with source/target fields and support for multiple terms per entry.
- Preserve existing glossary entries and extraction progress when continuing.

# 2.0.11 — 2026-12-12

- Extend PAK and IoStore reading with frozen/flat indexes, extended trailers and AES-CTR support.
- Allow explicit manual acceptance of reviewed or locked translations, preserve approvals through export, and compare localized dates by value.
- Reject invalid terminology responses with bounded retry, preserve pending entries, and show extraction counts with a restart action.

# 2.0.10 — 2026-12-11

- Apply saved translation rules, custom prompts, context and target language to terminology extraction; refresh AI drafts when guidance changes.
- Add glossary paging, selection across pages, AI candidate selection, bulk deletion with undo, and JSON/CSV Save As.
- Provide complete Chinese/English MOD installation instructions tailored to PAK or IoStore packages.

# 2.0.9 — 2026-12-11

- Support PAK v12 detection and extraction, including UTF-8 directory names and existing compression/encryption combinations.
- Preserve UTF-8 directory names when writing v12 PAKs; reject unknown future versions explicitly.

# 2.0.8 — 2026-12-11

- Add structured asset extraction, automatic display-target discovery and variable-length resource rebuilding.
- Support pure struct-member display reads and scoped mappings with generated-code size checks.
- Preserve structural locators and hashes through AI CSV translation.
- Verify ordinary FString candidates against unique properties before rebuilding.

# 2.0.3 — 2026-12-11

- 新增参数自动推荐及逐项手动锁定，按实际上下文安排输入、输出与批次；旧配置保留手动数值。
- 支持 LM Studio v1/v0 和 Ollama 运行中窗口，优先采用实际加载值；兼容接口读取型号元数据，缺失时使用已核对的官方快照或明确标注的保守预设。
- 输出额度随本批预计译文长度调整，预留思考和上下文余量；输入估算结合接口实际用量校准，先小批量运行再逐步扩大。
- 分开显示模型能力和软件保护上限，移除旧的 200000 输入、32768 输出固定限制，增加可调整的保护值与未知能力手填项。
- 自动能力读取避开确认弹窗，保留模板与配置管理交互。

# 2.0.2 — 2026-12-11

- 新 API 配置默认自动验证输出格式：依次尝试 JSON Schema、JSON Object、提示词模式，记录探测用量与原因，并按接口、模型、推理设置缓存 7 天。
- 认证、网络及无关参数错误直接报告；手动模式保持明确选择。自动模式遇到批量格式错误时拆批重试，继续严格校验条目 ID、数字和标记。
- 重排模型设置为连接配置、输出与推理、批次与费用、提示词库四个区域，简化说明并默认折叠费用与高级选项。
- 新增 API 配置删除及凭据清理；已删除配置不会从旧项目重新导入。
- 新配置保存前是本地草稿，未编辑时切换配置会丢弃；已编辑草稿需先保存或丢弃。
- 包含 2.0.0 的全局模板库、模型预设、稳定布局，以及 2.0.1 的模板删除修复。

# 2.0.1 — 2026-12-10

- 修复自定义提示词模板删除无响应：使用应用内确认框，兼容桌面宿主禁用浏览器原生弹窗的设置。
- 删除后明确显示模板已从全局库移除，已有项目的提示词内容保留。

# 2.0.0 — 2026-12-10

- 新增全局翻译与审校提示词库：内置通用中英文模板和 Hy-MT 英译简中模板，支持选择、另存、更新及删除自定义模板。
- 新增干净的 API 配置和配置复制；接口、模型、参数和加密凭据可跨项目复用，各项目记住自己的选择。
- 新配置默认仅使用提示词约束；JSON Object、JSON Schema 明确标注为需要接口及模型支持的输出能力。
- JSON Schema 按本批条目生成严格结构，并计入输入预算；保留数字、标签、占位符和换行校验。
- 固定请求状态区、列表视口和预览行高度，修复快速连续批次带来的布局跳动。
- 旧提示词设置迁移时保留备份；已有项目的实际提示词不随模板库更新而被静默替换。

- Adds global translation/review prompt libraries, reusable endpoint/model profiles and per-project profile selection.
- Adds explicit JSON Schema output, compatible API defaults, protected credential duplication and legacy-setting migration.
- Stabilizes progress and table geometry during consecutive requests.

# 1.9.9 — 2026-12-10

- 新增 AI 翻译工作区：原文 Locres、简介、规则、术语库、旧译复用、翻译记忆、模型配置与请求日志。
- 模型、接口、密钥和调用参数作为软件级设置保存，恢复上次项目；密钥可显示或隐藏。
- 新增跨页全选与批量明确留空、保留原文、重新待译，一次操作可撤销；批次上限支持 1–10000，金额支持五位小数。
- 批次按输入/输出预算安排，截断自动拆批；暂停恢复保留已完成翻译与审校阶段，关闭审校时保留已有候选。
- 按接口适配 DeepSeek、OpenAI 兼容与 OpenRouter 推理参数，读取可用型号能力；新增缓存命中、推理用量、耗时和实际批次数量。
- 独立校验标签、占位符、数字与换行，保留原始身份和哈希；导出 Locres、双语表、术语与报告，并衔接工作台和补丁打包。
- 压缩侧栏间距，使用两行标题与居中版本，补齐 AI 中文提示。

- Adds local AI translation projects, app-wide provider settings, glossary/memory workflows, bulk actions and verified exports.
- Adds adaptive batches, resumable translation/review checkpoints, five-decimal budgets, reasoning adapters and detailed usage logs.
- Improves bilingual diagnostics and compact navigation.

# 1.9.8 — 2026-12-10

- 保留原有「覆盖差异文本（保留原文哈希）」，增加「同时覆盖原文哈希」选项。
- 新增按名称与哈希匹配的翻译覆盖，默认匹配三项哈希，也可仅匹配原文哈希以跨 Locres 版本回填。
- 新增过滤清单删除：名称和当前文本完全相同才删除，可限制删除数量。
- 可只保留最近一次实际差异覆盖生效的条目；支持覆盖与清理一次执行，撤销同时恢复文本、行和差异记录。
- 翻译格式页集成 CSV 翻译复用：旧 source 按 key 回填新 Translation、可选空白回填、保留其他列、自动避开重名输出。

# 1.9.7 — 2026-12-09

- 范围选行旁新增「删除所选行」入口；支持跨页范围、取消确认和撤销。
- 翻译格式页新增纯 TXT / 含名称 TXT / JSON 合成 Locres。TXT 使用参考词表，JSON 可使用完整元数据；保留身份与哈希，另存并回读校验。
- 各功能页的目录、文件、参考和输出路径框均支持拖放；目录输入可接收文件所在目录，文件输入可解析仅含一个匹配文件的目录。
- 功能页排序调整为资源提取、游戏解包、字体工程、批量回填、补丁打包、翻译格式、文本工作台、结果与冲突。
- 关于页添加开源仓库及 Discord 链接。

# 1.9.6 — 2026-12-09

- 文本工作台增加纯文本 TXT、含名称 TXT 和 JSON 导出，保留 CSV；导出包含整个词表。
- 每页默认 150 条，支持输入页码跳转和调整每页数量（1–5000）；筛选或数量改变时回到第一页。
- 支持将单个 Locres / Uasset / Umap 拖入软件任意页面，成功读取后自动打开文本工作台；保留未保存修改确认和任务占用检查。

# 1.9.5 — 2026-12-09

- 新增双语「文本工作台」：Locres / Uasset / Umap 查看与编辑、搜索筛选、批量替换、撤销重做、CSV 导入导出、条目增删。
- Locres 合并、按文本条件同步哈希、手动编辑及重算哈希；普通译文修改保留原文哈希，支持版本 0–3。
- 新布局：筛选、分页条目表、详情编辑；窄窗口与缩放自动重排。
- 资源配套文件独立输出并回读校验，源文件保留；部分解析的资源停用保存。
- 格式转换及补丁打包复用现有页面，保存的 Locres 可直接用于补丁打包；字体目录可选。
- 本次整合不包含 AI 翻译、翻译预览、接口凭证或术语服务。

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
