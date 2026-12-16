# Troubleshooting

[简体中文](troubleshooting.zh-CN.md) · [Documentation](index.en.md)

Record the application version, input type, engine version and exact message before narrowing down the issue. Successful resource processing, container generation and visible output in the target are separate stages.

| Symptom | What to check |
| --- | --- |
| No EXE after downloading | Use `win-x64.zip` and extract it fully; Source code archives contain sources |
| Blank GUI or startup failure | Windows x64, WebView2 Runtime, complete extraction and write access to the local cache |
| A single IoStore file fails to open | Matching UTOC/UCAS, partitions, base content and required global data |
| UnknownPackage or unresolved imports | Extract again with the full dependency set instead of using a lossy conversion |
| No text or only partial parsing | Engine version, property mappings and supported layouts; zero entries does not prove there is no text |
| Packaged translations do not appear | Mount location, matching triple, resource path, culture, identity/source hashes and override order |
| Some text remains untranslated | Identify whether it comes from Locres, a fixed property, a dynamic expression or an image |
| Boxes, missing glyphs or disappearing characters | Referenced fonts, runtime glyph coverage and offline character coverage |
| Blurry/misaligned glyphs or oversized atlases | Material channel, font size, coordinates, character set and pixel budget |
| No changed images during rebuild | Edit the workspace's `png` files while preserving names, paths and dimensions |
| Source-change error during text rebuild | Extract a new worksheet from current assets; preserve original hashes and avoid stale offsets |
| Truncated or incomplete AI output | Reduce batches or adjust output allowance within model capacity; check reasoning-token usage |
| Authentication, rate-limit or parameter errors | Inspect the service configuration and specific error; select supported output and reasoning settings |
| Audio is listed without playback or replacement | Check the entry's support status. Playback and rebuilding are separate capabilities; see [audio format scope](audio.en.md#formats-and-processing-scope). |
| Encryption fields are not filled automatically | Choose the actual client and an original encrypted container. Candidates need independent validation; select explicitly when several profiles pass. See [key detection](protection.en.md). |
| An encrypted MOD does not load or causes resource errors | Restore the complete original set, then check the client's key, GUID and container support. Do not keep conflicting plain and encrypted versions together. |

## Translations do not load

A Locres file's presence does not mean the target uses it. Check its full package path, loaded culture, Namespace/Key, source hash and competing patches. Applications using IoStore mounting may require a matching triple even for a translation-only patch.

Fixed strings and image lettering may bypass Locres. Preserve control fields and only change resources identified as display content.

## Resource loading errors

Close the target, remove the new patch set and restore a complete retained version. Compare base containers, global data, partitions, engine version and original references. Do not combine same-name files from different builds.

## Report a problem

Use [Issues](https://github.com/Brilliant-Captain/UELocalizationExtractor/issues) with the application and Windows versions, operation, file format, engine version and minimal relevant error text. Describe expected and observed behavior. Remove credentials, personal paths and resources unsuitable for public sharing.

[User guide](guide.en.md) · [Packaging and rollback](packaging.en.md) · [Contributing](../CONTRIBUTING.md)
