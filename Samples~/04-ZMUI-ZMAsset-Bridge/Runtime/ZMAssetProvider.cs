using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Samples.EcosystemBridge
{
    /// <summary>
    /// Reference <see cref="IUIAssetProvider"/> adapter for ZMAsset (hot-update AssetBundle framework).
    /// Uses a generation-versioned slot table so <see cref="Release"/> is O(1) and strictly idempotent
    /// (protects AssetBundle reference counts against accidental double-release).
    /// </summary>
    public sealed class ZMAssetProvider : IUIAssetProvider, IDisposable
    {
        private struct HandleSlot
        {
            public string AssetKey;
            public uint Version;
            public bool InUse;
        }

        private readonly List<HandleSlot> m_Slots = new List<HandleSlot>(64) { default }; // slot 0 reserved (invalid)
        private readonly Stack<int> m_FreeSlots = new Stack<int>(32);

        public UIAssetHandle<T> LoadSync<T>(string key) where T : UnityEngine.Object
        {
            if (string.IsNullOrEmpty(key)) return default;

            T asset = null;
#if ZM_UIKIT_HAS_ZMASSET
            // Wire to your project's ZMAsset synchronous API:
            // asset = ZM.AssetFrameWork.ZMAssetsFrame.LoadAsset<T>(key);
#endif
            if (asset == null)
            {
                asset = Resources.Load<T>(key);
            }

            if (asset == null) return default;
            int id = AllocateSlot(key, out uint version);
            return new UIAssetHandle<T>(asset, id, version, this);
        }

        public void LoadAsync<T>(string key, Action<UIAssetHandle<T>> onCompleted, CancellationToken ct = default)
            where T : UnityEngine.Object
        {
            if (onCompleted == null || ct.IsCancellationRequested) return;
            if (string.IsNullOrEmpty(key))
            {
                onCompleted(default);
                return;
            }

#if ZM_UIKIT_HAS_ZMASSET
            // Wire to your project's ZMAsset asynchronous API:
            // ZM.AssetFrameWork.ZMAssetsFrame.LoadAssetAsync<T>(key, asset =>
            // {
            //     if (ct.IsCancellationRequested || asset == null)
            //     {
            //         if (asset != null) ZM.AssetFrameWork.ZMAssetsFrame.Release(key);
            //         return;
            //     }
            //     int id = AllocateSlot(key, out uint version);
            //     onCompleted(new UIAssetHandle<T>(asset, id, version, this));
            // });
            // return;
#endif
            onCompleted(LoadSync<T>(key));
        }

        public void Release(in UIAssetHandle handle)
        {
            int id = handle.NativeId;
            if (id <= 0 || id >= m_Slots.Count) return;

            HandleSlot slot = m_Slots[id];
            if (!slot.InUse || slot.Version != handle.Version) return;

            string key = slot.AssetKey;
            slot.AssetKey = null;
            slot.InUse = false;
            slot.Version++;
            m_Slots[id] = slot;
            m_FreeSlots.Push(id);

#if ZM_UIKIT_HAS_ZMASSET
            // Wire to your project's ZMAsset release API:
            // ZM.AssetFrameWork.ZMAssetsFrame.Release(key);
#endif
            _ = key;
        }

        public void Dispose()
        {
            for (int i = 1; i < m_Slots.Count; i++)
            {
                HandleSlot slot = m_Slots[i];
                if (slot.InUse)
                {
#if ZM_UIKIT_HAS_ZMASSET
                    // ZM.AssetFrameWork.ZMAssetsFrame.Release(slot.AssetKey);
#endif
                    slot.AssetKey = null;
                    slot.InUse = false;
                    slot.Version++;
                    m_Slots[i] = slot;
                }
            }
            m_FreeSlots.Clear();
        }

        private int AllocateSlot(string key, out uint version)
        {
            if (m_FreeSlots.Count > 0)
            {
                int idx = m_FreeSlots.Pop();
                HandleSlot s = m_Slots[idx];
                s.AssetKey = key;
                s.InUse = true;
                if (s.Version == 0U) s.Version = 1U;
                m_Slots[idx] = s;
                version = s.Version;
                return idx;
            }

            int newIdx = m_Slots.Count;
            version = 1U;
            m_Slots.Add(new HandleSlot
            {
                AssetKey = key,
                Version = version,
                InUse = true
            });
            return newIdx;
        }
    }
}
