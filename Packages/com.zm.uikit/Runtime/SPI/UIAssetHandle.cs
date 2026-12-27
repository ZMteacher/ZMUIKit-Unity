using System;

namespace ZM.UIKit.SPI
{
    /// <summary>
    /// Lightweight immutable value-type handle for typed UI assets (zero boxing GC).
    /// Owners must call <see cref="Release"/> on destroy or asset swap to return reference counts.
    /// </summary>
    public readonly struct UIAssetHandle<T> : IEquatable<UIAssetHandle<T>> where T : UnityEngine.Object
    {
        public readonly T Asset;
        public readonly int NativeId;
        public readonly uint Version;
        private readonly IUIAssetProvider m_Owner;

        public bool IsValid => Asset != null && m_Owner != null && NativeId != 0;

        public UIAssetHandle(T asset, int nativeId, uint version, IUIAssetProvider owner)
        {
            Asset = asset;
            NativeId = nativeId;
            Version = version;
            m_Owner = owner;
        }

        public UIAssetHandle ToUntyped()
        {
            return new UIAssetHandle(Asset, NativeId, Version, m_Owner);
        }

        public void Release()
        {
            if (m_Owner != null && NativeId != 0)
            {
                m_Owner.Release(ToUntyped());
            }
        }

        public bool Equals(UIAssetHandle<T> other)
        {
            return NativeId == other.NativeId
                && Version == other.Version
                && ReferenceEquals(m_Owner, other.m_Owner);
        }

        public override bool Equals(object obj) => obj is UIAssetHandle<T> other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(NativeId, Version);
    }

    /// <summary>
    /// Non-generic erased handle suitable for uniform tracking lists and window asset scopes.
    /// </summary>
    public readonly struct UIAssetHandle : IEquatable<UIAssetHandle>
    {
        public readonly UnityEngine.Object Asset;
        public readonly int NativeId;
        public readonly uint Version;
        public readonly IUIAssetProvider Owner;

        public bool IsValid => Asset != null && Owner != null && NativeId != 0;

        public UIAssetHandle(UnityEngine.Object asset, int nativeId, uint version, IUIAssetProvider owner)
        {
            Asset = asset;
            NativeId = nativeId;
            Version = version;
            Owner = owner;
        }

        public void Release()
        {
            if (Owner != null && NativeId != 0)
            {
                Owner.Release(this);
            }
        }

        public bool Equals(UIAssetHandle other)
        {
            return NativeId == other.NativeId
                && Version == other.Version
                && ReferenceEquals(Owner, other.Owner);
        }

        public override bool Equals(object obj) => obj is UIAssetHandle other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(NativeId, Version);
    }
}
