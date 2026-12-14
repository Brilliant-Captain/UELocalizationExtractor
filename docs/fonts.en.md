# Font workflows

[简体中文](fonts.zh-CN.md) · [Documentation](index.en.md)

## Choose the appropriate workflow

| Type | Data | Operation |
| --- | --- | --- |
| Runtime font | Glyph data in `.ufont` | Replace glyph data while preserving paths and names |
| Offline font | Font assets and atlases | Collect characters, redraw atlases and update coordinates/page references |

Follow the font resources actually referenced by the widget. Replacing runtime fonts does not rebuild offline atlases or change font references. A resource name containing `Distance` is not sufficient to identify material sampling.

## Replace runtime fonts

1. Keep the sibling `.fonts` workspace created by unpacking, or collect fonts from existing assets through Font workspace.
2. Select a TTF, OTF or UFONT replacement containing the required glyphs. Convert TTC collections to an individual font first.
3. Choose a new output directory. Originals remain under `originals`; replacements use `files` with the same relative paths and filenames.
4. Send the replacement output or its `files` directory to Patch packaging, optionally alongside translated Locres.

Recognized inputs include SFNT/OTF, length-wrapped UFONT and UFONT with preprocessed glyph geometry. Changing glyph data clears the original font's geometry cache; identical font data preserves the original contents. Original font workspaces must go through replacement before being selected for packaging.

Existing `.fonts` workspaces can be reopened directly. After checking original-file hashes, the application refreshes format recognition using its current support. There is no need to edit `fonts.json` or unpack again. Unknown or incomplete files are listed by path and reason before replacement.

The font replacement page can generate a font PAK. Whether that PAK can load independently depends on the target. When IoStore is required, use Patch packaging to generate a full triple; see [packaging](packaging.en.md).

## Rebuild offline fonts

For fixed text, collect characters from Locres, CSV, TXT or the additional-characters field. For unknown names and user input, select all BMP characters supported by the replacement font. Text outside the existing coverage requires rebuilding the atlas, not just replacing Locres.

Keep material channels, glyph size, coordinates and texture dimensions consistent. See [offline fonts](offline-fonts.en.md) for page counts, pixel budgets and character-map limits.

## Retain maintenance inputs

Keep original snapshots, replacement-font provenance, character lists, generation settings and the current patch set. Runtime fonts can share a component with translations. Keeping offline fonts separate avoids regenerating large atlases for routine text edits.
