using TMPro;
using TMPro.EditorUtilities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ZM.UIKit.Components;
using ZM.UIKit.Core;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// 1. Ensures HideFlags.HideAndDontSave pooled TMP effect materials on ZMText are never serialized into scenes.
    /// 2. Auto-intercepts accidental edits to a font's shared default Material (e.g. toggling Outline/Underlay in
    ///    the bottom MaterialEditor by muscle memory), transferring the edited parameters onto the currently selected
    ///    ZMText's independent pooled style and immediately restoring the shared font.material to a clean state!
    /// </summary>
    [InitializeOnLoad]
    public static class ZMTextEditorGuard
    {
        private static readonly int s_OutlineWidthId = Shader.PropertyToID("_OutlineWidth");
        private static readonly int s_OutlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int s_UnderlayColorId = Shader.PropertyToID("_UnderlayColor");
        private static readonly int s_UnderlayOffsetXId = Shader.PropertyToID("_UnderlayOffsetX");
        private static readonly int s_UnderlayOffsetYId = Shader.PropertyToID("_UnderlayOffsetY");
        private static readonly int s_UnderlaySoftnessId = Shader.PropertyToID("_UnderlaySoftness");

        static ZMTextEditorGuard()
        {
            EditorSceneManager.sceneSaving -= OnSceneSaving;
            EditorSceneManager.sceneSaving += OnSceneSaving;
            EditorSceneManager.sceneSaved -= OnSceneSaved;
            EditorSceneManager.sceneSaved += OnSceneSaved;
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;
        }

        private static void OnEditorUpdate()
        {
            if (Application.isPlaying) return;
            GameObject active = Selection.activeGameObject;
            if (active == null) return;

            ZMText zmText = active.GetComponent<ZMText>();
            if (zmText != null)
            {
                TryInterceptAccidentalDefaultMaterialEdit(zmText);
            }
        }

        /// <summary>
        /// If a user edits Outline or Underlay directly on <c>zmText.font.material</c> in the bottom MaterialEditor,
        /// transfers those exact parameters onto <paramref name="zmText"/> as an independent pooled style and restores
        /// <c>font.material</c> to clean immediately so no other text is ever polluted.
        /// </summary>
        public static bool TryInterceptAccidentalDefaultMaterialEdit(ZMText zmText)
        {
            if (Application.isPlaying || zmText == null || zmText.font == null) return false;
            Material defaultMat = zmText.font.material;
            if (defaultMat == null) return false;

            if (zmText.fontSharedMaterial != defaultMat) return false;

            bool hasOutline = defaultMat.IsKeywordEnabled("OUTLINE_ON")
                || (defaultMat.HasProperty(s_OutlineWidthId) && defaultMat.GetFloat(s_OutlineWidthId) > 0.001f);
            bool hasUnderlay = defaultMat.IsKeywordEnabled("UNDERLAY_ON");

            if (!hasOutline && !hasUnderlay) return false;

            Color capturedOutlineColor = defaultMat.HasProperty(s_OutlineColorId)
                ? defaultMat.GetColor(s_OutlineColorId)
                : Color.black;
            float capturedOutlineWidth = defaultMat.HasProperty(s_OutlineWidthId)
                ? Mathf.Clamp(defaultMat.GetFloat(s_OutlineWidthId), 0f, 0.5f)
                : 0.18f;
            if (hasOutline && capturedOutlineWidth < 0.005f)
            {
                capturedOutlineWidth = 0.18f;
            }

            Color capturedShadowColor = defaultMat.HasProperty(s_UnderlayColorId)
                ? defaultMat.GetColor(s_UnderlayColorId)
                : new Color(0f, 0f, 0f, 0.5f);
            float capturedOffsetX = defaultMat.HasProperty(s_UnderlayOffsetXId) ? defaultMat.GetFloat(s_UnderlayOffsetXId) : 0.5f;
            float capturedOffsetY = defaultMat.HasProperty(s_UnderlayOffsetYId) ? defaultMat.GetFloat(s_UnderlayOffsetYId) : -0.5f;
            float capturedSoftness = defaultMat.HasProperty(s_UnderlaySoftnessId) ? defaultMat.GetFloat(s_UnderlaySoftnessId) : 0.2f;

            ZMMaterialPool.ResetTmpFontDefaultMaterial(defaultMat);
            ShaderUtilities.UpdateShaderRatios(defaultMat);
            EditorUtility.SetDirty(defaultMat);

            Undo.RecordObject(zmText, "Transfer Outline/Shadow to ZMText Pooled Style");
            if (hasOutline)
            {
                zmText.SetOutline(true, capturedOutlineColor, capturedOutlineWidth);
            }
            if (hasUnderlay)
            {
                zmText.SetShadow(true, capturedShadowColor, new Vector2(capturedOffsetX, capturedOffsetY), capturedSoftness);
            }
            EditorUtility.SetDirty(zmText);

            Canvas.ForceUpdateCanvases();
            SceneView.RepaintAll();
            InternalEditorUtilityRepaintAll();

            Debug.Log(
                $"[ZMUIKit] 已自动拦截对字体默认共享材质 '{defaultMat.name}' 的直接修改，并无损转存为 '{zmText.name}' 的独立合批描边/阴影（其余文本零污染）。",
                zmText);
            return true;
        }

        private static void InternalEditorUtilityRepaintAll()
        {
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        private static void OnSceneSaving(Scene scene, string path)
        {
            if (!scene.IsValid()) return;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                ZMText[] texts = roots[r].GetComponentsInChildren<ZMText>(includeInactive: true);
                for (int i = 0; i < texts.Length; i++)
                {
                    texts[i].DetachPooledEffectForSerialization();
                }
            }
        }

        private static void OnSceneSaved(Scene scene)
        {
            if (!scene.IsValid()) return;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                ZMText[] texts = roots[r].GetComponentsInChildren<ZMText>(includeInactive: true);
                for (int i = 0; i < texts.Length; i++)
                {
                    texts[i].ReapplyPooledEffectAfterSerialization();
                }
            }
        }
    }

    /// <summary>
    /// Custom Inspector for <see cref="ZMText"/> preserving the full native <see cref="TextMeshProUGUI"/>
    /// Inspector on top, followed by Scheme A modular feature cards for hash-pooled independent Outline &amp;
    /// Shadow, Style Preset / Localization, and full-color Emoji / Arabic BiDi.
    /// </summary>
    [CustomEditor(typeof(ZMText), true)]
    [CanEditMultipleObjects]
    public class ZMTextEditor : TMP_EditorPanelUI
    {
        public static readonly string[] CardIds =
        {
            "ZMText.Outline",
            "ZMText.Shadow",
            "ZMText.StyleLoc",
            "ZMText.EmojiRtl",
            "ZMText.InlineButtons"
        };

        private SerializedProperty m_StylePreset;
        private SerializedProperty m_LocalizationKey;
        private SerializedProperty m_UseGlobalFontScale;
        private SerializedProperty m_EnableEmojiPreprocess;
        private SerializedProperty m_StripRegionFlags;
        private SerializedProperty m_EnableRtlPreprocess;
        private SerializedProperty m_ArabicRtlMode;
        private SerializedProperty m_EnableArabicRtl;
        private SerializedProperty m_EnableInlineButtons;
        private SerializedProperty m_OnInlineButtonClicked;

        private SerializedProperty m_UseOutline;
        private SerializedProperty m_OutlineMode;
        private SerializedProperty m_OutlineColor;
        private SerializedProperty m_OutlineWidth;
        private SerializedProperty m_UseShadow;
        private SerializedProperty m_ShadowColor;
        private SerializedProperty m_ShadowOffset;
        private SerializedProperty m_ShadowSoftness;

        protected override void OnEnable()
        {
            base.OnEnable();
            m_StylePreset = serializedObject.FindProperty("m_StylePreset");
            m_LocalizationKey = serializedObject.FindProperty("m_LocalizationKey");
            m_UseGlobalFontScale = serializedObject.FindProperty("m_UseGlobalFontScale");
            m_EnableEmojiPreprocess = serializedObject.FindProperty("m_EnableEmojiPreprocess");
            m_StripRegionFlags = serializedObject.FindProperty("m_StripRegionFlags");
            m_EnableRtlPreprocess = serializedObject.FindProperty("m_EnableRtlPreprocess");
            m_ArabicRtlMode = serializedObject.FindProperty("m_ArabicRtlMode");
            m_EnableArabicRtl = serializedObject.FindProperty("m_EnableArabicRtl");
            m_EnableInlineButtons = serializedObject.FindProperty("m_EnableInlineButtons");
            m_OnInlineButtonClicked = serializedObject.FindProperty("m_OnInlineButtonClicked");

            m_UseOutline = serializedObject.FindProperty("m_UseOutline");
            m_OutlineMode = serializedObject.FindProperty("m_OutlineMode");
            m_OutlineColor = serializedObject.FindProperty("m_OutlineColor");
            m_OutlineWidth = serializedObject.FindProperty("m_OutlineWidth");
            m_UseShadow = serializedObject.FindProperty("m_UseShadow");
            m_ShadowColor = serializedObject.FindProperty("m_ShadowColor");
            m_ShadowOffset = serializedObject.FindProperty("m_ShadowOffset");
            m_ShadowSoftness = serializedObject.FindProperty("m_ShadowSoftness");
        }

        public override void OnInspectorGUI()
        {
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] is ZMText zt)
                {
                    ZMTextEditorGuard.TryInterceptAccidentalDefaultMaterialEdit(zt);
                }
            }

            ZMEditorGUI.BeginNativeSection("Unity 原生 TextMeshProUGUI 属性");
            base.OnInspectorGUI();
            ZMEditorGUI.EndNativeSection();

            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 商业文本渲染与全球化扩展",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            bool effectChanged = false;

            // Card 1: Independent Outline (Hash-Pooled)
            EditorGUI.BeginChangeCheck();
            string outlinePill = BuildOutlinePill();
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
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
                        new GUIContent("描边颜色", "独立描边的颜色与透明度"));
                    EditorGUILayout.PropertyField(
                        m_OutlineWidth,
                        new GUIContent("描边宽度", "SDF 描边厚度（0 ~ 0.5）"));
                }
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 2: Independent Shadow (Hash-Pooled)
            Vector2 shadowOff = m_ShadowOffset.vector2Value;
            string shadowPill = $"偏移({shadowOff.x:0.#}, {shadowOff.y:0.#})";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "独立阴影 (自动合批池)",
                m_UseShadow,
                shadowPill,
                ZMEditorGUI.PillTone.Emerald,
                "未启用",
                ZMEditorGUI.AccentTone.Emerald))
            {
                using (new EditorGUI.DisabledScope(!m_UseShadow.boolValue && !m_UseShadow.hasMultipleDifferentValues))
                {
                    EditorGUILayout.PropertyField(
                        m_ShadowColor,
                        new GUIContent("阴影颜色", "独立阴影的颜色与透明度"));
                    EditorGUILayout.PropertyField(
                        m_ShadowOffset,
                        new GUIContent("阴影偏移", "阴影水平偏移 X 与垂直偏移 Y"));
                    EditorGUILayout.PropertyField(
                        m_ShadowSoftness,
                        new GUIContent("阴影柔和度", "阴影边缘羽化柔和程度（0 ~ 1）"));
                }
            }
            ZMEditorGUI.EndFeatureCard();

            if (EditorGUI.EndChangeCheck())
            {
                effectChanged = true;
            }

            // Card 3: Style Preset, Localization & Typewriter
            string styleLocPill = BuildStyleLocSummary(out ZMEditorGUI.PillTone styleLocTone, out ZMEditorGUI.AccentTone styleLocAccent);
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[2], target),
                "样式预设、多语言与打字机",
                styleLocPill,
                styleLocTone,
                styleLocAccent,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_StylePreset,
                    new GUIContent("文本样式预设", "引用 ZMTextStylePreset 资产，一键统一字号、颜色、字体与间距"));
                if (!m_StylePreset.hasMultipleDifferentValues && m_StylePreset.objectReferenceValue != null)
                {
                    if (ZMEditorGUI.DrawCompactButton("立即应用文本样式预设"))
                    {
                        var preset = m_StylePreset.objectReferenceValue as ZMTextStylePreset;
                        serializedObject.ApplyModifiedProperties();
                        for (int i = 0; i < targets.Length; i++)
                        {
                            if (targets[i] is ZMText zmText)
                            {
                                Undo.RecordObject(zmText, "Apply ZMText Style Preset");
                                zmText.ApplyStylePreset(preset);
                                EditorUtility.SetDirty(zmText);
                            }
                        }
                        serializedObject.Update();
                    }
                    GUILayout.Space(2f);
                }

                EditorGUILayout.PropertyField(
                    m_LocalizationKey,
                    new GUIContent("多语言词条 Key", "绑定多语言系统词条键名，切换语种时自动刷新文本与字体"));
                EditorGUILayout.PropertyField(
                    m_UseGlobalFontScale,
                    new GUIContent("跟随全局字号缩放", "是否响应多语言系统中的全局字号缩放系数"));

                ZMEditorGUI.DrawSubDivider();
                ZMEditorGUI.DrawCardTip("防呆保护已就绪：独立描边/阴影自动走材质池合批（同步中文 Fallback 子网格，不影响彩色 Emoji），零污染字体默认共享材质。");
                GUILayout.Space(4f);
                if (ZMEditorGUI.DrawCompactButton("重置被误改的字体默认共享材质"))
                {
                    ResetSelectedFontsDefaultMaterial();
                }
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 4: Localization & Rich Mixing (Default Collapsed)
            string emojiRtlPill = BuildEmojiRtlSummary(out ZMEditorGUI.PillTone emojiTone, out ZMEditorGUI.AccentTone emojiAccent);
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[3], target),
                "全球化与高级混排 (Localization & Rich Mixing)",
                emojiRtlPill,
                emojiTone,
                emojiAccent,
                defaultExpanded: false))
            {
                EditorGUILayout.PropertyField(
                    m_EnableEmojiPreprocess,
                    new GUIContent("彩色 Emoji 混排", "默认关闭（零开销）。开启后自动将 Unicode 表情转换为内置彩色图集 Sprite 标签渲染；纯 ASCII/中文输入仍走零 GC 码点快扫短路"));
                if (m_EnableEmojiPreprocess.hasMultipleDifferentValues || m_EnableEmojiPreprocess.boolValue)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(
                        m_StripRegionFlags,
                        new GUIContent("过滤地区旗帜 Emoji", "合规选项：自动过滤地区指示符旗帜 Emoji（U+1F1E6..U+1F1FF）"));
                    EditorGUI.indentLevel--;
                }

                ZMEditorGUI.DrawSubDivider();

                ZMRtlArabicGlobalPolicy globalRtlPolicy = ZMUIKitSettings.RtlArabicSupport;
                bool isGloballyDisabled = globalRtlPolicy == ZMRtlArabicGlobalPolicy.Disabled;
                ZMArabicRtlMode effectiveMode = ResolveSerializedArabicMode();
                bool isForceOn = !m_ArabicRtlMode.hasMultipleDifferentValues && effectiveMode == ZMArabicRtlMode.ForceOn;

                EditorGUI.BeginChangeCheck();
                EditorGUILayout.PropertyField(
                    m_ArabicRtlMode,
                    new GUIContent("阿语连字与双向混排", "三态策略：Auto（默认跟随全局策略）/ ForceOff（强制关闭）/ ForceOn（强制开启，忽略全局关闭）。即使开启，纯 LTR 文本仍命中零 GC 码点快扫短路"));
                if (EditorGUI.EndChangeCheck())
                {
                    m_EnableArabicRtl.boolValue = m_ArabicRtlMode.enumValueIndex == (int)ZMArabicRtlMode.ForceOn;
                }

                using (new EditorGUI.DisabledScope(isGloballyDisabled && !isForceOn))
                {
                    EditorGUILayout.PropertyField(
                        m_EnableRtlPreprocess,
                        new GUIContent("RTL 镜像 / 排版方向同步", "默认关闭。多语言处于从右到左语种且全局 RTL 策略开启时，自动同步右向左排版方向"));
                }

                if (isGloballyDisabled && !isForceOn)
                {
                    GUILayout.Space(2f);
                    ZMEditorGUI.DrawCardTip(
                        "全局 RTL & Arabic Support 当前为关闭（默认 O(1) 零开销短路）。如需阿语连字或 RTL 镜像，可在 Project Settings -> ZMUIKit 中开启全局策略，或将上方模式显式切为「强制开启 (ForceOn)」。",
                        ZMEditorGUI.AccentTone.Muted);
                    GUILayout.Space(3f);
                    if (ZMEditorGUI.DrawCompactButton("打开 Project Settings -> ZMUIKit"))
                    {
                        SettingsService.OpenProjectSettings("Project/ZMUIKit");
                    }
                }
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 5: Inline Interactive <zmbtn> Engine (header-integrated toggle)
            int activeInline = target is ZMText ztInline ? ztInline.ActiveInlineButtonCount : 0;
            string inlinePill = activeInline > 0 ? $"活跃 {activeInline} 颗 · 池化复用" : "支持 <zmbtn> 标签";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[4], target),
                "启用文本内嵌交互按钮 (<zmbtn>)",
                m_EnableInlineButtons,
                inlinePill,
                ZMEditorGUI.PillTone.Emerald,
                activeInline > 0 ? $"自动检测 {activeInline} 颗" : "自动检测",
                ZMEditorGUI.AccentTone.Emerald))
            {
                EditorGUILayout.PropertyField(
                    m_OnInlineButtonClicked,
                    new GUIContent("内嵌按钮点击回调 (id, button)"));
                if (ZMEditorGUI.DrawCompactButton("立即同步排版内嵌按钮"))
                {
                    serializedObject.ApplyModifiedProperties();
                    for (int i = 0; i < targets.Length; i++)
                    {
                        if (targets[i] is ZMText zt)
                        {
                            zt.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                            zt.SyncInlineButtonsImmediate();
                            EditorUtility.SetDirty(zt);
                        }
                    }
                    serializedObject.Update();
                }
                ZMEditorGUI.DrawCardTip(
                    "在聊天文本中书写 <zmbtn id=\"team:88\" emoji=\"🚀\" style=\"primary\">立即加入</zmbtn> 或 <zmbtn id=\"gift:01\" emoji=\"🎁\" mode=\"icon\"/>，自动跟随换行定位、0 Update 对象池复用。");
            }
            ZMEditorGUI.EndFeatureCard();

            serializedObject.ApplyModifiedProperties();

            if (effectChanged)
            {
                for (int i = 0; i < targets.Length; i++)
                {
                    if (targets[i] is ZMText zmText)
                    {
                        zmText.ApplyOutlineAndShadow();
                        EditorUtility.SetDirty(zmText);
                    }
                }
            }
        }

        private string BuildOutlinePill()
        {
            if (m_OutlineMode.hasMultipleDifferentValues || m_OutlineWidth.hasMultipleDifferentValues)
            {
                return "多选混合";
            }

            ZMTextOutlineMode mode = (ZMTextOutlineMode)m_OutlineMode.intValue;
            return ZMTextStylePresetEditor.FormatOutlinePill(mode, m_OutlineWidth.floatValue);
        }

        private string BuildStyleLocSummary(out ZMEditorGUI.PillTone pillTone, out ZMEditorGUI.AccentTone accent)
        {
            if (m_StylePreset.hasMultipleDifferentValues || m_LocalizationKey.hasMultipleDifferentValues)
            {
                pillTone = ZMEditorGUI.PillTone.Amber;
                accent = ZMEditorGUI.AccentTone.Amber;
                return "多选混合";
            }

            Object preset = m_StylePreset.objectReferenceValue;
            string locKey = m_LocalizationKey.stringValue;
            bool hasPreset = preset != null;
            bool hasKey = !string.IsNullOrEmpty(locKey);

            if (hasPreset && hasKey)
            {
                pillTone = ZMEditorGUI.PillTone.Blue;
                accent = ZMEditorGUI.AccentTone.Blue;
                return $"{preset.name} · 已绑 Key";
            }

            if (hasPreset)
            {
                pillTone = ZMEditorGUI.PillTone.Blue;
                accent = ZMEditorGUI.AccentTone.Blue;
                return preset.name;
            }

            if (hasKey)
            {
                pillTone = ZMEditorGUI.PillTone.Blue;
                accent = ZMEditorGUI.AccentTone.Blue;
                return locKey.Length <= 14 ? $"Key: {locKey}" : "已绑 Key";
            }

            if (m_UseGlobalFontScale.boolValue)
            {
                pillTone = ZMEditorGUI.PillTone.Blue;
                accent = ZMEditorGUI.AccentTone.Blue;
                return "全局缩放";
            }

            pillTone = ZMEditorGUI.PillTone.Muted;
            accent = ZMEditorGUI.AccentTone.Blue;
            return "默认样式";
        }

        private ZMArabicRtlMode ResolveSerializedArabicMode()
        {
            ZMArabicRtlMode mode = (ZMArabicRtlMode)m_ArabicRtlMode.enumValueIndex;
            if (mode == ZMArabicRtlMode.Auto && m_EnableArabicRtl.boolValue)
            {
                return ZMArabicRtlMode.ForceOn;
            }
            return mode;
        }

        private string BuildEmojiRtlSummary(out ZMEditorGUI.PillTone pillTone, out ZMEditorGUI.AccentTone accent)
        {
            if (m_EnableEmojiPreprocess.hasMultipleDifferentValues
                || m_ArabicRtlMode.hasMultipleDifferentValues
                || m_EnableRtlPreprocess.hasMultipleDifferentValues)
            {
                pillTone = ZMEditorGUI.PillTone.Amber;
                accent = ZMEditorGUI.AccentTone.Amber;
                return "多选混合";
            }

            bool emoji = m_EnableEmojiPreprocess.boolValue;
            bool rtl = m_EnableRtlPreprocess.boolValue;
            ZMArabicRtlMode arabicMode = ResolveSerializedArabicMode();
            ZMRtlArabicGlobalPolicy globalPolicy = ZMUIKitSettings.RtlArabicSupport;

            bool arabicForceOn = arabicMode == ZMArabicRtlMode.ForceOn;
            bool arabicAutoActive = arabicMode == ZMArabicRtlMode.Auto && globalPolicy != ZMRtlArabicGlobalPolicy.Disabled;

            if (emoji && arabicForceOn)
            {
                pillTone = ZMEditorGUI.PillTone.Emerald;
                accent = ZMEditorGUI.AccentTone.Emerald;
                return "Emoji ✓ · 阿语 ForceOn";
            }

            if (emoji && arabicAutoActive)
            {
                pillTone = ZMEditorGUI.PillTone.Emerald;
                accent = ZMEditorGUI.AccentTone.Emerald;
                return globalPolicy == ZMRtlArabicGlobalPolicy.AlwaysEnabled ? "Emoji ✓ · 阿语常开" : "Emoji ✓ · 阿语 Auto";
            }

            if (emoji)
            {
                pillTone = ZMEditorGUI.PillTone.Emerald;
                accent = ZMEditorGUI.AccentTone.Emerald;
                return rtl && globalPolicy != ZMRtlArabicGlobalPolicy.Disabled ? "Emoji ✓ · RTL" : "Emoji ✓";
            }

            if (arabicForceOn)
            {
                pillTone = ZMEditorGUI.PillTone.Emerald;
                accent = ZMEditorGUI.AccentTone.Emerald;
                return "阿语 ForceOn";
            }

            if (arabicAutoActive)
            {
                pillTone = ZMEditorGUI.PillTone.Blue;
                accent = ZMEditorGUI.AccentTone.Blue;
                return globalPolicy == ZMRtlArabicGlobalPolicy.AlwaysEnabled ? "阿语 Auto(常开)" : "阿语 Auto(按语种)";
            }

            if (rtl)
            {
                if (globalPolicy == ZMRtlArabicGlobalPolicy.Disabled)
                {
                    pillTone = ZMEditorGUI.PillTone.Amber;
                    accent = ZMEditorGUI.AccentTone.Amber;
                    return "RTL(全局未启)";
                }
                pillTone = ZMEditorGUI.PillTone.Blue;
                accent = ZMEditorGUI.AccentTone.Blue;
                return "RTL 镜像";
            }

            pillTone = ZMEditorGUI.PillTone.Muted;
            accent = ZMEditorGUI.AccentTone.Muted;
            return "默认关闭 · 0 开销";
        }

        private void ResetSelectedFontsDefaultMaterial()
        {
            int cleaned = 0;
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] is ZMText zmText && zmText.font != null && zmText.font.material != null)
                {
                    Material defaultMat = zmText.font.material;
                    Undo.RecordObject(defaultMat, "Reset Font Default Material");
                    ZMMaterialPool.ResetTmpFontDefaultMaterial(defaultMat);
                    ShaderUtilities.UpdateShaderRatios(defaultMat);
                    EditorUtility.SetDirty(defaultMat);
                    zmText.ApplyOutlineAndShadow();
                    cleaned++;
                }
            }

            if (cleaned > 0)
            {
                AssetDatabase.SaveAssets();
                Debug.Log($"[ZMUIKit] Cleaned default font material on {cleaned} ZMText target(s).");
            }
        }
    }
}
