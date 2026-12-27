# ZMUIKit Optional Samples (`Samples~/`)

Per Unity Package Manager (UPM) convention, the trailing tilde (`~`) hides this directory from default asset import and compilation so optional demos, large assets, and third-party adapters never pollute a host project unless explicitly imported via **Window -> Package Manager -> ZMUIKit -> Samples**.

## Official Sample Packs (Registered in `package.json`)

1. **`01-ShowcaseDemo/`** — Lightweight one-click dual-tab interactive showcase (`ZMText`, `ZMButton`, `ZMImage` SDF, `ZMInput`, `ZMLoopScrollView`, `ZMRedDot`, `ZMGuideMask`).
2. **`02-FullEmojiPack/`** — Full Unicode 15.1 `COLRv0` / `CBDT` color Emoji hot-update loader + SFNT binary table validator (`ZMEmojiFontValidator.cs`).
3. **`03-ArabicRTL-Demo/`** — Runtime Arabic / Chinese / English dynamic language switching, hot font swapping, and BiDi mixed rich-text showcase.
4. **`04-ZMUI-ZMAsset-Bridge/`** — Complete `ZMUI` automated window codegen rule templates (`[ZMText]`..`[ZMRedDot]`), `SmartShowHide` visibility/asset scope bridge, and `ZMAssetProvider : IUIAssetProvider`.
5. **`05-ThirdParty-Adapters/`** — Macro-guarded drop-in SPI adapters for Addressables, YooAsset, Unity Localization, DOTween, LitMotion, Wwise, and FMOD.
