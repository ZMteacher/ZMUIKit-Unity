using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;
using ZM.UIKit.Synergy;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// Component-level 3-state policy for Arabic contextual shaping and BiDi reordering on <see cref="ZMText"/>.
    /// - <see cref="Auto"/> (Default): follows <see cref="ZMUIKitSettings.RtlArabicSupport"/> and current localization RTL state;
    /// - <see cref="ForceOff"/>: always disabled on this component regardless of global settings;
    /// - <see cref="ForceOn"/>: always enabled on this component even when global RTL support is <c>Disabled</c>.
    /// </summary>
    public enum ZMArabicRtlMode : byte
    {
        [InspectorName("自动 (Auto · 跟随全局策略)")]
        Auto = 0,
        [InspectorName("强制关闭 (ForceOff)")]
        ForceOff = 1,
        [InspectorName("强制开启 (ForceOn)")]
        ForceOn = 2
    }

    /// <summary>
    /// High-performance TMP text component with:
    /// - 0-GC numeric, float, countdown, and localized abbreviated number formatting (SetCharArray);
    /// - ScriptableObject style presets (<see cref="ZMTextStylePreset"/>) &amp; global font scale support;
    /// - O(1) localization binding via <see cref="IUILocalizationBridge"/>;
    /// - Zero-config built-in full-color Emoji (<c>Resources/Emoji/ZMEmoji_Lite</c>) + <see cref="ZMEmojiPreprocessor"/>
    ///   &amp; pluggable RTL preprocessor hook;
    /// - Zero persistent Update() (typewriter runs on-demand via <see cref="ZMUITickManager"/>).
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMText.png")]
#endif
    [DisallowMultipleComponent]
    public class ZMText : TextMeshProUGUI, IZMTickable, IZMWindowVisibilityObserver, ITextPreprocessor
    {
        public const string InlineButtonLinkPrefix = "__zmbtn_";
        private static readonly int s_InlineButtonLinkPrefixHashExact = ComputeTmpSimpleHash(InlineButtonLinkPrefix, toUpperAscii: false);
        private static readonly int s_InlineButtonLinkPrefixHashUpper = ComputeTmpSimpleHash(InlineButtonLinkPrefix, toUpperAscii: true);

        // Shared main-thread scratch buffers (with reentrancy guard) to eliminate per-instance heap bloat
        private static readonly List<TMP_SubMeshUI> s_SubMeshScratch = new List<TMP_SubMeshUI>(8);
        private static bool s_SubMeshScratchInUse;
        private static readonly StringBuilder s_InlinePreprocessSb = new StringBuilder(256);
        private static bool s_InlinePreprocessSbInUse;
        private static ZMArabicPreprocessor s_SharedArabicPreprocessor;
        private static bool s_SharedArabicInUse;

        // Shared O(1) localization dispatch list (eliminates per-instance delegate + O(N^2) multicast array churn)
        private static readonly List<ZMText> s_ActiveLocalizationTexts = new List<ZMText>(64);
        private static IUILocalizationBridge s_SubscribedLocBridge;
        private static readonly Action<ZMLanguageChangedEventArgs> s_StaticLanguageChangedHandler = HandleStaticLanguageChanged;

        string ITextPreprocessor.PreprocessText(string text)
        {
            m_LastPreprocessRanEmojiRewrite = false;
            m_LastPreprocessRanArabicShaping = false;

            if (string.IsNullOrEmpty(text))
            {
                ClearInlineButtonsIfPresent();
                return text;
            }

            string result = text;

            // Inline <zmbtn ...> interactive button engine runs BEFORE Emoji preprocessing
            // so ZMEmojiButton receives clean raw Emoji strings and renders them in full color.
            // Fast-prune plain text without '<' to avoid scanning every string for "<zmbtn".
            if (result.IndexOf('<') >= 0
                && (m_EnableInlineButtons || result.IndexOf("<zmbtn", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                result = PreprocessInlineButtons(result);
            }
            else
            {
                ClearInlineButtonsIfPresent();
            }

            if (m_EnableEmojiPreprocess)
            {
                // Layer 3 zero-GC fast-scan: plain ASCII/CJK text without surrogates, BMP emoji code points,
                // or <sprite tags short-circuits with 0 allocations and zero sprite sub-mesh overhead.
                bool hasCustomEmojiPreprocessor = m_EmojiPreprocessor != null;
                if (hasCustomEmojiPreprocessor || ZMEmojiPreprocessor.ContainsPotentialEmojiOrSpriteTag(result))
                {
                    EnsureDefaultEmojiSpriteAsset();
                    TMP_SpriteAsset activeSpriteAsset = GetActiveEmojiSpriteAsset();
                    string beforeEmoji = result;
                    if (hasCustomEmojiPreprocessor)
                    {
                        m_EmojiPreprocessor.StripRegionFlags = m_StripRegionFlags;
                        m_EmojiPreprocessor.SpriteAsset = activeSpriteAsset;
                        result = m_EmojiPreprocessor.PreprocessText(result);
                    }
                    else
                    {
                        result = ZMEmojiPreprocessor.Preprocess(
                            result,
                            m_StripRegionFlags,
                            activeSpriteAsset,
                            rewriteUnicodeToSpriteTags: true);
                    }
                    m_LastPreprocessRanEmojiRewrite = !ReferenceEquals(beforeEmoji, result);
                }
            }

            // Layer 1 & 2 O(1) gate: when global RTL & Arabic Support is Disabled and this component is not ForceOn,
            // bypass Arabic shaping / BiDi completely in O(1) with zero localization lookup or allocation.
            bool arabicActive = IsArabicRtlEffective();
            IZMTextPreprocessor rtl = m_CustomPreprocessor ?? s_GlobalRtlPreprocessor;
            bool runCustomRtl = !arabicActive && m_EnableRtlPreprocess && rtl != null
                && ZMUIKitSettings.RtlArabicSupport != ZMRtlArabicGlobalPolicy.Disabled
                && ZMUIKitSettings.IsRtlArabicGloballyActive(ZMUIKitServices.Localization.IsRightToLeft);

            if (arabicActive || runCustomRtl)
            {
                // Layer 3 zero-GC codepoint fast-scan short-circuit: pure LTR text (ASCII/CJK without Arabic,
                // Hebrew, or BiDi control code points) takes the direct LTR fast path with 0 shaping/BiDi work.
                if (ZMArabicPreprocessor.ContainsRtlOrBidi(result))
                {
#if ZM_UIKIT_UGUI_2
                    // Unity 6 (com.unity.ugui 2.0+) supports native Advanced Text Generator; only run managed RTL if explicitly forced or custom preprocessor provided
                    bool useManagedArabic = rtl != null || arabicActive;
#else
                    bool useManagedArabic = true;
#endif
                    if (useManagedArabic)
                    {
                        bool isRtl = arabicActive || isRightToLeftText || ZMUIKitServices.Localization.IsRightToLeft;
                        if (rtl != null)
                        {
                            result = rtl.Process(result, isRtl);
                            m_LastPreprocessRanArabicShaping = true;
                        }
                        else if (arabicActive)
                        {
                            result = ProcessArabicShared(result, isRtl);
                            m_LastPreprocessRanArabicShaping = true;
                        }
                    }
                }
            }

            return result;
        }

        private static string ProcessArabicShared(string input, bool isRtl)
        {
            if (!s_SharedArabicInUse)
            {
                s_SharedArabicInUse = true;
                try
                {
                    s_SharedArabicPreprocessor ??= new ZMArabicPreprocessor();
                    return s_SharedArabicPreprocessor.Process(input, isRtl);
                }
                finally
                {
                    s_SharedArabicInUse = false;
                }
            }

            var fallback = new ZMArabicPreprocessor();
            return fallback.Process(input, isRtl);
        }

        [Serializable]
        public sealed class InlineButtonClickEvent : UnityEvent<string, ZMEmojiButton> { }

        private struct InlineButtonSpec
        {
            public string Id;
            public string Emoji;
            public string Label;
            public ZMEmojiButtonMode Mode;
            public ZMEmojiButtonStyle Style;
            public float EstimatedWidth;
            public float EstimatedHeight;
        }

        private sealed class InlineButtonSlot
        {
            public ZMEmojiButton Button;
            public RectTransform Rect;
            public string BoundId;
            public UnityAction ClickHandler;
        }

        private static IZMTextPreprocessor s_GlobalRtlPreprocessor;

        [SerializeField] private ZMTextStylePreset m_StylePreset;
        [SerializeField] private string m_LocalizationKey;
        [SerializeField] private bool m_UseGlobalFontScale = true;

        [SerializeField] private bool m_EnableEmojiPreprocess;
        [SerializeField] private bool m_StripRegionFlags = true;
        [SerializeField] private bool m_EnableRtlPreprocess;
        [SerializeField] private ZMArabicRtlMode m_ArabicRtlMode = ZMArabicRtlMode.Auto;
        [SerializeField, HideInInspector] private bool m_EnableArabicRtl;
        [SerializeField] private bool m_EnableInlineButtons;
        [SerializeField] private InlineButtonClickEvent m_OnInlineButtonClicked;

        [SerializeField] private bool m_UseOutline;
        [SerializeField] private ZMTextOutlineMode m_OutlineMode = ZMTextOutlineMode.Outer;
        [SerializeField] private Color m_OutlineColor = Color.black;
        [SerializeField, Range(0f, 0.5f)] private float m_OutlineWidth = 0.18f;
        [SerializeField] private bool m_UseShadow;
        [SerializeField] private Color m_ShadowColor = new Color(0f, 0f, 0f, 0.5f);
        [SerializeField] private Vector2 m_ShadowOffset = new Vector2(0.5f, -0.5f);
        [SerializeField, Range(0f, 1f)] private float m_ShadowSoftness = 0.2f;

        private char[] m_FormatBuffer;
        private ZMEmojiPreprocessor m_EmojiPreprocessor;
        private IZMTextPreprocessor m_CustomPreprocessor;
        private UIAssetHandle<TMP_FontAsset> m_DynamicFontHandle;
        private IZMWindowAssetScope m_DynamicFontAssetScope;
        private ZMWindowVisibilityScope m_VisibilityScope;

        // Hash-pooled independent outline/shadow material state (never mutates font.material)
        private struct SubMeshEffectBinding
        {
            public TMP_SubMeshUI SubMesh;
            public Material BaseMaterial;
            public Material PooledMaterial;
            public ZMTmpEffectMaterialKey Key;
        }

        private Material m_BaseUnstyledMaterial;
        private Material m_PooledEffectMaterial;
        private ZMTmpEffectMaterialKey m_PooledEffectKey;
        private bool m_HasPooledEffect;
        private List<SubMeshEffectBinding> m_SubMeshBindings;

        private float m_BaseFontSize;
        private bool m_HasBaseFontSize;
        private int m_LocalizationListIndex = -1;

        // On-demand typewriter state
        private bool m_IsTypewriting;
        private bool m_TypewriterPausedByVisibility;
        private float m_CharsPerSecond;
        private float m_TypewriterProgress;
        private Action m_OnTypewriterComplete;

        // On-demand 0-GC numeric roll animation state (value types only -> 0 overhead when unused)
        private bool m_IsRollingNumber;
        private bool m_RollPausedByVisibility;
        private long m_CurrentNumericValue;
        private long m_RollStartValue;
        private long m_RollTargetValue;
        private long m_LastRolledDisplayValue = long.MinValue;
        private float m_RollElapsed;
        private float m_RollDuration;
        private bool m_RollAbbreviated;
        private bool m_RollUseThousandsSeparator;
        private ZMAbbrevLocale m_RollAbbrevLocale = ZMAbbrevLocale.Auto;
        private int m_RollAbbrevDecimals = 1;
        private char[] m_LastRollChars;
        private int m_LastRollCharsLen = -1;

        // Lazy-allocated <zmbtn> inline button pool state (null for ordinary text -> 0 memory overhead)
        private List<InlineButtonSpec> m_InlineButtonSpecs;
        private List<InlineButtonSlot> m_ActiveInlineButtons;
        private Stack<InlineButtonSlot> m_InlineButtonPool;
        private Action<UnityEngine.Object> m_TmpTextChangedDelegate;
        private bool m_InlineButtonsDirty;
        private bool m_IsListeningTmpTextChanged;
        private bool m_LastPreprocessRanEmojiRewrite;
        private bool m_LastPreprocessRanArabicShaping;

        public int TickSlotIndex { get; set; } = -1;
        public bool IsTypewriting => m_IsTypewriting;
        public bool IsRollingNumber => m_IsRollingNumber;
        public long CurrentNumericValue => m_CurrentNumericValue;
        public int ActiveInlineButtonCount => m_ActiveInlineButtons != null ? m_ActiveInlineButtons.Count : 0;
        public int PooledInlineButtonCount => m_InlineButtonPool != null ? m_InlineButtonPool.Count : 0;
        public bool IsListeningTmpTextChanged => m_IsListeningTmpTextChanged;
        public bool LastPreprocessRanEmojiRewrite => m_LastPreprocessRanEmojiRewrite;
        public bool LastPreprocessRanArabicShaping => m_LastPreprocessRanArabicShaping;
        public InlineButtonClickEvent OnInlineButtonClicked =>
            m_OnInlineButtonClicked ?? (m_OnInlineButtonClicked = new InlineButtonClickEvent());

        public bool EnableInlineButtons
        {
            get => m_EnableInlineButtons;
            set
            {
                if (m_EnableInlineButtons == value) return;
                m_EnableInlineButtons = value;
                EnsureTextPreprocessorBound();
                SetVerticesDirty();
                SetAllDirty();
            }
        }

        public ZMTextStylePreset StylePreset => m_StylePreset;
        public string LocalizationKey => m_LocalizationKey;

        /// <summary>
        /// Component-level 3-state Arabic &amp; BiDi strategy (<see cref="ZMArabicRtlMode.Auto"/> by default).
        /// Seamlessly migrates legacy serialized <c>m_EnableArabicRtl = true</c> assets as <see cref="ZMArabicRtlMode.ForceOn"/>.
        /// </summary>
        public ZMArabicRtlMode ArabicRtlMode
        {
            get => ResolveArabicRtlMode();
            set
            {
                ZMArabicRtlMode current = ResolveArabicRtlMode();
                bool legacyMismatch = m_EnableArabicRtl != (value == ZMArabicRtlMode.ForceOn);
                if (current == value && m_ArabicRtlMode == value && !legacyMismatch) return;

                m_ArabicRtlMode = value;
                m_EnableArabicRtl = value == ZMArabicRtlMode.ForceOn;
                if (value == ZMArabicRtlMode.ForceOn)
                {
                    // Managed ZMArabicPreprocessor already reorders into visual L-to-R order; avoid double-reversal by TMP
                    isRightToLeftText = false;
                    // Never pull cursive Arabic Presentation Forms apart with positive tracking
                    if (characterSpacing > 0f) characterSpacing = 0f;
                }
                EnsureTextPreprocessorBound();
                SetVerticesDirty();
                SetAllDirty();
            }
        }

        /// <summary>
        /// Backward-compatible boolean accessor for Arabic &amp; BiDi shaping:
        /// - Getter returns whether Arabic shaping is effectively active under current global policy and component mode;
        /// - Setter maps <c>true</c> to <see cref="ZMArabicRtlMode.ForceOn"/> and <c>false</c> to <see cref="ZMArabicRtlMode.ForceOff"/>.
        /// </summary>
        public bool EnableArabicRtl
        {
            get => IsArabicRtlEffective();
            set => ArabicRtlMode = value ? ZMArabicRtlMode.ForceOn : ZMArabicRtlMode.ForceOff;
        }

        public bool EnableRtlPreprocess
        {
            get => m_EnableRtlPreprocess;
            set
            {
                if (m_EnableRtlPreprocess == value) return;
                m_EnableRtlPreprocess = value;
                EnsureTextPreprocessorBound();
                SetVerticesDirty();
                SetAllDirty();
            }
        }

        /// <summary>
        /// O(1) evaluation combining <see cref="ZMUIKitSettings.RtlArabicSupport"/>, <see cref="ArabicRtlMode"/>,
        /// and <see cref="IUILocalizationBridge.IsRightToLeft"/>.
        /// </summary>
        public bool IsArabicRtlEffective()
        {
            ZMArabicRtlMode mode = ResolveArabicRtlMode();
            if (mode == ZMArabicRtlMode.ForceOff) return false;
            if (mode == ZMArabicRtlMode.ForceOn) return true;

            ZMRtlArabicGlobalPolicy globalPolicy = ZMUIKitSettings.RtlArabicSupport;
            if (globalPolicy == ZMRtlArabicGlobalPolicy.Disabled) return false;
            if (globalPolicy == ZMRtlArabicGlobalPolicy.AlwaysEnabled) return true;
            return ZMUIKitServices.Localization.IsRightToLeft;
        }

        private ZMArabicRtlMode ResolveArabicRtlMode()
        {
            if (m_ArabicRtlMode == ZMArabicRtlMode.Auto && m_EnableArabicRtl)
            {
                return ZMArabicRtlMode.ForceOn;
            }
            return m_ArabicRtlMode;
        }

        public bool EnableEmojiPreprocess
        {
            get => m_EnableEmojiPreprocess;
            set
            {
                if (m_EnableEmojiPreprocess == value) return;
                m_EnableEmojiPreprocess = value;
                if (value && ZMEmojiPreprocessor.ContainsPotentialEmojiOrSpriteTag(text))
                {
                    EnsureDefaultEmojiSpriteAsset();
                }
                EnsureTextPreprocessorBound();
                SetVerticesDirty();
                SetAllDirty();
            }
        }

        public bool UseOutline
        {
            get => m_UseOutline;
            set
            {
                if (m_UseOutline == value) return;
                m_UseOutline = value;
                ApplyOutlineAndShadow();
            }
        }

        public ZMTextOutlineMode OutlineMode
        {
            get => m_OutlineMode;
            set
            {
                if (m_OutlineMode == value) return;
                m_OutlineMode = value;
                if (m_UseOutline) ApplyOutlineAndShadow();
            }
        }

        public Color OutlineColor
        {
            get => m_OutlineColor;
            set
            {
                if (m_OutlineColor == value) return;
                m_OutlineColor = value;
                if (m_UseOutline) ApplyOutlineAndShadow();
            }
        }

        public float OutlineWidth
        {
            get => m_OutlineWidth;
            set
            {
                float clamped = Mathf.Clamp(value, 0f, 0.5f);
                if (Mathf.Approximately(m_OutlineWidth, clamped)) return;
                m_OutlineWidth = clamped;
                if (m_UseOutline) ApplyOutlineAndShadow();
            }
        }

        public bool UseShadow
        {
            get => m_UseShadow;
            set
            {
                if (m_UseShadow == value) return;
                m_UseShadow = value;
                ApplyOutlineAndShadow();
            }
        }

        public Color ShadowColor
        {
            get => m_ShadowColor;
            set
            {
                if (m_ShadowColor == value) return;
                m_ShadowColor = value;
                if (m_UseShadow) ApplyOutlineAndShadow();
            }
        }

        public Vector2 ShadowOffset
        {
            get => m_ShadowOffset;
            set
            {
                if (m_ShadowOffset == value) return;
                m_ShadowOffset = value;
                if (m_UseShadow) ApplyOutlineAndShadow();
            }
        }

        public float ShadowSoftness
        {
            get => m_ShadowSoftness;
            set
            {
                float clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(m_ShadowSoftness, clamped)) return;
                m_ShadowSoftness = clamped;
                if (m_UseShadow) ApplyOutlineAndShadow();
            }
        }

        public void SetOutline(
            bool enabled,
            Color outlineColor,
            float width = 0.18f,
            ZMTextOutlineMode mode = ZMTextOutlineMode.Outer)
        {
            m_UseOutline = enabled;
            m_OutlineMode = mode;
            m_OutlineColor = outlineColor;
            m_OutlineWidth = Mathf.Clamp(width, 0f, 0.5f);
            ApplyOutlineAndShadow();
        }

        public void SetShadow(bool enabled, Color shadowColor, Vector2 offset, float softness = 0.2f)
        {
            m_UseShadow = enabled;
            m_ShadowColor = shadowColor;
            m_ShadowOffset = offset;
            m_ShadowSoftness = Mathf.Clamp01(softness);
            ApplyOutlineAndShadow();
        }

        /// <summary>
        /// Applies independent Outline &amp; Shadow via <see cref="ZMMaterialPool"/> without ever modifying <c>font.material</c>.
        /// Identical style parameters across multiple ZMText components share the exact same pooled material (1 DrawCall).
        /// </summary>
        public void ApplyOutlineAndShadow()
        {
            Material baseMat = ResolveBaseUnstyledMaterial();
            if (baseMat == null)
            {
                ReleasePooledEffectMaterial();
                return;
            }

            if (!m_UseOutline && !m_UseShadow)
            {
                if (m_HasPooledEffect || (m_SubMeshBindings != null && m_SubMeshBindings.Count > 0))
                {
                    ReleasePooledEffectMaterial();
                }
                if (fontSharedMaterial != baseMat)
                {
                    fontSharedMaterial = baseMat;
                    UpdateMeshPadding();
                    SetMaterialDirty();
                }
                return;
            }

            var desiredKey = new ZMTmpEffectMaterialKey(
                baseMat,
                m_UseOutline,
                m_OutlineColor,
                m_OutlineWidth,
                m_UseShadow,
                m_ShadowColor,
                m_ShadowOffset,
                m_ShadowSoftness,
                m_OutlineMode);

            if (m_HasPooledEffect && m_PooledEffectMaterial != null && m_PooledEffectKey.Equals(desiredKey))
            {
                if (fontSharedMaterial != m_PooledEffectMaterial)
                {
                    fontSharedMaterial = m_PooledEffectMaterial;
                    UpdateMeshPadding();
                    SetMaterialDirty();
                }
                SyncSubMeshEffectMaterials();
                return;
            }

            Material nextMat = ZMMaterialPool.AcquireTmpEffect(
                baseMat,
                m_UseOutline,
                m_OutlineColor,
                m_OutlineWidth,
                m_UseShadow,
                m_ShadowColor,
                m_ShadowOffset,
                m_ShadowSoftness,
                out ZMTmpEffectMaterialKey nextKey,
                ShaderUtilities.UpdateShaderRatios,
                m_OutlineMode);

            if (m_HasPooledEffect)
            {
                ZMMaterialPool.ReleaseTmpEffect(in m_PooledEffectKey);
            }

            m_PooledEffectKey = nextKey;
            m_PooledEffectMaterial = nextMat;
            m_HasPooledEffect = nextMat != null;

            if (nextMat != null)
            {
                fontSharedMaterial = nextMat;
                UpdateMeshPadding();
                SetMaterialDirty();
            }

            SyncSubMeshEffectMaterials();
        }

        public override void Rebuild(CanvasUpdate update)
        {
            base.Rebuild(update);
            if (update == CanvasUpdate.PreRender && (m_UseOutline || m_UseShadow))
            {
                SyncSubMeshEffectMaterials();
            }
        }

        public override void ForceMeshUpdate(bool ignoreActiveState = false, bool forceTextReparsing = false)
        {
            base.ForceMeshUpdate(ignoreActiveState, forceTextReparsing);
            if (m_UseOutline || m_UseShadow)
            {
                SyncSubMeshEffectMaterials();
            }
            if ((m_InlineButtonSpecs != null && m_InlineButtonSpecs.Count > 0)
                || (m_ActiveInlineButtons != null && m_ActiveInlineButtons.Count > 0))
            {
                SyncInlineButtonsImmediate();
            }
        }

        /// <summary>
        /// Editor serialization helper: temporarily restores the clean base material on both primary and fallback SubMeshUI
        /// before saving scenes/prefabs so HideFlags.HideAndDontSave pooled materials are never written into disk assets.
        /// </summary>
        public void DetachPooledEffectForSerialization()
        {
            if (m_HasPooledEffect)
            {
                Material restoreMat = m_BaseUnstyledMaterial != null
                    ? m_BaseUnstyledMaterial
                    : (font != null ? font.material : null);
                if (restoreMat != null && fontSharedMaterial == m_PooledEffectMaterial)
                {
                    fontSharedMaterial = restoreMat;
                }
            }

            if (m_SubMeshBindings != null)
            {
                for (int i = 0; i < m_SubMeshBindings.Count; i++)
                {
                    SubMeshEffectBinding b = m_SubMeshBindings[i];
                    if (b.SubMesh != null && b.BaseMaterial != null && b.SubMesh.sharedMaterial == b.PooledMaterial)
                    {
                        b.SubMesh.sharedMaterial = b.BaseMaterial;
                    }
                }
            }
        }

        public void ReapplyPooledEffectAfterSerialization()
        {
            if (m_UseOutline || m_UseShadow)
            {
                ApplyOutlineAndShadow();
            }
        }

        private void SyncSubMeshEffectMaterials()
        {
            if (!m_UseOutline && !m_UseShadow)
            {
                ReleaseSubMeshEffectBindings();
                return;
            }

            // Fast-path: no fallback sub-meshes exist (only primary materialCount <= 1) and no active bindings
            if ((textInfo == null || textInfo.materialCount <= 1)
                && (m_SubMeshBindings == null || m_SubMeshBindings.Count == 0))
            {
                return;
            }

            bool acquiredShared = !s_SubMeshScratchInUse;
            List<TMP_SubMeshUI> scratch;
            if (acquiredShared)
            {
                s_SubMeshScratchInUse = true;
                scratch = s_SubMeshScratch;
            }
            else
            {
                scratch = new List<TMP_SubMeshUI>(4);
            }

            try
            {
                scratch.Clear();
                GetComponentsInChildren(includeInactive: true, scratch);

                bool isBold = (fontStyle & FontStyles.Bold) != 0;

                for (int i = 0; i < scratch.Count; i++)
                {
                    TMP_SubMeshUI sub = scratch[i];
                    if (sub == null) continue;

                    // Strictly skip Emoji / Sprite sub-meshes so full-color Sprite shaders remain untouched!
                    if (sub.spriteAsset != null) continue;
                    if (sub.fontAsset == null || sub.fontAsset.material == null) continue;

                    Material subBaseMat = sub.fontAsset.material;
                    if (subBaseMat.shader != null
                        && subBaseMat.shader.name.IndexOf("Sprite", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        continue;
                    }

                    var desiredSubKey = new ZMTmpEffectMaterialKey(
                        subBaseMat,
                        m_UseOutline,
                        m_OutlineColor,
                        m_OutlineWidth,
                        m_UseShadow,
                        m_ShadowColor,
                        m_ShadowOffset,
                        m_ShadowSoftness,
                        m_OutlineMode);

                    int existingIdx = FindSubMeshBindingIndex(sub);
                    if (existingIdx >= 0)
                    {
                        SubMeshEffectBinding existing = m_SubMeshBindings[existingIdx];
                        if (existing.PooledMaterial != null && existing.Key.Equals(desiredSubKey))
                        {
                            if (sub.sharedMaterial != existing.PooledMaterial)
                            {
                                sub.sharedMaterial = existing.PooledMaterial;
                                sub.UpdateMeshPadding(extraPadding, isBold);
                                sub.SetMaterialDirty();
                            }
                            continue;
                        }

                        // Parameters changed for this sub-mesh: acquire new before releasing old
                        Material updatedMat = ZMMaterialPool.AcquireTmpEffect(
                            subBaseMat,
                            m_UseOutline,
                            m_OutlineColor,
                            m_OutlineWidth,
                            m_UseShadow,
                            m_ShadowColor,
                            m_ShadowOffset,
                            m_ShadowSoftness,
                            out ZMTmpEffectMaterialKey updatedKey,
                            ShaderUtilities.UpdateShaderRatios,
                            m_OutlineMode);

                        ZMMaterialPool.ReleaseTmpEffect(in existing.Key);

                        m_SubMeshBindings[existingIdx] = new SubMeshEffectBinding
                        {
                            SubMesh = sub,
                            BaseMaterial = subBaseMat,
                            PooledMaterial = updatedMat,
                            Key = updatedKey
                        };

                        if (updatedMat != null)
                        {
                            sub.sharedMaterial = updatedMat;
                            sub.UpdateMeshPadding(extraPadding, isBold);
                            sub.SetMaterialDirty();
                        }
                    }
                    else
                    {
                        Material pooledSubMat = ZMMaterialPool.AcquireTmpEffect(
                            subBaseMat,
                            m_UseOutline,
                            m_OutlineColor,
                            m_OutlineWidth,
                            m_UseShadow,
                            m_ShadowColor,
                            m_ShadowOffset,
                            m_ShadowSoftness,
                            out ZMTmpEffectMaterialKey subKey,
                            ShaderUtilities.UpdateShaderRatios,
                            m_OutlineMode);

                        if (pooledSubMat != null)
                        {
                            m_SubMeshBindings ??= new List<SubMeshEffectBinding>(4);
                            m_SubMeshBindings.Add(new SubMeshEffectBinding
                            {
                                SubMesh = sub,
                                BaseMaterial = subBaseMat,
                                PooledMaterial = pooledSubMat,
                                Key = subKey
                            });
                            sub.sharedMaterial = pooledSubMat;
                            sub.UpdateMeshPadding(extraPadding, isBold);
                            sub.SetMaterialDirty();
                        }
                    }
                }

                // Prune destroyed sub-meshes if any
                if (m_SubMeshBindings != null)
                {
                    for (int i = m_SubMeshBindings.Count - 1; i >= 0; i--)
                    {
                        if (m_SubMeshBindings[i].SubMesh == null)
                        {
                            ZMTmpEffectMaterialKey staleKey = m_SubMeshBindings[i].Key;
                            ZMMaterialPool.ReleaseTmpEffect(in staleKey);
                            m_SubMeshBindings.RemoveAt(i);
                        }
                    }
                }
            }
            finally
            {
                if (acquiredShared)
                {
                    scratch.Clear();
                    s_SubMeshScratchInUse = false;
                }
            }
        }

        private int FindSubMeshBindingIndex(TMP_SubMeshUI sub)
        {
            if (m_SubMeshBindings == null) return -1;
            for (int i = 0; i < m_SubMeshBindings.Count; i++)
            {
                if (m_SubMeshBindings[i].SubMesh == sub) return i;
            }
            return -1;
        }

        private void ReleaseSubMeshEffectBindings()
        {
            if (m_SubMeshBindings == null || m_SubMeshBindings.Count == 0) return;
            for (int i = 0; i < m_SubMeshBindings.Count; i++)
            {
                SubMeshEffectBinding b = m_SubMeshBindings[i];
                if (b.SubMesh != null && b.BaseMaterial != null && b.SubMesh.sharedMaterial == b.PooledMaterial)
                {
                    b.SubMesh.sharedMaterial = b.BaseMaterial;
                    b.SubMesh.SetMaterialDirty();
                }
                ZMMaterialPool.ReleaseTmpEffect(in b.Key);
            }
            m_SubMeshBindings.Clear();
        }

        /// <summary>
        /// Registers an optional global RTL/BiDi preprocessor (primarily for Unity 2021/2022 LTS track).
        /// </summary>
        public static void SetGlobalRtlPreprocessor(IZMTextPreprocessor preprocessor)
        {
            s_GlobalRtlPreprocessor = preprocessor;
        }

        private static TMP_StyleSheet s_FallbackStyleSheet;
        private static TMP_Settings s_FallbackTmpSettings;
        private static bool s_TmpSettingsReflectionResolved;
        private static FieldInfo s_TmpSettingsInstanceField;
        private static FieldInfo s_TmpSettingsDefaultStyleSheetField;
        private static FieldInfo s_TmpSettingsDefaultFontField;
        private static FieldInfo s_TmpSettingsDefaultSpriteField;
        private static FieldInfo s_TmpSettingsVersionField;
        private static FieldInfo s_TmpSettingsCurrentVersionField;
        private static FieldInfo s_TmpSettingsDefaultFontSizeField;
        private static FieldInfo s_TmpSettingsLeadingCharsField;
        private static FieldInfo s_TmpSettingsFollowingCharsField;
        private static FieldInfo s_TmpSettingsFallbackFontsField;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_GlobalRtlPreprocessor = null;
            if (s_FallbackTmpSettings != null && s_TmpSettingsInstanceField != null)
            {
                if (ReferenceEquals(s_TmpSettingsInstanceField.GetValue(null), s_FallbackTmpSettings))
                {
                    s_TmpSettingsInstanceField.SetValue(null, null);
                }
            }
            s_FallbackTmpSettings = null;
            s_FallbackStyleSheet = null;
            s_SubMeshScratch.Clear();
            s_SubMeshScratchInUse = false;
            s_InlinePreprocessSb.Clear();
            s_InlinePreprocessSbInUse = false;
            s_SharedArabicPreprocessor = null;
            s_SharedArabicInUse = false;

            if (s_SubscribedLocBridge != null)
            {
                s_SubscribedLocBridge.OnLanguageChanged -= s_StaticLanguageChangedHandler;
                s_SubscribedLocBridge = null;
            }
            for (int i = 0; i < s_ActiveLocalizationTexts.Count; i++)
            {
                if (s_ActiveLocalizationTexts[i] != null)
                {
                    s_ActiveLocalizationTexts[i].m_LocalizationListIndex = -1;
                }
            }
            s_ActiveLocalizationTexts.Clear();
        }

        public void SetCustomPreprocessor(IZMTextPreprocessor preprocessor)
        {
            m_CustomPreprocessor = preprocessor;
            EnsureTextPreprocessorBound();
        }

        /// <summary>
        /// Ensures <c>TMP_Settings.instance</c> and <c>m_StyleSheet</c> are valid in clean third-party projects
        /// where <c>TMP Essential Resources</c> (<c>Assets/TextMesh Pro/Resources/TMP Settings.asset</c>) have not
        /// been imported yet. Without this guard, Unity's <c>TextMeshProUGUI.Awake()</c> returns early in Editor
        /// (leaving <c>m_isAwake = false</c> and <c>m_mesh = null</c> -> completely blank text) and <c>SetCharArray</c>
        /// throws <c>NullReferenceException</c> in <c>TMP_Settings.defaultStyleSheet</c>.
        /// <para>
        /// Single fast-path check (0 overhead, 0 side effects) whenever the host project has real TMP Settings.
        /// Never writes anything to disk (<c>HideFlags.HideAndDontSave</c>).
        /// </para>
        /// </summary>
        private void EnsureTmpStyleSheetSafe()
        {
            EnsureTmpSettingsReflection();
            TMP_Settings current = s_TmpSettingsInstanceField != null
                ? s_TmpSettingsInstanceField.GetValue(null) as TMP_Settings
                : TMP_Settings.instance;

            if (current == null)
            {
                // First check if the host project actually has a real TMP Settings asset in Resources
                current = Resources.Load<TMP_Settings>("TMP Settings");
                if (current != null && s_TmpSettingsInstanceField != null)
                {
                    s_TmpSettingsInstanceField.SetValue(null, current);
                }
            }

            if (current == null)
            {
                if (s_FallbackStyleSheet == null)
                {
                    s_FallbackStyleSheet = ScriptableObject.CreateInstance<TMP_StyleSheet>();
                    s_FallbackStyleSheet.name = "ZMUIKit_FallbackStyleSheet";
                    s_FallbackStyleSheet.hideFlags = HideFlags.HideAndDontSave;
                    s_FallbackStyleSheet.RefreshStyles();
                }

                if (s_FallbackTmpSettings == null)
                {
                    s_FallbackTmpSettings = ScriptableObject.CreateInstance<TMP_Settings>();
                    s_FallbackTmpSettings.name = "ZMUIKit_RuntimeFallbackTMPSettings";
                    s_FallbackTmpSettings.hideFlags = HideFlags.HideAndDontSave;
                    s_TmpSettingsDefaultStyleSheetField?.SetValue(s_FallbackTmpSettings, s_FallbackStyleSheet);
                    s_TmpSettingsDefaultFontSizeField?.SetValue(s_FallbackTmpSettings, 36f);
                    if (s_TmpSettingsLeadingCharsField != null)
                    {
                        var leading = new TextAsset("([{\u2018\u201C\u300A\u3008\u300C\u300E\u3010\uFF08\uFF3B\uFF5B")
                        {
                            hideFlags = HideFlags.HideAndDontSave
                        };
                        s_TmpSettingsLeadingCharsField.SetValue(s_FallbackTmpSettings, leading);
                    }
                    if (s_TmpSettingsFollowingCharsField != null)
                    {
                        var following = new TextAsset("!),.:;?]}\u2019\u201D\u3001\u3002\u300B\u3009\u300D\u300F\u3011\uFF01\uFF09\uFF0C\uFF0E\uFF1A\uFF1B\uFF1F\uFF3D\uFF5D")
                        {
                            hideFlags = HideFlags.HideAndDontSave
                        };
                        s_TmpSettingsFollowingCharsField.SetValue(s_FallbackTmpSettings, following);
                    }
                    if (s_TmpSettingsFallbackFontsField != null &&
                        s_TmpSettingsFallbackFontsField.GetValue(s_FallbackTmpSettings) == null)
                    {
                        s_TmpSettingsFallbackFontsField.SetValue(s_FallbackTmpSettings, new List<TMP_FontAsset>());
                    }
                    if (s_TmpSettingsVersionField != null && s_TmpSettingsCurrentVersionField != null)
                    {
                        s_TmpSettingsVersionField.SetValue(s_FallbackTmpSettings, s_TmpSettingsCurrentVersionField.GetValue(null));
                    }
                }

                if (m_fontAsset != null && s_TmpSettingsDefaultFontField != null &&
                    s_TmpSettingsDefaultFontField.GetValue(s_FallbackTmpSettings) == null)
                {
                    s_TmpSettingsDefaultFontField.SetValue(s_FallbackTmpSettings, m_fontAsset);
                }

                if (s_TmpSettingsDefaultSpriteField != null &&
                    s_TmpSettingsDefaultSpriteField.GetValue(s_FallbackTmpSettings) == null)
                {
                    TMP_SpriteAsset lite = ZMEmojiService.GetDefaultSpriteAsset();
                    if (lite != null)
                    {
                        s_TmpSettingsDefaultSpriteField.SetValue(s_FallbackTmpSettings, lite);
                    }
                }

                s_TmpSettingsInstanceField?.SetValue(null, s_FallbackTmpSettings);

                if (m_StyleSheet == null)
                {
                    m_StyleSheet = s_FallbackStyleSheet;
                }
                if (m_TextStyleHashCode == 0)
                {
                    m_TextStyleHashCode = TMP_TextParsingUtilities.GetHashCode("Normal");
                }
            }
            else if (ReferenceEquals(current, s_FallbackTmpSettings))
            {
                if (m_fontAsset != null && s_TmpSettingsDefaultFontField != null &&
                    s_TmpSettingsDefaultFontField.GetValue(s_FallbackTmpSettings) == null)
                {
                    s_TmpSettingsDefaultFontField.SetValue(s_FallbackTmpSettings, m_fontAsset);
                }
                if (m_StyleSheet == null && s_FallbackStyleSheet != null)
                {
                    m_StyleSheet = s_FallbackStyleSheet;
                }
                if (m_TextStyleHashCode == 0)
                {
                    m_TextStyleHashCode = TMP_TextParsingUtilities.GetHashCode("Normal");
                }
            }
        }

        private static void EnsureTmpSettingsReflection()
        {
            if (s_TmpSettingsReflectionResolved) return;
            s_TmpSettingsReflectionResolved = true;

            Type settingsType = typeof(TMP_Settings);
            const BindingFlags StaticNonPublic = BindingFlags.Static | BindingFlags.NonPublic;
            const BindingFlags InstNonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

            s_TmpSettingsInstanceField = settingsType.GetField("s_Instance", StaticNonPublic);
            s_TmpSettingsCurrentVersionField = settingsType.GetField("s_CurrentAssetVersion", StaticNonPublic);
            s_TmpSettingsDefaultStyleSheetField = settingsType.GetField("m_defaultStyleSheet", InstNonPublic);
            s_TmpSettingsDefaultFontField = settingsType.GetField("m_defaultFontAsset", InstNonPublic);
            s_TmpSettingsDefaultSpriteField = settingsType.GetField("m_defaultSpriteAsset", InstNonPublic);
            s_TmpSettingsVersionField = settingsType.GetField("m_version", InstNonPublic);
            s_TmpSettingsDefaultFontSizeField = settingsType.GetField("m_defaultFontSize", InstNonPublic);
            s_TmpSettingsLeadingCharsField = settingsType.GetField("m_leadingCharacters", InstNonPublic);
            s_TmpSettingsFollowingCharsField = settingsType.GetField("m_followingCharacters", InstNonPublic);
            s_TmpSettingsFallbackFontsField = settingsType.GetField("m_fallbackFontAssets", InstNonPublic);
        }

        public new void SetCharArray(char[] sourceText)
        {
            EnsureTmpStyleSheetSafe();
            if (m_EnableEmojiPreprocess && spriteAsset == null)
            {
                EnsureDefaultEmojiSpriteAsset();
            }
            base.SetCharArray(sourceText);
        }

        public new void SetCharArray(char[] sourceText, int start, int length)
        {
            EnsureTmpStyleSheetSafe();
            if (m_EnableEmojiPreprocess && spriteAsset == null)
            {
                EnsureDefaultEmojiSpriteAsset();
            }
            base.SetCharArray(sourceText, start, length);
        }

        protected override void Awake()
        {
            EnsureTmpStyleSheetSafe();
            base.Awake();
            CaptureBaseFontSize();
            if (m_EnableEmojiPreprocess && ZMEmojiPreprocessor.ContainsPotentialEmojiOrSpriteTag(text))
            {
                EnsureDefaultEmojiSpriteAsset();
            }
            EnsureTextPreprocessorBound();
            ApplyOutlineAndShadow();
        }

        protected override void OnEnable()
        {
            EnsureTmpStyleSheetSafe();
            base.OnEnable();
            CaptureBaseFontSize();
            if (m_EnableEmojiPreprocess && ZMEmojiPreprocessor.ContainsPotentialEmojiOrSpriteTag(text))
            {
                EnsureDefaultEmojiSpriteAsset();
            }
            EnsureTextPreprocessorBound();
            ApplyOutlineAndShadow();

            // On-demand subscription: ONLY subscribe to global TMPro_EventManager.TEXT_CHANGED_EVENT
            // when this ZMText actually owns parsed <zmbtn> inline buttons (0 subscriptions for plain text!).
            if (m_InlineButtonSpecs != null && m_InlineButtonSpecs.Count > 0)
            {
                SubscribeTextChangedEvent();
                ScheduleInlineButtonsSync();
            }

            if (Application.isPlaying)
            {
                SubscribeLocalization();
                RegisterVisibilityScope();
                if (!string.IsNullOrEmpty(m_LocalizationKey))
                {
                    RefreshLocalization();
                }
            }
        }

        protected override void OnDisable()
        {
            UnsubscribeTextChangedEvent();
            UnsubscribeLocalization();
            UnregisterVisibilityScope();
            StopNumberRollInternal();
            StopTypewriterInternal(invokeCallback: false);
            RecycleAllInlineButtons();
            m_InlineButtonsDirty = false;
            ReleasePooledEffectMaterial();
            base.OnDisable();
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            if (Application.isPlaying && isActiveAndEnabled)
            {
                UnregisterVisibilityScope();
                RegisterVisibilityScope();
            }
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (isActiveAndEnabled
                && ((m_InlineButtonSpecs != null && m_InlineButtonSpecs.Count > 0)
                    || (m_ActiveInlineButtons != null && m_ActiveInlineButtons.Count > 0)))
            {
                ScheduleInlineButtonsSync();
            }
        }

        protected override void OnDestroy()
        {
            UnsubscribeTextChangedEvent();
            UnsubscribeLocalization();
            ReleasePooledEffectMaterial();
            ReleaseDynamicFontHandle();
            base.OnDestroy();
        }

        // =========================================================================
        // 0-GC Numeric & Time Formatting APIs
        // =========================================================================

        public void SetInt(long value, bool useThousandsSeparator = false)
        {
            m_CurrentNumericValue = value;
            char[] buf = EnsureFormatBuffer(32);
            int len = ZMZeroGcFormatter.WriteInt(buf, 0, value, useThousandsSeparator);
            SetCharArray(buf, 0, len);
        }

        public void SetFloat(double value, int decimals = 2, bool trimTrailingZeros = false)
        {
            char[] buf = EnsureFormatBuffer(48);
            int len = ZMZeroGcFormatter.WriteFloat(buf, 0, value, decimals, trimTrailingZeros);
            SetCharArray(buf, 0, len);
        }

        public void SetCountdown(int totalSeconds, ZMTimeFormat format = ZMTimeFormat.HHMMSS)
        {
            char[] buf = EnsureFormatBuffer(32);
            int len = ZMZeroGcFormatter.WriteCountdown(buf, 0, totalSeconds, format);
            SetCharArray(buf, 0, len);
        }

        public void SetAbbreviated(
            long value,
            ZMAbbrevLocale locale = ZMAbbrevLocale.Auto,
            int decimals = 1)
        {
            m_CurrentNumericValue = value;
            char[] buf = EnsureFormatBuffer(32);
            string langHint = ZMUIKitServices.Localization.CurrentLanguageCode;
            int len = ZMZeroGcFormatter.WriteAbbreviated(buf, 0, value, locale, decimals, langHint);
            SetCharArray(buf, 0, len);
        }

        /// <summary>
        /// Specification alias for <see cref="SetAbbreviated"/> (0-GC localized compact number formatting).
        /// </summary>
        public void SetAbbreviatedNumber(
            long value,
            ZMAbbrevLocale locale = ZMAbbrevLocale.Auto,
            int decimals = 1)
        {
            SetAbbreviated(value, locale, decimals);
        }

        /// <summary>
        /// Smoothly rolls a 64-bit integer from <paramref name="fromValue"/> to <paramref name="toValue"/>
        /// using Cubic Ease-Out via <see cref="ZMUITickManager"/> + <see cref="ZMZeroGcFormatter"/>
        /// (0 extra components, 0 persistent Update, 0 B GC in Player builds).
        /// </summary>
        public void RollNumber(
            long fromValue,
            long toValue,
            float duration = 0.5f,
            bool abbreviated = false,
            ZMAbbrevLocale abbrevLocale = ZMAbbrevLocale.Auto,
            int abbrevDecimals = 1,
            bool useThousandsSeparator = false)
        {
            m_RollStartValue = fromValue;
            m_RollTargetValue = toValue;
            m_CurrentNumericValue = fromValue;
            m_RollElapsed = 0f;
            m_RollDuration = Mathf.Max(0f, duration);
            m_RollAbbreviated = abbreviated;
            m_RollAbbrevLocale = abbrevLocale;
            m_RollAbbrevDecimals = abbrevDecimals;
            m_RollUseThousandsSeparator = useThousandsSeparator;
            m_RollPausedByVisibility = false;
            m_LastRolledDisplayValue = long.MinValue;
            m_LastRollCharsLen = -1;

            if (fromValue == toValue || m_RollDuration <= 0.0001f)
            {
                m_IsRollingNumber = false;
                EmitRolledNumberIfChanged(toValue, force: true);
                m_CurrentNumericValue = toValue;
                SyncTickRegistration();
                return;
            }

            m_IsRollingNumber = true;
            EmitRolledNumberIfChanged(fromValue, force: true);
            SyncTickRegistration();
        }

        /// <summary>
        /// Smoothly rolls from the last recorded numeric value (<see cref="CurrentNumericValue"/>)
        /// to <paramref name="targetValue"/> with Cubic Ease-Out and 0-GC formatting.
        /// </summary>
        public void RollNumberTo(
            long targetValue,
            float duration = 0.5f,
            bool abbreviated = false,
            ZMAbbrevLocale abbrevLocale = ZMAbbrevLocale.Auto,
            int abbrevDecimals = 1,
            bool useThousandsSeparator = false)
        {
            RollNumber(
                m_CurrentNumericValue,
                targetValue,
                duration,
                abbreviated,
                abbrevLocale,
                abbrevDecimals,
                useThousandsSeparator);
        }

        /// <summary>
        /// Immediately snaps an active number roll to its target value and unregisters from <see cref="ZMUITickManager"/>.
        /// </summary>
        public void SkipNumberRoll()
        {
            if (!m_IsRollingNumber) return;
            long target = m_RollTargetValue;
            m_IsRollingNumber = false;
            m_RollPausedByVisibility = false;
            EmitRolledNumberIfChanged(target, force: true);
            m_CurrentNumericValue = target;
            SyncTickRegistration();
        }

        // =========================================================================
        // Style Preset & Localization
        // =========================================================================

        public void ApplyStylePreset(ZMTextStylePreset preset)
        {
            m_StylePreset = preset;
            if (preset == null) return;

            if (preset.DefaultFontAsset != null)
            {
                font = preset.DefaultFontAsset;
            }

            if (preset.FontMaterialPreset != null)
            {
                m_BaseUnstyledMaterial = preset.FontMaterialPreset;
                fontSharedMaterial = preset.FontMaterialPreset;
            }
            m_UseOutline = preset.UseOutline;
            m_OutlineMode = preset.OutlineMode;
            m_OutlineColor = preset.OutlineColor;
            m_OutlineWidth = Mathf.Clamp(preset.OutlineWidth, 0f, 0.5f);
            ApplyOutlineAndShadow();

            m_BaseFontSize = preset.FontSize;
            m_HasBaseFontSize = true;
            m_UseGlobalFontScale = preset.AllowGlobalFontScale;
            ApplyFontScale(ZMUIKitServices.Localization.GlobalFontScale);

            fontStyle = preset.FontStyle;
            color = preset.FaceColor;
            enableVertexGradient = preset.EnableVertexGradient;
            if (preset.EnableVertexGradient)
            {
                colorGradient = preset.VertexGradient;
            }

            characterSpacing = preset.CharacterSpacing;
            lineSpacing = preset.LineSpacing;
        }

        public void SetLocalizationKey(string key)
        {
            m_LocalizationKey = key;
            RefreshLocalization();
        }

        public void RefreshLocalization()
        {
            IUILocalizationBridge loc = ZMUIKitServices.Localization;

            if (IsArabicRtlEffective())
            {
                // Managed ZMArabicPreprocessor handles visual L-to-R reordering; never let TMP double-reverse
                isRightToLeftText = false;
            }
            else if (m_EnableRtlPreprocess && ZMUIKitSettings.IsRtlArabicGloballyActive(loc.IsRightToLeft))
            {
                isRightToLeftText = loc.IsRightToLeft;
            }
            else if (isRightToLeftText && m_EnableRtlPreprocess)
            {
                isRightToLeftText = false;
            }

            ApplyFontScale(loc.GlobalFontScale);

            string styleTag = m_StylePreset != null ? m_StylePreset.StyleTag : null;
            string fontKey = loc.GetFontAssetKey(styleTag);
            if (!string.IsNullOrEmpty(fontKey))
            {
                LoadDynamicFont(fontKey);
            }

            if (!string.IsNullOrEmpty(m_LocalizationKey) && loc.TryGetString(m_LocalizationKey, out string localized))
            {
                text = localized;
            }
        }

        // =========================================================================
        // Zero-Update On-Demand Typewriter
        // =========================================================================

        public void PlayTypewriter(float charsPerSecond, Action onComplete = null)
        {
            if (charsPerSecond <= 0f)
            {
                SkipTypewriter();
                onComplete?.Invoke();
                return;
            }

            // Force TMP to reparse rich-text tags (<color>, <b>, <sprite>, etc.) so textInfo.characterCount
            // reflects only visible rendered glyphs (tags are skipped cleanly with zero flicker).
            ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
            int totalVisibleChars = textInfo != null ? textInfo.characterCount : 0;
            if (totalVisibleChars <= 0)
            {
                maxVisibleCharacters = int.MaxValue;
                StopTypewriterInternal(invokeCallback: false);
                onComplete?.Invoke();
                return;
            }

            m_CharsPerSecond = charsPerSecond;
            m_TypewriterProgress = 0f;
            m_OnTypewriterComplete = onComplete;
            m_IsTypewriting = true;
            m_TypewriterPausedByVisibility = false;
            maxVisibleCharacters = 0;

            ZMUITickManager.Register(this);
        }

        public void SkipTypewriter()
        {
            maxVisibleCharacters = int.MaxValue;
            StopTypewriterInternal(invokeCallback: true);
        }

        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            if (m_InlineButtonsDirty)
            {
                m_InlineButtonsDirty = false;
                SyncInlineButtonsImmediate();
            }

            if (m_IsRollingNumber)
            {
                m_RollElapsed += Mathf.Max(0f, unscaledDeltaTime);
                float t = m_RollDuration > 0.0001f ? Mathf.Clamp01(m_RollElapsed / m_RollDuration) : 1f;
                float inv = 1f - t;
                float eased = 1f - inv * inv * inv; // Cubic Ease-Out

                long nextVal = t >= 1f
                    ? m_RollTargetValue
                    : (m_RollStartValue + (long)Math.Round((m_RollTargetValue - m_RollStartValue) * (double)eased));

                m_CurrentNumericValue = nextVal;
                EmitRolledNumberIfChanged(nextVal, force: t >= 1f);

                if (t >= 1f)
                {
                    m_CurrentNumericValue = m_RollTargetValue;
                    m_IsRollingNumber = false;
                    m_RollPausedByVisibility = false;
                }
            }

            if (m_IsTypewriting)
            {
                m_TypewriterProgress += unscaledDeltaTime * m_CharsPerSecond;
                int totalChars = textInfo != null ? textInfo.characterCount : 0;
                int nextVisible = Mathf.FloorToInt(m_TypewriterProgress);

                if (nextVisible >= totalChars)
                {
                    maxVisibleCharacters = int.MaxValue;
                    StopTypewriterInternal(invokeCallback: true);
                    return;
                }

                if (maxVisibleCharacters != nextVisible)
                {
                    maxVisibleCharacters = nextVisible;
                }
            }

            SyncTickRegistration();
        }

        private void EmitRolledNumberIfChanged(long value, bool force)
        {
            if (!force && value == m_LastRolledDisplayValue)
            {
                return;
            }
            m_LastRolledDisplayValue = value;

            char[] buf = EnsureFormatBuffer(32);
            int len;
            if (m_RollAbbreviated)
            {
                string langHint = ZMUIKitServices.Localization.CurrentLanguageCode;
                len = ZMZeroGcFormatter.WriteAbbreviated(
                    buf, 0, value, m_RollAbbrevLocale, m_RollAbbrevDecimals, langHint);

                // Dirty guard for abbreviated output: skip SetCharArray if e.g. 125001 -> 125009 still renders "12.5万"
                if (!force && m_LastRollChars != null && m_LastRollCharsLen == len)
                {
                    bool identical = true;
                    for (int i = 0; i < len; i++)
                    {
                        if (m_LastRollChars[i] != buf[i])
                        {
                            identical = false;
                            break;
                        }
                    }
                    if (identical) return;
                }

                if (m_LastRollChars == null || m_LastRollChars.Length < len)
                {
                    m_LastRollChars = new char[Mathf.Max(32, len)];
                }
                for (int i = 0; i < len; i++)
                {
                    m_LastRollChars[i] = buf[i];
                }
                m_LastRollCharsLen = len;
            }
            else
            {
                len = ZMZeroGcFormatter.WriteInt(buf, 0, value, m_RollUseThousandsSeparator);
            }

            SetCharArray(buf, 0, len);
        }

        private void StopNumberRollInternal()
        {
            m_IsRollingNumber = false;
            m_RollPausedByVisibility = false;
            SyncTickRegistration();
        }

        private void SyncTickRegistration()
        {
            if (m_IsTypewriting || m_IsRollingNumber || m_InlineButtonsDirty)
            {
                ZMUITickManager.Register(this);
            }
            else
            {
                ZMUITickManager.Unregister(this);
            }
        }

        // =========================================================================
        // Zero-GC <zmbtn> Inline Interactive Button Engine
        // =========================================================================

        /// <summary>
        /// Immediately synchronizes pooled <see cref="ZMEmojiButton"/> child instances with parsed
        /// <c>&lt;zmbtn&gt;</c> placeholder link coordinates in <see cref="TMP_Text.textInfo"/>.
        /// Safe to call in both EditMode and PlayMode (0 persistent Update).
        /// </summary>
        public void SyncInlineButtonsImmediate()
        {
            m_InlineButtonsDirty = false;

            if (m_InlineButtonSpecs == null || m_InlineButtonSpecs.Count == 0 || textInfo == null || textInfo.linkCount == 0)
            {
                RecycleAllInlineButtons();
                if (m_InlineButtonSpecs == null || m_InlineButtonSpecs.Count == 0)
                {
                    UnsubscribeTextChangedEvent();
                }
                return;
            }

            if (isActiveAndEnabled)
            {
                SubscribeTextChangedEvent();
            }

            m_ActiveInlineButtons ??= new List<InlineButtonSlot>(m_InlineButtonSpecs.Count);

            // Collect pre-existing serialized inline buttons on first sync so scene-saved buttons are reused cleanly
            CollectExistingInlineButtonChildrenIfNeeded();

            int needed = m_InlineButtonSpecs.Count;

            // Recycle excess active buttons back into pool
            while (m_ActiveInlineButtons.Count > needed)
            {
                int last = m_ActiveInlineButtons.Count - 1;
                InlineButtonSlot excess = m_ActiveInlineButtons[last];
                m_ActiveInlineButtons.RemoveAt(last);
                RecycleInlineSlot(excess);
            }

            // Rent from pool or allocate new slots up to needed count
            while (m_ActiveInlineButtons.Count < needed)
            {
                m_ActiveInlineButtons.Add(RentInlineSlot());
            }

            Vector2 parentPivot = rectTransform.pivot;
            int linkCount = textInfo.linkCount;
            int charCount = textInfo.characterCount;
            float inlineFontSize = Mathf.Max(12f, fontSize * 0.80f);

            for (int i = 0; i < needed; i++)
            {
                InlineButtonSpec spec = m_InlineButtonSpecs[i];
                InlineButtonSlot slot = m_ActiveInlineButtons[i];
                slot.BoundId = spec.Id;
                slot.Button.InlineButtonId = spec.Id;

                if (spec.Mode == ZMEmojiButtonMode.EmojiIcon)
                {
                    slot.Button.ConfigureEmojiIcon(spec.Emoji, Mathf.Max(16f, fontSize * 1.05f));
                }
                else
                {
                    slot.Button.ConfigureCapsule(spec.Emoji, spec.Label, spec.Style, inlineFontSize);
                }

                // Locate matching __zmbtn_i link in TMP textInfo (0-GC hash + length check)
                int matchedLink = FindInlineButtonLinkIndex(i, linkCount);
                if (matchedLink < 0)
                {
                    if (slot.Button.gameObject.activeSelf) slot.Button.gameObject.SetActive(false);
                    continue;
                }

                TMP_LinkInfo linkInfo = textInfo.linkInfo[matchedLink];
                int firstIdx = linkInfo.linkTextfirstCharacterIndex;
                int lastIdx = firstIdx + Mathf.Max(0, linkInfo.linkTextLength - 1);
                if (firstIdx < 0 || firstIdx >= charCount || lastIdx < 0 || lastIdx >= charCount)
                {
                    if (slot.Button.gameObject.activeSelf) slot.Button.gameObject.SetActive(false);
                    continue;
                }

                TMP_CharacterInfo firstChar = textInfo.characterInfo[firstIdx];
                TMP_CharacterInfo lastChar = textInfo.characterInfo[lastIdx];

                float leftX = firstChar.origin;
                float rightX = lastChar.xAdvance;
                float width = rightX - leftX;
                if (firstChar.lineNumber != lastChar.lineNumber || width < 8f)
                {
                    leftX = lastChar.origin;
                    width = spec.EstimatedWidth;
                    rightX = leftX + width;
                }

                float centerX = (leftX + rightX) * 0.5f;
                float centerY;
                int lineIdx = lastChar.lineNumber;
                if (textInfo.lineInfo != null && lineIdx >= 0 && lineIdx < textInfo.lineCount)
                {
                    TMP_LineInfo line = textInfo.lineInfo[lineIdx];
                    // Optical vertical center of CJK/Latin glyphs sits at baseline + 0.34 * fontSize
                    centerY = line.baseline + fontSize * 0.34f;
                }
                else
                {
                    centerY = firstChar.baseLine + fontSize * 0.34f;
                }

                RectTransform btnRt = slot.Rect;
                btnRt.anchorMin = parentPivot;
                btnRt.anchorMax = parentPivot;
                btnRt.pivot = new Vector2(0.5f, 0.5f);
                btnRt.sizeDelta = new Vector2(Mathf.Max(22f, width), spec.EstimatedHeight);
                btnRt.anchoredPosition = new Vector2(centerX, centerY);

                if (!slot.Button.gameObject.activeSelf)
                {
                    slot.Button.gameObject.SetActive(true);
                }
                slot.Button.RefreshVisuals();
            }
        }

        public ZMEmojiButton GetActiveInlineButton(int index)
        {
            if (m_ActiveInlineButtons == null || index < 0 || index >= m_ActiveInlineButtons.Count) return null;
            return m_ActiveInlineButtons[index].Button;
        }

        private void ClearInlineButtonsIfPresent()
        {
            if (m_InlineButtonSpecs != null && m_InlineButtonSpecs.Count > 0)
            {
                m_InlineButtonSpecs.Clear();
                ScheduleInlineButtonsSync();
            }
            else if (m_ActiveInlineButtons != null && m_ActiveInlineButtons.Count > 0)
            {
                ScheduleInlineButtonsSync();
            }
            else if (m_IsListeningTmpTextChanged)
            {
                UnsubscribeTextChangedEvent();
            }
        }

        private string PreprocessInlineButtons(string input)
        {
            m_InlineButtonSpecs?.Clear();
            int len = input.Length;
            int cursor = 0;
            bool foundAny = false;

            bool acquiredShared = !s_InlinePreprocessSbInUse;
            StringBuilder sb = null;

            try
            {
                while (cursor < len)
                {
                    int openIdx = input.IndexOf("<zmbtn", cursor, StringComparison.OrdinalIgnoreCase);
                    if (openIdx < 0)
                    {
                        if (!foundAny) break;
                        sb.Append(input, cursor, len - cursor);
                        break;
                    }

                    int tagClose = input.IndexOf('>', openIdx + 6);
                    if (tagClose < 0)
                    {
                        if (!foundAny) break;
                        sb.Append(input, cursor, len - cursor);
                        break;
                    }

                    bool selfClosing = tagClose > openIdx && input[tagClose - 1] == '/';
                    int attrStart = openIdx + 6;
                    int attrEnd = selfClosing ? tagClose - 1 : tagClose;

                    string label = string.Empty;
                    int nextCursor = tagClose + 1;

                    if (!selfClosing)
                    {
                        int closeTagIdx = input.IndexOf("</zmbtn>", tagClose + 1, StringComparison.OrdinalIgnoreCase);
                        if (closeTagIdx < 0)
                        {
                            if (!foundAny) break;
                            sb.Append(input, cursor, len - cursor);
                            break;
                        }
                        label = input.Substring(tagClose + 1, closeTagIdx - (tagClose + 1)).Trim();
                        nextCursor = closeTagIdx + 8;
                    }

                    if (!foundAny)
                    {
                        foundAny = true;
                        if (acquiredShared)
                        {
                            s_InlinePreprocessSbInUse = true;
                            sb = s_InlinePreprocessSb;
                            sb.Length = 0;
                        }
                        else
                        {
                            sb = new StringBuilder(Mathf.Max(256, len + 64));
                        }
                        m_InlineButtonSpecs ??= new List<InlineButtonSpec>(4);
                    }

                    if (openIdx > cursor)
                    {
                        sb.Append(input, cursor, openIdx - cursor);
                    }

                    string attrs = input.Substring(attrStart, Mathf.Max(0, attrEnd - attrStart));
                    string id = ExtractTagAttribute(attrs, "id");
                    string emoji = ExtractTagAttribute(attrs, "emoji");
                    string styleStr = ExtractTagAttribute(attrs, "style");
                    string modeStr = ExtractTagAttribute(attrs, "mode");

                    ZMEmojiButtonMode mode = !string.IsNullOrEmpty(modeStr)
                        ? ZMEmojiButton.ParseMode(modeStr)
                        : (selfClosing && string.IsNullOrEmpty(label) ? ZMEmojiButtonMode.EmojiIcon : ZMEmojiButtonMode.Capsule);
                    ZMEmojiButtonStyle style = ZMEmojiButton.ParseStyle(styleStr);

                    float estW = EstimateInlineButtonWidth(mode, emoji, label, fontSize);
                    float estH = mode == ZMEmojiButtonMode.EmojiIcon
                        ? Mathf.Round(fontSize * 1.38f)
                        : Mathf.Round(fontSize * 1.46f);

                    int specIndex = m_InlineButtonSpecs.Count;
                    m_InlineButtonSpecs.Add(new InlineButtonSpec
                    {
                        Id = id ?? string.Empty,
                        Emoji = emoji ?? string.Empty,
                        Label = label,
                        Mode = mode,
                        Style = style,
                        EstimatedWidth = estW,
                        EstimatedHeight = estH
                    });

                    // Emit wrapping-safe invisible anchor placeholder: <nobr> prevents line-split inside the button,
                    // and <color=#00000000>...</color> cleanly pushes/pops TMP's color stack with zero leakage!
                    float innerSpace = Mathf.Max(8f, estW - fontSize * 0.52f);
                    sb.Append("<link=\"");
                    sb.Append(InlineButtonLinkPrefix);
                    sb.Append(specIndex);
                    sb.Append("\"><nobr><color=#00000000>.<space=");
                    sb.Append(Mathf.RoundToInt(innerSpace));
                    sb.Append("px>.</color></nobr></link>");

                    cursor = nextCursor;
                }

                if (foundAny)
                {
                    if (isActiveAndEnabled)
                    {
                        SubscribeTextChangedEvent();
                    }
                    ScheduleInlineButtonsSync();
                    return sb.ToString();
                }

                if (m_ActiveInlineButtons != null && m_ActiveInlineButtons.Count > 0)
                {
                    ScheduleInlineButtonsSync();
                }
                else
                {
                    UnsubscribeTextChangedEvent();
                }
                return input;
            }
            finally
            {
                if (acquiredShared && ReferenceEquals(sb, s_InlinePreprocessSb))
                {
                    s_InlinePreprocessSb.Length = 0;
                    s_InlinePreprocessSbInUse = false;
                }
            }
        }

        private static float EstimateInlineButtonWidth(ZMEmojiButtonMode mode, string emoji, string label, float currentFontSize)
        {
            float fs = Mathf.Max(12f, currentFontSize);
            if (mode == ZMEmojiButtonMode.EmojiIcon)
            {
                return Mathf.Round(fs * 1.48f);
            }

            float innerFs = fs * 0.80f;
            float width = 22f; // Horizontal capsule padding
            bool hasEmoji = !string.IsNullOrEmpty(emoji);
            if (hasEmoji)
            {
                width += innerFs * 1.15f;
            }
            if (!string.IsNullOrEmpty(label))
            {
                if (hasEmoji) width += innerFs * 0.30f;
                for (int i = 0; i < label.Length; i++)
                {
                    char c = label[i];
                    if (char.IsHighSurrogate(c))
                    {
                        width += innerFs * 1.05f;
                        i++;
                    }
                    else if (c > 0x2E7F)
                    {
                        width += innerFs * 1.02f;
                    }
                    else
                    {
                        width += innerFs * 0.56f;
                    }
                }
            }

            return Mathf.Round(Mathf.Max(fs * 2.0f, width));
        }

        private static string ExtractTagAttribute(string attrs, string key)
        {
            if (string.IsNullOrEmpty(attrs) || string.IsNullOrEmpty(key)) return null;
            int idx = 0;
            while (idx < attrs.Length)
            {
                int found = attrs.IndexOf(key, idx, StringComparison.OrdinalIgnoreCase);
                if (found < 0) return null;

                bool leftOk = found == 0 || char.IsWhiteSpace(attrs[found - 1]);
                int afterKey = found + key.Length;
                if (!leftOk)
                {
                    idx = afterKey;
                    continue;
                }

                while (afterKey < attrs.Length && char.IsWhiteSpace(attrs[afterKey])) afterKey++;
                if (afterKey >= attrs.Length || attrs[afterKey] != '=')
                {
                    idx = afterKey;
                    continue;
                }

                afterKey++;
                while (afterKey < attrs.Length && char.IsWhiteSpace(attrs[afterKey])) afterKey++;
                if (afterKey >= attrs.Length) return null;

                char quote = attrs[afterKey];
                if (quote == '"' || quote == '\'')
                {
                    int valStart = afterKey + 1;
                    int valEnd = attrs.IndexOf(quote, valStart);
                    return valEnd >= valStart ? attrs.Substring(valStart, valEnd - valStart) : null;
                }

                int unquotedEnd = afterKey;
                while (unquotedEnd < attrs.Length && !char.IsWhiteSpace(attrs[unquotedEnd])) unquotedEnd++;
                return attrs.Substring(afterKey, unquotedEnd - afterKey);
            }
            return null;
        }

        private static int ComputeTmpSimpleHash(string s, bool toUpperAscii)
        {
            int hash = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (toUpperAscii && c >= 'a' && c <= 'z')
                {
                    c = (char)(c - 32);
                }
                hash = ((hash << 5) + hash) ^ c;
            }
            return hash;
        }

        private static int ComputeInlineButtonLinkHash(int prefixHash, int specIndex, out int expectedLength)
        {
            int hash = prefixHash;
            if (specIndex < 10)
            {
                hash = ((hash << 5) + hash) ^ ('0' + specIndex);
                expectedLength = InlineButtonLinkPrefix.Length + 1;
                return hash;
            }

            Span<char> digits = stackalloc char[12];
            int count = 0;
            int n = specIndex;
            while (n > 0 && count < digits.Length)
            {
                digits[count++] = (char)('0' + (n % 10));
                n /= 10;
            }
            for (int i = count - 1; i >= 0; i--)
            {
                hash = ((hash << 5) + hash) ^ digits[i];
            }
            expectedLength = InlineButtonLinkPrefix.Length + count;
            return hash;
        }

        private int FindInlineButtonLinkIndex(int specIndex, int linkCount)
        {
            // Unity 2021.3/2022.3 (com.unity.textmeshpro 3.x) hashes <link="..."> exact-case, whereas
            // Unity 2023.2+/Unity 6 (com.unity.ugui 2.0+ built-in TMP) hashes link values via ToUpperFast.
            // Check both 0-GC hashes first so every Unity version hits the fast zero-allocation path.
            int expectedExact = ComputeInlineButtonLinkHash(s_InlineButtonLinkPrefixHashExact, specIndex, out int expectedLen);
            int expectedUpper = ComputeInlineButtonLinkHash(s_InlineButtonLinkPrefixHashUpper, specIndex, out _);
            TMP_LinkInfo[] links = textInfo.linkInfo;
            for (int l = 0; l < linkCount; l++)
            {
                if (links[l].linkIdLength == expectedLen
                    && (links[l].hashCode == expectedExact || links[l].hashCode == expectedUpper))
                {
                    return l;
                }
            }

            // Future-proof fallback in case a later TMP version changes its internal link hash algorithm
            string expectedId = InlineButtonLinkPrefix + specIndex.ToString();
            for (int l = 0; l < linkCount; l++)
            {
                if (links[l].linkIdLength == expectedLen
                    && string.Equals(links[l].GetLinkID(), expectedId, StringComparison.OrdinalIgnoreCase))
                {
                    return l;
                }
            }
            return -1;
        }

        private void CollectExistingInlineButtonChildrenIfNeeded()
        {
            if ((m_ActiveInlineButtons != null && m_ActiveInlineButtons.Count > 0)
                || (m_InlineButtonPool != null && m_InlineButtonPool.Count > 0))
            {
                return;
            }

            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child == null || !child.name.StartsWith("[ZMBtn_", StringComparison.Ordinal)) continue;
                ZMEmojiButton btn = child.GetComponent<ZMEmojiButton>();
                if (btn == null) continue;

                btn.EnsureVisualChildren(font);
                var slot = new InlineButtonSlot
                {
                    Button = btn,
                    Rect = btn.GetComponent<RectTransform>()
                };
                slot.ClickHandler = () => HandleInlineSlotClicked(slot);
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(slot.ClickHandler);
                btn.gameObject.SetActive(false);
                m_InlineButtonPool ??= new Stack<InlineButtonSlot>(4);
                m_InlineButtonPool.Push(slot);
            }
        }

        private InlineButtonSlot RentInlineSlot()
        {
            if (m_InlineButtonPool != null)
            {
                while (m_InlineButtonPool.Count > 0)
                {
                    InlineButtonSlot pooled = m_InlineButtonPool.Pop();
                    if (pooled != null && pooled.Button != null)
                    {
                        return pooled;
                    }
                }
            }

            int nextIdx = m_ActiveInlineButtons != null ? m_ActiveInlineButtons.Count : 0;
            var go = new GameObject($"[ZMBtn_{nextIdx}]", typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);

            ZMEmojiButton btn = go.AddComponent<ZMEmojiButton>();
            btn.EnsureVisualChildren(font);

            var slot = new InlineButtonSlot
            {
                Button = btn,
                Rect = go.GetComponent<RectTransform>()
            };
            slot.ClickHandler = () => HandleInlineSlotClicked(slot);
            btn.onClick.AddListener(slot.ClickHandler);
            return slot;
        }

        private void RecycleInlineSlot(InlineButtonSlot slot)
        {
            if (slot == null || slot.Button == null) return;
            slot.BoundId = null;
            if (slot.Button.gameObject.activeSelf)
            {
                slot.Button.gameObject.SetActive(false);
            }
            m_InlineButtonPool ??= new Stack<InlineButtonSlot>(4);
            m_InlineButtonPool.Push(slot);
        }

        private void RecycleAllInlineButtons()
        {
            if (m_ActiveInlineButtons == null || m_ActiveInlineButtons.Count == 0) return;
            for (int i = m_ActiveInlineButtons.Count - 1; i >= 0; i--)
            {
                RecycleInlineSlot(m_ActiveInlineButtons[i]);
            }
            m_ActiveInlineButtons.Clear();
        }

        private void HandleInlineSlotClicked(InlineButtonSlot slot)
        {
            if (slot == null || slot.Button == null) return;
            m_OnInlineButtonClicked?.Invoke(slot.BoundId ?? string.Empty, slot.Button);
        }

        private void ScheduleInlineButtonsSync()
        {
            m_InlineButtonsDirty = true;
            if (Application.isPlaying && isActiveAndEnabled)
            {
                ZMUITickManager.Register(this);
            }
        }

        private void SubscribeTextChangedEvent()
        {
            if (m_IsListeningTmpTextChanged) return;
            m_TmpTextChangedDelegate ??= HandleTmpTextChanged;
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(m_TmpTextChangedDelegate);
            m_IsListeningTmpTextChanged = true;
        }

        private void UnsubscribeTextChangedEvent()
        {
            if (!m_IsListeningTmpTextChanged) return;
            if (m_TmpTextChangedDelegate != null)
            {
                TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(m_TmpTextChangedDelegate);
            }
            m_IsListeningTmpTextChanged = false;
        }

        private void HandleTmpTextChanged(UnityEngine.Object obj)
        {
            if (!ReferenceEquals(obj, this)) return;
            if ((m_InlineButtonSpecs != null && m_InlineButtonSpecs.Count > 0)
                || (m_ActiveInlineButtons != null && m_ActiveInlineButtons.Count > 0))
            {
                ScheduleInlineButtonsSync();
            }
        }

        // =========================================================================
        // ZMUI SmartShowHide Visibility Observer
        // =========================================================================

        public void OnWindowVisibilityChanged(bool isVisible, ZMVisibilityReason reason)
        {
            if (!isVisible)
            {
                if (m_IsRollingNumber)
                {
                    // One-shot numeric roll converges immediately to its target value and unregisters from tick manager
                    SkipNumberRoll();
                }
                if (m_IsTypewriting)
                {
                    m_TypewriterPausedByVisibility = true;
                    ZMUITickManager.Unregister(this);
                }
            }
            else
            {
                bool shouldResume = false;
                if (m_IsTypewriting && m_TypewriterPausedByVisibility)
                {
                    m_TypewriterPausedByVisibility = false;
                    shouldResume = true;
                }
                if (m_IsRollingNumber && m_RollPausedByVisibility)
                {
                    m_RollPausedByVisibility = false;
                    shouldResume = true;
                }
                if (shouldResume)
                {
                    SyncTickRegistration();
                }
            }
        }

        private void EnsureDefaultEmojiSpriteAsset()
        {
            if (!m_EnableEmojiPreprocess) return;
            if (spriteAsset != null) return;

            TMP_SpriteAsset globalDefault = TMP_Settings.instance != null ? TMP_Settings.defaultSpriteAsset : null;
            if (globalDefault != null && !string.Equals(globalDefault.name, "EmojiOne", StringComparison.Ordinal))
            {
                return;
            }

            TMP_SpriteAsset lite = ZMEmojiService.GetDefaultSpriteAsset();
            if (lite != null)
            {
                spriteAsset = lite;
            }
        }

        private TMP_SpriteAsset GetActiveEmojiSpriteAsset()
        {
            if (spriteAsset != null) return spriteAsset;
            if (TMP_Settings.instance != null && TMP_Settings.defaultSpriteAsset != null)
            {
                return TMP_Settings.defaultSpriteAsset;
            }
            return ZMEmojiService.GetDefaultSpriteAsset();
        }

        private void EnsureTextPreprocessorBound()
        {
            if (textPreprocessor == null)
            {
                textPreprocessor = this;
            }
        }

        private char[] EnsureFormatBuffer(int minSize)
        {
            if (m_FormatBuffer == null || m_FormatBuffer.Length < minSize)
            {
                m_FormatBuffer = new char[minSize];
            }
            return m_FormatBuffer;
        }

        private void CaptureBaseFontSize()
        {
            if (!m_HasBaseFontSize)
            {
                m_BaseFontSize = fontSize;
                m_HasBaseFontSize = true;
            }
        }

        private void ApplyFontScale(float globalScale)
        {
            if (!m_UseGlobalFontScale || !m_HasBaseFontSize) return;
            float clamped = globalScale > 0.1f ? globalScale : 1f;
            fontSize = m_BaseFontSize * clamped;
        }

        private void SubscribeLocalization()
        {
            IUILocalizationBridge bridge = ZMUIKitServices.Localization;
            if (!ReferenceEquals(s_SubscribedLocBridge, bridge))
            {
                if (s_SubscribedLocBridge != null)
                {
                    s_SubscribedLocBridge.OnLanguageChanged -= s_StaticLanguageChangedHandler;
                }
                s_SubscribedLocBridge = bridge;
                if (s_SubscribedLocBridge != null)
                {
                    s_SubscribedLocBridge.OnLanguageChanged += s_StaticLanguageChangedHandler;
                }
            }

            if (m_LocalizationListIndex >= 0) return;
            m_LocalizationListIndex = s_ActiveLocalizationTexts.Count;
            s_ActiveLocalizationTexts.Add(this);
        }

        private void UnsubscribeLocalization()
        {
            int idx = m_LocalizationListIndex;
            if (idx < 0) return;

            int last = s_ActiveLocalizationTexts.Count - 1;
            if (idx <= last && ReferenceEquals(s_ActiveLocalizationTexts[idx], this))
            {
                if (idx < last)
                {
                    ZMText swapped = s_ActiveLocalizationTexts[last];
                    s_ActiveLocalizationTexts[idx] = swapped;
                    if (swapped != null) swapped.m_LocalizationListIndex = idx;
                }
                s_ActiveLocalizationTexts.RemoveAt(last);
            }
            m_LocalizationListIndex = -1;
        }

        private static void HandleStaticLanguageChanged(ZMLanguageChangedEventArgs args)
        {
            for (int i = s_ActiveLocalizationTexts.Count - 1; i >= 0; i--)
            {
                ZMText txt = s_ActiveLocalizationTexts[i];
                if (txt != null && txt.isActiveAndEnabled)
                {
                    txt.RefreshLocalization();
                }
            }
        }

        private void LoadDynamicFont(string fontKey)
        {
            UIAssetHandle<TMP_FontAsset> handle = ZMUIKitServices.AssetProvider.LoadSync<TMP_FontAsset>(fontKey);
            if (!handle.IsValid) return;

            ReleaseDynamicFontHandle();
            m_DynamicFontHandle = handle;
            m_DynamicFontAssetScope = GetComponentInParent<IZMWindowAssetScope>();
            if (m_DynamicFontAssetScope != null)
            {
                UIAssetHandle untyped = handle.ToUntyped();
                m_DynamicFontAssetScope.TrackHandle(in untyped);
            }
            font = handle.Asset;
            m_BaseUnstyledMaterial = handle.Asset != null ? handle.Asset.material : null;
            ApplyOutlineAndShadow();
        }

        private Material ResolveBaseUnstyledMaterial()
        {
            Material fontMat = font != null ? font.material : null;

            // If a non-pooled explicit preset material is assigned on the component, remember it
            Material current = fontSharedMaterial;
            if (current != null && current != m_PooledEffectMaterial && !ZMMaterialPool.IsPooledTmpMaterial(current))
            {
                m_BaseUnstyledMaterial = current;
            }

            // If font asset changed so the cached base material's atlas no longer matches font.material, switch to font.material
            if (m_BaseUnstyledMaterial != null && fontMat != null
                && m_BaseUnstyledMaterial != fontMat
                && m_BaseUnstyledMaterial.mainTexture != fontMat.mainTexture)
            {
                m_BaseUnstyledMaterial = fontMat;
            }

            if (m_BaseUnstyledMaterial == null)
            {
                m_BaseUnstyledMaterial = fontMat;
            }

            return m_BaseUnstyledMaterial;
        }

        private void ReleasePooledEffectMaterial()
        {
            ReleaseSubMeshEffectBindings();

            if (!m_HasPooledEffect) return;

            Material restoreMat = m_BaseUnstyledMaterial != null
                ? m_BaseUnstyledMaterial
                : (font != null ? font.material : null);

            if (restoreMat != null && fontSharedMaterial == m_PooledEffectMaterial)
            {
                fontSharedMaterial = restoreMat;
            }

            ZMMaterialPool.ReleaseTmpEffect(in m_PooledEffectKey);
            m_PooledEffectKey = default;
            m_PooledEffectMaterial = null;
            m_HasPooledEffect = false;
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            raycastTarget = false;
            m_EnableEmojiPreprocess = false;
            m_StripRegionFlags = true;
            m_EnableRtlPreprocess = false;
            m_ArabicRtlMode = ZMArabicRtlMode.Auto;
            m_EnableArabicRtl = false;
        }

        protected override void OnValidate()
        {
            EnsureTmpStyleSheetSafe();
            base.OnValidate();
            if (m_ArabicRtlMode == ZMArabicRtlMode.Auto && m_EnableArabicRtl)
            {
                m_ArabicRtlMode = ZMArabicRtlMode.ForceOn;
            }
            EnsureTextPreprocessorBound();
            if (isActiveAndEnabled)
            {
                ApplyOutlineAndShadow();
            }
        }
#endif

        private void ReleaseDynamicFontHandle()
        {
            if (m_DynamicFontHandle.IsValid)
            {
                if (m_DynamicFontAssetScope != null)
                {
                    UIAssetHandle untyped = m_DynamicFontHandle.ToUntyped();
                    m_DynamicFontAssetScope.UntrackAndRelease(in untyped);
                }
                else
                {
                    m_DynamicFontHandle.Release();
                }
                m_DynamicFontHandle = default;
                m_DynamicFontAssetScope = null;
            }
        }

        private void StopTypewriterInternal(bool invokeCallback)
        {
            bool wasTyping = m_IsTypewriting;
            m_IsTypewriting = false;
            m_TypewriterPausedByVisibility = false;
            SyncTickRegistration();

            Action cb = m_OnTypewriterComplete;
            m_OnTypewriterComplete = null;
            if (wasTyping && invokeCallback)
            {
                cb?.Invoke();
            }
        }

        private void RegisterVisibilityScope()
        {
            m_VisibilityScope = GetComponentInParent<ZMWindowVisibilityScope>();
            m_VisibilityScope?.RegisterObserver(this);
        }

        private void UnregisterVisibilityScope()
        {
            if (m_VisibilityScope != null)
            {
                m_VisibilityScope.UnregisterObserver(this);
                m_VisibilityScope = null;
            }
        }
    }
}
