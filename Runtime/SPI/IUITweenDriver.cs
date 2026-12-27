using System;
using UnityEngine;

namespace ZM.UIKit.SPI
{
    public enum ZMEaseType : byte
    {
        Linear = 0,
        OutQuad = 1,
        OutCubic = 2,
        OutBack = 3,
        InOutQuad = 4,
        OutElastic = 5
    }

    public readonly struct ZMTweenHandle : IEquatable<ZMTweenHandle>
    {
        public readonly int Id;
        public readonly uint Version;
        public bool IsValid => Id != 0;

        public ZMTweenHandle(int id, uint version)
        {
            Id = id;
            Version = version;
        }

        public bool Equals(ZMTweenHandle other) => Id == other.Id && Version == other.Version;
        public override bool Equals(object obj) => obj is ZMTweenHandle other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Id, Version);
    }

    /// <summary>
    /// Pluggable lightweight tween driver SPI (default zero-dependency curve driver; adapters for DOTween/LitMotion/PrimeTween).
    /// </summary>
    public interface IUITweenDriver
    {
        ZMTweenHandle AnimateScale(
            Transform target,
            Vector3 to,
            float duration,
            ZMEaseType ease = ZMEaseType.OutBack,
            bool ignoreTimeScale = true,
            Action onComplete = null);

        ZMTweenHandle AnimateAnchoredPosition(
            RectTransform target,
            Vector2 to,
            float duration,
            ZMEaseType ease = ZMEaseType.OutCubic,
            bool ignoreTimeScale = true,
            Action onComplete = null);

        ZMTweenHandle AnimateFloat(
            float from,
            float to,
            float duration,
            ZMEaseType ease,
            Action<float> onUpdate,
            bool ignoreTimeScale = true,
            Action onComplete = null);

        void Kill(ZMTweenHandle handle);
        void KillByTarget(object target);
    }
}
