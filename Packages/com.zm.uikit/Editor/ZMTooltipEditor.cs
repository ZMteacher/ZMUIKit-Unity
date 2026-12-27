using UnityEditor;
using UnityEngine;
using ZM.UIKit.Components;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A Inspector for <see cref="ZMTooltip"/>.
    /// </summary>
    [CustomEditor(typeof(ZMTooltip), true)]
    [CanEditMultipleObjects]
    public class ZMTooltipEditor : UnityEditor.Editor
    {
        public static readonly string[] CardIds =
        {
            "ZMTooltip.Bindings",
            "ZMTooltip.Layout",
            "ZMTooltip.Motion"
        };

        private SerializedProperty m_PanelRect;
        private SerializedProperty m_TitleText;
        private SerializedProperty m_BodyText;
        private SerializedProperty m_Arrow;
        private SerializedProperty m_CanvasGroup;
        private SerializedProperty m_DismissBackdrop;
        private SerializedProperty m_MaxSize;
        private SerializedProperty m_Padding;
        private SerializedProperty m_TargetGap;
        private SerializedProperty m_ScreenPadding;
        private SerializedProperty m_ArrowEdgeMargin;
        private SerializedProperty m_PopDuration;
        private SerializedProperty m_PopStartScale;
        private SerializedProperty m_CloseOnOutsideClick;

        private void OnEnable()
        {
            m_PanelRect = serializedObject.FindProperty("m_PanelRect");
            m_TitleText = serializedObject.FindProperty("m_TitleText");
            m_BodyText = serializedObject.FindProperty("m_BodyText");
            m_Arrow = serializedObject.FindProperty("m_Arrow");
            m_CanvasGroup = serializedObject.FindProperty("m_CanvasGroup");
            m_DismissBackdrop = serializedObject.FindProperty("m_DismissBackdrop");
            m_MaxSize = serializedObject.FindProperty("m_MaxSize");
            m_Padding = serializedObject.FindProperty("m_Padding");
            m_TargetGap = serializedObject.FindProperty("m_TargetGap");
            m_ScreenPadding = serializedObject.FindProperty("m_ScreenPadding");
            m_ArrowEdgeMargin = serializedObject.FindProperty("m_ArrowEdgeMargin");
            m_PopDuration = serializedObject.FindProperty("m_PopDuration");
            m_PopStartScale = serializedObject.FindProperty("m_PopStartScale");
            m_CloseOnOutsideClick = serializedObject.FindProperty("m_CloseOnOutsideClick");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 四向防出屏悬浮气泡框",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "气泡视觉与遮罩节点",
                m_Arrow.objectReferenceValue != null ? "含指向箭头" : "自动构建默认卡片",
                ZMEditorGUI.PillTone.Blue,
                ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_PanelRect, new GUIContent("气泡主面板 (RectTransform)"));
                EditorGUILayout.PropertyField(m_TitleText, new GUIContent("标题文本 (ZMText)"));
                EditorGUILayout.PropertyField(m_BodyText, new GUIContent("详情正文 (ZMText)"));
                EditorGUILayout.PropertyField(m_Arrow, new GUIContent("指示小箭头 (RectTransform)", "自动随翻转方向旋转并对准目标中心"));
                EditorGUILayout.PropertyField(m_CanvasGroup, new GUIContent("淡入 CanvasGroup"));
                EditorGUILayout.PropertyField(m_DismissBackdrop, new GUIContent("空白关闭热区 (ZMEmptyRaycast)", "0 顶点 0 Overdraw 外部点击收起层"));
            }
            ZMEditorGUI.EndFeatureCard();

            string layoutPill = $"边距 {ZMEditorGUI.FormatNumber(m_ScreenPadding.floatValue)}px · 间距 {ZMEditorGUI.FormatNumber(m_TargetGap.floatValue)}px";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "自动翻转与防出屏安全边距",
                layoutPill,
                ZMEditorGUI.PillTone.Emerald,
                ZMEditorGUI.AccentTone.Emerald,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_MaxSize, new GUIContent("气泡最大宽高 (px)"));
                EditorGUILayout.PropertyField(m_Padding, new GUIContent("气泡内容内边距 (px)"));
                EditorGUILayout.PropertyField(m_TargetGap, new GUIContent("与目标间距 (px)"));
                EditorGUILayout.PropertyField(m_ScreenPadding, new GUIContent("屏幕边缘安全留白 (px)", "保证气泡 100% 不超出屏幕边界"));
                EditorGUILayout.PropertyField(m_ArrowEdgeMargin, new GUIContent("箭头距拐角安全留白 (px)"));
            }
            ZMEditorGUI.EndFeatureCard();

            string motionPill = $"{m_PopDuration.floatValue:0.00}s · {(m_CloseOnOutsideClick.boolValue ? "点空白关闭" : "手动关闭")}";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[2], target),
                "弹出动效与关闭策略",
                motionPill,
                ZMEditorGUI.PillTone.Blue,
                ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: false))
            {
                EditorGUILayout.PropertyField(m_PopDuration, new GUIContent("弹出过渡时长 (秒)"));
                EditorGUILayout.PropertyField(m_PopStartScale, new GUIContent("弹出起始缩放倍数", "默认 0.9 平滑放大至 1.0"));
                EditorGUILayout.PropertyField(m_CloseOnOutsideClick, new GUIContent("点击空白自动关闭", "通过零 Overdraw 的 ZMEmptyRaycast 拦截外部点击"));
            }
            ZMEditorGUI.EndFeatureCard();

            serializedObject.ApplyModifiedProperties();
        }
    }

    /// <summary>
    /// Scheme A Inspector for <see cref="ZMTooltipTrigger"/>.
    /// </summary>
    [CustomEditor(typeof(ZMTooltipTrigger), true)]
    [CanEditMultipleObjects]
    public class ZMTooltipTriggerEditor : UnityEditor.Editor
    {
        public static readonly string[] CardIds =
        {
            "ZMTooltipTrigger.Content",
            "ZMTooltipTrigger.Behavior"
        };

        private SerializedProperty m_Title;
        private SerializedProperty m_Body;
        private SerializedProperty m_PreferredPlacement;
        private SerializedProperty m_TriggerMode;
        private SerializedProperty m_LongPressDelay;
        private SerializedProperty m_CustomTooltip;

        private void OnEnable()
        {
            m_Title = serializedObject.FindProperty("m_Title");
            m_Body = serializedObject.FindProperty("m_Body");
            m_PreferredPlacement = serializedObject.FindProperty("m_PreferredPlacement");
            m_TriggerMode = serializedObject.FindProperty("m_TriggerMode");
            m_LongPressDelay = serializedObject.FindProperty("m_LongPressDelay");
            m_CustomTooltip = serializedObject.FindProperty("m_CustomTooltip");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 悬浮气泡零代码触发器",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "气泡标题与详情文案",
                string.IsNullOrEmpty(m_Title.stringValue) ? "纯正文" : m_Title.stringValue,
                ZMEditorGUI.PillTone.Blue,
                ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_Title, new GUIContent("气泡标题", "留空仅显示正文"));
                EditorGUILayout.PropertyField(m_Body, new GUIContent("详情内容", "支持彩色 Emoji 与 TMP 富文本标签"));
            }
            ZMEditorGUI.EndFeatureCard();

            ZMTooltipTriggerMode mode = (ZMTooltipTriggerMode)m_TriggerMode.enumValueIndex;
            string modeLabel = mode switch
            {
                ZMTooltipTriggerMode.LongPress => $"长按 {m_LongPressDelay.floatValue:0.00}s",
                ZMTooltipTriggerMode.Hover => "悬停触发",
                _ => "点击触发"
            };
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "触发方式与弹出方位",
                modeLabel,
                ZMEditorGUI.PillTone.Emerald,
                ZMEditorGUI.AccentTone.Emerald,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_TriggerMode, new GUIContent("触发方式", "支持点击、长按（零 Update 按需 Tick）或悬停触发"));
                if (mode == ZMTooltipTriggerMode.LongPress || m_TriggerMode.hasMultipleDifferentValues)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(m_LongPressDelay, new GUIContent("长按触发延迟 (秒)"));
                    EditorGUI.indentLevel--;
                }
                EditorGUILayout.PropertyField(m_PreferredPlacement, new GUIContent("首选弹出方向", "边缘放不下时自动翻转至对侧并夹紧屏幕留白"));
                EditorGUILayout.PropertyField(m_CustomTooltip, new GUIContent("指定气泡实例 (可选)", "留空自动调用全局 ZMTooltip.Show"));
            }
            ZMEditorGUI.EndFeatureCard();

            serializedObject.ApplyModifiedProperties();
        }
    }
}
