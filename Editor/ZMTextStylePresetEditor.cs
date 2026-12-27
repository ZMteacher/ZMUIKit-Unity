using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ZM.UIKit.Components;
using ZM.UIKit.Core;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A Custom Inspector for <see cref="ZMTextStylePreset"/> providing modular cards for
    /// typography configuration and one-click global style propagation across open scenes and project Prefabs.
    /// </summary>
    [CustomEditor(typeof(ZMTextStylePreset))]
    [CanEditMultipleObjects]
    public sealed class ZMTextStylePresetEditor : UnityEditor.Editor
    {
        public static readonly string[] CardIds =
        {
            "ZMTextStylePreset.Typography",
            "ZMTextStylePreset.Outline",
            "ZMTextStylePreset.Propagate"
        };

        private SerializedProperty m_StyleTag;
        private SerializedProperty m_DefaultFontAsset;
        private SerializedProperty m_FontMaterialPreset;
        private SerializedProperty m_FontSize;
        private SerializedProperty m_FontStyle;
        private SerializedProperty m_FaceColor;
        private SerializedProperty m_EnableVertexGradient;
        private SerializedProperty m_VertexGradient;
        private SerializedProperty m_CharacterSpacing;
        private SerializedProperty m_LineSpacing;
        private SerializedProperty m_AllowGlobalFontScale;
        private SerializedProperty m_UseOutline;
        private SerializedProperty m_OutlineMode;
        private SerializedProperty m_OutlineColor;
        private SerializedProperty m_OutlineWidth;

        private string m_LastApplySummary;

        private void OnEnable()
        {
            m_StyleTag = serializedObject.FindProperty("StyleTag");
            m_DefaultFontAsset = serializedObject.FindProperty("DefaultFontAsset");
            m_FontMaterialPreset = serializedObject.FindProperty("FontMaterialPreset");
            m_FontSize = serializedObject.FindProperty("FontSize");
            m_FontStyle = serializedObject.FindProperty("FontStyle");
            m_FaceColor = serializedObject.FindProperty("FaceColor");
            m_EnableVertexGradient = serializedObject.FindProperty("EnableVertexGradient");
            m_VertexGradient = serializedObject.FindProperty("VertexGradient");
            m_CharacterSpacing = serializedObject.FindProperty("CharacterSpacing");
            m_LineSpacing = serializedObject.FindProperty("LineSpacing");
            m_AllowGlobalFontScale = serializedObject.FindProperty("AllowGlobalFontScale");
            m_UseOutline = serializedObject.FindProperty("UseOutline");
            m_OutlineMode = serializedObject.FindProperty("OutlineMode");
            m_OutlineColor = serializedObject.FindProperty("OutlineColor");
            m_OutlineWidth = serializedObject.FindProperty("OutlineWidth");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 文本样式预设资产",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            // Card 1: Typography & Color
            string typoPill = BuildTypographySummary();
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "字体、字号与色彩配置",
                typoPill,
                ZMEditorGUI.PillTone.Blue,
                ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_StyleTag,
                    new GUIContent("多语言样式标签", "可选：透传给 IUILocalizationBridge.GetFontAssetKey(styleTag) 以按语种动态切换字体"));
                EditorGUILayout.PropertyField(
                    m_DefaultFontAsset,
                    new GUIContent("字体资源", "应用预设时自动设置的 TMP_FontAsset 字体资产"));
                EditorGUILayout.PropertyField(
                    m_FontMaterialPreset,
                    new GUIContent("字体材质预设", "可选：自定义 TMP 材质预设（例如 1×32 渐变 LUT 材质）"));

                ZMEditorGUI.DrawSubDivider();

                EditorGUILayout.PropertyField(
                    m_FontSize,
                    new GUIContent("字号大小", "文本预设基准字号"));
                EditorGUILayout.PropertyField(
                    m_FontStyle,
                    new GUIContent("字体样式", "常规、粗体、斜体、下划线等样式组合"));
                EditorGUILayout.PropertyField(
                    m_FaceColor,
                    new GUIContent("基础文字颜色", "文字主体填充颜色与透明度"));
                EditorGUILayout.PropertyField(
                    m_EnableVertexGradient,
                    new GUIContent("启用顶点渐变", "开启四顶点颜色渐变效果"));
                if (m_EnableVertexGradient.hasMultipleDifferentValues || m_EnableVertexGradient.boolValue)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(
                        m_VertexGradient,
                        new GUIContent("顶点渐变配色", "左上、右上、左下、右下四角顶点渐变颜色"),
                        includeChildren: true);
                    EditorGUI.indentLevel--;
                }

                ZMEditorGUI.DrawSubDivider();

                EditorGUILayout.PropertyField(
                    m_CharacterSpacing,
                    new GUIContent("字间距", "字符水平间距微调"));
                EditorGUILayout.PropertyField(
                    m_LineSpacing,
                    new GUIContent("行间距", "多行文本行距微调"));
                EditorGUILayout.PropertyField(
                    m_AllowGlobalFontScale,
                    new GUIContent("跟随全局字号缩放", "是否允许受多语言全局字号缩放倍率影响"));
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 2: Pooled Outline Preset
            string outlinePill = BuildOutlinePill();
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "独立描边 (自动合批池)",
                m_UseOutline,
                outlinePill,
                ZMEditorGUI.PillTone.Emerald,
                "未启用",
                ZMEditorGUI.AccentTone.Emerald))
            {
                using (new EditorGUI.DisabledScope(!m_UseOutline.boolValue && !m_UseOutline.hasMultipleDifferentValues))
                {
                    EditorGUILayout.PropertyField(
                        m_OutlineMode,
                        new GUIContent("描边模式", "默认「外描边(单Pass)」不吃字芯、不增加渲染Pass，推荐中英/数字使用；「外描边·连笔防切割(双Pass)」专用于阿语连笔或负字距重叠字；另有居中/内描边单Pass档位"));
                    EditorGUILayout.PropertyField(
                        m_OutlineColor,
                        new GUIContent("描边颜色", "预设描边的颜色与透明度"));
                    EditorGUILayout.PropertyField(
                        m_OutlineWidth,
                        new GUIContent("描边宽度", "SDF 描边厚度（0 ~ 0.5）"));
                }
            }
            ZMEditorGUI.EndFeatureCard();

            serializedObject.ApplyModifiedProperties();

            // Card 3: Global Style Propagation
            var preset = (ZMTextStylePreset)target;
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[2], target),
                "全局样式一键刷新广播",
                "场景 + 预制体",
                ZMEditorGUI.PillTone.Emerald,
                ZMEditorGUI.AccentTone.Emerald,
                defaultExpanded: true))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (ZMEditorGUI.DrawCompactButton("全局应用到当前场景与全部预制体", 28f))
                    {
                        ApplyPresetToOpenScenesAndPrefabs(
                            preset,
                            includePrefabs: true,
                            out int sceneCount,
                            out int prefabTextCount,
                            out int prefabAssetCount);

                        m_LastApplySummary =
                            $"已刷新 {sceneCount} 个当前打开场景中的 ZMText，以及 {prefabAssetCount} 个预制体资产内的 {prefabTextCount} 个 ZMText。";
                        Debug.Log($"[ZMUIKit] ZMTextStylePreset '{preset.name}' 已全局刷新：{m_LastApplySummary}", preset);
                    }

                    if (ZMEditorGUI.DrawCompactButton("仅当前场景", 28f, GUILayout.Width(96f)))
                    {
                        ApplyPresetToOpenScenesAndPrefabs(
                            preset,
                            includePrefabs: false,
                            out int sceneCount,
                            out _,
                            out _);

                        m_LastApplySummary = $"已刷新当前打开场景中的 {sceneCount} 个 ZMText。";
                        Debug.Log($"[ZMUIKit] ZMTextStylePreset '{preset.name}' 已刷新当前场景：{m_LastApplySummary}", preset);
                    }
                }

                if (!string.IsNullOrEmpty(m_LastApplySummary))
                {
                    ZMEditorGUI.DrawCardTip(m_LastApplySummary, ZMEditorGUI.AccentTone.Emerald);
                }
            }
            ZMEditorGUI.EndFeatureCard();
        }

        private string BuildOutlinePill()
        {
            if (m_OutlineMode.hasMultipleDifferentValues || m_OutlineWidth.hasMultipleDifferentValues)
            {
                return "多选混合";
            }

            ZMTextOutlineMode mode = (ZMTextOutlineMode)m_OutlineMode.intValue;
            return FormatOutlinePill(mode, m_OutlineWidth.floatValue);
        }

        public static string FormatOutlinePill(ZMTextOutlineMode mode, float width)
        {
            string modeShort = mode switch
            {
                ZMTextOutlineMode.Outer => "外描边(单Pass)",
                ZMTextOutlineMode.OuterTwoPass => "连笔外描边(双Pass)",
                ZMTextOutlineMode.Center => "居中描边",
                ZMTextOutlineMode.Inner => "内描边",
                _ => "外描边(单Pass)"
            };
            return $"{modeShort} · {width:0.##}";
        }

        private string BuildTypographySummary()
        {
            if (m_FontSize.hasMultipleDifferentValues)
            {
                return "多选混合";
            }

            string sizePart = $"{ZMEditorGUI.FormatNumber(m_FontSize.floatValue)}pt";
            if (!m_EnableVertexGradient.hasMultipleDifferentValues && m_EnableVertexGradient.boolValue)
            {
                return $"{sizePart} · 顶点渐变";
            }
            if (!m_StyleTag.hasMultipleDifferentValues && !string.IsNullOrEmpty(m_StyleTag.stringValue))
            {
                return $"{sizePart} · {m_StyleTag.stringValue}";
            }
            return sizePart;
        }

        /// <summary>
        /// Applies <paramref name="preset"/> to all <see cref="ZMText"/> instances referencing it in open scenes
        /// and optionally across all Prefab assets under <c>Assets/</c>.
        /// </summary>
        public static void ApplyPresetToOpenScenesAndPrefabs(
            ZMTextStylePreset preset,
            bool includePrefabs,
            out int updatedSceneTexts,
            out int updatedPrefabTexts,
            out int updatedPrefabAssets)
        {
            updatedSceneTexts = 0;
            updatedPrefabTexts = 0;
            updatedPrefabAssets = 0;
            if (preset == null) return;

            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                Scene scene = SceneManager.GetSceneAt(s);
                if (!scene.IsValid() || !scene.isLoaded) continue;

                bool sceneDirty = false;
                GameObject[] roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    ZMText[] texts = roots[r].GetComponentsInChildren<ZMText>(includeInactive: true);
                    for (int i = 0; i < texts.Length; i++)
                    {
                        ZMText t = texts[i];
                        if (t != null && t.StylePreset == preset)
                        {
                            Undo.RecordObject(t, "Apply ZMTextStylePreset");
                            t.ApplyStylePreset(preset);
                            EditorUtility.SetDirty(t);
                            updatedSceneTexts++;
                            sceneDirty = true;
                        }
                    }
                }

                if (sceneDirty && !Application.isPlaying)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                }
            }

            if (includePrefabs)
            {
                string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
                for (int i = 0; i < prefabGuids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
                    if (string.IsNullOrEmpty(path)) continue;

                    GameObject assetRoot = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (assetRoot == null) continue;

                    ZMText[] previewTexts = assetRoot.GetComponentsInChildren<ZMText>(includeInactive: true);
                    bool hasMatch = false;
                    for (int j = 0; j < previewTexts.Length; j++)
                    {
                        if (previewTexts[j] != null && previewTexts[j].StylePreset == preset)
                        {
                            hasMatch = true;
                            break;
                        }
                    }
                    if (!hasMatch) continue;

                    GameObject contentsRoot = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        bool modified = false;
                        ZMText[] contentTexts = contentsRoot.GetComponentsInChildren<ZMText>(includeInactive: true);
                        for (int j = 0; j < contentTexts.Length; j++)
                        {
                            ZMText t = contentTexts[j];
                            if (t != null && t.StylePreset == preset)
                            {
                                t.ApplyStylePreset(preset);
                                t.DetachPooledEffectForSerialization();
                                updatedPrefabTexts++;
                                modified = true;
                            }
                        }

                        if (modified)
                        {
                            PrefabUtility.SaveAsPrefabAsset(contentsRoot, path);
                            updatedPrefabAssets++;
                        }
                    }
                    finally
                    {
                        PrefabUtility.UnloadPrefabContents(contentsRoot);
                    }
                }

                if (updatedPrefabAssets > 0)
                {
                    AssetDatabase.SaveAssets();
                }
            }

            Canvas.ForceUpdateCanvases();
            SceneView.RepaintAll();
        }
    }
}
