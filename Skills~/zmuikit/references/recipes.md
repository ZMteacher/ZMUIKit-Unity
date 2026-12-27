# ZMUIKit 商业高频 UI 8 大黄金配方（可直接抄用）

## 配方 1：双层追赶血条 + SDF 可拖拽音量滑条

```csharp
using UnityEngine;
using ZM.UIKit.Components;

// 双层扣血追赶血条（极限 3% 残血 SDF 圆角不畸变）
ZMProgressBar hpBar = ZMUIFactory.CreateProgressBar(panel, value: 1000f, maxValue: 1000f);
hpBar.BufferMode = ZMProgressBufferMode.DamageCatchUp;
hpBar.TextFormat = ZMProgressTextFormat.CurrentOverMax;
hpBar.SetValue(650f, instant: false); // 主条速降，黄条延迟追赶

// 跨级经验条连播
expBar.PlayCrossLevel(levelUps: 2, finalNormalized: 0.35f, durationPerLevel: 0.3f, _ => OnLevelUp());

// SDF 可拖拽滑条（零 Slider 换皮开销）
ZMProgressBar volumeSlider = ZMUIFactory.CreateSlider(panel, value: 75f, maxValue: 100f, wholeNumbers: true);
volumeSlider.OnValueChanged.AddListener(norm => AudioListener.volume = norm);
```

## 配方 2：多模板 `<zmbtn>` 世界聊天窗 + `AppendItems` 零闪烁追加

```csharp
using System.Collections.Generic;
using UnityEngine;
using ZM.UIKit.Components;

public sealed class WorldChatView : MonoBehaviour
{
    private struct ItemCache { public ZMText Body; }
    private readonly Dictionary<RectTransform, ItemCache> m_Cache = new Dictionary<RectTransform, ItemCache>(32);
    private readonly List<(int tpl, float height, string text)> m_Messages = new List<(int, float, string)>(256);

    [SerializeField] private ZMLoopScrollView m_Feed;
    [SerializeField] private RectTransform m_SystemTpl;
    [SerializeField] private RectTransform m_PlayerTpl;
    [SerializeField] private ZMInput m_Input;
    [SerializeField] private ZMEmojiPicker m_EmojiPicker;

    private void Start()
    {
        m_Feed.SetItemTemplates(m_SystemTpl, m_PlayerTpl);
        m_Feed.ItemTemplateIndexProvider = idx => m_Messages[idx].tpl;
        m_Feed.ItemSizeProvider = idx => m_Messages[idx].height;
        m_Feed.OnBindItemRect = (idx, rt) =>
        {
            if (!m_Cache.TryGetValue(rt, out ItemCache c))
            {
                c = new ItemCache { Body = rt.GetComponentInChildren<ZMText>(true) };
                c.Body.EnableInlineButtons = true;
                c.Body.OnInlineButtonClicked.AddListener((id, _) => Debug.Log($"Inline btn clicked: {id}"));
                m_Cache[rt] = c;
            }
            c.Body.text = m_Messages[idx].text;
        };

        m_Input.SafeGraphemeLimit = 40;
        m_EmojiPicker.TargetInput = m_Input;
        m_EmojiPicker.Rebuild();
    }

    public void PushIncomingMessage(int tpl, float height, string richText)
    {
        m_Messages.Add((tpl, height, richText));
        // O(1) 增量追加：屏幕已有消息 0 回收、0 重绑、0 SetActive 闪烁，贴近底部自动吸底
        m_Feed.AppendItems(1, scrollToBottomIfNearEnd: true, nearEndThreshold: 36f);
    }
}
```

## 配方 3：滑块页签栏 + 1-DrawCall 六维属性雷达图

```csharp
ZMTabGroup tabGroup = ZMUIFactory.CreateTabGroup(panel, new[] { "狂战士", "疾风游侠", "奥术法师" });
ZMPolygonImage radar = ZMUIFactory.CreatePolygonImage(panel, new[] { 0.95f, 0.72f, 0.60f, 0.88f, 0.90f, 0.65f });

tabGroup.OnBeforeSwitch = (from, to) => to != 2 || IsMageUnlocked(); // 切换前拦截
tabGroup.OnTabChanged.AddListener(idx =>
{
    float[] stats = idx == 0
        ? new[] { 0.95f, 0.72f, 0.60f, 0.88f, 0.90f, 0.65f }
        : new[] { 0.78f, 0.48f, 0.98f, 0.95f, 0.62f, 0.84f };
    radar.SetValues(stats, animated: true, duration: 0.25f);
});
```

## 配方 4：阿语 RTL + Emoji 国际化弹窗（按需 2-Pass 防连笔切割）

```csharp
using TMPro;
using UnityEngine;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;

// 1. 切换语言（可接入 Unity Localization 或自有表）
var loc = new DefaultDictionaryLocalizationBridge();
loc.SetString("welcome_title", "مرحباً بك في ZMUIKit · +12,500 🏆");
ZMUIKitServices.RegisterLocalizationBridge(loc);
loc.SetLanguage("ar", isRightToLeft: true, globalFontScale: 1.0f);

// 2. 阿语连笔标题按需启用 OuterTwoPass（0 连笔切割，且不污染兄弟节点）
ZMText title = ZMUIFactory.CreateText(dialog, fontSize: 32f);
title.EnableArabicRtl = true;
title.alignment = TextAlignmentOptions.MidlineRight;
title.SetOutline(true, new Color(0.04f, 0.07f, 0.14f, 1f), width: 0.22f, mode: ZMTextOutlineMode.OuterTwoPass);
title.SetLocalizationKey("welcome_title");
```

## 配方 5：四向防出屏气泡 + 防刷屏自动合并飘字

```csharp
// 挂载触发器即可点击/长按/悬停弹出四向防出屏 Tooltip
var trigger = itemSlotGo.AddComponent<ZMTooltipTrigger>();
trigger.Title = "传说长剑 ⚔️";
trigger.Body = "<color=#38BDF8>攻击 +420</color>\n附带单 Pass SDF 流光特效";
trigger.PreferredPlacement = ZMTooltipPlacement.Top;

// 全局任意位置一行弹出防刷屏 Toast（相同文案自动合并显示 ×N 并弹跳脉冲）
ZMToast.Show("体力不足，请先补充体力 ⚡", ZMToastTone.Warning, duration: 1.6f);
```

## 配方 6：`ZMDropdown` + `ZMToggle` + `ZMSlider` 系统设置页

```csharp
ZMDropdown quality = ZMUIFactory.CreateDropdown(settingsPanel, new[] { "极高画质", "流畅 120FPS", "省电模式" }, initialIndex: 0);
quality.OnValueChanged.AddListener(idx => QualitySettings.SetQualityLevel(idx));

ZMToggle mute = ZMUIFactory.CreateToggle(settingsPanel, label: "背景音乐静音", isOn: false);
mute.OnValueChanged.AddListener(isMuted => AudioListener.pause = isMuted);
```

## 配方 7：`ZMRedDotTree` 前缀树 0-GC 红点冒泡

```csharp
using ZM.UIKit.SPI;

// UI 节点只需绑定路径，无需手工写汇总逻辑
bagTotalDot.RedDotPath = "Main/Bag";
equipTabDot.RedDotPath = "Main/Bag/Equip";
materialTabDot.RedDotPath = "Main/Bag/Material";

// 业务层只需更新叶子节点，父路径 Main/Bag 与 Main 自动 O(depth) 0-GC 冒泡（超 99 自动 99+）
ZMUIKitServices.RedDots.AddCount("Main/Bag/Equip", 3);
ZMUIKitServices.RedDots.SetCount("Main/Bag/Material", 12);
ZMUIKitServices.RedDots.Clear("Main/Bag"); // 递归清零整棵子树
```

## 配方 8：单 Pass SDF 聚光灯新手引导

```csharp
// 挖洞聚焦目标按钮：洞内点击精确透传给 targetBtn，洞外点击全部拦截
guideMask.FocusOn(
    targetBtn.GetComponent<RectTransform>(),
    padding: new Vector2(14f, 10f),
    cornerRadius: 14f,
    duration: 0.25f,
    shape: ZMGuideShape.RoundedRect);

targetBtn.onClick.AddListener(() => guideMask.HideMask());
```
