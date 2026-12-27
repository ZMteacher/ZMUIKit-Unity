using UnityEditor;
using UnityEngine;
using ZM.UIKit.Components;
using ZM.UIKit.Core;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A Inspector for <see cref="ZMMarquee"/>.
    /// </summary>
    [CustomEditor(typeof(ZMMarquee), true)]
    [CanEditMultipleObjects]
    public class ZMMarqueeEditor : UnityEditor.Editor
    {
        public static readonly string[] CardIds =
        {
            "ZMMarquee.Bindings",
            "ZMMarquee.Motion",
            "ZMMarquee.Localization"
        };

        private SerializedProperty m_Viewport;
        private SerializedProperty m_Text;
        private SerializedProperty m_ScrollSpeed;
        private SerializedProperty m_EdgePauseDuration;
        private SerializedProperty m_LoopSpacing;
        private SerializedProperty m_ReverseDirection;
        private SerializedProperty m_AutoDetectRtl;
        private SerializedProperty m_CenterWhenIdle;

        private void OnEnable()
        {
            m_Viewport = serializedObject.FindProperty("m_Viewport");
            m_Text = serializedObject.FindProperty("m_Text");
            m_ScrollSpeed = serializedObject.FindProperty("m_ScrollSpeed");
            m_EdgePauseDuration = serializedObject.FindProperty("m_EdgePauseDuration");
            m_LoopSpacing = serializedObject.FindProperty("m_LoopSpacing");
            m_ReverseDirection = serializedObject.FindProperty("m_ReverseDirection");
            m_AutoDetectRtl = serializedObject.FindProperty("m_AutoDetectRtl");
            m_CenterWhenIdle = serializedObject.FindProperty("m_CenterWhenIdle");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 智能超框休眠跑马灯",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            bool isScrolling = target is ZMMarquee m && m.IsScrolling;
            string bindPill = isScrolling ? "超框滚动中" : "空闲休眠 (0 CPU)";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "裁切视口与滚动文本",
                bindPill,
                isScrolling ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Blue,
                isScrolling ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_Viewport, new GUIContent("裁切视口 (RectTransform)", "建议挂载 RectMask2D 进行零 Stencil 裁切"));
                EditorGUILayout.PropertyField(m_Text, new GUIContent("跑马灯文本 (ZMText)"));
                EditorGUILayout.PropertyField(m_CenterWhenIdle, new GUIContent("未超框时居中显示", "未超框静止休眠时采用居中对齐（否则按左/右对齐）"));

                if (ZMEditorGUI.DrawCompactButton("重新检测超框状态"))
                {
                    serializedObject.ApplyModifiedProperties();
                    for (int i = 0; i < targets.Length; i++)
                    {
                        if (targets[i] is ZMMarquee mq)
                        {
                            mq.EvaluateScrollNeed();
                        }
                    }
                    serializedObject.Update();
                }
                ZMEditorGUI.DrawCardTip("未超框时自动从 ZMUITickManager 退订，保持 0 CPU 休眠；仅文本宽度超过视口时按需平滑循环滚动。");
            }
            ZMEditorGUI.EndFeatureCard();

            string motionPill = $"{ZMEditorGUI.FormatNumber(m_ScrollSpeed.floatValue)} px/s · 停顿 {m_EdgePauseDuration.floatValue:0.0}s";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "滚动速度与停顿",
                motionPill,
                ZMEditorGUI.PillTone.Blue,
                ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_ScrollSpeed, new GUIContent("滚动速度 (px/s)", "每秒横向滚动像素速度"));
                EditorGUILayout.PropertyField(m_EdgePauseDuration, new GUIContent("首尾停顿时长 (秒)", "每次循环开始前停留阅读的秒数"));
                EditorGUILayout.PropertyField(m_LoopSpacing, new GUIContent("循环尾距 (px)", "滚动完一整段文本后的额外留白距离"));
                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(m_ReverseDirection, new GUIContent("强制反向滚动", "手动强制从左向右滚动"));
            }
            ZMEditorGUI.EndFeatureCard();

            bool autoRtl = m_AutoDetectRtl.boolValue;
            bool globalDisabled = ZMUIKitSettings.RtlArabicSupport == ZMRtlArabicGlobalPolicy.Disabled;
            string rtlPill = m_AutoDetectRtl.hasMultipleDifferentValues
                ? "多选混合"
                : (autoRtl ? (globalDisabled ? "RTL 镜像(全局未启)" : "RTL 自动反向 ✓") : "默认关闭 · 0 开销");
            ZMEditorGUI.PillTone rtlTone = m_AutoDetectRtl.hasMultipleDifferentValues
                ? ZMEditorGUI.PillTone.Amber
                : (autoRtl ? (globalDisabled ? ZMEditorGUI.PillTone.Amber : ZMEditorGUI.PillTone.Emerald) : ZMEditorGUI.PillTone.Muted);
            ZMEditorGUI.AccentTone rtlAccent = autoRtl
                ? (globalDisabled ? ZMEditorGUI.AccentTone.Amber : ZMEditorGUI.AccentTone.Emerald)
                : ZMEditorGUI.AccentTone.Muted;

            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[2], target),
                "全球化与高级混排 (Localization & Rich Mixing)",
                rtlPill,
                rtlTone,
                rtlAccent,
                defaultExpanded: false))
            {
                EditorGUILayout.PropertyField(
                    m_AutoDetectRtl,
                    new GUIContent("RTL 镜像反向滚动", "默认关闭。开启后在文本处于阿语 RTL 激活状态时自动从左向右反向滚动"));
                if (globalDisabled)
                {
                    ZMEditorGUI.DrawCardTip(
                        "全局 RTL & Arabic Support 当前为关闭。可在 Project Settings -> ZMUIKit 中开启，或将绑定文本的阿语模式设为 ForceOn。",
                        ZMEditorGUI.AccentTone.Muted);
                }
            }
            ZMEditorGUI.EndFeatureCard();

            serializedObject.ApplyModifiedProperties();
        }
    }
}
