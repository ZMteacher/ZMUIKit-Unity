using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using ZM.UIKit.Components;

namespace ZM.UIKit.Editor
{
    public sealed class ZMMigrationOptions
    {
        public bool UpgradeTmpText = true;
        public bool UpgradeButton = true;
        public bool UpgradeImage = true;
        public bool UpgradeRawImage = true;
        public bool UpgradeTmpInputField = true;
        public bool ConvertLegacyUguiText = false;
    }

    public sealed class ZMMigrationAssetReport
    {
        public string AssetPath;
        public int TmpTextCount;
        public int ButtonCount;
        public int ImageCount;
        public int RawImageCount;
        public int TmpInputCount;
        public int LegacyTextCount;
        public bool Modified;

        public int TotalMatched =>
            TmpTextCount + ButtonCount + ImageCount + RawImageCount + TmpInputCount + LegacyTextCount;
    }

    /// <summary>
    /// Lossless in-place migration engine converting native UGUI/TMP components into ZMUIKit equivalents.
    /// - For same-inheritance upgrades (Button -> ZMButton, Image -> ZMImage, RawImage -> ZMRawImage,
    ///   TextMeshProUGUI -> ZMText, TMP_InputField -> ZMInput), rewrites ONLY the YAML m_Script reference
    ///   (preserving exact component fileID, all external script references, Button.onClick persistent listeners,
    ///   Prefab Variant overrides, and AnimationClip bindings 100%).
    /// - Resolves source/target MonoScript (guid, localFileId) dynamically so it works across Unity 2021/2022/6.
    /// </summary>
    public static class ZMUIKitMigrator
    {
        private readonly struct ScriptRef
        {
            public readonly MonoScript Script;
            public readonly string Guid;
            public readonly long LocalFileId;
            public bool IsValid => Script != null && !string.IsNullOrEmpty(Guid) && LocalFileId != 0;

            public ScriptRef(MonoScript script, string guid, long localFileId)
            {
                Script = script;
                Guid = guid;
                LocalFileId = localFileId;
            }

            public string ToYamlRef()
            {
                return $"{{fileID: {LocalFileId}, guid: {Guid}, type: 3}}";
            }
        }

        private sealed class ScriptMappingTable
        {
            public ScriptRef TmpTextSrc, ZmTextDst;
            public ScriptRef ButtonSrc, ZmButtonDst;
            public ScriptRef ImageSrc, ZmImageDst;
            public ScriptRef RawImageSrc, ZmRawImageDst;
            public ScriptRef TmpInputSrc, ZmInputDst;
        }

        private static ScriptMappingTable s_CachedTable;

        /// <summary>
        /// Scans or migrates a single Prefab or Scene asset file on disk.
        /// </summary>
        public static ZMMigrationAssetReport MigrateAssetFile(
            string assetPath,
            ZMMigrationOptions options,
            bool dryRun)
        {
            var report = new ZMMigrationAssetReport { AssetPath = assetPath };
            if (string.IsNullOrEmpty(assetPath) || options == null) return report;

            string fullPath = Path.GetFullPath(assetPath);
            if (!File.Exists(fullPath)) return report;

            string ext = Path.GetExtension(assetPath);
            bool isPrefab = string.Equals(ext, ".prefab", StringComparison.OrdinalIgnoreCase);
            bool isScene = string.Equals(ext, ".unity", StringComparison.OrdinalIgnoreCase);
            if (!isPrefab && !isScene) return report;

            ScriptMappingTable table = GetOrBuildMappingTable();
            string yaml = File.ReadAllText(fullPath);
            string updatedYaml = yaml;

            if (options.UpgradeTmpText && table.TmpTextSrc.IsValid && table.ZmTextDst.IsValid)
            {
                updatedYaml = ReplaceScriptRef(updatedYaml, table.TmpTextSrc, table.ZmTextDst, out report.TmpTextCount);
            }

            if (options.UpgradeButton && table.ButtonSrc.IsValid && table.ZmButtonDst.IsValid)
            {
                updatedYaml = ReplaceScriptRef(updatedYaml, table.ButtonSrc, table.ZmButtonDst, out report.ButtonCount);
            }

            if (options.UpgradeImage && table.ImageSrc.IsValid && table.ZmImageDst.IsValid)
            {
                updatedYaml = ReplaceScriptRef(updatedYaml, table.ImageSrc, table.ZmImageDst, out report.ImageCount);
            }

            if (options.UpgradeRawImage && table.RawImageSrc.IsValid && table.ZmRawImageDst.IsValid)
            {
                updatedYaml = ReplaceScriptRef(updatedYaml, table.RawImageSrc, table.ZmRawImageDst, out report.RawImageCount);
            }

            if (options.UpgradeTmpInputField && table.TmpInputSrc.IsValid && table.ZmInputDst.IsValid)
            {
                updatedYaml = ReplaceScriptRef(updatedYaml, table.TmpInputSrc, table.ZmInputDst, out report.TmpInputCount);
            }

            bool yamlChanged = !string.Equals(updatedYaml, yaml, StringComparison.Ordinal);
            if (!dryRun && yamlChanged)
            {
                File.WriteAllText(fullPath, updatedYaml);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                report.Modified = true;
            }

            if (options.ConvertLegacyUguiText && isPrefab)
            {
                int legacyConverted = ProcessLegacyUguiTextInPrefab(assetPath, dryRun);
                report.LegacyTextCount = legacyConverted;
                if (!dryRun && legacyConverted > 0)
                {
                    report.Modified = true;
                }
            }

            return report;
        }

        /// <summary>
        /// Collects all Prefab and Scene asset paths inside a folder or from selected assets.
        /// </summary>
        public static List<string> CollectTargetAssetPaths(string folderAssetPath, bool includeScenes = true)
        {
            var results = new List<string>(64);
            if (string.IsNullOrEmpty(folderAssetPath) || !AssetDatabase.IsValidFolder(folderAssetPath))
            {
                return results;
            }

            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { folderAssetPath });
            for (int i = 0; i < prefabGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
                if (!string.IsNullOrEmpty(path)) results.Add(path);
            }

            if (includeScenes)
            {
                string[] sceneGuids = AssetDatabase.FindAssets("t:Scene", new[] { folderAssetPath });
                for (int i = 0; i < sceneGuids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(sceneGuids[i]);
                    if (!string.IsNullOrEmpty(path)) results.Add(path);
                }
            }

            return results;
        }

        private static string ReplaceScriptRef(string yaml, ScriptRef source, ScriptRef target, out int count)
        {
            string pattern = $@"m_Script:\s*\{{fileID:\s*{source.LocalFileId},\s*guid:\s*{source.Guid},\s*type:\s*\d+\}}";
            int matches = 0;
            string replacement = "m_Script: " + target.ToYamlRef();

            string result = Regex.Replace(yaml, pattern, _ =>
            {
                matches++;
                return replacement;
            });

            count = matches;
            return result;
        }

        private static int ProcessLegacyUguiTextInPrefab(string prefabPath, bool dryRun)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null) return 0;

            int count = 0;
            try
            {
                Text[] legacyTexts = root.GetComponentsInChildren<Text>(includeInactive: true);
                count = legacyTexts.Length;
                if (dryRun || count == 0) return count;

                for (int i = 0; i < legacyTexts.Length; i++)
                {
                    Text oldText = legacyTexts[i];
                    if (oldText == null) continue;

                    GameObject go = oldText.gameObject;
                    string content = oldText.text;
                    int fontSize = oldText.fontSize;
                    Color color = oldText.color;
                    TextAnchor alignment = oldText.alignment;
                    bool raycast = oldText.raycastTarget;
                    float lineSpacing = oldText.lineSpacing;

                    UnityEngine.Object.DestroyImmediate(oldText, allowDestroyingAssets: true);
                    ZMText zmText = go.AddComponent<ZMText>();
                    zmText.text = content;
                    zmText.fontSize = fontSize;
                    zmText.color = color;
                    zmText.alignment = ConvertAlignment(alignment);
                    zmText.raycastTarget = raycast;
                    zmText.lineSpacing = (lineSpacing - 1f) * 10f;
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                return count;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static TextAlignmentOptions ConvertAlignment(TextAnchor anchor)
        {
            switch (anchor)
            {
                case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
                case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
                case TextAnchor.MiddleCenter: return TextAlignmentOptions.Center;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
                case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
                default: return TextAlignmentOptions.TopLeft;
            }
        }

        private static ScriptMappingTable GetOrBuildMappingTable()
        {
            if (s_CachedTable != null && s_CachedTable.ZmButtonDst.IsValid)
            {
                return s_CachedTable;
            }

            s_CachedTable = new ScriptMappingTable
            {
                TmpTextSrc = ResolveMonoScript<TextMeshProUGUI>(),
                ZmTextDst = ResolveMonoScript<ZMText>(),
                ButtonSrc = ResolveMonoScript<Button>(),
                ZmButtonDst = ResolveMonoScript<ZMButton>(),
                ImageSrc = ResolveMonoScript<Image>(),
                ZmImageDst = ResolveMonoScript<ZMImage>(),
                RawImageSrc = ResolveMonoScript<RawImage>(),
                ZmRawImageDst = ResolveMonoScript<ZMRawImage>(),
                TmpInputSrc = ResolveMonoScript<TMP_InputField>(),
                ZmInputDst = ResolveMonoScript<ZMInput>()
            };

            return s_CachedTable;
        }

        private static ScriptRef ResolveMonoScript<T>() where T : MonoBehaviour
        {
            var tempGo = new GameObject("__ZMUIKit_TempScriptResolver")
            {
                hideFlags = HideFlags.HideAndDontSave
            };

            try
            {
                T comp = tempGo.AddComponent<T>();
                MonoScript script = MonoScript.FromMonoBehaviour(comp);
                if (script != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(script, out string guid, out long localId))
                {
                    return new ScriptRef(script, guid, localId);
                }
                return default;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempGo);
            }
        }
    }
}
