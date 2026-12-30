using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;
using ZM.UIKit.Core;

namespace ZM.UIKit.Editor.FontTools
{
    public enum ZMFontBakePreset
    {
        CjkDynamic = 0,
        ArabicStaticSeamless = 1,
        LatinNumbersStaticHD = 2,
        ProjectScanStatic = 3
    }

    public struct ZMFontBakeOptions
    {
        public ZMFontBakePreset Preset;
        public int SamplingPointSize;
        public int Padding;
        public int AtlasWidth;
        public int AtlasHeight;
        public bool IsDynamic;
        public bool EnableMultiAtlas;
        public bool ClearDynamicDataOnBuild;
        public float ArabicCursiveOverlapPx;
        public string ScanRootFolder;
        public string ExtraCustomChars;

        public static ZMFontBakeOptions FromPreset(ZMFontBakePreset preset)
        {
            switch (preset)
            {
                case ZMFontBakePreset.CjkDynamic:
                    return new ZMFontBakeOptions
                    {
                        Preset = preset,
                        SamplingPointSize = 44,
                        Padding = 5,
                        AtlasWidth = 1024,
                        AtlasHeight = 1024,
                        IsDynamic = true,
                        EnableMultiAtlas = true,
                        ClearDynamicDataOnBuild = true,
                        ArabicCursiveOverlapPx = 0f,
                        ScanRootFolder = "Assets",
                        ExtraCustomChars = string.Empty
                    };

                case ZMFontBakePreset.ArabicStaticSeamless:
                    return new ZMFontBakeOptions
                    {
                        Preset = preset,
                        SamplingPointSize = 64,
                        Padding = 6,
                        AtlasWidth = 1024,
                        AtlasHeight = 1024,
                        IsDynamic = false,
                        EnableMultiAtlas = true,
                        ClearDynamicDataOnBuild = false,
                        ArabicCursiveOverlapPx = 1.35f,
                        ScanRootFolder = "Assets",
                        ExtraCustomChars = string.Empty
                    };

                case ZMFontBakePreset.LatinNumbersStaticHD:
                    return new ZMFontBakeOptions
                    {
                        Preset = preset,
                        SamplingPointSize = 80,
                        Padding = 8,
                        AtlasWidth = 1024,
                        AtlasHeight = 1024,
                        IsDynamic = false,
                        EnableMultiAtlas = false,
                        ClearDynamicDataOnBuild = false,
                        ArabicCursiveOverlapPx = 0f,
                        ScanRootFolder = "Assets",
                        ExtraCustomChars = string.Empty
                    };

                default: // ProjectScanStatic
                    return new ZMFontBakeOptions
                    {
                        Preset = ZMFontBakePreset.ProjectScanStatic,
                        SamplingPointSize = 36,
                        Padding = 4,
                        AtlasWidth = 2048,
                        AtlasHeight = 1024,
                        IsDynamic = false,
                        EnableMultiAtlas = true,
                        ClearDynamicDataOnBuild = false,
                        ArabicCursiveOverlapPx = 0f,
                        ScanRootFolder = "Assets",
                        ExtraCustomChars = string.Empty
                    };
            }
        }
    }

    /// <summary>
    /// Commercial-grade multi-language TMP Font Asset Baker &amp; Batch Font Replacer.
    /// Encapsulates all anti-pitfall TMP SDF baking rules (sub-asset persistence, faceInfo.scale=1,
    /// Arabic cursive overlap calibration, boldSpacing=0, clean default material, and project character scanning).
    /// </summary>
    public sealed class ZMFontAssetBakerWindow : EditorWindow
    {
        private readonly ZMFontAssetBakerView m_View = new ZMFontAssetBakerView();

        public static void ShowWindow()
        {
            var win = GetWindow<ZMFontAssetBakerWindow>("ZMUIKit Font Baker");
            win.minSize = new Vector2(520f, 640f);
            win.Show();
        }

        [MenuItem("Assets/Create/ZMUIKit/Commercial TMP Font Asset", false, 20)]
        public static void OpenFromSelectedFontAsset()
        {
            var win = GetWindow<ZMFontAssetBakerWindow>("ZMUIKit Font Baker");
            win.minSize = new Vector2(520f, 640f);

            UnityEngine.Font selectedFont = Selection.activeObject as UnityEngine.Font;
            if (selectedFont != null)
            {
                win.m_View.BindSourceFont(selectedFont);
            }

            win.Show();
        }

        [MenuItem("Assets/Create/ZMUIKit/Commercial TMP Font Asset", true)]
        private static bool ValidateOpenFromSelectedFontAsset()
        {
            if (Selection.activeObject is UnityEngine.Font) return true;
            string path = Selection.activeObject != null ? AssetDatabase.GetAssetPath(Selection.activeObject) : null;
            if (string.IsNullOrEmpty(path)) return false;
            return path.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".otf", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".ttc", StringComparison.OrdinalIgnoreCase);
        }

        private void OnGUI()
        {
            m_View.DrawGUI(useInternalScrollView: true);
        }

        internal static void DrawPresetDescription(ZMFontBakePreset preset)
        {
            string desc;
            switch (preset)
            {
                case ZMFontBakePreset.CjkDynamic:
                    desc = "CJK Dynamic 预设：44pt / Padding 5 / 1024×1024 多图集动态烘焙 + Clear Dynamic Data On Build，兼顾极小包体与生僻字无方块。";
                    break;
                case ZMFontBakePreset.ArabicStaticSeamless:
                    desc = "Arabic Static Seamless 预设：自动填入完整阿语码位 (0020-007E, 0600-06FF, 0750-077F, 08A0-08FF, FB50-FDFF, FE70-FEFF)，boldSpacing=0 并自动执行连笔无缝重叠校准。";
                    break;
                case ZMFontBakePreset.LatinNumbersStaticHD:
                    desc = "Latin / Numbers Static HD 预设：80pt / Padding 8 高清静态烘焙，适用于伤害数字、标题艺术字与西文 UI。";
                    break;
                default:
                    desc = "Project Scan Static 预设：递归扫描指定目录下所有代码、场景、预制体与配表提取去重字符，烘焙最小包体静态字库。";
                    break;
            }
            EditorGUILayout.HelpBox(desc, MessageType.None);
        }

        /// <summary>
        /// Programmatic entry point baking a commercial-grade TMP_FontAsset with full sub-asset persistence,
        /// faceInfo.scale=1 enforcement, clean default material, and optional Arabic cursive overlap calibration.
        /// </summary>
        public static TMP_FontAsset BakeFontAsset(UnityEngine.Font sourceFont, string outputAssetPath, ZMFontBakeOptions options)
        {
            if (sourceFont == null) throw new ArgumentNullException(nameof(sourceFont));
            if (string.IsNullOrEmpty(outputAssetPath)) throw new ArgumentException("Output asset path cannot be empty.", nameof(outputAssetPath));

            string fullPath = Path.GetFullPath(outputAssetPath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            if (File.Exists(fullPath))
            {
                AssetDatabase.DeleteAsset(outputAssetPath);
            }

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                Mathf.Clamp(options.SamplingPointSize, 16, 128),
                Mathf.Clamp(options.Padding, 1, 24),
                GlyphRenderMode.SDFAA,
                Mathf.Clamp(options.AtlasWidth, 256, 4096),
                Mathf.Clamp(options.AtlasHeight, 256, 4096),
                AtlasPopulationMode.Dynamic,
                enableMultiAtlasSupport: options.EnableMultiAtlas);

            if (fontAsset == null)
            {
                throw new InvalidOperationException($"TMP_FontAsset.CreateFontAsset failed for '{sourceFont.name}'.");
            }

            fontAsset.name = Path.GetFileNameWithoutExtension(outputAssetPath);

            // Enforce faceInfo.scale = 1f to avoid mismatched TMP font metrics scaling
            FaceInfo face = fontAsset.faceInfo;
            if (face.scale <= 0f || !Mathf.Approximately(face.scale, 1f))
            {
                face.scale = 1f;
                fontAsset.faceInfo = face;
            }

            if (options.Preset == ZMFontBakePreset.ArabicStaticSeamless)
            {
                fontAsset.boldSpacing = 0f;
            }

            string charSet = BuildPresetCharacterSet(options);
            if (!string.IsNullOrEmpty(charSet))
            {
                fontAsset.TryAddCharacters(charSet, out _);
            }

            if (options.Preset == ZMFontBakePreset.ArabicStaticSeamless && options.ArabicCursiveOverlapPx > 0.01f)
            {
                CalibrateArabicCursiveOverlap(fontAsset, options.ArabicCursiveOverlapPx);
            }

            fontAsset.atlasPopulationMode = options.IsDynamic ? AtlasPopulationMode.Dynamic : AtlasPopulationMode.Static;
            var fontSo = new SerializedObject(fontAsset);
            SerializedProperty clearOnBuildProp = fontSo.FindProperty("m_ClearDynamicDataOnBuild");
            if (clearOnBuildProp != null)
            {
                clearOnBuildProp.boolValue = options.IsDynamic && options.ClearDynamicDataOnBuild;
                fontSo.ApplyModifiedPropertiesWithoutUndo();
            }

            AssetDatabase.CreateAsset(fontAsset, outputAssetPath);

            if (fontAsset.material != null)
            {
                fontAsset.material.name = fontAsset.name + "_Material";
                ZMMaterialPool.ResetTmpFontDefaultMaterial(fontAsset.material);
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            if (fontAsset.atlasTextures != null)
            {
                for (int i = 0; i < fontAsset.atlasTextures.Length; i++)
                {
                    Texture2D tex = fontAsset.atlasTextures[i];
                    if (tex == null) continue;
                    tex.name = $"{fontAsset.name}_Atlas_{i}";
                    AssetDatabase.AddObjectToAsset(tex, fontAsset);
                }
            }

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(outputAssetPath, ImportAssetOptions.ForceUpdate);

            TMP_FontAsset reloaded = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outputAssetPath);
            UnityEngine.Object[] subs = AssetDatabase.LoadAllAssetsAtPath(outputAssetPath);
            bool hasMat = false;
            bool hasTex = false;
            for (int i = 0; i < subs.Length; i++)
            {
                if (subs[i] is Material) hasMat = true;
                if (subs[i] is Texture2D) hasTex = true;
            }
            if (reloaded == null || !hasMat || !hasTex)
            {
                throw new InvalidOperationException($"Baked font sub-asset persistence check failed for '{outputAssetPath}' (hasMat={hasMat}, hasTex={hasTex}).");
            }

            Debug.Log($"[ZMUIKit FontBaker] Baked '{outputAssetPath}' ({options.Preset}): glyphs={reloaded.characterTable.Count}, atlases={reloaded.atlasTextures?.Length ?? 0}, mode={reloaded.atlasPopulationMode}.");
            return reloaded;
        }

        public static string BuildPresetCharacterSet(ZMFontBakeOptions options)
        {
            var set = new HashSet<char>();

            switch (options.Preset)
            {
                case ZMFontBakePreset.CjkDynamic:
                    // Pre-warm basic ASCII so Dynamic CJK asset always has valid metrics & immediate Latin glyphs
                    AddRange(set, 0x0020, 0x007E);
                    break;

                case ZMFontBakePreset.ArabicStaticSeamless:
                    AddRange(set, 0x0020, 0x007E); // Basic Latin & Digits
                    AddRange(set, 0x0600, 0x06FF); // Standard Arabic
                    AddRange(set, 0x0750, 0x077F); // Arabic Supplement
                    AddRange(set, 0x08A0, 0x08FF); // Arabic Extended-A
                    AddRange(set, 0xFB50, 0xFDFF); // Arabic Presentation Forms-A
                    AddRange(set, 0xFE70, 0xFEFF); // Arabic Presentation Forms-B
                    break;

                case ZMFontBakePreset.LatinNumbersStaticHD:
                    AddRange(set, 0x0020, 0x007E);
                    const string extraSymbols = "±×÷°©®™€£¥…—·•§¶«»";
                    for (int i = 0; i < extraSymbols.Length; i++) set.Add(extraSymbols[i]);
                    break;

                case ZMFontBakePreset.ProjectScanStatic:
                    AddRange(set, 0x0020, 0x007E);
                    ScanFolderCharacters(options.ScanRootFolder, set);
                    break;
            }

            if (!string.IsNullOrEmpty(options.ExtraCustomChars))
            {
                for (int i = 0; i < options.ExtraCustomChars.Length; i++)
                {
                    set.Add(options.ExtraCustomChars[i]);
                }
            }

            var arr = new char[set.Count];
            set.CopyTo(arr);
            Array.Sort(arr);
            return new string(arr);
        }

        /// <summary>
        /// Tightens horizontalAdvance on Arabic Presentation Forms-B connecting glyphs (U+FE80..U+FEFC)
        /// so SDF 0.5-isosurface rounding never creates 1-2px vertical cracks between joined letters.
        /// </summary>
        public static int CalibrateArabicCursiveOverlap(TMP_FontAsset fontAsset, float overlapPx)
        {
            if (fontAsset == null || fontAsset.characterTable == null || fontAsset.glyphTable == null || overlapPx <= 0f)
            {
                return 0;
            }

            var glyphByIndex = new Dictionary<uint, Glyph>(fontAsset.glyphTable.Count);
            for (int i = 0; i < fontAsset.glyphTable.Count; i++)
            {
                Glyph g = fontAsset.glyphTable[i];
                if (g != null) glyphByIndex[g.index] = g;
            }

            int adjusted = 0;
            for (int i = 0; i < fontAsset.characterTable.Count; i++)
            {
                TMP_Character ch = fontAsset.characterTable[i];
                if (ch == null) continue;
                uint u = ch.unicode;
                if (u < 0xFE80 || u > 0xFEFC) continue;
                if (!glyphByIndex.TryGetValue(ch.glyphIndex, out Glyph glyph)) continue;

                GlyphMetrics m = glyph.metrics;
                if (m.horizontalAdvance > overlapPx + 4f)
                {
                    m.horizontalAdvance -= overlapPx;
                    glyph.metrics = m;
                    adjusted++;
                }
            }

            fontAsset.ReadFontAssetDefinition();
            return adjusted;
        }

        public static int BatchReplaceFont(
            TMP_FontAsset oldFont,
            TMP_FontAsset newFont,
            string targetFolder,
            bool includeOpenScenes)
        {
            if (oldFont == null || newFont == null || oldFont == newFont) return 0;

            int totalReplaced = 0;

            // 1. Replace in open scenes
            if (includeOpenScenes)
            {
                for (int s = 0; s < SceneManager.sceneCount; s++)
                {
                    Scene scene = SceneManager.GetSceneAt(s);
                    if (!scene.IsValid() || !scene.isLoaded) continue;

                    bool sceneDirty = false;
                    GameObject[] roots = scene.GetRootGameObjects();
                    for (int r = 0; r < roots.Length; r++)
                    {
                        TMP_Text[] texts = roots[r].GetComponentsInChildren<TMP_Text>(includeInactive: true);
                        for (int i = 0; i < texts.Length; i++)
                        {
                            if (texts[i].font == oldFont)
                            {
                                Undo.RecordObject(texts[i], "ZMUIKit Batch Replace Font");
                                texts[i].font = newFont;
                                if (newFont.material != null) texts[i].fontSharedMaterial = newFont.material;
                                EditorUtility.SetDirty(texts[i]);
                                totalReplaced++;
                                sceneDirty = true;
                            }
                        }
                    }

                    if (sceneDirty)
                    {
                        EditorSceneManager.MarkSceneDirty(scene);
                    }
                }
            }

            // 2. Replace in Prefabs under targetFolder
            if (!string.IsNullOrEmpty(targetFolder) && AssetDatabase.IsValidFolder(targetFolder))
            {
                string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { targetFolder });
                for (int p = 0; p < prefabGuids.Length; p++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(prefabGuids[p]);
                    GameObject root = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        bool changed = false;
                        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(includeInactive: true);
                        for (int i = 0; i < texts.Length; i++)
                        {
                            if (texts[i].font == oldFont)
                            {
                                texts[i].font = newFont;
                                if (newFont.material != null) texts[i].fontSharedMaterial = newFont.material;
                                changed = true;
                                totalReplaced++;
                            }
                        }

                        if (changed)
                        {
                            PrefabUtility.SaveAsPrefabAsset(root, path);
                        }
                    }
                    finally
                    {
                        PrefabUtility.UnloadPrefabContents(root);
                    }
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[ZMUIKit FontBaker] Batch replaced {totalReplaced} TMP_Text/ZMText component(s): {oldFont.name} -> {newFont.name}.");
            return totalReplaced;
        }

        private static void AddRange(HashSet<char> set, int start, int end)
        {
            for (int cp = start; cp <= end; cp++)
            {
                set.Add((char)cp);
            }
        }

        private static void ScanFolderCharacters(string folder, HashSet<char> set)
        {
            if (string.IsNullOrEmpty(folder)) return;
            string fullRoot = Path.GetFullPath(folder);
            if (!Directory.Exists(fullRoot)) return;

            string[] files = Directory.GetFiles(fullRoot, "*.*", SearchOption.AllDirectories);
            for (int f = 0; f < files.Length; f++)
            {
                string ext = Path.GetExtension(files[f]);
                if (!string.Equals(ext, ".cs", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(ext, ".unity", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(ext, ".prefab", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(ext, ".json", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(ext, ".csv", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(ext, ".txt", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(ext, ".md", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                try
                {
                    string text = File.ReadAllText(files[f], Encoding.UTF8);
                    for (int i = 0; i < text.Length; i++)
                    {
                        char c = text[i];
                        if (c >= 0x0020 && !char.IsSurrogate(c) && !char.IsControl(c))
                        {
                            set.Add(c);
                        }
                    }
                }
                catch
                {
                    // Skip transient unreadable files
                }
            }
        }
    }

    /// <summary>
    /// Shared IMGUI workbench view reused by both <see cref="ZMFontAssetBakerWindow"/>
    /// and the Asset Baker tab inside <see cref="ZMUIKitWindow"/>.
    /// </summary>
    internal sealed class ZMFontAssetBakerView
    {
        private UnityEngine.Font m_SourceFont;
        private ZMFontBakePreset m_Preset = ZMFontBakePreset.CjkDynamic;
        private ZMFontBakeOptions m_Options = ZMFontBakeOptions.FromPreset(ZMFontBakePreset.CjkDynamic);
        private string m_OutputAssetPath = "Assets/Fonts/MyGame_CJK_SDF.asset";
        private string m_LastStatusMessage = "选择源字体 (.ttf / .otf) 与预设模板，点击下方按钮一键烘焙商业级 TMP 字体资产。";

        private TMP_FontAsset m_ReplaceOldFont;
        private TMP_FontAsset m_ReplaceNewFont;
        private string m_ReplaceTargetFolder = "Assets";
        private bool m_ReplaceInOpenScenes = true;
        private Vector2 m_ScrollPos;

        public void BindSourceFont(UnityEngine.Font selectedFont)
        {
            if (selectedFont == null) return;
            m_SourceFont = selectedFont;
            string srcPath = AssetDatabase.GetAssetPath(selectedFont);
            string dir = Path.GetDirectoryName(srcPath)?.Replace('\\', '/') ?? "Assets";
            string baseName = Path.GetFileNameWithoutExtension(srcPath);
            m_OutputAssetPath = $"{dir}/{baseName}_SDF.asset";

            if (baseName.IndexOf("Arabic", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                m_Preset = ZMFontBakePreset.ArabicStaticSeamless;
                m_Options = ZMFontBakeOptions.FromPreset(m_Preset);
            }
        }

        public void DrawGUI(bool useInternalScrollView)
        {
            if (useInternalScrollView)
            {
                m_ScrollPos = EditorGUILayout.BeginScrollView(m_ScrollPos);
            }

            EditorGUILayout.LabelField("ZMUIKit · 商业级多语种 TMP 字体防坑烘焙器", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "内置四大防坑预设：自动持久化 Material/Atlas 子资产、强制 faceInfo.scale=1、净化默认材质、阿语连笔无缝重叠校准，告别换字体踩坑。",
                MessageType.Info);

            EditorGUILayout.Space(6f);

            EditorGUI.BeginChangeCheck();
            m_SourceFont = (UnityEngine.Font)EditorGUILayout.ObjectField(
                new GUIContent("Source Font (.ttf / .otf)"),
                m_SourceFont,
                typeof(UnityEngine.Font),
                false);
            if (EditorGUI.EndChangeCheck() && m_SourceFont != null)
            {
                string srcPath = AssetDatabase.GetAssetPath(m_SourceFont);
                if (!string.IsNullOrEmpty(srcPath))
                {
                    string dir = Path.GetDirectoryName(srcPath)?.Replace('\\', '/') ?? "Assets";
                    string baseName = Path.GetFileNameWithoutExtension(srcPath);
                    m_OutputAssetPath = $"{dir}/{baseName}_SDF.asset";
                }
            }

            EditorGUI.BeginChangeCheck();
            m_Preset = (ZMFontBakePreset)EditorGUILayout.EnumPopup(new GUIContent("Preset Template (预设模板)"), m_Preset);
            if (EditorGUI.EndChangeCheck())
            {
                m_Options = ZMFontBakeOptions.FromPreset(m_Preset);
            }

            ZMFontAssetBakerWindow.DrawPresetDescription(m_Preset);

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginHorizontal();
            m_OutputAssetPath = EditorGUILayout.TextField(new GUIContent("Output Asset Path"), m_OutputAssetPath);
            if (GUILayout.Button("Browse", GUILayout.Width(68f)))
            {
                string picked = EditorUtility.SaveFilePanelInProject(
                    "Save TMP Font Asset",
                    Path.GetFileNameWithoutExtension(m_OutputAssetPath),
                    "asset",
                    "Choose destination for baked TMP_FontAsset");
                if (!string.IsNullOrEmpty(picked)) m_OutputAssetPath = picked;
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("烘焙参数（已按预设自动配好，可微调）", EditorStyles.miniBoldLabel);
            m_Options.SamplingPointSize = EditorGUILayout.IntSlider("Sampling Point Size", m_Options.SamplingPointSize, 20, 128);
            m_Options.Padding = EditorGUILayout.IntSlider("SDF Padding (~10%)", m_Options.Padding, 2, 16);
            m_Options.AtlasWidth = EditorGUILayout.IntPopup("Atlas Width", m_Options.AtlasWidth, new[] { "512", "1024", "2048", "4096" }, new[] { 512, 1024, 2048, 4096 });
            m_Options.AtlasHeight = EditorGUILayout.IntPopup("Atlas Height", m_Options.AtlasHeight, new[] { "512", "1024", "2048", "4096" }, new[] { 512, 1024, 2048, 4096 });
            m_Options.IsDynamic = EditorGUILayout.Toggle("Dynamic Population Mode", m_Options.IsDynamic);
            m_Options.EnableMultiAtlas = EditorGUILayout.Toggle("Multi-Atlas Textures", m_Options.EnableMultiAtlas);
            if (m_Options.IsDynamic)
            {
                m_Options.ClearDynamicDataOnBuild = EditorGUILayout.Toggle("Clear Dynamic Data On Build", m_Options.ClearDynamicDataOnBuild);
            }

            if (m_Preset == ZMFontBakePreset.ArabicStaticSeamless)
            {
                m_Options.ArabicCursiveOverlapPx = EditorGUILayout.Slider(
                    new GUIContent("Cursive Overlap Calibration (px)", "微调阿语 Presentation Forms-B 连笔字形的 horizontalAdvance，消除 1-2px SDF 接缝。"),
                    m_Options.ArabicCursiveOverlapPx, 0f, 4f);
            }

            if (m_Preset == ZMFontBakePreset.ProjectScanStatic)
            {
                m_Options.ScanRootFolder = EditorGUILayout.TextField(new GUIContent("Scan Root Folder"), m_Options.ScanRootFolder);
            }

            m_Options.ExtraCustomChars = EditorGUILayout.TextField(new GUIContent("Extra Custom Characters (可选)"), m_Options.ExtraCustomChars);

            EditorGUILayout.Space(8f);
            using (new EditorGUI.DisabledScope(m_SourceFont == null || string.IsNullOrEmpty(m_OutputAssetPath)))
            {
                GUI.backgroundColor = new Color(0.22f, 0.56f, 0.96f);
                if (GUILayout.Button("一键烘焙 Commercial TMP_FontAsset", GUILayout.Height(36f)))
                {
                    try
                    {
                        TMP_FontAsset baked = ZMFontAssetBakerWindow.BakeFontAsset(m_SourceFont, m_OutputAssetPath, m_Options);
                        if (baked != null)
                        {
                            m_ReplaceNewFont = baked;
                            Selection.activeObject = baked;
                            EditorGUIUtility.PingObject(baked);
                            m_LastStatusMessage = $"烘焙成功！输出：{m_OutputAssetPath}（字形数={baked.characterTable.Count}，图集数={baked.atlasTextures?.Length ?? 0}，材质与贴图子资产已校验持久化）";
                        }
                    }
                    catch (Exception ex)
                    {
                        m_LastStatusMessage = "烘焙失败：" + ex.Message;
                        Debug.LogException(ex);
                    }
                }
                GUI.backgroundColor = Color.white;
            }

            EditorGUILayout.HelpBox(m_LastStatusMessage, MessageType.None);

            EditorGUILayout.Space(12f);
            EditorGUILayout.LabelField("快捷工具 · 一键批量替换场景 / 预制体旧字体", EditorStyles.boldLabel);
            m_ReplaceOldFont = (TMP_FontAsset)EditorGUILayout.ObjectField("Old TMP_FontAsset (待替换旧字体)", m_ReplaceOldFont, typeof(TMP_FontAsset), false);
            m_ReplaceNewFont = (TMP_FontAsset)EditorGUILayout.ObjectField("New TMP_FontAsset (目标新字体)", m_ReplaceNewFont, typeof(TMP_FontAsset), false);
            m_ReplaceTargetFolder = EditorGUILayout.TextField("Target Prefab/Scene Folder", m_ReplaceTargetFolder);
            m_ReplaceInOpenScenes = EditorGUILayout.Toggle("Include Currently Open Scenes", m_ReplaceInOpenScenes);

            using (new EditorGUI.DisabledScope(m_ReplaceOldFont == null || m_ReplaceNewFont == null || m_ReplaceOldFont == m_ReplaceNewFont))
            {
                GUI.backgroundColor = new Color(0.16f, 0.72f, 0.42f);
                if (GUILayout.Button("一键批量替换所有 ZMText / TMP_Text 字体引用", GUILayout.Height(30f)))
                {
                    int replaced = ZMFontAssetBakerWindow.BatchReplaceFont(m_ReplaceOldFont, m_ReplaceNewFont, m_ReplaceTargetFolder, m_ReplaceInOpenScenes);
                    m_LastStatusMessage = $"批量替换完成：共替换 {replaced} 个 ZMText / TMP_Text 组件（{m_ReplaceOldFont.name} -> {m_ReplaceNewFont.name}）。";
                }
                GUI.backgroundColor = Color.white;
            }

            if (useInternalScrollView)
            {
                EditorGUILayout.EndScrollView();
            }
        }
    }
}
