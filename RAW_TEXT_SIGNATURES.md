# 扩展资产签名 / Extended asset signatures

[中文目录](docs/index.zh-CN.md) · [English index](docs/index.en.md)

## 简体中文

资源提取支持对已识别的 FText 与字符串表布局进行扩展扫描。使用 `-raw-text-signatures=all`，或提供逗号分隔的字节字符串列表，选择需要扩展处理的资源。命令示例见下方。

签名用于选择扫描范围，不会生成虚构的命名空间、键或译文。扩大范围后应核对输出来源与身份冲突。

无键与普通 FString 候选使用“批量回填 → 自动提取全部文本候选”，或单独的 `--all-strings` 参数。先确认显示用途，再填写译文。

## English

The regular extraction UI supports an extended scan for recognized FText and string-table layouts. CLI users can enable it for all asset files:

~~~powershell
.\UELocalizationExtractor.exe "D:\Exports" "D:\Tables\Game.locres" -raw-text-signatures=all -all-uexps
~~~

To limit this scan to assets containing particular byte strings, use a comma-separated signature list:

~~~powershell
.\UELocalizationExtractor.exe "D:\Exports" "D:\Tables\Game.locres" -raw-text-signatures=MyAssetType,AnotherType
~~~

Signatures select which assets receive extended identity-based parsing. They do not define translation text or invent namespace/key values. Broad signatures increase the scan scope; inspect the output report for sources and conflicts.

For unkeyed and ordinary FString candidates, use **Batch translation → Extract all text candidates** or the separate --all-strings CLI option. Review ordinary strings before translating them.
