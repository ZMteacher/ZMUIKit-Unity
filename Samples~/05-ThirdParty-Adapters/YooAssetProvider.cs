#if ZM_UIKIT_YOOASSET
using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using YooAsset;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Samples.Adapters
{
    /// <summary>
    /// YooAsset adapter implementing <see cref="IUIAssetProvider"/> with generation-checked slot tracking.
    /// Define <c>ZM_UIKIT_YOOASSET</c> after installing YooAsset.
    /// </summary>
    public sealed class YooAssetProvider : IUIAssetProvider, IDisposable
    {
        private struct Slot
        {
            public AssetHandle Handle;
            public uint Version;
            public bool InUse;
        }

        private readonly string m_PackageName;
        private readonly List<Slot> m_Slots = new List<Slot>(64) { default };
        private readonly Stack<int> m_Free = new Stack<int>(32);

        public YooAssetProvider(string packageName = "DefaultPackage")
        {
            m_PackageName = packageName;
        }

        private ResourcePackage ResolvePackage()
        {
            return string.IsNullOrEmpty(m_PackageName)
                ? YooAssets.GetPackage("DefaultPackage")
                : YooAssets.GetPackage(m_PackageName);
        }

        public UIAssetHandle<T> LoadSync<T>(string key) where T : UnityEngine.Object
        {
            if (string.IsNullOrEmpty(key)) return default;
            ResourcePackage pkg = ResolvePackage();
            if (pkg == null) return default;

            AssetHandle yooHandle = pkg.LoadAssetSync<T>(key);
            T asset = yooHandle != null ? yooHandle.AssetObject as T : null;
            if (asset == null)
            {
                yooHandle?.Release();
                return default;
            }

            int id = AllocSlot(yooHandle, out uint ver);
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

            ResourcePackage pkg = ResolvePackage();
            if (pkg == null)
            {
                onCompleted(default);
                return;
            }

            AssetHandle yooHandle = pkg.LoadAssetAsync<T>(key);
            yooHandle.Completed += completed =>
            {
                T asset = completed.AssetObject as T;
                if (ct.IsCancellationRequested || completed.Status != EOperationStatus.Succeed || asset == null)
                {
                    completed.Release();
                    if (!ct.IsCancellationRequested) onCompleted(default);
                    return;
                }

                int id = AllocSlot(completed, out uint ver);
                onCompleted(new UIAssetHandle<T>(asset, id, ver, this));
            };
        }

        public void Release(in UIAssetHandle handle)
        {
            int id = handle.NativeId;
            if (id <= 0 || id >= m_Slots.Count) return;

            Slot slot = m_Slots[id];
            if (!slot.InUse || slot.Version != handle.Version) return;

            slot.Handle?.Release();
            slot.Handle = null;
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
                if (s.InUse)
                {
                    s.Handle?.Release();
                    s.Handle = null;
                    s.InUse = false;
                    s.Version++;
                    m_Slots[i] = s;
                }
            }
            m_Free.Clear();
        }

        private int AllocSlot(AssetHandle handle, out uint ver)
        {
            if (m_Free.Count > 0)
            {
                int id = m_Free.Pop();
                Slot s = m_Slots[id];
                s.Handle = handle;
                s.InUse = true;
                if (s.Version == 0U) s.Version = 1U;
                m_Slots[id] = s;
                ver = s.Version;
                return id;
            }

            int newId = m_Slots.Count;
            ver = 1U;
            m_Slots.Add(new Slot { Handle = handle, Version = ver, InUse = true });
            return newId;
        }
    }
}
#endif
