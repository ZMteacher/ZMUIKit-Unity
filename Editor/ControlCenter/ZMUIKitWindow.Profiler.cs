using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using ZM.UIKit.Core;
using ZM.UIKit.Diagnostics;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Tab 3 (<see cref="ZMUIKitWorkspaceTab.Profiler"/>):
    /// 100% native UI Toolkit performance &amp; art-guideline workbench (zero IMGUIContainer splicing)
    /// reusing 100% of <see cref="ZMUIProfilerWorkbench"/>'s shared diagnostic and fix algorithms,
    /// with an animated sliding segmented control and directional sub-page transitions.
    /// </summary>
    public sealed partial class ZMUIKitWindow
    {
        private ZMUIProfilerWorkbench m_ProfilerWorkbench;
        private VisualElement m_ProfilerSubStage;
        private Label m_KpiRaycastValue;
        private Label m_KpiRaycastSub;
        private Label m_KpiBatchValue;
        private Label m_KpiBatchSub;
        private Label m_KpiOverdrawValue;
        private Label m_KpiLintValue;

        private void EnsureProfilerWorkbenchReady()
        {
            if (m_ProfilerWorkbench == null)
            {
                m_ProfilerWorkbench = new ZMUIProfilerWorkbench();
            }
        }

        private void OnProfilerWorkbenchDataChanged()
        {
            UpdateProfilerKpiLabels();
        }

        private void BuildProfilerWorkspace(VisualElement container)
        {
            EnsureProfilerWorkbenchReady();
            m_ProfilerWorkbench.RefreshAuditData();

            Button rescanBtn = CreateActionButton(
                "重新扫描场景",
                primary: false,
                () =>
                {
                    m_ProfilerWorkbench.RefreshAuditData();
                    RebuildProfilerSubStage(animate: false, slideDirection: 1f);
                    ShowToast($"场景巡检已刷新：活跃射线 {m_ProfilerWorkbench.TotalRaycastCount} 项，Canvas {m_ProfilerWorkbench.CanvasCount} 个", ZMUIKitBannerTone.Accent);
                },
                ZMUIKitIconKind.Refresh,
                small: true);

            Button auditJsonBtn = CreateActionButton(
                "运行打包前规范审计 (JSON)",
                primary: false,
                () =>
                {
                    string summary = m_ProfilerWorkbench.RunPreBuildAuditJson();
                    RebuildProfilerSubStage(animate: false, slideDirection: 1f);
                    ShowToast(summary, ZMUIKitBannerTone.Success);
                },
                ZMUIKitIconKind.ShieldCheck,
                small: true,
                elementName: "zmuikit-prebuild-audit-btn");

            Button popoutBtn = CreateActionButton(
                "弹出独立巡检窗",
                primary: true,
                () => ZMUIProfilerWindow.OpenWindow(),
                ZMUIKitIconKind.External,
                small: true,
                elementName: "zmuikit-popout-profiler-btn");

            container.Add(CreatePageHeader(
                "性能与规范巡检",
                "100% 复用 ZMUIProfiler 底层诊断与修复引擎：射线审计、合批断批分析、GPU Overdraw 热力图与美术规范一键修复",
                rescanBtn,
                auditJsonBtn,
                popoutBtn));

            // 1. Top 4 KPI Cards
            var kpiRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 14 } };

            VisualElement kpi1 = CreateKpiCard(
                "活跃 RaycastTarget",
                m_ProfilerWorkbench.TotalRaycastCount.ToString(),
                $"有效 {m_ProfilerWorkbench.ValidRaycastCount} · 冗余 {m_ProfilerWorkbench.RedundantRaycastCount}",
                m_ProfilerWorkbench.RedundantRaycastCount > 0 ? ZMUIKitEditorStyle.TextAmber : ZMUIKitEditorStyle.TextGreen,
                marginRight: 10);
            m_KpiRaycastValue = kpi1.Q<Label>(className: "zmui-kpi-value");
            m_KpiRaycastSub = kpi1.Q<Label>(className: "zmui-kpi-sub");
            kpiRow.Add(kpi1);

            VisualElement kpi2 = CreateKpiCard(
                "Canvas 估算合批",
                $"{m_ProfilerWorkbench.TotalEstimatedBatches} Batches",
                $"{m_ProfilerWorkbench.CanvasCount} Canvas · {m_ProfilerWorkbench.TotalBatchBreaks} 处断合批",
                ZMUIKitEditorStyle.AccentTextColor,
                marginRight: 10);
            m_KpiBatchValue = kpi2.Q<Label>(className: "zmui-kpi-value");
            m_KpiBatchSub = kpi2.Q<Label>(className: "zmui-kpi-sub");
            kpiRow.Add(kpi2);

            VisualElement kpi3 = CreateKpiCard(
                "GPU Overdraw 热力图",
                ZMUIProfilerWindow.IsOverdrawPreviewEnabled ? "预览已开启" : "已关闭",
                "Blend One One 无损材质替换",
                ZMUIProfilerWindow.IsOverdrawPreviewEnabled ? ZMUIKitEditorStyle.TextAmber : ZMUIKitEditorStyle.TextMuted,
                marginRight: 10);
            m_KpiOverdrawValue = kpi3.Q<Label>(className: "zmui-kpi-value");
            kpiRow.Add(kpi3);

            VisualElement kpi4 = CreateKpiCard(
                "美术规范隐患",
                $"{m_ProfilerWorkbench.LintIssueCount} 项",
                "非标缩放 / Z轴偏移 / 字体 / 贴图",
                m_ProfilerWorkbench.LintIssueCount > 0 ? ZMUIKitEditorStyle.TextAmber : ZMUIKitEditorStyle.TextGreen,
                marginRight: 0);
            m_KpiLintValue = kpi4.Q<Label>(className: "zmui-kpi-value");
            kpiRow.Add(kpi4);

            container.Add(kpiRow);

            // 2. Animated Sliding Segmented Control (persistent across sub-tab clicks!)
            string[] subTabLabels =
            {
                "Raycast Auditor (射线审计)",
                "Batch & Overdraw (合批与热力图)",
                "美术规范巡检 & 一键修复"
            };

            VisualElement segGroup = CreateAnimatedSegmentedControl(
                "zmuikit-profiler-seg",
                "zmuikit-profiler-seg-slider",
                "zmuikit-profiler-subtab",
                "seg.profiler",
                subTabLabels,
                m_ProfilerSubTab,
                (prevIdx, nextIdx) =>
                {
                    m_ProfilerSubTab = nextIdx;
                    RebuildProfilerSubStage(animate: true, slideDirection: nextIdx >= prevIdx ? 1f : -1f);
                });
            container.Add(segGroup);

            // 3. Native UI Toolkit Sub-Page Stage
            m_ProfilerSubStage = new VisualElement { name = "zmuikit-profiler-substage" };
            container.Add(m_ProfilerSubStage);
            RebuildProfilerSubStage(animate: false, slideDirection: 1f);
        }

        private void RebuildProfilerSubStage(bool animate, float slideDirection)
        {
            if (m_ProfilerSubStage == null) return;
            m_ProfilerSubStage.Clear();
            UpdateProfilerKpiLabels();

            if (m_ProfilerSubTab == 0)
            {
                BuildProfilerRaycastSubPage(m_ProfilerSubStage);
            }
            else if (m_ProfilerSubTab == 1)
            {
                BuildProfilerBatchOverdrawSubPage(m_ProfilerSubStage);
            }
            else
            {
                BuildProfilerLinterSubPage(m_ProfilerSubStage);
            }

            if (animate)
            {
                PlayStageTransition(m_ProfilerSubStage, "profiler.subpage", 0.18f, 12f * slideDirection);
            }
            else
            {
                m_Motion.Cancel("profiler.subpage");
                m_ProfilerSubStage.style.opacity = 1f;
                m_ProfilerSubStage.style.translate = new Translate(0f, 0f);
            }
        }

        private void BuildProfilerRaycastSubPage(VisualElement host)
        {
            int total = m_ProfilerWorkbench.TotalRaycastCount;
            int valid = m_ProfilerWorkbench.ValidRaycastCount;
            int redundant = m_ProfilerWorkbench.RedundantRaycastCount;

            var controlCard = CreateCard(
                "RaycastTarget 实时审计与批量清理",
                "绿色为有效交互热区（按钮/开关/ZMEmptyRaycast），红色为无交互监听的冗余挡射线节点");

            controlCard.Add(CreateToggleSettingRow(
                "全局实时点击热区叠加层 (ShowRaycastHitboxes)",
                "与「交互与热区」及顶栏快捷菜单完全同源同步",
                ZMUIKitSettings.ShowRaycastHitboxes,
                "profiler.hitbox",
                next =>
                {
                    ZMUIKitSettingsEditor.SetShowRaycastHitboxes(next);
                    UpdateSidebarQuickActionStates();
                    ShowToast(next ? "已开启实时点击热区叠加层" : "已关闭实时点击热区叠加层（0 开销）",
                        next ? ZMUIKitBannerTone.Success : ZMUIKitBannerTone.Accent);
                },
                isLast: true));

            var actionRow = new VisualElement { style = { marginTop = 12 } };
            actionRow.AddToClassList("zmui-row-between");

            var leftSummary = new Label($"扫描总计：{total} 项活跃射线  ·  有效 {valid}  ·  冗余警示 {redundant}")
            {
                style =
                {
                    fontSize = 12,
                    color = redundant > 0 ? ZMUIKitEditorStyle.TextAmber : ZMUIKitEditorStyle.TextGreen,
                    unityFontStyleAndWeight = FontStyle.Bold
                }
            };
            actionRow.Add(leftSummary);

            var rightBtns = new VisualElement();
            rightBtns.AddToClassList("zmui-row");

            Button fixAllBtn = CreateActionButton(
                $"一键关闭全部 {redundant} 项冗余 RaycastTarget",
                primary: false,
                () =>
                {
                    int count = m_ProfilerWorkbench.DisableAllRedundantRaycastTargets();
                    RebuildProfilerSubStage(animate: false, slideDirection: 1f);
                    ShowToast($"已关闭 {count} 项冗余 RaycastTarget（支持 Undo 撤销）", ZMUIKitBannerTone.Success);
                },
                ZMUIKitIconKind.Check,
                small: true,
                danger: redundant > 0);
            fixAllBtn.SetEnabled(redundant > 0);
            rightBtns.Add(fixAllBtn);
            actionRow.Add(rightBtns);
            controlCard.Add(actionRow);
            host.Add(controlCard);

            // Raycast entries list card
            IReadOnlyList<ZMRaycastAuditEntry> entries = m_ProfilerWorkbench.AuditEntries;
            var listCard = CreateCard("当前场景活跃射线节点清单", $"共 {entries.Count} 条记录（冗余警示优先置顶）");

            if (entries.Count == 0)
            {
                listCard.Add(CreateAlertBanner(
                    "当前打开场景中未检出开启 raycastTarget 的 Graphic 节点。",
                    ZMUIKitBannerTone.Accent,
                    ZMUIKitIconKind.InfoCircle));
            }
            else
            {
                var listBox = new VisualElement();
                listBox.AddToClassList("zmui-list-container");

                for (int i = 0; i < entries.Count; i++)
                {
                    ZMRaycastAuditEntry entry = entries[i];
                    if (entry.Graphic == null) continue;

                    bool isRedundant = entry.Status == ZMRaycastStatus.RedundantWarning;
                    var row = new VisualElement();
                    row.AddToClassList("zmui-list-row");
                    if ((i & 1) == 1) row.AddToClassList("zmui-list-row-alt");
                    if (i == entries.Count - 1) row.AddToClassList("zmui-list-row-last");

                    var left = new VisualElement { style = { flexGrow = 1, flexShrink = 1, flexBasis = 0, minWidth = 0, marginRight = 10 } };
                    left.AddToClassList("zmui-row");

                    var tag = new Label(isRedundant ? "REDUNDANT" : "VALID");
                    tag.AddToClassList(isRedundant ? "zmui-badge-danger" : "zmui-badge-green");
                    tag.style.width = 82;
                    tag.style.unityTextAlign = TextAnchor.MiddleCenter;
                    tag.style.marginRight = 10;
                    tag.style.flexShrink = 0;
                    left.Add(tag);

                    left.Add(new Label($"{entry.Graphic.name}  ({entry.Graphic.GetType().Name})")
                    {
                        style = { fontSize = 12, color = ZMUIKitEditorStyle.TextLight, flexShrink = 1 }
                    });
                    row.Add(left);

                    var btns = new VisualElement { style = { flexShrink = 0 } };
                    btns.AddToClassList("zmui-row");

                    UnityEngine.UI.Graphic capturedGraphic = entry.Graphic;
                    var pingBtn = new Button(() =>
                    {
                        if (capturedGraphic != null)
                        {
                            EditorGUIUtility.PingObject(capturedGraphic.gameObject);
                            Selection.activeGameObject = capturedGraphic.gameObject;
                        }
                    }) { text = "定位" };
                    pingBtn.AddToClassList("zmui-btn-mini");
                    btns.Add(pingBtn);

                    if (isRedundant)
                    {
                        var fixBtn = new Button(() =>
                        {
                            m_ProfilerWorkbench.FixSingleRaycastTarget(capturedGraphic);
                            RebuildProfilerSubStage(animate: false, slideDirection: 1f);
                            ShowToast($"已关闭「{capturedGraphic.name}」的冗余 raycastTarget", ZMUIKitBannerTone.Success);
                        }) { text = "关闭射线" };
                        fixBtn.AddToClassList("zmui-btn-mini");
                        btns.Add(fixBtn);
                    }

                    row.Add(btns);
                    listBox.Add(row);
                }

                listCard.Add(listBox);
            }

            host.Add(listCard);
        }

        private void BuildProfilerBatchOverdrawSubPage(VisualElement host)
        {
            bool previewOn = ZMUIProfilerWindow.IsOverdrawPreviewEnabled;

            var heatCard = CreateCard(
                "GPU Overdraw 热力图预览 & Canvas 合批深度分析",
                "无损替换 CanvasRenderer 预览材质（不修改任何资产），退出窗口或切换 PlayMode 时自动还原");

            heatCard.Add(CreateToggleSettingRow(
                "GPU Overdraw Heatmap 热力图预览 (ZM/UI/Debug/Overdraw)",
                "使用 Blend One One 叠加着色器直观暴露 UI 像素重绘热点",
                previewOn,
                "profiler.overdraw",
                next =>
                {
                    ZMUIProfilerWindow.SetOverdrawHeatmapPreview(next);
                    UpdateProfilerKpiLabels();
                    ShowToast(next ? "已开启 GPU Overdraw 热力图无损预览" : "已退出 GPU Overdraw 热力图并还原所有材质",
                        next ? ZMUIKitBannerTone.Warning : ZMUIKitBannerTone.Accent);
                },
                isLast: true));

            // 3-tier Overdraw color legend
            var legendRow = new VisualElement { style = { marginTop = 10 } };
            legendRow.AddToClassList("zmui-subbox");
            legendRow.AddToClassList("zmui-row-between");

            var legendLeft = new VisualElement();
            legendLeft.AddToClassList("zmui-row-wrap");
            legendLeft.Add(new Label("Overdraw 层级图例：")
            {
                style = { fontSize = 11, color = ZMUIKitEditorStyle.TextMuted, unityFontStyleAndWeight = FontStyle.Bold, marginRight = 10 }
            });
            legendLeft.Add(CreateLegendChip(new Color(0.13f, 0.77f, 0.55f, 1f), "1~2 层 · 安全 (蓝绿)"));
            legendLeft.Add(CreateLegendChip(new Color(0.96f, 0.62f, 0.04f, 1f), "3~4 层 · 警告 (橙黄)"));
            legendLeft.Add(CreateLegendChip(new Color(0.94f, 0.27f, 0.27f, 1f), "5+ 层 · 高危 (亮红)"));
            legendRow.Add(legendLeft);

            Button reanalyzeBtn = CreateActionButton(
                "重新分析 Canvas",
                primary: false,
                () =>
                {
                    m_ProfilerWorkbench.RefreshCanvasReports();
                    if (ZMUIProfilerWindow.IsOverdrawPreviewEnabled)
                    {
                        ZMUIProfilerWindow.SetOverdrawHeatmapPreview(false);
                        ZMUIProfilerWindow.SetOverdrawHeatmapPreview(true);
                    }
                    RebuildProfilerSubStage(animate: false, slideDirection: 1f);
                },
                ZMUIKitIconKind.Refresh,
                small: true);
            legendRow.Add(reanalyzeBtn);
            heatCard.Add(legendRow);
            host.Add(heatCard);

            // Per-Canvas analysis cards
            IReadOnlyList<ZMCanvasAnalysisReport> reports = m_ProfilerWorkbench.CanvasReports;
            if (reports.Count == 0)
            {
                host.Add(CreateAlertBanner(
                    "当前打开场景中未发现处于激活状态的 Canvas。",
                    ZMUIKitBannerTone.Accent,
                    ZMUIKitIconKind.InfoCircle));
                return;
            }

            for (int c = 0; c < reports.Count; c++)
            {
                ZMCanvasAnalysisReport report = reports[c];
                if (report.Canvas == null) continue;

                var badge = new Label($"{report.EstimatedBatchCount} Batches · {report.BatchBreaks.Count} Breaks");
                badge.AddToClassList(report.BatchBreaks.Count > 0 ? "zmui-badge-amber" : "zmui-badge-green");

                var canvasCard = CreateCard(
                    $"Canvas: {report.Canvas.name}",
                    $"可见 Graphic {report.TotalVisibleGraphics} 项 · 估算合批 {report.EstimatedBatchCount} · 断批点 {report.BatchBreaks.Count} 处",
                    badge);

                if (report.BatchBreaks.Count > 0)
                {
                    canvasCard.Add(new Label("断合批元凶 (Batch Break Causes)")
                    {
                        style = { fontSize = 11, color = ZMUIKitEditorStyle.TextMuted, unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 6 }
                    });

                    var breakList = new VisualElement { style = { marginBottom = 10 } };
                    breakList.AddToClassList("zmui-list-container");

                    for (int i = 0; i < report.BatchBreaks.Count; i++)
                    {
                        ZMBatchBreakRecord br = report.BatchBreaks[i];
                        if (br.CurrentGraphic == null) continue;

                        var row = new VisualElement();
                        row.AddToClassList("zmui-list-row");
                        if ((i & 1) == 1) row.AddToClassList("zmui-list-row-alt");
                        if (i == report.BatchBreaks.Count - 1) row.AddToClassList("zmui-list-row-last");

                        string prevName = br.PreviousGraphic != null ? br.PreviousGraphic.name : "(root)";
                        row.Add(new Label($"Batch #{br.BatchIndex}: {prevName} → {br.CurrentGraphic.name}  [{br.Reasons}]")
                        {
                            style = { fontSize = 11, color = ZMUIKitEditorStyle.TextSecondary, flexShrink = 1, whiteSpace = WhiteSpace.Normal }
                        });

                        UnityEngine.UI.Graphic targetG = br.CurrentGraphic;
                        var pingBtn = new Button(() =>
                        {
                            if (targetG != null)
                            {
                                EditorGUIUtility.PingObject(targetG.gameObject);
                                Selection.activeGameObject = targetG.gameObject;
                            }
                        }) { text = "定位" };
                        pingBtn.AddToClassList("zmui-btn-mini");
                        row.Add(pingBtn);
                        breakList.Add(row);
                    }
                    canvasCard.Add(breakList);
                }

                if (report.OverdrawHotspots.Count > 0)
                {
                    canvasCard.Add(new Label("高频叠层热点 (Top Overdraw Overlap Hotspots)")
                    {
                        style = { fontSize = 11, color = ZMUIKitEditorStyle.TextMuted, unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 6 }
                    });

                    var hotList = new VisualElement();
                    hotList.AddToClassList("zmui-list-container");
                    int limit = Mathf.Min(10, report.OverdrawHotspots.Count);
                    int rendered = 0;
                    for (int i = 0; i < limit; i++)
                    {
                        ZMOverdrawHotspot hot = report.OverdrawHotspots[i];
                        if (hot.Graphic == null || hot.OverlapCount <= 0) continue;

                        int totalLayers = hot.OverlapCount + 1;
                        ZMUIProfilerWindow.ClassifyOverdrawTierColor(totalLayers, out string tierTag);

                        var row = new VisualElement();
                        row.AddToClassList("zmui-list-row");
                        if ((rendered & 1) == 1) row.AddToClassList("zmui-list-row-alt");

                        var left = new VisualElement { style = { flexShrink = 1 } };
                        left.AddToClassList("zmui-row");

                        var tierBadge = new Label($"{tierTag} {totalLayers}层");
                        tierBadge.AddToClassList(totalLayers >= 5 ? "zmui-badge-danger" : (totalLayers >= 3 ? "zmui-badge-amber" : "zmui-badge-green"));
                        tierBadge.style.marginRight = 8;
                        left.Add(tierBadge);

                        left.Add(new Label($"{hot.Graphic.name} ({hot.Graphic.GetType().Name}) · 重叠 {hot.OverlapCount} 层")
                        {
                            style = { fontSize = 11, color = ZMUIKitEditorStyle.TextLight, flexShrink = 1 }
                        });
                        row.Add(left);

                        UnityEngine.UI.Graphic hotG = hot.Graphic;
                        var pingBtn = new Button(() =>
                        {
                            if (hotG != null)
                            {
                                EditorGUIUtility.PingObject(hotG.gameObject);
                                Selection.activeGameObject = hotG.gameObject;
                            }
                        }) { text = "定位" };
                        pingBtn.AddToClassList("zmui-btn-mini");
                        row.Add(pingBtn);

                        hotList.Add(row);
                        rendered++;
                    }
                    if (rendered > 0)
                    {
                        hotList[rendered - 1].AddToClassList("zmui-list-row-last");
                        canvasCard.Add(hotList);
                    }
                }

                host.Add(canvasCard);
            }
        }

        private void BuildProfilerLinterSubPage(VisualElement host)
        {
            var cfgCard = CreateCard(
                "ZMUIPrefabLinter · 美术规范巡检与构建前审计",
                "查杀非标准 localScale、Z 轴深度偏移、未绑定规范字体以及贴图 Read/Write 或非 Sprite 内存隐患");

            // Folder path row
            VisualElement folderWrap = CreatePathBrowseRow(
                m_ProfilerWorkbench.LintFolderPath,
                v => m_ProfilerWorkbench.LintFolderPath = v,
                () =>
                {
                    string picked = EditorUtility.OpenFolderPanel("选择 UI Prefab 扫描目录", Application.dataPath, string.Empty);
                    if (string.IsNullOrEmpty(picked)) return null;
                    string norm = picked.Replace('\\', '/');
                    string dataPath = Application.dataPath.Replace('\\', '/');
                    return norm.StartsWith(dataPath) ? "Assets" + norm.Substring(dataPath.Length) : null;
                },
                fieldName: "zmuikit-lint-folder-field",
                browseBtnName: "zmuikit-lint-folder-browse-btn");
            cfgCard.Add(CreateSettingRow("Prefab 扫描目录", "用于批量巡检的工程相对目录（例如 Assets/UI）", folderWrap));

            // Target Font ObjectField
            var fontField = new ObjectField
            {
                objectType = typeof(TMP_FontAsset),
                allowSceneObjects = false,
                value = m_ProfilerWorkbench.LintTargetFont
            };
            fontField.AddToClassList("zmui-object-field");
            fontField.RegisterValueChangedCallback(evt => m_ProfilerWorkbench.LintTargetFont = evt.newValue as TMP_FontAsset);
            cfgCard.Add(CreateSettingRow("项目规范主字体 (可选)", "一键修复未绑定或误用 Arial / LiberationSans 文本时替换为此字体", fontField, isLast: true));

            // Action toolbar
            int issueCount = m_ProfilerWorkbench.LintIssueCount;
            var btnRow = new VisualElement { style = { marginTop = 12 } };
            btnRow.AddToClassList("zmui-row-wrap");

            Button scanSceneBtn = CreateActionButton(
                "扫描当前打开场景",
                primary: true,
                () =>
                {
                    int n = m_ProfilerWorkbench.ScanLintActiveScene();
                    RebuildProfilerSubStage(animate: false, slideDirection: 1f);
                    ShowToast($"当前场景规范巡检完成：检出 {n} 项隐患", n > 0 ? ZMUIKitBannerTone.Warning : ZMUIKitBannerTone.Success);
                },
                small: true);
            scanSceneBtn.style.marginRight = 8;
            btnRow.Add(scanSceneBtn);

            Button scanFolderBtn = CreateActionButton(
                "扫描目录 UI Prefab",
                primary: false,
                () =>
                {
                    int n = m_ProfilerWorkbench.ScanLintFolder();
                    RebuildProfilerSubStage(animate: false, slideDirection: 1f);
                    ShowToast($"目录 {m_ProfilerWorkbench.LintFolderPath} 规范巡检完成：检出 {n} 项隐患",
                        n > 0 ? ZMUIKitBannerTone.Warning : ZMUIKitBannerTone.Success);
                },
                small: true);
            scanFolderBtn.style.marginRight = 8;
            btnRow.Add(scanFolderBtn);

            Button runJsonBtn = CreateActionButton(
                "运行打包前规范审计 (JSON)",
                primary: false,
                () =>
                {
                    string summary = m_ProfilerWorkbench.RunPreBuildAuditJson();
                    RebuildProfilerSubStage(animate: false, slideDirection: 1f);
                    ShowToast(summary, ZMUIKitBannerTone.Success);
                },
                ZMUIKitIconKind.ShieldCheck,
                small: true);
            runJsonBtn.style.marginRight = 8;
            btnRow.Add(runJsonBtn);

            Button fixAllLintBtn = CreateActionButton(
                $"一键批量修复 ({issueCount})",
                primary: false,
                () =>
                {
                    int fixedCount = m_ProfilerWorkbench.FixAllLintIssues();
                    RebuildProfilerSubStage(animate: false, slideDirection: 1f);
                    ShowToast($"已自动修复 {fixedCount} 项美术规范隐患（支持 Undo）", ZMUIKitBannerTone.Success);
                },
                ZMUIKitIconKind.Check,
                small: true,
                danger: issueCount > 0);
            fixAllLintBtn.SetEnabled(issueCount > 0);
            btnRow.Add(fixAllLintBtn);
            cfgCard.Add(btnRow);

            if (!string.IsNullOrEmpty(m_ProfilerWorkbench.LastPreBuildAuditSummary))
            {
                var auditAlert = CreateAlertBanner(
                    m_ProfilerWorkbench.LastPreBuildAuditSummary,
                    ZMUIKitBannerTone.Accent,
                    ZMUIKitIconKind.ShieldCheck);
                auditAlert.style.marginTop = 10;
                auditAlert.style.marginBottom = 0;
                cfgCard.Add(auditAlert);
            }

            host.Add(cfgCard);

            // Issues list
            IReadOnlyList<ZMLintIssue> issues = m_ProfilerWorkbench.LintIssues;
            var issueCard = CreateCard("巡检结果清单", issues.Count == 0
                ? "当前暂无检出隐患（点击上方按钮开始扫描场景或目录）"
                : $"共检出 {issues.Count} 项 UI 美术规范隐患，支持逐条定位或自动修复");

            if (issues.Count == 0)
            {
                issueCard.Add(CreateAlertBanner(
                    "全部通过！支持检测：1. 非标准缩放  2. Z 轴深度偏移  3. 未绑定规范字体  4. 贴图 Read/Write 或非 Sprite 内存隐患。",
                    ZMUIKitBannerTone.Success,
                    ZMUIKitIconKind.ShieldCheck));
            }
            else
            {
                var listBox = new VisualElement();
                listBox.AddToClassList("zmui-list-container");

                for (int i = 0; i < issues.Count; i++)
                {
                    ZMLintIssue issue = issues[i];
                    int capturedIdx = i;

                    var row = new VisualElement();
                    row.AddToClassList("zmui-list-row");
                    if ((i & 1) == 1) row.AddToClassList("zmui-list-row-alt");
                    if (i == issues.Count - 1) row.AddToClassList("zmui-list-row-last");

                    var left = new VisualElement { style = { flexGrow = 1, flexShrink = 1, flexBasis = 0, minWidth = 0, marginRight = 10 } };
                    left.AddToClassList("zmui-row");

                    var tag = new Label(issue.KindDisplayName);
                    tag.AddToClassList(issue.Kind == ZMLintIssueKind.TextureMemoryHazard ? "zmui-badge-danger" : "zmui-badge-amber");
                    tag.style.marginRight = 8;
                    tag.style.flexShrink = 0;
                    left.Add(tag);

                    left.Add(new Label($"{issue.ScopeName}/{issue.HierarchyPath}  —  {issue.Detail}")
                    {
                        style = { fontSize = 11, color = ZMUIKitEditorStyle.TextLight, flexShrink = 1, whiteSpace = WhiteSpace.Normal }
                    });
                    row.Add(left);

                    var btns = new VisualElement { style = { flexShrink = 0 } };
                    btns.AddToClassList("zmui-row");

                    var pingBtn = new Button(() =>
                    {
                        Object pingObj = !string.IsNullOrEmpty(issue.TextureAssetPath)
                            ? AssetDatabase.LoadAssetAtPath<Object>(issue.TextureAssetPath)
                            : (!string.IsNullOrEmpty(issue.AssetPath)
                                ? AssetDatabase.LoadAssetAtPath<Object>(issue.AssetPath)
                                : issue.TargetObject);
                        if (pingObj != null)
                        {
                            EditorGUIUtility.PingObject(pingObj);
                            Selection.activeObject = pingObj;
                        }
                    }) { text = "定位" };
                    pingBtn.AddToClassList("zmui-btn-mini");
                    btns.Add(pingBtn);

                    bool canFixNow = issue.CanAutoFix
                        && (issue.Kind != ZMLintIssueKind.InvalidFontBinding || m_ProfilerWorkbench.LintTargetFont != null);
                    var fixBtn = new Button(() =>
                    {
                        if (m_ProfilerWorkbench.FixLintIssueAt(capturedIdx))
                        {
                            RebuildProfilerSubStage(animate: false, slideDirection: 1f);
                            ShowToast($"已修复「{issue.KindDisplayName}」隐患", ZMUIKitBannerTone.Success);
                        }
                    }) { text = "修复" };
                    fixBtn.AddToClassList("zmui-btn-mini");
                    fixBtn.SetEnabled(canFixNow);
                    btns.Add(fixBtn);

                    row.Add(btns);
                    listBox.Add(row);
                }

                issueCard.Add(listBox);
            }

            host.Add(issueCard);
        }

        private static VisualElement CreateLegendChip(Color swatchColor, string text)
        {
            var wrap = new VisualElement { style = { marginRight = 14 } };
            wrap.AddToClassList("zmui-row");
            var dot = new VisualElement
            {
                style =
                {
                    width = 10,
                    height = 10,
                    borderTopLeftRadius = 3,
                    borderTopRightRadius = 3,
                    borderBottomLeftRadius = 3,
                    borderBottomRightRadius = 3,
                    backgroundColor = swatchColor,
                    marginRight = 6
                }
            };
            wrap.Add(dot);
            wrap.Add(new Label(text) { style = { fontSize = 11, color = ZMUIKitEditorStyle.TextSecondary } });
            return wrap;
        }

        private void UpdateProfilerKpiLabels()
        {
            if (m_ProfilerWorkbench == null) return;
            if (m_KpiRaycastValue != null)
            {
                m_KpiRaycastValue.text = m_ProfilerWorkbench.TotalRaycastCount.ToString();
                m_KpiRaycastValue.style.color = m_ProfilerWorkbench.RedundantRaycastCount > 0
                    ? ZMUIKitEditorStyle.TextAmber
                    : ZMUIKitEditorStyle.TextGreen;
            }
            if (m_KpiRaycastSub != null)
            {
                m_KpiRaycastSub.text = $"有效 {m_ProfilerWorkbench.ValidRaycastCount} · 冗余 {m_ProfilerWorkbench.RedundantRaycastCount}";
            }
            if (m_KpiBatchValue != null)
            {
                m_KpiBatchValue.text = $"{m_ProfilerWorkbench.TotalEstimatedBatches} Batches";
            }
            if (m_KpiBatchSub != null)
            {
                m_KpiBatchSub.text = $"{m_ProfilerWorkbench.CanvasCount} Canvas · {m_ProfilerWorkbench.TotalBatchBreaks} 处断合批";
            }
            if (m_KpiOverdrawValue != null)
            {
                bool on = ZMUIProfilerWindow.IsOverdrawPreviewEnabled;
                m_KpiOverdrawValue.text = on ? "预览已开启" : "已关闭";
                m_KpiOverdrawValue.style.color = on ? ZMUIKitEditorStyle.TextAmber : ZMUIKitEditorStyle.TextMuted;
            }
            if (m_KpiLintValue != null)
            {
                m_KpiLintValue.text = $"{m_ProfilerWorkbench.LintIssueCount} 项";
                m_KpiLintValue.style.color = m_ProfilerWorkbench.LintIssueCount > 0
                    ? ZMUIKitEditorStyle.TextAmber
                    : ZMUIKitEditorStyle.TextGreen;
            }
        }
    }
}
