using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using ZM.UIKit.Core;

namespace ZM.UIKit.Components
{
    public enum ZMEmojiButtonMode : byte
    {
        [InspectorName("图文胶囊模式 (Capsule)")]
        Capsule = 0,
        [InspectorName("纯表情图标模式 (EmojiIcon)")]
        EmojiIcon = 1,
        [InspectorName("表情回应点赞模式 (Reaction)")]
        Reaction = 2
    }

    public enum ZMEmojiButtonStyle : byte
    {
        [InspectorName("主色调蓝 (Primary)")]
        Primary = 0,
        [InspectorName("红包绯红 (Danger)")]
        Danger = 1,
        [InspectorName("鎏金战报 (Gold)")]
        Gold = 2,
        [InspectorName("翠绿确认 (Success)")]
        Success = 3,
        [InspectorName("深灰次要 (Subtle)")]
        Subtle = 4
    }

    /// <summary>
    /// Three-in-one interactive Emoji button inheriting <see cref="ZMButton"/> (retaining 1.05x press scale,
    /// anti-spam cooldown, ScrollRect drag pass-through, audio SPI, and native 4-direction raycastPadding):
    /// 1) <see cref="ZMEmojiButtonMode.Capsule"/>: Single-pass SDF pill with preset theme + Emoji + action text;
    /// 2) <see cref="ZMEmojiButtonMode.EmojiIcon"/>: Borderless full-color Emoji button with expanded -20px hit padding;
    /// 3) <see cref="ZMEmojiButtonMode.Reaction"/>: Feishu/Discord style reaction pill (<c>👍 12</c>) with 0-GC +1/-1 toggle.
    /// Also powers <see cref="ZMText"/> <c>&lt;zmbtn&gt;</c> inline chat buttons via zero-GC object pooling.
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMEmojiButton.png")]
#endif
    [DisallowMultipleComponent]
    public class ZMEmojiButton : ZMButton
    {
        [Serializable]
        public sealed class ReactionToggledEvent : UnityEvent<bool, int> { }

        private static readonly Color ColPrimaryBg = new Color(0.145f, 0.388f, 0.922f, 1f);
        private static readonly Color ColPrimaryOutline = new Color(0.376f, 0.647f, 0.980f, 0.9f);
        private static readonly Color ColDangerBg = new Color(0.863f, 0.149f, 0.149f, 1f);
        private static readonly Color ColDangerOutline = new Color(0.988f, 0.647f, 0.647f, 0.85f);
        private static readonly Color ColGoldBg = new Color(0.706f, 0.459f, 0.035f, 1f);
        private static readonly Color ColGoldOutline = new Color(0.988f, 0.827f, 0.302f, 0.95f);
        private static readonly Color ColSuccessBg = new Color(0.086f, 0.639f, 0.290f, 1f);
        private static readonly Color ColSuccessOutline = new Color(0.525f, 0.937f, 0.675f, 0.9f);
        private static readonly Color ColSubtleBg = new Color(0.176f, 0.227f, 0.310f, 1f);
        private static readonly Color ColSubtleOutline = new Color(0.392f, 0.455f, 0.545f, 0.85f);

        private static readonly Color ColReactOnBg = new Color(0.118f, 0.267f, 0.522f, 1f);
        private static readonly Color ColReactOnOutline = new Color(0.220f, 0.741f, 0.973f, 1f);
        private static readonly Color ColReactOffBg = new Color(0.118f, 0.161f, 0.231f, 0.96f);
        private static readonly Color ColReactOffOutline = new Color(0.278f, 0.333f, 0.412f, 0.85f);

        [SerializeField] private ZMEmojiButtonMode m_Mode = ZMEmojiButtonMode.Capsule;
        [SerializeField] private ZMEmojiButtonStyle m_Style = ZMEmojiButtonStyle.Primary;
        [SerializeField] private string m_Emoji = "🚀";
        [SerializeField] private string m_LabelText = "立即加入";
        [SerializeField] private string m_InlineButtonId;

        [SerializeField] private int m_ReactionCount = 12;
        [SerializeField] private bool m_IsReacted;
        [SerializeField] private ReactionToggledEvent m_OnReactionToggled = new ReactionToggledEvent();

        [SerializeField] private ZMImage m_BackgroundImage;
        [SerializeField] private ZMText m_ContentText;
        [SerializeField] private bool m_AutoExpandIconHitPadding = true;
        [SerializeField] private Vector4 m_IconHitPadding = new Vector4(-DefaultHitExpansion, -DefaultHitExpansion, -DefaultHitExpansion, -DefaultHitExpansion);

        public ReactionToggledEvent OnReactionToggled => m_OnReactionToggled;

        public ZMEmojiButtonMode Mode
        {
            get => m_Mode;
            set { m_Mode = value; RefreshVisuals(); }
        }

        public ZMEmojiButtonStyle Style
        {
            get => m_Style;
            set { m_Style = value; RefreshVisuals(); }
        }

        public string Emoji
        {
            get => m_Emoji;
            set { m_Emoji = value ?? string.Empty; m_CachedPreprocessedEmoji = null; RefreshVisuals(); }
        }

        public string LabelText
        {
            get => m_LabelText;
            set { m_LabelText = value ?? string.Empty; RefreshVisuals(); }
        }

        public string InlineButtonId
        {
            get => m_InlineButtonId;
            set => m_InlineButtonId = value;
        }

        public int ReactionCount
        {
            get => m_ReactionCount;
            set { m_ReactionCount = Mathf.Max(0, value); RefreshReactionTextZeroGc(); }
        }

        public bool IsReacted
        {
            get => m_IsReacted;
            set { m_IsReacted = value; RefreshVisuals(); }
        }

        public ZMImage BackgroundImage
        {
            get => m_BackgroundImage;
            set { m_BackgroundImage = value; if (value != null) targetGraphic = value; }
        }

        public ZMText ContentText
        {
            get => m_ContentText;
            set => m_ContentText = value;
        }

        public bool AutoExpandIconHitPadding
        {
            get => m_AutoExpandIconHitPadding;
            set { m_AutoExpandIconHitPadding = value; RefreshVisuals(); }
        }

        public Vector4 IconHitPadding
        {
            get => m_IconHitPadding;
            set { m_IconHitPadding = value; RefreshVisuals(); }
        }

        private readonly char[] m_ReactionBuffer = new char[64];
        private string m_CachedPreprocessedEmoji;
        private bool m_AppliedEmojiIconHitPadding;

        protected override void Awake()
        {
            base.Awake();
            if (m_BackgroundImage == null) m_BackgroundImage = GetComponent<ZMImage>();
            if (m_ContentText == null) m_ContentText = GetComponentInChildren<ZMText>(includeInactive: true);
            if (m_ContentText != null) m_ContentText.EnableEmojiPreprocess = true;
            RefreshVisuals();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            RefreshVisuals();
        }

        public void EnsureVisualChildren(TMP_FontAsset fontAsset = null)
        {
            if (m_BackgroundImage == null)
            {
                m_BackgroundImage = GetComponent<ZMImage>();
                if (m_BackgroundImage == null)
                {
                    m_BackgroundImage = gameObject.AddComponent<ZMImage>();
                }
            }
            m_BackgroundImage.ShapeMode = ZMShapeMode.RoundedRect;
            m_BackgroundImage.raycastTarget = true;
            if (m_BackgroundImage.raycastPadding == Vector4.zero)
            {
                m_BackgroundImage.raycastPadding = ConfiguredDefaultRaycastPadding;
            }
            targetGraphic = m_BackgroundImage;

            if (m_ContentText == null)
            {
                m_ContentText = GetComponentInChildren<ZMText>(includeInactive: true);
                if (m_ContentText == null)
                {
                    var labelGo = new GameObject("Content", typeof(RectTransform));
                    labelGo.layer = gameObject.layer;
                    labelGo.transform.SetParent(transform, false);
                    RectTransform rt = labelGo.GetComponent<RectTransform>();
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = new Vector2(8f, 2f);
                    rt.offsetMax = new Vector2(-8f, -2f);

                    m_ContentText = labelGo.AddComponent<ZMText>();
                    m_ContentText.alignment = TextAlignmentOptions.Center;
                    ZMUnityCompat.SetWordWrapping(m_ContentText, false);
                    m_ContentText.raycastTarget = false;
                }
            }

            if (m_ContentText != null)
            {
                m_ContentText.EnableEmojiPreprocess = true;
            }

            if (fontAsset != null && m_ContentText != null)
            {
                m_ContentText.font = fontAsset;
                if (fontAsset.material != null)
                {
                    m_ContentText.fontSharedMaterial = fontAsset.material;
                }
            }

            RefreshVisuals();
        }

        public void ConfigureCapsule(string emoji, string label, ZMEmojiButtonStyle style = ZMEmojiButtonStyle.Primary, float fontSize = 18f)
        {
            m_Mode = ZMEmojiButtonMode.Capsule;
            m_Style = style;
            m_Emoji = emoji ?? string.Empty;
            m_LabelText = label ?? string.Empty;
            m_CachedPreprocessedEmoji = null;
            if (m_ContentText != null && fontSize > 0f)
            {
                m_ContentText.fontSize = fontSize;
            }
            RefreshVisuals();
        }

        public void ConfigureEmojiIcon(string emoji, float fontSize = 24f)
        {
            m_Mode = ZMEmojiButtonMode.EmojiIcon;
            m_Emoji = emoji ?? string.Empty;
            m_LabelText = string.Empty;
            m_CachedPreprocessedEmoji = null;
            if (m_ContentText != null && fontSize > 0f)
            {
                m_ContentText.fontSize = fontSize;
            }
            RefreshVisuals();
        }

        public void ConfigureReaction(string emoji, int count, bool isReacted = false, float fontSize = 18f)
        {
            m_Mode = ZMEmojiButtonMode.Reaction;
            m_Emoji = emoji ?? string.Empty;
            m_ReactionCount = Mathf.Max(0, count);
            m_IsReacted = isReacted;
            m_CachedPreprocessedEmoji = null;
            if (m_ContentText != null && fontSize > 0f)
            {
                m_ContentText.fontSize = fontSize;
            }
            RefreshVisuals();
        }

        public void SetReaction(int count, bool isReacted, bool notify = false)
        {
            m_ReactionCount = Mathf.Max(0, count);
            m_IsReacted = isReacted;
            RefreshVisuals();
            if (notify)
            {
                m_OnReactionToggled?.Invoke(m_IsReacted, m_ReactionCount);
            }
        }

        public void ToggleReaction()
        {
            if (m_IsReacted)
            {
                m_IsReacted = false;
                m_ReactionCount = Mathf.Max(0, m_ReactionCount - 1);
            }
            else
            {
                m_IsReacted = true;
                m_ReactionCount++;
            }

            ApplyBackgroundVisuals();
            RefreshReactionTextZeroGc();
            m_OnReactionToggled?.Invoke(m_IsReacted, m_ReactionCount);
        }

        protected override void OnZMClickAccepted()
        {
            base.OnZMClickAccepted();
            if (m_Mode == ZMEmojiButtonMode.Reaction)
            {
                ToggleReaction();
            }
        }

        public void RefreshVisuals()
        {
            ApplyBackgroundVisuals();
            ApplyContentTextVisuals();
        }

        private void ApplyBackgroundVisuals()
        {
            if (m_BackgroundImage == null) return;

            RectTransform rt = transform as RectTransform;
            float h = rt != null && rt.rect.height > 2f ? rt.rect.height : (rt != null && rt.sizeDelta.y > 2f ? rt.sizeDelta.y : 36f);

            switch (m_Mode)
            {
                case ZMEmojiButtonMode.EmojiIcon:
                    m_BackgroundImage.ShapeMode = ZMShapeMode.None;
                    m_BackgroundImage.SetOutline(0f, Color.clear);
                    m_BackgroundImage.color = new Color(1f, 1f, 1f, 0.001f);
                    m_BackgroundImage.raycastTarget = true;
                    if (m_AutoExpandIconHitPadding)
                    {
                        m_BackgroundImage.raycastPadding = m_IconHitPadding;
                        m_AppliedEmojiIconHitPadding = true;
                    }
                    break;

                case ZMEmojiButtonMode.Reaction:
                    m_BackgroundImage.ShapeMode = ZMShapeMode.RoundedRect;
                    m_BackgroundImage.SetCornerRadii(h * 0.5f);
                    m_BackgroundImage.color = m_IsReacted ? ColReactOnBg : ColReactOffBg;
                    m_BackgroundImage.SetOutline(1.5f, m_IsReacted ? ColReactOnOutline : ColReactOffOutline);
                    m_BackgroundImage.raycastTarget = true;
                    if (m_AppliedEmojiIconHitPadding)
                    {
                        m_BackgroundImage.raycastPadding = ConfiguredDefaultRaycastPadding;
                        m_AppliedEmojiIconHitPadding = false;
                    }
                    break;

                default: // Capsule
                    m_BackgroundImage.ShapeMode = ZMShapeMode.RoundedRect;
                    m_BackgroundImage.SetCornerRadii(h * 0.5f);
                    GetStyleColors(m_Style, out Color bgCol, out Color outlineCol);
                    m_BackgroundImage.color = bgCol;
                    m_BackgroundImage.SetOutline(1.25f, outlineCol);
                    m_BackgroundImage.raycastTarget = true;
                    if (m_AppliedEmojiIconHitPadding)
                    {
                        m_BackgroundImage.raycastPadding = ConfiguredDefaultRaycastPadding;
                        m_AppliedEmojiIconHitPadding = false;
                    }
                    break;
            }
        }

        private void ApplyContentTextVisuals()
        {
            if (m_ContentText == null) return;

            switch (m_Mode)
            {
                case ZMEmojiButtonMode.EmojiIcon:
                    m_ContentText.rectTransform.offsetMin = Vector2.zero;
                    m_ContentText.rectTransform.offsetMax = Vector2.zero;
                    m_ContentText.color = Color.white;
                    m_ContentText.fontStyle = FontStyles.Normal;
                    m_ContentText.text = m_Emoji ?? string.Empty;
                    break;

                case ZMEmojiButtonMode.Reaction:
                    m_ContentText.rectTransform.offsetMin = new Vector2(8f, 2f);
                    m_ContentText.rectTransform.offsetMax = new Vector2(-8f, -2f);
                    m_ContentText.color = m_IsReacted
                        ? new Color(0.49f, 0.85f, 1f, 1f)
                        : new Color(0.89f, 0.92f, 0.96f, 1f);
                    m_ContentText.fontStyle = FontStyles.Bold;
                    RefreshReactionTextZeroGc();
                    break;

                default: // Capsule
                    m_ContentText.rectTransform.offsetMin = new Vector2(8f, 2f);
                    m_ContentText.rectTransform.offsetMax = new Vector2(-8f, -2f);
                    m_ContentText.color = Color.white;
                    m_ContentText.fontStyle = FontStyles.Bold;
                    if (string.IsNullOrEmpty(m_Emoji))
                    {
                        m_ContentText.text = m_LabelText ?? string.Empty;
                    }
                    else if (string.IsNullOrEmpty(m_LabelText))
                    {
                        m_ContentText.text = m_Emoji;
                    }
                    else
                    {
                        m_ContentText.text = $"{m_Emoji} {m_LabelText}";
                    }
                    break;
            }
        }

        /// <summary>
        /// Updates Reaction pill label (<c>👍 12</c>) with 0-GC char buffer + <c>SetCharArray</c>.
        /// </summary>
        private void RefreshReactionTextZeroGc()
        {
            if (m_ContentText == null) return;

            if (m_CachedPreprocessedEmoji == null)
            {
                string rawEmoji = m_Emoji ?? string.Empty;
                m_CachedPreprocessedEmoji = m_ContentText.textPreprocessor != null
                    ? m_ContentText.textPreprocessor.PreprocessText(rawEmoji)
                    : rawEmoji;
            }

            int pos = 0;
            int emojiLen = Mathf.Min(m_CachedPreprocessedEmoji.Length, m_ReactionBuffer.Length - 16);
            for (int i = 0; i < emojiLen; i++)
            {
                m_ReactionBuffer[pos++] = m_CachedPreprocessedEmoji[i];
            }

            if (pos > 0)
            {
                m_ReactionBuffer[pos++] = ' ';
            }
            pos += ZMZeroGcFormatter.WriteInt(m_ReactionBuffer, pos, m_ReactionCount, false);
            m_ContentText.SetCharArray(m_ReactionBuffer, 0, pos);
        }

        public static ZMEmojiButtonStyle ParseStyle(string styleName)
        {
            if (string.IsNullOrEmpty(styleName)) return ZMEmojiButtonStyle.Primary;
            if (styleName.Equals("danger", StringComparison.OrdinalIgnoreCase)
                || styleName.Equals("red", StringComparison.OrdinalIgnoreCase))
            {
                return ZMEmojiButtonStyle.Danger;
            }
            if (styleName.Equals("gold", StringComparison.OrdinalIgnoreCase)
                || styleName.Equals("amber", StringComparison.OrdinalIgnoreCase))
            {
                return ZMEmojiButtonStyle.Gold;
            }
            if (styleName.Equals("success", StringComparison.OrdinalIgnoreCase)
                || styleName.Equals("green", StringComparison.OrdinalIgnoreCase))
            {
                return ZMEmojiButtonStyle.Success;
            }
            if (styleName.Equals("subtle", StringComparison.OrdinalIgnoreCase)
                || styleName.Equals("gray", StringComparison.OrdinalIgnoreCase))
            {
                return ZMEmojiButtonStyle.Subtle;
            }
            return ZMEmojiButtonStyle.Primary;
        }

        public static ZMEmojiButtonMode ParseMode(string modeName)
        {
            if (string.IsNullOrEmpty(modeName)) return ZMEmojiButtonMode.Capsule;
            if (modeName.Equals("icon", StringComparison.OrdinalIgnoreCase)
                || modeName.Equals("emoji", StringComparison.OrdinalIgnoreCase)
                || modeName.Equals("emojiicon", StringComparison.OrdinalIgnoreCase))
            {
                return ZMEmojiButtonMode.EmojiIcon;
            }
            if (modeName.Equals("reaction", StringComparison.OrdinalIgnoreCase))
            {
                return ZMEmojiButtonMode.Reaction;
            }
            return ZMEmojiButtonMode.Capsule;
        }

        private static void GetStyleColors(ZMEmojiButtonStyle style, out Color bg, out Color outline)
        {
            switch (style)
            {
                case ZMEmojiButtonStyle.Danger:
                    bg = ColDangerBg;
                    outline = ColDangerOutline;
                    break;
                case ZMEmojiButtonStyle.Gold:
                    bg = ColGoldBg;
                    outline = ColGoldOutline;
                    break;
                case ZMEmojiButtonStyle.Success:
                    bg = ColSuccessBg;
                    outline = ColSuccessOutline;
                    break;
                case ZMEmojiButtonStyle.Subtle:
                    bg = ColSubtleBg;
                    outline = ColSubtleOutline;
                    break;
                default:
                    bg = ColPrimaryBg;
                    outline = ColPrimaryOutline;
                    break;
            }
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            m_IconHitPadding = ConfiguredDefaultRaycastPadding;
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            m_ReactionCount = Mathf.Max(0, m_ReactionCount);
            m_CachedPreprocessedEmoji = null;
            RefreshVisuals();
        }
#endif
    }
}
