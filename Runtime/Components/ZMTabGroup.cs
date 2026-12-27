using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// Tab / Radio toggle group coordinator managing a collection of <see cref="ZMToggle"/> instances with:
    /// - Automatic child collection or explicit binding;
    /// - Pre-switch interception hook (<see cref="OnBeforeSwitch"/> receiving <c>(fromIndex, toIndex)</c>);
    /// - Smooth sliding indicator bar (<see cref="Indicator"/>) optionally matching target tab width,
    ///   driven on-demand via <see cref="ZMUITickManager"/> (zero persistent Update()).
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMTabGroup.png")]
#endif
    [DisallowMultipleComponent]
    public class ZMTabGroup : MonoBehaviour, IZMTickable, IZMWindowVisibilityObserver
    {
        [Serializable]
        public sealed class TabChangedEvent : UnityEvent<int> { }

        [SerializeField] private bool m_AutoCollectChildren = true;
        [SerializeField] private List<ZMToggle> m_Toggles = new List<ZMToggle>(4);
        [SerializeField] private bool m_AllowSwitchOff;
        [SerializeField] private int m_DefaultIndex;

        [SerializeField] private RectTransform m_Indicator;
        [SerializeField] private bool m_MatchIndicatorWidth = true;
        [SerializeField] private float m_IndicatorWidthPadding;
        [SerializeField] private float m_IndicatorDuration = 0.22f;

        [SerializeField] private TabChangedEvent m_OnTabChanged = new TabChangedEvent();

        /// <summary>
        /// Pre-switch guard invoked with <c>(fromIndex, toIndex)</c>. Return <c>false</c> to cancel switching.
        /// </summary>
        public Func<int, int, bool> OnBeforeSwitch;

        public TabChangedEvent OnTabChanged => m_OnTabChanged;
        public int SelectedIndex => m_SelectedIndex;
        public IReadOnlyList<ZMToggle> Toggles => m_Toggles;
        public int TickSlotIndex { get; set; } = -1;
        public bool IsIndicatorAnimating => m_IsAnimatingIndicator;

        public bool AllowSwitchOff
        {
            get => m_AllowSwitchOff;
            set => m_AllowSwitchOff = value;
        }

        public bool AutoCollectChildren
        {
            get => m_AutoCollectChildren;
            set => m_AutoCollectChildren = value;
        }

        public int DefaultIndex
        {
            get => m_DefaultIndex;
            set => m_DefaultIndex = value;
        }

        public RectTransform Indicator
        {
            get => m_Indicator;
            set => m_Indicator = value;
        }

        public bool MatchIndicatorWidth
        {
            get => m_MatchIndicatorWidth;
            set => m_MatchIndicatorWidth = value;
        }

        public float IndicatorWidthPadding
        {
            get => m_IndicatorWidthPadding;
            set => m_IndicatorWidthPadding = value;
        }

        public float IndicatorDuration
        {
            get => m_IndicatorDuration;
            set => m_IndicatorDuration = Mathf.Max(0f, value);
        }

        private int m_SelectedIndex = -1;
        private bool m_Initialized;

        // Sliding indicator animation state
        private bool m_IsAnimatingIndicator;
        private float m_AnimElapsed;
        private float m_AnimDuration;
        private float m_StartIndicatorX;
        private float m_TargetIndicatorX;
        private float m_StartIndicatorWidth;
        private float m_TargetIndicatorWidth;
        private ZMWindowVisibilityScope m_VisibilityScope;

        private void Awake()
        {
            InitializeIfNeeded();
        }

        private void OnEnable()
        {
            InitializeIfNeeded();
            if (Application.isPlaying)
            {
                RegisterVisibilityScope();
            }
            if (m_SelectedIndex >= 0 && m_SelectedIndex < m_Toggles.Count)
            {
                SnapOrAnimateIndicator(m_Toggles[m_SelectedIndex], instant: true);
            }
        }

        private void OnDisable()
        {
            UnregisterVisibilityScope();
            StopIndicatorAnimation();
        }

        private void OnTransformParentChanged()
        {
            if (Application.isPlaying && isActiveAndEnabled)
            {
                UnregisterVisibilityScope();
                RegisterVisibilityScope();
            }
        }

        public void OnWindowVisibilityChanged(bool isVisible, ZMVisibilityReason reason)
        {
            if (!isVisible && m_IsAnimatingIndicator)
            {
                if (m_Indicator != null)
                {
                    Vector2 pos = m_Indicator.anchoredPosition;
                    pos.x = m_TargetIndicatorX;
                    m_Indicator.anchoredPosition = pos;
                    if (m_MatchIndicatorWidth)
                    {
                        Vector2 sd = m_Indicator.sizeDelta;
                        sd.x = m_TargetIndicatorWidth;
                        m_Indicator.sizeDelta = sd;
                    }
                }
                StopIndicatorAnimation();
            }
        }

        private void RegisterVisibilityScope()
        {
            m_VisibilityScope = GetComponentInParent<ZMWindowVisibilityScope>();
            m_VisibilityScope?.RegisterObserver(this);
        }

        private void UnregisterVisibilityScope()
        {
            if (m_VisibilityScope != null)
            {
                m_VisibilityScope.UnregisterObserver(this);
                m_VisibilityScope = null;
            }
        }

        private void InitializeIfNeeded()
        {
            if (m_Initialized) return;
            m_Initialized = true;

            if (m_AutoCollectChildren && m_Toggles.Count == 0)
            {
                CollectToggles();
            }
            else
            {
                for (int i = 0; i < m_Toggles.Count; i++)
                {
                    if (m_Toggles[i] != null)
                    {
                        m_Toggles[i].Group = this;
                    }
                }
            }

            if (m_Toggles.Count > 0)
            {
                int initIdx = Mathf.Clamp(m_DefaultIndex, 0, m_Toggles.Count - 1);
                ApplySelectionInternal(initIdx, instant: true, sendCallback: false);
            }
        }

        public void CollectToggles()
        {
            m_Toggles.Clear();
            GetComponentsInChildren(includeInactive: true, m_Toggles);
            for (int i = 0; i < m_Toggles.Count; i++)
            {
                if (m_Toggles[i] != null)
                {
                    m_Toggles[i].Group = this;
                }
            }
        }

        public void RegisterToggle(ZMToggle toggle)
        {
            if (toggle == null) return;
            if (!m_Toggles.Contains(toggle))
            {
                m_Toggles.Add(toggle);
            }
        }

        public void UnregisterToggle(ZMToggle toggle)
        {
            if (toggle == null) return;
            int idx = m_Toggles.IndexOf(toggle);
            if (idx >= 0)
            {
                m_Toggles.RemoveAt(idx);
                if (m_SelectedIndex == idx)
                {
                    m_SelectedIndex = -1;
                }
                else if (m_SelectedIndex > idx)
                {
                    m_SelectedIndex--;
                }
            }
        }

        public bool SelectIndex(int index, bool instant = false)
        {
            InitializeIfNeeded();

            if (index < 0)
            {
                if (!m_AllowSwitchOff) return false;
                if (m_SelectedIndex == -1) return true;
                if (OnBeforeSwitch != null && !OnBeforeSwitch.Invoke(m_SelectedIndex, -1))
                {
                    return false;
                }
                ApplySelectionInternal(-1, instant, sendCallback: true);
                return true;
            }

            if (index >= m_Toggles.Count) return false;

            if (m_SelectedIndex == index)
            {
                if (m_AllowSwitchOff)
                {
                    if (OnBeforeSwitch != null && !OnBeforeSwitch.Invoke(m_SelectedIndex, -1))
                    {
                        return false;
                    }
                    ApplySelectionInternal(-1, instant, sendCallback: true);
                    return true;
                }
                return true;
            }

            if (OnBeforeSwitch != null && !OnBeforeSwitch.Invoke(m_SelectedIndex, index))
            {
                return false;
            }

            ApplySelectionInternal(index, instant, sendCallback: true);
            return true;
        }

        public bool TrySelectToggle(ZMToggle toggle, bool instant = false)
        {
            if (toggle == null) return false;
            InitializeIfNeeded();

            int idx = m_Toggles.IndexOf(toggle);
            if (idx < 0)
            {
                RegisterToggle(toggle);
                idx = m_Toggles.IndexOf(toggle);
            }

            return SelectIndex(idx, instant);
        }

        private void ApplySelectionInternal(int newIndex, bool instant, bool sendCallback)
        {
            int prevIndex = m_SelectedIndex;
            m_SelectedIndex = newIndex;

            for (int i = 0; i < m_Toggles.Count; i++)
            {
                ZMToggle t = m_Toggles[i];
                if (t == null) continue;
                bool shouldBeOn = (i == m_SelectedIndex);
                t.ApplyStateInternal(shouldBeOn, sendCallback);
            }

            if (m_SelectedIndex >= 0 && m_SelectedIndex < m_Toggles.Count)
            {
                SnapOrAnimateIndicator(m_Toggles[m_SelectedIndex], instant);
            }

            if (sendCallback && prevIndex != m_SelectedIndex)
            {
                m_OnTabChanged?.Invoke(m_SelectedIndex);
            }
        }

        private void SnapOrAnimateIndicator(ZMToggle targetToggle, bool instant)
        {
            if (m_Indicator == null || targetToggle == null) return;

            RectTransform targetRt = targetToggle.GetComponent<RectTransform>();
            RectTransform indParent = m_Indicator.parent as RectTransform;
            if (targetRt == null || indParent == null) return;

            Vector3 worldCenter = targetRt.TransformPoint(targetRt.rect.center);
            Vector3 localCenter = indParent.InverseTransformPoint(worldCenter);
            float targetX = localCenter.x;
            float targetW = m_MatchIndicatorWidth
                ? Mathf.Max(8f, targetRt.rect.width + m_IndicatorWidthPadding)
                : m_Indicator.sizeDelta.x;

            if (instant || m_IndicatorDuration <= 0.0001f)
            {
                StopIndicatorAnimation();
                Vector2 pos = m_Indicator.anchoredPosition;
                pos.x = targetX;
                m_Indicator.anchoredPosition = pos;
                if (m_MatchIndicatorWidth)
                {
                    Vector2 sd = m_Indicator.sizeDelta;
                    sd.x = targetW;
                    m_Indicator.sizeDelta = sd;
                }
                return;
            }

            m_StartIndicatorX = m_Indicator.anchoredPosition.x;
            m_TargetIndicatorX = targetX;
            m_StartIndicatorWidth = m_Indicator.sizeDelta.x;
            m_TargetIndicatorWidth = targetW;
            m_AnimElapsed = 0f;
            m_AnimDuration = m_IndicatorDuration;
            m_IsAnimatingIndicator = true;
            ZMUITickManager.Register(this);
        }

        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            if (!m_IsAnimatingIndicator || m_Indicator == null)
            {
                StopIndicatorAnimation();
                return;
            }

            m_AnimElapsed += unscaledDeltaTime;
            float t = m_AnimDuration > 0f ? Mathf.Clamp01(m_AnimElapsed / m_AnimDuration) : 1f;
            float inv = 1f - t;
            float eased = 1f - inv * inv * inv; // OutCubic

            Vector2 pos = m_Indicator.anchoredPosition;
            pos.x = Mathf.LerpUnclamped(m_StartIndicatorX, m_TargetIndicatorX, eased);
            m_Indicator.anchoredPosition = pos;

            if (m_MatchIndicatorWidth)
            {
                Vector2 sd = m_Indicator.sizeDelta;
                sd.x = Mathf.LerpUnclamped(m_StartIndicatorWidth, m_TargetIndicatorWidth, eased);
                m_Indicator.sizeDelta = sd;
            }

            if (t >= 1f)
            {
                StopIndicatorAnimation();
            }
        }

        private void StopIndicatorAnimation()
        {
            m_IsAnimatingIndicator = false;
            ZMUITickManager.Unregister(this);
        }
    }
}
