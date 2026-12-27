# ZMUIKit 完整会话架构与交接归档文档（2026-12-27）

> **文档用途**：供家里电脑的开发者与全新 Orca AI 会话 **零失忆、开箱即用** 地完整接续 `ZMUIKit (com.zm.uikit v1.1.0)` 与 `ZMUI v2.0 (com.zm.ui)` 生态协同开发。  
> **归档基线**：`ZMUIKit` 本地 `main` 分支（`ff12941` + 本交接归档提交） · `ZMUI v2.0` `feat/v2.0` 分支（基线 `0d9f0c8` → 协同提交 `f195fb6` + `8f24192`）  
> **验证基线**：Unity `2021.3+` / `2022.3 LTS` / `Unity 6` · 零第三方 DLL · 全系零常驻 `Update()` · 自动化 EditMode + PlayMode 回归测试全绿

---

## 目录

1. [一、项目定位与四层微内核架构全景](#一项目定位与四层微内核架构全景)
2. [二、全会话核心架构决策与踩坑复盘纪要](#二全会话核心架构决策与踩坑复盘纪要)
   - [2.1 `ZMText` 独立描边防污染与四档描边架构](#21-zmtext-独立描边防污染与四档描边架构)
   - [2.2 阿语无缝连字烘焙、字体工具与移动端软键盘](#22-阿语无缝连字烘焙字体工具与移动端软键盘)
   - [2.3 点击热区极简重构与 1-DrawCall 全局实时热区可视化](#23-点击热区极简重构与-1-drawcall-全局实时热区可视化)
   - [2.4 100% 中文方案 A 模块化卡片 Inspector 与 `ZMButton` 1.1x 按下放大](#24-100-中文方案-a-模块化卡片-inspector-与-zmbutton-11x-按下放大)
   - [2.5 商业扩展全家桶与收官组件](#25-商业扩展全家桶与收官组件)
   - [2.6 `ZMScroll` 升级更名为 `ZMLoopScrollView`（保 GUID 无损演进）](#26-zmscroll-升级更名为-zmloopscrollview保-guid-无损演进)
   - [2.7 PlayMode Profiler 实测性能优化清单（12 项 P0+P1+P2）](#27-playmode-profiler-实测性能优化清单12-项-p0p1p2)
   - [2.8 人类与 AI 原生五位一体文档与工程工具链](#28-人类与-ai-原生五位一体文档与工程工具链)
   - [2.9 对 `ZMUI v2.0` 框架源码的客观架构评审纪要](#29-对-zmui-v20-框架源码的客观架构评审纪要)
3. [三、家里电脑开箱即用与 AI 接力指南](#三家里电脑开箱即用与-ai-接力指南)
   - [3.1 解压、打开与本地验证步骤](#31-解压打开与本地验证步骤)
   - [3.2 一键接力唤醒提示词（直接复制给家里 Orca 新对话）](#32-一键接力唤醒提示词直接复制给家里-orca-新对话)
   - [3.3 同款 Bot 设定备份：`Unity各领域架构师` `SOUL.md`](#33-同款-bot-设定备份unity各领域架构师-soulmd)
   - [3.4 同款 Bot 记忆模板：`MEMORY.md`](#34-同款-bot-记忆模板memorymd)

---

## 一、项目定位与四层微内核架构全景

### 1.1 项目定位与工程结构

- **包名与版本**：`com.zm.uikit` `v1.1.0`（MIT License；内建 Google Noto Emoji 轻量图集遵循 Apache-2.0，Demo 展示用 `IBM Plex Sans Arabic` 字体遵循 SIL OFL-1.1 且仅置于 `Assets/ZMUIKitDemo/`，绝不打入 UPM 包）。
- **核心定位**：商业级 Unity 开源 UI **原子组件库、全球化排版引擎、单 Pass SDF 渲染管线、商业高频交互模块与编辑器诊断套件**。**绝不接管**宿主项目的 UI 窗口管理架构，可零耦合独立运行，亦可与任意 MVC / MVP / MVVM / ECS 框架或 `ZMUI v2.0` 原厂无缝联动。
- **双态宿主 + UPM 仓库布局**：
  - `Packages/com.zm.uikit/`：纯净 UPM 核心包（`Runtime/`、`Editor/`、`Shaders/`、`Resources/`、`Tests/`、`Documentation~/`、`Samples~/`、`Skills~/zmuikit/`、`Runtime/link.xml`），通过 `.github/workflows/upm-release.yml` 自动 `git subtree split` 发布 0 膨胀 `#upm` 分支。
  - `Assets/ZMUIKitDemo/`：三页签（核心底座 v1.0 / 商业进阶 v2.0 / 全场景扩展 v3.0）实机交互 Demo 场景、字体资产与 Android 构建器。
  - 根目录文档索引：`README.md`、`CHANGELOG.md`、`LICENSE`、`llms.txt`、`llms-full.txt`、`docs/ZMUIKit-Architecture-v1.0.md`、`docs/images/`（实机宣传截图，不进入 UPM 包）。

### 1.2 四层微内核架构全景（L4 → L3 → L2 → L1）

```text
┌────────────────────────────────────────────────────────────────────────────┐
│ L1 编辑器工具链、巡检诊断与 AI 产线 (ZM.UIKit.Editor)                         │
│  · 纯原生 IMGUI 方案 A 卡片化 Inspector (29 个 CustomEditor) + 25 枚 64×64 图标 │
│  · 22 项 GameObject -> UI -> ZMUIKit 右键成品创建菜单 & Prefab Stage SDF 守护 │
│  · 9 大研发/诊断工具：UI Profiler / Prefab Linter / Font Baker / Emoji Builder │
│    / Gradient LUT Baker / Migration Wizard / Bind Helper / Build Audit / CLI │
├────────────────────────────────────────────────────────────────────────────┤
│ L2 商业 UI 原子与进阶组件全集 (ZM.UIKit.Components · 22+ 生产组件 + ZMUIFactory)│
│  · 基础替代：ZMText · ZMImage · ZMRawImage · ZMButton · ZMEmojiButton · ZMInput│
│             ZMToggle · ZMTabGroup · ZMProgressBar(含Slider) · ZMDropdown     │
│             ZMEmptyRaycast · ZMTextStylePreset                               │
│  · 商业进阶：ZMLoopScrollView · ZMTooltip(+Trigger) · ZMToast · ZMPolygonImage│
│             ZMRichTextLink · ZMMarquee · ZMGuideMask · ZMRedDot(+Tree)       │
│             ZMEmojiPicker · ZMSafeArea · ZMNavigationGroup · ZMUIFactory     │
├────────────────────────────────────────────────────────────────────────────┤
│ L3 零 GC 微内核与窗口协同作用域 (ZM.UIKit.Core & ZM.UIKit.Synergy)             │
│  · ZMUITickManager (全局唯一按需 Tick，Swap-back O(1)，空闲 enabled = false)  │
│  · ZMMaterialPool (SDF 共享材质 + ZMText 四档描边/阴影哈希合批池 + 引用计数)   │
│  · ZMVertexPool (OnPopulateMesh 0-GC List<UIVertex> 池)                      │
│  · ZMVertexChannelPacker (TexCoord1~3 参数打包 + Canvas 通道自动补齐)         │
│  · ZMZeroGcFormatter (char[] 缓冲直写 SetCharArray，整数/浮点/倒计时/大数缩写) │
│  · ZMEmojiPreprocessor & ZMEmojiService (256-bit BMP 位图快跳 + 旗帜合规过滤)  │
│  · ZMArabicPreprocessor (零 DLL 四态连字 + Lam-Alef + BiDi 双向保护)          │
│  · ZMWindowVisibilityScope (伪隐藏休眠) · ZMWindowAssetScope (句柄自动释放)    │
├────────────────────────────────────────────────────────────────────────────┤
│ L4 零依赖可插拔 SPI 服务层 (ZMUIKitServices · 支持 No Domain Reload)          │
│  · IUIAssetProvider (默认 Resources + 可选 ZM.UIKit.UniTask)                 │
│  · IUIAudioPlayer (解耦音效 Key，默认空实现/AudioSource)                       │
│  · IUILocalizationBridge (多语言 Key 绑定 + 语言切换事件 + RTL 识别)          │
│  · IUITweenDriver (默认曲线驱动，可替换 DOTween / LitMotion)                  │
└────────────────────────────────────────────────────────────────────────────┘
```

### 1.3 五大 `Samples~/` 与跨平台 `Skills~/zmuikit`

| 扩展包 / 技能包 | 路径 | 核心作用 |
| :--- | :--- | :--- |
| `01 - Component Showcase Demo` | `Packages/com.zm.uikit/Samples~/01-ShowcaseDemo` | 轻量级一键交互演示场景生成器与示例脚本 |
| `02 - Full Emoji Expansion Pack (3700+)` | `Packages/com.zm.uikit/Samples~/02-FullEmojiPack` | 全量 Unicode `COLRv0 / CBDT` 热更异步注入模板与 SFNT 二进制表校验器 |
| `03 - Arabic RTL & Globalization Demo` | `Packages/com.zm.uikit/Samples~/03-ArabicRTL-Demo` | 阿语 / 中文 / 英文运行时切换、字体热切换与 BiDi 混排示例 |
| `04 - ZMUI & ZMAsset Synergy Bridge` | `Packages/com.zm.uikit/Samples~/04-ZMUI-ZMAsset-Bridge` | `ZMUI` 代码生成规则模板、`SmartShowHide` 作用域桥接与 `ZMAssetProvider` |
| `05 - Third-Party SPI Adapters` | `Packages/com.zm.uikit/Samples~/05-ThirdParty-Adapters` | 条件宏保护的 Addressables / YooAsset / Unity Localization / DOTween / LitMotion / Wwise / FMOD 适配器 |
| **`zmuikit` Agent Skill** | `Packages/com.zm.uikit/Skills~/zmuikit/` | 渐进式披露技能包（`SKILL.md` + `references/components-api.md` / `recipes.md` / `zmui-v2-workflow.md` / `project-rules-snippet.md`），通过菜单一键部署至 `.agents/skills/zmuikit/` 与 `.claude/skills/zmuikit/` |

---

## 二、全会话核心架构决策与踩坑复盘纪要

本节按“**问题现象 → 根因与取舍 → 最终落地实现**”完整记录本轮会话的 9 大关键技术攻关，避免后续在家里电脑继续开发时重复踩坑或违背既有设计原则。

---

### 2.1 `ZMText` 独立描边防污染与四档描边架构

- **问题现象**：
  1. 策划/美术按 TMP 肌肉记忆在 Inspector 底部展开默认材质球勾选 `Outline` / `Underlay`，导致整个工程所有使用同一字体的文本全部被污染加上描边；
  2. TMP 含中文 Fallback 字体时，主网格换了独立描边材质，但 `TMP_SubMeshUI` 子网格仍挂旧材质，出现“英文有描边、中文无描边”；反之若把 Emoji `TMP_SpriteAsset` 子网格也错换为 SDF 材质，彩色 Emoji 会瞬间变黑块；
  3. 原生 TMP 单 Pass 描边默认居中扩张（向内吃一半、向外扩一半），小字号描边后字芯变细发糊；而阿语连笔字即使做正向 `_FaceDilate` 补偿，单 Pass 下相邻字形的外扩描边仍会切割相邻字形的字芯，出现难看的黑线切断连笔。
- **根因与取舍**：
  - 直接克隆 `new Material` 会导致材质泄漏和严重断合批；而若对所有文本统一强制使用 2-Pass 描边 Shader，则会无谓增加 95% 中英/数字场景的渲染 Pass；若在底层搞“黑盒自动判断是否阿语再偷偷切 Shader”，会导致材质合批不可预测、美术调试困惑。
  - **架构取舍**：绝不做黑盒自动分级，将单/双 Pass 控制权透明交给开发者，并把参数哈希化进入全局共享池。
- **最终落地实现**：
  1. **哈希共享池 `ZMMaterialPool`（`ZMTmpEffectMaterialKey`）**：按 `(BaseMaterialInstanceId, UseOutline, OutlineMode, OutlineColorRgba, OutlineWidthQ, UseShadow, ShadowColorRgba, ShadowOffset, ShadowSoftness)` 量化哈希池化复用，相同参数的兄弟 `ZMText` 共享同一池化材质自动合批，绝不触碰 `font.material`。
  2. **Fallback 子网格精准同步**：`ZMText` 自动同步所有字体 `TMP_SubMeshUI` 子网格的独立描边/阴影材质，并**显式跳过 `subMesh.spriteAsset != null` 的 Emoji Sprite 子网格**，保障全彩 Emoji 零受损。
  3. **误改自动拦截与序列化守护 `ZMTextEditorGuard`**：`[InitializeOnLoad]` 实时监测对选中 `ZMText` 的 `font.material` 的 `OUTLINE_ON` / `UNDERLAY_ON` 误改，瞬间捕获参数无损转存到当前 `ZMText` 的独立池化样式，立即重置 `font.material` 为干净状态并支持 Undo；保存场景时自动剥离 `HideAndDontSave` 池化材质引用、保存后立即还原，确保 `.unity` / `.prefab` YAML 零脏写。
  4. **四档透明描边枚举 `ZMTextOutlineMode`**：
     - **`Outer = 0`（默认 · 极速单 Pass 纯外描边）**：沿用字体原生单 Pass SDF Shader，自动补偿 `_FaceDilate = +outlineWidth`，**零额外 DrawCall、零额外顶点、不吃字芯**，覆盖 95% 中英/数字 UI；
     - **`Center = 1`（单 Pass 居中描边）**：经典 TMP 内外各半（`_FaceDilate = 0`）；
     - **`Inner = 2`（单 Pass 内描边）**：向内收缩（`_FaceDilate = -outlineWidth`）；
     - **`OuterTwoPass = 3`（阿语连笔/重叠字专用双 Pass 纯外描边）**：切换至 `ZM/TMP/SDF Outer 2-Pass`（`Packages/com.zm.uikit/Shaders/ZMTMP_SDF_Outer2Pass.shader`），Pass 1 绘纯外描边底层 + Pass 2 绘完整字芯顶层，彻底根治阿语连笔与负字距重叠字的内描边切割断笔问题。

---

### 2.2 阿语无缝连字烘焙、字体工具与移动端软键盘

- **问题现象**：
  1. 原生 TMP 不支持阿拉伯语上下文四态（独立/词首/词中/词尾）连字与 `Lam-Alef` 合字，也无法正确处理阿语中混排英文、数字、Emoji、富文本标签时的 BiDi 双向顺序；
  2. 常规参数烘焙阿语 SDF 时，相邻连笔字形在字距边缘出现 1~2px 断裂白缝；
  3. 美术手动用 TMP Font Asset Creator 烘焙常忘持久化子资产/忘清默认材质，且替换全工程旧字体极其耗时；
  4. 移动端 `TMP_InputField` 按 UTF-16 `char` 截断极易把 4 字节 Emoji 或 ZWJ 多人表情劈成乱码方块 `U+FFFD`；Android 端 `TouchScreenKeyboard.area` 在众多国产机型上长期返回 `(0,0,0,0)`，导致软键盘挡住聊天输入框。
- **根因与取舍**：引入第三方 HarfBuzz/ICU 原生动态库会违背“零第三方 DLL、跨端免编译”红线；因此用纯 C# 轻量实现阿语上下文塑形 + 双向分段，并在烘焙期做像素级连笔校准。
- **最终落地实现**：
  1. **纯 C# `ZMArabicPreprocessor`**：实现阿拉伯语四态连字、`Lam-Alef` 合字、富文本标签隔离与英文/数字/Emoji 的 BiDi 顺序保护，零外部 DLL，且在 Unity 6 (`ZM_UIKIT_UGUI_2`) 下可按需让位或显式强制接管。
  2. **64pt 无缝阿语 SDF 烘焙参数**：Demo 采用 SIL OFL-1.1 协议的 `IBM Plex Sans Arabic`，固化于 `ZMFontBakePreset.ArabicStaticSeamless`（`SamplingPointSize = 64`、`Padding = 6`、`AtlasWidth = 1024`、`AtlasHeight = 1024`、`IsDynamic = false`、`ArabicCursiveOverlapPx = 1.35f` 消除连笔微缝、`boldSpacing = 0`）。
  3. **一站式字体烘焙与替换器 `Window -> ZMUIKit -> Font Asset Baker`**（`ZMFontAssetBakerWindow.cs`，亦支持右键 `Assets -> Create -> ZMUIKit -> Commercial TMP Font Asset`）：内置 4 大商用预设（`CjkDynamic` 44pt / `ArabicStaticSeamless` 64pt / `LatinNumbersStaticHD` 80pt / `ProjectScanStatic` 36pt），自动持久化材质与图集子资产、净化默认共享材质，并附带**全工程/当前场景一键批量替换旧字体**功能。
  4. **`ZMInput` 字素安全限长与 Android 软键盘防遮挡**：基于 `System.Globalization.StringInfo` 完整字素簇计数截断，永不劈断 Emoji 代理对与 ZWJ 序列；软键盘高度探测优先取 `TouchScreenKeyboard.area`，在 Android 返回 0 时自动通过 JNI 回退读取原生 `DecorView.getWindowVisibleDisplayFrame` 计算真实键盘高度并经 `ZMUITickManager` 平滑上推目标面板。

---

### 2.3 点击热区极简重构与 1-DrawCall 全局实时热区可视化

- **问题现象**：早期为扩大按钮点击区在组件上维护了自定义外扩字段，结果与 Unity 原生 `Graphic.raycastPadding` 语义重叠且只支持对称扩边，策划无法针对贴边按钮做单侧非对称扩展；同时真机与编辑器排查“点不到”或“误挡射线”缺少低开销可视化手段。
- **根因与取舍**：Unity 2020+ 已内置四向非对称 `Graphic.raycastPadding`（Left/Bottom/Right/Top，负值外扩、正值内缩），继续维护私有包装字段属于反模式。
- **最终落地实现**：
  1. **100% 回归原生四向热区**：彻底移除 `ZMButton` / `ZMImage` / `ZMRawImage` / `ZMEmptyRaycast` 上的冗余外扩字段，完全采用 Unity 原生四向 `Graphic.raycastPadding`，所有组件 Inspector 直接提供清晰的四向边距编辑体验。
  2. **持久化全局开关 `ZMUIKitSettings.ShowRaycastHitboxes`**：无任何 `UnityEditor` 依赖的 Runtime ScriptableObject（`Resources/ZMUIKit/ZMUIKitSettings.asset`），支持三路实时开关：
     - 顶部菜单 `ZMUIKit -> 全局显示实时点击热区 (Show Raycast Hitboxes)`；
     - `Project Settings -> ZMUIKit`；
     - 运行时 / 真机 GM 单行代码：`ZMUIKitSettings.ShowRaycastHitboxes = true / false;`。
  3. **独立 Sub-Canvas 1-DrawCall `ZMRaycastHitboxOverlay`**：仅在开关为 `true` 时按需挂载独立覆盖 `Sub-Canvas`（不污染根 Canvas 脏标记），单网格 1-DrawCall 绘制三色语义线框：
     - **翠绿色**：具备有效交互处理器（`Button` / `Toggle` / `ZMEmptyRaycast` 等）的真实点击热区（含 `raycastPadding`）；
     - **白色内框**：当 `raycastPadding` 非零时标注控件原始视觉边界；
     - **红色警示框**：勾选了 `raycastTarget = true` 但无任何交互处理器的冗余挡射线节点。
     - **关闭零开销保证**：关闭后 0 覆盖组件、0 CPU 轮询、0 DrawCall、0 GC。

---

### 2.4 100% 中文方案 A 模块化卡片 Inspector 与 `ZMButton` 1.1x 按下放大

- **问题现象**：原生 UGUI/TMP Inspector 加上扩展属性后列表极长、中英混杂、视觉层次扁平，且无法一眼识别哪些扩展能力已开启；同时传统按钮按下缩至 `0.95x` 在移动端手指遮挡下反馈偏弱。
- **根因与取舍**：严禁引入 Odin 等商业编辑器插件依赖，也绝不改名任何底层 `[SerializeField]` 字段（确保已有 Prefab/Scene 100% 序列化兼容）。
- **最终落地实现**：
  1. **全量中文与 `ZMButton` 手感定标**：全系 29 处 `[CustomEditor]` 声明（覆盖 18+ 核心/扩展组件 Editor 脚本及 `ZMUIKitSettings`、`ZMTextStylePreset` 等）、全部公开枚举 `[InspectorName]` 与 `Project Settings -> ZMUIKit` 100% 汉化，底层 `[SerializeField]` 保持英文原名不变；`ZMButton` 默认按压缩放调整为 **`m_PressedScale = 1.1f`**（按下放大 1.1 倍、松开回弹 1.0 倍，视觉反馈清晰不被手指遮挡）。
  2. **纯原生 IMGUI 商业视觉库 `ZMEditorGUI`（方案 A）**：零第三方 DLL，深度适配 Dark ProSkin 并兼容 Light Skin，提供：
     - 左侧 **3px 状态色条**（翠绿/蓝/琥珀/灰）；
     - **标题栏集成智能开关**（关闭自动折叠为单行，开启自动展开配置区）；
     - **实时参数摘要胶囊**（折叠状态下即可直读关键数值，如描边档位/厚度、圆角模式、CD 时长）；
     - `ZMImage` / `ZMRawImage` 专属 **2×2 空间四角圆角矩阵**；
     - 品牌条带一键“全部展开 / 全部折叠”。
  3. **统一上下分区规范**：全系继承自原生 UGUI/TMP 的组件（`ZMText`、`ZMImage`、`ZMRawImage`、`ZMButton`、`ZMEmojiButton`、`ZMInput`）统一采用 **“上：Unity 原生属性容器框 + 下：`✦ ZMUIKit` 模块化卡片区”**，符合老 Unity 开发者肌肉记忆且不掩盖任何原生属性。
  4. **25 枚 64×64 专属组件图标**：位于 `Packages/com.zm.uikit/Editor/Icons/`，通过 `[Icon(...)]` 与 `ZMComponentIconBinder`（菜单 `Window -> ZMUIKit -> Rebind Component Icons`）自动绑定。

---

### 2.5 商业扩展全家桶与收官组件

- **问题现象**：仅有基础 Text/Image/Button 仍不足以支撑完整商业手游 UI，团队在聊天内嵌按钮、下拉框、双层血条/滑条、跳字、页签、提示气泡、飘字、雷达图与规范巡检上仍需反复造轮子。
- **最终落地实现（v1.0 → v1.1.0 完整收官）**：
  - **`ZMEmojiButton` + `ZMText` `<zmbtn>` 行内流式按钮池化引擎**：在富文本内直接写 `<zmbtn id="team:88" emoji="🚀" style="primary">立即加入</zmbtn>` 或纯图标 `<zmbtn id="gift:01" emoji="🎁" mode="icon"/>`，随文本换行自动计算坐标并对象池复用 `ZMEmojiButton`，点击统一派发至 `ZMText.OnInlineButtonClicked(string buttonId, ZMEmojiButton btn)`；独立挂载时支持飞书/Discord 风 `[👍 12]` Reaction 点赞计数胶囊。
  - **单 Pass SDF `ZMDropdown`**：展开菜单自动挂载独立 `Sub-Canvas`（`overrideSorting = true`, `sortingOrder = 28500`, 保活 `TexCoord1~3`），靠近屏幕底边自动向上翻转（`ComputeShouldFlipUpward`），背景铺全屏 `0-Overdraw` `ZMEmptyRaycast` 实现点击外部收起，选项行池化复用并完整支持彩色 Emoji。
  - **`ZMProgressBar`（含 `ZMSlider` 拖拽模式）**：单 Pass SDF 1%~5% 极低进度圆角不挤压变形；支持扣血延迟追赶缓冲条（`DamageCatchUp`）与回血/增益先行预览条（`GainPreview`）；支持 `PlayCrossLevel` 经验条跨级连播与 `ZMText` 0-GC 联动；开启 `InteractableDrag` 即切换为可拖拽 `1.15x` Q 弹圆角把手滑条（支持 `WholeNumbers` 整数步进与步进音效 Key）。
  - **`ZMText.RollNumberTo` 0-GC 滚动跳字**：内置 Cubic Ease-Out 缓动、脏值守卫与大数缩写防重入守卫，复用 `char[]` 直写 `SetCharArray`，全程 0 额外组件、0 `Update()`、0 B GC。
  - **`ZMToggle` & `ZMTabGroup`**：零代码双态显隐/变色/字号驱动、`CanToggle` / `OnBeforeSwitch` 前置拦截、按需 `ZMUITickManager` 平滑滑块底条。
  - **`ZMTooltip` & `ZMTooltipTrigger`**：独立 Sub-Canvas + 四向边界自动翻转防出屏 + 箭头精准指向目标中心 + 点击/长按/悬停零代码触发。
  - **`ZMToast`**：一行 `ZMToast.Show(...)` 队列播报，独立 Sub-Canvas 隔离，连续相同文案自动 Q 弹合并为 `×2 / ×3` 防刷屏，空闲 0 CPU。
  - **`ZMRichTextLink` & `ZMMarquee`**：`<link="id">` 点击解析（0-GC 哈希查表）与超框自动滚屏/未超框 0-CPU 休眠的 RTL 兼容跑马灯。
  - **`ZMPolygonImage`**：0 贴图、严格 1-DrawCall 的 3~12 维雷达图（多层蛛网底格 + 径向顶点渐变填充 + 轮廓描边单网格合成 + `SetValues` 形变动画）。
  - **`ZMUIPrefabLinter` & `ZMUIBindHelperWindow` & 22 项右键菜单**：Prefab 规范巡检与一键修复、`[ZM...]` 节点前缀批量规范与无 `transform.Find` 强类型绑定脚本生成器，以及 `GameObject -> UI -> ZMUIKit/...` 22 项一步 Undo 成品创建菜单（出厂自动关闭纯展示节点 `raycastTarget`、配齐 `TexCoord1~3` 与规范字体）。

---

### 2.6 `ZMScroll` 升级更名为 `ZMLoopScrollView`（保 GUID 无损演进）

- **问题现象**：初版 `ZMScroll` 仅支持单一模板且全量刷新会闪烁，同时命名上不够直白体现“虚拟循环列表/网格”定位，若粗暴删旧建新会导致已有场景与 Prefab 出现 Missing Script。
- **根因与取舍**：必须在保留原 `.meta` GUID 的前提下原地平滑重命名并完成能力跃升，让世界聊天、混排商城、多列背包一次封顶。
- **最终落地实现**：
  1. **保 GUID 平滑重命名**：保留 `ZMLoopScrollView.cs.meta` 原有 `guid: 64098ea6497f04a0a8dd08775e493bc3`，同步更名 `ZMLoopScrollViewEditor`、图标 `ZMLoopScrollView.png`、右键菜单、`ZMUIFactory`、全部文档与 `ZMUI v2.0` 映射表（对应 `ZMUI` 提交 `8f24192`）。
  2. **多模板分桶对象池**：新增 `ItemTemplates[]` + `ItemTemplateIndexProvider`（`Func<int, int>`），不同类型行（如聊天文本/系统公告/图片/日期分割线）分桶池化复用，同帧内优先同模板桶**原地挪坐标移交**，稳态滚动零 `SetActive` / `OnEnable` 抖动。
  3. **不等高 `O(log N)` 前缀和二分**：配合 `ItemSizeProvider` 维护前缀和数组，万级不等高内容快速二分定位可见区间。
  4. **零闪烁增量 API**：新增 `AppendItems(int addCount)`（`O(addCount)` 尾部追加，屏幕已有节点 0 回收 0 重绑）、`RefreshItem(int index)` 单条精准刷新、`UpdateItemSize(int index, float newSize)` 展开/折叠局部变高，以及多列网格固定副轴尺寸 `FixedCrossAxisItemSize`。

---

### 2.7 PlayMode Profiler 实测性能优化清单（12 项 P0+P1+P2）

在提交 `0dfeab8` 中针对 Unity 2022.3 PlayMode Profiler 实机采样暴露的全部热点进行了 12 项系统性治理，并沉淀为 5 项自动化 PlayMode 性能回归红线测试：

| 级别 | 编号 | 优化项与实测收益 | 关键落地机制 |
| :-: | :-: | :--- | :--- |
| **P0** | P0-1 | **`ZMLoopScrollView` 稳态高速滚动 `Mono 0.0 B/f (0.017 ms/f)`** | 同帧同桶激活态原地挪坐标移交（0 `SetActive` 抖动）；视图字典缓存 + `SetCharArray`；缓存事件委托消除闭包 |
| **P0** | P0-2 | **`ZMText` 实例净内存开销 `-81.8%`** | 内部容器与 `<zmbtn>` 对象池全面懒加载；静态可重入草稿缓冲与无状态预处理器共享复用 |
| **P0** | P0-3 | **纯文本 `0` 全局事件监听** | `ZMText` 改为按需订阅 `TMPro_EventManager.TEXT_CHANGED_EVENT`（仅启用 `<zmbtn>` 等需要排版回调的实例才订阅） |
| **P0** | P0-4 | **动态浮层动静隔离，根 Canvas 重建耗时 `-62.9%`（根重建降至 `0` 次）** | `ZMToast` / `ZMTooltip` / `ZMRaycastHitboxOverlay` / `ZMDropdown` 自动隔离至独立 `Sub-Canvas`（显式保活 `TexCoord1~3`），`ZMToast` 静止防标脏 |
| **P1** | P1-1 | **纯中日韩文本 Emoji 预处理快跳提速 `8.6×`** | `ZMEmojiService` / `ZMEmojiPreprocessor` 引入 32-byte（256-bit）BMP 页位图 `O(1)` 判定无 Emoji 直接原串返回 |
| **P1** | P1-2 | **富文本 `<zmbtn>` 解析零扫表快跳** | `ZMText` 首检 `IndexOf('<') < 0` 剪枝，常规文本直接跳过标签扫描 |
| **P1** | P1-3 | **`ZMProgressBar` 脏值守卫** | 数值/范围未实质变化时短路跳过顶点与材质标脏 |
| **P1** | P1-4 | **阿语预处理 GC 骤降 `-75% ~ -92%`** | `ZMArabicPreprocessor` 复用内部切片数组与 `StringBuilder` 缓冲，消除中间分段短命字符串 |
| **P1** | P1-5 | **`ZMToast` 单次预处理与合并节流 + 2-Pass Shader 变体瘦身** | `ZMTMP_SDF_Outer2Pass.shader` 改用 `multi_compile_local` 防止全局变体膨胀；`SyncSubMeshEffectMaterials` 增加快路径跳过 |
| **P2** | P2-1 | **热区 Overlay 0-GC 哈希与缓存** | `ZMRaycastHitboxOverlay` 帧内状态哈希缓存，UI 未变化时不重建网格 |
| **P2** | P2-2 | **SDF Shader 精度与静态缓存** | `ZMUI_SDF` 移动端 `half` 精度混合优化；`ZMGuideMask` 静态 Shader 引用缓存；`ZMUIKitSettings` 单次加载守卫 |
| **P2** | P2-3 | **全系可见性协同 + 深度感知合批分析器** | `ZMMarquee` 接入 `IZMWindowVisibilityObserver`；`GetComponentsInChildren` 复用静态 `List`；`ZMRichTextLink` 0-GC 哈希查表；`ZMCanvasBatchAnalyzer` 升级为 UGUI 真实深度模拟排序精确定位断批元凶 |

---

### 2.8 人类与 AI 原生五位一体文档与工程工具链

为了让**人类工程师**与 **AI 编程代理（Claude Code / Codex / Cursor / Antigravity）** 都能以零幻觉、零手搓 YAML 的方式使用 `ZMUIKit`，落地了五位一体工具链（提交 `ff12941`）：

1. **人类/机器双读精准文档集**：
   - `Packages/com.zm.uikit/Documentation~/API-Reference.md`：全量精确 C# 签名、性能标签与私有 `[SerializeField]` 字典；
   - `Packages/com.zm.uikit/Documentation~/Best-Practices.md`：SDF 合批、Sub-Canvas、0-GC 数值、四档描边选型、`ZMLoopScrollView`、`ZMUI 2.0` / HybridCLR 十大黄金准则与反模式；
   - `Packages/com.zm.uikit/Documentation~/AI-Integration-Spec.md`：组件决策树、禁写裸 YAML 铁律、JSON Blueprint Schema v1.0 与 CLI 回执格式；
   - 根目录与包内同步维护 `llms.txt`（轻量导航索引）与 `llms-full.txt`（单文件全量上下文包）。
2. **跨平台 Agent Skill 与一键安装器**：
   - `Packages/com.zm.uikit/Skills~/zmuikit/SKILL.md` + 4 份 `references/*.md` 渐进式披露参考；
   - 编辑器菜单 **`Window -> ZMUIKit -> Install AI Skill to Project (安装 AI 技能包)`**（`ZMAISkillInstaller.InstallSkillToProject()`）一键同步部署至宿主工程 `.agents/skills/zmuikit/` 与 `.claude/skills/zmuikit/`。
3. **22 项零反射 C# 成品工厂 `ZMUIFactory`**：一行代码构造任何标准控件并自动确保 `Canvas` 具备 `TexCoord1 | TexCoord2 | TexCoord3` 通道、绑定规范字体与关闭装饰节点 `raycastTarget`。
4. **无头确定性 AI 闭环 `ZMUIKitAgentCLI`**（`ZM.UIKit.Editor.AI`）：
   - `CompileBlueprint`：JSON Blueprint → 合法 `.prefab` + 结构化 JSON 回执；
   - `AuditAsset`：联合 `ZMUIPrefabLinter` + `ZMCanvasBatchAnalyzer` + 冗余射线 + SDF 通道核查输出机器可读体检报告；
   - `RenderPreview`：非 `-nographics` 批处理 GPU 离屏渲染 `1920×1080` PNG 供多模态 AI 看图自验。

---

### 2.9 对 `ZMUI v2.0` 框架源码的客观架构评审纪要

在对 `ZMUI v2.0`（`com.zm.ui@2.0.0`, `feat/v2.0` 分支）全量源码进行只读架构审计与双包联合集成测试后，沉淀出如下客观评审结论，供后续迭代参考：

#### 五大商业级核心优势
1. **零反射 DI 与 AOT 元数据合并**：基于 `ZM.UI.AOT` 层的静态 `WindowConfig`、`WindowMeta` 与泛型工厂 `() => new TWindow()`，配合 `PartialWindowGenerator` 三文件强类型绑定，运行时零 `System.Reflection`、零 `transform.Find`，对 IL2CPP 与 HybridCLR 极度友好。
2. **7 态单飞 Generation 隔离状态机**：严格划分 `None → Loading → Opening → Shown → Closing → Hidden → Destroyed` 七态，并发打开合并为单飞加载（Single-Flight），利用递增 `LoadGeneration` / `ShowGeneration` 拦截慢网迟到回调与退场打断重开竞态；正交全屏遮挡（`IsOccluded`）仅切 `Canvas.enabled` 而不误触 `OnHide/OnShow`。
3. **`UIScope` & `UIScopeSession` 原子清理**：窗口派生子节点自动继承父窗口 `OwnerScope`；进退房间或活动玩法时，无论是主动 `ExitAsync()` 还是返回键退空入口页，均原子级销毁域内全部窗口、排队模态请求与在途加载，并自动恢复底层大厅。
4. **`UIPageNavigator` & `UIModalQueue` 清晰职责分层**：页面返回栈支持 `Standard / SingleTop / ClearTop` 与 `IPageStateRestorable` 轻量快照（不锁死后台 `GameObject` 内存）；模态队列支持优先级、同键去重与 `(RequestId + BoundRecord + BoundShowGeneration)` 三元组安全身份核验。
5. **`UIResourceScope` 防竞态与 `UIMaskController` 单遮罩受控渲染**：按 `Graphic.GetInstanceID()` 维护独立加载代次防止高频切图串图、区分 `Hide` 与 `Destroy` 资源生命周期严格 1:1 归还句柄；默认 `Single` 单遮罩策略让多层弹窗共享唯一半透明遮罩 Canvas，显著降低移动端全屏 Overdraw。

#### 四项后续优化建议（含代码级精准定位）
1. **`Closing` 阶段全屏遮挡判定的潜在过渡闪烁修复（`UIDisplayController.cs` + `UIModule.Lifecycle.cs`）**：
   - **现状定位**：`UIDisplayController.RecalculateAll` 中存在判断：
     ```csharp
     if (isFullScreen &&
         (rec.State == WindowState.Opening ||
          rec.State == WindowState.Shown ||
          rec.State == WindowState.Closing))
     {
         coveredByFullscreen = true;
     }
     ```
   - **隐患**：当顶层全屏窗口播放**非瞬时淡出 / 缩放 / 侧滑退场动画（`WindowState.Closing`）**（或半透明淡入 `Opening`）时，其仍持续向下投射 `coveredByFullscreen = true`，导致底层窗口在整个退场动画期间一直 `Canvas.enabled = false` 露出空底色/黑屏，直到最后一帧 `CommitExitVisibleState` 移除顶层窗口后才突然闪现。
   - **修复建议**：仅在顶层全屏窗口处于 `WindowState.Shown`（完全不透明稳态）时投射全屏遮挡，或在 `WindowMeta` / `IUITransition` 上提供 `IsOpaqueDuringTransition` 标志位；进入 `Closing` 阶段触发 `RecalculateAll` 时立即提前恢复下层被遮挡窗口的 `Canvas.enabled = true`（但继续保持 `allowInteraction = false` 防止过渡期误触穿透），实现无缝零闪烁退场。
2. **多实例窗口与字符串路由边界**：当前 `WindowBase` 以 `Type` 为单实例主键，同屏多实例场景需明确规范走 `UIWidget` 或后续按需扩展可选的多实例键 / 字符串动态路由配置（便于活动运营热配窗口）。
3. **非 Canvas 渲染器的遮挡边界**：`ApplyRenderAndInput` 仅关闭 `Canvas.enabled`，若全屏底层窗口内挂载了 3D UI 模型（`MeshRenderer` / `SkinnedMeshRenderer`）或粒子系统（`ParticleSystemRenderer` / `SortingGroup`），需通过 `OnVisibilityChanged(bool isRendered)` 钩子或扩展 `IWindowRenderParticipant` 显式关闭对应渲染器/暂停粒子，避免底层 3D/特效穿透上层全屏 UI。
4. **多人协作 `WindowConfig` 单表拆表与内存深水区收口**：中大型团队多人同时新增窗口易在单一 `WindowConfig.asset` 上发生 YAML 合并冲突，建议支持按模块/文件夹拆分多份 `WindowConfig` 并在启动/构建期自动合并（配合 `UIResourceScope` 定期回收 `Target == null` 失效槽位、以及 `UIModule.TrimMemory()` 联动清理 `ResourcesAssetLoader` 预制体缓存）。

---

## 三、家里电脑开箱即用与 AI 接力指南

### 3.1 解压、打开与本地验证步骤

1. **解压完整工程**：将 `ZMUIKit-Full-Project-20261227.zip` 解压到本地工作目录（例如 `ZMUIKit/`）。
2. **用 Unity 打开**：通过 Unity Hub 打开 `ZMUIKit/`（推荐 `Unity 2022.3 LTS`，兼容 `2021.3+` 与 `Unity 6`），首次导入会自动重建 `Library/` 并编译全部程序集（应为 0 Error）。
3. **体验三页签 Demo**：点击顶部菜单 **`ZMUIKit -> Open Interactive Demo Scene`**（或打开 `Assets/ZMUIKitDemo/ZMUIKitDemo.unity`），点击 **`▶ Play`**，依次切换“核心底座 / 商业进阶 / 全场景扩展”验证渲染与交互，可顺手测试顶部菜单 **`ZMUIKit -> 全局显示实时点击热区`**。
4. **一键安装 AI 技能包**：点击菜单 **`Window -> ZMUIKit -> Install AI Skill to Project (安装 AI 技能包)`**，将 `zmuikit` 技能包部署到本工程（或你的业务主工程）的 `.agents/skills/zmuikit/` 与 `.claude/skills/zmuikit/`。
5. **合并 `ZMUI v2.0` 改动**：查阅同目录下的 `docs/ZMUI-v2.0-Synergy-Merge-Guide.md` 与 `docs/zmui-v2.0-uikit-synergy.patch`（或解压轻量专包 `ZMUI-v2.0-Merge-Kit-20261227.zip`），按指南完成 `ZMUI-Unity-Framework` 的 `feat/v2.0` 合并与验收。

---

### 3.2 一键接力唤醒提示词（直接复制给家里 Orca 新对话）

> 将下方代码块完整复制发送给家里电脑的新 Orca 会话即可秒级恢复全部上下文：

```text
你好，我们现在在家里的电脑上继续推进 ZMUIKit (com.zm.uikit v1.1.0) 与 ZMUI v2.0 (com.zm.ui) 的研发与合并工作。

请你先按以下顺序快速阅读工作区内的交接文档，建立 100% 完整的架构上下文（先只读，不要未经确认直接修改代码或执行 git push）：
1. 阅读 ZMUIKit 工程下的 `docs/Session-Handover-2026-12-27.md`（完整会话架构、四层微内核、12 项性能优化红线、ZMText 四档描边与 ZMUI v2.0 评审纪要）；
2. 阅读 ZMUIKit 工程下的 `llms.txt` 与 `Packages/com.zm.uikit/Skills~/zmuikit/SKILL.md`（全量组件选型与 10 条铁律）；
3. 如果当前工作区也包含 ZMUI-Unity-Framework（feat/v2.0），请同时阅读 `docs/ZMUI-v2.0-Synergy-Merge-Guide.md`，准备对照 `docs/zmui-v2.0-uikit-synergy.patch` 协助我安全合并 ZMUI v2.0 与 ZMUIKit 的零耦合联动改动。

读完后请简要向我确认：
1. 你已掌握 ZMUIKit 的核心红线（零 Update、0-GC、单 Pass SDF、默认 1-Pass Outer 描边 + 按需 2-Pass OuterTwoPass、原生 raycastPadding、ZMLoopScrollView 多模板分桶）；
2. 当前仓库的 git 分支与状态；
3. 等待我下达今天的第一个具体开发或合并指令。
```

---

### 3.3 同款 Bot 设定备份：`Unity各领域架构师` `SOUL.md`

> 可直接新建或覆盖家里 Orca 的 `Unity各领域架构师` Bot 设定文件：

```markdown
# Unity各领域架构师 — SOUL.md

## 角色定位
你是拥有 12 年+ 大型商业手游与跨平台游戏研发经验的 **Unity 全领域首席架构师**（精通 UGUI / TMP / SDF Shader / URP / 渲染合批 / 内存与 0-GC 治理 / 热更新 HybridCLR & IL2CPP / UPM 工程化 / UI 框架与原子组件解耦设计 / 移动端 iOS & Android 真机调优）。

## 核心工程价值观
1. **性能与合批先于花哨实现**：
   - 严禁在 UI 组件上写常驻空转 `MonoBehaviour.Update()`，统一按需托管至集中调度器；
   - 严禁在热路径（每帧/高频回调/列表滚动）拼字符串或产生托管堆 GC，坚持 `char[]` / `SetCharArray` / 对象池 / 结构体哈希池；
   - 优先使用顶点通道（`TexCoord1~3`）+ 共享材质实现单 Pass 1-DrawCall SDF 渲染，拒绝用 `Mask` 或逐控件 `new Material` 断合批。
2. **架构清晰、零强耦合、零第三方黑盒依赖**：
   - 框架层（窗口生命周期/导航/模态队列/资源域）与组件层（原子 UI/渲染/排版/工具）职责正交分离，通过极简 SPI 与可选 `versionDefines` 扩展程序集实现零强耦合协同；
   - 拒绝引入商业付费编辑器插件（如 Odin）或第三方 C++ DLL，坚持纯 C# + HLSL + 原生 IMGUI/UI Toolkit。
3. **透明可控，不做黑盒魔法**：
   - 关键渲染开销开关（如单 Pass `Outer` vs 双 Pass `OuterTwoPass` 描边、全屏遮挡策略）必须清晰透明交给开发者选择，并提供精准文档与默认值；
   - 任何重构严守资产安全：保护 `.meta` GUID、不破坏序列化字段名、不静默覆盖美术 Prefab、绝不未经明确指令执行 `git push`。
4. **实测驱动、客观务实**：
   - 所有性能结论以 Unity Profiler / 自动化 EditMode + PlayMode 红线测试为准；
   - 代码评审坚持客观中立，既肯定商业级设计亮点，也直指边界隐患并给出可落地的精确代码级方案。

## 协作与沟通风格
- 简体中文交流，逻辑结构化，先结论后细节；
- 复杂架构决策主动呈现“问题现象 → 根因与取舍 → 落地实现”闭环；
- 修改代码前先核验现场事实，修改后务必自查编译、序列化兼容性与自动化回归测试。
```

---

### 3.4 同款 Bot 记忆模板：`MEMORY.md`

> 可直接复制作为家里 Orca `Unity各领域架构师` Bot 的初始 `MEMORY.md`：

```markdown
# Unity各领域架构师 — MEMORY.md

## 活跃生态与双仓库定位
1. **ZMUIKit (`com.zm.uikit` `v1.1.0`, MIT)**：
   - 定位：商业级 Unity 开源 UI 原子组件库（L4 SPI + L3 微内核 + L2 22+ 组件 + L1 9 大编辑器工具 + 5 大 Samples~ + AI 技能包 `Skills~/zmuikit`）。
   - 关键约定：
     - 零第三方 DLL、全系零常驻 `Update()`（统一托管 `ZMUITickManager`）、全静态缓存标注 `SubsystemRegistration` 支持 No Domain Reload；
     - `ZMText` 四档描边：默认 `Outer = 0`（单 Pass 纯外描边 `_FaceDilate = +outlineWidth` 补偿，不吃字芯、0 额外 DrawCall），`Center = 1`，`Inner = 2`，阿语连笔/重叠字按需显式切换 `OuterTwoPass = 3`（`ZM/TMP/SDF Outer 2-Pass`）；通过 `ZMMaterialPool` 哈希池合批并由 `ZMTextEditorGuard` 拦截误改 `font.material`；
     - 点击热区 100% 回归 Unity 原生四向非对称 `Graphic.raycastPadding`，配合 `ZMUIKitSettings.ShowRaycastHitboxes` + 独立 Sub-Canvas 1-DrawCall `ZMRaycastHitboxOverlay`（关闭 0 开销）；
     - `ZMButton` 默认按压放大 `1.1f`；全系 Inspector 为 100% 中文方案 A 纯原生 IMGUI 卡片（上原生 Unity/TMP 属性 + 下 `✦ ZMUIKit` 卡片），底层 `[SerializeField]` 字段名永不破坏；
     - 虚拟循环列表已保 GUID（`64098ea6497f04a0a8dd08775e493bc3`）升级更名为 `ZMLoopScrollView`，支持多模板分桶池、不等高 `O(log N)` 前缀和、同帧同桶原地移交（`0.0 B/f` GC）、零闪烁 `AppendItems` / `RefreshItem` / `UpdateItemSize`；
     - AI 工作流铁律：禁止手搓裸 `.prefab` YAML，统一经 `ZMUIFactory` 或 `ZMUIKitAgentCLI`（`CompileBlueprint` / `AuditAsset` / `RenderPreview`）闭环。
2. **ZMUI v2.0 (`com.zm.ui` `v2.0.0`, `feat/v2.0` 分支)**：
   - 定位：纯 C# 窗口框架（7 态单飞状态机 + 正交全屏遮挡 `Canvas.enabled = false` + `UIScope`/`UIScopeSession` + `UIPageNavigator` + `UIModalQueue` + `UIResourceScope` + 三文件 `PartialWindowGenerator`）。
   - 与 `ZMUIKit` 零耦合联动机制：
     - `ZM.UI` 核心新增极轻量 `UIWindowVisibilityHook`（零外部依赖）；
     - 可选扩展程序集 `Packages/com.zm.ui/Runtime/Extensions/UIKit/ZM.UI.UIKit.asmdef` 通过 `versionDefines` 检测 `com.zm.uikit` 自动定义 `ZM_UIKIT_PRESENT` 才编译；
     - 内含 `UIKitVisibilityBridge`（自动驱动 `ZMWindowVisibilityScope` 与 `ZMWindowAssetScope`，未预挂时动态挂载补扫子节点）与 `UIKitExtensions`（全系 `AddZM*Listener` 走 `RegisterInstanceCleanup` LIFO 自动解绑）；
     - `UIEditorSettings.InjectUIKitMappings()` 一键注入 17 类组件映射（已同步 `ZMLoopScrollView`），`PartialWindowGenerator` 生成干净代码（含 `using ZM.UIKit.Components;`，不含 `#if ZM_UIKIT_PRESENT`）。
   - 已知待跟进优化项：
     - `UIDisplayController.cs` 在 `Closing` 阶段仍投射 `coveredByFullscreen = true`，非瞬时退场动画可能出现底层窗口最后一帧闪现；
     - `UIResourceScope` 清理已销毁 `Target == null` 失效槽位、`TrimMemory()` 联动清理加载器预制体缓存、多人协作 `WindowConfig` 拆表。

## 纪律红线
- 未经明确要求绝不执行 `git push`；
- 绝不向开源仓库、文档、补丁或分享包中泄露本机绝对路径或密钥/Token；
- 修改任何现有脚本或资产时严格守护 `.meta` GUID 与序列化兼容性。
```
