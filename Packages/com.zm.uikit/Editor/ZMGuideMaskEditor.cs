using UnityEditor;
using UnityEngine;
using ZM.UIKit.Components;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A Inspector for <see cref="ZMGuideMask"/> presenting modular cards for
    /// single-pass SDF spotlight cutout geometry and raycast pass-through filtering.
    /// </summary>
    [CustomEditor(typeof(ZMGuideMask), true)]
    [CanEditMultipleObjects]
    public class ZMGuideMaskEditor : UnityEditor.Editor
    {
        public static readonly string[] CardIds =
        {
            "ZMGuideMask.Geometry",
            "ZMGuideMask.Raycast"
        };

        private SerializedProperty m_Color;
        private SerializedProperty m_RaycastTarget;
        private SerializedProperty m_Maskable;
        private SerializedProperty m_Shape;
        private SerializedProperty m_HoleCenter;
        private SerializedProperty m_HoleSize;
        private SerializedProperty m_CornerRadius;
        private SerializedProperty m_Feather;
        private SerializedProperty m_FullBleedToRootCanvas;
        private SerializedProperty m_TrackTarget;
        private SerializedProperty m_BlockInputWhileAnimating;

        private void OnEnable()
        {
            m_Color = serializedObject.FindProperty("m_Color");
            m_RaycastTarget = serializedObject.FindProperty("m_RaycastTarget");
            m_Maskable = serializedObject.FindProperty("m_Maskable");
            m_Shape = serializedObject.FindProperty("m_Shape");
            m_HoleCenter = serializedObject.FindProperty("m_HoleCenter");
            m_HoleSize = serializedObject.FindProperty("m_HoleSize");
            m_CornerRadius = serializedObject.FindProperty("m_CornerRadius");
            m_Feather = serializedObject.FindProperty("m_Feather");
            m_FullBleedToRootCanvas = serializedObject.FindProperty("m_FullBleedToRootCanvas");
            m_TrackTarget = serializedObject.FindProperty("m_TrackTarget");
            m_BlockInputWhileAnimating = serializedObject.FindProperty("m_BlockInputWhileAnimating");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 单 Pass SDF 新手引导遮罩",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            EditorGUI.BeginChangeCheck();

            // Card 1: Spotlight Cutout Geometry
            ZMGuideShape shape = (ZMGuideShape)m_Shape.enumValueIndex;
            Vector2 size = m_HoleSize.vector2Value;
            string geoPill = m_Shape.hasMultipleDifferentValues
                ? "多选混合"
                : $"{(shape == ZMGuideShape.RoundedRect ? "圆角矩形" : "圆形")} · {size.x:0}×{size.y:0}";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "聚光灯挖洞几何参数",
                geoPill,
                ZMEditorGUI.PillTone.Emerald,
                ZMEditorGUI.AccentTone.Emerald,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_Color,
                    new GUIContent("遮罩背景颜色", "全屏半透明暗色遮罩底色与透明度"));
                EditorGUILayout.PropertyField(
                    m_Shape,
                    new GUIContent("挖洞形状", "选择圆角矩形或圆形 / 椭圆高亮挖洞区域"));
                EditorGUILayout.PropertyField(
                    m_HoleCenter,
                    new GUIContent("挖洞局部中心坐标", "高亮挖洞相对于当前遮罩 RectTransform 的局部中心坐标"));
                EditorGUILayout.PropertyField(
                    m_HoleSize,
                    new GUIContent("挖洞尺寸 (宽 × 高)", "高亮挖洞区域的像素宽度与高度"));
                if (!m_Shape.hasMultipleDifferentValues && shape == ZMGuideShape.RoundedRect)
                {
                    EditorGUILayout.PropertyField(
                        m_CornerRadius,
                        new GUIContent("圆角半径 (px)", "圆角矩形挖洞的四角圆角半径"));
                }
                EditorGUILayout.PropertyField(
                    m_Feather,
                    new GUIContent("边缘羽化柔和度 (px)", "挖洞边缘抗锯齿柔和羽化的像素宽度"));
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 2: Raycast Filtering, Safe Area Full-Bleed & Target Tracking
            bool raycastOn = m_RaycastTarget.boolValue;
            string rcPill = m_RaycastTarget.hasMultipleDifferentValues
                ? "多选混合"
                : (raycastOn ? "仅挖洞放行" : "未拦截点击");
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "射线穿透与异形屏适配",
                rcPill,
                raycastOn ? ZMEditorGUI.PillTone.Blue : ZMEditorGUI.PillTone.Muted,
                raycastOn ? ZMEditorGUI.AccentTone.Blue : ZMEditorGUI.AccentTone.Muted,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_RaycastTarget,
                    new GUIContent("仅挖洞区放行点击", "开启射线拦截后，挖洞内部精准放行点击到底层按钮，遮罩外部点击全部拦截"));
                EditorGUILayout.PropertyField(
                    m_BlockInputWhileAnimating,
                    new GUIContent("动画过渡期全屏锁输入", "开启后，聚光灯缩圈或飞移过渡期间拦截全屏点击，防止误触底层按钮"));
                EditorGUILayout.PropertyField(
                    m_FullBleedToRootCanvas,
                    new GUIContent("全屏防漏边 (铺满根 Canvas)", "开启后即使误放在 ZMSafeArea 子容器内，也会自动反向撑满物理全屏，杜绝刘海与超宽屏漏边"));
                EditorGUILayout.PropertyField(
                    m_TrackTarget,
                    new GUIContent("动态跟随目标位置", "开启后在 180° 横屏翻转、安全区变更或布局重排时自动跟随聚焦目标更新挖洞"));
                EditorGUILayout.PropertyField(
                    m_Maskable,
                    new GUIContent("允许受父级遮罩裁切", "是否响应父级 Mask / RectMask2D 的区域裁切"));

                ZMEditorGUI.DrawCardTip(
                    "4 顶点单 Pass SDF 聚光灯挖洞：基于 _MaskRect 局部坐标与射线 100% 同源对齐；运行时调用 FocusOn(target, padding) 平滑聚焦，气泡可用 ZMGuideMask.ClampRectToSafeArea 防裁切。");
            }
            ZMEditorGUI.EndFeatureCard();

            bool changed = EditorGUI.EndChangeCheck();
            serializedObject.ApplyModifiedProperties();

            if (changed)
            {
                for (int i = 0; i < targets.Length; i++)
                {
                    if (targets[i] is ZMGuideMask mask)
                    {
                        mask.ApplyFullBleedIfNeeded();
                        mask.SetHoleImmediate(mask.HoleCenter, mask.HoleSize, mask.CornerRadius, mask.Shape);
                        mask.SetAllDirty();
                        EditorUtility.SetDirty(mask);
                    }
                }
            }
        }
    }
}
