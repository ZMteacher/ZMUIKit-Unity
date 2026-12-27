using System;
using UnityEngine;
using ZM.UIKit.Diagnostics;

namespace ZM.UIKit.Core
{
    /// <summary>
    /// Global project-level policy gating RTL mirroring, Arabic contextual shaping, and BiDi reordering.
    /// Defaults to <see cref="Disabled"/> so non-RTL projects pay strictly O(1) zero runtime overhead.
    /// </summary>
    public enum ZMRtlArabicGlobalPolicy : byte
    {
        [InspectorName("关闭 (Disabled · 默认零开销)")]
        Disabled = 0,
        [InspectorName("按当前 RTL 语言自动激活 (AutoByLanguage)")]
        AutoByLanguage = 1,
        [InspectorName("始终启用 (AlwaysEnabled)")]
        AlwaysEnabled = 2
    }

    /// <summary>
    /// Persistent global configuration asset for ZMUIKit loaded from
    /// <c>Resources/ZMUIKit/ZMUIKitSettings</c> (package default or host override in <c>Assets/Resources/ZMUIKit/ZMUIKitSettings.asset</c>).
    /// Zero UnityEditor references; safe across EditMode, PlayMode, and mobile builds.
    /// </summary>
    public sealed class ZMUIKitSettings : ScriptableObject
    {
        public const string ResourcePath = "ZMUIKit/ZMUIKitSettings";
        public const string PackageAssetPath = "Packages/com.zm.uikit/Resources/ZMUIKit/ZMUIKitSettings.asset";
        public const string HostOverrideAssetPath = "Assets/Resources/ZMUIKit/ZMUIKitSettings.asset";

        public static readonly Color DefaultValidHitboxColor = new Color(34f / 255f, 235f / 255f, 100f / 255f, 235f / 255f);
        public static readonly Color DefaultRedundantRaycastColor = new Color(255f / 255f, 56f / 255f, 56f / 255f, 240f / 255f);
        public static readonly Color DefaultVisualBoundsColor = new Color(1f, 1f, 1f, 215f / 255f);
        public const float DefaultHitboxBorderWidth = 2.5f;
        public const float DefaultHitboxFillAlpha = 0.14f;
        public const float FallbackDefaultButtonHitExpansion = 20f;
        public const float MinButtonHitExpansion = 0f;
        public const float MaxButtonHitExpansion = 60f;
        public const float FallbackDefaultButtonPressedScale = 1.05f;
        public const float MinButtonPressedScale = 0.80f;
        public const float MaxButtonPressedScale = 1.50f;

        [Tooltip("开启后在编辑态、运行态及真机打包中实时渲染原生四向 Graphic.raycastPadding 点击热区；关闭后 0 运行时开销。")]
        [SerializeField] private bool m_ShowRaycastHitboxes;
        [Tooltip("具备有效交互处理器（Button / Toggle / ZMEmptyRaycast 等）的点击热区线框颜色。")]
        [SerializeField] private Color m_ValidHitboxColor = new Color(34f / 255f, 235f / 255f, 100f / 255f, 235f / 255f);
        [Tooltip("勾选了 raycastTarget 但无交互处理器的冗余挡射线节点警示色。")]
        [SerializeField] private Color m_RedundantRaycastColor = new Color(255f / 255f, 56f / 255f, 56f / 255f, 240f / 255f);
        [Tooltip("当 Graphic.raycastPadding 非零时，用于标出控件原始视觉矩形的内框颜色。")]
        [SerializeField] private Color m_VisualBoundsColor = new Color(1f, 1f, 1f, 215f / 255f);
        [Tooltip("热区线框描边像素粗细（1 ~ 6 px）。")]
        [Range(1f, 6f)]
        [SerializeField] private float m_HitboxBorderWidth = DefaultHitboxBorderWidth;
        [Tooltip("有效与冗余热区内部的半透明填充透明度（0 ~ 0.5）。")]
        [Range(0f, 0.5f)]
        [SerializeField] private float m_HitboxFillAlpha = DefaultHitboxFillAlpha;

        [Header("Globalization / RTL & Arabic")]
        [Tooltip("全局 RTL 镜像与阿语连字/双向混排（BiDi）总闸：Disabled（默认零开销）/ AutoByLanguage（当前处于 RTL 语言时自动激活）/ AlwaysEnabled（始终启用）。")]
        [SerializeField] private ZMRtlArabicGlobalPolicy m_RtlArabicSupport = ZMRtlArabicGlobalPolicy.Disabled;

        [Header("Interaction Defaults")]
        [Tooltip("新建、Reset 及蓝图生成的按钮默认点击热区四向外扩像素（0 ~ 60 px，写入原生 Graphic.raycastPadding 为负值）。")]
        [Range(MinButtonHitExpansion, MaxButtonHitExpansion)]
        [SerializeField] private float m_DefaultButtonHitExpansion = FallbackDefaultButtonHitExpansion;
        [Tooltip("新建、Reset 及蓝图生成的交互控件默认按压缩放倍数（0.80 ~ 1.50；>1.0 按下放大，<1.0 按下内缩）。")]
        [Range(MinButtonPressedScale, MaxButtonPressedScale)]
        [SerializeField] private float m_DefaultButtonPressedScale = FallbackDefaultButtonPressedScale;

        private static ZMUIKitSettings s_CachedAsset;
        private static bool s_AssetLoaded;
        private static bool s_HasRuntimeOverride;
        private static bool s_RuntimeShowRaycastHitboxes;
        private static bool s_HasRuntimeRtlArabicOverride;
        private static ZMRtlArabicGlobalPolicy s_RuntimeRtlArabicSupport = ZMRtlArabicGlobalPolicy.Disabled;
        private static bool s_HasRuntimeHitExpansionOverride;
        private static float s_RuntimeDefaultButtonHitExpansion = FallbackDefaultButtonHitExpansion;
        private static bool s_HasRuntimePressedScaleOverride;
        private static float s_RuntimeDefaultButtonPressedScale = FallbackDefaultButtonPressedScale;

        /// <summary>
        /// Fired whenever <see cref="ShowRaycastHitboxes"/> changes via runtime API or Editor settings.
        /// </summary>
        public static event Action<bool> OnShowRaycastHitboxesChanged;

        /// <summary>
        /// Fired whenever <see cref="RtlArabicSupport"/> changes via runtime API or Editor settings.
        /// </summary>
        public static event Action<ZMRtlArabicGlobalPolicy> OnRtlArabicSupportChanged;

        /// <summary>
        /// Editor bridge hook fired when the serialized asset changes in Inspector (OnValidate).
        /// Keeps Runtime 100% free of UnityEditor references.
        /// </summary>
        public static event Action<bool> OnAssetValidatedInEditor;

        /// <summary>
        /// Persisted serialized value stored in the <c>ZMUIKitSettings.asset</c> file.
        /// </summary>
        public bool ShowRaycastHitboxesPersisted
        {
            get => m_ShowRaycastHitboxes;
            set => m_ShowRaycastHitboxes = value;
        }

        public Color ValidHitboxColor
        {
            get => m_ValidHitboxColor;
            set => m_ValidHitboxColor = value;
        }

        public Color RedundantRaycastColor
        {
            get => m_RedundantRaycastColor;
            set => m_RedundantRaycastColor = value;
        }

        public Color VisualBoundsColor
        {
            get => m_VisualBoundsColor;
            set => m_VisualBoundsColor = value;
        }

        public float HitboxBorderWidth
        {
            get => Mathf.Clamp(m_HitboxBorderWidth, 1f, 6f);
            set => m_HitboxBorderWidth = Mathf.Clamp(value, 1f, 6f);
        }

        public float HitboxFillAlpha
        {
            get => Mathf.Clamp(m_HitboxFillAlpha, 0f, 0.5f);
            set => m_HitboxFillAlpha = Mathf.Clamp(value, 0f, 0.5f);
        }

        /// <summary>
        /// Persisted global RTL &amp; Arabic policy stored in <c>ZMUIKitSettings.asset</c>.
        /// Defaults to <see cref="ZMRtlArabicGlobalPolicy.Disabled"/>.
        /// </summary>
        public ZMRtlArabicGlobalPolicy RtlArabicSupportPersisted
        {
            get => m_RtlArabicSupport;
            set => m_RtlArabicSupport = value;
        }

        /// <summary>
        /// Persisted default button hit-area expansion in pixels (0 ~ 60) stored in <c>ZMUIKitSettings.asset</c>.
        /// Defaults to <c>20f</c>.
        /// </summary>
        public float DefaultButtonHitExpansionPersisted
        {
            get => Mathf.Clamp(m_DefaultButtonHitExpansion, MinButtonHitExpansion, MaxButtonHitExpansion);
            set => m_DefaultButtonHitExpansion = Mathf.Clamp(value, MinButtonHitExpansion, MaxButtonHitExpansion);
        }

        /// <summary>
        /// Persisted default interactive pressed scale (0.80 ~ 1.50) stored in <c>ZMUIKitSettings.asset</c>.
        /// Defaults to <c>1.05f</c>.
        /// </summary>
        public float DefaultButtonPressedScalePersisted
        {
            get => Mathf.Clamp(m_DefaultButtonPressedScale, MinButtonPressedScale, MaxButtonPressedScale);
            set => m_DefaultButtonPressedScale = Mathf.Clamp(value, MinButtonPressedScale, MaxButtonPressedScale);
        }

        /// <summary>
        /// Computes 4-direction native <see cref="UnityEngine.UI.Graphic.raycastPadding"/> from persisted expansion.
        /// </summary>
        public Vector4 DefaultButtonRaycastPaddingPersisted => ComputeRaycastPadding(DefaultButtonHitExpansionPersisted);

        public void ResetHitboxVisualDefaults()
        {
            m_ValidHitboxColor = DefaultValidHitboxColor;
            m_RedundantRaycastColor = DefaultRedundantRaycastColor;
            m_VisualBoundsColor = DefaultVisualBoundsColor;
            m_HitboxBorderWidth = DefaultHitboxBorderWidth;
            m_HitboxFillAlpha = DefaultHitboxFillAlpha;
        }

        public void ResetInteractionDefaults()
        {
            m_DefaultButtonHitExpansion = FallbackDefaultButtonHitExpansion;
            m_DefaultButtonPressedScale = FallbackDefaultButtonPressedScale;
        }

        /// <summary>
        /// Global real-time raycast hitbox visualization switch.
        /// - Reads the persisted value from <c>Resources/ZMUIKit/ZMUIKitSettings.asset</c> by default;
        /// - Can be toggled dynamically at runtime on mobile/PC in one line:
        ///   <c>ZMUIKitSettings.ShowRaycastHitboxes = true / false;</c>
        /// - When <c>false</c>, guarantees 0 overlay components, 0 CPU polling, 0 DrawCalls, and 0 GC.
        /// </summary>
        public static bool ShowRaycastHitboxes
        {
            get
            {
                if (s_HasRuntimeOverride)
                {
                    return s_RuntimeShowRaycastHitboxes;
                }

                ZMUIKitSettings asset = GetOrLoadAsset();
                return asset != null && asset.m_ShowRaycastHitboxes;
            }
            set
            {
                bool prev = ShowRaycastHitboxes;
                s_HasRuntimeOverride = true;
                s_RuntimeShowRaycastHitboxes = value;

                ZMRaycastHitboxOverlay.SyncGlobalState(value);

                if (prev != value)
                {
                    OnShowRaycastHitboxesChanged?.Invoke(value);
                }
            }
        }

        /// <summary>
        /// Returns the cached or Resources-loaded <see cref="ZMUIKitSettings"/> asset (or null if none exists yet).
        /// </summary>
        public static ZMUIKitSettings GetOrLoadAsset()
        {
            if (!s_AssetLoaded)
            {
                s_AssetLoaded = true;
                s_CachedAsset = Resources.Load<ZMUIKitSettings>(ResourcePath);
            }

            return s_CachedAsset;
        }

        /// <summary>
        /// Clears any in-memory runtime override and binds an explicit persisted asset value (used by Editor tooling).
        /// </summary>
        public static void ApplyPersistedValue(ZMUIKitSettings asset, bool value)
        {
            bool prev = ShowRaycastHitboxes;
            if (asset != null)
            {
                s_CachedAsset = asset;
                s_AssetLoaded = true;
                asset.m_ShowRaycastHitboxes = value;
            }

            s_HasRuntimeOverride = false;
            s_RuntimeShowRaycastHitboxes = value;

            ZMRaycastHitboxOverlay.SyncGlobalState(value);

            if (prev != value)
            {
                OnShowRaycastHitboxesChanged?.Invoke(value);
            }
        }

        /// <summary>
        /// Global RTL &amp; Arabic Support policy gate (Layer 1 governance).
        /// - Reads the persisted value from <c>Resources/ZMUIKit/ZMUIKitSettings.asset</c> by default (<see cref="ZMRtlArabicGlobalPolicy.Disabled"/>);
        /// - Can be switched dynamically at runtime via <c>ZMUIKitSettings.RtlArabicSupport = ...</c>;
        /// - When <see cref="ZMRtlArabicGlobalPolicy.Disabled"/>, components not set to <c>ForceOn</c> short-circuit in O(1) with zero Arabic/BiDi overhead.
        /// </summary>
        public static ZMRtlArabicGlobalPolicy RtlArabicSupport
        {
            get
            {
                if (s_HasRuntimeRtlArabicOverride)
                {
                    return s_RuntimeRtlArabicSupport;
                }

                ZMUIKitSettings asset = GetOrLoadAsset();
                return asset != null ? asset.m_RtlArabicSupport : ZMRtlArabicGlobalPolicy.Disabled;
            }
            set
            {
                ZMRtlArabicGlobalPolicy prev = RtlArabicSupport;
                s_HasRuntimeRtlArabicOverride = true;
                s_RuntimeRtlArabicSupport = value;

                if (prev != value)
                {
                    OnRtlArabicSupportChanged?.Invoke(value);
                }
            }
        }

        /// <summary>
        /// O(1) global check determining whether RTL &amp; Arabic features are active for the given language RTL flag.
        /// </summary>
        public static bool IsRtlArabicGloballyActive(bool isLanguageRightToLeft)
        {
            ZMRtlArabicGlobalPolicy policy = RtlArabicSupport;
            if (policy == ZMRtlArabicGlobalPolicy.Disabled) return false;
            if (policy == ZMRtlArabicGlobalPolicy.AlwaysEnabled) return true;
            return isLanguageRightToLeft;
        }

        /// <summary>
        /// Clears any in-memory runtime RTL/Arabic override and binds an explicit persisted asset policy (used by Editor tooling).
        /// </summary>
        public static void ApplyPersistedRtlArabicSupport(ZMUIKitSettings asset, ZMRtlArabicGlobalPolicy policy)
        {
            ZMRtlArabicGlobalPolicy prev = RtlArabicSupport;
            if (asset != null)
            {
                s_CachedAsset = asset;
                s_AssetLoaded = true;
                asset.m_RtlArabicSupport = policy;
            }

            s_HasRuntimeRtlArabicOverride = false;
            s_RuntimeRtlArabicSupport = policy;

            if (prev != policy)
            {
                OnRtlArabicSupportChanged?.Invoke(policy);
            }
        }

        /// <summary>
        /// Global default button hit-area outward expansion in pixels ([0, 60], default 20f).
        /// Consumed at creation, Reset, factory, and Blueprint compilation time; never forcibly overwrites
        /// explicit <c>Vector4.zero</c> hitboxes at runtime.
        /// </summary>
        public static float DefaultButtonHitExpansion
        {
            get
            {
                if (s_HasRuntimeHitExpansionOverride)
                {
                    return s_RuntimeDefaultButtonHitExpansion;
                }

                ZMUIKitSettings asset = GetOrLoadAsset();
                return asset != null
                    ? Mathf.Clamp(asset.m_DefaultButtonHitExpansion, MinButtonHitExpansion, MaxButtonHitExpansion)
                    : FallbackDefaultButtonHitExpansion;
            }
            set
            {
                s_HasRuntimeHitExpansionOverride = true;
                s_RuntimeDefaultButtonHitExpansion = Mathf.Clamp(value, MinButtonHitExpansion, MaxButtonHitExpansion);
            }
        }

        /// <summary>
        /// Convenience 4-direction native <see cref="UnityEngine.UI.Graphic.raycastPadding"/> derived from
        /// <see cref="DefaultButtonHitExpansion"/>: <c>(-v, -v, -v, -v)</c> when <c>v &gt; 0</c>, or <see cref="Vector4.zero"/> otherwise.
        /// </summary>
        public static Vector4 DefaultButtonRaycastPadding => ComputeRaycastPadding(DefaultButtonHitExpansion);

        /// <summary>
        /// Global default interactive pressed scale ([0.80, 1.50], default 1.05f).
        /// Supports both scale-up (&gt; 1.0) and press-in (&lt; 1.0) styles.
        /// </summary>
        public static float DefaultButtonPressedScale
        {
            get
            {
                if (s_HasRuntimePressedScaleOverride)
                {
                    return s_RuntimeDefaultButtonPressedScale;
                }

                ZMUIKitSettings asset = GetOrLoadAsset();
                return asset != null
                    ? Mathf.Clamp(asset.m_DefaultButtonPressedScale, MinButtonPressedScale, MaxButtonPressedScale)
                    : FallbackDefaultButtonPressedScale;
            }
            set
            {
                s_HasRuntimePressedScaleOverride = true;
                s_RuntimeDefaultButtonPressedScale = Mathf.Clamp(value, MinButtonPressedScale, MaxButtonPressedScale);
            }
        }

        /// <summary>
        /// Converts a non-negative outward expansion value in pixels to Unity native 4-direction <c>raycastPadding</c>.
        /// </summary>
        public static Vector4 ComputeRaycastPadding(float expansion)
        {
            float clamped = Mathf.Clamp(expansion, MinButtonHitExpansion, MaxButtonHitExpansion);
            return clamped > 0f ? new Vector4(-clamped, -clamped, -clamped, -clamped) : Vector4.zero;
        }

        /// <summary>
        /// Clears in-memory interaction default overrides and binds explicit persisted values (used by Editor tooling).
        /// </summary>
        public static void ApplyPersistedInteractionDefaults(ZMUIKitSettings asset, float hitExpansion, float pressedScale)
        {
            float clampedHit = Mathf.Clamp(hitExpansion, MinButtonHitExpansion, MaxButtonHitExpansion);
            float clampedScale = Mathf.Clamp(pressedScale, MinButtonPressedScale, MaxButtonPressedScale);
            if (asset != null)
            {
                s_CachedAsset = asset;
                s_AssetLoaded = true;
                asset.m_DefaultButtonHitExpansion = clampedHit;
                asset.m_DefaultButtonPressedScale = clampedScale;
            }

            s_HasRuntimeHitExpansionOverride = false;
            s_RuntimeDefaultButtonHitExpansion = clampedHit;
            s_HasRuntimePressedScaleOverride = false;
            s_RuntimeDefaultButtonPressedScale = clampedScale;
        }

        /// <summary>
        /// Clears any in-memory runtime override so <see cref="ShowRaycastHitboxes"/>, <see cref="RtlArabicSupport"/>,
        /// and interaction defaults revert to persisted asset values.
        /// </summary>
        public static void ClearRuntimeOverride(bool syncOverlays = true)
        {
            bool prev = ShowRaycastHitboxes;
            ZMRtlArabicGlobalPolicy prevRtl = RtlArabicSupport;
            s_HasRuntimeOverride = false;
            s_RuntimeShowRaycastHitboxes = false;
            s_HasRuntimeRtlArabicOverride = false;
            s_RuntimeRtlArabicSupport = ZMRtlArabicGlobalPolicy.Disabled;
            s_HasRuntimeHitExpansionOverride = false;
            s_RuntimeDefaultButtonHitExpansion = FallbackDefaultButtonHitExpansion;
            s_HasRuntimePressedScaleOverride = false;
            s_RuntimeDefaultButtonPressedScale = FallbackDefaultButtonPressedScale;
            s_AssetLoaded = false;
            s_CachedAsset = null;

            bool current = ShowRaycastHitboxes;
            ZMRtlArabicGlobalPolicy currentRtl = RtlArabicSupport;
            if (syncOverlays)
            {
                ZMRaycastHitboxOverlay.SyncGlobalState(current);
            }
            if (prev != current)
            {
                OnShowRaycastHitboxesChanged?.Invoke(current);
            }
            if (prevRtl != currentRtl)
            {
                OnRtlArabicSupportChanged?.Invoke(currentRtl);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatics()
        {
            s_CachedAsset = null;
            s_AssetLoaded = false;
            s_HasRuntimeOverride = false;
            s_RuntimeShowRaycastHitboxes = false;
            s_HasRuntimeRtlArabicOverride = false;
            s_RuntimeRtlArabicSupport = ZMRtlArabicGlobalPolicy.Disabled;
            s_HasRuntimeHitExpansionOverride = false;
            s_RuntimeDefaultButtonHitExpansion = FallbackDefaultButtonHitExpansion;
            s_HasRuntimePressedScaleOverride = false;
            s_RuntimeDefaultButtonPressedScale = FallbackDefaultButtonPressedScale;
            OnShowRaycastHitboxesChanged = null;
            OnRtlArabicSupportChanged = null;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            m_DefaultButtonHitExpansion = Mathf.Clamp(m_DefaultButtonHitExpansion, MinButtonHitExpansion, MaxButtonHitExpansion);
            m_DefaultButtonPressedScale = Mathf.Clamp(m_DefaultButtonPressedScale, MinButtonPressedScale, MaxButtonPressedScale);
            s_CachedAsset = this;
            s_AssetLoaded = true;
            s_HasRuntimeOverride = false;
            s_RuntimeShowRaycastHitboxes = m_ShowRaycastHitboxes;
            s_HasRuntimeRtlArabicOverride = false;
            s_RuntimeRtlArabicSupport = m_RtlArabicSupport;
            s_HasRuntimeHitExpansionOverride = false;
            s_RuntimeDefaultButtonHitExpansion = m_DefaultButtonHitExpansion;
            s_HasRuntimePressedScaleOverride = false;
            s_RuntimeDefaultButtonPressedScale = m_DefaultButtonPressedScale;
            OnAssetValidatedInEditor?.Invoke(m_ShowRaycastHitboxes);
        }
#endif
    }
}
