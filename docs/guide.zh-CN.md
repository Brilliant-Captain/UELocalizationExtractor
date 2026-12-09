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

## 翻译格式转换

左侧 **翻译格式** 是独立的 CSV / PO 工具页。内置格式转换，无需安装 Python 或 Translate Toolkit。

1. 选择 **CSV 转 PO**，打开 UnrealLocres 导出的 CSV。无表头时三列依次为 Key、SourceString、TranslationString；有表头时自动识别列名，也支持 Context/Source/Target 和单独的 Namespace 列。
2. 默认同时将裸 Key 修正为 ,Key，将 Namespace::Key 修正为 Namespace,Key；已有逗号格式保持原样。需要保留原上下文时取消勾选。
3. 输出位置留空会自动另存到输入文件旁，避开已有文件名；也可指定一个新 .po 文件。生成 UTF-8 无 BOM 的标准 PO，支持中文、CSV 引号、多行原文和空译文。
4. 已有 PO 可选择 **PO 上下文修正**。仅调整活动条目的 msgctxt，保留原 BOM、换行、注释、复数和译文。输出默认使用 .normalized.po。

结果页显示输出条目、已修正上下文、已有译文、合并重复条目和跳过空原文，并可打开结果目录。CSV 中同 Key 且原文、译文完全一致的条目会合并；同 Key 内容冲突或 PO 修正导致身份碰撞时会报错。无有效原文、格式错误和无效编码会报错，不会留下部分输出。输入文件上限为 256 MiB，CSV 最多一百万条。

此页面用于带 Unreal Key 的本地化词表；批量回填生成的偏移工作表仍在批量回填页处理。格式转换不会自动翻译文字，也不会直接生成 locres。

命令行也可使用同一转换模块：

~~~powershell
.\UELocalizationExtractor.exe --translation-format settings.json
~~~

settings.json 示例：

~~~json
{
  "mode": "csvToPo",
  "input": "C:/Localization/Game.csv",
  "output": "",
  "header": "auto",
  "normalize": true
}
~~~

mode 可为 csvToPo 或 normalizePo；header 可为 auto、present、absent。输出以 JSON 报告返回，支持 Ctrl+C 取消。

CSV 输入编码默认为 UTF-8；旧中文 CSV 可在页面选择 GB18030，命令行对应 csvEncoding: "gb18030"。PO 修正使用 UTF-8，转换输出统一为 UTF-8。

## 译文与字体补丁打包

左侧“补丁打包”页把翻译完成的 locres 与批量替换后的字体合并为一个 MOD 工程。

1. 在“字体工程”完成批量替换后，点击 **用于补丁打包**；或在新页面选择替换输出目录、其中的 files 目录。
2. 选择翻译完成的 locres 和一个新的独立输出目录。
3. 默认识别字体目录中的游戏顶层名，排除 Engine。若有多个游戏顶层名或仅有 Engine 字体，手动填写原游戏顶层名；已有完整顶层名时，该字段控制译文目录，字体路径保持原样。
4. 默认译文路径为 **游戏顶层名/Content/Localization/Game/en/Game.locres**。输入文件可使用其他名字；语言目录和目标文件名可按游戏原路径调整。
5. 选择 **单 PAK** 或 **IoStore 三件套**。IoStore 必须选择游戏对应引擎版本。预览补丁内容，检查目标层级与字体清单，再生成。

输出工程包含 files（合并后的游戏层级）、mod（可安装补丁）、patch.json（路径与 SHA256 清单）、INSTALL.txt。单 PAK 仅生成一个补丁 PAK；IoStore 生成同名 PAK、UTOC、UCAS，locres 和 ufont 作为普通文件存入配套 PAK，IoStore 容器携带所选版本的容器元数据。将 mod 目录中的全部补丁文件一起放入游戏的 Content/Paks/~mods；实际加载取决于游戏的 MOD 支持和原路径、语言、版本匹配。

原译文与字体保持完整。生成时重新预检，复制及打包后核对文件，失败或取消时清理暂存工程。fonts.json 原字体工程需要先执行替换。

CLI 使用 --project modInspect settings.json 预检，--project modBuild settings.json 打包：

~~~json
{
  "fonts": "D:/Localization/FontOutput",
  "locres": "D:/Localization/translated.locres",
  "output": "D:/Localization/MyMod",
  "package": "pak",
  "version": "",
  "name": "LocalizationFonts_P",
  "gameRoot": "",
  "culture": "en",
  "locresName": "Game.locres"
}
~~~

IoStore 设置 package 为 iostore、version 为游戏版本（例如 UE5_3）。补丁名使用字母、数字、下划线或横线，并以 _P 结尾。UE4_25/UE4_26 使用对应兼容的 PAK 索引格式。

若替换结果的 files 中直接以 Content 开始，请填写原游戏顶层名；程序会在 Content 前补全该层，避免把 files 当作游戏名。
