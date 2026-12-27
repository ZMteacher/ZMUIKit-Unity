using UnityEditor;
using UnityEditor.UI;
using UnityEngine;
using ZM.UIKit.Components;
using ZM.UIKit.Core;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Custom Inspector for <see cref="ZMImage"/> preserving the complete native Unity Image Inspector
    /// (including native 4-direction Raycast Padding) while surfacing all ZMUIKit single-pass SDF,
    /// spatial 2x2 corner radii matrix, grayscale, mirror symmetry, and collapsed RTL localization cards.
    /// </summary>
    [CustomEditor(typeof(ZMImage), true)]
    [CanEditMultipleObjects]
    public class ZMImageEditor : ImageEditor
    {
        public static readonly string[] CardIds =
        {
            "ZMImage.Geometry",
            "ZMImage.Outline",
            "ZMImage.FilterMirror",
            "ZMImage.Localization"
        };

        private SerializedProperty m_ShapeMode;
        private SerializedProperty m_CornerRadii;
        private SerializedProperty m_OutlineWidth;
        private SerializedProperty m_OutlineColor;
        private SerializedProperty m_EdgeSoftness;
        private SerializedProperty m_GrayscaleWeight;
        private SerializedProperty m_MirrorMode;
        private SerializedProperty m_EnableRtlMirror;
        private bool m_UniformCorners = true;

        protected override void OnEnable()
        {
            base.OnEnable();
            m_ShapeMode = serializedObject.FindProperty("m_ShapeMode");
            m_CornerRadii = serializedObject.FindProperty("m_CornerRadii");
            m_OutlineWidth = serializedObject.FindProperty("m_OutlineWidth");
            m_OutlineColor = serializedObject.FindProperty("m_OutlineColor");
            m_EdgeSoftness = serializedObject.FindProperty("m_EdgeSoftness");
            m_GrayscaleWeight = serializedObject.FindProperty("m_GrayscaleWeight");
            m_MirrorMode = serializedObject.FindProperty("m_MirrorMode");
            m_EnableRtlMirror = serializedObject.FindProperty("m_EnableRtlMirror");

            SyncUniformFlag();
        }

        private void SyncUniformFlag()
        {
            if (m_CornerRadii == null) return;
            Vector4 r = m_CornerRadii.vector4Value;
            m_UniformCorners = Mathf.Approximately(r.x, r.y)
                && Mathf.Approximately(r.x, r.z)
                && Mathf.Approximately(r.x, r.w);
        }

        public override void OnInspectorGUI()
        {
            ZMEditorGUI.BeginNativeSection("Unity 原生 Image 属性");
            base.OnInspectorGUI();
            ZMEditorGUI.EndNativeSection();

            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 单 Pass SDF 几何与特效",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            // Card 1: SDF Geometry & 2x2 Spatial Corner Matrix
            string geoPill = BuildGeometrySummary(m_ShapeMode, m_CornerRadii, out ZMEditorGUI.PillTone geoTone, out ZMEditorGUI.AccentTone geoAccent);
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "SDF 几何形状与圆角",
                geoPill,
                geoTone,
                geoAccent,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_ShapeMode,
                    new GUIContent("SDF 形状模式", "零 Stencil Mask、单 Pass 4 顶点实现的圆角矩形或圆形裁切"));

                if (!m_ShapeMode.hasMultipleDifferentValues && m_ShapeMode.enumValueIndex == (int)ZMShapeMode.RoundedRect)
                {
                    ZMEditorGUI.DrawCornerMatrix(m_CornerRadii, ref m_UniformCorners);
                }

                if (m_ShapeMode.hasMultipleDifferentValues || m_ShapeMode.enumValueIndex != (int)ZMShapeMode.None)
                {
                    ZMEditorGUI.DrawSubDivider();
                    EditorGUILayout.PropertyField(
                        m_EdgeSoftness,
                        new GUIContent("边缘抗锯齿羽化", "SDF 边缘平滑过渡像素宽度，默认 1.0"));
                }
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 2: SDF Vector Outline
            string outlinePill = BuildOutlineSummary(m_OutlineWidth, out ZMEditorGUI.PillTone outlineTone, out ZMEditorGUI.AccentTone outlineAccent);
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "SDF 矢量描边",
                outlinePill,
                outlineTone,
                outlineAccent,
                defaultExpanded: m_OutlineWidth.hasMultipleDifferentValues || m_OutlineWidth.floatValue > 0.001f))
            {
                EditorGUILayout.PropertyField(
                    m_OutlineWidth,
                    new GUIContent("SDF 描边宽度 (px)", "内描边像素厚度，0 表示关闭描边"));
                if (m_OutlineWidth.hasMultipleDifferentValues || m_OutlineWidth.floatValue > 0.001f)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(
                        m_OutlineColor,
                        new GUIContent("SDF 描边颜色", "内描边颜色，通过顶点通道传递，不打断合批"));
                    EditorGUI.indentLevel--;
                }
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 3: Grayscale Filter & Mirror Symmetry
            string filterPill = BuildFilterMirrorSummary(out ZMEditorGUI.PillTone filterTone, out ZMEditorGUI.AccentTone filterAccent);
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[2], target),
                "置灰滤镜与镜像对称",
                filterPill,
                filterTone,
                filterAccent,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_GrayscaleWeight,
                    new GUIContent("置灰程度", "连续置灰权重（0 = 原色，1 = 完全置灰），全程不打断合批"));

                ZMEditorGUI.DrawSubDivider();

                EditorGUILayout.PropertyField(
                    m_MirrorMode,
                    new GUIContent("镜像翻转模式", "通过顶点对称生成完整贴图，最高可节省 50%~75% 纹理内存"));
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 4: Localization & Rich Mixing (Default Collapsed)
            string rtlPill = BuildRtlLocalizationSummary(out ZMEditorGUI.PillTone rtlTone, out ZMEditorGUI.AccentTone rtlAccent);
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[3], target),
                "全球化与高级混排 (Localization & Rich Mixing)",
                rtlPill,
                rtlTone,
                rtlAccent,
                defaultExpanded: false))
            {
                bool isGloballyDisabled = ZMUIKitSettings.RtlArabicSupport == ZMRtlArabicGlobalPolicy.Disabled;

                EditorGUILayout.PropertyField(
                    m_EnableRtlMirror,
                    new GUIContent("RTL 镜像", "默认关闭（普通图片绝不镜像）。仅方向性箭头或图标按需开启，在全局 RTL 激活时自动水平翻转"));

                if (isGloballyDisabled)
                {
                    GUILayout.Space(2f);
                    ZMEditorGUI.DrawCardTip(
                        "全局 RTL & Arabic Support 当前为关闭（默认 O(1) 零开销短路）。勾选 RTL 镜像后，仅当在 Project Settings -> ZMUIKit 中开启全局 RTL 策略时生效。",
                        ZMEditorGUI.AccentTone.Muted);
                    GUILayout.Space(3f);
                    if (ZMEditorGUI.DrawCompactButton("打开 Project Settings -> ZMUIKit"))
                    {
                        SettingsService.OpenProjectSettings("Project/ZMUIKit");
                    }
                }
            }
            ZMEditorGUI.EndFeatureCard();

            if (serializedObject.ApplyModifiedProperties())
            {
                for (int i = 0; i < targets.Length; i++)
                {
                    if (targets[i] is ZMImage img)
                    {
                        img.SetVerticesDirty();
                        img.SetMaterialDirty();
                    }
                }
            }
        }

        internal static void DrawCornerRadiiFields(SerializedProperty cornerRadiiProp, ref bool uniformCorners)
        {
            ZMEditorGUI.DrawCornerMatrix(cornerRadiiProp, ref uniformCorners);
        }

        internal static string BuildGeometrySummary(
            SerializedProperty shapeMode,
            SerializedProperty cornerRadii,
            out ZMEditorGUI.PillTone pillTone,
            out ZMEditorGUI.AccentTone accent)
        {
            if (shapeMode.hasMultipleDifferentValues)
            {
                pillTone = ZMEditorGUI.PillTone.Amber;
                accent = ZMEditorGUI.AccentTone.Amber;
                return "多选混合";
            }

            ZMShapeMode mode = (ZMShapeMode)shapeMode.enumValueIndex;
            if (mode == ZMShapeMode.None)
            {
                pillTone = ZMEditorGUI.PillTone.Muted;
                accent = ZMEditorGUI.AccentTone.Blue;
                return "默认矩形";
            }

            if (mode == ZMShapeMode.Circle)
            {
                pillTone = ZMEditorGUI.PillTone.Emerald;
                accent = ZMEditorGUI.AccentTone.Emerald;
                return "正圆 / 椭圆";
            }

            // RoundedRect
            pillTone = ZMEditorGUI.PillTone.Emerald;
            accent = ZMEditorGUI.AccentTone.Emerald;
            if (cornerRadii.hasMultipleDifferentValues)
            {
                return "多选圆角";
            }

            Vector4 r = cornerRadii.vector4Value;
            bool isUniform = Mathf.Approximately(r.x, r.y)
                && Mathf.Approximately(r.x, r.z)
                && Mathf.Approximately(r.x, r.w);
            if (isUniform)
            {
                return $"统一 {ZMEditorGUI.FormatNumber(r.x)}px";
            }

            return $"{ZMEditorGUI.FormatNumber(r.x)} / {ZMEditorGUI.FormatNumber(r.y)} / {ZMEditorGUI.FormatNumber(r.z)} / {ZMEditorGUI.FormatNumber(r.w)} px";
        }

        internal static string BuildOutlineSummary(
            SerializedProperty outlineWidth,
            out ZMEditorGUI.PillTone pillTone,
            out ZMEditorGUI.AccentTone accent)
        {
            if (outlineWidth.hasMultipleDifferentValues)
            {
                pillTone = ZMEditorGUI.PillTone.Amber;
                accent = ZMEditorGUI.AccentTone.Amber;
                return "多选混合";
            }

            float w = outlineWidth.floatValue;
            if (w > 0.001f)
            {
                pillTone = ZMEditorGUI.PillTone.Blue;
                accent = ZMEditorGUI.AccentTone.Blue;
                return $"描边 {ZMEditorGUI.FormatNumber(w)}px";
            }

            pillTone = ZMEditorGUI.PillTone.Muted;
            accent = ZMEditorGUI.AccentTone.Muted;
            return "无描边";
        }

        private string BuildFilterMirrorSummary(out ZMEditorGUI.PillTone pillTone, out ZMEditorGUI.AccentTone accent)
        {
            if (m_GrayscaleWeight.hasMultipleDifferentValues || m_MirrorMode.hasMultipleDifferentValues)
            {
                pillTone = ZMEditorGUI.PillTone.Amber;
                accent = ZMEditorGUI.AccentTone.Amber;
                return "多选混合";
            }

            float gray = m_GrayscaleWeight.floatValue;
            ZMMirrorMode mirror = (ZMMirrorMode)m_MirrorMode.enumValueIndex;
            bool hasGray = gray > 0.001f;
            bool hasMirror = mirror != ZMMirrorMode.None;

            string mirrorText = mirror switch
            {
                ZMMirrorMode.Horizontal => "水平镜像",
                ZMMirrorMode.Vertical => "垂直镜像",
                ZMMirrorMode.Quad => "四象限镜像",
                _ => string.Empty
            };

            if (hasGray && hasMirror)
            {
                pillTone = ZMEditorGUI.PillTone.Emerald;
                accent = ZMEditorGUI.AccentTone.Emerald;
                return $"置灰 {ZMEditorGUI.FormatNumber(gray)} · {mirrorText}";
            }

            if (hasGray)
            {
                pillTone = ZMEditorGUI.PillTone.Blue;
                accent = ZMEditorGUI.AccentTone.Blue;
                return $"置灰 {ZMEditorGUI.FormatNumber(gray)}";
            }

            if (hasMirror)
            {
                pillTone = ZMEditorGUI.PillTone.Blue;
                accent = ZMEditorGUI.AccentTone.Blue;
                return mirrorText;
            }

            pillTone = ZMEditorGUI.PillTone.Muted;
            accent = ZMEditorGUI.AccentTone.Muted;
            return "全彩 · 无翻转";
        }

        private string BuildRtlLocalizationSummary(out ZMEditorGUI.PillTone pillTone, out ZMEditorGUI.AccentTone accent)
        {
            if (m_EnableRtlMirror.hasMultipleDifferentValues)
            {
                pillTone = ZMEditorGUI.PillTone.Amber;
                accent = ZMEditorGUI.AccentTone.Amber;
                return "多选混合";
            }

            if (!m_EnableRtlMirror.boolValue)
            {
                pillTone = ZMEditorGUI.PillTone.Muted;
                accent = ZMEditorGUI.AccentTone.Muted;
                return "默认关闭 · 0 开销";
            }

            if (ZMUIKitSettings.RtlArabicSupport == ZMRtlArabicGlobalPolicy.Disabled)
            {
                pillTone = ZMEditorGUI.PillTone.Amber;
                accent = ZMEditorGUI.AccentTone.Amber;
                return "RTL 镜像(全局未启)";
            }

            pillTone = ZMEditorGUI.PillTone.Emerald;
            accent = ZMEditorGUI.AccentTone.Emerald;
            return "RTL 镜像 ✓";
        }
    }
}
