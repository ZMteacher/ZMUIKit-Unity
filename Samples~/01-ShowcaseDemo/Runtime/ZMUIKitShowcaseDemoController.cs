using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TextCore.LowLevel;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Samples.ShowcaseDemo
{
    /// <summary>
    /// 辅助监听：记录防连点按钮的物理点击总次数，配合 ZMButton.onClick 计算被冷却 CD 拦截的次数。
    /// </summary>
    internal sealed class ZMShowcaseRawClickCounter : MonoBehaviour, IPointerClickHandler
    {
        public event Action OnRawClick;
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                OnRawClick?.Invoke();
            }
        }
    }

    /// <summary>
    /// ZMUIKit 官方全功能 3-Tab 交互演示 Demo 主控制器（核心底座 v1.0 / 商业进阶 v2.0 / 全球扩展 v3.0）。
    /// 示范最佳实践：自身零常驻 MonoBehaviour.Update()，倒计时与返回键检测托管给 ZMUITickManager！
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZMUIKitShowcaseDemoController : MonoBehaviour, IZMTickable
    {
        [Header("顶部栏 · 实时热区开关、页签切换与退出")]
        [SerializeField] private ZMButton m_ToggleHitboxOverlayButton;
        [SerializeField] private ZMImage m_ToggleHitboxOverlayBg;
        [SerializeField] private ZMText m_ToggleHitboxOverlayLabel;
        [SerializeField] private ZMButton m_TabCoreButton;
        [SerializeField] private ZMButton m_TabAdvancedButton;
        [SerializeField] private ZMButton m_TabExtensionsButton;
        [SerializeField] private ZMImage m_TabCoreBg;
        [SerializeField] private ZMImage m_TabAdvancedBg;
        [SerializeField] private ZMImage m_TabExtensionsBg;
        [SerializeField] private GameObject m_CoreTabRoot;
        [SerializeField] private GameObject m_AdvancedTabRoot;
        [SerializeField] private GameObject m_ExtensionsTabRoot;
        [SerializeField] private ZMButton m_ExitDemoButton;

        [Header("运行时动态中文字体兜底（在输入框首次聚焦时懒加载，首帧瞬开不卡顿）")]
        [SerializeField] private TMP_FontAsset m_DemoCjkFont;

        [Header("Tab 1 · 卡片 1 · ZMText 0-GC 数值与倒计时")]
        [SerializeField] private ZMText m_CountdownText;
        [SerializeField] private ZMText m_GoldText;
        [SerializeField] private ZMButton m_AddGoldButton;

        [Header("Tab 1 · 卡片 2 · ZMButton 手势全家桶 & 外扩热区")]
        [SerializeField] private ZMText m_GestureStatusText;
        [SerializeField] private ZMButton m_CooldownButton;
        [SerializeField] private ZMButton m_LongPressButton;
        [SerializeField] private ZMButton m_DoubleClickButton;
        [SerializeField] private ZMButton m_ExpandedHitButton;

        [Header("Tab 1 · 卡片 3 · ZMImage 单 Pass SDF 圆角 / 描边 / 置灰")]
        [SerializeField] private GameObject m_SdfShowcaseRoot;
        [SerializeField] private ZMImage m_SdfCircleImage;
        [SerializeField] private ZMImage m_SdfPillImage;
        [SerializeField] private ZMImage m_SdfAsymImage;
        [SerializeField] private ZMText m_SdfStatusText;
        [SerializeField] private ZMButton m_ToggleGrayscaleButton;
        [SerializeField] private ZMButton m_CycleRadiusButton;

        [Header("Tab 1 · 卡片 4 · ZMInput 字素簇安全限长 + ZMEmojiPicker 聊天闭环")]
        [SerializeField] private ZMText m_ChatPreviewText;
        [SerializeField] private ZMInput m_ChatInput;
        [SerializeField] private ZMText m_GraphemeCountText;
        [SerializeField] private ZMButton m_ToggleEmojiPickerButton;
        [SerializeField] private ZMButton m_SendChatButton;
        [SerializeField] private GameObject m_EmojiPickerPanel;
        [SerializeField] private ZMEmojiPicker m_EmojiPicker;

        [Header("Tab 2 · 卡片 5 · ZMLoopScrollView 10,000 条多模板混排 + 增量追加")]
        [SerializeField] private ZMLoopScrollView m_VirtualScroll;
        [SerializeField] private ZMText m_ScrollStatsText;
        [SerializeField] private ZMButton m_ScrollJump5000Button;
        [SerializeField] private ZMButton m_ScrollAppendButton;
        [SerializeField] private ZMButton m_ScrollTopButton;

        [Header("Tab 2 · 卡片 6 · ZMRedDotTree 前缀树红点冒泡")]
        [SerializeField] private ZMRedDot m_BagTotalRedDot;
        [SerializeField] private ZMRedDot m_EquipRedDot;
        [SerializeField] private ZMRedDot m_MaterialRedDot;
        [SerializeField] private ZMText m_RedDotStatusText;
        [SerializeField] private ZMButton m_AddEquipRedDotButton;
        [SerializeField] private ZMButton m_AddMaterialRedDotButton;
        [SerializeField] private ZMButton m_Add50RedDotButton;
        [SerializeField] private ZMButton m_ClearRedDotButton;

        [Header("Tab 2 · 卡片 7 · ZMGuideMask 单 Pass SDF 新手引导挖洞")]
        [SerializeField] private ZMGuideMask m_GuideMask;
        [SerializeField] private ZMButton m_StartGuideButton;
        [SerializeField] private ZMButton m_GuideTargetButton;
        [SerializeField] private ZMText m_GuideStatusText;

        [Header("Tab 2 · 卡片 8 · 阿语 RTL/BiDi 混排 & ZMText 独立描边合批演示")]
        [SerializeField] private ZMText m_ArabicShowcaseText;
        [SerializeField] private ZMText m_ArabicSiblingText;
        [SerializeField] private ZMText m_ArabicStatusText;
        [SerializeField] private ZMButton m_ToggleArabicRtlButton;
        [SerializeField] private ZMButton m_ToggleSoloOutlineButton;

        [Header("Tab 3 · 卡片 9 · ZMEmojiButton 聊天内嵌按钮 + 超链接 + 跑马灯")]
        [SerializeField] private ZMMarquee m_BroadcastMarquee;
        [SerializeField] private ZMText m_InlineChatText;
        [SerializeField] private ZMRichTextLink m_InlineChatLink;
        [SerializeField] private ZMEmojiButton m_ReactThumbButton;
        [SerializeField] private ZMEmojiButton m_ReactPartyButton;
        [SerializeField] private ZMEmojiButton m_ReactFireButton;

        [Header("Tab 3 · 卡片 10 · ZMTabGroup 滑块页签 + ZMPolygonImage 六维雷达图")]
        [SerializeField] private ZMTabGroup m_HeroTabGroup;
        [SerializeField] private ZMPolygonImage m_HeroRadarChart;
        [SerializeField] private ZMText m_HeroSummaryText;

        [Header("Tab 3 · 卡片 11 · ZMProgressBar 血条 / SDF 滑条 & ZMDropdown 下拉框")]
        [SerializeField] private ZMProgressBar m_HpProgressBar;
        [SerializeField] private ZMButton m_HpCritButton;
        [SerializeField] private ZMButton m_HpLowPercentButton;
        [SerializeField] private ZMButton m_HpHealButton;
        [SerializeField] private ZMProgressBar m_VolumeSlider;
        [SerializeField] private ZMDropdown m_QualityDropdown;
        [SerializeField] private ZMProgressBar m_ExpProgressBar;
        [SerializeField] private ZMText m_ExpLevelText;
        [SerializeField] private ZMButton m_ExpCrossLevelButton;

        [Header("Tab 3 · 卡片 12 · ZMTooltip 四向防出屏气泡 & ZMToast 防刷屏队列")]
        [SerializeField] private ZMButton m_ToastSpamButton;
        [SerializeField] private ZMButton m_ToastCycleButton;
        [SerializeField] private ZMTooltip m_DemoTooltip;
        [SerializeField] private ZMToast m_DemoToast;

        public int TickSlotIndex { get; set; } = -1;

        private static readonly Color ColTabActive = new Color(0.145f, 0.388f, 0.922f, 1f);
        private static readonly Color ColTabInactive = new Color(0.200f, 0.255f, 0.333f, 1f);
        private static readonly Color ColHitboxOn = new Color(0.086f, 0.639f, 0.290f, 1f);
        private static readonly Color ColScrollEven = new Color(0.118f, 0.161f, 0.231f, 1f);
        private static readonly Color ColScrollOdd = new Color(0.086f, 0.125f, 0.196f, 1f);
        private static readonly Color ColScrollMilestone = new Color(0.145f, 0.243f, 0.420f, 1f);

        private const string ArabicMixedSample =
            "مرحباً بك في ZMUIKit · رصيدك +12,500 VIP 8 🏆✨\nالإسلام و السلام · اللاعب جاهز بدون خطأ 🔥";

        // 卡片 1 状态
        private float m_CountdownRemaining = 7199f; // 01:59:59
        private int m_LastDisplayedSeconds = -1;
        private long m_GoldAmount = 125000L;

        // 卡片 2 状态
        private int m_CooldownAcceptedCount;
        private int m_CooldownRawClickCount;
        private int m_UpgradeLevel = 1;
        private int m_DoubleClickCount;
        private int m_ExpandedHitCount;
        private ZMShowcaseRawClickCounter m_RawClickCounter;

        // 卡片 3 状态
        private bool m_IsGrayscale;
        private int m_RadiusPresetIndex;

        // 卡片 4 状态
        private readonly List<string> m_ChatLines = new List<string>(8)
        {
            "系统：欢迎体验聊天闭环！点下方 😀 插入彩色表情并发送吧 🔥",
            "小助手：输入框按字素簇限长 15，连续插入多个 Emoji 绝不乱码 👍"
        };

        // Tab 2 状态
        private struct ScrollItemViewCache
        {
            public ZMImage Bg;
            public ZMText Label;
        }

        private readonly Dictionary<RectTransform, ScrollItemViewCache> m_ScrollItemViewCache =
            new Dictionary<RectTransform, ScrollItemViewCache>(32);
        private readonly char[] m_ScrollItemTextBuf = new char[128];
        private readonly char[] m_ScrollStatsTextBuf = new char[128];
        private string m_ScrollNormalSuffix;
        private string m_ScrollMilestoneSuffix;
        private int m_LastStatsItemCount = -1;
        private int m_LastStatsActiveCount = -1;
        private int m_LastStatsPooledCount = -1;
        private bool m_ScrollPopulated;
        private int m_GuideClaimCount;
        private bool m_ArabicShapingEnabled = true;
        private bool m_SoloOutlineEnabled = true;

        // Tab 3 状态
        private int m_HeroExpLevel = 12;
        private int m_ToastToneCycleIndex;
        private readonly char[] m_LevelLabelBuf = new char[16];
        private static readonly float[] s_BerserkerStats = { 0.96f, 0.72f, 0.58f, 0.88f, 0.92f, 0.65f };
        private static readonly float[] s_RangerStats = { 0.78f, 0.48f, 0.98f, 0.95f, 0.60f, 0.84f };

        // 运行时动态 OS 字体兜底（不持久化，退出自动释放）
        private Font m_RuntimeOsCjkFont;
        private TMP_FontAsset m_RuntimeOsFallbackAsset;

        private void Awake()
        {
            if (m_DemoCjkFont != null)
            {
                ZMTooltip.DefaultFont = m_DemoCjkFont;
                ZMToast.DefaultFont = m_DemoCjkFont;
            }
            BindAllInteractions();
            ZMUIKitSettings.OnShowRaycastHitboxesChanged += OnHitboxOverlayChanged;
            UpdateHitboxToggleVisual(ZMUIKitSettings.ShowRaycastHitboxes);
            SwitchTab(0);
            LogStartupDiagnostics();
        }

        private void Start()
        {
            UpdateSdfStatus();
            UpdateRedDotStatus();
            UpdateArabicStatus();
        }

        private void OnEnable()
        {
            // 【最佳实践】不写 MonoBehaviour.Update()，按需注册到 ZMUITickManager
            ZMUITickManager.Register(this);
            RefreshInitialVisuals();
        }

        private void OnDisable()
        {
            ZMUITickManager.Unregister(this);
        }

        private void OnDestroy()
        {
            ZMUIKitSettings.OnShowRaycastHitboxesChanged -= OnHitboxOverlayChanged;
            if (m_DemoCjkFont != null && m_RuntimeOsFallbackAsset != null && m_DemoCjkFont.fallbackFontAssetTable != null)
            {
                m_DemoCjkFont.fallbackFontAssetTable.Remove(m_RuntimeOsFallbackAsset);
            }
            if (m_RuntimeOsFallbackAsset != null) Destroy(m_RuntimeOsFallbackAsset);
            if (m_RuntimeOsCjkFont != null) Destroy(m_RuntimeOsCjkFont);
        }

        /// <summary>
        /// 由 ZMUITickManager 统一驱动，仅在整秒跳变时 0-GC 刷新倒计时文本。
        /// </summary>
        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            // Android 系统返回键 / 侧滑返回手势一键退出（兼容 Legacy / New Input System / Both）
            if (ZMEventSystemInputAdapter.WasEscapePressedThisFrame())
            {
                if (m_GuideMask != null && m_GuideMask.gameObject.activeSelf)
                {
                    m_GuideMask.HideMask();
                    return;
                }
                QuitDemo();
                return;
            }

            m_CountdownRemaining -= unscaledDeltaTime;
            if (m_CountdownRemaining <= 0f)
            {
                m_CountdownRemaining = 7199f;
            }

            int wholeSeconds = Mathf.CeilToInt(m_CountdownRemaining);
            if (wholeSeconds != m_LastDisplayedSeconds)
            {
                m_LastDisplayedSeconds = wholeSeconds;
                if (m_CountdownText != null)
                {
                    // 【用法示例 1】0-GC 倒计时刷新，内部复写 char[] + TMP.SetCharArray，零堆分配
                    m_CountdownText.SetCountdown(wholeSeconds, ZMTimeFormat.HHMMSS);
                }
            }
        }

        private void SwitchTab(int tabIndex)
        {
            bool showCore = tabIndex == 0;
            bool showAdvanced = tabIndex == 1;
            bool showExtensions = tabIndex == 2;

            if (m_CoreTabRoot != null) m_CoreTabRoot.SetActive(showCore);
            if (m_AdvancedTabRoot != null) m_AdvancedTabRoot.SetActive(showAdvanced);
            if (m_ExtensionsTabRoot != null) m_ExtensionsTabRoot.SetActive(showExtensions);

            if (m_TabCoreBg != null) m_TabCoreBg.color = showCore ? ColTabActive : ColTabInactive;
            if (m_TabAdvancedBg != null) m_TabAdvancedBg.color = showAdvanced ? ColTabActive : ColTabInactive;
            if (m_TabExtensionsBg != null) m_TabExtensionsBg.color = showExtensions ? ColTabActive : ColTabInactive;

            if (showAdvanced)
            {
                EnsureVirtualScrollInitialized();
                UpdateRedDotStatus();
                UpdateArabicStatus();
            }
            else if (m_GuideMask != null && m_GuideMask.gameObject.activeSelf)
            {
                m_GuideMask.HideMask();
            }

            if (showExtensions)
            {
                if (m_BroadcastMarquee != null) m_BroadcastMarquee.EvaluateScrollNeed();
                if (m_InlineChatText != null)
                {
                    m_InlineChatText.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                    m_InlineChatText.SyncInlineButtonsImmediate();
                }
            }
            else
            {
                ZMTooltip.Hide();
            }
        }

        private void EnsureVirtualScrollInitialized()
        {
            if (m_ScrollPopulated || m_VirtualScroll == null) return;
            m_ScrollPopulated = true;

            // 【用法示例 6】10,000 条多模板异构混排 + 不等高（3 种视觉模板：系统公告 58px / 玩家气泡 82px / 里程碑横幅 68px）
            m_VirtualScroll.ItemTemplateIndexProvider = index =>
            {
                if (index == 5000 || index >= 10000) return 2;
                return index % 3;
            };

            m_VirtualScroll.ItemSizeProvider = index =>
            {
                int tpl = m_VirtualScroll.ItemTemplateIndexProvider(index);
                if (tpl == 1) return 82f;
                if (tpl == 2) return 68f;
                return 58f;
            };

            m_VirtualScroll.OnBindItemRect = (index, itemRt) =>
            {
                if (!m_ScrollItemViewCache.TryGetValue(itemRt, out ScrollItemViewCache view))
                {
                    view = new ScrollItemViewCache
                    {
                        Bg = itemRt.GetComponent<ZMImage>(),
                        Label = itemRt.GetComponentInChildren<ZMText>(includeInactive: true)
                    };
                    m_ScrollItemViewCache[itemRt] = view;
                }

                if (view.Bg != null && m_VirtualScroll.TemplateCount <= 1)
                {
                    Color targetColor = (index == 5000)
                        ? ColScrollMilestone
                        : ((index & 1) == 0 ? ColScrollEven : ColScrollOdd);
                    if (view.Bg.color != targetColor)
                    {
                        view.Bg.color = targetColor;
                    }
                }

                if (view.Label != null)
                {
                    if (m_ScrollNormalSuffix == null)
                    {
                        ITextPreprocessor pre = view.Label.textPreprocessor;
                        const string rawNormal = "px) · 分桶池 0-GC 复用 🚀";
                        const string rawMilestone = "px · 多模板混排/零闪烁追加 🏆";
                        m_ScrollNormalSuffix = pre != null ? pre.PreprocessText(rawNormal) : rawNormal;
                        m_ScrollMilestoneSuffix = pre != null ? pre.PreprocessText(rawMilestone) : rawMilestone;
                    }

                    int h = (int)m_VirtualScroll.ItemSizeProvider(index);
                    int len = FormatScrollItemLabelZeroGc(m_ScrollItemTextBuf, index, h, m_ScrollNormalSuffix, m_ScrollMilestoneSuffix);
                    view.Label.SetCharArray(m_ScrollItemTextBuf, 0, len);
                }

                UpdateScrollStats();
            };

            m_VirtualScroll.SetItemCount(10000);
            UpdateScrollStats();
        }

        private static int AppendLiteral(char[] buf, int pos, string text)
        {
            if (string.IsNullOrEmpty(text)) return pos;
            int maxCopy = Mathf.Min(text.Length, buf.Length - pos);
            for (int i = 0; i < maxCopy; i++)
            {
                buf[pos++] = text[i];
            }
            return pos;
        }

        private static int FormatScrollItemLabelZeroGc(char[] buf, int index, int h, string normalSuffix, string milestoneSuffix)
        {
            int pos = 0;
            if (index == 5000 || index >= 10000)
            {
                pos = AppendLiteral(buf, pos, index >= 10000 ? "✨ 新追加消息 #" : "★ 第 #");
                pos += ZMZeroGcFormatter.WriteInt(buf, pos, index, false);
                pos = AppendLiteral(buf, pos, " · 高度 ");
                pos += ZMZeroGcFormatter.WriteInt(buf, pos, h, false);
                pos = AppendLiteral(buf, pos, milestoneSuffix);
                return pos;
            }

            buf[pos++] = '#';
            if (index < 1000) buf[pos++] = '0';
            if (index < 100) buf[pos++] = '0';
            if (index < 10) buf[pos++] = '0';
            pos += ZMZeroGcFormatter.WriteInt(buf, pos, index, false);
            pos = AppendLiteral(buf, pos, " · 虚拟复用节点 (高 ");
            pos += ZMZeroGcFormatter.WriteInt(buf, pos, h, false);
            pos = AppendLiteral(buf, pos, normalSuffix);
            return pos;
        }

        private void UpdateScrollStats()
        {
            if (m_ScrollStatsText == null || m_VirtualScroll == null) return;

            int total = m_VirtualScroll.ItemCount;
            int active = m_VirtualScroll.ActiveItemCount;
            int pooled = m_VirtualScroll.PooledItemCount;
            if (total == m_LastStatsItemCount && active == m_LastStatsActiveCount && pooled == m_LastStatsPooledCount)
            {
                return;
            }

            m_LastStatsItemCount = total;
            m_LastStatsActiveCount = active;
            m_LastStatsPooledCount = pooled;

            int pos = 0;
            pos = AppendLiteral(m_ScrollStatsTextBuf, pos, "总数据 ");
            pos += ZMZeroGcFormatter.WriteInt(m_ScrollStatsTextBuf, pos, total, false);
            pos = AppendLiteral(m_ScrollStatsTextBuf, pos, " 条 · 实际活跃节点 ");
            pos += ZMZeroGcFormatter.WriteInt(m_ScrollStatsTextBuf, pos, active, false);
            pos = AppendLiteral(m_ScrollStatsTextBuf, pos, " 个 · 池缓存 ");
            pos += ZMZeroGcFormatter.WriteInt(m_ScrollStatsTextBuf, pos, pooled, false);
            pos = AppendLiteral(m_ScrollStatsTextBuf, pos, " 个");
            m_ScrollStatsText.SetCharArray(m_ScrollStatsTextBuf, 0, pos);
        }

        private void BindAllInteractions()
        {
            // === 顶部栏：一行代码动态开关实时热区 + Tab 切换 & 退出 ===
            if (m_ToggleHitboxOverlayButton != null)
            {
                m_ToggleHitboxOverlayButton.onClick.AddListener(() =>
                {
                    ZMUIKitSettings.ShowRaycastHitboxes = !ZMUIKitSettings.ShowRaycastHitboxes;
                });
            }
            if (m_TabCoreButton != null)
            {
                m_TabCoreButton.onClick.AddListener(() => SwitchTab(0));
            }
            if (m_TabAdvancedButton != null)
            {
                m_TabAdvancedButton.onClick.AddListener(() => SwitchTab(1));
            }
            if (m_TabExtensionsButton != null)
            {
                m_TabExtensionsButton.onClick.AddListener(() => SwitchTab(2));
            }
            if (m_ExitDemoButton != null)
            {
                m_ExitDemoButton.onClick.AddListener(QuitDemo);
            }

            // === 卡片 1：0-GC 滚动跳字数值缩写 ===
            if (m_AddGoldButton != null)
            {
                m_AddGoldButton.onClick.AddListener(() =>
                {
                    m_GoldAmount += 125000L;
                    m_GoldText.RollNumberTo(
                        m_GoldAmount,
                        duration: 0.55f,
                        abbreviated: true,
                        abbrevLocale: ZMAbbrevLocale.ChineseSimplified,
                        abbrevDecimals: 1);
                });
            }

            // === 卡片 2：ZMButton 手势全家桶 ===
            if (m_CooldownButton != null)
            {
                m_RawClickCounter = m_CooldownButton.GetComponent<ZMShowcaseRawClickCounter>();
                if (m_RawClickCounter == null)
                {
                    m_RawClickCounter = m_CooldownButton.gameObject.AddComponent<ZMShowcaseRawClickCounter>();
                }

                m_RawClickCounter.OnRawClick += () =>
                {
                    m_CooldownRawClickCount++;
                    UpdateGestureStatus("快速连点防抖测试");
                };

                m_CooldownButton.onClick.AddListener(() =>
                {
                    m_CooldownAcceptedCount++;
                    UpdateGestureStatus("防连点按钮成功触发");
                });
            }

            if (m_LongPressButton != null)
            {
                m_LongPressButton.OnLongPressStart += () =>
                {
                    m_UpgradeLevel++;
                    UpdateGestureStatus($"长按开始！等级 -> Lv.{m_UpgradeLevel}");
                };
                m_LongPressButton.OnLongPressRepeat += repeatCount =>
                {
                    m_UpgradeLevel++;
                    UpdateGestureStatus($"加速连发第 {repeatCount} 次！等级 -> Lv.{m_UpgradeLevel}");
                };
                m_LongPressButton.OnLongPressEnd += () =>
                {
                    UpdateGestureStatus($"松手即停！当前等级 Lv.{m_UpgradeLevel}");
                };
            }

            if (m_DoubleClickButton != null)
            {
                m_DoubleClickButton.OnDoubleClick += () =>
                {
                    m_DoubleClickCount++;
                    UpdateGestureStatus($"双击触发成功！累计双击 {m_DoubleClickCount} 次");
                };
            }

            if (m_ExpandedHitButton != null)
            {
                m_ExpandedHitButton.onClick.AddListener(() =>
                {
                    m_ExpandedHitCount++;
                    UpdateGestureStatus($"命中原生四向热区 (-20,-20,-36,-20)！累计 {m_ExpandedHitCount} 次");
                });
            }

            // === 卡片 3：ZMImage 单 Pass SDF & 置灰 ===
            if (m_ToggleGrayscaleButton != null)
            {
                m_ToggleGrayscaleButton.onClick.AddListener(() =>
                {
                    m_IsGrayscale = !m_IsGrayscale;
                    ZMImage.SetGrayscaleRecursive(m_SdfShowcaseRoot, m_IsGrayscale ? 1f : 0f);
                    UpdateSdfStatus();
                });
            }

            if (m_CycleRadiusButton != null)
            {
                m_CycleRadiusButton.onClick.AddListener(() =>
                {
                    m_RadiusPresetIndex = (m_RadiusPresetIndex + 1) % 4;
                    ApplyRadiusPreset(m_RadiusPresetIndex);
                    UpdateSdfStatus();
                });
            }

            // === 卡片 4：ZMInput 字素簇安全限长 + ZMEmojiPicker ===
            if (m_ChatInput != null)
            {
                m_ChatInput.onSelect.AddListener(_ => EnsureRuntimeCjkFallback());
                m_ChatInput.onValueChanged.AddListener(_ => UpdateGraphemeCounter());
            }

            if (m_EmojiPicker != null)
            {
                m_EmojiPicker.TargetInput = m_ChatInput;
                m_EmojiPicker.OnEmojiSelected += _ => UpdateGraphemeCounter();
            }

            if (m_ToggleEmojiPickerButton != null && m_EmojiPickerPanel != null)
            {
                m_ToggleEmojiPickerButton.onClick.AddListener(() =>
                {
                    bool next = !m_EmojiPickerPanel.activeSelf;
                    m_EmojiPickerPanel.SetActive(next);
                    if (next && m_EmojiPicker != null)
                    {
                        m_EmojiPicker.Rebuild();
                    }
                });
            }

            if (m_SendChatButton != null)
            {
                m_SendChatButton.onClick.AddListener(HandleSendChat);
            }

            // === Tab 2 · 卡片 5：ZMLoopScrollView 跳转与增量追加控制 ===
            if (m_ScrollJump5000Button != null)
            {
                m_ScrollJump5000Button.onClick.AddListener(() =>
                {
                    EnsureVirtualScrollInitialized();
                    m_VirtualScroll.ScrollToIndex(5000, 0.35f);
                });
            }
            if (m_ScrollAppendButton != null)
            {
                m_ScrollAppendButton.onClick.AddListener(() =>
                {
                    EnsureVirtualScrollInitialized();
                    m_VirtualScroll.ScrollToEnd(0f);
                    m_VirtualScroll.AppendItems(1, scrollToBottomIfNearEnd: true);
                    UpdateScrollStats();
                    ZMToast.Show($"已零闪烁尾部追加第 #{m_VirtualScroll.ItemCount} 条消息 ✨", ZMToastTone.Success, 1.5f);
                });
            }
            if (m_ScrollTopButton != null)
            {
                m_ScrollTopButton.onClick.AddListener(() =>
                {
                    EnsureVirtualScrollInitialized();
                    m_VirtualScroll.ScrollToIndex(0, 0.3f);
                });
            }

            // === Tab 2 · 卡片 6：ZMRedDotTree 实时冒泡 ===
            if (m_AddEquipRedDotButton != null)
            {
                m_AddEquipRedDotButton.onClick.AddListener(() =>
                {
                    ZMUIKitServices.RedDots.AddCount("Main/Bag/Equip", 1);
                    UpdateRedDotStatus();
                });
            }
            if (m_AddMaterialRedDotButton != null)
            {
                m_AddMaterialRedDotButton.onClick.AddListener(() =>
                {
                    ZMUIKitServices.RedDots.AddCount("Main/Bag/Material", 1);
                    UpdateRedDotStatus();
                });
            }
            if (m_Add50RedDotButton != null)
            {
                m_Add50RedDotButton.onClick.AddListener(() =>
                {
                    ZMUIKitServices.RedDots.AddCount("Main/Bag/Equip", 50);
                    UpdateRedDotStatus();
                });
            }
            if (m_ClearRedDotButton != null)
            {
                m_ClearRedDotButton.onClick.AddListener(() =>
                {
                    ZMUIKitServices.RedDots.Clear("Main/Bag");
                    UpdateRedDotStatus();
                });
            }

            // === Tab 2 · 卡片 7：ZMGuideMask 新手引导挖洞 ===
            if (m_StartGuideButton != null)
            {
                m_StartGuideButton.onClick.AddListener(() =>
                {
                    if (m_GuideMask == null || m_GuideTargetButton == null) return;
                    Canvas.ForceUpdateCanvases();
                    m_GuideMask.FocusOn(
                        m_GuideTargetButton.GetComponent<RectTransform>(),
                        new Vector2(14f, 10f),
                        14f,
                        0.28f,
                        ZMGuideShape.RoundedRect);
                    if (m_GuideStatusText != null)
                    {
                        m_GuideStatusText.text = "引导已开启：周围点击已拦截，仅高亮洞内按钮可点击透传";
                    }
                });
            }
            if (m_GuideTargetButton != null)
            {
                m_GuideTargetButton.onClick.AddListener(() =>
                {
                    m_GuideClaimCount++;
                    if (m_GuideMask != null && m_GuideMask.gameObject.activeSelf)
                    {
                        m_GuideMask.HideMask();
                    }
                    if (m_GuideStatusText != null)
                    {
                        m_GuideStatusText.text = $"点击精准透传成功！已领取新手奖励 ×{m_GuideClaimCount}，引导自动关闭";
                    }
                });
            }

            // === Tab 2 · 卡片 8：阿语 RTL/BiDi 混排 + ZMText 独立描边 ===
            if (m_ToggleArabicRtlButton != null)
            {
                m_ToggleArabicRtlButton.onClick.AddListener(() =>
                {
                    m_ArabicShapingEnabled = !m_ArabicShapingEnabled;
                    if (m_ArabicShowcaseText != null)
                    {
                        m_ArabicShowcaseText.ArabicRtlMode = m_ArabicShapingEnabled
                            ? ZMArabicRtlMode.ForceOn
                            : ZMArabicRtlMode.ForceOff;
                        m_ArabicShowcaseText.text = ArabicMixedSample;
                        m_ArabicShowcaseText.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                    }
                    UpdateArabicStatus();
                });
            }
            if (m_ToggleSoloOutlineButton != null)
            {
                m_ToggleSoloOutlineButton.onClick.AddListener(() =>
                {
                    m_SoloOutlineEnabled = !m_SoloOutlineEnabled;
                    if (m_ArabicShowcaseText != null)
                    {
                        // 阿语连笔显式使用双 Pass 连笔防切割外描边（OuterTwoPass）：字芯 100% 不缩水、阿语连笔不断裂、兄弟文本零污染！
                        m_ArabicShowcaseText.SetOutline(
                            m_SoloOutlineEnabled,
                            new Color(0.86f, 0.15f, 0.15f, 1f),
                            0.22f,
                            ZMTextOutlineMode.OuterTwoPass);
                    }
                    UpdateArabicStatus();
                });
            }

            // === Tab 3 · 卡片 9：聊天内嵌按钮 + 超链接 + 表情回应点赞 ===
            if (m_InlineChatText != null)
            {
                m_InlineChatText.OnInlineButtonClicked.AddListener((btnId, btn) =>
                {
                    if (btnId == "team:88")
                    {
                        ZMToast.Show("已申请加入炼狱副本队伍 🚀", ZMToastTone.Success);
                    }
                    else if (btnId == "hb:02")
                    {
                        ZMToast.Show("恭喜抢到 888 金币超大红包 🔥", ZMToastTone.Warning);
                    }
                    else if (btnId == "gift:01")
                    {
                        ZMToast.Show("拆开通关礼盒：获得传说强化石 ×3 🎁", ZMToastTone.Info);
                    }
                    else
                    {
                        ZMToast.Show($"点击内嵌按钮：{btnId} ✨", ZMToastTone.Info);
                    }
                });
            }

            if (m_InlineChatLink != null)
            {
                m_InlineChatLink.OnLinkClicked.AddListener((linkId, linkText) =>
                {
                    ZMToast.Show($"查看玩家名片：{linkText} ({linkId}) 😎", ZMToastTone.Info);
                });
            }

            BindReactionToast(m_ReactThumbButton, "点赞 👍");
            BindReactionToast(m_ReactPartyButton, "庆祝 🎉");
            BindReactionToast(m_ReactFireButton, "超燃 🔥");

            // === Tab 3 · 卡片 10：ZMTabGroup 滑块页签 + ZMPolygonImage 六维雷达图 ===
            if (m_HeroTabGroup != null)
            {
                m_HeroTabGroup.OnBeforeSwitch = (fromIdx, toIdx) =>
                {
                    if (toIdx == 2)
                    {
                        ZMToast.Show("魔导师职业需通关第 5 章解锁 ⚠️", ZMToastTone.Warning);
                        return false;
                    }
                    return true;
                };

                m_HeroTabGroup.OnTabChanged.AddListener(idx =>
                {
                    ApplyHeroRadarProfile(idx, animated: true);
                });
            }

            // === Tab 3 · 卡片 11：ZMProgressBar 双层追赶血条 & 跨级经验条 ===
            if (m_HpCritButton != null && m_HpProgressBar != null)
            {
                m_HpCritButton.onClick.AddListener(() =>
                {
                    float next = Mathf.Max(0f, m_HpProgressBar.Value - 350f);
                    m_HpProgressBar.SetValue(next, instant: false);
                    ZMToast.Show("暴击伤害 -350！观察缓冲条延迟追赶 💥", ZMToastTone.Error);
                });
            }

            if (m_HpLowPercentButton != null && m_HpProgressBar != null)
            {
                m_HpLowPercentButton.onClick.AddListener(() =>
                {
                    m_HpProgressBar.SetValue(30f, instant: false);
                    ZMToast.Show("极限 3% 残血：单 Pass SDF 圆角零变形 ❤️", ZMToastTone.Info);
                });
            }

            if (m_HpHealButton != null && m_HpProgressBar != null)
            {
                m_HpHealButton.onClick.AddListener(() =>
                {
                    m_HpProgressBar.SetValue(1000f, instant: false);
                    ZMToast.Show("生命值已满血恢复 💚", ZMToastTone.Success);
                });
            }

            if (m_VolumeSlider != null)
            {
                m_VolumeSlider.OnValueChanged.AddListener(norm =>
                {
                    int pct = Mathf.RoundToInt(norm * 100f);
                    ZMToast.Show($"SDF 可拖拽滑条音量：{pct}% 🔊", ZMToastTone.Info, 1.4f);
                });
            }

            if (m_QualityDropdown != null)
            {
                m_QualityDropdown.OnValueChanged.AddListener(idx =>
                {
                    ZMToast.Show($"已切换画质档位：{_FormatDropdownSelection(idx)} ✅", ZMToastTone.Success, 1.8f);
                });
            }

            if (m_ExpCrossLevelButton != null && m_ExpProgressBar != null)
            {
                m_ExpCrossLevelButton.onClick.AddListener(() =>
                {
                    float cur = m_ExpProgressBar.NormalizedValue;
                    float total = cur + 1.45f;
                    int ups = Mathf.FloorToInt(total);
                    float rem = total - ups;
                    m_ExpProgressBar.PlayCrossLevel(ups, rem, 0.35f, _ =>
                    {
                        m_HeroExpLevel++;
                        RefreshHeroLevelTextZeroGc();
                        ZMToast.Show($"恭喜升级！当前等级 Lv.{m_HeroExpLevel} ✨", ZMToastTone.Success);
                    });
                });
            }

            // === Tab 3 · 卡片 12：ZMToast 防刷屏队列 ===
            if (m_ToastSpamButton != null)
            {
                m_ToastSpamButton.onClick.AddListener(() =>
                {
                    ZMToast.Show("体力不足，请先补充体力 ⚡", ZMToastTone.Warning);
                });
            }

            if (m_ToastCycleButton != null)
            {
                m_ToastCycleButton.onClick.AddListener(() =>
                {
                    ZMToastTone tone = (ZMToastTone)(m_ToastToneCycleIndex % 4);
                    m_ToastToneCycleIndex++;
                    string msg = tone switch
                    {
                        ZMToastTone.Success => $"装备强化成功！战力 +{1200 + m_ToastToneCycleIndex * 50} 🏆",
                        ZMToastTone.Warning => $"背包空间即将已满，请及时清理 #{m_ToastToneCycleIndex} ⚠️",
                        ZMToastTone.Error => $"网络连接波动，正在尝试重连 #{m_ToastToneCycleIndex} ❗",
                        _ => $"系统提示：新赛季排位赛已开启 #{m_ToastToneCycleIndex} ✨"
                    };
                    ZMToast.Show(msg, tone);
                });
            }
        }

        private string _FormatDropdownSelection(int index)
        {
            if (m_QualityDropdown != null && index >= 0 && index < m_QualityDropdown.Options.Count)
            {
                return m_QualityDropdown.Options[index];
            }
            return $"#{index}";
        }

        private void BindReactionToast(ZMEmojiButton btn, string label)
        {
            if (btn == null) return;
            btn.OnReactionToggled.AddListener((isReacted, count) =>
            {
                ZMToast.Show(
                    isReacted ? $"已回应 {label} (当前 {count})" : $"已取消 {label} (当前 {count})",
                    isReacted ? ZMToastTone.Success : ZMToastTone.Info);
            });
        }

        private void ApplyHeroRadarProfile(int tabIndex, bool animated)
        {
            if (m_HeroRadarChart == null) return;

            if (tabIndex == 1)
            {
                m_HeroRadarChart.CenterColor = new Color(0.20f, 0.83f, 0.60f, 0.24f);
                m_HeroRadarChart.OuterColor = new Color(0.20f, 0.83f, 0.60f, 0.78f);
                m_HeroRadarChart.OutlineColor = new Color(0.52f, 0.96f, 0.78f, 1f);
                m_HeroRadarChart.SetValues(s_RangerStats, animated);
                if (m_HeroSummaryText != null)
                {
                    m_HeroSummaryText.text =
                        "<color=#4ADE80><b>🎯 疾风游侠 · 极速暴击</b></color>\n敏捷 98 · 暴击 95 · 续航 84\n\n<color=#94A3B8>底网 + 渐变面 + 轮廓线\n合入单网格 · 1 DrawCall</color>";
                }
            }
            else
            {
                m_HeroRadarChart.CenterColor = new Color(0.22f, 0.74f, 0.97f, 0.24f);
                m_HeroRadarChart.OuterColor = new Color(0.22f, 0.74f, 0.97f, 0.78f);
                m_HeroRadarChart.OutlineColor = new Color(0.56f, 0.88f, 1f, 1f);
                m_HeroRadarChart.SetValues(s_BerserkerStats, animated);
                if (m_HeroSummaryText != null)
                {
                    m_HeroSummaryText.text =
                        "<color=#38BDF8><b>⚔️ 狂战士 · 近战霸主</b></color>\n攻击 96 · 生命 92 · 暴击 88\n\n<color=#94A3B8>底网 + 渐变面 + 轮廓线\n合入单网格 · 1 DrawCall</color>";
                }
            }
        }

        private void RefreshHeroLevelTextZeroGc()
        {
            if (m_ExpLevelText == null) return;
            m_LevelLabelBuf[0] = 'L';
            m_LevelLabelBuf[1] = 'v';
            m_LevelLabelBuf[2] = '.';
            int len = 3 + ZMZeroGcFormatter.WriteInt(m_LevelLabelBuf, 3, m_HeroExpLevel, false);
            m_ExpLevelText.SetCharArray(m_LevelLabelBuf, 0, len);
        }

        private void OnHitboxOverlayChanged(bool enabled)
        {
            UpdateHitboxToggleVisual(enabled);
        }

        private void UpdateHitboxToggleVisual(bool enabled)
        {
            if (m_ToggleHitboxOverlayBg != null)
            {
                m_ToggleHitboxOverlayBg.color = enabled ? ColHitboxOn : ColTabInactive;
            }
            if (m_ToggleHitboxOverlayLabel != null)
            {
                m_ToggleHitboxOverlayLabel.text = enabled ? "隐藏实时热区" : "显示实时热区";
            }
        }

        private void UpdateRedDotStatus()
        {
            if (m_RedDotStatusText == null) return;
            int equip = ZMUIKitServices.RedDots.GetCount("Main/Bag/Equip");
            int mat = ZMUIKitServices.RedDots.GetCount("Main/Bag/Material");
            int total = ZMUIKitServices.RedDots.GetCount("Main/Bag");
            m_RedDotStatusText.text = $"Trie 汇总：装备 {equip} + 材料 {mat} -> 背包总红点 {total} (超 99 自动显示 99+)";
        }

        private void UpdateArabicStatus()
        {
            if (m_ArabicStatusText == null) return;
            string rtlState = m_ArabicShapingEnabled ? "阿语连字 + BiDi: ON" : "原始逻辑序: OFF";
            string outlineState = m_SoloOutlineEnabled ? "连笔外描边 (双Pass): ON (连笔贯通·兄弟零污染)" : "纯外描边: OFF";
            m_ArabicStatusText.text = $"{rtlState}  |  {outlineState}";
        }

        private void RefreshInitialVisuals()
        {
            if (m_GoldText != null)
            {
                m_GoldText.SetAbbreviated(m_GoldAmount, ZMAbbrevLocale.ChineseSimplified, 1);
            }
            if (m_CountdownText != null)
            {
                m_CountdownText.SetCountdown(Mathf.CeilToInt(m_CountdownRemaining), ZMTimeFormat.HHMMSS);
            }
            UpdateGestureStatus("点击或按住下方按钮体验手势交互");
            UpdateSdfStatus();
            UpdateGraphemeCounter();
            RefreshChatPreview();
        }

        private void UpdateGestureStatus(string lastAction)
        {
            if (m_GestureStatusText == null) return;
            int blocked = Mathf.Max(0, m_CooldownRawClickCount - m_CooldownAcceptedCount);
            m_GestureStatusText.text =
                $"{lastAction}  |  触发 {m_CooldownAcceptedCount} 次 · 拦截 {blocked} 次 · Lv.{m_UpgradeLevel}";
        }

        private void ApplyRadiusPreset(int preset)
        {
            if (m_SdfAsymImage == null || m_SdfPillImage == null) return;

            switch (preset)
            {
                case 0:
                    m_SdfAsymImage.CornerRadii = new Vector4(28f, 4f, 28f, 4f);
                    m_SdfPillImage.SetCornerRadii(32f);
                    break;
                case 1:
                    m_SdfAsymImage.SetCornerRadii(22f);
                    m_SdfPillImage.SetCornerRadii(16f);
                    break;
                case 2:
                    m_SdfAsymImage.CornerRadii = new Vector4(30f, 0f, 0f, 30f);
                    m_SdfPillImage.CornerRadii = new Vector4(4f, 30f, 4f, 30f);
                    break;
                default:
                    m_SdfAsymImage.SetCornerRadii(2f);
                    m_SdfPillImage.SetCornerRadii(4f);
                    break;
            }
        }

        private void UpdateSdfStatus()
        {
            if (m_SdfStatusText == null) return;
            string modeLabel = m_IsGrayscale ? "已置灰 (Grayscale=1)" : "全彩 (Grayscale=0)";
            int matA = m_SdfCircleImage != null && m_SdfCircleImage.defaultMaterial != null
                ? m_SdfCircleImage.defaultMaterial.GetInstanceID() : 0;
            int matB = m_SdfAsymImage != null && m_SdfAsymImage.defaultMaterial != null
                ? m_SdfAsymImage.defaultMaterial.GetInstanceID() : 0;
            string batchNote = (matA != 0 && matA == matB)
                ? $"共享材质ID={matA} (1 DrawCall 合批)"
                : "单 Pass SDF 材质";

            m_SdfStatusText.text = $"状态：{modeLabel} · 预设 #{m_RadiusPresetIndex + 1} · {batchNote}";
        }

        private void UpdateGraphemeCounter()
        {
            if (m_GraphemeCountText == null || m_ChatInput == null) return;
            int count = m_ChatInput.GetGraphemeCount();
            int limit = m_ChatInput.SafeGraphemeLimit;
            m_GraphemeCountText.text = $"{count} / {limit}";
        }

        private void HandleSendChat()
        {
            if (m_ChatInput == null) return;
            string msg = m_ChatInput.text;
            if (string.IsNullOrWhiteSpace(msg)) return;

            m_ChatLines.Add($"我：{msg}");
            while (m_ChatLines.Count > 4)
            {
                m_ChatLines.RemoveAt(0);
            }

            m_ChatInput.SetTextSafe(string.Empty);
            UpdateGraphemeCounter();
            RefreshChatPreview();

            if (m_EmojiPickerPanel != null && m_EmojiPickerPanel.activeSelf)
            {
                m_EmojiPickerPanel.SetActive(false);
            }
        }

        private void QuitDemo()
        {
            Debug.Log("[ZMUIKitShowcaseDemo] QuitDemo invoked.");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void RefreshChatPreview()
        {
            if (m_ChatPreviewText == null) return;
            m_ChatPreviewText.text = string.Join("\n", m_ChatLines);
        }

        private void LogStartupDiagnostics()
        {
            Shader sdf = ZMMaterialPool.GetSdfShader();
            TMP_SpriteAsset lite = ZMEmojiService.GetDefaultSpriteAsset();
            int emojiCount = lite != null && lite.spriteCharacterTable != null ? lite.spriteCharacterTable.Count : 0;
            bool emojiMatValid = lite != null && lite.material != null && lite.material.shader != null;
            string fallbackName = m_RuntimeOsFallbackAsset != null ? m_RuntimeOsFallbackAsset.name : "none";

            Debug.Log(
                $"[ZMUIKitShowcaseDemo] Startup OK | Screen={Screen.width}x{Screen.height} SafeArea={Screen.safeArea} | " +
                $"SDFShader={(sdf != null ? sdf.name : "MISSING")} | " +
                $"EmojiLite={emojiCount} matValid={emojiMatValid} | " +
                $"DynamicCjkFallback={fallbackName}");
        }

        private void EnsureRuntimeCjkFallback()
        {
            if (m_DemoCjkFont == null || m_RuntimeOsFallbackAsset != null) return;
            if (TMP_Settings.instance == null || Shader.Find("TextMeshPro/Mobile/Distance Field") == null) return;

            string chosenPath = FindBestOsCjkFontPath();
            if (!string.IsNullOrEmpty(chosenPath) && TryAttachDynamicFallbackFromPath(chosenPath))
            {
                return;
            }

            string[] osNames = Font.GetOSInstalledFontNames();
            if (osNames == null || osNames.Length == 0) return;

            var preferredNames = new List<string>(16);
            string[] explicitCandidates =
            {
                "Noto Sans CJK SC", "Noto Sans SC", "HarmonyOS Sans SC", "MiSans", "MiLanPro",
                "Droid Sans Fallback", "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", "Roboto", "sans-serif"
            };
            for (int i = 0; i < explicitCandidates.Length; i++)
            {
                preferredNames.Add(explicitCandidates[i]);
            }

            for (int i = 0; i < osNames.Length; i++)
            {
                string n = osNames[i];
                if (string.IsNullOrEmpty(n)) continue;
                if (n.IndexOf("CJK", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Hans", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("SC", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("MiSans", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("MiLan", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Harmony", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Droid", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Noto", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (!preferredNames.Contains(n)) preferredNames.Add(n);
                }
            }

            try
            {
                m_RuntimeOsCjkFont = Font.CreateDynamicFontFromOSFont(preferredNames.ToArray(), 44);
                if (m_RuntimeOsCjkFont != null)
                {
                    m_RuntimeOsFallbackAsset = TMP_FontAsset.CreateFontAsset(
                        m_RuntimeOsCjkFont,
                        44,
                        5,
                        GlyphRenderMode.SDFAA,
                        1024,
                        1024,
                        AtlasPopulationMode.Dynamic,
                        enableMultiAtlasSupport: true);

                    if (m_RuntimeOsFallbackAsset != null)
                    {
                        m_RuntimeOsFallbackAsset.name = "RuntimeOS_CJK_DynamicFallback";
                        AttachFallbackToDemoFont(m_RuntimeOsFallbackAsset);
                        Debug.Log("[ZMUIKitShowcaseDemo] Runtime CJK fallback attached via OS font family name.");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ZMUIKitShowcaseDemo] OS family CJK fallback skipped: " + ex.Message);
            }
        }

        private string FindBestOsCjkFontPath()
        {
            string[] directAndroidPaths =
            {
                "/system/fonts/NotoSansCJK-Regular.ttc",
                "/system/fonts/NotoSansSC-Regular.otf",
                "/system/fonts/HarmonyOS_Sans_SC_Regular.ttf",
                "/system/fonts/MiSans-Regular.ttf",
                "/system/fonts/MiLanProVF.ttf",
                "/system/fonts/DroidSansFallback.ttf"
            };
            for (int i = 0; i < directAndroidPaths.Length; i++)
            {
                if (File.Exists(directAndroidPaths[i]))
                {
                    return directAndroidPaths[i];
                }
            }

            string[] paths = Font.GetPathsToOSFonts();
            if (paths == null || paths.Length == 0) return null;

            string[] preferred =
            {
                "NotoSansCJK", "NotoSansSC", "HarmonyOS", "MiSans", "MiLanPro", "DroidSansFallback",
                "Hiragino Sans GB", "STHeiti", "PingFang", "Arial Unicode", "msyh", "simhei", "CJK", "Hans"
            };

            for (int p = 0; p < preferred.Length; p++)
            {
                for (int i = 0; i < paths.Length; i++)
                {
                    if (!string.IsNullOrEmpty(paths[i])
                        && paths[i].IndexOf(preferred[p], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return paths[i];
                    }
                }
            }

            return null;
        }

        private bool TryAttachDynamicFallbackFromPath(string fontPath)
        {
            try
            {
                Font f = new Font(fontPath);
                TMP_FontAsset fa = TMP_FontAsset.CreateFontAsset(
                    f,
                    44,
                    5,
                    GlyphRenderMode.SDFAA,
                    1024,
                    1024,
                    AtlasPopulationMode.Dynamic,
                    enableMultiAtlasSupport: true);

                if (fa != null)
                {
                    m_RuntimeOsCjkFont = f;
                    m_RuntimeOsFallbackAsset = fa;
                    fa.name = "RuntimeOS_CJK_" + Path.GetFileNameWithoutExtension(fontPath);
                    AttachFallbackToDemoFont(fa);
                    Debug.Log($"[ZMUIKitShowcaseDemo] Runtime CJK fallback attached from path: {fontPath}");
                    return true;
                }

                Destroy(f);
                return false;
            }
            catch
            {
                return false;
            }
        }

        private void AttachFallbackToDemoFont(TMP_FontAsset fallback)
        {
            m_DemoCjkFont.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
            if (!m_DemoCjkFont.fallbackFontAssetTable.Contains(fallback))
            {
                m_DemoCjkFont.fallbackFontAssetTable.Add(fallback);
            }
        }
    }
}
