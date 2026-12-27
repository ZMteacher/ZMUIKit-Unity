using UnityEditor;
using UnityEditor.UI;
using UnityEngine;
using ZM.UIKit.Components;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A Inspector for <see cref="ZMToggle"/> placing Unity's native Selectable inspector on top,
    /// followed by ZMUIKit modular Chinese cards for toggle state, zero-code dual-state visual syncing,
    /// and press-scale / cooldown / audio feedback.
    /// </summary>
    [CustomEditor(typeof(ZMToggle), true)]
    [CanEditMultipleObjects]
    public class ZMToggleEditor : SelectableEditor
    {
        public static readonly string[] CardIds =
        {
            "ZMToggle.StateGroup",
            "ZMToggle.DualVisuals",
            "ZMToggle.Interaction"
        };

        private SerializedProperty m_IsOn;
        private SerializedProperty m_Group;
        private SerializedProperty m_ActiveObjects;
        private SerializedProperty m_InactiveObjects;
        private SerializedProperty m_UseColorTransition;
        private SerializedProperty m_TargetColorGraphic;
        private SerializedProperty m_OnColor;
        private SerializedProperty m_OffColor;
        private SerializedProperty m_UseTextStyleTransition;
        private SerializedProperty m_TargetText;
        private SerializedProperty m_TextOnColor;
        private SerializedProperty m_TextOffColor;
        private SerializedProperty m_BoldWhenOn;
        private SerializedProperty m_OnTextScale;
        private SerializedProperty m_EnablePressScale;
        private SerializedProperty m_PressedScale;
        private SerializedProperty m_ScaleDuration;
        private SerializedProperty m_CooldownOverride;
        private SerializedProperty m_SoundMode;
        private SerializedProperty m_SoundKey;
        private SerializedProperty m_OnValueChanged;

        protected override void OnEnable()
        {
            base.OnEnable();
            m_IsOn = serializedObject.FindProperty("m_IsOn");
            m_Group = serializedObject.FindProperty("m_Group");
            m_ActiveObjects = serializedObject.FindProperty("m_ActiveObjects");
            m_InactiveObjects = serializedObject.FindProperty("m_InactiveObjects");
            m_UseColorTransition = serializedObject.FindProperty("m_UseColorTransition");
            m_TargetColorGraphic = serializedObject.FindProperty("m_TargetColorGraphic");
            m_OnColor = serializedObject.FindProperty("m_OnColor");
            m_OffColor = serializedObject.FindProperty("m_OffColor");
            m_UseTextStyleTransition = serializedObject.FindProperty("m_UseTextStyleTransition");
            m_TargetText = serializedObject.FindProperty("m_TargetText");
            m_TextOnColor = serializedObject.FindProperty("m_TextOnColor");
            m_TextOffColor = serializedObject.FindProperty("m_TextOffColor");
            m_BoldWhenOn = serializedObject.FindProperty("m_BoldWhenOn");
            m_OnTextScale = serializedObject.FindProperty("m_OnTextScale");
            m_EnablePressScale = serializedObject.FindProperty("m_EnablePressScale");
            m_PressedScale = serializedObject.FindProperty("m_PressedScale");
            m_ScaleDuration = serializedObject.FindProperty("m_ScaleDuration");
            m_CooldownOverride = serializedObject.FindProperty("m_CooldownOverride");
            m_SoundMode = serializedObject.FindProperty("m_SoundMode");
            m_SoundKey = serializedObject.FindProperty("m_SoundKey");
            m_OnValueChanged = serializedObject.FindProperty("m_OnValueChanged");
        }

        public override void OnInspectorGUI()
        {
            ZMEditorGUI.BeginNativeSection("Unity 原生 Selectable 属性");
            base.OnInspectorGUI();
            ZMEditorGUI.EndNativeSection();

            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 多态开关与页签联动扩展",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            bool visualChanged = false;
            EditorGUI.BeginChangeCheck();

            // Card 1: State & Group
            string statePill = m_IsOn.hasMultipleDifferentValues
                ? "多选混合"
                : (m_IsOn.boolValue ? "已选中 ON" : "未选中 OFF");
            ZMEditorGUI.PillTone stateTone = m_IsOn.boolValue ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Muted;
            ZMEditorGUI.AccentTone stateAccent = m_IsOn.boolValue ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Blue;
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "开关状态与页签组绑定",
                statePill,
                stateTone,
                stateAccent,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_IsOn, new GUIContent("默认选中状态", "当前开关是否处于选中态"));
                EditorGUILayout.PropertyField(m_Group, new GUIContent("所属页签组 (ZMTabGroup)", "绑定后自动互斥单选，并联动滑动指示底条"));
                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(m_OnValueChanged, new GUIContent("状态变化回调 (OnValueChanged)"));
                ZMEditorGUI.DrawCardTip("运行时可挂载 CanToggle 前置拦截委托，返回 false 时阻止切换并弹出未解锁提示。");
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 2: Zero-Code Dual-State Visuals
            int activeNodes = m_ActiveObjects.arraySize + m_InactiveObjects.arraySize;
            bool anyVisual = activeNodes > 0 || m_UseColorTransition.boolValue || m_UseTextStyleTransition.boolValue;
            string visPill = anyVisual
                ? $"节点 {activeNodes} · {(m_UseColorTransition.boolValue ? "变色 " : "")}{(m_UseTextStyleTransition.boolValue ? "文本样式" : "")}".Trim()
                : "未配置联动";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "零代码双态视觉自动驱动",
                visPill,
                anyVisual ? ZMEditorGUI.PillTone.Blue : ZMEditorGUI.PillTone.Muted,
                anyVisual ? ZMEditorGUI.AccentTone.Blue : ZMEditorGUI.AccentTone.Muted,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_ActiveObjects, new GUIContent("选中态显示节点组", "选中时自动 SetActive(true)，未选中时隐藏"), true);
                EditorGUILayout.PropertyField(m_InactiveObjects, new GUIContent("未选中态显示节点组", "未选中时自动 SetActive(true)，选中时隐藏"), true);

                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(m_UseColorTransition, new GUIContent("启用图形双态变色", "自动在选中色与未选中色之间切换目标 Graphic 颜色"));
                if (m_UseColorTransition.boolValue || m_UseColorTransition.hasMultipleDifferentValues)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(m_TargetColorGraphic, new GUIContent("目标变色图形", "留空默认使用上方 Target Graphic"));
                    EditorGUILayout.PropertyField(m_OnColor, new GUIContent("选中态颜色"));
                    EditorGUILayout.PropertyField(m_OffColor, new GUIContent("未选中态颜色"));
                    EditorGUI.indentLevel--;
                }

                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(m_UseTextStyleTransition, new GUIContent("启用 ZMText 文本样式联动", "自动同步选中/未选中字色、加粗与缩放"));
                if (m_UseTextStyleTransition.boolValue || m_UseTextStyleTransition.hasMultipleDifferentValues)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(m_TargetText, new GUIContent("目标 ZMText"));
                    EditorGUILayout.PropertyField(m_TextOnColor, new GUIContent("选中字色"));
                    EditorGUILayout.PropertyField(m_TextOffColor, new GUIContent("未选中字色"));
                    EditorGUILayout.PropertyField(m_BoldWhenOn, new GUIContent("选中时自动加粗"));
                    EditorGUILayout.PropertyField(m_OnTextScale, new GUIContent("选中字号缩放倍数"));
                    EditorGUI.indentLevel--;
                }
            }
            ZMEditorGUI.EndFeatureCard();

            if (EditorGUI.EndChangeCheck())
            {
                visualChanged = true;
            }

            // Card 3: Press Scale, Cooldown & Audio
            string interPill = m_EnablePressScale.boolValue
                ? $"缩放 {m_PressedScale.floatValue:0.00}x · 音效"
                : "无缩放动效";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[2], target),
                "按压回弹、防连点与音效",
                interPill,
                m_EnablePressScale.boolValue ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Blue,
                m_EnablePressScale.boolValue ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: false))
            {
                EditorGUILayout.PropertyField(m_EnablePressScale, new GUIContent("启用按压缩放动效", "默认按下放大 1.05x，松开平滑回弹（走 ZMUITickManager 零 Update）"));
                if (m_EnablePressScale.boolValue || m_EnablePressScale.hasMultipleDifferentValues)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(m_PressedScale, new GUIContent("按压缩放比例", "范围 0.5 ~ 1.5，默认 1.05"));
                    EditorGUILayout.PropertyField(m_ScaleDuration, new GUIContent("缩放过渡时长 (秒)"));
                    EditorGUI.indentLevel--;
                }
                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(m_CooldownOverride, new GUIContent("点击冷却时间 (秒)", "负值继承全局默认冷却；0 表示关闭防连点"));
                EditorGUILayout.PropertyField(m_SoundMode, new GUIContent("点击音效模式"));
                if (m_SoundMode.enumValueIndex == (int)ZMButtonSoundMode.Override || m_SoundMode.hasMultipleDifferentValues)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(m_SoundKey, new GUIContent("自定义音效 Key"));
                    EditorGUI.indentLevel--;
                }
            }
            ZMEditorGUI.EndFeatureCard();

            serializedObject.ApplyModifiedProperties();

            if (visualChanged)
            {
                for (int i = 0; i < targets.Length; i++)
                {
                    if (targets[i] is ZMToggle toggle)
                    {
                        toggle.RefreshVisuals();
                        EditorUtility.SetDirty(toggle);
                    }
                }
            }
        }
    }
}
