using UnityEditor;
using UnityEditor.UI;
using UnityEngine;
using ZM.UIKit.Components;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Clean Scheme A Inspector for <see cref="ZMEmptyRaycast"/> placing Unity's native
    /// Raycast Target and 4-direction Raycast Padding (Left, Bottom, Right, Top) on top,
    /// followed by the ZMUIKit zero-vertex hitbox status card below.
    /// </summary>
    [CustomEditor(typeof(ZMEmptyRaycast), true)]
    [CanEditMultipleObjects]
    public class ZMEmptyRaycastEditor : GraphicEditor
    {
        public static readonly string[] CardIds = { "ZMEmptyRaycast.Hitbox" };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ZMEditorGUI.BeginNativeSection("Unity 原生 Graphic 射线属性");
            RaycastControlsGUI();
            ZMEditorGUI.EndNativeSection();

            serializedObject.ApplyModifiedProperties();

            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner("✦ ZMUIKit 透明点击热区");

            bool raycastOn = m_RaycastTarget != null && (m_RaycastTarget.hasMultipleDifferentValues || m_RaycastTarget.boolValue);
            string pill = m_RaycastTarget != null && m_RaycastTarget.hasMultipleDifferentValues
                ? "多选混合"
                : (raycastOn ? "0 顶点 · 0 Overdraw" : "射线已关闭");
            ZMEditorGUI.PillTone pillTone = raycastOn ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Muted;
            ZMEditorGUI.AccentTone accent = raycastOn ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Muted;

            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "透明点击热区 (零网格顶点)",
                pill,
                pillTone,
                accent,
                defaultExpanded: true))
            {
                ZMEditorGUI.DrawKeyValueRow(
                    "网格渲染开销",
                    "0 顶点 · 0 DrawCall · 0 Overdraw",
                    ZMEditorGUI.PillTone.Emerald);
                ZMEditorGUI.DrawKeyValueRow(
                    "当前射线检测状态",
                    m_RaycastTarget != null && m_RaycastTarget.hasMultipleDifferentValues
                        ? "多选混合"
                        : (raycastOn ? "已开启接收点击" : "已关闭"),
                    m_RaycastTarget != null && m_RaycastTarget.hasMultipleDifferentValues
                        ? ZMEditorGUI.PillTone.Amber
                        : (raycastOn ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Muted));
                ZMEditorGUI.DrawCardTip(
                    "不生成任何网格顶点（0 DrawCall、0 GPU Overdraw），专用于透明热区扩展。直接在上方 Unity 原生 Raycast Padding 设置左/下/右/上四向边距（负值外扩，正值内缩）。");
            }
            ZMEditorGUI.EndFeatureCard();
        }
    }
}
