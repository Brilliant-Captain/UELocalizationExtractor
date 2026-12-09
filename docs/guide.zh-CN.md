# 操作说明（简体中文）

程序名称：虚幻引擎本地化提取器 / UELocalizationExtractor。

## 下载与启动

从 [Releases](https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/latest) 下载 win-x64.zip，完整解压后运行 EXE 或 启动.cmd。Source code ZIP 是源码；1.9.2 起的源码启动脚本可联网获取并校验对应版本程序。运行包本身可离线启动。

## 语言切换
左侧“界面语言”选择简体中文或 English，即时切换，重启后恢复上次选择。路径、源文本、键与第三方许可原文保持不变。左侧“使用说明”页同样双语。

## 自动生成待译表
在“批量回填”选择已解包资源根目录，选择新的待译表目录，点击“自动提取全部文本候选”。本次输出：

- Game.locres 和冲突分卷：有身份的资源文本。
- Game.config.locres：配置 NSLOCTEXT。
- Game.native-all.locres：输入中的 EXE/DLL 静态候选。
- Game.fixed-text.csv：固定 FText、相邻 FString、普通 FString 候选，包含回填路径、offset、source、translation 和 source_sha256。
- Game.locres.report.json / extraction.json：范围、计数、预算及本次输出。

资源目录内没有 EXE 时，资源提取页可选择附加程序。完整资源目录可能含重复技术名；工具定位全部符合静态结构的候选，不把所有候选认定为玩家可见文本。CSV 的 translation 默认空，确认用途后填写，保留其他列及换行。源哈希在回填前再次验证。

提取结束后 CSV 自动带入回填设置。选择打包类型、必要的引擎版本和原容器，先预检，再一键批量回填。新工程包括 originals、assets、translations.csv、project.json 和 package。未知格式或不匹配逐项报告，失败/取消不提交半成品。

## 字体
解包完成后自动生成同级 <输出名>.fonts。originals/<原相对路径> 保存原字体及原文件名。
“字体工程”读取它，选择一个 TTF/OTF/UFONT，再指定新的替换输出；files/<相同相对路径> 是统一替换结果，可生成 Fonts_P.pak。
支持 SFNT/OTF 和已验证的长度封装 UFONT；TTC 需先选单字体。原字体不覆盖。

## CLI

~~~powershell
.\UELocalizationExtractor.exe --inspect-containers "D:\Game\Content\Paks"
.\UELocalizationExtractor.exe --unpack "D:\Game\Content\Paks" "D:\Exports\Game"
.\UELocalizationExtractor.exe --project batchExtract settings.json
.\UELocalizationExtractor.exe --project batchInspect settings.json
.\UELocalizationExtractor.exe --project batchBuild settings.json
~~~
batchExtract 的 settings.json 只需 input 与 output（新的独立目录）；生成后翻译 csv，再将 csv 路径放进 batchInspect/batchBuild 配置。高级字段见 gui/BatchProject.cs 的 BatchConfig。直接 CLI 提取普通字符串使用 --all-strings；未提供此参数时原有保守提取行为保持一致。
