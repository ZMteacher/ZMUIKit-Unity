using UnityEngine;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Samples.ShowcaseDemo
{
    /// <summary>
    /// Lightweight dual-tab interactive controller demonstrating ZMUIKit v1.0 &amp; v2.0 components.
    /// Adheres strictly to the zero-Update() architecture (all animations run via event callbacks &amp; ZMUITickManager).
    /// </summary>
    public sealed class ZMShowcaseController : MonoBehaviour
    {
        [Header("页签切换与热区调试")]
        public GameObject TabCorePanel;
        public GameObject TabCommercialPanel;
        public ZMButton TabCoreButton;
        public ZMButton TabCommercialButton;
        public ZMButton ToggleHitboxOverlayButton;

        [Header("页签 1 · 核心基础组件")]
        public ZMText CounterText;
        public ZMText TypewriterText;
        public ZMButton IncrementButton;
        public ZMButton PlayTypewriterButton;
        public ZMButton ToggleGrayscaleButton;
        public ZMButton ExpandedHitButton;
        public GameObject GrayscaleTargetRoot;
        public ZMInput ChatInput;
        public ZMEmojiPicker EmojiPicker;

        [Header("页签 2 · 商业级高级组件")]
        public ZMLoopScrollView VirtualScroll;
        public ZMButton JumpScrollButton;
        public ZMButton AddRedDotButton;
        public ZMButton ClearRedDotButton;
        public ZMRedDot MailRootRedDot;
        public ZMGuideMask GuideMask;
        public ZMButton StartGuideButton;

        private long m_Score = 128000;
        private bool m_IsGrayscale;

        private void Start()
        {
            if (ToggleHitboxOverlayButton != null)
            {
                ToggleHitboxOverlayButton.onClick.AddListener(() =>
                {
                    ZMUIKitSettings.ShowRaycastHitboxes = !ZMUIKitSettings.ShowRaycastHitboxes;
                });
            }

            if (TabCoreButton != null)
            {
                TabCoreButton.onClick.AddListener(() => SwitchTab(showCommercial: false));
            }
            if (TabCommercialButton != null)
            {
                TabCommercialButton.onClick.AddListener(() => SwitchTab(showCommercial: true));
            }

            if (CounterText != null)
            {
                CounterText.SetAbbreviatedNumber(m_Score, ZMAbbrevLocale.Auto, 1);
            }

            if (IncrementButton != null)
            {
                IncrementButton.onClick.AddListener(() =>
                {
                    m_Score += 2500;
                    CounterText?.SetAbbreviatedNumber(m_Score, ZMAbbrevLocale.Auto, 1);
                });
                IncrementButton.OnLongPressRepeat += count =>
                {
                    m_Score += 5000L * count;
                    CounterText?.SetAbbreviatedNumber(m_Score, ZMAbbrevLocale.Auto, 1);
                };
            }

            if (PlayTypewriterButton != null && TypewriterText != null)
            {
                PlayTypewriterButton.onClick.AddListener(() =>
                {
                    TypewriterText.text = "Welcome to <color=#38BDF8><b>ZMUIKit</b></color> \U0001F525 Zero-GC & Zero-Update!";
                    TypewriterText.PlayTypewriter(28f);
                });
            }

            if (ToggleGrayscaleButton != null)
            {
                ToggleGrayscaleButton.onClick.AddListener(() =>
                {
                    m_IsGrayscale = !m_IsGrayscale;
                    ZMImage.SetGrayscaleRecursive(GrayscaleTargetRoot != null ? GrayscaleTargetRoot : TabCorePanel, m_IsGrayscale ? 1f : 0f);
                });
            }

            if (ExpandedHitButton != null)
            {
                ExpandedHitButton.onClick.AddListener(() =>
                {
                    m_Score += 1000;
                    CounterText?.SetAbbreviatedNumber(m_Score, ZMAbbrevLocale.Auto, 1);
                });
            }

            if (EmojiPicker != null && ChatInput != null)
            {
                EmojiPicker.TargetInput = ChatInput;
                EmojiPicker.Rebuild();
            }

            SetupCommercialTab();
            SwitchTab(showCommercial: false);
        }

        private void SetupCommercialTab()
        {
            if (VirtualScroll != null)
            {
                VirtualScroll.ItemSizeProvider = idx => (idx % 2 == 0) ? 54f : 72f;
                VirtualScroll.OnBindItemRect = (idx, rt) =>
                {
                    ZMText label = rt.GetComponentInChildren<ZMText>();
                    if (label != null)
                    {
                        label.text = $"Item #{idx + 1}  ·  Variable-Height Virtualized Row \U0001F600";
                    }
                };
                VirtualScroll.SetItemCount(1000);
            }

            if (JumpScrollButton != null && VirtualScroll != null)
            {
                JumpScrollButton.onClick.AddListener(() => VirtualScroll.ScrollToIndex(500, duration: 0.35f));
            }

            if (MailRootRedDot != null)
            {
                MailRootRedDot.RedDotPath = "Showcase/Mail";
            }

            if (AddRedDotButton != null)
            {
                AddRedDotButton.onClick.AddListener(() => ZMUIKitServices.RedDots.AddCount("Showcase/Mail/System", 15));
            }

            if (ClearRedDotButton != null)
            {
                ClearRedDotButton.onClick.AddListener(() => ZMUIKitServices.RedDots.Clear("Showcase/Mail"));
            }

            if (StartGuideButton != null && GuideMask != null)
            {
                GuideMask.gameObject.SetActive(false);
                StartGuideButton.onClick.AddListener(() =>
                {
                    bool nextActive = !GuideMask.gameObject.activeSelf;
                    GuideMask.gameObject.SetActive(nextActive);
                    if (nextActive && AddRedDotButton != null)
                    {
                        GuideMask.FocusOn(AddRedDotButton.GetComponent<RectTransform>(), new Vector2(14f, 14f), 12f, 0.25f);
                    }
                });
            }
        }

        private void SwitchTab(bool showCommercial)
        {
            if (TabCorePanel != null) TabCorePanel.SetActive(!showCommercial);
            if (TabCommercialPanel != null) TabCommercialPanel.SetActive(showCommercial);
        }
    }
}
