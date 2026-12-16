# 参与维护 / Contributing

[中文文档](docs/index.zh-CN.md) · [English documentation](docs/index.en.md)

## 简体中文

使用 Issues 反馈问题或提出功能需求。说明程序版本、操作入口、输入格式、期望行为和实际现象；附上最小必要的错误文本。提交前移除凭据、个人路径和不便公开的资源。

文档修改保持中英文主题、字段名、默认值和阅读顺序一致。使用通用项目名与可替换的示例路径；用户文档围绕功能、输入、操作和输出编写。

- README 作为项目入口，按安装、功能概览、基本流程、支持范围、文档和许可组织。新增功能更新已有概览与导航，详细步骤放入对应手册。
- 手册按任务组织；扩展已有功能时合并到所属章节，移除重复或过时表述。相关链接集中在主题内或文末导航，正文保持连续。
- 按版本追加的变更只进入 `docs/CHANGELOG.md` 和 `docs/releases/`。操作手册描述当前行为，不保留“修订”“后来增加”等编写过程。
- 提交前检查本地链接、章节锚点、代码块和 JSON 示例，并对照中英文的操作顺序。

代码修改保持范围集中，沿用已有构建入口和单 EXE 分发方式。新增依赖需说明用途、来源及许可，并保留相应声明。构建方式见 [源码构建](docs/build.md)。

项目沿用 [MIT NON-AI License](LICENSE)，不应标注为标准 MIT。提交内容应符合其适用许可；第三方组件保留各自许可。

## English

Use Issues for problems and feature requests. Include the application version, operation, input format, expected behavior and observed result, plus minimal relevant error text. Remove credentials, personal paths and resources unsuitable for public sharing.

Keep Chinese and English documentation aligned in topics, field names, defaults and reading order. Use generic project names and adaptable example paths. User documentation should explain features, inputs, actions and outputs.

- Keep the README as the entry point: installation, feature overview, basic workflow, scope, documentation and licensing. Integrate new features into the overview and navigation, with detailed steps in their topic guides.
- Organize guides by task. Merge extensions into the relevant chapter and remove duplicate or outdated wording. Place related links within their topic or in the closing navigation so the main text remains continuous.
- Record chronological changes only in `docs/CHANGELOG.md` and `docs/releases/`. Guides describe current behavior without editorial revision history.
- Before submitting, check local links, heading anchors, code fences and JSON examples, and compare the Chinese and English workflow order.

Keep code changes focused and preserve the existing build entry points and single-EXE distribution. Explain the purpose, provenance and license of new dependencies and retain their notices. See [build from source](docs/build.md).

The project retains the [MIT NON-AI License](LICENSE), which must not be described as standard MIT. Contributions must comply with the applicable license; dependencies retain their own licenses.
