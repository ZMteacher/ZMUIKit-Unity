using UnityEditor;
using UnityEngine;
using ZM.UIKit.Core;
using ZM.UIKit.Diagnostics;
using ZM.UIKit.SPI;
using ZM.UIKit.Synergy;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Scheme A localized Chinese Inspectors for zero-config synergy &amp; diagnostics components:
    /// <see cref="ZMWindowVisibilityScope"/>, <see cref="ZMWindowAssetScope"/>,
    /// <see cref="ZMUIRaycastVisualizer"/>, and <see cref="ZMRaycastHitboxOverlay"/>.
    /// </summary>
    [CustomEditor(typeof(ZMWindowVisibilityScope))]
    [CanEditMultipleObjects]
    public sealed class ZMWindowVisibilityScopeEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var scope = (ZMWindowVisibilityScope)target;
            ZMEditorGUI.DrawBrandBanner("✦ ZMUIKit 窗口显隐协同作用域");

            bool visible = scope.IsWindowVisible;
            string pill = visible ? $"可见 · {scope.ObserverCount} 观察者" : $"已挂起 · {scope.ObserverCount} 观察者";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey("ZMWindowVisibilityScope.State", target),
                "窗口生命周期与子组件协同",
                pill,
                visible ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Amber,
                visible ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Amber,
                defaultExpanded: true))
            {
                ZMEditorGUI.DrawKeyValueRow(
                    "当前窗口显隐状态",
                    visible ? "可见 (活跃)" : "隐藏 (已挂起)",
                    visible ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Amber);
                ZMEditorGUI.DrawKeyValueRow(
                    "已注册子组件观察者",
                    $"{scope.ObserverCount} 个",
                    ZMEditorGUI.PillTone.Blue);
                ZMEditorGUI.DrawCardTip(
                    "挂载在窗口根节点后，当宿主 UI 框架执行伪隐藏（不调用 SetActive(false)）时，自动挂起并恢复子节点 ZMText 打字机、ZMButton 长按与 ZMLoopScrollView 惯性滚动。");
            }
            ZMEditorGUI.EndFeatureCard();
        }
    }

    [CustomEditor(typeof(ZMWindowAssetScope))]
    [CanEditMultipleObjects]
    public sealed class ZMWindowAssetScopeEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var scope = (ZMWindowAssetScope)target;
            ZMEditorGUI.DrawBrandBanner("✦ ZMUIKit 窗口动态资源作用域");

            int count = scope.TrackedCount;
            string pill = count > 0 ? $"托管 {count} 句柄" : "待机 · 0 句柄";
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey("ZMWindowAssetScope.State", target),
                "异步资源句柄生命周期托管",
                pill,
                count > 0 ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Blue,
                count > 0 ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                ZMEditorGUI.DrawKeyValueRow(
                    "当前托管动态资源句柄数",
                    $"{count} 个",
                    count > 0 ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Blue);
                ZMEditorGUI.DrawCardTip(
                    "挂载在窗口根节点后，子节点 ZMImage / ZMRawImage / ZMText 异步加载的图集与字体句柄将自动绑定本窗口生命周期，销毁或回收时统一释放，杜绝引用计数泄漏。");
            }
            ZMEditorGUI.EndFeatureCard();
        }
    }

    [CustomEditor(typeof(ZMUIRaycastVisualizer))]
    [CanEditMultipleObjects]
    public sealed class ZMUIRaycastVisualizerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            ZMEditorGUI.DrawBrandBanner("✦ ZMUIKit 点击热区 Gizmo 诊断器");

            bool current = ZMUIKitSettings.ShowRaycastHitboxes;
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey("ZMUIRaycastVisualizer.Toggle", target),
                "全局显示实时点击热区",
                current,
                out bool next,
                "实时显示中",
                ZMEditorGUI.PillTone.Emerald,
                "已关闭 · 0 开销",
                ZMEditorGUI.AccentTone.Emerald))
            {
                ZMEditorGUI.DrawCardTip(
                    "在 Scene 视图与 Game 视图下以绿框标识有效交互热区、红框标识冗余挡射线节点；与 Project Settings > ZMUIKit 全局同步，零 Update 开销。");
            }
            ZMEditorGUI.EndFeatureCard();

            if (next != current)
            {
                ZMUIKitSettingsEditor.SetShowRaycastHitboxes(next);
            }
        }
    }

    [CustomEditor(typeof(ZMRaycastHitboxOverlay))]
    [CanEditMultipleObjects]
    public sealed class ZMRaycastHitboxOverlayEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            ZMEditorGUI.DrawBrandBanner("✦ ZMUIKit 实时点击热区合批渲染层");

            int activeCount = ZMRaycastHitboxOverlay.ActiveOverlayCount;
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey("ZMRaycastHitboxOverlay.State", target),
                "运行时自动托管覆盖层",
                $"活跃层 {activeCount}",
                activeCount > 0 ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Muted,
                activeCount > 0 ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                ZMEditorGUI.DrawKeyValueRow(
                    "当前活跃热区覆盖层数量",
                    $"{activeCount} 层",
                    activeCount > 0 ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Muted);
                ZMEditorGUI.DrawCardTip(
                    "本组件由 ZMUIKit 全局设置自动挂载与销毁（标记 DontSave，绝不污染场景文件），无需手动编辑。");
            }
            ZMEditorGUI.EndFeatureCard();
        }
    }
}
