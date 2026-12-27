using System.Collections.Generic;
using UnityEngine;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Synergy
{
    /// <summary>
    /// Window-level resource handle scope binding dynamically loaded UI assets (Sprites, Textures, Fonts)
    /// to a host window's lifecycle (such as ZMUI + ZMAsset) to guarantee zero AssetBundle ref-count leaks.
    /// </summary>
    public interface IZMWindowAssetScope
    {
        int TrackedCount { get; }

        /// <summary>Registers a valid <see cref="UIAssetHandle"/> for automatic release with this window.</summary>
        void TrackHandle(in UIAssetHandle handle);

        /// <summary>Removes <paramref name="handle"/> from tracking and releases it idempotently (at most once).</summary>
        void UntrackAndRelease(in UIAssetHandle handle);

        /// <summary>Releases all currently tracked handles immediately and clears the scope.</summary>
        void ReleaseAllHandles();
    }

    /// <summary>
    /// Zero-dependency MonoBehaviour implementation of <see cref="IZMWindowAssetScope"/>.
    /// Attach to a window root (e.g. ZMUI WindowBase root); child <see cref="Components.ZMImage"/>,
    /// <see cref="Components.ZMRawImage"/>, and <see cref="Components.ZMText"/> automatically register
    /// dynamic asset handles and release them cleanly when the window is destroyed or recycled.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZMWindowAssetScope : MonoBehaviour, IZMWindowAssetScope
    {
        private readonly List<UIAssetHandle> m_TrackedHandles = new List<UIAssetHandle>(16);

        public int TrackedCount => m_TrackedHandles.Count;

        public void TrackHandle(in UIAssetHandle handle)
        {
            if (!handle.IsValid) return;

            for (int i = 0; i < m_TrackedHandles.Count; i++)
            {
                if (m_TrackedHandles[i].Equals(handle))
                {
                    return;
                }
            }

            m_TrackedHandles.Add(handle);
        }

        public void UntrackAndRelease(in UIAssetHandle handle)
        {
            if (handle.Owner == null || handle.NativeId == 0) return;

            for (int i = 0; i < m_TrackedHandles.Count; i++)
            {
                if (m_TrackedHandles[i].Equals(handle))
                {
                    int last = m_TrackedHandles.Count - 1;
                    m_TrackedHandles[i] = m_TrackedHandles[last];
                    m_TrackedHandles.RemoveAt(last);
                    handle.Release();
                    return;
                }
            }
        }

        public void ReleaseAllHandles()
        {
            if (m_TrackedHandles.Count == 0) return;

            // Pop from tail so list is empty before external provider callbacks run (prevents double-release)
            while (m_TrackedHandles.Count > 0)
            {
                int last = m_TrackedHandles.Count - 1;
                UIAssetHandle handle = m_TrackedHandles[last];
                m_TrackedHandles.RemoveAt(last);
                handle.Release();
            }
        }

        private void OnDestroy()
        {
            ReleaseAllHandles();
        }
    }
}
