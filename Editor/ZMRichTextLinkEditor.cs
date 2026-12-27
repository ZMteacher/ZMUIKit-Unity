using UnityEditor;
using UnityEngine;
using ZM.UIKit.Components;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A Inspector for <see cref="ZMRichTextLink"/>.
    /// </summary>
    [CustomEditor(typeof(ZMRichTextLink), true)]
    [CanEditMultipleObjects]
    public class ZMRichTextLinkEditor : UnityEditor.Editor
    {
        public static readonly string[] CardIds =
        {
            "ZMRichTextLink.Core"
        };

        private SerializedProperty m_TargetText;
        private SerializedProperty m_ClickCooldown;
        private SerializedProperty m_SoundMode;
        private SerializedProperty m_SoundKey;
        private SerializedProperty m_OnLinkClicked;

        private void OnEnable()
        {
            m_TargetText = serializedObject.FindProperty("m_TargetText");
            m_ClickCooldown = serializedObject.FindProperty("m_ClickCooldown");
            m_SoundMode = serializedObject.FindProperty("m_SoundMode");
            m_SoundKey = serializedObject.FindProperty("m_SoundKey");
            m_OnLinkClicked = serializedObject.FindProperty("m_OnLinkClicked");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner("✦ ZMUIKit 富文本超链接点击器");

            string pill = $"CD {m_ClickCooldown.floatValue:0.00}s · 零 Update";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "超链接解析与交互回调",
                pill,
                ZMEditorGUI.PillTone.Blue,
                ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_TargetText, new GUIContent("关联 ZMText", "留空自动获取同节点 ZMText，并自动识别 Overlay / Camera 渲染相机"));
                EditorGUILayout.PropertyField(m_ClickCooldown, new GUIContent("点击防连点冷却 (秒)"));
                EditorGUILayout.PropertyField(m_SoundMode, new GUIContent("点击音效模式"));
                if (m_SoundMode.enumValueIndex == (int)ZMButtonSoundMode.Override || m_SoundMode.hasMultipleDifferentValues)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(m_SoundKey, new GUIContent("自定义音效 Key"));
                    EditorGUI.indentLevel--;
                }
                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(m_OnLinkClicked, new GUIContent("超链接点击回调 (linkId, linkText)"));
                ZMEditorGUI.DrawCardTip("在 ZMText 文本中书写 <link=\"player:101\"><u>玩家昵称</u></link> 即可点击触发，自动避开 <zmbtn> 内嵌按钮锚点。");
            }
            ZMEditorGUI.EndFeatureCard();

            serializedObject.ApplyModifiedProperties();
        }
    }
}
