using UnityEditor;
using UnityEngine;
using ZM.UIKit.Components;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A Inspector for <see cref="ZMProgressBar"/> presenting modular Chinese cards for
    /// visual bindings, dual-layer catch-up buffer mode, SDF low-progress anti-deformation, and 0-GC text format.
    /// </summary>
    [CustomEditor(typeof(ZMProgressBar), true)]
    [CanEditMultipleObjects]
    public class ZMProgressBarEditor : UnityEditor.Editor
    {
        public static readonly string[] CardIds =
        {
            "ZMProgressBar.Bindings",
            "ZMProgressBar.SliderDrag",
            "ZMProgressBar.Buffer",
            "ZMProgressBar.SdfText"
        };

        private SerializedProperty m_BackgroundImage;
        private SerializedProperty m_FillImage;
        private SerializedProperty m_BufferImage;
        private SerializedProperty m_ValueText;
        private SerializedProperty m_MinValue;
        private SerializedProperty m_Value;
        private SerializedProperty m_MaxValue;
        private SerializedProperty m_BufferMode;
        private SerializedProperty m_SmoothDuration;
        private SerializedProperty m_BufferHoldDelay;
        private SerializedProperty m_BufferCatchUpSpeed;
        private SerializedProperty m_ProtectLowProgressRadius;
        private SerializedProperty m_BaseCornerRadius;
        private SerializedProperty m_TextFormat;
        private SerializedProperty m_InteractableDrag;
        private SerializedProperty m_HandleRect;
        private SerializedProperty m_WholeNumbers;
        private SerializedProperty m_HandlePressScale;
        private SerializedProperty m_HandleScaleDuration;
        private SerializedProperty m_OnValueChanged;

        private void OnEnable()
        {
            m_BackgroundImage = serializedObject.FindProperty("m_BackgroundImage");
            m_FillImage = serializedObject.FindProperty("m_FillImage");
            m_BufferImage = serializedObject.FindProperty("m_BufferImage");
            m_ValueText = serializedObject.FindProperty("m_ValueText");
            m_MinValue = serializedObject.FindProperty("m_MinValue");
            m_Value = serializedObject.FindProperty("m_Value");
            m_MaxValue = serializedObject.FindProperty("m_MaxValue");
            m_BufferMode = serializedObject.FindProperty("m_BufferMode");
            m_SmoothDuration = serializedObject.FindProperty("m_SmoothDuration");
            m_BufferHoldDelay = serializedObject.FindProperty("m_BufferHoldDelay");
            m_BufferCatchUpSpeed = serializedObject.FindProperty("m_BufferCatchUpSpeed");
            m_ProtectLowProgressRadius = serializedObject.FindProperty("m_ProtectLowProgressRadius");
            m_BaseCornerRadius = serializedObject.FindProperty("m_BaseCornerRadius");
            m_TextFormat = serializedObject.FindProperty("m_TextFormat");
            m_InteractableDrag = serializedObject.FindProperty("m_InteractableDrag");
            m_HandleRect = serializedObject.FindProperty("m_HandleRect");
            m_WholeNumbers = serializedObject.FindProperty("m_WholeNumbers");
            m_HandlePressScale = serializedObject.FindProperty("m_HandlePressScale");
            m_HandleScaleDuration = serializedObject.FindProperty("m_HandleScaleDuration");
            m_OnValueChanged = serializedObject.FindProperty("m_OnValueChanged");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 单 Pass SDF 防变形进度条",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            // Card 1: Bindings & Value
            float minV = m_MinValue.floatValue;
            float maxV = Mathf.Max(minV + 0.0001f, m_MaxValue.floatValue);
            int pct = Mathf.RoundToInt(Mathf.Clamp01((m_Value.floatValue - minV) / (maxV - minV)) * 100f);
            string valPill = $"{ZMEditorGUI.FormatNumber(m_Value.floatValue)} / {ZMEditorGUI.FormatNumber(maxV)} ({pct}%)";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "节点绑定与当前数值",
                valPill,
                ZMEditorGUI.PillTone.Blue,
                ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_BackgroundImage, new GUIContent("背景底条 (ZMImage)"));
                EditorGUILayout.PropertyField(m_FillImage, new GUIContent("主填充条 (ZMImage)"));
                EditorGUILayout.PropertyField(m_BufferImage, new GUIContent("追赶缓冲条 (ZMImage)", "双层扣血白条或增益预览底条（可选）"));
                EditorGUILayout.PropertyField(m_ValueText, new GUIContent("数值文本 (ZMText)", "0-GC SetCharArray 自动联动刷新（可选）"));

                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(m_MinValue, new GUIContent("最小值 (MinValue)"));
                EditorGUILayout.PropertyField(m_MaxValue, new GUIContent("最大值 (MaxValue)"));
                EditorGUILayout.Slider(m_Value, minV, maxV, new GUIContent("当前数值 (Value)"));
                EditorGUILayout.PropertyField(m_OnValueChanged, new GUIContent("进度变化回调 (OnValueChanged)"));
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 2: Interactive Slider Drag Mode (header-integrated toggle card)
            bool hasHandle = m_HandleRect.objectReferenceValue != null;
            string sliderPill = hasHandle
                ? (m_WholeNumbers.boolValue ? "可拖拽滑条 · 含把手 · 整数" : "可拖拽滑条 · 含把手")
                : (m_WholeNumbers.boolValue ? "可拖拽滑条 · 整数步进" : "可拖拽滑条");
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "滑块拖拽交互 (Slider 模式)",
                m_InteractableDrag,
                enabledPillText: sliderPill,
                enabledPillTone: ZMEditorGUI.PillTone.Emerald,
                disabledPillText: "只读进度条",
                enabledAccentTone: ZMEditorGUI.AccentTone.Emerald))
            {
                EditorGUILayout.PropertyField(m_HandleRect, new GUIContent("滑块把手 (Handle)", "自动跟随当前归一化进度定位，按住拖拽时支持 Q 弹放大回弹"));
                EditorGUILayout.PropertyField(m_WholeNumbers, new GUIContent("整数档位步进 (整数)", "拖拽与赋值自动按整数档位吸附"));
                EditorGUILayout.PropertyField(m_HandlePressScale, new GUIContent("拖拽把手放大倍数", "按住拖拽时把手 Q 弹放大比例，默认 1.15x"));
                EditorGUILayout.PropertyField(m_HandleScaleDuration, new GUIContent("把手缩放回弹时长 (秒)", "走 ZMUITickManager 0-Update 平滑回弹"));
                ZMEditorGUI.DrawCardTip("开启后轨道可直接点击或拖拽调值，并 0-GC 联动 ZMZeroGcFormatter 实时刷新数值文本（请确保底条 raycastTarget = true）。");
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 3: Dual-Layer Buffer Mode
            ZMProgressBufferMode mode = (ZMProgressBufferMode)m_BufferMode.enumValueIndex;
            string modePill = mode switch
            {
                ZMProgressBufferMode.DamageCatchUp => $"扣血追赶 · 停留 {m_BufferHoldDelay.floatValue:0.00}s",
                ZMProgressBufferMode.GainPreview => $"增益预览 · {m_SmoothDuration.floatValue:0.00}s",
                _ => $"单层平滑 · {m_SmoothDuration.floatValue:0.00}s"
            };
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[2], target),
                "双层追赶缓冲与跨级动画",
                modePill,
                mode != ZMProgressBufferMode.None ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Blue,
                mode != ZMProgressBufferMode.None ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_BufferMode, new GUIContent("缓冲模式", "支持无缓冲、扣血延迟追赶、增益先行预览三种商业手感"));
                EditorGUILayout.PropertyField(m_SmoothDuration, new GUIContent("主条平滑时长 (秒)", "单层平滑或增益追赶模式下的过渡时间"));
                if (mode == ZMProgressBufferMode.DamageCatchUp || m_BufferMode.hasMultipleDifferentValues)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(m_BufferHoldDelay, new GUIContent("缓冲停留延迟 (秒)", "扣血后白/黄缓冲条停留多久再开始平滑追赶"));
                    EditorGUILayout.PropertyField(m_BufferCatchUpSpeed, new GUIContent("缓冲追赶速度 (条/秒)", "缓冲条追赶主条的归一化速度"));
                    EditorGUI.indentLevel--;
                }
                ZMEditorGUI.DrawCardTip("支持 PlayCrossLevel(levelUps, targetNormalized) 跨级连续滚动经验条，全程由 ZMUITickManager 按需驱动（0 Update）。");
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 4: Low-Progress SDF Protection & 0-GC Text
            string sdfPill = m_ProtectLowProgressRadius.boolValue
                ? $"圆角保护 R={ZMEditorGUI.FormatNumber(m_BaseCornerRadius.floatValue)} · 0-GC"
                : "未开启圆角保护";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[3], target),
                "低进度防变形 SDF 与 0-GC 文本",
                sdfPill,
                m_ProtectLowProgressRadius.boolValue ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Muted,
                m_ProtectLowProgressRadius.boolValue ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(m_ProtectLowProgressRadius, new GUIContent("启用低进度圆角自适应保护", "按当前填充像素宽度自动夹紧 SDF 圆角半径，1%~5% 极低血量依然圆润锐利"));
                if (m_ProtectLowProgressRadius.boolValue || m_ProtectLowProgressRadius.hasMultipleDifferentValues)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(m_BaseCornerRadius, new GUIContent("标准圆角半径 (px)", "进度条正常宽度下的目标圆角半径"));
                    EditorGUI.indentLevel--;
                }
                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(m_TextFormat, new GUIContent("0-GC 数值显示格式", "底层复用 ZMZeroGcFormatter + SetCharArray 零堆分配刷新"));
            }
            ZMEditorGUI.EndFeatureCard();

            serializedObject.ApplyModifiedProperties();
        }
    }
}
