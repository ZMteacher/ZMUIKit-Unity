## Unity UI 开发铁律（ZMUIKit / `com.zm.uikit`）

> 完整组件 API、JSON Blueprint 闭环工作流与高频配方请参阅 `.agents/skills/zmuikit/SKILL.md`（或 `.claude/skills/zmuikit/SKILL.md`）。

- **组件选型**：所有新 UI 统一使用 `ZM.UIKit.Components`（`ZMText`、`ZMImage`、`ZMRawImage`、`ZMButton`、`ZMEmojiButton`、`ZMInput`、`ZMToggle`、`ZMTabGroup`、`ZMProgressBar`、`ZMDropdown`、`ZMLoopScrollView`、`ZMMarquee`、`ZMPolygonImage`、`ZMGuideMask`、`ZMRedDot`、`ZMSafeArea`、`ZMTooltip`、`ZMToast`、`ZMEmptyRaycast`、`ZMNavigationGroup`），禁止回退旧式 9-Slice 圆角图、UGUI `Mask` 裁切或 `UnityEngine.UI.Text`。
- **严禁手写裸 `.prefab` YAML**：一律通过 `ZMUIFactory` C# API 或 `ZMUIKitAgentCLI.CompileBlueprint`（JSON Blueprint）生成 Prefab，并运行 `ZMUIKitAgentCLI.AuditAsset` 确认 0 规范错误、0 冗余射线后再交付。
- **0-GC 与 0-Update 红线**：
  - 禁止新增持久 `MonoBehaviour.Update()`，按需接入 `ZMUITickManager`（`IZMTickable`）。
  - 数值/倒计时刷新一律用 `ZMText.SetInt / SetFloat / SetCountdown / SetAbbreviated / RollNumberTo` 或 `SetCharArray`，禁止每帧字符串拼接。
  - 纯展示 `ZMText` / `ZMImage` / `ZMRawImage` / `ZMPolygonImage` 必须 `raycastTarget = false`；扩展点击区用负值 `raycastPadding` 或 `ZMEmptyRaycast`。
  - 节点严格保持 `localScale = (1,1,1)`、`anchoredPosition3D.z = 0`，Canvas 含 SDF 组件时确保开启 `TexCoord1 | TexCoord2 | TexCoord3`。
  - `ZMText` 描边中英/数字默认使用 1-Pass `ZMTextOutlineMode.Outer`，仅阿语连笔/重叠字按需使用 `OuterTwoPass`。
  - 列表尾部新增消息统一使用 `ZMLoopScrollView.AppendItems`，单条变高使用 `UpdateItemSize`，禁止整屏 `SetItemCount` 闪烁重建。
- **ZMUI 2.0 协同**：需要绑定的节点统一使用 `[ZMButton]` / `[ZMText]` / `[ZMLoopScrollView]` 等标准前缀，禁止手改 `*.Generated.cs`。
