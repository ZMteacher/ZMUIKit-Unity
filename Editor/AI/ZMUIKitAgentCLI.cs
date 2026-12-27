using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.Diagnostics;

namespace ZM.UIKit.Editor.AI
{
    [Serializable]
    public sealed class ZMUIAuditIssueDto
    {
        public string severity = "Warning";
        public string code = string.Empty;
        public string hierarchyPath = string.Empty;
        public string detail = string.Empty;
        public string fixHint = string.Empty;
    }

    [Serializable]
    public sealed class ZMUIAuditBatchBreakDto
    {
        public int batchIndex;
        public string previousObject = string.Empty;
        public string currentObject = string.Empty;
        public string reasons = string.Empty;
    }

    [Serializable]
    public sealed class ZMUIAuditReport
    {
        public bool success;
        public string assetPath = string.Empty;
        public int issueCount;
        public int errorCount;
        public int warningCount;
        public int totalVisibleGraphics;
        public int estimatedBatches;
        public int batchBreakCount;
        public int redundantRaycastCount;
        public int maxOverdrawOverlap;
        public ZMUIAuditIssueDto[] issues = Array.Empty<ZMUIAuditIssueDto>();
        public ZMUIAuditBatchBreakDto[] batchBreaks = Array.Empty<ZMUIAuditBatchBreakDto>();
        public string[] errors = Array.Empty<string>();

        public string ToJson(bool pretty = true) => JsonUtility.ToJson(this, pretty);
    }

    [Serializable]
    public sealed class ZMUIRenderPreviewReport
    {
        public bool success;
        public string assetPath = string.Empty;
        public string pngPath = string.Empty;
        public bool pngSaved;
        public int width;
        public int height;
        public long fileBytes;
        public string renderNote = string.Empty;
        public string[] errors = Array.Empty<string>();

        public string ToJson(bool pretty = true) => JsonUtility.ToJson(this, pretty);
    }

    /// <summary>
    /// Zero-modal headless Agent CLI &amp; programmatic facade for AI coding agents and CI pipelines:
    /// 1) <see cref="CompileBlueprint()"/>: Compiles declarative JSON Blueprints into Unity Prefabs via <see cref="ZMUIFactory"/>;
    /// 2) <see cref="AuditAsset()"/>: Runs <see cref="ZMUIPrefabLinter"/> + <see cref="ZMCanvasBatchAnalyzer"/> + redundant raycast &amp; SDF channel audits;
    /// 3) <see cref="RenderPreview()"/>: Renders any UI Prefab or Scene offscreen via ScreenSpaceCamera + RenderTexture to PNG for multimodal visual verification.
    /// </summary>
    public static class ZMUIKitAgentCLI
    {
        private const int UILayer = 5;

        // =========================================================================
        // 1. CompileBlueprint (Batchmode + Direct C# API)
        // =========================================================================

        /// <summary>
        /// Unity batchmode entry:
        /// <c>-executeMethod ZM.UIKit.Editor.AI.ZMUIKitAgentCLI.CompileBlueprint -zmuikitBlueprint &lt;jsonPath&gt; -zmuikitOutPrefab &lt;assetPath&gt; [-zmuikitResult &lt;receiptJsonPath&gt;]</c>
        /// </summary>
        public static void CompileBlueprint()
        {
            string blueprintPath = GetArg("-zmuikitBlueprint");
            string outPrefabPath = GetArg("-zmuikitOutPrefab");
            string receiptPath = GetArg("-zmuikitResult");

            ZMUIBlueprintCompileResult result = CompileBlueprint(blueprintPath, outPrefabPath, receiptPath);
            EmitBatchOutput(result.ToJson(true), result.success);
        }

        public static ZMUIBlueprintCompileResult CompileBlueprint(
            string blueprintJsonPath,
            string outPrefabAssetPath,
            string receiptJsonPath = null,
            TMP_FontAsset overrideFont = null)
        {
            ZMUIBlueprintCompileResult result = ZMUIKitBlueprintCompiler.CompileFromFile(
                blueprintJsonPath,
                outPrefabAssetPath,
                overrideFont);

            WriteOptionalJson(receiptJsonPath, result.ToJson(true));
            return result;
        }

        // =========================================================================
        // 2. AuditAsset (Batchmode + Direct C# API)
        // =========================================================================

        /// <summary>
        /// Unity batchmode entry:
        /// <c>-executeMethod ZM.UIKit.Editor.AI.ZMUIKitAgentCLI.AuditAsset -zmuikitAudit &lt;assetPath&gt; [-zmuikitReport &lt;reportJsonPath&gt;]</c>
        /// </summary>
        public static void AuditAsset()
        {
            string assetPath = GetArg("-zmuikitAudit");
            string reportPath = GetArg("-zmuikitReport");

            ZMUIAuditReport report = AuditAsset(assetPath, reportPath);
            EmitBatchOutput(report.ToJson(true), report.success);
        }

        public static ZMUIAuditReport AuditAsset(
            string assetPath,
            string reportJsonPath = null,
            TMP_FontAsset recommendedFont = null)
        {
            var report = new ZMUIAuditReport
            {
                assetPath = ZMUIKitBlueprintCompiler.NormalizeAssetPath(assetPath)
            };
            var issues = new List<ZMUIAuditIssueDto>(32);
            var batchBreakDtos = new List<ZMUIAuditBatchBreakDto>(32);
            var fatalErrors = new List<string>();

            if (string.IsNullOrWhiteSpace(report.assetPath) || !File.Exists(report.assetPath))
            {
                fatalErrors.Add($"Target asset not found: '{report.assetPath}'.");
                return FinalizeAuditReport(report, issues, batchBreakDtos, fatalErrors, reportJsonPath);
            }

            if (report.assetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            {
                AuditPrefabAsset(report, issues, batchBreakDtos, fatalErrors, recommendedFont);
            }
            else if (report.assetPath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
            {
                AuditSceneAsset(report, issues, batchBreakDtos, fatalErrors, recommendedFont);
            }
            else
            {
                fatalErrors.Add($"AuditAsset only supports '.prefab' or '.unity' assets, got '{report.assetPath}'.");
            }

            return FinalizeAuditReport(report, issues, batchBreakDtos, fatalErrors, reportJsonPath);
        }

        // =========================================================================
        // 3. RenderPreview (Batchmode + Direct C# API)
        // =========================================================================

        /// <summary>
        /// Unity batchmode entry:
        /// <c>-executeMethod ZM.UIKit.Editor.AI.ZMUIKitAgentCLI.RenderPreview -zmuikitPreview &lt;assetPath&gt; -zmuikitPng &lt;pngPath&gt; [-width 1920 -height 1080] [-zmuikitResult &lt;receiptJsonPath&gt;]</c>
        /// </summary>
        public static void RenderPreview()
        {
            string assetPath = GetArg("-zmuikitPreview");
            string pngPath = GetArg("-zmuikitPng");
            string receiptPath = GetArg("-zmuikitResult");
            int width = ParseIntArg("-width", 1920);
            int height = ParseIntArg("-height", 1080);

            ZMUIRenderPreviewReport report = RenderPreview(assetPath, pngPath, width, height, receiptPath);
            EmitBatchOutput(report.ToJson(true), report.success);
        }

        public static ZMUIRenderPreviewReport RenderPreview(
            string assetPath,
            string outPngPath,
            int width = 1920,
            int height = 1080,
            string receiptJsonPath = null)
        {
            int w = Mathf.Clamp(width, 256, 4096);
            int h = Mathf.Clamp(height, 256, 4096);
            string normAsset = ZMUIKitBlueprintCompiler.NormalizeAssetPath(assetPath);

            var report = new ZMUIRenderPreviewReport
            {
                assetPath = normAsset,
                pngPath = string.IsNullOrWhiteSpace(outPngPath) ? string.Empty : Path.GetFullPath(outPngPath).Replace('\\', '/'),
                width = w,
                height = h
            };

            if (string.IsNullOrWhiteSpace(normAsset) || !File.Exists(normAsset))
            {
                report.success = false;
                report.errors = new[] { $"Preview target asset not found: '{normAsset}'." };
                WriteOptionalJson(receiptJsonPath, report.ToJson(true));
                return report;
            }

            if (string.IsNullOrWhiteSpace(outPngPath))
            {
                report.success = false;
                report.errors = new[] { "outPngPath is empty." };
                WriteOptionalJson(receiptJsonPath, report.ToJson(true));
                return report;
            }

            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                report.success = false;
                report.pngSaved = false;
                report.renderNote = "Skipped GPU RenderPreview because Unity is running with -nographics (GraphicsDeviceType.Null).";
                report.errors = new[] { report.renderNote };
                WriteOptionalJson(receiptJsonPath, report.ToJson(true));
                return report;
            }

            if (normAsset.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            {
                RenderPrefabOffscreen(normAsset, outPngPath, w, h, report);
            }
            else if (normAsset.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
            {
                RenderSceneOffscreen(normAsset, outPngPath, w, h, report);
            }
            else
            {
                report.success = false;
                report.errors = new[] { $"RenderPreview only supports '.prefab' or '.unity', got '{normAsset}'." };
            }

            WriteOptionalJson(receiptJsonPath, report.ToJson(true));
            return report;
        }

        // =========================================================================
        // Audit Internals
        // =========================================================================

        private static void AuditPrefabAsset(
            ZMUIAuditReport report,
            List<ZMUIAuditIssueDto> issues,
            List<ZMUIAuditBatchBreakDto> batchBreakDtos,
            List<string> fatalErrors,
            TMP_FontAsset recommendedFont)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(report.assetPath);
            if (prefab == null)
            {
                AssetDatabase.ImportAsset(report.assetPath, ImportAssetOptions.ForceSynchronousImport);
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(report.assetPath);
            }

            if (prefab == null)
            {
                fatalErrors.Add($"Failed to load Prefab asset at '{report.assetPath}'.");
                return;
            }

            // 1. Run ZMUIPrefabLinter rules
            var lintIssues = new List<ZMLintIssue>(16);
            ZMUIPrefabLinter.ScanGameObjectHierarchy(
                prefab,
                Path.GetFileNameWithoutExtension(report.assetPath),
                report.assetPath,
                recommendedFont,
                lintIssues);
            AppendLintIssues(lintIssues, issues);

            // 2. Stage instance in a temporary Canvas for accurate Depth-sorted batching, raycast & SDF channel analysis
            GameObject stageCanvasGo = null;
            try
            {
                stageCanvasGo = new GameObject("__ZMUIKit_AuditStage__", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                stageCanvasGo.hideFlags = HideFlags.HideAndDontSave;
                stageCanvasGo.layer = UILayer;

                Canvas stageCanvas = stageCanvasGo.GetComponent<Canvas>();
                stageCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                ZMVertexChannelPacker.EnsureCanvasChannels(stageCanvas);
                stageCanvasGo.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);

                GameObject instance = UnityEngine.Object.Instantiate(prefab, stageCanvasGo.transform, false);
                instance.name = prefab.name;
                instance.SetActive(true);

                // Check SDF channel compliance if prefab owns its own Canvas
                Canvas ownedCanvas = instance.GetComponent<Canvas>();
                if (ownedCanvas != null)
                {
                    AuditSdfCanvasChannels(instance, ownedCanvas, issues);
                }

                // Check redundant raycast targets on pure display graphics
                report.redundantRaycastCount = AuditRedundantRaycasts(instance, issues);

                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(stageCanvasGo.GetComponent<RectTransform>());

                Canvas analyzeTarget = ownedCanvas != null ? ownedCanvas : stageCanvas;
                ZMCanvasAnalysisReport batchReport = ZMCanvasBatchAnalyzer.AnalyzeCanvas(analyzeTarget);
                PopulateBatchMetrics(report, batchReport, batchBreakDtos);
            }
            finally
            {
                if (stageCanvasGo != null)
                {
                    UnityEngine.Object.DestroyImmediate(stageCanvasGo);
                }
            }
        }

        private static void AuditSceneAsset(
            ZMUIAuditReport report,
            List<ZMUIAuditIssueDto> issues,
            List<ZMUIAuditBatchBreakDto> batchBreakDtos,
            List<string> fatalErrors,
            TMP_FontAsset recommendedFont)
        {
            Scene opened = EditorSceneManager.OpenScene(report.assetPath, OpenSceneMode.Additive);
            if (!opened.IsValid())
            {
                fatalErrors.Add($"Failed to open Scene at '{report.assetPath}'.");
                return;
            }

            try
            {
                GameObject[] roots = opened.GetRootGameObjects();
                var lintIssues = new List<ZMLintIssue>(32);
                int redundantTotal = 0;

                for (int r = 0; r < roots.Length; r++)
                {
                    Canvas[] canvases = roots[r].GetComponentsInChildren<Canvas>(includeInactive: true);
                    for (int c = 0; c < canvases.Length; c++)
                    {
                        Canvas canvas = canvases[c];
                        if (canvas == null || !canvas.isRootCanvas) continue;

                        ZMUIPrefabLinter.ScanGameObjectHierarchy(
                            canvas.gameObject,
                            opened.name,
                            report.assetPath,
                            recommendedFont,
                            lintIssues);

                        AuditSdfCanvasChannels(canvas.gameObject, canvas, issues);
                        redundantTotal += AuditRedundantRaycasts(canvas.gameObject, issues);

                        ZMCanvasAnalysisReport batchReport = ZMCanvasBatchAnalyzer.AnalyzeCanvas(canvas);
                        report.totalVisibleGraphics += batchReport.TotalVisibleGraphics;
                        report.estimatedBatches += batchReport.EstimatedBatchCount;
                        report.batchBreakCount += batchReport.BatchBreaks.Count;
                        if (batchReport.OverdrawHotspots.Count > 0 && batchReport.OverdrawHotspots[0].OverlapCount > report.maxOverdrawOverlap)
                        {
                            report.maxOverdrawOverlap = batchReport.OverdrawHotspots[0].OverlapCount;
                        }
                        AppendBatchBreaks(batchReport, batchBreakDtos);
                    }
                }

                report.redundantRaycastCount = redundantTotal;
                AppendLintIssues(lintIssues, issues);
            }
            finally
            {
                EditorSceneManager.CloseScene(opened, removeScene: true);
            }
        }

        private static void AppendLintIssues(List<ZMLintIssue> lintIssues, List<ZMUIAuditIssueDto> output)
        {
            for (int i = 0; i < lintIssues.Count; i++)
            {
                ZMLintIssue src = lintIssues[i];
                string fixHint = src.Kind switch
                {
                    ZMLintIssueKind.NonStandardScale => "Reset RectTransform.localScale to (1, 1, 1) and adjust sizeDelta instead.",
                    ZMLintIssueKind.NonZeroPosZ => "Set RectTransform.anchoredPosition3D.z = 0 to prevent UGUI batch breaks.",
                    ZMLintIssueKind.InvalidFontBinding => "Bind a project-baked CJK/Target TMP_FontAsset instead of null or LiberationSans.",
                    ZMLintIssueKind.TextureMemoryHazard => "Disable Read/Write Enabled and set TextureImporterType to Sprite on UI textures.",
                    _ => "Inspect and fix in Inspector or ZMUIPrefabLinter."
                };

                output.Add(new ZMUIAuditIssueDto
                {
                    severity = src.Kind == ZMLintIssueKind.InvalidFontBinding ? "Error" : "Warning",
                    code = src.Kind.ToString(),
                    hierarchyPath = src.HierarchyPath ?? string.Empty,
                    detail = src.Detail ?? string.Empty,
                    fixHint = fixHint
                });
            }
        }

        private static void AuditSdfCanvasChannels(GameObject root, Canvas canvas, List<ZMUIAuditIssueDto> issues)
        {
            if (canvas == null) return;
            bool hasSdf = root.GetComponentInChildren<ZMImage>(includeInactive: true) != null
                || root.GetComponentInChildren<ZMRawImage>(includeInactive: true) != null;
            if (!hasSdf) return;

            AdditionalCanvasShaderChannels req = ZMVertexChannelPacker.RequiredSdfCanvasChannels;
            if ((canvas.additionalShaderChannels & req) != req)
            {
                issues.Add(new ZMUIAuditIssueDto
                {
                    severity = "Error",
                    code = "MissingSdfCanvasChannels",
                    hierarchyPath = canvas.name,
                    detail = "Canvas contains ZMImage/ZMRawImage but does not enable TexCoord1 | TexCoord2 | TexCoord3.",
                    fixHint = "Call ZMVertexChannelPacker.EnsureCanvasChannels(canvas) or enable TexCoord1~3 in Canvas Inspector."
                });
            }
        }

        private static int AuditRedundantRaycasts(GameObject root, List<ZMUIAuditIssueDto> issues)
        {
            int redundant = 0;
            Graphic[] graphics = root.GetComponentsInChildren<Graphic>(includeInactive: true);
            for (int i = 0; i < graphics.Length; i++)
            {
                Graphic g = graphics[i];
                if (g == null || !g.raycastTarget) continue;
                if (IsLegitimateRaycastReceiver(g)) continue;

                redundant++;
                issues.Add(new ZMUIAuditIssueDto
                {
                    severity = "Warning",
                    code = "RedundantRaycastTarget",
                    hierarchyPath = GetHierarchyPath(g.transform, root.transform),
                    detail = $"Pure display {g.GetType().Name} has raycastTarget=true without any interactive handler.",
                    fixHint = "Set raycastTarget = false on non-interactive text, icons, and decorative panels."
                });
            }
            return redundant;
        }

        private static bool IsLegitimateRaycastReceiver(Graphic g)
        {
            if (g is ZMEmptyRaycast || g is ZMGuideMask) return true;
            GameObject go = g.gameObject;
            if (go.GetComponent<Selectable>() != null) return true;
            if (go.GetComponent<ScrollRect>() != null) return true;
            if (go.GetComponent<ZMRichTextLink>() != null) return true;
            if (go.GetComponent<ZMTooltipTrigger>() != null) return true;
            if (go.TryGetComponent<ZMProgressBar>(out ZMProgressBar bar) && bar.InteractableDrag) return true;
            if (go.GetComponent<ZMEmojiPicker>() != null) return true;

            // Check if this graphic is explicitly assigned as targetGraphic of a parent Selectable
            Selectable parentSel = go.GetComponentInParent<Selectable>(includeInactive: true);
            if (parentSel != null && parentSel.targetGraphic == g) return true;

            return false;
        }

        private static void PopulateBatchMetrics(
            ZMUIAuditReport report,
            ZMCanvasAnalysisReport batchReport,
            List<ZMUIAuditBatchBreakDto> dtos)
        {
            report.totalVisibleGraphics = batchReport.TotalVisibleGraphics;
            report.estimatedBatches = batchReport.EstimatedBatchCount;
            report.batchBreakCount = batchReport.BatchBreaks.Count;
            report.maxOverdrawOverlap = batchReport.OverdrawHotspots.Count > 0
                ? batchReport.OverdrawHotspots[0].OverlapCount
                : 0;
            AppendBatchBreaks(batchReport, dtos);
        }

        private static void AppendBatchBreaks(ZMCanvasAnalysisReport batchReport, List<ZMUIAuditBatchBreakDto> dtos)
        {
            for (int i = 0; i < batchReport.BatchBreaks.Count; i++)
            {
                ZMBatchBreakRecord rec = batchReport.BatchBreaks[i];
                dtos.Add(new ZMUIAuditBatchBreakDto
                {
                    batchIndex = rec.BatchIndex,
                    previousObject = rec.PreviousGraphic != null ? rec.PreviousGraphic.name : string.Empty,
                    currentObject = rec.CurrentGraphic != null ? rec.CurrentGraphic.name : string.Empty,
                    reasons = rec.Reasons.ToString()
                });
            }
        }

        private static ZMUIAuditReport FinalizeAuditReport(
            ZMUIAuditReport report,
            List<ZMUIAuditIssueDto> issues,
            List<ZMUIAuditBatchBreakDto> batchBreaks,
            List<string> fatalErrors,
            string reportJsonPath)
        {
            int errCount = fatalErrors.Count;
            int warnCount = 0;
            for (int i = 0; i < issues.Count; i++)
            {
                if (string.Equals(issues[i].severity, "Error", StringComparison.OrdinalIgnoreCase)) errCount++;
                else warnCount++;
            }

            report.issues = issues.ToArray();
            report.batchBreaks = batchBreaks.ToArray();
            report.errors = fatalErrors.ToArray();
            report.issueCount = issues.Count;
            report.errorCount = errCount;
            report.warningCount = warnCount;
            report.success = fatalErrors.Count == 0 && errCount == 0;

            WriteOptionalJson(reportJsonPath, report.ToJson(true));
            return report;
        }

        // =========================================================================
        // Offscreen RenderPreview Internals
        // =========================================================================

        private static void RenderPrefabOffscreen(
            string prefabAssetPath,
            string outPngPath,
            int width,
            int height,
            ZMUIRenderPreviewReport report)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabAssetPath);
            if (prefab == null)
            {
                AssetDatabase.ImportAsset(prefabAssetPath, ImportAssetOptions.ForceSynchronousImport);
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabAssetPath);
            }

            if (prefab == null)
            {
                report.success = false;
                report.errors = new[] { $"Failed to load Prefab at '{prefabAssetPath}'." };
                return;
            }

            GameObject stageRoot = null;
            GameObject camGo = null;
            RenderTexture rt = null;
            Texture2D tex = null;
            RenderTexture prevActive = RenderTexture.active;

            try
            {
                camGo = new GameObject("__ZMUIKit_PreviewCamera__", typeof(Camera));
                camGo.hideFlags = HideFlags.HideAndDontSave;
                camGo.transform.position = new Vector3(18000f, 18000f, -200f);
                camGo.transform.rotation = Quaternion.identity;

                Camera cam = camGo.GetComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = height * 0.5f;
                cam.aspect = (float)width / height;
                cam.nearClipPlane = 1f;
                cam.farClipPlane = 500f;
                cam.cullingMask = 1 << UILayer;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.043f, 0.067f, 0.125f, 1f);

                rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;

                stageRoot = new GameObject("__ZMUIKit_PreviewCanvas__", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                stageRoot.hideFlags = HideFlags.HideAndDontSave;
                stageRoot.layer = UILayer;

                Canvas stageCanvas = stageRoot.GetComponent<Canvas>();
                stageCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                stageCanvas.worldCamera = cam;
                stageCanvas.planeDistance = 100f;
                ZMVertexChannelPacker.EnsureCanvasChannels(stageCanvas);

                CanvasScaler scaler = stageRoot.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(width, height);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;

                GameObject instance = UnityEngine.Object.Instantiate(prefab, stageRoot.transform, false);
                instance.name = prefab.name;
                instance.SetActive(true);
                SetLayerRecursive(instance, UILayer);

                Canvas nestedCanvas = instance.GetComponent<Canvas>();
                if (nestedCanvas != null)
                {
                    ZMVertexChannelPacker.EnsureCanvasChannels(nestedCanvas);
                }

                CanvasGroup cg = instance.GetComponent<CanvasGroup>();
                if (cg != null && cg.alpha <= 0.01f) cg.alpha = 1f;

                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(stageRoot.GetComponent<RectTransform>());
                Canvas.ForceUpdateCanvases();

                cam.Render();

                RenderTexture.active = rt;
                tex = new Texture2D(width, height, TextureFormat.RGB24, mipChain: false);
                tex.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, recalculateMipMaps: false);
                tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);

                byte[] pngBytes = tex.EncodeToPNG();
                SavePngBytes(outPngPath, pngBytes, report);
            }
            catch (Exception ex)
            {
                report.success = false;
                report.errors = new[] { ex.Message };
            }
            finally
            {
                RenderTexture.active = prevActive;
                if (camGo != null)
                {
                    Camera c = camGo.GetComponent<Camera>();
                    if (c != null) c.targetTexture = null;
                    UnityEngine.Object.DestroyImmediate(camGo);
                }
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                if (stageRoot != null) UnityEngine.Object.DestroyImmediate(stageRoot);
            }
        }

        private static void RenderSceneOffscreen(
            string sceneAssetPath,
            string outPngPath,
            int width,
            int height,
            ZMUIRenderPreviewReport report)
        {
            Scene opened = EditorSceneManager.OpenScene(sceneAssetPath, OpenSceneMode.Additive);
            if (!opened.IsValid())
            {
                report.success = false;
                report.errors = new[] { $"Failed to open Scene at '{sceneAssetPath}'." };
                return;
            }

            GameObject camGo = null;
            RenderTexture rt = null;
            Texture2D tex = null;
            RenderTexture prevActive = RenderTexture.active;
            var modifiedCanvases = new List<(Canvas canvas, RenderMode prevMode, Camera prevCam, float prevPlane)>();

            try
            {
                camGo = new GameObject("__ZMUIKit_ScenePreviewCamera__", typeof(Camera));
                camGo.hideFlags = HideFlags.HideAndDontSave;
                Camera cam = camGo.GetComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = height * 0.5f;
                cam.aspect = (float)width / height;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 500f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.043f, 0.067f, 0.125f, 1f);

                rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;

                GameObject[] roots = opened.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    Canvas[] canvases = roots[r].GetComponentsInChildren<Canvas>(includeInactive: false);
                    for (int c = 0; c < canvases.Length; c++)
                    {
                        Canvas canvas = canvases[c];
                        if (canvas == null || !canvas.isRootCanvas) continue;
                        modifiedCanvases.Add((canvas, canvas.renderMode, canvas.worldCamera, canvas.planeDistance));
                        canvas.renderMode = RenderMode.ScreenSpaceCamera;
                        canvas.worldCamera = cam;
                        canvas.planeDistance = 100f;
                        ZMVertexChannelPacker.EnsureCanvasChannels(canvas);
                    }
                }

                Canvas.ForceUpdateCanvases();
                cam.Render();

                RenderTexture.active = rt;
                tex = new Texture2D(width, height, TextureFormat.RGB24, mipChain: false);
                tex.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, recalculateMipMaps: false);
                tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);

                byte[] pngBytes = tex.EncodeToPNG();
                SavePngBytes(outPngPath, pngBytes, report);
            }
            catch (Exception ex)
            {
                report.success = false;
                report.errors = new[] { ex.Message };
            }
            finally
            {
                for (int i = 0; i < modifiedCanvases.Count; i++)
                {
                    var m = modifiedCanvases[i];
                    if (m.canvas != null)
                    {
                        m.canvas.renderMode = m.prevMode;
                        m.canvas.worldCamera = m.prevCam;
                        m.canvas.planeDistance = m.prevPlane;
                    }
                }

                RenderTexture.active = prevActive;
                if (camGo != null)
                {
                    Camera c = camGo.GetComponent<Camera>();
                    if (c != null) c.targetTexture = null;
                    UnityEngine.Object.DestroyImmediate(camGo);
                }
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                EditorSceneManager.CloseScene(opened, removeScene: true);
            }
        }

        private static void SavePngBytes(string outPngPath, byte[] pngBytes, ZMUIRenderPreviewReport report)
        {
            string fullPath = Path.GetFullPath(outPngPath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllBytes(fullPath, pngBytes);
            report.pngPath = fullPath.Replace('\\', '/');
            report.pngSaved = true;
            report.fileBytes = pngBytes.Length;
            report.renderNote = $"Rendered {report.width}x{report.height} offscreen preview ({pngBytes.Length} bytes).";
            report.success = true;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                SetLayerRecursive(t.GetChild(i).gameObject, layer);
            }
        }

        private static string GetHierarchyPath(Transform target, Transform root)
        {
            if (target == root) return root.name;
            var stack = new Stack<string>(8);
            Transform cur = target;
            while (cur != null && cur != root)
            {
                stack.Push(cur.name);
                cur = cur.parent;
            }
            return string.Join("/", stack);
        }

        private static void WriteOptionalJson(string path, string json)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            string full = Path.GetFullPath(path);
            string dir = Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(full, json, Encoding.UTF8);
        }

        private static void EmitBatchOutput(string json, bool success)
        {
            Debug.Log("[ZMUIKitAgentCLI]\n" + json);
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(success ? 0 : 1);
            }
        }

        private static string GetArg(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return null;
        }

        private static int ParseIntArg(string flag, int fallback)
        {
            string raw = GetArg(flag);
            return int.TryParse(raw, out int val) ? val : fallback;
        }
    }
}
