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

## 动态菜单显示映射：自动发现

选择“动态菜单显示映射”，填写原始资源根目录、引擎版本和新的待译表输出目录。**目标控件路径筛选可以留空**，点击“自动发现菜单文本与控件”。

扫描后生成 `Game.display-map.csv`（去重标签、空译文、来源资产、候选类型）与 `display-targets.json`（支持的入口、所在函数、原资源哈希及适配失败详情）。界面列出可勾选的目标控件；填写 CSV 的 translation，预检后生成。已有 source/translation CSV 也可直接使用，路径留空时自动定位支持的转换入口。

标签候选来自静态控件属性与控件蓝图字符串。它们并非已证明流入某一控件的完整数据流，可能含调试文字，需要复核。大小写不同的标签保持独立。动态拼接、玩家存档或网络响应产生的文本可能未被收录。

原来的 64 项是深层嵌套表达式的实现保护阈值，并非 Unreal 上限。2.0.6 使用分组 SelectString/BooleanOR 表达式，嵌套深度随条目数近似按对数增长。固定 64 项限制已移除，改为按生成指令实际大小检查：单转换点 1 MiB、单资产合计 4 MiB；超出时提示按控件分组。此预算属于工具保护值。运行时仍有字符串比较开销，建议选择必要的控件与标签。

映射应用于纯变量、属性及结构体成员读取的 Conv_StringToText 入口，保留原始逻辑标识。复杂调用、尚未适配的相对跳转结构仍需专项处理。扫描与重建成功不代表所有运行时文字已覆盖。

字体和贴图仍在字体工程/外部图像编辑流程中处理。分别生成的补丁应避免覆盖同一资产；如需合包，将最终资产按原路径汇入同一 staging 目录。资源回读通过不代表字体、布局和实际加载已通过游戏验证。



```powershell
python qa/test_structured_assets.py --exe release/2.0.4/UELocalizationExtractor.exe --assets 'PATH/SampleProject' --artifacts artifacts/verification --gui
```

2.0.8 补齐书籍控件的结构体成员读取：UI_StructReader 的 FullTitle 与 Text1/Text2/Text3 字段可被自动发现并应用映射。表行查询已经在原流程中完成，适配只复制字段读取；带函数调用的结构表达式继续保持未适配提示。
