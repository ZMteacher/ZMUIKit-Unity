using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using ZM.UIKit.Core;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// Listener notified by <see cref="ZMScreenSafeAreaMonitor"/> whenever screen dimensions,
    /// orientation, or <see cref="Screen.safeArea"/> change (including 180° same-size landscape flips).
    /// </summary>
    public interface IZMSafeAreaChangeListener
    {
        void OnScreenSafeAreaChanged();
    }

    /// <summary>
    /// Single-point shared lightweight screen/safe-area monitor driven on-demand by <see cref="ZMUITickManager"/>.
    /// Active ONLY while at least one <see cref="ZMSafeArea"/> or <see cref="ZMGuideMask"/> is enabled;
    /// automatically unregisters to guarantee 0 Update / 0 CPU overhead when idle.
    /// Solves Unity's 180° landscape flip blind spot (<c>LandscapeLeft &lt;-&gt; LandscapeRight</c>) where
    /// <c>Screen.width/height</c> stay unchanged and <c>OnRectTransformDimensionsChange()</c> is not fired.
    /// </summary>
    public sealed class ZMScreenSafeAreaMonitor : IZMTickable
    {
        private static readonly ZMScreenSafeAreaMonitor s_Instance = new ZMScreenSafeAreaMonitor();
        private static readonly List<IZMSafeAreaChangeListener> s_Listeners = new List<IZMSafeAreaChangeListener>(16);

        private static bool s_UseTestMetrics;
        private static Rect s_TestSafeArea;
        private static int s_TestScreenWidth;
        private static int s_TestScreenHeight;
        private static ScreenOrientation s_TestOrientation;

        private Rect m_LastSafeArea = new Rect(-1f, -1f, -1f, -1f);
        private int m_LastScreenWidth = -1;
        private int m_LastScreenHeight = -1;
        private ScreenOrientation m_LastOrientation = ScreenOrientation.AutoRotation;
        private bool m_HasSnapshot;
        private bool m_IsNotifying;
        private bool m_NeedsCompact;

        public int TickSlotIndex { get; set; } = -1;

        public static int ActiveListenerCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < s_Listeners.Count; i++)
                {
                    if (IsListenerAlive(s_Listeners[i])) count++;
                }
                return count;
            }
        }

        public static bool IsMonitoring => s_Instance.TickSlotIndex >= 0;

        public static Rect CurrentSafeArea => s_UseTestMetrics ? s_TestSafeArea : Screen.safeArea;
        public static int CurrentScreenWidth => s_UseTestMetrics ? s_TestScreenWidth : Screen.width;
        public static int CurrentScreenHeight => s_UseTestMetrics ? s_TestScreenHeight : Screen.height;
        public static ScreenOrientation CurrentOrientation => s_UseTestMetrics ? s_TestOrientation : Screen.orientation;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatics()
        {
            ZMUITickManager.Unregister(s_Instance);
            s_Listeners.Clear();
            s_Instance.TickSlotIndex = -1;
            s_Instance.m_HasSnapshot = false;
            s_Instance.m_IsNotifying = false;
            s_Instance.m_NeedsCompact = false;
            ClearTestScreenMetrics();
        }

        /// <summary>
        /// Deterministic 0-GC override for automated EditMode/PlayMode notch &amp; 180° rotation tests.
        /// </summary>
        public static void SetTestScreenMetrics(Rect safeArea, int screenWidth, int screenHeight, ScreenOrientation orientation)
        {
            s_UseTestMetrics = true;
            s_TestSafeArea = safeArea;
            s_TestScreenWidth = screenWidth;
            s_TestScreenHeight = screenHeight;
            s_TestOrientation = orientation;
        }

        public static void ClearTestScreenMetrics()
        {
            s_UseTestMetrics = false;
            s_TestSafeArea = default;
            s_TestScreenWidth = 0;
            s_TestScreenHeight = 0;
            s_TestOrientation = ScreenOrientation.AutoRotation;
        }

        public static void Subscribe(IZMSafeAreaChangeListener listener)
        {
            if (listener == null) return;

            for (int i = 0; i < s_Listeners.Count; i++)
            {
                if (ReferenceEquals(s_Listeners[i], listener))
                {
                    EnsureRegistered();
                    return;
                }
            }

            s_Listeners.Add(listener);
            if (!s_Instance.m_HasSnapshot)
            {
                s_Instance.CaptureSnapshot();
            }
            EnsureRegistered();
        }

        public static void Unsubscribe(IZMSafeAreaChangeListener listener)
        {
            if (listener == null) return;

            for (int i = 0; i < s_Listeners.Count; i++)
            {
                if (ReferenceEquals(s_Listeners[i], listener))
                {
                    if (s_Instance.m_IsNotifying)
                    {
                        s_Listeners[i] = null;
                        s_Instance.m_NeedsCompact = true;
                    }
                    else
                    {
                        int last = s_Listeners.Count - 1;
                        s_Listeners[i] = s_Listeners[last];
                        s_Listeners.RemoveAt(last);
                    }
                    break;
                }
            }

            if (!s_Instance.m_IsNotifying && s_Listeners.Count == 0)
            {
                ZMUITickManager.Unregister(s_Instance);
                s_Instance.m_HasSnapshot = false;
            }
        }

        /// <summary>
        /// Forces an immediate check and broadcasts if screen metrics/safeArea changed.
        /// </summary>
        public static void CheckNow()
        {
            s_Instance.OnZMTick(0f, 0f);
        }

        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            CompactDeadListenersIfIdle();

            if (s_Listeners.Count == 0)
            {
                ZMUITickManager.Unregister(this);
                m_HasSnapshot = false;
                return;
            }

            int w = CurrentScreenWidth;
            int h = CurrentScreenHeight;
            if (w <= 0 || h <= 0) return;

            Rect safe = CurrentSafeArea;
            ScreenOrientation ori = CurrentOrientation;

            if (!m_HasSnapshot)
            {
                m_LastSafeArea = safe;
                m_LastScreenWidth = w;
                m_LastScreenHeight = h;
                m_LastOrientation = ori;
                m_HasSnapshot = true;
                return;
            }

            bool changed = w != m_LastScreenWidth
                || h != m_LastScreenHeight
                || ori != m_LastOrientation
                || Mathf.Abs(safe.x - m_LastSafeArea.x) >= 0.5f
                || Mathf.Abs(safe.y - m_LastSafeArea.y) >= 0.5f
                || Mathf.Abs(safe.width - m_LastSafeArea.width) >= 0.5f
                || Mathf.Abs(safe.height - m_LastSafeArea.height) >= 0.5f;

            if (!changed) return;

            m_LastSafeArea = safe;
            m_LastScreenWidth = w;
            m_LastScreenHeight = h;
            m_LastOrientation = ori;

            NotifyListeners();
        }

        private void CaptureSnapshot()
        {
            int w = CurrentScreenWidth;
            int h = CurrentScreenHeight;
            if (w <= 0 || h <= 0) return;

            m_LastSafeArea = CurrentSafeArea;
            m_LastScreenWidth = w;
            m_LastScreenHeight = h;
            m_LastOrientation = CurrentOrientation;
            m_HasSnapshot = true;
        }

        private void NotifyListeners()
        {
            m_IsNotifying = true;
            try
            {
                bool anySafeAreaUpdated = false;
                bool hasNonSafeAreaListeners = false;

                // Phase 1: Update all ZMSafeArea containers first so child UI RectTransforms move to their new safe bounds
                int count = s_Listeners.Count;
                for (int i = 0; i < count; i++)
                {
                    IZMSafeAreaChangeListener listener = s_Listeners[i];
                    if (!IsListenerAlive(listener))
                    {
                        s_Listeners[i] = null;
                        m_NeedsCompact = true;
                        continue;
                    }

                    if (listener is ZMSafeArea)
                    {
                        listener.OnScreenSafeAreaChanged();
                        anySafeAreaUpdated = true;
                    }
                    else
                    {
                        hasNonSafeAreaListeners = true;
                    }
                }

                if (anySafeAreaUpdated && hasNonSafeAreaListeners)
                {
                    Canvas.ForceUpdateCanvases();
                }

                // Phase 2: Notify dependent overlays (e.g., ZMGuideMask) so they sample post-flip target bounds on the same frame
                if (hasNonSafeAreaListeners)
                {
                    count = s_Listeners.Count;
                    for (int i = 0; i < count; i++)
                    {
                        IZMSafeAreaChangeListener listener = s_Listeners[i];
                        if (!IsListenerAlive(listener))
                        {
                            s_Listeners[i] = null;
                            m_NeedsCompact = true;
                            continue;
                        }

                        if (!(listener is ZMSafeArea))
                        {
                            listener.OnScreenSafeAreaChanged();
                        }
                    }
                }
            }
            finally
            {
                m_IsNotifying = false;
                if (m_NeedsCompact)
                {
                    CompactDeadListenersIfIdle();
                }
                if (s_Listeners.Count == 0)
                {
                    ZMUITickManager.Unregister(this);
                    m_HasSnapshot = false;
                }
            }
        }

        private void CompactDeadListenersIfIdle()
        {
            if (m_IsNotifying) return;
            for (int i = s_Listeners.Count - 1; i >= 0; i--)
            {
                if (!IsListenerAlive(s_Listeners[i]))
                {
                    int last = s_Listeners.Count - 1;
                    s_Listeners[i] = s_Listeners[last];
                    s_Listeners.RemoveAt(last);
                }
            }
            m_NeedsCompact = false;
        }

        private static void EnsureRegistered()
        {
            if (s_Listeners.Count > 0 && s_Instance.TickSlotIndex < 0)
            {
                ZMUITickManager.Register(s_Instance);
            }
        }

        private static bool IsListenerAlive(IZMSafeAreaChangeListener listener)
        {
            if (listener == null) return false;
            if (listener is UnityEngine.Object uo && uo == null) return false;
            return true;
        }
    }

    /// <summary>
    /// Screen safe-area adapter driven by <see cref="OnRectTransformDimensionsChange"/> plus the shared
    /// lightweight <see cref="ZMScreenSafeAreaMonitor"/> (handles same-size 180° landscape flips with 0 persistent
    /// Update when no safe-area/guide components are active).
    /// Adapts to mobile notches, Dynamic Island, foldable unfold/rotate transitions, and PC 21:9 / 32:9
    /// ultrawide monitors via optional <see cref="MaxAspectRatio"/> HUD horizontal centering.
    /// Automatically prevents duplicate double-insetting when nested inside an already-adapted parent
    /// <see cref="ZMSafeArea"/> or ZMUI <c>SafeAreaAdapter</c>.
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMSafeArea.png")]
#endif
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public class ZMSafeArea : UIBehaviour, IZMSafeAreaChangeListener
    {
        private static readonly List<MonoBehaviour> s_ParentBehaviourScratch = new List<MonoBehaviour>(8);
        private static bool s_ParentBehaviourScratchInUse;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_ParentBehaviourScratch.Clear();
            s_ParentBehaviourScratchInUse = false;
        }

        [SerializeField] private bool m_ConformLeft = true;
        [SerializeField] private bool m_ConformRight = true;
        [SerializeField] private bool m_ConformTop = true;
        [SerializeField] private bool m_ConformBottom = true;
        [Tooltip("开启后，若父级已挂载生效的 ZMSafeArea 或 ZMUI SafeAreaAdapter 并完成安全区裁切，将自动跳过二次缩进。")]
        [SerializeField] private bool m_SkipIfParentAdapted = true;

        [Tooltip("大于 0 时（如 2.15 或 1.778）将横向 HUD 宽度限制在该最大宽高比并自动居中；0 表示不限制。")]
        [SerializeField] private float m_MaxAspectRatio;

        private RectTransform m_RectTransform;
        private Rect m_LastSafeArea = new Rect(-1f, -1f, -1f, -1f);
        private int m_LastScreenWidth = -1;
        private int m_LastScreenHeight = -1;
        private ScreenOrientation m_LastOrientation = ScreenOrientation.AutoRotation;
        private bool m_LastSkippedByParent;
        private bool m_Applying;

        public bool SkipIfParentAdapted
        {
            get => m_SkipIfParentAdapted;
            set
            {
                if (m_SkipIfParentAdapted == value) return;
                m_SkipIfParentAdapted = value;
                ApplySafeArea(force: true);
            }
        }

        public bool IsSkippedByParent => m_LastSkippedByParent;

        public float MaxAspectRatio
        {
            get => m_MaxAspectRatio;
            set
            {
                m_MaxAspectRatio = Mathf.Max(0f, value);
                ApplySafeArea(force: true);
            }
        }

        protected override void Awake()
        {
            base.Awake();
            m_RectTransform = transform as RectTransform;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            m_RectTransform = transform as RectTransform;
            ApplySafeArea(force: true);
            ZMScreenSafeAreaMonitor.Subscribe(this);
        }

        protected override void OnDisable()
        {
            ZMScreenSafeAreaMonitor.Unsubscribe(this);
            base.OnDisable();
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            if (!m_Applying && isActiveAndEnabled)
            {
                ApplySafeArea(force: true);
            }
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (!m_Applying && isActiveAndEnabled)
            {
                ApplySafeArea(force: false);
            }
        }

        public void OnScreenSafeAreaChanged()
        {
            if (!m_Applying && isActiveAndEnabled)
            {
                ApplySafeArea(force: false);
            }
        }

        /// <summary>
        /// Returns <c>true</c> if any active ancestor <see cref="RectTransform"/> already hosts an active
        /// <see cref="ZMSafeArea"/> or ZMUI <c>SafeAreaAdapter</c> (detected zero-coupling by type name)
        /// or has already inset its anchors to match <see cref="Screen.safeArea"/>.
        /// </summary>
        public bool IsParentAlreadyAdapted()
        {
            Transform cur = transform.parent;
            while (cur != null)
            {
                if (cur.GetComponent<Canvas>() != null)
                {
                    // Stop once we reach a Canvas boundary; check if that root itself carries an adapter first
                    if (HasSafeAreaAdapterComponent(cur))
                    {
                        return true;
                    }
                    break;
                }

                if (HasSafeAreaAdapterComponent(cur))
                {
                    return true;
                }

                cur = cur.parent;
            }

            return false;
        }

        private static bool HasSafeAreaAdapterComponent(Transform node)
        {
            if (node == null || !node.gameObject.activeInHierarchy) return false;

            bool acquired = !s_ParentBehaviourScratchInUse;
            List<MonoBehaviour> behaviours = acquired ? s_ParentBehaviourScratch : new List<MonoBehaviour>(4);
            if (acquired) s_ParentBehaviourScratchInUse = true;

            try
            {
                behaviours.Clear();
                node.GetComponents(behaviours);
                for (int i = 0; i < behaviours.Count; i++)
                {
                    MonoBehaviour mb = behaviours[i];
                    if (mb == null || !mb.isActiveAndEnabled) continue;
                    if (mb is ZMSafeArea) return true;
                    string typeName = mb.GetType().Name;
                    if (string.Equals(typeName, "SafeAreaAdapter", StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
                return false;
            }
            finally
            {
                behaviours.Clear();
                if (acquired) s_ParentBehaviourScratchInUse = false;
            }
        }

        public void ApplySafeArea(bool force = false)
        {
            if (m_RectTransform == null)
            {
                m_RectTransform = transform as RectTransform;
                if (m_RectTransform == null) return;
            }

            int screenW = ZMScreenSafeAreaMonitor.CurrentScreenWidth;
            int screenH = ZMScreenSafeAreaMonitor.CurrentScreenHeight;
            if (screenW <= 0 || screenH <= 0) return;

            bool skipByParent = m_SkipIfParentAdapted && IsParentAlreadyAdapted();
            Rect safeArea = ZMScreenSafeAreaMonitor.CurrentSafeArea;
            ScreenOrientation orientation = ZMScreenSafeAreaMonitor.CurrentOrientation;

            if (!force
                && skipByParent == m_LastSkippedByParent
                && screenW == m_LastScreenWidth
                && screenH == m_LastScreenHeight
                && orientation == m_LastOrientation
                && Mathf.Abs(safeArea.x - m_LastSafeArea.x) < 0.5f
                && Mathf.Abs(safeArea.y - m_LastSafeArea.y) < 0.5f
                && Mathf.Abs(safeArea.width - m_LastSafeArea.width) < 0.5f
                && Mathf.Abs(safeArea.height - m_LastSafeArea.height) < 0.5f)
            {
                return;
            }

            m_LastSkippedByParent = skipByParent;
            m_LastSafeArea = safeArea;
            m_LastScreenWidth = screenW;
            m_LastScreenHeight = screenH;
            m_LastOrientation = orientation;

            Vector2 anchorMin;
            Vector2 anchorMax;

            if (skipByParent)
            {
                // Parent already adapted Screen.safeArea: avoid double notch inset by keeping full stretch
                // (while still honoring optional ultrawide MaxAspectRatio constraint if configured).
                ComputeNormalizedAnchors(
                    new Rect(0f, 0f, screenW, screenH),
                    screenW,
                    screenH,
                    conformLeft: false,
                    conformRight: false,
                    conformTop: false,
                    conformBottom: false,
                    m_MaxAspectRatio,
                    out anchorMin,
                    out anchorMax);
            }
            else
            {
                ComputeNormalizedAnchors(
                    safeArea,
                    screenW,
                    screenH,
                    m_ConformLeft,
                    m_ConformRight,
                    m_ConformTop,
                    m_ConformBottom,
                    m_MaxAspectRatio,
                    out anchorMin,
                    out anchorMax);
            }

            m_Applying = true;
            try
            {
                m_RectTransform.anchorMin = anchorMin;
                m_RectTransform.anchorMax = anchorMax;
                m_RectTransform.offsetMin = Vector2.zero;
                m_RectTransform.offsetMax = Vector2.zero;
            }
            finally
            {
                m_Applying = false;
            }
        }

        /// <summary>
        /// Pure deterministic anchor calculation helper (unit-testable across simulated resolutions).
        /// </summary>
        public static void ComputeNormalizedAnchors(
            Rect safeArea,
            int screenWidth,
            int screenHeight,
            bool conformLeft,
            bool conformRight,
            bool conformTop,
            bool conformBottom,
            float maxAspectRatio,
            out Vector2 anchorMin,
            out Vector2 anchorMax)
        {
            float w = Mathf.Max(1f, screenWidth);
            float h = Mathf.Max(1f, screenHeight);

            float minX = conformLeft ? safeArea.xMin / w : 0f;
            float maxX = conformRight ? safeArea.xMax / w : 1f;
            float minY = conformBottom ? safeArea.yMin / h : 0f;
            float maxY = conformTop ? safeArea.yMax / h : 1f;

            // Optional ultrawide max-aspect horizontal centering constraint
            if (maxAspectRatio > 0.01f)
            {
                float safePixelH = Mathf.Max(1f, (maxY - minY) * h);
                float safePixelW = Mathf.Max(1f, (maxX - minX) * w);
                float currentAspect = safePixelW / safePixelH;

                if (currentAspect > maxAspectRatio)
                {
                    float targetNormW = (safePixelH * maxAspectRatio) / w;
                    float centerX = (minX + maxX) * 0.5f;
                    float halfW = targetNormW * 0.5f;
                    minX = Mathf.Max(minX, centerX - halfW);
                    maxX = Mathf.Min(maxX, centerX + halfW);
                }
            }

            anchorMin = new Vector2(Mathf.Clamp01(minX), Mathf.Clamp01(minY));
            anchorMax = new Vector2(Mathf.Clamp01(maxX), Mathf.Clamp01(maxY));
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            if (isActiveAndEnabled)
            {
                ApplySafeArea(force: true);
            }
        }
#endif
    }
}
