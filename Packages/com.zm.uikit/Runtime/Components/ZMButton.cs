using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// Production-grade Button inheriting <see cref="Button"/> with:
    /// - Global / per-button anti-spam cooldown (unscaled time);
    /// - On-demand <see cref="ZMUITickManager"/> long-press (single + accelerating repeat) with zero Update();
    /// - Double-click detection;
    /// - Screen.dpi physical millimeter drag-cancel threshold;
    /// - Automatic drag event pass-through to parent ScrollRect (eliminates blocked scrolling);
    /// - Hit-area expansion controlled directly by Unity native 4-direction <see cref="Graphic.raycastPadding"/>;
    /// - Decoupled audio via <see cref="IUIAudioPlayer"/> string keys &amp; press scale via <see cref="IUITweenDriver"/>.
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMButton.png")]
#endif
    [DisallowMultipleComponent]
    public class ZMButton : Button,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler,
        IZMTickable,
        IZMWindowVisibilityObserver
    {
        public const float DefaultPressedScale = 1.05f;
        public const float DefaultHitExpansion = 20f;
        public static readonly Vector4 DefaultRaycastPadding = new Vector4(
            -DefaultHitExpansion,
            -DefaultHitExpansion,
            -DefaultHitExpansion,
            -DefaultHitExpansion);

        /// <summary>Current globally configured default hit-area outward expansion in pixels from <see cref="ZMUIKitSettings"/>.</summary>
        public static float ConfiguredDefaultHitExpansion => ZMUIKitSettings.DefaultButtonHitExpansion;

        /// <summary>Current globally configured 4-direction native <see cref="Graphic.raycastPadding"/> from <see cref="ZMUIKitSettings"/>.</summary>
        public static Vector4 ConfiguredDefaultRaycastPadding => ZMUIKitSettings.DefaultButtonRaycastPadding;

        /// <summary>Current globally configured default pressed scale from <see cref="ZMUIKitSettings"/>.</summary>
        public static float ConfiguredDefaultPressedScale => ZMUIKitSettings.DefaultButtonPressedScale;

        private const float DefaultFallbackDpi = 160f;
        private const float MillimetersPerInch = 25.4f;
        private const float PivotCenterEpsilon = 0.0001f;

        private static float s_GlobalDefaultCooldown = 0.25f;

        /// <summary>Global default click cooldown in seconds applied when CooldownOverride is negative.</summary>
        public static float GlobalDefaultCooldown
        {
            get => s_GlobalDefaultCooldown;
            set => s_GlobalDefaultCooldown = Mathf.Max(0f, value);
        }

        [Tooltip("点击冷却时长（秒）：负值继承全局默认冷却；0 表示关闭防连点。")]
        [SerializeField] private float m_CooldownOverride = -1f;
        [SerializeField] private bool m_EnableDoubleClick;
        [SerializeField] private float m_DoubleClickInterval = 0.28f;

        [SerializeField] private bool m_EnableLongPress;
        [SerializeField] private float m_LongPressThreshold = 0.45f;
        [SerializeField] private bool m_LongPressRepeat;
        [SerializeField] private float m_RepeatInitialInterval = 0.22f;
        [SerializeField] private float m_RepeatMinInterval = 0.05f;
        [SerializeField] private float m_RepeatAccelFactor = 0.85f;

        [SerializeField] private float m_CancelDragThresholdMm = 4.0f;
        [SerializeField] private bool m_PassDragToParentScroll = true;

        [SerializeField] private bool m_EnablePressScale = true;
        [Tooltip("按下时的目标缩放倍数（默认 1.05 表示按下放大至 1.05 倍，松开回弹至 1.0）。")]
        [Range(0.5f, 1.5f)]
        [SerializeField] private float m_PressedScale = DefaultPressedScale;
        [SerializeField] private float m_ScaleDuration = 0.08f;
        [SerializeField] private ZMButtonSoundMode m_SoundMode = ZMButtonSoundMode.Default;
        [SerializeField] private string m_SoundKey;

        public event Action OnDoubleClick;
        public event Action OnLongPressStart;
        public event Action<int> OnLongPressRepeat;
        public event Action OnLongPressEnd;

        public int TickSlotIndex { get; set; } = -1;

        public float EffectiveCooldown => m_CooldownOverride < 0f ? s_GlobalDefaultCooldown : m_CooldownOverride;

        public bool EnablePressScale
        {
            get => m_EnablePressScale;
            set => m_EnablePressScale = value;
        }

        public float PressedScale
        {
            get => m_PressedScale;
            set => m_PressedScale = Mathf.Clamp(value, 0.5f, 2.0f);
        }

        public float ScaleDuration
        {
            get => m_ScaleDuration;
            set => m_ScaleDuration = Mathf.Max(0f, value);
        }

        public string SoundKey
        {
            get => m_SoundKey;
            set => m_SoundKey = value;
        }

        public ZMButtonSoundMode SoundMode
        {
            get => m_SoundMode;
            set => m_SoundMode = value;
        }

        private float m_LastClickTime = -999f;
        private float m_LastTapTime = -999f;
        private Vector2 m_PointerDownPos;
        private bool m_IsPointerDown;
        private bool m_CancelledByDrag;
        private bool m_LongPressTriggered;
        private float m_PressElapsed;
        private float m_NextRepeatInterval;
        private float m_RepeatTimer;
        private int m_RepeatCount;

        private Vector3 m_OriginalScale = Vector3.one;
        private bool m_HasOriginalScale;
        private ZMTweenHandle m_ScaleTween;
        private Vector3 m_TweenStartScale = Vector3.one;
        private Vector3 m_TweenTargetScale = Vector3.one;
        private Vector2 m_AppliedPivotCompOffset;
        private Vector2 m_LastCompensatedAnchoredPos;
        private bool m_HasCompensatedPos;
        private Action<float> m_OnCompensatedScaleStep;
        private bool m_ParentLayoutSearched;
        private bool m_HasParentLayoutGroup;

        // Cached parent drag handlers for zero-GC ScrollRect pass-through
        private bool m_ParentDragSearched;
        private IBeginDragHandler m_ParentBeginDrag;
        private IDragHandler m_ParentDrag;
        private IEndDragHandler m_ParentEndDrag;
        private bool m_ForwardingDrag;

        private ZMWindowVisibilityScope m_VisibilityScope;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_GlobalDefaultCooldown = 0.25f;
        }

        protected override void Awake()
        {
            base.Awake();
            CaptureOriginalScale();
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            m_PressedScale = ConfiguredDefaultPressedScale;
            ApplyDefaultRaycastPaddingIfUnset();
        }
#endif

        /// <summary>
        /// Ensures the button's target <see cref="Graphic"/> uses <see cref="ConfiguredDefaultRaycastPadding"/>
        /// when its native <see cref="Graphic.raycastPadding"/> is still unset (<see cref="Vector4.zero"/>).
        /// Invoked only during creation/Reset flows — never at runtime so explicit zero-padding buttons stay zero.
        /// </summary>
        public void ApplyDefaultRaycastPaddingIfUnset()
        {
            Graphic g = targetGraphic != null ? targetGraphic : GetComponent<Graphic>();
            if (g != null && g.raycastPadding == Vector4.zero)
            {
                g.raycastPadding = ConfiguredDefaultRaycastPadding;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            CaptureOriginalScale();
            m_ParentDragSearched = false;
            m_ParentLayoutSearched = false;
            if (Application.isPlaying)
            {
                m_VisibilityScope = GetComponentInParent<ZMWindowVisibilityScope>();
                m_VisibilityScope?.RegisterObserver(this);
            }
        }

        protected override void OnDisable()
        {
            if (m_VisibilityScope != null)
            {
                m_VisibilityScope.UnregisterObserver(this);
                m_VisibilityScope = null;
            }
            ResetInteractionState(restoreScaleImmediately: true);
            base.OnDisable();
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            m_ParentDragSearched = false;
            m_ParentLayoutSearched = false;
            m_HasParentLayoutGroup = false;
            m_ParentBeginDrag = null;
            m_ParentDrag = null;
            m_ParentEndDrag = null;
            if (Application.isPlaying && isActiveAndEnabled)
            {
                if (m_VisibilityScope != null)
                {
                    m_VisibilityScope.UnregisterObserver(this);
                    m_VisibilityScope = null;
                }
                m_VisibilityScope = GetComponentInParent<ZMWindowVisibilityScope>();
                m_VisibilityScope?.RegisterObserver(this);
            }
        }

        public override void OnPointerDown(PointerEventData eventData)
        {
            base.OnPointerDown(eventData);
            if (!IsActive() || !IsInteractable() || eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            m_IsPointerDown = true;
            m_CancelledByDrag = false;
            m_LongPressTriggered = false;
            m_PointerDownPos = eventData.position;
            m_PressElapsed = 0f;
            m_RepeatTimer = 0f;
            m_RepeatCount = 0;
            m_NextRepeatInterval = Mathf.Max(0.02f, m_RepeatInitialInterval);

            if (m_EnablePressScale)
            {
                AnimateScaleTo(m_OriginalScale * m_PressedScale);
            }

            if (m_EnableLongPress)
            {
                ZMUITickManager.Register(this);
            }
        }

        public override void OnPointerUp(PointerEventData eventData)
        {
            base.OnPointerUp(eventData);

            bool wasLongPressed = m_LongPressTriggered;
            StopLongPress();

            if (m_EnablePressScale && m_IsPointerDown)
            {
                AnimateScaleTo(m_OriginalScale);
            }

            m_IsPointerDown = false;
            if (wasLongPressed)
            {
                OnLongPressEnd?.Invoke();
            }
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            base.OnPointerExit(eventData);
            if (!m_IsPointerDown) return;

            bool wasLongPressed = m_LongPressTriggered;
            StopLongPress();
            if (m_EnablePressScale)
            {
                AnimateScaleTo(m_OriginalScale);
            }
            if (wasLongPressed)
            {
                OnLongPressEnd?.Invoke();
            }
        }

        public override void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (!IsActive() || !IsInteractable())
            {
                if (m_SoundMode == ZMButtonSoundMode.Default)
                {
                    ZMUIKitServices.AudioPlayer.PlayDefaultSound(ZMUIControlSoundKind.ButtonDisabledClick);
                }
                return;
            }

            if (m_CancelledByDrag || m_LongPressTriggered)
            {
                m_CancelledByDrag = false;
                m_LongPressTriggered = false;
                return;
            }

            // Check physical slide distance against Screen.dpi
            if (Vector2.Distance(eventData.position, m_PointerDownPos) > GetCancelDragThresholdPixels())
            {
                return;
            }

            float now = Time.unscaledTime;

            // Double-click detection runs before standard cooldown gate when enabled
            if (m_EnableDoubleClick && (now - m_LastTapTime) <= m_DoubleClickInterval)
            {
                m_LastTapTime = -999f;
                m_LastClickTime = now;
                PlayClickSound();
                OnDoubleClick?.Invoke();
                return;
            }

            // Anti-spam cooldown gate
            float cd = EffectiveCooldown;
            if (cd > 0f && (now - m_LastClickTime) < cd)
            {
                return;
            }

            m_LastClickTime = now;
            m_LastTapTime = now;
            PlayClickSound();
            OnZMClickAccepted();
            base.OnPointerClick(eventData);
        }

        /// <summary>
        /// Hook invoked only when a click passes interactable, drag-cancel, and anti-spam cooldown gates.
        /// </summary>
        protected virtual void OnZMClickAccepted()
        {
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!m_PassDragToParentScroll) return;

            CacheParentDragHandlers();
            if (m_ParentBeginDrag != null || m_ParentDrag != null)
            {
                m_ForwardingDrag = true;
                CancelPressDueToDrag();
                m_ParentBeginDrag?.OnBeginDrag(eventData);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (m_IsPointerDown && !m_CancelledByDrag)
            {
                if (Vector2.Distance(eventData.position, m_PointerDownPos) > GetCancelDragThresholdPixels())
                {
                    CancelPressDueToDrag();
                }
            }

            if (m_ForwardingDrag)
            {
                m_ParentDrag?.OnDrag(eventData);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (m_ForwardingDrag)
            {
                m_ForwardingDrag = false;
                m_ParentEndDrag?.OnEndDrag(eventData);
            }
        }

        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            if (!m_IsPointerDown || m_CancelledByDrag || !m_EnableLongPress)
            {
                ZMUITickManager.Unregister(this);
                return;
            }

            m_PressElapsed += unscaledDeltaTime;

            if (!m_LongPressTriggered)
            {
                if (m_PressElapsed >= m_LongPressThreshold)
                {
                    m_LongPressTriggered = true;
                    m_RepeatTimer = 0f;
                    PlayClickSound();
                    OnLongPressStart?.Invoke();

                    if (!m_LongPressRepeat)
                    {
                        ZMUITickManager.Unregister(this);
                    }
                }
                return;
            }

            if (m_LongPressRepeat)
            {
                m_RepeatTimer += unscaledDeltaTime;
                if (m_RepeatTimer >= m_NextRepeatInterval)
                {
                    m_RepeatTimer -= m_NextRepeatInterval;
                    m_RepeatCount++;
                    m_NextRepeatInterval = Mathf.Max(
                        m_RepeatMinInterval,
                        m_NextRepeatInterval * Mathf.Clamp(m_RepeatAccelFactor, 0.1f, 1f));
                    OnLongPressRepeat?.Invoke(m_RepeatCount);
                }
            }
        }

        public void OnWindowVisibilityChanged(bool isVisible, ZMVisibilityReason reason)
        {
            if (!isVisible)
            {
                ResetInteractionState(restoreScaleImmediately: true);
            }
        }

        private float GetCancelDragThresholdPixels()
        {
            float dpi = Screen.dpi > 0f ? Screen.dpi : DefaultFallbackDpi;
            return (Mathf.Max(0.5f, m_CancelDragThresholdMm) / MillimetersPerInch) * dpi;
        }

        private void CancelPressDueToDrag()
        {
            m_CancelledByDrag = true;
            bool wasLongPressed = m_LongPressTriggered;
            StopLongPress();
            if (m_EnablePressScale)
            {
                AnimateScaleTo(m_OriginalScale);
            }
            if (wasLongPressed)
            {
                OnLongPressEnd?.Invoke();
            }
        }

        private void StopLongPress()
        {
            ZMUITickManager.Unregister(this);
        }

        private void ResetInteractionState(bool restoreScaleImmediately)
        {
            StopLongPress();
            m_IsPointerDown = false;
            m_CancelledByDrag = false;
            m_LongPressTriggered = false;
            m_ForwardingDrag = false;

            if (m_ScaleTween.IsValid)
            {
                ZMUIKitServices.TweenDriver.Kill(m_ScaleTween);
                m_ScaleTween = default;
            }

            if (restoreScaleImmediately && m_HasOriginalScale)
            {
                transform.localScale = m_OriginalScale;
                RestorePivotCompensationOffsetImmediately();
            }
        }

        private void AnimateScaleTo(Vector3 targetScale)
        {
            if (m_ScaleTween.IsValid)
            {
                ZMUIKitServices.TweenDriver.Kill(m_ScaleTween);
                m_ScaleTween = default;
            }

            RectTransform rt = transform as RectTransform;
            bool needsPivotComp = rt != null && (!IsCenteredPivot(rt) || m_AppliedPivotCompOffset.sqrMagnitude > 1e-10f);
            if (!needsPivotComp)
            {
                m_ScaleTween = ZMUIKitServices.TweenDriver.AnimateScale(
                    transform,
                    targetScale,
                    m_ScaleDuration,
                    ZMEaseType.OutBack,
                    ignoreTimeScale: true);
                return;
            }

            m_TweenStartScale = transform.localScale;
            m_TweenTargetScale = targetScale;
            m_OnCompensatedScaleStep ??= ApplyCompensatedScaleStep;
            m_ScaleTween = ZMUIKitServices.TweenDriver.AnimateFloat(
                0f,
                1f,
                m_ScaleDuration,
                ZMEaseType.OutBack,
                m_OnCompensatedScaleStep,
                ignoreTimeScale: true);
        }

        private void ApplyCompensatedScaleStep(float t)
        {
            Vector3 nextScale = Vector3.LerpUnclamped(m_TweenStartScale, m_TweenTargetScale, t);
            transform.localScale = nextScale;

            RectTransform rt = transform as RectTransform;
            if (rt == null) return;

            SyncExternalLayoutOverrideIfNeeded(rt);

            Vector2 desiredOffset = ComputeCenterScaleOffset(rt, m_OriginalScale, nextScale);
            Vector2 delta = desiredOffset - m_AppliedPivotCompOffset;
            if (delta.sqrMagnitude > 1e-10f)
            {
                rt.anchoredPosition += delta;
                m_AppliedPivotCompOffset = desiredOffset;
                m_LastCompensatedAnchoredPos = rt.anchoredPosition;
                m_HasCompensatedPos = m_AppliedPivotCompOffset.sqrMagnitude > 1e-10f;
            }
            else if (desiredOffset.sqrMagnitude <= 1e-10f)
            {
                m_AppliedPivotCompOffset = Vector2.zero;
                m_HasCompensatedPos = false;
            }
        }

        private void RestorePivotCompensationOffsetImmediately()
        {
            if (m_AppliedPivotCompOffset.sqrMagnitude <= 1e-10f)
            {
                m_AppliedPivotCompOffset = Vector2.zero;
                m_HasCompensatedPos = false;
                return;
            }

            if (transform is RectTransform rt)
            {
                SyncExternalLayoutOverrideIfNeeded(rt);
                if (m_AppliedPivotCompOffset.sqrMagnitude > 1e-10f)
                {
                    rt.anchoredPosition -= m_AppliedPivotCompOffset;
                }
            }

            m_AppliedPivotCompOffset = Vector2.zero;
            m_HasCompensatedPos = false;
        }

        private void SyncExternalLayoutOverrideIfNeeded(RectTransform rt)
        {
            if (!m_HasCompensatedPos || !HasParentLayoutGroup()) return;
            if ((rt.anchoredPosition - m_LastCompensatedAnchoredPos).sqrMagnitude > 1e-4f)
            {
                // Parent LayoutGroup rebuilt and reset anchoredPosition to its clean layout slot
                m_AppliedPivotCompOffset = Vector2.zero;
                m_HasCompensatedPos = false;
            }
        }

        private bool HasParentLayoutGroup()
        {
            if (!m_ParentLayoutSearched)
            {
                m_ParentLayoutSearched = true;
                Transform parent = transform.parent;
                m_HasParentLayoutGroup = parent != null && parent.GetComponent<ILayoutGroup>() != null;
            }
            return m_HasParentLayoutGroup;
        }

        private static bool IsCenteredPivot(RectTransform rt)
        {
            Vector2 p = rt.pivot;
            return Mathf.Abs(p.x - 0.5f) <= PivotCenterEpsilon
                && Mathf.Abs(p.y - 0.5f) <= PivotCenterEpsilon;
        }

        private static Vector2 ComputeCenterScaleOffset(RectTransform rt, Vector3 baseScale, Vector3 currentScale)
        {
            Vector2 centerLocal = rt.rect.center;
            Vector3 localDelta = new Vector3(
                centerLocal.x * (currentScale.x - baseScale.x),
                centerLocal.y * (currentScale.y - baseScale.y),
                0f);
            Vector3 parentDelta = rt.localRotation * localDelta;
            return new Vector2(-parentDelta.x, -parentDelta.y);
        }

        private void PlayClickSound()
        {
            switch (m_SoundMode)
            {
                case ZMButtonSoundMode.Mute:
                    return;
                case ZMButtonSoundMode.Override:
                    ZMUIKitServices.AudioPlayer.PlayUISound(m_SoundKey);
                    break;
                default:
                    ZMUIKitServices.AudioPlayer.PlayDefaultSound(ZMUIControlSoundKind.ButtonClick);
                    break;
            }
        }

        private void CaptureOriginalScale()
        {
            if (!m_HasOriginalScale)
            {
                m_OriginalScale = transform.localScale;
                m_HasOriginalScale = true;
            }
        }

        private void CacheParentDragHandlers()
        {
            if (m_ParentDragSearched) return;
            m_ParentDragSearched = true;

            Transform parent = transform.parent;
            while (parent != null)
            {
                var begin = parent.GetComponent<IBeginDragHandler>();
                var drag = parent.GetComponent<IDragHandler>();
                var end = parent.GetComponent<IEndDragHandler>();
                if (begin != null || drag != null || end != null)
                {
                    m_ParentBeginDrag = begin;
                    m_ParentDrag = drag;
                    m_ParentEndDrag = end;
                    return;
                }
                parent = parent.parent;
            }
        }
    }
}
