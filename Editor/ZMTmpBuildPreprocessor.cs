using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.Diagnostics;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Editor
{
    [Serializable]
    public sealed class ZMLocalizationAuditIssue
    {
        public string assetPath;
        public string nodePath;
        public string localizationKey;
    }

    [Serializable]
    public sealed class ZMComplianceAuditIssue
    {
        public string assetPath;
        public string nodePath;
        public string detail;
    }

    [Serializable]
    public sealed class ZMBuildAuditReport
    {
        public string timestampUtc;
        public string unityVersion;
        public string buildTarget;
        public bool clearedDynamicFonts;
        public int dynamicFontAssetsWithCache;
        public List<string> dynamicFontAssetPaths = new List<string>();
        public int scannedPrefabCount;
        public int scannedSceneCount;
        public int totalZMTextCount;
        public int totalLocalizationKeyCount;
        public int missingLocalizationKeyCount;
        public List<ZMLocalizationAuditIssue> missingLocalizationKeys = new List<ZMLocalizationAuditIssue>();
        public bool emojiLiteFlagCompliancePassed;
        public int emojiLiteRegionFlagCount;
        public int unfilteredEmojiTextCount;
        public List<ZMComplianceAuditIssue> unfilteredEmojiTextNodes = new List<ZMComplianceAuditIssue>();
        public int totalGraphicsScanned;
        public int activeRaycastTargetCount;
        public int redundantRaycastTargetCount;
        public float redundantRaycastRatio;
        public List<string> redundantRaycastSamples = new List<string>();
    }

    /// <summary>
    /// Build hygiene guard &amp; Pre-Build Auditor:
    /// 1) Clears editor preview glyph atlas caches from Dynamic <see cref="TMP_FontAsset"/> assets before player build
    ///    and restores them after build completion;
    /// 2) Performs static <c>ZMText.LocalizationKey</c> scan, sensitive region-flag filter compliance audit, and
    ///    redundant <c>RaycastTarget</c> statistics;
    /// 3) Writes structured audit JSON to <c>Logs/ZMUIKit-BuildAudit.json</c>.
    /// </summary>
    public sealed class ZMTmpBuildPreprocessor : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public const string DefaultAuditReportRelativePath = "Logs/ZMUIKit-BuildAudit.json";

        private static readonly List<string> s_ClearedFontAssetPaths = new List<string>(16);

        public int callbackOrder => 0;

        /// <summary>
        /// Runs the pre-build hygiene audit manually and writes <c>Logs/ZMUIKit-BuildAudit.json</c>.
        /// Accessible from the <c>ZM/ZMUIKit/控制中心 (Control Center) -&gt; 性能与规范巡检</c> workspace and automatically invoked on builds.
        /// </summary>
        public static void RunManualPreBuildAudit()
        {
            ZMBuildAuditReport report = RunBuildAudit(
                clearDynamicFonts: false,
                writeJsonReport: true,
                customOutputPath: null);

            string fullPath = Path.GetFullPath(DefaultAuditReportRelativePath);
            Debug.Log(
                $"[ZMUIKit] Pre-Build Audit completed -> '{fullPath}'\n" +
                $"  • Dynamic TMP_FontAssets with cached preview glyphs: {report.dynamicFontAssetsWithCache}\n" +
                $"  • ZMText scanned: {report.totalZMTextCount} | LocalizationKeys: {report.totalLocalizationKeyCount} (Missing: {report.missingLocalizationKeyCount})\n" +
                $"  • Emoji Flag Compliance: Lite={(report.emojiLiteFlagCompliancePassed ? "PASS" : "FAIL")} | Unfiltered ZMText nodes: {report.unfilteredEmojiTextCount}\n" +
                $"  • RaycastTargets: {report.activeRaycastTargetCount}/{report.totalGraphicsScanned} active | Redundant: {report.redundantRaycastTargetCount} ({report.redundantRaycastRatio * 100f:F1}%)");
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            ZMBuildAuditReport audit = RunBuildAudit(
                clearDynamicFonts: true,
                writeJsonReport: true,
                customOutputPath: null,
                buildTargetLabel: report != null ? report.summary.platform.ToString() : EditorUserBuildSettings.activeBuildTarget.ToString());

            if (audit.dynamicFontAssetsWithCache > 0)
            {
                Debug.Log($"[ZMUIKit] ZMTmpBuildPreprocessor cleared editor preview atlas data from {audit.dynamicFontAssetsWithCache} Dynamic TMP_FontAsset(s).");
            }
            if (audit.missingLocalizationKeyCount > 0)
            {
                Debug.LogWarning($"[ZMUIKit] Pre-Build Audit detected {audit.missingLocalizationKeyCount} missing LocalizationKey(s). See {DefaultAuditReportRelativePath}.");
            }
            if (!audit.emojiLiteFlagCompliancePassed || audit.unfilteredEmojiTextCount > 0)
            {
                Debug.LogWarning($"[ZMUIKit] Pre-Build Audit flagged Emoji region-flag compliance warning (unfiltered ZMText={audit.unfilteredEmojiTextCount}). See {DefaultAuditReportRelativePath}.");
            }
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            RestoreClearedDynamicFontAssets();
        }

        public static void RestoreClearedDynamicFontAssets()
        {
            if (s_ClearedFontAssetPaths.Count == 0) return;

            for (int i = 0; i < s_ClearedFontAssetPaths.Count; i++)
            {
                string path = s_ClearedFontAssetPaths[i];
                if (!string.IsNullOrEmpty(path))
                {
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }
            }

            Debug.Log($"[ZMUIKit] ZMTmpBuildPreprocessor restored {s_ClearedFontAssetPaths.Count} Dynamic TMP_FontAsset(s) after build.");
            s_ClearedFontAssetPaths.Clear();
        }

        /// <summary>
        /// Executes the full pre-build hygiene audit across Dynamic TMP fonts, project Prefabs, open scenes,
        /// and built-in Emoji assets, optionally clearing Dynamic TMP caches and writing JSON output.
        /// </summary>
        public static ZMBuildAuditReport RunBuildAudit(
            bool clearDynamicFonts,
            bool writeJsonReport,
            string customOutputPath = null,
            string buildTargetLabel = null)
        {
            var report = new ZMBuildAuditReport
            {
                timestampUtc = DateTime.UtcNow.ToString("O"),
                unityVersion = Application.unityVersion,
                buildTarget = string.IsNullOrEmpty(buildTargetLabel)
                    ? EditorUserBuildSettings.activeBuildTarget.ToString()
                    : buildTargetLabel,
                clearedDynamicFonts = clearDynamicFonts
            };

            // 1. Dynamic TMP_FontAsset preview cache audit (& optional clear)
            AuditDynamicTmpFontAssets(report, clearDynamicFonts);

            // 2. Built-in ZMEmoji_Lite sensitive region-flag compliance check
            AuditLiteEmojiCompliance(report);

            // 3. Scan Prefabs under Assets/
            IUILocalizationBridge locBridge = ZMUIKitServices.HasCustomLocalization
                ? ZMUIKitServices.Localization
                : null;

            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            for (int i = 0; i < prefabGuids.Length; i++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
                if (string.IsNullOrEmpty(assetPath)) continue;

                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (prefab == null) continue;

                report.scannedPrefabCount++;
                AuditHierarchyRoot(prefab, assetPath, locBridge, report);
            }

            // 4. Scan currently loaded scenes
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                Scene scene = SceneManager.GetSceneAt(s);
                if (!scene.IsValid() || !scene.isLoaded) continue;

                report.scannedSceneCount++;
                string scenePath = string.IsNullOrEmpty(scene.path) ? scene.name : scene.path;
                GameObject[] roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    AuditHierarchyRoot(roots[r], scenePath, locBridge, report);
                }
            }

            report.redundantRaycastRatio = report.activeRaycastTargetCount > 0
                ? (float)report.redundantRaycastTargetCount / report.activeRaycastTargetCount
                : 0f;

            if (writeJsonReport)
            {
                string targetPath = string.IsNullOrEmpty(customOutputPath)
                    ? Path.GetFullPath(DefaultAuditReportRelativePath)
                    : customOutputPath;
                string dir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string json = JsonUtility.ToJson(report, prettyPrint: true);
                File.WriteAllText(targetPath, json);
            }

            return report;
        }

        private static void AuditDynamicTmpFontAssets(ZMBuildAuditReport report, bool clearDynamicFonts)
        {
            if (clearDynamicFonts)
            {
                s_ClearedFontAssetPaths.Clear();
            }

            string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset");
            int clearedCount = 0;

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path) || path.StartsWith("Packages/", StringComparison.Ordinal)) continue;

                TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (fontAsset == null) continue;
                if (fontAsset.atlasPopulationMode != AtlasPopulationMode.Dynamic) continue;
                if (fontAsset.sourceFontFile == null) continue;

                if (fontAsset.characterTable != null && fontAsset.characterTable.Count > 0)
                {
                    report.dynamicFontAssetsWithCache++;
                    report.dynamicFontAssetPaths.Add(path);

                    if (clearDynamicFonts)
                    {
                        fontAsset.ClearFontAssetData(setAtlasSizeToZero: true);
                        EditorUtility.SetDirty(fontAsset);
                        s_ClearedFontAssetPaths.Add(path);
                        clearedCount++;
                    }
                }
            }

            if (clearDynamicFonts && clearedCount > 0)
            {
                AssetDatabase.SaveAssets();
            }
        }

        private static void AuditLiteEmojiCompliance(ZMBuildAuditReport report)
        {
            TMP_SpriteAsset lite = Resources.Load<TMP_SpriteAsset>(ZMEmojiService.DefaultLiteSpriteAssetPath);
            if (lite == null || lite.spriteCharacterTable == null)
            {
                report.emojiLiteFlagCompliancePassed = true;
                report.emojiLiteRegionFlagCount = 0;
                return;
            }

            int flagCount = 0;
            for (int i = 0; i < lite.spriteCharacterTable.Count; i++)
            {
                TMP_SpriteCharacter ch = lite.spriteCharacterTable[i];
                if (ch != null && ZMEmojiPreprocessor.IsRegionalIndicatorCodePoint((int)ch.unicode))
                {
                    flagCount++;
                }
            }

            report.emojiLiteRegionFlagCount = flagCount;
            report.emojiLiteFlagCompliancePassed = flagCount == 0;
        }

        private static void AuditHierarchyRoot(
            GameObject root,
            string assetPath,
            IUILocalizationBridge locBridge,
            ZMBuildAuditReport report)
        {
            if (root == null) return;

            // Audit ZMText: LocalizationKey & Region-Flag Compliance switch
            ZMText[] texts = root.GetComponentsInChildren<ZMText>(includeInactive: true);
            for (int i = 0; i < texts.Length; i++)
            {
                ZMText t = texts[i];
                if (t == null) continue;

                report.totalZMTextCount++;

                string key = t.LocalizationKey;
                if (!string.IsNullOrEmpty(key))
                {
                    report.totalLocalizationKeyCount++;
                    if (locBridge != null && !locBridge.TryGetString(key, out _))
                    {
                        report.missingLocalizationKeyCount++;
                        if (report.missingLocalizationKeys.Count < 100)
                        {
                            report.missingLocalizationKeys.Add(new ZMLocalizationAuditIssue
                            {
                                assetPath = assetPath,
                                nodePath = GetHierarchyPath(t.transform, root.transform),
                                localizationKey = key
                            });
                        }
                    }
                }

                // Check m_StripRegionFlags via SerializedObject so we never rely on private reflection
                using (var so = new SerializedObject(t))
                {
                    SerializedProperty enableEmojiProp = so.FindProperty("m_EnableEmojiPreprocess");
                    SerializedProperty stripFlagsProp = so.FindProperty("m_StripRegionFlags");
                    if (enableEmojiProp != null && stripFlagsProp != null
                        && enableEmojiProp.boolValue && !stripFlagsProp.boolValue)
                    {
                        report.unfilteredEmojiTextCount++;
                        if (report.unfilteredEmojiTextNodes.Count < 100)
                        {
                            report.unfilteredEmojiTextNodes.Add(new ZMComplianceAuditIssue
                            {
                                assetPath = assetPath,
                                nodePath = GetHierarchyPath(t.transform, root.transform),
                                detail = "m_EnableEmojiPreprocess is true while m_StripRegionFlags is false."
                            });
                        }
                    }
                }
            }

            // Audit Graphic RaycastTargets
            Graphic[] graphics = root.GetComponentsInChildren<Graphic>(includeInactive: true);
            for (int i = 0; i < graphics.Length; i++)
            {
                Graphic g = graphics[i];
                if (g == null) continue;

                report.totalGraphicsScanned++;
                ZMRaycastStatus status = ZMUIRaycastAnalyzer.ClassifyGraphic(g);
                if (status != ZMRaycastStatus.Disabled)
                {
                    report.activeRaycastTargetCount++;
                    if (status == ZMRaycastStatus.RedundantWarning)
                    {
                        report.redundantRaycastTargetCount++;
                        if (report.redundantRaycastSamples.Count < 50)
                        {
                            report.redundantRaycastSamples.Add(
                                $"{assetPath}::{GetHierarchyPath(g.transform, root.transform)} ({g.GetType().Name})");
                        }
                    }
                }
            }
        }

        private static string GetHierarchyPath(Transform target, Transform stopAtRoot)
        {
            if (target == null) return string.Empty;
            string path = target.name;
            Transform cur = target.parent;
            while (cur != null && cur != stopAtRoot)
            {
                path = cur.name + "/" + path;
                cur = cur.parent;
            }
            if (stopAtRoot != null && target != stopAtRoot)
            {
                path = stopAtRoot.name + "/" + path;
            }
            return path;
        }
    }
}
