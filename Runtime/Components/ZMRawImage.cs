using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;
using ZM.UIKit.Synergy;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// High-performance RawImage inheriting <see cref="RawImage"/> with single-pass SDF rounded corners/circle,
    /// inner outline, continuous grayscale (zero Stencil Mask overhead), and async texture handle lifecycle management.
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMRawImage.png")]
#endif
    [DisallowMultipleComponent]
    public class ZMRawImage : RawImage
    {
        [SerializeField] private ZMShapeMode m_ShapeMode = ZMShapeMode.None;
        [Tooltip("四角圆角半径（像素）：X=左上，Y=右上，Z=右下，W=左下。")]
        [SerializeField] private Vector4 m_CornerRadii;
        [SerializeField] private float m_OutlineWidth;
        [SerializeField] private Color32 m_OutlineColor = new Color32(255, 255, 255, 255);
        [SerializeField] private float m_EdgeSoftness = 1f;
        [Range(0f, 1f)]
        [SerializeField] private float m_GrayscaleWeight;

        private ZMMaterialKey m_PooledMatKey;
        private Material m_PooledSdfMaterial;
        private UIAssetHandle<Texture> m_TextureHandle;
        private IZMWindowAssetScope m_TextureAssetScope;
        private int m_AsyncLoadVersion;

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
        }

        protected override void OnDisable()
        {
            ReleaseSharedSdfMaterial();
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            m_AsyncLoadVersion++;
            ReleaseTextureHandle();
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

        public void SetTextureAsync(string assetKey, bool setNativeSize = false, CancellationToken ct = default)
        {
            int version = ++m_AsyncLoadVersion;
            if (string.IsNullOrEmpty(assetKey))
            {
                ReleaseTextureHandle();
                texture = null;
                return;
            }

            ZMUIKitServices.AssetProvider.LoadAsync<Texture>(assetKey, handle =>
            {
                if (this == null || version != m_AsyncLoadVersion)
                {
                    handle.Release();
                    return;
                }

                ReleaseTextureHandle();
                m_TextureHandle = handle;
                m_TextureAssetScope = GetComponentInParent<IZMWindowAssetScope>();
                if (m_TextureAssetScope != null && handle.IsValid)
                {
                    UIAssetHandle untyped = handle.ToUntyped();
                    m_TextureAssetScope.TrackHandle(in untyped);
                }
                texture = handle.Asset;
                if (setNativeSize && handle.Asset != null)
                {
                    SetNativeSize();
                }
            }, ct);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            base.OnPopulateMesh(vh);
            if (!UsesSdfShader) return;

            using (ZMVertexPool.RentScope(out List<UIVertex> verts, vh.currentVertCount))
            {
                vh.GetUIVertexStream(verts);
                if (verts.Count == 0) return;

                Rect rect = GetPixelAdjustedRect();
                ZMVertexChannelPacker.WriteSdfChannels(
                    verts,
                    in rect,
                    m_CornerRadii,
                    m_OutlineWidth,
                    m_OutlineColor,
                    m_EdgeSoftness,
                    m_GrayscaleWeight,
                    (byte)m_ShapeMode);

                vh.Clear();
                vh.AddUIVertexTriangleStream(verts);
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

        private void ReleaseTextureHandle()
        {
            if (m_TextureHandle.IsValid)
            {
                if (m_TextureAssetScope != null)
                {
                    UIAssetHandle untyped = m_TextureHandle.ToUntyped();
                    m_TextureAssetScope.UntrackAndRelease(in untyped);
                }
                else
                {
                    m_TextureHandle.Release();
                }
                m_TextureHandle = default;
                m_TextureAssetScope = null;
            }
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            raycastTarget = false;
        }
#endif
    }
}
