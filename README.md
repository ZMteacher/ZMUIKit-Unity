<div align="center">

# ZMUIKit (`com.zm.uikit`)

### 商业级 Unity 开源 UI 原子组件库 · 全球化排版 · 单 Pass SDF 渲染 · 0-GC 高性能工作流

**零框架绑定 · 零第三方 DLL · 全系零常驻 `Update()` · 100% 原地替代原生 UGUI 基础控件**

[![Unity](https://img.shields.io/badge/Unity-2021.3%2B%20%7C%202022.3%20LTS%20%7C%20Unity%206-111827.svg?logo=unity)](https://unity.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-2563EB.svg)](LICENSE)
[![UPM](https://img.shields.io/badge/UPM-com.zm.uikit%20v1.1.0-10B981.svg)](Packages/com.zm.uikit/package.json)
[![Zero GC](https://img.shields.io/badge/Hot%20Path-0--GC%20Alloc-059669.svg)](#benchmarks)
[![Single Pass SDF](https://img.shields.io/badge/SDF%20Rendering-1--DrawCall-7C3AED.svg)](#benchmarks)
[![Zero DLL](https://img.shields.io/badge/Dependencies-0%20Third--Party%20DLL-0EA5E9.svg)](#why-zmuikit)
[![ZMUI v2.0 Ready](https://img.shields.io/badge/Ecosystem-ZMUI%20v2.0%20Ready-F59E0B.svg)](#zmui-v2-synergy)
[![AI Native](https://img.shields.io/badge/AI--Native-llms.txt%20%7C%20Skill%20%7C%20CLI-EC4899.svg)](#ai-native)

[效果画廊](#showcase) · [核心对比](#why-zmuikit) · [全功能清单](#components) · [AI 原生工作流](#ai-native) · [微内核与 SPI](#microkernel-spi) · [编辑器与生态工具](#editor-tools) · [性能基准](#benchmarks) · [快速安装与速查](#quick-start) · [合规与协议](#license)

</div>

---

<a id="showcase"></a>

## 🖼 实机效果画廊（Visual Showcase）

> 以下全部为 Unity 实机渲染与编辑器真机截图，仓库文档图片集中存放于根目录 `docs/images/`，**绝不打入 `Packages/com.zm.uikit/`，保证 UPM 安装包 0 字节膨胀**。

<p align="center">
  <img src="docs/images/showcase-v3-suite.png" alt="ZMUIKit v3.0 全场景扩展实机渲染" width="100%" />
  <br />
  <sub><b>全场景扩展实机渲染（1920×1080）</b>：同屏展示聊天流 <code>&lt;zmbtn&gt;</code> 内嵌真按钮与表情回应点赞、智能休眠跑马灯、平滑滑块页签 + 0 贴图 1-DrawCall 六维蛛网雷达图、低进度防变形双层追赶血条、可拖拽圆角把手 SDF 滑条、底部自动上翻独立 Sub-Canvas <code>ZMDropdown</code> 与右侧自动左翻防出屏 <code>ZMTooltip</code>。</sub>
</p>

<table>
  <tr>
    <td width="50%" valign="top">
      <img src="docs/images/showcase-v1-hitboxes.png" alt="核心底座与全局 1-DrawCall 实时四向热区" width="100%" />
      <p><b>核心底座 + 全局 1-DrawCall 实时四向热区</b><br />开箱全彩 Emoji 混排、0-GC 倒计时/大数缩写、单 Pass 4 顶点 SDF 圆角/胶囊/置灰、字素安全限长聊天框，以及一键全局翠绿真实交互热区覆盖（关闭后 0 组件 / 0 DrawCall / 0 GC）。</p>
    </td>
    <td width="50%" valign="top">
      <img src="docs/images/arabic-2pass-outer-outline.png" alt="阿语无缝连字与纯外描边特写" width="100%" />
      <p><b>出海全球化：阿语连字 + 纯外描边（单/双 Pass 按需可选）</b><br />纯 C# 四态上下文连字、<code>Lam-Alef</code> 合字与英文/数字/Emoji BiDi 双向保护；<code>ZMText</code> 默认提供<b>极速单 Pass 纯外描边</b>（正向 <code>_FaceDilate</code> 补偿不吃字芯、不增加 Pass），面向阿语连笔与紧凑重叠字则可按需显式切换至<b>双 Pass 连笔防切割档</b>（底描边 + 顶字芯分层，零内切割断裂），并经材质哈希池与兄弟文本彻底隔离、绝不污染 <code>font.material</code>。</p>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <img src="docs/images/inspector-scheme-a-cards.png" alt="工业级全中文方案 A 卡片化 Inspector" width="100%" />
      <p><b>工业级全中文卡片化 Inspector（方案 A）</b><br />纯原生 <code>ZMEditorGUI</code> 模块化折叠卡片，采用“上原生、下卡片”布局，提供左侧 3px 状态色条、右侧实时参数摘要胶囊、未启用项单行收折与 <code>ZMImage</code> 的 <code>2×2</code> 空间圆角矩阵，零外部编辑器插件依赖。</p>
    </td>
    <td width="50%" valign="top">
      <img src="docs/images/zmui-v2-control-center-synergy.png" alt="ZMUI v2.0 原厂零耦合生态联动" width="100%" />
      <p><b>ZMUI v2.0 原厂零耦合生态联动</b><br />独立模式下零框架依赖；接入 <code>ZMUI v2.0</code>（<code>ZM.UI.UIKit</code> 可选扩展层）时可在 <code>ZMUI Control Center</code> 一键注入全套 <code>ZMUIKit</code> 组件映射，支持 <code>Shift+G</code> 分部类强类型事件生成与 <code>Canvas.enabled=false</code> 自动休眠协同。</p>
    </td>
  </tr>
</table>

---

<a id="why-zmuikit"></a>

## 💡 为什么选择 ZMUIKit？

`ZMUIKit` 专注 **高性能 UI 原子组件、全球化文本排版、单 Pass SDF 渲染、商业高频交互与编辑器诊断**，**绝不接管**宿主项目的 UI 窗口架构（可与任意 MVC / MVP / MVVM / ECS 框架或 `ZMUI v2.0` 自由组合）：

| 能力维度 | 原生 UGUI + TMP | 传统散装开源脚本 | **ZMUIKit (`com.zm.uikit`)** |
| :--- | :--- | :--- | :--- |
| **全彩 Emoji 与合规过滤** | 需手工切图/配图集，易出空白方块或吞字，无合规校验 | 多为独立插件或依赖第三方字体/DLL，易踩 `COLRv1` / `OT-SVG` 崩溃坑 | **开箱即用**：内置 ~400 KB Google Noto 全彩 `ZMEmoji_Lite`、自动清洗 `\uFE0F`、SFNT 表头校验拦截 `COLRv1/OT-SVG`，内置敏感地区旗帜区段（`U+1F1E6..U+1F1FF`）合规剔除 |
| **阿语 RTL 与纯外描边** | 不支持阿语连字与 BiDi 混排；TMP 描边会吃字芯且直接改 `font.material` 污染全局 | 多数仅做字符串翻转，连笔处描边内部切割断裂，独立描边导致材质狂克隆 | **出海级排版 + 纯外描边（不吃字芯 · 单/双 Pass 按需可选）**：零 DLL 四态连字 + `Lam-Alef` + BiDi 混排；默认 **`Outer` 极速单 Pass**（正向 `_FaceDilate` 补偿，不吃字芯、严格 1-Pass，覆盖 95% 中英/数字 UI），按需可选 **`OuterTwoPass` 双 Pass 分层**专克阿语连笔/重叠字切割；材质哈希池同参合批、中文 Fallback 子网格同步且拦截误改默认共享材质 |
| **圆角 / 描边 / 置灰合批** | 依赖海量 9-Slice 切图或 `Mask`（触发 Stencil 断合批），每改材质即断批 | 常用 `Material` 实例化传参，50 个不同圆角卡片产生 50 个 DrawCall | **4 顶点 1-DrawCall SDF**：四角独立圆角 / 正圆 / 胶囊 / 矢量描边 / 边缘抗锯齿羽化 / 置灰 / 水平垂直镜像全部编码进 `TexCoord1~3`，50+ 异构控件共享唯一材质 **1 UI Batch** |
| **聊天文本内嵌真按钮** | 仅支持纯文本点击区域，无法在富文本换行流中精准混排交互按钮 | 需手动拆分多段文本拼接 LayoutGroup，换行错位且频繁销毁重建 | **原生 `<zmbtn>` 内嵌引擎**：支持图文胶囊 / 纯表情图标弹跳 / 独立飞书 & Discord 风表情回应点赞三态，自动随富文本换行精准定位并池化复用 |
| **热路径 GC 与常驻开销** | 刷数值/倒计时频繁 `string.Format` 产 GC；`ScrollRect` 复用需手写；大量脚本挂 `Update()` | 常见组件各自带 `Update()`，空界面依然存在大量脚本 Tick 与隐性分配 | **全系 0 常驻 `Update()`**：统一按需托管至单实例 `ZMUITickManager`（空闲 `enabled = false` 零空转）；数字/倒计时/大数/`RollNumberTo` 直连 `SetCharArray` 全程 **0-GC** |
| **动态浮层与动静隔离** | 下拉框/气泡/飘字常挂主 Canvas，一动就触发整屏根 Canvas 网格重建 | 缺少统一隔离机制，点击空白关闭常伴随全屏半透明图产生高 Overdraw | **独立 `Sub-Canvas` 隔离**：`ZMDropdown` / `ZMTooltip` / `ZMToast` / 热区层自动托管独立 `Sub-Canvas`（自动保活 `TexCoord1~3`）+ **0-Overdraw** `ZMEmptyRaycast` 遮罩 |
| **编辑器体验与建造成本** | Inspector 零散英文属性；创建复杂控件需手工拼装层级与设置 `raycastTarget` | 多为默认面板或依赖 Odin 等付费插件，存量项目迁移成本高 | **22 项右键一键成品创建**（`GameObject -> ZMUIKit`）+ 纯原生全中文方案 A 卡片 Inspector + 25 枚 64×64 图标 + Prefab Stage SDF 实时预览守护 + 无损 YAML 存量迁移向导 |
| **依赖与热更兼容性** | 原生兼容但缺少生态桥接与资源句柄托管 | 常绑定特定 Tween / 资源框架或缺少 `SubsystemRegistration` 重置 | **0 第三方 DLL**：纯 C# + HLSL，全静态缓存适配 No-Domain-Reload，内置 `HybridCLR` / IL2CPP 全量 `link.xml` 防裁剪，原厂零耦合联动 `ZMUI v2.0` |

---

<a id="components"></a>

## 🧩 全功能全景介绍（21 大核心与商业组件）

### 一、核心与表单交互组件（11 项）

| # | 组件 | 核心能力与子特性详解 |
| :-: | :--- | :--- |
| 1 | **`ZMText`** | • **纯外描边（不吃字芯 · 单/双 Pass 按需可选）**：内置清晰可控的 **4 档描边体系**——默认 **`Outer`（单 Pass · 不吃字芯）** 基于原生单 Pass SDF + 正向 `_FaceDilate` 自动补偿，不吃字芯、严格保持 `1 Pass` 零额外渲染开销，覆盖 95% 的中文/英文/数字场景；按需可选 **`OuterTwoPass`（双 Pass · 连笔防切割）** 采用“底描边 + 顶字芯”分层渲染，专为阿拉伯语连笔与紧凑重叠艺术标题解决单 Pass 邻字切割字芯的物理限制；同时提供 `Center` / `Inner` 单 Pass 档位，单/双 Pass 完全由开发者自主选择；<br />• **独立阴影与零污染材质池**：`ZMMaterialPool` 按参数与描边模式哈希自动池化合批，**中文 Fallback 子网格自动同步材质**，并内置**底部默认共享材质误改自动拦截保护**；<br />• **开箱合规全彩 Emoji**：内置 `ZMEmoji_Lite` 零配置显彩、自动清洗 `\uFE0F` 变体选择符、敏感地区旗帜区段（`U+1F1E6..U+1F1FF`）合规过滤；<br />• **无缝阿语 RTL 与 BiDi**：纯 C# 上下文四态连字 + `Lam-Alef` 合字 + 英文/数字/富文本标签 BiDi 双向保护；<br />• **`<zmbtn>` 聊天内嵌真按钮**：富文本流内声明交互按钮，随换行自动排版与对象池复用；<br />• **真机 `0-GC` 动态数值**：`SetCountdown` 倒计时、`SetAbbreviated` 大数缩写、`RollNumberTo` 战力/金币滚动跳字；<br />• **`0-Update` 富文本打字机**：`PlayTypewriter` 逐字显现（富文本标签安全、空闲 0 开销）；<br />• **样式预设、渐变 LUT 与多语言**：`ZMTextStylePreset` 统一样式资产（含四档描边预设与全局一键刷新）、`1×32` 渐变 LUT 贴图、**多语言 Key 自动绑定**。 |
| 2 | **`ZMButton`** | • **细腻交互反馈**：按下放大 `1.1x` 平滑回弹（零 `Update` 按需驱动）；<br />• **全场景手势与防误触**：全局/单按钮防连点 CD 冷却、长按触发与加速连发、双击触发、**DPI 滑动防误触自动取消**；<br />• **父级滚动框拖拽透传**：自动向父级 `ScrollRect` / `ZMLoopScrollView` 透传拖拽，彻底告别列表内按钮卡死滑动；<br />• **解耦音效与四向热区**：支持解耦音效 Key（对接 `IUIAudioPlayer`）与 Unity 原生四向 `Raycast Padding` 无损扩缩点击区。 |
| 3 | **`ZMEmojiButton`** | • **“一鱼三吃”全能表情交互组件**：<br />  1. 聊天行内 `<zmbtn>` 图文胶囊按钮；<br />  2. 行内纯表情图标弹跳按钮（`mode="icon"`）；<br />  3. 独立挂载的飞书 / Discord 风 `[👍 12]` 表情回应点赞胶囊（支持激活态切换与实时计数）。 |
| 4 | **`ZMImage`** | • **单 Pass 4 顶点 SDF 矢量渲染**：四角独立圆角 / 正圆 / 胶囊、SDF 矢量内描边、**边缘抗锯齿羽化**、一键置灰、**水平/垂直镜像对称拼图**（半图拼整框省显存）；<br />• **极致合批**：全部参数写入顶点 `TexCoord1~3`，50 个不同圆角/描边/置灰参数的异构控件严格 **`1 DrawCall`** 合批。 |
| 5 | **`ZMRawImage`** | • 面向动态贴图 / `RenderTexture` / 玩家头像的**单 Pass 4 顶点 SDF 渲染**：同样支持四角独立圆角 / 正圆 / 胶囊、SDF 矢量描边、边缘抗锯齿羽化、一键置灰与水平/垂直镜像，免 `Mask` Stencil 断合批，与 `ZMImage` 共享同套 SDF 顶点管线。 |
| 6 | **`ZMInput`** | • **`StringInfo` 字素族安全限长**：按 Unicode 完整字素计数截断，绝不劈断 Emoji UTF-16 代理对与 ZWJ 多人/肤色组合表情；<br />• **移动端软键盘防遮挡**：自动探测 iOS / Android 软键盘高度（含 **Android `DecorView` 可视区域高度回退**）并平滑上推视口避让。 |
| 7 | **`ZMToggle`** | • **零代码双态视觉自动驱动**：勾选态 / 未选态自动联动显隐节点组、图形变色、文本字色与字号；<br />• **前置拦截与动效**：支持 `CanToggle` 条件拦截（如未解锁状态阻断切换）及 `1.1x` 按压缩放回弹。 |
| 8 | **`ZMTabGroup`** | • **多态页签控制器**：统一管理多组 `ZMToggle` 互斥切换与内容面板显隐联动；<br />• **`OnBeforeSwitch` 前置拦截**：支持未解锁页签拦截并弹出提示；<br />• **平滑滑动指示底条（Sliding Indicator）**：自动追踪目标页签位置与宽度平滑滑移，配合 `1.1x` 按压缩放。 |
| 9 | **`ZMProgressBar`**<br />*(含 `ZMSlider` 模式)* | • **单 Pass SDF 极低进度防挤压**：`1%~5%` 极低进度下圆角绝不挤压变形；<br />• **双层战术缓冲条**：支持**扣血延迟追赶缓冲条**与**增益/回血先行预览条**；<br />• **跨级连续滚动与 `0-GC` 同步**：`PlayCrossLevel` 支持经验条多级连升滚动，联动 `ZMText` 0-GC 数值/百分比实时同步；<br />• **内置 `ZMSlider` 可拖拽模式**：勾选 `滑块拖拽交互` 即刻启用圆角把手 **`1.15x` Q 弹可拖滑条**，支持连续拖拽与**整数档位步进**（配步进音效 Key）。 |
| 10 | **`ZMDropdown`** | • **单 Pass SDF 圆角下拉选择框**：展开面板托管于独立 `Sub-Canvas` 动静分离（不触发根 Canvas 重建）；<br />• **防出屏与高性能复用**：靠近屏幕底部自动向上翻转、全屏 `0 Overdraw` `ZMEmptyRaycast` 空白点击关闭、选项行对象池复用，且完整支持**彩色 Emoji** 选项文本。 |
| 11 | **`ZMEmptyRaycast`** | • **`0` 顶点、`0` Overdraw 透明热区**：重写网格生成直接清空顶点，零像素填充损耗，专用于扩大按钮热区、全屏空白关闭层与弹窗底层射线拦截。 |

---

### 二、商业进阶业务组件（10 项）

| # | 组件 | 核心能力与子特性详解 |
| :-: | :--- | :--- |
| 1 | **`ZMLoopScrollView`** | • **万级多模板混排与无限循环列表/网格**：支持**多模板分桶对象池**（`ItemTemplates` + `ItemTemplateIndexProvider`）、前缀和二分查找 `O(log N)` 不等高、同帧同桶**原地挪坐标移交**（零 `SetActive` 抖动，实测 **`Mono 0.0 B/f`**）；<br />• **零闪烁增量接口**：内置 `AppendItems`（`O(addCount)` 聊天追加，屏幕已有节点 0 回收/0 重绑）、`RefreshItem` 单条精准刷新、`UpdateItemSize` 动态展开/折叠变高与 Grid 固定项宽配置。 |
| 2 | **`ZMTooltip` & `ZMTooltipTrigger`** | • **四向边缘自动翻转悬浮气泡**：贴近上下左右屏幕边界时自动反向翻转防出屏，小箭头精准追踪目标中心点；<br />• **动静隔离与零代码触发**：独立 `Sub-Canvas` 渲染 + `0 Overdraw` 外部点击关闭；挂载 `ZMTooltipTrigger` 即可零代码配置点击/长按/悬停触发。 |
| 3 | **`ZMToast`** | • **一行 `ZMToast.Show` 飘字队列**：内置 `0-GC` 对象池与队列调度；<br />• **防刷屏智能合并**：连续触发相同文案自动 Q 弹缩放合并为 **`×2 / ×3`** 角标，告别刷屏堆叠；<br />• **隔离与零空转**：独立 `Sub-Canvas` 静止防标脏，无飘字时空闲 **`0 CPU`** 自动休眠。 |
| 4 | **`ZMPolygonImage`** | • **`0` 贴图、严格 `1 DrawCall` 多维属性雷达图**：支持 **`3~12` 维**自由配置；<br />• 单网格一体合成**多层蛛网刻度底格 + 径向顶点渐变填充 + 矢量轮廓描边**，支持属性切换时的**平滑形变动画**（`SetValues` 按需驱动）。 |
| 5 | **`ZMRichTextLink` & `ZMMarquee`** | • **`ZMRichTextLink`**：精准解析并响应 TMP 富文本 `<link="id">...</link>` 点击回调；<br />• **`ZMMarquee`**：智能超框滚动跑马灯，文本未超框时自动 **`0 CPU` 休眠**，超框自动无缝循环滚屏，原生支持 **RTL 反向滚动**。 |
| 6 | **`ZMGuideMask`** | • **单 Pass 4 顶点 SDF 聚光灯新手引导挖洞遮罩**：支持圆形与圆角矩形软边羽化挖洞（`1 DrawCall`）；<br />• **精准点击穿透与平滑聚焦**：实现 `ICanvasRaycastFilter` 仅挖洞区域精准放行点击，其余区域拦截；`FocusOn` 按需驱动平滑聚焦动画。 |
| 7 | **`ZMRedDot` & `ZMRedDotTree`** | • **`0-GC` 前缀树（Trie）红点系统**：按路径（如 `Main/Bag/Equip`）自动向上冒泡汇总计数，复杂度 `O(depth)`；<br />• 视图端 `ZMRedDot` 支持**纯红点模式（`DotOnly`）**、**`99+` 数字角标模式（`Number`）**与 `New` 角标模式。 |
| 8 | **`ZMEmojiPicker`** | • **开箱即用全彩 Emoji 表情选择面板**：自动对接内置 `ZMEmoji_Lite` 或扩展图集，网格分页/平铺展示，点击即回调对应 Emoji 字符串接入 `ZMInput` 或聊天系统。 |
| 9 | **`ZMSafeArea`** | • **纯事件驱动（`0 Update`）全机型安全区适配**：监听屏幕尺寸与朝向变化，自动适配 iOS/Android 刘海屏、灵动岛、底部横条与折叠屏（同时兼容 `UICamera`）；<br />• **PC 超宽屏居中约束**：支持 `MaxAspectRatio`（如 `21:9` / `32:9` 超宽屏限制主 HUD 为 `16:9` 居中显示）；<br />• **父链防重复二次缩进**：嵌套子界面挂 `ZMSafeArea` 时自动检测已适配父节点，绝不重复收缩。 |
| 10 | **`ZMNavigationGroup`** | • **手柄 / 键盘跨端焦点守护**：维护窗口级焦点栈，自动防焦点丢失（失去选中时一键回落）；<br />• **记忆与循环导航**：自动**记忆上次焦点**对象并支持**首尾循环导航**，与列表自动滚动联动。 |

---

<a id="ai-native"></a>

## 🤖 AI 原生工程体系（AI-Native UI Workflow）

`ZMUIKit` 原生面向 AI 编程代理（Claude Code、Codex、Cursor、Antigravity 等）设计，提供从**上下文索引 -> 技能包一键部署 -> 确定性工厂拼装 -> 无头质检 -> GPU 离屏看图自验**的完整闭环：

| 能力模块 | 入口与载体 | 解决的核心痛点 |
| :--- | :--- | :--- |
| **LLM 标准索引** | [`llms.txt`](llms.txt) · [`llms-full.txt`](llms-full.txt) · [`AI-Integration-Spec.md`](Packages/com.zm.uikit/Documentation~/AI-Integration-Spec.md) | 零幻觉提供全量精确 API、`[SerializeField]` 私有字段名、10 条性能红线与 JSON Blueprint Schema v1.0 |
| **跨平台 `zmuikit` Agent Skill & 自动无损同步** | [`Packages/com.zm.uikit/Skills~/zmuikit/SKILL.md`](Packages/com.zm.uikit/Skills~/zmuikit/SKILL.md) + **`ZM -> ZMUIKit -> 控制中心 (Control Center) -> 迁移与 AI 技能`** | 渐进式披露技能包（含 8 大商业配方与 `ZMUI 2.0` SOP）；UPM 导入 / 升级打开 Unity 即通过 `[InitializeOnLoadMethod]` 按 `.zm-skill-stamp` SHA-256 指纹**自动无损热同步**至 `.agents/skills/zmuikit/`、`.claude/skills/zmuikit/` 与 `AGENTS.md` 受管区块（`< 0.2ms` 零写入短路、缺文件自愈、绝不覆盖宿主自有规则；只读 CI 可设 `ZM_DISABLE_AUTO_SKILL_INSTALL=1`，亦可随时在控制中心或 `Project Settings -> ZMUIKit` 管理与无损移除） |
| **零反射成品工厂 `ZMUIFactory`** | `ZM.UIKit.Components.ZMUIFactory`（22 个公开工厂方法 + `EnsureCanvas`） | 一行 C# 构建全部成品控件，自动补齐 `TexCoord1~3`、规范字体与防呆 `raycastTarget = false`，彻底杜绝 AI 手搓裸 `.prefab` YAML |
| **无头 CLI 闭环 `ZMUIKitAgentCLI`** | `CompileBlueprint` · `AuditAsset` · `RenderPreview`（`ZM.UIKit.Editor.AI`） | Unity `-batchmode` 一键将 JSON 蓝图编成 `.prefab` -> 联合 `ZMUIPrefabLinter` & `ZMCanvasBatchAnalyzer` 输出 JSON 体检报告 -> 离屏 GPU 导出高清 PNG 供多模态 AI 视觉自检 |

---

<a id="microkernel-spi"></a>

## ⚙️ 微内核、协同作用域与四大可插拔 SPI 接口

### 1. 微内核底座（L3）
- **`ZMUITickManager`**：全局唯一按需 Tick 调度器（Swap-back `O(1)` 增删），所有动画/打字机/长按/滚屏/跳字按需注册，**无活跃任务时自动设置 `enabled = false` 实现真正零空转**。
- **`ZMMaterialPool`**：统一管理 SDF 图形材质与 `ZMText` 四档独立描边（默认 1-Pass 纯外描边 / 按需 2-Pass 连笔防切割外描边 / 1-Pass 居中与内描边）及阴影材质的哈希池化复用与引用计数回收，从源头杜绝材质泄漏与兄弟文本串色。
- **`ZMVertexPool`**：`OnPopulateMesh` 专用 `List<UIVertex>` 对象池，保障 `ZMImage` / `ZMRawImage` / `ZMPolygonImage` / `ZMGuideMask` 网格重建 `0 B` GC。
- **`ZMVertexChannelPacker` & `ZMPrefabStageCanvasGuard`**：将 SDF 参数紧凑打包至 `TexCoord1~3` 顶点通道，并自动为 Canvas 补齐 `AdditionalShaderChannels`；编辑器中**双击预制体进入 Prefab Stage 时自动开启预览 Canvas 的 `TexCoord1 | TexCoord2 | TexCoord3`**，圆角与描边所见即所得且不标脏无关资产。
- **`ZMZeroGcFormatter`**：复用静态/实例 `char[]` 缓冲格式化整数、浮点、倒计时（`HH:MM:SS` / `MM:SS`）与多语言大数缩写（`K/M/B`、`万/亿`），直写 TMP `SetCharArray` 全程 `0 B` 分配。

### 2. 窗口协同作用域（Synergy Scopes）
- **`ZMWindowVisibilityScope`（`IZMWindowVisibilityObserver`）**：面向窗口伪隐藏（`Canvas.enabled = false` / `SmartShowHide` 全屏遮挡）的一键休眠机制，自动暂停窗口内全部打字机、滚动跳字、跑马灯、长按与惯性滚动 Tick；**支持运行时动态 `AddComponent` 后挂自动零 GC 补扫子节点观察者**。
- **`ZMWindowAssetScope`（`IZMWindowAssetScope`）**：窗口级 `UIAssetHandle` 资源句柄作用域，在窗口销毁或对象池回收时自动批量释放动态加载的 Sprite / Texture / Font 句柄，防止热更包引用计数泄漏。

### 3. 四大可插拔 SPI 接口（`ZMUIKitServices`）
所有外部系统依赖通过 `ZMUIKitServices` 解耦，**全部内置零依赖默认实现**，且全静态状态均标注 `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` 完整支持 **No Domain Reload**：

| SPI 接口 | 内置默认实现 | 职责与可扩展对接 |
| :--- | :--- | :--- |
| **`IUIAssetProvider`** | `DefaultResourcesAssetProvider` | 异步/同步加载与 `UIAssetHandle` 句柄释放（内置可选 **`ZM.UIKit.UniTask`** 扩展；`Samples~` 提供 Addressables / YooAsset / ZMAsset 模板） |
| **`IUIAudioPlayer`** | `DefaultAudioPlayer` | 解耦按钮点击、滑条步进、弹窗提示音效 Key 播放（可无缝对接 Wwise / FMOD / 项目音频管理器） |
| **`IUILocalizationBridge`** | `DefaultDictionaryLocalizationBridge` | 驱动 `ZMText` 多语言 Key 自动绑定、运行时语言切换广播与 RTL 语言识别（可对接 Unity Localization / Luban / 自研表） |
| **`IUITweenDriver`** | `DefaultCurveTweenDriver` | 托管按压缩放、滑块平移、飘字入出场缓动（可按需替换为 DOTween / LitMotion） |

---

<a id="editor-tools"></a>

## 🛠 全中文卡片化编辑器工作流、9 大研发/性能工具与 `ZMUI v2.0` 原生协同

| # | 工具 / 工作流入口 | 核心能力说明 |
| :-: | :--- | :--- |
| 1 | **方案 A 全中文模块化卡片 Inspector + 25 枚图标** | 纯原生 `ZMEditorGUI`（零 Odin 依赖）覆盖全部组件与 Settings：采用 **“上原生、下卡片”** 结构，提供左侧 3px 状态色条、标题栏实时参数摘要胶囊、未启用项单行收折、`ZMImage` 的 **`2×2` 空间圆角矩阵**，并已永久绑定 **25 枚专属 64×64 彩色组件图标**。 |
| 2 | **`GameObject -> ZMUIKit/...`（22 项右键成品菜单）** | Hierarchy 右键 **22 项一键成品创建菜单**（覆盖全部核心与商业组件），自动补齐 `1920×1080` Canvas、`EventSystem`、`TexCoord1~3` 通道与默认字体，**出厂默认关闭纯展示节点 `raycastTarget`**，支持一步 `Undo`。 |
| 3 | **一站式 `ZM -> ZMUIKit -> 控制中心 (Control Center)` & 全局实时点击热区** | 顶部菜单极致精简为两大入口：**`ZM -> ZMUIKit -> 控制中心 (Control Center)`**（纯原生 UI Toolkit 科技蓝商业工作台，五大左侧页签同源管理交互与热区、全球化与混排、性能与规范巡检、资产烘焙中心、迁移与 AI 技能，内置 `AGENTS.md` 受管区块 + `.agents/skills` + `.claude/skills` 自动无损同步，与 `Project Settings -> ZMUIKit` 双向互通）与 **`ZM -> ZMUIKit -> 全局显示实时点击热区`**（兼支持真机 GM 单行代码 **`ZMUIKitSettings.ShowRaycastHitboxes = true`**）；独立 Sub-Canvas 1-DrawCall 翠绿线框实时标注含 `Raycast Padding` 的真实热区与冗余射线，关闭后 `0 组件 / 0 DrawCall / 0 GC`。 |
| 4 | **控制中心 · `性能与规范巡检 (UI Profiler)` & 构建前自动审计** | 一站式 UI 性能抓鬼仪与质检中心（内嵌于控制中心，支持一键弹出独立窗）：<br />• **GPU Overdraw 热力图预览**；<br />• **UGUI 深度模拟精准合批分析**（直指断合批元凶）；<br />• **Raycast 冗余射线审计与一键清理**；<br />• **`ZMUIPrefabLinter` 美术规范一键巡检与批量修复**（查杀非标准缩放、Z 轴偏移、未绑定规范字体、贴图内存隐患）；<br />• **构建前自动审计**（构建时自动触发，亦可在巡检页签内一键手动导出 `Logs/ZMUIKit-BuildAudit.json` 检查动态字体与 Emoji 合规）。 |
| 5 | **控制中心 · `资产烘焙中心 -> 字体资产烘焙 (Font Asset Baker)`** | 内置 **4 大商用预设 SDF 字体烘焙**（中文动态字库 / 阿语静态无缝连笔 / 拉丁数字高清静态 / 工程扫描静态），自动持久化材质与图集子资产、净化默认材质，并提供**一键批量替换场景与预制体旧字体**工具（兼支持右键 `Assets -> Create -> ZMUIKit -> Commercial TMP Font Asset`）。 |
| 6 | **控制中心 · `资产烘焙中心 -> 表情图集构建器 (Emoji Atlas Builder)`** | 一键打包自研 / 全量彩色 Emoji 图集，内置 **SFNT 表头预检拦截 `COLRv1 / OT-SVG`** 防止 Unity 崩溃，并自动执行**敏感地区旗帜区段（`U+1F1E6..U+1F1FF`）合规剔除**。 |
| 7 | **控制中心 · `资产烘焙中心 -> 文字渐变 LUT 烘焙 (Text Gradient LUT Baker)`** | 零代码可视化编辑多色停靠点，一键烘焙 **`1×32` 文本渐变 LUT 贴图**与 TMP 材质预设供 `ZMText` 流光与立体字使用。 |
| 8 | **控制中心 · `迁移与 AI 技能 -> 无损迁移向导 (Migration Wizard)`** | 存量工程一键无损升级向导：提供 Dry-Run 变更预览，直接原地替换 Prefab / Scene YAML 中的 **`m_Script` GUID**（原生 `TextMeshProUGUI / Image / RawImage / Button / TMP_InputField / Toggle / Dropdown` -> `ZM*`），**100% 保留原有 `fileID`、外部脚本引用与 `onClick` 持久化事件**。 |
| 9 | **`ZMUI v2.0` 原生协同 & 右键前缀规范化** | • 右键 **`GameObject -> ZMUIKit -> Add [ZM] Bind Prefix`** 批量规范节点前缀，零 `transform.Find` 强类型绑定脚本一键生成；<br />• 与 **`ZMUI v2.0`** 深度零耦合联动：提供 **`ZM.UI.UIKit` 可选扩展层**，在 **`ZMUI Control Center`**（原生内嵌 `ZMUIBindHelperWindow`）一键注入全套组件映射，按 **`Shift+G`** 自动生成分部类强类型字段与事件绑定，并在 **`Canvas.enabled = false` 全屏遮挡伪隐藏**时自动驱动 `ZMWindowVisibilityScope` 全组件休眠。 |

> **热更与裁剪友好**：包内自带完整 [`Packages/com.zm.uikit/Runtime/link.xml`](Packages/com.zm.uikit/Runtime/link.xml)，针对 **IL2CPP** 与 **HybridCLR** 全量防裁剪保护。

---

<a id="benchmarks"></a>

## 📊 实测性能基准（Unity 2022.3 · Metal GPU · PlayMode Profiler）

> 以下指标来自项目内置自动化 EditMode + PlayMode 红线回归测试（69+ 用例全绿）与 Unity 2022.3 LTS（Apple Silicon Metal）PlayMode Profiler 实机采集：

| 压测场景 / 架构红线 | 实测指标 | 实现机制与技术保障 |
| :--- | :--- | :--- |
| **全场景空闲状态（含全部商业组件）** | **`0 Tick / 0 B/f`** | 全系组件 **0 常驻 `MonoBehaviour.Update()`**，统一按需向单实例 `ZMUITickManager` 注册，动画结束或窗口伪隐藏即自动注销休眠（`enabled = false`） |
| **50 个异构 `ZMImage`（不同圆角 / 描边 / 置灰）** | **`1 UI Batch / 1 SetPass`** | 全部 SDF 几何与滤镜参数写入 `TexCoord1~3` 顶点通道，`ZMMaterialPool` 跨控件共享唯一材质，绝不 `new Material` 断批 |
| **`ZMLoopScrollView` 10,000+ 不等高多模板高速滚动** | **`Mono 0.0 B/f (0.017 ms/f)`** | 前缀和二分查找 `O(log N)` + 同帧同模板分桶原地挪坐标无缝移交（`0` 次 `SetActive` / `OnEnable` 抖动），`AppendItems` `O(addCount)` 增量追加零闪烁 |
| **`ZMText` 实例内存与全局事件开销** | **净实例开销 `-81.8%` · `0` 全局广播监听** | 内部容器与 `<zmbtn>` 对象池按需懒加载，共享可重入静态草稿缓冲；纯文本绝不订阅 `TMPro_EventManager.TEXT_CHANGED_EVENT` |
| **高频刷数字 / 倒计时 / 大数缩写 / `RollNumberTo`** | **`0 B` GC Alloc** | `ZMZeroGcFormatter` 复写 `char[]` 缓冲直写 TMP `SetCharArray`，跳字自带脏值与缩写输出防重入守卫 |
| **`ZMImage` / `ZMPolygonImage` 动态网格重建** | **`0 B` GC Alloc** | `OnPopulateMesh` 全程通过 `ZMVertexPool` 借还 `List<UIVertex>`，多维雷达图底网 + 渐变面 + 轮廓线单网格合入 `1 DrawCall` |
| **`ZMDropdown` / `ZMTooltip` / `ZMToast` / 热区浮层** | **`0` 次根 Canvas 网格重建** | 动态浮层自动挂载独立隔离 `Sub-Canvas`（显式保活 `TexCoord1~3`）+ `0-Overdraw` `ZMEmptyRaycast` 背景关闭层 |
| **Emoji / 阿语预处理热路径（纯 CJK 文本）** | **O(1) 256-bit 位图快速跳过** | BMP 页位图极速裁剪无 Emoji 的常规中日韩文本，`ZMText` `<` 字符剪枝跳过无标签文本解析 |

---

<a id="quick-start"></a>

## 🚀 快速安装与 30 秒上手

### 一、安装方式

#### 方式 1：Unity Package Manager — 超短纯净 `#upm` 分支（首推，体积极小）
打开 Unity：`Window` -> `Package Manager` -> 左上角 `+` -> `Add package from git URL...`，输入：

```text
https://github.com/ZMteacher/ZMUIKit-Unity.git#upm
```

> - 由 GitHub Actions 自动同步的纯净 `upm` 分支（根目录直接为 `package.json`，**彻底剥离 `Assets/ZMUIKitDemo`、`ProjectSettings`、`Builds` 与文档截图，体积最小、拉取最快、0 第三方 DLL**）；
> - 备选子路径写法（直接追踪 `main` 分支）：`https://github.com/ZMteacher/ZMUIKit-Unity.git?path=/Packages/com.zm.uikit`；
> - 导入或升级后会自动将 AI 编程规范无损同步至工程根目录 `AGENTS.md`（受管区块 `<!-- ZMUIKIT-AI-RULES -->`）与 `.agents/skills/zmuikit/`、`.claude/skills/zmuikit/`，可在顶部菜单 **`ZM -> ZMUIKit -> 控制中心 (Control Center) -> 迁移与 AI 技能`** 随时管理、关闭自动同步或无损移除。

#### 方式 2：`Packages/manifest.json` 直接配置（含可选 `ZMUI v2.0` 生态联动）
```json
{
  "dependencies": {
    "com.zm.uikit": "https://github.com/ZMteacher/ZMUIKit-Unity.git#upm",
    "com.zm.ui": "https://github.com/ZMteacher/ZMUI-Unity-Framework.git?path=/Packages/com.zm.ui#2.0"
  }
}
```
> 若仅独立使用 `ZMUIKit`，保留 `"com.zm.uikit"` 一行即可，**零框架绑定**；如需通过 `main` 子路径拉取，也可将地址写为 `https://github.com/ZMteacher/ZMUIKit-Unity.git?path=/Packages/com.zm.uikit`。

#### 方式 3：本地 Package Manager（克隆本仓库或子模块开发）
1. 克隆仓库到本地后，打开 `Window` -> `Package Manager` -> `+` -> `Add package from disk...`；
2. 选择本仓库下的 `Packages/com.zm.uikit/package.json` 即可秒级挂载。

#### 一键导入并体验完整 3-Tab 全功能交互 Demo（第三方工程开箱零报错）
无需克隆宿主仓库，也**无需预先导入 `TMP Essential Resources`**，在任意第三方 Unity 工程安装 `ZMUIKit` 后即可通过以下**两种方式**一键导入完整 3-Tab（核心底座 v1.0 / 商业进阶 v2.0 / 全球扩展 v3.0，含全部 22+ 商业组件交互）示例工程：
1. **Package Manager 导入**：打开 `Window -> Package Manager -> ZMUIKit -> Samples -> 01 - Full 3-Tab Interactive Demo -> Import`，导入后双击打开 `Assets/Samples/ZMUIKit/<version>/01 - Full 3-Tab Interactive Demo/ZMUIKitShowcaseDemo.unity` 并按 **`▶ Play`**；
2. **控制中心一键导入与直开（推荐）**：打开顶部菜单 **`ZM -> ZMUIKit -> 控制中心 (Control Center) -> 迁移与 AI 技能`**，在顶部 **「官方交互式示例 Demo (UPM Samples)」** 卡片中点击 **`一键导入完整 Demo`**，再点击 **`打开 Demo 场景`** 即可直接运行体验（在 `ZMUIKit-Unity` 自身开发仓中也会自动识别 `Assets/ZMUIKitDemo/ZMUIKitDemo.unity` 支持一键直开）。

---

### 二、30 秒代码速查

#### 1. 零代码一键拼装成品控件（Hierarchy 右键）
在 Hierarchy 面板右键 -> **`ZMUIKit/`**，22 项开箱成品（`ZMText`、`ZMImage`、`ZMRawImage`、`ZMButton`、`ZMEmojiButton`、`ZMInput`、`ZMToggle`、`ZMDropdown`、`ZMSlider`、`ZMProgressBar`、`ZMEmptyRaycast`、`ZMTabGroup`、`ZMLoopScrollView`、`ZMMarquee`、`ZMPolygonImage`、`ZMEmojiPicker`、`ZMGuideMask`、`ZMRedDot`、`ZMSafeArea`、`ZMTooltip`、`ZMToast`、`ZMNavigationGroup`）一键生成，也可在 C# 中直接调用 `ZMUIFactory.Create*()`，自动配齐 `TexCoord1~3` 通道、字体与防呆 `raycastTarget`。

#### 2. `ZMText` 0-GC 动态数值、倒计时、`RollNumberTo` 跳字与富文本打字机
```csharp
using ZM.UIKit;

// 全程复用 char[] 缓冲直写 TMP SetCharArray，0 B GC，0 常驻 Update
countdownText.SetCountdown(7199, ZMTimeFormat.HHMMSS);                   // "01:59:59"
goldText.SetAbbreviated(1250000, ZMAbbrevLocale.ChineseSimplified, 1);   // "125万"
goldText.RollNumberTo(2500000, duration: 0.55f, abbreviated: true);      // Cubic Ease-Out 0-GC 滚动飙升
storyText.PlayTypewriter(charsPerSecond: 36f, onComplete: () => { });    // 0-Update 富文本安全打字机
```

#### 3. 聊天流 `<zmbtn>` 内嵌真按钮（自动换行 + 对象池复用）
```csharp
// 在富文本中直接声明内嵌胶囊按钮或纯图标弹跳按钮
chatText.EnableInlineButtons = true;
chatText.text = "【战神阿飞】：炼狱副本三缺一！<zmbtn id=\"team:88\" emoji=\"🚀\" style=\"primary\">立即加入</zmbtn>\n"
              + "【财神小七】：发了个大红包 <zmbtn id=\"red:99\" emoji=\"🧧\" style=\"danger\">抢红包</zmbtn> 点礼盒拆奖 <zmbtn id=\"gift:01\" emoji=\"🎁\" mode=\"icon\"/>";

chatText.OnInlineButtonClicked.AddListener((buttonId, btn) =>
{
    ZMToast.Show($"触发内嵌按钮：{buttonId}", ZMToastTone.Success);
});
```

#### 4. `ZMToast` 防刷屏合并飘字、`ZMTooltip` 气泡与真机热区一键开关
```csharp
// 独立 Sub-Canvas 隔离，连续相同文案自动 0-GC 合并为 "背包已满 ×2 / ×3"
ZMToast.Show("背包已满，请先清理装备", ZMToastTone.Warning);

// 靠近屏幕边缘自动反向翻转并精准对准目标箭头，点击空白 0-Overdraw 关闭
ZMTooltip.Show(equipSlotRect, "破界星辰冠冕 · 传说", "暴击率 +18% · 攻击力 +420 ✨", ZMTooltipPlacement.Right);

// 真机 GM 面板一行开启 / 关闭全局 1-DrawCall 四向点击热区可视化
ZMUIKitSettings.ShowRaycastHitboxes = true;
```

<a id="zmui-v2-synergy"></a>

#### 5. `ZMUI v2.0` 原厂零耦合联动
- 在 **`ZMUI -> Control Center`** 点击 **`+ 一键注入 ZMUIKit 映射`**（配合可选 **`ZM.UI.UIKit`** 扩展层及 Hierarchy 右键 **`GameObject -> ZMUIKit -> Add [ZM] Bind Prefix`** 规范 `[ZMButton]` / `[ZMText]` / `[ZMDropdown]` 节点前缀；`ZMUI` UPM 地址：`https://github.com/ZMteacher/ZMUI-Unity-Framework.git?path=/Packages/com.zm.ui#2.0`），按 **`Shift+G`** 即可自动生成零 `transform.Find`、零反射的强类型分部类与事件绑定：
```csharp
using ZM.UIKit.SPI;

// 由 ZMUI v2.0 + ZMUIKit 映射表自动生成的强类型分部类事件签名示例：
// [ZMButton]Confirm      -> public ZMButton ConfirmZMButton      + OnConfirmButtonClick()
// [ZMTabGroup]Category   -> public ZMTabGroup CategoryZMTabGroup + OnCategoryTabChanged(int index)
// [ZMDropdown]Quality    -> public ZMDropdown QualityZMDropdown  + OnQualityDropdownChanged(int index)

// 全屏遮挡伪隐藏（Canvas.enabled = false / SmartShowHide）时一行暂停全部子组件 Tick：
windowVisibilityScope.NotifyVisibilityChanged(false, ZMVisibilityReason.SmartHideByFullscreenCover);
```

---

## 📦 五大可选 UPM `Samples~/` 扩展包

在 Unity Package Manager 选中 `ZMUIKit` 后的 **Samples** 页签按需一键导入：

| 扩展包 | 路径 | 包含内容 |
| :--- | :--- | :--- |
| **`01 - Full 3-Tab Interactive Demo`** | `Samples~/01-ShowcaseDemo` | 完整自包含 3-Tab 全功能交互演示场景（22+ 商业组件、软键盘避让、刘海屏抠洞、Emoji 选择器、万级循环列表与阿语混排，无需 TMP Essentials 开箱运行） |
| **`02 - Full Emoji Expansion Pack (3700+)`** | `Samples~/02-FullEmojiPack` | 全量 Unicode `COLRv0 / CBDT` 彩色 Emoji 热更异步注入模板 + SFNT 表头校验器 |
| **`03 - Arabic RTL & Globalization Demo`** | `Samples~/03-ArabicRTL-Demo` | 阿拉伯语 / 中文 / 英文运行时动态切换、字体热切换与 BiDi 混排实战示例 |
| **`04 - ZMUI & ZMAsset Synergy Bridge`** | `Samples~/04-ZMUI-ZMAsset-Bridge` | `ZMUI` 自动化窗口代码生成规则模板、`SmartShowHide` 可见性/资产作用域与 `ZMAssetProvider` |
| **`05 - Third-Party SPI Adapters`** | `Samples~/05-ThirdParty-Adapters` | 条件编译宏保护的 `Addressables`、`YooAsset`、`Unity Localization`、`DOTween`、`LitMotion`、`Wwise`、`FMOD` 开箱适配器 |

---

## 📚 文档导航

- **全量精确 API 与 `[SerializeField]` 字典**：[Packages/com.zm.uikit/Documentation~/API-Reference.md](Packages/com.zm.uikit/Documentation~/API-Reference.md)
- **商业项目使用规范与性能红线手册**：[Packages/com.zm.uikit/Documentation~/Best-Practices.md](Packages/com.zm.uikit/Documentation~/Best-Practices.md)
- **AI 对接协议与 JSON Blueprint Schema**：[Packages/com.zm.uikit/Documentation~/AI-Integration-Spec.md](Packages/com.zm.uikit/Documentation~/AI-Integration-Spec.md)
- **大模型标准索引（LLMs Index）**：[llms.txt](llms.txt) · [llms-full.txt](llms-full.txt)
- **跨平台 Agent Skill 技能包**：[Packages/com.zm.uikit/Skills~/zmuikit/SKILL.md](Packages/com.zm.uikit/Skills~/zmuikit/SKILL.md)
- **UPM 官方开发者手册**：[Packages/com.zm.uikit/Documentation~/ZMUIKit-Manual.md](Packages/com.zm.uikit/Documentation~/ZMUIKit-Manual.md)
- **完整技术架构与接口设计说明书**：[docs/ZMUIKit-Architecture-v1.0.md](docs/ZMUIKit-Architecture-v1.0.md)
- **交互式 Demo 示例场景**：[Assets/ZMUIKitDemo/ZMUIKitDemo.unity](Assets/ZMUIKitDemo/ZMUIKitDemo.unity)
- **UPM 包内精简 README**：[Packages/com.zm.uikit/README.md](Packages/com.zm.uikit/README.md)
- **版本变更日志**：[CHANGELOG.md](CHANGELOG.md) · [Packages/com.zm.uikit/CHANGELOG.md](Packages/com.zm.uikit/CHANGELOG.md)

---

<a id="license"></a>

## 📜 开源协议与内置资产合规声明

| 资产范围 | 开源协议 | 说明 |
| :--- | :--- | :--- |
| **ZMUIKit 全部源码、Shader 与编辑器工具** | **MIT License** | 商业与个人项目均可免费使用、修改与分发，详见 [LICENSE](LICENSE) 与 [Packages/com.zm.uikit/LICENSE.md](Packages/com.zm.uikit/LICENSE.md) |
| **内置轻量全彩 Emoji 图集** (`Packages/com.zm.uikit/Resources/Emoji/ZMEmoji_Lite.png`) | **Apache License 2.0** | 源自 [Google Noto Emoji](https://github.com/googlefonts/noto-emoji)，已内建敏感地区旗帜区段（`U+1F1E6..U+1F1FF`）合规过滤开关 |
| **Demo 阿拉伯语展示字体** (`ZMUIKitDemo_Arabic_SDF.asset` / 可选示例 `Samples~/01-ShowcaseDemo/Fonts/`) | **SIL OFL-1.1** | 源自 [IBM Plex Sans Arabic](https://github.com/IBM/plex)，完整协议见 [ZMUIKitDemo_Arabic_OFL.txt](Assets/ZMUIKitDemo/Fonts/ZMUIKitDemo_Arabic_OFL.txt)（仅存放于 Demo 工程与按需导入的 `Samples~/`，默认不导入宿主工程） |
