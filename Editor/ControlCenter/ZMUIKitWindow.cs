using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using ZM.UIKit.Core;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Five single-responsibility workspace tabs in the left sidebar of <see cref="ZMUIKitWindow"/>.
    /// </summary>
    public enum ZMUIKitWorkspaceTab
    {
        Interaction = 0,
        Globalization = 1,
        Profiler = 2,
        AssetBaker = 3,
        MigrationAndSkill = 4
    }

    internal enum ZMUIKitBannerTone
    {
        Accent = 0,
        Success = 1,
        Warning = 2,
        Danger = 3
    }

    /// <summary>
    /// Flagship commercial UI Toolkit Control Center for ZMUIKit v1.1.0,
    /// benchmarked against ZMDebugKit's Deep Graphite-Blue visual hierarchy and 60fps transition system.
    /// Strictly isolated inside <c>ZM.UIKit.Editor</c> (zero cross-package references, zero IMGUI splicing).
    /// </summary>
    public sealed partial class ZMUIKitWindow : EditorWindow
    {
        public const string ControlCenterMenuPath = "ZM/ZMUIKit/控制中心 (Control Center)";
        public const string PackageVersionLabel = "v1.1.0";
        public const int CommercialComponentCount = 22;

        private const float NavItemHeight = 40f;
        private const float NavItemPitch = 46f; // 40px item + 6px marginBottom

        private readonly struct NavSpec
        {
            public readonly ZMUIKitWorkspaceTab Tab;
            public readonly string Title;
            public readonly ZMUIKitIconKind Icon;

            public NavSpec(ZMUIKitWorkspaceTab tab, string title, ZMUIKitIconKind icon)
            {
                Tab = tab;
                Title = title;
                Icon = icon;
            }
        }

        private static readonly NavSpec[] s_NavSpecs =
        {
            new NavSpec(ZMUIKitWorkspaceTab.Interaction,       "交互与热区",     ZMUIKitIconKind.Interaction),
            new NavSpec(ZMUIKitWorkspaceTab.Globalization,     "全球化与混排",   ZMUIKitIconKind.Globe),
            new NavSpec(ZMUIKitWorkspaceTab.Profiler,          "性能与规范巡检", ZMUIKitIconKind.Activity),
            new NavSpec(ZMUIKitWorkspaceTab.AssetBaker,        "资产烘焙中心",   ZMUIKitIconKind.Layers),
            new NavSpec(ZMUIKitWorkspaceTab.MigrationAndSkill, "迁移与 AI 技能", ZMUIKitIconKind.Migration)
        };

        [SerializeField] private ZMUIKitWorkspaceTab m_ActiveTab = ZMUIKitWorkspaceTab.Interaction;
        [SerializeField] private int m_ProfilerSubTab;
        [SerializeField] private int m_BakerSubTab;

        private readonly ZMUIKitMotion m_Motion = new ZMUIKitMotion();

        private VisualElement m_Root;
        private VisualElement m_HeaderRightHost;
        private VisualElement m_ToastWrap;
        private VisualElement m_ToastCard;
        private VisualElement m_ToastStrip;
        private ZMUIKitVectorIcon m_ToastIcon;
        private Label m_ToastLabel;

        private VisualElement m_NavContainer;
        private VisualElement m_NavSlider;
        private VisualElement[] m_NavItems;
        private ZMUIKitVectorIcon[] m_NavIcons;
        private VisualElement m_SidebarHitboxDot;
        private Label m_SidebarHitboxLabel;

        private ScrollView m_MainScroll;
        private VisualElement m_PageStage;

        private VisualElement m_FooterStatusDot;
        private Label m_FooterStatusLabel;

        private float m_CurrentNavSliderTop;
        private double m_SavedFeedbackUntil;
        private bool m_IsUpdatingFromInternal;
        private SettingsSnapshot m_LastSnapshot;

        public int ActiveTweenCount => m_Motion.ActiveCount;
        public float NavSliderTop => m_CurrentNavSliderTop;

        private struct SettingsSnapshot : IEquatable<SettingsSnapshot>
        {
            public bool ShowHitboxes;
            public float HitExpansion;
            public float PressedScale;
            public Color ValidColor;
            public Color RedundantColor;
            public Color VisualBoundsColor;
            public float BorderWidth;
            public float FillAlpha;
            public ZMRtlArabicGlobalPolicy RtlPolicy;

            public static SettingsSnapshot Capture(ZMUIKitSettings asset)
            {
                if (asset == null)
                {
                    return new SettingsSnapshot
                    {
                        ShowHitboxes = ZMUIKitSettings.ShowRaycastHitboxes,
                        HitExpansion = ZMUIKitSettings.DefaultButtonHitExpansion,
                        PressedScale = ZMUIKitSettings.DefaultButtonPressedScale,
                        ValidColor = ZMUIKitSettings.DefaultValidHitboxColor,
                        RedundantColor = ZMUIKitSettings.DefaultRedundantRaycastColor,
                        VisualBoundsColor = ZMUIKitSettings.DefaultVisualBoundsColor,
                        BorderWidth = ZMUIKitSettings.DefaultHitboxBorderWidth,
                        FillAlpha = ZMUIKitSettings.DefaultHitboxFillAlpha,
                        RtlPolicy = ZMUIKitSettings.RtlArabicSupport
                    };
                }

                return new SettingsSnapshot
                {
                    ShowHitboxes = ZMUIKitSettings.ShowRaycastHitboxes,
                    HitExpansion = asset.DefaultButtonHitExpansionPersisted,
                    PressedScale = asset.DefaultButtonPressedScalePersisted,
                    ValidColor = asset.ValidHitboxColor,
                    RedundantColor = asset.RedundantRaycastColor,
                    VisualBoundsColor = asset.VisualBoundsColor,
                    BorderWidth = asset.HitboxBorderWidth,
                    FillAlpha = asset.HitboxFillAlpha,
                    RtlPolicy = ZMUIKitSettings.RtlArabicSupport
                };
            }

            public bool Equals(SettingsSnapshot other)
            {
                return ShowHitboxes == other.ShowHitboxes
                    && Mathf.Approximately(HitExpansion, other.HitExpansion)
                    && Mathf.Approximately(PressedScale, other.PressedScale)
                    && ValidColor == other.ValidColor
                    && RedundantColor == other.RedundantColor
                    && VisualBoundsColor == other.VisualBoundsColor
                    && Mathf.Approximately(BorderWidth, other.BorderWidth)
                    && Mathf.Approximately(FillAlpha, other.FillAlpha)
                    && RtlPolicy == other.RtlPolicy;
            }
        }

        [MenuItem(ControlCenterMenuPath, false, 0)]
        public static void Open()
        {
            OpenWindow();
        }

        public static ZMUIKitWindow OpenWindow()
        {
            ZMUIKitWindow win = GetWindow<ZMUIKitWindow>("ZMUIKit Control Center");
            win.titleContent = new GUIContent("ZMUIKit Control Center");
            win.minSize = new Vector2(960f, 620f);
            win.Show();
            return win;
        }

        public ZMUIKitWorkspaceTab ActiveTab => m_ActiveTab;

        public void SelectWorkspace(ZMUIKitWorkspaceTab tab)
        {
            int prevIndex = (int)m_ActiveTab;
            int nextIndex = (int)tab;
            bool tabChanged = prevIndex != nextIndex;
            m_ActiveTab = tab;

            if (tab == ZMUIKitWorkspaceTab.Profiler)
            {
                EnsureProfilerWorkbenchReady();
                m_ProfilerWorkbench.RefreshAuditData();
            }

            UpdateSidebarSelectionVisuals(animate: tabChanged);
            RebuildHeaderRightChips();
            UpdateFooterStatus();
            RebuildMainWorkspace(animateEntrance: true, slideDirection: nextIndex >= prevIndex ? 1f : -1f);
        }

        public void FlushAnimationsImmediate()
        {
            m_Motion.CompleteAllImmediate();
        }

        private void OnEnable()
        {
            m_Motion.BindHost(this);
            ZMUIProfilerWindow.RegisterSceneGuiConsumer();
            EnsureProfilerWorkbenchReady();
            m_ProfilerWorkbench.OnDataChanged -= OnProfilerWorkbenchDataChanged;
            m_ProfilerWorkbench.OnDataChanged += OnProfilerWorkbenchDataChanged;

            ZMUIKitSettings.OnShowRaycastHitboxesChanged -= OnExternalHitboxToggleChanged;
            ZMUIKitSettings.OnShowRaycastHitboxesChanged += OnExternalHitboxToggleChanged;
            ZMUIKitSettings.OnRtlArabicSupportChanged -= OnExternalRtlPolicyChanged;
            ZMUIKitSettings.OnRtlArabicSupportChanged += OnExternalRtlPolicyChanged;
            ZMUIKitSettings.OnAssetValidatedInEditor -= OnExternalAssetValidated;
            ZMUIKitSettings.OnAssetValidatedInEditor += OnExternalAssetValidated;
            Undo.undoRedoPerformed -= OnUndoRedoPerformed;
            Undo.undoRedoPerformed += OnUndoRedoPerformed;
        }

        private void OnDisable()
        {
            m_Motion.Clear();
            ZMUIKitSettings.OnShowRaycastHitboxesChanged -= OnExternalHitboxToggleChanged;
            ZMUIKitSettings.OnRtlArabicSupportChanged -= OnExternalRtlPolicyChanged;
            ZMUIKitSettings.OnAssetValidatedInEditor -= OnExternalAssetValidated;
            Undo.undoRedoPerformed -= OnUndoRedoPerformed;

            if (m_ProfilerWorkbench != null)
            {
                m_ProfilerWorkbench.OnDataChanged -= OnProfilerWorkbenchDataChanged;
            }
            ZMUIProfilerWindow.UnregisterSceneGuiConsumer();
            DisposeAssetBakerResources();
        }

        private void OnFocus()
        {
            SyncExternalSettingsIfChanged(force: false);
        }

        private void OnInspectorUpdate()
        {
            if (m_SavedFeedbackUntil > 0 && EditorApplication.timeSinceStartup >= m_SavedFeedbackUntil)
            {
                m_SavedFeedbackUntil = 0;
                RebuildHeaderRightChips();
                UpdateFooterStatus();
            }

            SyncExternalSettingsIfChanged(force: false);
        }

        private void OnExternalHitboxToggleChanged(bool _)
        {
            SyncExternalSettingsIfChanged(force: true);
        }

        private void OnExternalRtlPolicyChanged(ZMRtlArabicGlobalPolicy _)
        {
            SyncExternalSettingsIfChanged(force: true);
        }

        private void OnExternalAssetValidated(bool _)
        {
            EditorApplication.delayCall += () =>
            {
                if (this != null)
                {
                    SyncExternalSettingsIfChanged(force: true);
                }
            };
        }

        private void OnUndoRedoPerformed()
        {
            SyncExternalSettingsIfChanged(force: true);
        }

        private void SyncExternalSettingsIfChanged(bool force)
        {
            if (m_IsUpdatingFromInternal || m_Root == null) return;
            ZMUIKitSettings asset = ZMUIKitSettingsEditor.LoadOrCreateSettingsAsset();
            SettingsSnapshot current = SettingsSnapshot.Capture(asset);
            if (!force && current.Equals(m_LastSnapshot)) return;

            m_LastSnapshot = current;
            if (m_ActiveTab == ZMUIKitWorkspaceTab.Interaction || m_ActiveTab == ZMUIKitWorkspaceTab.Globalization)
            {
                RebuildMainWorkspace(animateEntrance: false);
            }
            RebuildHeaderRightChips();
            UpdateSidebarQuickActionStates();
            UpdateFooterStatus();
        }

        public void CreateGUI()
        {
            m_Motion.Clear();
            m_Motion.BindHost(this);
            rootVisualElement.Clear();

            StyleSheet sheet = ZMUIKitEditorStyle.LoadStyleSheet();
            if (sheet != null)
            {
                rootVisualElement.styleSheets.Add(sheet);
            }

            m_Root = new VisualElement { name = "zmuikit-control-center-root" };
            m_Root.AddToClassList("zmui-root");
            m_Root.focusable = true;
            ZMUIKitEditorStyle.ApplyUnifiedCjkFont(rootVisualElement);
            ZMUIKitEditorStyle.ApplyUnifiedCjkFont(m_Root);

            rootVisualElement.Add(m_Root);

            // 1. 62px Deep Graphite-Blue Commercial Header
            m_Root.Add(BuildHeaderBar());

            // 2. Main Split Body: 206px Sidebar (sliding indicator + quick actions) + Main Viewport
            var body = new VisualElement();
            body.AddToClassList("zmui-body");

            body.Add(BuildSidebar());

            var viewportCol = new VisualElement();
            viewportCol.AddToClassList("zmui-viewport-col");

            viewportCol.Add(BuildToastHost());

            m_MainScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "zmuikit-main-scroll",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden
            };
            m_MainScroll.AddToClassList("zmui-main-scroll");

            m_PageStage = new VisualElement { name = "zmuikit-page-stage" };
            m_PageStage.AddToClassList("zmui-page-stage");
            m_MainScroll.Add(m_PageStage);

            viewportCol.Add(m_MainScroll);
            body.Add(viewportCol);
            m_Root.Add(body);

            // 3. 50px Fixed Bottom Status & Action Footer
            m_Root.Add(BuildFooterBar());

            ZMUIKitSettings asset = ZMUIKitSettingsEditor.LoadOrCreateSettingsAsset();
            m_LastSnapshot = SettingsSnapshot.Capture(asset);

            UpdateSidebarSelectionVisuals(animate: false);
            UpdateSidebarQuickActionStates();
            RebuildHeaderRightChips();
            UpdateFooterStatus();
            RebuildMainWorkspace(animateEntrance: true, slideDirection: 1f);
        }

        private VisualElement BuildHeaderBar()
        {
            var header = new VisualElement { name = "zmuikit-header" };
            header.AddToClassList("zmui-header");

            var left = new VisualElement();
            left.AddToClassList("zmui-row");

            var logoBox = new VisualElement { name = "zmuikit-logo-box" };
            logoBox.AddToClassList("zmui-logo-box");
            logoBox.Add(new ZMUIKitVectorIcon(ZMUIKitIconKind.BrandLogo, ZMUIKitEditorStyle.AccentTextColor, 18f, 1.8f));
            left.Add(logoBox);

            var titleCol = new VisualElement();
            var topLine = new VisualElement();
            topLine.AddToClassList("zmui-row");

            var title = new Label("ZMUIKit 控制中心") { name = "zmuikit-brand-title" };
            title.AddToClassList("zmui-brand-title");
            topLine.Add(title);

            var verChip = new Label(PackageVersionLabel) { name = "zmuikit-version-badge" };
            verChip.AddToClassList("zmui-version-badge");
            topLine.Add(verChip);
            titleCol.Add(topLine);

            var sub = new Label("商业级原子 UI 工作台 · 单一数据源实时双向同步 · 零跨包耦合");
            sub.AddToClassList("zmui-brand-subtitle");
            titleCol.Add(sub);

            left.Add(titleCol);
            header.Add(left);

            m_HeaderRightHost = new VisualElement { name = "zmuikit-header-chips" };
            m_HeaderRightHost.AddToClassList("zmui-row");
            header.Add(m_HeaderRightHost);

            return header;
        }

        private VisualElement BuildSidebar()
        {
            var sidebar = new VisualElement { name = "zmuikit-sidebar" };
            sidebar.AddToClassList("zmui-sidebar");

            // Upper navigation stack with persistent gliding highlight slider behind the 5 nav items
            var navStack = new VisualElement { name = "zmuikit-nav-stack" };
            navStack.AddToClassList("zmui-nav-stack");

            m_NavSlider = new VisualElement
            {
                name = "zmuikit-nav-slider",
                pickingMode = PickingMode.Ignore
            };
            m_NavSlider.AddToClassList("zmui-nav-slider");
            var sliderBar = new VisualElement { pickingMode = PickingMode.Ignore };
            sliderBar.AddToClassList("zmui-nav-slider-bar");
            m_NavSlider.Add(sliderBar);
            navStack.Add(m_NavSlider);

            m_NavContainer = new VisualElement { name = "zmuikit-nav-list" };
            m_NavItems = new VisualElement[s_NavSpecs.Length];
            m_NavIcons = new ZMUIKitVectorIcon[s_NavSpecs.Length];

            for (int i = 0; i < s_NavSpecs.Length; i++)
            {
                NavSpec spec = s_NavSpecs[i];
                var item = new VisualElement { name = $"zmuikit-nav-tab-{i}" };
                item.AddToClassList("zmui-nav-item");

                ZMUIKitWorkspaceTab targetTab = spec.Tab;
                item.RegisterCallback<ClickEvent>(_ => SelectWorkspace(targetTab));

                var icon = new ZMUIKitVectorIcon(spec.Icon, ZMUIKitEditorStyle.MutedIconColor, 16f, 1.75f);
                icon.style.marginRight = 10;
                item.Add(icon);

                var titleLbl = new Label(spec.Title);
                titleLbl.AddToClassList("zmui-nav-title");
                item.Add(titleLbl);

                m_NavItems[i] = item;
                m_NavIcons[i] = icon;
                m_NavContainer.Add(item);
            }

            navStack.Add(m_NavContainer);
            sidebar.Add(navStack);

            // Bottom quick-action strip (inspired by ZMDebugKit sidebar quick actions)
            var bottomGroup = new VisualElement();
            var quickBox = new VisualElement { name = "zmuikit-sidebar-quick" };
            quickBox.AddToClassList("zmui-sidebar-quick");

            var quickTitle = new Label("快捷动作");
            quickTitle.AddToClassList("zmui-quick-title");
            quickBox.Add(quickTitle);

            quickBox.Add(CreateSidebarQuickButton(
                "定位配置文件",
                ZMUIKitIconKind.Folder,
                () =>
                {
                    ZMUIKitSettingsEditor.SelectSettingsAssetMenu();
                    ShowToast("已在 Project 窗口定位 ZMUIKitSettings.asset", ZMUIKitBannerTone.Accent);
                },
                out _,
                out _));

            quickBox.Add(CreateSidebarQuickButton(
                "实时点击热区",
                ZMUIKitIconKind.Interaction,
                () =>
                {
                    bool next = !ZMUIKitSettings.ShowRaycastHitboxes;
                    m_IsUpdatingFromInternal = true;
                    try
                    {
                        ZMUIKitSettingsEditor.SetShowRaycastHitboxes(next);
                        m_LastSnapshot = SettingsSnapshot.Capture(ZMUIKitSettingsEditor.LoadOrCreateSettingsAsset());
                    }
                    finally
                    {
                        m_IsUpdatingFromInternal = false;
                    }
                    UpdateSidebarQuickActionStates();
                    if (m_ActiveTab == ZMUIKitWorkspaceTab.Interaction || m_ActiveTab == ZMUIKitWorkspaceTab.Profiler)
                    {
                        RebuildMainWorkspace(animateEntrance: false);
                    }
                    ShowToast(next ? "已开启全局实时点击热区" : "已关闭全局实时点击热区（0 开销）",
                        next ? ZMUIKitBannerTone.Success : ZMUIKitBannerTone.Accent);
                },
                out m_SidebarHitboxDot,
                out m_SidebarHitboxLabel,
                withStatusDot: true));

            quickBox.Add(CreateSidebarQuickButton(
                "Project Settings",
                ZMUIKitIconKind.Sliders,
                () => ZMUIKitSettingsEditor.OpenSettingsMenu(),
                out _,
                out _));

            bottomGroup.Add(quickBox);

            var brandMark = new Label($"ZM Series · ZMUIKit {PackageVersionLabel}")
            {
                name = "zmuikit-sidebar-brand"
            };
            brandMark.AddToClassList("zmui-sidebar-brand");
            bottomGroup.Add(brandMark);

            sidebar.Add(bottomGroup);
            return sidebar;
        }

        private static VisualElement CreateSidebarQuickButton(
            string label,
            ZMUIKitIconKind iconKind,
            Action onClick,
            out VisualElement statusDot,
            out Label labelElement,
            bool withStatusDot = false)
        {
            statusDot = null;
            var btn = new VisualElement();
            btn.AddToClassList("zmui-quick-btn");
            btn.RegisterCallback<ClickEvent>(_ => onClick?.Invoke());

            var icon = new ZMUIKitVectorIcon(iconKind, ZMUIKitEditorStyle.MutedIconColor, 14f, 1.6f);
            icon.style.marginRight = 8;
            btn.Add(icon);

            labelElement = new Label(label) { pickingMode = PickingMode.Ignore };
            labelElement.AddToClassList("zmui-quick-label");
            btn.Add(labelElement);

            if (withStatusDot)
            {
                statusDot = new VisualElement { pickingMode = PickingMode.Ignore };
                statusDot.AddToClassList("zmui-status-dot");
                statusDot.style.marginRight = 0;
                btn.Add(statusDot);
            }

            return btn;
        }

        private void UpdateSidebarQuickActionStates()
        {
            bool on = ZMUIKitSettings.ShowRaycastHitboxes;
            if (m_SidebarHitboxDot != null)
            {
                m_SidebarHitboxDot.style.backgroundColor = on
                    ? ZMUIKitEditorStyle.SuccessSolid
                    : ZMUIKitEditorStyle.MutedIconColor;
            }
            if (m_SidebarHitboxLabel != null)
            {
                m_SidebarHitboxLabel.text = on ? "热区显示：开" : "热区显示：关";
            }
        }

        private void UpdateSidebarSelectionVisuals(bool animate)
        {
            if (m_NavItems == null || m_NavSlider == null) return;
            int activeIdx = Mathf.Clamp((int)m_ActiveTab, 0, m_NavItems.Length - 1);

            for (int i = 0; i < m_NavItems.Length; i++)
            {
                bool active = i == activeIdx;
                m_NavItems[i].EnableInClassList("zmui-nav-item-active", active);
                if (m_NavIcons[i] != null)
                {
                    m_NavIcons[i].StrokeColor = active
                        ? ZMUIKitEditorStyle.AccentTextColor
                        : ZMUIKitEditorStyle.MutedIconColor;
                }
            }

            float targetTop = activeIdx * NavItemPitch;
            if (!animate)
            {
                m_Motion.Cancel("sidebar.nav.y");
                m_CurrentNavSliderTop = targetTop;
                m_NavSlider.style.top = targetTop;
            }
            else
            {
                m_Motion.TweenTo(
                    "sidebar.nav.y",
                    m_CurrentNavSliderTop,
                    targetTop,
                    duration: 0.20f,
                    ZMUIKitEase.EaseOutCubic,
                    y =>
                    {
                        m_CurrentNavSliderTop = y;
                        if (m_NavSlider != null)
                        {
                            m_NavSlider.style.top = y;
                        }
                    });
            }
        }

        private void RebuildHeaderRightChips()
        {
            if (m_HeaderRightHost == null) return;
            m_HeaderRightHost.Clear();

            // Capsule 1: 22 Commercial Components overview
            var componentsChip = new VisualElement { name = "zmuikit-components-chip" };
            componentsChip.AddToClassList("zmui-status-chip");
            componentsChip.tooltip = "22 项商业级原子与扩展组件（点击前往迁移与 AI 技能页）";
            componentsChip.RegisterCallback<ClickEvent>(_ => SelectWorkspace(ZMUIKitWorkspaceTab.MigrationAndSkill));

            var compDot = new VisualElement { pickingMode = PickingMode.Ignore };
            compDot.AddToClassList("zmui-status-dot");
            compDot.style.backgroundColor = ZMUIKitEditorStyle.AccentColor;
            componentsChip.Add(compDot);

            var countLbl = new Label($"{CommercialComponentCount} 商业组件") { pickingMode = PickingMode.Ignore };
            countLbl.AddToClassList("zmui-status-chip-text");
            componentsChip.Add(countLbl);
            m_HeaderRightHost.Add(componentsChip);

            // Capsule 2: Config Sync / One-Click Save
            ZMUIKitSettings asset = ZMUIKitSettings.GetOrLoadAsset();
            bool hasConfig = asset != null;
            bool justSaved = m_SavedFeedbackUntil > 0 && EditorApplication.timeSinceStartup < m_SavedFeedbackUntil;

            var saveChip = new VisualElement { name = "zmuikit-save-chip" };
            saveChip.AddToClassList("zmui-status-chip");
            saveChip.AddToClassList(hasConfig ? "zmui-chip-success" : "zmui-chip-warn");
            saveChip.tooltip = "点击立即保存 ZMUIKitSettings.asset 全局配置";
            saveChip.RegisterCallback<ClickEvent>(_ => SaveAllSettings());

            var statusDot = new VisualElement { pickingMode = PickingMode.Ignore };
            statusDot.AddToClassList("zmui-status-dot");
            statusDot.style.backgroundColor = hasConfig ? ZMUIKitEditorStyle.SuccessSolid : ZMUIKitEditorStyle.WarningSolid;
            saveChip.Add(statusDot);

            var statusLbl = new Label(justSaved ? "配置已保存" : (hasConfig ? "配置已同步" : "待初始化"))
            {
                pickingMode = PickingMode.Ignore
            };
            statusLbl.AddToClassList("zmui-status-chip-text");
            saveChip.Add(statusLbl);
            m_HeaderRightHost.Add(saveChip);
        }

        private VisualElement BuildToastHost()
        {
            m_ToastWrap = new VisualElement { name = "zmuikit-toast-bar" };
            m_ToastWrap.AddToClassList("zmui-toast-wrap");
            m_ToastWrap.style.display = DisplayStyle.None;

            m_ToastCard = new VisualElement();
            m_ToastCard.AddToClassList("zmui-alert");
            m_ToastCard.AddToClassList("zmui-alert-success");
            m_ToastCard.style.marginBottom = 0;

            m_ToastStrip = new VisualElement { pickingMode = PickingMode.Ignore };
            m_ToastStrip.AddToClassList("zmui-alert-strip");
            m_ToastStrip.style.backgroundColor = ZMUIKitEditorStyle.SuccessSolid;
            m_ToastCard.Add(m_ToastStrip);

            var left = new VisualElement { style = { flexShrink = 1 } };
            left.AddToClassList("zmui-row");

            m_ToastIcon = new ZMUIKitVectorIcon(ZMUIKitIconKind.ShieldCheck, ZMUIKitEditorStyle.SuccessSolid, 15f, 1.75f);
            m_ToastIcon.style.marginRight = 8;
            left.Add(m_ToastIcon);

            m_ToastLabel = new Label { name = "zmuikit-toast-label" };
            m_ToastLabel.AddToClassList("zmui-alert-text");
            left.Add(m_ToastLabel);
            m_ToastCard.Add(left);

            var closeBtn = new Button(HideToast) { text = "关闭" };
            closeBtn.AddToClassList("zmui-btn-mini");
            m_ToastCard.Add(closeBtn);

            m_ToastWrap.Add(m_ToastCard);
            return m_ToastWrap;
        }

        internal void ShowToast(string message, bool isWarning = false)
        {
            ShowToast(message, isWarning ? ZMUIKitBannerTone.Warning : ZMUIKitBannerTone.Success);
        }

        internal void ShowToast(string message, ZMUIKitBannerTone tone)
        {
            if (m_ToastWrap == null || m_ToastCard == null || m_ToastLabel == null) return;

            m_ToastCard.EnableInClassList("zmui-alert-accent", tone == ZMUIKitBannerTone.Accent);
            m_ToastCard.EnableInClassList("zmui-alert-success", tone == ZMUIKitBannerTone.Success);
            m_ToastCard.EnableInClassList("zmui-alert-warn", tone == ZMUIKitBannerTone.Warning);
            m_ToastCard.EnableInClassList("zmui-alert-danger", tone == ZMUIKitBannerTone.Danger);

            Color toneCol = GetBannerAccentColor(tone);
            m_ToastStrip.style.backgroundColor = toneCol;
            m_ToastIcon.StrokeColor = toneCol;
            m_ToastIcon.Kind = tone == ZMUIKitBannerTone.Success
                ? ZMUIKitIconKind.ShieldCheck
                : (tone == ZMUIKitBannerTone.Accent ? ZMUIKitIconKind.InfoCircle : ZMUIKitIconKind.Alert);

            m_ToastLabel.text = message;
            m_ToastWrap.style.display = DisplayStyle.Flex;

            m_Motion.Restart("toast.show", 0.18f, ZMUIKitEase.EaseOutCubic, t =>
            {
                if (m_ToastCard == null) return;
                m_ToastCard.style.opacity = Mathf.Lerp(0.15f, 1f, t);
                m_ToastCard.style.translate = new Translate(0f, Mathf.Lerp(-7f, 0f, t));
            });
        }

        private void HideToast()
        {
            m_Motion.Cancel("toast.show");
            if (m_ToastWrap != null)
            {
                m_ToastWrap.style.display = DisplayStyle.None;
            }
        }

        private VisualElement BuildFooterBar()
        {
            var footer = new VisualElement { name = "zmuikit-footer" };
            footer.AddToClassList("zmui-footer");

            var left = new VisualElement();
            left.AddToClassList("zmui-row");

            m_FooterStatusDot = new VisualElement { pickingMode = PickingMode.Ignore };
            m_FooterStatusDot.AddToClassList("zmui-status-dot");
            m_FooterStatusDot.style.width = 8;
            m_FooterStatusDot.style.height = 8;
            left.Add(m_FooterStatusDot);

            m_FooterStatusLabel = new Label { name = "zmuikit-footer-status" };
            m_FooterStatusLabel.AddToClassList("zmui-footer-status");
            left.Add(m_FooterStatusLabel);
            footer.Add(left);

            var right = new VisualElement();
            right.AddToClassList("zmui-row");

            Button locateBtn = CreateActionButton(
                "定位资产",
                primary: false,
                () =>
                {
                    ZMUIKitSettingsEditor.SelectSettingsAssetMenu();
                    ShowToast("已在 Project 窗口定位 ZMUIKitSettings.asset", ZMUIKitBannerTone.Accent);
                },
                ZMUIKitIconKind.Folder,
                small: true);
            locateBtn.style.marginRight = 8;
            right.Add(locateBtn);

            Button saveBtn = CreateActionButton(
                "保存配置",
                primary: true,
                SaveAllSettings,
                ZMUIKitIconKind.Check,
                small: true,
                elementName: "zmuikit-footer-save-btn");
            right.Add(saveBtn);

            footer.Add(right);
            return footer;
        }

        private void UpdateFooterStatus()
        {
            if (m_FooterStatusDot == null || m_FooterStatusLabel == null) return;
            ZMUIKitSettings asset = ZMUIKitSettings.GetOrLoadAsset();
            bool hasConfig = asset != null;
            bool justSaved = m_SavedFeedbackUntil > 0 && EditorApplication.timeSinceStartup < m_SavedFeedbackUntil;

            m_FooterStatusDot.style.backgroundColor = hasConfig
                ? ZMUIKitEditorStyle.SuccessSolid
                : ZMUIKitEditorStyle.WarningSolid;

            if (justSaved)
            {
                m_FooterStatusLabel.text = "配置资产已持久化写入磁盘 · 与 Project Settings 实时同步";
            }
            else if (hasConfig)
            {
                m_FooterStatusLabel.text = $"已同步 {AssetDatabase.GetAssetPath(asset)} · 热区 +{(int)asset.DefaultButtonHitExpansionPersisted}px · 缩放 {asset.DefaultButtonPressedScalePersisted:0.00}x";
            }
            else
            {
                m_FooterStatusLabel.text = "使用默认内存配置 · 点击右侧「保存配置」落盘";
            }
        }

        public void SaveAllSettings()
        {
            ZMUIKitSettings asset = ZMUIKitSettingsEditor.LoadOrCreateSettingsAsset();
            if (asset != null)
            {
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssetIfDirty(asset);
                AssetDatabase.SaveAssets();
                m_LastSnapshot = SettingsSnapshot.Capture(asset);
                m_SavedFeedbackUntil = EditorApplication.timeSinceStartup + 2.0;
                RebuildHeaderRightChips();
                UpdateFooterStatus();
                ShowToast($"配置已保存至 {AssetDatabase.GetAssetPath(asset)}", ZMUIKitBannerTone.Success);
            }
            else
            {
                ShowToast("未能加载或创建 ZMUIKitSettings.asset 配置文件", ZMUIKitBannerTone.Warning);
            }
        }

        private void RebuildMainWorkspace(bool animateEntrance = false, float slideDirection = 1f)
        {
            if (m_PageStage == null) return;
            m_PageStage.Clear();
            if (m_MainScroll != null)
            {
                m_MainScroll.scrollOffset = Vector2.zero;
            }

            switch (m_ActiveTab)
            {
                case ZMUIKitWorkspaceTab.Interaction:
                    BuildInteractionWorkspace(m_PageStage);
                    break;
                case ZMUIKitWorkspaceTab.Globalization:
                    BuildGlobalizationWorkspace(m_PageStage);
                    break;
                case ZMUIKitWorkspaceTab.Profiler:
                    BuildProfilerWorkspace(m_PageStage);
                    break;
                case ZMUIKitWorkspaceTab.AssetBaker:
                    BuildAssetBakerWorkspace(m_PageStage);
                    break;
                case ZMUIKitWorkspaceTab.MigrationAndSkill:
                    BuildMigrationAndSkillWorkspace(m_PageStage);
                    break;
            }

            if (animateEntrance)
            {
                PlayStageTransition(m_PageStage, "page.enter", 0.21f, 14f * slideDirection);
            }
            else
            {
                m_Motion.Cancel("page.enter");
                m_PageStage.style.opacity = 1f;
                m_PageStage.style.translate = new Translate(0f, 0f);
            }
        }

        private void PlayStageTransition(VisualElement target, string motionKey, float duration, float startOffsetX)
        {
            if (target == null) return;
            m_Motion.Restart(motionKey, duration, ZMUIKitEase.EaseOutCubic, t =>
            {
                if (target == null) return;
                target.style.opacity = Mathf.Lerp(0.28f, 1f, t);
                target.style.translate = new Translate(Mathf.Lerp(startOffsetX, 0f, t), 0f);
            });
        }

        // ==================== Commercial Shared UI Controls & Motion Factories ====================

        private static Color GetBannerAccentColor(ZMUIKitBannerTone tone)
        {
            switch (tone)
            {
                case ZMUIKitBannerTone.Success: return ZMUIKitEditorStyle.SuccessSolid;
                case ZMUIKitBannerTone.Warning: return ZMUIKitEditorStyle.WarningSolid;
                case ZMUIKitBannerTone.Danger:  return ZMUIKitEditorStyle.DangerSolid;
                default:                        return ZMUIKitEditorStyle.AccentColor;
            }
        }

        private static VisualElement CreateAlertBanner(
            string message,
            ZMUIKitBannerTone tone,
            ZMUIKitIconKind iconKind,
            string elementName = null)
        {
            var alert = new VisualElement();
            if (!string.IsNullOrEmpty(elementName)) alert.name = elementName;
            alert.AddToClassList("zmui-alert");
            switch (tone)
            {
                case ZMUIKitBannerTone.Success: alert.AddToClassList("zmui-alert-success"); break;
                case ZMUIKitBannerTone.Warning: alert.AddToClassList("zmui-alert-warn"); break;
                case ZMUIKitBannerTone.Danger:  alert.AddToClassList("zmui-alert-danger"); break;
                default:                        alert.AddToClassList("zmui-alert-accent"); break;
            }

            Color accentCol = GetBannerAccentColor(tone);
            var strip = new VisualElement { pickingMode = PickingMode.Ignore };
            strip.AddToClassList("zmui-alert-strip");
            strip.style.backgroundColor = accentCol;
            alert.Add(strip);

            var row = new VisualElement { style = { flexShrink = 1 } };
            row.AddToClassList("zmui-row");

            var icon = new ZMUIKitVectorIcon(iconKind, accentCol, 15f, 1.75f);
            icon.style.marginRight = 8;
            row.Add(icon);

            var lbl = new Label(message);
            lbl.AddToClassList("zmui-alert-text");
            row.Add(lbl);

            alert.Add(row);
            return alert;
        }

        private static VisualElement CreatePageHeader(string titleText, string descText, params VisualElement[] rightActions)
        {
            var wrap = new VisualElement();
            wrap.AddToClassList("zmui-page-header");

            var left = new VisualElement { style = { flexShrink = 1, marginRight = 16 } };
            var title = new Label(titleText);
            title.AddToClassList("zmui-page-title");
            left.Add(title);

            if (!string.IsNullOrEmpty(descText))
            {
                var desc = new Label(descText);
                desc.AddToClassList("zmui-page-desc");
                left.Add(desc);
            }
            wrap.Add(left);

            if (rightActions != null && rightActions.Length > 0)
            {
                var right = new VisualElement { style = { flexShrink = 0, marginTop = 2 } };
                right.AddToClassList("zmui-row");
                for (int i = 0; i < rightActions.Length; i++)
                {
                    if (rightActions[i] == null) continue;
                    if (i > 0) rightActions[i].style.marginLeft = 8;
                    right.Add(rightActions[i]);
                }
                wrap.Add(right);
            }

            return wrap;
        }

        private static VisualElement CreateSectionHeader(string titleText, string descText)
        {
            var wrap = new VisualElement();
            wrap.AddToClassList("zmui-section-header");

            var title = new Label(titleText);
            title.AddToClassList("zmui-section-title");
            wrap.Add(title);

            if (!string.IsNullOrEmpty(descText))
            {
                var desc = new Label(descText);
                desc.AddToClassList("zmui-section-desc");
                wrap.Add(desc);
            }
            return wrap;
        }

        private static VisualElement CreateCard(string title = null, string desc = null, VisualElement headerRight = null)
        {
            var card = new VisualElement();
            card.AddToClassList("zmui-card");

            if (!string.IsNullOrEmpty(title) || headerRight != null)
            {
                var head = new VisualElement();
                head.AddToClassList("zmui-card-head");

                var left = new VisualElement { style = { flexShrink = 1, marginRight = 12 } };
                if (!string.IsNullOrEmpty(title))
                {
                    var tLbl = new Label(title);
                    tLbl.AddToClassList("zmui-card-title");
                    left.Add(tLbl);
                }
                if (!string.IsNullOrEmpty(desc))
                {
                    var dLbl = new Label(desc);
                    dLbl.AddToClassList("zmui-section-desc");
                    left.Add(dLbl);
                }
                head.Add(left);

                if (headerRight != null)
                {
                    headerRight.style.flexShrink = 0;
                    head.Add(headerRight);
                }

                card.Add(head);
            }

            return card;
        }

        private static Button CreateActionButton(
            string label,
            bool primary,
            Action onClick,
            ZMUIKitIconKind? iconKind = null,
            bool small = false,
            string elementName = null,
            bool danger = false)
        {
            var btn = new Button(onClick);
            if (!string.IsNullOrEmpty(elementName)) btn.name = elementName;
            btn.AddToClassList("zmui-btn");
            if (primary) btn.AddToClassList("zmui-btn-primary");
            else if (danger) btn.AddToClassList("zmui-btn-danger");
            if (small) btn.AddToClassList("zmui-btn-sm");

            if (iconKind.HasValue)
            {
                Color iconCol = primary
                    ? Color.white
                    : (danger ? ZMUIKitEditorStyle.TextDanger : ZMUIKitEditorStyle.TextSecondary);
                var icon = new ZMUIKitVectorIcon(iconKind.Value, iconCol, small ? 12f : 13.5f, 1.75f);
                icon.style.alignSelf = Align.Center;
                icon.style.marginRight = 6;
                icon.style.marginTop = 0;
                icon.style.marginBottom = 0;
                btn.Add(icon);
            }

            var txt = new Label(label)
            {
                pickingMode = PickingMode.Ignore,
                style =
                {
                    fontSize = 12,
                    alignSelf = Align.Center,
                    unityTextAlign = TextAnchor.MiddleCenter,
                    marginTop = 0,
                    marginBottom = 0,
                    paddingTop = 0,
                    paddingBottom = 0,
                    color = primary ? Color.white : (danger ? ZMUIKitEditorStyle.TextDanger : ZMUIKitEditorStyle.TextLight),
                    unityFontStyleAndWeight = (primary || danger) ? FontStyle.Bold : FontStyle.Normal
                }
            };
            btn.Add(txt);
            return btn;
        }

        /// <summary>
        /// Creates a smooth 60fps animated pill toggle switch (knob glides smoothly &amp; track color interpolates).
        /// </summary>
        private VisualElement CreateAnimatedSwitch(
            bool initialValue,
            string motionKey,
            Action<bool> onChanged,
            string elementName = null)
        {
            bool state = initialValue;
            float animT = state ? 1f : 0f;

            var track = new VisualElement();
            if (!string.IsNullOrEmpty(elementName)) track.name = elementName;
            track.AddToClassList("zmui-switch");
            if (state) track.AddToClassList("zmui-switch-on");

            var knob = new VisualElement { pickingMode = PickingMode.Ignore };
            knob.AddToClassList("zmui-switch-knob");
            track.Add(knob);

            void ApplySwitchVisual(float t)
            {
                animT = t;
                knob.style.left = Mathf.Lerp(2f, 22f, t);
                track.style.backgroundColor = Color.Lerp(ZMUIKitEditorStyle.ToggleOffTrack, ZMUIKitEditorStyle.AccentColor, t);
                track.style.borderTopColor = Color.Lerp(ZMUIKitEditorStyle.ToggleOffBorder, ZMUIKitEditorStyle.AccentColor, t);
                track.style.borderBottomColor = Color.Lerp(ZMUIKitEditorStyle.ToggleOffBorder, ZMUIKitEditorStyle.AccentColor, t);
                track.style.borderLeftColor = Color.Lerp(ZMUIKitEditorStyle.ToggleOffBorder, ZMUIKitEditorStyle.AccentColor, t);
                track.style.borderRightColor = Color.Lerp(ZMUIKitEditorStyle.ToggleOffBorder, ZMUIKitEditorStyle.AccentColor, t);
            }

            ApplySwitchVisual(animT);

            track.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                state = !state;
                track.EnableInClassList("zmui-switch-on", state);
                m_Motion.TweenTo(
                    "sw." + motionKey,
                    animT,
                    state ? 1f : 0f,
                    0.15f,
                    ZMUIKitEase.SmoothStep,
                    ApplySwitchVisual);
                onChanged?.Invoke(state);
            });

            return track;
        }

        /// <summary>
        /// Creates a segmented control bar with a persistent smoothly-gliding cobalt capsule slider.
        /// Never recreates the bar on click so the capsule visibly slides across segments at 60fps.
        /// </summary>
        private VisualElement CreateAnimatedSegmentedControl(
            string groupName,
            string sliderName,
            string buttonNamePrefix,
            string motionKey,
            string[] labels,
            int initialIndex,
            Action<int, int> onSelected)
        {
            int count = labels.Length;
            int currentIdx = Mathf.Clamp(initialIndex, 0, count - 1);
            float currentSliderLeft = 3f;

            var group = new VisualElement { name = groupName };
            group.AddToClassList("zmui-seg-group");

            var slider = new VisualElement
            {
                name = sliderName,
                pickingMode = PickingMode.Ignore
            };
            slider.AddToClassList("zmui-seg-slider");
            group.Add(slider);

            var buttons = new Button[count];

            float ComputeSegmentWidth()
            {
                float totalW = group.layout.width;
                if (float.IsNaN(totalW) || totalW <= 8f) return 0f;
                return Mathf.Max(20f, (totalW - 6f) / count);
            }

            void SnapSliderToCurrent()
            {
                float segW = ComputeSegmentWidth();
                if (segW <= 0f) return;
                slider.style.width = segW;
                currentSliderLeft = 3f + currentIdx * segW;
                slider.style.left = currentSliderLeft;
            }

            group.RegisterCallback<GeometryChangedEvent>(_ => SnapSliderToCurrent());

            for (int i = 0; i < count; i++)
            {
                int idx = i;
                var btn = new Button(() =>
                {
                    if (idx == currentIdx) return;
                    int prevIdx = currentIdx;
                    currentIdx = idx;

                    for (int b = 0; b < count; b++)
                    {
                        buttons[b].EnableInClassList("zmui-seg-item-active", b == currentIdx);
                    }

                    float segW = ComputeSegmentWidth();
                    if (segW > 0f)
                    {
                        slider.style.width = segW;
                        float targetLeft = 3f + currentIdx * segW;
                        m_Motion.TweenTo(
                            motionKey,
                            currentSliderLeft,
                            targetLeft,
                            0.18f,
                            ZMUIKitEase.EaseOutCubic,
                            leftVal =>
                            {
                                currentSliderLeft = leftVal;
                                slider.style.left = leftVal;
                            });
                    }

                    onSelected?.Invoke(prevIdx, currentIdx);
                })
                {
                    text = labels[i],
                    name = $"{buttonNamePrefix}-{i}"
                };
                btn.AddToClassList("zmui-seg-item");
                if (i == currentIdx) btn.AddToClassList("zmui-seg-item-active");
                buttons[i] = btn;
                group.Add(btn);
            }

            return group;
        }

        private static VisualElement CreateSettingRow(
            string label,
            string hint,
            VisualElement control,
            bool isLast = false)
        {
            var row = new VisualElement();
            row.AddToClassList("zmui-setting-row");
            if (isLast) row.AddToClassList("zmui-setting-row-last");

            var left = new VisualElement();
            left.AddToClassList("zmui-setting-label-col");
            var l = new Label(label);
            l.AddToClassList("zmui-setting-label");
            left.Add(l);
            if (!string.IsNullOrEmpty(hint))
            {
                var h = new Label(hint);
                h.AddToClassList("zmui-setting-hint");
                left.Add(h);
            }
            row.Add(left);

            var right = new VisualElement();
            right.AddToClassList("zmui-setting-control-col");
            right.Add(control);
            row.Add(right);
            return row;
        }

        /// <summary>
        /// Upgrades a Unity <see cref="Slider"/> to a Filled Progress Slider:
        /// hides <c>#unity-dragger-border</c>, centers <c>#unity-dragger</c> on the 6px tracker,
        /// mounts <c>.zm-slider-fill</c> inside <c>#unity-tracker</c>, and returns an update callback
        /// that keeps fill percentage synced on both slider drag and companion field edits.
        /// </summary>
        internal static Action<float> AttachFilledSliderVisuals(Slider slider)
        {
            slider.AddToClassList("zmui-slider");
            VisualElement fill = SetupFilledSliderInternal(slider);

            void SyncFill(float val)
            {
                if (fill == null) return;
                float span = slider.highValue - slider.lowValue;
                float pct = span > 0.0001f ? Mathf.Clamp01((val - slider.lowValue) / span) * 100f : 0f;
                fill.style.width = Length.Percent(pct);
            }

            SyncFill(slider.value);
            slider.RegisterValueChangedCallback(evt => SyncFill(evt.newValue));
            return SyncFill;
        }

        /// <summary>
        /// Upgrades a Unity <see cref="SliderInt"/> to a Filled Progress Slider with the same
        /// concentric knob geometry, zero <c>#unity-dragger-border</c>, and live blue progress fill.
        /// </summary>
        internal static Action<int> AttachFilledIntSliderVisuals(SliderInt slider)
        {
            slider.AddToClassList("zmui-slider");
            VisualElement fill = SetupFilledSliderInternal(slider);

            void SyncFill(int val)
            {
                if (fill == null) return;
                float span = slider.highValue - slider.lowValue;
                float pct = span > 0.0001f ? Mathf.Clamp01((val - slider.lowValue) / span) * 100f : 0f;
                fill.style.width = Length.Percent(pct);
            }

            SyncFill(slider.value);
            slider.RegisterValueChangedCallback(evt => SyncFill(evt.newValue));
            return SyncFill;
        }

        private static VisualElement SetupFilledSliderInternal(VisualElement slider)
        {
            VisualElement draggerBorder = slider.Q("unity-dragger-border");
            if (draggerBorder != null)
            {
                draggerBorder.style.display = DisplayStyle.None;
                draggerBorder.style.opacity = 0f;
                draggerBorder.style.borderTopWidth = 0f;
                draggerBorder.style.borderBottomWidth = 0f;
                draggerBorder.style.borderLeftWidth = 0f;
                draggerBorder.style.borderRightWidth = 0f;
                draggerBorder.style.backgroundColor = Color.clear;
            }

            VisualElement dragger = slider.Q("unity-dragger");
            if (dragger != null)
            {
                dragger.style.top = Length.Percent(50f);
                dragger.style.marginTop = -7f;
            }

            VisualElement tracker = slider.Q("unity-tracker");
            if (tracker == null) return null;

            tracker.style.top = Length.Percent(50f);
            tracker.style.marginTop = -3f;
            tracker.style.height = 6f;
            tracker.style.overflow = Overflow.Hidden;

            VisualElement existingFill = tracker.Q("zm-slider-fill");
            if (existingFill != null) return existingFill;

            var fill = new VisualElement
            {
                name = "zm-slider-fill",
                pickingMode = PickingMode.Ignore
            };
            fill.AddToClassList("zm-slider-fill");
            tracker.Add(fill);
            return fill;
        }

        private static VisualElement CreatePathBrowseRow(
            string initialValue,
            Action<string> onValueChanged,
            Func<string> onBrowse,
            string fieldName = null,
            string browseBtnName = null)
        {
            var wrap = new VisualElement();
            wrap.AddToClassList("zmui-field-row");

            var field = new TextField { value = initialValue ?? string.Empty };
            if (!string.IsNullOrEmpty(fieldName)) field.name = fieldName;
            field.AddToClassList("zmui-input");
            field.AddToClassList("zmui-flex-field");
            field.style.marginRight = 8;
            field.RegisterValueChangedCallback(evt => onValueChanged?.Invoke(evt.newValue));
            wrap.Add(field);

            Button browseBtn = CreateActionButton(
                "浏览...",
                primary: false,
                () =>
                {
                    string picked = onBrowse?.Invoke();
                    if (!string.IsNullOrEmpty(picked))
                    {
                        field.SetValueWithoutNotify(picked);
                        onValueChanged?.Invoke(picked);
                    }
                },
                small: true,
                elementName: browseBtnName);
            browseBtn.style.flexShrink = 0;
            browseBtn.style.flexGrow = 0;
            wrap.Add(browseBtn);
            return wrap;
        }

        private VisualElement CreateToggleSettingRow(
            string label,
            string hint,
            bool initialValue,
            string motionKey,
            Action<bool> onChanged,
            bool isLast = false,
            string switchName = null)
        {
            var row = new VisualElement();
            row.AddToClassList("zmui-setting-row");
            row.AddToClassList("zmui-row-between");
            if (isLast) row.AddToClassList("zmui-setting-row-last");

            var textCol = new VisualElement { style = { flexShrink = 1, marginRight = 16 } };
            var l = new Label(label);
            l.AddToClassList("zmui-setting-label");
            textCol.Add(l);
            if (!string.IsNullOrEmpty(hint))
            {
                var h = new Label(hint);
                h.AddToClassList("zmui-setting-hint");
                textCol.Add(h);
            }
            row.Add(textCol);

            row.Add(CreateAnimatedSwitch(initialValue, motionKey, onChanged, switchName));
            return row;
        }

        private static VisualElement BuildModeOptionCard(
            string title,
            string desc,
            ZMUIKitIconKind iconKind,
            bool selected,
            string badgeText,
            string badgeClass,
            Action onClick,
            string elementName = null,
            VisualElement extraMiddleVisual = null)
        {
            var card = new VisualElement();
            if (!string.IsNullOrEmpty(elementName)) card.name = elementName;
            card.AddToClassList("zmui-mode-card");
            if (selected) card.AddToClassList("zmui-mode-card-selected");
            card.RegisterCallback<ClickEvent>(_ => onClick?.Invoke());

            var topContent = new VisualElement { pickingMode = PickingMode.Ignore };

            var headerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            headerRow.AddToClassList("zmui-row-between");

            var iconTitleRow = new VisualElement { pickingMode = PickingMode.Ignore };
            iconTitleRow.AddToClassList("zmui-row");

            var iconBox = new VisualElement { pickingMode = PickingMode.Ignore };
            iconBox.AddToClassList("zmui-mode-icon-box");
            iconBox.Add(new ZMUIKitVectorIcon(
                iconKind,
                selected ? ZMUIKitEditorStyle.AccentTextColor : ZMUIKitEditorStyle.TextMuted,
                16f,
                1.75f));
            iconTitleRow.Add(iconBox);

            var titleLbl = new Label(title) { pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("zmui-mode-title");
            iconTitleRow.Add(titleLbl);
            headerRow.Add(iconTitleRow);

            if (!string.IsNullOrEmpty(badgeText))
            {
                var badge = new Label(badgeText) { pickingMode = PickingMode.Ignore };
                badge.AddToClassList(string.IsNullOrEmpty(badgeClass) ? "zmui-badge-muted" : badgeClass);
                headerRow.Add(badge);
            }
            topContent.Add(headerRow);

            var descLbl = new Label(desc) { pickingMode = PickingMode.Ignore };
            descLbl.AddToClassList("zmui-mode-desc");
            topContent.Add(descLbl);

            if (extraMiddleVisual != null)
            {
                topContent.Add(extraMiddleVisual);
            }

            card.Add(topContent);

            var footerPill = new Label(selected ? "当前已生效" : "点击切换")
            {
                pickingMode = PickingMode.Ignore,
                style =
                {
                    marginTop = 10,
                    height = 24,
                    unityTextAlign = TextAnchor.MiddleCenter,
                    borderTopLeftRadius = 5,
                    borderTopRightRadius = 5,
                    borderBottomLeftRadius = 5,
                    borderBottomRightRadius = 5,
                    fontSize = 11,
                    unityFontStyleAndWeight = selected ? FontStyle.Bold : FontStyle.Normal,
                    color = selected ? Color.white : ZMUIKitEditorStyle.TextSecondary,
                    backgroundColor = selected ? ZMUIKitEditorStyle.AccentColor : (Color)new Color32(31, 38, 51, 255)
                }
            };
            card.Add(footerPill);

            return card;
        }

        private static VisualElement CreateKpiCard(
            string label,
            string value,
            string sub,
            Color? valueColor = null,
            float marginRight = 0f,
            string valueElementName = null)
        {
            var card = new VisualElement { style = { marginRight = marginRight } };
            card.AddToClassList("zmui-kpi-card");

            var lbl = new Label(label);
            lbl.AddToClassList("zmui-kpi-label");
            card.Add(lbl);

            var val = new Label(value);
            if (!string.IsNullOrEmpty(valueElementName)) val.name = valueElementName;
            val.AddToClassList("zmui-kpi-value");
            if (valueColor.HasValue) val.style.color = valueColor.Value;
            card.Add(val);

            if (!string.IsNullOrEmpty(sub))
            {
                var subLbl = new Label(sub);
                subLbl.AddToClassList("zmui-kpi-sub");
                card.Add(subLbl);
            }

            return card;
        }
    }
}
