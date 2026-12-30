using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.PackageManager.UI;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Snapshot describing an official UPM Sample exposed by <c>com.zm.uikit</c>.
    /// </summary>
    public readonly struct ZMSampleDescriptor
    {
        public readonly string DisplayName;
        public readonly string Description;
        public readonly string ResolvedPath;
        public readonly string ImportPath;
        public readonly bool IsImported;
        public readonly bool IsPrimaryDemo;
        public readonly Sample RawSample;

        public ZMSampleDescriptor(
            string displayName,
            string description,
            string resolvedPath,
            string importPath,
            bool isImported,
            bool isPrimaryDemo,
            Sample rawSample)
        {
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
            ResolvedPath = resolvedPath ?? string.Empty;
            ImportPath = importPath ?? string.Empty;
            IsImported = isImported;
            IsPrimaryDemo = isPrimaryDemo;
            RawSample = rawSample;
        }
    }

    /// <summary>
    /// Discovers, imports, and opens official ZMUIKit UPM Samples (especially the full 3-Tab Showcase Demo).
    /// Intelligently supports both third-party host projects (importing into <c>Assets/Samples/ZMUIKit/...</c>)
    /// and the ZMUIKit-Unity development repository (<c>Assets/ZMUIKitDemo/ZMUIKitDemo.unity</c>).
    /// </summary>
    public static class ZMUIKitSampleManager
    {
        public const string PackageName = "com.zm.uikit";
        public const string PrimaryDemoSampleFolder = "01-ShowcaseDemo";
        public const string PrimaryDemoSceneFileName = "ZMUIKitShowcaseDemo.unity";
        public const string DevRepoDemoSceneAssetPath = "Assets/ZMUIKitDemo/ZMUIKitDemo.unity";

        /// <summary>
        /// Enumerates all UPM samples declared in <c>Packages/com.zm.uikit/package.json</c>
        /// via <see cref="Sample.FindByPackage(string, string)"/>.
        /// </summary>
        public static List<ZMSampleDescriptor> GetOfficialSamples()
        {
            var result = new List<ZMSampleDescriptor>(8);
            IEnumerable<Sample> rawSamples = null;
            try
            {
                rawSamples = Sample.FindByPackage(PackageName, null);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ZMUIKit] Sample.FindByPackage({PackageName}) failed: {ex.Message}");
            }

            if (rawSamples == null)
            {
                return result;
            }

            bool foundPrimary = false;
            foreach (Sample s in rawSamples)
            {
                string resolvedNorm = (s.resolvedPath ?? string.Empty).Replace('\\', '/');
                bool isPrimary = !foundPrimary && (
                    resolvedNorm.EndsWith("/" + PrimaryDemoSampleFolder, StringComparison.OrdinalIgnoreCase)
                    || resolvedNorm.EndsWith(PrimaryDemoSampleFolder, StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrEmpty(s.displayName) && s.displayName.StartsWith("01", StringComparison.Ordinal)));

                if (isPrimary)
                {
                    foundPrimary = true;
                }

                result.Add(new ZMSampleDescriptor(
                    s.displayName,
                    s.description,
                    s.resolvedPath,
                    s.importPath,
                    s.isImported,
                    isPrimary,
                    s));
            }

            if (!foundPrimary && result.Count > 0)
            {
                ZMSampleDescriptor first = result[0];
                result[0] = new ZMSampleDescriptor(
                    first.DisplayName,
                    first.Description,
                    first.ResolvedPath,
                    first.ImportPath,
                    first.IsImported,
                    isPrimaryDemo: true,
                    first.RawSample);
            }

            return result;
        }

        /// <summary>
        /// Attempts to locate the primary 3-Tab Showcase Demo sample entry.
        /// </summary>
        public static bool TryGetPrimaryDemoSample(out ZMSampleDescriptor primary)
        {
            List<ZMSampleDescriptor> samples = GetOfficialSamples();
            for (int i = 0; i < samples.Count; i++)
            {
                if (samples[i].IsPrimaryDemo)
                {
                    primary = samples[i];
                    return true;
                }
            }

            primary = default;
            return false;
        }

        /// <summary>
        /// Returns true when running inside the ZMUIKit-Unity development repository with the host demo scene present.
        /// </summary>
        public static bool IsDevRepoDemoSceneAvailable()
        {
            return File.Exists(Path.GetFullPath(DevRepoDemoSceneAssetPath));
        }

        /// <summary>
        /// Resolves the best available Demo <c>.unity</c> scene asset path:
        /// 1) Imported UPM Sample scene (<c>Assets/Samples/ZMUIKit/.../ZMUIKitShowcaseDemo.unity</c>);
        /// 2) Host repository development scene (<c>Assets/ZMUIKitDemo/ZMUIKitDemo.unity</c>).
        /// </summary>
        public static string FindAvailableDemoSceneAssetPath(out bool isFromImportedSample)
        {
            isFromImportedSample = false;

            if (TryGetPrimaryDemoSample(out ZMSampleDescriptor primary) && !string.IsNullOrEmpty(primary.ImportPath))
            {
                string imported = FindSceneAssetPathInDirectory(primary.ImportPath);
                if (!string.IsNullOrEmpty(imported))
                {
                    isFromImportedSample = true;
                    return imported;
                }
            }

            // Fallback scan under Assets/Samples/ZMUIKit in case the sample was imported under another version folder
            string samplesRootFull = Path.Combine(Application.dataPath, "Samples", "ZMUIKit");
            if (Directory.Exists(samplesRootFull))
            {
                string foundInSamples = FindSceneAssetPathInDirectory(samplesRootFull);
                if (!string.IsNullOrEmpty(foundInSamples))
                {
                    isFromImportedSample = true;
                    return foundInSamples;
                }
            }

            if (IsDevRepoDemoSceneAvailable())
            {
                return DevRepoDemoSceneAssetPath;
            }

            return null;
        }

        /// <summary>
        /// Imports the official 3-Tab Showcase Demo sample into <c>Assets/Samples/ZMUIKit/&lt;version&gt;/...</c>.
        /// </summary>
        public static bool ImportPrimaryDemoSample(
            bool overwriteIfImported,
            out string importedSceneAssetPath,
            out string statusMessage)
        {
            importedSceneAssetPath = null;
            if (!TryGetPrimaryDemoSample(out ZMSampleDescriptor primary))
            {
                statusMessage = "未在 Package Manager 中检索到 com.zm.uikit 的官方 Demo Sample，请检查 package.json。";
                return false;
            }

            Sample.ImportOptions opts = Sample.ImportOptions.HideImportWindow;
            if (overwriteIfImported || primary.IsImported)
            {
                opts |= Sample.ImportOptions.OverridePreviousImports;
            }

            bool ok = false;
            try
            {
                ok = primary.RawSample.Import(opts);
            }
            catch (Exception ex)
            {
                statusMessage = $"导入官方 Demo Sample 失败：{ex.Message}";
                return false;
            }

            if (!ok)
            {
                statusMessage = "Unity Package Manager 未能导入官方 Demo Sample，请确认工程目录可写后重试。";
                return false;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            importedSceneAssetPath = FindSceneAssetPathInDirectory(primary.ImportPath);
            if (string.IsNullOrEmpty(importedSceneAssetPath))
            {
                importedSceneAssetPath = FindAvailableDemoSceneAssetPath(out _);
            }

            statusMessage = string.IsNullOrEmpty(importedSceneAssetPath)
                ? $"已导入「{primary.DisplayName}」到 {ToProjectRelativePath(primary.ImportPath)}"
                : $"已成功导入「{primary.DisplayName}」，场景就绪：{importedSceneAssetPath}";
            return true;
        }

        /// <summary>
        /// Opens the imported Sample Demo scene (or the dev repo Demo scene when inside ZMUIKit-Unity).
        /// </summary>
        public static bool OpenDemoScene(out string openedScenePath, out string statusMessage)
        {
            openedScenePath = FindAvailableDemoSceneAssetPath(out bool fromSample);
            if (string.IsNullOrEmpty(openedScenePath))
            {
                statusMessage = "尚未找到可打开的 Demo 场景，请先点击「一键导入完整 Demo」。";
                return false;
            }

            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                statusMessage = "已取消切换场景。";
                return false;
            }

            EditorSceneManager.OpenScene(openedScenePath, OpenSceneMode.Single);
            statusMessage = fromSample
                ? $"已打开导入的官方 Demo 场景：{openedScenePath}，点击上方 ▶ Play 即可交互体验！"
                : $"已打开本仓开发 Demo 场景：{openedScenePath}，点击上方 ▶ Play 即可交互体验！";
            return true;
        }

        /// <summary>
        /// Converts a full OS path inside the Unity project's Assets folder to an <c>Assets/...</c> asset path.
        /// </summary>
        public static string ToProjectRelativePath(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath)) return string.Empty;
            string normFull = Path.GetFullPath(fullPath).Replace('\\', '/');
            string normData = Path.GetFullPath(Application.dataPath).Replace('\\', '/');
            if (normFull.Equals(normData, StringComparison.OrdinalIgnoreCase))
            {
                return "Assets";
            }
            if (normFull.StartsWith(normData + "/", StringComparison.OrdinalIgnoreCase))
            {
                return "Assets/" + normFull.Substring(normData.Length + 1);
            }
            return normFull;
        }

        private static string FindSceneAssetPathInDirectory(string dirPath)
        {
            if (string.IsNullOrEmpty(dirPath) || !Directory.Exists(dirPath))
            {
                return null;
            }

            try
            {
                string[] primaryMatches = Directory.GetFiles(dirPath, PrimaryDemoSceneFileName, SearchOption.AllDirectories);
                if (primaryMatches != null && primaryMatches.Length > 0)
                {
                    return ToProjectRelativePath(primaryMatches[0]);
                }

                string[] anyScenes = Directory.GetFiles(dirPath, "*.unity", SearchOption.AllDirectories);
                if (anyScenes != null && anyScenes.Length > 0)
                {
                    return ToProjectRelativePath(anyScenes[0]);
                }
            }
            catch
            {
                // Ignore transient filesystem errors
            }

            return null;
        }
    }
}
