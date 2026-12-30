# ZMUIKit 商业项目使用规范与性能红线手册

> 本文档面向商业手游/跨端项目客户端主程、UI 研发与 AI 编程代理，所有条款均以 **`✅ 黄金写法`** 与 **`❌ 严禁反模式`** 明确对照，可直接作为团队 Code Review 与 CI 审计红线。

---

## 一、合批与 `Sub-Canvas` 动静分离军规

### 1.1 单 Pass SDF 跨参合批条件
`ZMImage` / `ZMRawImage` 通过 Canvas 顶点通道 `TexCoord1 | TexCoord2 | TexCoord3` 传输圆角、描边、羽化与置灰参数，50 个不同圆角/描边/置灰卡片可共享唯一材质合批为 **1 UI Batch**，前提是：
1. 所属 Canvas 开启 `AdditionalShaderChannels = TexCoord1 | TexCoord2 | TexCoord3`；
2. 节点 `anchoredPosition3D.z == 0`、`localScale == (1, 1, 1)`；
3. 同屏卡片使用同一图集（或白色纯色无图 SDF），不交错插入不同材质的文本/遮罩。

```csharp
// ✅ 黄金写法：开启通道 + 统一 SDF 材质 + 0-Z
ZMVertexChannelPacker.EnsureCanvasChannels(rootCanvas);
cardBg.ShapeMode = ZMShapeMode.RoundedRect;
cardBg.SetCornerRadii(14f);
cardBg.SetOutline(1.5f, new Color32(63, 87, 125, 255));
cardBg.GrayscaleWeight = isLocked ? 1f : 0f; // 0 Material 克隆，不断批！
```

```csharp
// ❌ 严禁反模式：用 Mask 裁圆角、手写 new Material、或非零 PosZ
var mat = new Material(cardBg.material); // 瞬间断批 + 材质内存泄漏！
cardBg.material = mat;
cardRt.anchoredPosition3D = new Vector3(0, 0, -5f); // 触发 UGUI Depth 断批！
```

### 1.2 图文层级排布与 `Sub-Canvas` 动静分离
- **图文分层**：同一面板下先集中排布所有底板 `ZMImage`，再叠放同字体 `ZMText`，避免“图-文-图-文”重叠交替导致 Depth 递增断批。
- **动静分离**：高频变化浮层（`ZMDropdown` / `ZMTooltip` / `ZMToast` / 实时热区层）已自带独立 `Sub-Canvas`；业务侧高频刷新的战斗飘血/秒表区域也应放在独立 `Sub-Canvas` 内，避免每帧标脏整张主 HUD Canvas。

---

## 二、文本渲染与全球化选型军规

### 2.1 `0-GC` 数值刷新禁拼串
```csharp
// ✅ 黄金写法：0-GC 复写 char[] 直写 TMP SetCharArray
countdownText.SetCountdown(remainSec, ZMTimeFormat.HHMMSS);
goldText.SetAbbreviated(gold, ZMAbbrevLocale.ChineseSimplified, 1);
goldText.RollNumberTo(newGold, duration: 0.4f, abbreviated: true);
```

```csharp
// ❌ 严禁反模式：每帧或高频刷新拼接 string
void Update() {
    countdownText.text = $"{min:D2}:{sec:D2}"; // 每帧分配新 string，触发 GC 毛刺 + 常驻 Update！
}
```

### 2.2 四档描边选型准则：默认 1-Pass `Outer` vs 按需 2-Pass `OuterTwoPass`
| 场景 | 推荐模式 | 原理与成本 |
| --- | --- | --- |
| 95% 中文 / 英文 / 数字 / 按钮标题 | **`ZMTextOutlineMode.Outer`** *(默认)* | 原生单 Pass SDF + 正向 `_FaceDilate` 补偿，**不吃字芯、严格 1-Pass 零额外开销** |
| 阿拉伯语连笔 / 紧凑重叠艺术大字 | **`ZMTextOutlineMode.OuterTwoPass`** *(按需)* | 底 Pass 描边 + 顶 Pass 字芯分层，彻底消除邻字描边切割连笔，仅对目标节点开启 |
| 极细内嵌描边 | `ZMTextOutlineMode.Inner` / `Center` | 单 Pass 内缩/居中描边 |

```csharp
// ✅ 黄金写法：常规中文用 1-Pass Outer，阿语连笔标题按需用 OuterTwoPass
normalLabel.SetOutline(true, Color.black, 0.2f, ZMTextOutlineMode.Outer);
arabicTitle.EnableArabicRtl = true;
arabicTitle.SetOutline(true, Color.black, 0.22f, ZMTextOutlineMode.OuterTwoPass);
```

```csharp
// ❌ 严禁反模式：直接改 font.material 或全屏普通正文无脑开 OuterTwoPass
normalLabel.font.material.SetFloat("_OutlineWidth", 0.2f); // 污染全项目兄弟文本！
```

### 2.3 字体烘焙、Emoji 合规与 `<zmbtn>` 协同
- **4 类商业字体烘焙预设**（`ZM -> ZMUIKit -> 控制中心 (Control Center) -> 资产烘焙中心 -> 字体资产烘焙`）：
  1. 中文动态字库（Dynamic Multi-Atlas，构建前由 `ZMTmpBuildPreprocessor` 自动清洗预览图集）；
  2. 阿语静态连笔字库（Static + `boldSpacing = 0` + 预烘焙 `U+0621..0652` & `U+FE70..FEFC`）；
  3. 拉丁/数字高清静态字库（高采样点用于伤害跳字/战力数字）；
  4. 工程扫描静态字库（只烘焙项目实际用到的汉字，极限压缩包体）。
- **Emoji 合规与防崩**：严禁导入 `COLRv1` 或 `OT-SVG` 彩色字体（`ZMEmojiFontValidator` 会自动拦截），必须使用 `COLRv0` / `CBDT` 或内置 `ZMEmoji_Lite`；面向国内发行渠道默认保持 `m_StripRegionFlags = true` 自动剔除地区旗帜。
- **`<zmbtn>` 与 `<link>` 协同**：纯文字跳转（玩家名/装备名）用 `ZMRichTextLink` + `<link="id">`，需要带底板/表情/点赞计数的真实交互按钮用 `ZMText.EnableInlineButtons = true` + `<zmbtn>`。

---

## 三、射线与四向热区军规

```csharp
// ✅ 黄金写法：纯展示关 raycastTarget；小图标用原生负值 raycastPadding 扩热区；全屏遮罩用 ZMEmptyRaycast
titleText.raycastTarget = false;
decorIcon.raycastTarget = false;
closeBtnBg.raycastPadding = new Vector4(-16f, -16f, -16f, -16f); // 四向外扩 16px，0 额外节点！
```

```csharp
// ❌ 严禁反模式：给所有文本/装饰留 raycastTarget=true，或用 alpha=0 的全屏 Image 挡点击
fullScreenBlockerImage.color = new Color(0, 0, 0, 0); // 依然提交 4 顶点全屏像素 Overdraw！
```

- **真机验收流程**：在测试包 GM 菜单接入 `ZMUIKitSettings.ShowRaycastHitboxes = true;`（1-DrawCall 全局热区层），确认所有可交互按钮呈**翠绿框**、零多余**红框（冗余射线）**，关闭后即刻回归 `0 组件 / 0 DrawCall / 0 GC`。

---

## 四、`ZMLoopScrollView` 万级列表零 GC 军规

```csharp
// ✅ 黄金写法：Dictionary 缓存子视图 + 多模板分桶 + SetCharArray + AppendItems 增量追加
private struct RowView { public ZMText Label; }
private readonly Dictionary<RectTransform, RowView> m_Views = new Dictionary<RectTransform, RowView>(32);
private readonly char[] m_Buf = new char[128];

scroll.SetItemTemplates(systemTpl, chatTpl, noticeTpl);
scroll.ItemTemplateIndexProvider = idx => m_Items[idx].Kind;
scroll.ItemSizeProvider = idx => m_Items[idx].Height;
scroll.OnBindItemRect = (idx, rt) =>
{
    if (!m_Views.TryGetValue(rt, out RowView v))
    {
        v = new RowView { Label = rt.GetComponentInChildren<ZMText>(true) };
        m_Views[rt] = v;
    }
    int len = FormatRowZeroGc(m_Buf, idx);
    v.Label.SetCharArray(m_Buf, 0, len);
};
scroll.SetItemCount(10000);

// 收到聊天新消息：O(addCount) 增量追加，已有可见节点 0 OnDisable/OnEnable 闪烁！
scroll.AppendItems(1, scrollToBottomIfNearEnd: true);
// 单条折叠展开变高：局部重算前缀和并原位平移
scroll.UpdateItemSize(toggledIndex);
```

```csharp
// ❌ 严禁反模式：每次回调 GetComponent + 拼 string + 新消息全量 SetItemCount 重建
scroll.OnBindItem = (idx, go) => {
    go.GetComponentInChildren<ZMText>().text = $"#{idx} {data[idx].Msg}"; // 每次滚动都 Find + 分配 string！
};
scroll.SetItemCount(data.Count, keepPosition: false); // 聊天来一条消息就整屏跳回顶部闪烁！
```

---

## 五、`ZMUI 2.0` 与 `HybridCLR` 协同军规

1. **标准 `[ZM*]` 节点命名**：绑定节点统一使用 `[ZMButton]`, `[ZMText]`, `[ZMImage]`, `[ZMLoopScrollView]`, `[ZMDropdown]`, `[ZMProgressBar]`, `[ZMToggle]`, `[ZMTabGroup]` 等与真实类名一致的前缀。
2. **映射注入与 `Shift+G` 分部类**：先调用 `UIEditorSettings.instance.InjectUIKitMappings()`，再按 `Shift+G` 生成三文件；**严禁手改 `*.Generated.cs`**，业务事件统一实现在 `*.cs` 的 `partial void On*()` 钩子中。
3. **`Canvas.enabled = false` 伪隐藏休眠**：窗口根挂 `ZMWindowVisibilityScope`，当 `ZMUI 2.0` 执行全屏遮挡伪隐藏时，`ZM.UI.UIKit.UIKitVisibilityBridge` 自动挂起子节点全部 Tick，切回前台自动恢复。
4. **资产作用域与 `HybridCLR`**：窗口根挂 `ZMWindowAssetScope` 托管所有 `SetSpriteAsync` / `SetTextureAsync` 句柄；保留 `Packages/com.zm.uikit/Runtime/link.xml` 防止 IL2CPP / HybridCLR 裁剪反射外协接口与值类型泛型。
