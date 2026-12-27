#if ZM_UIKIT_ADDRESSABLES
using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Samples.Adapters
{
    /// <summary>
    /// Unity Addressables adapter implementing <see cref="IUIAssetProvider"/> with O(1) generation-checked slot handles.
    /// Define <c>ZM_UIKIT_ADDRESSABLES</c> after installing <c>com.unity.addressables</c>.
    /// </summary>
    public sealed class AddressablesAssetProvider : IUIAssetProvider, IDisposable
    {
        private struct Slot
        {
            public AsyncOperationHandle OpHandle;
            public uint Version;
            public bool InUse;
        }

        private readonly List<Slot> m_Slots = new List<Slot>(64) { default };
        private readonly Stack<int> m_Free = new Stack<int>(32);

        public UIAssetHandle<T> LoadSync<T>(string key) where T : UnityEngine.Object
        {
            if (string.IsNullOrEmpty(key)) return default;

            AsyncOperationHandle<T> op = Addressables.LoadAssetAsync<T>(key);
            T asset = op.WaitForCompletion();
            if (asset == null)
            {
                if (op.IsValid()) Addressables.Release(op);
                return default;
            }

            int id = AllocSlot(op, out uint ver);
            return new UIAssetHandle<T>(asset, id, ver, this);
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

            AsyncOperationHandle<T> op = Addressables.LoadAssetAsync<T>(key);
            op.Completed += completedOp =>
            {
                if (ct.IsCancellationRequested || completedOp.Status != AsyncOperationStatus.Succeeded || completedOp.Result == null)
                {
                    if (completedOp.IsValid()) Addressables.Release(completedOp);
                    if (!ct.IsCancellationRequested) onCompleted(default);
                    return;
                }

                int id = AllocSlot(completedOp, out uint ver);
                onCompleted(new UIAssetHandle<T>(completedOp.Result, id, ver, this));
            };
        }

        public void Release(in UIAssetHandle handle)
        {
            int id = handle.NativeId;
            if (id <= 0 || id >= m_Slots.Count) return;

            Slot slot = m_Slots[id];
            if (!slot.InUse || slot.Version != handle.Version) return;

            if (slot.OpHandle.IsValid())
            {
                Addressables.Release(slot.OpHandle);
            }

            slot.OpHandle = default;
            slot.InUse = false;
            slot.Version++;
            m_Slots[id] = slot;
            m_Free.Push(id);
        }

        public void Dispose()
        {
            for (int i = 1; i < m_Slots.Count; i++)
            {
                Slot s = m_Slots[i];
                if (s.InUse && s.OpHandle.IsValid())
                {
                    Addressables.Release(s.OpHandle);
                }
                s.OpHandle = default;
                s.InUse = false;
                s.Version++;
                m_Slots[i] = s;
            }
            m_Free.Clear();
        }

        private int AllocSlot(AsyncOperationHandle op, out uint ver)
        {
            if (m_Free.Count > 0)
            {
                int id = m_Free.Pop();
                Slot s = m_Slots[id];
                s.OpHandle = op;
                s.InUse = true;
                if (s.Version == 0U) s.Version = 1U;
                m_Slots[id] = s;
                ver = s.Version;
                return id;
            }

            int newId = m_Slots.Count;
            ver = 1U;
            m_Slots.Add(new Slot { OpHandle = op, Version = ver, InUse = true });
            return newId;
        }
    }
}
#endif
