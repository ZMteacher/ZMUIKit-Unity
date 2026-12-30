# ZMUIKit × ZMUI 2.0 (`com.zm.ui`) 联合开发标准 SOP

当工程同时安装了 `com.zm.ui`（ZMUI 2.0）与 `com.zm.uikit`（ZMUIKit）时，两个包通过 `versionDefines` 与独立可选程序集 `ZM.UI.UIKit` 实现**零硬耦合自动激活**。

## Step 1：一键注入 ZMUIKit 组件映射

- 编辑器操作：打开 **ZMUI Control Center** (`ZMUI -> Control Center`) -> **代码生成** 页签 -> 点击 **`+ 一键注入 ZMUIKit 映射`**（同时原生内嵌 `ZMUIBindHelperWindow`；Hierarchy 右键 `GameObject -> ZMUIKit -> Add [ZM] Bind Prefix` 可批量加前缀）；ZMUIKit 控制中心入口位于 **`ZM -> ZMUIKit -> 控制中心 (Control Center)`**。
- UPM 安装地址：`com.zm.uikit` = `https://github.com/ZMteacher/ZMUIKit-Unity.git?path=/Packages/com.zm.uikit`；`com.zm.ui` = `https://github.com/ZMteacher/ZMUI-Unity-Framework.git?path=/Packages/com.zm.ui#2.0`。
- 代码/CLI 操作：`UIEditorSettings.instance.InjectUIKitMappings()`（幂等注入 17 类标准映射：`ZMText`, `ZMImage`, `ZMRawImage`, `ZMButton`, `ZMEmojiButton`, `ZMToggle`, `ZMTabGroup`, `ZMInput`, `ZMDropdown`, `ZMProgressBar`, `ZMLoopScrollView`, `ZMMarquee`, `ZMPolygonImage`, `ZMRedDot`, `ZMGuideMask`, `ZMSafeArea`, `ZMEmptyRaycast`）。

## Step 2：规范化 Prefab 节点命名（`[ZM*]` 前缀）

在窗口 Prefab 中，需要生成强类型字段的节点以标准方括号前缀命名（支持 `ZMUIBindHelperWindow` 一键批量加前缀，也支持 JSON Blueprint 设置 `"zmuiBindPrefix": true`）：

- `[ZMButton]Close` -> `Data.CloseZMButton` + 自动生成 `partial void OnCloseClick();`
- `[ZMEmojiButton]Like` -> `Data.LikeZMEmojiButton` + 自动生成 `partial void OnLikeClick();`
- `[ZMToggle]Mute` -> `Data.MuteZMToggle` + 自动生成 `partial void OnMuteToggleChanged(bool isOn, ZMToggle toggle);`
- `[ZMTabGroup]Category` -> `Data.CategoryZMTabGroup` + 自动生成 `partial void OnCategoryTabChanged(int index);`
- `[ZMInput]Search` -> `Data.SearchZMInput` + 自动生成 `OnSearchChanged` / `OnSearchEndEdit`
- `[ZMDropdown]Quality` -> `Data.QualityZMDropdown` + 自动生成 `partial void OnQualityDropdownChanged(int index);`
- `[ZMProgressBar]Hp` -> `Data.HpZMProgressBar` + 自动生成 `partial void OnHpValueChanged(float value);`
- `[ZMLoopScrollView]ChatFeed` -> `Data.ChatFeedZMLoopScrollView`
- `[ZMText]Title` / `[ZMImage]Banner` / `[ZMRedDot]BagDot` -> 强类型字段

## Step 3：`Shift+G` 生成三文件分部类（禁止手改 `.Generated.cs`）

1. 选中窗口 Prefab 按 `Shift+G` 或调用 `ZMUIAgentCLI.GenerateAndBindPrefab("Assets/Resources/UI/ShopWindow.prefab")`；
2. 生成器自动检测 `IsUIKitComponentType` 并注入 `using ZM.UIKit.Components;`，自动托管 `ZMToggle`/`ZMTabGroup`/`ZMInput`/`ZMDropdown`/`ZMProgressBar` 事件生命周期（窗口销毁自动 `RemoveListener`，0 内存泄漏）；
3. 业务逻辑**只写在手写 `ShopWindow.cs` 中实现 `partial void On*()`**。

## Step 4：窗口生命周期与渲染协同

- **Canvas.enabled 伪隐藏（SmartShowHide）**：`ZM.UI.UIKit.UIKitVisibilityBridge` 会在 `WindowBase` 伪隐藏时自动触发 `ZMWindowVisibilityScope.NotifyVisibilityChanged(false, SmartHideByFullscreenCover)`，自动挂起 `ZMText` 打字机/滚字、`ZMButton` 缩放/长按、`ZMLoopScrollView` 惯性、`ZMMarquee` 跑马灯、`ZMProgressBar` 动画，恢复显示后精准续播。
- **动态资产防泄漏**：窗口根挂载 `ZMWindowAssetScope`；调用 `ZMImage.SetSpriteAsync` / `ZMRawImage.SetTextureAsync` 时自动纳入作用域，窗口关闭/销毁自动批量 `ReleaseAllHandles()`。
- **异形屏防双重缩进**：若窗口根已有 `ZM.UI.SafeAreaAdapter`，子节点 `ZMSafeArea`（默认 `SkipIfParentAdapted = true`）会自动检测并跳过二次缩进。
- **Prefab Stage 与 `UICamera` 协同**：`ZMPrefabStageCanvasGuard` 自动为 Prefab 隔离舞台补齐 `TexCoord1~3`；`ZMTooltip` / `ZMToast` / `ZMDropdown` 独立 Sub-Canvas 自动跟随宿主 `ScreenSpaceCamera` 的 `worldCamera` 与 `sortingLayerID`。

## Step 5：HybridCLR / IL2CPP 热更安全

- `Packages/com.zm.uikit/Runtime/link.xml` 已内置完整防裁剪保留清单，直接随 UPM 生效；
- 所有接口调用均避免动态反射与泛型值类型装箱（`UIAssetHandle<T>`、`ZMTweenHandle`、`ZMMaterialKey` 均为 `readonly struct`），完全兼容 HybridCLR 解释器与 AOT 泛型补充元数据。
