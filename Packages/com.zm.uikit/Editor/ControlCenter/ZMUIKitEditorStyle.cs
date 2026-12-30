using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
#if UNITY_2022_2_OR_NEWER
using UnityEngine.TextCore.Text;
#endif

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Self-contained UI Toolkit stylesheet loader, Deep Graphite-Blue commercial design tokens
    /// (benchmarked against ZMDebugKit), and unified CJK font binder for <see cref="ZMUIKitWindow"/>.
    /// Zero cross-package references.
    /// </summary>
    public static class ZMUIKitEditorStyle
    {
        private const string PrimaryUssPackagePath = "Packages/com.zm.uikit/Editor/ControlCenter/ZMUIKitControlCenter.uss";

        public static readonly Color AccentColor = new Color32(59, 130, 246, 255);      // #3B82F6
        public static readonly Color AccentTextColor = new Color32(96, 165, 250, 255);  // #60A5FA
        public static readonly Color MutedIconColor = new Color32(141, 155, 176, 255);  // #8D9BB0
        public static readonly Color TextLight = new Color32(238, 242, 248, 255);       // #EEF2F8
        public static readonly Color TextSecondary = new Color32(180, 192, 210, 255);   // #B4C0D2
        public static readonly Color TextMuted = new Color32(141, 155, 176, 255);       // #8D9BB0
        public static readonly Color TextGreen = new Color32(74, 222, 128, 255);        // #4ADE80
        public static readonly Color SuccessSolid = new Color32(34, 197, 94, 255);      // #22C55E
        public static readonly Color TextAmber = new Color32(251, 191, 36, 255);        // #FBBF24
        public static readonly Color WarningSolid = new Color32(245, 158, 11, 255);     // #F59E0B
        public static readonly Color TextDanger = new Color32(248, 113, 113, 255);      // #F87171
        public static readonly Color DangerSolid = new Color32(239, 68, 68, 255);       // #EF4444
        public static readonly Color ToggleOffTrack = new Color32(46, 55, 72, 255);     // #2E3748
        public static readonly Color ToggleOffBorder = new Color32(66, 79, 102, 255);   // #424F66

        public static StyleSheet LoadStyleSheet()
        {
            StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(PrimaryUssPackagePath);
            if (sheet != null) return sheet;

            string[] guids = AssetDatabase.FindAssets("ZMUIKitControlCenter t:StyleSheet");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(path);
                if (sheet != null) return sheet;
            }

            return null;
        }

#if UNITY_2022_2_OR_NEWER
        private static FontAsset s_CachedCjkRegularAsset;
        private static FontAsset s_CachedCjkBoldAsset;
        private static FontAsset s_CachedSymbolFallbackAsset;
#endif
        private static Font s_CachedDynamicOsFont;
        private static bool s_CjkFontUnavailable;

        /// <summary>
        /// Binds a unified system CJK font (<c>Microsoft YaHei UI</c> on Windows, <c>PingFang SC</c> on macOS)
        /// so Unity UI Toolkit TextCore never falls back to mismatched Japanese glyph metrics on mixed Chinese lines.
        /// </summary>
        public static void ApplyUnifiedCjkFont(VisualElement target)
        {
            if (target == null) return;
            FontDefinition fontDef = GetOrCreateUnifiedCjkFontDefinition();
            if (fontDef.fontAsset != null || fontDef.font != null)
            {
                target.style.unityFontDefinition = fontDef;
            }
        }

        internal static FontDefinition GetOrCreateUnifiedCjkFontDefinition()
        {
#if UNITY_2022_2_OR_NEWER
            if (s_CachedCjkRegularAsset != null)
            {
                return FontDefinition.FromSDFFont(s_CachedCjkRegularAsset);
            }
#endif
            if (s_CachedDynamicOsFont != null)
            {
                return FontDefinition.FromFont(s_CachedDynamicOsFont);
            }

            if (s_CjkFontUnavailable)
            {
                return default;
            }

#if UNITY_2022_2_OR_NEWER
            (string family, string regularStyle, string boldStyle)[] candidates = GetPlatformCjkFontCandidates();

            for (int i = 0; i < candidates.Length; i++)
            {
                string family = candidates[i].family;
                FontAsset regular = TryCreateOsFontAsset(family, candidates[i].regularStyle, 48);
                if (regular == null) continue;

                s_CachedCjkRegularAsset = regular;

                FontAsset bold = TryCreateOsFontAsset(family, candidates[i].boldStyle, 48);
                if (bold != null)
                {
                    s_CachedCjkBoldAsset = bold;
                    if (regular.fontWeightTable != null && regular.fontWeightTable.Length > 7)
                    {
                        FontWeightPair pair = regular.fontWeightTable[7];
                        pair.regularTypeface = bold;
                        regular.fontWeightTable[7] = pair;
                    }
                }

                string[] symbolFamilies = Application.platform == RuntimePlatform.OSXEditor
                    ? new[] { "Apple Symbols", "Lucida Grande" }
                    : new[] { "Segoe UI Symbol", "DejaVu Sans" };
                for (int s = 0; s < symbolFamilies.Length; s++)
                {
                    FontAsset sym = TryCreateOsFontAsset(symbolFamilies[s], "Regular", 48);
                    if (sym != null)
                    {
                        s_CachedSymbolFallbackAsset = sym;
                        AttachFallback(regular, sym);
                        if (bold != null) AttachFallback(bold, sym);
                        break;
                    }
                }

                return FontDefinition.FromSDFFont(s_CachedCjkRegularAsset);
            }
#endif

            string[] osNames =
            {
                "Microsoft YaHei UI",
                "Microsoft YaHei",
                "微软雅黑",
                "PingFang SC",
                "Hiragino Sans GB",
                "Noto Sans CJK SC",
                "SimHei",
                "Arial"
            };
            s_CachedDynamicOsFont = Font.CreateDynamicFontFromOSFont(osNames, 14);
            if (s_CachedDynamicOsFont != null)
            {
                s_CachedDynamicOsFont.hideFlags = HideFlags.HideAndDontSave;
                return FontDefinition.FromFont(s_CachedDynamicOsFont);
            }

            s_CjkFontUnavailable = true;
            return default;
        }

#if UNITY_2022_2_OR_NEWER
        private static (string family, string regularStyle, string boldStyle)[] GetPlatformCjkFontCandidates()
        {
            if (Application.platform == RuntimePlatform.OSXEditor)
            {
                return new[]
                {
                    ("PingFang SC",      "Regular", "Semibold"),
                    ("PingFang SC",      "Regular", "Medium"),
                    ("Hiragino Sans GB", "W3",      "W6"),
                    ("Heiti SC",         "Light",   "Medium")
                };
            }

            if (Application.platform == RuntimePlatform.LinuxEditor)
            {
                return new[]
                {
                    ("Noto Sans CJK SC",    "Regular", "Bold"),
                    ("WenQuanYi Micro Hei", "Regular", "Bold")
                };
            }

            return new[]
            {
                ("Microsoft YaHei UI", "Regular", "Bold"),
                ("Microsoft YaHei",    "Regular", "Bold"),
                ("DengXian",           "Regular", "Bold"),
                ("SimHei",             "Regular", "Bold")
            };
        }

        private static FontAsset TryCreateOsFontAsset(string familyName, string styleName, int pointSize)
        {
            try
            {
                FontAsset asset = FontAsset.CreateFontAsset(familyName, styleName, pointSize);
                if (asset != null)
                {
                    asset.hideFlags = HideFlags.HideAndDontSave;
                }
                return asset;
            }
            catch
            {
                return null;
            }
        }

        private static void AttachFallback(FontAsset host, FontAsset fallback)
        {
            if (host == null || fallback == null) return;
            if (host.fallbackFontAssetTable == null)
            {
                host.fallbackFontAssetTable = new List<FontAsset>();
            }
            if (!host.fallbackFontAssetTable.Contains(fallback))
            {
                host.fallbackFontAssetTable.Add(fallback);
            }
        }
#endif
    }
}
