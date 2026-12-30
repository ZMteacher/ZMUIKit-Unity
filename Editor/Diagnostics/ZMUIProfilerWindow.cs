using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ZM.UIKit.Core;
using ZM.UIKit.Diagnostics;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// One-click UI Performance Profiler window providing:
    /// 1) RaycastTarget Hit-Area Ghost Overlay (Green = valid interactive, Red = redundant warning) + One-Click Fix All;
    /// 2) Static Canvas Batch-Breaking &amp; AABB Overdraw Hotspot Analyzer with direct PingObject navigation;
    /// 3) One-click GPU Overdraw Heatmap Preview powered by <c>ZM/UI/Debug/Overdraw</c> (Blend One One)
    ///    with 3-tier visual heat legend (1-2 Safe Teal-Green / 3-4 Warning Amber / 5+ Critical Bright Red).
    /// </summary>
    public sealed class ZMUIProfilerWindow : EditorWindow
    {
        public const string OverdrawShaderName = "ZM/UI/Debug/Overdraw";

        private static readonly Color s_TierSafeColor = new Color(0.13f, 0.77f, 0.55f, 0.90f);      // 1-2 layers: Safe Blue-Green
        private static readonly Color s_TierWarnColor = new Color(0.96f, 0.62f, 0.04f, 0.92f);      // 3-4 layers: Warning Orange-Yellow
        private static readonly Color s_TierCriticalColor = new Color(0.94f, 0.27f, 0.27f, 0.95f);  // 5+ layers: Critical Bright Red

        private static bool s_OverdrawPreviewEnabled;
        private static Material s_OverdrawMaterial;
        private static readonly List<Graphic> s_OverriddenGraphics = new List<Graphic>(128);
        private static readonly List<ZMCanvasAnalysisReport> s_SceneOverdrawReports = new List<ZMCanvasAnalysisReport>(8);
        private static readonly Vector3[] s_Corners = new Vector3[4];

        private readonly ZMUIProfilerWorkbench m_Workbench = new ZMUIProfilerWorkbench();
        private int m_SelectedTab;
        private readonly string[] m_Tabs = { "Raycast Auditor", "Batch & Overdraw Analyzer", "美术规范巡检 & 一键修复" };
        private static int s_SceneGuiRefCount;

        public static bool IsOverdrawPreviewEnabled => s_OverdrawPreviewEnabled;

        public static void OpenWindow()
        {
            ZMUIProfilerWindow win = GetWindow<ZMUIProfilerWindow>("ZMUIProfiler");
            win.minSize = new Vector2(580f, 480f);
            win.Show();
        }

        internal static void RegisterSceneGuiConsumer()
        {
            if (s_SceneGuiRefCount == 0)
            {
                SceneView.duringSceneGui -= OnSceneGUI;
                SceneView.duringSceneGui += OnSceneGUI;
                EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
                EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
                AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
                AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
                EditorSceneManager.sceneClosing -= OnSceneClosing;
                EditorSceneManager.sceneClosing += OnSceneClosing;
            }
            s_SceneGuiRefCount++;
        }

        internal static void UnregisterSceneGuiConsumer()
        {
            s_SceneGuiRefCount = Mathf.Max(0, s_SceneGuiRefCount - 1);
            if (s_SceneGuiRefCount == 0)
            {
                SceneView.duringSceneGui -= OnSceneGUI;
                EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
                AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
                EditorSceneManager.sceneClosing -= OnSceneClosing;
                SetOverdrawHeatmapPreview(false);
            }
        }

        private void OnEnable()
        {
            RegisterSceneGuiConsumer();
            m_Workbench.OnDataChanged -= Repaint;
            m_Workbench.OnDataChanged += Repaint;
            m_Workbench.RefreshAuditData();
        }

        private void OnDisable()
        {
            m_Workbench.OnDataChanged -= Repaint;
            UnregisterSceneGuiConsumer();
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (s_OverdrawPreviewEnabled)
            {
                SetOverdrawHeatmapPreview(false);
            }
        }

        private static void OnBeforeAssemblyReload()
        {
            if (s_OverdrawPreviewEnabled)
            {
                SetOverdrawHeatmapPreview(false);
            }
        }

        private static void OnSceneClosing(Scene scene, bool removingScene)
        {
            if (s_OverdrawPreviewEnabled)
            {
                SetOverdrawHeatmapPreview(false);
            }
        }

        /// <summary>
        /// Toggles non-destructive GPU Overdraw Heatmap preview across active UI Canvas Graphics and SceneViews.
        /// Uses <see cref="CanvasRenderer.SetMaterial(Material, int)"/> (never mutates serialized Graphic.material)
        /// and restores cleanly via <see cref="Graphic.SetMaterialDirty"/>.
        /// </summary>
        public static bool SetOverdrawHeatmapPreview(bool enabled)
        {
            if (enabled == s_OverdrawPreviewEnabled && (!enabled || s_OverdrawMaterial != null))
            {
                return s_OverdrawPreviewEnabled;
            }

            if (enabled)
            {
                Shader overdrawShader = Shader.Find(OverdrawShaderName);
                if (overdrawShader == null)
                {
                    Debug.LogError($"[ZMUIProfiler] Could not find shader '{OverdrawShaderName}'.");
                    s_OverdrawPreviewEnabled = false;
                    return false;
                }

                if (s_OverdrawMaterial == null)
                {
                    s_OverdrawMaterial = new Material(overdrawShader)
                    {
                        name = "ZMUI_Overdraw_Heatmap_Preview",
                        hideFlags = HideFlags.HideAndDontSave
                    };
                }

                RestoreOverriddenGraphics();

                Graphic[] graphics = ZMUnityCompat.FindAllObjects<Graphic>();
                for (int i = 0; i < graphics.Length; i++)
                {
                    Graphic g = graphics[i];
                    if (g == null || !g.isActiveAndEnabled || g.canvasRenderer == null) continue;
                    if (g.canvasRenderer.materialCount < 1)
                    {
                        g.canvasRenderer.materialCount = 1;
                    }
                    g.canvasRenderer.SetMaterial(s_OverdrawMaterial, 0);
                    s_OverriddenGraphics.Add(g);
                }

                foreach (SceneView sv in SceneView.sceneViews)
                {
                    if (sv != null)
                    {
                        sv.SetSceneViewShaderReplace(overdrawShader, null);
                    }
                }

                s_OverdrawPreviewEnabled = true;
                RefreshSceneOverdrawReports();
                SceneView.RepaintAll();
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
                return true;
            }
            else
            {
                RestoreOverriddenGraphics();

                foreach (SceneView sv in SceneView.sceneViews)
                {
                    if (sv != null)
                    {
                        sv.SetSceneViewShaderReplace(null, null);
                    }
                }

                if (s_OverdrawMaterial != null)
                {
                    DestroyImmediate(s_OverdrawMaterial);
                    s_OverdrawMaterial = null;
                }

                s_OverdrawPreviewEnabled = false;
                s_SceneOverdrawReports.Clear();
                Canvas.ForceUpdateCanvases();
                SceneView.RepaintAll();
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
                return false;
            }
        }

        private static void RestoreOverriddenGraphics()
        {
            for (int i = 0; i < s_OverriddenGraphics.Count; i++)
            {
                Graphic g = s_OverriddenGraphics[i];
                if (g != null)
                {
                    g.SetMaterialDirty();
                }
            }
            s_OverriddenGraphics.Clear();
        }

        private static void RefreshSceneOverdrawReports()
        {
            s_SceneOverdrawReports.Clear();
            Canvas[] canvases = ZMUnityCompat.FindAllObjects<Canvas>();
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].isActiveAndEnabled)
                {
                    s_SceneOverdrawReports.Add(ZMCanvasBatchAnalyzer.AnalyzeCanvas(canvases[i]));
                }
            }
        }

        private void OnGUI()
        {
            m_SelectedTab = GUILayout.Toolbar(m_SelectedTab, m_Tabs, GUILayout.Height(26f));
            EditorGUILayout.Space(6f);
            m_Workbench.DrawSubTab(m_SelectedTab, useInternalScrollView: true);
        }

        internal static void DrawOverdrawLegend()
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Overdraw 图例:", EditorStyles.miniBoldLabel, GUILayout.Width(96f));
                DrawLegendBadge(s_TierSafeColor, "1~2 层 · 安全 (蓝绿)");
                DrawLegendBadge(s_TierWarnColor, "3~4 层 · 警告 (橙黄)");
                DrawLegendBadge(s_TierCriticalColor, "5+ 层 · 高危 (亮红)");
            }
        }

        private static void DrawLegendBadge(Color swatchColor, string text)
        {
            Rect swatchRect = GUILayoutUtility.GetRect(14f, 14f, GUILayout.Width(14f), GUILayout.Height(14f));
            swatchRect.y += 2f;
            EditorGUI.DrawRect(swatchRect, swatchColor);
            EditorGUILayout.LabelField(text, EditorStyles.miniLabel, GUILayout.MinWidth(115f));
        }

        public static Color ClassifyOverdrawTierColor(int layerCount, out string tierLabel)
        {
            if (layerCount >= 5)
            {
                tierLabel = "高危";
                return s_TierCriticalColor;
            }
            if (layerCount >= 3)
            {
                tierLabel = "警告";
                return s_TierWarnColor;
            }
            tierLabel = "安全";
            return s_TierSafeColor;
        }

        private static void OnSceneGUI(SceneView sceneView)
        {
            Color prevColor = Handles.color;

            if (s_OverdrawPreviewEnabled)
            {
                for (int r = 0; r < s_SceneOverdrawReports.Count; r++)
                {
                    ZMCanvasAnalysisReport report = s_SceneOverdrawReports[r];
                    if (report == null) continue;

                    for (int h = 0; h < report.OverdrawHotspots.Count; h++)
                    {
                        ZMOverdrawHotspot hot = report.OverdrawHotspots[h];
                        if (hot.Graphic == null) continue;

                        int totalLayers = hot.OverlapCount + 1;
                        hot.Graphic.rectTransform.GetWorldCorners(s_Corners);
                        Handles.color = ClassifyOverdrawTierColor(totalLayers, out _);
                        Handles.DrawAAPolyLine(totalLayers >= 5 ? 3f : 1.75f,
                            s_Corners[0], s_Corners[1], s_Corners[2], s_Corners[3], s_Corners[0]);
                    }
                }

                Handles.BeginGUI();
                GUILayout.BeginArea(new Rect(14f, 14f, 320f, 76f), EditorStyles.helpBox);
                GUILayout.Label("ZMUIProfiler · GPU Overdraw Heatmap (Active)", EditorStyles.boldLabel);
                GUILayout.Label("1~2 层: 安全 (蓝绿) | 3~4 层: 警告 (橙黄) | 5+ 层: 高危 (亮红)", EditorStyles.miniLabel);
                if (GUILayout.Button("退出热力图预览", GUILayout.Height(20f)))
                {
                    SetOverdrawHeatmapPreview(false);
                }
                GUILayout.EndArea();
                Handles.EndGUI();
            }

            Handles.color = prevColor;
        }
    }

    /// <summary>
    /// Shared diagnostic &amp; fix workbench reused 100% by both <see cref="ZMUIProfilerWindow"/>
    /// and the embedded Profiler tab inside <see cref="ZMUIKitWindow"/> (zero duplicated logic).
    /// </summary>
    internal sealed class ZMUIProfilerWorkbench
    {
        private readonly List<ZMRaycastAuditEntry> m_AuditEntries = new List<ZMRaycastAuditEntry>(128);
        private readonly List<ZMCanvasAnalysisReport> m_CanvasReports = new List<ZMCanvasAnalysisReport>(8);
        private readonly List<ZMLintIssue> m_LintIssues = new List<ZMLintIssue>(64);
        private string m_LintFolderPath = "Assets";
        private TMP_FontAsset m_LintTargetFont;
        private string m_LastPreBuildAuditSummary;
        private Vector2 m_ScrollPos;

        public event System.Action OnDataChanged;

        public IReadOnlyList<ZMRaycastAuditEntry> AuditEntries => m_AuditEntries;
        public IReadOnlyList<ZMCanvasAnalysisReport> CanvasReports => m_CanvasReports;
        public IReadOnlyList<ZMLintIssue> LintIssues => m_LintIssues;
        public string LintFolderPath
        {
            get => m_LintFolderPath;
            set => m_LintFolderPath = string.IsNullOrEmpty(value) ? "Assets" : value;
        }
        public TMP_FontAsset LintTargetFont
        {
            get => m_LintTargetFont;
            set => m_LintTargetFont = value;
        }

        public int TotalRaycastCount => m_AuditEntries.Count;
        public int ValidRaycastCount { get; private set; }
        public int RedundantRaycastCount { get; private set; }
        public int CanvasCount => m_CanvasReports.Count;
        public int TotalEstimatedBatches { get; private set; }
        public int TotalBatchBreaks { get; private set; }
        public int LintIssueCount => m_LintIssues.Count;
        public string LastPreBuildAuditSummary => m_LastPreBuildAuditSummary;

        public void FixSingleRaycastTarget(Graphic graphic)
        {
            if (graphic == null) return;
            Undo.RecordObject(graphic, "Disable Redundant RaycastTarget");
            graphic.raycastTarget = false;
            EditorUtility.SetDirty(graphic);
            RefreshAuditData();
            SceneView.RepaintAll();
        }

        public int ScanLintActiveScene()
        {
            m_LintIssues.Clear();
            m_LintIssues.AddRange(ZMUIPrefabLinter.ScanActiveScene(m_LintTargetFont));
            OnDataChanged?.Invoke();
            return m_LintIssues.Count;
        }

        public int ScanLintFolder(string folderPath = null)
        {
            if (!string.IsNullOrEmpty(folderPath))
            {
                m_LintFolderPath = folderPath;
            }
            m_LintIssues.Clear();
            m_LintIssues.AddRange(ZMUIPrefabLinter.ScanPrefabsInFolder(m_LintFolderPath, m_LintTargetFont));
            OnDataChanged?.Invoke();
            return m_LintIssues.Count;
        }

        public int FixAllLintIssues()
        {
            int count = ZMUIPrefabLinter.FixAllIssues(m_LintIssues, m_LintTargetFont);
            Debug.Log($"[ZMUIPrefabLinter] 一键批量修复完成：共修复 {count} 项美术规范隐患。");
            m_LintIssues.Clear();
            m_LintIssues.AddRange(ZMUIPrefabLinter.ScanActiveScene(m_LintTargetFont));
            OnDataChanged?.Invoke();
            return count;
        }

        public bool FixLintIssueAt(int index)
        {
            if (index < 0 || index >= m_LintIssues.Count) return false;
            if (ZMUIPrefabLinter.FixIssue(m_LintIssues[index], m_LintTargetFont))
            {
                m_LintIssues.RemoveAt(index);
                OnDataChanged?.Invoke();
                return true;
            }
            return false;
        }

        public void RefreshAuditData()
        {
            ZMUIRaycastAnalyzer.ScanGraphics(m_AuditEntries);
            m_AuditEntries.Sort((a, b) => b.Status.CompareTo(a.Status));

            int valid = 0;
            int redundant = 0;
            for (int i = 0; i < m_AuditEntries.Count; i++)
            {
                if (m_AuditEntries[i].Status == ZMRaycastStatus.RedundantWarning) redundant++;
                else if (m_AuditEntries[i].Status == ZMRaycastStatus.ValidInteractive) valid++;
            }
            ValidRaycastCount = valid;
            RedundantRaycastCount = redundant;

            RefreshCanvasReports(notify: false);
            OnDataChanged?.Invoke();
        }

        public void RefreshCanvasReports(bool notify = true)
        {
            m_CanvasReports.Clear();
            int totalBatches = 0;
            int totalBreaks = 0;
            Canvas[] canvases = ZMUnityCompat.FindAllObjects<Canvas>();
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].isActiveAndEnabled)
                {
                    ZMCanvasAnalysisReport report = ZMCanvasBatchAnalyzer.AnalyzeCanvas(canvases[i]);
                    m_CanvasReports.Add(report);
                    totalBatches += report.EstimatedBatchCount;
                    totalBreaks += report.BatchBreaks.Count;
                }
            }

            TotalEstimatedBatches = totalBatches;
            TotalBatchBreaks = totalBreaks;
            if (notify) OnDataChanged?.Invoke();
        }

        public string RunPreBuildAuditJson()
        {
            ZMBuildAuditReport audit = ZMTmpBuildPreprocessor.RunBuildAudit(
                clearDynamicFonts: false,
                writeJsonReport: true,
                customOutputPath: null);
            m_LastPreBuildAuditSummary =
                $"打包前规范审计已导出 {ZMTmpBuildPreprocessor.DefaultAuditReportRelativePath}：动态字体缓存 {audit.dynamicFontAssetsWithCache} · " +
                $"ZMText {audit.totalZMTextCount}（缺失本地化 Key {audit.missingLocalizationKeyCount}）· " +
                $"Emoji 合规 {(audit.emojiLiteFlagCompliancePassed ? "PASS" : "FAIL")}（未过滤 {audit.unfilteredEmojiTextCount}）· " +
                $"冗余射线 {audit.redundantRaycastTargetCount}/{audit.activeRaycastTargetCount}";
            Debug.Log("[ZMUIKit] " + m_LastPreBuildAuditSummary);
            OnDataChanged?.Invoke();
            return m_LastPreBuildAuditSummary;
        }

        public int DisableAllRedundantRaycastTargets()
        {
            int fixedCount = 0;
            for (int i = 0; i < m_AuditEntries.Count; i++)
            {
                ZMRaycastAuditEntry entry = m_AuditEntries[i];
                if (entry.Status == ZMRaycastStatus.RedundantWarning && entry.Graphic != null)
                {
                    Undo.RecordObject(entry.Graphic, "Disable Redundant RaycastTargets");
                    entry.Graphic.raycastTarget = false;
                    EditorUtility.SetDirty(entry.Graphic);
                    fixedCount++;
                }
            }

            Debug.Log($"[ZMUIProfiler] Disabled {fixedCount} redundant RaycastTarget(s).");
            RefreshAuditData();
            SceneView.RepaintAll();
            return fixedCount;
        }

        public void DrawSubTab(int subTabIndex, bool useInternalScrollView)
        {
            if (subTabIndex == 0)
            {
                DrawRaycastTab(useInternalScrollView);
            }
            else if (subTabIndex == 1)
            {
                DrawBatchAndOverdrawTab(useInternalScrollView);
            }
            else
            {
                DrawPrefabLinterTab(useInternalScrollView);
            }
        }

        public void DrawRaycastTab(bool useInternalScrollView)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                bool currentOverlay = ZMUIKitSettings.ShowRaycastHitboxes;
                bool nextOverlay = GUILayout.Toggle(
                    currentOverlay,
                    currentOverlay ? "Raycast Hitbox Overlay: ON (Green=Valid / White=Visual / Red=Redundant)" : "Raycast Hitbox Overlay: OFF",
                    "Button",
                    GUILayout.Height(28f));

                if (nextOverlay != currentOverlay)
                {
                    ZMUIKitSettingsEditor.SetShowRaycastHitboxes(nextOverlay);
                    OnDataChanged?.Invoke();
                }

                if (GUILayout.Button("Rescan Scene", GUILayout.Width(110f), GUILayout.Height(28f)))
                {
                    RefreshAuditData();
                }
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.HelpBox(
                $"Active RaycastTargets: {m_AuditEntries.Count}  |  Valid Interactive (Green): {ValidRaycastCount}  |  Redundant Warnings (Red): {RedundantRaycastCount}",
                RedundantRaycastCount > 0 ? MessageType.Warning : MessageType.Info);

            using (new EditorGUI.DisabledScope(RedundantRaycastCount == 0))
            {
                if (GUILayout.Button($"Disable All {RedundantRaycastCount} Redundant RaycastTarget(s)", GUILayout.Height(28f)))
                {
                    DisableAllRedundantRaycastTargets();
                }
            }

            EditorGUILayout.Space(6f);
            if (useInternalScrollView)
            {
                m_ScrollPos = EditorGUILayout.BeginScrollView(m_ScrollPos);
            }

            for (int i = 0; i < m_AuditEntries.Count; i++)
            {
                ZMRaycastAuditEntry entry = m_AuditEntries[i];
                if (entry.Graphic == null) continue;

                bool isRedundant = entry.Status == ZMRaycastStatus.RedundantWarning;
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    Color prevColor = GUI.color;
                    GUI.color = isRedundant ? new Color(1f, 0.45f, 0.45f) : new Color(0.45f, 1f, 0.55f);
                    EditorGUILayout.LabelField(isRedundant ? "[REDUNDANT]" : "[VALID]", GUILayout.Width(90f));
                    GUI.color = prevColor;

                    EditorGUILayout.LabelField(
                        $"{entry.Graphic.name} ({entry.Graphic.GetType().Name})",
                        EditorStyles.label);

                    if (GUILayout.Button("Ping", GUILayout.Width(48f)))
                    {
                        EditorGUIUtility.PingObject(entry.Graphic.gameObject);
                        Selection.activeGameObject = entry.Graphic.gameObject;
                    }

                    if (isRedundant && GUILayout.Button("Fix", GUILayout.Width(44f)))
                    {
                        Undo.RecordObject(entry.Graphic, "Disable Redundant RaycastTarget");
                        entry.Graphic.raycastTarget = false;
                        EditorUtility.SetDirty(entry.Graphic);
                        RefreshAuditData();
                        break;
                    }
                }
            }

            if (useInternalScrollView)
            {
                EditorGUILayout.EndScrollView();
            }
        }

        public void DrawBatchAndOverdrawTab(bool useInternalScrollView)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                bool previewOn = ZMUIProfilerWindow.IsOverdrawPreviewEnabled;
                Color prevBg = GUI.backgroundColor;
                GUI.backgroundColor = previewOn ? new Color(1f, 0.55f, 0.35f) : prevBg;
                bool nextHeatmap = GUILayout.Toggle(
                    previewOn,
                    previewOn ? "GPU Overdraw Heatmap: ON (点击关闭并还原材质)" : "GPU Overdraw Heatmap: OFF (一键热力图预览)",
                    "Button",
                    GUILayout.Height(30f));
                GUI.backgroundColor = prevBg;

                if (nextHeatmap != previewOn)
                {
                    ZMUIProfilerWindow.SetOverdrawHeatmapPreview(nextHeatmap);
                    OnDataChanged?.Invoke();
                }

                if (GUILayout.Button("Re-Analyze Canvases", GUILayout.Width(150f), GUILayout.Height(30f)))
                {
                    RefreshCanvasReports();
                    if (ZMUIProfilerWindow.IsOverdrawPreviewEnabled)
                    {
                        ZMUIProfilerWindow.SetOverdrawHeatmapPreview(false);
                        ZMUIProfilerWindow.SetOverdrawHeatmapPreview(true);
                    }
                }
            }

            ZMUIProfilerWindow.DrawOverdrawLegend();

            EditorGUILayout.Space(6f);
            if (useInternalScrollView)
            {
                m_ScrollPos = EditorGUILayout.BeginScrollView(m_ScrollPos);
            }

            for (int c = 0; c < m_CanvasReports.Count; c++)
            {
                ZMCanvasAnalysisReport report = m_CanvasReports[c];
                if (report.Canvas == null) continue;

                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField(
                    $"Canvas: {report.Canvas.name}  |  Visible Graphics: {report.TotalVisibleGraphics}  |  Est. Batches: {report.EstimatedBatchCount}  |  Breaks: {report.BatchBreaks.Count}",
                    EditorStyles.boldLabel);

                if (report.BatchBreaks.Count > 0)
                {
                    EditorGUILayout.LabelField("Batch Break Causes:", EditorStyles.miniBoldLabel);
                    for (int i = 0; i < report.BatchBreaks.Count; i++)
                    {
                        ZMBatchBreakRecord br = report.BatchBreaks[i];
                        if (br.CurrentGraphic == null) continue;

                        using (new EditorGUILayout.HorizontalScope())
                        {
                            string prevName = br.PreviousGraphic != null ? br.PreviousGraphic.name : "(root)";
                            EditorGUILayout.LabelField(
                                $"Batch #{br.BatchIndex}: {prevName} -> {br.CurrentGraphic.name}  [{br.Reasons}]",
                                EditorStyles.miniLabel);

                            if (GUILayout.Button("Ping", GUILayout.Width(48f)))
                            {
                                EditorGUIUtility.PingObject(br.CurrentGraphic.gameObject);
                                Selection.activeGameObject = br.CurrentGraphic.gameObject;
                            }
                        }
                    }
                }

                if (report.OverdrawHotspots.Count > 0)
                {
                    EditorGUILayout.Space(4f);
                    EditorGUILayout.LabelField("Top Overdraw Overlap Hotspots:", EditorStyles.miniBoldLabel);
                    int limit = Mathf.Min(10, report.OverdrawHotspots.Count);
                    for (int i = 0; i < limit; i++)
                    {
                        ZMOverdrawHotspot hot = report.OverdrawHotspots[i];
                        if (hot.Graphic == null || hot.OverlapCount <= 0) continue;

                        int totalLayers = hot.OverlapCount + 1;
                        Color tierColor = ZMUIProfilerWindow.ClassifyOverdrawTierColor(totalLayers, out string tierTag);

                        using (new EditorGUILayout.HorizontalScope())
                        {
                            Color prevColor = GUI.color;
                            GUI.color = tierColor;
                            EditorGUILayout.LabelField($"[{tierTag} {totalLayers}层]", GUILayout.Width(86f));
                            GUI.color = prevColor;

                            EditorGUILayout.LabelField(
                                $"{hot.Graphic.name} ({hot.Graphic.GetType().Name})  |  Overlaps: {hot.OverlapCount}",
                                EditorStyles.miniLabel);

                            if (GUILayout.Button("Ping", GUILayout.Width(48f)))
                            {
                                EditorGUIUtility.PingObject(hot.Graphic.gameObject);
                                Selection.activeGameObject = hot.Graphic.gameObject;
                            }
                        }
                    }
                }

                EditorGUILayout.EndVertical();
                EditorGUILayout.Space(4f);
            }

            if (useInternalScrollView)
            {
                EditorGUILayout.EndScrollView();
            }
        }

        public void DrawPrefabLinterTab(bool useInternalScrollView)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                m_LintFolderPath = EditorGUILayout.TextField(
                    new GUIContent("Prefab 扫描目录", "用于批量巡检的工程相对目录（例如 Assets/UI）"),
                    m_LintFolderPath);
                m_LintTargetFont = (TMP_FontAsset)EditorGUILayout.ObjectField(
                    new GUIContent("项目规范主字体 (可选)", "一键修复未绑定/误用 Arial 或 LiberationSans 文本时替换为此字体"),
                    m_LintTargetFont,
                    typeof(TMP_FontAsset),
                    allowSceneObjects: false);

                EditorGUILayout.Space(4f);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("扫描当前打开场景", GUILayout.Height(26f)))
                    {
                        m_LintIssues.Clear();
                        m_LintIssues.AddRange(ZMUIPrefabLinter.ScanActiveScene(m_LintTargetFont));
                        OnDataChanged?.Invoke();
                    }

                    if (GUILayout.Button("扫描目录 UI Prefab", GUILayout.Height(26f)))
                    {
                        m_LintIssues.Clear();
                        m_LintIssues.AddRange(ZMUIPrefabLinter.ScanPrefabsInFolder(m_LintFolderPath, m_LintTargetFont));
                        OnDataChanged?.Invoke();
                    }

                    if (GUILayout.Button("运行打包前规范审计 (JSON)", GUILayout.Height(26f)))
                    {
                        RunPreBuildAuditJson();
                    }

                    using (new EditorGUI.DisabledScope(m_LintIssues.Count == 0))
                    {
                        if (GUILayout.Button($"一键批量修复 ({m_LintIssues.Count})", GUILayout.Height(26f)))
                        {
                            int count = ZMUIPrefabLinter.FixAllIssues(m_LintIssues, m_LintTargetFont);
                            Debug.Log($"[ZMUIPrefabLinter] 一键批量修复完成：共修复 {count} 项美术规范隐患。");
                            m_LintIssues.Clear();
                            m_LintIssues.AddRange(ZMUIPrefabLinter.ScanActiveScene(m_LintTargetFont));
                            OnDataChanged?.Invoke();
                        }
                    }
                }

                if (!string.IsNullOrEmpty(m_LastPreBuildAuditSummary))
                {
                    EditorGUILayout.Space(4f);
                    EditorGUILayout.HelpBox(m_LastPreBuildAuditSummary, MessageType.Info);
                }
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.HelpBox(
                m_LintIssues.Count == 0
                    ? "当前暂无检出隐患（支持巡检：1. 非标准缩放  2. Z 轴深度偏移  3. 未绑定规范字体  4. 贴图 Read/Write 或非 Sprite 隐患）。"
                    : $"共检出 {m_LintIssues.Count} 项 UI 美术规范隐患，可逐条定位或一键批量自动修复（支持 Undo）。",
                m_LintIssues.Count > 0 ? MessageType.Warning : MessageType.Info);

            if (useInternalScrollView)
            {
                m_ScrollPos = EditorGUILayout.BeginScrollView(m_ScrollPos);
            }
            for (int i = 0; i < m_LintIssues.Count; i++)
            {
                ZMLintIssue issue = m_LintIssues[i];
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    Color prev = GUI.color;
                    GUI.color = issue.Kind == ZMLintIssueKind.TextureMemoryHazard
                        ? new Color(1f, 0.55f, 0.45f)
                        : new Color(1f, 0.82f, 0.35f);
                    EditorGUILayout.LabelField($"[{issue.KindDisplayName}]", GUILayout.Width(112f));
                    GUI.color = prev;

                    EditorGUILayout.LabelField(
                        $"{issue.ScopeName}/{issue.HierarchyPath}  —  {issue.Detail}",
                        EditorStyles.miniLabel);

                    if (GUILayout.Button("定位", GUILayout.Width(46f)))
                    {
                        UnityEngine.Object pingObj = !string.IsNullOrEmpty(issue.TextureAssetPath)
                            ? AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(issue.TextureAssetPath)
                            : (!string.IsNullOrEmpty(issue.AssetPath)
                                ? AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(issue.AssetPath)
                                : issue.TargetObject);
                        if (pingObj != null)
                        {
                            EditorGUIUtility.PingObject(pingObj);
                            Selection.activeObject = pingObj;
                        }
                    }

                    bool canFixNow = issue.CanAutoFix
                        && (issue.Kind != ZMLintIssueKind.InvalidFontBinding || m_LintTargetFont != null);
                    using (new EditorGUI.DisabledScope(!canFixNow))
                    {
                        if (GUILayout.Button("修复", GUILayout.Width(46f)))
                        {
                            if (ZMUIPrefabLinter.FixIssue(issue, m_LintTargetFont))
                            {
                                m_LintIssues.RemoveAt(i);
                                OnDataChanged?.Invoke();
                                GUIUtility.ExitGUI();
                                return;
                            }
                        }
                    }
                }
            }
            if (useInternalScrollView)
            {
                EditorGUILayout.EndScrollView();
            }
        }
    }
}
