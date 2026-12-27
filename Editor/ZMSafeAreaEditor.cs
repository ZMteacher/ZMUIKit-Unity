using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using ZM.UIKit.Components;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A Inspector for <see cref="ZMSafeArea"/> displaying modular cards for mobile
    /// notch/cutout safe-area edges and ultrawide PC max aspect-ratio centering.
    /// </summary>
    [CustomEditor(typeof(ZMSafeArea), true)]
    [CanEditMultipleObjects]
    public class ZMSafeAreaEditor : UnityEditor.Editor
    {
        public static readonly string[] CardIds =
        {
            "ZMSafeArea.Edges",
            "ZMSafeArea.Ultrawide"
        };

        private SerializedProperty m_ConformLeft;
        private SerializedProperty m_ConformRight;
        private SerializedProperty m_ConformTop;
        private SerializedProperty m_ConformBottom;
        private SerializedProperty m_SkipIfParentAdapted;
        private SerializedProperty m_MaxAspectRatio;

        private void OnEnable()
        {
            m_ConformLeft = serializedObject.FindProperty("m_ConformLeft");
            m_ConformRight = serializedObject.FindProperty("m_ConformRight");
            m_ConformTop = serializedObject.FindProperty("m_ConformTop");
            m_ConformBottom = serializedObject.FindProperty("m_ConformBottom");
            m_SkipIfParentAdapted = serializedObject.FindProperty("m_SkipIfParentAdapted");
            m_MaxAspectRatio = serializedObject.FindProperty("m_MaxAspectRatio");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 安全区与超宽屏适配",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            EditorGUI.BeginChangeCheck();

            // Card 1: Mobile Safe Area Edges
            string edgesPill = BuildEdgesSummary(out ZMEditorGUI.PillTone edgesTone, out ZMEditorGUI.AccentTone edgesAccent);
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "移动端安全区裁切适配",
                edgesPill,
                edgesTone,
                edgesAccent,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_ConformTop,
                    new GUIContent("适配顶部安全区 (刘海/灵动岛)", "竖屏时避开顶部状态栏、刘海屏与灵动岛区域"));
                EditorGUILayout.PropertyField(
                    m_ConformBottom,
                    new GUIContent("适配底部安全区 (底部横条)", "避开底部 Home 指示横条与圆角区域"));
                EditorGUILayout.PropertyField(
                    m_ConformLeft,
                    new GUIContent("适配左侧安全区", "横屏时避开左侧刘海、摄像头挖孔或圆角区域"));
                EditorGUILayout.PropertyField(
                    m_ConformRight,
                    new GUIContent("适配右侧安全区", "横屏时避开右侧刘海、摄像头挖孔或圆角区域"));
                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(
                    m_SkipIfParentAdapted,
                    new GUIContent("防父级重复缩进 (自动跳过已适配父级)", "若父级节点已挂有生效的 ZMSafeArea 或 ZMUI SafeAreaAdapter，将自动跳过二次刘海缩进，保持全铺对齐"));
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 2: Ultrawide PC Max Aspect Ratio
            float ratio = m_MaxAspectRatio.floatValue;
            bool hasRatio = !m_MaxAspectRatio.hasMultipleDifferentValues && ratio > 0.001f;
            string ratioPill = m_MaxAspectRatio.hasMultipleDifferentValues
                ? "多选混合"
                : (hasRatio ? $"最大 {ratio:0.##}:1" : "不限制");
            ZMEditorGUI.PillTone ratioTone = m_MaxAspectRatio.hasMultipleDifferentValues
                ? ZMEditorGUI.PillTone.Amber
                : (hasRatio ? ZMEditorGUI.PillTone.Blue : ZMEditorGUI.PillTone.Muted);
            ZMEditorGUI.AccentTone ratioAccent = hasRatio ? ZMEditorGUI.AccentTone.Blue : ZMEditorGUI.AccentTone.Muted;

            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "超宽屏 PC 居中约束",
                ratioPill,
                ratioTone,
                ratioAccent,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_MaxAspectRatio,
                    new GUIContent("最大宽高比约束", "大于 0 时（如 2.15 或 1.778）限制横向 HUD 最大宽高比并居中显示；0 表示不限制"));

                ZMEditorGUI.DrawSubDivider();

                if (ZMEditorGUI.DrawCompactButton("立即刷新安全区适配"))
                {
                    RefreshTargets();
                }

                ZMEditorGUI.DrawCardTip("纯事件驱动（OnRectTransformDimensionsChange），零常驻 Update 开销，自动响应横竖屏旋转与折叠屏展开。");
            }
            ZMEditorGUI.EndFeatureCard();

            bool changed = EditorGUI.EndChangeCheck();
            serializedObject.ApplyModifiedProperties();

            if (changed)
            {
                RefreshTargets();
            }
        }

        private string BuildEdgesSummary(out ZMEditorGUI.PillTone pillTone, out ZMEditorGUI.AccentTone accent)
        {
            if (m_ConformTop.hasMultipleDifferentValues || m_ConformBottom.hasMultipleDifferentValues
                || m_ConformLeft.hasMultipleDifferentValues || m_ConformRight.hasMultipleDifferentValues)
            {
                pillTone = ZMEditorGUI.PillTone.Amber;
                accent = ZMEditorGUI.AccentTone.Amber;
                return "多选混合";
            }

            bool t = m_ConformTop.boolValue;
            bool b = m_ConformBottom.boolValue;
            bool l = m_ConformLeft.boolValue;
            bool r = m_ConformRight.boolValue;

            if (t && b && l && r)
            {
                pillTone = ZMEditorGUI.PillTone.Emerald;
                accent = ZMEditorGUI.AccentTone.Emerald;
                return "四向全适配";
            }

            var parts = new List<string>(4);
            if (t) parts.Add("上");
            if (b) parts.Add("下");
            if (l) parts.Add("左");
            if (r) parts.Add("右");

            if (parts.Count == 0)
            {
                pillTone = ZMEditorGUI.PillTone.Muted;
                accent = ZMEditorGUI.AccentTone.Muted;
                return "未启用";
            }

            pillTone = ZMEditorGUI.PillTone.Emerald;
            accent = ZMEditorGUI.AccentTone.Emerald;
            return string.Join("/", parts);
        }

        private void RefreshTargets()
        {
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] is ZMSafeArea safeArea)
                {
                    Undo.RecordObject(safeArea.transform, "Refresh ZMSafeArea");
                    safeArea.ApplySafeArea(force: true);
                    EditorUtility.SetDirty(safeArea);
                }
            }
        }
    }
}
