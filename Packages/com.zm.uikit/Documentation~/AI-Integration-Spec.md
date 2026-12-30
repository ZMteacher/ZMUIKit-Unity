# ZMUIKit AI 原生对接协议与 JSON Blueprint 规范 (`v1.0`)

> 本规范面向所有 AI 编程代理（Claude Code、Codex、Cursor、Antigravity 等）与自动化 UI 构建管线，定义 **组件选型决策树**、**严禁手写裸 YAML 铁律**、**声明式 JSON Blueprint Schema** 及 **`ZMUIKitAgentCLI` 无头编译/质检/离屏渲染闭环**。

---

## 一、AI 核心铁律：严禁手搓裸 `.prefab` / `.unity` YAML

Unity Prefab YAML 涉及大量 `fileID`、Script `guid`、子组件引用槽位与 `AdditionalShaderChannels` 位掩码，手写 YAML 极易引发 Missing Script、空引用、SDF 通道缺失与 `raycastTarget` 冗余。

**所有 AI 代理构建 ZMUIKit 界面必须遵守唯一确定性通道**：
1. **方式 A（推荐，全声明式无头构建）**：输出标准 **JSON Blueprint** -> 调用 `ZMUIKitAgentCLI.CompileBlueprint` -> `AuditAsset` -> `RenderPreview` 看图自验；
2. **方式 B（运行时/编辑器 C# 构建）**：调用 `ZM.UIKit.Components.ZMUIFactory` 的 22 个成品工厂方法，严禁裸 `AddComponent` 手工拼装复杂复合控件。

---

## 二、AI 组件选型决策树（1:1 映射）

当 AI 收到任意自然语言 UI 需求时，按以下决策树映射组件，**彻底淘汰旧式 9-Slice 圆角图、`Mask`、`UnityEngine.UI.Text` 与常驻 `Update()`**：

- **展示文字 / 数值 / 倒计时 / Emoji / 阿语 / 聊天内嵌按钮** -> `ZMText`（需要文字链接点击配 `ZMRichTextLink`）
- **纯色/切图圆角卡片、圆形头像、边框、置灰、镜像对称** -> `ZMImage`（动态 `Texture`/`RenderTexture` 用 `ZMRawImage`）
- **可点击按钮 / 长按加速 / 双击 / 列表内按钮** -> `ZMButton`（图文表情胶囊或点赞计数用 `ZMEmojiButton`）
- **文本输入 / 聊天框 / 昵称限长** -> `ZMInput`（配表情面板加 `ZMEmojiPicker`）
- **二态开关 / 复选框** -> `ZMToggle`
- **多页签切换栏（带滑块）** -> `ZMTabGroup`
- **血条 / 经验条 / 进度条** -> `ZMProgressBar`（可拖拽滑条设 `type: "ZMSlider"` 或 `InteractableDrag = true`）
- **下拉菜单** -> `ZMDropdown`
- **任意长度可滚动列表 / 网格 / 聊天消息流** -> `ZMLoopScrollView`
- **跑马灯公告** -> `ZMMarquee`
- **多维雷达属性图** -> `ZMPolygonImage`
- **新手引导高亮挖洞** -> `ZMGuideMask`
- **红点通知角标** -> `ZMRedDot` + `ZMRedDotTree`
- **全屏安全区刘海适配** -> `ZMSafeArea`
- **悬浮提示气泡 / 全局飘字** -> `ZMTooltip`（配 `ZMTooltipTrigger`）/ `ZMToast`
- **透明点击遮罩 / 扩热区** -> `ZMEmptyRaycast`（按钮小范围扩区优先负值 `raycastPadding`）
- **手柄/键盘焦点栈** -> `ZMNavigationGroup`

---

## 三、JSON Blueprint Schema 规范 (`schemaVersion: "1.0"`)

### 3.1 顶层结构
```json
{
  "schemaVersion": "1.0",
  "name": "HeroProfileWindow",
  "referenceResolution": [1920, 1080],
  "includeCanvas": true,
  "attachWindowScopes": true,
  "root": { ...ZMUIBlueprintNode }
}
```
- `includeCanvas`：为 `true` 时根节点附带 `Canvas` + `GraphicRaycaster` 并自动开启 `TexCoord1 | TexCoord2 | TexCoord3`；为局部子 Widget Prefab 时设为 `false`。
- `attachWindowScopes`：为 `true` 时在根节点自动挂载 `ZMWindowVisibilityScope` 与 `ZMWindowAssetScope`（无缝衔接 `ZMUI 2.0`）。

### 3.2 节点字段定义（`ZMUIBlueprintNode`）
| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `type` | `string` | 必填。支持 `Container`、`Panel`、`VStack`、`HStack` 及全部 22 种 ZMUIKit 控件名（`ZMText`、`ZMImage`、`ZMRawImage`、`ZMButton`、`ZMEmojiButton`、`ZMInput`、`ZMToggle`、`ZMTabGroup`、`ZMProgressBar`、`ZMSlider`、`ZMDropdown`、`ZMEmptyRaycast`、`ZMLoopScrollView`、`ZMMarquee`、`ZMPolygonImage`、`ZMEmojiPicker`、`ZMGuideMask`、`ZMRedDot`、`ZMSafeArea`、`ZMTooltip`、`ZMToast`、`ZMNavigationGroup`） |
| `name` | `string` | 节点名称（如 `"Confirm"`） |
| `zmuiBindPrefix` | `bool` | 设为 `true` 时自动按 `ZMUIBindHelperWindow` / `ZMUI 2.0` 标准规则补齐 `[ZMButton]` / `[ZMLoopScrollView]` 等前缀 |
| `bindPrefix` | `string` | 可选，显式指定前缀字符串 |
| `active` | `bool` | 可选，默认 `true` |
| `rect` | `object` | `preset` (`StretchAll`/`TopStretch`/`BottomStretch`/`LeftStretch`/`RightStretch`/`Center`/`TopLeft`/`TopRight`/`BottomLeft`/`BottomRight`)、`anchorMin` `[x,y]`、`anchorMax` `[x,y]`、`pivot` `[x,y]`、`anchoredPosition` `[x,y]`、`sizeDelta` `[w,h]`、`offsetMin` `[l,b]`、`offsetMax` `[r,t]` |
| 布局属性 | `mixed` | `VStack`/`HStack` 支持 `spacing`、`padding: [l,r,t,b]`、`childAlignment`、`childControlWidth/Height`、`childForceExpandWidth/Height`；任意子节点支持 `minWidth/Height`、`preferredWidth/Height`、`flexibleWidth/Height` |
| SDF / 视觉属性 | `mixed` | `color` (`"#RRGGBB"` / `"#RRGGBBAA"` / `[r,g,b,a]`)、`shapeMode` (`None`/`RoundedRect`/`Circle`)、`cornerRadius` 或 `cornerRadii: [tl,tr,br,bl]`、`outlineWidth`、`outlineColor`、`grayscale`、`mirrorMode`、`raycastTarget`、`raycastPadding: [l,b,r,t]` |
| 文本属性 | `mixed` | `text`/`label`、`placeholder`、`fontSize`、`fontStyle` (`Normal`/`Bold`/`Italic`)、`alignment`、`textColor`、`outlineMode` (`None`/`Outer`/`Center`/`Inner`/`OuterTwoPass`)、`textOutlineWidth`、`textOutlineColor`、`enableArabicRtl`、`enableWordWrapping` |
| 组件专属属性 | `mixed` | `ZMButton`: `pressedScale`, `enablePressScale`, `cooldownOverride`, `soundKey`, `passDragToParentScroll`；`ZMEmojiButton`: `emoji`, `style`, `mode`, `reactionCount`, `isReacted`；`ZMInput`: `safeGraphemeLimit`；`ZMToggle`: `isOn`, `onColor`, `offColor`；`ZMTabGroup`: `tabs[]`, `selectedIndex`；`ZMProgressBar`/`ZMSlider`: `value`, `minValue`, `maxValue`, `bufferMode`, `textFormat`, `wholeNumbers`, `fillColor`, `bufferColor`；`ZMDropdown`: `options[]`, `selectedIndex`；`ZMLoopScrollView`: `direction`, `defaultItemSize`, `spacing`, `constraintCount`, `crossAxisSpacing`, `fixedCrossAxisItemSize`, `bufferCount`；`ZMMarquee`: `scrollSpeed`, `loopSpacing`；`ZMPolygonImage`: `sides`, `values[]`, `drawWebGrid`, `webRings`, `drawOutline`, `centerColor`, `outerColor`, `outlineColor`；`ZMRedDot`: `redDotPath`, `displayMode`, `maxDisplayCount` |
| `children` | `array` | 递归子节点数组（无深度限制） |

### 3.3 完整多组件蓝图示例
```json
{
  "schemaVersion": "1.0",
  "name": "HeroInspectPanel",
  "referenceResolution": [1920, 1080],
  "includeCanvas": false,
  "attachWindowScopes": true,
  "root": {
    "type": "Panel",
    "name": "HeroInspectPanel",
    "color": "#0F172AF5",
    "cornerRadius": 20,
    "outlineWidth": 2,
    "outlineColor": "#334155FF",
    "rect": { "preset": "Center", "sizeDelta": [1120, 680] },
    "children": [
      {
        "type": "ZMText",
        "name": "Title",
        "zmuiBindPrefix": true,
        "text": "英雄档案 · 星辰剑圣 ✨",
        "fontSize": 32,
        "fontStyle": "Bold",
        "outlineMode": "Outer",
        "textOutlineWidth": 0.18,
        "rect": { "preset": "TopStretch", "offsetMin": [32, -80], "offsetMax": [-32, -20] }
      },
      {
        "type": "ZMTabGroup",
        "name": "Category",
        "zmuiBindPrefix": true,
        "tabs": ["属性面板", "装备养成", "战斗记录"],
        "rect": { "preset": "TopLeft", "anchoredPosition": [32, -96], "sizeDelta": [520, 50] }
      },
      {
        "type": "ZMPolygonImage",
        "name": "Radar",
        "zmuiBindPrefix": true,
        "sides": 6,
        "values": [0.95, 0.78, 0.88, 0.70, 0.92, 0.64],
        "rect": { "preset": "TopLeft", "anchoredPosition": [64, -180], "sizeDelta": [260, 260] }
      },
      {
        "type": "ZMProgressBar",
        "name": "Hp",
        "zmuiBindPrefix": true,
        "value": 820,
        "maxValue": 1000,
        "bufferMode": "DamageCatchUp",
        "rect": { "preset": "TopRight", "anchoredPosition": [-40, -188], "sizeDelta": [540, 34] }
      },
      {
        "type": "ZMLoopScrollView",
        "name": "LogFeed",
        "zmuiBindPrefix": true,
        "direction": "Vertical",
        "defaultItemSize": 60,
        "spacing": 8,
        "rect": { "preset": "TopRight", "anchoredPosition": [-40, -246], "sizeDelta": [540, 300] }
      },
      {
        "type": "ZMButton",
        "name": "Upgrade",
        "zmuiBindPrefix": true,
        "label": "一键进阶 🚀",
        "color": "#2563EBFF",
        "rect": { "preset": "BottomRight", "anchoredPosition": [-40, 32], "sizeDelta": [220, 56] }
      }
    ]
  }
}
```

---

## 四、`ZMUIKitAgentCLI` 命令行调用与 JSON 回执格式

### 4.1 编译 JSON 蓝图为 Prefab
```bash
/Applications/Unity/Hub/Editor/2022.3.62f2c1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit -nographics -projectPath /path/to/UnityProject \
  -executeMethod ZM.UIKit.Editor.AI.ZMUIKitAgentCLI.CompileBlueprint \
  -zmuikitBlueprint /path/to/HeroInspectPanel.json \
  -zmuikitOutPrefab Assets/UI/HeroInspectPanel.prefab \
  -zmuikitResult /tmp/compile_receipt.json
```
回执示例：
```json
{
  "success": true,
  "prefabPath": "Assets/UI/HeroInspectPanel.prefab",
  "rootName": "HeroInspectPanel",
  "nodeCount": 7,
  "boundNodeCount": 6,
  "estimatedBatches": 4,
  "warnings": [],
  "errors": []
}
```

### 4.2 一键规范与合批体检（`AuditAsset`）
```bash
Unity -batchmode -quit -nographics -projectPath /path/to/UnityProject \
  -executeMethod ZM.UIKit.Editor.AI.ZMUIKitAgentCLI.AuditAsset \
  -zmuikitAudit Assets/UI/HeroInspectPanel.prefab \
  -zmuikitReport /tmp/audit_report.json
```
回执示例（含 `ZMUIPrefabLinter` + `ZMCanvasBatchAnalyzer` + 冗余射线 + SDF 通道）：
```json
{
  "success": true,
  "assetPath": "Assets/UI/HeroInspectPanel.prefab",
  "issueCount": 0,
  "errorCount": 0,
  "warningCount": 0,
  "totalVisibleGraphics": 18,
  "estimatedBatches": 4,
  "batchBreakCount": 3,
  "redundantRaycastCount": 0,
  "maxOverdrawOverlap": 3,
  "issues": [],
  "errors": []
}
```

### 4.3 离屏 GPU 渲染预览图（`RenderPreview`，供多模态 AI 肉眼自验）
> 注意：渲染 GPU 截图时**不要传 `-nographics`**。
```bash
Unity -batchmode -quit -projectPath /path/to/UnityProject \
  -executeMethod ZM.UIKit.Editor.AI.ZMUIKitAgentCLI.RenderPreview \
  -zmuikitPreview Assets/UI/HeroInspectPanel.prefab \
  -zmuikitPng /tmp/hero_preview.png -width 1920 -height 1080 \
  -zmuikitResult /tmp/render_receipt.json
```
回执示例：
```json
{
  "success": true,
  "assetPath": "Assets/UI/HeroInspectPanel.prefab",
  "pngPath": "/tmp/hero_preview.png",
  "pngSaved": true,
  "width": 1920,
  "height": 1080,
  "fileBytes": 98421,
  "renderNote": "Rendered 1920x1080 offscreen preview (98421 bytes).",
  "errors": []
}
```

---

## 五、AI 技能包与 `AGENTS.md` 自动静默安装与 SHA-256 指纹热同步

- **零点击自动安装与随版本热同步**：导入 `com.zm.uikit` UPM 包并打开 Unity 后，`ZMAISkillInstaller.AutoSyncOnEditorLoad()`（`[InitializeOnLoadMethod]`）以纯 `System.IO`（不触发 `AssetDatabase.Refresh()`）自动将 `Packages/com.zm.uikit/Skills~/zmuikit/` 同步至工程根目录 `.agents/skills/zmuikit/` 与 `.claude/skills/zmuikit/`，并无损合并 `AGENTS.md` 受管区块（`<!-- ZMUIKIT-AI-RULES:BEGIN/END -->`，绝不覆盖宿主自有规则或兄弟包区块）。
- **版本 + SHA-256 指纹双校验与缺失自愈**：基于 `package.json` 版本号与 `Skills~/zmuikit/` 全部文件（规范化相对路径与字节内容）计算确定性指纹 `<version>:<16位hex>` 并写入 `.zm-skill-stamp` 与 `ProjectSettings/ZMUIKitEditorSettings.json`：
  - 指纹一致且文件与受管区块齐全时 `< 0.2ms` 立即返回 `UpToDate`（0 磁盘写入、0 控制台日志）；
  - 首次导包返回 `Installed` 并清理废弃旧文件（仅输出 1 行日志）；
  - 包版本/内容更新或技能文件被误删时返回 `Updated` 自动覆盖自愈（仅输出 1 行日志）。
- **只读 CI 开关、控制中心管理与无损卸载**：
  - 设置环境变量 `ZM_DISABLE_AUTO_SKILL_INSTALL=1`（或 `true`，忽略大小写）时自动跳过并返回 `Disabled`；
  - 可在顶部菜单 **`ZM -> ZMUIKit -> 控制中心 (Control Center) -> 迁移与 AI 技能`** 或 **`Project Settings -> ZMUIKit`** 中开关自动同步、点击强制重同步或无损卸载（亦支持 `ZMAISkillInstaller.InstallSkillToProject()` / `UninstallFromProject()`）。
