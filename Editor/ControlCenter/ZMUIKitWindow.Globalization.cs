using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using ZM.UIKit.Components;
using ZM.UIKit.Core;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Tab 2 (<see cref="ZMUIKitWorkspaceTab.Globalization"/>):
    /// Global RTL &amp; Arabic 3-mode card selector (<see cref="ZMRtlArabicGlobalPolicy"/>),
    /// component rich-mixing baseline rules, and lightweight open-scene statistics.
    /// </summary>
    public sealed partial class ZMUIKitWindow
    {
        private void BuildGlobalizationWorkspace(VisualElement container)
        {
            ZMUIKitSettings asset = ZMUIKitSettingsEditor.LoadOrCreateSettingsAsset();
            ZMRtlArabicGlobalPolicy currentPolicy = ZMUIKitSettings.RtlArabicSupport;

            Button refreshBtn = CreateActionButton(
                "刷新场景统计",
                primary: false,
                () =>
                {
                    RebuildMainWorkspace(animateEntrance: false);
                    ShowToast("已重新统计当前打开场景的全球化与混排组件基线", ZMUIKitBannerTone.Accent);
                },
                ZMUIKitIconKind.Refresh,
                small: true,
                elementName: "zmuikit-rtl-refresh-btn");

            container.Add(CreatePageHeader(
                "全球化与混排",
                "4 层 Emoji / RTL 镜像 / 阿语 BiDi 零开销治理总闸与当前场景实时基线统计",
                refreshBtn));

            // =========================================================================
            // Section 1: Global RTL & Arabic Support (3 Equal-Width Commercial Mode Cards)
            // =========================================================================
            string policyBadgeText;
            string policyBadgeClass;
            switch (currentPolicy)
            {
                case ZMRtlArabicGlobalPolicy.AutoByLanguage:
                    policyBadgeText = "按 RTL 语种自动激活";
                    policyBadgeClass = "zmui-badge-accent";
                    break;
                case ZMRtlArabicGlobalPolicy.AlwaysEnabled:
                    policyBadgeText = "始终启用";
                    policyBadgeClass = "zmui-badge-green";
                    break;
                default:
                    policyBadgeText = "已关闭 · O(1) 零开销";
                    policyBadgeClass = "zmui-badge-muted";
                    break;
            }

            var rtlBadge = new Label(policyBadgeText) { name = "zmuikit-rtl-status-badge" };
            rtlBadge.AddToClassList(policyBadgeClass);

            var rtlCard = CreateCard(
                "全局 RTL 与阿语支持 (ZMRtlArabicGlobalPolicy)",
                "工程级 L1 总闸：统一控制所有处于 Auto 模式的 ZMText 阿语连字/BiDi 与 ZMImage RTL 水平镜像行为",
                rtlBadge);

            void ApplyRtlPolicy(ZMRtlArabicGlobalPolicy nextPolicy, string toastTitle)
            {
                m_IsUpdatingFromInternal = true;
                try
                {
                    ZMUIKitSettingsEditor.SetRtlArabicSupport(nextPolicy);
                    m_LastSnapshot = SettingsSnapshot.Capture(asset);
                }
                finally
                {
                    m_IsUpdatingFromInternal = false;
                }
                RebuildMainWorkspace(animateEntrance: false);
                ShowToast($"全局 RTL 与阿语策略已切换为：{toastTitle}", ZMUIKitBannerTone.Success);
            }

            var modeGrid = new VisualElement { style = { flexDirection = FlexDirection.Row } };

            VisualElement disabledCard = BuildModeOptionCard(
                "Disabled",
                "默认 · O(1) 零开销：所有 Auto 组件入口直接短路，彻底零阿语塑形、BiDi 与镜像计算。",
                ZMUIKitIconKind.SlashOff,
                selected: currentPolicy == ZMRtlArabicGlobalPolicy.Disabled,
                badgeText: "默认推荐",
                badgeClass: "zmui-badge-green",
                onClick: () => ApplyRtlPolicy(ZMRtlArabicGlobalPolicy.Disabled, "Disabled (默认 · O(1) 零开销)"),
                elementName: "zmuikit-rtl-card-disabled");
            disabledCard.style.marginRight = 10;
            modeGrid.Add(disabledCard);

            VisualElement autoCard = BuildModeOptionCard(
                "AutoByLanguage",
                "按 RTL 语种自动激活：仅当 IUILocalizationBridge.IsRightToLeft 为 true 时自动启用。",
                ZMUIKitIconKind.Globe,
                selected: currentPolicy == ZMRtlArabicGlobalPolicy.AutoByLanguage,
                badgeText: "出海推荐",
                badgeClass: "zmui-badge-accent",
                onClick: () => ApplyRtlPolicy(ZMRtlArabicGlobalPolicy.AutoByLanguage, "AutoByLanguage (按 RTL 语种自动激活)"),
                elementName: "zmuikit-rtl-card-auto");
            autoCard.style.marginRight = 10;
            modeGrid.Add(autoCard);

            VisualElement alwaysCard = BuildModeOptionCard(
                "AlwaysEnabled",
                "始终启用：为所有 Auto 组件开启阿语连字/BiDi（对纯 ASCII/中文仍自动命中零 GC 码点快扫短路）。",
                ZMUIKitIconKind.Sparkle,
                selected: currentPolicy == ZMRtlArabicGlobalPolicy.AlwaysEnabled,
                badgeText: "全时开启",
                badgeClass: "zmui-badge-amber",
                onClick: () => ApplyRtlPolicy(ZMRtlArabicGlobalPolicy.AlwaysEnabled, "AlwaysEnabled (始终启用)"),
                elementName: "zmuikit-rtl-card-always");
            modeGrid.Add(alwaysCard);

            rtlCard.Add(modeGrid);
            container.Add(rtlCard);

            // =========================================================================
            // Section 2: Current Scene KPIs & Component Baseline Specifications
            // =========================================================================
            CollectOpenSceneGlobalizationStats(
                out int totalTextCount,
                out int totalImageCount,
                out int emojiEnabledCount,
                out int arabicForceOnCount,
                out int rtlMirrorEnabledCount);

            var kpiRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 14 } };
            kpiRow.Add(CreateKpiCard(
                "场景 ZMText / ZMImage",
                $"{totalTextCount} / {totalImageCount}",
                "当前已加载场景节点总数",
                ZMUIKitEditorStyle.TextLight,
                marginRight: 10,
                valueElementName: "zmuikit-stat-total-components"));

            kpiRow.Add(CreateKpiCard(
                "显式开启 Emoji",
                $"{emojiEnabledCount} 项",
                "ZMText.EnableEmojiPreprocess = true",
                emojiEnabledCount > 0 ? ZMUIKitEditorStyle.AccentTextColor : ZMUIKitEditorStyle.TextGreen,
                marginRight: 10,
                valueElementName: "zmuikit-stat-emoji-on"));

            kpiRow.Add(CreateKpiCard(
                "阿语 ForceOn",
                $"{arabicForceOnCount} 项",
                "ZMText.ArabicRtlMode = ForceOn",
                arabicForceOnCount > 0 ? ZMUIKitEditorStyle.TextAmber : ZMUIKitEditorStyle.TextGreen,
                marginRight: 10,
                valueElementName: "zmuikit-stat-arabic-forceon"));

            kpiRow.Add(CreateKpiCard(
                "开启 RTL 镜像",
                $"{rtlMirrorEnabledCount} 项",
                "ZMImage.EnableRtlMirror = true",
                rtlMirrorEnabledCount > 0 ? ZMUIKitEditorStyle.AccentTextColor : ZMUIKitEditorStyle.TextGreen,
                marginRight: 0,
                valueElementName: "zmuikit-stat-rtl-mirror"));

            container.Add(kpiRow);

            var statsCard = CreateCard(
                "组件默认混排基线规范",
                "坚守 Opt-in 零 GC 架构基线，确保常规中日韩 / 英文界面全程零额外 CPU 与内存开销");

            statsCard.Add(CreateBaselineRuleTile(
                "彩色 Emoji 默认关闭（Opt-in + 纯文本零 GC 短路）",
                "所有新建 ZMText 出厂默认关闭 EnableEmojiPreprocess，仅聊天、昵称、ZMEmojiButton 等专岗按需启用；即便启用，纯 ASCII / 中日韩文本也会经由 256-bit 位图快扫实现 0 B GC 短路。",
                marginBottom: 8));

            statsCard.Add(CreateBaselineRuleTile(
                "ZMImage RTL 镜像默认关闭",
                "ZMImage.EnableRtlMirror 出厂默认 false，仅方向性箭头、返回按钮、气泡尾巴等按需勾选；仅在全局总闸激活且当前语种为 RTL 时于顶点 UV 阶段零开销水平镜像。",
                marginBottom: 8));

            statsCard.Add(CreateBaselineRuleTile(
                "ZMText 阿语三态治理（Auto / ForceOff / ForceOn）",
                "Auto（默认）遵循上方全局总闸；ForceOff 强制跳过阿语/BiDi（适合纯数字/代码）；ForceOn 独立于全局总闸强制生效（适合双语示例与定向阿语展示）。",
                marginBottom: 0));

            container.Add(statsCard);
        }

        private static VisualElement CreateBaselineRuleTile(string title, string desc, float marginBottom)
        {
            var box = new VisualElement { style = { marginBottom = marginBottom } };
            box.AddToClassList("zmui-subbox");

            var titleRow = new VisualElement();
            titleRow.AddToClassList("zmui-row");
            var badge = new VisualElement();
            badge.AddToClassList("zmui-health-badge-ok");
            badge.Add(new ZMUIKitVectorIcon(ZMUIKitIconKind.Check, ZMUIKitEditorStyle.TextGreen, 11f, 1.8f));
            titleRow.Add(badge);
            titleRow.Add(new Label(title)
            {
                style = { fontSize = 13, unityFontStyleAndWeight = FontStyle.Bold, color = ZMUIKitEditorStyle.TextLight }
            });
            box.Add(titleRow);

            box.Add(new Label(desc)
            {
                style = { fontSize = 11, color = ZMUIKitEditorStyle.TextMuted, marginTop = 5, marginLeft = 32, whiteSpace = WhiteSpace.Normal }
            });

            return box;
        }

        private static void CollectOpenSceneGlobalizationStats(
            out int totalTextCount,
            out int totalImageCount,
            out int emojiEnabledCount,
            out int arabicForceOnCount,
            out int rtlMirrorEnabledCount)
        {
            totalTextCount = 0;
            totalImageCount = 0;
            emojiEnabledCount = 0;
            arabicForceOnCount = 0;
            rtlMirrorEnabledCount = 0;

            int sceneCount = SceneManager.sceneCount;
            for (int s = 0; s < sceneCount; s++)
            {
                Scene scene = SceneManager.GetSceneAt(s);
                if (!scene.IsValid() || !scene.isLoaded) continue;

                GameObject[] roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    ZMText[] texts = roots[r].GetComponentsInChildren<ZMText>(includeInactive: true);
                    totalTextCount += texts.Length;
                    for (int i = 0; i < texts.Length; i++)
                    {
                        if (texts[i].EnableEmojiPreprocess) emojiEnabledCount++;
                        if (texts[i].ArabicRtlMode == ZMArabicRtlMode.ForceOn) arabicForceOnCount++;
                    }

                    ZMImage[] images = roots[r].GetComponentsInChildren<ZMImage>(includeInactive: true);
                    totalImageCount += images.Length;
                    for (int i = 0; i < images.Length; i++)
                    {
                        if (images[i].EnableRtlMirror) rtlMirrorEnabledCount++;
                    }
                }
            }
        }
    }
}
