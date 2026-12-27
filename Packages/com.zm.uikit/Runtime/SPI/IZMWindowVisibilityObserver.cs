using System.Collections.Generic;
using UnityEngine;

namespace ZM.UIKit.SPI
{
    public enum ZMVisibilityReason : byte
    {
        WindowOpen = 0,
        WindowClose = 1,
        SmartHideByFullscreenCover = 2,
        SmartRestoreFromCover = 3
    }

    /// <summary>
    /// Synergy observer allowing ZMUIKit components (typewriters, long-press buttons, scroll inertia)
    /// to automatically suspend/resume when a host window framework (such as ZMUI SmartShowHide)
    /// pseudo-hides a window without calling SetActive(false).
    /// </summary>
    public interface IZMWindowVisibilityObserver
    {
        void OnWindowVisibilityChanged(bool isVisible, ZMVisibilityReason reason);
    }

    /// <summary>
    /// Optional window-root scope component bridging host window visibility events to child ZMUIKit widgets.
    /// Supports dynamic runtime attachment (<c>AddComponent&lt;ZMWindowVisibilityScope&gt;()</c>) by automatically
    /// scanning active descendant observers using a static pre-allocated scratch list (zero GC).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZMWindowVisibilityScope : MonoBehaviour
    {
        private static readonly List<IZMWindowVisibilityObserver> s_CollectScratch =
            new List<IZMWindowVisibilityObserver>(32);
        private static bool s_CollectScratchInUse;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_CollectScratch.Clear();
            s_CollectScratchInUse = false;
        }

        private readonly List<IZMWindowVisibilityObserver> m_Observers = new List<IZMWindowVisibilityObserver>(16);
        private bool m_IsVisible = true;
        private bool m_HasAutoCollected;

        public bool IsWindowVisible => m_IsVisible;
        public int ObserverCount => m_Observers.Count;

        private void Awake()
        {
            if (Application.isPlaying)
            {
                m_HasAutoCollected = true;
                CollectChildObservers(includeInactive: false);
            }
        }

        public void RegisterObserver(IZMWindowVisibilityObserver observer)
        {
            if (observer == null || m_Observers.Contains(observer)) return;
            m_Observers.Add(observer);
        }

        public void UnregisterObserver(IZMWindowVisibilityObserver observer)
        {
            if (observer == null) return;
            int idx = m_Observers.IndexOf(observer);
            if (idx >= 0)
            {
                int last = m_Observers.Count - 1;
                m_Observers[idx] = m_Observers[last];
                m_Observers.RemoveAt(last);
            }
        }

        /// <summary>
        /// Scans descendants for <see cref="IZMWindowVisibilityObserver"/> components using a pre-allocated
        /// static scratch list and ensures they are registered. Useful when a host window dynamically attaches
        /// <see cref="ZMWindowVisibilityScope"/> after child <c>OnEnable</c> hooks have already run.
        /// </summary>
        public void CollectChildObservers(bool includeInactive = true)
        {
            bool acquired = !s_CollectScratchInUse;
            List<IZMWindowVisibilityObserver> scratch = acquired
                ? s_CollectScratch
                : new List<IZMWindowVisibilityObserver>(16);
            if (acquired) s_CollectScratchInUse = true;

            try
            {
                scratch.Clear();
                GetComponentsInChildren(includeInactive, scratch);
                for (int i = 0; i < scratch.Count; i++)
                {
                    RegisterObserver(scratch[i]);
                }
            }
            finally
            {
                scratch.Clear();
                if (acquired) s_CollectScratchInUse = false;
            }
        }

        public void NotifyVisibilityChanged(bool isVisible, ZMVisibilityReason reason)
        {
            if (!m_HasAutoCollected)
            {
                m_HasAutoCollected = true;
                CollectChildObservers(includeInactive: false);
            }

            if (m_IsVisible == isVisible && reason != ZMVisibilityReason.WindowOpen) return;
            m_IsVisible = isVisible;

            for (int i = m_Observers.Count - 1; i >= 0; i--)
            {
                IZMWindowVisibilityObserver observer = m_Observers[i];
                if (observer == null || (observer is Object unityObj && unityObj == null))
                {
                    int last = m_Observers.Count - 1;
                    m_Observers[i] = m_Observers[last];
                    m_Observers.RemoveAt(last);
                    continue;
                }

                if (isVisible && observer is Behaviour behaviour && !behaviour.isActiveAndEnabled)
                {
                    continue;
                }

                observer.OnWindowVisibilityChanged(isVisible, reason);
            }
        }
    }
}
