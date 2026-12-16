# 命令行参考

[English](cli.en.md) · [文档目录](index.zh-CN.md)

GUI 与命令行共用同一个 EXE。以下 PowerShell 示例从 EXE 所在目录运行；JSON 配置以 UTF-8 保存，示例路径需替换为现有输入与新的独立输出。`UE5_6` 仅为示例版本。

```powershell
.\UELocalizationExtractor.exe --version
```

## 容器读取与解包

```powershell
.\UELocalizationExtractor.exe --inspect-containers "D:/Project/Content/Paks"
.\UELocalizationExtractor.exe --unpack "D:/Project/Content/Paks" "D:/Localization/Extracted" --version UE5_6
.\UELocalizationExtractor.exe --unpack "D:/Localization/Translation_P.pak" "D:/Localization/PakFiles" --mode pak
```

IoStore 输入默认处理同级完整容器目录，保持基础内容、global、补丁和分卷可用。`--mode pak` 只读取指定 PAK，适合普通文件提取，不代表其 IoStore 资源也已处理。可用选项：`--mode auto|pak|directory`、`--version`、`--filter`、`--language en`。加密输入用 `--aes-stdin` 从标准输入提供密钥。

## 批量提取与回填

```powershell
.\UELocalizationExtractor.exe --project batchExtract extract.json
.\UELocalizationExtractor.exe --project batchInspect rebuild.json
.\UELocalizationExtractor.exe --project batchBuild rebuild.json
```

`extract.json`:

```json
{
  "input": "D:/Localization/Extracted",
  "output": "D:/Localization/Worksheets"
}
```

`rebuild.json`:

```json
{
  "input": "D:/Localization/Extracted",
  "csv": "D:/Localization/Worksheets/Game.fixed-text.csv",
  "output": "D:/Localization/Rebuilt",
  "textMode": "strings",
  "version": "UE5_6",
  "package": "none",
  "reviewed": true
}
```

`reviewed: true` 表示词表中的非键控候选已人工核对用途，应在审阅后设置。`textMode` 可为 `strings`、`structured`、`display-map`；后两种请使用对应流程生成的词表。`package` 可为 `none`、`pak`、`iostore`；需要原容器上下文时填写 `container`。资源筛选使用 `assetFilter`，显示目标使用 `targetAssets`。

## 补丁打包

```powershell
.\UELocalizationExtractor.exe --project modInspect package.json
.\UELocalizationExtractor.exe --project modBuild package.json
```

`package.json`:

```json
{
  "fonts": "D:/Localization/ReplacedFonts/files",
  "locres": "D:/Localization/Translation/Game.locres",
  "assets": "",
  "output": "D:/Localization/TranslationPackage",
  "package": "iostore",
  "version": "UE5_6",
  "name": "TranslationFonts_P",
  "gameRoot": "SampleProject",
  "culture": "en",
  "locresName": "Game.locres"
}
```

仅打资源包时留空 `fonts`、`locres`，把 `assets` 设为保留项目层级的资源目录；仅打译文时留空 `fonts`、`assets`。`package: "iostore"` 生成同名三件套，三者一起安装。选择 `pak` 前确认目标支持独立 PAK。每次构建使用新输出目录，日常只重建变化的组件。

## 运行时字体

```powershell
.\UELocalizationExtractor.exe --project fontCollect fonts.json
.\UELocalizationExtractor.exe --project fontRead fonts.json
.\UELocalizationExtractor.exe --project fontReplace replacement.json
```

`fonts.json`:

```json
{
  "input": "D:/Localization/Extracted",
  "output": "D:/Localization/Collected.fonts"
}
```

`replacement.json`:

```json
{
  "input": "D:/Localization/Collected.fonts",
  "output": "D:/Localization/ReplacedFonts",
  "replacement": "D:/Localization/Fonts/Replacement.ttf",
  "pack": false
}
```

将替换结果的 `files` 目录交给补丁打包。离线图集使用独立的 `offlineFontScan`、`offlineFontInspect`、`offlineFontBuild` 操作，配置项见 [离线字库](offline-fonts.zh-CN.md)。

## 文本工作台与格式转换

```powershell
.\UELocalizationExtractor.exe --text-workbench text.json
```

`text.json`:

```json
{
  "input": "D:/Localization/Translation/Game.locres",
  "export": {
    "path": "D:/Localization/Translation/entries.json",
    "format": "json"
  }
}
```

```powershell
.\UELocalizationExtractor.exe --translation-format format.json
```

`format.json`:

```json
{
  "mode": "csvToPo",
  "input": "D:/Localization/Translation/entries.csv",
  "output": "D:/Localization/Translation/entries.po",
  "header": "auto",
  "normalize": true,
  "csvEncoding": "utf-8"
}
```

此处导出 JSON，保留词表身份与哈希。工作台还支持 `output` 另存、`importCsv`、`exportCsv` 和按条目 `id` 的 `edits`。完整编辑语义见 [文本说明](text.zh-CN.md)。

## 扩展静态扫描

```powershell
.\UELocalizationExtractor.exe "D:/Localization/Extracted" "D:/Localization/Tables/Game.locres" -raw-text-signatures=all -all-uexps --all-strings
```

`-raw-text-signatures` 扩大带身份布局的扫描范围，`--all-strings` 增加普通字符串候选，两者不是同一种提取。详情见 [签名说明](../RAW_TEXT_SIGNATURES.md)。结构化项目操作通常将结果写到标准输出，将进度或错误写到标准错误；脚本应检查退出码后读取对应输出文件。

## 直接导入、导出与用量查询

```powershell
./UELocalizationExtractor.exe --help
./UELocalizationExtractor.exe --text-import "D:/Localization/Source.locres" "D:/Localization/Translations.csv" "D:/Localization/Translated.locres" --dry-run
./UELocalizationExtractor.exe --text-import "D:/Localization/Source.locres" "D:/Localization/Translations.csv" "D:/Localization/Translated.locres"
./UELocalizationExtractor.exe --text-export "D:/Localization/Source.locres" "D:/Localization/Texts.txt" --format txtNames
./UELocalizationExtractor.exe --ai-usage "D:/Localization/AIProject"
./UELocalizationExtractor.exe --gui "D:/Localization/Source.locres"
```

`--text-import` 支持 CSV、TXT、含名称 TXT、工作台 JSON。`--dry-run` 仅返回数量，不写出文件；旧版 CSV 空译文默认跳过，追加 `--clear-empty` 可明确清空。标准 CSV、TXT、JSON 的空文本按空值导入。`--text-export` 可选 `csv`、`txt`、`txtNames`、`json`。

`--text-workbench` JSON 增加 `"importText": "D:/Localization/Translations.txt"` 和可选 `"clearEmpty": true`，原有 `importCsv` 继续可用。`commands` 数组可使用 `{"op":"importAll","path":"D:/Localization/Translations.csv"}`，并与撤销、重做组合。

`--ai-usage PROJECT` 接受工程目录或 `project.db`，返回 `usage`（全部历史）和 `runUsage`（本轮）；可用 `--run RUN_ID` 指定轮次。`--ai-translation` 的 JSON 输出也包含这两个字段。

Locres、Uasset、Umap 或 AI 工程可以拖到 EXE 打开；`--gui PATH` 也可打开同一输入。`--cli --help` 保留原生提取器帮助。

## 音频替换与原生加密

```powershell
./UELocalizationExtractor.exe --project audioInspect audio.json
./UELocalizationExtractor.exe --project audioBuild audio.json
```

`audio.json`:

```json
{
  "input": "D:/Project/Content/Paks/Main.utoc",
  "waves": "D:/Localization/Voices",
  "output": "D:/Localization/AudioMod",
  "name": "LocalizedAudio_P",
  "prefix": "",
  "encryption": "none"
}
```

音频流程支持 `audioInspect`、`audioBuild` 和 `audioPreview`。加密参数及标准输入密钥选项见 [原生加密](protection.zh-CN.md)。

## 音频库 CLI

`audioScan` 使用 `library` 指定已解包目录或 UTOC，返回 `catalog` 路径及条目 ID。`audioListen` 使用 `catalog` 与 `selected` 试听原声，返回 MIME 与 Base64 音频。`audioMatch` 使用 `catalog` 与 `waves` 批量匹配，返回 `picks`。将这些 `picks` 与 `catalog`、原始容器 `input`、新目录 `output` 交给 `audioInspect` / `audioBuild` 完成回填。需要加密时，用 `modBuild` 的 `packages` 指向音频输出的 `mod` 目录，在新输出目录完成统一加密。
