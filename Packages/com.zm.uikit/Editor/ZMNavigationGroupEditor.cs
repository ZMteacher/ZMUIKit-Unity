using UnityEditor;
using UnityEngine;
using ZM.UIKit.Components;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A Inspector for <see cref="ZMNavigationGroup"/> presenting a modular card for
    /// gamepad/keyboard focus stack guarding, focus recovery, and auto-scroll-into-view.
    /// </summary>
    [CustomEditor(typeof(ZMNavigationGroup), true)]
    [CanEditMultipleObjects]
    public class ZMNavigationGroupEditor : UnityEditor.Editor
    {
        public static readonly string[] CardIds = { "ZMNavigationGroup.FocusStack" };

        private SerializedProperty m_DefaultSelectable;
        private SerializedProperty m_AutoPushOnEnable;
        private SerializedProperty m_RecoverLostFocus;
        private SerializedProperty m_AutoScrollSelectedIntoView;

        private void OnEnable()
        {
            m_DefaultSelectable = serializedObject.FindProperty("m_DefaultSelectable");
            m_AutoPushOnEnable = serializedObject.FindProperty("m_AutoPushOnEnable");
            m_RecoverLostFocus = serializedObject.FindProperty("m_RecoverLostFocus");
            m_AutoScrollSelectedIntoView = serializedObject.FindProperty("m_AutoScrollSelectedIntoView");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner("✦ ZMUIKit 手柄 / 键盘焦点导航");

            string pill = BuildSummary(out ZMEditorGUI.PillTone pillTone, out ZMEditorGUI.AccentTone accent);
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "焦点导航栈守护",
                pill,
                pillTone,
                accent,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_DefaultSelectable,
                    new GUIContent("默认首焦控件", "分组激活且无历史焦点时优先选中的默认 Selectable 控件"));
                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(
                    m_AutoPushOnEnable,
                    new GUIContent("启用时自动压入焦点栈", "OnEnable 时自动入栈并记忆下层弹窗焦点，OnDisable 时自动出栈恢复"));
                EditorGUILayout.PropertyField(
                    m_RecoverLostFocus,
                    new GUIContent("焦点丢失自动找回", "鼠标误点空白导致焦点丢失时，自动恢复上次有效交互控件"));
                EditorGUILayout.PropertyField(
                    m_AutoScrollSelectedIntoView,
                    new GUIContent("导航焦点自动滚入视口", "手柄或方向键导航到视野外元素时，自动滚动父级 ScrollRect 使其可见"));

                if (target is ZMNavigationGroup group)
                {
                    string topName = ZMNavigationGroup.TopGroup != null ? ZMNavigationGroup.TopGroup.name : "（无）";
                    string lastFocus = group.LastFocusedObject != null ? group.LastFocusedObject.name : "（无）";
                    ZMEditorGUI.DrawCardTip(
                        $"当前焦点栈深度：{ZMNavigationGroup.StackDepth} ｜ 栈顶分组：{topName} ｜ 本组上次焦点：{lastFocus}");
                }
            }
            ZMEditorGUI.EndFeatureCard();

            serializedObject.ApplyModifiedProperties();
        }

        private string BuildSummary(out ZMEditorGUI.PillTone pillTone, out ZMEditorGUI.AccentTone accent)
        {
            if (m_AutoPushOnEnable.hasMultipleDifferentValues || m_RecoverLostFocus.hasMultipleDifferentValues)
            {
                pillTone = ZMEditorGUI.PillTone.Amber;
                accent = ZMEditorGUI.AccentTone.Amber;
                return "多选混合";
            }

            bool autoPush = m_AutoPushOnEnable.boolValue;
            bool recover = m_RecoverLostFocus.boolValue;

            if (autoPush && recover)
            {
                pillTone = ZMEditorGUI.PillTone.Emerald;
                accent = ZMEditorGUI.AccentTone.Emerald;
                return "自动入栈 · 防丢焦";
            }

            if (autoPush || recover)
            {
                pillTone = ZMEditorGUI.PillTone.Blue;
                accent = ZMEditorGUI.AccentTone.Blue;
                return autoPush ? "自动入栈" : "防丢焦";
            }

            pillTone = ZMEditorGUI.PillTone.Muted;
            accent = ZMEditorGUI.AccentTone.Blue;
            return "手动调度";
        }
    }
}
