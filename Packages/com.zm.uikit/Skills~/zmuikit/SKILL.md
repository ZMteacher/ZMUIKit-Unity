---
name: zmuikit
description: "ZMUIKit (com.zm.uikit) Unity commercial UI component suite expert. Use whenever building, modifying, auditing, or optimizing Unity UGUI prefabs/scenes with ZMUIKit (ZMText, ZMImage, ZMButton, ZMLoopScrollView, ZMDropdown, ZMProgressBar, ZMTabGroup, ZMGuideMask, ZMRedDot, etc.), integrating with ZMUI 2.0, or compiling UI from JSON Blueprints via ZMUIFactory and ZMUIKitAgentCLI."
---

# ZMUIKit AI Agent Skill

## 1. 组件选型速查表（遇到 UI 需求 1:1 映射，严禁回退原生劣化方案）

| UI 需求 | 标准组件 | 核心优势 |
| --- | --- | --- |
| 富文本 / 数值 / 倒计时 / Emoji / 阿语 | `ZMText` | `0-GC` 数值格式化与 `RollNumberTo`、默认 1-Pass 纯外描边、`OuterTwoPass` 阿语连笔防切割、内置 Emoji 预处理、`<zmbtn>` |
| 圆角卡片 / 圆形头像 / 描边 / 置灰 / 对称 | `ZMImage` / `ZMRawImage` | 1-DrawCall 单 Pass SDF（四角独立圆角 + 描边 + 置灰跨参合批），彻底替代 9-Slice 圆角图与 `Mask` |
| 通用点击 / 长按 / 双击 / 列表内按钮 | `ZMButton` | 1.1x 按压回弹（0 `Update`）、防连点 CD、DPI 滑动防误触、父级列表拖拽透传、解耦音效 |
| 聊天内嵌胶囊 / 表情回应按钮 | `ZMEmojiButton` | 继承 `ZMButton`，图文胶囊/纯表情/点赞计数三态合一，支持 `ZMText` `<zmbtn>` 驱动 |
| 聊天输入 / 昵称限长 / 移动端顶起 | `ZMInput` | Unicode 字素簇安全限长（永不截断 Emoji 代理对）、Android IME 防闪动、软键盘平滑顶起 |
| 开关 / 勾选 / 页签项 | `ZMToggle` | 双态显隐/变色/文字加粗联动、拦截委托 `CanToggle`、防连点 |
| 顶部/底部多页签栏 | `ZMTabGroup` | 互斥管理 + 零 `Update` 平滑滑块 + 切换前拦截 `OnBeforeSwitch` |
| 血条 / 经验条 / 拖拽滑条 | `ZMProgressBar` | 双层扣血追赶、跨级经验连播、极限残血 SDF 圆角防畸变；开启 `InteractableDrag` 即为 `ZMSlider` |
| 下拉选择框 | `ZMDropdown` | 独立 Sub-Canvas（防遮挡）、屏幕底边自动向上翻转、选项池化 + `ZMEmptyRaycast` 0-Overdraw 遮罩 |
| 万级虚拟列表 / 网格 / 世界聊天 | `ZMLoopScrollView` | `O(log N)` 前缀和不等高、多模板分桶池、同帧同桶原地移交、`AppendItems`/`UpdateItemSize` 零闪烁 |
| 公告滚动条 | `ZMMarquee` | 未超框 0-Tick 自动休眠，超框平滑滚动，支持阿语 RTL 反向 |
| 六维属性雷达图 | `ZMPolygonImage` | 3~12 边形底网+渐变面+轮廓 1-DrawCall 合入单网格，`0-GC` 顶点池 |
| 全彩表情面板 | `ZMEmojiPicker` | 开箱直连 `ZMEmoji_Lite` 与 `ZMInput`，支持最近使用持久化 |
| 新手引导聚光灯 | `ZMGuideMask` | 单 Pass SDF 挖洞 + 洞内精确射线穿透 + 洞外拦截 |
| 红点角标 / 徽章 | `ZMRedDot` + `ZMRedDotTree` | 前缀树 `O(depth)` 自动冒泡汇总，`99+` 自动截断 |
| 异形屏适配 / 气泡 / 飘字 / 焦点 / 热区 | `ZMSafeArea` / `ZMTooltip` / `ZMToast` / `ZMNavigationGroup` / `ZMEmptyRaycast` | 防双层嵌套缩进 / 四向防出屏 / 防刷屏去重合并 / 手柄焦点栈 / 0 顶点热区 |

## 2. 十条绝对性能与架构红线（严禁触犯）

1. **严禁手搓裸 `.prefab` YAML**：一切 UI 构建必须通过 `ZMUIFactory` C# API 或 `ZMUIKitAgentCLI.CompileBlueprint` JSON 蓝图生成。
2. **严禁新增持久 `MonoBehaviour.Update()`**：动画/倒计时一律接入 `ZMUITickManager`（实现 `IZMTickable`）或使用组件内置按需驱动。
3. **严禁在每帧/高频回调拼字符串**：倒计时/金币/血量必须调用 `ZMText.SetInt / SetFloat / SetCountdown / SetAbbreviated / RollNumberTo` 或复用 `char[]` + `SetCharArray`。
4. **严禁给纯展示节点留 `raycastTarget = true`**：装饰底图、图标、纯展示文本必须关闭 `raycastTarget`；点击热区扩缩使用原生四向负值 `raycastPadding` 或 `ZMEmptyRaycast`。
5. **严禁给圆角卡片用 UGUI `Mask` 裁切**：必须使用 `ZMImage` / `ZMRawImage` 的 SDF `RoundedRect` / `Circle`；列表裁切优先 `RectMask2D`。
6. **严禁遗漏 Canvas `TexCoord1|2|3`**：凡含 `ZMImage` / `ZMRawImage` 的 Canvas 必须调用 `ZMVertexChannelPacker.EnsureCanvasChannels(canvas)`。
7. **严禁误用 `LiberationSans` / `Arial` 或非标缩放/非零 Z**：所有节点必须保持 `localScale = (1,1,1)`、`anchoredPosition3D.z = 0` 并绑定项目烘焙的 `TMP_FontAsset`。
8. **严禁对非阿语大段正文默认开 `OuterTwoPass`**：中英/数字描边默认用 1-Pass `ZMTextOutlineMode.Outer`；仅阿语连笔/重叠字按需启用 `OuterTwoPass`。
9. **严禁在 `ZMLoopScrollView` 回调中每次 `GetComponent`**：必须用 `Dictionary<RectTransform, ViewCache>` 缓存子视图；尾部追加消息必须用 `AppendItems` 而非整屏重建。
10. **严禁直接 `new Material` 或遗漏资源句柄释放**：材质一律走 `ZMMaterialPool`；动态加载资产绑定窗口 `ZMWindowAssetScope`，伪隐藏走 `ZMWindowVisibilityScope`。

## 3. AI 确定性闭环工作流（拼图 -> 质检 -> 截图自验）

1. **构建 Prefab**：编写 JSON Blueprint（或 C# 调用 `ZMUIFactory`），调用无头编译器生成合法 `.prefab`：
   ```bash
   Unity -batchmode -quit -projectPath <proj> \
     -executeMethod ZM.UIKit.Editor.AI.ZMUIKitAgentCLI.CompileBlueprint \
     -zmuikitBlueprint <blueprint.json> -zmuikitOutPrefab Assets/UI/MyWindow.prefab \
     -zmuikitResult Temp/compile_receipt.json
   ```
2. **自动化规范与合批质检**：
   ```bash
   Unity -batchmode -quit -projectPath <proj> \
     -executeMethod ZM.UIKit.Editor.AI.ZMUIKitAgentCLI.AuditAsset \
     -zmuikitAudit Assets/UI/MyWindow.prefab -zmuikitReport Temp/audit_report.json
   ```
   检查 `issueCount == 0`、`redundantRaycastCount == 0`、`estimatedBatches` 合理；若有问题按 `fixHint` 修正蓝图后重编。
3. **离屏 GPU 渲染视觉自验**（去掉 `-nographics`）：
   ```bash
   Unity -batchmode -quit -projectPath <proj> \
     -executeMethod ZM.UIKit.Editor.AI.ZMUIKitAgentCLI.RenderPreview \
     -zmuikitPreview Assets/UI/MyWindow.prefab -zmuikitPng Temp/preview.png -width 1920 -height 1080
   ```
   用多模态视觉读取 `Temp/preview.png`，核验排版、字号、圆角、描边与留白。

## 4. 编辑器入口、自动热同步与 UPM 信息

- **零点击自动安装与 SHA-256 指纹热同步**：导入 `com.zm.uikit` 并打开 Unity 后，`ZMAISkillInstaller` 通过 `[InitializeOnLoadMethod]` 纯 `System.IO` 自动无损同步至 `.agents/skills/zmuikit/`、`.claude/skills/zmuikit/`（含 `.zm-skill-stamp` 版本+SHA-256 指纹，无变化时 `< 0.2ms` 短路、0 写入/0 日志，缺失自动自愈）及 `AGENTS.md` 受管区块（`<!-- ZMUIKIT-AI-RULES -->`）；只读 CI 可设 `ZM_DISABLE_AUTO_SKILL_INSTALL=1`（或 `true`）跳过。
- **顶部主菜单**：`ZM -> ZMUIKit -> 控制中心 (Control Center)`（五大原生 UI Toolkit 页签：交互与热区 / 全球化与混排 / 性能与规范巡检 / 资产烘焙中心 / 迁移与 AI 技能）与 `ZM -> ZMUIKit -> 全局显示实时点击热区`；Hierarchy 右键创建：`GameObject -> ZMUIKit/...`。
- **UPM 安装地址**：首推纯净分支 `https://github.com/ZMteacher/ZMUIKit-Unity.git#upm`（备选子路径 `https://github.com/ZMteacher/ZMUIKit-Unity.git?path=/Packages/com.zm.uikit`；联动 `ZMUI v2.0`：`https://github.com/ZMteacher/ZMUI-Unity-Framework.git?path=/Packages/com.zm.ui#2.0`）。
- **完整 3-Tab 交互 Demo 一键导入**：(1) `Window -> Package Manager -> ZMUIKit -> Samples -> 01 - Full 3-Tab Interactive Demo -> Import`；(2) `ZM -> ZMUIKit -> 控制中心 (Control Center) -> 迁移与 AI 技能` 点击 **一键导入完整 Demo** 并 **打开 Demo 场景**（无需 `TMP Essential Resources`，开箱零报错）。

## 5. 按需查阅参考文档（Progressive Disclosure）

- **全量精确 API 与 `[SerializeField]` 私有字段字典**：`references/components-api.md`
- **配合 `ZMUI 2.0` (`com.zm.ui`) 窗口代码生成与生命周期 SOP**：`references/zmui-v2-workflow.md`
- **8 个商业高频 UI 完整可抄代码配方**：`references/recipes.md`
- **可粘贴至宿主项目 `CLAUDE.md` / `AGENTS.md` / `.cursorrules` 的规则块**：`references/project-rules-snippet.md`
