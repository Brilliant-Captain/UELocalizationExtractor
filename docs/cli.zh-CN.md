# 命令行参考

[English](cli.en.md) · [文档目录](index.zh-CN.md)

GUI 与 CLI 共用同一个 EXE。以下 PowerShell 示例从程序所在目录执行，配置文件使用 UTF-8；将示例路径替换为已有输入和新的独立输出。`UE5_6` 仅为示例版本。

## 通用命令

```powershell
.\UELocalizationExtractor.exe --help
.\UELocalizationExtractor.exe --version
.\UELocalizationExtractor.exe --gui "D:/Localization/Source.locres"
.\UELocalizationExtractor.exe --cli --help
```

`--gui PATH` 或将文件拖到 EXE，可打开 Locres、Uasset、Umap 或 AI 工程。结构化命令通常将 JSON 结果写到标准输出、进度或错误写到标准错误；脚本应先检查退出码，再读取输出文件。

## 容器读取与解包

```powershell
.\UELocalizationExtractor.exe --inspect-containers "D:/Project/Content/Paks"
.\UELocalizationExtractor.exe --unpack "D:/Project/Content/Paks" "D:/Localization/Extracted" --version UE5_6
.\UELocalizationExtractor.exe --unpack "D:/Localization/Translation_P.pak" "D:/Localization/PakFiles" --mode pak
```

IoStore 输入默认处理同级完整容器目录，保持基础内容、global、补丁和分卷可用。`--mode pak` 只读取指定 PAK，适合普通文件提取，不代表其 IoStore 资源也已处理。可用选项：`--mode auto|pak|directory`、`--version`、`--filter`、`--language en`。加密输入用 `--aes-stdin` 从标准输入提供密钥。

## 字体工程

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

## 资源提取与批量回填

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

### 扩展静态扫描

```powershell
.\UELocalizationExtractor.exe "D:/Localization/Extracted" "D:/Localization/Tables/Game.locres" -raw-text-signatures=all -all-uexps --all-strings
```

`-raw-text-signatures` 扩大带身份布局的扫描范围，`--all-strings` 增加普通字符串候选，两者不是同一种提取。详情见 [签名说明](../RAW_TEXT_SIGNATURES.md)。

## 文本工作台与格式转换

### 直接导入与导出

```powershell
.\UELocalizationExtractor.exe --text-import "D:/Localization/Source.locres" "D:/Localization/Translations.csv" "D:/Localization/Translated.locres" --dry-run
.\UELocalizationExtractor.exe --text-import "D:/Localization/Source.locres" "D:/Localization/Translations.csv" "D:/Localization/Translated.locres"
.\UELocalizationExtractor.exe --text-export "D:/Localization/Source.locres" "D:/Localization/Texts.txt" --format txtNames
```

`--text-import` 支持 CSV、纯 TXT、含名称 TXT 和工作台 JSON。`--dry-run` 只返回数量，不写输出；旧版 CSV 默认跳过空译文，`--clear-empty` 明确清空。标准 CSV、TXT 和 JSON 按空值导入。导出格式为 `csv`、`txt`、`txtNames`、`json`。

### 工作台配置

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

工作台 JSON 支持 `input`、`output`、`importText`、`importCsv`、`exportCsv`、`export` 和按条目 `id` 的 `edits`。导入可设置 `clearEmpty`；`commands` 可使用 `{"op":"importAll","path":"D:/Localization/Translations.csv"}`，并与撤销、重做组合。详见[文本编辑与格式](text.zh-CN.md)。

### 格式转换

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

## AI 项目与用量

```powershell
.\UELocalizationExtractor.exe --ai-translation ai.json
.\UELocalizationExtractor.exe --ai-usage "D:/Localization/AIProject"
```

`--ai-translation` 处理 AI 工程配置。`--ai-usage` 接受工程目录或 `project.db`，返回完整历史的 `usage` 和本轮 `runUsage`；`--run RUN_ID` 可指定轮次。`--ai-translation` 输出也包含这两个总计。项目与预算说明见 [AI 翻译](ai-translation.zh-CN.md)。

`ai.json`:

```json
{
  "project": "D:/Localization/AIProject",
  "input": "D:/Localization/Source.locres",
  "commands": []
}
```

该配置创建或读取本地工程；空 `commands` 不发送模型请求。模型与任务命令在配置完成后按需要添加。

## 音频库与替换

### 扫描、试听与匹配

```powershell
.\UELocalizationExtractor.exe --project audioScan library.json
```

`library.json`:

```json
{
  "library": "D:/Localization/Extracted",
  "input": "D:/Project/Content/Paks/Main.utoc"
}
```

`audioScan` 使用 `library` 指定已解包目录或 UTOC，返回 `catalog` 路径及条目 ID。`audioListen` 使用 `catalog` 与 `selected` 试听原声，返回 MIME 与 Base64 音频。`audioMatch` 使用 `catalog` 与 `waves` 批量匹配，返回 `picks`。将这些 `picks` 与 `catalog`、原始容器 `input`、新目录 `output` 交给 `audioInspect` / `audioBuild` 完成回填。

### 预检与生成

```powershell
.\UELocalizationExtractor.exe --project audioInspect audio.json
.\UELocalizationExtractor.exe --project audioBuild audio.json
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

原声使用 `audioListen`，已指定的替换音频使用 `audioListenReplacement`；`audioPreview` 直接读取指定 WAV。音频格式和源容器关联说明见[音频库与替换](audio.zh-CN.md)。

## 补丁打包

### 从资源构建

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

### 已有 MOD 与原生加密

```powershell
.\UELocalizationExtractor.exe --project modBuild protected.json
```

`protected.json`:

```json
{
  "packages": "D:/Localization/AudioMod/mod",
  "output": "D:/Localization/ProtectedMod",
  "encryption": "aes256",
  "keyMode": "auto",
  "keyExe": "D:/Project/Game.exe"
}
```

`packages` 接收已有 MOD 目录，与 `fonts`、`locres`、`assets` 分开使用。自动模式定位 Shipping 和原始容器，独立校验后读取密钥与 GUID；可用 `keyReference` 明确指定原包。`modDetectKey` 单独返回识别结果，其 JSON 含密钥，应妥善保管。

高级手动模式使用 `keyMode: "manual"` 与 `keyGuid`；`--encryption-key-stdin` 从标准输入读取密钥。音频输入的读取密钥使用 `--source-aes-stdin`；同时启用时，依次输入源容器密钥、输出加密密钥。加载条件见[原生加密](protection.zh-CN.md)，安装与回退见[打包维护](packaging.zh-CN.md)。
