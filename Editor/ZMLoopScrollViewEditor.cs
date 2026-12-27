using UnityEditor;
using UnityEngine;
using ZM.UIKit.Components;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A Inspector for <see cref="ZMLoopScrollView"/> presenting modular cards for
    /// virtualized list bindings, multi-template heterogeneous pools, grid constraints,
    /// padding/buffer, and live pool statistics.
    /// </summary>
    [CustomEditor(typeof(ZMLoopScrollView), true)]
    [CanEditMultipleObjects]
    public class ZMLoopScrollViewEditor : UnityEditor.Editor
    {
        public static readonly string[] CardIds =
        {
            "ZMLoopScrollView.Core",
            "ZMLoopScrollView.TemplatesGrid"
        };

        private SerializedProperty m_ScrollRect;
        private SerializedProperty m_ItemTemplate;
        private SerializedProperty m_ItemTemplates;
        private SerializedProperty m_Direction;
        private SerializedProperty m_DefaultItemSize;
        private SerializedProperty m_Spacing;
        private SerializedProperty m_ConstraintCount;
        private SerializedProperty m_CrossAxisSpacing;
        private SerializedProperty m_FixedCrossAxisItemSize;
        private SerializedProperty m_Padding;
        private SerializedProperty m_BufferCount;

        private void OnEnable()
        {
            m_ScrollRect = serializedObject.FindProperty("m_ScrollRect");
            m_ItemTemplate = serializedObject.FindProperty("m_ItemTemplate");
            m_ItemTemplates = serializedObject.FindProperty("m_ItemTemplates");
            m_Direction = serializedObject.FindProperty("m_Direction");
            m_DefaultItemSize = serializedObject.FindProperty("m_DefaultItemSize");
            m_Spacing = serializedObject.FindProperty("m_Spacing");
            m_ConstraintCount = serializedObject.FindProperty("m_ConstraintCount");
            m_CrossAxisSpacing = serializedObject.FindProperty("m_CrossAxisSpacing");
            m_FixedCrossAxisItemSize = serializedObject.FindProperty("m_FixedCrossAxisItemSize");
            m_Padding = serializedObject.FindProperty("m_Padding");
            m_BufferCount = serializedObject.FindProperty("m_BufferCount");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 0-GC 无限循环列表 / 网格 (ZMLoopScrollView)",
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(target, CardIds, false));

            // Card 1: Scroll Container & Main Axis
            bool isVert = m_Direction.enumValueIndex == (int)ZMScrollDirection.Vertical;
            string dirPill = m_Direction.hasMultipleDifferentValues
                ? "多选混合"
                : $"{(isVert ? "垂直滚动" : "水平滚动")} · {ZMEditorGUI.FormatNumber(m_DefaultItemSize.floatValue)}px";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], target),
                "循环列表容器与主轴尺寸",
                dirPill,
                ZMEditorGUI.PillTone.Blue,
                ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_ScrollRect,
                    new GUIContent("关联滚动容器", "当前无限循环列表驱动的 Unity ScrollRect 组件引用"));
                EditorGUILayout.PropertyField(
                    m_ItemTemplate,
                    new GUIContent("默认单模板 (0 号池)", "单模板模式直接绑定此处；配置下方多模板数组时自动按分桶池混排"));
                ZMEditorGUI.DrawSubDivider();
                EditorGUILayout.PropertyField(
                    m_Direction,
                    new GUIContent("滚动方向", "选择垂直滚动列表或水平滚动列表"));
                EditorGUILayout.PropertyField(
                    m_DefaultItemSize,
                    new GUIContent("默认列表项尺寸 (px)", "等高/等宽模式下的主轴像素尺寸（动态不等高可通过 ItemSizeProvider 指定）"));
                EditorGUILayout.PropertyField(
                    m_Spacing,
                    new GUIContent("列表项间距 (px)", "主滚动方向相邻行或列之间的像素间距"));
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 2: Multi-Template Pool & Grid Constraints
            int tplArrayLen = m_ItemTemplates != null ? m_ItemTemplates.arraySize : 0;
            int cols = Mathf.Max(1, m_ConstraintCount.intValue);
            string tplBadge = tplArrayLen > 1
                ? $"多模板混排 · {tplArrayLen} 种"
                : "单模板";
            string gridBadge = cols > 1
                ? $"{cols} {(isVert ? "列网格" : "行网格")}"
                : "单列";
            string card2Pill = m_ItemTemplates.hasMultipleDifferentValues
                ? "多选混合"
                : $"{tplBadge} · {gridBadge} · 缓冲 {m_BufferCount.intValue}";

            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], target),
                "多模板混排池与网格约束",
                card2Pill,
                tplArrayLen > 1 ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Blue,
                tplArrayLen > 1 ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.PropertyField(
                    m_ItemTemplates,
                    new GUIContent("多模板分桶数组", "支持为聊天左/右气泡、系统公告、商品卡片等异构样式配置独立分桶池（配合 ItemTemplateIndexProvider 使用）"),
                    includeChildren: true);
                ZMEditorGUI.DrawSubDivider();

                EditorGUILayout.PropertyField(
                    m_ConstraintCount,
                    new GUIContent("交叉轴列数 / 行数", "垂直滚动时为每行列数，水平滚动时为每列行数（1 为单列列表，大于 1 为网格）"));
                if (m_ConstraintCount.hasMultipleDifferentValues || m_ConstraintCount.intValue > 1)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(
                        m_CrossAxisSpacing,
                        new GUIContent("交叉轴网格间距 (px)", "多列/多行网格模式下同组元素之间的像素间距"));
                    EditorGUILayout.PropertyField(
                        m_FixedCrossAxisItemSize,
                        new GUIContent("固定交叉轴项尺寸 (0=自动拉伸)", "0 时按视口可用宽度/高度等分拉伸；>0 时保持固定像素尺寸并按内边距居中排布"));
                    EditorGUI.indentLevel--;
                }

                EditorGUILayout.PropertyField(
                    m_Padding,
                    new GUIContent("四向内边距", "内容区域左、右、上、下内边距"),
                    includeChildren: true);
                EditorGUILayout.PropertyField(
                    m_BufferCount,
                    new GUIContent("可视区外预缓冲组数", "视口首尾额外保留的缓冲行/列数，防止快速滑动时出现空白闪烁"));

                if (target is ZMLoopScrollView scroll)
                {
                    ZMEditorGUI.DrawCardTip(
                        $"运行态统计：模板数 {scroll.TemplateCount} ｜ 数据总数 {scroll.ItemCount} ｜ 活跃节点 {scroll.ActiveItemCount} ｜ 复用池缓存 {scroll.PooledItemCount}（支持 AppendItems / UpdateItemSize 零闪烁增量更新）");
                }
            }
            ZMEditorGUI.EndFeatureCard();

            serializedObject.ApplyModifiedProperties();
        }
    }
}
