# 结构化资产文本与动态菜单

入口：**批量回填与打包 → 文本提取模式**。

## 数据表、界面属性与蓝图文字

1. 选择“结构化资产文本（数据表 / 蓝图）”。输入根目录应保留 `游戏名/Content/...` 层级。
2. 选择游戏引擎版本。Sample Project 使用 `UE4_25`，建议路径筛选填 `LocalizationFramework/Scenes/` 提取剧情，或 `LocalizationFramework/Blueprints/Widgets/` 提取界面。
3. 选择新的待译表输出目录，点击“提取结构化资产文本”。
4. `Game.structured.csv` 为显示候选；`Game.structured-review.csv` 为用途待复核与控制项。表内保留 asset、export、row、field、context；key 可用于现有 AI 翻译导入。纯标点台词也会保留。
5. 填写 translation，保留其余定位、原文及校验列，执行“预检译文 → 批量回填并生成”。建议先用少量记录验证，再扩大范围。

识别采用字段语义和控制标记，候选仍需结合上下文审核。复核表中的 control 项保持原样；review 项在勾选已复核显示用途后可提交。音效、分支、CG 和存档键保持游戏原语义。

生成工程包含 assets、originals、translations.csv、project.json 和可选 package。写出结果会重新解析并比对导出对象及导入对象。源资源和 `.uexp/.ubulk/.uptnl` 配对文件的哈希发生变化时，需重新提取。

该模式面向 UAssetAPI 支持的带版本/属性信息的传统 uasset/umap；当前以 UE4.25 实际资产验证。缺少映射的 unversioned 资源、原始 Zen 包和专用序列化格式可能报告适配错误，逐文件详情保留在 extraction.json。旧普通字符串模式继续使用原回填后端。

## 动态菜单显示映射

当标签来自变量或运行时生成时，选择“动态菜单显示映射”。CSV 只需：

```csv
source,translation
CONTINUE,继续游戏
NEW GAME,新游戏
LOAD GAME,读取游戏
Autosave,自动存档
```

填写原始资源根目录、目标资产路径筛选和引擎版本，选入此 CSV，预检后生成。Sample Project 可先以 `Widgets/SmallWidgets/UI_DisplayLabel` 为目标验证；其他菜单组件需要分别确认。原标签按大小写精确匹配，最多 64 项；未匹配的文本保留原值。

映射只插入 `Conv_StringToText` 的纯变量/属性读取位置，使用 `EqualEqual_StrStr + SelectString`；游戏内部原标签保留。复杂表达式不会重复执行，其转换点不在此模式处理范围。EX_Skip 等尚未适配的偏移结构会给出原因，保留原文件。

字体和贴图仍在字体工程/外部图像编辑流程中处理。分别生成的补丁应避免覆盖同一资产；如需合包，将最终资产按原路径汇入同一 staging 目录。资源回读通过不代表字体、布局和实际加载已通过游戏验证。



```powershell
python qa/test_structured_assets.py --exe release/2.0.4/UELocalizationExtractor.exe --assets 'PATH/SampleProject' --artifacts artifacts/verification --gui
```
