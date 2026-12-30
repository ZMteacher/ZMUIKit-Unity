# ZMUIKit (`com.zm.uikit`)

> **High-performance, zero-GC, globalization-ready Unity UI atomic component suite** with single-pass SDF rendering, out-of-the-box full-color Emoji, Arabic RTL/BiDi shaping, pure outer text outline (zero face erosion · 1-Pass default / 2-Pass optional for cursive Arabic), 21 core & commercial UI widgets, and 9 editor diagnostic tools (**MIT License**).

[![Unity](https://img.shields.io/badge/Unity-2021.3%2B%20%7C%202022.3%20LTS%20%7C%20Unity%206-black.svg)](https://unity.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE.md)
[![Version](https://img.shields.io/badge/UPM-1.1.0-brightgreen.svg)](package.json)
[![Zero DLL](https://img.shields.io/badge/Dependencies-0%20Third--Party%20DLL-0EA5E9.svg)](package.json)

---

## Why ZMUIKit?

`ZMUIKit` provides industrial-grade atomic UI components and editor workflows **without imposing a UI window framework** (compatible with any MVC / MVP / MVVM / ECS architecture and natively integrated with `ZMUI v2.0`):

- **Zero persistent `Update()`**: All animations, typewriters, rolling numbers, long-press repeats, smooth scrolls, and keyboard monitors run on demand via `ZMUITickManager` (`enabled = false` when idle).
- **Zero-GC hot paths**: `ZMText.SetInt / SetFloat / SetCountdown / SetAbbreviated / RollNumberTo` write into reusable `char[]` buffers via TMP `SetCharArray`; `ZMImage` / `ZMRawImage` / `ZMPolygonImage` / `ZMGuideMask` mesh rebuilds rent from `ZMVertexPool`; `ZMLoopScrollView` runs `O(log N)` prefix-sum binary search with per-template-bucket in-place handoff (`Mono 0.0 B/f`) and `O(addCount)` zero-flicker `AppendItems`.
- **1-DrawCall dynamic SDF styling & explicit 1-Pass / 2-Pass text outline**: `ZMImage` / `ZMRawImage` pack per-corner radii, circle/capsule, SDF outline, anti-aliased edge feathering, grayscale, and H/V symmetry mirroring into `TexCoord1~3` (`50+` heterogeneous widgets batch into **1 DrawCall**). `ZMText` offers a clear 4-tier outline architecture via `ZMMaterialPool` (with CJK Fallback submesh sync & shared-material tamper protection): **default `Outer` (1-Pass)** applies positive `_FaceDilate` compensation on the native 1-Pass SDF shader (**0% face erosion, strictly 1 Pass**) covering 95% of CJK/Latin/numeric UI, while optional **`OuterTwoPass` (2-Pass)** renders layered outline-base + full-face-top to eliminate inter-glyph cutting seams on cursive Arabic ligatures and tightly overlapping headings, alongside 1-Pass `Center` and `Inner`.
- **Globalization out of the box**: Built-in ~400 KB full-color Emoji (`ZMEmoji_Lite`), `\uFE0F` stripping, SFNT `COLRv0 / CBDT` validation (blocking `COLRv1` / `OT-SVG`), region-flag compliance filter, contextual Arabic 4-form + `Lam-Alef` + BiDi preprocessor, and `StringInfo` grapheme-safe `ZMInput` with iOS/Android (`DecorView` fallback) soft-keyboard avoidance.
- **Zero third-party DLLs & Hot-update ready**: Pure C# + HLSL, full `SubsystemRegistration` No-Domain-Reload resets, and complete IL2CPP / HybridCLR `link.xml`.

---

## Complete Feature Overview

### 1. Core & Form Components (11)

- **`ZMText`**: Pure outer outline (zero face erosion · 1-Pass default `Outer` with positive `_FaceDilate` compensation for CJK/Latin/numbers, optional 2-Pass `OuterTwoPass` anti-cut layered outline for cursive Arabic & overlapping headings, plus 1-Pass `Center` / `Inner`), pooled shadow + CJK Fallback submesh sync + default shared-material guard, built-in compliant full-color Emoji (`ZMEmoji_Lite` + `\uFE0F` stripping + region-flag filter), seamless Arabic RTL (`Lam-Alef` + 4-form shaping + BiDi), pooled `<zmbtn>` chat inline buttons, 0-GC `SetCountdown` / `SetAbbreviated` / `RollNumberTo`, 0-Update `PlayTypewriter`, `ZMTextStylePreset` & `1×32` gradient LUT, auto localization-key binding.
- **`ZMButton`**: `1.1x` smooth press scale, anti-spam cooldown, long-press & accelerating repeat, double-click, DPI drag-cancel guard, parent `ScrollRect` drag pass-through, decoupled audio key, native 4-direction `Raycast Padding`.
- **`ZMEmojiButton`**: 3-in-1 inline `<zmbtn>` pill button, inline pure-icon bounce button, and standalone Feishu/Discord-style `[👍 12]` reaction pill.
- **`ZMImage` & `ZMRawImage`**: Single-pass 4-vertex SDF rendering (per-corner radius / circle / capsule, vector outline, AA feathering, grayscale, H/V symmetry mirroring; 50 distinct widgets in 1 DrawCall).
- **`ZMInput`**: `StringInfo` grapheme-safe max length (never splits Emoji surrogate pairs or ZWJ clusters) + iOS/Android soft-keyboard occlusion detection (with Android `DecorView` fallback) and smooth shift avoidance.
- **`ZMToggle` & `ZMTabGroup`**: Zero-code dual-state visual drivers (node visibility, graphic color, text color/size), `CanToggle` / `OnBeforeSwitch` lock interception, smooth sliding indicator bar, and `1.1x` press scale.
- **`ZMProgressBar` (incl. `ZMSlider` mode)**: Single-pass SDF anti-squash low-progress (`1%~5%`) fill, dual-layer damage catch-up & gain preview bars, `PlayCrossLevel` multi-level EXP roll, 0-GC text sync, plus draggable `1.15x` bouncy handle & integer-step slider mode.
- **`ZMDropdown`**: Single-pass SDF rounded dropdown with isolated `Sub-Canvas`, auto bottom-edge flip-up, 0-Overdraw backdrop dismiss, pooled option rows, and color Emoji support.
- **`ZMEmptyRaycast`**: 0-vertex, 0-Overdraw transparent hit area and raycast blocker.

### 2. Commercial Advanced Components (10)

- **`ZMLoopScrollView`**: 10,000+ variable/fixed-size virtual list & grid with multi-template bucketed pools (`ItemTemplates` + `ItemTemplateIndexProvider`), `O(log N)` prefix-sum binary search, same-frame per-bucket in-place coordinate handoff (`Mono 0.0 B/f`), and zero-flicker `AppendItems` / `RefreshItem` / `UpdateItemSize`.
- **`ZMTooltip` & `ZMTooltipTrigger`**: 4-way auto-flipping floating tooltip with target-tracking arrow, isolated `Sub-Canvas`, 0-Overdraw outside dismiss, and zero-code trigger.
- **`ZMToast`**: One-line `ZMToast.Show` pooled toast queue with bouncy `×2 / ×3` anti-spam merging, isolated `Sub-Canvas`, and 0-CPU idle sleep.
- **`ZMPolygonImage`**: 0-texture, 1-DrawCall `3..12`-axis radar chart (multi-ring web grid + radial vertex gradient fill + vector outline + smooth morph animation).
- **`ZMRichTextLink` & `ZMMarquee`**: Accurate TMP `<link>` click callbacks + smart overflow marquee (0-CPU sleep when fitting, RTL reverse scroll support).
- **`ZMGuideMask`**: Single-pass 4-vertex SDF soft-feathered spotlight cutout + `ICanvasRaycastFilter` hole-only pass-through + smooth `FocusOn`.
- **`ZMRedDot` & `ZMRedDotTree`**: 0-GC prefix-tree bubbling red-dot system (`DotOnly`, `99+` `Number`, and `NewBadge` modes).
- **`ZMEmojiPicker`**: Ready-to-use full-color Emoji grid selector panel.
- **`ZMSafeArea`**: Pure event-driven (`0 Update`) notch / Dynamic Island / foldable safe-area adapter + PC `21:9 / 32:9` ultrawide `MaxAspectRatio` centering + nested double-inset guard.
- **`ZMNavigationGroup`**: Cross-platform gamepad/keyboard focus-loss guard with last-focus memory and wrap-around navigation.

### 3. Micro-Kernel, Scopes & Pluggable SPI

- **Micro-Kernel**: `ZMUITickManager` (`enabled = false` when idle), `ZMMaterialPool`, `ZMVertexPool`, `ZMVertexChannelPacker` (+ `ZMPrefabStageCanvasGuard` auto-enabling `TexCoord1|2|3` on Prefab Stage open), `ZMZeroGcFormatter`, `ZMEmojiPreprocessor`, `ZMArabicPreprocessor`.
- **Window Scopes**: `ZMWindowVisibilityScope` (auto-suspends children on `Canvas.enabled = false` pseudo-hide; supports runtime late-attach auto-scan) and `ZMWindowAssetScope` (bulk handle release on window destroy/recycle).
- **4 Pluggable SPIs (`ZMUIKitServices`)**: `IUIAssetProvider` (`UIAssetHandle` + optional `ZM.UIKit.UniTask`), `IUIAudioPlayer`, `IUILocalizationBridge`, `IUITweenDriver` (all with built-in defaults & No-Domain-Reload support).

### 4. Editor Workflow, 9 R&D/Performance Tools & `ZMUI v2.0` Synergy

- **Scheme A Chinese Modular Card Inspectors**: `ZMEditorGUI` (native top + collapsible cards below, live summary pills, `2×2` corner matrix) + **25 custom 64×64 component icons**.
- **`GameObject -> ZMUIKit`** (**22 one-click ready-to-use creation menus**, disabling `raycastTarget` on non-interactive nodes by default).
- **All-in-One Control Center (`ZM -> ZMUIKit -> 控制中心 (Control Center)`)**: Clean 2-entry top menu bar under `ZM/ZMUIKit` (`ZM -> ZMUIKit -> 控制中心 (Control Center)` + `ZM -> ZMUIKit -> 全局显示实时点击热区`). Five unified native UI Toolkit workspaces (`交互与热区` / `全球化与混排` / `性能与规范巡检` / `资产烘焙中心` / `迁移与 AI 技能`) with bidirectional `Project Settings -> ZMUIKit` sync and pop-out standalone windows.
- **Global 1-DrawCall Raycast Hitbox Visualizer**: `ZM -> ZMUIKit -> 全局显示实时点击热区` / `ZM -> ZMUIKit -> 控制中心 (Control Center)` / `Project Settings -> ZMUIKit` / runtime `ZMUIKitSettings.ShowRaycastHitboxes = true`.
- **Embedded `ZMUIProfiler` (Control Center -> `性能与规范巡检`)**: GPU Overdraw heatmap, UGUI depth-simulated batch-break analyzer, Raycast audit, `ZMUIPrefabLinter` one-click art-guideline check & batch fix, and integrated `Logs/ZMUIKit-BuildAudit.json` pre-build audit button (also auto-runs on player builds).
- **Asset & Migration Workbenches (Control Center -> `资产烘焙中心` / `迁移与 AI 技能`)**: `Font Asset Baker` (4 commercial presets + batch font replacer), `Emoji Atlas Builder` (SFNT `COLRv1/OT-SVG` guard + flag compliance filter), `Text Gradient LUT Baker` (`1×32` LUT), and `Migration Wizard` (in-place lossless YAML `m_Script` GUID upgrade preserving all references & `onClick`).
- **`ZMUI v2.0` Synergy**: `GameObject -> ZMUIKit -> Add [ZM] Bind Prefix`, optional `ZM.UI.UIKit` bridge, one-click `ZMUI Control Center` mapping injection (embedding `ZMUIBindHelperWindow`), `Shift+G` partial-class event codegen, and `Canvas.enabled = false` auto-sleep.

### 5. AI-Native Toolchain & Cross-Platform Agent Skill

- **Deterministic C# Factory (`ZMUIFactory`)**: 22 zero-reflection one-line factory methods + `EnsureCanvas`, powering both Editor menus and AI code generation.
- **Headless Agent CLI (`ZM.UIKit.Editor.AI.ZMUIKitAgentCLI`)**: Batchmode `CompileBlueprint` (JSON Blueprint -> `.prefab`), `AuditAsset` (`ZMUIPrefabLinter` + `ZMCanvasBatchAnalyzer` + redundant raycast & SDF channel audit JSON), and `RenderPreview` (offscreen GPU RenderTexture PNG for multimodal visual QA).
- **Zero-Click Automatic Lossless AI Rules & Skill Hot-Sync**: Importing or upgrading `com.zm.uikit` automatically syncs `Skills~/zmuikit/` into `.agents/skills/zmuikit/` & `.claude/skills/zmuikit/` (with `.zm-skill-stamp` version + SHA-256 fingerprint, `< 0.2ms` zero-write fast path, and missing-file self-healing) and losslessly merges the managed `<!-- ZMUIKIT-AI-RULES -->` block into root `AGENTS.md` via `[InitializeOnLoadMethod]` (never overwrites host project rules; disable in read-only CI via `ZM_DISABLE_AUTO_SKILL_INSTALL=1`, or manage/force re-sync/uninstall anytime inside **`ZM -> ZMUIKit -> 控制中心 (Control Center) -> 迁移与 AI 技能`** or `Project Settings -> ZMUIKit`).

---

## Installation

### 1. UPM Pure `#upm` Branch Git URL (Recommended — Smallest Download)

In Unity Package Manager (`+` -> `Add package from git URL...`):

```text
https://github.com/ZMteacher/ZMUIKit-Unity.git#upm
```

*(Alternative monorepo subpath URL: `https://github.com/ZMteacher/ZMUIKit-Unity.git?path=/Packages/com.zm.uikit`)*

### 2. `Packages/manifest.json` (Optional `ZMUI v2.0` Companion)

```json
{
  "dependencies": {
    "com.zm.uikit": "https://github.com/ZMteacher/ZMUIKit-Unity.git#upm",
    "com.zm.ui": "https://github.com/ZMteacher/ZMUI-Unity-Framework.git?path=/Packages/com.zm.ui#2.0"
  }
}
```

### 3. Local Disk

In Unity Package Manager (`+` -> `Add package from disk...`), select `Packages/com.zm.uikit/package.json`.

---

## One-Click Full 3-Tab Interactive Demo Import

Explore all 22+ components out of the box (no `TMP Essential Resources` required) in any host project via either method:

1. **Unity Package Manager**: `Window -> Package Manager -> ZMUIKit -> Samples -> 01 - Full 3-Tab Interactive Demo -> Import`, then open `Assets/Samples/ZMUIKit/<version>/01 - Full 3-Tab Interactive Demo/ZMUIKitShowcaseDemo.unity` and press **Play**.
2. **ZMUIKit Control Center (One-Click)**: Open **`ZM -> ZMUIKit -> 控制中心 (Control Center) -> 迁移与 AI 技能`** -> **官方交互式示例 Demo (UPM Samples)** -> click **`一键导入完整 Demo`** and **`打开 Demo 场景`**.

## Included Optional Samples (Package Manager -> Samples)

1. **`01 - Full 3-Tab Interactive Demo`** — Self-contained 3-Tab commercial demo scene (`ZMUIKitShowcaseDemo.unity`) covering Core v1.0, Commercial v2.0, and Global Extensions v3.0 (all 22+ components, soft-keyboard avoidance, notch-safe `ZMGuideMask`, `ZMEmojiPicker`, 10k multi-template `ZMLoopScrollView`, Arabic RTL/BiDi, Radar Chart, Catch-Up HP Bar, Tooltip & Toast).
2. **`02 - Full Emoji Expansion Pack (3700+)`** — `COLRv0/CBDT` hot-update fallback loader + SFNT table validator.
3. **`03 - Arabic RTL & Globalization Demo`** — Dynamic `ar-SA` / `zh-CN` / `en-US` switching & BiDi showcase.
4. **`04 - ZMUI & ZMAsset Synergy Bridge`** — `ZMUI` codegen rules, `SmartShowHide` visibility/asset scopes, and `ZMAssetProvider`.
5. **`05 - Third-Party SPI Adapters`** — Macro-guarded templates for Addressables, YooAsset, Unity Localization, DOTween, LitMotion, Wwise, and FMOD.

---

## Documentation & Licensing

- Exact API & `[SerializeField]` Reference: [`Documentation~/API-Reference.md`](Documentation~/API-Reference.md)
- Commercial Best Practices & Performance Red Lines: [`Documentation~/Best-Practices.md`](Documentation~/Best-Practices.md)
- AI Integration Spec & JSON Blueprint Schema: [`Documentation~/AI-Integration-Spec.md`](Documentation~/AI-Integration-Spec.md)
- LLM Indexes: [`Documentation~/llms.txt`](Documentation~/llms.txt) · [`Documentation~/llms-full.txt`](Documentation~/llms-full.txt)
- Cross-Platform Agent Skill: [`Skills~/zmuikit/SKILL.md`](Skills~/zmuikit/SKILL.md)
- Complete Package Manual: [`Documentation~/ZMUIKit-Manual.md`](Documentation~/ZMUIKit-Manual.md)
- Changelog: [`CHANGELOG.md`](CHANGELOG.md)
- License: [`LICENSE.md`](LICENSE.md) (MIT License; built-in `ZMEmoji_Lite` atlas derived from Google Noto Emoji under Apache-2.0)
