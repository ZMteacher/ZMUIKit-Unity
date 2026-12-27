using UnityEditor;
using UnityEngine;
using ZM.UIKit.Components;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A Inspector for <see cref="ZMEmojiPicker"/> displaying modular cards for
    /// Emoji atlas binding, target input wiring, layout, and MRU persistence.
    /// </summary>
    [CustomEditor(typeof(ZMEmojiPicker), true)]
    [CanEditMultipleObjects]
    public class ZMEmojiPickerEditor : UnityEditor.Editor
    {
        public static readonly string[] CardIds =
        {
            "ZMEmojiPicker.Bindings",
            "ZMEmojiPicker.LayoutMru"
        };

        private SerializedProperty m_SpriteAsset;
        private SerializedProperty m_TargetInput;
        private SerializedProperty m_GridContainer;
        private SerializedProperty m_RecentContainer;
        private SerializedProperty m_CellSize;
        private SerializedProperty m_MaxRecentCount;
        private SerializedProperty m_RecentPrefsKey;
        private SerializedProperty m_AutoBuildOnEnable;

        private void OnEnable()
        {
            m_SpriteAsset = serializedObject.FindProperty("m_SpriteAsset");
            m_TargetInput = serializedObject.FindProperty("m_TargetInput");
            m_GridContainer = serializedObject.FindProperty("m_GridContainer");
            m_RecentContainer = serializedObject.FindProperty("m_RecentContainer");
            m_CellSize = serializedObject.FindProperty("m_CellSize");
            m_MaxRecentCount = serializedObject.FindProperty("m_MaxRecentCount");
            m_RecentPrefsKey = serializedObject.FindProperty("m_RecentPrefsKey");
            m_AutoBuildOnEnable = serializedObject.FindProperty("m_AutoBuildOnEnable");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 彩色表情选择器",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            // Card 1: Atlas & Input Bindings
            bool hasInput = !m_TargetInput.hasMultipleDifferentValues && m_TargetInput.objectReferenceValue != null;
            bool customAtlas = !m_SpriteAsset.hasMultipleDifferentValues && m_SpriteAsset.objectReferenceValue != null;
            string bindPill = hasInput
                ? (customAtlas ? "自定义图集 · 已绑输入" : "内置图集 · 已绑输入")
                : (customAtlas ? "自定义图集" : "内置图集");
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "表情图集与目标输入框",
                bindPill,
                hasInput ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Blue,
                hasInput ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_SpriteAsset,
                    new GUIContent("表情图集资源", "留空时自动加载内置 Resources/Emoji/ZMEmoji_Lite 彩色表情图集"));
                EditorGUILayout.PropertyField(
                    m_TargetInput,
                    new GUIContent("绑定目标输入框", "点击表情后将安全插入到该 ZMInput 或 TMP_InputField 的当前光标处"));
                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(
                    m_GridContainer,
                    new GUIContent("表情网格容器", "承载全部表情格子的父级 RectTransform（建议挂载 GridLayoutGroup）"));
                EditorGUILayout.PropertyField(
                    m_RecentContainer,
                    new GUIContent("最近使用表情容器", "可选：展示最近常用表情栏的父级 RectTransform"));
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 2: Layout & MRU Persistence
            float cell = m_CellSize.floatValue;
            int maxRecent = m_MaxRecentCount.intValue;
            string layoutPill = maxRecent > 0
                ? $"{ZMEditorGUI.FormatNumber(cell)}px · 历史 {maxRecent}"
                : $"{ZMEditorGUI.FormatNumber(cell)}px · 无历史";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "网格布局与最近使用记录",
                layoutPill,
                ZMEditorGUI.PillTone.Blue,
                ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_CellSize,
                    new GUIContent("单个表情尺寸 (px)", "动态生成的单个表情按钮默认宽高尺寸"));
                EditorGUILayout.PropertyField(
                    m_MaxRecentCount,
                    new GUIContent("最近使用记录上限", "保留在常用表情栏中的最大历史条数，0 表示关闭记录"));
                EditorGUILayout.PropertyField(
                    m_RecentPrefsKey,
                    new GUIContent("本地存档键名", "在 PlayerPrefs 中保存最近使用表情历史的键名"));
                EditorGUILayout.PropertyField(
                    m_AutoBuildOnEnable,
                    new GUIContent("启用时自动构建网格", "组件 OnEnable 时自动构建表情按钮池并加载历史记录"));

                ZMEditorGUI.DrawCardTip("全部表情格子共享单张图集纹理（1 DrawCall）并自动复用 ZMButton 节点池，零常驻 Update。");
            }
            ZMEditorGUI.EndFeatureCard();

            serializedObject.ApplyModifiedProperties();
        }
    }
}
