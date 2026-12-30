using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// Smart auto-sleeping scrolling marquee text component with:
    /// - Automatic overflow detection comparing <c>preferredWidth</c> against viewport width;
    /// - Zero CPU sleep when text fits inside the viewport (immediately unregisters from <see cref="ZMUITickManager"/>);
    /// - Smooth loop scrolling with configurable speed (px/s), head/tail pause duration, loop spacing, and Arabic RTL reverse mode;
    /// - Zero persistent Update().
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMMarquee.png")]
#endif
    [DisallowMultipleComponent]
    public class ZMMarquee : UIBehaviour, IZMTickable, IZMWindowVisibilityObserver
    {
        [SerializeField] private RectTransform m_Viewport;
        [SerializeField] private ZMText m_Text;

        [SerializeField] private float m_ScrollSpeed = 72f;
        [SerializeField] private float m_EdgePauseDuration = 1.0f;
        [SerializeField] private float m_LoopSpacing = 64f;
        [SerializeField] private bool m_ReverseDirection;
        [SerializeField] private bool m_AutoDetectRtl;
        [SerializeField] private bool m_CenterWhenIdle;

        public int TickSlotIndex { get; set; } = -1;
        public bool IsScrolling => m_IsScrolling;
        public float ScrollOffset => m_ScrollOffset;
        public float MeasuredTextWidth => m_TextWidth;
        public float MeasuredViewportWidth => m_ViewportWidth;

        public RectTransform Viewport
        {
            get => m_Viewport != null ? m_Viewport : (m_Viewport = transform as RectTransform);
            set { m_Viewport = value; EvaluateScrollNeed(); }
        }

        public ZMText Text
        {
            get => m_Text;
            set { m_Text = value; EvaluateScrollNeed(); }
        }

        public float ScrollSpeed
        {
            get => m_ScrollSpeed;
            set => m_ScrollSpeed = Mathf.Max(5f, value);
        }

        public float EdgePauseDuration
        {
            get => m_EdgePauseDuration;
            set => m_EdgePauseDuration = Mathf.Max(0f, value);
        }

        public float LoopSpacing
        {
            get => m_LoopSpacing;
            set => m_LoopSpacing = Mathf.Max(0f, value);
        }

        public bool ReverseDirection
        {
            get => m_ReverseDirection;
            set { m_ReverseDirection = value; EvaluateScrollNeed(); }
        }

        public bool AutoDetectRtl
        {
            get => m_AutoDetectRtl;
            set { m_AutoDetectRtl = value; EvaluateScrollNeed(); }
        }

        public bool CenterWhenIdle
        {
            get => m_CenterWhenIdle;
            set { m_CenterWhenIdle = value; EvaluateScrollNeed(); }
        }

        private bool m_IsScrolling;
        private bool m_PausedByVisibility;
        private float m_TextWidth;
        private float m_ViewportWidth;
        private float m_ScrollOffset;
        private float m_PauseTimer;
        private ZMWindowVisibilityScope m_VisibilityScope;

        protected override void Awake()
        {
            base.Awake();
            if (m_Viewport == null)
            {
                m_Viewport = transform as RectTransform;
            }
            if (m_Text == null)
            {
                m_Text = GetComponentInChildren<ZMText>(includeInactive: true);
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (Application.isPlaying)
            {
                RegisterVisibilityScope();
            }
            EvaluateScrollNeed();
        }

        protected override void OnDisable()
        {
            UnregisterVisibilityScope();
            StopScrolling();
            base.OnDisable();
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            if (Application.isPlaying && isActiveAndEnabled)
            {
                UnregisterVisibilityScope();
                RegisterVisibilityScope();
            }
        }

        public void OnWindowVisibilityChanged(bool isVisible, ZMVisibilityReason reason)
        {
            if (!isVisible)
            {
                if (m_IsScrolling)
                {
                    m_PausedByVisibility = true;
                    ZMUITickManager.Unregister(this);
                }
            }
            else
            {
                if (m_IsScrolling && m_PausedByVisibility)
                {
                    m_PausedByVisibility = false;
                    if (isActiveAndEnabled)
                    {
                        ZMUITickManager.Register(this);
                    }
                }
            }
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (isActiveAndEnabled)
            {
                EvaluateScrollNeed();
            }
        }

        public void SetText(string content)
        {
            if (m_Text == null) return;
            m_Text.text = content ?? string.Empty;
            EvaluateScrollNeed();
        }

        /// <summary>
        /// Measures current text preferred width against viewport width.
        /// Sleeps with zero Tick registrations when text fits; activates smooth scrolling only on overflow.
        /// </summary>
        public void EvaluateScrollNeed()
        {
            RectTransform vp = Viewport;
            if (vp == null || m_Text == null)
            {
                StopScrolling();
                return;
            }

            ZMUnityCompat.SetWordWrapping(m_Text, false);
            m_Text.overflowMode = TextOverflowModes.Overflow;

            m_ViewportWidth = vp.rect.width;
            if (m_ViewportWidth <= 1f)
            {
                m_ViewportWidth = vp.sizeDelta.x;
            }

            Vector2 pref = m_Text.GetPreferredValues(m_Text.text ?? string.Empty);
            m_TextWidth = pref.x;

            RectTransform textRt = m_Text.rectTransform;
            bool rtl = IsEffectiveRtl();

            if (m_ViewportWidth <= 1f || m_TextWidth <= m_ViewportWidth + 0.5f)
            {
                StopScrolling();
                m_ScrollOffset = 0f;
                ApplyIdleLayout(textRt, rtl);
                return;
            }

            // Overflow detected -> configure left/right anchor and register on-demand Tick
            m_ScrollOffset = 0f;
            m_PauseTimer = m_EdgePauseDuration;
            m_IsScrolling = true;

            if (rtl)
            {
                textRt.anchorMin = new Vector2(1f, 0f);
                textRt.anchorMax = new Vector2(1f, 1f);
                textRt.pivot = new Vector2(1f, 0.5f);
                textRt.sizeDelta = new Vector2(m_TextWidth + 8f, 0f);
                textRt.anchoredPosition = Vector2.zero;
                m_Text.alignment = TextAlignmentOptions.MidlineRight;
            }
            else
            {
                textRt.anchorMin = new Vector2(0f, 0f);
                textRt.anchorMax = new Vector2(0f, 1f);
                textRt.pivot = new Vector2(0f, 0.5f);
                textRt.sizeDelta = new Vector2(m_TextWidth + 8f, 0f);
                textRt.anchoredPosition = Vector2.zero;
                m_Text.alignment = TextAlignmentOptions.MidlineLeft;
            }

            if (isActiveAndEnabled)
            {
                if (m_VisibilityScope != null && !m_VisibilityScope.IsWindowVisible)
                {
                    m_PausedByVisibility = true;
                    ZMUITickManager.Unregister(this);
                }
                else
                {
                    m_PausedByVisibility = false;
                    ZMUITickManager.Register(this);
                }
            }
        }

        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            if (!m_IsScrolling || m_Text == null || !isActiveAndEnabled)
            {
                StopScrolling();
                return;
            }

            float dt = Mathf.Max(0f, unscaledDeltaTime);
            if (m_PauseTimer > 0f)
            {
                m_PauseTimer -= dt;
                return;
            }

            float cycleDistance = m_TextWidth + m_LoopSpacing;
            if (cycleDistance <= 1f)
            {
                StopScrolling();
                return;
            }

            m_ScrollOffset += m_ScrollSpeed * dt;
            if (m_ScrollOffset >= cycleDistance)
            {
                m_ScrollOffset -= cycleDistance;
                m_PauseTimer = m_EdgePauseDuration;
            }

            bool rtl = IsEffectiveRtl();
            float signedX = rtl ? m_ScrollOffset : -m_ScrollOffset;
            Vector2 pos = m_Text.rectTransform.anchoredPosition;
            pos.x = signedX;
            m_Text.rectTransform.anchoredPosition = pos;
        }

        private bool IsEffectiveRtl()
        {
            if (m_ReverseDirection) return true;
            if (!m_AutoDetectRtl || m_Text == null) return false;
            return m_Text.IsArabicRtlEffective() || m_Text.isRightToLeftText;
        }

        private void ApplyIdleLayout(RectTransform textRt, bool rtl)
        {
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.pivot = new Vector2(0.5f, 0.5f);
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;

            if (m_CenterWhenIdle)
            {
                m_Text.alignment = TextAlignmentOptions.Center;
            }
            else
            {
                m_Text.alignment = rtl ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
            }
        }

        private void StopScrolling()
        {
            m_IsScrolling = false;
            m_PausedByVisibility = false;
            ZMUITickManager.Unregister(this);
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

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            m_ScrollSpeed = Mathf.Max(5f, m_ScrollSpeed);
            m_EdgePauseDuration = Mathf.Max(0f, m_EdgePauseDuration);
            m_LoopSpacing = Mathf.Max(0f, m_LoopSpacing);
        }
#endif
    }
}
