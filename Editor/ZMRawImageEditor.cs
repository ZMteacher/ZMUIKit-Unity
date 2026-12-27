using UnityEditor;
using UnityEditor.UI;
using UnityEngine;
using ZM.UIKit.Components;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Custom Inspector for <see cref="ZMRawImage"/> preserving the native Unity RawImage Inspector
    /// (including native 4-direction Raycast Padding) while surfacing all ZMUIKit single-pass SDF,
    /// 2x2 spatial corner radii matrix, and continuous grayscale cards.
    /// </summary>
    [CustomEditor(typeof(ZMRawImage), true)]
    [CanEditMultipleObjects]
    public class ZMRawImageEditor : RawImageEditor
    {
        public static readonly string[] CardIds =
        {
            "ZMRawImage.Geometry",
            "ZMRawImage.Outline",
            "ZMRawImage.Grayscale"
        };

        private SerializedProperty m_ShapeMode;
        private SerializedProperty m_CornerRadii;
        private SerializedProperty m_OutlineWidth;
        private SerializedProperty m_OutlineColor;
        private SerializedProperty m_EdgeSoftness;
        private SerializedProperty m_GrayscaleWeight;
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

            Vector4 r = m_CornerRadii.vector4Value;
            m_UniformCorners = Mathf.Approximately(r.x, r.y)
                && Mathf.Approximately(r.x, r.z)
                && Mathf.Approximately(r.x, r.w);
        }

        public override void OnInspectorGUI()
        {
            ZMEditorGUI.BeginNativeSection("Unity 原生 RawImage 属性");
            base.OnInspectorGUI();
            ZMEditorGUI.EndNativeSection();

            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 单 Pass SDF 几何与特效",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            // Card 1: SDF Geometry & 2x2 Spatial Corner Matrix
            string geoPill = ZMImageEditor.BuildGeometrySummary(
                m_ShapeMode, m_CornerRadii, out ZMEditorGUI.PillTone geoTone, out ZMEditorGUI.AccentTone geoAccent);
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
            string outlinePill = ZMImageEditor.BuildOutlineSummary(
                m_OutlineWidth, out ZMEditorGUI.PillTone outlineTone, out ZMEditorGUI.AccentTone outlineAccent);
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

            // Card 3: Continuous Grayscale Filter
            bool hasGray = !m_GrayscaleWeight.hasMultipleDifferentValues && m_GrayscaleWeight.floatValue > 0.001f;
            string grayPill = m_GrayscaleWeight.hasMultipleDifferentValues
                ? "多选混合"
                : (hasGray ? $"置灰 {ZMEditorGUI.FormatNumber(m_GrayscaleWeight.floatValue)}" : "全彩原色");
            ZMEditorGUI.PillTone grayTone = m_GrayscaleWeight.hasMultipleDifferentValues
                ? ZMEditorGUI.PillTone.Amber
                : (hasGray ? ZMEditorGUI.PillTone.Blue : ZMEditorGUI.PillTone.Muted);
            ZMEditorGUI.AccentTone grayAccent = m_GrayscaleWeight.hasMultipleDifferentValues
                ? ZMEditorGUI.AccentTone.Amber
                : (hasGray ? ZMEditorGUI.AccentTone.Blue : ZMEditorGUI.AccentTone.Muted);

            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[2], target),
                "置灰滤镜",
                grayPill,
                grayTone,
                grayAccent,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_GrayscaleWeight,
                    new GUIContent("置灰程度", "连续置灰权重（0 = 原色，1 = 完全置灰），全程不打断合批"));
            }
            ZMEditorGUI.EndFeatureCard();

            if (serializedObject.ApplyModifiedProperties())
            {
                for (int i = 0; i < targets.Length; i++)
                {
                    if (targets[i] is ZMRawImage raw)
                    {
                        raw.SetVerticesDirty();
                        raw.SetMaterialDirty();
                    }
                }
            }
        }
    }
}
