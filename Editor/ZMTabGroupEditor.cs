using UnityEditor;
using UnityEngine;
using ZM.UIKit.Components;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A Inspector for <see cref="ZMTabGroup"/> presenting modular Chinese cards for
    /// toggle collection, switch rules, and smooth sliding indicator configuration.
    /// </summary>
    [CustomEditor(typeof(ZMTabGroup), true)]
    [CanEditMultipleObjects]
    public class ZMTabGroupEditor : UnityEditor.Editor
    {
        public static readonly string[] CardIds =
        {
            "ZMTabGroup.Toggles",
            "ZMTabGroup.Indicator"
        };

        private SerializedProperty m_AutoCollectChildren;
        private SerializedProperty m_Toggles;
        private SerializedProperty m_AllowSwitchOff;
        private SerializedProperty m_DefaultIndex;
        private SerializedProperty m_Indicator;
        private SerializedProperty m_MatchIndicatorWidth;
        private SerializedProperty m_IndicatorWidthPadding;
        private SerializedProperty m_IndicatorDuration;
        private SerializedProperty m_OnTabChanged;

        private void OnEnable()
        {
            m_AutoCollectChildren = serializedObject.FindProperty("m_AutoCollectChildren");
            m_Toggles = serializedObject.FindProperty("m_Toggles");
            m_AllowSwitchOff = serializedObject.FindProperty("m_AllowSwitchOff");
            m_DefaultIndex = serializedObject.FindProperty("m_DefaultIndex");
            m_Indicator = serializedObject.FindProperty("m_Indicator");
            m_MatchIndicatorWidth = serializedObject.FindProperty("m_MatchIndicatorWidth");
            m_IndicatorWidthPadding = serializedObject.FindProperty("m_IndicatorWidthPadding");
            m_IndicatorDuration = serializedObject.FindProperty("m_IndicatorDuration");
            m_OnTabChanged = serializedObject.FindProperty("m_OnTabChanged");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 页签组与平滑滑动底条",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            // Card 1: Toggles & Switch Rules
            int count = m_Toggles.arraySize;
            string tabPill = count > 0
                ? $"共 {count} 项 · 默认 #{m_DefaultIndex.intValue}"
                : (m_AutoCollectChildren.boolValue ? "自动收集子节点" : "未绑定页签");
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "页签管理与切换拦截",
                tabPill,
                ZMEditorGUI.PillTone.Blue,
                ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_AutoCollectChildren, new GUIContent("自动收集子级 ZMToggle", "列表为空时启动自动收集全部子物体中的 ZMToggle"));
                EditorGUILayout.PropertyField(m_Toggles, new GUIContent("页签列表", "按索引顺序管理的 ZMToggle 集合"), true);
                EditorGUILayout.PropertyField(m_DefaultIndex, new GUIContent("默认选中索引", "初始化时默认激活的页签下标"));
                EditorGUILayout.PropertyField(m_AllowSwitchOff, new GUIContent("允许全部取消选中", "开启后点击当前已选中页签可取消选中（索引变为 -1）"));

                if (ZMEditorGUI.DrawCompactButton("立即收集子物体中的所有 ZMToggle"))
                {
                    serializedObject.ApplyModifiedProperties();
                    for (int i = 0; i < targets.Length; i++)
                    {
                        if (targets[i] is ZMTabGroup grp)
                        {
                            Undo.RecordObject(grp, "Collect ZMToggles");
                            grp.CollectToggles();
                            EditorUtility.SetDirty(grp);
                        }
                    }
                    serializedObject.Update();
                }

                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(m_OnTabChanged, new GUIContent("页签切换回调 (OnTabChanged)"));
                ZMEditorGUI.DrawCardTip("支持代码挂载 OnBeforeSwitch(fromIndex, toIndex) 前置钩子，返回 false 拦截未解锁页签并弹 Toast。");
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 2: Sliding Indicator
            bool hasIndicator = m_Indicator.objectReferenceValue != null;
            string indPill = hasIndicator
                ? $"已绑定 · {m_IndicatorDuration.floatValue:0.00}s{(m_MatchIndicatorWidth.boolValue ? " · 自适应宽" : "")}"
                : "未绑定指示条";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "平滑滑动指示底条",
                indPill,
                hasIndicator ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Muted,
                hasIndicator ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Muted,
                defaultExpanded: hasIndicator))
            {
                EditorGUILayout.PropertyField(m_Indicator, new GUIContent("指示底条 RectTransform", "切页时自动平滑移动到目标页签位置的指示器节点"));
                EditorGUILayout.PropertyField(m_MatchIndicatorWidth, new GUIContent("同步匹配目标页签宽度", "指示条宽度自动平滑插值匹配选中页签的矩形宽度"));
                if (m_MatchIndicatorWidth.boolValue || m_MatchIndicatorWidth.hasMultipleDifferentValues)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(m_IndicatorWidthPadding, new GUIContent("宽度增减微调 (px)", "在目标宽度基础上的额外增减像素（负值内缩）"));
                    EditorGUI.indentLevel--;
                }
                EditorGUILayout.PropertyField(m_IndicatorDuration, new GUIContent("滑动过渡时长 (秒)", "走 ZMUITickManager OutCubic 插值，到位后自动退订零开销"));
            }
            ZMEditorGUI.EndFeatureCard();

            serializedObject.ApplyModifiedProperties();
        }
    }
}
