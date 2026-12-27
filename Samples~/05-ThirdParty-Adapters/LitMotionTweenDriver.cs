#if ZM_UIKIT_LITMOTION
using System;
using System.Collections.Generic;
using LitMotion;
using LitMotion.Extensions;
using UnityEngine;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Samples.Adapters
{
    /// <summary>
    /// Zero-allocation LitMotion adapter implementing <see cref="IUITweenDriver"/>.
    /// Automatically compiles when <c>com.annulusgames.lit-motion &gt;= 1.0.0</c> is installed (<c>ZM_UIKIT_LITMOTION</c>).
    /// </summary>
    public sealed class LitMotionTweenDriver : IUITweenDriver, IDisposable
    {
        private readonly Dictionary<int, MotionHandle> m_Handles = new Dictionary<int, MotionHandle>(32);
        private readonly Dictionary<int, object> m_Targets = new Dictionary<int, object>(32);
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
            MotionHandle mh = LMotion.Create(target.localScale, to, duration)
                .WithEase(MapEase(ease))
                .WithScheduler(ignoreTimeScale ? MotionScheduler.UpdateIgnoreTimeScale : MotionScheduler.Update)
                .WithOnComplete(() => { m_Handles.Remove(id); m_Targets.Remove(id); onComplete?.Invoke(); })
                .BindToLocalScale(target);
            m_Handles[id] = mh;
            m_Targets[id] = target;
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
            MotionHandle mh = LMotion.Create(target.anchoredPosition, to, duration)
                .WithEase(MapEase(ease))
                .WithScheduler(ignoreTimeScale ? MotionScheduler.UpdateIgnoreTimeScale : MotionScheduler.Update)
                .WithOnComplete(() => { m_Handles.Remove(id); m_Targets.Remove(id); onComplete?.Invoke(); })
                .BindToAnchoredPosition(target);
            m_Handles[id] = mh;
            m_Targets[id] = target;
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
            MotionHandle mh = LMotion.Create(from, to, duration)
                .WithEase(MapEase(ease))
                .WithScheduler(ignoreTimeScale ? MotionScheduler.UpdateIgnoreTimeScale : MotionScheduler.Update)
                .WithOnComplete(() => { m_Handles.Remove(id); m_Targets.Remove(id); onComplete?.Invoke(); })
                .Bind(v => onUpdate?.Invoke(v));
            m_Handles[id] = mh;
            return new ZMTweenHandle(id, 1U);
        }

        public void Kill(ZMTweenHandle handle)
        {
            if (!handle.IsValid) return;
            if (m_Handles.TryGetValue(handle.Id, out MotionHandle mh))
            {
                m_Handles.Remove(handle.Id);
                m_Targets.Remove(handle.Id);
                if (mh.IsActive()) mh.Cancel();
            }
        }

        public void KillByTarget(object target)
        {
            if (target == null) return;
            var toRemove = new List<int>(4);
            foreach (KeyValuePair<int, object> pair in m_Targets)
            {
                if (ReferenceEquals(pair.Value, target)) toRemove.Add(pair.Key);
            }
            for (int i = 0; i < toRemove.Count; i++)
            {
                Kill(new ZMTweenHandle(toRemove[i], 1U));
            }
        }

        public void Dispose()
        {
            foreach (MotionHandle mh in m_Handles.Values)
            {
                if (mh.IsActive()) mh.Cancel();
            }
            m_Handles.Clear();
            m_Targets.Clear();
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
