# 第三方组件 / Third-party components

[许可范围 / License scope](docs/LICENSE-NOTES.md)

以下组件的版权和许可各自保留，相关声明随程序提供。组件名称、版本、提交标识与原文许可保持原样。

The components below retain their own copyright and licenses. Their notices accompany the application; names, versions, commit identifiers and license texts remain unchanged.

| 用途 / Purpose | 组件 / Components |
| --- | --- |
| 文本提取 / Text extraction | UE4TextExtractor, Capstone, ICU |
| 容器处理 / Containers | retoc, repak, oozextract |
| 资源编辑 / Asset editing | UE4LocalizationsTool, UAssetAPI, Newtonsoft.Json, ZstdSharp.Port |
| 图形界面 / Interface | React, shadcn/ui, WebView2 |
| 项目存储 / Project storage | Microsoft.Data.Sqlite, SQLitePCLRaw, ProtectedData |
| 纹理编解码 / Textures | BCnEncoder.Net, CommunityToolkit.HighPerformance |
| 音频编解码 / Audio | Bink Audio SDK adapter |

## 来源与许可 / Provenance and licenses

- Extraction core: VD42/UE4TextExtractor, base commit 37991af3c0ec824cac31ce0eba360931707fec8d. Original MIT NON-AI license retained at [LICENSE](LICENSE); it is not standard MIT.
- retoc: vendored 0.1.5 code with UE5.8 extensions and documented integration changes, MIT. The snapshot is not asserted to equal an upstream release commit. See [retoc integration notes](third_party/retoc/WORKBENCH-CHANGES.md).
- repak: 0.2.2, source based on 71d06644 from trumank/repak, MIT OR Apache-2.0.
- oozextract: 0.5.7, MIT; pinned in Cargo.lock.
- Capstone: 5.0.7, original license and binary SHA256 in third_party/capstone.
- ICU: 69.1 headers and pinned original release libraries; Unicode license in lib/ICU-LICENSE.txt. Debug libraries are not shipped.
- React, shadcn/ui and dependencies: licenses collected in the built payload; npm lockfile retained.
- Microsoft WebView2 SDK: its own license; system Runtime required for GUI.
- Unreal Engine icon: devicons/devicon unrealengine-original.svg; identifies the target engine, no affiliation with Epic Games.
- AESDumpster: external website link only. No upstream source/signature/exclusion database is redistributed in this repository. Local scanning uses independently written C7 store decoding and container validation.

## 资源解析 / Asset parsing

Asset parsing and hash code from UE4LocalizationsTool by Amr Shaheen (2022), with Chinese extension maintenance by Bistarso Localization Team. MIT; see [UE4LocalizationsTool license](third_party/ue4-localizations/LICENSE). Ported to a headless .NET 9 library; legacy windows and AI translation are excluded. The bounded Locres editor adapter is maintained in this project. The original MIT notice is included in the executable payload.

### 结构化资源 / Structured assets

UAssetAPI 1.1.0 (MIT, atenfyr), Newtonsoft.Json 13.0.3 (MIT, James Newton-King), and ZstdSharp.Port 0.8.1 (MIT, Oleg Stepanischev) are pinned NuGet dependencies. Notices are stored in `third_party/structured-licenses` and embedded in the runtime payload. ZstdSharp upstream commit: f8ec37192fa4037b6580a80ce83c5a7664a322f7.

## 项目存储与凭据 / Project storage and credentials

Microsoft.Data.Sqlite 9.0.0 / Microsoft.Data.Sqlite.Core 9.0.0 and System.Security.Cryptography.ProtectedData 9.0.0 are provided under the MIT license by the .NET Foundation and contributors. SQLitePCLRaw (transitive dependency) uses the Apache-2.0 license; the bundled SQLite engine is in the public domain. Package-specific notices accompany the dependency license archive used by the distribution.

## 纹理编解码 / Texture encoding

BCnEncoder.Net 2.2.1 (Nominom, MIT OR Unlicense; source commit 7173400b43f18e646ba6dc924a070296638b2d9e) and CommunityToolkit.HighPerformance 8.4.0 (MIT, .NET Foundation and contributors) provide managed texture block encoding and decoding. Notices are embedded under `licenses/textures`.

## 音频编解码 / Audio codec

The Windows x64 Bink Audio adapter uses the SDK supplied with Unreal Engine 5.6. Copyright Epic Games, Inc. All Rights Reserved. It retains the applicable Unreal Engine license terms and is not relicensed under this project’s license. See [audio codec notice](third_party/audio/NOTICE.txt); the notice is embedded in the executable payload.
