using UnityEditor;
using UnityEditor.UI;
using UnityEngine;
using ZM.UIKit.Components;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Custom inspector for <see cref="ZMButton"/> preserving the full native Unity Button inspector
    /// while rendering ZMUIKit commercial interaction cards and SceneView Gizmos for native
    /// <see cref="UnityEngine.UI.Graphic.raycastPadding"/>.
    /// </summary>
    [CustomEditor(typeof(ZMButton), true)]
    [CanEditMultipleObjects]
    public class ZMButtonEditor : ButtonEditor
    {
        public static readonly string[] CardIds =
        {
            "ZMButton.PressAudio",
            "ZMButton.CooldownDrag",
            "ZMButton.LongPress",
            "ZMButton.DoubleClick"
        };

        private SerializedProperty m_CooldownOverride;
        private SerializedProperty m_EnableDoubleClick;
        private SerializedProperty m_DoubleClickInterval;
        private SerializedProperty m_EnableLongPress;
        private SerializedProperty m_LongPressThreshold;
        private SerializedProperty m_LongPressRepeat;
        private SerializedProperty m_RepeatInitialInterval;
        private SerializedProperty m_RepeatMinInterval;
        private SerializedProperty m_RepeatAccelFactor;
        private SerializedProperty m_CancelDragThresholdMm;
        private SerializedProperty m_PassDragToParentScroll;
        private SerializedProperty m_EnablePressScale;
        private SerializedProperty m_PressedScale;
        private SerializedProperty m_ScaleDuration;
        private SerializedProperty m_SoundMode;
        private SerializedProperty m_SoundKey;

        protected override void OnEnable()
        {
            base.OnEnable();
            m_CooldownOverride = serializedObject.FindProperty("m_CooldownOverride");
            m_EnableDoubleClick = serializedObject.FindProperty("m_EnableDoubleClick");
            m_DoubleClickInterval = serializedObject.FindProperty("m_DoubleClickInterval");
            m_EnableLongPress = serializedObject.FindProperty("m_EnableLongPress");
            m_LongPressThreshold = serializedObject.FindProperty("m_LongPressThreshold");
            m_LongPressRepeat = serializedObject.FindProperty("m_LongPressRepeat");
            m_RepeatInitialInterval = serializedObject.FindProperty("m_RepeatInitialInterval");
            m_RepeatMinInterval = serializedObject.FindProperty("m_RepeatMinInterval");
            m_RepeatAccelFactor = serializedObject.FindProperty("m_RepeatAccelFactor");
            m_CancelDragThresholdMm = serializedObject.FindProperty("m_CancelDragThresholdMm");
            m_PassDragToParentScroll = serializedObject.FindProperty("m_PassDragToParentScroll");
            m_EnablePressScale = serializedObject.FindProperty("m_EnablePressScale");
            m_PressedScale = serializedObject.FindProperty("m_PressedScale");
            m_ScaleDuration = serializedObject.FindProperty("m_ScaleDuration");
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
                "✦ ZMUIKit 商业交互扩展",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            // Card 1: Press Scale & Click Audio
            string pressAudioPill = BuildPressAudioSummary(out ZMEditorGUI.PillTone pressPillTone, out ZMEditorGUI.AccentTone pressAccent);
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "按压缩放与点击音效",
                pressAudioPill,
                pressPillTone,
                pressAccent,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_EnablePressScale,
                    new GUIContent("启用按压缩放动效", "按下时平滑缩放至目标比例，松开或滑出后自动回弹至初始大小"));
                if (m_EnablePressScale.hasMultipleDifferentValues || m_EnablePressScale.boolValue)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(
                        m_PressedScale,
                        new GUIContent("按压缩放比例", "按下时的目标缩放倍数（默认 1.05 表示按下放大至 1.05 倍，松开回弹至 1.0）"));
                    EditorGUILayout.PropertyField(
                        m_ScaleDuration,
                        new GUIContent("缩放过渡时长 (秒)", "按压放大与松开回弹动画的过渡时间"));
                    EditorGUI.indentLevel--;
                }

                ZMEditorGUI.DrawSubDivider();

                EditorGUILayout.PropertyField(
                    m_SoundMode,
                    new GUIContent("点击音效模式", "选择使用全局默认按钮音效、自定义音效 Key 或静音"));
                if (m_SoundMode.hasMultipleDifferentValues || m_SoundMode.enumValueIndex == (int)ZMButtonSoundMode.Override)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(
                        m_SoundKey,
                        new GUIContent("点击音效 Key", "自定义音效键名，通过 IUIAudioPlayer 解耦播放，不硬引用 AudioClip"));
                    EditorGUI.indentLevel--;
                }
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 2: Anti-Spam Cooldown & Scroll Pass-Through
            string cdPill = BuildCooldownDragSummary(out ZMEditorGUI.PillTone cdPillTone, out ZMEditorGUI.AccentTone cdAccent);
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "防连点冷却与滑动穿透",
                cdPill,
                cdPillTone,
                cdAccent,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_CooldownOverride,
                    new GUIContent("点击冷却时间 (秒)", "防连点冷却时长：负值继承全局默认冷却（0.25秒）；0 表示关闭防连点"));

                ZMEditorGUI.DrawSubDivider();

                EditorGUILayout.PropertyField(
                    m_CancelDragThresholdMm,
                    new GUIContent("防误触滑动阈值 (毫米)", "基于物理屏幕 DPI 计算，手指滑动超过该毫米距离自动取消点击"));
                EditorGUILayout.PropertyField(
                    m_PassDragToParentScroll,
                    new GUIContent("拖拽透传给父级滚动列表", "按钮位于 ScrollRect 内时自动将滑动事件透传给父容器，避免卡死列表滑动"));
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 3: Long Press & Accelerating Repeat (header-integrated toggle, auto-collapses when off)
            string longPressPill = m_LongPressRepeat.boolValue
                ? $"延迟 {m_LongPressThreshold.floatValue:0.00}s · 加速连发"
                : $"延迟 {m_LongPressThreshold.floatValue:0.00}s";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[2], target),
                "长按触发与加速连发",
                m_EnableLongPress,
                longPressPill,
                ZMEditorGUI.PillTone.Emerald,
                "未启用",
                ZMEditorGUI.AccentTone.Emerald))
            {
                using (new EditorGUI.DisabledScope(!m_EnableLongPress.boolValue && !m_EnableLongPress.hasMultipleDifferentValues))
                {
                    EditorGUILayout.PropertyField(
                        m_LongPressThreshold,
                        new GUIContent("长按触发延迟 (秒)", "持续按下超过该时长后触发 OnLongPressStart 事件"));
                    EditorGUILayout.PropertyField(
                        m_LongPressRepeat,
                        new GUIContent("启用加速连发", "长按触发后按间隔持续派发 OnLongPressRepeat 计数事件"));
                    if (m_LongPressRepeat.hasMultipleDifferentValues || m_LongPressRepeat.boolValue)
                    {
                        EditorGUI.indentLevel++;
                        EditorGUILayout.PropertyField(
                            m_RepeatInitialInterval,
                            new GUIContent("初始连发间隔 (秒)", "长按进入连发阶段时的起始触发间隔"));
                        EditorGUILayout.PropertyField(
                            m_RepeatMinInterval,
                            new GUIContent("最短连发间隔 (秒)", "连发加速后的最小触发间隔下限"));
                        EditorGUILayout.PropertyField(
                            m_RepeatAccelFactor,
                            new GUIContent("连发加速系数", "每次连发后间隔乘以该系数（0.1 ~ 1.0，越小加速越快）"));
                        EditorGUI.indentLevel--;
                    }
                }
                ZMEditorGUI.DrawCardTip("按需注册 Tick 驱动长按计时，平时 0 Update 开销；运行时通过 OnLongPressStart / OnLongPressRepeat / OnLongPressEnd 监听。");
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 4: Double Click (header-integrated toggle, auto-collapses when off)
            string doubleClickPill = $"判定 {m_DoubleClickInterval.floatValue:0.00}s";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[3], target),
                "双击触发交互",
                m_EnableDoubleClick,
                doubleClickPill,
                ZMEditorGUI.PillTone.Emerald,
                "未启用",
                ZMEditorGUI.AccentTone.Emerald))
            {
                using (new EditorGUI.DisabledScope(!m_EnableDoubleClick.boolValue && !m_EnableDoubleClick.hasMultipleDifferentValues))
                {
                    EditorGUILayout.PropertyField(
                        m_DoubleClickInterval,
                        new GUIContent("双击判定间隔 (秒)", "两次点击被识别为双击的最大时间间隔"));
                }
                ZMEditorGUI.DrawCardTip("在判定间隔内连续点击两次将触发 OnDoubleClick 事件。");
            }
            ZMEditorGUI.EndFeatureCard();

            serializedObject.ApplyModifiedProperties();
        }

        private string BuildPressAudioSummary(out ZMEditorGUI.PillTone pillTone, out ZMEditorGUI.AccentTone accent)
        {
            if (m_EnablePressScale.hasMultipleDifferentValues)
            {
                pillTone = ZMEditorGUI.PillTone.Amber;
                accent = ZMEditorGUI.AccentTone.Amber;
                return "多选混合";
            }

            bool scaleOn = m_EnablePressScale.boolValue;
            ZMButtonSoundMode soundMode = (ZMButtonSoundMode)m_SoundMode.enumValueIndex;

            if (scaleOn)
            {
                float s = m_PressedScale.floatValue;
                string dir = s > 1.001f ? "放大" : (s < 0.999f ? "缩小" : "等比");
                string baseStr = $"{dir} {s:0.00}x · {m_ScaleDuration.floatValue:0.00}s";
                if (soundMode == ZMButtonSoundMode.Override && !string.IsNullOrEmpty(m_SoundKey.stringValue))
                {
                    baseStr += " · 音效";
                }
                else if (soundMode == ZMButtonSoundMode.Mute)
                {
                    baseStr += " · 静音";
                }

                pillTone = ZMEditorGUI.PillTone.Emerald;
                accent = ZMEditorGUI.AccentTone.Emerald;
                return baseStr;
            }

            if (soundMode == ZMButtonSoundMode.Override)
            {
                pillTone = ZMEditorGUI.PillTone.Blue;
                accent = ZMEditorGUI.AccentTone.Blue;
                return string.IsNullOrEmpty(m_SoundKey.stringValue) ? "自定义音效" : $"音效 · {m_SoundKey.stringValue}";
            }

            if (soundMode == ZMButtonSoundMode.Default)
            {
                pillTone = ZMEditorGUI.PillTone.Blue;
                accent = ZMEditorGUI.AccentTone.Blue;
                return "默认音效";
            }

            pillTone = ZMEditorGUI.PillTone.Muted;
            accent = ZMEditorGUI.AccentTone.Muted;
            return "未启用";
        }

        private string BuildCooldownDragSummary(out ZMEditorGUI.PillTone pillTone, out ZMEditorGUI.AccentTone accent)
        {
            if (m_CooldownOverride.hasMultipleDifferentValues || m_PassDragToParentScroll.hasMultipleDifferentValues)
            {
                pillTone = ZMEditorGUI.PillTone.Amber;
                accent = ZMEditorGUI.AccentTone.Amber;
                return "多选混合";
            }

            float cd = m_CooldownOverride.floatValue;
            string cdPart = cd < 0f
                ? "全局CD"
                : (cd <= 0.0001f ? "无冷却" : $"CD {cd:0.00}s");

            bool passScroll = m_PassDragToParentScroll.boolValue;
            string summary = passScroll ? $"{cdPart} · 列表透传" : cdPart;

            bool active = cd != 0f || passScroll;
            pillTone = active ? ZMEditorGUI.PillTone.Blue : ZMEditorGUI.PillTone.Muted;
            accent = active ? ZMEditorGUI.AccentTone.Blue : ZMEditorGUI.AccentTone.Muted;
            return summary;
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void DrawZMButtonHitPaddingGizmo(ZMButton button, GizmoType gizmoType)
        {
            if (button == null) return;
            UnityEngine.UI.Graphic g = button.targetGraphic != null ? button.targetGraphic : button.GetComponent<UnityEngine.UI.Graphic>();
            if (g == null || !g.raycastTarget || g.raycastPadding == Vector4.zero) return;
            DrawNativeRaycastPaddingRect(g.rectTransform, g.raycastPadding);
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void DrawZMEmptyRaycastHitPaddingGizmo(ZMEmptyRaycast empty, GizmoType gizmoType)
        {
            if (empty == null || !empty.raycastTarget) return;
            DrawNativeRaycastPaddingRect(empty.rectTransform, empty.raycastPadding);
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void DrawZMImageHitPaddingGizmo(ZMImage image, GizmoType gizmoType)
        {
            if (image == null || !image.raycastTarget || image.raycastPadding == Vector4.zero) return;
            DrawNativeRaycastPaddingRect(image.rectTransform, image.raycastPadding);
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void DrawZMRawImageHitPaddingGizmo(ZMRawImage rawImage, GizmoType gizmoType)
        {
            if (rawImage == null || !rawImage.raycastTarget || rawImage.raycastPadding == Vector4.zero) return;
            DrawNativeRaycastPaddingRect(rawImage.rectTransform, rawImage.raycastPadding);
        }

        private static void DrawNativeRaycastPaddingRect(RectTransform rt, Vector4 raycastPadding)
        {
            if (rt == null) return;

            Rect rect = rt.rect;
            float xMin = rect.xMin + raycastPadding.x;
            float yMin = rect.yMin + raycastPadding.y;
            float xMax = rect.xMax - raycastPadding.z;
            float yMax = rect.yMax - raycastPadding.w;

            Matrix4x4 localToWorld = rt.localToWorldMatrix;
            Vector3 bl = localToWorld.MultiplyPoint3x4(new Vector3(xMin, yMin, 0f));
            Vector3 tl = localToWorld.MultiplyPoint3x4(new Vector3(xMin, yMax, 0f));
            Vector3 tr = localToWorld.MultiplyPoint3x4(new Vector3(xMax, yMax, 0f));
            Vector3 br = localToWorld.MultiplyPoint3x4(new Vector3(xMax, yMin, 0f));

            Color prev = Handles.color;
            Handles.color = new Color(0.15f, 0.95f, 0.35f, 0.95f);
            const float dashSize = 4f;
            Handles.DrawDottedLine(bl, tl, dashSize);
            Handles.DrawDottedLine(tl, tr, dashSize);
            Handles.DrawDottedLine(tr, br, dashSize);
            Handles.DrawDottedLine(br, bl, dashSize);
            Handles.color = prev;
        }
    }
}
