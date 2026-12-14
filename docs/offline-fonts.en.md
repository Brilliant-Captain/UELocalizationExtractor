# Offline fonts

[简体中文](offline-fonts.zh-CN.md) · [Documentation](index.en.md)

Choose **Offline fonts (Font / atlas)** in the font workspace. Glyph rendering, asset rebuilding, and packaging are built in; Unreal Engine and Python are not required.

1. Select the original unpacked assets and engine version. Retain the `Project/Content` hierarchy, or select the `Content` folder directly.
2. Scan offline fonts and select the resources to rebuild.
3. Choose a TTF, OTF, or UFONT file containing the required glyphs.
4. Choose character coverage. Fixed text uses Locres, CSV, TXT, or additional characters. Dynamic names and user input can use all BMP characters supported by the replacement font.
5. Usable original characters are retained and redrawn with the replacement font by default. Missing glyphs are listed with their code points and stop generation. Disable retention only when the selected character set is sufficient.
6. Automatic planning is selected by default: it chooses atlas dimensions, calculates page counts, and reserves memory headroom when setting the budget. Use manual settings for specific constraints.
7. Choose a new output folder, run preflight, and generate assets or a font patch.

Automatic sampling preserves the original atlas channel: Alpha coverage, grayscale coverage, or grayscale distance field. A resource name containing Distance does not establish its sampling mode. Change the mode manually only when the material requires it.

A font size of 0 retains the original size. Glyphs are paged automatically, with a page reference for every character. Preflight shows original and required character counts, generated pages, and uncompressed pixel bytes per font. Adjust coverage, atlas dimensions, font size, or budgets when limits are exceeded.

In dynamic mode, character files and additional characters are optional. Supplied text is merged into the required set.

Automatic planning compares atlas sizes from 256 to 8192, balancing pixel usage and page count. It reserves headroom from available physical memory and caps the raw pixel budget at 1024 MiB.

Each page supports up to 8192×8192 pixels. The page limit is 1–256 and the pixel budget per font is 1–1024 MiB. The budget measures raw pixels in newly generated pages, not archive size or peak rendering memory. Unchanged original atlas references and exports are retained for compatibility with existing references.

Dynamic coverage reads the font character map without enumerating possible names. It still depends on the replacement font. Complex shaping, combining sequences, and characters outside 16-bit mappings generally need runtime fonts with suitable shaping and fallback. This mode does not convert the rendering path of text components.

Legacy offline Font resources use 16-bit character maps. Supplementary-plane characters are listed separately; disable skipping for strict handling. Conventional inline, single-mip atlases are supported. Separate atlas packages, virtual textures, and other layouts are identified with compatibility details.

Outputs contain `originals`, rebuilt `assets`, `atlases` previews (multiple pages use names such as `.page-001.png`), and the selected `mod` files. Keep the IoStore companion files together.

Use **Use for patch packaging** to add the output as additional assets and combine it with translations and runtime fonts. Runtime UFONT replacement and offline font rebuilding remain separate workflows.

For command-line configurations, set `automaticLayout: true` to enable automatic planning. Existing configurations without this field retain their manual settings.

[Packaging and component maintenance](packaging.en.md) · [Troubleshooting](troubleshooting.en.md)
