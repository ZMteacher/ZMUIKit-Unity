# ZMUI v2.0 × ZMUIKit 零耦合生态协同改动与家里电脑合并指南

> **适用目标仓库**：`ZMUI-Unity-Framework`（`com.zm.ui@2.0.0`，`feat/v2.0` 分支）  
> **提交区间**：基线 `0d9f0c8` → `f195fb6`（零耦合扩展层、可见性钩子与代码生成） → `8f24192`（同步 `ZMScroll` → `ZMLoopScrollView`）  
> **配套补丁文件**：同目录 [`zmui-v2.0-uikit-synergy.patch`](zmui-v2.0-uikit-synergy.patch)（纯净 unified diff，共 25 个文件，+1365 / -7 行，零未提交脏文件，零本机绝对路径）

---

## 一、改动架构原理全景

本次 `ZMUI v2.0` 侧的全部改动严守 **“核心零反向依赖、安装即激活、卸载零报错、生成代码零宏污染”** 四大商业级工程原则：

### 1. 为什么引入 `UIWindowVisibilityHook`（应对 `Canvas.enabled = false` 伪隐藏）
- `ZMUI v2.0` 为了消除 `GameObject.SetActive(false/true)` 带来的 UGUI 网格重建与组件启停尖峰，窗口隐藏与全屏遮挡优化（`Occlusion Culling`）均采用关闭 `Canvas.enabled = false` + `GraphicRaycaster.enabled = false` 的“伪隐藏”机制。
- 因此挂在窗口内的子组件不会触发原生 `MonoBehaviour.OnDisable()`；如果窗口内存在 `ZMText` 打字机 / `RollNumberTo` 跳字、`ZMMarquee` 跑马灯、`ZMLoopScrollView` 惯性滚动、`ZMDropdown` 独立 Sub-Canvas 浮层，就需要一种零耦合的方式在窗口被遮挡或隐藏时立即自动休眠，恢复时自动唤醒，销毁时自动释放 `ZMWindowAssetScope` 资源句柄。
- 解法：在核心程序集 `ZM.UI` 中仅增加一个 **87 行、零任何外部依赖** 的静态通知钩子 `UIWindowVisibilityHook`，并在 `UIModule.Lifecycle.cs`（4 处）与 `UIDisplayController.cs`（1 处）共 5 个精确生命周期切面派发 `Shown / Occluded / Restored / Hidden / Destroyed` 枚举事件（值类型，零堆分配，异常隔离）。

### 2. 零强耦合可选扩展程序集 `ZM.UI.UIKit.asmdef`
- 位于 `Packages/com.zm.ui/Runtime/Extensions/UIKit/ZM.UI.UIKit.asmdef`（命名空间同属 `ZM.UI`，引用 `ZM.UI` 与 `ZM.UIKit`）。
- 通过 Unity UPM 原生 `versionDefines` 检测宿主工程是否安装了 `com.zm.uikit`：
  - **已安装 `com.zm.uikit`**：Unity 自动定义宏 `ZM_UIKIT_PRESENT`（对应任务背景中的 `ZMUIKit` 存在宏），`defineConstraints: ["ZM_UIKIT_PRESENT"]` 满足，`ZM.UI.UIKit` 自动参与编译：
    - `UIKitVisibilityBridge` 在 `BeforeSceneLoad` 自动订阅 `UIWindowVisibilityHook`（兼容 No Domain Reload），收到事件后驱动窗口根的 `ZMWindowVisibilityScope`（即使美术忘了预挂，也会首次动态 `AddComponent<ZMWindowVisibilityScope>()` 并触发零 GC 补扫子节点观察者），销毁时释放 `ZMWindowAssetScope`；
    - `UIKitExtensions` 为 `UIBase` 扩展 `AddZMToggleChangedListener`、`AddZMTabGroupChangedListener`、`AddZMDropdownChangedListener`、`AddZMProgressBarChangedListener`、`AddZMInputListener`、`AddZMEmojiReactionListener`、`AddZMButtonDoubleClickListener`、`AddZMButtonLongPressListener`，全部通过 `UIBase.RegisterInstanceCleanup(...)` 接入窗口销毁 LIFO 精确自动解绑。
  - **未安装 `com.zm.uikit`**：`ZM.UI.UIKit` 以及两套集成测试程序集自动跳过编译，`ZMUI v2.0` 100% 独立编译运行、零任何编译错误。

### 3. 代码生成器、Control Center 与 `ZMLoopScrollView` 同步适配
- `UIEditorSettings.InjectUIKitMappings()` 幂等注入 **17 类 `ZMUIKit` 组件映射**（`ZMText`、`ZMImage`、`ZMRawImage`、`ZMButton`、`ZMEmojiButton`、`ZMToggle`、`ZMTabGroup`、`ZMInput`、`ZMDropdown`、`ZMProgressBar`、`ZMLoopScrollView`、`ZMMarquee`、`ZMPolygonImage`、`ZMRedDot`、`ZMGuideMask`、`ZMSafeArea`、`ZMEmptyRaycast`），并在 `ZMUI Control Center`（`ZMUIWindow.Generator.cs`）提供 **`+ 一键注入 ZMUIKit 映射`** 按钮与全部事件签名预览。
- `PartialWindowGenerator` 自动识别 21 类 `ZMUIKit` 组件并向生成的三文件（`DataComponent` / `.Generated.cs` / 用户业务骨架）注入 `using ZM.UIKit.Components;`（绝不在业务生成代码中污染 `#if ZM_UIKIT_PRESENT`），按组件类型生成对应绑定：
  - `ZMButton` / `ZMEmojiButton` → 直接复用原生 `AddButtonClickListener(...)` + `partial void On{Name}Click();`
  - `ZMToggle` → `this.AddZMToggleChangedListener(...)` + `partial void On{Name}ToggleChanged(bool isOn, ZMToggle toggle);`
  - `ZMTabGroup` → `this.AddZMTabGroupChangedListener(...)` + `partial void On{Name}TabChanged(int index);`
  - `ZMDropdown` → `this.AddZMDropdownChangedListener(...)` + `partial void On{Name}DropdownChanged(int index);`
  - `ZMProgressBar` → `this.AddZMProgressBarChangedListener(...)` + `partial void On{Name}ValueChanged(float value);`
  - `ZMInput` → `this.AddZMInputListener(...)` + `partial void On{Name}Changed(string value);` & `partial void On{Name}EndEdit(string value);`
- 提交 `8f24192` 已同步将 `ZMScroll` 全部更名为 `ZMLoopScrollView`（涵盖 `PartialWindowGenerator.cs`、`UIEditorSettings.cs` 与 `ZMUIKitCodegenAndBridgeEditorTests.cs`）。

---

## 二、完整新增与修改文件清单表（共 25 项）

| # | 文件路径（相对 `ZMUI-Unity-Framework` 根） | 操作 | 核心职责 | `.meta` GUID |
| :-: | :--- | :-: | :--- | :--- |
| 1 | `Packages/com.zm.ui/Runtime/AssemblyInfo.cs` | 修改 | 开放 `InternalsVisibleTo("ZM.UI.Tests.Runtime.UIKit")` | `6a3fcf1a97c744b059549a715a537413` |
| 2 | `Packages/com.zm.ui/Runtime/Core/UIModule.Lifecycle.cs` | 修改 | 在 Shown/Occluded、Hidden、Destroyed（正常&回滚）派发钩子 | `875b32f5e3d1646a9aa736436c93ba05` |
| 3 | `Packages/com.zm.ui/Runtime/Rendering/UIDisplayController.cs` | 修改 | 在全屏遮挡状态翻转处派发 `Restored` / `Occluded` 钩子 | `72f72d4c53d504701aaea1d1860a412a` |
| 4 | `Packages/com.zm.ui/Editor/Settings/UIEditorSettings.cs` | 修改 | 新增 `InjectUIKitMappings()` 幂等注入 17 类组件映射 | `582ebf9bac2af42e4bd90ab7f3e0096b` |
| 5 | `Packages/com.zm.ui/Editor/Settings/ZMUIWindow.Generator.cs` | 修改 | Control Center 新增一键注入按钮、提示文案与事件签名预览 | `064d7bd812dd44810ab7f3e0096b` |
| 6 | `Packages/com.zm.ui/Editor/Generator/PartialWindowGenerator.cs` | 修改 | 识别 21 类组件、校验扩展程序集、生成 `using` 与 `AddZM*Listener` | `9d053a81a57f64058b40bf0dbed69fb5` |
| 7 | `Packages/com.zm.ui/Runtime/Core/UIWindowVisibilityHook.cs` (+`.meta`) | **新增** | 零外部依赖的静态可见性与销毁事件钩子 | `cb85d4d52415b413a854376518643689` |
| 8 | `Packages/com.zm.ui/Runtime/Extensions/UIKit.meta` | **新增** | `Extensions/UIKit` 目录 meta | `e3179434cf4a443ce8f86c1bba2be07d` |
| 9 | `Packages/com.zm.ui/Runtime/Extensions/UIKit/ZM.UI.UIKit.asmdef` (+`.meta`) | **新增** | `versionDefines` (`com.zm.uikit` → `ZM_UIKIT_PRESENT`) 可选扩展程序集 | `4d3db9303a8ec406bb10ec8f7cba770d` |
| 10 | `Packages/com.zm.ui/Runtime/Extensions/UIKit/UIKitExtensions.cs` (+`.meta`) | **新增** | 全系 `ZMUIKit` 交互控件 LIFO 自动解绑扩展方法 | `b220f2363b00049dbbf682bdac27e385` |
| 11 | `Packages/com.zm.ui/Runtime/Extensions/UIKit/UIKitVisibilityBridge.cs` (+`.meta`) | **新增** | 零配置自动桥接 `ZMWindowVisibilityScope` 与 `ZMWindowAssetScope` | `2a9392989db5f41b3a5bcc3fd36266be` |
| 12 | `Packages/com.zm.ui/Tests/Editor/UIKitIntegration.meta` | **新增** | EditMode 集成测试目录 meta | `184fb61a001d14f03a2e7af1129b5fa6` |
| 13 | `Packages/com.zm.ui/Tests/Editor/UIKitIntegration/ZM.UI.Tests.Editor.UIKit.asmdef` (+`.meta`) | **新增** | EditMode 双包集成测试程序集 | `6b773ceeaa15f4fd99b0d5e6a38af28c` |
| 14 | `Packages/com.zm.ui/Tests/Editor/UIKitIntegration/ZMUIKitCodegenAndBridgeEditorTests.cs` (+`.meta`) | **新增** | 代码生成、映射注入与 `ZMSafeArea` 防重复缩进 EditMode 测试 | `86bd93d79dbc14403aa74bb4c30620c3` |
| 15 | `Packages/com.zm.ui/Tests/Runtime/UIKitIntegration.meta` | **新增** | PlayMode 集成测试目录 meta | `4686e7945a3134c2395237f6ea5ab7ca` |
| 16 | `Packages/com.zm.ui/Tests/Runtime/UIKitIntegration/ZM.UI.Tests.Runtime.UIKit.asmdef` (+`.meta`) | **新增** | PlayMode 双包集成测试程序集 | `35f59a485e5a54d949388e0671a40784` |
| 17 | `Packages/com.zm.ui/Tests/Runtime/UIKitIntegration/ZMUIKitSynergyPlayModeTests.cs` (+`.meta`) | **新增** | 监听自动解绑 + 全屏遮挡自动休眠/恢复/销毁释放 PlayMode 测试 | `54bafd213ed9543798f8bf4b600f7543` |

> **注**：目录与文件 `.meta` 均已完整打包在补丁 [`zmui-v2.0-uikit-synergy.patch`](zmui-v2.0-uikit-synergy.patch) 以及轻量合并专包 `ZMUI-v2.0-Merge-Kit-20261227.zip` 的 `ZMUI-Changed-And-Added-Files/` 中，可直接保 GUID 落地。

---

## 三、全部新增文件 100% 完整源码参考

### 3.1 `Packages/com.zm.ui/Runtime/Core/UIWindowVisibilityHook.cs`
- **职责**：极轻量、零外部依赖的静态可见性与销毁通知钩子，供 `ZM.UI.UIKit` 感知 `Shown / Occluded / Restored / Hidden / Destroyed` 5 种状态转换。
- **`.meta` GUID**：`cb85d4d52415b413a854376518643689`

```csharp
using System;
using UnityEngine;

namespace ZM.UI
{
    /// <summary>
    /// 窗口生命周期与渲染可见性状态转换事件类型（纯值类型，零堆分配）。
    /// </summary>
    public enum UIWindowVisibilityEventType : byte
    {
        /// <summary>
        /// 窗口提交显示且当前未被全屏遮挡（<c>Canvas.enabled == true</c>）。
        /// </summary>
        Shown = 0,

        /// <summary>
        /// 窗口被上层全屏窗口遮挡导致渲染关闭（<c>Canvas.enabled == false</c>）。
        /// </summary>
        Occluded = 1,

        /// <summary>
        /// 上层全屏遮挡解除导致窗口重新恢复渲染（<c>Canvas.enabled == true</c>）。
        /// </summary>
        Restored = 2,

        /// <summary>
        /// 窗口退出可见态（隐藏关闭，<c>Canvas.enabled == false</c>）。
        /// </summary>
        Hidden = 3,

        /// <summary>
        /// 窗口实例即将销毁（用于释放挂载在窗口根上的动态资源作用域句柄）。
        /// </summary>
        Destroyed = 4
    }

    /// <summary>
    /// 极轻量、零外部依赖的窗口可见性与销毁静态通知钩子。
    /// 供 <c>ZM.UI.UIKit</c> 等可选扩展程序集在无需修改核心依赖图的前提下，精准感知窗口显隐、
    /// 全屏遮挡剔除（<c>Canvas.enabled</c> 翻转）以及实例销毁事件。
    /// </summary>
    public static class UIWindowVisibilityHook
    {
        /// <summary>
        /// 窗口可见性与销毁状态转换回调委托签名。
        /// </summary>
        /// <param name="window">触发状态转换的目标 UI 实例（通常为 <see cref="WindowBase"/>）。</param>
        /// <param name="rootObject">窗口关联的根 <see cref="GameObject"/> 实例。</param>
        /// <param name="eventType">本次状态转换的具体语义类型。</param>
        public delegate void VisibilityEventHandler(
            UIBase window,
            GameObject rootObject,
            UIWindowVisibilityEventType eventType);

        /// <summary>
        /// 当任意由 <see cref="UIModule"/> 管理的窗口发生打开、全屏遮挡、解除遮挡、隐藏或销毁时派发的全局静态事件。
        /// </summary>
        public static event VisibilityEventHandler OnWindowVisibilityEvent;

        /// <summary>
        /// 框架内部统一派发入口：对订阅者异常进行安全隔离，避免外部扩展异常影响核心窗口状态机流转。
        /// </summary>
        internal static void Notify(
            UIBase window,
            GameObject rootObject,
            UIWindowVisibilityEventType eventType)
        {
            VisibilityEventHandler handler = OnWindowVisibilityEvent;
            if (handler == null || window == null || rootObject == null) return;

            try
            {
                handler(window, rootObject, eventType);
            }
            catch (Exception ex)
            {
                window.Module?.Logger?.Exception(ex, $"UIWindowVisibilityHook({eventType}) failed on {window.Name}");
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnWindowVisibilityEvent = null;
        }
    }
}
```

### 3.2 `Packages/com.zm.ui/Runtime/Extensions/UIKit/ZM.UI.UIKit.asmdef`
- **职责**：可选扩展程序集定义：通过 `versionDefines` 检测 `com.zm.uikit` 自动定义 `ZM_UIKIT_PRESENT` 并以 `defineConstraints` 保护，未安装 `com.zm.uikit` 时完全跳过编译实现零强耦合。
- **`.meta` GUID**：`4d3db9303a8ec406bb10ec8f7cba770d`

```json
{
  "name": "ZM.UI.UIKit",
  "rootNamespace": "ZM.UI",
  "references": [
    "ZM.UI",
    "ZM.UIKit",
    "Unity.TextMeshPro",
    "UnityEngine.UI"
  ],
  "includePlatforms": [],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": true,
  "defineConstraints": [
    "ZM_UIKIT_PRESENT"
  ],
  "versionDefines": [
    {
      "name": "com.zm.uikit",
      "expression": "",
      "define": "ZM_UIKIT_PRESENT"
    }
  ],
  "noEngineReferences": false
}
```

### 3.3 `Packages/com.zm.ui/Runtime/Extensions/UIKit/UIKitExtensions.cs`
- **职责**：全系 `ZMUIKit` 交互控件托管监听扩展方法（`ZMToggle`、`ZMTabGroup`、`ZMDropdown`、`ZMProgressBar`、`ZMInput`、`ZMEmojiButton`、`ZMButton` 双击/长按），全部接入 `UIBase.RegisterInstanceCleanup` 实现窗口销毁 LIFO 自动解绑。
- **`.meta` GUID**：`b220f2363b00049dbbf682bdac27e385`

```csharp
using System;
using UnityEngine.Events;
using ZM.UIKit.Components;

namespace ZM.UI
{
    /// <summary>
    /// ZMUIKit 全家桶交互控件生命周期托管监听扩展工具类。
    /// 仅当宿主工程安装了 <c>com.zm.uikit</c> 包（触发 <c>ZM_UIKIT_PRESENT</c> 版本宏）时参与条件编译，
    /// 直接复用 <see cref="UIBase.RegisterInstanceCleanup"/> 实现窗口销毁 LIFO 逆序精准自动解绑。
    /// </summary>
    public static class UIKitExtensions
    {
        /// <summary>
        /// 为 <see cref="ZMToggle"/> 绑定携带控件引用的实例级状态变更监听，并在宿主销毁时自动精准解绑。
        /// </summary>
        public static void AddZMToggleChangedListener(
            this UIBase ui,
            ZMToggle toggle,
            UnityAction<bool, ZMToggle> callback)
        {
            if (ui == null || toggle == null || callback == null || ui.IsDestroyed) return;

            UnityAction<bool> wrapper = isOn => callback(isOn, toggle);
            toggle.OnValueChanged.AddListener(wrapper);
            ui.RegisterInstanceCleanup(() =>
            {
                if (toggle != null)
                    toggle.OnValueChanged.RemoveListener(wrapper);
            });
        }

        /// <summary>
        /// 为 <see cref="ZMToggle"/> 绑定单参数实例级状态变更监听，并在宿主销毁时自动精准解绑。
        /// </summary>
        public static void AddZMToggleChangedListener(
            this UIBase ui,
            ZMToggle toggle,
            UnityAction<bool> callback)
        {
            if (ui == null || toggle == null || callback == null || ui.IsDestroyed) return;

            toggle.OnValueChanged.AddListener(callback);
            ui.RegisterInstanceCleanup(() =>
            {
                if (toggle != null)
                    toggle.OnValueChanged.RemoveListener(callback);
            });
        }

        /// <summary>
        /// 为 <see cref="ZMTabGroup"/> 绑定页签索引变更监听，并在宿主销毁时自动精准解绑。
        /// </summary>
        public static void AddZMTabGroupChangedListener(
            this UIBase ui,
            ZMTabGroup tabGroup,
            UnityAction<int> callback)
        {
            if (ui == null || tabGroup == null || callback == null || ui.IsDestroyed) return;

            tabGroup.OnTabChanged.AddListener(callback);
            ui.RegisterInstanceCleanup(() =>
            {
                if (tabGroup != null)
                    tabGroup.OnTabChanged.RemoveListener(callback);
            });
        }

        /// <summary>
        /// 为 <see cref="ZMDropdown"/> 绑定下拉选项变更监听，并在宿主销毁时自动精准解绑。
        /// </summary>
        public static void AddZMDropdownChangedListener(
            this UIBase ui,
            ZMDropdown dropdown,
            UnityAction<int> callback)
        {
            if (ui == null || dropdown == null || callback == null || ui.IsDestroyed) return;

            dropdown.OnValueChanged.AddListener(callback);
            ui.RegisterInstanceCleanup(() =>
            {
                if (dropdown != null)
                    dropdown.OnValueChanged.RemoveListener(callback);
            });
        }

        /// <summary>
        /// 为 <see cref="ZMProgressBar"/>（含可拖拽滑条模式）绑定归一化进度值变更监听，并在宿主销毁时自动精准解绑。
        /// </summary>
        public static void AddZMProgressBarChangedListener(
            this UIBase ui,
            ZMProgressBar progressBar,
            UnityAction<float> callback)
        {
            if (ui == null || progressBar == null || callback == null || ui.IsDestroyed) return;

            progressBar.OnValueChanged.AddListener(callback);
            ui.RegisterInstanceCleanup(() =>
            {
                if (progressBar != null)
                    progressBar.OnValueChanged.RemoveListener(callback);
            });
        }

        /// <summary>
        /// 为 <see cref="ZMInput"/> 绑定文本变更与编辑结束提交监听，并在宿主销毁时自动精准解绑。
        /// </summary>
        public static void AddZMInputListener(
            this UIBase ui,
            ZMInput input,
            UnityAction<string> onValueChanged = null,
            UnityAction<string> onEndEdit = null)
        {
            if (ui == null || input == null || ui.IsDestroyed) return;

            if (onValueChanged != null)
            {
                input.onValueChanged.AddListener(onValueChanged);
                ui.RegisterInstanceCleanup(() =>
                {
                    if (input != null)
                        input.onValueChanged.RemoveListener(onValueChanged);
                });
            }

            if (onEndEdit != null)
            {
                input.onEndEdit.AddListener(onEndEdit);
                ui.RegisterInstanceCleanup(() =>
                {
                    if (input != null)
                        input.onEndEdit.RemoveListener(onEndEdit);
                });
            }
        }

        /// <summary>
        /// 为 <see cref="ZMEmojiButton"/> 绑定 Reaction 点赞回应切换监听，并在宿主销毁时自动精准解绑。
        /// </summary>
        public static void AddZMEmojiReactionListener(
            this UIBase ui,
            ZMEmojiButton button,
            UnityAction<bool, int> callback)
        {
            if (ui == null || button == null || callback == null || ui.IsDestroyed) return;

            button.OnReactionToggled.AddListener(callback);
            ui.RegisterInstanceCleanup(() =>
            {
                if (button != null)
                    button.OnReactionToggled.RemoveListener(callback);
            });
        }

        /// <summary>
        /// 为 <see cref="ZMButton"/> 绑定双击手势监听，并在宿主销毁时自动精准解绑。
        /// </summary>
        public static void AddZMButtonDoubleClickListener(
            this UIBase ui,
            ZMButton button,
            Action callback)
        {
            if (ui == null || button == null || callback == null || ui.IsDestroyed) return;

            button.OnDoubleClick += callback;
            ui.RegisterInstanceCleanup(() =>
            {
                if (button != null)
                    button.OnDoubleClick -= callback;
            });
        }

        /// <summary>
        /// 为 <see cref="ZMButton"/> 绑定长按手势（开始 / 加速重复 / 结束）监听，并在宿主销毁时自动精准解绑。
        /// </summary>
        public static void AddZMButtonLongPressListener(
            this UIBase ui,
            ZMButton button,
            Action onStart = null,
            Action<int> onRepeat = null,
            Action onEnd = null)
        {
            if (ui == null || button == null || ui.IsDestroyed) return;

            if (onStart != null)
            {
                button.OnLongPressStart += onStart;
                ui.RegisterInstanceCleanup(() =>
                {
                    if (button != null)
                        button.OnLongPressStart -= onStart;
                });
            }

            if (onRepeat != null)
            {
                button.OnLongPressRepeat += onRepeat;
                ui.RegisterInstanceCleanup(() =>
                {
                    if (button != null)
                        button.OnLongPressRepeat -= onRepeat;
                });
            }

            if (onEnd != null)
            {
                button.OnLongPressEnd += onEnd;
                ui.RegisterInstanceCleanup(() =>
                {
                    if (button != null)
                        button.OnLongPressEnd -= onEnd;
                });
            }
        }
    }
}
```

### 3.4 `Packages/com.zm.ui/Runtime/Extensions/UIKit/UIKitVisibilityBridge.cs`
- **职责**：零配置自动桥接器：`BeforeSceneLoad` 幂等订阅 `UIWindowVisibilityHook`，自动驱动窗口根上的 `ZMWindowVisibilityScope`（未预挂时自动动态 `AddComponent` 并零 GC 补扫子节点观察者）与 `ZMWindowAssetScope` 销毁释放。
- **`.meta` GUID**：`2a9392989db5f41b3a5bcc3fd36266be`

```csharp
using UnityEngine;
using ZM.UIKit.SPI;
using ZM.UIKit.Synergy;

namespace ZM.UI
{
    /// <summary>
    /// 零配置自动桥接器：监听 <see cref="UIWindowVisibilityHook"/>，将 ZMUI v2.0 窗口显隐、
    /// 全屏遮挡（<c>Canvas.enabled = false</c>）、解除遮挡恢复以及销毁事件自动驱动至窗口根上的
    /// <see cref="ZMWindowVisibilityScope"/> 与 <see cref="ZMWindowAssetScope"/>。
    /// 即使窗口预制体未手动预挂 <see cref="ZMWindowVisibilityScope"/>，也会在首次可见性切换时动态挂载并补扫子节点。
    /// </summary>
    public static class UIKitVisibilityBridge
    {
        private static bool _isSubscribed;

        /// <summary>
        /// 当前桥接器是否已成功订阅 <see cref="UIWindowVisibilityHook.OnWindowVisibilityEvent"/>。
        /// </summary>
        public static bool IsSubscribed => _isSubscribed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void OnSubsystemRegistration()
        {
            // 关闭 Domain Reload 再次进入 PlayMode 时重置订阅标记；真实订阅统一放在 BeforeSceneLoad，
            // 确保严格晚于 UIWindowVisibilityHook 的 SubsystemRegistration 静态清空。
            _isSubscribed = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void OnBeforeSceneLoad()
        {
            EnsureSubscribed();
        }

        /// <summary>
        /// 幂等确保桥接器已订阅 <see cref="UIWindowVisibilityHook"/>（绝不重复订阅）。
        /// </summary>
        public static void EnsureSubscribed()
        {
            UIWindowVisibilityHook.OnWindowVisibilityEvent -= HandleWindowVisibilityEvent;
            UIWindowVisibilityHook.OnWindowVisibilityEvent += HandleWindowVisibilityEvent;
            _isSubscribed = true;
        }

        private static void HandleWindowVisibilityEvent(
            UIBase window,
            GameObject rootObject,
            UIWindowVisibilityEventType eventType)
        {
            if (rootObject == null) return;

            if (eventType == UIWindowVisibilityEventType.Destroyed)
            {
                ZMWindowAssetScope assetScope = rootObject.GetComponent<ZMWindowAssetScope>();
                assetScope?.ReleaseAllHandles();
                return;
            }

            ZMWindowVisibilityScope visibilityScope = rootObject.GetComponent<ZMWindowVisibilityScope>();
            if (visibilityScope == null)
            {
                visibilityScope = rootObject.AddComponent<ZMWindowVisibilityScope>();
            }

            switch (eventType)
            {
                case UIWindowVisibilityEventType.Shown:
                    visibilityScope.NotifyVisibilityChanged(true, ZMVisibilityReason.WindowOpen);
                    break;

                case UIWindowVisibilityEventType.Occluded:
                    visibilityScope.NotifyVisibilityChanged(false, ZMVisibilityReason.SmartHideByFullscreenCover);
                    break;

                case UIWindowVisibilityEventType.Restored:
                    visibilityScope.NotifyVisibilityChanged(true, ZMVisibilityReason.SmartRestoreFromCover);
                    break;

                case UIWindowVisibilityEventType.Hidden:
                    visibilityScope.NotifyVisibilityChanged(false, ZMVisibilityReason.WindowClose);
                    break;
            }
        }
    }
}
```

### 3.5 `Packages/com.zm.ui/Tests/Editor/UIKitIntegration/ZM.UI.Tests.Editor.UIKit.asmdef`
- **职责**：双包联合 EditMode 测试程序集（`UNITY_INCLUDE_TESTS` + `ZM_UIKIT_PRESENT` 双重宏保护）。
- **`.meta` GUID**：`6b773ceeaa15f4fd99b0d5e6a38af28c`

```json
{
  "name": "ZM.UI.Tests.Editor.UIKit",
  "rootNamespace": "ZM.UI.Tests.Editor.UIKit",
  "references": [
    "UnityEngine.TestRunner",
    "UnityEditor.TestRunner",
    "ZM.UI.AOT",
    "ZM.UI",
    "ZM.UI.Editor",
    "ZM.UI.UIKit",
    "ZM.UIKit",
    "ZM.UIKit.Editor",
    "Unity.TextMeshPro",
    "UnityEngine.UI",
    "UniTask"
  ],
  "includePlatforms": [
    "Editor"
  ],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": true,
  "precompiledReferences": [
    "nunit.framework.dll"
  ],
  "autoReferenced": false,
  "defineConstraints": [
    "UNITY_INCLUDE_TESTS",
    "ZM_UIKIT_PRESENT"
  ],
  "versionDefines": [
    {
      "name": "com.zm.uikit",
      "expression": "",
      "define": "ZM_UIKIT_PRESENT"
    }
  ],
  "noEngineReferences": false
}
```

### 3.6 `Packages/com.zm.ui/Tests/Editor/UIKitIntegration/ZMUIKitCodegenAndBridgeEditorTests.cs`
- **职责**：验证 `InjectUIKitMappings()` 17 项幂等注入、`PartialWindowGenerator` 三文件代码生成（含 `ZMLoopScrollView` 且不含 `#if ZM_UIKIT_PRESENT`）、`ZMUIBindHelperWindow` 联动及 `ZMSafeArea` 嵌套 `SafeAreaAdapter` 防重复缩进。
- **`.meta` GUID**：`86bd93d79dbc14403aa74bb4c30620c3`

```csharp
using NUnit.Framework;
using UnityEngine;
using ZM.UI.Editor;
using ZM.UIKit.Components;
using ZM.UIKit.Editor;

namespace ZM.UI.Tests.Editor.UIKit
{
    /// <summary>
    /// ZMUI v2.0 + ZMUIKit 双包联合 EditMode 集成测试：
    /// 验证 InjectUIKitMappings、PartialWindowGenerator 全量 ZMUIKit 三文件代码生成、
    /// ZMUIBindHelperWindow 反射一键注入联动、以及 ZMSafeArea 与 ZM.UI.SafeAreaAdapter 防重复缩进。
    /// </summary>
    public sealed class ZMUIKitCodegenAndBridgeEditorTests
    {
        private ComponentMappingEntry[] _savedMappings;

        [SetUp]
        public void SetUp()
        {
            UIEditorSettings ed = UIEditorSettings.instance;
            _savedMappings = ed.componentMappings != null
                ? (ComponentMappingEntry[])ed.componentMappings.Clone()
                : null;
        }

        [TearDown]
        public void TearDown()
        {
            UIEditorSettings ed = UIEditorSettings.instance;
            ed.componentMappings = _savedMappings ?? UIEditorSettings.CreateDefaultMappings();
            ed.SaveSettings();
        }

        [Test]
        public void TestA_InjectUIKitMappings_AndPartialWindowGenerator_GeneratesCompleteZMUIKitBindings()
        {
            Assert.IsTrue(PartialWindowGenerator.HasUIKitExtensionAssembly(),
                "ZM.UI.UIKit assembly must be automatically active when com.zm.uikit is installed.");
            Assert.IsTrue(ZMUIBindHelperWindow.IsZMUIv2EditorSettingsAvailable(),
                "ZMUIBindHelperWindow must detect ZM.UI.Editor.UIEditorSettings.");

            UIEditorSettings ed = UIEditorSettings.instance;
            ed.componentMappings = UIEditorSettings.CreateDefaultMappings();
            ed.SaveSettings();

            int addedFirst = ed.InjectUIKitMappings();
            Assert.AreEqual(17, addedFirst, "InjectUIKitMappings must inject all 17 ZMUIKit component mappings.");
            Assert.AreEqual(0, ed.InjectUIKitMappings(), "InjectUIKitMappings must be idempotent.");
            Assert.AreEqual(0, ZMUIBindHelperWindow.TryInjectIntoZMUIv2Settings(),
                "Reflection bridge from ZMUIBindHelperWindow must return 0 when already injected.");

            // Build test window hierarchy with all core ZMUIKit interactive & display widgets
            var root = new GameObject("SynergyShopWindow", typeof(RectTransform));
            try
            {
                AddChild<ZMButton>(root, "[ZMButton]Confirm");
                AddChild<ZMEmojiButton>(root, "[ZMEmojiButton]Like");
                AddChild<ZMToggle>(root, "[ZMToggle]Mute");
                AddChild<ZMTabGroup>(root, "[ZMTabGroup]Category");
                AddChild<ZMInput>(root, "[ZMInput]Search");
                AddChild<ZMDropdown>(root, "[ZMDropdown]Quality");
                AddChild<ZMProgressBar>(root, "[ZMProgressBar]Hp");
                AddChild<ZMText>(root, "[ZMText]Title");
                AddChild<ZMImage>(root, "[ZMImage]Banner");
                AddChild<ZMLoopScrollView>(root, "[ZMLoopScrollView]Feed");

                HierarchyAnalysisResult analysis = PartialWindowGenerator.AnalyzeHierarchy(root, ed);
                Assert.IsTrue(analysis.Success, "AnalyzeHierarchy failed: " + string.Join("; ", analysis.Errors));
                Assert.AreEqual(10, analysis.Fields.Count);

                GeneratedWindowFiles files = PartialWindowGenerator.GenerateCode(
                    "SynergyShopWindow",
                    "Game.UI",
                    analysis.Fields,
                    ed.extraUsingNamespaces);

                // All 3 generated files must contain using ZM.UIKit.Components; and ZERO #if ZM_UIKIT_PRESENT
                Assert.IsTrue(files.DataComponentCode.Contains("using ZM.UIKit.Components;"));
                Assert.IsTrue(files.GeneratedPartialCode.Contains("using ZM.UIKit.Components;"));
                Assert.IsTrue(files.UserWindowSkeletonCode.Contains("using ZM.UIKit.Components;"));
                Assert.IsFalse(files.DataComponentCode.Contains("#if ZM_UIKIT_PRESENT"));
                Assert.IsFalse(files.GeneratedPartialCode.Contains("#if ZM_UIKIT_PRESENT"));
                Assert.IsFalse(files.UserWindowSkeletonCode.Contains("#if ZM_UIKIT_PRESENT"));

                // DataComponent fields
                Assert.IsTrue(files.DataComponentCode.Contains("public ZMButton ConfirmZMButton;"));
                Assert.IsTrue(files.DataComponentCode.Contains("public ZMEmojiButton LikeZMEmojiButton;"));
                Assert.IsTrue(files.DataComponentCode.Contains("public ZMToggle MuteZMToggle;"));
                Assert.IsTrue(files.DataComponentCode.Contains("public ZMTabGroup CategoryZMTabGroup;"));
                Assert.IsTrue(files.DataComponentCode.Contains("public ZMInput SearchZMInput;"));
                Assert.IsTrue(files.DataComponentCode.Contains("public ZMDropdown QualityZMDropdown;"));
                Assert.IsTrue(files.DataComponentCode.Contains("public ZMProgressBar HpZMProgressBar;"));
                Assert.IsTrue(files.DataComponentCode.Contains("public ZMText TitleZMText;"));
                Assert.IsTrue(files.DataComponentCode.Contains("public ZMImage BannerZMImage;"));
                Assert.IsTrue(files.DataComponentCode.Contains("public ZMLoopScrollView FeedZMLoopScrollView;"));

                // Generated partial event bindings & partial hook declarations
                string gen = files.GeneratedPartialCode;
                Assert.IsTrue(gen.Contains("AddButtonClickListener(Data.ConfirmZMButton, DispatchOnConfirmClick);"));
                Assert.IsTrue(gen.Contains("partial void OnConfirmClick();"));

                Assert.IsTrue(gen.Contains("AddButtonClickListener(Data.LikeZMEmojiButton, DispatchOnLikeClick);"));
                Assert.IsTrue(gen.Contains("partial void OnLikeClick();"));

                Assert.IsTrue(gen.Contains("this.AddZMToggleChangedListener(Data.MuteZMToggle, DispatchOnMuteToggleChanged);"));
                Assert.IsTrue(gen.Contains("partial void OnMuteToggleChanged(bool isOn, ZMToggle toggle);"));

                Assert.IsTrue(gen.Contains("this.AddZMTabGroupChangedListener(Data.CategoryZMTabGroup, DispatchOnCategoryTabChanged);"));
                Assert.IsTrue(gen.Contains("partial void OnCategoryTabChanged(int index);"));

                Assert.IsTrue(gen.Contains("this.AddZMInputListener(Data.SearchZMInput, DispatchOnSearchChanged, DispatchOnSearchEndEdit);"));
                Assert.IsTrue(gen.Contains("partial void OnSearchChanged(string value);"));
                Assert.IsTrue(gen.Contains("partial void OnSearchEndEdit(string value);"));

                Assert.IsTrue(gen.Contains("this.AddZMDropdownChangedListener(Data.QualityZMDropdown, DispatchOnQualityDropdownChanged);"));
                Assert.IsTrue(gen.Contains("partial void OnQualityDropdownChanged(int index);"));

                Assert.IsTrue(gen.Contains("this.AddZMProgressBarChangedListener(Data.HpZMProgressBar, DispatchOnHpValueChanged);"));
                Assert.IsTrue(gen.Contains("partial void OnHpValueChanged(float value);"));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ZMSafeArea_NestedInsideZMUISafeAreaAdapter_SkipsDuplicateInset()
        {
            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var zmuiSafeGo = new GameObject("SafeAreaRoot", typeof(RectTransform), typeof(SafeAreaAdapter));
                zmuiSafeGo.transform.SetParent(canvasGo.transform, false);

                var childSafeGo = new GameObject("ChildZMSafeArea", typeof(RectTransform), typeof(ZMSafeArea));
                childSafeGo.transform.SetParent(zmuiSafeGo.transform, false);

                ZMSafeArea childSafe = childSafeGo.GetComponent<ZMSafeArea>();
                Assert.IsTrue(childSafe.IsParentAlreadyAdapted(),
                    "ZMSafeArea must detect parent ZM.UI.SafeAreaAdapter and avoid duplicate notch inset.");
                childSafe.ApplySafeArea(force: true);
                Assert.IsTrue(childSafe.IsSkippedByParent);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        private static T AddChild<T>(GameObject parent, string name) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent.transform, false);
            return go.AddComponent<T>();
        }
    }
}
```

### 3.7 `Packages/com.zm.ui/Tests/Runtime/UIKitIntegration/ZM.UI.Tests.Runtime.UIKit.asmdef`
- **职责**：双包联合 PlayMode 测试程序集（`UNITY_INCLUDE_TESTS` + `ZM_UIKIT_PRESENT` 双重宏保护）。
- **`.meta` GUID**：`35f59a485e5a54d949388e0671a40784`

```json
{
  "name": "ZM.UI.Tests.Runtime.UIKit",
  "rootNamespace": "ZM.UI.Tests.Runtime.UIKit",
  "references": [
    "UnityEngine.TestRunner",
    "UnityEditor.TestRunner",
    "ZM.UI.AOT",
    "ZM.UI",
    "ZM.UI.UIKit",
    "ZM.UIKit",
    "Unity.TextMeshPro",
    "UnityEngine.UI",
    "UniTask"
  ],
  "includePlatforms": [],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": true,
  "precompiledReferences": [
    "nunit.framework.dll"
  ],
  "autoReferenced": false,
  "defineConstraints": [
    "UNITY_INCLUDE_TESTS",
    "ZM_UIKIT_PRESENT"
  ],
  "versionDefines": [
    {
      "name": "com.zm.uikit",
      "expression": "",
      "define": "ZM_UIKIT_PRESENT"
    }
  ],
  "noEngineReferences": false
}
```

### 3.8 `Packages/com.zm.ui/Tests/Runtime/UIKitIntegration/ZMUIKitSynergyPlayModeTests.cs`
- **职责**：端到端 PlayMode 测试：验证全部 `AddZM*Listener` 在 `CleanupInstanceScope` 后 100% 自动解绑；验证未预挂 `ZMWindowVisibilityScope` 的底层窗口被全屏窗口遮挡后自动休眠（`ZMDropdown` 收起、`RollNumberTo` 收敛、`ZMUITickManager.ActiveCount == 0`），关闭上层后 `ZMMarquee` 自动恢复，销毁时释放 `ZMWindowAssetScope`。
- **`.meta` GUID**：`54bafd213ed9543798f8bf4b600f7543`

```csharp
using System;
using System.Collections;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;
using ZM.UIKit.Synergy;

namespace ZM.UI.Tests.Runtime.UIKit
{
    /// <summary>
    /// ZMUI v2.0 + ZMUIKit 双包端到端 PlayMode 联合集成测试：
    /// - 测试 A：全部 UIKitExtensions (AddZM*Listener) 回调正常触发 + CleanupInstanceScope 销毁后 100% 自动解绑；
    /// - 测试 B：未预挂 ZMWindowVisibilityScope 的底层窗口在被上层全屏 ZMUI 窗口遮挡（Canvas.enabled = false）时
    ///   由 UIKitVisibilityBridge 自动驱动休眠（ZMDropdown 收起、RollNumberTo 收敛、ZMUITickManager.ActiveCount == 0），
    ///   关闭上层全屏窗口恢复 Canvas.enabled = true 后底层 ZMMarquee 自动恢复滚动，销毁时自动释放 ZMWindowAssetScope。
    /// </summary>
    public sealed class ZMUIKitSynergyPlayModeTests
    {
        private sealed class DummyWindow : WindowBase { }

        private sealed class AnimatedBaseWindow : WindowBase
        {
            public ZMMarquee Marquee;
            public ZMText RollText;
            public ZMDropdown Dropdown;
            public ZMWindowAssetScope AssetScope;

            public override void OnAwake()
            {
                base.OnAwake();
                Marquee = gameObject.GetComponentInChildren<ZMMarquee>(true);
                RollText = transform.Find("RollText")?.GetComponent<ZMText>();
                Dropdown = gameObject.GetComponentInChildren<ZMDropdown>(true);
                AssetScope = gameObject.GetComponent<ZMWindowAssetScope>();
            }
        }

        private sealed class FullscreenCoverWindow : WindowBase { }

        private sealed class TestMockAssetLoader : IUIAssetLoader
        {
            public Func<string, Transform, GameObject> Factory;

            public UniTask<GameObject> InstantiateAsync(string assetKey, Transform parent, CancellationToken ct)
            {
                return UniTask.FromResult(Factory(assetKey, parent));
            }

            public bool TryInstantiateReady(string assetKey, Transform parent, out GameObject instance)
            {
                instance = Factory(assetKey, parent);
                return instance != null;
            }

            public void Release(GameObject instance)
            {
                if (instance != null) UnityEngine.Object.Destroy(instance);
            }
        }

        private sealed class TrackingAssetProvider : IUIAssetProvider
        {
            public int ReleaseCount;

            public UIAssetHandle<T> LoadSync<T>(string assetKey) where T : UnityEngine.Object => default;

            public void LoadAsync<T>(string assetKey, Action<UIAssetHandle<T>> onComplete, CancellationToken ct = default)
                where T : UnityEngine.Object => onComplete?.Invoke(default);

            public void Release(in UIAssetHandle handle)
            {
                ReleaseCount++;
            }
        }

        [SetUp]
        public void SetUp()
        {
            ZMUITickManager.ResetStatics();
            UIKitVisibilityBridge.EnsureSubscribed();
        }

        [TearDown]
        public void TearDown()
        {
            ZMUITickManager.ResetStatics();
        }

        [UnityTest]
        public IEnumerator TestA_AllUIKitExtensions_TriggerAndAutoUnbindOnCleanupInstanceScope()
        {
            var root = new GameObject("ListenerTestRoot", typeof(RectTransform), typeof(Canvas));
            try
            {
                var window = new DummyWindow();
                window.gameObject = root;
                window.transform = root.transform;
                window.RectTransform = root.GetComponent<RectTransform>();
                window.Name = nameof(DummyWindow);

                // Create controls
                var toggleGo = new GameObject("Toggle", typeof(RectTransform));
                toggleGo.transform.SetParent(root.transform, false);
                ZMToggle toggle = toggleGo.AddComponent<ZMToggle>();

                var tabGroupGo = new GameObject("TabGroup", typeof(RectTransform));
                tabGroupGo.transform.SetParent(root.transform, false);
                ZMTabGroup tabGroup = tabGroupGo.AddComponent<ZMTabGroup>();
                var tab0 = new GameObject("Tab0", typeof(RectTransform), typeof(ZMToggle));
                tab0.transform.SetParent(tabGroupGo.transform, false);
                var tab1 = new GameObject("Tab1", typeof(RectTransform), typeof(ZMToggle));
                tab1.transform.SetParent(tabGroupGo.transform, false);
                tabGroup.CollectToggles();

                var ddGo = new GameObject("Dropdown", typeof(RectTransform));
                ddGo.transform.SetParent(root.transform, false);
                ZMDropdown dropdown = ddGo.AddComponent<ZMDropdown>();
                dropdown.SetOptions(new[] { "Opt0", "Opt1", "Opt2" }, initialIndex: 0, notify: false);

                var barGo = new GameObject("ProgressBar", typeof(RectTransform));
                barGo.transform.SetParent(root.transform, false);
                ZMProgressBar progressBar = barGo.AddComponent<ZMProgressBar>();
                progressBar.SetRange(0f, 100f, instant: true);

                var inputGo = new GameObject("Input", typeof(RectTransform));
                inputGo.transform.SetParent(root.transform, false);
                ZMInput input = inputGo.AddComponent<ZMInput>();

                var emojiBtnGo = new GameObject("EmojiBtn", typeof(RectTransform));
                emojiBtnGo.transform.SetParent(root.transform, false);
                ZMEmojiButton emojiBtn = emojiBtnGo.AddComponent<ZMEmojiButton>();
                emojiBtn.EnsureVisualChildren(TMP_Settings.defaultFontAsset);
                emojiBtn.ConfigureReaction("👍", 5, isReacted: false);

                yield return null;

                int toggle2Count = 0;
                int toggle1Count = 0;
                int tabCount = 0;
                int ddCount = 0;
                int barCount = 0;
                int inputChgCount = 0;
                int inputEndCount = 0;
                int reactionCount = 0;

                window.AddZMToggleChangedListener(toggle, (isOn, t) => toggle2Count++);
                window.AddZMToggleChangedListener(toggle, isOn => toggle1Count++);
                window.AddZMTabGroupChangedListener(tabGroup, idx => tabCount++);
                window.AddZMDropdownChangedListener(dropdown, idx => ddCount++);
                window.AddZMProgressBarChangedListener(progressBar, val => barCount++);
                window.AddZMInputListener(input, v => inputChgCount++, v => inputEndCount++);
                window.AddZMEmojiReactionListener(emojiBtn, (reacted, cnt) => reactionCount++);

                // 1. Trigger all events while window is alive -> all callbacks fire
                toggle.SetIsOn(true, sendCallback: true);
                tabGroup.SelectIndex(1, instant: true);
                dropdown.Value = 2;
                progressBar.SetValue(50f, instant: true);
                input.onValueChanged.Invoke("hello");
                input.onEndEdit.Invoke("hello");
                emojiBtn.ToggleReaction();

                Assert.AreEqual(1, toggle2Count);
                Assert.AreEqual(1, toggle1Count);
                Assert.AreEqual(1, tabCount);
                Assert.AreEqual(1, ddCount);
                Assert.AreEqual(1, barCount);
                Assert.AreEqual(1, inputChgCount);
                Assert.AreEqual(1, inputEndCount);
                Assert.AreEqual(1, reactionCount);

                // 2. Destroy instance scope -> LIFO auto-unbinds every single listener
                window.CleanupInstanceScope();

                // 3. Re-trigger all events -> callback counts must NOT increase
                toggle.SetIsOn(false, sendCallback: true);
                tabGroup.SelectIndex(0, instant: true);
                dropdown.Value = 1;
                progressBar.SetValue(80f, instant: true);
                input.onValueChanged.Invoke("world");
                input.onEndEdit.Invoke("world");
                emojiBtn.ToggleReaction();

                Assert.AreEqual(1, toggle2Count, "ZMToggle(2-arg) listener must auto-unbind on CleanupInstanceScope.");
                Assert.AreEqual(1, toggle1Count, "ZMToggle(1-arg) listener must auto-unbind on CleanupInstanceScope.");
                Assert.AreEqual(1, tabCount, "ZMTabGroup listener must auto-unbind on CleanupInstanceScope.");
                Assert.AreEqual(1, ddCount, "ZMDropdown listener must auto-unbind on CleanupInstanceScope.");
                Assert.AreEqual(1, barCount, "ZMProgressBar listener must auto-unbind on CleanupInstanceScope.");
                Assert.AreEqual(1, inputChgCount, "ZMInput.onValueChanged must auto-unbind on CleanupInstanceScope.");
                Assert.AreEqual(1, inputEndCount, "ZMInput.onEndEdit must auto-unbind on CleanupInstanceScope.");
                Assert.AreEqual(1, reactionCount, "ZMEmojiButton.OnReactionToggled must auto-unbind on CleanupInstanceScope.");
            }
            finally
            {
                UnityEngine.Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator TestB_FullscreenOcclusion_AutoHibernatesWithoutPreAttachedScope_AndRestoresOnClose()
        {
            Assert.IsTrue(UIKitVisibilityBridge.IsSubscribed,
                "UIKitVisibilityBridge must be automatically subscribed on startup.");

            var uiCamGo = new GameObject("UICamera", typeof(Camera));
            var rootObj = new GameObject("TestUIRoot", typeof(RectTransform), typeof(Canvas));
            UIRuntimeSettings settings = UIRuntimeSettings.CreateRuntimeDefault();
            settings.enableOcclusionOptimization = true;
            var module = new UIModule();
            var mockProvider = new TrackingAssetProvider();

            try
            {
                Camera uiCam = uiCamGo.GetComponent<Camera>();
                Canvas rootCanvas = rootObj.GetComponent<Canvas>();
                rootCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                rootCanvas.worldCamera = uiCam;

                var loader = new TestMockAssetLoader
                {
                    Factory = (key, parent) =>
                    {
                        var go = new GameObject(key, typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
                        go.transform.SetParent(parent, false);
                        if (key == "AnimatedBaseWindow")
                        {
                            // Deliberately DO NOT pre-attach ZMWindowVisibilityScope to verify dynamic auto-mount!
                            ZMWindowAssetScope assetScope = go.AddComponent<ZMWindowAssetScope>();
                            UIAssetHandle tracked = new UIAssetHandle(go, 1001, 1u, mockProvider);
                            assetScope.TrackHandle(in tracked);

                            TMP_FontAsset font = TMP_Settings.defaultFontAsset;

                            // Overflowing ZMMarquee
                            var marqueeGo = new GameObject("Marquee", typeof(RectTransform));
                            marqueeGo.transform.SetParent(go.transform, false);
                            RectTransform mRt = marqueeGo.GetComponent<RectTransform>();
                            mRt.sizeDelta = new Vector2(80f, 36f);
                            var mTxtGo = new GameObject("Text", typeof(RectTransform));
                            mTxtGo.transform.SetParent(marqueeGo.transform, false);
                            ZMText mTxt = mTxtGo.AddComponent<ZMText>();
                            if (font != null) mTxt.font = font;
                            mTxt.fontSize = 24f;
                            ZMMarquee marquee = marqueeGo.AddComponent<ZMMarquee>();
                            marquee.Viewport = mRt;
                            marquee.Text = mTxt;

                            // Rolling ZMText
                            var rollGo = new GameObject("RollText", typeof(RectTransform));
                            rollGo.transform.SetParent(go.transform, false);
                            ZMText rollTxt = rollGo.AddComponent<ZMText>();
                            if (font != null) rollTxt.font = font;
                            rollTxt.SetInt(10L);

                            // Expandable ZMDropdown
                            var ddGo = new GameObject("Dropdown", typeof(RectTransform));
                            ddGo.transform.SetParent(go.transform, false);
                            ddGo.GetComponent<RectTransform>().sizeDelta = new Vector2(220f, 44f);
                            ZMDropdown dd = ddGo.AddComponent<ZMDropdown>();
                            dd.SetOptions(new[] { "A", "B", "C" }, initialIndex: 0, notify: false);
                        }
                        return go;
                    }
                };

                module.Initialize(new UIBootstrapConfig
                {
                    UIRoot = rootObj.transform,
                    UICamera = uiCam,
                    AssetLoader = loader,
                    DefaultTransition = InstantTransition.Shared,
                    Settings = settings
                });

                module.RegisterWindowMeta(new WindowMeta(
                    typeof(AnimatedBaseWindow),
                    "AnimatedBaseWindow",
                    UILayer.Normal,
                    fullScreen: false));
                module.RegisterWindowMeta(new WindowMeta(
                    typeof(FullscreenCoverWindow),
                    "FullscreenCoverWindow",
                    UILayer.Normal,
                    fullScreen: true));

                // 1. Open base window (no pre-attached ZMWindowVisibilityScope)
                module.PopupWindow<AnimatedBaseWindow>();
                yield return null;

                AnimatedBaseWindow baseWin = module.GetWindow<AnimatedBaseWindow>();
                Assert.IsNotNull(baseWin);
                Assert.IsTrue(baseWin.Canvas.enabled, "BaseWindow Canvas must be enabled while visible.");

                // Start live animations & expand dropdown on BaseWindow
                baseWin.Marquee.SetText("Long scrolling marquee message overflowing an 80px viewport for ZMUI occlusion test!");
                baseWin.RollText.RollNumberTo(99999L, duration: 2.0f, abbreviated: false);
                baseWin.Dropdown.Show(instant: true);

                yield return null;

                Assert.IsTrue(baseWin.Marquee.IsScrolling);
                Assert.IsTrue(baseWin.RollText.IsRollingNumber);
                Assert.IsTrue(baseWin.Dropdown.IsExpanded);
                Assert.GreaterOrEqual(ZMUITickManager.ActiveCount, 2,
                    "BaseWindow ZMMarquee and ZMText.RollNumberTo must be actively ticking before occlusion.");

                // 2. Open fullscreen cover window -> triggers ApplyRenderAndInput(false, false) on BaseWindow
                module.PopupWindow<FullscreenCoverWindow>();
                yield return null;

                Assert.IsFalse(baseWin.Canvas.enabled,
                    "BaseWindow Canvas.enabled must become false when covered by fullscreen window.");
                ZMWindowVisibilityScope autoScope = baseWin.gameObject.GetComponent<ZMWindowVisibilityScope>();
                Assert.IsNotNull(autoScope,
                    "UIKitVisibilityBridge must dynamically attach ZMWindowVisibilityScope if absent.");
                Assert.IsFalse(baseWin.Dropdown.IsExpanded,
                    "Expanded ZMDropdown must auto-collapse on fullscreen occlusion.");
                Assert.IsFalse(baseWin.RollText.IsRollingNumber,
                    "ZMText.RollNumberTo must immediately converge and stop ticking on fullscreen occlusion.");
                Assert.AreEqual(99999L, baseWin.RollText.CurrentNumericValue);
                Assert.AreEqual(0, ZMUITickManager.ActiveCount,
                    "ZMUITickManager.ActiveCount must drop to 0 when BaseWindow is occluded.");

                // 3. Close fullscreen cover window -> restores BaseWindow Canvas.enabled = true
                module.HideWindow<FullscreenCoverWindow>();
                yield return null;

                Assert.IsTrue(baseWin.Canvas.enabled,
                    "BaseWindow Canvas.enabled must restore to true after fullscreen cover closes.");
                Assert.IsTrue(baseWin.Marquee.IsScrolling);
                Assert.GreaterOrEqual(baseWin.Marquee.TickSlotIndex, 0,
                    "ZMMarquee must automatically resume scrolling when BaseWindow restores visibility.");
                Assert.GreaterOrEqual(ZMUITickManager.ActiveCount, 1);

                // 4. Destroy BaseWindow -> UIKitVisibilityBridge releases ZMWindowAssetScope handles
                module.DestroyWindow<AnimatedBaseWindow>();
                yield return null;

                Assert.AreEqual(1, mockProvider.ReleaseCount,
                    "Destroying ZMUI window must release tracked ZMWindowAssetScope handles.");
            }
            finally
            {
                module.Dispose();
                UnityEngine.Object.Destroy(rootObj);
                UnityEngine.Object.Destroy(uiCamGo);
                UnityEngine.Object.Destroy(settings);
            }
        }
    }
}
```

---

## 四、全部修改文件精确上下文 Diff 与合并要点

> 以下 Diff 均为 `0d9f0c8..8f24192` 的纯净合并结果（已包含 `8f24192` 的 `ZMLoopScrollView` 同步）。如果家里仓库的 `feat/v2.0` 分支有额外本地修改导致 `git apply` 局部行号偏移，人类或 AI 可直接按各小节的“合并要点 + 上下文 Diff”精准按语义合入。

### 4.1 `Packages/com.zm.ui/Runtime/AssemblyInfo.cs`
- **`.meta` GUID**：`6a3fcf1a97c744b059549a715a537413`（保持不变）
- **语义合并要点**：新增 `[assembly: InternalsVisibleTo("ZM.UI.Tests.Runtime.UIKit")]`，允许 PlayMode 双包集成测试直接访问 `CleanupInstanceScope` 等内部生命周期方法。合并要点：仅在文件末尾追加 1 行 `InternalsVisibleTo`，若家里分支已有其他测试友元声明保留并存即可。

```diff
diff --git a/Packages/com.zm.ui/Runtime/AssemblyInfo.cs b/Packages/com.zm.ui/Runtime/AssemblyInfo.cs
index 0412165..a0b4b90 100644
--- a/Packages/com.zm.ui/Runtime/AssemblyInfo.cs
+++ b/Packages/com.zm.ui/Runtime/AssemblyInfo.cs
@@ -6,3 +6,4 @@ using System.Runtime.CompilerServices;
 [assembly: InternalsVisibleTo("ZM.UI.TMP")]
 [assembly: InternalsVisibleTo("ZM.UI.Tests.Editor")]
 [assembly: InternalsVisibleTo("ZM.UI.Tests.Runtime")]
+[assembly: InternalsVisibleTo("ZM.UI.Tests.Runtime.UIKit")]
```

### 4.2 `Packages/com.zm.ui/Runtime/Core/UIModule.Lifecycle.cs`
- **`.meta` GUID**：`875b32f5e3d1646a9aa736436c93ba05`（保持不变）
- **语义合并要点**：在 4 个精确生命周期节点接入 `UIWindowVisibilityHook.Notify`：① 首次提交显示 `CascadeShowToWidgets(isRendered)` 之后派发 `Shown` 或 `Occluded`；② `CommitExitVisibleState` 调用 `ApplyRenderAndInput(false, false)` 之后且 `wasCommitted == true` 时派发 `Hidden`；③ 正常销毁清理 `ClearRuntimeRenderCaches()` 之前派发 `Destroyed`；④ 初始化失败回滚销毁 `ClearRuntimeRenderCaches()` 之前派发 `Destroyed`。合并要点：务必保持 `Notify` 在 `gameObject` 被置 `null` 之前调用。

```diff
diff --git a/Packages/com.zm.ui/Runtime/Core/UIModule.Lifecycle.cs b/Packages/com.zm.ui/Runtime/Core/UIModule.Lifecycle.cs
index c10cde4..04b1dd5 100644
--- a/Packages/com.zm.ui/Runtime/Core/UIModule.Lifecycle.cs
+++ b/Packages/com.zm.ui/Runtime/Core/UIModule.Lifecycle.cs
@@ -371,6 +371,10 @@ namespace ZM.UI
                 record.LastNotifiedRendered = isRendered;
                 instance.OnVisibilityChanged(isRendered);
                 instance.CascadeShowToWidgets(isRendered);
+                UIWindowVisibilityHook.Notify(
+                    instance,
+                    instance.gameObject,
+                    isRendered ? UIWindowVisibilityEventType.Shown : UIWindowVisibilityEventType.Occluded);
             }
             catch
             {
@@ -952,6 +956,10 @@ namespace ZM.UI
                 instance.IsQueued = false;
                 instance.IsOccluded = false;
                 instance.ApplyRenderAndInput(false, false);
+                if (wasCommitted && instance.gameObject != null)
+                {
+                    UIWindowVisibilityHook.Notify(instance, instance.gameObject, UIWindowVisibilityEventType.Hidden);
+                }
             }
 
             _display.UnregisterVisible(record, recalculate: recalculateDisplay);
@@ -1082,6 +1090,10 @@ namespace ZM.UI
                 }
 
                 GameObject go = instance.gameObject;
+                if (go != null)
+                {
+                    UIWindowVisibilityHook.Notify(instance, go, UIWindowVisibilityEventType.Destroyed);
+                }
                 instance.ClearRuntimeRenderCaches();
                 instance.gameObject = null;
                 instance.transform = null;
@@ -1141,6 +1153,10 @@ namespace ZM.UI
                     catch (Exception ex) { Logger.Exception(ex, $"Rollback OnDestroy failed on {type.Name}"); }
                 }
                 GameObject instanceGo = instance.gameObject;
+                if (instanceGo != null)
+                {
+                    UIWindowVisibilityHook.Notify(instance, instanceGo, UIWindowVisibilityEventType.Destroyed);
+                }
                 instance.ClearRuntimeRenderCaches();
                 instance.gameObject = null;
                 if (instanceGo != null && record.BoundLoader != null)
```

### 4.3 `Packages/com.zm.ui/Runtime/Rendering/UIDisplayController.cs`
- **`.meta` GUID**：`72f72d4c53d504701aaea1d1860a412a`（保持不变）
- **语义合并要点**：在 `RecalculateAll` 阶段 3 全屏遮挡可见性翻转处，紧跟 `rec.Instance.CascadeVisibilityToWidgets(isRendered);` 之后调用 `UIWindowVisibilityHook.Notify(..., isRendered ? Restored : Occluded)`。合并要点：仅当 `rec.HasNotifiedInitialVisibility && rec.LastNotifiedRendered != isRendered` 时派发，确保与 `OnVisibilityChanged` 严格同频不重复。

```diff
diff --git a/Packages/com.zm.ui/Runtime/Rendering/UIDisplayController.cs b/Packages/com.zm.ui/Runtime/Rendering/UIDisplayController.cs
index d3f1a57..e4cc997 100644
--- a/Packages/com.zm.ui/Runtime/Rendering/UIDisplayController.cs
+++ b/Packages/com.zm.ui/Runtime/Rendering/UIDisplayController.cs
@@ -264,6 +264,10 @@ namespace ZM.UI
                     rec.LastNotifiedRendered = isRendered;
                     rec.Instance.OnVisibilityChanged(isRendered);
                     rec.Instance.CascadeVisibilityToWidgets(isRendered);
+                    UIWindowVisibilityHook.Notify(
+                        rec.Instance,
+                        rec.Instance.gameObject,
+                        isRendered ? UIWindowVisibilityEventType.Restored : UIWindowVisibilityEventType.Occluded);
                 }
 
                 // 任何处于打开、显示或关闭生命周期内的全屏窗口均会向下投射全屏遮挡标记
```

### 4.4 `Packages/com.zm.ui/Editor/Settings/UIEditorSettings.cs`
- **`.meta` GUID**：`582ebf9bac2af42e4bd90ab7f3e0096b`（保持不变）
- **语义合并要点**：新增公开幂等方法 `public int InjectUIKitMappings()`，向 `componentMappings` 注入 17 项 ZMUIKit 组件映射（已含提交 `8f24192` 的 `ZMLoopScrollView` 更名同步）并在有新增时自动调用 `SaveSettings()`。合并要点：放在 `InjectTMPMappings()` 之后即可，不影响既有默认映射。

```diff
diff --git a/Packages/com.zm.ui/Editor/Settings/UIEditorSettings.cs b/Packages/com.zm.ui/Editor/Settings/UIEditorSettings.cs
index 5662b8e..1dc8c37 100644
--- a/Packages/com.zm.ui/Editor/Settings/UIEditorSettings.cs
+++ b/Packages/com.zm.ui/Editor/Settings/UIEditorSettings.cs
@@ -190,6 +190,64 @@ namespace ZM.UI.Editor
             return added;
         }
 
+        /// <summary>
+        /// 幂等注入 ZMUIKit 全家桶常用组件映射项（覆盖 <c>ZMText</c>、<c>ZMImage</c>、<c>ZMButton</c>、<c>ZMToggle</c>、
+        /// <c>ZMTabGroup</c>、<c>ZMInput</c>、<c>ZMDropdown</c>、<c>ZMProgressBar</c> 等 17 类组件），并在发生新增时自动持久化。
+        /// </summary>
+        /// <returns>本次实际新增写入的 ZMUIKit 映射条目数量；若已全部存在则返回 0。</returns>
+        public int InjectUIKitMappings()
+        {
+            var list = new List<ComponentMappingEntry>(componentMappings ?? Array.Empty<ComponentMappingEntry>());
+            (string key, string type)[] uikitEntries =
+            {
+                ("ZMText", "ZMText"),
+                ("ZMImage", "ZMImage"),
+                ("ZMRawImage", "ZMRawImage"),
+                ("ZMButton", "ZMButton"),
+                ("ZMEmojiButton", "ZMEmojiButton"),
+                ("ZMToggle", "ZMToggle"),
+                ("ZMTabGroup", "ZMTabGroup"),
+                ("ZMInput", "ZMInput"),
+                ("ZMDropdown", "ZMDropdown"),
+                ("ZMProgressBar", "ZMProgressBar"),
+                ("ZMLoopScrollView", "ZMLoopScrollView"),
+                ("ZMMarquee", "ZMMarquee"),
+                ("ZMPolygonImage", "ZMPolygonImage"),
+                ("ZMRedDot", "ZMRedDot"),
+                ("ZMGuideMask", "ZMGuideMask"),
+                ("ZMSafeArea", "ZMSafeArea"),
+                ("ZMEmptyRaycast", "ZMEmptyRaycast")
+            };
+
+            int added = 0;
+            for (int i = 0; i < uikitEntries.Length; i++)
+            {
+                bool exists = false;
+                for (int j = 0; j < list.Count; j++)
+                {
+                    if (string.Equals(list[j].key, uikitEntries[i].key, StringComparison.Ordinal))
+                    {
+                        exists = true;
+                        break;
+                    }
+                }
+
+                if (!exists)
+                {
+                    list.Add(new ComponentMappingEntry(uikitEntries[i].key, uikitEntries[i].type));
+                    added++;
+                }
+            }
+
+            if (added > 0)
+            {
+                componentMappings = list.ToArray();
+                SaveSettings();
+            }
+
+            return added;
+        }
+
         /// <summary>
         /// 以纯只读方式校验目标 <see cref="WindowConfig"/> 注册表资产路径的合法性与磁盘/AssetDatabase 占用状态。
         /// 仅当目标已是合法的 <see cref="WindowConfig"/>（可原地更新并保留 GUID），或磁盘与 <see cref="AssetDatabase"/> 均确认该路径完全空闲时返回 <c>true</c>；
```

### 4.5 `Packages/com.zm.ui/Editor/Settings/ZMUIWindow.Generator.cs`
- **`.meta` GUID**：`064d7bd812dd44810ab7f3e0096b`（保持不变）
- **语义合并要点**：更新 Control Center 代码生成器页签三处 UI：① 顶部提示文案补充 `ZMUIKit` 自动注入 `using ZM.UIKit.Components;`；② 在“+ 一键注入 TMP 映射”旁新增按钮 `+ 一键注入 ZMUIKit 映射` 调用 `ed.InjectUIKitMappings()`；③ 预览签名方法补全 `ZMButton` / `ZMEmojiButton` / `ZMToggle` / `ZMTabGroup` / `ZMDropdown` / `ZMProgressBar` / `ZMInput` 的 `partial` 回调预览提示。

```diff
diff --git a/Packages/com.zm.ui/Editor/Settings/ZMUIWindow.Generator.cs b/Packages/com.zm.ui/Editor/Settings/ZMUIWindow.Generator.cs
index 415878e..c807ce2 100644
--- a/Packages/com.zm.ui/Editor/Settings/ZMUIWindow.Generator.cs
+++ b/Packages/com.zm.ui/Editor/Settings/ZMUIWindow.Generator.cs
@@ -130,7 +130,7 @@ namespace ZM.UI.Editor
             };
             previewStrip.Add(codePreview);
 
-            var tmpNote = new Label("含 TMP 控件时自动注入 using TMPro;")
+            var tmpNote = new Label("含 TMP / ZMUIKit 控件时自动注入 using TMPro / ZM.UIKit.Components;")
             {
                 style = { fontSize = 12, color = ZMUIEditorTheme.TextMuted }
             };
@@ -269,6 +269,20 @@ namespace ZM.UI.Editor
             tmpInjectBtn.AddToClassList("zmui-btn-mini");
             mapActions.Add(tmpInjectBtn);
 
+            var uikitInjectBtn = new Button(() =>
+            {
+                int added = ed.InjectUIKitMappings();
+                RebuildAllDynamicSections();
+                ShowToast(added > 0
+                    ? $"已一键注入 {added} 项 ZMUIKit 全家桶映射 (ZMText / ZMButton / ZMToggle / ZMTabGroup 等)"
+                    : "ZMUIKit 全家桶映射已全部存在，无需重复添加");
+            })
+            {
+                text = "+ 一键注入 ZMUIKit 映射"
+            };
+            uikitInjectBtn.AddToClassList("zmui-btn-mini");
+            mapActions.Add(uikitInjectBtn);
+
             var resetMapBtn = new Button(() =>
             {
                 ed.componentMappings = UIEditorSettings.CreateDefaultMappings();
@@ -599,10 +613,14 @@ namespace ZM.UI.Editor
             string t = string.IsNullOrEmpty(compType) ? "Component" : compType;
             // 针对高频交互控件附加生成器会自动注入监听的 partial 回调方法签名提示
             string hook = string.Empty;
-            if (t == "Button") hook = $" + OnSample{k}Click()";
-            else if (t == "Toggle") hook = $" + OnSample{k}Change(bool)";
+            if (t == "Button" || t == "ZMButton" || t == "ZMEmojiButton") hook = " + OnSampleClick()";
+            else if (t == "Toggle") hook = " + OnSampleToggleChanged(bool, Toggle)";
+            else if (t == "ZMToggle") hook = " + OnSampleToggleChanged(bool, ZMToggle)";
+            else if (t == "ZMTabGroup") hook = " + OnSampleTabChanged(int)";
+            else if (t == "ZMDropdown") hook = " + OnSampleDropdownChanged(int)";
+            else if (t == "ZMProgressBar") hook = " + OnSampleValueChanged(float)";
             else if (t == "Slider") hook = $" + OnSample{k}Change(float)";
-            else if (t == "InputField" || t == "TMP_InputField") hook = $" + Change/End(string)";
+            else if (t == "InputField" || t == "TMP_InputField" || t == "ZMInput") hook = " + OnSampleChanged/EndEdit(string)";
             return $"[{k}]Sample  →  public {t} Sample{k}{hook}";
         }
     }
```

### 4.6 `Packages/com.zm.ui/Editor/Generator/PartialWindowGenerator.cs`
- **`.meta` GUID**：`9d053a81a57f64058b40bf0dbed69fb5`（保持不变）
- **语义合并要点**：完整扩展三文件代码生成器：① `AnalyzeHierarchy` 前置校验：当 Prefab 含需要 `ZM.UI.UIKit` 托管监听的控件但 `HasUIKitExtensionAssembly()` 为 false 时给出清晰错误提示；② 新增 `HasUIKitExtensionAssembly()` 与 `IsUIKitComponentType()`（覆盖 21 类组件，已同步 `ZMLoopScrollView`）及 `RequiresUIKitExtensionListener()`；③ `GenerateCode` 自动为三文件注入 `using ZM.UIKit.Components;`（**严禁**在生成代码中写入 `#if ZM_UIKIT_PRESENT`）；④ `BuildGeneratedPartialCode` 为 `ZMButton`/`ZMEmojiButton` 复用 `AddButtonClickListener`，为 `ZMToggle`/`ZMTabGroup`/`ZMDropdown`/`ZMProgressBar`/`ZMInput` 生成 `this.AddZM*Listener(...)` 与对应 `partial void` 钩子；⑤ `BuildUserSkeletonCode` 增加 `bool includeUIKitUsing = false` 参数。

```diff
diff --git a/Packages/com.zm.ui/Editor/Generator/PartialWindowGenerator.cs b/Packages/com.zm.ui/Editor/Generator/PartialWindowGenerator.cs
index c45eba5..6d643ed 100644
--- a/Packages/com.zm.ui/Editor/Generator/PartialWindowGenerator.cs
+++ b/Packages/com.zm.ui/Editor/Generator/PartialWindowGenerator.cs
@@ -151,6 +151,21 @@ namespace ZM.UI.Editor
                 }
             }
 
+            // 若 Prefab 中包含需要 ZM.UI.UIKit 扩展托管事件的交互控件，生成前校验 ZM.UI.UIKit 程序集是否已加载
+            for (int i = 0; i < result.Fields.Count; i++)
+            {
+                if (RequiresUIKitExtensionListener(result.Fields[i].componentType))
+                {
+                    if (!HasUIKitExtensionAssembly())
+                    {
+                        result.Errors.Add(
+                            $"Prefab contains {result.Fields[i].componentType}, but ZM.UI.UIKit is not compiled/loaded. " +
+                            "Install com.zm.uikit (and reference ZM.UI.UIKit + ZM.UIKit if outputting into a custom .asmdef).");
+                    }
+                    break;
+                }
+            }
+
             return result;
         }
 
@@ -170,6 +185,22 @@ namespace ZM.UI.Editor
             return false;
         }
 
+        /// <summary>
+        /// 检查当前编辑器 AppDomain 已加载程序集中是否存在 <c>ZM.UI.UIKitExtensions</c> 类型，
+        /// 用于判断 ZMUIKit 可选扩展程序集（<c>ZM.UI.UIKit</c>）是否已激活编译。
+        /// </summary>
+        /// <returns>若已编译并加载 ZM.UI.UIKit 扩展类型则返回 true，否则返回 false。</returns>
+        public static bool HasUIKitExtensionAssembly()
+        {
+            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
+            for (int i = 0; i < assemblies.Length; i++)
+            {
+                if (assemblies[i].GetType("ZM.UI.UIKitExtensions", throwOnError: false) != null)
+                    return true;
+            }
+            return false;
+        }
+
         /// <summary>
         /// 判断指定组件类型名是否属于 TextMeshPro 系列控件，以决定生成代码时是否需要自动引入 <c>TMPro</c> 命名空间。
         /// </summary>
@@ -183,6 +214,45 @@ namespace ZM.UI.Editor
                    string.Equals(componentType, "TMP_Dropdown", StringComparison.Ordinal);
         }
 
+        /// <summary>
+        /// 判断指定组件类型名是否属于 ZMUIKit 组件家族，以决定生成三文件代码时是否自动注入 <c>using ZM.UIKit.Components;</c>。
+        /// </summary>
+        /// <param name="componentType">解析后的组件类型短名称。</param>
+        /// <returns>属于 ZMUIKit 组件类型时返回 true，否则返回 false。</returns>
+        public static bool IsUIKitComponentType(string componentType)
+        {
+            return string.Equals(componentType, "ZMText", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMImage", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMRawImage", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMButton", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMEmojiButton", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMToggle", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMTabGroup", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMInput", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMDropdown", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMProgressBar", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMLoopScrollView", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMMarquee", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMPolygonImage", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMRedDot", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMGuideMask", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMSafeArea", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMEmptyRaycast", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMEmojiPicker", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMTooltip", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMToast", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMNavigationGroup", StringComparison.Ordinal);
+        }
+
+        private static bool RequiresUIKitExtensionListener(string componentType)
+        {
+            return string.Equals(componentType, "ZMToggle", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMTabGroup", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMInput", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMDropdown", StringComparison.Ordinal) ||
+                   string.Equals(componentType, "ZMProgressBar", StringComparison.Ordinal);
+        }
+
         /// <summary>
         /// 递归遍历父节点下的所有子层级（含未激活节点），按选定解析模式提取绑定字段并校验路径唯一性。
         /// </summary>
@@ -459,6 +529,24 @@ namespace ZM.UI.Editor
                 }
             }
 
+            // 若任意字段使用了 ZMUIKit 控件类型，自动补充 using ZM.UIKit.Components;（严禁在生成代码中写 #if ZM_UIKIT_PRESENT）
+            bool hasUIKitComponents = false;
+            if (fields != null)
+            {
+                for (int i = 0; i < fields.Count; i++)
+                {
+                    if (IsUIKitComponentType(fields[i].componentType))
+                    {
+                        hasUIKitComponents = true;
+                        if (!usings.Contains("ZM.UIKit.Components"))
+                        {
+                            usings.Add("ZM.UIKit.Components");
+                        }
+                        break;
+                    }
+                }
+            }
+
             string dataComp = BuildDataComponentCode(safeName, ns, fields, usings);
             string generatedPartial = BuildGeneratedPartialCode(
                 safeName,
@@ -467,7 +555,7 @@ namespace ZM.UI.Editor
                 usings,
                 cleanRetainedDeclarations ? null : previousPartialDeclarations);
             string baseClassName = isWidget ? "UIWidget" : "WindowBase";
-            string userSkeleton = BuildUserSkeletonCode(safeName, ns, baseClassName);
+            string userSkeleton = BuildUserSkeletonCode(safeName, ns, baseClassName, hasUIKitComponents);
 
             return new GeneratedWindowFiles(dataComp, generatedPartial, userSkeleton);
         }
@@ -621,7 +709,9 @@ namespace ZM.UI.Editor
                 if (f.isArray) continue;
 
                 string baseMethod = StripSuffix(f.fieldName, f.componentType);
-                if (string.Equals(f.componentType, "Button", StringComparison.Ordinal))
+                if (string.Equals(f.componentType, "Button", StringComparison.Ordinal) ||
+                    string.Equals(f.componentType, "ZMButton", StringComparison.Ordinal) ||
+                    string.Equals(f.componentType, "ZMEmojiButton", StringComparison.Ordinal))
                 {
                     string hook = $"On{baseMethod}Click";
                     string dispatch = $"Dispatch{hook}";
@@ -641,6 +731,46 @@ namespace ZM.UI.Editor
                     activePartialDecls.Add(decl);
                     activeDeclSet.Add(decl);
                 }
+                else if (string.Equals(f.componentType, "ZMToggle", StringComparison.Ordinal))
+                {
+                    string hook = $"On{baseMethod}ToggleChanged";
+                    string dispatch = $"Dispatch{hook}";
+                    string decl = $"partial void {hook}(bool isOn, ZMToggle toggle);";
+                    sb.AppendLine($"{indent}        this.AddZMToggleChangedListener(Data.{f.fieldName}, {dispatch});");
+                    dispatchMethods.Add($"{indent}    private void {dispatch}(bool isOn, ZMToggle toggle) => {hook}(isOn, toggle);");
+                    activePartialDecls.Add(decl);
+                    activeDeclSet.Add(decl);
+                }
+                else if (string.Equals(f.componentType, "ZMTabGroup", StringComparison.Ordinal))
+                {
+                    string hook = $"On{baseMethod}TabChanged";
+                    string dispatch = $"Dispatch{hook}";
+                    string decl = $"partial void {hook}(int index);";
+                    sb.AppendLine($"{indent}        this.AddZMTabGroupChangedListener(Data.{f.fieldName}, {dispatch});");
+                    dispatchMethods.Add($"{indent}    private void {dispatch}(int index) => {hook}(index);");
+                    activePartialDecls.Add(decl);
+                    activeDeclSet.Add(decl);
+                }
+                else if (string.Equals(f.componentType, "ZMDropdown", StringComparison.Ordinal))
+                {
+                    string hook = $"On{baseMethod}DropdownChanged";
+                    string dispatch = $"Dispatch{hook}";
+                    string decl = $"partial void {hook}(int index);";
+                    sb.AppendLine($"{indent}        this.AddZMDropdownChangedListener(Data.{f.fieldName}, {dispatch});");
+                    dispatchMethods.Add($"{indent}    private void {dispatch}(int index) => {hook}(index);");
+                    activePartialDecls.Add(decl);
+                    activeDeclSet.Add(decl);
+                }
+                else if (string.Equals(f.componentType, "ZMProgressBar", StringComparison.Ordinal))
+                {
+                    string hook = $"On{baseMethod}ValueChanged";
+                    string dispatch = $"Dispatch{hook}";
+                    string decl = $"partial void {hook}(float value);";
+                    sb.AppendLine($"{indent}        this.AddZMProgressBarChangedListener(Data.{f.fieldName}, {dispatch});");
+                    dispatchMethods.Add($"{indent}    private void {dispatch}(float value) => {hook}(value);");
+                    activePartialDecls.Add(decl);
+                    activeDeclSet.Add(decl);
+                }
                 else if (string.Equals(f.componentType, "InputField", StringComparison.Ordinal))
                 {
                     string chg = $"On{baseMethod}Changed";
@@ -675,6 +805,22 @@ namespace ZM.UI.Editor
                     activeDeclSet.Add(chgDecl);
                     activeDeclSet.Add(endDecl);
                 }
+                else if (string.Equals(f.componentType, "ZMInput", StringComparison.Ordinal))
+                {
+                    string chg = $"On{baseMethod}Changed";
+                    string end = $"On{baseMethod}EndEdit";
+                    string dispatchChg = $"Dispatch{chg}";
+                    string dispatchEnd = $"Dispatch{end}";
+                    string chgDecl = $"partial void {chg}(string value);";
+                    string endDecl = $"partial void {end}(string value);";
+                    sb.AppendLine($"{indent}        this.AddZMInputListener(Data.{f.fieldName}, {dispatchChg}, {dispatchEnd});");
+                    dispatchMethods.Add($"{indent}    private void {dispatchChg}(string value) => {chg}(value);");
+                    dispatchMethods.Add($"{indent}    private void {dispatchEnd}(string value) => {end}(value);");
+                    activePartialDecls.Add(chgDecl);
+                    activePartialDecls.Add(endDecl);
+                    activeDeclSet.Add(chgDecl);
+                    activeDeclSet.Add(endDecl);
+                }
             }
 
             sb.AppendLine($"{indent}    }}");
@@ -730,11 +876,19 @@ namespace ZM.UI.Editor
         /// <param name="ns">目标命名空间（空字符串表示全局命名空间）。</param>
         /// <param name="baseClassName">手写业务骨架类继承的基类名称（<c>WindowBase</c> 或 <c>UIWidget</c>）。</param>
         /// <returns>继承自指定基类并在 <c>OnAwake</c> 中调用 <c>BindGeneratedComponents()</c> 的骨架源码文本。</returns>
-        private static string BuildUserSkeletonCode(string windowName, string ns, string baseClassName = "WindowBase")
+        private static string BuildUserSkeletonCode(
+            string windowName,
+            string ns,
+            string baseClassName = "WindowBase",
+            bool includeUIKitUsing = false)
         {
             string resolvedBase = string.IsNullOrWhiteSpace(baseClassName) ? "WindowBase" : baseClassName.Trim();
             var sb = new StringBuilder();
             sb.AppendLine("using ZM.UI;");
+            if (includeUIKitUsing)
+            {
+                sb.AppendLine("using ZM.UIKit.Components;");
+            }
             sb.AppendLine();
 
             string indent = string.IsNullOrEmpty(ns) ? string.Empty : "    ";
```

---

## 五、家里电脑一键合并操作步骤与验收标准

### 5.1 方式 A：标准 Git Patch 一键合并（推荐，适用于家里仓库处于 `0d9f0c8` 或未修改上述 6 个文件）

在家里电脑的 `ZMUI-Unity-Framework` 仓库根目录（确认当前位于 `feat/v2.0` 分支且工作区关键代码干净）执行：

```bash
# 1. 先做纯只读预演校验（不会修改任何文件）
git apply --check /path/to/zmui-v2.0-uikit-synergy.patch

# 2. 若预演无报错，正式应用补丁（含全部新增文件与 .meta）
git apply --3way /path/to/zmui-v2.0-uikit-synergy.patch

# 3. 核对变更文件清单（应为 6 个修改文件 + 新增目录与文件，共 25 项）
git status
```

> 若第 1 步因家里有本地改动导致部分 hunk 冲突，优先使用 `--3way` 三方合并，或直接改用下方 **5.2 方式 B** 交给家里电脑的 AI Agent 按语义精准合入。

---

### 5.2 方式 B：直接发给家里 AI Agent 的零差错合并提示词

> 若家里电脑的 `ZMUI-Unity-Framework` 分支已有额外本地改动，直接将以下提示词发给家里 Orca 会话即可：

```text
请帮我把 ZMUI v2.0 与 ZMUIKit 的零耦合生态协同改动安全合并到当前工作区的 ZMUI-Unity-Framework（feat/v2.0 分支）中，严禁执行 git push，严禁丢弃我当前分支上已有的本地业务改动。

请严格按以下步骤执行：
1. 先阅读 `ZMUI-v2.0-Synergy-Merge-Guide.md` 与 `zmui-v2.0-uikit-synergy.patch`；
2. 先用 `git apply --check` 预演补丁：
   - 如果完全无冲突，直接应用补丁；
   - 如果存在局部冲突，请逐一对照 `ZMUI-v2.0-Synergy-Merge-Guide.md` 第三节（全部新增文件完整源码与 .meta GUID）与第四节（6 个修改文件的精确上下文 Diff 与语义合并要点）手工语义合并，确保不覆盖我已有的其他本地修改；
3. 重点复核 4 项红线：
   - `ZM.UI.UIKit.asmdef` 使用 `versionDefines` 检测 `com.zm.uikit` 定义 `ZM_UIKIT_PRESENT` 且 `defineConstraints` 保护；
   - `UIModule.Lifecycle.cs`（4 处）与 `UIDisplayController.cs`（1 处）正确派发 `UIWindowVisibilityHook.Notify`，且销毁通知发生在 `gameObject = null` 之前；
   - `PartialWindowGenerator.cs` 与 `UIEditorSettings.cs` 已使用新名称 `ZMLoopScrollView`（绝不残留旧名 `ZMScroll`），且生成的业务代码不含 `#if ZM_UIKIT_PRESENT`；
   - 新增 `.meta` GUID 与文档清单一致。
4. 合并完成后请给出 `git status` 摘要、变更核查清单，并按文档 5.3 节的三项验收标准指导/协助我完成 Unity 编译与测试验收。
```

---

### 5.3 合并后 3 项编译与联动验收标准

合并完成后，在 Unity 中依次验证以下 **3 项必过标准**：

1. **验收 1 — 零耦合独立编译校验（未挂载 `com.zm.uikit` 时）**：
   - 在未引入 `com.zm.uikit` 的纯 `ZMUI-Unity-Framework` 工程中打开 Unity 并触发脚本重编译；
   - **通过标准**：Console **0 Error / 0 Warning**，`ZM.UI.UIKit` 与两套 `UIKitIntegration` 测试程序集自动静默跳过编译，原有 EditMode / PlayMode 测试全绿。
2. **验收 2 — 双包联动与代码生成校验（挂载 `com.zm.uikit` 后）**：
   - 通过 `Packages/manifest.json`（本地 `file:../ZMUIKit/Packages/com.zm.uikit` 或 UPM Git URL）挂载 `com.zm.uikit`；
   - **通过标准**：`ZM.UI.UIKit` 自动激活编译无报错；打开 `ZMUI Control Center -> 代码生成器` 可看到 **`+ 一键注入 ZMUIKit 映射`** 按钮，点击后弹出注入 17 项映射提示（含 `ZMLoopScrollView`），再次点击幂等返回无需重复添加；对含 `[ZMButton]` / `[ZMToggle]` / `[ZMDropdown]` / `[ZMLoopScrollView]` 的窗口预制体执行生成，产出的 3 个文件均含 `using ZM.UIKit.Components;`、**不含 `#if ZM_UIKIT_PRESENT`** 且可直接 0 报错编译。
3. **验收 3 — 自动化双包集成测试全绿**：
   - 打开 Unity `Window -> General -> Test Runner`，运行：
     - **EditMode**：`ZMUIKitCodegenAndBridgeEditorTests`（`TestA_InjectUIKitMappings_AndPartialWindowGenerator_GeneratesCompleteZMUIKitBindings` + `ZMSafeArea_NestedInsideZMUISafeAreaAdapter_SkipsDuplicateInset`）全部通过；
     - **PlayMode**：`ZMUIKitSynergyPlayModeTests`（`TestA_AllUIKitExtensions_TriggerAndAutoUnbindOnCleanupInstanceScope` + `TestB_FullscreenOcclusion_AutoHibernatesWithoutPreAttachedScope_AndRestoresOnClose`）全部通过。
