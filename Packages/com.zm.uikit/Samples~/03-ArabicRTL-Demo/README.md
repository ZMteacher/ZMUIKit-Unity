# 03 - Arabic RTL & Globalization Demo

Demonstrates runtime dynamic switching across **Arabic (`ar-SA`)**, **Simplified Chinese (`zh-CN`)**, and **English (`en-US`)** with:

- Zero-plugin contextual Arabic 4-form shaping + mandatory Lam-Alef ligatures (`لا` / `لأ` / `لإ` / `لآ` / connected `ﻼ`) via `ZMArabicPreprocessor`;
- Lightweight BiDi reordering preserving embedded LTR English names (`VIP 8`), signed numbers (`+1250`), and TMP rich-text tags (`<color>`, `<sprite>`);
- Runtime hot font swapping through `IUILocalizationBridge.GetFontAssetKey` + `ZMUIKitServices.AssetProvider`;
- Seamless alignment mirroring (`TextAlignmentOptions.Left` <-> `TextAlignmentOptions.Right`).

## Quick Start

1. Import this sample via Package Manager.
2. Run **`Tools -> ZMUIKit -> Samples -> Generate Arabic RTL Demo Scene`** and press **Play**.
3. Click **English / 中文 / العربية** buttons to test live language & BiDi switching.
