using UnityEditor;
using UnityEditor.UI;
using UnityEngine;
using ZM.UIKit.Components;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A Inspector for <see cref="ZMDropdown"/> placing Unity's native Selectable inspector on top,
    /// followed by ZMUIKit modular Chinese cards for bindings &amp; options, Sub-Canvas panel &amp; auto-flip,
    /// and arrow animation / press bounce / audio.
    /// </summary>
    [CustomEditor(typeof(ZMDropdown), true)]
    [CanEditMultipleObjects]
    public class ZMDropdownEditor : SelectableEditor
    {
        public static readonly string[] CardIds =
        {
            "ZMDropdown.Options",
            "ZMDropdown.SubCanvas",
            "ZMDropdown.Interaction"
        };

        private SerializedProperty m_BackgroundImage;
        private SerializedProperty m_CaptionText;
        private SerializedProperty m_ArrowRect;
        private SerializedProperty m_Options;
        private SerializedProperty m_Value;
        private SerializedProperty m_SortingOrder;
        private SerializedProperty m_MaxVisibleOptions;
        private SerializedProperty m_OptionItemHeight;
        private SerializedProperty m_DropdownGap;
        private SerializedProperty m_ScreenPadding;
        private SerializedProperty m_PanelCornerRadius;
        private SerializedProperty m_PanelBackgroundColor;
        private SerializedProperty m_PanelOutlineColor;
        private SerializedProperty m_ItemNormalColor;
        private SerializedProperty m_ItemHoverColor;
        private SerializedProperty m_ItemSelectedColor;
        private SerializedProperty m_ItemTextColor;
        private SerializedProperty m_ItemSelectedTextColor;
        private SerializedProperty m_ItemFontSize;
        private SerializedProperty m_ArrowAnimDuration;
        private SerializedProperty m_EnablePressScale;
        private SerializedProperty m_PressedScale;
        private SerializedProperty m_ScaleDuration;
        private SerializedProperty m_SoundMode;
        private SerializedProperty m_SoundKey;
        private SerializedProperty m_OnValueChanged;

        protected override void OnEnable()
        {
            base.OnEnable();
            m_BackgroundImage = serializedObject.FindProperty("m_BackgroundImage");
            m_CaptionText = serializedObject.FindProperty("m_CaptionText");
            m_ArrowRect = serializedObject.FindProperty("m_ArrowRect");
            m_Options = serializedObject.FindProperty("m_Options");
            m_Value = serializedObject.FindProperty("m_Value");
            m_SortingOrder = serializedObject.FindProperty("m_SortingOrder");
            m_MaxVisibleOptions = serializedObject.FindProperty("m_MaxVisibleOptions");
            m_OptionItemHeight = serializedObject.FindProperty("m_OptionItemHeight");
            m_DropdownGap = serializedObject.FindProperty("m_DropdownGap");
            m_ScreenPadding = serializedObject.FindProperty("m_ScreenPadding");
            m_PanelCornerRadius = serializedObject.FindProperty("m_PanelCornerRadius");
            m_PanelBackgroundColor = serializedObject.FindProperty("m_PanelBackgroundColor");
            m_PanelOutlineColor = serializedObject.FindProperty("m_PanelOutlineColor");
            m_ItemNormalColor = serializedObject.FindProperty("m_ItemNormalColor");
            m_ItemHoverColor = serializedObject.FindProperty("m_ItemHoverColor");
            m_ItemSelectedColor = serializedObject.FindProperty("m_ItemSelectedColor");
            m_ItemTextColor = serializedObject.FindProperty("m_ItemTextColor");
            m_ItemSelectedTextColor = serializedObject.FindProperty("m_ItemSelectedTextColor");
            m_ItemFontSize = serializedObject.FindProperty("m_ItemFontSize");
            m_ArrowAnimDuration = serializedObject.FindProperty("m_ArrowAnimDuration");
            m_EnablePressScale = serializedObject.FindProperty("m_EnablePressScale");
            m_PressedScale = serializedObject.FindProperty("m_PressedScale");
            m_ScaleDuration = serializedObject.FindProperty("m_ScaleDuration");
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
                "✦ ZMUIKit 单 Pass SDF 圆角下拉框",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            int optCount = m_Options != null ? m_Options.arraySize : 0;
            int curVal = optCount > 0 ? Mathf.Clamp(m_Value.intValue, 0, optCount - 1) : 0;
            string optPill = optCount > 0 ? $"{optCount} 个选项 · 当前 #{curVal}" : "暂无选项";

            bool valueChanged = false;
            EditorGUI.BeginChangeCheck();

            // Card 1: Bindings & Options
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "节点绑定与选项数据",
                optPill,
                optCount > 0 ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Muted,
                optCount > 0 ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_BackgroundImage, new GUIContent("主胶囊底框 (ZMImage)"));
                EditorGUILayout.PropertyField(m_CaptionText, new GUIContent("当前选中文本 (ZMText)", "天然支持全彩 Emoji 与阿语 RTL 混排"));
                EditorGUILayout.PropertyField(m_ArrowRect, new GUIContent("旋转指示箭头 (Rect)", "展开/收起时通过 ZMUITickManager 平滑旋转 0° <-> 180°"));

                ZMEditorGUI.DrawSubDivider();
                if (optCount > 0 && !m_Options.hasMultipleDifferentValues)
                {
                    EditorGUILayout.IntSlider(m_Value, 0, optCount - 1, new GUIContent("默认选中索引 (Value)"));
                }
                else
                {
                    EditorGUILayout.PropertyField(m_Value, new GUIContent("默认选中索引 (Value)"));
                }
                EditorGUILayout.PropertyField(m_Options, new GUIContent("下拉选项列表 (Options)"), true);
                EditorGUILayout.PropertyField(m_OnValueChanged, new GUIContent("选项变化回调 (OnValueChanged)"));
            }
            ZMEditorGUI.EndFeatureCard();

            if (EditorGUI.EndChangeCheck())
            {
                valueChanged = true;
            }

            // Card 2: Sub-Canvas Panel & Auto-Flip
            string panelPill = $"Sub-Canvas {m_SortingOrder.intValue} · 最多 {m_MaxVisibleOptions.intValue} 行";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "Sub-Canvas 动静隔离与边缘翻转",
                panelPill,
                ZMEditorGUI.PillTone.Blue,
                ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_SortingOrder, new GUIContent("独立 Sub-Canvas 层级", "自动开启 overrideSorting 与 TexCoord1~3，0 根 Canvas 连带重建"));
                EditorGUILayout.PropertyField(m_MaxVisibleOptions, new GUIContent("最大可见行数", "超出该行数时自动启用内置 ScrollRect + RectMask2D 裁切滚动"));
                EditorGUILayout.PropertyField(m_OptionItemHeight, new GUIContent("单行选项高度 (px)"));
                EditorGUILayout.PropertyField(m_DropdownGap, new GUIContent("主框与面板间距 (px)"));
                EditorGUILayout.PropertyField(m_ScreenPadding, new GUIContent("屏幕安全边距 (px)", "向下展开超出底部安全边距时自动翻转为向上展开"));

                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(m_PanelCornerRadius, new GUIContent("面板 SDF 圆角半径 (px)"));
                EditorGUILayout.PropertyField(m_PanelBackgroundColor, new GUIContent("面板背景色"));
                EditorGUILayout.PropertyField(m_PanelOutlineColor, new GUIContent("面板边框色"));
                EditorGUILayout.PropertyField(m_ItemFontSize, new GUIContent("选项字号"));
                EditorGUILayout.PropertyField(m_ItemNormalColor, new GUIContent("选项默认底色"));
                EditorGUILayout.PropertyField(m_ItemHoverColor, new GUIContent("选项悬停底色"));
                EditorGUILayout.PropertyField(m_ItemSelectedColor, new GUIContent("选项选中底色"));
                EditorGUILayout.PropertyField(m_ItemTextColor, new GUIContent("选项默认字色"));
                EditorGUILayout.PropertyField(m_ItemSelectedTextColor, new GUIContent("选项选中字色"));
                ZMEditorGUI.DrawCardTip("展开时底层自动铺设全屏 ZMEmptyRaycast（0 顶点 / 0 Overdraw）实现点击空白关闭，选项行内部走对象池零 Instantiate/Destroy 复用。");
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 3: Arrow Rotation, Press Scale & Audio
            string interPill = m_EnablePressScale.boolValue
                ? $"箭头 {m_ArrowAnimDuration.floatValue:0.00}s · 缩放 {m_PressedScale.floatValue:0.00}x"
                : $"箭头 {m_ArrowAnimDuration.floatValue:0.00}s · 音效";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[2], target),
                "箭头旋转、按压回弹与音效",
                interPill,
                m_EnablePressScale.boolValue ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Blue,
                m_EnablePressScale.boolValue ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: false))
            {
                EditorGUILayout.PropertyField(m_ArrowAnimDuration, new GUIContent("箭头旋转时长 (秒)", "走 ZMUITickManager 0-Update 平滑旋转"));
                EditorGUILayout.PropertyField(m_EnablePressScale, new GUIContent("启用按压缩放动效"));
                if (m_EnablePressScale.boolValue || m_EnablePressScale.hasMultipleDifferentValues)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(m_PressedScale, new GUIContent("按压缩放比例", "默认 1.05，推荐 1.03 ~ 1.08"));
                    EditorGUILayout.PropertyField(m_ScaleDuration, new GUIContent("缩放过渡时长 (秒)"));
                    EditorGUI.indentLevel--;
                }
                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(m_SoundMode, new GUIContent("交互音效模式"));
                if (m_SoundMode.enumValueIndex == (int)ZMButtonSoundMode.Override || m_SoundMode.hasMultipleDifferentValues)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(m_SoundKey, new GUIContent("自定义音效 Key"));
                    EditorGUI.indentLevel--;
                }
            }
            ZMEditorGUI.EndFeatureCard();

            serializedObject.ApplyModifiedProperties();

            if (valueChanged)
            {
                for (int i = 0; i < targets.Length; i++)
                {
                    if (targets[i] is ZMDropdown dd)
                    {
                        dd.RefreshShownValue();
                        EditorUtility.SetDirty(dd);
                    }
                }
            }
        }
    }
}
