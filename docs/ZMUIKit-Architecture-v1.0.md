# ZMUIKit v1.0 详细架构与核心接口设计说明书

> **文档状态**：评审稿（v1.0 Architecture & Core Interface Specification）  
> **UPM 包名**：`com.zm.uikit`  
> **开源协议**：MIT License  
> **目标引擎**：Unity 2021.3 LTS / Unity 2022.3 LTS / Unity 6 (6000.0+)  
> **渲染管线**：Built-in RP / URP / HDRP（UI Canvas 全管线兼容）  
> **运行时环境**：Mono / IL2CPP / HybridCLR（兼容关闭 Domain Reload）

---

## 目录

1. [架构愿景、定位边界与设计原则](#1-架构愿景定位边界与设计原则)
2. [标准 UPM 工程拓扑与程序集隔离规范](#2-标准-upm-工程拓扑与程序集隔离规范)
3. [L4 · 可插拔 SPI 桥接层完整 C# 接口规范](#3-l4--可插拔-spi-桥接层完整-c-接口规范)
4. [L3 · 高性能微内核运行时设计](#4-l3--高性能微内核运行时设计)
5. [L2 · 核心组件详细架构规格](#5-l2--核心组件详细架构规格)
   - [5.1 ZMText（继承 TextMeshProUGUI）](#51-zmtext继承-textmeshprougui)
   - [5.2 开箱即用全彩 Emoji 全链路工程方案](#52-开箱即用全彩-emoji-全链路工程方案)
   - [5.3 ZMButton 与 ZMEmptyRaycast](#53-zmbutton继承-button-zmemptyraycast继承-maskablegraphic)
   - [5.4 ZMImage / ZMRawImage 与单 Pass SDF UI Shader](#54-zmimage--zmrawimage-与单-pass-sdf-ui-shader-设计)
   - [5.5 ZMInput（继承 TMP_InputField）](#55-zminput继承-tmp_inputfield)
   - [5.6 高价值商业扩展模块架构规格（v1.5 ~ v2.0 预留）](#56-高价值商业扩展模块架构规格v15--v20-接口预留)
6. [L1 · 编辑器工作流、性能抓鬼仪与无损迁移管线](#6-l1--编辑器工作流性能抓鬼仪与无损迁移管线)
7. [ZMUI × ZMAsset 生态无缝联动协议](#7-zmui--zmasset-生态无缝联动协议)
8. [分阶段研发路线图（Roadmap）与自动化 CI 门禁](#8-分阶段研发路线图roadmap与自动化-ci-门禁)
9. [附录：当前仓库初始化核查与落地前置清单](#9-附录当前仓库初始化核查与落地前置清单)

---

## 1. 架构愿景、定位边界与设计原则

### 1.1 总体分层架构

`ZMUIKit` 旨在成为面向全球化商业手游与跨端游戏项目的 **Unity 工业级 UI 原子组件与渲染增强底座**。系统严格遵循 **四层解耦架构（L1 ~ L4）**，依赖方向严格自上而下，核心层通过 SPI（Service Provider Interface）与宿主项目解耦。

```mermaid
flowchart TB
    subgraph L1["L1 · 编辑器工作流与性能诊断层 (ZM.UIKit.Editor)"]
        E1["GameObject 创建菜单与智能默认配置"]
        E2["ZMUIProfiler UI 性能抓鬼诊断仪"]
        E3["存量工程无损迁移向导 (Migration Wizard)"]
        E4["Emoji 图集合并构建器与合规裁切工具"]
        E5["IPreprocessBuild 出包防呆体检管线"]
    end

    subgraph L2["L2 · 核心组件与商业扩展层 (ZM.UIKit.Components)"]
        C1["ZMText / ZMTextStylePreset / RTL & Emoji"]
        C2["ZMButton / ZMEmptyRaycast"]
        C3["ZMImage / ZMRawImage / 单 Pass SDF Shader"]
        C4["ZMInput / 软键盘避让 / 字素簇校验"]
        C5["商业扩展预留: ZMSafeArea / ZMScroll / ZMGuideMask / ZMRedDot / ZMNavigationGroup"]
    end

    subgraph L3["L3 · 高性能微内核运行时 (ZM.UIKit.Core)"]
        K1["ZMUITickManager 按需单实例调度器"]
        K2["ZMVertexPool 主线程 UIVertex 对象池"]
        K3["ZMMaterialPool 材质哈希池与通道协议"]
        K4["ZMNumberFormatter 0-GC 字符缓冲格式化器"]
    end

    subgraph L4["L4 · 可插拔 SPI 桥接层 (ZM.UIKit.SPI)"]
        S1["ZMUIKitServices 全局服务注册表"]
        S2["IUIAssetProvider 资源加载与句柄回收"]
        S3["IUIAudioPlayer 音效 Key 解耦播放"]
        S4["IUILocalizationBridge 多语言 O(1) 桥接"]
        S5["IUITweenDriver 零依赖弹性动效驱动"]
    end

    subgraph Host["宿主工程与生态对接 (Optional Adapters)"]
        H1["Standalone 零配置默认 Fallback 实现"]
        H2["ZM 生态合体: ZMUI 窗口管理 + ZMAsset 热更资源"]
        H3["第三方适配器: Addressables / YooAsset / Wwise / DOTween / Unity Localization"]
    end

    L1 --> L2
    L2 --> L3
    L2 --> L4
    L3 --> L4
    L4 -.-> H1
    L4 -.-> H2
    L4 -.-> H3
```

### 1.2 定位边界（做什么 vs 绝不做什么）

为避免陷入“大而全 UI 框架绑架宿主工程架构”的泥潭，`ZMUIKit` 制定了不可逾越的职责红线：

| 维度 | `ZMUIKit` 职责范围（MUST DO） | 明确排除在外（MUST NOT DO） |
| :--- | :--- | :--- |
| **组件与交互** | 提供高性能原子组件（文本、按钮、图片、输入框、安全区、虚拟列表、红点、新手遮罩、手柄焦点导航） | 绝不接管 UI 窗口生命周期（Open/Close/Stack/Layer 管理） |
| **架构模式** | 保持纯组件与无框架入侵特性，兼容任意 MVC / MVP / MVVM / ECS UI 架构 | 绝不强制宿主项目继承特定 `UIBaseWindow` 或绑定特定 ViewModel 框架 |
| **排版与全球化** | 多语言文本 O(1) 绑定、开箱即用全彩 Emoji、阿语 RTL 连字塑形与 BiDi 混排、字素簇安全输入校验 | 绝不内置特定表结构导表工具（如 Excel 解析器）或绑定特定本地化后台格式 |
| **视觉与渲染** | 单 Pass SDF 圆角/圆/描边/羽化/置灰、对称九宫格省显存、不翻倍顶点的贴图渐变字 | 绝不引入全屏后处理 RenderFeature 破坏宿主渲染管线配置 |
| **资源与音频** | 通过 SPI 抽象句柄与 Key 隔离，Prefab 零强引 `AudioClip` 与重资产 | 绝不硬编码绑定 `Addressables`、`YooAsset` 或 `ZMAsset` 的具体实现 |
| **编辑器与诊断** | Raycast 热区可视化、Overdraw 热力图、断合批诊断、存量无损迁移、出包体检 | 绝不修改宿主项目的全局 `PlayerSettings` 或强行覆写引擎默认 Shader |

### 1.3 双模定位（Standalone × Synergy）

1. **独立开源模式（Standalone Mode）**
   - 外部中小型或大型商业项目通过 UPM Git URL 或 OpenUPM 安装 `com.zm.uikit` 后，**零外部包强依赖**（仅依赖 Unity 内置 `ugui` / `textmeshpro`）。
   - 所有 L4 SPI 接口均提供轻量、零依赖的默认 Fallback 实现（`DefaultResourcesAssetProvider`、`DefaultAudioPlayer`、`DefaultLocalizationBridge`、`DefaultTweenDriver`），装包后拖拽组件即可直接运行并显示彩色 Emoji。
2. **ZM 生态合体模式（Synergy Mode）**
   - 当工程同时引入 `ZMUI`（窗口框架）或 `ZMAsset`（资源热更框架）时，利用 `asmdef` 的 `versionDefines` 自动激活 `ZM_UIKIT_HAS_ZMUI` / `ZM_UIKIT_HAS_ZMASSET` 宏，并可从 `Samples~/` 一键导入轻量桥接层：
     - `ZMUI` 自动化代码生成器原生识别 `[ZMText]`、`[ZMButton]`、`[ZMImage]`、`[ZMInput]`、`[ZMScroll]` 节点；
     - `ZMUI` 触发全屏窗口 `SmartShowHide` 伪隐藏时，通过 `IZMWindowVisibilityObserver` 联动休眠底层窗口的打字机、动效、列表惯性与长按计时；
     - 组件动态加载的图片与字体句柄自动绑定到 `ZMAsset` 窗口引用作用域，窗口销毁时零泄漏自动释放。

### 1.4 四大工业级性能红线

| 性能红线 | 量化验收基线 | 核心工程落地方案 |
| :--- | :--- | :--- |
| **红线 ①：全组件零常驻 `Update()`** | 场景挂载 500 个静止 `ZMUIKit` 组件时，Engine `Update()` 调用次数 = `0`，CPU 耗时 = `0.00 ms` | 所有组件严禁定义 `MonoBehaviour.Update()`；长按连发、打字机、轻量缩放统一托管至 `ZMUITickManager`，队列空闲时自动 `enabled = false`；安全区走 `OnRectTransformDimensionsChange` 事件驱动 |
| **红线 ②：刷数字与刷网格全程 0-GC** | 高频跳字（伤害/倒计时/资源栏）与动态修改圆角/置灰/对称网格时，`GC.Alloc == 0 B` | 数值与时间格式化使用组件复用 `char[]` 缓冲 + TMP `SetCharArray`；`OnPopulateMesh` / `ModifyMesh` 全部从主线程 `ZMVertexPool` 借还 `List<UIVertex>`；SPI 句柄与事件参数使用 `readonly struct` |
| **红线 ③：动态参数绝不实例化材质断合批** | 同 Canvas 下 100 个不同圆角半径、不同描边宽度、不同置灰权重的 `ZMImage` 维持 `1 DrawCall`（同图集下） | 动态视觉参数按位打包至 Canvas `AdditionalShaderChannels`（`TEXCOORD1~3`、`NORMAL`、`TANGENT`）；静态变体通过 `ZMMaterialPool` 按哈希复共享实例，禁止运行时 `new Material(mat)` |
| **红线 ④：No-Domain-Reload 与热更全兼容** | 关闭 Domain Reload 连续进出 Play Mode 10 次零异常；Android/iOS/WebGL IL2CPP + HybridCLR 零裁剪崩溃 | 全部静态缓存/单例/事件注册 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` 复位；禁用 `System.Reflection.Emit`；提供完备 `link.xml` 与 `[Preserve]` 标注 |

### 1.5 跨版本与多平台兼容矩阵

| 维度 | Unity 2021.3 LTS | Unity 2022.3 LTS | Unity 6 (6000.0+) | 备注 |
| :--- | :--- | :--- | :--- | :--- |
| **TMP 归属包** | `com.unity.textmeshpro` (3.0.x) | `com.unity.textmeshpro` (3.0.x) | `com.unity.ugui` (2.0.x 内置) | 通过 `versionDefines` 自动切换 |
| **阿语 RTL & BiDi** | `IZMTextPreprocessor` 轻量化托管引擎 | `IZMTextPreprocessor` 轻量化托管引擎 | 原生 Advanced Text Generator (`HarfBuzz + ICU`)，保留托管回退 | 双轨自动感知 |
| **Emoji 方案** | Core Lite SpriteAsset + Full COLRv0/CBDT | Core Lite SpriteAsset + Full COLRv0/CBDT | Core Lite SpriteAsset + Full COLRv0/CBDT / ATG | 严禁 COLRv1 / OT-SVG |
| **异步接口** | 回调 + `UniTask`（可选） | 回调 + `UniTask`（可选） | 回调 + `Awaitable` + `UniTask`（可选） | 零强依赖异步库 |
| **渲染管线** | Built-in / URP 12 / HDRP 12 | Built-in / URP 14 / HDRP 14 | Built-in / URP 17 / HDRP 17 | 单 Shader 宏兼容 |
| **发布目标** | iOS / Android / PC / WebGL / Console | iOS / Android / PC / WebGL / Console | iOS / Android / PC / WebGL / Console | 全量支持 IL2CPP / HybridCLR |

---

## 2. 标准 UPM 工程拓扑与程序集隔离规范

### 2.1 仓库与 UPM 包目录树

为同时满足 **开发期直接运行 Unity 测试工程** 与 **开源用户通过 Git URL（`https://github.com/<org>/ZMUIKit.git?path=/Packages/com.zm.uikit#v1.0.0`）或独立发版分支 / OpenUPM 一键安装**，推荐采用标准 UPM 包目录结构（若后续发布到 OpenUPM 或根路径 Git URL，可通过 CI 自动将 `Packages/com.zm.uikit/` subtree 推送至 `upm` 分支）：

```text
Packages/com.zm.uikit/
├── package.json                                  # UPM 清单（含 versionDefines 依赖、samples 索引）
├── LICENSE.md                                    # MIT 开源许可证（含 Fluent/Noto Emoji 第三方归属声明）
├── README.md                                     # 快速上手、特性矩阵与文档入口
├── CHANGELOG.md                                  # 语义化版本变更记录
├── Runtime/
│   ├── ZM.UIKit.asmdef                           # 运行时程序集定义（含 versionDefines 条件宏）
│   ├── link.xml                                  # IL2CPP / Managed Stripping 防裁剪保护
│   ├── Core/                                     # L3 微内核
│   │   ├── ZMUIKitBootstrap.cs                   # SubsystemRegistration 初始化与状态重置
│   │   ├── ZMUIKitSettings.cs                    # 全局运行时配置（默认 CD、Emoji 自动挂载开关等）
│   │   ├── ZMUITickManager.cs                    # 按需单实例 Tick 调度器
│   │   ├── IZMTickable.cs
│   │   ├── ZMVertexPool.cs                       # 主线程 UIVertex 列表对象池
│   │   ├── ZMMaterialPool.cs                     # 共享材质哈希池与引用计数
│   │   ├── ZMCanvasChannelGuard.cs               # Canvas AdditionalShaderChannels 自动守卫
│   │   └── ZMNumberFormatter.cs                  # 0-GC 数值/缩写/倒计时 char[] 格式化器
│   ├── SPI/                                      # L4 可插拔桥接层
│   │   ├── ZMUIKitServices.cs                    # 全局服务注册表 + 懒加载 Fallback
│   │   ├── Asset/
│   │   │   ├── IUIAssetProvider.cs
│   │   │   ├── UIAssetHandle.cs
│   │   │   └── DefaultResourcesAssetProvider.cs
│   │   ├── Audio/
│   │   │   ├── IUIAudioPlayer.cs
│   │   │   └── DefaultAudioPlayer.cs
│   │   ├── Localization/
│   │   │   ├── IUILocalizationBridge.cs
│   │   │   └── DefaultLocalizationBridge.cs
│   │   └── Tween/
│   │       ├── IUITweenDriver.cs
│   │       ├── ZMTweenHandle.cs
│   │       └── DefaultTweenDriver.cs
│   ├── Components/                               # L2 核心原子组件
│   │   ├── Text/
│   │   │   ├── ZMText.cs
│   │   │   ├── ZMTextStylePreset.cs
│   │   │   ├── IZMTextPreprocessor.cs
│   │   │   └── ZMTextPreprocessorPipeline.cs
│   │   ├── Button/
│   │   │   ├── ZMButton.cs
│   │   │   └── ZMEmptyRaycast.cs
│   │   ├── Image/
│   │   │   ├── ZMImage.cs
│   │   │   ├── ZMRawImage.cs
│   │   │   └── ZMGraphicGrayscaleUtility.cs
│   │   └── Input/
│   │       ├── ZMInput.cs
│   │       ├── ZMGraphemeValidator.cs
│   │       └── ZMKeyboardAvoidance.cs
│   ├── Emoji/                                    # Emoji 全链路运行时
│   │   ├── ZMEmojiPreprocessor.cs
│   │   ├── ZMEmojiTrieAsset.cs                   # 紧凑扁平化 ZWJ Trie 资产
│   │   ├── ZMEmojiComplianceFilter.cs            # 敏感旗帜区段运行时过滤
│   │   └── ZMEmojiPicker.cs                      # 虚拟网格表情选择面板
│   ├── Localization/                             # 文本方向与 RTL 管线
│   │   ├── ZMRtlTextPreprocessor.cs
│   │   ├── ZMArabicShaper.cs                     # 阿语连字塑形（Unity 2021/2022 轨道）
│   │   └── ZMBidiReordering.cs                   # 轻量 UAX #9 双向重排与富文本保护
│   ├── Extensions/                               # v1.5 ~ v2.0 商业扩展模块预留与契约
│   │   ├── ZMSafeArea.cs
│   │   ├── ZMScroll/
│   │   ├── ZMGuideMask/
│   │   ├── ZMRedDot/
│   │   └── ZMNavigation/
│   └── Synergy/                                  # ZM 生态联动契约（纯接口，零强依赖）
│       ├── IZMWindowVisibilityObserver.cs
│       ├── ZMWindowVisibilityScope.cs
│       └── IZMWindowAssetScope.cs
├── Shaders/
│   ├── ZMUI-Common.hlsl                          # 顶点解包、SDF 数学函数、Clip2D、Luminance 置灰
│   ├── ZMUI-SDF.shader                           # ZMImage / ZMRawImage 单 Pass SDF 合批着色器
│   ├── ZMUI-TextGradient.shader                  # 支持 1x32 Face LUT 流光渐变的 TMP SDF 变体
│   ├── ZMUI-GuideMask.shader                     # 单 Pass 多洞软边新手引导遮罩着色器
│   └── Debug/
│       └── ZMUI-Overdraw.shader                  # 编辑器 GPU Overdraw 热力图替换着色器
├── Resources/
│   └── ZMUIKit/
│       ├── ZMUIKitDefaultSettings.asset          # 默认包配置
│       └── Emoji/                                # ~400 KB Lite Emoji 默认资产（严格控容）
│           ├── ZM_Emoji_Lite_Atlas.png           # 1024x1024 Top 250 高频表情图集
│           ├── ZM_Emoji_Lite_SpriteAsset.asset   # Unicode 映射 TMP_SpriteAsset
│           └── ZM_Emoji_Lite_Trie.asset          # 紧凑 ZWJ 映射表
├── Editor/
│   ├── ZM.UIKit.Editor.asmdef                    # 仅限 Editor 平台程序集
│   ├── Menus/ZMUIKitCreateMenus.cs               # GameObject/ZMUIKit/... 规范创建菜单
│   ├── Inspectors/                               # ZMText / ZMButton / ZMImage / ZMInput 自定义面板
│   ├── Profiler/                                 # ZMUIProfiler（Raycast 叠层/Overdraw/断合批诊断）
│   ├── Migration/                                # 存量 Prefab/Scene 无损迁移向导
│   ├── Emoji/                                    # 自研表情 + 通用 Emoji 合并构建器 & 旗帜剔除器
│   └── Build/ZMUIKitBuildProcessor.cs            # IPreprocessBuildWithReport 出包体检
├── Tests/
│   ├── Runtime/ZM.UIKit.Tests.asmdef             # PlayMode 单元测试（0-GC / 合批 / RTL / Emoji）
│   └── Editor/ZM.UIKit.EditorTests.asmdef        # EditMode 单元测试（迁移 / Trie / 字素簇）
└── Samples~/                                     # 波浪号隐藏目录，按需通过 Package Manager 导入
    ├── 01-ShowcaseDemo/                          # 全组件交互演示场景
    ├── 02-FullEmojiPack/                         # 3700+ Unicode 15.1 全量 Emoji (COLRv0/CBDT) 扩展包
    ├── 03-ArabicRTL-Demo/                        # 阿语混排与多语种切换实战示例
    ├── 04-ZMUI-ZMAsset-Bridge/                   # ZMUI 代码生成适配 + ZMAssetProvider + 伪隐藏联动
    └── 05-ThirdParty-Adapters/                   # Addressables / YooAsset / DOTween / LitMotion / Wwise
```

### 2.2 `package.json` 标准清单示例

```json
{
  "name": "com.zm.uikit",
  "version": "1.0.0",
  "displayName": "ZMUIKit",
  "description": "High-performance, zero-GC, globalization-ready Unity UI atomic component suite with single-pass SDF rendering, out-of-the-box Emoji, Arabic RTL, and editor diagnostics.",
  "unity": "2021.3",
  "unityRelease": "0f1",
  "license": "MIT",
  "author": {
    "name": "ZM Team",
    "url": "https://github.com/ZM-Game/ZMUIKit"
  },
  "keywords": [
    "ui",
    "ugui",
    "sdf",
    "emoji",
    "rtl",
    "arabic",
    "performance",
    "zero-gc",
    "localization"
  ],
  "dependencies": {
    "com.unity.ugui": "1.0.0"
  },
  "samples": [
    {
      "displayName": "01 - Component Showcase Demo",
      "description": "Interactive showcase of ZMText, ZMButton, ZMImage SDF, ZMInput, and ZMEmojiPicker.",
      "path": "Samples~/01-ShowcaseDemo"
    },
    {
      "displayName": "02 - Full Emoji Expansion Pack (3700+)",
      "description": "Full Unicode 15.1 COLRv0/CBDT color emoji font asset and hot-update loader setup.",
      "path": "Samples~/02-FullEmojiPack"
    },
    {
      "displayName": "03 - Arabic RTL & Globalization Demo",
      "description": "BiDi mixed Arabic/English/Numeric rich-text formatting showcase.",
      "path": "Samples~/03-ArabicRTL-Demo"
    },
    {
      "displayName": "04 - ZMUI & ZMAsset Synergy Bridge",
      "description": "Zero-overhead bridge for ZMUI SmartShowHide, codegen mapping, and ZMAsset reference counting.",
      "path": "Samples~/04-ZMUI-ZMAsset-Bridge"
    },
    {
      "displayName": "05 - Third-Party SPI Adapters",
      "description": "Ready-to-use adapters for Addressables, YooAsset, DOTween, LitMotion, PrimeTween, and Wwise/FMOD.",
      "path": "Samples~/05-ThirdParty-Adapters"
    }
  ]
}
```

> **设计说明**：`dependencies` 中**不硬编码** `com.unity.textmeshpro`，原因在于 Unity 6 (`com.unity.ugui` 2.0+) 已将 TextMeshPro 合并进 `com.unity.ugui` 并在包管理器中废弃了独立 `com.unity.textmeshpro` 包。在 Unity 2021/2022 工程中 TMP 为默认内置包，由下方的 `versionDefines` 精准识别。

### 2.3 `ZM.UIKit.asmdef` 与 `versionDefines` 条件编译宏设计表

#### `Runtime/ZM.UIKit.asmdef` 示例

```json
{
  "name": "ZM.UIKit",
  "rootNamespace": "ZM.UIKit",
  "references": [
    "Unity.TextMeshPro",
    "UnityEngine.UI"
  ],
  "includePlatforms": [],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": true,
  "defineConstraints": [],
  "versionDefines": [
    {
      "name": "com.unity.textmeshpro",
      "expression": "3.0.0",
      "define": "ZM_UIKIT_TMP_STANDALONE"
    },
    {
      "name": "com.unity.ugui",
      "expression": "2.0.0",
      "define": "ZM_UIKIT_UGUI_2"
    },
    {
      "name": "com.unity.localization",
      "expression": "1.3.0",
      "define": "ZM_UIKIT_UNITY_LOCALIZATION"
    },
    {
      "name": "com.cysharp.unitask",
      "expression": "2.3.0",
      "define": "ZM_UIKIT_UNITASK"
    },
    {
      "name": "com.annulusgames.lit-motion",
      "expression": "1.0.0",
      "define": "ZM_UIKIT_LITMOTION"
    },
    {
      "name": "com.unity.render-pipelines.universal",
      "expression": "12.0.0",
      "define": "ZM_UIKIT_URP"
    },
    {
      "name": "com.zm.ui",
      "expression": "1.0.0",
      "define": "ZM_UIKIT_HAS_ZMUI"
    },
    {
      "name": "com.zm.asset",
      "expression": "1.0.0",
      "define": "ZM_UIKIT_HAS_ZMASSET"
    }
  ],
  "noEngineReferences": false
}
```

#### 条件编译宏完整语义表

| 宏定义 | 触发来源（UPM 包 / Unity 版本 / 手动宏） | 用途与行为切换 |
| :--- | :--- | :--- |
| `ZM_UIKIT_TMP_STANDALONE` | `com.unity.textmeshpro >= 3.0.0` (2021/2022 LTS) | 启用经典 TMP API；阿语混排默认启用托管 `ZMRtlTextPreprocessor` 轨道 |
| `ZM_UIKIT_UGUI_2` | `com.unity.ugui >= 2.0.0` (Unity 6+) | 启用 Unity 6 合并版 UGUI/TMP API；在支持时自动对接 Advanced Text Generator (`HarfBuzz + ICU`) |
| `ZM_UIKIT_UNITY_LOCALIZATION` | `com.unity.localization >= 1.3.0` | 允许 Samples 中 `UnityLocalizationBridge` 无感编译激活 |
| `ZM_UIKIT_UNITASK` | `com.cysharp.unitask >= 2.3.0` | 在 `IUIAssetProvider` 扩展中暴露零分配 `UniTask<UIAssetHandle<T>>` 异步方法 |
| `ZM_UIKIT_LITMOTION` | `com.annulusgames.lit-motion >= 1.0.0` | 启用 LitMotion 适配器自动注册支持 |
| `ZM_UIKIT_DOTWEEN` | 项目 Scripting Define（因 DOTween 常为非 UPM 源码/AssetStore 安装） | 启用 DOTween `IUITweenDriver` 适配器编译 |
| `ZM_UIKIT_URP` | `com.unity.render-pipelines.universal >= 12.0.0` | 编辑器 Overdraw 诊断工具自动切换 URP 兼容的调试预览管线 |
| `ZM_UIKIT_HAS_ZMUI` | `com.zm.ui >= 1.0.0` 或手动宏 | 激活 `ZMUI` 自动化代码生成契约与 `SmartShowHide` 窗口联动钩子 |
| `ZM_UIKIT_HAS_ZMASSET` | `com.zm.asset >= 1.0.0` 或手动宏 | 激活 `ZMAsset` 资源提供器与窗口句柄自动释放绑定 |

### 2.4 程序集隔离与工程红线

1. **严禁夹带第三方二进制 DLL**：包内任何目录（包括 `Plugins/`、`Editor/`、`Samples~/`）绝对禁止包含 `Newtonsoft.Json.dll`、`Excel.dll`、`ICSharpCode.SharpZipLib.dll`、`DOTween.dll` 等二进制程序集，彻底杜绝宿主项目 DLL 冲突与包体污染。
2. **严格的 Runtime / Editor 隔离**：
   - `Runtime/ZM.UIKit.asmdef` 内严禁出现未受 `#if UNITY_EDITOR` 保护的 `UnityEditor` 命名空间引用，且应将绝大多数编辑器逻辑下沉到 `Editor/ZM.UIKit.Editor.asmdef`，Runtime 仅在极少数必要位置（如 `OnValidate`、`Reset`、Scene Gizmos 回调）使用 `#if UNITY_EDITOR`。
3. **禁止 `unsafe` 传染**：`allowUnsafeCode` 默认保持 `false`，确保在严苛安全审校环境与 WebGL 下开箱即编；所有 0-GC 逻辑通过 `char[]`、`Span<T>`（.NET Standard 2.1）与值类型结构实现。
4. **`Resources/` 严控红线**：整个包内 `Resources/` 仅允许放置默认配置资产与 **~400 KB Lite Emoji 资产**；提供编译宏 `ZM_UIKIT_EXCLUDE_LITE_EMOJI` 与编辑器剥离菜单，方便已有自研 Emoji 资产的超重度项目实现 0 KB 冗余。

---

## 3. L4 · 可插拔 SPI 桥接层完整 C# 接口规范

L4 层将组件与资源、音效、多语言、动效四大外部系统彻底解耦。宿主工程只需在游戏启动初始化阶段（如 `GameEntry`）调用一次 `ZMUIKitServices.Register*`，即可全局替换默认实现。

```mermaid
sequenceDiagram
    participant Game as "宿主工程启动器 (GameEntry)"
    participant Svc as "ZMUIKitServices"
    participant Comp as "ZMUIKit 组件 (ZMImage/ZMButton/ZMText)"
    participant SPI as "自定义 SPI 实现 (ZMAsset/Wwise/i18n)"
    participant Def as "内置 Fallback 默认实现"

    Note over Svc: SubsystemRegistration 静态重置(防 No-Domain-Reload 脏数据)
    alt 宿主已注入自定义实现 (Synergy / 商业项目)
        Game->>Svc: RegisterAssetProvider(zmAssetProvider)
        Game->>Svc: RegisterAudioPlayer(wwisePlayer)
        Comp->>Svc: 请求 AssetProvider / AudioPlayer
        Svc-->>Comp: 返回已注入实现
        Comp->>SPI: LoadAsync / PlayUISound
    else 宿主未注入 (Standalone 零配置模式)
        Comp->>Svc: 请求 AssetProvider / AudioPlayer
        Svc->>Def: 懒加载创建 DefaultFallback
        Svc-->>Comp: 返回 DefaultFallback
        Comp->>Def: Resources.Load / 共享 AudioSource 播放
    end
```

### 3.1 `ZMUIKitServices` 全局服务注册表

```csharp
using System;
using UnityEngine;

namespace ZM.UIKit.SPI
{
    /// <summary>
    /// ZMUIKit 全局 SPI 服务注册表。
    /// 支持 Standalone 零配置懒加载 Fallback，并完整兼容关闭 Domain Reload。
    /// </summary>
    public static class ZMUIKitServices
    {
        private static IUIAssetProvider s_AssetProvider;
        private static IUIAudioPlayer s_AudioPlayer;
        private static IUILocalizationBridge s_LocalizationBridge;
        private static IUITweenDriver s_TweenDriver;

        public static IUIAssetProvider AssetProvider =>
            s_AssetProvider ??= new DefaultResourcesAssetProvider();

        public static IUIAudioPlayer AudioPlayer =>
            s_AudioPlayer ??= new DefaultAudioPlayer();

        public static IUILocalizationBridge Localization =>
            s_LocalizationBridge ??= new DefaultLocalizationBridge();

        public static IUITweenDriver TweenDriver =>
            s_TweenDriver ??= new DefaultTweenDriver();

        public static void RegisterAssetProvider(IUIAssetProvider provider) =>
            s_AssetProvider = provider ?? throw new ArgumentNullException(nameof(provider));

        public static void RegisterAudioPlayer(IUIAudioPlayer player) =>
            s_AudioPlayer = player ?? throw new ArgumentNullException(nameof(player));

        public static void RegisterLocalizationBridge(IUILocalizationBridge bridge)
        {
            if (bridge == null) throw new ArgumentNullException(nameof(bridge));
            s_LocalizationBridge = bridge;
        }

        public static void RegisterTweenDriver(IUITweenDriver driver) =>
            s_TweenDriver = driver ?? throw new ArgumentNullException(nameof(driver));

        /// <summary>
        /// 兼容 Enter Play Mode Options (Disable Domain Reload)，
        /// 每次进入 Play Mode 前清理全部静态服务实例与事件订阅。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetAll()
        {
            (s_AssetProvider as IDisposable)?.Dispose();
            (s_AudioPlayer as IDisposable)?.Dispose();
            (s_LocalizationBridge as IDisposable)?.Dispose();
            (s_TweenDriver as IDisposable)?.Dispose();

            s_AssetProvider = null;
            s_AudioPlayer = null;
            s_LocalizationBridge = null;
            s_TweenDriver = null;
        }
    }
}
```

### 3.2 `IUIAssetProvider` 与轻量值类型 `UIAssetHandle`

为避免资源句柄本身产生堆分配并防止二次释放（Double-Release）导致引用计数归负，采用带 **Generation 代际校验的 `readonly struct`** 封装。

```csharp
using System;
using System.Threading;
using UnityEngine;
#if ZM_UIKIT_UNITASK
using Cysharp.Threading.Tasks;
#endif

namespace ZM.UIKit.SPI
{
    /// <summary>
    /// 轻量不可变资源句柄（值类型，零装箱 GC）。
    /// 组件必须在 OnDestroy 或替换资产前调用 Release() 归还引用计数。
    /// </summary>
    public readonly struct UIAssetHandle<T> : IEquatable<UIAssetHandle<T>> where T : UnityEngine.Object
    {
        public readonly T Asset;
        public readonly int NativeId;
        public readonly uint Version;
        private readonly IUIAssetProvider m_Owner;

        public bool IsValid => Asset != null && m_Owner != null && NativeId != 0;

        public UIAssetHandle(T asset, int nativeId, uint version, IUIAssetProvider owner)
        {
            Asset = asset;
            NativeId = nativeId;
            Version = version;
            m_Owner = owner;
        }

        public UIAssetHandle ToUntyped() => new UIAssetHandle(Asset, NativeId, Version, m_Owner);

        public void Release()
        {
            if (m_Owner != null && NativeId != 0)
            {
                m_Owner.Release(ToUntyped());
            }
        }

        public bool Equals(UIAssetHandle<T> other) =>
            NativeId == other.NativeId && Version == other.Version && ReferenceEquals(m_Owner, other.m_Owner);

        public override int GetHashCode() => HashCode.Combine(NativeId, Version);
    }

    /// <summary>
    /// 无泛型类型擦除句柄，便于统一存储在窗口级或组件级释放队列中。
    /// </summary>
    public readonly struct UIAssetHandle
    {
        public readonly UnityEngine.Object Asset;
        public readonly int NativeId;
        public readonly uint Version;
        public readonly IUIAssetProvider Owner;

        public bool IsValid => Asset != null && Owner != null && NativeId != 0;

        public UIAssetHandle(UnityEngine.Object asset, int nativeId, uint version, IUIAssetProvider owner)
        {
            Asset = asset;
            NativeId = nativeId;
            Version = version;
            Owner = owner;
        }

        public void Release()
        {
            if (Owner != null && NativeId != 0)
            {
                Owner.Release(this);
            }
        }
    }

    /// <summary>
    /// 资源加载 SPI：支持 Sprite、TMP_FontAsset、TMP_SpriteAsset、Material、Texture 等 UI 资产。
    /// </summary>
    public interface IUIAssetProvider
    {
        /// <summary>同步加载资产并返回引用句柄。</summary>
        UIAssetHandle<T> LoadSync<T>(string key) where T : UnityEngine.Object;

        /// <summary>
        /// 异步回调加载（所有 Unity 版本与无第三方异步库时的通用基线）。
        /// 若 ct 在回调前已取消，Provider 必须内部自动 Release 防止泄漏，且不再触发 onCompleted。
        /// </summary>
        void LoadAsync<T>(string key, Action<UIAssetHandle<T>> onCompleted, CancellationToken ct = default)
            where T : UnityEngine.Object;

        /// <summary>归还句柄引用计数。实现方必须具备幂等性（基于 NativeId + Version 防二次释放）。</summary>
        void Release(in UIAssetHandle handle);
    }

    /// <summary>
    /// 现代异步语法糖扩展：根据环境自动暴露 UniTask 或 Unity 6 Awaitable。
    /// </summary>
    public static class UIAssetProviderExtensions
    {
#if ZM_UIKIT_UNITASK
        public static UniTask<UIAssetHandle<T>> LoadUniTaskAsync<T>(
            this IUIAssetProvider provider, string key, CancellationToken ct = default)
            where T : UnityEngine.Object
        {
            var utcs = AutoResetUniTaskCompletionSource<UIAssetHandle<T>>.Create();
            provider.LoadAsync<T>(key, handle => utcs.TrySetResult(handle), ct);
            return utcs.Task;
        }
#endif

#if UNITY_2023_1_OR_NEWER
        public static Awaitable<UIAssetHandle<T>> LoadAwaitableAsync<T>(
            this IUIAssetProvider provider, string key, CancellationToken ct = default)
            where T : UnityEngine.Object
        {
            var acs = new AwaitableCompletionSource<UIAssetHandle<T>>();
            provider.LoadAsync<T>(key, handle => acs.SetResult(handle), ct);
            return acs.Awaitable;
        }
#endif
    }
}
```

#### 三类典型接入范式对比

| 实现类 | 适用场景 | 核心实现要点 |
| :--- | :--- | :--- |
| **`DefaultResourcesAssetProvider`** | Standalone 零配置模式 | 内部维护 `Dictionary<int, ResourceEntry>`（含引用计数与 `Version` 自增）；`LoadSync` 走 `Resources.Load<T>`，`LoadAsync` 走 `Resources.LoadAsync<T>`；引用归零时对非 GameObject 资产按需 `Resources.UnloadAsset` |
| **`ZMAssetProvider`**（位于 `Samples~/04`） | ZM 生态合体模式 | 映射 `ZMAsset.LoadAsset<T>` / `ZMAsset.LoadAssetAsync<T>`，将 `ZMAsset` 内部资源句柄与 `(NativeId, Version)` 双向映射，`Release` 精确归还 AB 包引用计数 |
| **`AddressablesAssetProvider` / `YooAssetProvider`**（位于 `Samples~/05`） | 商业项目通用热更方案 | 将 `AsyncOperationHandle<T>` / `AssetHandle` 装箱存储在内部 Slot 数组（复用空闲 Slot 索引作为 `NativeId`，每次复用 `Version++`），消灭外部调用侧装箱并实现 O(1) 校验释放 |

### 3.3 `IUIAudioPlayer` 音频解耦规范

> **架构红线**：所有 `ZMUIKit` 组件（如 `ZMButton`、`ZMInput`、`ZMEmojiPicker`）**严禁序列化 `UnityEngine.AudioClip` 字段**，仅序列化 `string soundKey` 与枚举模式。此举彻底避免数百个 UI Prefab 对音频资源产生隐式强引用而打乱 AssetBundle 分包依赖。

```csharp
namespace ZM.UIKit.SPI
{
    public enum ZMUIControlSoundKind : byte
    {
        ButtonClick = 0,
        ButtonDisabledClick = 1,
        ToggleOn = 2,
        ToggleOff = 3,
        TabSwitch = 4,
        SliderTick = 5,
        InputError = 6
    }

    public enum ZMButtonSoundMode : byte
    {
        Default = 0,   // 播放全局默认按钮音效
        Override = 1,  // 使用组件指定的 soundKey
        Mute = 2       // 静音
    }

    public interface IUIAudioPlayer
    {
        /// <summary>按事件名/Key 播放 UI 音效，返回播放句柄（不支持停止时返回 0）。</summary>
        int PlayUISound(string soundKey, float volumeScale = 1f);

        /// <summary>按控件类型播放全局默认 UI 音效。</summary>
        int PlayDefaultSound(ZMUIControlSoundKind kind, float volumeScale = 1f);

        /// <summary>主动停止指定音效（可选实现）。</summary>
        void Stop(int playHandle);
    }
}
```

- **内置 `DefaultAudioPlayer`**：懒加载创建隐藏的 `DontDestroyOnLoad` 单一 `AudioSource`（`playOnAwake = false`, `spatialBlend = 0`），通过 `IUIAssetProvider` 缓存已加载 `AudioClip` 并调用 `PlayOneShot`，在 `ResetAll` 时统一释放句柄。
- **Wwise / FMOD 接入范式（`Samples~/05`）**：
  - Wwise：`PlayUISound(key, vol)` 直接转发 `AkSoundEngine.PostEvent(key, m_UIAudioEmitter)`；
  - FMOD：`PlayUISound(key, vol)` 直接转发 `FMODUnity.RuntimeManager.PlayOneShot(key)`。

### 3.4 `IUILocalizationBridge` 全球化 O(1) 桥接规范

```csharp
using System;

namespace ZM.UIKit.SPI
{
    public readonly struct ZMLanguageChangedEventArgs
    {
        public readonly string PreviousLanguageCode;
        public readonly string CurrentLanguageCode;
        public readonly bool IsRightToLeft;
        public readonly float GlobalFontScale;

        public ZMLanguageChangedEventArgs(
            string previousLanguageCode,
            string currentLanguageCode,
            bool isRightToLeft,
            float globalFontScale)
        {
            PreviousLanguageCode = previousLanguageCode;
            CurrentLanguageCode = currentLanguageCode;
            IsRightToLeft = isRightToLeft;
            GlobalFontScale = globalFontScale;
        }
    }

    public interface IUILocalizationBridge
    {
        /// <summary>当前 BCP-47 语言代码（如 "zh-CN", "en-US", "ar-SA", "ja-JP"）。</summary>
        string CurrentLanguageCode { get; }

        /// <summary>当前语种是否为从右到左排版（阿拉伯语、希伯来语、波斯语、乌尔都语等）。</summary>
        bool IsRightToLeft { get; }

        /// <summary>全局字号缩放倍率（支持适老化大字模式、泰语/德语局部字号补偿，默认 1.0f）。</summary>
        float GlobalFontScale { get; }

        /// <summary>
        /// O(1) 字典查找多语言译文。严禁实现方进行 List 线性遍历或产生额外临时 string 分配。
        /// </summary>
        bool TryGetString(string key, out string localizedText);

        /// <summary>
        /// 按样式标签或默认通道获取当前语种对应的 TMP_FontAsset 资产 Key（供异步/同步切换字体）。
        /// 返回 null/空表示保持组件默认字体。
        /// </summary>
        string GetFontAssetKey(string styleTag = null);

        /// <summary>语言或全局字号倍率变更事件（订阅方须为 ZMText 等活跃组件，在 OnDisable 自动退订）。</summary>
        event Action<ZMLanguageChangedEventArgs> OnLanguageChanged;
    }
}
```

### 3.5 `IUITweenDriver` 零依赖动效驱动规范

```csharp
using System;
using UnityEngine;

namespace ZM.UIKit.SPI
{
    public enum ZMEaseType : byte
    {
        Linear = 0,
        OutQuad = 1,
        OutCubic = 2,
        OutBack = 3,
        InOutQuad = 4,
        OutElastic = 5
    }

    public readonly struct ZMTweenHandle : IEquatable<ZMTweenHandle>
    {
        public readonly int Id;
        public readonly uint Version;
        public bool IsValid => Id != 0;

        public ZMTweenHandle(int id, uint version)
        {
            Id = id;
            Version = version;
        }

        public bool Equals(ZMTweenHandle other) => Id == other.Id && Version == other.Version;
        public override int GetHashCode() => HashCode.Combine(Id, Version);
    }

    public interface IUITweenDriver
    {
        ZMTweenHandle AnimateScale(
            Transform target,
            Vector3 to,
            float duration,
            ZMEaseType ease = ZMEaseType.OutBack,
            bool ignoreTimeScale = true,
            Action onComplete = null);

        ZMTweenHandle AnimateAnchoredPosition(
            RectTransform target,
            Vector2 to,
            float duration,
            ZMEaseType ease = ZMEaseType.OutCubic,
            bool ignoreTimeScale = true,
            Action onComplete = null);

        ZMTweenHandle AnimateFloat(
            float from,
            float to,
            float duration,
            ZMEaseType ease,
            Action<float> onUpdate,
            bool ignoreTimeScale = true,
            Action onComplete = null);

        void Kill(ZMTweenHandle handle);
        void KillByTarget(object target);
    }
}
```

- **内置 `DefaultTweenDriver`**：采用定长结构体数组槽位池（`TweenSlot[]`）存储活跃插值任务，并自身实现 `IZMTickable` 注册至 `ZMUITickManager`。无活跃插值时自动从 TickManager 注销，实现 **0-GC、0 常驻 Update、零第三方依赖** 的弹性缩放与键盘避让平滑位移。
- **第三方桥接（`Samples~/05`）**：项目若已使用 DOTween / LitMotion / PrimeTween，只需实现 `IUITweenDriver` 映射 `DOKill`/`DOScale` 或 `LMotion.Create` 即可统一所有动效时间轴。

---

## 4. L3 · 高性能微内核运行时设计

### 4.1 `ZMUITickManager`：按需单实例驱动器

为贯彻“全组件零常驻 `Update()`”红线，所有依赖逐帧推进的微交互（长按连发计时、打字机逐字显示、内置按钮弹性缩放、`ZMScroll` 分帧实例化预算）统一收敛至单一隐藏 `MonoBehaviour` 调度器。

#### 核心设计机制
1. **空闲即休眠**：内部活跃列表数量 `m_Count == 0` 时，自动设置 `this.enabled = false`，引擎 C++ PlayerLoop 不再向托管层发起任何 `Update()` 跨边界调用。
2. **Swap-Back `O(1)` 注册与注销**：每个 `IZMTickable` 由外部分配或在内部索引表维护当前槽位下标；注销时将末尾元素交换至空洞并同步更新其下标，避免 `List.Remove` 带来的 `O(N)` 内存搬移。
3. **迭代中安全增删**：遍历期间标志 `m_IsTicking = true`，若回调内部触发 `Register` 或 `Unregister`，写入紧凑待处理队列（`m_PendingAdds` / `m_PendingRemoves`），在当帧遍历结束后统一冲刷并收缩。

```csharp
namespace ZM.UIKit.Core
{
    public interface IZMTickable
    {
        /// <summary>内部槽位索引（由 ZMUITickManager 维护，初始为 -1）。</summary>
        int TickSlotIndex { get; set; }

        /// <summary>每帧回调（仅在已注册且管理器激活时触发）。</summary>
        void OnZMTick(float deltaTime, float unscaledDeltaTime);
    }

    public sealed class ZMUITickManager : MonoBehaviour
    {
        private static ZMUITickManager s_Instance;
        private static bool s_IsQuitting;

        private IZMTickable[] m_Items = new IZMTickable[32];
        private int m_Count;
        private bool m_IsTicking;

        // 省略待处理队列缓冲区（固定数组自动倍增，无枚举器 GC）

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Instance = null;
            s_IsQuitting = false;
        }

        public static void Register(IZMTickable tickable)
        {
            if (tickable == null || s_IsQuitting || tickable.TickSlotIndex >= 0) return;
            EnsureInstance().AddInternal(tickable);
        }

        public static void Unregister(IZMTickable tickable)
        {
            if (tickable == null || s_Instance == null || tickable.TickSlotIndex < 0) return;
            s_Instance.RemoveInternal(tickable);
        }

        private void Update()
        {
            if (m_Count == 0)
            {
                enabled = false;
                return;
            }

            float dt = Time.deltaTime;
            float udt = Time.unscaledDeltaTime;
            m_IsTicking = true;

            for (int i = 0; i < m_Count; i++)
            {
                m_Items[i].OnZMTick(dt, udt);
            }

            m_IsTicking = false;
            FlushPendingOperations();

            if (m_Count == 0)
            {
                enabled = false;
            }
        }

        private void OnApplicationQuit() => s_IsQuitting = true;
    }
}
```

### 4.2 `ZMVertexPool`：主线程安全 `UIVertex` 对象池

UGUI 图形重建（`OnPopulateMesh` / `IMeshModifier.ModifyMesh`）高频读写 `List<UIVertex>`。`ZMVertexPool` 提供主线程零锁对象池与 `readonly struct` RAII 租借作用域，杜绝网格重建 GC。

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZM.UIKit.Core
{
    public static class ZMVertexPool
    {
        private const int MaxPoolSize = 32;
        private const int MaxRetainedCapacity = 4096; // 防止超大单次网格列表永久占内存

        private static readonly Stack<List<UIVertex>> s_Pool = new Stack<List<UIVertex>>(MaxPoolSize);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_Pool.Clear();

        public static List<UIVertex> Rent(int minCapacity = 64)
        {
            if (s_Pool.Count > 0)
            {
                var list = s_Pool.Pop();
                if (list.Capacity < minCapacity) list.Capacity = minCapacity;
                return list;
            }
            return new List<UIVertex>(minCapacity);
        }

        public static void Return(List<UIVertex> list)
        {
            if (list == null) return;
            list.Clear();
            if (s_Pool.Count < MaxPoolSize && list.Capacity <= MaxRetainedCapacity)
            {
                s_Pool.Push(list);
            }
        }

        public static VertexListScope RentScope(out List<UIVertex> list, int minCapacity = 64)
        {
            list = Rent(minCapacity);
            return new VertexListScope(list);
        }

        public readonly struct VertexListScope : IDisposable
        {
            private readonly List<UIVertex> m_List;
            public VertexListScope(List<UIVertex> list) => m_List = list;
            public void Dispose() => Return(m_List);
        }
    }
}
```

### 4.3 `ZMMaterialPool` 与 Canvas 顶点附加通道协议

#### 核心原理：为什么动态参数走顶点通道而不是 `Material` 实例？

UGUI 的 `CanvasBatcher` 按 `Material.GetInstanceID()`、`Texture.GetInstanceID()` 和深度相交关系切分 DrawCall。传统圆角/置灰插件常通过 `new Material(baseMat)` 并调用 `mat.SetFloat("_Radius", r)` 实现独立效果，只要界面上有 20 个不同圆角或置灰状态的图标，就会瞬间产生 **20 个独立材质实例 = 至少 20 次 DrawCall**，彻底摧毁合批。

`ZMUIKit` 采用 **「静态变体走 `ZMMaterialPool` 哈希共享 + 动态参数全量写入 Canvas 顶点附加通道」** 的双层架构：

1. **`ZMMaterialPool` 材质哈希池**
   - 仅当 Shader 或静态管线状态（如 Stencil 参数、Shader Keyword 掩码、是否启用特殊混合模式）不同时才创建共享材质；
   - 键值结构：`readonly struct ZMMaterialKey`（`ShaderInstanceId`, `KeywordMask`, `BlendMode`, `StencilHash`），配合引用计数 `Acquire(in ZMMaterialKey)` / `Release(in ZMMaterialKey)`；
   - 在常规状态下（所有使用 `ZMUI-SDF.shader` 的 `ZMImage` / `ZMRawImage`，无论圆角、描边、置灰权重、尺寸如何变化），全局共享 **唯一 1 个 `Material` 实例**。

2. **Canvas `AdditionalShaderChannels` 顶点通道打包协议表**

Canvas 需启用 `TexCoord1 | TexCoord2 | TexCoord3 | Normal | Tangent`（由 `ZMCanvasChannelGuard` 自动校验并按需开启）。以下为 **`ZMImage` / `ZMRawImage`（SDF 模式）** 的精确位宽与通道布局协议：

| 顶点属性通道 | 数据类型 | `x` 分量 | `y` 分量 | `z` 分量 | `w` 分量 | 说明与精度保障 |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **`POSITION`** | `float3` | Local X | Local Y | Local Z | — | UGUI 标准局部顶点坐标 |
| **`COLOR`** | `Color32` | Fill R | Fill G | Fill B | Fill A | 填充主色 × CanvasRenderer 乘色 |
| **`TEXCOORD0`** | `float4` | Sprite U | Sprite V | LocalNormU (`0..1`) | LocalNormV (`0..1`) | `xy` 保留图集 UV（合批关键！）；`zw` 为控件自身归一化 UV，消除图集裁切偏移 |
| **`TEXCOORD1`** | `float4` | RectWidth (px) | RectHeight (px) | OutlineWidth (px) | Softness (px) | 精确像素尺寸与描边/抗锯齿羽化宽（FP32，无精度丢失） |
| **`TEXCOORD2`** | `float4` | Radius TL (px) | Radius TR (px) | Radius BR (px) | Radius BL (px) | 四角独立圆角像素半径（自动 Clamp 至 `min(W, H) * 0.5`） |
| **`TEXCOORD3`** | `float4` | GrayscaleWeight (`0..1`) | ShapeMode (`0=None,1=RoundRect,2=Circle`) | PackedOutlineRG | PackedOutlineBA | `z`: 打包描边 `R(0..255)` + `G(0..255)`；`w`: 打包描边 `B(0..255)` + `A(0..255)` |
| **`NORMAL`** | `float3` | 预留扩展 X | 预留扩展 Y | 预留扩展 Z | — | 为后续流光角度/扫光进度等扩展预留 |
| **`TANGENT`** | `float4` | 预留扩展 | 预留扩展 | 预留扩展 | — | 保留兼容 UGUI 默认管线 |

> **描边颜色打包公式（零通道浪费）**：
> - CPU 端采用 16-bit 无损整数编码写入：`TEXCOORD3.z = outlineColor.r * 256.0f + outlineColor.g`、`TEXCOORD3.w = outlineColor.b * 256.0f + outlineColor.a`（FP32 23-bit 尾数可精确无损表示 `0..65535` 整数）；
> - GPU 端（Vertex Shader）解码：
>   ```hlsl
>   float2 UnpackByte2(float packed)
>   {
>       float hi = floor(packed * (1.0 / 256.0));
>       float lo = packed - hi * 256.0;
>       return float2(hi, lo) * (1.0 / 255.0);
>   }
>   ```
> - 通过在 **Vertex Shader** 完成解包并通过 `interpolator` 传给 Fragment Shader，Fragment 阶段零额外解码指令！

3. **合批与遮罩兼容性保障**
   - **`RectMask2D` 兼容**：Shader 声明 `#pragma multi_compile_local _ UNITY_UI_CLIP_RECT`，Fragment 中执行 `color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);`，与 UGUI 官方 `RectMask2D` 的软边裁剪（2D Softness）100% 同步；
   - **Stencil `Mask` 兼容**：完整声明 `_StencilComp`, `_Stencil`, `_StencilOp`, `_StencilWriteMask`, `_StencilReadMask`, `_ColorMask` 属性块；被 `Mask` 包裹时，UGUI 的 `StencilMaterial.Add` 自动基于 `ZMMaterialPool` 的共享基础材质派生 Stencil 变体，**同 Mask 下的所有不同圆角/置灰子元素依然合并为 1 个 DrawCall**。

---

## 5. L2 · 核心组件详细架构规格

全库组件统一采用 **2 字母 `ZM` 类名前缀**，遵循「继承原生组件以保障 100% 存量脚本与迁移兼容」的原则。

### 5.1 `ZMText`（继承 `TextMeshProUGUI`）

#### 类结构与核心序列化字段

```csharp
namespace ZM.UIKit.Components
{
    public enum ZMTimeFormat : byte
    {
        HHMMSS = 0,          // 01:23:45
        MMSS = 1,            // 23:45
        CompactAuto = 2,     // >=1h 显示 HH:MM:SS，否则 MM:SS
        DaysHHMM = 3         // 2d 05:30
    }

    public enum ZMAbbrevLocale : byte
    {
        Auto = 0,            // 根据 IUILocalizationBridge.CurrentLanguageCode 自动判定
        Western = 1,         // K / M / B / T
        ChineseSimplified = 2, // 万 / 亿 / 兆
        ChineseTraditional = 3 // 萬 / 億 / 兆
    }

    [DisallowMultipleComponent]
    public class ZMText : TMPro.TextMeshProUGUI, IZMWindowVisibilityObserver, IZMTickable
    {
        [SerializeField] private ZMTextStylePreset m_StylePreset;
        [SerializeField] private string m_LocalizationKey;
        [SerializeField] private bool m_EnableEmoji = true;
        [SerializeField] private bool m_AutoRtlDirection = true;
        [SerializeField] private bool m_UseGlobalFontScale = true;

        // 0-GC 复用字符缓冲区（按需惰性分配，仅分配一次）
        private char[] m_FormatBuffer;
        private UIAssetHandle<TMPro.TMP_FontAsset> m_DynamicFontHandle;
        private float m_BaseFontSize;

        // 打字机状态
        private bool m_IsTypewriting;
        private float m_CharsPerSecond;
        private float m_TypewriterAccumulator;

        public int TickSlotIndex { get; set; } = -1;

        // === 核心 0-GC 格式化 API ===
        public void SetInt(long value, bool useThousandsSeparator = false);
        public void SetFloat(double value, int decimals = 2, bool trimTrailingZeros = false);
        public void SetCountdown(int totalSeconds, ZMTimeFormat format = ZMTimeFormat.HHMMSS);
        public void SetAbbreviatedNumber(long value, ZMAbbrevLocale locale = ZMAbbrevLocale.Auto, int decimals = 1);

        // === 样式与本地化 API ===
        public void ApplyStylePreset(ZMTextStylePreset preset);
        public void SetLocalizationKey(string key);
        public void RefreshLocalization();

        // === 0-Update 打字机 API ===
        public void PlayTypewriter(float charsPerSecond, Action onComplete = null);
        public void SkipTypewriter();

        // === 生态可见性休眠 ===
        public void OnWindowVisibilityChanged(bool isVisible, ZMVisibilityReason reason);
    }
}
```

#### 核心难点解法 ①：0-GC 数值与时间格式化器（`ZMNumberFormatter`）

传统 `text.text = value.ToString()` 或 `string.Format("{0:D2}:{1:D2}", m, s)` 在每帧刷新战斗飘字、资源滚数字、倒计时时持续产生 `string` 堆分配。`ZMText` 内置独立无状态格式化工具 `ZMNumberFormatter`，直接向组件持有的 `char[64]` 写入字符后调用 TMP 原生 `SetCharArray(m_FormatBuffer, 0, length)`：

```csharp
public static class ZMNumberFormatter
{
    /// <summary>
    /// 0-GC 整数写入 char[]，支持千分位逗号与 long.MinValue 边界值。
    /// </summary>
    public static int WriteInt(char[] buffer, int offset, long value, bool useThousandsSeparator = false)
    {
        if (value == 0)
        {
            buffer[offset] = '0';
            return 1;
        }

        int pos = offset;
        ulong absVal;
        if (value < 0)
        {
            buffer[pos++] = '-';
            // 避免 -long.MinValue 溢出
            absVal = (ulong)(-(value + 1)) + 1UL;
        }
        else
        {
            absVal = (ulong)value;
        }

        int digitStart = pos;
        int digitGroup = 0;
        while (absVal > 0)
        {
            if (useThousandsSeparator && digitGroup == 3)
            {
                buffer[pos++] = ',';
                digitGroup = 0;
            }
            ulong next = absVal / 10UL;
            buffer[pos++] = (char)('0' + (absVal - next * 10UL));
            absVal = next;
            digitGroup++;
        }

        // 原地反转数字区段
        int left = digitStart;
        int right = pos - 1;
        while (left < right)
        {
            char tmp = buffer[left];
            buffer[left++] = buffer[right];
            buffer[right--] = tmp;
        }
        return pos - offset;
    }

    /// <summary>0-GC 倒计时格式化（HH:MM:SS / MM:SS）。</summary>
    public static int WriteCountdown(char[] buffer, int offset, int totalSeconds, ZMTimeFormat format)
    {
        if (totalSeconds < 0) totalSeconds = 0;
        int hours = totalSeconds / 3600;
        int minutes = (totalSeconds % 3600) / 60;
        int seconds = totalSeconds % 60;

        int pos = offset;
        bool showHours = format == ZMTimeFormat.HHMMSS || (format == ZMTimeFormat.CompactAuto && hours > 0);
        if (showHours)
        {
            pos += WriteTwoDigits(buffer, pos, hours);
            buffer[pos++] = ':';
        }
        pos += WriteTwoDigits(buffer, pos, minutes);
        buffer[pos++] = ':';
        pos += WriteTwoDigits(buffer, pos, seconds);
        return pos - offset;
    }

    private static int WriteTwoDigits(char[] buf, int pos, int val)
    {
        if (val >= 100) return WriteInt(buf, pos, val, false);
        buf[pos] = (char)('0' + (val / 10));
        buf[pos + 1] = (char)('0' + (val % 10));
        return 2;
    }
}
```

- **缩写数字策略**：`SetAbbreviatedNumber` 在 Western 语系下按 $10^3 / 10^6 / 10^9 / 10^{12}$ 写入 `K / M / B / T`；在中文语系下按 $10^4 / 10^8 / 10^{12}$ 写入 `万 / 亿 / 兆`（繁中 `萬 / 億 / 兆`），全程直接操作 `char[]`，**`GC.Alloc == 0 B`**。

#### 核心难点解法 ②：`ZMTextStylePreset`（ScriptableObject）与不翻倍顶点的流光渐变字

```csharp
[CreateAssetMenu(menuName = "ZMUIKit/Text Style Preset", fileName = "ZMTextStyle_New")]
public sealed class ZMTextStylePreset : ScriptableObject
{
    public string StyleTag;                             // 与多语言字体映射绑定
    public TMPro.TMP_FontAsset DefaultFontAsset;
    public Material FontMaterialPreset;                 // 共享 SDF 材质预设（含 1x32 Face LUT）
    public float FontSize = 28f;
    public TMPro.FontStyles FontStyle = TMPro.FontStyles.Normal;
    public Color FaceColor = Color.white;
    public bool EnableVertexGradient;
    public TMPro.VertexGradient VertexGradient;
    public float CharacterSpacing;
    public float LineSpacing;
    public bool AllowGlobalFontScale = true;
}
```

- **不翻倍顶点的三色/五色金属流光字方案**：
  - 传统 UGUI 文本要实现三色及以上渐变（如金色高光-亮黄-暗金-棕褐金属字），需要用 `BaseMeshEffect` 在垂直方向拆分每个字形的四边形网格，导致 **顶点数翻倍（2x~3x）**。
  - `ZMUIKit` 标配 `ZMUI-TextGradient.shader`（扩展 TMP Distance Field Shader）与编辑器梯度生成工具：将设计师配置的任意多色 `UnityEngine.Gradient` 烘焙为极小的 **`1 × 32` LUT 贴图**（体积极小，可合批入图集或直接绑定至 `Material Preset` 的 `_FaceTex` 槽位，设置 `UV Mapping = Character`）。
  - GPU 在 Fragment Shader 中沿字形归一化纵坐标采样 1D LUT，**完全不增加任何顶点数**，支持金属流光 UV 偏移滚动且与同预设文字 100% 合批。
- **编辑器一键全局刷新**：修改任意 `ZMTextStylePreset` 后，点击 Inspector 中的 `Apply to Open Scenes & Prefabs` 按钮，自动批量更新并标记 Dirty，彻底终结“美术改字号/字色，策划改 200 个预制体”的痛苦。

#### 核心难点解法 ③：阿语混排（Arabic RTL + 连字塑形 + BiDi）双轨方案

```mermaid
flowchart LR
    Input["原始输入文本 (含阿语/英文/+50%/富文本标签)"] --> CheckVer{"Unity 6 + UGUI 2.0+ ?"}
    CheckVer -- "是 (ZM_UIKIT_UGUI_2)" --> TrackA["轨道 A: Unity 官方 Advanced Text Generator"]
    TrackA --> HarfBuzz["HarfBuzz 连字塑形 + ICU 完整 BiDi + Dynamic Font"]
    HarfBuzz --> AlignA["自动双向镜像对齐 (Left 与 Right 互换) 并渲染"]

    CheckVer -- "否 (2021 / 2022 LTS)" --> TrackB["轨道 B: ZMRtlTextPreprocessor (托管管线)"]
    TrackB --> S1["1. 富文本词法隔离: 保护 sprite / link / color / size 标签"]
    S1 --> S2["2. ZMArabicShaper: 词首/词中/词尾/孤立形 + Lam-Alef 连字塑形"]
    S2 --> S3["3. ZMBidiReordering: 轻量 UAX #9 分段重排 (保持 LTR 英文与 +50% 顺序)"]
    S3 --> S4["4. 富文本标签精准回填 + 自动切换 TMP 对齐方向"]
    S4 --> RenderB["输出至 TMP 网格生成"]
```

- **轨道 B 关键防错机制（Unity 2021/2022 LTS）**：
  1. **富文本标签不倒置**：若直接反转字符串，`<color=#FF0000>` 会被反转成 `>0000FF#=roloc<` 彻底失效。管线第一步将所有合法 TMP 富文本标签（`<sprite=...>`, `<link=...>`, `<color=...>`, `<b>`, `</color>` 等）替换为不可见占位索引（存储在复用数组），BiDi 重排时将成对开闭标签随其包裹的逻辑文本段同步重排，最后精确回填，保证 `<link>` 点击区域与 `<sprite>` 图文混排位置 100% 准确；
  2. **阿语塑形查表**：采用静态常量数组映射 `U+0621..U+064A` 到 Arabic Presentation Forms-B (`U+FE70..U+FEFF`) 的四态字形（Isolated / Final / Initial / Medial），并显式处理 `Lam (U+0644) + Alef (U+0622/0623/0625/0627)` 强制连字规则与透明变音符号（Tashkeel `U+064B..U+065F`）穿透判定；
  3. **强/弱字符混排**：数字、`+50%`、英文玩家名、括号镜像（`(` <-> `)`）按 UAX #9 规则划分为 LTR Run，在 RTL 主段落中按视觉从右到左排列 Run，而 Run 内部维持从左到右阅读顺序。

---

### 5.2 开箱即用全彩 Emoji 全链路工程方案

Emoji 是商业游戏聊天室、公会公告、玩家昵称的高频刚需，但 Unity 原生 TMP 面临“开箱无图集、跨版本彩色字体黑盒、变体选择符乱码、ZWJ 组合撕裂、地区旗帜合规审核风险”五大痛点。`ZMUIKit` 给出完整的全链路工业级方案。

#### 5.2.1 合规图源选型规范

| 图源方案 | 开源/版权协议 | 商用合规性 | `ZMUIKit` 决策 |
| :--- | :--- | :--- | :--- |
| **Microsoft Fluent Emoji (Flat / 3D)** | **MIT License** | 商业完全安全、无传染性、无需署权 | **Core Lite 默认内置图源（首选）** |
| **Google Noto Color Emoji** | **Apache 2.0 / SIL OFL 1.1** | 商业完全安全、全量 Unicode 15.1 覆盖 | **Full 扩展包（COLRv0 / CBDT 字体源）首选** |
| Twemoji | CC-BY 4.0 | 需在产品致谢页明确署名 | 可选用户自定义导入 |
| OpenMoji | CC-BY-SA 4.0 | **存在 ShareAlike 传染性条款** | **严禁收录** |
| Apple Color Emoji | Apple 专有版权 | **严禁非 Apple 系统分发商用** | **严禁收录** |

#### 5.2.2 双轨 Emoji 资产架构

```mermaid
flowchart TB
    TextInput["玩家输入 / 聊天文本 (含 Unicode Emoji / ZWJ / VS16 / 旗帜)"] --> Pre["ZMEmojiPreprocessor (IZMTextPreprocessor)"]
    Pre --> Filter{"合规旗帜过滤开启?"}
    Filter -- "是" --> StripFlag["剥离 Regional Indicator (U+1F1E6..U+1F1FF) 与 Subdivision Flag"]
    Filter -- "否" --> VS16["过滤 U+FE0F / U+FE0E 变体选择符"]
    StripFlag --> VS16
    VS16 --> Trie["扁平化 ZMEmojiTrie 匹配 ZWJ 与肤色组合"]

    Trie --> Track1["轨道 1: Core 内置 Lite 包 (~400 KB)"]
    Trie --> Track2["轨道 2: Full 全量扩展包 (3700+ 表情)"]

    Track1 --> LiteAsset["Resources/ZMUIKit/Emoji/ZM_Emoji_Lite_SpriteAsset (1024x1024 Top 250)"]
    LiteAsset --> GlobalFallback["启动自动挂载 TMP 全局 Fallback (通杀 2021/2022/Unity 6)"]

    Track2 --> FullAsset["Samples~/02-FullEmojiPack (锁定 COLRv0 / CBDT 彩色字体表)"]
    FullAsset --> HotUpdate["通过 IUIAssetProvider 打入独立热更 AB 包按需加载注入"]
```

1. **轨道 1：Core 内置 Lite 包（~400 KB，零配置开箱即用）**
   - 精选全球游戏聊天、情绪反馈、战斗播报最高频的 **Top 250 表情**（覆盖 95% 以上日常玩家输入）；
   - 烘焙为单张 `1024 × 1024` 图集（推荐移动端 ASTC 6×6 / PC BC7 压缩，最终包体增量严格控制在 **~380–450 KB**）+ 完整 Unicode 码位索引的 `TMP_SpriteAsset`；
   - `ZMUIKitBootstrap` 在 `BeforeSceneLoad` 阶段根据 `ZMUIKitSettings.AutoAttachLiteEmojiFallback` 自动将其加入 `TMP_Settings.defaultSpriteAsset.fallbackSpriteAssets`（若项目无默认 SpriteAsset 则设为默认）；
   - **通杀 Unity 2021 / 2022 / Unity 6**，零配置装包即刻在 `ZMText` 与 `ZMInput` 中渲染彩色 Emoji。
2. **轨道 2：扩展 Full 全量包（3700+ Unicode 15.1 表情）**
   - 置于 `Samples~/02-FullEmojiPack` 或通过菜单 `Tools/ZMUIKit/Emoji/Import Full Emoji Pack` 导入；
   - **明确规避引擎深坑**：Unity 内置的 FreeType 光栅化器对 OpenType `COLRv1`（矢量渐变表）与 `OT-SVG` 支持不完整，在多版本/多平台上会渲染为空白豆腐块 `□`。`ZMUIKit` 扩展包及构建管线**强制锁定经验证的 `COLRv0` 或 `CBDT/CBLC` 彩色位图表**（如 `NotoColorEmoji-CBDT.ttf` 规范化子集），并在编辑器导入时进行二进制 SFNT 表头校验，一旦检测到 `COLR` v1 或 `SVG ` 表立即阻断报错；
   - 支持标记为远程热更资产，游戏启动进入聊天模块前通过 `IUIAssetProvider.LoadAsync<TMP_FontAsset>("emoji_full_font")` 异步加载并注入 TMP 全局 Fallback 列表，不占用首包体。

#### 5.2.3 运行时 `ZMEmojiPreprocessor`（零/低分配 + 扁平化 Trie）

```csharp
namespace ZM.UIKit.Emoji
{
    /// <summary>
    /// 紧凑扁平化 Trie 节点（全值类型结构体数组，零托管对象碎片，支持 Asset 序列化）。
    /// </summary>
    [Serializable]
    public struct ZMEmojiTrieNode
    {
        public int CodePoint;        // 当前节点 Unicode 标量值 (UTF-32)
        public int FirstChildIndex;  // 子节点起始下标 (-1 表示无子节点)
        public short ChildCount;     // 子节点数量（按 CodePoint 升序排列，支持二分查找）
        public int MappedPuaCode;    // 命中的 PUA 私有区码位 (U+E000..U+F8FF，0 表示非终结节点)
    }

    public sealed class ZMEmojiPreprocessor : IZMTextPreprocessor
    {
        private readonly ZMEmojiTrieAsset m_Trie;
        private readonly bool m_StripRegionFlags;
        private readonly StringBuilder m_Buffer = new StringBuilder(128);

        public string PreprocessText(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            // Fast-path：纯 ASCII 文本零拷贝直接返回（覆盖 80%+ 系统 UI 文本）
            if (!ContainsPotentialEmojiOrNonBmp(text)) return text;

            m_Buffer.Clear();
            // 1. 跳过富文本标签 <...> 内部
            // 2. 解码 UTF-16 代理对为 UTF-32 CodePoint
            // 3. 若开启合规开关，跳过 Regional Indicator (0x1F1E6..0x1F1FF) 及 Tag 序列
            // 4. 自动忽略 U+FE0F (VS16) / U+FE0E (VS15) 消除多余空白方块
            // 5. 贪婪匹配 Trie 最长 ZWJ / 肤色修饰序列：
            //    - 命中：输出单码位 PUA 字符（对应 SpriteAsset 码位）
            //    - 未命中 ZWJ 序列：优雅降级为序列首基表情（跳过后续 U+200D 与附属码位），防止碎裂为多图
            return m_Buffer.ToString();
        }
    }
}
```

#### 5.2.4 配套组件与编辑器构建器

1. **`ZMEmojiPicker`（开箱即用虚拟网格表情选择面板）**
   - 内置常用分类 Tab（最近使用 / 表情符号 / 手势人物 / 活动物品 / 项目自研表情）；
   - 基于虚拟网格池化复用，支持 250~3700 个表情流畅 60fps 滑动；
   - 一键绑定目标 `ZMInput`，点击自动在光标处插入合法 Unicode 序列（与字素簇校验无缝协同），并持久化“最近使用 Top 24”。
2. **编辑器「自研表情 + 通用 Emoji 图集合并构建器」**
   - 窗口入口：`Tools/ZMUIKit/Emoji/Atlas & SpriteAsset Builder`；
   - 支持将项目自定义公会表情、角色 Q 版贴纸（PNG 目录）与 Fluent/Noto 通用 Emoji 合并打包进 **同一张图集与同一个 `TMP_SpriteAsset`**，自动分配 PUA 码位与别名 `<sprite name="guild_smile">`，消灭多 SpriteAsset Fallback 导致的额外 DrawCall 切换。
3. **审核合规开关「一键剔除敏感旗帜区段」**
   - **构建期剔除**：构建器勾选 `Exclude Regional & Subdivision Flags`（默认推荐开启，尤其面向全球多区发行项目），打包图集与 Trie 时物理移除全部 `U+1F1E6..U+1F1FF`（国旗/地区旗组合）与 `U+1F3F4` + `U+E0020..U+E007F`（地区细分旗）；
   - **运行期过滤**：`ZMEmojiComplianceFilter` 可由服务器下发配置动态开关，即时屏蔽玩家通过系统输入法键入的敏感旗帜字符。

---

### 5.3 `ZMButton`（继承 `Button`）& `ZMEmptyRaycast`（继承 `MaskableGraphic`）

#### `ZMButton` 核心规格与 API

```csharp
namespace ZM.UIKit.Components
{
    [DisallowMultipleComponent]
    public class ZMButton : UnityEngine.UI.Button,
        IBeginDragHandler, IDragHandler, IEndDragHandler,
        IZMTickable, IZMWindowVisibilityObserver
    {
        [Header("防连点冷却")]
        [SerializeField] private float m_CooldownOverride = -1f; // <0 继承全局默认 (如 0.25s)，0 禁用

        [Header("交互模式")]
        [SerializeField] private bool m_EnableDoubleClick;
        [SerializeField] private float m_DoubleClickInterval = 0.28f;
        [SerializeField] private bool m_EnableLongPress;
        [SerializeField] private float m_LongPressThreshold = 0.45f;
        [SerializeField] private bool m_LongPressRepeat;
        [SerializeField] private float m_RepeatInitialInterval = 0.22f;
        [SerializeField] private float m_RepeatMinInterval = 0.05f;
        [SerializeField] private float m_RepeatAccelFactor = 0.85f;

        [Header("物理防误触与 ScrollRect 穿透")]
        [SerializeField] private float m_CancelDragThresholdMm = 4.0f; // 基于 Screen.dpi 换算像素
        [SerializeField] private bool m_PassDragToParentScroll = true;

        [Header("弹性动效与音效 Key")]
        [SerializeField] private bool m_EnablePressScale = true;
        [SerializeField] private float m_PressedScale = 0.94f;
        [SerializeField] private float m_ScaleDuration = 0.08f;
        [SerializeField] private ZMButtonSoundMode m_SoundMode = ZMButtonSoundMode.Default;
        [SerializeField] private string m_SoundKey;

        [Header("热区四向外扩 (Left, Bottom, Right, Top)")]
        [SerializeField] private Vector4 m_RaycastExtraPadding;

        // 事件暴露（同时保留基类 onClick 100% 兼容）
        public event Action OnDoubleClick;
        public event Action OnLongPressStart;
        public event Action<int> OnLongPressRepeat; // 参数为当前连发次数
        public event Action OnLongPressEnd;

        public int TickSlotIndex { get; set; } = -1;
    }
}
```

#### 关键工程难题解法

1. **基于 `Screen.dpi` 的物理滑出防误触**：
   - 不同分辨率设备（720p 安卓机 vs 460ppi iPhone Pro vs 4K PC）写死像素阈值体验极差。`ZMButton` 通过 `float dpi = Screen.dpi > 0f ? Screen.dpi : 160f; float thresholdPx = (m_CancelDragThresholdMm / 25.4f) * dpi;` 计算物理毫米阈值，手指移动超过 `4mm` 即取消本次点击并复位缩放。
2. **`ScrollRect` 拖拽事件穿透机制**：
   - 痛点：列表中嵌套按钮时，手指落在按钮上滑动会吃掉 `ScrollRect` 拖拽事件，导致列表划不动。
   - 解法：`ZMButton` 实现 `IBeginDragHandler / IDragHandler / IEndDragHandler`。`OnBeginDrag` 时向上沿父节点查找并缓存父级 `ScrollRect`（或任意 `IDragHandler`）引用（跳过自身，零 GC）；一旦判定发生拖拽：
     1. 立即置 `m_CancelledByDrag = true`，中止长按计时器并恢复缩放；
     2. 通过 `ExecuteEvents.Execute` 将 `BeginDrag / Drag / EndDrag` 精确转发给父级处理器；
     3. `OnPointerClick` 检测到 `m_CancelledByDrag` 为真时直接静默返回，绝不误触发点击。
3. **长按加速连发与 0 常驻 Update**：
   - 仅在 `OnPointerDown` 且启用长按时，调用 `ZMUITickManager.Register(this)`；在 `OnPointerUp / OnPointerExit / OnDisable / OnWindowVisibilityChanged(false)` 时立即 `Unregister(this)`。长按进入连发模式后，每次触发间隔乘以 `m_RepeatAccelFactor` 并下限钳制于 `m_RepeatMinInterval`，适用于商城批量购买、强化加点等核心玩法。
4. **`ZMEmptyRaycast` 与四向外扩热区**：
   - `ZMEmptyRaycast` 继承 `MaskableGraphic`，彻底覆写 `OnPopulateMesh(VertexHelper vh) => vh.Clear();`，并空实现 `SetMaterialDirty()`、`SetVerticesDirty()`、`Rebuild()`。用于模态背景遮罩、扩大点击区域透明层，实现 **0 顶点、0 DrawCall、0 GPU Overdraw**；
   - 四向外扩热区（Padding）：支持对小图标按钮（如 `32×32` 关闭按钮）零新增节点直接外扩点击范围（例如四向各扩 `16px` 达到苹果 HIG 44pt 规范），同时在 Editor Scene 视图绘制绿色虚线框 Gizmos，所见即所得。

---

### 5.4 `ZMImage` / `ZMRawImage` 与单 Pass SDF UI Shader 设计

#### 组件规格与序列化字段

```csharp
namespace ZM.UIKit.Components
{
    public enum ZMShapeMode : byte
    {
        None = 0,          // 标准矩形（走 SDF Shader 仍支持置灰与合批）
        RoundedRect = 1,   // 四角独立圆角矩形
        Circle = 2         // 正圆 / 胶囊圆（零多边形锯齿，仅 4 顶点）
    }

    public enum ZMMirrorMode : byte
    {
        None = 0,
        Horizontal = 1,    // 左右镜像（半宽贴图省 50% 显存）
        Vertical = 2,      // 上下镜像（半高贴图省 50% 显存）
        Quad = 3           // 四象限对称（1/4 贴图省 75% 显存）
    }

    [DisallowMultipleComponent]
    public class ZMImage : UnityEngine.UI.Image
    {
        [SerializeField] private ZMShapeMode m_ShapeMode = ZMShapeMode.None;
        [SerializeField] private Vector4 m_CornerRadii; // x=TL, y=TR, z=BR, w=BL (px)
        [SerializeField] private float m_OutlineWidth;
        [SerializeField] private Color32 m_OutlineColor = new Color32(255, 255, 255, 255);
        [SerializeField] private float m_EdgeSoftness = 1.0f;
        [Range(0f, 1f)]
        [SerializeField] private float m_GrayscaleWeight;
        [SerializeField] private ZMMirrorMode m_MirrorMode = ZMMirrorMode.None;
        [SerializeField] private Vector4 m_RaycastExtraPadding;

        private UIAssetHandle<Sprite> m_SpriteHandle;

        public void SetCornerRadii(float uniformRadius);
        public void SetCornerRadii(Vector4 tlTrBrBl);
        public void SetOutline(float width, Color32 color);
        public void SetGrayscale(float weight);
        public void SetSpriteAsync(string assetKey, bool setNativeSize = false, CancellationToken ct = default);
    }
}
```

#### 单 Pass SDF UI Shader 核心 HLSL 算法（`Shaders/ZMUI-Common.hlsl` & `ZMUI-SDF.shader`）

仅需标准 UGUI 的 **4 个顶点 / 2 个三角形**，利用屏幕空间硬件偏导数 `fwidth()` 实现分辨率无关的平滑抗锯齿圆角、圆形与内描边，**完全兼容 Built-in RP 与 URP**：

```hlsl
// 计算四角独立圆角矩形的有向距离场（Signed Distance Field）
// p: 相对矩形中心的像素坐标; b: 矩形半尺寸 (width*0.5, height*0.5)
// r: 四角半径 (x=TR, y=BR, z=TL, w=BL)
float ZM_SdRoundedBox(float2 p, float2 b, float4 r)
{
    r.xy = (p.x > 0.0) ? r.xy : r.zw;
    r.x  = (p.y > 0.0) ? r.x  : r.y;
    float2 q = abs(p) - b + r.x;
    return min(max(q.x, q.y), 0.0) + length(max(q, 0.0)) - r.x;
}

// Fragment 核心渲染逻辑（摘录）
half4 ZM_EvalSDF(
    half4 texColor,
    half4 fillColor,
    float2 localNormUV,      // TEXCOORD0.zw (0..1)
    float4 rectOutlineSoft,  // xy=RectSize(px), z=OutlineWidth(px), w=Softness(px)
    float4 radiiTLTRBRBL,    // 四角半径
    float  grayscaleWeight,
    float  shapeMode,
    half4  outlineColor)
{
    half4 col = texColor * fillColor;

    // 1. 连续权重置灰 (Rec.601 Luminance)
    if (grayscaleWeight > 0.001)
    {
        half lum = dot(col.rgb, half3(0.299, 0.587, 0.114));
        col.rgb = lerp(col.rgb, half3(lum, lum, lum), grayscaleWeight);
    }

    // 2. SDF 形状裁切与内描边
    if (shapeMode > 0.5)
    {
        float2 halfSize = rectOutlineSoft.xy * 0.5;
        float2 p = (localNormUV - 0.5) * rectOutlineSoft.xy;

        float dist;
        if (shapeMode > 1.5) // Circle 模式
        {
            float radius = min(halfSize.x, halfSize.y);
            dist = length(p) - radius;
        }
        else // RoundedRect 模式
        {
            // 按顺序映射至 (TR, BR, TL, BL) 并防半径溢出
            float maxR = min(halfSize.x, halfSize.y);
            float4 r = min(float4(radiiTLTRBRBL.y, radiiTLTRBRBL.z, radiiTLTRBRBL.x, radiiTLTRBRBL.w), maxR);
            dist = ZM_SdRoundedBox(p, halfSize, r);
        }

        // fwidth 硬件屏幕空间抗锯齿，适配任意 Canvas 缩放与 DPI
        float aa = max(fwidth(dist), 0.001) * max(rectOutlineSoft.w, 1.0);
        float outerAlpha = 1.0 - smoothstep(-aa, aa, dist);

        // 内描边混合（仅在 dist 处于 [-outlineWidth, 0] 区间内平滑过渡）
        float outlineW = rectOutlineSoft.z;
        if (outlineW > 0.01)
        {
            float innerAlpha = 1.0 - smoothstep(-aa, aa, dist + outlineW);
            half4 strokeCol = outlineColor;
            strokeCol.a *= fillColor.a;
            col = lerp(strokeCol, col, innerAlpha);
        }

        col.a *= outerAlpha;
    }

    return col;
}
```

#### `ZMMirrorMode` 对称顶点生成与级联一键置灰

1. **对称九宫格/平铺省显存算法**：
   - 在 `OnPopulateMesh(VertexHelper vh)` 中借用 `ZMVertexPool.RentScope(out var verts)` 获取基准网格顶点（支持 `Simple` 与 `Sliced` 模式）；
   - **`Horizontal` 模式**：将原始网格在 X 轴压缩至左半区 `[rect.xMin, centerX]`，然后镜像复制一份顶点至右半区 `[centerX, rect.xMax]`（顶点顺序翻转保持顺时针正面朝向，UV 保持对称映射），美术只需出左半边底框贴图，**显存直降 50%**；
   - **`Quad` 模式**：原始网格压缩至左下（或左上）1/4 象限，镜像生成其余三个象限，**显存直降 75%**，且因为仍使用单张图集纹理，**不增加任何 DrawCall**。
2. **级联一键置灰（`ZMGraphicGrayscaleUtility.SetGrayscaleRecursive(GameObject root, float weight)`）**：
   - 遍历子树内所有 `ZMImage`、`ZMRawImage`、`ZMText`，直接修改其顶点置灰权重并触发轻量 `SetVerticesDirty()`，**零材质切换、零断合批**。
3. **`ZMRawImage` 同步赋能**：
   - 复用同一套 `ZMUI-SDF.shader` 与顶点通道协议，使动态下载的活动大图、玩家微信/渠道外链头像无需外挂 Stencil `Mask` 即可直接呈现硬件抗锯齿圆角/正圆效果，消灭 Mask 带来的 2 次额外 DrawCall 开销。

---

### 5.5 `ZMInput`（继承 `TMP_InputField`）

#### 1. 跨平台软键盘高度动态探测与面板平滑上推

移动端输入框最常见线上缺陷：玩家点击底部聊天输入框时，系统软键盘弹起将输入框完全遮挡，且国产安卓定制 ROM（MIUI/ColorOS/OriginOS/HarmonyOS）下 Unity 原生 `TouchScreenKeyboard.area` 频繁返回 `Rect.zero`。

- **`IZMKeyboardHeightProvider` 跨平台探测实现**：
  - **iOS**：读取 `TouchScreenKeyboard.area.height`，叠加横竖屏及 Home Indicator 安全区偏移校正；
  - **Android**：通过轻量缓存的 `AndroidJavaObject` 查询 `UnityPlayer.currentActivity.getWindow().getDecorView().getWindowVisibleDisplayFrame(rect)`，计算 `Screen.height - rect.height()`，准确覆盖所有主流安卓定制系统及悬浮键盘；
  - **Editor / PC**：返回 `0`（不触发位移，保留模拟调试开关）。
- **`ZMKeyboardAvoidance` 自动避让逻辑**：
  - 仅在 `ZMInput` 获得焦点（`onSelect`）后激活监听注册至 `ZMUITickManager`，失焦或键盘隐藏后立即注销（0 常驻 Update）；
  - 计算 `ZMInput` 底边在屏幕空间的 Y 坐标与 `keyboardTopY + extraMargin` 的重叠差值 $\Delta y$，通过 `IUITweenDriver.AnimateAnchoredPosition` 将关联容器 `RectTransform` 平滑上推 $\Delta y / \text{canvas.scaleFactor}$，键盘收起时平滑归位。

#### 2. 字素簇（Grapheme Cluster）安全字数校验器（`ZMGraphemeValidator`）

- **痛点**：Unity 原生 `characterLimit` 按 UTF-16 `string.Length`（`char` 数量）截断。单个常见 Emoji（如 `😀` = `\uD83D\uDE00`）占 2 个 `char`，而一个 ZWJ 组合 Emoji（如 `👨‍👩‍👧‍👦`）占 11 个 `char`。原生截断极易把高低代理对从中间劈开，留下孤立的高代理项，导致客户端显示 `` 乱码甚至引发后端 MySQL `utf8mb4` 入库异常！
- **解法**：`ZMInput` 接管 `onValidateInput` 与粘贴剪贴板逻辑，使用 `ZMGraphemeValidator` 按真实人类视觉字符（Unicode Extended Grapheme Cluster）计数——以 .NET 标准 `System.Globalization.StringInfo` 为语义基线，并在热路径采用无分配 UTF-16 代理对 / 变体选择符 / 肤色修饰符 / ZWJ 状态机扫描器实现 0-GC 计数与截断：

```csharp
namespace ZM.UIKit.Components
{
    public enum ZMLengthCountMode : byte
    {
        GraphemeCluster = 0,     // 1 汉字 = 1 英文 = 1 完整 Emoji (含 ZWJ) = 1 单位
        WeightedDisplayWidth = 1 // ASCII = 1，CJK / 完整 Emoji = 2 单位（适合昵称等宽限制）
    }

    public static class ZMGraphemeValidator
    {
        /// <summary>计算字符串包含的视觉字素数量（支持跨代理对与 ZWJ 序列，0-GC 状态机）。</summary>
        public static int CountUnits(ReadOnlySpan<char> text, ZMLengthCountMode mode);

        /// <summary>
        /// 保证绝不在 UTF-16 高低代理对、变体选择符、肤色修饰符或 ZWJ 序列中间截断。
        /// 始终返回合法完整的 UTF-16 字符串。
        /// </summary>
        public static string SafeTruncate(string text, int maxUnits, ZMLengthCountMode mode);

        /// <summary>检测单次键入/粘贴片段是否超出上限，超限时自动安全裁切至最大可容纳完整字素。</summary>
        public static bool ValidateAndClamp(
            string currentText,
            string insertedText,
            int maxUnits,
            ZMLengthCountMode mode,
            out string clampedInsertion);
    }
}
```

---

### 5.6 高价值商业扩展模块架构规格（v1.5 ~ v2.0 接口预留）

为保证 v1.0 底座与后续高级商业模块的无缝演进，v1.0 阶段即锁定以下五大扩展模块的包内命名空间与核心接口契约：

#### 1. `ZMSafeArea`（全形态屏幕适配）
- **0-Update 事件驱动**：重写 `OnRectTransformDimensionsChange()` 与 `OnEnable()`，对比缓存的 `(Screen.safeArea, Screen.width, Screen.height, Screen.orientation)`，仅发生变化时重算 `anchorMin / anchorMax`；
- **三大场景覆盖**：① iOS 灵动岛/刘海屏与底部横条（支持按边独立勾选 `ConformLeft/Right/Top/Bottom`）；② 安卓折叠屏运行时动态展开/折叠即时重排；③ PC / 带鱼屏（21:9、32:9）核心 HUD **`maxAspectRatio`（如 `2.15f`）最大宽高比居中约束**，避免超宽屏下血条与小地图被拉到视野边缘。

#### 2. `ZMScroll`（0-GC 不等高虚拟列表）
- **数据与视图分离接口**：
  ```csharp
  public interface IZMScrollDataSource
  {
      int GetItemCount();
      float GetItemPrimarySize(int index); // 支持不等高聊天气泡动态估算与回写
      int GetItemTypeId(int index);        // 多模板池化复用键
      void OnBindItem(int index, ZMScrollItemView itemView);
      void OnRecycleItem(ZMScrollItemView itemView);
  }
  ```
- **核心算法**：维护 Fenwick Tree（树状数组）动态前缀和，实现不等高 Item 尺寸变更 `O(log N)` 更新、视口首个可见索引 `O(log N)` 二分定位；支持 `maxSpawnPerFrame` 分帧实例化消除打开长列表首帧卡顿；同模板节点池 0-GC 复用；在 `ZMUI` 伪隐藏时自动清零滚动惯性。

#### 3. `ZMGuideMask`（单 Pass SDF 新手引导挖洞遮罩）
- **渲染**：单张全屏 `ZMGuideMask`（继承 `MaskableGraphic`）配合 `ZMUI-GuideMask.shader`，通过数组 Uniform 支持单 Pass 同时挖出 **1~4 个** 圆角矩形或圆形高亮洞 + 软边羽化 + 呼吸缩放动画，仅耗 **1 DrawCall**；
- **精准点击透传**：实现 `ICanvasRaycastFilter.IsRaycastLocationValid(Vector2 sp, Camera eventCamera)`——当点击坐标落入任意激活挖洞区域内部时返回 `false`（Raycast 穿透给下方目标按钮），落入遮罩阴影区返回 `true`（拦截误点并可触发引导提示回调）。

#### 4. `ZMRedDot`（Trie 前缀树冒泡聚合红点系统）
- **数据结构**：以 `/` 分隔路径（如 `"Main/Mail/System"`、`"Main/Mail/Guild"`）构建内存 Trie 前缀树；业务层仅需更新叶子节点数值 `ZMRedDotManager.SetCount("Main/Mail/System", 3)`，引擎沿父指针 **`O(depth)` 向上增量冒泡聚合**，彻底杜绝每帧轮询扫描；
- **表现绑定**：`ZMRedDotView` 仅绑定一个路径字符串，支持三种商业标准表现：`DotOnly`（纯红点）、`Number`（带上限溢出格式化如 `99+`，复用 `ZMText` 0-GC 写入）、`NewBadge`（文字徽标）。

#### 5. `ZMNavigationGroup`（PC / Steam / 主机手柄焦点防丢失引擎）
- **焦点守护**：订阅焦点变更并在失焦瞬间拦截，解决“PC 端手柄操作时鼠标误点空白处导致 `EventSystem.currentSelectedGameObject == null` 遥控器彻底失灵”的致命问题；
- **弹窗焦点栈**：`ZMNavigationStack.PushScope(group)` / `PopScope()`，打开二级确认弹窗时自动压栈记住底层界面上次焦点，关闭弹窗瞬间精准恢复原焦点按钮；
- **滚动列表自动跟随**：当手柄方向键移动焦点至 `ScrollRect` / `ZMScroll` 视口边缘或外部项时，自动通过 `IUITweenDriver` 平滑滚动将选中项居中展示。

---

## 6. L1 · 编辑器工作流、性能抓鬼仪与无损迁移管线

### 6.1 `GameObject/ZMUIKit/...` 规范化创建菜单

右键 Hierarchy 面板提供 `ZMUIKit/` 快捷创建组，所有新创建控件强制落实最佳实践默认值，从源头消灭隐患：

| 创建项 | 默认组件配置 | 性能防呆默认值 |
| :--- | :--- | :--- |
| `ZMText` | `ZMText` + 默认预设 | **`raycastTarget = false`**，自动检查 Canvas 通道 |
| `ZMImage` | `ZMImage` + `ZMUI-SDF` 共享材质 | **`raycastTarget = false`**，自动开启 Canvas `TexCoord1~3` |
| `ZMRawImage` | `ZMRawImage` + `ZMUI-SDF` 共享材质 | **`raycastTarget = false`** |
| `ZMButton` | `ZMImage` + `ZMButton` + 子节点 `ZMText` | 根节点 `raycastTarget = true`，子节点文本 **`raycastTarget = false`** |
| `ZMEmptyRaycast` | `ZMEmptyRaycast` | `raycastTarget = true`，0 顶点 0 Overdraw |
| `ZMInput` | `ZMImage` + `ZMInput` + 占位/文本 `ZMText` | 内置开启字素簇校验器与软键盘避让 |

### 6.2 `ZMUIProfiler` 一键 UI 性能抓鬼诊断仪

窗口入口：`Tools/ZMUIKit/UI Performance Profiler`，同时提供 SceneView 顶部悬浮 Overlay 开关，包含三大诊断引擎：

1. **Raycast 热区着色叠层（Raycast Inspector Overlay）**
   - 在 Scene 视图实时扫描所有激活 `Graphic`：
     - **绿色实框**：合法交互控件（挂载 `Selectable` / `IPointerClickHandler` 等交互接口）；
     - **绿色虚线框**：`ZMButton` / `ZMImage` 的 `raycastExtraPadding` 外扩真实点击范围；
     - **红色高危告警框**：勾选了 `raycastTarget == true` 但自身及父链无任何事件监听接口的冗余展示型图片/文本，支持 **一键批量关闭冗余 RaycastTarget**。
2. **GPU Overdraw 层数热力图（Overdraw Heatmap）**
   - 提供专用 `Shaders/Debug/ZMUI-Overdraw.shader`（`Blend One One`，输出固定低步长着色系数），在 PlayMode 或专用调试相机下通过材质替换实时呈现 UI 重绘层数热力图（蓝=1~2 层安全，黄=3~4 层警告，亮红/白=5+ 层高危），帮助美术与程序快速定位看不见的透明全屏底图叠层。
3. **断合批原因静态/动态诊断器（Batch Break Analyzer）**
   - 模拟 UGUI `CanvasBatcher` 的深度分析与排序规则，按实际绘制顺序列出目标 `Canvas` 内的每个 DrawCall Batch 及其切分元凶：
     - `Material Mismatch`（检测到某组件实例化了独立材质球，高亮标红）；
     - `Texture / Atlas Switch`（跨图集散图打断合批）；
     - `Depth Interleaving`（Image 与 Text 交错穿插导致无法合并，提示调整 Hierarchy 层级分离底图与文字）；
     - `Mask / Stencil Change`（建议改用 `RectMask2D` 或 `ZMImage` SDF 圆角替代 `Mask`）；
     - `Missing Canvas Channels`（提示未勾选 `TexCoord1~3` 导致 SDF 异常）。
   - 每条诊断结论支持点击 **Ping 定位到具体节点**，并附带一键自动修复动作。

### 6.3 存量工程无损迁移向导（Migration Wizard）

窗口入口：`Tools/ZMUIKit/Migration Wizard`，解决老项目接入新 UI 库最大的顾虑——“替换组件会丢引用、丢 `onClick` 回调、丢 Prefab Variant 覆盖”。

```mermaid
flowchart TB
    Start["选择扫描范围 (指定文件夹 / 选定 Prefab / 当前 Scene)"] --> Scan["静态扫描目标组件 (Text / TMP / Button / Image / RawImage / TMP_InputField / 旧 ZMUGUIPro)"]
    Scan --> Classify{"迁移策略分类"}

    Classify -- "同源继承升级 (TMP 转 ZMText / Button 转 ZMButton / Image 转 ZMImage / TMP_InputField 转 ZMInput)" --> YamlMode["策略 A: YAML m_Script GUID + FileID 原地重写"]
    YamlMode --> GuaranteeA["100% 保留所有外部脚本引用 + onClick 回调 + Prefab Variant Override + Animation 路径"]

    Classify -- "跨基类升级 (UGUI Legacy Text 转 ZMText)" --> ConvertMode["策略 B: SerializedObject 字段镜像拷贝 + 全工程引用重绑定"]
    ConvertMode --> MappingB["字体资产映射表 + 字号/对齐/行距/BestFit 转译"]

    Classify -- "旧版 ZMUGUIPro 组件升级" --> LegacyMode["策略 C: ZMMigrationMappingProfile 定制字段无损转译"]
    LegacyMode --> MappingC["圆角/描边/音效Key/多语言Key/置灰属性自动迁移"]

    GuaranteeA --> DryRun["生成 Dry-Run 预检 Diff 报告 + 自动备份回滚清单"]
    MappingB --> DryRun
    MappingC --> DryRun
    DryRun --> Execute["确认执行、AssetDatabase.Refresh 并自动跑通校验测试"]
```

- **策略 A（同源继承 YAML 原地重写）技术细节**：
  - 因为 `ZMText : TextMeshProUGUI`、`ZMButton : Button`、`ZMImage : Image`、`ZMRawImage : RawImage`、`ZMInput : TMP_InputField` 严格保持继承关系且不破坏基类序列化字段名，在 Unity 文本序列化（`Force Text`）格式下，仅需将对应 `MonoBehaviour` 块的 `m_Script: {fileID: ..., guid: <OldGuid>, type: 3}` 精准替换为目标 `ZM` 脚本的 `{fileID: 11500000, guid: <NewZMGuid>, type: 3}`，并在尾部追加新字段默认值；
  - Unity 重新加载资产后，所有序列化属性、跨 Prefab 节点引用、Inspector 中绑定的 `onClick` 持久化事件、`Prefab Variant` 差异记录及 `AnimationClip` 属性曲线 **100% 完整保留，零断链**。

### 6.4 `IPreprocessBuildWithReport` 出包防呆体检管线

通过实现 `IPreprocessBuildWithReport`（打包前）与 `IPostprocessBuildWithReport`（打包后），在 CI 及本地出包时自动执行四项防呆守卫：

1. **Dynamic `TMP_FontAsset` 编辑器残留贴图自动清空与还原**：
   - 痛点：开发期在 Scene 视图预览文字时，Dynamic 字体会自动往 `.asset` 里写入大量字形 Atlas 贴图数据，若直接打包会导致单字体文件虚胖 8~30 MB；
   - 防呆机制：`OnPreprocessBuild` 自动定位所有标记为 `Dynamic` 的 `TMP_FontAsset`，记录其状态并调用 `ClearFontAssetData(true)` 清理残留字形缓存；`OnPostprocessBuild`（含构建失败兜底钩子）自动还原开发期状态，避免团队 Git 工作区产生脏 diff。
2. **多语言 Key 静态扫描**：遍历打包列表中的 Prefab / Scene，核验所有非空 `ZMText.m_LocalizationKey` 在多语言表中的存在性，缺失时输出可定位日志（支持配置为 Warning 或 Fail Build 门禁）。
3. **资产合规与性能审计**：扫描是否开启敏感旗帜剔除、是否存在超限大尺寸非压缩 UI 纹理、统计冗余 `raycastTarget` 比例并生成 JSON 报告输出至 `Logs/ZMUIKit-BuildAudit.json`。

---

## 7. `ZMUI` × `ZMAsset` 生态无缝联动协议

所有联动能力均通过 L4/Synergy 契约接口与 `Samples~/04-ZMUI-ZMAsset-Bridge` 解耦，不破坏 `ZMUIKit` 的 Standalone 零依赖纯净性。

### 7.1 `ZMUI` 自动化窗口代码生成器对齐规范

当工程激活 `ZM_UIKIT_HAS_ZMUI` 宏并导入桥接脚本后，`ZMUI` 窗口代码生成器自动扩展以下前缀标签识别规则：

| Hierarchy 节点命名前缀 | 生成强类型字段 | 自动绑定代码模板 | 生命周期自动解绑 |
| :--- | :--- | :--- | :--- |
| `[ZMText]Title` | `public ZMText TitleZMText;` | 支持多语言 Key 快捷注释提示 | 自动响应语言切换 |
| `[ZMButton]Confirm` | `public ZMButton ConfirmZMButton;` | `AddButtonClickListener(ConfirmZMButton, OnConfirmButtonClick);` | 窗口销毁统一移除监听 |
| `[ZMImage]Avatar` | `public ZMImage AvatarZMImage;` | 生成异步设图辅助重载（绑定窗口 `AssetScope`） | 自动归还 `UIAssetHandle` |
| `[ZMInput]Chat` | `public ZMInput ChatZMInput;` | 自动生成 `OnChatInputSubmit` / `OnChatInputChanged` 钩子 | 自动注销软键盘监听 |
| `[ZMScroll]RankList` | `public ZMScroll RankListZMScroll;` | 生成 `IZMScrollDataSource` 骨架桩方法 | 伪隐藏自动停惯性、销毁回收池 |

### 7.2 `IZMWindowVisibilityObserver` 智能伪隐藏休眠协议

`ZMUI` 的招牌优化特性之一是 **全屏窗口 `SmartShowHide` 智能伪隐藏**（当 B 全屏窗口覆盖 A 窗口时，不销毁 A，也不直接 `SetActive(false)` 触发高开销 Rebuild，而是通过移除渲染/调整 Canvas 可见性隐藏 A）。此时若 A 窗口内部仍有打字机、长按连发或列表惯性滚动在后台空转，会造成隐性 CPU 浪费与事件错乱。

```csharp
namespace ZM.UIKit.Synergy
{
    public enum ZMVisibilityReason : byte
    {
        WindowOpen = 0,
        WindowClose = 1,
        SmartHideByFullscreenCover = 2,
        SmartRestoreFromCover = 3
    }

    public interface IZMWindowVisibilityObserver
    {
        void OnWindowVisibilityChanged(bool isVisible, ZMVisibilityReason reason);
    }

    /// <summary>
    /// 挂载于 ZMUI 窗口根节点（或由桥接器自动动态添加）。
    /// 缓存子树内所有 IZMWindowVisibilityObserver，零 GC 广播休眠与唤醒。
    /// </summary>
    public sealed class ZMWindowVisibilityScope : MonoBehaviour
    {
        private readonly List<IZMWindowVisibilityObserver> m_Observers = new List<IZMWindowVisibilityObserver>(16);

        public void RegisterObserver(IZMWindowVisibilityObserver observer);
        public void UnregisterObserver(IZMWindowVisibilityObserver observer);

        /// <summary>由 ZMUI 在 SmartShowHide / OnShow / OnHide 时调用。</summary>
        public void NotifyVisibilityChanged(bool isVisible, ZMVisibilityReason reason)
        {
            for (int i = 0; i < m_Observers.Count; i++)
            {
                m_Observers[i].OnWindowVisibilityChanged(isVisible, reason);
            }
        }
    }
}
```

#### 各组件响应 `SmartShowHide` 行为矩阵

| 组件 | 收到 `isVisible = false`（被全屏窗口遮挡休眠） | 收到 `isVisible = true`（顶层窗口关闭恢复） |
| :--- | :--- | :--- |
| **`ZMText`** | 暂停打字机 Tick 注销；暂停动态表情帧推进 | 按策略从断点续播或直接展示完整文本 |
| **`ZMButton`** | 强制中止未完成的长按连发、Kill 缩放动效并复原 `localScale` | 恢复正常交互态 |
| **`ZMInput`** | 失焦收起软键盘，回弹避让偏移 | 等待玩家重新点击激活 |
| **`ZMScroll`** | 清零滚动惯性 `velocity = Vector2.zero`，暂停分帧实例化队列 | 恢复视口剩余分帧加载 |

### 7.3 `ZMAsset` 窗口生命周期句柄自动释放契约

```csharp
namespace ZM.UIKit.Synergy
{
    /// <summary>
    /// 窗口级资源句柄作用域：将组件动态加载的 Sprite/Font 句柄与窗口生命周期强绑定。
    /// </summary>
    public interface IZMWindowAssetScope
    {
        void TrackHandle(in SPI.UIAssetHandle handle);
        void UntrackAndRelease(in SPI.UIAssetHandle handle);
        void ReleaseAllHandles();
    }
}
```

- 组件（如 `ZMImage.SetSpriteAsync`、`ZMText` 动态多语言字体加载）在拿到 `UIAssetHandle` 后，除自身 `OnDestroy` 兜底释放外，若检测到父链存在 `IZMWindowAssetScope`（由 `ZMUI` 窗口基类实现并桥接 `ZMAsset`），自动登记句柄；
- 当窗口执行彻底销毁或池化清理策略时，调用 `ReleaseAllHandles()` 统一回收全部资产引用计数，杜绝“打开关闭 100 次界面后 AB 包引用计数泄漏无法卸载”的线上内存问题。

---

## 8. 分阶段研发路线图（Roadmap）与自动化 CI 门禁

### 8.1 分阶段版本里程碑规划

```mermaid
flowchart LR
    V10["v1.0 MVP 核心底座"] --> V15["v1.5 诊断、输入增强与无损迁移"]
    V15 --> V20["v2.0 高价值商业扩展与全平台深化"]

    subgraph M10["v1.0 交付边界"]
        A1["标准 UPM 骨架 + L4 全套 SPI + Fallback"]
        A2["L3 微内核: TickManager / VertexPool / MaterialPool"]
        A3["L2 核心: ZMText (0-GC/Preset/双轨RTL) + Emoji Lite/Full + ZMButton + ZMEmptyRaycast + ZMImage/ZMRawImage SDF"]
        A4["基础创建菜单 + ZMUI/ZMAsset 联动桥接 Sample"]
    end

    subgraph M15["v1.5 交付边界"]
        B1["ZMInput (跨平台键盘避让 + 字素簇校验)"]
        B2["ZMEmojiPicker + 图集合并器 + 合规旗帜裁切"]
        B3["ZMUIProfiler 性能抓鬼仪 (Raycast/Overdraw/断合批)"]
        B4["存量工程无损迁移向导 + 出包防呆体检"]
    end

    subgraph M20["v2.0 交付边界"]
        C1["ZMSafeArea (灵动岛/折叠屏/带鱼屏)"]
        C2["ZMScroll (0-GC 不等高虚拟列表)"]
        C3["ZMGuideMask (单 Pass 多洞 SDF 引导遮罩)"]
        C4["ZMRedDot (Trie 冒泡红点引擎)"]
        C5["ZMNavigationGroup (PC/主机手柄焦点守护)"]
    end

    V10 -.-> M10
    V15 -.-> M15
    V20 -.-> M20
```

### 8.2 自动化单元测试与 CI 门禁矩阵

所有 PR 与 Release Tag 必须通过以下 **EditMode + PlayMode 单元测试** 及 **多版本 IL2CPP 空包编译门禁**：

| 门禁类别 | 测试用例 / 校验项 | 强制通过标准 |
| :--- | :--- | :--- |
| **0-GC 性能断言 (PlayMode)** | `ZMText.SetInt` / `SetFloat` / `SetCountdown` / `SetAbbreviatedNumber` 连续执行 1,000 次；`ZMImage` 修改圆角/置灰触发 `OnPopulateMesh`；`ZMUITickManager` 空闲/活跃周期 | `GC.GetAllocatedBytesForCurrentThread()` 增量严格 **`== 0 Bytes`** |
| **DrawCall 合批断言 (PlayMode)** | 同 Canvas 下创建 50 个不同圆角半径、不同描边宽度、不同置灰权重的 `ZMImage`（同图集） | 全部组件 `materialForRendering.GetInstanceID()` 严格相等，动态材质新建数 **`== 0`** |
| **Emoji 完整性与合规单测 (EditMode)** | VS16 (`\uFE0F`) 清理断言；常见 ZWJ 序列 Trie 命中映射与未命中降级断言；敏感旗帜 (`U+1F1E6..U+1F1FF`) 开关过滤断言 | 100% 用例通过，无孤立 `\uFE0F` 或乱码残留 |
| **字素簇安全截断单测 (EditMode)** | 对包含中英混排、代理对 Emoji (`😀`)、肤色修饰 (`👍🏽`)、ZWJ 家庭 (`👨‍👩‍👧‍👦`) 的字符串按 1..N 逐级截断 | 任意截断结果无孤立高/低代理字符（`!char.IsSurrogate` 校验合法），无 `\uFFFD` |
| **阿语 RTL 混排单测 (EditMode)** | 阿语 + 英文玩家名 + `+50%` 数值 + `<color>` / `<sprite>` / `<link>` 标签混排 | 富文本标签完整未反转，LTR 数字与英文顺序正确，阿语连字码位匹配黄金快照 |
| **No-Domain-Reload 单测 (PlayMode)** | 关闭 Domain Reload 模拟调用 `SubsystemRegistration` 钩子连续重启 5 轮 | 所有静态注册表、TickManager、VertexPool、MaterialPool 计数归零，无残余引用 |
| **多版本与 IL2CPP 构建门禁 (CI)** | Unity `2021.3 LTS` / `2022.3 LTS` / `6000.0+` 矩阵；Standalone 模式 + Android/iOS/WebGL IL2CPP 空包构建 | 零编译错误、零未保护 `UnityEditor` 引用、Managed Stripping Level = High 下零裁剪异常 |

---

## 9. 附录：当前仓库初始化核查与落地前置清单

在起草本架构说明书前，已对 `/Users/adim/Documents/GitProject/ZMUIKit` 进行了只读现状盘点，当前仓库状态与 v1.0 编码落地前需确认的事项如下：

1. **当前仓库现状**：
   - 本地目录目前为 **全新空 Git 仓库**（分支 `main`，尚无任何 Commit，工作区仅存在 `.git/` 与 macOS 系统文件 `.DS_Store`，无任何历史代码、Unity 工程或包骨架文件）。
2. **落地前建议 Owner 确认的 3 项工程细节**：
   - **Git Remote 核对**：当前 `.git/config` 中 `origin` 指向 `https://github.com/ye503837526/zzui.git`（且远端分支显示 `origin/main [gone]`），建议在首次提交前确认是否需要切换或重命名远端仓库为 `ZMUIKit`，以保证 README 与 UPM Git URL 一致。
   - **根目录布局选择**：在创建首批脚手架前，需拍板本仓库是采用 **“Unity 测试宿主工程 + `Packages/com.zm.uikit/`”**（便于本地直接打开 Unity 跑 PlayMode/EditMode 单测与 Demo，发版时将 `Packages/com.zm.uikit/` 同步至 `upm` 分支）还是 **“纯 UPM 包根目录结构”**（推荐前者，对持续集成与社区贡献者最友好）。
   - **基础仓库文件补齐**：首次初始化提交时需一并补齐 Unity/UPM 标准 `.gitignore`（务必屏蔽 `.DS_Store`、`Library/`、`Temp/`、`Logs/`、`UserSettings/`、`*.csproj`、`*.sln`），并注意 macOS 默认 `core.ignorecase = true`，在新增文件名与 `.meta` 文件时须严格保持大小写规范以防 Linux CI 与 Android/iOS 构建失败。
