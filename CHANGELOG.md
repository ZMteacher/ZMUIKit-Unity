# Changelog

All notable changes to `com.zm.uikit` will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.1.0] - 2026-12-27

Capstone release completing 100% native UGUI replacement, out-of-the-box Hierarchy assembly menus, built-in 0-GC numeric rolling, and `ZMUI` framework binding tooling.

### Added
- **Full-Suite Hierarchy Creation Menus (`ZMUIMenuOptions.cs`)**: 22 ready-to-use `GameObject -> UI -> ZMUIKit/...` one-click component assemblies with automatic `1920×1080` `Canvas` + `EventSystem` + `TexCoord1|2|3` provisioning, default `TMP_FontAsset` binding, and single-step `Undo`.
- **Single-Pass SDF `ZMDropdown` & `ZMDropdownEditor`**: Isolated Sub-Canvas (`overrideSorting = true`, `TexCoord1|2|3`), 0-Overdraw `ZMEmptyRaycast` outside-click dismissal, automatic bottom-edge upward flip, pooled option rows, auto `ScrollRect` overflow, smooth `0° <-> 180°` `ZMUITickManager` arrow rotation, Scheme A Chinese Inspector, and custom 64×64 icon (`ZMDropdown.png`).
- **`ZMProgressBar` Interactive Slider Mode (`ZMSlider`)**: Optional `InteractableDrag`, `MinValue`, `HandleRect` tracking & `1.15x` Q-bounce (`ZMUITickManager`), `WholeNumbers` snapping, and Scheme A header-integrated toggle card **`滑块拖拽交互 (Slider 模式)`**.
- **`ZMText` Built-In 0-GC Number Rolling**: `RollNumber`, `RollNumberTo`, and `SkipNumberRoll` with Cubic Ease-Out, dirty-value & abbreviated-string guards, zero persistent `Update()`, and 0 B GC in Player builds.
- **`ZMUI (ZMUIFrameWork)` Binding Helper (`ZMUIBindHelperWindow.cs`)**: `Window -> ZMUIKit -> ZMUI Binding Helper` + Hierarchy right-click `ZMUIKit -> Add [ZM] Bind Prefix` for Undo-safe `[ZM...]` prefix normalization, zero-`transform.Find` `[SerializeField]` C# binder generation, and copyable `ZMUIFrameWork` component mapping dictionary.

### Performance Benchmark Summary
- **0 persistent `Update()`** across all 25 runtime UI components.
- **0 B GC** across `ZMText` formatting & `RollNumberTo`, `ZMImage`/`ZMPolygonImage` mesh rebuilds, and `ZMScroll` steady-state in-place recycling.
- **1 DrawCall** across 50+ distinct SDF `ZMImage` widgets (`ZMMaterialPool`).
- **0 root-Canvas rebuilds** when expanding `ZMDropdown`, popping `ZMTooltip`, or stacking `ZMToast` (isolated Sub-Canvases).

## [1.0.0] - 2026-12-26

First official General Availability (GA) release of **ZMUIKit (`com.zm.uikit`)**, completing the full v1.0–v2.0 architecture specification.

### Added
- **ZMText Rich-Text Safe 0-Update Typewriter & `1×32` LUT Gradient Baker**:
  - Completed `ZMText.PlayTypewriter(charsPerSecond, onComplete)` / `SkipTypewriter()` with automatic rich-text tag skipping (`<color>`, `<b>`, `<sprite>`), `IsTypewriting` state, `SetAbbreviatedNumber` spec alias, and automatic `ZMUITickManager` unregistering on finish or `OnWindowVisibilityChanged(false)`.
  - Added `Window -> ZMUIKit -> Text Gradient LUT Baker` (`ZMTextGradientBakerWindow.cs`) baking any 3-stop/5-stop `Gradient` into a `1×32` PNG LUT and generating a `_FaceTex`-bound TMP `Material Preset` (zero vertex doubling).
  - Added `ZMTextStylePresetEditor` with one-click **`Apply to Open Scenes & Prefabs`** global style propagation.
- **GPU Overdraw Heatmap Preview & Pre-Build JSON Audit Pipeline**:
  - Added `Shaders/Debug/ZMUI_Overdraw.shader` (`Blend One One`) and one-click non-destructive **GPU Overdraw Heatmap Preview** with 3-tier color legend (`1~2` Safe Blue-Green, `3~4` Warning Orange-Yellow, `5+` Critical Bright Red) in `Window -> ZMUIKit -> UI Profiler`.
  - Upgraded `ZMTmpBuildPreprocessor` (`IPreprocessBuildWithReport` + `IPostprocessBuildWithReport`) with static `LocalizationKey` scanning, Emoji region-flag compliance audit, redundant `RaycastTarget` statistics, structured JSON output (`Logs/ZMUIKit-BuildAudit.json`), and manual **`Window -> ZMUIKit -> Run Pre-Build Audit`** menu.
- **SFNT Color Emoji Font Validator (`ZMEmojiFontValidator`)**:
  - Binary SFNT / TTC Table Directory parser automatically verifying imported `.ttf`/`.otf`/`.ttc` fonts — accepting `COLRv0`, `CBDT/CBLC`, and `sbix`, while blocking Unity-FreeType-incompatible `COLRv1` and `OT-SVG` (`SVG `) tables with actionable diagnostics.
- **ZMUI × ZMAsset Runtime Synergy Scopes**:
  - Added `Runtime/Synergy/ZMWindowAssetScope.cs` (`IZMWindowAssetScope` / `ZMWindowAssetScope`) and automatic handle tracking in `ZMImage`, `ZMRawImage`, and `ZMText` for leak-free bulk release on window destroy/recycle, alongside enhanced `ZMWindowVisibilityScope`.
- **Five Official UPM `Samples~/` Extension Packs (Registered in `package.json`)**:
  - `01-ShowcaseDemo` — One-click dual-tab interactive demo scene generator & controller.
  - `02-FullEmojiPack` — Full Unicode 15.1 `COLRv0/CBDT` hot-update fallback loader & SFNT validator menu.
  - `03-ArabicRTL-Demo` — Runtime `ar-SA` / `zh-CN` / `en-US` dynamic language switching & BiDi showcase.
  - `04-ZMUI-ZMAsset-Bridge` — `ZMUI` automated window codegen rules (`[ZMText]`..`[ZMRedDot]`), `SmartShowHide` scope bridge, and generation-guarded `ZMAssetProvider`.
  - `05-ThirdParty-Adapters` — Macro-guarded SPI templates for Addressables, YooAsset, Unity Localization, DOTween, LitMotion, Wwise, and FMOD.
- **Golden CI Gate Test Suite & Release Workflow**:
  - Expanded automated EditMode + PlayMode suites with strict 0-GC `ZMText` + `ZMImage` assertions, 50-node `ZMImage` 1-DrawCall shared-material batching assertion, SFNT `COLRv1`/`OT-SVG` validator tests, rich-text typewriter skip tests, Synergy scope suspend/bulk-release tests, and 5-cycle No-Domain-Reload `SubsystemRegistration` reset tests.
  - Added official package `README.md`, `Documentation~/ZMUIKit-Manual.md`, and `.github/workflows/upm-release.yml` automated `upm` subtree split & redline CI workflow.
- **Previously Delivered Core & Commercial Foundation Included in 1.0.0**:
  - `ZMText` 2-Pass Pure Outer SDF Outline & Shadow (`ZMTextOutlineMode.Outer / Center / Inner`, `ZMTMP_SDF_Outer2Pass.shader`, `ZMMaterialPool` hash-pooling, fallback `TMP_SubMeshUI` sync, `ZMTextEditorGuard`).
  - `ZMFontAssetBakerWindow` multi-language TMP SDF Font Baker, `ZMArabicPreprocessor` (contextual 4-form + Lam-Alef + BiDi), `ZMEmoji_Lite` built-in full-color Emoji pack, `ZMEmojiPicker`, `ZMButton`, `ZMEmptyRaycast`, `ZMImage` / `ZMRawImage` single-pass SDF + mirror symmetry, `ZMInput` (grapheme limit + Android IME detection), `ZMSafeArea`, `ZMScroll` (10,000+ variable-height 0-GC virtualized list), `ZMGuideMask`, `ZMRedDotTree` / `ZMRedDot`, `ZMNavigationGroup`, `ZMUIMigrationWizard`, and 14 custom semantic component icons & Inspectors.
