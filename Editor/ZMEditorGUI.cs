using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Pure native Unity IMGUI commercial-grade visual library for ZMUIKit Inspectors and Settings
    /// (zero third-party DLL dependencies; tuned for Dark ProSkin with full Light Skin compatibility).
    /// Implements Scheme A: native property containment frame, brand banner with expand/collapse all,
    /// modular foldout feature cards with 3px status accent bar, live summary capsules, header-integrated
    /// smart-foldout toggles, and 2x2 spatial corner radii matrix.
    /// </summary>
    public static class ZMEditorGUI
    {
        public enum AccentTone
        {
            Emerald,
            Blue,
            Muted,
            Amber
        }

        public enum PillTone
        {
            Emerald,
            Blue,
            Muted,
            Amber
        }

        private readonly struct CardDrawRecord
        {
            public readonly Rect OuterRect;
            public readonly AccentTone Accent;
            public readonly bool Expanded;

            public CardDrawRecord(Rect outerRect, AccentTone accent, bool expanded)
            {
                OuterRect = outerRect;
                Accent = accent;
                Expanded = expanded;
            }
        }

        private readonly struct NativeSectionRecord
        {
            public readonly Rect OuterRect;
            public readonly int PrevIndentLevel;
            public readonly float PrevLabelWidth;
            public readonly bool PrevWideMode;

            public NativeSectionRecord(Rect outerRect, int prevIndentLevel, float prevLabelWidth, bool prevWideMode)
            {
                OuterRect = outerRect;
                PrevIndentLevel = prevIndentLevel;
                PrevLabelWidth = prevLabelWidth;
                PrevWideMode = prevWideMode;
            }
        }

        private const float BannerHeight = 26f;
        private const float CardHeaderHeight = 26f;
        private const float NativeHeaderHeight = 19f;
        private const float AccentBarWidth = 3f;

        private static readonly Stack<CardDrawRecord> s_CardStack = new Stack<CardDrawRecord>(8);
        private static readonly Stack<NativeSectionRecord> s_NativeStack = new Stack<NativeSectionRecord>(4);
        private static readonly GUIContent s_TempContent = new GUIContent();

        private static bool s_StylesInitialized;
        private static bool s_LastProSkin;

        private static GUIStyle s_NativeOuterStyle;
        private static GUIStyle s_NativeBodyStyle;
        private static GUIStyle s_NativeHeaderLabelStyle;
        private static GUIStyle s_BannerTitleStyle;
        private static GUIStyle s_BannerBtnStyle;
        private static GUIStyle s_CardOuterStyle;
        private static GUIStyle s_CardBodyStyle;
        private static GUIStyle s_CardTitleEnabledStyle;
        private static GUIStyle s_CardTitleDisabledStyle;
        private static GUIStyle s_ChevronEnabledStyle;
        private static GUIStyle s_ChevronDisabledStyle;
        private static GUIStyle s_PillTextStyle;
        private static GUIStyle s_TipOuterStyle;
        private static GUIStyle s_TipTextStyle;
        private static GUIStyle s_MatrixOuterStyle;
        private static GUIStyle s_MatrixLabelLeftStyle;
        private static GUIStyle s_MatrixLabelRightStyle;
        private static GUIStyle s_ActionButtonStyle;
        private static GUIStyle s_MiniPathStyle;

        // =====================================================================
        // Theme Palette (Dark ProSkin industrial tones + Light Skin fallback)
        // =====================================================================

        private static bool IsDark => EditorGUIUtility.isProSkin;

        private static Color NativeBg => IsDark ? Hex(0x33353A) : Hex(0xDCDFE4);
        private static Color NativeHeaderBg => IsDark ? Hex(0x2D2F35) : Hex(0xD2D6DC);
        private static Color NativeBorder => IsDark ? Hex(0x25272B) : Hex(0xB8BCC4);
        private static Color NativeHeaderText => IsDark ? Hex(0x9CA3AF) : Hex(0x4B5563);

        private static Color BannerBg => IsDark ? Hex(0x273042) : Hex(0xDCE6F7);
        private static Color BannerBorder => IsDark ? Hex(0x1E2636) : Hex(0xB6CBEB);
        private static Color BannerTitleText => IsDark ? Hex(0x93C5FD) : Hex(0x1D4ED8);
        private static Color BannerBtnBg => IsDark ? Hex(0x1E2636) : Hex(0xEDF3FC);
        private static Color BannerBtnHoverBg => IsDark ? Hex(0x2D3B54) : Hex(0xD4E2FA);
        private static Color BannerBtnBorder => IsDark ? Hex(0x364663) : Hex(0x9BB8E8);
        private static Color BannerBtnText => IsDark ? Hex(0xBFDBFE) : Hex(0x1E40AF);

        private static Color CardBodyEnabledBg => IsDark ? Hex(0x2C2E34) : Hex(0xE6E8EC);
        private static Color CardBodyDisabledBg => IsDark ? Hex(0x303136) : Hex(0xE1E3E8);
        private static Color CardBorder => IsDark ? Hex(0x1F2126) : Hex(0xB7BCC6);
        private static Color CardHeaderEnabledBg => IsDark ? Hex(0x33363E) : Hex(0xD7DBE2);
        private static Color CardHeaderDisabledBg => IsDark ? Hex(0x323337) : Hex(0xD4D7DD);
        private static Color CardHeaderHoverBg => IsDark ? Hex(0x3A3E47) : Hex(0xCBD1DB);
        private static Color CardDivider => IsDark ? Hex(0x23252A) : Hex(0xC2C7D0);
        private static Color SubDividerColor => IsDark ? Hex(0x24262C) : Hex(0xC5C9D2);

        private static Color TipBg => IsDark ? Hex(0x25272D) : Hex(0xEEF0F4);
        private static Color TipBorder => IsDark ? Hex(0x2F333C) : Hex(0xC8CDD6);
        private static Color TipText => IsDark ? Hex(0x9AA3B2) : Hex(0x475569);

        private static Color MatrixBg => IsDark ? Hex(0x25272C) : Hex(0xD9DCE2);
        private static Color MatrixBorder => IsDark ? Hex(0x1D1F23) : Hex(0xB5BAC4);
        private static Color MatrixCrosshair => IsDark ? new Color(1f, 1f, 1f, 0.045f) : new Color(0f, 0f, 0f, 0.06f);

        private static Color GetAccentColor(AccentTone tone)
        {
            switch (tone)
            {
                case AccentTone.Emerald:
                    return IsDark ? Hex(0x10B981) : Hex(0x059669);
                case AccentTone.Blue:
                    return IsDark ? Hex(0x3B82F6) : Hex(0x2563EB);
                case AccentTone.Amber:
                    return IsDark ? Hex(0xF59E0B) : Hex(0xD97706);
                default:
                    return IsDark ? Hex(0x52525B) : Hex(0x9CA3AF);
            }
        }

        private static void GetPillColors(PillTone tone, out Color fill, out Color border, out Color text)
        {
            if (IsDark)
            {
                switch (tone)
                {
                    case PillTone.Emerald:
                        fill = new Color(16f / 255f, 185f / 255f, 129f / 255f, 0.18f);
                        border = new Color(16f / 255f, 185f / 255f, 129f / 255f, 0.42f);
                        text = Hex(0x6EE7B7);
                        return;
                    case PillTone.Blue:
                        fill = new Color(59f / 255f, 130f / 255f, 246f / 255f, 0.18f);
                        border = new Color(59f / 255f, 130f / 255f, 246f / 255f, 0.40f);
                        text = Hex(0x93C5FD);
                        return;
                    case PillTone.Amber:
                        fill = new Color(245f / 255f, 158f / 255f, 11f / 255f, 0.18f);
                        border = new Color(245f / 255f, 158f / 255f, 11f / 255f, 0.42f);
                        text = Hex(0xFCD34D);
                        return;
                    default:
                        fill = Hex(0x26272B);
                        border = Hex(0x3A3C42);
                        text = Hex(0x787C85);
                        return;
                }
            }
            else
            {
                switch (tone)
                {
                    case PillTone.Emerald:
                        fill = new Color(16f / 255f, 185f / 255f, 129f / 255f, 0.15f);
                        border = new Color(5f / 255f, 150f / 255f, 105f / 255f, 0.42f);
                        text = Hex(0x047857);
                        return;
                    case PillTone.Blue:
                        fill = new Color(59f / 255f, 130f / 255f, 246f / 255f, 0.14f);
                        border = new Color(37f / 255f, 99f / 255f, 235f / 255f, 0.40f);
                        text = Hex(0x1D4ED8);
                        return;
                    case PillTone.Amber:
                        fill = new Color(245f / 255f, 158f / 255f, 11f / 255f, 0.16f);
                        border = new Color(217f / 255f, 119f / 255f, 6f / 255f, 0.42f);
                        text = Hex(0xB45309);
                        return;
                    default:
                        fill = Hex(0xD5D8DF);
                        border = Hex(0xB5BAC4);
                        text = Hex(0x6B7280);
                        return;
                }
            }
        }

        private static Color Hex(int rgb, float alpha = 1f)
        {
            return new Color(
                ((rgb >> 16) & 0xFF) / 255f,
                ((rgb >> 8) & 0xFF) / 255f,
                (rgb & 0xFF) / 255f,
                alpha);
        }

        private static void EnsureStyles()
        {
            if (s_StylesInitialized && s_LastProSkin == IsDark) return;
            s_StylesInitialized = true;
            s_LastProSkin = IsDark;

            s_NativeOuterStyle = new GUIStyle
            {
                margin = new RectOffset(0, 0, 2, 4),
                padding = new RectOffset(0, 0, 0, 0)
            };

            s_NativeBodyStyle = new GUIStyle
            {
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(8, 8, 5, 6)
            };

            s_NativeHeaderLabelStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            s_NativeHeaderLabelStyle.normal.textColor = NativeHeaderText;

            s_BannerTitleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            s_BannerTitleStyle.normal.textColor = BannerTitleText;

            s_BannerBtnStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                padding = new RectOffset(4, 4, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            s_BannerBtnStyle.normal.textColor = BannerBtnText;

            s_CardOuterStyle = new GUIStyle
            {
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(0, 0, 0, 0)
            };

            s_CardBodyStyle = new GUIStyle
            {
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(12, 10, 7, 8)
            };

            s_CardTitleEnabledStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            s_CardTitleEnabledStyle.normal.textColor = IsDark ? Hex(0xECEFF4) : Hex(0x1F2937);

            s_CardTitleDisabledStyle = new GUIStyle(s_CardTitleEnabledStyle);
            s_CardTitleDisabledStyle.normal.textColor = IsDark ? Hex(0x9CA3AF) : Hex(0x6B7280);

            s_ChevronEnabledStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 9,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            s_ChevronEnabledStyle.normal.textColor = IsDark ? Hex(0x94A3B8) : Hex(0x4B5563);

            s_ChevronDisabledStyle = new GUIStyle(s_ChevronEnabledStyle);
            s_ChevronDisabledStyle.normal.textColor = IsDark ? Hex(0x6B7280) : Hex(0x9CA3AF);

            s_PillTextStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };

            s_TipOuterStyle = new GUIStyle
            {
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(10, 8, 5, 5)
            };

            s_TipTextStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 11,
                wordWrap = true,
                richText = true,
                alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            s_TipTextStyle.normal.textColor = TipText;

            s_MatrixOuterStyle = new GUIStyle
            {
                margin = new RectOffset(0, 0, 4, 4),
                padding = new RectOffset(8, 8, 7, 7)
            };

            s_MatrixLabelLeftStyle = new GUIStyle(EditorStyles.label)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            s_MatrixLabelLeftStyle.normal.textColor = IsDark ? Hex(0xCFD6E2) : Hex(0x374151);

            s_MatrixLabelRightStyle = new GUIStyle(s_MatrixLabelLeftStyle)
            {
                alignment = TextAnchor.MiddleRight
            };

            s_ActionButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter
            };

            s_MiniPathStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            s_MiniPathStyle.normal.textColor = IsDark ? Hex(0x8892A0) : Hex(0x64748B);
        }

        // =====================================================================
        // State Persistence Helpers (SessionState)
        // =====================================================================

        public static string MakeCardKey(string cardId, UnityEngine.Object target)
        {
            int id = target != null ? target.GetInstanceID() : 0;
            return $"ZMUIKit.Card.{cardId}.{id}";
        }

        public static void SetCardExpanded(string cardKey, bool expanded)
        {
            SessionState.SetBool(cardKey + ".init", true);
            SessionState.SetBool(cardKey + ".fold", expanded);
        }

        public static bool GetCardExpanded(string cardKey, bool defaultExpanded = true)
        {
            if (!SessionState.GetBool(cardKey + ".init", false))
            {
                return defaultExpanded;
            }
            return SessionState.GetBool(cardKey + ".fold", defaultExpanded);
        }

        public static void SetAllCardsExpanded(UnityEngine.Object target, string[] cardIds, bool expanded)
        {
            if (cardIds == null) return;
            for (int i = 0; i < cardIds.Length; i++)
            {
                SetCardExpanded(MakeCardKey(cardIds[i], target), expanded);
            }
        }

        private static bool ResolveCardExpanded(
            string cardKey,
            bool hasToggle,
            bool toggleValue,
            bool toggleMixed,
            bool defaultExpanded)
        {
            string initKey = cardKey + ".init";
            string foldKey = cardKey + ".fold";
            string togKey = cardKey + ".tog";

            if (!SessionState.GetBool(initKey, false))
            {
                bool initial = hasToggle ? (toggleMixed || toggleValue) : defaultExpanded;
                SessionState.SetBool(initKey, true);
                SessionState.SetBool(foldKey, initial);
                if (hasToggle && !toggleMixed)
                {
                    SessionState.SetBool(togKey, toggleValue);
                }
                return initial;
            }

            bool expanded = SessionState.GetBool(foldKey, defaultExpanded);
            if (hasToggle && !toggleMixed)
            {
                bool prevToggle = SessionState.GetBool(togKey, toggleValue);
                if (prevToggle != toggleValue)
                {
                    expanded = toggleValue;
                    SessionState.SetBool(foldKey, expanded);
                    SessionState.SetBool(togKey, toggleValue);
                }
            }

            return expanded;
        }

        // =====================================================================
        // 1. Native Unity Section Containment Frame
        // =====================================================================

        public static void BeginNativeSection(string caption)
        {
            EnsureStyles();

            Rect outerRect = EditorGUILayout.BeginVertical(s_NativeOuterStyle);
            s_NativeStack.Push(new NativeSectionRecord(
                outerRect,
                EditorGUI.indentLevel,
                EditorGUIUtility.labelWidth,
                EditorGUIUtility.wideMode));

            if (IsRepaint() && outerRect.width > 1f && outerRect.height > 1f)
            {
                EditorGUI.DrawRect(outerRect, NativeBg);
            }

            Rect headerRect = GUILayoutUtility.GetRect(0f, NativeHeaderHeight, GUILayout.ExpandWidth(true));
            if (IsRepaint() && headerRect.width > 1f)
            {
                EditorGUI.DrawRect(headerRect, NativeHeaderBg);
                EditorGUI.DrawRect(new Rect(headerRect.x, headerRect.yMax - 1f, headerRect.width, 1f), NativeBorder);

                Rect labelRect = new Rect(headerRect.x + 8f, headerRect.y, headerRect.width - 16f, headerRect.height - 1f);
                GUI.Label(labelRect, caption, s_NativeHeaderLabelStyle);
            }

            EditorGUILayout.BeginVertical(s_NativeBodyStyle);
        }

        public static void EndNativeSection()
        {
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndVertical();

            if (s_NativeStack.Count > 0)
            {
                NativeSectionRecord rec = s_NativeStack.Pop();
                EditorGUI.indentLevel = rec.PrevIndentLevel;
                EditorGUIUtility.labelWidth = rec.PrevLabelWidth;
                EditorGUIUtility.wideMode = rec.PrevWideMode;

                if (IsRepaint() && rec.OuterRect.width > 1f && rec.OuterRect.height > 1f)
                {
                    DrawBorder(rec.OuterRect, NativeBorder, 1f);
                }
            }
        }

        // =====================================================================
        // 2. Brand Banner with Expand/Collapse All Controls
        // =====================================================================

        public static void DrawBrandBanner(
            string title,
            Action onExpandAll = null,
            Action onCollapseAll = null,
            string extraActionLabel = null,
            Action onExtraAction = null)
        {
            EnsureStyles();

            GUILayout.Space(5f);
            Rect rect = GUILayoutUtility.GetRect(0f, BannerHeight, GUILayout.ExpandWidth(true));
            Event e = Event.current;

            bool hasExtra = !string.IsNullOrEmpty(extraActionLabel) && onExtraAction != null;
            bool hasButtons = onExpandAll != null || onCollapseAll != null || hasExtra;
            Rect extraRect = Rect.zero;
            Rect expandRect = Rect.zero;
            Rect collapseRect = Rect.zero;
            float rightReserved = 8f;

            string expandLabel = "全部展开";
            string collapseLabel = "全部收起";

            if (hasButtons)
            {
                s_TempContent.text = title;
                float titleW = Mathf.Ceil(s_BannerTitleStyle.CalcSize(s_TempContent).x);

                s_TempContent.text = expandLabel;
                float expW = Mathf.Ceil(s_BannerBtnStyle.CalcSize(s_TempContent).x) + 10f;
                s_TempContent.text = collapseLabel;
                float colW = Mathf.Ceil(s_BannerBtnStyle.CalcSize(s_TempContent).x) + 10f;
                float extraW = 0f;
                if (hasExtra)
                {
                    s_TempContent.text = extraActionLabel;
                    extraW = Mathf.Ceil(s_BannerBtnStyle.CalcSize(s_TempContent).x) + 12f;
                }

                float totalNeeded = 12f + titleW + 10f
                    + (hasExtra ? extraW + 4f : 0f)
                    + (onExpandAll != null ? expW + 4f : 0f)
                    + (onCollapseAll != null ? colW : 0f) + 8f;
                if (rect.width > 10f && rect.width < totalNeeded)
                {
                    expandLabel = "展开";
                    collapseLabel = "收起";
                    s_TempContent.text = expandLabel;
                    expW = Mathf.Ceil(s_BannerBtnStyle.CalcSize(s_TempContent).x) + 8f;
                    s_TempContent.text = collapseLabel;
                    colW = Mathf.Ceil(s_BannerBtnStyle.CalcSize(s_TempContent).x) + 8f;
                }

                float btnH = 18f;
                float btnY = rect.y + (rect.height - btnH) * 0.5f;
                float cursorX = rect.xMax - 6f;

                if (onCollapseAll != null)
                {
                    collapseRect = new Rect(cursorX - colW, btnY, colW, btnH);
                    cursorX = collapseRect.x - 4f;
                }

                if (onExpandAll != null)
                {
                    expandRect = new Rect(cursorX - expW, btnY, expW, btnH);
                    cursorX = expandRect.x - 4f;
                }

                if (hasExtra)
                {
                    extraRect = new Rect(cursorX - extraW, btnY, extraW, btnH);
                    cursorX = extraRect.x - 6f;
                }

                rightReserved = rect.xMax - cursorX;
            }

            if (IsRepaint() && rect.width > 1f)
            {
                EditorGUI.DrawRect(rect, BannerBg);
                DrawBorder(rect, BannerBorder, 1f);
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, AccentBarWidth, rect.height), GetAccentColor(AccentTone.Blue));

                float titleX = rect.x + 10f;
                float titleMaxW = Mathf.Max(20f, rect.width - 10f - rightReserved);
                Rect titleRect = new Rect(titleX, rect.y, titleMaxW, rect.height);
                GUI.Label(titleRect, title, s_BannerTitleStyle);

                if (hasExtra)
                {
                    DrawBannerButtonVisual(extraRect, extraActionLabel, e != null && extraRect.Contains(e.mousePosition));
                }

                if (onExpandAll != null)
                {
                    DrawBannerButtonVisual(expandRect, expandLabel, e != null && expandRect.Contains(e.mousePosition));
                }

                if (onCollapseAll != null)
                {
                    DrawBannerButtonVisual(collapseRect, collapseLabel, e != null && collapseRect.Contains(e.mousePosition));
                }
            }

            if (e != null && e.type == EventType.MouseDown && e.button == 0)
            {
                if (hasExtra && extraRect.Contains(e.mousePosition))
                {
                    onExtraAction();
                    e.Use();
                }
                else if (onExpandAll != null && expandRect.Contains(e.mousePosition))
                {
                    onExpandAll();
                    e.Use();
                }
                else if (onCollapseAll != null && collapseRect.Contains(e.mousePosition))
                {
                    onCollapseAll();
                    e.Use();
                }
            }

            GUILayout.Space(5f);
        }

        private static void DrawBannerButtonVisual(Rect rect, string label, bool hovered)
        {
            Color bg = hovered ? BannerBtnHoverBg : BannerBtnBg;
            DrawRoundedRect(rect, bg, BannerBtnBorder, 3f);
            GUI.Label(rect, label, s_BannerBtnStyle);
        }

        // =====================================================================
        // 3. Modular Foldout Feature Cards (Always-On / SerializedProperty / Bool)
        // =====================================================================

        /// <summary>
        /// Begins a modular feature card without a header toggle (always-on configuration card).
        /// Always pair with <see cref="EndFeatureCard"/>.
        /// </summary>
        public static bool BeginFeatureCard(
            string cardKey,
            string title,
            string pillText,
            PillTone pillTone,
            AccentTone accentTone,
            bool defaultExpanded = true)
        {
            return BeginFeatureCardInternal(
                cardKey,
                title,
                pillText,
                pillTone,
                accentTone,
                isActiveVisual: accentTone != AccentTone.Muted,
                hasToggle: false,
                toggleProp: null,
                boolToggleVal: true,
                out _,
                defaultExpanded: defaultExpanded);
        }

        /// <summary>
        /// Begins a modular feature card with an integrated header toggle bound to a bool <see cref="SerializedProperty"/>.
        /// Automatically collapses to a clean single row when disabled, expands when enabled, and persists state in SessionState.
        /// Always pair with <see cref="EndFeatureCard"/>.
        /// </summary>
        public static bool BeginFeatureCard(
            string cardKey,
            string title,
            SerializedProperty toggleProp,
            string enabledPillText,
            PillTone enabledPillTone = PillTone.Emerald,
            string disabledPillText = "未启用",
            AccentTone enabledAccentTone = AccentTone.Emerald)
        {
            bool hasToggle = toggleProp != null;
            bool mixed = hasToggle && toggleProp.hasMultipleDifferentValues;
            bool isEnabled = !hasToggle || mixed || toggleProp.boolValue;

            string pill = mixed ? "多选混合" : (isEnabled ? enabledPillText : disabledPillText);
            PillTone pillTone = mixed ? PillTone.Amber : (isEnabled ? enabledPillTone : PillTone.Muted);
            AccentTone accent = mixed ? AccentTone.Amber : (isEnabled ? enabledAccentTone : AccentTone.Muted);

            return BeginFeatureCardInternal(
                cardKey,
                title,
                pill,
                pillTone,
                accent,
                isActiveVisual: isEnabled,
                hasToggle: hasToggle,
                toggleProp: toggleProp,
                boolToggleVal: isEnabled,
                out _,
                defaultExpanded: isEnabled);
        }

        /// <summary>
        /// Begins a modular feature card with an integrated header bool toggle (for non-SerializedProperty settings such as Project Settings).
        /// Always pair with <see cref="EndFeatureCard"/>.
        /// </summary>
        public static bool BeginFeatureCard(
            string cardKey,
            string title,
            bool toggleValue,
            out bool nextToggleValue,
            string enabledPillText,
            PillTone enabledPillTone = PillTone.Emerald,
            string disabledPillText = "未启用",
            AccentTone enabledAccentTone = AccentTone.Emerald)
        {
            string pill = toggleValue ? enabledPillText : disabledPillText;
            PillTone pillTone = toggleValue ? enabledPillTone : PillTone.Muted;
            AccentTone accent = toggleValue ? enabledAccentTone : AccentTone.Muted;

            return BeginFeatureCardInternal(
                cardKey,
                title,
                pill,
                pillTone,
                accent,
                isActiveVisual: toggleValue,
                hasToggle: true,
                toggleProp: null,
                boolToggleVal: toggleValue,
                out nextToggleValue,
                defaultExpanded: toggleValue);
        }

        private static bool BeginFeatureCardInternal(
            string cardKey,
            string title,
            string pillText,
            PillTone pillTone,
            AccentTone accentTone,
            bool isActiveVisual,
            bool hasToggle,
            SerializedProperty toggleProp,
            bool boolToggleVal,
            out bool outToggleVal,
            bool defaultExpanded)
        {
            EnsureStyles();

            bool toggleMixed = toggleProp != null && toggleProp.hasMultipleDifferentValues;
            bool currentToggle = toggleProp != null ? toggleProp.boolValue : boolToggleVal;
            outToggleVal = currentToggle;

            bool expanded = ResolveCardExpanded(cardKey, hasToggle, currentToggle, toggleMixed, defaultExpanded);

            Rect outerRect = EditorGUILayout.BeginVertical(s_CardOuterStyle);
            if (IsRepaint() && outerRect.width > 1f && outerRect.height > 1f)
            {
                EditorGUI.DrawRect(outerRect, isActiveVisual ? CardBodyEnabledBg : CardBodyDisabledBg);
            }

            Rect headerRect = GUILayoutUtility.GetRect(0f, CardHeaderHeight, GUILayout.ExpandWidth(true));
            Event e = Event.current;

            // Rightmost toggle geometry (processed BEFORE header foldout click so toggle never double-triggers)
            Rect toggleRect = Rect.zero;
            Rect toggleHitRect = Rect.zero;
            if (hasToggle)
            {
                toggleRect = new Rect(headerRect.xMax - 23f, headerRect.y + (CardHeaderHeight - 16f) * 0.5f, 16f, 16f);
                toggleHitRect = new Rect(headerRect.xMax - 28f, headerRect.y, 28f, CardHeaderHeight);
            }

            // Summary pill geometry (computed dynamically from text size, guaranteed never to overlap title)
            Rect pillRect = Rect.zero;
            float pillRight = hasToggle ? (toggleRect.x - 7f) : (headerRect.xMax - 8f);
            float titleStartX = headerRect.x + 24f;
            bool showPill = !string.IsNullOrEmpty(pillText);

            if (showPill)
            {
                s_TempContent.text = pillText;
                float textW = Mathf.Ceil(s_PillTextStyle.CalcSize(s_TempContent).x);
                float pillW = textW + 14f;
                float pillH = 17f;
                float maxPillW = Mathf.Max(0f, pillRight - titleStartX - 64f);
                if (headerRect.width > 10f && pillW > maxPillW)
                {
                    if (maxPillW < 36f)
                    {
                        showPill = false;
                    }
                    else
                    {
                        pillW = maxPillW;
                    }
                }

                if (showPill)
                {
                    pillRect = new Rect(
                        pillRight - pillW,
                        headerRect.y + (CardHeaderHeight - pillH) * 0.5f,
                        pillW,
                        pillH);
                }
            }

            // Repaint header background, chevron, bold title, summary pill
            if (IsRepaint() && headerRect.width > 1f)
            {
                bool hovered = e != null
                    && headerRect.Contains(e.mousePosition)
                    && (!hasToggle || !toggleHitRect.Contains(e.mousePosition));

                Color headerBg = hovered
                    ? CardHeaderHoverBg
                    : (isActiveVisual ? CardHeaderEnabledBg : CardHeaderDisabledBg);
                EditorGUI.DrawRect(headerRect, headerBg);

                if (expanded)
                {
                    EditorGUI.DrawRect(
                        new Rect(headerRect.x, headerRect.yMax - 1f, headerRect.width, 1f),
                        CardDivider);
                }

                Rect chevronRect = new Rect(headerRect.x + 8f, headerRect.y, 14f, CardHeaderHeight);
                GUI.Label(
                    chevronRect,
                    expanded ? "▼" : "▶",
                    isActiveVisual ? s_ChevronEnabledStyle : s_ChevronDisabledStyle);

                float titleRight = showPill ? (pillRect.x - 8f) : (pillRight - 4f);
                float titleW = Mathf.Max(16f, titleRight - titleStartX);
                Rect titleRect = new Rect(titleStartX, headerRect.y, titleW, CardHeaderHeight);
                GUI.Label(
                    titleRect,
                    title,
                    isActiveVisual ? s_CardTitleEnabledStyle : s_CardTitleDisabledStyle);

                if (showPill && pillRect.width > 4f)
                {
                    DrawSummaryPill(pillRect, pillText, pillTone);
                }
            }

            // 1. Handle integrated header toggle FIRST
            if (hasToggle)
            {
                if (toggleProp != null)
                {
                    EditorGUI.BeginProperty(toggleRect, GUIContent.none, toggleProp);
                    bool prevMixed = EditorGUI.showMixedValue;
                    EditorGUI.showMixedValue = toggleMixed;
                    EditorGUI.BeginChangeCheck();
                    bool next = EditorGUI.Toggle(toggleRect, currentToggle);
                    if (EditorGUI.EndChangeCheck())
                    {
                        toggleProp.boolValue = next;
                        outToggleVal = next;
                        expanded = next;
                        SessionState.SetBool(cardKey + ".init", true);
                        SessionState.SetBool(cardKey + ".fold", expanded);
                        SessionState.SetBool(cardKey + ".tog", next);
                    }
                    EditorGUI.showMixedValue = prevMixed;
                    EditorGUI.EndProperty();
                }
                else
                {
                    EditorGUI.BeginChangeCheck();
                    bool next = EditorGUI.Toggle(toggleRect, currentToggle);
                    if (EditorGUI.EndChangeCheck())
                    {
                        outToggleVal = next;
                        expanded = next;
                        SessionState.SetBool(cardKey + ".init", true);
                        SessionState.SetBool(cardKey + ".fold", expanded);
                        SessionState.SetBool(cardKey + ".tog", next);
                    }
                }
            }

            // 2. Handle header click for foldout (strictly excluding toggle hit area)
            if (e != null && e.type == EventType.MouseDown && e.button == 0)
            {
                if (headerRect.Contains(e.mousePosition) && (!hasToggle || !toggleHitRect.Contains(e.mousePosition)))
                {
                    expanded = !expanded;
                    SessionState.SetBool(cardKey + ".init", true);
                    SessionState.SetBool(cardKey + ".fold", expanded);
                    e.Use();
                }
            }

            if (expanded)
            {
                EditorGUILayout.BeginVertical(s_CardBodyStyle);
            }

            s_CardStack.Push(new CardDrawRecord(outerRect, accentTone, expanded));
            return expanded;
        }

        /// <summary>
        /// Ends the current feature card started by <see cref="BeginFeatureCard"/>, drawing the crisp
        /// 1px outer frame and continuous 3px left status accent bar across the full card height.
        /// </summary>
        public static void EndFeatureCard()
        {
            if (s_CardStack.Count == 0)
            {
                return;
            }

            CardDrawRecord rec = s_CardStack.Pop();
            if (rec.Expanded)
            {
                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.EndVertical();

            if (IsRepaint() && rec.OuterRect.width > 1f && rec.OuterRect.height > 1f)
            {
                DrawBorder(rec.OuterRect, CardBorder, 1f);
                EditorGUI.DrawRect(
                    new Rect(rec.OuterRect.x, rec.OuterRect.y, AccentBarWidth, rec.OuterRect.height),
                    GetAccentColor(rec.Accent));
            }

            GUILayout.Space(5f);
        }

        // =====================================================================
        // 4. Spatial 2x2 Corner Radii Matrix (X=TL, Y=TR, Z=BR, W=BL)
        // =====================================================================

        /// <summary>
        /// Renders the unified/independent corner radii controls for <see cref="Components.ZMImage"/>
        /// and <see cref="Components.ZMRawImage"/>. In independent mode, presents a recessed 2x2 spatial
        /// matrix strictly mapped to Vector4(x=TL, y=TR, z=BR, w=BL).
        /// </summary>
        public static void DrawCornerMatrix(SerializedProperty cornerRadiiProp, ref bool uniformCorners)
        {
            EnsureStyles();
            if (cornerRadiiProp == null) return;

            bool prevUniform = uniformCorners;
            uniformCorners = EditorGUILayout.Toggle(
                new GUIContent("统一四角圆角", "勾选后使用单一圆角半径；取消勾选可分别设置左上、右上、左下、右下四角圆角"),
                uniformCorners);

            Vector4 r = cornerRadiiProp.vector4Value;
            bool mixed = cornerRadiiProp.hasMultipleDifferentValues;

            if (uniformCorners)
            {
                if (!prevUniform && !mixed)
                {
                    float unified = Mathf.Max(0f, r.x);
                    cornerRadiiProp.vector4Value = new Vector4(unified, unified, unified, unified);
                    r = cornerRadiiProp.vector4Value;
                }

                bool prevMixed = EditorGUI.showMixedValue;
                EditorGUI.showMixedValue = mixed;
                EditorGUI.BeginChangeCheck();
                float uniformVal = EditorGUILayout.FloatField(
                    new GUIContent("圆角半径 (px)", "统一应用到四角的高清 SDF 圆角像素半径"),
                    r.x);
                if (EditorGUI.EndChangeCheck())
                {
                    float clamped = Mathf.Max(0f, uniformVal);
                    cornerRadiiProp.vector4Value = new Vector4(clamped, clamped, clamped, clamped);
                }
                EditorGUI.showMixedValue = prevMixed;
                return;
            }

            // Independent 2x2 spatial matrix inside recessed dark container
            Rect matrixRect = EditorGUILayout.BeginVertical(s_MatrixOuterStyle);
            if (IsRepaint() && matrixRect.width > 1f && matrixRect.height > 1f)
            {
                EditorGUI.DrawRect(matrixRect, MatrixBg);
                DrawBorder(matrixRect, MatrixBorder, 1f);
                // Subtle center crosshair accent
                float midX = Mathf.Round(matrixRect.x + matrixRect.width * 0.5f);
                float midY = Mathf.Round(matrixRect.y + matrixRect.height * 0.5f);
                EditorGUI.DrawRect(new Rect(midX, matrixRect.y + 4f, 1f, matrixRect.height - 8f), MatrixCrosshair);
                EditorGUI.DrawRect(new Rect(matrixRect.x + 6f, midY, matrixRect.width - 12f, 1f), MatrixCrosshair);
            }

            int savedIndent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;

            bool prevMixedInd = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();

            // Row 1: Top-Left (x) | Top-Right (y)
            Rect row1 = GUILayoutUtility.GetRect(0f, EditorGUIUtility.singleLineHeight, GUILayout.ExpandWidth(true));
            float halfGap = 10f;
            float colW = Mathf.Max(80f, (row1.width - halfGap) * 0.5f);
            Rect tlRect = new Rect(row1.x, row1.y, colW, row1.height);
            Rect trRect = new Rect(row1.x + colW + halfGap, row1.y, colW, row1.height);

            float tl = DrawCornerCell(tlRect, "┌ 左上 (px)", "左上角圆角像素半径 (Vector4.x)", r.x, alignLabelRight: false);
            float tr = DrawCornerCell(trRect, "右上 ┐ (px)", "右上角圆角像素半径 (Vector4.y)", r.y, alignLabelRight: false);

            GUILayout.Space(5f);

            // Row 2: Bottom-Left (w) | Bottom-Right (z)
            Rect row2 = GUILayoutUtility.GetRect(0f, EditorGUIUtility.singleLineHeight, GUILayout.ExpandWidth(true));
            Rect blRect = new Rect(row2.x, row2.y, colW, row2.height);
            Rect brRect = new Rect(row2.x + colW + halfGap, row2.y, colW, row2.height);

            float bl = DrawCornerCell(blRect, "└ 左下 (px)", "左下角圆角像素半径 (Vector4.w)", r.w, alignLabelRight: false);
            float br = DrawCornerCell(brRect, "右下 ┘ (px)", "右下角圆角像素半径 (Vector4.z)", r.z, alignLabelRight: false);

            if (EditorGUI.EndChangeCheck())
            {
                // Exact Vector4 channel mapping: X=TL, Y=TR, Z=BR, W=BL
                cornerRadiiProp.vector4Value = new Vector4(
                    Mathf.Max(0f, tl),
                    Mathf.Max(0f, tr),
                    Mathf.Max(0f, br),
                    Mathf.Max(0f, bl));
            }

            EditorGUI.showMixedValue = prevMixedInd;
            EditorGUI.indentLevel = savedIndent;
            EditorGUILayout.EndVertical();
        }

        private static float DrawCornerCell(Rect cellRect, string label, string tooltip, float value, bool alignLabelRight)
        {
            float labelW = Mathf.Clamp(cellRect.width * 0.54f, 64f, 78f);
            Rect labelRect = new Rect(cellRect.x, cellRect.y, labelW, cellRect.height);
            Rect fieldRect = new Rect(labelRect.xMax + 4f, cellRect.y, Mathf.Max(32f, cellRect.xMax - labelRect.xMax - 4f), cellRect.height);

            s_TempContent.text = label;
            s_TempContent.tooltip = tooltip;
            GUI.Label(
                labelRect,
                s_TempContent,
                alignLabelRight ? s_MatrixLabelRightStyle : s_MatrixLabelLeftStyle);
            s_TempContent.tooltip = string.Empty;
            return EditorGUI.FloatField(fieldRect, value);
        }

        // =====================================================================
        // 5. Card Internal Primitives (SubDivider, CardTip, Compact Buttons)
        // =====================================================================

        public static void DrawSubDivider()
        {
            EnsureStyles();
            GUILayout.Space(4f);
            Rect r = GUILayoutUtility.GetRect(0f, 1f, GUILayout.ExpandWidth(true));
            if (IsRepaint() && r.width > 1f)
            {
                EditorGUI.DrawRect(r, SubDividerColor);
            }
            GUILayout.Space(4f);
        }

        public static void DrawCardTip(string text, AccentTone tone = AccentTone.Blue)
        {
            EnsureStyles();
            if (string.IsNullOrEmpty(text)) return;

            GUILayout.Space(4f);
            Rect outer = EditorGUILayout.BeginVertical(s_TipOuterStyle);

            if (IsRepaint() && outer.width > 1f && outer.height > 1f)
            {
                EditorGUI.DrawRect(outer, TipBg);
                DrawBorder(outer, TipBorder, 1f);
                EditorGUI.DrawRect(new Rect(outer.x, outer.y, 2f, outer.height), GetAccentColor(tone));
            }

            GUILayout.Label(text, s_TipTextStyle);
            EditorGUILayout.EndVertical();
        }

        public static void DrawKeyValueRow(string label, string value, PillTone badgeTone = PillTone.Blue)
        {
            EnsureStyles();
            Rect row = GUILayoutUtility.GetRect(0f, 20f, GUILayout.ExpandWidth(true));
            if (!IsRepaint() || row.width < 10f) return;

            s_TempContent.text = value ?? string.Empty;
            float pillW = Mathf.Ceil(s_PillTextStyle.CalcSize(s_TempContent).x) + 14f;
            float pillH = 16f;
            Rect pillRect = new Rect(row.xMax - pillW, row.y + (row.height - pillH) * 0.5f, pillW, pillH);
            Rect labelRect = new Rect(row.x, row.y, Mathf.Max(20f, pillRect.x - row.x - 8f), row.height);

            GUI.Label(labelRect, label, s_MatrixLabelLeftStyle);
            DrawSummaryPill(pillRect, value, badgeTone);
        }

        public static bool DrawCompactButton(string label, float height = 22f, params GUILayoutOption[] options)
        {
            EnsureStyles();
            if (options != null && options.Length > 0)
            {
                var merged = new GUILayoutOption[options.Length + 1];
                merged[0] = GUILayout.Height(height);
                Array.Copy(options, 0, merged, 1, options.Length);
                return GUILayout.Button(label, s_ActionButtonStyle, merged);
            }
            return GUILayout.Button(label, s_ActionButtonStyle, GUILayout.Height(height));
        }

        public static void DrawMiniPath(string label, string path)
        {
            EnsureStyles();
            GUILayout.Space(2f);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(label + "：", s_MiniPathStyle, GUILayout.ExpandWidth(false));
                GUILayout.Label(string.IsNullOrEmpty(path) ? "（未保存）" : path, s_MiniPathStyle);
            }
        }

        public static string FormatNumber(float v)
        {
            if (Mathf.Approximately(v, Mathf.Round(v)))
            {
                return Mathf.RoundToInt(v).ToString();
            }
            return v.ToString("0.##");
        }

        // =====================================================================
        // Low-Level Repaint Primitives
        // =====================================================================

        private static bool IsRepaint()
        {
            return Event.current != null && Event.current.type == EventType.Repaint;
        }

        private static void DrawSummaryPill(Rect rect, string text, PillTone tone)
        {
            GetPillColors(tone, out Color fill, out Color border, out Color textColor);
            DrawRoundedRect(rect, fill, border, 4f);

            Color prev = s_PillTextStyle.normal.textColor;
            s_PillTextStyle.normal.textColor = textColor;
            GUI.Label(rect, text, s_PillTextStyle);
            s_PillTextStyle.normal.textColor = prev;
        }

        private static void DrawRoundedRect(Rect rect, Color fill, Color border, float radius)
        {
            if (rect.width <= 1f || rect.height <= 1f) return;
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, fill, 0f, radius);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, border, 1f, radius);
        }

        private static void DrawBorder(Rect rect, Color color, float thickness)
        {
            if (rect.width <= 1f || rect.height <= 1f) return;
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, thickness), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, thickness, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }
    }
}
