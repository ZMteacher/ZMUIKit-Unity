using TMPro.EditorUtilities;
using UnityEditor;
using UnityEngine;
using ZM.UIKit.Components;
using ZM.UIKit.Core;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Custom Inspector for <see cref="ZMInput"/> preserving the full native TMP_InputField Inspector
    /// on top, followed by Scheme A modular feature cards for Grapheme Cluster safe limits and
    /// mobile soft-keyboard anti-occlusion.
    /// </summary>
    [CustomEditor(typeof(ZMInput), true)]
    [CanEditMultipleObjects]
    public class ZMInputEditor : TMP_InputFieldEditor
    {
        public static readonly string[] CardIds =
        {
            "ZMInput.Grapheme",
            "ZMInput.Keyboard"
        };

        private SerializedProperty m_SafeGraphemeLimit;
        private SerializedProperty m_CountMode;
        private SerializedProperty m_EnableKeyboardAvoidance;
        private SerializedProperty m_AvoidanceTarget;
        private SerializedProperty m_KeyboardExtraPadding;
        private SerializedProperty m_AvoidanceTweenDuration;

        protected override void OnEnable()
        {
            base.OnEnable();
            m_SafeGraphemeLimit = serializedObject.FindProperty("m_SafeGraphemeLimit");
            m_CountMode = serializedObject.FindProperty("m_CountMode");
            m_EnableKeyboardAvoidance = serializedObject.FindProperty("m_EnableKeyboardAvoidance");
            m_AvoidanceTarget = serializedObject.FindProperty("m_AvoidanceTarget");
            m_KeyboardExtraPadding = serializedObject.FindProperty("m_KeyboardExtraPadding");
            m_AvoidanceTweenDuration = serializedObject.FindProperty("m_AvoidanceTweenDuration");
        }

        public override void OnInspectorGUI()
        {
            ZMEditorGUI.BeginNativeSection("Unity 原生 TMP_InputField 属性");
            base.OnInspectorGUI();
            ZMEditorGUI.EndNativeSection();

            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 输入安全与软键盘扩展",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            // Card 1: Grapheme Cluster Safe Limit
            string limitPill = BuildLimitSummary(out ZMEditorGUI.PillTone limitTone, out ZMEditorGUI.AccentTone limitAccent);
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "字素簇安全限长 (防截断 Emoji)",
                limitPill,
                limitTone,
                limitAccent,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_SafeGraphemeLimit,
                    new GUIContent("最大字素长度 (防截断 Emoji)", "按视觉字素簇限制最大输入长度，0 表示不限制，绝不截断代理对或 ZWJ 组合表情"));
                EditorGUILayout.PropertyField(
                    m_CountMode,
                    new GUIContent("长度计数方式", "选择按字素簇计数或中英加权显示宽度计数"));
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 2: Mobile Soft-Keyboard Avoidance (header-integrated toggle)
            string kbPill = $"间距 {ZMEditorGUI.FormatNumber(m_KeyboardExtraPadding.floatValue)}px · {m_AvoidanceTweenDuration.floatValue:0.00}s";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "移动端软键盘避让上推",
                m_EnableKeyboardAvoidance,
                kbPill,
                ZMEditorGUI.PillTone.Emerald,
                "未启用",
                ZMEditorGUI.AccentTone.Emerald))
            {
                using (new EditorGUI.DisabledScope(!m_EnableKeyboardAvoidance.boolValue && !m_EnableKeyboardAvoidance.hasMultipleDifferentValues))
                {
                    EditorGUILayout.PropertyField(
                        m_AvoidanceTarget,
                        new GUIContent("避让上推容器", "软键盘弹出时需要整体向上平移的面板 RectTransform（留空时自动向上查找脱离 LayoutGroup/Mask 的安全父容器）"));
                    EditorGUILayout.PropertyField(
                        m_KeyboardExtraPadding,
                        new GUIContent("软键盘额外间距 (px)", "输入框底部与软键盘顶部之间保留的额外安全留白"));
                    EditorGUILayout.PropertyField(
                        m_AvoidanceTweenDuration,
                        new GUIContent("上推平滑时长 (秒)", "容器避让上推与复位动画的过渡时长"));
                }
            }
            ZMEditorGUI.EndFeatureCard();

            serializedObject.ApplyModifiedProperties();
        }

        private string BuildLimitSummary(out ZMEditorGUI.PillTone pillTone, out ZMEditorGUI.AccentTone accent)
        {
            if (m_SafeGraphemeLimit.hasMultipleDifferentValues)
            {
                pillTone = ZMEditorGUI.PillTone.Amber;
                accent = ZMEditorGUI.AccentTone.Amber;
                return "多选混合";
            }

            int limit = m_SafeGraphemeLimit.intValue;
            if (limit > 0)
            {
                pillTone = ZMEditorGUI.PillTone.Blue;
                accent = ZMEditorGUI.AccentTone.Blue;
                bool weighted = !m_CountMode.hasMultipleDifferentValues
                    && (ZMLengthCountMode)m_CountMode.enumValueIndex == ZMLengthCountMode.WeightedDisplayWidth;
                return weighted ? $"限宽 {limit}" : $"限长 {limit} 字素";
            }

            pillTone = ZMEditorGUI.PillTone.Muted;
            accent = ZMEditorGUI.AccentTone.Blue;
            return "不限长";
        }
    }
}
