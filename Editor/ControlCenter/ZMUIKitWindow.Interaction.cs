using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using ZM.UIKit.Core;
using ZM.UIKit.Diagnostics;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Tab 1 (<see cref="ZMUIKitWorkspaceTab.Interaction"/>):
    /// Bidirectional single-source binding to <see cref="ZMUIKitSettings"/> for Interaction Defaults,
    /// safe symmetric batch synchronization, and global Real-Time Raycast Hitbox Overlay &amp; Wireframe appearance.
    /// </summary>
    public sealed partial class ZMUIKitWindow
    {
        private string m_LastInteractionSyncSummary;

        private void BuildInteractionWorkspace(VisualElement container)
        {
            ZMUIKitSettings asset = ZMUIKitSettingsEditor.LoadOrCreateSettingsAsset();
            string assetPath = asset != null ? AssetDatabase.GetAssetPath(asset) : ZMUIKitSettings.PackageAssetPath;

            Button locateBtn = CreateActionButton(
                "定位配置文件",
                primary: false,
                () =>
                {
                    ZMUIKitSettingsEditor.SelectSettingsAssetMenu();
                    ShowToast($"已在 Project 窗口定位：{assetPath}", ZMUIKitBannerTone.Accent);
                },
                ZMUIKitIconKind.Folder,
                small: true,
                elementName: "zmuikit-locate-settings-btn");

            Button resetColorsBtn = CreateActionButton(
                "恢复默认外观颜色",
                primary: false,
                () =>
                {
                    if (asset == null) return;
                    m_IsUpdatingFromInternal = true;
                    try
                    {
                        Undo.RecordObject(asset, "Reset ZMUIKit Hitbox Visual Defaults");
                        asset.ResetHitboxVisualDefaults();
                        EditorUtility.SetDirty(asset);
                        AssetDatabase.SaveAssetIfDirty(asset);
                        if (ZMUIKitSettings.ShowRaycastHitboxes)
                        {
                            ZMRaycastHitboxOverlay.RefreshEditorOverlays();
                            RepaintSceneViews();
                        }
                        m_LastSnapshot = SettingsSnapshot.Capture(asset);
                    }
                    finally
                    {
                        m_IsUpdatingFromInternal = false;
                    }
                    RebuildMainWorkspace(animateEntrance: false);
                    ShowToast("已恢复热区线框默认外观颜色与参数", ZMUIKitBannerTone.Success);
                },
                ZMUIKitIconKind.Refresh,
                small: true,
                elementName: "zmuikit-reset-colors-btn");

            container.Add(CreatePageHeader(
                "交互与热区",
                $"单一数据源实时双向绑定：{assetPath}（与 Project Settings -> ZMUIKit 完全同源）",
                locateBtn,
                resetColorsBtn));

            if (asset == null)
            {
                container.Add(CreateAlertBanner(
                    "无法加载或创建 ZMUIKitSettings.asset，请检查工程目录写入权限。",
                    ZMUIKitBannerTone.Danger,
                    ZMUIKitIconKind.Alert));
                return;
            }

            // =========================================================================
            // Card 1: Interaction Defaults + Safe Symmetric Batch Sync
            // =========================================================================
            float currentHitExp = asset.DefaultButtonHitExpansionPersisted;
            float currentScale = asset.DefaultButtonPressedScalePersisted;

            var interactionBadge = new Label(FormatInteractionBadge(currentHitExp, currentScale))
            {
                name = "zmuikit-interaction-badge"
            };
            interactionBadge.AddToClassList("zmui-badge-green");

            var interactionCard = CreateCard(
                "交互默认参数 (Interaction Defaults)",
                "作用于新建、Reset 及 AI 蓝图生成的交互控件，运行时零额外开销；显式 (0,0,0,0) 紧凑热区绝不强行覆盖",
                interactionBadge);

            var hitExpRowControl = new VisualElement();
            hitExpRowControl.AddToClassList("zmui-field-row");

            var hitExpSlider = new Slider(ZMUIKitSettings.MinButtonHitExpansion, ZMUIKitSettings.MaxButtonHitExpansion)
            {
                name = "zmuikit-hit-expansion-slider",
                value = currentHitExp
            };
            System.Action<float> syncHitExpFill = AttachFilledSliderVisuals(hitExpSlider);

            var hitExpField = new FloatField
            {
                name = "zmuikit-hit-expansion-field",
                value = currentHitExp
            };
            hitExpField.AddToClassList("zmui-input");
            hitExpField.AddToClassList("zmui-num-field");

            var scaleRowControl = new VisualElement();
            scaleRowControl.AddToClassList("zmui-field-row");

            var scaleSlider = new Slider(ZMUIKitSettings.MinButtonPressedScale, ZMUIKitSettings.MaxButtonPressedScale)
            {
                name = "zmuikit-pressed-scale-slider",
                value = currentScale
            };
            System.Action<float> syncScaleFill = AttachFilledSliderVisuals(scaleSlider);

            var scaleField = new FloatField
            {
                name = "zmuikit-pressed-scale-field",
                value = currentScale
            };
            scaleField.AddToClassList("zmui-input");
            scaleField.AddToClassList("zmui-num-field");

            void ApplyInteractionValues(float nextHit, float nextScale)
            {
                float clampedHit = Mathf.Clamp(Mathf.Round(nextHit * 10f) / 10f,
                    ZMUIKitSettings.MinButtonHitExpansion, ZMUIKitSettings.MaxButtonHitExpansion);
                float clampedScale = Mathf.Clamp(Mathf.Round(nextScale * 100f) / 100f,
                    ZMUIKitSettings.MinButtonPressedScale, ZMUIKitSettings.MaxButtonPressedScale);

                m_IsUpdatingFromInternal = true;
                try
                {
                    Undo.RecordObject(asset, "Change ZMUIKit Interaction Defaults");
                    asset.DefaultButtonHitExpansionPersisted = clampedHit;
                    asset.DefaultButtonPressedScalePersisted = clampedScale;
                    ZMUIKitSettings.ApplyPersistedInteractionDefaults(asset, clampedHit, clampedScale);
                    EditorUtility.SetDirty(asset);
                    AssetDatabase.SaveAssetIfDirty(asset);
                    m_LastSnapshot = SettingsSnapshot.Capture(asset);
                }
                finally
                {
                    m_IsUpdatingFromInternal = false;
                }

                hitExpSlider.SetValueWithoutNotify(clampedHit);
                syncHitExpFill(clampedHit);
                hitExpField.SetValueWithoutNotify(clampedHit);
                scaleSlider.SetValueWithoutNotify(clampedScale);
                syncScaleFill(clampedScale);
                scaleField.SetValueWithoutNotify(clampedScale);
                interactionBadge.text = FormatInteractionBadge(clampedHit, clampedScale);
                UpdateFooterStatus();
                RepaintSceneViews();
            }

            hitExpSlider.RegisterValueChangedCallback(evt => ApplyInteractionValues(evt.newValue, scaleSlider.value));
            hitExpField.RegisterValueChangedCallback(evt => ApplyInteractionValues(evt.newValue, scaleSlider.value));
            scaleSlider.RegisterValueChangedCallback(evt => ApplyInteractionValues(hitExpSlider.value, evt.newValue));
            scaleField.RegisterValueChangedCallback(evt => ApplyInteractionValues(hitExpSlider.value, evt.newValue));

            hitExpRowControl.Add(hitExpSlider);
            hitExpRowControl.Add(hitExpField);
            interactionCard.Add(CreateSettingRow(
                "默认按钮热区外扩 (px)",
                "0 ~ 60 px，写入原生四向 Graphic.raycastPadding 负值",
                hitExpRowControl));

            scaleRowControl.Add(scaleSlider);
            scaleRowControl.Add(scaleField);
            interactionCard.Add(CreateSettingRow(
                "默认按钮按压缩放",
                "0.80 ~ 1.50（> 1.0 弹性放大，< 1.0 传统内缩）",
                scaleRowControl,
                isLast: true));

            // Safe Batch Sync action row (100% delegating to ZMUIKitSettingsEditor)
            var syncRow = new VisualElement { style = { marginTop = 12, marginBottom = 10 } };
            syncRow.AddToClassList("zmui-row-between");

            var syncLeft = new VisualElement();
            syncLeft.AddToClassList("zmui-row-wrap");

            Button syncSceneBtn = CreateActionButton(
                "同步到当前打开场景",
                primary: true,
                () =>
                {
                    ZMInteractionDefaultsSyncReport report = ZMUIKitSettingsEditor.SyncInteractionDefaultsToOpenScenes(
                        asset.DefaultButtonHitExpansionPersisted,
                        asset.DefaultButtonPressedScalePersisted,
                        recordUndo: true);
                    m_LastInteractionSyncSummary = FormatInteractionSyncSummary("当前打开场景", report);
                    Debug.Log("[ZMUIKit] " + m_LastInteractionSyncSummary);
                    RebuildMainWorkspace(animateEntrance: false);
                    ShowToast(m_LastInteractionSyncSummary, ZMUIKitBannerTone.Success);
                },
                small: true,
                elementName: "zmuikit-sync-scenes-btn");
            syncSceneBtn.style.marginRight = 8;
            syncLeft.Add(syncSceneBtn);

            Button syncSelBtn = CreateActionButton(
                "同步到选中对象/预制体",
                primary: false,
                () =>
                {
                    ZMInteractionDefaultsSyncReport report = ZMUIKitSettingsEditor.SyncInteractionDefaultsToSelection(
                        asset.DefaultButtonHitExpansionPersisted,
                        asset.DefaultButtonPressedScalePersisted,
                        recordUndo: true);
                    m_LastInteractionSyncSummary = FormatInteractionSyncSummary("选中对象/预制体", report);
                    Debug.Log("[ZMUIKit] " + m_LastInteractionSyncSummary);
                    RebuildMainWorkspace(animateEntrance: false);
                    ShowToast(m_LastInteractionSyncSummary, ZMUIKitBannerTone.Success);
                },
                small: true,
                elementName: "zmuikit-sync-selection-btn");
            syncLeft.Add(syncSelBtn);
            syncRow.Add(syncLeft);

            Button resetInteractionBtn = CreateActionButton(
                "恢复交互默认",
                primary: false,
                () =>
                {
                    m_IsUpdatingFromInternal = true;
                    try
                    {
                        Undo.RecordObject(asset, "Reset ZMUIKit Interaction Defaults");
                        asset.ResetInteractionDefaults();
                        ZMUIKitSettings.ApplyPersistedInteractionDefaults(
                            asset,
                            asset.DefaultButtonHitExpansionPersisted,
                            asset.DefaultButtonPressedScalePersisted);
                        EditorUtility.SetDirty(asset);
                        AssetDatabase.SaveAssetIfDirty(asset);
                        m_LastSnapshot = SettingsSnapshot.Capture(asset);
                    }
                    finally
                    {
                        m_IsUpdatingFromInternal = false;
                    }
                    UpdateFooterStatus();
                    RebuildMainWorkspace(animateEntrance: false);
                    ShowToast("已恢复交互默认参数（热区 +20px · 按压缩放 1.05x）", ZMUIKitBannerTone.Success);
                },
                small: true,
                elementName: "zmuikit-reset-interaction-btn");
            syncRow.Add(resetInteractionBtn);
            interactionCard.Add(syncRow);

            var infoAlert = CreateAlertBanner(
                "安全同步策略：仅更新对称四向外扩热区，自动跳过并保留任意非对称手工定制热区（支持一步 Undo）。",
                ZMUIKitBannerTone.Accent,
                ZMUIKitIconKind.InfoCircle);
            infoAlert.style.marginBottom = string.IsNullOrEmpty(m_LastInteractionSyncSummary) ? 0 : 8;
            interactionCard.Add(infoAlert);

            if (!string.IsNullOrEmpty(m_LastInteractionSyncSummary))
            {
                var fbBanner = CreateAlertBanner(
                    m_LastInteractionSyncSummary,
                    ZMUIKitBannerTone.Success,
                    ZMUIKitIconKind.ShieldCheck,
                    elementName: "zmuikit-sync-feedback-strip");
                fbBanner.style.marginBottom = 0;
                interactionCard.Add(fbBanner);
            }

            container.Add(interactionCard);

            // =========================================================================
            // Card 2: Global Real-Time Click Hitboxes & Wireframe Appearance
            // =========================================================================
            bool showHitboxes = ZMUIKitSettings.ShowRaycastHitboxes;

            var hitboxHeaderRight = new VisualElement();
            hitboxHeaderRight.AddToClassList("zmui-row");

            var hitboxStatusBadge = new Label(showHitboxes ? "实时合批渲染中" : "已关闭 · 0 开销")
            {
                name = "zmuikit-hitbox-status-badge",
                style = { marginRight = 10 }
            };
            hitboxStatusBadge.AddToClassList(showHitboxes ? "zmui-badge-green" : "zmui-badge-muted");
            hitboxHeaderRight.Add(hitboxStatusBadge);

            VisualElement hitboxSwitch = CreateAnimatedSwitch(
                showHitboxes,
                "interaction.hitbox",
                next =>
                {
                    m_IsUpdatingFromInternal = true;
                    try
                    {
                        ZMUIKitSettingsEditor.SetShowRaycastHitboxes(next);
                        m_LastSnapshot = SettingsSnapshot.Capture(asset);
                    }
                    finally
                    {
                        m_IsUpdatingFromInternal = false;
                    }

                    hitboxStatusBadge.text = next ? "实时合批渲染中" : "已关闭 · 0 开销";
                    hitboxStatusBadge.EnableInClassList("zmui-badge-green", next);
                    hitboxStatusBadge.EnableInClassList("zmui-badge-muted", !next);
                    UpdateSidebarQuickActionStates();
                    ShowToast(next
                        ? "已开启全局实时点击热区（1-DrawCall 独立 Sub-Canvas 合批渲染）"
                        : "已关闭全局实时点击热区（0 组件 · 0 DrawCall · 0 GC）",
                        next ? ZMUIKitBannerTone.Success : ZMUIKitBannerTone.Accent);
                },
                elementName: "zmuikit-hitbox-switch");
            hitboxHeaderRight.Add(hitboxSwitch);

            var hitboxCard = CreateCard(
                "全局显示实时点击热区 & 线框外观",
                "实时读取原生四向 Graphic.raycastPadding，编辑态 / 运行态 / 真机 100% 同步；关闭后 0 开销",
                hitboxHeaderRight);

            void ApplyVisualChange(string undoName, System.Action mutate)
            {
                m_IsUpdatingFromInternal = true;
                try
                {
                    Undo.RecordObject(asset, undoName);
                    mutate();
                    EditorUtility.SetDirty(asset);
                    AssetDatabase.SaveAssetIfDirty(asset);
                    if (ZMUIKitSettings.ShowRaycastHitboxes)
                    {
                        ZMRaycastHitboxOverlay.RefreshEditorOverlays();
                        RepaintSceneViews();
                    }
                    m_LastSnapshot = SettingsSnapshot.Capture(asset);
                }
                finally
                {
                    m_IsUpdatingFromInternal = false;
                }
            }

            hitboxCard.Add(CreateColorSettingRow(
                "有效点击热区",
                "默认 #22EB64 · 具备交互处理器或 ZMEmptyRaycast 的热区边框色",
                asset.ValidHitboxColor,
                "zmuikit-color-valid",
                c => ApplyVisualChange("Change Valid Hitbox Color", () => asset.ValidHitboxColor = c)));

            hitboxCard.Add(CreateColorSettingRow(
                "无交互冗余警示",
                "默认 #FF3838 · 开启 raycastTarget 但无交互监听的挡射线警示色",
                asset.RedundantRaycastColor,
                "zmuikit-color-redundant",
                c => ApplyVisualChange("Change Redundant Raycast Color", () => asset.RedundantRaycastColor = c)));

            hitboxCard.Add(CreateColorSettingRow(
                "原始视觉边界",
                "默认 #FFFFFF · raycastPadding ≠ 0 时绘制的原始视觉矩形内框色",
                asset.VisualBoundsColor,
                "zmuikit-color-visual",
                c => ApplyVisualChange("Change Visual Bounds Color", () => asset.VisualBoundsColor = c)));

            // Border Width (1 ~ 6 px)
            var bwRow = new VisualElement();
            bwRow.AddToClassList("zmui-field-row");
            var bwSlider = new Slider(1f, 6f) { name = "zmuikit-hitbox-border-slider", value = asset.HitboxBorderWidth };
            System.Action<float> syncBwFill = AttachFilledSliderVisuals(bwSlider);
            var bwField = new FloatField { name = "zmuikit-hitbox-border-field", value = asset.HitboxBorderWidth };
            bwField.AddToClassList("zmui-input");
            bwField.AddToClassList("zmui-num-field");

            void ApplyBorderWidth(float val)
            {
                float clamped = Mathf.Clamp(Mathf.Round(val * 10f) / 10f, 1f, 6f);
                ApplyVisualChange("Change Hitbox Border Width", () => asset.HitboxBorderWidth = clamped);
                bwSlider.SetValueWithoutNotify(clamped);
                syncBwFill(clamped);
                bwField.SetValueWithoutNotify(clamped);
            }

            bwSlider.RegisterValueChangedCallback(evt => ApplyBorderWidth(evt.newValue));
            bwField.RegisterValueChangedCallback(evt => ApplyBorderWidth(evt.newValue));
            bwRow.Add(bwSlider);
            bwRow.Add(bwField);
            hitboxCard.Add(CreateSettingRow("热区线框粗细 (1~6px)", "实时热区边框描边像素宽度", bwRow));

            // Fill Alpha (0 ~ 0.5)
            var faRow = new VisualElement();
            faRow.AddToClassList("zmui-field-row");
            var faSlider = new Slider(0f, 0.5f) { name = "zmuikit-hitbox-alpha-slider", value = asset.HitboxFillAlpha };
            System.Action<float> syncFaFill = AttachFilledSliderVisuals(faSlider);
            var faField = new FloatField { name = "zmuikit-hitbox-alpha-field", value = asset.HitboxFillAlpha };
            faField.AddToClassList("zmui-input");
            faField.AddToClassList("zmui-num-field");

            void ApplyFillAlpha(float val)
            {
                float clamped = Mathf.Clamp(Mathf.Round(val * 100f) / 100f, 0f, 0.5f);
                ApplyVisualChange("Change Hitbox Fill Alpha", () => asset.HitboxFillAlpha = clamped);
                faSlider.SetValueWithoutNotify(clamped);
                syncFaFill(clamped);
                faField.SetValueWithoutNotify(clamped);
            }

            faSlider.RegisterValueChangedCallback(evt => ApplyFillAlpha(evt.newValue));
            faField.RegisterValueChangedCallback(evt => ApplyFillAlpha(evt.newValue));
            faRow.Add(faSlider);
            faRow.Add(faField);
            hitboxCard.Add(CreateSettingRow("热区半透明填充度 (0~0.5)", "有效与冗余热区矩形内部半透明填充不透明度", faRow, isLast: true));

            container.Add(hitboxCard);
        }

        private static VisualElement CreateColorSettingRow(
            string label,
            string hint,
            Color initialColor,
            string elementName,
            System.Action<Color> onChanged)
        {
            var wrap = new VisualElement();
            wrap.AddToClassList("zmui-row");

            var field = new ColorField
            {
                name = elementName,
                value = initialColor,
                style = { width = 140, marginRight = 10 }
            };
            field.AddToClassList("zmui-color-field");
            var hexBadge = new Label(FormatColorHex(initialColor));
            hexBadge.AddToClassList("zmui-badge-muted");

            field.RegisterValueChangedCallback(evt =>
            {
                hexBadge.text = FormatColorHex(evt.newValue);
                onChanged?.Invoke(evt.newValue);
            });

            wrap.Add(field);
            wrap.Add(hexBadge);
            return CreateSettingRow(label, hint, wrap);
        }

        private static string FormatInteractionBadge(float hitExpansion, float pressedScale)
        {
            string sign = hitExpansion > 0f ? "+" : string.Empty;
            return $"热区 {sign}{ZMEditorGUI.FormatNumber(hitExpansion)}px · 缩放 {pressedScale:0.00}x";
        }

        private static string FormatInteractionSyncSummary(string scopeLabel, ZMInteractionDefaultsSyncReport report)
        {
            return $"[{scopeLabel}] 扫描 {report.VisitedObjects} 项：更新热区 {report.UpdatedHitPaddingCount} · " +
                   $"更新按压缩放 {report.UpdatedPressedScaleCount} · 跳过非对称定制热区 {report.SkippedCustomHitPaddingCount}";
        }

        private static string FormatColorHex(Color c)
        {
            Color32 c32 = c;
            return $"#{c32.r:X2}{c32.g:X2}{c32.b:X2} ({Mathf.RoundToInt(c.a * 100f)}%)";
        }

        private static void RepaintSceneViews()
        {
            if (Application.isBatchMode) return;
            SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }
    }
}
