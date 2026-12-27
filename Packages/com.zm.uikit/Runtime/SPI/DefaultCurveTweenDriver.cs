using System;
using UnityEngine;
using ZM.UIKit.Core;

namespace ZM.UIKit.SPI
{
    /// <summary>
    /// Zero-dependency, 0-GC curve tween driver backed by a struct slot pool and <see cref="ZMUITickManager"/>.
    /// Automatically unregisters from <see cref="ZMUITickManager"/> when no tweens are active.
    /// </summary>
    public sealed class DefaultCurveTweenDriver : IUITweenDriver, IZMTickable, IDisposable
    {
        private enum TweenKind : byte
        {
            None = 0,
            Scale = 1,
            AnchoredPosition = 2,
            Float = 3
        }

        private struct TweenSlot
        {
            public bool Active;
            public uint Version;
            public TweenKind Kind;
            public ZMEaseType Ease;
            public bool IgnoreTimeScale;
            public float Elapsed;
            public float Duration;

            public object TargetObj;
            public Transform TransformTarget;
            public RectTransform RectTarget;

            public Vector3 FromVec3;
            public Vector3 ToVec3;
            public Vector2 FromVec2;
            public Vector2 ToVec2;
            public float FromFloat;
            public float ToFloat;

            public Action<float> OnFloatUpdate;
            public Action OnComplete;
        }

        private TweenSlot[] m_Slots = new TweenSlot[32];
        private int m_ActiveCount;

        public int TickSlotIndex { get; set; } = -1;

        public ZMTweenHandle AnimateScale(
            Transform target,
            Vector3 to,
            float duration,
            ZMEaseType ease = ZMEaseType.OutBack,
            bool ignoreTimeScale = true,
            Action onComplete = null)
        {
            if (target == null) return default;

            KillByTarget(target);

            if (duration <= 0.0001f)
            {
                target.localScale = to;
                onComplete?.Invoke();
                return default;
            }

            int idx = AllocateSlot();
            ref TweenSlot slot = ref m_Slots[idx];
            slot.Kind = TweenKind.Scale;
            slot.Ease = ease;
            slot.IgnoreTimeScale = ignoreTimeScale;
            slot.Elapsed = 0f;
            slot.Duration = duration;
            slot.TargetObj = target;
            slot.TransformTarget = target;
            slot.FromVec3 = target.localScale;
            slot.ToVec3 = to;
            slot.OnComplete = onComplete;

            EnsureTickRegistered();
            return new ZMTweenHandle(idx + 1, slot.Version);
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

            KillByTarget(target);

            if (duration <= 0.0001f)
            {
                target.anchoredPosition = to;
                onComplete?.Invoke();
                return default;
            }

            int idx = AllocateSlot();
            ref TweenSlot slot = ref m_Slots[idx];
            slot.Kind = TweenKind.AnchoredPosition;
            slot.Ease = ease;
            slot.IgnoreTimeScale = ignoreTimeScale;
            slot.Elapsed = 0f;
            slot.Duration = duration;
            slot.TargetObj = target;
            slot.RectTarget = target;
            slot.FromVec2 = target.anchoredPosition;
            slot.ToVec2 = to;
            slot.OnComplete = onComplete;

            EnsureTickRegistered();
            return new ZMTweenHandle(idx + 1, slot.Version);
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
            if (duration <= 0.0001f)
            {
                onUpdate?.Invoke(to);
                onComplete?.Invoke();
                return default;
            }

            int idx = AllocateSlot();
            ref TweenSlot slot = ref m_Slots[idx];
            slot.Kind = TweenKind.Float;
            slot.Ease = ease;
            slot.IgnoreTimeScale = ignoreTimeScale;
            slot.Elapsed = 0f;
            slot.Duration = duration;
            slot.TargetObj = onUpdate;
            slot.FromFloat = from;
            slot.ToFloat = to;
            slot.OnFloatUpdate = onUpdate;
            slot.OnComplete = onComplete;

            EnsureTickRegistered();
            return new ZMTweenHandle(idx + 1, slot.Version);
        }

        public void Kill(ZMTweenHandle handle)
        {
            int idx = handle.Id - 1;
            if (idx < 0 || idx >= m_Slots.Length) return;

            ref TweenSlot slot = ref m_Slots[idx];
            if (!slot.Active || slot.Version != handle.Version) return;

            ReleaseSlot(idx);
        }

        public void KillByTarget(object target)
        {
            if (target == null || m_ActiveCount == 0) return;

            for (int i = 0; i < m_Slots.Length; i++)
            {
                if (m_Slots[i].Active && ReferenceEquals(m_Slots[i].TargetObj, target))
                {
                    ReleaseSlot(i);
                }
            }
        }

        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            if (m_ActiveCount == 0)
            {
                ZMUITickManager.Unregister(this);
                return;
            }

            for (int i = 0; i < m_Slots.Length; i++)
            {
                if (!m_Slots[i].Active) continue;

                ref TweenSlot slot = ref m_Slots[i];
                float dt = slot.IgnoreTimeScale ? unscaledDeltaTime : deltaTime;
                slot.Elapsed += dt;

                float t = Mathf.Clamp01(slot.Elapsed / slot.Duration);
                float eased = EvaluateEase(slot.Ease, t);
                bool completed = t >= 1f;

                switch (slot.Kind)
                {
                    case TweenKind.Scale:
                        if (slot.TransformTarget == null)
                        {
                            ReleaseSlot(i);
                            continue;
                        }
                        slot.TransformTarget.localScale = Vector3.LerpUnclamped(slot.FromVec3, slot.ToVec3, eased);
                        break;

                    case TweenKind.AnchoredPosition:
                        if (slot.RectTarget == null)
                        {
                            ReleaseSlot(i);
                            continue;
                        }
                        slot.RectTarget.anchoredPosition = Vector2.LerpUnclamped(slot.FromVec2, slot.ToVec2, eased);
                        break;

                    case TweenKind.Float:
                        float val = Mathf.LerpUnclamped(slot.FromFloat, slot.ToFloat, eased);
                        slot.OnFloatUpdate?.Invoke(val);
                        break;
                }

                if (completed)
                {
                    Action cb = slot.OnComplete;
                    ReleaseSlot(i);
                    cb?.Invoke();
                }
            }

            if (m_ActiveCount == 0)
            {
                ZMUITickManager.Unregister(this);
            }
        }

        public void Dispose()
        {
            ZMUITickManager.Unregister(this);
            Array.Clear(m_Slots, 0, m_Slots.Length);
            m_ActiveCount = 0;
        }

        private int AllocateSlot()
        {
            for (int i = 0; i < m_Slots.Length; i++)
            {
                if (!m_Slots[i].Active)
                {
                    m_Slots[i].Active = true;
                    m_Slots[i].Version = m_Slots[i].Version == 0 ? 1u : m_Slots[i].Version + 1u;
                    m_ActiveCount++;
                    return i;
                }
            }

            int oldLen = m_Slots.Length;
            Array.Resize(ref m_Slots, oldLen * 2);
            m_Slots[oldLen].Active = true;
            m_Slots[oldLen].Version = 1u;
            m_ActiveCount++;
            return oldLen;
        }

        private void ReleaseSlot(int idx)
        {
            uint nextVer = m_Slots[idx].Version + 1u;
            m_Slots[idx] = default;
            m_Slots[idx].Version = nextVer;
            m_ActiveCount--;

            if (m_ActiveCount <= 0)
            {
                m_ActiveCount = 0;
                ZMUITickManager.Unregister(this);
            }
        }

        private void EnsureTickRegistered()
        {
            if (TickSlotIndex < 0)
            {
                ZMUITickManager.Register(this);
            }
        }

        private static float EvaluateEase(ZMEaseType ease, float t)
        {
            switch (ease)
            {
                case ZMEaseType.OutQuad:
                    return 1f - (1f - t) * (1f - t);

                case ZMEaseType.OutCubic:
                {
                    float f = 1f - t;
                    return 1f - f * f * f;
                }

                case ZMEaseType.OutBack:
                {
                    const float c1 = 1.70158f;
                    const float c3 = c1 + 1f;
                    float f = t - 1f;
                    return 1f + c3 * f * f * f + c1 * f * f;
                }

                case ZMEaseType.InOutQuad:
                    return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) * 0.5f;

                case ZMEaseType.OutElastic:
                {
                    if (t <= 0f) return 0f;
                    if (t >= 1f) return 1f;
                    const float c4 = (2f * Mathf.PI) / 3f;
                    return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
                }

                default:
                    return t;
            }
        }
    }
}
