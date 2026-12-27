using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Components
{
    public enum ZMProgressBufferMode : byte
    {
        [InspectorName("无缓冲 (单层平滑过渡)")]
        None = 0,
        [InspectorName("扣血延迟追赶 (主条瞬扣 · 缓冲条延迟平滑追赶)")]
        DamageCatchUp = 1,
        [InspectorName("增益先行预览 (缓冲条瞬涨 · 主条平滑追赶)")]
        GainPreview = 2
    }

    public enum ZMProgressTextFormat : byte
    {
        [InspectorName("不显示数值")]
        None = 0,
        [InspectorName("百分比 (65%)")]
        Percent = 1,
        [InspectorName("当前/最大 (650/1000)")]
        CurrentOverMax = 2,
        [InspectorName("仅当前值 (650)")]
        CurrentOnly = 3
    }

    /// <summary>
    /// Single-pass SDF rounded progress bar &amp; dual-layer trailing HP/EXP bar with:
    /// - Low-progress anti-deformation SDF corner radius protection (crisp capsule even at 1%..5%);
    /// - Three buffer modes (None / DamageCatchUp / GainPreview);
    /// - Seamless multi-level cross-bar EXP roll animation (<see cref="PlayCrossLevel"/>);
    /// - 0-GC numeric text updates via <see cref="ZMZeroGcFormatter"/> + <c>SetCharArray</c>;
    /// - Zero persistent Update() (driven on-demand via <see cref="ZMUITickManager"/>).
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMProgressBar.png")]
#endif
    [DisallowMultipleComponent]
    public class ZMProgressBar : MonoBehaviour,
        IZMTickable,
        IZMWindowVisibilityObserver,
        IPointerDownHandler,
        IDragHandler,
        IPointerUpHandler,
        IInitializePotentialDragHandler
    {
        [Serializable]
        public sealed class ProgressChangedEvent : UnityEvent<float> { }

        [SerializeField] private ZMImage m_BackgroundImage;
        [SerializeField] private ZMImage m_FillImage;
        [SerializeField] private ZMImage m_BufferImage;
        [SerializeField] private ZMText m_ValueText;

        [SerializeField] private float m_MinValue = 0f;
        [SerializeField] private float m_Value = 100f;
        [SerializeField] private float m_MaxValue = 100f;

        [SerializeField] private ZMProgressBufferMode m_BufferMode = ZMProgressBufferMode.DamageCatchUp;
        [SerializeField] private float m_SmoothDuration = 0.22f;
        [SerializeField] private float m_BufferHoldDelay = 0.35f;
        [SerializeField] private float m_BufferCatchUpSpeed = 1.6f;

        [SerializeField] private bool m_ProtectLowProgressRadius = true;
        [SerializeField] private float m_BaseCornerRadius = 10f;

        [SerializeField] private ZMProgressTextFormat m_TextFormat = ZMProgressTextFormat.CurrentOverMax;

        // Optional Slider Drag Mode (off by default to keep read-only HP/EXP bars 100% untouched)
        [SerializeField] private bool m_InteractableDrag;
        [SerializeField] private RectTransform m_HandleRect;
        [SerializeField] private bool m_WholeNumbers;
        [Range(1.0f, 1.4f)]
        [SerializeField] private float m_HandlePressScale = 1.15f;
        [SerializeField] private float m_HandleScaleDuration = 0.08f;

        [SerializeField] private ProgressChangedEvent m_OnValueChanged = new ProgressChangedEvent();

        public ProgressChangedEvent OnValueChanged => m_OnValueChanged;
        public int TickSlotIndex { get; set; } = -1;

        public ZMImage BackgroundImage { get => m_BackgroundImage; set => m_BackgroundImage = value; }
        public ZMImage FillImage { get => m_FillImage; set => m_FillImage = value; }
        public ZMImage BufferImage { get => m_BufferImage; set => m_BufferImage = value; }
        public ZMText ValueText { get => m_ValueText; set => m_ValueText = value; }

        public float MinValue
        {
            get => m_MinValue;
            set => SetRange(m_Value, m_MaxValue, instant: true, minValue: value);
        }

        public float Value
        {
            get => m_Value;
            set => SetValue(value, instant: false);
        }

        public float MaxValue
        {
            get => m_MaxValue;
            set => SetRange(m_Value, value, instant: true, minValue: m_MinValue);
        }

        public bool InteractableDrag
        {
            get => m_InteractableDrag;
            set => m_InteractableDrag = value;
        }

        public RectTransform HandleRect
        {
            get => m_HandleRect;
            set
            {
                m_HandleRect = value;
                if (m_HandleRect != null)
                {
                    m_HandleBaseScale = m_HandleRect.localScale;
                    m_HasHandleBaseScale = true;
                }
                ApplyFillVisuals(force: true);
            }
        }

        public bool WholeNumbers
        {
            get => m_WholeNumbers;
            set
            {
                m_WholeNumbers = value;
                if (m_WholeNumbers)
                {
                    SetValue(Mathf.Round(m_Value), instant: true);
                }
            }
        }

        public float HandlePressScale
        {
            get => m_HandlePressScale;
            set => m_HandlePressScale = Mathf.Clamp(value, 1f, 1.5f);
        }

        public bool IsDragging => m_IsDragging;

        public float NormalizedValue
        {
            get
            {
                float span = m_MaxValue - m_MinValue;
                return span > 0.0001f ? Mathf.Clamp01((m_Value - m_MinValue) / span) : 0f;
            }
        }
        public float DisplayedFillNormalized => m_FillNormalized;
        public float DisplayedBufferNormalized => m_BufferNormalized;
        public bool IsAnimating => m_IsAnimating;

        public ZMProgressBufferMode BufferMode
        {
            get => m_BufferMode;
            set => m_BufferMode = value;
        }

        public ZMProgressTextFormat TextFormat
        {
            get => m_TextFormat;
            set
            {
                m_TextFormat = value;
                RefreshValueTextZeroGc(m_FillNormalized);
            }
        }

        public bool ProtectLowProgressRadius
        {
            get => m_ProtectLowProgressRadius;
            set { m_ProtectLowProgressRadius = value; ApplyFillVisuals(force: true); }
        }

        public float BaseCornerRadius
        {
            get => m_BaseCornerRadius;
            set { m_BaseCornerRadius = Mathf.Max(0f, value); ApplyFillVisuals(force: true); }
        }

        public float BufferHoldDelay
        {
            get => m_BufferHoldDelay;
            set => m_BufferHoldDelay = Mathf.Max(0f, value);
        }

        public float BufferCatchUpSpeed
        {
            get => m_BufferCatchUpSpeed;
            set => m_BufferCatchUpSpeed = Mathf.Max(0.1f, value);
        }

        private float m_FillNormalized = 1f;
        private float m_BufferNormalized = 1f;
        private float m_TargetNormalized = 1f;
        private float m_HoldTimer;
        private bool m_IsAnimating;

        // Slider handle drag & Q-bounce scale animation state (0 Update, ZMUITickManager driven)
        private bool m_IsDragging;
        private bool m_IsHandleScaleAnimating;
        private Vector3 m_HandleBaseScale = Vector3.one;
        private bool m_HasHandleBaseScale;
        private float m_HandleCurrentScaleMul = 1f;
        private float m_HandleStartScaleMul = 1f;
        private float m_HandleTargetScaleMul = 1f;
        private float m_HandleScaleElapsed;
        private int m_LastSliderSoundStep = int.MinValue;

        // Cross-level EXP animation queue
        private bool m_IsCrossLeveling;
        private int m_RemainingLevelUps;
        private float m_CrossLevelFinalTarget;
        private float m_CrossLevelSpeed;
        private Action<int> m_OnLevelUpCallback;
        private int m_EmittedLevelUps;

        private readonly char[] m_TextBuffer = new char[48];

        // Dirty-value guards to skip redundant RectTransform/TMP updates during hold & catch-up frames
        private float m_LastAppliedFill = -1f;
        private float m_LastAppliedBuffer = -1f;
        private float m_LastAppliedParentW = -1f;
        private float m_LastAppliedParentH = -1f;
        private ZMProgressBufferMode m_LastAppliedBufferMode = (ZMProgressBufferMode)255;
        private ZMProgressTextFormat m_LastFormattedTextFormat = (ZMProgressTextFormat)255;
        private long m_LastFormattedCur = long.MinValue;
        private long m_LastFormattedMax = long.MinValue;
        private ZMWindowVisibilityScope m_VisibilityScope;

        private void Awake()
        {
            EnsureValidRange();
            if (m_HandleRect != null && !m_HasHandleBaseScale)
            {
                m_HandleBaseScale = m_HandleRect.localScale;
                m_HasHandleBaseScale = true;
            }
            float n = NormalizedValue;
            m_FillNormalized = n;
            m_BufferNormalized = n;
            m_TargetNormalized = n;
            ApplyFillVisuals(force: true);
            RefreshValueTextZeroGcInternal(n, force: true);
        }

        private void OnEnable()
        {
            if (m_HandleRect != null && !m_HasHandleBaseScale)
            {
                m_HandleBaseScale = m_HandleRect.localScale;
                m_HasHandleBaseScale = true;
            }
            if (Application.isPlaying)
            {
                RegisterVisibilityScope();
            }
            ApplyFillVisuals(force: true);
            RefreshValueTextZeroGcInternal(m_FillNormalized, force: true);
        }

        private void OnDisable()
        {
            UnregisterVisibilityScope();
            m_IsDragging = false;
            m_IsHandleScaleAnimating = false;
            m_HandleCurrentScaleMul = 1f;
            if (m_HandleRect != null && m_HasHandleBaseScale)
            {
                m_HandleRect.localScale = m_HandleBaseScale;
            }
            StopAnimation();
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
            if (!isVisible)
            {
                bool hadAnim = m_IsAnimating || m_IsCrossLeveling || m_IsHandleScaleAnimating || m_IsDragging;
                if (m_IsCrossLeveling)
                {
                    m_FillNormalized = m_CrossLevelFinalTarget;
                    m_BufferNormalized = m_CrossLevelFinalTarget;
                    m_TargetNormalized = m_CrossLevelFinalTarget;
                    m_IsCrossLeveling = false;
                    m_RemainingLevelUps = 0;
                    m_OnLevelUpCallback = null;
                }
                else if (m_IsAnimating)
                {
                    m_FillNormalized = m_TargetNormalized;
                    m_BufferNormalized = m_TargetNormalized;
                }

                m_HoldTimer = 0f;
                m_IsDragging = false;
                m_IsHandleScaleAnimating = false;
                m_HandleCurrentScaleMul = 1f;
                if (m_HandleRect != null && m_HasHandleBaseScale)
                {
                    m_HandleRect.localScale = m_HandleBaseScale;
                }

                StopAnimation();
                if (hadAnim)
                {
                    ApplyFillVisuals();
                    RefreshValueTextZeroGc(m_FillNormalized);
                }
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

        private void OnRectTransformDimensionsChange()
        {
            ApplyFillVisuals(force: true);
        }

        public void SetRange(float value, float maxValue, bool instant = false)
        {
            SetRange(value, maxValue, instant, m_MinValue);
        }

        public void SetRange(float value, float maxValue, bool instant, float minValue)
        {
            m_MinValue = minValue;
            m_MaxValue = Mathf.Max(m_MinValue + 0.0001f, maxValue);
            SetValue(value, instant);
        }

        public void SetNormalized(float normalized, bool instant = false)
        {
            EnsureValidRange();
            float raw = Mathf.Lerp(m_MinValue, m_MaxValue, Mathf.Clamp01(normalized));
            SetValue(raw, instant);
        }

        public void SetValue(float value, bool instant = false)
        {
            EnsureValidRange();
            float clamped = Mathf.Clamp(value, m_MinValue, m_MaxValue);
            if (m_WholeNumbers)
            {
                clamped = Mathf.Clamp(Mathf.Round(clamped), m_MinValue, m_MaxValue);
            }
            float span = Mathf.Max(0.0001f, m_MaxValue - m_MinValue);
            float nextNorm = Mathf.Clamp01((clamped - m_MinValue) / span);

            m_IsCrossLeveling = false;
            m_RemainingLevelUps = 0;
            m_OnLevelUpCallback = null;

            bool changed = !Mathf.Approximately(m_Value, clamped);
            m_Value = clamped;
            m_TargetNormalized = nextNorm;

            if (instant)
            {
                m_FillNormalized = nextNorm;
                m_BufferNormalized = nextNorm;
                m_HoldTimer = 0f;
                StopAnimation();
                ApplyFillVisuals();
                RefreshValueTextZeroGc(nextNorm);
                if (changed) m_OnValueChanged?.Invoke(nextNorm);
                return;
            }

            switch (m_BufferMode)
            {
                case ZMProgressBufferMode.DamageCatchUp:
                    if (nextNorm < m_FillNormalized)
                    {
                        // Main bar snaps down immediately; trailing buffer bar holds then catches up
                        m_BufferNormalized = Mathf.Max(m_BufferNormalized, m_FillNormalized);
                        m_FillNormalized = nextNorm;
                        m_HoldTimer = m_BufferHoldDelay;
                    }
                    else
                    {
                        // Healing or gain: snap or smoothly rise main & buffer together
                        m_FillNormalized = nextNorm;
                        m_BufferNormalized = Mathf.Max(m_BufferNormalized, nextNorm);
                        m_HoldTimer = 0f;
                    }
                    break;

                case ZMProgressBufferMode.GainPreview:
                    if (nextNorm > m_FillNormalized)
                    {
                        // Buffer jumps ahead immediately; main bar smoothly catches up
                        m_BufferNormalized = nextNorm;
                        m_HoldTimer = 0f;
                    }
                    else
                    {
                        m_FillNormalized = nextNorm;
                        m_BufferNormalized = nextNorm;
                        m_HoldTimer = 0f;
                    }
                    break;

                default:
                    // Single-layer smooth transition
                    m_HoldTimer = 0f;
                    break;
            }

            ApplyFillVisuals();
            RefreshValueTextZeroGc(m_FillNormalized);

            if (!Mathf.Approximately(m_FillNormalized, m_TargetNormalized)
                || !Mathf.Approximately(m_BufferNormalized, m_TargetNormalized))
            {
                StartAnimation();
            }
            else
            {
                StopAnimation();
            }

            if (changed)
            {
                m_OnValueChanged?.Invoke(nextNorm);
            }
        }

        /// <summary>
        /// Smoothly animates experience/progress across multiple level-ups:
        /// <c>current -&gt; 100% -&gt; 0% -&gt; ... -&gt; targetNormalized</c> with zero persistent Update().
        /// </summary>
        public void PlayCrossLevel(
            int levelUps,
            float targetNormalized,
            float durationPerBar = 0.35f,
            Action<int> onLevelUp = null)
        {
            float clampedTarget = Mathf.Clamp01(targetNormalized);
            int safeLevels = Mathf.Max(0, levelUps);
            float safeDur = Mathf.Max(0.05f, durationPerBar);

            m_MaxValue = Mathf.Max(0.0001f, m_MaxValue);
            m_Value = clampedTarget * m_MaxValue;
            m_TargetNormalized = clampedTarget;

            if (safeLevels == 0)
            {
                m_IsCrossLeveling = false;
                m_BufferNormalized = Mathf.Max(m_BufferNormalized, clampedTarget);
                m_CrossLevelSpeed = 1f / safeDur;
                m_CrossLevelFinalTarget = clampedTarget;
                StartAnimation();
                return;
            }

            m_IsCrossLeveling = true;
            m_RemainingLevelUps = safeLevels;
            m_EmittedLevelUps = 0;
            m_CrossLevelFinalTarget = clampedTarget;
            m_CrossLevelSpeed = 1f / safeDur;
            m_OnLevelUpCallback = onLevelUp;
            m_BufferNormalized = m_FillNormalized;
            m_HoldTimer = 0f;

            StartAnimation();
        }

        // =========================================================================
        // Optional Interactive Slider Drag Mode (IPointerDown / IDrag / IPointerUp)
        // =========================================================================

        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            if (m_InteractableDrag)
            {
                eventData.useDragThreshold = false;
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!m_InteractableDrag || !isActiveAndEnabled) return;
            if (eventData.button != PointerEventData.InputButton.Left) return;

            m_IsDragging = true;
            m_LastSliderSoundStep = Mathf.RoundToInt(m_Value);
            StartHandleScaleAnimation(m_HandlePressScale);
            UpdateValueFromPointerEvent(eventData, playStepSound: true);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!m_InteractableDrag || !m_IsDragging || !isActiveAndEnabled) return;
            if (eventData.button != PointerEventData.InputButton.Left) return;

            UpdateValueFromPointerEvent(eventData, playStepSound: true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!m_IsDragging) return;
            m_IsDragging = false;
            StartHandleScaleAnimation(1f);
        }

        private void UpdateValueFromPointerEvent(PointerEventData eventData, bool playStepSound)
        {
            RectTransform trackRect = ResolveDragTrackRect();
            if (trackRect == null) return;

            Camera eventCam = ZMVertexChannelPacker.ResolveCanvasCamera(trackRect, eventData.pressEventCamera);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                trackRect,
                eventData.position,
                eventCam,
                out Vector2 localPoint))
            {
                return;
            }

            Rect rect = trackRect.rect;
            if (rect.width <= 0.0001f) return;

            float normalized = Mathf.Clamp01((localPoint.x - rect.xMin) / rect.width);
            EnsureValidRange();
            float targetVal = Mathf.Lerp(m_MinValue, m_MaxValue, normalized);
            if (m_WholeNumbers)
            {
                targetVal = Mathf.Clamp(Mathf.Round(targetVal), m_MinValue, m_MaxValue);
            }

            SetValue(targetVal, instant: true);

            if (playStepSound)
            {
                int step = Mathf.RoundToInt(m_Value);
                if (step != m_LastSliderSoundStep)
                {
                    m_LastSliderSoundStep = step;
                    ZMUIKitServices.AudioPlayer.PlayDefaultSound(ZMUIControlSoundKind.SliderTick);
                }
            }
        }

        private RectTransform ResolveDragTrackRect()
        {
            if (m_FillImage != null && m_FillImage.rectTransform.parent is RectTransform fillParent)
            {
                return fillParent;
            }
            if (m_BackgroundImage != null)
            {
                return m_BackgroundImage.rectTransform;
            }
            return transform as RectTransform;
        }

        private void StartHandleScaleAnimation(float targetScaleMul)
        {
            if (m_HandleRect == null) return;
            if (!m_HasHandleBaseScale)
            {
                m_HandleBaseScale = m_HandleRect.localScale;
                m_HasHandleBaseScale = true;
            }

            if (!Application.isPlaying || m_HandleScaleDuration <= 0.0001f)
            {
                m_HandleCurrentScaleMul = targetScaleMul;
                m_HandleTargetScaleMul = targetScaleMul;
                m_IsHandleScaleAnimating = false;
                m_HandleRect.localScale = m_HandleBaseScale * targetScaleMul;
                SyncTickRegistration();
                return;
            }

            m_HandleStartScaleMul = m_HandleCurrentScaleMul;
            m_HandleTargetScaleMul = targetScaleMul;
            m_HandleScaleElapsed = 0f;
            m_IsHandleScaleAnimating = !Mathf.Approximately(m_HandleCurrentScaleMul, targetScaleMul);
            SyncTickRegistration();
        }

        private void EnsureValidRange()
        {
            if (m_MaxValue <= m_MinValue + 0.0001f)
            {
                m_MaxValue = m_MinValue + 0.0001f;
            }
            m_Value = Mathf.Clamp(m_Value, m_MinValue, m_MaxValue);
            if (m_WholeNumbers)
            {
                m_Value = Mathf.Clamp(Mathf.Round(m_Value), m_MinValue, m_MaxValue);
            }
        }

        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            float dt = Mathf.Max(0f, unscaledDeltaTime);

            // Handle Q-bounce scale animation runs independently of bar catch-up animation
            if (m_IsHandleScaleAnimating)
            {
                if (m_HandleRect == null)
                {
                    m_IsHandleScaleAnimating = false;
                }
                else
                {
                    m_HandleScaleElapsed += dt;
                    float t = m_HandleScaleDuration > 0.0001f
                        ? Mathf.Clamp01(m_HandleScaleElapsed / m_HandleScaleDuration)
                        : 1f;
                    // OutBack spring overshoot for crisp tactile feel
                    const float c1 = 1.70158f;
                    const float c3 = c1 + 1f;
                    float u = t - 1f;
                    float eased = 1f + c3 * u * u * u + c1 * u * u;
                    m_HandleCurrentScaleMul = Mathf.LerpUnclamped(m_HandleStartScaleMul, m_HandleTargetScaleMul, t >= 1f ? 1f : eased);
                    m_HandleRect.localScale = m_HandleBaseScale * m_HandleCurrentScaleMul;
                    if (t >= 1f)
                    {
                        m_HandleCurrentScaleMul = m_HandleTargetScaleMul;
                        m_HandleRect.localScale = m_HandleBaseScale * m_HandleTargetScaleMul;
                        m_IsHandleScaleAnimating = false;
                    }
                }
            }

            if (!m_IsAnimating)
            {
                SyncTickRegistration();
                return;
            }

            if (m_IsCrossLeveling)
            {
                TickCrossLevel(dt);
                return;
            }

            bool stillMoving = false;
            float smoothSpeed = m_SmoothDuration > 0.001f ? (1f / m_SmoothDuration) : 100f;

            switch (m_BufferMode)
            {
                case ZMProgressBufferMode.DamageCatchUp:
                    if (m_HoldTimer > 0f)
                    {
                        m_HoldTimer -= dt;
                        stillMoving = true;
                    }
                    else if (!Mathf.Approximately(m_BufferNormalized, m_FillNormalized))
                    {
                        m_BufferNormalized = Mathf.MoveTowards(
                            m_BufferNormalized,
                            m_FillNormalized,
                            m_BufferCatchUpSpeed * dt);
                        stillMoving = !Mathf.Approximately(m_BufferNormalized, m_FillNormalized);
                    }
                    break;

                case ZMProgressBufferMode.GainPreview:
                    if (!Mathf.Approximately(m_FillNormalized, m_TargetNormalized))
                    {
                        m_FillNormalized = Mathf.MoveTowards(
                            m_FillNormalized,
                            m_TargetNormalized,
                            smoothSpeed * dt);
                        stillMoving = !Mathf.Approximately(m_FillNormalized, m_TargetNormalized);
                    }
                    m_BufferNormalized = Mathf.Max(m_BufferNormalized, m_FillNormalized);
                    break;

                default:
                    if (!Mathf.Approximately(m_FillNormalized, m_TargetNormalized))
                    {
                        m_FillNormalized = Mathf.MoveTowards(
                            m_FillNormalized,
                            m_TargetNormalized,
                            smoothSpeed * dt);
                        m_BufferNormalized = m_FillNormalized;
                        stillMoving = !Mathf.Approximately(m_FillNormalized, m_TargetNormalized);
                    }
                    break;
            }

            ApplyFillVisuals();
            RefreshValueTextZeroGc(m_FillNormalized);

            if (!stillMoving)
            {
                StopAnimation();
            }
        }

        private void TickCrossLevel(float dt)
        {
            float step = m_CrossLevelSpeed * dt;

            if (m_RemainingLevelUps > 0)
            {
                m_FillNormalized += step;
                if (m_FillNormalized >= 1f)
                {
                    m_RemainingLevelUps--;
                    m_EmittedLevelUps++;
                    m_FillNormalized = 0f;
                    m_BufferNormalized = 0f;
                    m_OnLevelUpCallback?.Invoke(m_EmittedLevelUps);
                }
                else
                {
                    m_BufferNormalized = m_FillNormalized;
                }

                ApplyFillVisuals();
                RefreshValueTextZeroGc(m_FillNormalized);
                return;
            }

            m_FillNormalized = Mathf.MoveTowards(m_FillNormalized, m_CrossLevelFinalTarget, step);
            m_BufferNormalized = m_FillNormalized;
            ApplyFillVisuals();
            RefreshValueTextZeroGc(m_FillNormalized);

            if (Mathf.Approximately(m_FillNormalized, m_CrossLevelFinalTarget))
            {
                m_IsCrossLeveling = false;
                m_OnLevelUpCallback = null;
                m_OnValueChanged?.Invoke(m_CrossLevelFinalTarget);
                StopAnimation();
            }
        }

        private void ApplyFillVisuals(bool force = false)
        {
            bool geometryDirty = force || m_LastAppliedBufferMode != m_BufferMode;
            if (!geometryDirty && m_FillImage != null)
            {
                RectTransform rt = m_FillImage.rectTransform;
                Rect parentRect = rt.parent is RectTransform parentRt ? parentRt.rect : rt.rect;
                if (!Mathf.Approximately(parentRect.width, m_LastAppliedParentW)
                    || !Mathf.Approximately(parentRect.height, m_LastAppliedParentH))
                {
                    geometryDirty = true;
                }
            }

            if (geometryDirty)
            {
                if (m_FillImage != null)
                {
                    RectTransform rt = m_FillImage.rectTransform;
                    Rect parentRect = rt.parent is RectTransform parentRt ? parentRt.rect : rt.rect;
                    m_LastAppliedParentW = parentRect.width;
                    m_LastAppliedParentH = parentRect.height;
                }
                m_LastAppliedBufferMode = m_BufferMode;
            }

            if (geometryDirty || !Mathf.Approximately(m_LastAppliedFill, m_FillNormalized))
            {
                ApplyBarRectAndSdf(m_FillImage, m_FillNormalized);
                ApplyHandlePosition(m_FillNormalized);
                m_LastAppliedFill = m_FillNormalized;
            }

            if (m_BufferImage != null
                && (geometryDirty || !Mathf.Approximately(m_LastAppliedBuffer, m_BufferNormalized)))
            {
                bool showBuffer = m_BufferMode != ZMProgressBufferMode.None && m_BufferNormalized > 0.0001f;
                if (m_BufferImage.enabled != showBuffer)
                {
                    m_BufferImage.enabled = showBuffer;
                }
                if (showBuffer)
                {
                    ApplyBarRectAndSdf(m_BufferImage, m_BufferNormalized);
                }
                m_LastAppliedBuffer = m_BufferNormalized;
            }
        }

        private void ApplyHandlePosition(float normalized)
        {
            if (m_HandleRect == null) return;
            float clamped = Mathf.Clamp01(normalized);
            m_HandleRect.anchorMin = new Vector2(clamped, 0.5f);
            m_HandleRect.anchorMax = new Vector2(clamped, 0.5f);
            m_HandleRect.pivot = new Vector2(0.5f, 0.5f);
            m_HandleRect.anchoredPosition = Vector2.zero;
        }

        private void ApplyBarRectAndSdf(ZMImage barImage, float normalized)
        {
            if (barImage == null) return;

            float clamped = Mathf.Clamp01(normalized);
            RectTransform rt = barImage.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(clamped, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            bool visible = clamped > 0.0005f;
            if (barImage.enabled != visible)
            {
                barImage.enabled = visible;
            }
            if (!visible) return;

            if (m_ProtectLowProgressRadius && barImage.ShapeMode == ZMShapeMode.RoundedRect)
            {
                Rect parentRect = rt.parent is RectTransform parentRt ? parentRt.rect : rt.rect;
                float barPixelW = Mathf.Max(0f, parentRect.width * clamped);
                float barPixelH = Mathf.Max(0f, parentRect.height);

                // Adaptive SDF corner radius protection: prevents spikes or collapsed arcs at 1%~5% fill
                float safeRadius = ComputeSafeSdfCornerRadius(m_BaseCornerRadius, barPixelW, barPixelH);
                barImage.SetCornerRadii(safeRadius);
            }
        }

        /// <summary>
        /// Pure helper computing anti-deformation SDF corner radius for a given bar pixel width &amp; height.
        /// </summary>
        public static float ComputeSafeSdfCornerRadius(float baseRadius, float pixelWidth, float pixelHeight)
        {
            float maxR = Mathf.Min(pixelWidth * 0.5f, pixelHeight * 0.5f);
            return Mathf.Clamp(baseRadius, 0f, Mathf.Max(0f, maxR));
        }

        /// <summary>
        /// 0-GC numeric text refresh writing directly into <see cref="m_TextBuffer"/> and calling <c>SetCharArray</c>.
        /// Skips redundant TMP rebuilds when the formatted integer output has not changed.
        /// </summary>
        public void RefreshValueTextZeroGc(float normalizedOverride)
        {
            RefreshValueTextZeroGcInternal(normalizedOverride, force: false);
        }

        private void RefreshValueTextZeroGcInternal(float normalizedOverride, bool force)
        {
            if (m_ValueText == null || m_TextFormat == ZMProgressTextFormat.None) return;

            float clamped = Mathf.Clamp01(normalizedOverride);
            float actualValue = Mathf.Lerp(m_MinValue, m_MaxValue, clamped);
            long cur;
            long max = 0;

            switch (m_TextFormat)
            {
                case ZMProgressTextFormat.Percent:
                    cur = Mathf.RoundToInt(clamped * 100f);
                    break;
                case ZMProgressTextFormat.CurrentOverMax:
                    cur = Mathf.RoundToInt(actualValue);
                    max = Mathf.RoundToInt(m_MaxValue);
                    break;
                case ZMProgressTextFormat.CurrentOnly:
                    cur = Mathf.RoundToInt(actualValue);
                    break;
                default:
                    return;
            }

            if (!force
                && m_LastFormattedTextFormat == m_TextFormat
                && m_LastFormattedCur == cur
                && m_LastFormattedMax == max)
            {
                return;
            }

            m_LastFormattedTextFormat = m_TextFormat;
            m_LastFormattedCur = cur;
            m_LastFormattedMax = max;

            int len = 0;
            switch (m_TextFormat)
            {
                case ZMProgressTextFormat.Percent:
                    len += ZMZeroGcFormatter.WriteInt(m_TextBuffer, len, cur, false);
                    m_TextBuffer[len++] = '%';
                    break;
                case ZMProgressTextFormat.CurrentOverMax:
                    len += ZMZeroGcFormatter.WriteInt(m_TextBuffer, len, cur, false);
                    m_TextBuffer[len++] = '/';
                    len += ZMZeroGcFormatter.WriteInt(m_TextBuffer, len, max, false);
                    break;
                case ZMProgressTextFormat.CurrentOnly:
                    len += ZMZeroGcFormatter.WriteInt(m_TextBuffer, len, cur, false);
                    break;
            }

            if (len > 0)
            {
                m_ValueText.SetCharArray(m_TextBuffer, 0, len);
            }
        }

        private void StartAnimation()
        {
            m_IsAnimating = true;
            SyncTickRegistration();
        }

        private void StopAnimation()
        {
            m_IsAnimating = false;
            SyncTickRegistration();
        }

        private void SyncTickRegistration()
        {
            if (m_IsAnimating || m_IsHandleScaleAnimating)
            {
                ZMUITickManager.Register(this);
            }
            else
            {
                ZMUITickManager.Unregister(this);
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            EnsureValidRange();
            m_SmoothDuration = Mathf.Max(0f, m_SmoothDuration);
            m_BufferHoldDelay = Mathf.Max(0f, m_BufferHoldDelay);
            m_BufferCatchUpSpeed = Mathf.Max(0.1f, m_BufferCatchUpSpeed);
            m_BaseCornerRadius = Mathf.Max(0f, m_BaseCornerRadius);
            m_HandlePressScale = Mathf.Clamp(m_HandlePressScale, 1f, 1.5f);
            m_HandleScaleDuration = Mathf.Max(0f, m_HandleScaleDuration);
            float n = NormalizedValue;
            m_FillNormalized = n;
            m_BufferNormalized = n;
            m_TargetNormalized = n;
            ApplyFillVisuals(force: true);
            RefreshValueTextZeroGcInternal(n, force: true);
        }
#endif
    }
}
