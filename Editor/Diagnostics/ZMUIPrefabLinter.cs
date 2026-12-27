using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ZM.UIKit.Editor
{
    public enum ZMLintIssueKind : byte
    {
        NonStandardScale = 0,
        NonZeroPosZ = 1,
        InvalidFontBinding = 2,
        TextureMemoryHazard = 3
    }

    public sealed class ZMLintIssue
    {
        public ZMLintIssueKind Kind;
        public string ScopeName;
        public string HierarchyPath;
        public string AssetPath;
        public UnityEngine.Object TargetObject;
        public string TextureAssetPath;
        public string Detail;
        public bool CanAutoFix = true;

        public string KindDisplayName => Kind switch
        {
            ZMLintIssueKind.NonStandardScale => "非标准缩放",
            ZMLintIssueKind.NonZeroPosZ => "Z 轴深度偏移",
            ZMLintIssueKind.InvalidFontBinding => "未绑定规范字体",
            ZMLintIssueKind.TextureMemoryHazard => "贴图内存隐患",
            _ => "未知隐患"
        };
    }

    /// <summary>
    /// One-click UI Prefab &amp; Scene art-guideline linter and batch auto-fixer detecting 4 high-frequency issues:
    /// 1) Non-standard RectTransform localScale (causes blurry SDF text or inverted normals);
    /// 2) Non-zero anchoredPosition3D.z (causes unexpected UGUI Canvas batch breaks);
    /// 3) Unbound / default Arial or LiberationSans SDF font (causes missing CJK glyphs);
    /// 4) UI Texture memory hazards (Read/Write Enabled doubling RAM, or non-Sprite TextureImporterType).
    /// </summary>
    public static class ZMUIPrefabLinter
    {
        private const float ScaleEpsilon = 0.001f;
        private const float PosZEpsilon = 0.001f;

        public static List<ZMLintIssue> ScanActiveScene(TMP_FontAsset recommendedFont = null)
        {
            var issues = new List<ZMLintIssue>(32);
            var seenTextures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid()) return issues;

            GameObject[] roots = activeScene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Canvas[] canvases = roots[r].GetComponentsInChildren<Canvas>(includeInactive: true);
                if (canvases.Length == 0) continue;

                for (int c = 0; c < canvases.Length; c++)
                {
                    // Only scan root canvases to avoid duplicate traversal of nested sub-canvases
                    if (canvases[c] == null || !canvases[c].isRootCanvas) continue;
                    ScanGameObjectHierarchy(
                        canvases[c].gameObject,
                        scopeName: activeScene.name,
                        assetPath: null,
                        recommendedFont: recommendedFont,
                        results: issues,
                        seenTextures: seenTextures);
                }
            }

            return issues;
        }

        public static List<ZMLintIssue> ScanPrefabsInFolder(string folderPath, TMP_FontAsset recommendedFont = null)
        {
            var issues = new List<ZMLintIssue>(64);
            if (string.IsNullOrEmpty(folderPath) || !AssetDatabase.IsValidFolder(folderPath))
            {
                return issues;
            }

            var seenTextures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { folderPath });
            for (int i = 0; i < guids.Length; i++)
            {
                string prefabPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(prefabPath)) continue;

                GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefabAsset == null) continue;

                // Only lint prefabs that contain at least one RectTransform (UI Prefabs)
                if (prefabAsset.GetComponentInChildren<RectTransform>(includeInactive: true) == null) continue;

                ScanGameObjectHierarchy(
                    prefabAsset,
                    scopeName: Path.GetFileNameWithoutExtension(prefabPath),
                    assetPath: prefabPath,
                    recommendedFont: recommendedFont,
                    results: issues,
                    seenTextures: seenTextures);
            }

            return issues;
        }

        public static void ScanGameObjectHierarchy(
            GameObject root,
            string scopeName,
            string assetPath,
            TMP_FontAsset recommendedFont,
            List<ZMLintIssue> results,
            HashSet<string> seenTextures = null)
        {
            if (root == null || results == null) return;
            seenTextures ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            RectTransform[] rects = root.GetComponentsInChildren<RectTransform>(includeInactive: true);
            for (int i = 0; i < rects.Length; i++)
            {
                RectTransform rt = rects[i];
                if (rt == null) continue;
                string path = GetHierarchyPath(rt.transform, root.transform);

                // 1. Non-standard localScale (skip root CanvasScaler-controlled root Canvas)
                bool isRootCanvas = rt.GetComponent<Canvas>() != null && rt.GetComponent<CanvasScaler>() != null;
                if (!isRootCanvas)
                {
                    Vector3 s = rt.localScale;
                    bool nonStandard = Mathf.Abs(s.x - 1f) > ScaleEpsilon
                        || Mathf.Abs(s.y - 1f) > ScaleEpsilon
                        || Mathf.Abs(s.z - 1f) > ScaleEpsilon
                        || s.x <= 0f || s.y <= 0f || s.z <= 0f;
                    if (nonStandard)
                    {
                        results.Add(new ZMLintIssue
                        {
                            Kind = ZMLintIssueKind.NonStandardScale,
                            ScopeName = scopeName,
                            HierarchyPath = path,
                            AssetPath = assetPath,
                            TargetObject = rt,
                            Detail = $"localScale=({s.x:0.###}, {s.y:0.###}, {s.z:0.###})，易导致 SDF 字体发虚或翻转",
                            CanAutoFix = true
                        });
                    }
                }

                // 2. Non-zero anchoredPosition3D.z
                if (!isRootCanvas && Mathf.Abs(rt.anchoredPosition3D.z) > PosZEpsilon)
                {
                    results.Add(new ZMLintIssue
                    {
                        Kind = ZMLintIssueKind.NonZeroPosZ,
                        ScopeName = scopeName,
                        HierarchyPath = path,
                        AssetPath = assetPath,
                        TargetObject = rt,
                        Detail = $"PosZ={rt.anchoredPosition3D.z:0.###} != 0，易触发 UGUI 意外断合批",
                        CanAutoFix = true
                    });
                }

                // 3. Unbound or non-compliant Font (TMP_Text & legacy UI.Text)
                TMP_Text tmp = rt.GetComponent<TMP_Text>();
                if (tmp != null && IsNonCompliantTmpFont(tmp.font, recommendedFont, out string fontReason))
                {
                    results.Add(new ZMLintIssue
                    {
                        Kind = ZMLintIssueKind.InvalidFontBinding,
                        ScopeName = scopeName,
                        HierarchyPath = path,
                        AssetPath = assetPath,
                        TargetObject = tmp,
                        Detail = fontReason,
                        CanAutoFix = true
                    });
                }

                Text legacyText = rt.GetComponent<Text>();
                if (legacyText != null && (legacyText.font == null || string.Equals(legacyText.font.name, "Arial", StringComparison.OrdinalIgnoreCase)))
                {
                    results.Add(new ZMLintIssue
                    {
                        Kind = ZMLintIssueKind.InvalidFontBinding,
                        ScopeName = scopeName,
                        HierarchyPath = path,
                        AssetPath = assetPath,
                        TargetObject = legacyText,
                        Detail = legacyText.font == null ? "旧版 Text 字体为空" : "旧版 Text 误用内置 Arial 字体（建议迁移为 ZMText + 项目主字体）",
                        CanAutoFix = false
                    });
                }

                // 4. UI Texture Read/Write Enabled or Non-Sprite import type
                Image img = rt.GetComponent<Image>();
                if (img != null && img.sprite != null && img.sprite.texture != null)
                {
                    InspectTextureAsset(img.sprite.texture, requireSpriteType: true, scopeName, path, assetPath, img, results, seenTextures);
                }

                RawImage rawImg = rt.GetComponent<RawImage>();
                if (rawImg != null && rawImg.texture != null)
                {
                    InspectTextureAsset(rawImg.texture, requireSpriteType: false, scopeName, path, assetPath, rawImg, results, seenTextures);
                }
            }
        }

        public static bool FixIssue(ZMLintIssue issue, TMP_FontAsset targetFont = null)
        {
            if (issue == null || !issue.CanAutoFix) return false;

            // Texture importer fix works directly on the texture asset regardless of scene/prefab
            if (issue.Kind == ZMLintIssueKind.TextureMemoryHazard)
            {
                return FixTextureImporterHazard(issue.TextureAssetPath);
            }

            // Prefab asset fix via LoadPrefabContents -> SaveAsPrefabAsset -> UnloadPrefabContents
            if (!string.IsNullOrEmpty(issue.AssetPath))
            {
                return FixPrefabIssue(issue, targetFont);
            }

            // Live scene object fix with full Undo support
            return FixLiveObjectIssue(issue.Kind, issue.TargetObject, targetFont, recordUndo: true);
        }

        public static int FixAllIssues(IList<ZMLintIssue> issues, TMP_FontAsset targetFont = null)
        {
            if (issues == null || issues.Count == 0) return 0;

            int fixedCount = 0;
            var fixedTextures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var prefabGroups = new Dictionary<string, List<ZMLintIssue>>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < issues.Count; i++)
            {
                ZMLintIssue issue = issues[i];
                if (issue == null || !issue.CanAutoFix) continue;

                if (issue.Kind == ZMLintIssueKind.TextureMemoryHazard)
                {
                    if (!string.IsNullOrEmpty(issue.TextureAssetPath)
                        && fixedTextures.Add(issue.TextureAssetPath)
                        && FixTextureImporterHazard(issue.TextureAssetPath))
                    {
                        fixedCount++;
                    }
                    continue;
                }

                if (!string.IsNullOrEmpty(issue.AssetPath))
                {
                    if (!prefabGroups.TryGetValue(issue.AssetPath, out List<ZMLintIssue> list))
                    {
                        list = new List<ZMLintIssue>();
                        prefabGroups[issue.AssetPath] = list;
                    }
                    list.Add(issue);
                    continue;
                }

                if (FixLiveObjectIssue(issue.Kind, issue.TargetObject, targetFont, recordUndo: true))
                {
                    fixedCount++;
                }
            }

            // Batch-fix each prefab with a single LoadPrefabContents / SaveAsPrefabAsset cycle
            foreach (KeyValuePair<string, List<ZMLintIssue>> kv in prefabGroups)
            {
                string prefabPath = kv.Key;
                List<ZMLintIssue> list = kv.Value;
                GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
                if (contents == null) continue;

                int localFixed = 0;
                try
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        Transform t = FindByRelativePath(contents.transform, list[i].HierarchyPath);
                        if (t == null) continue;

                        UnityEngine.Object comp = list[i].Kind == ZMLintIssueKind.InvalidFontBinding
                            ? (UnityEngine.Object)t.GetComponent<TMP_Text>()
                            : t.GetComponent<RectTransform>();

                        if (FixLiveObjectIssue(list[i].Kind, comp, targetFont, recordUndo: false))
                        {
                            localFixed++;
                        }
                    }

                    if (localFixed > 0)
                    {
                        PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                        fixedCount += localFixed;
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }

            if (fixedCount > 0)
            {
                AssetDatabase.SaveAssets();
            }

            return fixedCount;
        }

        private static bool FixPrefabIssue(ZMLintIssue issue, TMP_FontAsset targetFont)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(issue.AssetPath);
            if (contents == null) return false;

            try
            {
                Transform t = FindByRelativePath(contents.transform, issue.HierarchyPath);
                if (t == null) return false;

                UnityEngine.Object comp = issue.Kind == ZMLintIssueKind.InvalidFontBinding
                    ? (UnityEngine.Object)t.GetComponent<TMP_Text>()
                    : t.GetComponent<RectTransform>();

                if (!FixLiveObjectIssue(issue.Kind, comp, targetFont, recordUndo: false))
                {
                    return false;
                }

                PrefabUtility.SaveAsPrefabAsset(contents, issue.AssetPath);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static bool FixLiveObjectIssue(
            ZMLintIssueKind kind,
            UnityEngine.Object targetObj,
            TMP_FontAsset targetFont,
            bool recordUndo)
        {
            if (targetObj == null) return false;

            switch (kind)
            {
                case ZMLintIssueKind.NonStandardScale:
                {
                    if (!(targetObj is RectTransform rt)) return false;
                    if (recordUndo) Undo.RecordObject(rt, "ZMUIKit Fix Non-Standard Scale");
                    rt.localScale = Vector3.one;
                    EditorUtility.SetDirty(rt);
                    return true;
                }
                case ZMLintIssueKind.NonZeroPosZ:
                {
                    if (!(targetObj is RectTransform rt)) return false;
                    if (recordUndo) Undo.RecordObject(rt, "ZMUIKit Fix Non-Zero PosZ");
                    Vector3 p = rt.anchoredPosition3D;
                    p.z = 0f;
                    rt.anchoredPosition3D = p;
                    EditorUtility.SetDirty(rt);
                    return true;
                }
                case ZMLintIssueKind.InvalidFontBinding:
                {
                    if (!(targetObj is TMP_Text tmp) || targetFont == null) return false;
                    if (recordUndo) Undo.RecordObject(tmp, "ZMUIKit Fix Project Font");
                    tmp.font = targetFont;
                    if (targetFont.material != null)
                    {
                        tmp.fontSharedMaterial = targetFont.material;
                    }
                    EditorUtility.SetDirty(tmp);
                    return true;
                }
                default:
                    return false;
            }
        }

        private static bool FixTextureImporterHazard(string textureAssetPath)
        {
            if (string.IsNullOrEmpty(textureAssetPath)) return false;
            if (!(AssetImporter.GetAtPath(textureAssetPath) is TextureImporter importer)) return false;

            bool dirty = false;
            if (importer.isReadable)
            {
                importer.isReadable = false;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
            return dirty;
        }

        private static bool IsNonCompliantTmpFont(TMP_FontAsset font, TMP_FontAsset recommendedFont, out string reason)
        {
            if (font == null)
            {
                reason = "TMP 文本未绑定任何字体资产 (font == null)";
                return true;
            }

            string name = font.name ?? string.Empty;
            if (name.IndexOf("LiberationSans", StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(name, "Arial", StringComparison.OrdinalIgnoreCase))
            {
                reason = $"误用默认字体 '{name}'（中文运行期极易缺字豆腐块）";
                return true;
            }

            if (recommendedFont != null && font != recommendedFont)
            {
                reason = $"当前字体 '{name}' 与指定规范主字体 '{recommendedFont.name}' 不一致";
                return true;
            }

            reason = null;
            return false;
        }

        private static void InspectTextureAsset(
            Texture tex,
            bool requireSpriteType,
            string scopeName,
            string hierarchyPath,
            string prefabPath,
            UnityEngine.Object ownerObj,
            List<ZMLintIssue> results,
            HashSet<string> seenTextures)
        {
            string texPath = AssetDatabase.GetAssetPath(tex);
            if (string.IsNullOrEmpty(texPath) || texPath.StartsWith("Resources/", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (!(AssetImporter.GetAtPath(texPath) is TextureImporter importer)) return;

            bool isReadable = importer.isReadable;
            bool badType = requireSpriteType && importer.textureType != TextureImporterType.Sprite;
            if (!isReadable && !badType) return;

            string dedupKey = $"{texPath}|{prefabPath ?? "Scene"}|{hierarchyPath}";
            if (!seenTextures.Add(dedupKey)) return;

            string detail;
            if (isReadable && badType)
            {
                detail = $"贴图 '{Path.GetFileName(texPath)}' 开启了 Read/Write（双倍内存）且导入格式为 {importer.textureType} 非 Sprite";
            }
            else if (isReadable)
            {
                detail = $"贴图 '{Path.GetFileName(texPath)}' 开启了 Read/Write Enabled，浪费双倍运行时内存";
            }
            else
            {
                detail = $"贴图 '{Path.GetFileName(texPath)}' 导入格式为 {importer.textureType}（非 Sprite）";
            }

            results.Add(new ZMLintIssue
            {
                Kind = ZMLintIssueKind.TextureMemoryHazard,
                ScopeName = scopeName,
                HierarchyPath = hierarchyPath,
                AssetPath = prefabPath,
                TargetObject = ownerObj,
                TextureAssetPath = texPath,
                Detail = detail,
                CanAutoFix = isReadable
            });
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

        private static Transform FindByRelativePath(Transform root, string relativePath)
        {
            if (root == null) return null;
            if (string.IsNullOrEmpty(relativePath) || string.Equals(relativePath, root.name, StringComparison.Ordinal))
            {
                return root;
            }
            return root.Find(relativePath);
        }
    }
}
