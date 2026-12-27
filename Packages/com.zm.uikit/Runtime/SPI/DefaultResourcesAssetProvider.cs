using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace ZM.UIKit.SPI
{
    /// <summary>
    /// Zero-configuration default <see cref="IUIAssetProvider"/> backed by Unity <see cref="Resources"/>
    /// with generation-checked handle tracking to prevent double-release bugs.
    /// </summary>
    public sealed class DefaultResourcesAssetProvider : IUIAssetProvider, IDisposable
    {
        private struct HandleSlot
        {
            public UnityEngine.Object Asset;
            public uint Version;
            public bool InUse;
        }

        private HandleSlot[] m_Slots = new HandleSlot[32];
        private readonly Stack<int> m_FreeSlots = new Stack<int>(16);
        private int m_NextSlot = 1; // 0 is reserved for invalid handle

        public UIAssetHandle<T> LoadSync<T>(string key) where T : UnityEngine.Object
        {
            if (string.IsNullOrEmpty(key)) return default;

            T asset = Resources.Load<T>(key);
            if (asset == null) return default;

            int id = AllocateSlot(asset, out uint version);
            return new UIAssetHandle<T>(asset, id, version, this);
        }

        public void LoadAsync<T>(string key, Action<UIAssetHandle<T>> onCompleted, CancellationToken ct = default)
            where T : UnityEngine.Object
        {
            if (ct.IsCancellationRequested) return;

            if (string.IsNullOrEmpty(key))
            {
                onCompleted?.Invoke(default);
                return;
            }

            ResourceRequest request = Resources.LoadAsync<T>(key);
            request.completed += _ =>
            {
                if (ct.IsCancellationRequested) return;

                T asset = request.asset as T;
                if (asset == null)
                {
                    onCompleted?.Invoke(default);
                    return;
                }

                int id = AllocateSlot(asset, out uint version);
                onCompleted?.Invoke(new UIAssetHandle<T>(asset, id, version, this));
            };
        }

        public void Release(in UIAssetHandle handle)
        {
            int id = handle.NativeId;
            if (id <= 0 || id >= m_Slots.Length) return;

            ref HandleSlot slot = ref m_Slots[id];
            if (!slot.InUse || slot.Version != handle.Version) return;

            slot.InUse = false;
            slot.Asset = null;
            slot.Version++;
            m_FreeSlots.Push(id);
        }

        public void Dispose()
        {
            Array.Clear(m_Slots, 0, m_Slots.Length);
            m_FreeSlots.Clear();
            m_NextSlot = 1;
        }

        private int AllocateSlot(UnityEngine.Object asset, out uint version)
        {
            int id;
            if (m_FreeSlots.Count > 0)
            {
                id = m_FreeSlots.Pop();
            }
            else
            {
                id = m_NextSlot++;
                if (id >= m_Slots.Length)
                {
                    Array.Resize(ref m_Slots, m_Slots.Length * 2);
                }
            }

            ref HandleSlot slot = ref m_Slots[id];
            if (slot.Version == 0) slot.Version = 1;
            slot.Asset = asset;
            slot.InUse = true;
            version = slot.Version;
            return id;
        }
    }
}
