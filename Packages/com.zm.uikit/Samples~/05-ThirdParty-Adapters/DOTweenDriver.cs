#if ZM_UIKIT_DOTWEEN
using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Samples.Adapters
{
    /// <summary>
    /// DOTween adapter implementing <see cref="IUITweenDriver"/>.
    /// Define <c>ZM_UIKIT_DOTWEEN</c> in PlayerSettings Scripting Define Symbols after importing DOTween.
    /// </summary>
    public sealed class DOTweenDriver : IUITweenDriver, IDisposable
    {
        private readonly Dictionary<int, Tween> m_Active = new Dictionary<int, Tween>(32);
        private int m_NextId = 1;

        public ZMTweenHandle AnimateScale(
            Transform target,
            Vector3 to,
            float duration,
            ZMEaseType ease = ZMEaseType.OutBack,
            bool ignoreTimeScale = true,
            Action onComplete = null)
        {
            if (target == null) return default;
            int id = m_NextId++;
            Tween tween = target.DOScale(to, duration)
                .SetEase(MapEase(ease))
                .SetUpdate(ignoreTimeScale)
                .OnKill(() => m_Active.Remove(id))
                .OnComplete(() => onComplete?.Invoke());
            m_Active[id] = tween;
            return new ZMTweenHandle(id, 1U);
        }

        public ZMTweenHandle AnimateAnchoredPosition(
            RectTransform target,
            Vector2 to,
            float duration,
            ZMEaseType ease = ZMEaseType.OutCubic,
            bool ignoreTimeScale = true,
            Action onComplete = null)
        {
            if (target == null) return default;
            int id = m_NextId++;
            Tween tween = target.DOAnchorPos(to, duration)
                .SetEase(MapEase(ease))
                .SetUpdate(ignoreTimeScale)
                .OnKill(() => m_Active.Remove(id))
                .OnComplete(() => onComplete?.Invoke());
            m_Active[id] = tween;
            return new ZMTweenHandle(id, 1U);
        }

        public ZMTweenHandle AnimateFloat(
            float from,
            float to,
            float duration,
            ZMEaseType ease,
            Action<float> onUpdate,
            bool ignoreTimeScale = true,
            Action onComplete = null)
        {
            int id = m_NextId++;
            float current = from;
            Tween tween = DOTween.To(() => current, v => { current = v; onUpdate?.Invoke(v); }, to, duration)
                .SetEase(MapEase(ease))
                .SetUpdate(ignoreTimeScale)
                .OnKill(() => m_Active.Remove(id))
                .OnComplete(() => onComplete?.Invoke());
            m_Active[id] = tween;
            return new ZMTweenHandle(id, 1U);
        }

        public void Kill(ZMTweenHandle handle)
        {
            if (!handle.IsValid) return;
            if (m_Active.TryGetValue(handle.Id, out Tween tween))
            {
                m_Active.Remove(handle.Id);
                tween?.Kill();
            }
        }

        public void KillByTarget(object target)
        {
            if (target != null)
            {
                DOTween.Kill(target);
            }
        }

        public void Dispose()
        {
            foreach (Tween t in m_Active.Values)
            {
                t?.Kill();
            }
            m_Active.Clear();
        }

        private static Ease MapEase(ZMEaseType ease)
        {
            switch (ease)
            {
                case ZMEaseType.Linear: return Ease.Linear;
                case ZMEaseType.OutQuad: return Ease.OutQuad;
                case ZMEaseType.OutCubic: return Ease.OutCubic;
                case ZMEaseType.OutBack: return Ease.OutBack;
                case ZMEaseType.InOutQuad: return Ease.InOutQuad;
                case ZMEaseType.OutElastic: return Ease.OutElastic;
                default: return Ease.OutQuad;
            }
        }
    }
}
#endif
