using UnityEditor;
using UnityEditor.UI;
using UnityEngine;
using ZM.UIKit.Components;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A Inspector for <see cref="ZMEmojiButton"/> placing Unity's native Button inspector on top,
    /// followed by ZMUIKit modular Chinese cards for mode/theme, reaction/hit-padding, and inherited ZMButton feel.
    /// </summary>
    [CustomEditor(typeof(ZMEmojiButton), true)]
    [CanEditMultipleObjects]
    public class ZMEmojiButtonEditor : ButtonEditor
    {
        public static readonly string[] CardIds =
        {
            "ZMEmojiButton.ModeStyle",
            "ZMEmojiButton.ReactionHit",
            "ZMEmojiButton.ButtonFeel"
        };

        private SerializedProperty m_Mode;
        private SerializedProperty m_Style;
        private SerializedProperty m_Emoji;
        private SerializedProperty m_LabelText;
        private SerializedProperty m_InlineButtonId;
        private SerializedProperty m_ReactionCount;
        private SerializedProperty m_IsReacted;
        private SerializedProperty m_OnReactionToggled;
        private SerializedProperty m_BackgroundImage;
        private SerializedProperty m_ContentText;
        private SerializedProperty m_AutoExpandIconHitPadding;
        private SerializedProperty m_IconHitPadding;

        // Key inherited ZMButton properties
        private SerializedProperty m_EnablePressScale;
        private SerializedProperty m_PressedScale;
        private SerializedProperty m_ScaleDuration;
        private SerializedProperty m_CooldownOverride;
        private SerializedProperty m_PassDragToParentScroll;
        private SerializedProperty m_SoundMode;
        private SerializedProperty m_SoundKey;

        protected override void OnEnable()
        {
            base.OnEnable();
            m_Mode = serializedObject.FindProperty("m_Mode");
            m_Style = serializedObject.FindProperty("m_Style");
            m_Emoji = serializedObject.FindProperty("m_Emoji");
            m_LabelText = serializedObject.FindProperty("m_LabelText");
            m_InlineButtonId = serializedObject.FindProperty("m_InlineButtonId");
            m_ReactionCount = serializedObject.FindProperty("m_ReactionCount");
            m_IsReacted = serializedObject.FindProperty("m_IsReacted");
            m_OnReactionToggled = serializedObject.FindProperty("m_OnReactionToggled");
            m_BackgroundImage = serializedObject.FindProperty("m_BackgroundImage");
            m_ContentText = serializedObject.FindProperty("m_ContentText");
            m_AutoExpandIconHitPadding = serializedObject.FindProperty("m_AutoExpandIconHitPadding");
            m_IconHitPadding = serializedObject.FindProperty("m_IconHitPadding");

            m_EnablePressScale = serializedObject.FindProperty("m_EnablePressScale");
            m_PressedScale = serializedObject.FindProperty("m_PressedScale");
            m_ScaleDuration = serializedObject.FindProperty("m_ScaleDuration");
            m_CooldownOverride = serializedObject.FindProperty("m_CooldownOverride");
            m_PassDragToParentScroll = serializedObject.FindProperty("m_PassDragToParentScroll");
            m_SoundMode = serializedObject.FindProperty("m_SoundMode");
            m_SoundKey = serializedObject.FindProperty("m_SoundKey");
        }

        public override void OnInspectorGUI()
        {
            ZMEditorGUI.BeginNativeSection("Unity 原生 Button 属性");
            base.OnInspectorGUI();
            ZMEditorGUI.EndNativeSection();

            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 聊天内嵌表情按钮 (一鱼三吃)",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            bool visualChanged = false;
            EditorGUI.BeginChangeCheck();

            // Card 1: Mode, Theme & Content
            ZMEmojiButtonMode mode = (ZMEmojiButtonMode)m_Mode.enumValueIndex;
            string modePill = mode switch
            {
                ZMEmojiButtonMode.EmojiIcon => "纯表情图标",
                ZMEmojiButtonMode.Reaction => $"回应点赞 · {m_ReactionCount.intValue}",
                _ => $"图文胶囊 · {(ZMEmojiButtonStyle)m_Style.enumValueIndex}"
            };
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "展示模式与图文胶囊外观",
                modePill,
                ZMEditorGUI.PillTone.Emerald,
                ZMEditorGUI.AccentTone.Emerald,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_Mode, new GUIContent("按钮交互模式", "支持图文胶囊、纯表情图标、飞书/Discord 表情回应点赞三种商业形态"));
                if (mode == ZMEmojiButtonMode.Capsule || m_Mode.hasMultipleDifferentValues)
                {
                    EditorGUILayout.PropertyField(m_Style, new GUIContent("胶囊主题配色", "内置主色调蓝/红包绯红/鎏金战报/翠绿确认/深灰次要五套 SDF 胶囊主题"));
                }
                EditorGUILayout.PropertyField(m_Emoji, new GUIContent("彩色 Emoji 表情", "直接输入 Unicode 表情，如 🚀 / 🎁 / 👍 / 🔥"));
                if (mode == ZMEmojiButtonMode.Capsule || m_Mode.hasMultipleDifferentValues)
                {
                    EditorGUILayout.PropertyField(m_LabelText, new GUIContent("动作按钮文案", "例如「立即加入」、「抢红包」、「查看战报」"));
                }
                EditorGUILayout.PropertyField(m_InlineButtonId, new GUIContent("内嵌按钮业务 ID", "由 ZMText <zmbtn id=\"...\"> 自动注入或手动配置"));

                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(m_BackgroundImage, new GUIContent("SDF 胶囊底框 (ZMImage)"));
                EditorGUILayout.PropertyField(m_ContentText, new GUIContent("表情与文案文本 (ZMText)"));
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 2: Reaction & EmojiIcon Hit Padding
            string card2Pill = mode == ZMEmojiButtonMode.Reaction
                ? (m_IsReacted.boolValue ? $"已点亮 · {m_ReactionCount.intValue}" : $"未点亮 · {m_ReactionCount.intValue}")
                : (m_AutoExpandIconHitPadding.boolValue ? "图标热区自动外扩" : "标准热区");
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "表情回应计数与纯图标热区外扩",
                card2Pill,
                ZMEditorGUI.PillTone.Blue,
                ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: mode != ZMEmojiButtonMode.Capsule))
            {
                EditorGUILayout.PropertyField(m_ReactionCount, new GUIContent("回应点赞计数", "Reaction 模式下自动 0-GC 刷新 +1 / -1"));
                EditorGUILayout.PropertyField(m_IsReacted, new GUIContent("当前是否已点亮", "点亮态自动切换高亮描边与底色"));
                EditorGUILayout.PropertyField(m_OnReactionToggled, new GUIContent("回应切换回调 (isReacted, count)"));
                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(m_AutoExpandIconHitPadding, new GUIContent("图标自动外扩热区", "EmojiIcon 模式自动设置原生 Graphic.raycastPadding，手指更好点"));
                if (m_AutoExpandIconHitPadding.boolValue || m_AutoExpandIconHitPadding.hasMultipleDifferentValues)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(m_IconHitPadding, new GUIContent("图标外扩边距 (L,B,R,T)", "负值向外扩展点击热区，默认 (-20,-20,-20,-20)"));
                    EditorGUI.indentLevel--;
                }
            }
            ZMEditorGUI.EndFeatureCard();

            if (EditorGUI.EndChangeCheck())
            {
                visualChanged = true;
            }

            // Card 3: Inherited ZMButton Press Scale, Cooldown, Drag Pass-Through & Audio
            string feelPill = m_EnablePressScale.boolValue
                ? $"{(m_PressedScale.floatValue > 1.001f ? "放大" : (m_PressedScale.floatValue < 0.999f ? "内缩" : "等比"))} {m_PressedScale.floatValue:0.00}x · 列表透传"
                : "标准点击";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[2], target),
                "继承 ZMButton 手感 (按压缩放 · 透传 · 音效)",
                feelPill,
                ZMEditorGUI.PillTone.Emerald,
                ZMEditorGUI.AccentTone.Emerald,
                defaultExpanded: false))
            {
                EditorGUILayout.PropertyField(m_EnablePressScale, new GUIContent("启用按压缩放动效"));
                if (m_EnablePressScale.boolValue || m_EnablePressScale.hasMultipleDifferentValues)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(m_PressedScale, new GUIContent("按压缩放比例", "默认 1.05x 按下放大，松开 Q 弹回弹"));
                    EditorGUILayout.PropertyField(m_ScaleDuration, new GUIContent("缩放过渡时长 (秒)"));
                    EditorGUI.indentLevel--;
                }
                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(m_CooldownOverride, new GUIContent("防连点冷却 (秒)", "负值继承全局默认冷却；0 关闭"));
                EditorGUILayout.PropertyField(m_PassDragToParentScroll, new GUIContent("拖拽透传给父级聊天列表", "嵌入聊天 ScrollRect / ZMLoopScrollView 内绝不卡住滑动"));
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
                    if (targets[i] is ZMEmojiButton eb)
                    {
                        eb.RefreshVisuals();
                        EditorUtility.SetDirty(eb);
                    }
                }
            }
        }
    }
}
