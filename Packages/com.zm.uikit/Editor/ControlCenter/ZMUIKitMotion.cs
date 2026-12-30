using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ZM.UIKit.Editor
{
    internal enum ZMUIKitEase
    {
        EaseOutCubic = 0,
        SmoothStep = 1
    }

    /// <summary>
    /// 60fps+ lightweight Editor tween engine for <see cref="ZMUIKitWindow"/> inspired by ZMDebugKit's
    /// <c>ControlCenterAnim</c>. Automatically subscribes to <see cref="EditorApplication.update"/> only
    /// while tweens are running (0% idle CPU when settled), smoothly interrupts and retargets mid-flight
    /// on rapid clicks, and forces <see cref="EditorWindow.Repaint"/> so animations never stall when the mouse is still.
    /// </summary>
    internal sealed class ZMUIKitMotion
    {
        private sealed class TweenEntry
        {
            public string Key;
            public float From;
            public float To;
            public float Current;
            public float Duration;
            public double StartTime;
            public ZMUIKitEase Ease;
            public Action<float> OnUpdate;
            public Action OnComplete;
        }

        private readonly Dictionary<string, TweenEntry> m_Entries = new Dictionary<string, TweenEntry>(16);
        private readonly List<string> m_FinishedKeys = new List<string>(8);
        private readonly List<TweenEntry> m_ScratchList = new List<TweenEntry>(16);
        private EditorWindow m_HostWindow;
        private bool m_Subscribed;

        public int ActiveCount => m_Entries.Count;

        public void BindHost(EditorWindow hostWindow)
        {
            m_HostWindow = hostWindow;
        }

        /// <summary>
        /// Starts or cleanly retargets a named float tween from its current value (or <paramref name="initialFrom"/>
        /// if not currently running) to <paramref name="to"/>.
        /// </summary>
        public void TweenTo(
            string key,
            float initialFrom,
            float to,
            float duration,
            ZMUIKitEase ease,
            Action<float> onUpdate,
            Action onComplete = null)
        {
            if (string.IsNullOrEmpty(key)) return;

            float startVal = initialFrom;
            if (m_Entries.TryGetValue(key, out TweenEntry existing))
            {
                startVal = existing.Current;
            }

            if (duration <= 0.001f || Mathf.Approximately(startVal, to))
            {
                m_Entries.Remove(key);
                onUpdate?.Invoke(to);
                onComplete?.Invoke();
                UpdateSubscription();
                return;
            }

            var entry = new TweenEntry
            {
                Key = key,
                From = startVal,
                To = to,
                Current = startVal,
                Duration = duration,
                StartTime = EditorApplication.timeSinceStartup,
                Ease = ease,
                OnUpdate = onUpdate,
                OnComplete = onComplete
            };
            m_Entries[key] = entry;
            onUpdate?.Invoke(startVal);

            EnsureSubscribed();
            RequestHostRepaint();
        }

        /// <summary>
        /// Always restarts a 0 -> 1 animation from scratch (e.g. page transition or toast slide-in).
        /// </summary>
        public void Restart(
            string key,
            float duration,
            ZMUIKitEase ease,
            Action<float> onUpdate,
            Action onComplete = null)
        {
            if (string.IsNullOrEmpty(key)) return;

            if (duration <= 0.001f)
            {
                m_Entries.Remove(key);
                onUpdate?.Invoke(1f);
                onComplete?.Invoke();
                UpdateSubscription();
                return;
            }

            var entry = new TweenEntry
            {
                Key = key,
                From = 0f,
                To = 1f,
                Current = 0f,
                Duration = duration,
                StartTime = EditorApplication.timeSinceStartup,
                Ease = ease,
                OnUpdate = onUpdate,
                OnComplete = onComplete
            };
            m_Entries[key] = entry;
            onUpdate?.Invoke(0f);

            EnsureSubscribed();
            RequestHostRepaint();
        }

        public void Cancel(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            m_Entries.Remove(key);
            UpdateSubscription();
        }

        public void Clear()
        {
            m_Entries.Clear();
            m_FinishedKeys.Clear();
            m_ScratchList.Clear();
            Unsubscribe();
        }

        /// <summary>
        /// Immediately snaps all active tweens to their final target values (useful for deterministic teardown/tests).
        /// </summary>
        public void CompleteAllImmediate()
        {
            if (m_Entries.Count == 0) return;
            m_ScratchList.Clear();
            foreach (TweenEntry e in m_Entries.Values)
            {
                m_ScratchList.Add(e);
            }
            m_Entries.Clear();
            Unsubscribe();

            for (int i = 0; i < m_ScratchList.Count; i++)
            {
                TweenEntry e = m_ScratchList[i];
                e.Current = e.To;
                e.OnUpdate?.Invoke(e.To);
                e.OnComplete?.Invoke();
            }
            m_ScratchList.Clear();
        }

        private void OnEditorUpdate()
        {
            if (m_HostWindow == null || m_Entries.Count == 0)
            {
                Clear();
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            m_ScratchList.Clear();
            m_FinishedKeys.Clear();

            foreach (TweenEntry e in m_Entries.Values)
            {
                m_ScratchList.Add(e);
            }

            for (int i = 0; i < m_ScratchList.Count; i++)
            {
                TweenEntry e = m_ScratchList[i];
                float rawT = Mathf.Clamp01((float)((now - e.StartTime) / e.Duration));
                float eased = EvaluateEase(rawT, e.Ease);
                e.Current = Mathf.LerpUnclamped(e.From, e.To, eased);

                if (rawT >= 1f)
                {
                    e.Current = e.To;
                    m_FinishedKeys.Add(e.Key);
                }

                e.OnUpdate?.Invoke(e.Current);
            }

            for (int i = 0; i < m_FinishedKeys.Count; i++)
            {
                string key = m_FinishedKeys[i];
                if (m_Entries.TryGetValue(key, out TweenEntry finished))
                {
                    m_Entries.Remove(key);
                    finished.OnComplete?.Invoke();
                }
            }

            RequestHostRepaint();
            UpdateSubscription();
        }

        private static float EvaluateEase(float t, ZMUIKitEase ease)
        {
            switch (ease)
            {
                case ZMUIKitEase.SmoothStep:
                    return t * t * (3f - 2f * t);
                default: // EaseOutCubic
                    float inv = 1f - t;
                    return 1f - inv * inv * inv;
            }
        }

        private void EnsureSubscribed()
        {
            if (m_Subscribed) return;
            m_Subscribed = true;
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;
        }

        private void UpdateSubscription()
        {
            if (m_Entries.Count == 0)
            {
                Unsubscribe();
            }
        }

        private void Unsubscribe()
        {
            if (!m_Subscribed) return;
            m_Subscribed = false;
            EditorApplication.update -= OnEditorUpdate;
        }

        private void RequestHostRepaint()
        {
            if (m_HostWindow != null)
            {
                m_HostWindow.Repaint();
            }
        }
    }
}
