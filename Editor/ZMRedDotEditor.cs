using UnityEditor;
using UnityEngine;
using ZM.UIKit.Components;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A Inspector for <see cref="ZMRedDot"/> presenting modular cards for
    /// 0-GC prefix-tree red-dot path binding, display mode, and live count monitoring.
    /// </summary>
    [CustomEditor(typeof(ZMRedDot), true)]
    [CanEditMultipleObjects]
    public class ZMRedDotEditor : UnityEditor.Editor
    {
        public static readonly string[] CardIds = { "ZMRedDot.Binding" };

        private SerializedProperty m_RedDotPath;
        private SerializedProperty m_DisplayMode;
        private SerializedProperty m_MaxDisplayCount;
        private SerializedProperty m_VisualRoot;
        private SerializedProperty m_CountText;

        private void OnEnable()
        {
            m_RedDotPath = serializedObject.FindProperty("m_RedDotPath");
            m_DisplayMode = serializedObject.FindProperty("m_DisplayMode");
            m_MaxDisplayCount = serializedObject.FindProperty("m_MaxDisplayCount");
            m_VisualRoot = serializedObject.FindProperty("m_VisualRoot");
            m_CountText = serializedObject.FindProperty("m_CountText");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner("✦ ZMUIKit 0-GC 红点前缀树系统");

            string pill = BuildDisplaySummary(out ZMEditorGUI.PillTone pillTone, out ZMEditorGUI.AccentTone accent);
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "红点前缀树绑定设置",
                pill,
                pillTone,
                accent,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_RedDotPath,
                    new GUIContent("红点前缀树路径", "以斜杠分隔的红点层级路径（如 Main/Bag/Equip），子节点变化自动向上冒泡汇总"));
                EditorGUILayout.PropertyField(
                    m_DisplayMode,
                    new GUIContent("红点展示模式", "选择纯红点、0-GC 数字角标或 NEW 徽标"));
                if (m_DisplayMode.hasMultipleDifferentValues || m_DisplayMode.enumValueIndex == (int)ZMRedDotDisplayMode.Number)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(
                        m_MaxDisplayCount,
                        new GUIContent("最大显示上限 (99+)", "数字角标上限，超出该数值自动显示为 N+（默认 99+）"));
                    EditorGUI.indentLevel--;
                }

                ZMEditorGUI.DrawSubDivider();

                EditorGUILayout.PropertyField(
                    m_VisualRoot,
                    new GUIContent("红点视觉根节点", "红点数为 0 时自动隐藏、大于 0 时自动显示的视觉父物体"));
                EditorGUILayout.PropertyField(
                    m_CountText,
                    new GUIContent("数字角标文本", "用于 0-GC 显示红点数量或 NEW 文案的 ZMText 组件"));

                if (target is ZMRedDot redDot && !string.IsNullOrEmpty(redDot.RedDotPath))
                {
                    int liveCount = ZMUIKitServices.RedDots.GetCount(redDot.RedDotPath);
                    ZMEditorGUI.DrawCardTip(
                        $"红点路径：\"{redDot.RedDotPath}\" ｜ 实时树节点计数：{liveCount}（0-GC 前缀树自动冒泡）",
                        liveCount > 0 ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Blue);
                }
            }
            ZMEditorGUI.EndFeatureCard();

            serializedObject.ApplyModifiedProperties();
        }

        private string BuildDisplaySummary(out ZMEditorGUI.PillTone pillTone, out ZMEditorGUI.AccentTone accent)
        {
            if (m_DisplayMode.hasMultipleDifferentValues)
            {
                pillTone = ZMEditorGUI.PillTone.Amber;
                accent = ZMEditorGUI.AccentTone.Amber;
                return "多选混合";
            }

            ZMRedDotDisplayMode mode = (ZMRedDotDisplayMode)m_DisplayMode.enumValueIndex;
            pillTone = ZMEditorGUI.PillTone.Blue;
            accent = ZMEditorGUI.AccentTone.Blue;

            switch (mode)
            {
                case ZMRedDotDisplayMode.Number:
                    return $"数字角标 · {m_MaxDisplayCount.intValue}+";
                case ZMRedDotDisplayMode.NewBadge:
                    return "NEW 徽标";
                default:
                    return "纯红点";
            }
        }
    }
}
