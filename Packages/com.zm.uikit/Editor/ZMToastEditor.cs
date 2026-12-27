using UnityEditor;
using UnityEngine;
using ZM.UIKit.Components;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A Inspector for <see cref="ZMToast"/>.
    /// </summary>
    [CustomEditor(typeof(ZMToast), true)]
    [CanEditMultipleObjects]
    public class ZMToastEditor : UnityEditor.Editor
    {
        public static readonly string[] CardIds =
        {
            "ZMToast.Queue",
            "ZMToast.Motion"
        };

        private SerializedProperty m_DeduplicateMerge;
        private SerializedProperty m_MaxVisibleCount;
        private SerializedProperty m_DefaultDuration;
        private SerializedProperty m_FadeOutDuration;
        private SerializedProperty m_BaseAnchorY;
        private SerializedProperty m_StackSpacing;
        private SerializedProperty m_StackLerpSpeed;
        private SerializedProperty m_MergePulseScale;
        private SerializedProperty m_MaxWidth;
        private SerializedProperty m_FontAsset;

        private void OnEnable()
        {
            m_DeduplicateMerge = serializedObject.FindProperty("m_DeduplicateMerge");
            m_MaxVisibleCount = serializedObject.FindProperty("m_MaxVisibleCount");
            m_DefaultDuration = serializedObject.FindProperty("m_DefaultDuration");
            m_FadeOutDuration = serializedObject.FindProperty("m_FadeOutDuration");
            m_BaseAnchorY = serializedObject.FindProperty("m_BaseAnchorY");
            m_StackSpacing = serializedObject.FindProperty("m_StackSpacing");
            m_StackLerpSpeed = serializedObject.FindProperty("m_StackLerpSpeed");
            m_MergePulseScale = serializedObject.FindProperty("m_MergePulseScale");
            m_MaxWidth = serializedObject.FindProperty("m_MaxWidth");
            m_FontAsset = serializedObject.FindProperty("m_FontAsset");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 零 GC 飘字与防刷屏队列",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            string queuePill = m_DeduplicateMerge.boolValue
                ? $"防刷屏合并 · 上限 {m_MaxVisibleCount.intValue} 条"
                : $"独立队列 · 上限 {m_MaxVisibleCount.intValue} 条";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "对象池队列与防刷屏合并",
                queuePill,
                m_DeduplicateMerge.boolValue ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Blue,
                m_DeduplicateMerge.boolValue ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_DeduplicateMerge, new GUIContent("启用重复文案防刷屏合并", "相同文案自动刷新倒计时、Q弹放大并 0-GC 叠加 ×N 角标"));
                EditorGUILayout.PropertyField(m_MaxVisibleCount, new GUIContent("同屏最大展示条数", "超出上限时自动加速顶出最旧的一条"));
                EditorGUILayout.PropertyField(m_DefaultDuration, new GUIContent("默认停留时长 (秒)"));
                EditorGUILayout.PropertyField(m_FadeOutDuration, new GUIContent("淡出时长 (秒)"));

                if (target is ZMToast toast)
                {
                    ZMEditorGUI.DrawCardTip($"运行态对象池：活跃 {toast.ActiveCount} 条 ｜ 池缓存 {toast.PooledCount} 条（队列清空后自动退订 Tick，空闲 0 CPU 开销）。");
                }
            }
            ZMEditorGUI.EndFeatureCard();

            string motionPill = $"间距 {ZMEditorGUI.FormatNumber(m_StackSpacing.floatValue)}px · 脉冲 {m_MergePulseScale.floatValue:0.00}x";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "堆叠排版与动效参数",
                motionPill,
                ZMEditorGUI.PillTone.Blue,
                ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: false))
            {
                EditorGUILayout.PropertyField(m_BaseAnchorY, new GUIContent("起始锚点高度 Y (px)"));
                EditorGUILayout.PropertyField(m_StackSpacing, new GUIContent("多条堆叠间距 (px)"));
                EditorGUILayout.PropertyField(m_StackLerpSpeed, new GUIContent("上浮插值速度"));
                EditorGUILayout.PropertyField(m_MergePulseScale, new GUIContent("合并 Q 弹放大倍数", "默认 1.12 倍"));
                EditorGUILayout.PropertyField(m_MaxWidth, new GUIContent("单条最大宽度 (px)"));
                EditorGUILayout.PropertyField(m_FontAsset, new GUIContent("指定字体资产 (可选)", "留空自动继承场景 CJK 字体"));
            }
            ZMEditorGUI.EndFeatureCard();

            serializedObject.ApplyModifiedProperties();
        }
    }
}
