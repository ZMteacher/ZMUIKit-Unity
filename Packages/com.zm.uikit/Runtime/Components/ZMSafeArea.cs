using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// Zero-Update screen safe-area adapter driven purely by <see cref="OnRectTransformDimensionsChange"/>.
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
    public class ZMSafeArea : UIBehaviour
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

            int screenW = Screen.width;
            int screenH = Screen.height;
            if (screenW <= 0 || screenH <= 0) return;

            bool skipByParent = m_SkipIfParentAdapted && IsParentAlreadyAdapted();
            Rect safeArea = Screen.safeArea;
            ScreenOrientation orientation = Screen.orientation;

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
