# Offline fonts

Choose **Offline fonts (Font / atlas)** in the font workspace. Glyph rendering, asset rebuilding, and packaging are built in; Unreal Engine and Python are not required.

1. Select the original unpacked assets and engine version. Retain the `Project/Content` hierarchy, or select the `Content` folder directly.
2. Scan offline fonts and select the resources to rebuild.
3. Choose a TTF, OTF, or UFONT file containing the required glyphs.
4. Supply translated Locres, CSV, or TXT content, or enter additional characters. Basic Latin characters are retained automatically.
5. Choose a new output folder, run preflight, and generate assets or a font patch.

Automatic sampling preserves the original atlas channel: Alpha coverage, grayscale coverage, or grayscale distance field. A resource name containing Distance does not establish its sampling mode. Change the mode manually only when the material requires it.

A font size of 0 retains the original size. Increase the atlas size or reduce the font size if glyphs exceed capacity. Missing required glyphs stop generation.

Legacy offline Font resources use 16-bit character maps. Supplementary-plane characters are listed separately; disable skipping for strict handling. Conventional inline, single-mip atlases are supported. Separate atlas packages, virtual textures, and other layouts are identified with compatibility details.

Outputs contain `originals`, rebuilt `assets`, `atlases` previews, and the selected `mod` files. Keep the IoStore companion files together.

Use **Use for patch packaging** to add the output as additional assets and combine it with translations and runtime fonts. Runtime UFONT replacement and offline font rebuilding remain separate workflows.
