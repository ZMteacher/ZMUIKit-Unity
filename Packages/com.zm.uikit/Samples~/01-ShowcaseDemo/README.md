# 01 - Full 3-Tab Interactive Demo (`ZMUIKitShowcaseDemo`)

**ZMUIKit 官方全功能 3-Tab 商业交互演示 Demo**（100% 自包含、零断引、无需导入 TMP Essential Resources 即可开箱运行）。

## 一键体验步骤

1. 通过以下任一方式导入本示例包：
   - **Unity Package Manager**：`Window -> Package Manager -> ZMUIKit -> Samples -> 01 - Full 3-Tab Interactive Demo -> Import`；
   - **ZMUIKit 控制中心**：顶部菜单 `ZM -> ZMUIKit -> 控制中心 (Control Center) -> 迁移与 AI 技能 -> 官方交互式示例 Demo -> 一键导入完整 Demo`。
2. 打开导入后的场景文件：`Assets/Samples/ZMUIKit/<version>/01 - Full 3-Tab Interactive Demo/ZMUIKitShowcaseDemo.unity`（或在控制中心直接点击 **打开 Demo 场景**）。
3. 点击 Unity 工具栏 **▶ Play** 即可交互体验全部 3 个页签、12 张功能卡片、22+ 商业组件：
   - **Tab 1 · 核心底座 v1.0**：
     - `ZMText` 0-GC 倒计时、滚动跳字数值缩写、内置全彩 Emoji 混排；
     - `ZMButton` 防连点冷却、长按加速连发、双击手势、原生四向不对称外扩点击热区（`Graphic.raycastPadding`）；
     - `ZMImage` 单 Pass SDF 圆角 / 胶囊 / 不对称圆角 / 描边 / 递归一键置灰与 1 DrawCall 合批验证；
     - `ZMInput` 字素簇安全限长 + 软键盘上推避让 + `ZMEmojiPicker` 彩色表情选择器聊天闭环。
   - **Tab 2 · 商业进阶 v2.0**：
     - `ZMLoopScrollView` 10,000 条 3 模板异构不等高混排虚拟列表、平滑跳转与零闪烁增量追加；
     - `ZMRedDot` 前缀树（Trie）多级红点自动冒泡与 `99+` 阈值显示；
     - `ZMGuideMask` 单 Pass SDF 刘海屏安全抠洞新手引导与精确透传点击；
     - 阿语 RTL/BiDi 混排引擎 + `ZMText` 独立外描边（双 Pass 连笔防切割，零污染兄弟文本）。
   - **Tab 3 · 全球扩展 v3.0**：
     - `ZMMarquee` 跑马灯 + `ZMText` 聊天内嵌 `ZMEmojiButton` + `ZMRichTextLink` 超链接；
     - `ZMTabGroup` 滑块页签（含拦截条件）+ `ZMPolygonImage` 单网格六维雷达图；
     - `ZMProgressBar` 双层追赶血条 / 3% 极限圆角不畸变 / SDF 滑条 / 跨级经验条 + `ZMDropdown` 虚拟化下拉框；
     - `ZMTooltip` 四向防出屏气泡 + `ZMToast` 防刷屏提示队列 + 顶栏一行代码实时热区开关。

## 自包含设计说明

- 本示例自带独立程序集 `ZM.UIKit.Samples.ShowcaseDemo.asmdef` 与独立命名空间 `ZM.UIKit.Samples.ShowcaseDemo`，不与宿主工程代码或顶栏菜单冲突；
- 内置静态预烘焙 CJK 与阿拉伯语 SDF 字体，材质直接引用包内单 Pass `ZM/TMP/SDF Mobile` Shader（Built-in / URP / HDRP 与 Unity 2021.3 / 2022.3 / Unity 6 全管线通用），即使宿主工程尚未安装 `TMP Essential Resources` 也能清晰渲染；
- 场景 `EventSystem` 已挂载 `ZMEventSystemInputAdapter`，自动适配 Legacy Input Manager、New Input System Only 与 Both 三种输入模式，零 `InvalidOperationException` 开箱运行。
