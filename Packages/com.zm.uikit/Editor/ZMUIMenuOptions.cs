using System;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Full-suite Hierarchy right-click creation menus (<c>GameObject/ZMUIKit/...</c>) covering
    /// all 22 visual ZMUIKit controls by delegating directly to <see cref="ZMUIFactory"/> so Editor
    /// menus, runtime C# assembly, and AI Blueprint compilation share a single source of truth.
    /// All items use <c>priority &lt; 50</c> so Unity displays every entry in the Hierarchy context menu.
    /// </summary>
    [InitializeOnLoad]
    public static class ZMUIMenuOptions
    {
        public const string MenuRoot = "GameObject/ZMUIKit/";

        static ZMUIMenuOptions()
        {
            ZMUIFactory.FallbackFontResolver = FindPreferredEditorFont;
        }

        // =========================================================================
        // Group 1: Base & Form Controls (Priority 0..10, strictly < 50 for Hierarchy context menu)
        // =========================================================================

        [MenuItem(MenuRoot + "ZMText - 富文本 (Emoji & 外描边)", false, 0)]
        public static void CreateZMText(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateText(parent, font: ResolveDefaultFontAsset()).gameObject;
            FinalizeCreated(go, parent, "ZMText");
        }

        [MenuItem(MenuRoot + "ZMImage - SDF 圆角图像", false, 1)]
        public static void CreateZMImage(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateImage(parent).gameObject;
            FinalizeCreated(go, parent, "ZMImage");
        }

        [MenuItem(MenuRoot + "ZMRawImage - SDF 动态贴图", false, 2)]
        public static void CreateZMRawImage(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateRawImage(parent).gameObject;
            FinalizeCreated(go, parent, "ZMRawImage");
        }

        [MenuItem(MenuRoot + "ZMButton - 手势动效按钮", false, 3)]
        public static void CreateZMButton(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateButton(parent, font: ResolveDefaultFontAsset()).gameObject;
            FinalizeCreated(go, parent, "ZMButton");
        }

        [MenuItem(MenuRoot + "ZMEmojiButton - 图文表情胶囊按钮", false, 4)]
        public static void CreateZMEmojiButton(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateEmojiButton(parent, font: ResolveDefaultFontAsset()).gameObject;
            FinalizeCreated(go, parent, "ZMEmojiButton");
        }

        [MenuItem(MenuRoot + "ZMInput - 安全限长输入框", false, 5)]
        public static void CreateZMInput(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateInput(parent, font: ResolveDefaultFontAsset()).gameObject;
            FinalizeCreated(go, parent, "ZMInput");
        }

        [MenuItem(MenuRoot + "ZMToggle - 双态联动开关", false, 6)]
        public static void CreateZMToggle(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateToggle(parent, font: ResolveDefaultFontAsset()).gameObject;
            FinalizeCreated(go, parent, "ZMToggle");
        }

        [MenuItem(MenuRoot + "ZMDropdown - SDF 圆角下拉选择框", false, 7)]
        public static void CreateZMDropdown(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateDropdown(parent, font: ResolveDefaultFontAsset()).gameObject;
            FinalizeCreated(go, parent, "ZMDropdown");
        }

        [MenuItem(MenuRoot + "ZMSlider - SDF 可拖拽滑条", false, 8)]
        public static void CreateZMSlider(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateSlider(parent, font: ResolveDefaultFontAsset()).gameObject;
            FinalizeCreated(go, parent, "ZMSlider");
        }

        [MenuItem(MenuRoot + "ZMProgressBar - SDF 双层追赶血条", false, 9)]
        public static void CreateZMProgressBar(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateProgressBar(parent, font: ResolveDefaultFontAsset()).gameObject;
            FinalizeCreated(go, parent, "ZMProgressBar");
        }

        [MenuItem(MenuRoot + "ZMEmptyRaycast - 0 顶点透明热区", false, 10)]
        public static void CreateZMEmptyRaycast(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateEmptyRaycast(parent).gameObject;
            FinalizeCreated(go, parent, "ZMEmptyRaycast");
        }

        // =========================================================================
        // Group 2: Commercial Containers & System Modules (Priority 21..31, gap >= 11 adds separator)
        // =========================================================================

        [MenuItem(MenuRoot + "ZMTabGroup - 多态页签栏 (带平滑滑块)", false, 21)]
        public static void CreateZMTabGroup(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateTabGroup(parent, font: ResolveDefaultFontAsset()).gameObject;
            FinalizeCreated(go, parent, "ZMTabGroup");
        }

        [MenuItem(MenuRoot + "ZMLoopScrollView - 0-GC 无限循环列表/网格", false, 22)]
        public static void CreateZMLoopScrollView(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateLoopScrollView(parent, font: ResolveDefaultFontAsset()).gameObject;
            FinalizeCreated(go, parent, "ZMLoopScrollView");
        }

        [MenuItem(MenuRoot + "ZMMarquee - 智能休眠跑马灯", false, 23)]
        public static void CreateZMMarquee(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateMarquee(parent, font: ResolveDefaultFontAsset()).gameObject;
            FinalizeCreated(go, parent, "ZMMarquee");
        }

        [MenuItem(MenuRoot + "ZMPolygonImage - 1-DrawCall 六维雷达图", false, 24)]
        public static void CreateZMPolygonImage(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreatePolygonImage(parent).gameObject;
            FinalizeCreated(go, parent, "ZMPolygonImage");
        }

        [MenuItem(MenuRoot + "ZMEmojiPicker - 全彩表情选择面板", false, 25)]
        public static void CreateZMEmojiPicker(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateEmojiPicker(parent).gameObject;
            FinalizeCreated(go, parent, "ZMEmojiPicker");
        }

        [MenuItem(MenuRoot + "ZMGuideMask - SDF 新手引导挖洞遮罩", false, 26)]
        public static void CreateZMGuideMask(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateGuideMask(parent).gameObject;
            FinalizeCreated(go, parent, "ZMGuideMask");
        }

        [MenuItem(MenuRoot + "ZMRedDot - 0-GC 前缀树红点角标", false, 27)]
        public static void CreateZMRedDot(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateRedDot(parent, font: ResolveDefaultFontAsset()).gameObject;
            FinalizeCreated(go, parent, "ZMRedDot");
        }

        [MenuItem(MenuRoot + "ZMSafeArea - 异形屏安全区容器", false, 28)]
        public static void CreateZMSafeArea(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateSafeArea(parent).gameObject;
            FinalizeCreated(go, parent, "ZMSafeArea");
        }

        [MenuItem(MenuRoot + "ZMTooltip - 四向自适应悬浮气泡宿主", false, 29)]
        public static void CreateZMTooltip(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateTooltip(parent, font: ResolveDefaultFontAsset()).gameObject;
            FinalizeCreated(go, parent, "ZMTooltip");
        }

        [MenuItem(MenuRoot + "ZMToast - 0-GC 防刷屏飘字宿主", false, 30)]
        public static void CreateZMToast(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateToast(parent, font: ResolveDefaultFontAsset()).gameObject;
            FinalizeCreated(go, parent, "ZMToast");
        }

        [MenuItem(MenuRoot + "ZMNavigationGroup - 手柄焦点导航栈", false, 31)]
        public static void CreateZMNavigationGroup(MenuCommand menuCommand)
        {
            Transform parent = ResolveParent(menuCommand);
            GameObject go = ZMUIFactory.CreateNavigationGroup(parent).gameObject;
            FinalizeCreated(go, parent, "ZMNavigationGroup");
        }

        // =========================================================================
        // Internal Provisioning & Undo Helpers
        // =========================================================================

        public static TMP_FontAsset ResolveDefaultFontAsset()
        {
            ZMUIFactory.FallbackFontResolver ??= FindPreferredEditorFont;
            return ZMUIFactory.ResolveFont();
        }

        private static TMP_FontAsset FindPreferredEditorFont()
        {
            string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset");
            TMP_FontAsset nonDefaultFallback = null;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path)) continue;
                TMP_FontAsset asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (asset == null) continue;
                if (path.IndexOf("CJK", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return asset;
                }
                if (nonDefaultFallback == null &&
                    asset.name.IndexOf("LiberationSans", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    nonDefaultFallback = asset;
                }
            }
            return nonDefaultFallback;
        }

        private static Transform ResolveParent(MenuCommand menuCommand)
        {
            GameObject parent = menuCommand?.context as GameObject;
            if (parent != null && parent.GetComponentInParent<Canvas>() != null)
            {
                Canvas c = parent.GetComponentInParent<Canvas>();
                if (c != null && ZMVertexChannelPacker.EnsureCanvasChannels(c))
                {
                    EditorUtility.SetDirty(c.rootCanvas != null ? c.rootCanvas : c);
                }
                return parent.transform;
            }

            Canvas canvas = ZMUIFactory.EnsureCanvas();
            return canvas.transform;
        }

        private static void FinalizeCreated(GameObject go, Transform parent, string baseName)
        {
            if (go == null) return;
            if (parent != null)
            {
                // Make sibling name unique without counting self
                go.name = "__temp_zmuikit_naming__";
                go.name = GameObjectUtility.GetUniqueNameForSibling(parent, baseName);
            }

            Canvas canvas = go.GetComponentInParent<Canvas>();
            if (canvas != null && ZMVertexChannelPacker.EnsureCanvasChannels(canvas))
            {
                EditorUtility.SetDirty(canvas.rootCanvas != null ? canvas.rootCanvas : canvas);
            }

            Undo.RegisterCreatedObjectUndo(go, "Create " + baseName);
            Selection.activeGameObject = go;
        }
    }
}
