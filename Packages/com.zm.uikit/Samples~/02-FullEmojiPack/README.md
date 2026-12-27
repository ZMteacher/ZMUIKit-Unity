# 02 - Full Emoji Expansion Pack (3700+ Unicode 15.1 · COLRv0 / CBDT)

This sample demonstrates how to expand beyond `ZMUIKit`'s built-in ~400 KB Lite Emoji atlas (`Resources/Emoji/ZMEmoji_Lite`) to support the full **3,700+ Unicode 15.1** color Emoji catalog via hot-updated AssetBundles without bloating the initial app binary.

## Critical Engine Compatibility Rule (SFNT Guard)

Unity's embedded FreeType rasterizer supports **`COLRv0`**, **`CBDT/CBLC`**, and **`sbix`** color font tables, but **does NOT reliably render `COLRv1` or `OT-SVG` (`SVG `)** tables (resulting in blank `□` tofu boxes).

- **Recommended commercial-safe source**: Google **Noto Color Emoji (`CBDT/CBLC` build, SIL OFL 1.1 / Apache 2.0)** or **COLRv0** converted font.
- **Automatic SFNT Validator**: `ZMUIKit` automatically parses binary SFNT Table Directories via `ZMEmojiFontValidator` on font import, and this sample provides an interactive menu (`Tools -> ZMUIKit -> Samples -> Validate Color Emoji Fonts (SFNT)`) to audit all `.ttf/.otf/.ttc` fonts in your project.

## Hot-Update Async Fallback Injection

Attach `ZMFullEmojiHotUpdateLoader` (or call `ZMFullEmojiHotUpdateLoader.LoadAndInjectAsync(assetKey)`) when entering chat/social scenes to asynchronously download your `TMP_FontAsset` via `ZMUIKitServices.AssetProvider` and inject it into `TMP_Settings.fallbackFontAssets`, releasing the handle cleanly on unload.
