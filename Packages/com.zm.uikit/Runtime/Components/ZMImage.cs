using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;
using ZM.UIKit.Synergy;

namespace ZM.UIKit.Components
{
    public enum ZMShapeMode : byte
    {
        [InspectorName("默认矩形 (不启用 SDF 裁切)")]
        None = 0,
        [InspectorName("圆角矩形 (支持四角独立圆角)")]
        RoundedRect = 1,
        [InspectorName("圆形 / 椭圆")]
        Circle = 2
    }

    public enum ZMMirrorMode : byte
    {
        [InspectorName("不镜像")]
        None = 0,
        [InspectorName("水平镜像翻转 (左右对称)")]
        Horizontal = 1,
        [InspectorName("垂直镜像翻转 (上下对称)")]
        Vertical = 2,
        [InspectorName("四象限镜像翻转 (四角对称)")]
        Quad = 3
    }

    /// <summary>
    /// High-performance Image inheriting <see cref="Image"/> with:
    /// - Single-pass 4-vertex SDF rounded rect (independent 4-corner radii), circle, inner outline, and continuous grayscale
    ///   packed into Canvas AdditionalShaderChannels (zero per-instance material cloning, 1 DrawCall batching);
    /// - Full RectMask2D &amp; Stencil Mask compatibility;
    /// - Horizontal / Vertical / Quad mirror symmetry mesh generation (saves 50%..75% texture memory, 0-GC via <see cref="ZMVertexPool"/>);
    /// - Native Unity 4-direction <see cref="Graphic.raycastPadding"/> hit-area control (negative = expand outward, positive = shrink inward);
    /// - Asynchronous sprite loading via <see cref="IUIAssetProvider"/> with automatic handle release on Destroy.
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMImage.png")]
#endif
    [DisallowMultipleComponent]
    public class ZMImage : Image
    {
        private static readonly List<ZMImage> s_GrayscaleImageScratch = new List<ZMImage>(16);
        private static readonly List<ZMRawImage> s_GrayscaleRawImageScratch = new List<ZMRawImage>(8);
        private static readonly List<ZMImage> s_RtlMirrorImages = new List<ZMImage>(16);
        private static IUILocalizationBridge s_RtlLocBridge;
        private static bool s_SubscribedGlobalRtlPolicy;
        private static readonly System.Action<ZMLanguageChangedEventArgs> s_OnLanguageChangedForRtl = HandleRtlStateChanged;
        private static readonly System.Action<ZMRtlArabicGlobalPolicy> s_OnGlobalRtlPolicyChanged = HandleGlobalRtlPolicyChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_GrayscaleImageScratch.Clear();
            s_GrayscaleRawImageScratch.Clear();
            if (s_RtlLocBridge != null)
            {
                s_RtlLocBridge.OnLanguageChanged -= s_OnLanguageChangedForRtl;
                s_RtlLocBridge = null;
            }
            if (s_SubscribedGlobalRtlPolicy)
            {
                ZMUIKitSettings.OnRtlArabicSupportChanged -= s_OnGlobalRtlPolicyChanged;
                s_SubscribedGlobalRtlPolicy = false;
            }
            for (int i = 0; i < s_RtlMirrorImages.Count; i++)
            {
                if (s_RtlMirrorImages[i] != null)
                {
                    s_RtlMirrorImages[i].m_RtlMirrorListIndex = -1;
                }
            }
            s_RtlMirrorImages.Clear();
        }
        [SerializeField] private ZMShapeMode m_ShapeMode = ZMShapeMode.None;
        [Tooltip("四角圆角半径（像素）：X=左上，Y=右上，Z=右下，W=左下。")]
        [SerializeField] private Vector4 m_CornerRadii;
        [SerializeField] private float m_OutlineWidth;
        [SerializeField] private Color32 m_OutlineColor = new Color32(255, 255, 255, 255);
        [SerializeField] private float m_EdgeSoftness = 1f;
        [Range(0f, 1f)]
        [SerializeField] private float m_GrayscaleWeight;

        [SerializeField] private ZMMirrorMode m_MirrorMode = ZMMirrorMode.None;
        [Tooltip("默认关闭（普通图片绝不镜像）。仅方向性箭头或图标按需开启，并在全局 RTL 激活时自动水平翻转。")]
        [SerializeField] private bool m_EnableRtlMirror;

        private ZMMaterialKey m_PooledMatKey;
        private Material m_PooledSdfMaterial;
        private UIAssetHandle<Sprite> m_SpriteHandle;
        private IZMWindowAssetScope m_SpriteAssetScope;
        private int m_AsyncLoadVersion;
        private int m_RtlMirrorListIndex = -1;

        public ZMShapeMode ShapeMode
        {
            get => m_ShapeMode;
            set
            {
                if (m_ShapeMode == value) return;
                m_ShapeMode = value;
                SyncSharedSdfMaterial();
                SetVerticesDirty();
            }
        }

        public Vector4 CornerRadii
        {
            get => m_CornerRadii;
            set
            {
                if (m_CornerRadii == value) return;
                m_CornerRadii = value;
                SetVerticesDirty();
            }
        }

        public float OutlineWidth
        {
            get => m_OutlineWidth;
            set
            {
                if (Mathf.Approximately(m_OutlineWidth, value)) return;
                m_OutlineWidth = Mathf.Max(0f, value);
                SyncSharedSdfMaterial();
                SetVerticesDirty();
            }
        }

        public Color32 OutlineColor
        {
            get => m_OutlineColor;
            set
            {
                m_OutlineColor = value;
                SetVerticesDirty();
            }
        }

        public float GrayscaleWeight
        {
            get => m_GrayscaleWeight;
            set
            {
                float clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(m_GrayscaleWeight, clamped)) return;
                m_GrayscaleWeight = clamped;
                SyncSharedSdfMaterial();
                SetVerticesDirty();
            }
        }

        public ZMMirrorMode MirrorMode
        {
            get => m_MirrorMode;
            set
            {
                if (m_MirrorMode == value) return;
                m_MirrorMode = value;
                SetVerticesDirty();
            }
        }

        /// <summary>
        /// Opt-in RTL horizontal mirror switch for directional arrows/icons (defaults to <c>false</c>).
        /// Ordinary images never mirror even in RTL projects; only takes effect when global
        /// <see cref="ZMUIKitSettings.RtlArabicSupport"/> is active.
        /// </summary>
        public bool EnableRtlMirror
        {
            get => m_EnableRtlMirror;
            set
            {
                if (m_EnableRtlMirror == value) return;
                m_EnableRtlMirror = value;
                SyncRtlMirrorSubscription();
                SetVerticesDirty();
            }
        }

        /// <summary>
        /// O(1) evaluation of whether RTL horizontal mirroring is active on this <see cref="ZMImage"/>.
        /// </summary>
        public bool IsRtlMirrorEffective()
        {
            if (!m_EnableRtlMirror) return false;
            ZMRtlArabicGlobalPolicy policy = ZMUIKitSettings.RtlArabicSupport;
            if (policy == ZMRtlArabicGlobalPolicy.Disabled) return false;
            if (policy == ZMRtlArabicGlobalPolicy.AlwaysEnabled) return true;
            return ZMUIKitServices.Localization.IsRightToLeft;
        }

        public bool UsesSdfShader =>
            m_ShapeMode != ZMShapeMode.None || m_GrayscaleWeight > 0.001f || m_OutlineWidth > 0.01f;

        public override Material defaultMaterial
        {
            get
            {
                if (UsesSdfShader && m_PooledSdfMaterial != null)
                {
                    return m_PooledSdfMaterial;
                }
                return base.defaultMaterial;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            SyncSharedSdfMaterial();
            EnsureCanvasChannels();
            SyncRtlMirrorSubscription();
        }

        protected override void OnDisable()
        {
            UnregisterRtlMirrorListener();
            ReleaseSharedSdfMaterial();
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            UnregisterRtlMirrorListener();
            m_AsyncLoadVersion++;
            ReleaseSpriteHandle();
            ReleaseSharedSdfMaterial();
            base.OnDestroy();
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            EnsureCanvasChannels();
        }

        public void SetCornerRadii(float uniformRadius)
        {
            CornerRadii = new Vector4(uniformRadius, uniformRadius, uniformRadius, uniformRadius);
        }

        public void SetOutline(float width, Color32 outlineColor)
        {
            m_OutlineWidth = Mathf.Max(0f, width);
            m_OutlineColor = outlineColor;
            SyncSharedSdfMaterial();
            SetVerticesDirty();
        }

        public void SetSpriteAsync(string assetKey, bool setNativeSize = false, CancellationToken ct = default)
        {
            int version = ++m_AsyncLoadVersion;
            if (string.IsNullOrEmpty(assetKey))
            {
                ReleaseSpriteHandle();
                sprite = null;
                return;
            }

            ZMUIKitServices.AssetProvider.LoadAsync<Sprite>(assetKey, handle =>
            {
                if (this == null || version != m_AsyncLoadVersion)
                {
                    handle.Release();
                    return;
                }

                ReleaseSpriteHandle();
                m_SpriteHandle = handle;
                m_SpriteAssetScope = GetComponentInParent<IZMWindowAssetScope>();
                if (m_SpriteAssetScope != null && handle.IsValid)
                {
                    UIAssetHandle untyped = handle.ToUntyped();
                    m_SpriteAssetScope.TrackHandle(in untyped);
                }
                sprite = handle.Asset;
                if (setNativeSize && handle.Asset != null)
                {
                    SetNativeSize();
                }
            }, ct);
        }

        /// <summary>
        /// Zero-batch-break, 0-GC recursive grayscale utility across all ZMImage / ZMRawImage descendants.
        /// </summary>
        public static void SetGrayscaleRecursive(GameObject root, float weight)
        {
            if (root == null) return;

            try
            {
                s_GrayscaleImageScratch.Clear();
                root.GetComponentsInChildren(includeInactive: true, s_GrayscaleImageScratch);
                for (int i = 0; i < s_GrayscaleImageScratch.Count; i++)
                {
                    s_GrayscaleImageScratch[i].GrayscaleWeight = weight;
                }

                s_GrayscaleRawImageScratch.Clear();
                root.GetComponentsInChildren(includeInactive: true, s_GrayscaleRawImageScratch);
                for (int i = 0; i < s_GrayscaleRawImageScratch.Count; i++)
                {
                    s_GrayscaleRawImageScratch[i].GrayscaleWeight = weight;
                }
            }
            finally
            {
                s_GrayscaleImageScratch.Clear();
                s_GrayscaleRawImageScratch.Clear();
            }
        }

        protected override void OnPopulateMesh(VertexHelper toFill)
        {
            base.OnPopulateMesh(toFill);

            bool needMirror = m_MirrorMode != ZMMirrorMode.None;
            bool needRtlMirror = IsRtlMirrorEffective();
            bool needSdf = UsesSdfShader;
            if (!needMirror && !needRtlMirror && !needSdf) return;

            using (ZMVertexPool.RentScope(out List<UIVertex> verts, toFill.currentVertCount * 4))
            {
                toFill.GetUIVertexStream(verts);
                if (verts.Count == 0) return;

                Rect rect = GetPixelAdjustedRect();

                if (needMirror)
                {
                    ApplyMirrorSymmetry(verts, in rect, m_MirrorMode);
                }

                if (needRtlMirror)
                {
                    ApplyRtlHorizontalFlip(verts, in rect);
                }

                if (needSdf)
                {
                    ZMVertexChannelPacker.WriteSdfChannels(
                        verts,
                        in rect,
                        m_CornerRadii,
                        m_OutlineWidth,
                        m_OutlineColor,
                        m_EdgeSoftness,
                        m_GrayscaleWeight,
                        (byte)m_ShapeMode);
                }

                toFill.Clear();
                toFill.AddUIVertexTriangleStream(verts);
            }
        }

        private void SyncSharedSdfMaterial()
        {
            if (UsesSdfShader)
            {
                if (m_PooledSdfMaterial == null)
                {
                    m_PooledSdfMaterial = ZMMaterialPool.AcquireDefaultSdf(out m_PooledMatKey);
                    SetMaterialDirty();
                }
                EnsureCanvasChannels();
            }
            else if (m_PooledSdfMaterial != null)
            {
                ReleaseSharedSdfMaterial();
                SetMaterialDirty();
            }
        }

        private void ReleaseSharedSdfMaterial()
        {
            if (m_PooledSdfMaterial != null)
            {
                ZMMaterialPool.Release(in m_PooledMatKey);
                m_PooledSdfMaterial = null;
                m_PooledMatKey = default;
            }
        }

        private void EnsureCanvasChannels()
        {
            if (!UsesSdfShader) return;
            if (canvas != null)
            {
                ZMVertexChannelPacker.EnsureCanvasChannels(canvas);
            }
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                ZMVertexChannelPacker.EnsureAllAncestorCanvasChannels(this);
            }
#endif
        }

        private void ReleaseSpriteHandle()
        {
            if (m_SpriteHandle.IsValid)
            {
                if (m_SpriteAssetScope != null)
                {
                    UIAssetHandle untyped = m_SpriteHandle.ToUntyped();
                    m_SpriteAssetScope.UntrackAndRelease(in untyped);
                }
                else
                {
                    m_SpriteHandle.Release();
                }
                m_SpriteHandle = default;
                m_SpriteAssetScope = null;
            }
        }

        /// <summary>
        /// Generates symmetric half/quad mirrored geometry in-place inside a pooled triangle stream (0-GC).
        /// Preserves clockwise front-face winding order for mirrored triangles.
        /// </summary>
        private static void ApplyMirrorSymmetry(List<UIVertex> verts, in Rect rect, ZMMirrorMode mode)
        {
            bool mirrorX = mode == ZMMirrorMode.Horizontal || mode == ZMMirrorMode.Quad;
            bool mirrorY = mode == ZMMirrorMode.Vertical || mode == ZMMirrorMode.Quad;

            float centerX = rect.center.x;
            float centerY = rect.center.y;
            float xMin = rect.xMin;
            float yMin = rect.yMin;

            // Compress original mesh into source half/quadrant
            int baseCount = verts.Count;
            for (int i = 0; i < baseCount; i++)
            {
                UIVertex v = verts[i];
                Vector3 p = v.position;
                if (mirrorX) p.x = xMin + (p.x - xMin) * 0.5f;
                if (mirrorY) p.y = yMin + (p.y - yMin) * 0.5f;
                v.position = p;
                verts[i] = v;
            }

            if (mirrorX)
            {
                int srcCount = verts.Count;
                for (int i = 0; i < srcCount; i += 3)
                {
                    UIVertex v0 = MirrorVertexX(verts[i], centerX);
                    UIVertex v1 = MirrorVertexX(verts[i + 1], centerX);
                    UIVertex v2 = MirrorVertexX(verts[i + 2], centerX);
                    // Swap v1/v2 to preserve winding order after reflection
                    verts.Add(v0);
                    verts.Add(v2);
                    verts.Add(v1);
                }
            }

            if (mirrorY)
            {
                int srcCount = verts.Count;
                for (int i = 0; i < srcCount; i += 3)
                {
                    UIVertex v0 = MirrorVertexY(verts[i], centerY);
                    UIVertex v1 = MirrorVertexY(verts[i + 1], centerY);
                    UIVertex v2 = MirrorVertexY(verts[i + 2], centerY);
                    verts.Add(v0);
                    verts.Add(v2);
                    verts.Add(v1);
                }
            }
        }

        /// <summary>
        /// In-place 0-GC horizontal reflection around rect center for opt-in RTL directional icons.
        /// Preserves clockwise front-face winding order.
        /// </summary>
        private static void ApplyRtlHorizontalFlip(List<UIVertex> verts, in Rect rect)
        {
            float centerX = rect.center.x;
            int count = verts.Count;
            for (int i = 0; i + 2 < count; i += 3)
            {
                UIVertex v0 = MirrorVertexX(verts[i], centerX);
                UIVertex v1 = MirrorVertexX(verts[i + 1], centerX);
                UIVertex v2 = MirrorVertexX(verts[i + 2], centerX);
                verts[i] = v0;
                verts[i + 1] = v2;
                verts[i + 2] = v1;
            }
        }

        private void SyncRtlMirrorSubscription()
        {
            if (m_EnableRtlMirror && isActiveAndEnabled)
            {
                RegisterRtlMirrorListener();
            }
            else
            {
                UnregisterRtlMirrorListener();
            }
        }

        private void RegisterRtlMirrorListener()
        {
            if (!s_SubscribedGlobalRtlPolicy)
            {
                ZMUIKitSettings.OnRtlArabicSupportChanged += s_OnGlobalRtlPolicyChanged;
                s_SubscribedGlobalRtlPolicy = true;
            }

            if (Application.isPlaying)
            {
                IUILocalizationBridge bridge = ZMUIKitServices.Localization;
                if (!ReferenceEquals(s_RtlLocBridge, bridge))
                {
                    if (s_RtlLocBridge != null)
                    {
                        s_RtlLocBridge.OnLanguageChanged -= s_OnLanguageChangedForRtl;
                    }
                    s_RtlLocBridge = bridge;
                    if (s_RtlLocBridge != null)
                    {
                        s_RtlLocBridge.OnLanguageChanged += s_OnLanguageChangedForRtl;
                    }
                }
            }

            if (m_RtlMirrorListIndex >= 0) return;
            m_RtlMirrorListIndex = s_RtlMirrorImages.Count;
            s_RtlMirrorImages.Add(this);
        }

        private void UnregisterRtlMirrorListener()
        {
            int idx = m_RtlMirrorListIndex;
            if (idx < 0) return;

            int last = s_RtlMirrorImages.Count - 1;
            if (idx <= last && ReferenceEquals(s_RtlMirrorImages[idx], this))
            {
                if (idx < last)
                {
                    ZMImage swapped = s_RtlMirrorImages[last];
                    s_RtlMirrorImages[idx] = swapped;
                    if (swapped != null) swapped.m_RtlMirrorListIndex = idx;
                }
                s_RtlMirrorImages.RemoveAt(last);
            }
            m_RtlMirrorListIndex = -1;
        }

        private static void HandleRtlStateChanged(ZMLanguageChangedEventArgs args)
        {
            MarkAllRtlMirrorImagesDirty();
        }

        private static void HandleGlobalRtlPolicyChanged(ZMRtlArabicGlobalPolicy policy)
        {
            MarkAllRtlMirrorImagesDirty();
        }

        private static void MarkAllRtlMirrorImagesDirty()
        {
            for (int i = s_RtlMirrorImages.Count - 1; i >= 0; i--)
            {
                ZMImage img = s_RtlMirrorImages[i];
                if (img != null && img.isActiveAndEnabled)
                {
                    img.SetVerticesDirty();
                }
            }
        }

        private static UIVertex MirrorVertexX(UIVertex v, float centerX)
        {
            Vector3 p = v.position;
            p.x = centerX + (centerX - p.x);
            v.position = p;
            return v;
        }

        private static UIVertex MirrorVertexY(UIVertex v, float centerY)
        {
            Vector3 p = v.position;
            p.y = centerY + (centerY - p.y);
            v.position = p;
            return v;
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            raycastTarget = false;
            m_MirrorMode = ZMMirrorMode.None;
            m_EnableRtlMirror = false;
        }
#endif
    }
}
