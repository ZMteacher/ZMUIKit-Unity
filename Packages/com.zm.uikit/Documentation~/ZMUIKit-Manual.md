# ZMUIKit v1.1.0 Official Developer Manual

## 1. Architecture Overview

`ZMUIKit` (`com.zm.uikit`) follows a strict 4-layer decoupled architecture (`L1 Editor -> L2 Components -> L3 Micro-Kernel -> L4 SPI`). It never dictates or hijacks your UI window/framework layer and ships with zero third-party `.dll` binaries.

### Core Performance Guarantees
1. **Zero Persistent `Update()`**: Every animated/timed widget (`ZMText` typewriter, `ZMButton` long-press, `ZMInput` keyboard avoidance, `ZMLoopScrollView` smooth scroll, `ZMGuideMask` focus tween, `ZMNavigationGroup` focus guardian) registers on-demand into `ZMUITickManager`, which disables itself (`enabled = false`) whenever `ActiveCount == 0`.
2. **Zero-GC Hot Paths**: `ZMText.SetInt / SetFloat / SetCountdown / SetAbbreviatedNumber` write directly into reusable `char[]` buffers passed to TMP `SetCharArray`. `ZMImage` / `ZMRawImage` mesh rebuilding rents `List<UIVertex>` from `ZMVertexPool`.
3. **Zero Per-Instance Material Cloning**: `ZMImage` and `ZMRawImage` pack dynamic SDF corner radii, circle mode, outline width/color, and grayscale weight into Canvas `AdditionalShaderChannels` (`TEXCOORD0..3`) and share a single material via `ZMMaterialPool`. `ZMText` independent outline/shadow variants hash-pool materials cleanly without ever mutating `font.material`.
4. **No-Domain-Reload & IL2CPP / HybridCLR Ready**: All static registries and pools reset via `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`, and `Runtime/link.xml` preserves reflection-free runtime contracts under High Managed Stripping.

---

## 2. Core & Commercial Components

### 2.1 `ZMText` & `ZMTextStylePreset`
- **0-GC Numeric / Time & Smooth Rolling APIs**:
  ```csharp
  goldText.SetInt(1250000, useThousandsSeparator: true);           // "1,250,000"
  cdText.SetCountdown(3661, ZMTimeFormat.HHMMSS);                  // "01:01:01"
  powerText.SetAbbreviatedNumber(1500000, ZMAbbrevLocale.Auto, 1); // "1.5M" / "150万"
  goldText.RollNumberTo(2500000, duration: 0.5f, abbreviated: true); // 0-GC Cubic Ease-Out roll
  goldText.SkipNumberRoll();                                       // Instant snap & unregister tick
  ```
- **0-Update Rich-Text Safe Typewriter**:
  ```csharp
  dialogText.text = "<color=#FFD700><b>Hero</b></color> \U0001F525 Hello!";
  dialogText.PlayTypewriter(charsPerSecond: 24f, onComplete: () => Debug.Log("Done"));
  // Automatically skips <color>/<b> tags without flicker, counts <sprite> as 1 visible glyph,
  // auto-unregisters ZMUITickManager on finish, and pauses/resumes on ZMWindowVisibilityScope events.
  ```
- **Independent Pooled Outline & Shadow — Pure Outer Outline (Zero Face Erosion · 1-Pass / 2-Pass On Demand, `ZMTextOutlineMode`)**:
  - `ZMTextOutlineMode.Outer` *(Default, 1-Pass)*: Fast single-pass pure outward SDF outline on the font's native 1-Pass SDF shader with automatic positive `_FaceDilate = +_OutlineWidth` compensation — **0% face erosion, strictly 1 Pass (zero extra SetPass overhead)**, hash-pooled via `ZMMaterialPool`, covering 95% of Chinese, English, and numeric UI scenarios.
  - `ZMTextOutlineMode.Center` *(1-Pass)*: Classic 1-Pass symmetric TMP outline (`_FaceDilate = 0`).
  - `ZMTextOutlineMode.Inner` *(1-Pass)*: Pure inward 1-Pass outline (`_FaceDilate = -_OutlineWidth`).
  - `ZMTextOutlineMode.OuterTwoPass` *(On-Demand 2-Pass)*: Layered "outline base + full face top" 2-Pass SDF shader (`Shaders/ZMTMP_SDF_Outer2Pass.shader`) with positive `_FaceDilate` compensation — explicitly selected by developers for cursive Arabic ligatures and tightly overlapping artistic display headings where 1-Pass adjacent glyph outlines would cut into neighboring faces.
  - Automatically synchronizes fallback `TMP_SubMeshUI` nodes (matching the selected 1-Pass or 2-Pass mode) while skipping Emoji sprite sub-meshes, and never mutates `font.material`.
- **Zero-Vertex-Doubling `1×32` LUT Multi-Stop Metallic Gradient Text**:
  - Open **`ZM -> ZMUIKit -> 控制中心 (Control Center) -> 资产烘焙中心 -> 文字渐变 LUT 烘焙`** to bake any 3-stop / 5-stop `Gradient` into a tiny `1×32` PNG LUT and generate a TMP `Material Preset` bound to `_FaceTex` (optional `_FaceUVSpeedX/Y` shimmer scroll).
- **Global Style Propagation**:
  - Select any `ZMTextStylePreset` asset and click **`Apply to Open Scenes & Prefabs`** in the Inspector to refresh all matching `ZMText` components in one click.

### 2.2 Full-Color Emoji & SFNT Font Validation
- **Out-of-the-box Lite Pack (~400 KB)**: `Resources/Emoji/ZMEmoji_Lite` automatically attaches to `ZMText`, strips `U+FE0F` variation selectors, maps ZWJ sequences via flat Trie, and enforces region-flag compliance (`m_StripRegionFlags = true`).
- **Full Unicode 15.1 Expansion (`Samples~/02-FullEmojiPack`)**: Use `COLRv0` or `CBDT/CBLC` (e.g., Noto Color Emoji CBDT) fonts loaded asynchronously via `ZMUIKitServices.AssetProvider`.
- **Automatic SFNT Binary Validator (`ZMEmojiFontValidator`)**: Automatically inspects imported `.ttf`/`.otf`/`.ttc` binary Table Directories and blocks Unity-FreeType-incompatible `COLR v1` and `OT-SVG` (`SVG `) fonts with clear diagnostic guidance.

### 2.3 `ZMImage` & `ZMRawImage` (Single-Pass SDF + Symmetry Mirror)
- 4-vertex hardware-antialiased rounded rectangles (independent 4-corner radii), circles, inner outlines, and continuous grayscale (`0..1`), fully compatible with `RectMask2D` and Stencil `Mask`.
- `ZMMirrorMode` (`Horizontal`, `Vertical`, `Quad`) reduces UI background texture memory by 50%–75% at 0 extra DrawCalls.
- `ZMImage.SetGrayscaleRecursive(root, weight)` grays out an entire widget hierarchy without breaking batching.

### 2.4 `ZMButton`, `ZMEmptyRaycast`, `ZMInput`, `ZMSafeArea`, `ZMLoopScrollView`, `ZMGuideMask`, `ZMRedDot`, `ZMNavigationGroup`
- **`ZMButton`**: Global/override click cooldown, double-click, accelerating long-press repeat (`ZMUITickManager`), DPI-aware millimeter drag-cancel, parent `ScrollRect` drag pass-through, and `IUIAudioPlayer` key isolation. Hit-area expansion/shrinking is controlled directly by Unity's native 4-direction `Graphic.raycastPadding` (`Left, Bottom, Right, Top`, negative = expand outward) on its target `Graphic` (`ZMImage` / `ZMEmptyRaycast` / etc.).
- **`ZMEmptyRaycast`**: 0-vertex, 0-DrawCall, 0-Overdraw transparent hit-receiver using Unity's native 4-direction `Graphic.raycastPadding`.
- **`ZMInput`**: Grapheme-cluster / UTF-16 surrogate & ZWJ safe length clamping (`SafeGraphemeLimit`) + cross-platform soft keyboard avoidance (including Android `DecorView.getWindowVisibleDisplayFrame` fallback).
- **`ZMSafeArea`**: Event-driven notch/foldable/ultrawide (`maxAspectRatio`) adaptation + shared lightweight `ZMScreenSafeAreaMonitor` (`ZMUITickManager`, 0 Update when idle) for same-size 180° landscape flip detection.
- **`ZMLoopScrollView`**: Event-driven 0-GC fixed & variable-height (`ItemSizeProvider`) multi-template bucketed (`ItemTemplates` + `ItemTemplateIndexProvider`) virtualized infinite list/grid with zero-flicker `AppendItems`, `RefreshItem`, and `UpdateItemSize`.
- **`ZMGuideMask`**: Single-pass SDF spotlight cutout with `_MaskRect`-aligned local coordinates (0px visual/raycast drift under asymmetric safe areas), `FullBleedToRootCanvas` physical full-screen guard, `TrackTarget` dynamic target following, `BlockInputWhileAnimating` transition input lock, and `ClampRectToSafeArea` bubble anti-clip utility.
- **`ZMRedDot`**: O(depth) Trie path bubbling (`ZMUIKitServices.RedDots`) with `DotOnly`, 0-GC `Number` (`99+`), and `NewBadge`.
- **`ZMNavigationGroup`**: Modal gamepad/keyboard focus stack (`PushGroup` / `PopGroup`) with null-focus recovery and scroll follow.

### 2.5 v3.0 Commercial Extension Suite (8 Modules, Zero `Update()`)
- **`ZMToggle` & `ZMTabGroup`**: Zero-code dual-state visuals (active/inactive node groups, Graphic color tint, `ZMText` style sync), `CanToggle` & `OnBeforeSwitch(fromIndex, toIndex)` interception hooks, 1.1x press scale, and smooth `ZMUITickManager`-driven sliding indicator bar.
- **`ZMProgressBar` & Interactive Slider Mode (`ZMSlider`)**: Single-pass SDF rounded progress bar with adaptive low-progress (`1%..5%`) corner-radius anti-deformation protection, 3 buffer modes (`None`, `DamageCatchUp`, `GainPreview`), multi-level `PlayCrossLevel(...)`, optional `InteractableDrag` + `HandleRect` Q-bounce (`1.15x`) + `WholeNumbers` + `MinValue`, and 0-GC `SetCharArray` text formatting.
- **`ZMDropdown`**: Single-pass SDF rounded dropdown inheriting `Selectable` with isolated Sub-Canvas (`overrideSorting = true`, `sortingOrder = 28500`, `TexCoord1|2|3` enabled), 0-Overdraw `ZMEmptyRaycast` outside-click dismissal, bottom-edge upward auto-flip, internal option-row object pooling, automatic `ScrollRect` overflow scrolling, and smooth `0° <-> 180°` `ZMUITickManager` arrow rotation.
- **Hierarchy Right-Click One-Click Assemblies (`GameObject -> ZMUIKit/...`)**: All 22 visual ZMUIKit components ship with ready-to-use hierarchy presets (auto `1920×1080` Canvas + `EventSystem` + `TexCoord1|2|3` + default `TMP_FontAsset` + single-step Undo).
- **`ZMUI (ZMUIFrameWork)` Binding Helper (`ZMUIBindHelperWindow`)**: Hierarchy right-click **`GameObject -> ZMUIKit -> Add [ZM] Bind Prefix`** for `[ZM]` prefix standardization, natively embedded in `ZMUI v2.0 Control Center` via `DrawEmbeddedContent()` (no redundant top menu clutter), with zero-`transform.Find` `[SerializeField]` strongly-typed C# binder generator.
- **`ZMTooltip` & `ZMTooltipTrigger`**: 4-direction auto-flip & screen-edge clamping (`ComputePlacement`) with auto-aligned pointer arrow, zero-Overdraw `ZMEmptyRaycast` outside-click dismissal, and click/long-press/hover trigger component.
- **`ZMToast`**: One-liner `ZMToast.Show(msg, tone, duration)` with internal `Stack` object pooling, anti-spam deduplicate merge (`×2`, `×3` via 0-GC `SetCharArray` + 1.12x pulse), upward stacking, and 0-CPU idle sleep.
- **`ZMRichTextLink` & `ZMMarquee`**: Overlay/Camera-aware `<link>` click handler with cooldown & audio SPI; auto-sleeping marquee that unregisters from `ZMUITickManager` when text fits viewport and supports RTL reverse scroll.
- **`ZMPolygonImage`**: Zero-texture single-DrawCall (`1 VertexHelper` mesh, 0-GC) 3–12 sided attribute radar chart combining concentric spider-web rings, radial axis spokes, radial-gradient fill, vector outline, and animated `SetValues(...)`.
- **`ZMEmojiButton` & `ZMText` `<zmbtn>` Inline Engine**: Inherits `ZMButton` (1.1x bounce, cooldown, ScrollRect pass-through, native `raycastPadding`) with `Capsule` (5 themes), `EmojiIcon` (auto `-10px` hit padding), and `Reaction` (`👍 12`, 0-GC `+1/-1` toggle) modes. Embed directly in `ZMText` via `<zmbtn id="team:88" emoji="🚀" style="primary">立即加入</zmbtn>` or `<zmbtn id="gift:01" emoji="🎁" mode="icon"/>` with wrapping-safe `<nobr>` anchors and zero-GC pooling.
- **`ZMUIPrefabLinter`** (integrated in **`ZM -> ZMUIKit -> 控制中心 (Control Center) -> 性能与规范巡检 -> 美术规范巡检 & 一键修复`**): Scans scenes and Prefab folders for non-standard `localScale`, non-zero `PosZ`, unbound/default `Arial`/`LiberationSans` fonts, and `Read/Write` or non-Sprite UI textures, with single-click and batch Undo-safe auto-fix.

---

## 3. Editor Diagnostics & Pre-Build Hygiene

### 3.1 Real-Time Raycast Hitbox Visualization (`ZMUIKitSettings` + `ZMRaycastHitboxOverlay`)
- **Persistent Global Config (`Resources/ZMUIKit/ZMUIKitSettings.asset`)**:
  - Toggle via top menu **`ZM -> ZMUIKit -> 全局显示实时点击热区`**, **`ZM -> ZMUIKit -> 控制中心 (Control Center)`**, or **`Project Settings -> ZMUIKit`**.
  - Persisted directly in `Resources` so turning it ON in the Editor works identically across **EditMode Scene/Game View, PlayMode, and mobile device builds**; turning it OFF guarantees **0 mounted components, 0 CPU polling, 0 DrawCalls, and 0 GC**.
- **One-Line Runtime Toggle API (for in-game GM / debug menus; zero hotkeys, zero multi-touch gestures)**:
  ```csharp
  ZMUIKitSettings.ShowRaycastHitboxes = true;  // or ZMUIKitDebug.ShowRaycastHitboxes = false;
  ```
- **Single-DrawCall Real-Time Overlay (`ZMRaycastHitboxOverlay`)**:
  - Renders all active `raycastTarget == true` graphics in 1 DrawCall (`Texture2D.whiteTexture` + `ZMVertexPool` 0-GC) using exact native 4-direction `Graphic.raycastPadding` (`xMin + pad.x, yMin + pad.y, xMax - pad.z, yMax - pad.w`):
    - **Emerald green box + translucent green fill**: Valid interactive hitboxes (plus a crisp **white inner frame** showing original visual bounds whenever `raycastPadding != Vector4.zero`).
    - **Warning red box**: Redundant `raycastTarget == true` graphics with no interactive handler.

### 3.2 `ZMUIProfiler` (`ZM -> ZMUIKit -> 控制中心 (Control Center) -> 性能与规范巡检`)
- **Raycast Auditor**: Synchronizes with `ZMUIKitSettings.ShowRaycastHitboxes` + one-click fix all redundant `RaycastTarget`s.
- **GPU Overdraw Heatmap Preview**: One-click non-destructive preview using `Shaders/Debug/ZMUI_Overdraw.shader` (`Blend One One`) with 3-tier color legend (`1~2` Safe Teal-Green / `3~4` Warning Amber / `5+` Critical Bright Red), automatically restored on close or play-mode transition.
- **Canvas Batch Break Analyzer**: Lists exact batch breaks (`MaterialMismatch`, `TextureMismatch`, `NonZeroLocalZ`, etc.) and top AABB overlap hotspots with direct Ping navigation.

### 3.3 Pre-Build Audit & Dynamic TMP Hygiene (`ZMTmpBuildPreprocessor`)
- Runs automatically on Unity player builds (`IPreprocessBuildWithReport` / `IPostprocessBuildWithReport`) and manually via the **`运行打包前规范审计 (JSON)`** button inside **`ZM -> ZMUIKit -> 控制中心 (Control Center) -> 性能与规范巡检`**:
  1. Clears preview glyph caches from Dynamic `TMP_FontAsset` assets before build and restores them afterward;
  2. Scans `ZMText.LocalizationKey` across Prefabs and loaded scenes;
  3. Verifies Emoji region-flag compliance on both `ZMEmoji_Lite` and scene/prefab `ZMText` nodes;
  4. Audits redundant `RaycastTarget` counts and ratios;
  5. Outputs structured JSON report to **`Logs/ZMUIKit-BuildAudit.json`**.

### 3.4 Control Center & Automatic Lossless AI Rules Sync
- **Top Menu (`ZM -> ZMUIKit`)**: Streamlined to 2 entries — **`ZM -> ZMUIKit -> 控制中心 (Control Center)`** (5 native UI Toolkit workspaces: `交互与热区` / `全球化与混排` / `性能与规范巡检` / `资产烘焙中心` / `迁移与 AI 技能`) and **`ZM -> ZMUIKit -> 全局显示实时点击热区`**.
- **Automatic Lossless AI Sync (`ZMAISkillInstaller`)**: On UPM import or package version upgrade, automatically syncs `Skills~/zmuikit/` into `.agents/skills/zmuikit/` and `.claude/skills/zmuikit/`, and losslessly merges the managed `<!-- ZMUIKIT-AI-RULES -->` block into root `AGENTS.md` without touching host project rules or sibling packages. Manage, toggle auto-sync, or losslessly uninstall anytime under **`ZM -> ZMUIKit -> 控制中心 (Control Center) -> 迁移与 AI 技能`**.
- **UPM Installation URL**: Recommended pure `#upm` branch `https://github.com/ZMteacher/ZMUIKit-Unity.git#upm` (smallest download, package root only; alternative monorepo subpath: `https://github.com/ZMteacher/ZMUIKit-Unity.git?path=/Packages/com.zm.uikit`; optional `ZMUI v2.0` companion: `https://github.com/ZMteacher/ZMUI-Unity-Framework.git?path=/Packages/com.zm.ui#2.0`).
- **One-Click Full 3-Tab Interactive Demo Import** (`Samples~/01-ShowcaseDemo`, works out-of-the-box without `TMP Essential Resources`):
  1. **Unity Package Manager**: `Window -> Package Manager -> ZMUIKit -> Samples -> 01 - Full 3-Tab Interactive Demo -> Import`, then open `ZMUIKitShowcaseDemo.unity` and press Play;
  2. **Control Center One-Click**: `ZM -> ZMUIKit -> 控制中心 (Control Center) -> 迁移与 AI 技能 -> 官方交互式示例 Demo (UPM Samples)` -> click **`一键导入完整 Demo`** and **`打开 Demo 场景`**.

---

## 4. Synergy Scopes (`ZMUI` × `ZMAsset`) & SPI Integration

Attach `ZMWindowVisibilityScope` and `ZMWindowAssetScope` to a window root:
- Call `visibilityScope.NotifyVisibilityChanged(false, ZMVisibilityReason.SmartHideByFullscreenCover)` when pseudo-hiding a covered window to suspend all child ticks (`ZMText` typewriter, `ZMButton` long-press/tween, `ZMInput` keyboard monitor, `ZMLoopScrollView` inertia).
- Child `ZMImage.SetSpriteAsync`, `ZMRawImage.SetTextureAsync`, and `ZMText` dynamic fonts automatically register their `UIAssetHandle` with the nearest parent `IZMWindowAssetScope`; calling `assetScope.ReleaseAllHandles()` (or destroying the window) releases all handles cleanly once.

Import **`Samples~/04-ZMUI-ZMAsset-Bridge`** or **`Samples~/05-ThirdParty-Adapters`** via Package Manager for ready-to-use `ZMAsset`, `ZMUI`, Addressables, YooAsset, Unity Localization, DOTween, LitMotion, Wwise, and FMOD adapters.
