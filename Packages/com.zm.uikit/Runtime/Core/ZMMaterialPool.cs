using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ZM.UIKit.Core
{
    /// <summary>
    /// Immutable hash key identifying a shared UI Material variant in <see cref="ZMMaterialPool"/>.
    /// Dynamic visual parameters (corner radii, outline, grayscale) live in vertex channels, NOT here.
    /// </summary>
    public readonly struct ZMMaterialKey : IEquatable<ZMMaterialKey>
    {
        public readonly int ShaderInstanceId;
        public readonly ulong KeywordMask;
        public readonly int StencilHash;
        public readonly int VariantTag;

        public ZMMaterialKey(Shader shader, ulong keywordMask = 0UL, int stencilHash = 0, int variantTag = 0)
        {
            ShaderInstanceId = shader != null ? shader.GetInstanceID() : 0;
            KeywordMask = keywordMask;
            StencilHash = stencilHash;
            VariantTag = variantTag;
        }

        public bool Equals(ZMMaterialKey other)
        {
            return ShaderInstanceId == other.ShaderInstanceId
                && KeywordMask == other.KeywordMask
                && StencilHash == other.StencilHash
                && VariantTag == other.VariantTag;
        }

        public override bool Equals(object obj) => obj is ZMMaterialKey other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(ShaderInstanceId, KeywordMask, StencilHash, VariantTag);
    }

    /// <summary>
    /// Controls how <see cref="Components.ZMText"/> SDF outline expands relative to the glyph edge.
    /// Developers explicitly choose between 1-Pass and 2-Pass outer outline modes:
    /// - <see cref="Outer"/> (Default, 1-Pass): Pure outward outline on the font's native 1-Pass SDF shader
    ///   with automatic positive <c>_FaceDilate = +_OutlineWidth</c> compensation — zero face erosion and zero
    ///   extra render pass, ideal for Chinese, English, and numeric UI;
    /// - <see cref="Center"/> (1-Pass): Classic TMP symmetric outline (half inward, half outward; <c>_FaceDilate = 0</c>);
    /// - <see cref="Inner"/> (1-Pass): Pure inward outline (<c>_FaceDilate = -_OutlineWidth</c>);
    /// - <see cref="OuterTwoPass"/> (2-Pass): Layered "outline base + full face top" rendering via
    ///   <c>ZM/TMP/SDF Outer 2-Pass</c> with positive <c>_FaceDilate</c> compensation — eliminates inter-glyph
    ///   outline cutting seams for cursive Arabic ligatures and tightly overlapping display headings.
    /// </summary>
    public enum ZMTextOutlineMode : byte
    {
        [InspectorName("外描边 (单Pass · 不吃字芯，中英/数字推荐)")]
        Outer = 0,
        [InspectorName("居中描边 (单Pass · 内外各半)")]
        Center = 1,
        [InspectorName("内描边 (单Pass · 向内收缩)")]
        Inner = 2,
        [InspectorName("外描边·连笔防切割 (双Pass · 阿语连笔/重叠字专用)")]
        OuterTwoPass = 3
    }

    /// <summary>
    /// Immutable hash key identifying a shared TMP SDF Outline/Shadow material variant in <see cref="ZMMaterialPool"/>.
    /// Allows independent per-ZMText outline &amp; shadow without polluting <c>font.material</c>, while automatically
    /// batching all ZMText instances sharing identical style parameters into 1 DrawCall.
    /// </summary>
    public readonly struct ZMTmpEffectMaterialKey : IEquatable<ZMTmpEffectMaterialKey>
    {
        public readonly int BaseMaterialInstanceId;
        public readonly bool UseOutline;
        public readonly ZMTextOutlineMode OutlineMode;
        public readonly uint OutlineColorRgba;
        public readonly ushort OutlineWidthQ;
        public readonly bool UseShadow;
        public readonly uint ShadowColorRgba;
        public readonly short ShadowOffsetXQ;
        public readonly short ShadowOffsetYQ;
        public readonly ushort ShadowSoftnessQ;

        public ZMTmpEffectMaterialKey(
            Material baseMaterial,
            bool useOutline,
            Color outlineColor,
            float outlineWidth,
            bool useShadow,
            Color shadowColor,
            Vector2 shadowOffset,
            float shadowSoftness,
            ZMTextOutlineMode outlineMode = ZMTextOutlineMode.Outer)
        {
            BaseMaterialInstanceId = baseMaterial != null ? baseMaterial.GetInstanceID() : 0;
            UseOutline = useOutline;
            OutlineMode = useOutline ? outlineMode : ZMTextOutlineMode.Outer;
            OutlineColorRgba = useOutline ? PackColor32(outlineColor) : 0U;
            OutlineWidthQ = useOutline ? (ushort)Mathf.RoundToInt(Mathf.Clamp01(outlineWidth) * 1000f) : (ushort)0;
            UseShadow = useShadow;
            ShadowColorRgba = useShadow ? PackColor32(shadowColor) : 0U;
            ShadowOffsetXQ = useShadow ? (short)Mathf.RoundToInt(Mathf.Clamp(shadowOffset.x, -4f, 4f) * 1000f) : (short)0;
            ShadowOffsetYQ = useShadow ? (short)Mathf.RoundToInt(Mathf.Clamp(shadowOffset.y, -4f, 4f) * 1000f) : (short)0;
            ShadowSoftnessQ = useShadow ? (ushort)Mathf.RoundToInt(Mathf.Clamp01(shadowSoftness) * 1000f) : (ushort)0;
        }

        private static uint PackColor32(Color color)
        {
            Color32 c = color;
            return (uint)c.r | ((uint)c.g << 8) | ((uint)c.b << 16) | ((uint)c.a << 24);
        }

        public bool Equals(ZMTmpEffectMaterialKey other)
        {
            return BaseMaterialInstanceId == other.BaseMaterialInstanceId
                && UseOutline == other.UseOutline
                && OutlineMode == other.OutlineMode
                && OutlineColorRgba == other.OutlineColorRgba
                && OutlineWidthQ == other.OutlineWidthQ
                && UseShadow == other.UseShadow
                && ShadowColorRgba == other.ShadowColorRgba
                && ShadowOffsetXQ == other.ShadowOffsetXQ
                && ShadowOffsetYQ == other.ShadowOffsetYQ
                && ShadowSoftnessQ == other.ShadowSoftnessQ;
        }

        public override bool Equals(object obj) => obj is ZMTmpEffectMaterialKey other && Equals(other);

        public override int GetHashCode()
        {
            int h1 = HashCode.Combine(BaseMaterialInstanceId, UseOutline, OutlineMode, OutlineColorRgba, OutlineWidthQ);
            int h2 = HashCode.Combine(UseShadow, ShadowColorRgba, ShadowOffsetXQ, ShadowOffsetYQ, ShadowSoftnessQ);
            return HashCode.Combine(h1, h2);
        }
    }

    /// <summary>
    /// Reference-counted shared material pool preventing per-instance Material clones that break UI batching.
    /// Supports both ZMUI_SDF shared materials and per-ZMText pooled TMP SDF Outline/Shadow materials.
    /// </summary>
    public static class ZMMaterialPool
    {
        public const string SdfShaderName = "ZM/UI/SDF";
        public const string SdfDefaultMaterialResourcePath = "Materials/ZMUI_SDF_Default";
        public const string TmpMobileSdfShaderName = "ZM/TMP/SDF Mobile";
        public const string TmpMobileSdfDefaultMaterialResourcePath = "Materials/ZMTMP_SDF_Mobile_Default";
        public const string TmpOuter2PassShaderName = "ZM/TMP/SDF Outer 2-Pass";
        public const string TmpOuter2PassDefaultMaterialResourcePath = "Materials/ZMTMP_SDF_Outer2Pass_Default";

        private static readonly int s_FaceDilateId = Shader.PropertyToID("_FaceDilate");
        private static readonly int s_OutlineWidthId = Shader.PropertyToID("_OutlineWidth");
        private static readonly int s_OutlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int s_UnderlayColorId = Shader.PropertyToID("_UnderlayColor");
        private static readonly int s_UnderlayOffsetXId = Shader.PropertyToID("_UnderlayOffsetX");
        private static readonly int s_UnderlayOffsetYId = Shader.PropertyToID("_UnderlayOffsetY");
        private static readonly int s_UnderlaySoftnessId = Shader.PropertyToID("_UnderlaySoftness");
        private static readonly int s_UnderlayDilateId = Shader.PropertyToID("_UnderlayDilate");

        private sealed class MaterialEntry
        {
            public Material Material;
            public int RefCount;
        }

        private static readonly Dictionary<ZMMaterialKey, MaterialEntry> s_Pool =
            new Dictionary<ZMMaterialKey, MaterialEntry>(16);

        private static readonly Dictionary<ZMTmpEffectMaterialKey, MaterialEntry> s_TmpEffectPool =
            new Dictionary<ZMTmpEffectMaterialKey, MaterialEntry>(16);

        private static readonly HashSet<int> s_PooledTmpMaterialIds = new HashSet<int>();

        private static Shader s_CachedSdfShader;
        private static Shader s_CachedTmpOuter2PassShader;

        public static int CachedMaterialCount => s_Pool.Count;
        public static int CachedTmpEffectMaterialCount => s_TmpEffectPool.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics()
        {
            ClearAll();
            s_CachedSdfShader = null;
            s_CachedTmpOuter2PassShader = null;
        }

        /// <summary>
        /// Resolves the 2-Pass Pure Outer Outline SDF Shader via the Resources template material first
        /// (immune to Player Shader.Find stripping), falling back to <see cref="Shader.Find"/>.
        /// </summary>
        public static Shader GetTmpOuter2PassShader()
        {
            if (s_CachedTmpOuter2PassShader == null)
            {
                Material templateMat = Resources.Load<Material>(TmpOuter2PassDefaultMaterialResourcePath);
                if (templateMat != null && templateMat.shader != null && templateMat.shader.isSupported)
                {
                    s_CachedTmpOuter2PassShader = templateMat.shader;
                }
                else
                {
                    s_CachedTmpOuter2PassShader = Shader.Find(TmpOuter2PassShaderName);
                }
            }
            return s_CachedTmpOuter2PassShader;
        }

        /// <summary>
        /// Returns true if <paramref name="material"/> is a pooled TMP effect material managed by <see cref="ZMMaterialPool"/>.
        /// </summary>
        public static bool IsPooledTmpMaterial(Material material)
        {
            return material != null && s_PooledTmpMaterialIds.Contains(material.GetInstanceID());
        }

        /// <summary>
        /// Acquires or shares a pooled TMP SDF Material cloned from <paramref name="baseMaterial"/> with the specified
        /// Outline and Shadow (Underlay) parameters. Never mutates <paramref name="baseMaterial"/>.
        /// - <see cref="ZMTextOutlineMode.Outer"/> (Default): stays on the native 1-Pass SDF shader with positive
        ///   <c>_FaceDilate = baseDilate + outlineWidth</c> compensation (pure outer outline, 0% face erosion, 1 Pass).
        /// - <see cref="ZMTextOutlineMode.OuterTwoPass"/>: switches to the 2-Pass <c>ZM/TMP/SDF Outer 2-Pass</c> shader
        ///   with positive <c>_FaceDilate</c> compensation for unbroken cursive Arabic ligatures and overlapping glyphs.
        /// - <see cref="ZMTextOutlineMode.Center"/> / <see cref="ZMTextOutlineMode.Inner"/>: 1-Pass symmetric / inward outline.
        /// </summary>
        public static Material AcquireTmpEffect(
            Material baseMaterial,
            bool useOutline,
            Color outlineColor,
            float outlineWidth,
            bool useShadow,
            Color shadowColor,
            Vector2 shadowOffset,
            float shadowSoftness,
            out ZMTmpEffectMaterialKey key,
            Action<Material> postConfigure = null,
            ZMTextOutlineMode outlineMode = ZMTextOutlineMode.Outer)
        {
            if (baseMaterial == null)
            {
                key = default;
                return null;
            }

            key = new ZMTmpEffectMaterialKey(
                baseMaterial,
                useOutline,
                outlineColor,
                outlineWidth,
                useShadow,
                shadowColor,
                shadowOffset,
                shadowSoftness,
                outlineMode);

            if (s_TmpEffectPool.TryGetValue(key, out MaterialEntry existing) && existing.Material != null)
            {
                existing.RefCount++;
                return existing.Material;
            }

            var mat = new Material(baseMaterial)
            {
                name = $"{baseMaterial.name}_ZMStyle_{outlineMode}_{key.GetHashCode():X8}",
                hideFlags = HideFlags.HideAndDontSave
            };

            float baseDilate = baseMaterial.HasProperty(s_FaceDilateId) ? baseMaterial.GetFloat(s_FaceDilateId) : 0f;

            if (useOutline)
            {
                float clampedWidth = Mathf.Clamp(outlineWidth, 0f, 0.5f);

                if (outlineMode == ZMTextOutlineMode.Outer)
                {
                    // 1-Pass pure outward outline: keep font's native 1-Pass SDF shader and apply positive _FaceDilate compensation
                    // so the inner face boundary (bias + outline) stays locked at the original 0.5 contour (0% face erosion, 1 Pass).
                    if (mat.HasProperty(s_FaceDilateId))
                    {
                        mat.SetFloat(s_FaceDilateId, Mathf.Clamp(baseDilate + clampedWidth, -1f, 1f));
                    }
                }
                else if (outlineMode == ZMTextOutlineMode.OuterTwoPass)
                {
                    // Under Built-in RP (currentRenderPipeline == null), CanvasRenderer executes both passes of
                    // ZM/TMP/SDF Outer 2-Pass (Pass 1 outline base + Pass 2 full face).
                    // Under SRP (URP / HDRP), single-pass UI rendering drops Pass 2; staying on the font's 1-Pass
                    // SDF shader with positive _FaceDilate compensation keeps both outline and full face visible!
                    if (GraphicsSettings.currentRenderPipeline == null)
                    {
                        Shader outer2Pass = GetTmpOuter2PassShader();
                        if (outer2Pass != null)
                        {
                            mat.shader = outer2Pass;
                        }
                    }
                    if (mat.HasProperty(s_FaceDilateId))
                    {
                        mat.SetFloat(s_FaceDilateId, Mathf.Clamp(baseDilate + clampedWidth, -1f, 1f));
                    }
                }
                else if (outlineMode == ZMTextOutlineMode.Inner)
                {
                    if (mat.HasProperty(s_FaceDilateId))
                    {
                        mat.SetFloat(s_FaceDilateId, Mathf.Clamp(baseDilate - clampedWidth, -1f, 1f));
                    }
                }
                else // Center
                {
                    if (mat.HasProperty(s_FaceDilateId))
                    {
                        mat.SetFloat(s_FaceDilateId, baseDilate);
                    }
                }

                mat.EnableKeyword("OUTLINE_ON");
                if (mat.HasProperty(s_OutlineColorId)) mat.SetColor(s_OutlineColorId, outlineColor);
                if (mat.HasProperty(s_OutlineWidthId)) mat.SetFloat(s_OutlineWidthId, clampedWidth);
            }
            else
            {
                mat.DisableKeyword("OUTLINE_ON");
                if (mat.HasProperty(s_OutlineWidthId)) mat.SetFloat(s_OutlineWidthId, 0f);
                if (mat.HasProperty(s_FaceDilateId)) mat.SetFloat(s_FaceDilateId, baseDilate);
            }

            if (useShadow)
            {
                mat.EnableKeyword("UNDERLAY_ON");
                if (mat.HasProperty(s_UnderlayColorId)) mat.SetColor(s_UnderlayColorId, shadowColor);
                if (mat.HasProperty(s_UnderlayOffsetXId)) mat.SetFloat(s_UnderlayOffsetXId, Mathf.Clamp(shadowOffset.x, -4f, 4f));
                if (mat.HasProperty(s_UnderlayOffsetYId)) mat.SetFloat(s_UnderlayOffsetYId, Mathf.Clamp(shadowOffset.y, -4f, 4f));
                if (mat.HasProperty(s_UnderlaySoftnessId)) mat.SetFloat(s_UnderlaySoftnessId, Mathf.Clamp01(shadowSoftness));
                if (mat.HasProperty(s_UnderlayDilateId)) mat.SetFloat(s_UnderlayDilateId, 0f);
            }
            else
            {
                mat.DisableKeyword("UNDERLAY_ON");
            }

            postConfigure?.Invoke(mat);

            s_TmpEffectPool[key] = new MaterialEntry
            {
                Material = mat,
                RefCount = 1
            };
            s_PooledTmpMaterialIds.Add(mat.GetInstanceID());
            return mat;
        }

        /// <summary>
        /// Decrements ref-count for a pooled TMP effect material and destroys it when unreferenced.
        /// </summary>
        public static void ReleaseTmpEffect(in ZMTmpEffectMaterialKey key)
        {
            if (key.BaseMaterialInstanceId == 0) return;
            if (!s_TmpEffectPool.TryGetValue(key, out MaterialEntry entry)) return;

            entry.RefCount--;
            if (entry.RefCount <= 0)
            {
                if (entry.Material != null)
                {
                    s_PooledTmpMaterialIds.Remove(entry.Material.GetInstanceID());
                }
                DestroyMaterial(entry.Material);
                s_TmpEffectPool.Remove(key);
            }
        }

        /// <summary>
        /// Cleans accidentally enabled OUTLINE_ON / UNDERLAY_ON keywords and resets _OutlineWidth &amp; _FaceDilate on a font's default material.
        /// </summary>
        public static void ResetTmpFontDefaultMaterial(Material fontDefaultMaterial)
        {
            if (fontDefaultMaterial == null) return;
            fontDefaultMaterial.DisableKeyword("OUTLINE_ON");
            fontDefaultMaterial.DisableKeyword("UNDERLAY_ON");
            if (fontDefaultMaterial.HasProperty(s_OutlineWidthId))
            {
                fontDefaultMaterial.SetFloat(s_OutlineWidthId, 0f);
            }
            if (fontDefaultMaterial.HasProperty(s_FaceDilateId))
            {
                fontDefaultMaterial.SetFloat(s_FaceDilateId, 0f);
            }
        }

        /// <summary>
        /// Resolves ZMUI_SDF.shader via the Resources template material first (immune to Player Shader.Find stripping),
        /// falling back to <see cref="Shader.Find"/> in editor/custom setups.
        /// </summary>
        public static Shader GetSdfShader()
        {
            if (s_CachedSdfShader == null)
            {
                Material templateMat = Resources.Load<Material>(SdfDefaultMaterialResourcePath);
                if (templateMat != null && templateMat.shader != null && templateMat.shader.isSupported)
                {
                    s_CachedSdfShader = templateMat.shader;
                }
                else
                {
                    s_CachedSdfShader = Shader.Find(SdfShaderName);
                }
            }
            return s_CachedSdfShader;
        }

        /// <summary>
        /// Acquires or creates a shared Material for the given key and increments its ref-count.
        /// </summary>
        public static Material Acquire(
            in ZMMaterialKey key,
            Shader shader,
            Action<Material> initializer = null)
        {
            if (shader == null) return null;

            if (s_Pool.TryGetValue(key, out MaterialEntry entry) && entry.Material != null)
            {
                entry.RefCount++;
                return entry.Material;
            }

            var mat = new Material(shader)
            {
                name = $"ZMUI_Shared_{shader.name}",
                hideFlags = HideFlags.HideAndDontSave
            };
            initializer?.Invoke(mat);

            s_Pool[key] = new MaterialEntry
            {
                Material = mat,
                RefCount = 1
            };
            return mat;
        }

        /// <summary>
        /// Acquires the default shared SDF material used by ZMImage / ZMRawImage so all widgets batch into 1 DrawCall.
        /// </summary>
        public static Material AcquireDefaultSdf(out ZMMaterialKey key)
        {
            Shader shader = GetSdfShader();
            if (shader == null)
            {
                key = default;
                return null;
            }

            key = new ZMMaterialKey(shader);
            return Acquire(in key, shader);
        }

        /// <summary>
        /// Decrements ref-count and destroys the shared Material once no components reference it.
        /// </summary>
        public static void Release(in ZMMaterialKey key)
        {
            if (key.ShaderInstanceId == 0) return;
            if (!s_Pool.TryGetValue(key, out MaterialEntry entry)) return;

            entry.RefCount--;
            if (entry.RefCount <= 0)
            {
                DestroyMaterial(entry.Material);
                s_Pool.Remove(key);
            }
        }

        public static void ClearAll()
        {
            foreach (KeyValuePair<ZMMaterialKey, MaterialEntry> pair in s_Pool)
            {
                DestroyMaterial(pair.Value.Material);
            }
            s_Pool.Clear();

            foreach (KeyValuePair<ZMTmpEffectMaterialKey, MaterialEntry> pair in s_TmpEffectPool)
            {
                DestroyMaterial(pair.Value.Material);
            }
            s_TmpEffectPool.Clear();
            s_PooledTmpMaterialIds.Clear();
        }

        private static void DestroyMaterial(Material mat)
        {
            if (mat == null) return;
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(mat);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(mat);
            }
        }
    }
}
