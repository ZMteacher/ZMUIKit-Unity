using UnityEditor;
using UnityEditor.UI;
using UnityEngine;
using ZM.UIKit.Components;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A Inspector for <see cref="ZMPolygonImage"/> placing Unity's native Graphic controls on top,
    /// followed by ZMUIKit modular Chinese cards for radar dimensions, radial gradient fill &amp; vector outline,
    /// and single-DrawCall spider-web background grid.
    /// </summary>
    [CustomEditor(typeof(ZMPolygonImage), true)]
    [CanEditMultipleObjects]
    public class ZMPolygonImageEditor : GraphicEditor
    {
        public static readonly string[] CardIds =
        {
            "ZMPolygonImage.Dimensions",
            "ZMPolygonImage.FillOutline",
            "ZMPolygonImage.WebGrid"
        };

        private SerializedProperty m_Sides;
        private SerializedProperty m_StartAngleDegrees;
        private SerializedProperty m_Values;
        private SerializedProperty m_CenterColor;
        private SerializedProperty m_OuterColor;
        private SerializedProperty m_DrawOutline;
        private SerializedProperty m_OutlineWidth;
        private SerializedProperty m_OutlineColor;
        private SerializedProperty m_DrawWebGrid;
        private SerializedProperty m_WebRings;
        private SerializedProperty m_DrawAxisSpokes;
        private SerializedProperty m_WebLineWidth;
        private SerializedProperty m_WebLineColor;
        private SerializedProperty m_DefaultAnimationDuration;

        protected override void OnEnable()
        {
            base.OnEnable();
            m_Sides = serializedObject.FindProperty("m_Sides");
            m_StartAngleDegrees = serializedObject.FindProperty("m_StartAngleDegrees");
            m_Values = serializedObject.FindProperty("m_Values");
            m_CenterColor = serializedObject.FindProperty("m_CenterColor");
            m_OuterColor = serializedObject.FindProperty("m_OuterColor");
            m_DrawOutline = serializedObject.FindProperty("m_DrawOutline");
            m_OutlineWidth = serializedObject.FindProperty("m_OutlineWidth");
            m_OutlineColor = serializedObject.FindProperty("m_OutlineColor");
            m_DrawWebGrid = serializedObject.FindProperty("m_DrawWebGrid");
            m_WebRings = serializedObject.FindProperty("m_WebRings");
            m_DrawAxisSpokes = serializedObject.FindProperty("m_DrawAxisSpokes");
            m_WebLineWidth = serializedObject.FindProperty("m_WebLineWidth");
            m_WebLineColor = serializedObject.FindProperty("m_WebLineColor");
            m_DefaultAnimationDuration = serializedObject.FindProperty("m_DefaultAnimationDuration");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ZMEditorGUI.BeginNativeSection("Unity 原生 MaskableGraphic 属性");
            AppearanceControlsGUI();
            RaycastControlsGUI();
            MaskableControlsGUI();
            ZMEditorGUI.EndNativeSection();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 1-DrawCall 多维属性雷达图",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            bool dirty = false;
            EditorGUI.BeginChangeCheck();

            // Card 1: Dimensions & Values
            string dimPill = $"{m_Sides.intValue} 维雷达 · 0 贴图 1 DrawCall";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "维度配置与归一化属性值",
                dimPill,
                ZMEditorGUI.PillTone.Blue,
                ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_Sides, new GUIContent("雷达维度数 (3~12)", "默认 6 维能力雷达图，纯顶点生成零贴图"));
                EditorGUILayout.PropertyField(m_StartAngleDegrees, new GUIContent("起始角度 (度)", "90° 表示第 0 维垂直指向正上方"));
                EditorGUILayout.PropertyField(m_DefaultAnimationDuration, new GUIContent("属性形变动画时长 (秒)", "调用 SetValues 时的平滑过渡时长（走 ZMUITickManager）"));
                ZMEditorGUI.DrawSubDivider();

                int targetLen = Mathf.Clamp(m_Sides.intValue, ZMPolygonImage.MinSides, ZMPolygonImage.MaxSides);
                if (!m_Values.hasMultipleDifferentValues && m_Values.arraySize != targetLen)
                {
                    m_Values.arraySize = targetLen;
                }
                for (int i = 0; i < m_Values.arraySize; i++)
                {
                    SerializedProperty elem = m_Values.GetArrayElementAtIndex(i);
                    EditorGUILayout.Slider(elem, 0f, 1f, new GUIContent($"维度 {i + 1} 权重"));
                }
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 2: Radial Gradient Fill & Outline
            string fillPill = m_DrawOutline.boolValue
                ? $"径向渐变 · 描边 {ZMEditorGUI.FormatNumber(m_OutlineWidth.floatValue)}px"
                : "仅径向渐变填充";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "径向渐变填充与外轮廓描边",
                fillPill,
                ZMEditorGUI.PillTone.Emerald,
                ZMEditorGUI.AccentTone.Emerald,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_CenterColor, new GUIContent("中心顶点颜色", "多边形中心点颜色（低透明更显通透）"));
                EditorGUILayout.PropertyField(m_OuterColor, new GUIContent("外缘顶点颜色", "各维度外圈顶点颜色，与中心形成径向渐变"));
                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(m_DrawOutline, new GUIContent("绘制矢量外轮廓描边", "与填充面合入同一 VertexHelper 网格，不增加 DrawCall"));
                if (m_DrawOutline.boolValue || m_DrawOutline.hasMultipleDifferentValues)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(m_OutlineWidth, new GUIContent("轮廓线宽 (px)"));
                    EditorGUILayout.PropertyField(m_OutlineColor, new GUIContent("轮廓颜色"));
                    EditorGUI.indentLevel--;
                }
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 3: Spider-Web Background Grid (header-integrated toggle)
            string webPill = $"{m_WebRings.intValue} 层刻度{(m_DrawAxisSpokes.boolValue ? " · 辐射轴线" : "")}";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[2], target),
                "底层蛛网刻度网格",
                m_DrawWebGrid,
                webPill,
                ZMEditorGUI.PillTone.Emerald,
                "未启用",
                ZMEditorGUI.AccentTone.Emerald))
            {
                using (new EditorGUI.DisabledScope(!m_DrawWebGrid.boolValue && !m_DrawWebGrid.hasMultipleDifferentValues))
                {
                    EditorGUILayout.PropertyField(m_WebRings, new GUIContent("同心刻度层数 (1~8)", "例如 3 层表示 33% / 66% / 100% 刻度环"));
                    EditorGUILayout.PropertyField(m_DrawAxisSpokes, new GUIContent("绘制轴向辐射线", "从中心向各维度顶点发射刻度轴线"));
                    EditorGUILayout.PropertyField(m_WebLineWidth, new GUIContent("网格线宽 (px)"));
                    EditorGUILayout.PropertyField(m_WebLineColor, new GUIContent("网格线颜色"));
                }
                ZMEditorGUI.DrawCardTip("底网 + 渐变填充面 + 轮廓线全部合并进单个 VertexHelper（0 贴图、0 GC、严格 1 DrawCall）。");
            }
            ZMEditorGUI.EndFeatureCard();

            if (EditorGUI.EndChangeCheck())
            {
                dirty = true;
            }

            serializedObject.ApplyModifiedProperties();

            if (dirty)
            {
                for (int i = 0; i < targets.Length; i++)
                {
                    if (targets[i] is ZMPolygonImage poly)
                    {
                        poly.SetVerticesDirty();
                        EditorUtility.SetDirty(poly);
                    }
                }
            }
        }
    }
}
