# Changelog

All notable changes to **ZMUIKit (`com.zm.uikit`)** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

---

## [1.1.0] - 2026-12-27 — Capstone Release (100% Native UGUI Replacement & Out-of-the-Box Polish)

### Added
- **Full-Suite Hierarchy Right-Click One-Click Assemblies (`ZMUIMenuOptions.cs`)**:
  - Added 22 ready-to-use `GameObject -> UI -> ZMUIKit/...` creation menus covering every visual widget (`ZMText`, `ZMImage`, `ZMRawImage`, `ZMButton`, `ZMEmojiButton`, `ZMInput`, `ZMToggle`, `ZMDropdown`, `ZMSlider`, `ZMProgressBar`, `ZMEmptyRaycast`, `ZMTabGroup`, `ZMScroll`, `ZMMarquee`, `ZMPolygonImage`, `ZMEmojiPicker`, `ZMGuideMask`, `ZMRedDot`, `ZMSafeArea`, `ZMTooltip`, `ZMToast`, `ZMNavigationGroup`).
  - Automatic `1920×1080` `Canvas` + `EventSystem` + `AdditionalShaderChannels (TexCoord1|2|3)` provisioning, automatic project `TMP_FontAsset` binding, and single-step `Undo`.
- **Single-Pass SDF `ZMDropdown` + `ZMDropdownEditor` + Custom 64×64 Icon**:
  - Isolated Sub-Canvas (`overrideSorting = true`, `sortingOrder = 28500`, `TexCoord1|2|3` enabled) + full-screen 0-Overdraw `ZMEmptyRaycast` outside-click dismissal (zero root-Canvas rebuilds).
  - Automatic bottom-edge upward flip (`ComputeShouldFlipUpward`), internal option-row object pooling, automatic `ScrollRect` viewport beyond `MaxVisibleOptions`, smooth `0° <-> 180°` arrow rotation via `ZMUITickManager`, press-scale bounce, `IUIAudioPlayer` audio SPI, and Scheme A Chinese Inspector (`ZMDropdownEditor`) with custom 64×64 icon (`ZMDropdown.png`).
- **`ZMProgressBar` Interactive Slider Mode (`ZMSlider`)**:
  - Added `InteractableDrag`, `MinValue`, `HandleRect`, `WholeNumbers`, and tactile `1.15x` Q-bounce handle animation (`ZMUITickManager`, zero `Update()`), seamlessly feeding 0-GC `ZMZeroGcFormatter` text updates.
  - Added Scheme A header-integrated toggle card **`滑块拖拽交互 (Slider 模式)`** in `ZMProgressBarEditor`.
- **`ZMText` Built-In 0-GC Number Rolling (`RollNumber` / `RollNumberTo` / `SkipNumberRoll`)**:
  - Smooth Cubic Ease-Out number rolling with dirty-value & abbreviated-output guards (`ZMZeroGcFormatter` + `SetCharArray`, zero extra components, zero `Update()`, 0 B GC in Player builds, auto-unregisters from `ZMUITickManager` on finish).
- **`ZMUI (ZMUIFrameWork)` Binding Helper & Open-Source Release Facade**:
  - Added `Window -> ZMUIKit -> ZMUI Binding Helper` (`ZMUIBindHelperWindow.cs`) and Hierarchy right-click **`ZMUIKit -> Add [ZM] Bind Prefix`** for one-click `[ZM...]` prefix normalization (Undo-safe), zero-`transform.Find` `[SerializeField]` strongly-typed C# binder generation, and copyable `ZMUIFrameWork` code-generator component mapping dictionary.
  - Added repository-root `LICENSE` (MIT + Apache-2.0 Noto Emoji Lite + OFL-1.1 IBM Plex Sans Arabic attributions) and `CHANGELOG.md`.

### Performance Benchmark Summary (Verified via Automated Redline CI)
| Metric | Result |
| :--- | :--- |
| Persistent `MonoBehaviour.Update()` across all UI components | **0** (100% on-demand `ZMUITickManager`) |
| `ZMText` numeric / countdown / abbreviated / `RollNumberTo` hot-path GC | **0 B** (`char[]` + `SetCharArray`) |
| `ZMImage` / `ZMPolygonImage` `OnPopulateMesh` rebuild GC | **0 B** (`ZMVertexPool`) |
| 50+ distinct SDF `ZMImage` widgets DrawCalls | **1 DrawCall** (`ZMMaterialPool` shared material) |
| `ZMScroll` steady-state virtual recycling `OnEnable/OnDisable` churn | **0** (in-place slot handoff) |
| `ZMDropdown` / `ZMTooltip` / `ZMToast` dynamic overlay root-Canvas rebuilds | **0** (isolated Sub-Canvas + 0-Overdraw `ZMEmptyRaycast`) |

---

## [1.0.0] - 2026-12-26 — Initial GA & v3.0 Commercial Extension Suite

- Complete L4 SPI + L3 Micro-Kernel + L2 Core & 8 v3.0 Commercial Modules (`ZMToggle`, `ZMTabGroup`, `ZMProgressBar`, `ZMTooltip`, `ZMToast`, `ZMRichTextLink`, `ZMMarquee`, `ZMPolygonImage`, `ZMEmojiButton` & `<zmbtn>` inline engine) + L1 Diagnostics (`ZMUIProfilerWindow`, `ZMUIPrefabLinter`, `ZMTextGradientBakerWindow`, `ZMFontAssetBakerWindow`, `ZMEmojiFontValidator`, `ZMTmpBuildPreprocessor`, `ZMUIMigrationWizard`), Scheme A Chinese Inspectors, 5 official UPM `Samples~/`, and automated EditMode + PlayMode redline test suites.
