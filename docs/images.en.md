# Image localization

[简体中文](images.zh-CN.md) · [Documentation](index.en.md)

The image workbench scans unpacked assets, exports PNGs and rebuilds edited textures in a separate output folder. Unreal Editor and external texture converters are not required.

1. Unpack the assets. In **Image localization**, choose the asset folder and matching engine version. Retain the original project, Content and plugin hierarchy.
2. Select **Scan all images**. Browse thumbnails, open enlarged previews, or search asset names and paths. The default candidate filter uses names and directories, without OCR; choose **All images** to browse every texture.
3. Select images and a new output folder, then export PNGs. The image project contains `textures.json`, `originals` and `png`.
4. Edit files under `png` with Photoshop or another editor, retaining each file's name, path and dimensions. Preserve the Alpha channel when transparency is needed.
5. Under **Import edited PNGs**, choose the image project and a new output folder, then generate replacements. Only changed PNGs are rebuilt, including their original mip chains.
6. Continue to MOD packaging. Choose PAK or the appropriate IoStore version; translations and fonts are optional. Install all matching companion files from the generated `mod` folder together.

Keep the complete image project, including its original resource snapshots. Each generation uses a new output directory. To combine multiple replacement resource sets, place them under a shared asset directory with their original hierarchy and resolve duplicate paths before packaging.

## Compatibility

- Adapted cooked Windows Texture2D layouts with inline or separate bulk data.
- DXT1, DXT3, DXT5, BC4, BC5, BC7, BGRA8, RGBA8, G8 and R8 pixel formats.
- Original package metadata, references, asset paths, compression format and stored mip levels are retained. Replacements currently require matching dimensions.
- When cooking removed higher-resolution mips, PNG dimensions follow the highest stored mip.
- Virtual textures, cubes, arrays, volumes, some legacy offset layouts and custom serialization require separate adapters. Assets with missing companion data are also marked as other layouts.
- Up to 32 megapixels per image, 10,000 discovered textures and 2,000 exported images per operation. Split large collections into batches.
- Final placement, material appearance and MOD loading depend on the target application.

[Packaging and component maintenance](packaging.en.md) · [Troubleshooting](troubleshooting.en.md)
