using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// Enhanced InputField inheriting <see cref="TMP_InputField"/> with:
    /// - Grapheme Cluster / UTF-16 Surrogate Pair &amp; ZWJ safe character limit (never splits an Emoji into U+FFFD);
    /// - On-demand mobile soft keyboard anti-occlusion smooth panel shift via <see cref="ZMUITickManager"/>
    ///   (zero persistent Update());
    /// - Synergy suspension via <see cref="IZMWindowVisibilityObserver"/>.
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMInput.png")]
#endif
    [DisallowMultipleComponent]
    public class ZMInput : TMP_InputField, IZMTickable, IZMWindowVisibilityObserver
    {
        [Tooltip("最大视觉字符数（字素簇），0 表示不限制，绝不截断 UTF-16 代理对或 ZWJ 组合表情。")]
        [SerializeField] private int m_SafeGraphemeLimit;
        [SerializeField] private ZMLengthCountMode m_CountMode = ZMLengthCountMode.GraphemeCluster;

        [SerializeField] private bool m_EnableKeyboardAvoidance = true;
        [Tooltip("移动端软键盘弹出遮挡输入框时，需要整体平滑上推的面板 RectTransform（留空时自动向上查找脱离 LayoutGroup/Mask 的安全父容器）。")]
        [SerializeField] private RectTransform m_AvoidanceTarget;
        [SerializeField] private float m_KeyboardExtraPadding = 16f;
        [SerializeField] private float m_AvoidanceTweenDuration = 0.18f;

        private enum AvoidancePhase : byte
        {
            Idle = 0,
            Monitoring = 1,
            Returning = 2
        }

        private sealed class TargetAvoidanceState
        {
            public Vector2 OriginalAnchoredPos;
            public ZMInput ActiveOwner;
            public float CurrentShiftY;
            public float TargetShiftY;
            public float VelocityY;
        }

        private static readonly Dictionary<RectTransform, TargetAvoidanceState> s_TargetStates =
            new Dictionary<RectTransform, TargetAvoidanceState>(4);

        private const float KeyboardOpenedThresholdPx = 40f;
        private const int KeyboardDismissZeroFrameThreshold = 2;
        private const float PendingFocusGraceDurationSeconds = 0.6f;
        private const int PendingFocusGraceMinFrames = 36;
        private const float ShiftSnapEpsilon = 0.5f;

        /// <summary>
        /// Optional custom/test provider returning soft keyboard top screen Y in pixels (bottom-docked keyboard).
        /// When null (default), <see cref="ZMInput"/> uses <see cref="TouchScreenKeyboard.area"/> (iOS/iPadOS),
        /// per-frame cached Android JNI (<c>WindowInsets.Type.ime()</c> + <c>getWindowVisibleDisplayFrame</c>),
        /// and a last-resort orientation-aware fallback only when native measurement is unavailable.
        /// </summary>
        public static Func<ZMInput, float> CustomKeyboardHeightProvider { get; set; }

        /// <summary>
        /// Optional custom/test provider returning the active soft keyboard rectangle in Unity bottom-left screen
        /// coordinates (enables deterministic testing of iPad floating/split keyboards alongside docked keyboards).
        /// </summary>
        public static Func<ZMInput, Rect> CustomKeyboardRectProvider { get; set; }

        private readonly Vector3[] m_WorldCorners = new Vector3[4];
        private ZMWindowVisibilityScope m_VisibilityScope;
        private RectTransform m_ActiveAvoidanceTarget;
        private AvoidancePhase m_AvoidancePhase;
        private bool m_SuppressValueClamp;
        private float m_KeyboardVisibleSince = -1f;
        private int m_PendingFocusGraceFrames;
        private float m_PendingFocusGraceElapsed;
        private bool m_KeyboardOpenedInSession;
        private bool m_KeyboardDismissedBySystem;
        private int m_ZeroHeightConsecutiveFrames;
#if UNITY_ANDROID && !UNITY_EDITOR && ZM_UIKIT_ANDROID_JNI
        private static int s_AndroidSdkInt = -1;
        private static int s_AndroidImeInsetType = -1;
        private static bool s_AndroidJniVerifiedWorking;
        private static bool s_AndroidImeInsetEverNonZero;
        private static bool s_AndroidJniCacheInitialized;
        private static bool s_AndroidJniFastPathReady;
        private static AndroidJavaClass s_UnityPlayerClass;
        private static AndroidJavaObject s_VisibleRect;
        private static IntPtr s_FieldCurrentActivity;
        private static IntPtr s_MethodGetWindow;
        private static IntPtr s_MethodGetDecorView;
        private static IntPtr s_MethodGetHeight;
        private static IntPtr s_MethodGetRootWindowInsets;
        private static IntPtr s_MethodGetInsets;
        private static IntPtr s_FieldInsetsBottom;
        private static IntPtr s_MethodGetVisibleDisplayFrame;
        private static IntPtr s_FieldRectBottom;
        private static readonly jvalue[] s_EmptyJniArgs = new jvalue[0];
        private static readonly jvalue[] s_IntJniArg = new jvalue[1];
        private static readonly jvalue[] s_ObjJniArg = new jvalue[1];
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticAvoidanceStates()
        {
            s_TargetStates.Clear();
            CustomKeyboardHeightProvider = null;
            CustomKeyboardRectProvider = null;
#if UNITY_ANDROID && !UNITY_EDITOR && ZM_UIKIT_ANDROID_JNI
            s_AndroidSdkInt = -1;
            s_AndroidImeInsetType = -1;
            s_AndroidJniVerifiedWorking = false;
            s_AndroidImeInsetEverNonZero = false;
            s_AndroidJniCacheInitialized = false;
            s_AndroidJniFastPathReady = false;
            s_UnityPlayerClass?.Dispose();
            s_UnityPlayerClass = null;
            s_VisibleRect?.Dispose();
            s_VisibleRect = null;
            s_FieldCurrentActivity = IntPtr.Zero;
            s_MethodGetWindow = IntPtr.Zero;
            s_MethodGetDecorView = IntPtr.Zero;
            s_MethodGetHeight = IntPtr.Zero;
            s_MethodGetRootWindowInsets = IntPtr.Zero;
            s_MethodGetInsets = IntPtr.Zero;
            s_FieldInsetsBottom = IntPtr.Zero;
            s_MethodGetVisibleDisplayFrame = IntPtr.Zero;
            s_FieldRectBottom = IntPtr.Zero;
#endif
        }

        public int TickSlotIndex { get; set; } = -1;

        public int SafeGraphemeLimit
        {
            get => m_SafeGraphemeLimit;
            set
            {
                m_SafeGraphemeLimit = Mathf.Max(0, value);
                SyncNativeCharacterLimit();
                EnforceGraphemeLimitOnCurrentText();
            }
        }

        public ZMLengthCountMode LengthCountMode
        {
            get => m_CountMode;
            set
            {
                m_CountMode = value;
                EnforceGraphemeLimitOnCurrentText();
            }
        }

        public bool EnableKeyboardAvoidance
        {
            get => m_EnableKeyboardAvoidance;
            set
            {
                if (m_EnableKeyboardAvoidance == value) return;
                m_EnableKeyboardAvoidance = value;
                if (!m_EnableKeyboardAvoidance)
                {
                    BeginSmoothReturn();
                }
                else if (isFocused)
                {
                    StartKeyboardMonitoring();
                }
            }
        }

        public RectTransform AvoidanceTarget
        {
            get => m_AvoidanceTarget;
            set
            {
                if (ReferenceEquals(m_AvoidanceTarget, value)) return;
                bool wasMonitoring = m_AvoidancePhase == AvoidancePhase.Monitoring;
                StopKeyboardMonitoringImmediate();
                m_AvoidanceTarget = value;
                if (wasMonitoring && isFocused && m_EnableKeyboardAvoidance)
                {
                    StartKeyboardMonitoring();
                }
            }
        }

        public float KeyboardExtraPadding
        {
            get => m_KeyboardExtraPadding;
            set => m_KeyboardExtraPadding = Mathf.Max(0f, value);
        }

        public float AvoidanceTweenDuration
        {
            get => m_AvoidanceTweenDuration;
            set => m_AvoidanceTweenDuration = Mathf.Max(0f, value);
        }

        public float CurrentAvoidanceShiftY
        {
            get
            {
                if (m_ActiveAvoidanceTarget != null
                    && s_TargetStates.TryGetValue(m_ActiveAvoidanceTarget, out TargetAvoidanceState state)
                    && ReferenceEquals(state.ActiveOwner, this)
                    && !float.IsNaN(state.CurrentShiftY))
                {
                    return state.CurrentShiftY;
                }
                return 0f;
            }
        }

        protected override void Awake()
        {
            base.Awake();
            SyncNativeCharacterLimit();
            onValueChanged.AddListener(HandleValueChanged);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            SyncNativeCharacterLimit();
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
            StopKeyboardMonitoringImmediate();
            base.OnDisable();
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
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

        protected override void OnDestroy()
        {
            onValueChanged.RemoveListener(HandleValueChanged);
            StopKeyboardMonitoringImmediate();
            base.OnDestroy();
        }

        public override void OnSelect(BaseEventData eventData)
        {
            base.OnSelect(eventData);
            if (m_EnableKeyboardAvoidance && IsActive() && IsInteractable())
            {
                StartKeyboardMonitoring();
            }
        }

        public override void OnPointerClick(PointerEventData eventData)
        {
            bool isLeftClick = eventData == null || eventData.button == PointerEventData.InputButton.Left;
            if (isLeftClick && isFocused && m_KeyboardDismissedBySystem)
            {
                // System IME was dismissed (e.g. Android down-arrow) while TMP_InputField retained stale focus.
                // Deactivate before base.OnPointerClick so ActivateInputField() cleanly re-opens the OS keyboard.
                DeactivateInputField(clearSelection: false);
            }

            base.OnPointerClick(eventData);

            if (isLeftClick && m_EnableKeyboardAvoidance && IsActive() && IsInteractable())
            {
                m_KeyboardDismissedBySystem = false;
                if (m_AvoidancePhase != AvoidancePhase.Monitoring)
                {
                    StartKeyboardMonitoring();
                }
                else
                {
                    m_PendingFocusGraceFrames = Mathf.Max(m_PendingFocusGraceFrames, PendingFocusGraceMinFrames);
                    m_PendingFocusGraceElapsed = 0f;
                }
            }
        }

        public override void OnDeselect(BaseEventData eventData)
        {
            base.OnDeselect(eventData);
            BeginSmoothReturn();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            m_KeyboardVisibleSince = -1f;
            m_KeyboardOpenedInSession = false;
            m_ZeroHeightConsecutiveFrames = 0;

            if (pauseStatus)
            {
                if (m_AvoidancePhase != AvoidancePhase.Idle)
                {
                    StopKeyboardMonitoringImmediate();
                }
            }
            else if (isActiveAndEnabled && isFocused && m_EnableKeyboardAvoidance)
            {
                StartKeyboardMonitoring();
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && isActiveAndEnabled && isFocused && m_EnableKeyboardAvoidance
                && m_AvoidancePhase != AvoidancePhase.Monitoring)
            {
                StartKeyboardMonitoring();
            }
        }

        // =========================================================================
        // Grapheme-Safe Public APIs
        // =========================================================================

        /// <summary>
        /// Returns the current text length measured in visual Grapheme Clusters (or weighted display units).
        /// </summary>
        public int GetGraphemeCount()
        {
            string current = text;
            if (string.IsNullOrEmpty(current)) return 0;
            return ZMEmojiPreprocessor.CountUnits(current.AsSpan(), m_CountMode);
        }

        /// <summary>
        /// Pure deterministic sanitizer clamping any string to <see cref="SafeGraphemeLimit"/> without ever
        /// splitting UTF-16 surrogate pairs, variation selectors, or ZWJ Emoji clusters.
        /// </summary>
        public string SanitizeAndClampText(string rawText)
        {
            if (string.IsNullOrEmpty(rawText)) return string.Empty;
            if (m_SafeGraphemeLimit <= 0) return rawText;
            return ZMEmojiPreprocessor.SafeTruncate(rawText, m_SafeGraphemeLimit, m_CountMode);
        }

        /// <summary>
        /// Safely assigns text clamped to <see cref="SafeGraphemeLimit"/> without producing orphaned surrogates.
        /// </summary>
        public void SetTextSafe(string newText)
        {
            string clamped = SanitizeAndClampText(newText);
            m_SuppressValueClamp = true;
            try
            {
                text = clamped;
            }
            finally
            {
                m_SuppressValueClamp = false;
            }
        }

        /// <summary>
        /// Safely inserts a string (such as a multi-char Emoji from <see cref="ZMEmojiPicker"/>) at the current caret
        /// while enforcing <see cref="SafeGraphemeLimit"/> and keeping the caret on a valid grapheme boundary.
        /// </summary>
        public void InsertTextAtCaret(string insertion)
        {
            if (string.IsNullOrEmpty(insertion)) return;

            string current = text ?? string.Empty;
            int caret = Mathf.Clamp(stringPosition, 0, current.Length);
            int anchor = Mathf.Clamp(selectionStringAnchorPosition, 0, current.Length);
            int start = Mathf.Min(caret, anchor);
            int end = Mathf.Max(caret, anchor);

            // Guard against caret landing in the middle of a surrogate pair
            if (start > 0 && start < current.Length && char.IsLowSurrogate(current[start]))
            {
                start--;
            }
            if (end > 0 && end < current.Length && char.IsLowSurrogate(current[end]))
            {
                end++;
            }

            string prefix = current.Substring(0, start);
            string suffix = current.Substring(end);

            if (m_SafeGraphemeLimit > 0)
            {
                int remainingUnits = m_SafeGraphemeLimit
                    - ZMEmojiPreprocessor.CountUnits(prefix.AsSpan(), m_CountMode)
                    - ZMEmojiPreprocessor.CountUnits(suffix.AsSpan(), m_CountMode);

                if (remainingUnits <= 0) return;
                insertion = ZMEmojiPreprocessor.SafeTruncate(insertion, remainingUnits, m_CountMode);
                if (string.IsNullOrEmpty(insertion)) return;
            }

            string combined = prefix + insertion + suffix;
            SetTextSafe(combined);

            int nextCaret = Mathf.Min(text.Length, prefix.Length + insertion.Length);
            stringPosition = nextCaret;
            selectionStringAnchorPosition = nextCaret;
            selectionStringFocusPosition = nextCaret;
        }

        // =========================================================================
        // On-Demand Soft Keyboard Anti-Occlusion (Zero Persistent Update)
        // =========================================================================

        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            if (m_AvoidancePhase == AvoidancePhase.Idle)
            {
                ZMUITickManager.Unregister(this);
                return;
            }

            RectTransform target = m_ActiveAvoidanceTarget;
            if (target == null
                || !s_TargetStates.TryGetValue(target, out TargetAvoidanceState state)
                || !ReferenceEquals(state.ActiveOwner, this))
            {
                StopKeyboardMonitoringImmediate();
                return;
            }

            float rawDt = unscaledDeltaTime > 0f ? unscaledDeltaTime : deltaTime;
            float dt = Mathf.Clamp(rawDt, 0f, 0.1f);

            if (m_AvoidancePhase == AvoidancePhase.Returning || !m_EnableKeyboardAvoidance)
            {
                StepTargetShiftSmooth(target, state, 0f, dt);
                if (Mathf.Abs(state.CurrentShiftY) < ShiftSnapEpsilon)
                {
                    FinishReturnToRest(target, state);
                }
                return;
            }

            if (!isFocused)
            {
                bool stillSelected = EventSystem.current != null
                    && EventSystem.current.currentSelectedGameObject == gameObject;

                if (m_PendingFocusGraceFrames > 0)
                {
                    m_PendingFocusGraceFrames--;
                }
                m_PendingFocusGraceElapsed += dt;

                if (stillSelected
                    || m_PendingFocusGraceFrames > 0
                    || m_PendingFocusGraceElapsed < PendingFocusGraceDurationSeconds)
                {
                    // Keep monitoring alive during cold-start focus / IME bind delay without snapping.
                    if (Mathf.Abs(state.CurrentShiftY) >= ShiftSnapEpsilon)
                    {
                        StepTargetShiftSmooth(target, state, state.TargetShiftY, dt);
                    }
                    return;
                }

                BeginSmoothReturn();
                if (m_AvoidancePhase == AvoidancePhase.Returning)
                {
                    StepTargetShiftSmooth(target, state, 0f, dt);
                    if (Mathf.Abs(state.CurrentShiftY) < ShiftSnapEpsilon)
                    {
                        FinishReturnToRest(target, state);
                    }
                }
                return;
            }

            m_PendingFocusGraceFrames = 0;
            m_PendingFocusGraceElapsed = 0f;

            Rect keyboardScreenRect = ResolveActiveKeyboardScreenRect();
            float measuredHeightPx = keyboardScreenRect.height;

            bool usingCustomProvider = CustomKeyboardRectProvider != null || CustomKeyboardHeightProvider != null;
            float openThresholdPx = usingCustomProvider ? 1f : KeyboardOpenedThresholdPx;

            if (measuredHeightPx >= openThresholdPx)
            {
                m_KeyboardOpenedInSession = true;
                m_KeyboardDismissedBySystem = false;
                m_ZeroHeightConsecutiveFrames = 0;
            }
            else if (m_KeyboardOpenedInSession && measuredHeightPx <= 1f)
            {
                m_ZeroHeightConsecutiveFrames++;
                if (m_ZeroHeightConsecutiveFrames >= KeyboardDismissZeroFrameThreshold)
                {
                    // Soft keyboard was closed at the OS level (e.g. Android IME down-arrow or back gesture)
                    // while Unity TMP_InputField still reports isFocused == true.
                    m_KeyboardOpenedInSession = false;
                    m_KeyboardDismissedBySystem = true;
                    m_ZeroHeightConsecutiveFrames = 0;
                    m_KeyboardVisibleSince = -1f;

                    // On real mobile devices, cleanly release the stale TouchScreenKeyboard handle so a
                    // subsequent tap on the same ZMInput re-opens the OS IME, while smoothly gliding back to 0.
                    if (!usingCustomProvider && TouchScreenKeyboard.isSupported)
                    {
                        DeactivateInputField(clearSelection: false);
                        BeginSmoothReturn();
                        if (m_AvoidancePhase == AvoidancePhase.Returning)
                        {
                            StepTargetShiftSmooth(target, state, 0f, dt);
                            if (Mathf.Abs(state.CurrentShiftY) < ShiftSnapEpsilon)
                            {
                                FinishReturnToRest(target, state);
                            }
                        }
                        return;
                    }
                }
            }

            float desiredShiftY = 0f;
            if (measuredHeightPx > 1f)
            {
                GetUnshiftedInputScreenRect(
                    target,
                    state.OriginalAnchoredPos,
                    out Rect unshiftedInputRect,
                    out float screenPxPerLocalY);

                desiredShiftY = ComputeAvoidanceOffsetYForKeyboardRect(
                    unshiftedInputRect,
                    keyboardScreenRect,
                    m_KeyboardExtraPadding,
                    screenPxPerLocalY,
                    Screen.height);
            }

            StepTargetShiftSmooth(target, state, desiredShiftY, dt);
        }

        private Rect ResolveActiveKeyboardScreenRect()
        {
            if (CustomKeyboardRectProvider != null)
            {
                Rect customRect = CustomKeyboardRectProvider(this);
                return customRect.height > 1f ? customRect : Rect.zero;
            }

            if (CustomKeyboardHeightProvider != null)
            {
                float h = Mathf.Max(0f, CustomKeyboardHeightProvider(this));
                return h > 1f ? new Rect(0f, 0f, Screen.width, h) : Rect.zero;
            }

            return ResolveSoftKeyboardScreenRect();
        }

        /// <summary>
        /// Resolves the active mobile soft keyboard rectangle in Unity bottom-left screen coordinates:
        /// 1) iOS/iPadOS: native <see cref="TouchScreenKeyboard.visible"/> + <see cref="TouchScreenKeyboard.area"/>
        ///    (handles iPhone docked keyboards as well as iPad split/floating keyboards);
        /// 2) Android JNI: per-frame cached <c>WindowInsets.Type.ime()</c> (API 30+) + legacy
        ///    <c>DecorView.getWindowVisibleDisplayFrame</c>; once JNI works, 0px is trusted as truly closed
        ///    and Tier 3 estimation is never allowed to override it;
        /// 3) Last-resort orientation-aware estimation only when native/JNI measurement is unavailable.
        /// </summary>
        private Rect ResolveSoftKeyboardScreenRect()
        {
            bool keyboardOpen = TouchScreenKeyboard.visible
                || (m_SoftKeyboard != null && m_SoftKeyboard.status == TouchScreenKeyboard.Status.Visible);

            float now = Time.unscaledTime;
            if (keyboardOpen)
            {
                if (m_KeyboardVisibleSince < 0f)
                {
                    m_KeyboardVisibleSince = now;
                }
            }
            else
            {
                m_KeyboardVisibleSince = -1f;
            }

#if UNITY_IOS && !UNITY_EDITOR
            if (!keyboardOpen)
            {
                return Rect.zero;
            }

            Rect iosArea = TouchScreenKeyboard.area;
            if (iosArea.height > 1f && (Screen.height <= 1 || iosArea.height < Screen.height * 0.90f))
            {
                return NormalizeNativeKeyboardAreaToScreenRect(
                    iosArea,
                    Screen.width,
                    Screen.height,
                    areaUsesTopLeftOrigin: true);
            }

            return Rect.zero;
#elif UNITY_ANDROID && !UNITY_EDITOR && ZM_UIKIT_ANDROID_JNI
            float jniHeightPx = QueryAndroidKeyboardHeightPx(out bool jniSucceeded);
            bool platformReliable = jniSucceeded || s_AndroidJniVerifiedWorking;

            if (platformReliable)
            {
                if (jniHeightPx > 1f && (Screen.height <= 1 || jniHeightPx < Screen.height * 0.90f))
                {
                    return new Rect(0f, 0f, Screen.width, jniHeightPx);
                }
                return Rect.zero;
            }

            float visibleElapsed = m_KeyboardVisibleSince >= 0f ? (now - m_KeyboardVisibleSince) : 0f;
            float fallbackHeightPx = ResolveKeyboardHeightWithFallback(
                keyboardOpen,
                TouchScreenKeyboard.area,
                0f,
                Screen.width,
                Screen.height,
                visibleElapsed,
                platformMeasurementReliable: false);

            return fallbackHeightPx > 1f
                ? new Rect(0f, 0f, Screen.width, fallbackHeightPx)
                : Rect.zero;
#else
            Rect nativeArea = TouchScreenKeyboard.area;
            if (keyboardOpen
                && nativeArea.height > 1f
                && (Screen.height <= 1 || nativeArea.height < Screen.height * 0.90f))
            {
                return NormalizeNativeKeyboardAreaToScreenRect(
                    nativeArea,
                    Screen.width,
                    Screen.height,
                    areaUsesTopLeftOrigin: true);
            }

            float visibleElapsed = m_KeyboardVisibleSince >= 0f ? (now - m_KeyboardVisibleSince) : 0f;
            float fallbackHeightPx = ResolveKeyboardHeightWithFallback(
                keyboardOpen,
                nativeArea,
                0f,
                Screen.width,
                Screen.height,
                visibleElapsed,
                platformMeasurementReliable: false);

            return fallbackHeightPx > 1f
                ? new Rect(0f, 0f, Screen.width, fallbackHeightPx)
                : Rect.zero;
#endif
        }

        /// <summary>
        /// Pure deterministic 3-tier soft keyboard height resolver combining Unity native area,
        /// platform JNI height, and a last-resort orientation-aware fallback estimation.
        /// When <paramref name="platformMeasurementReliable"/> is <c>true</c> (e.g., Android JNI
        /// <c>WindowInsets</c> succeeded or iOS native <c>TouchScreenKeyboard.area</c> is authoritative),
        /// a measured <c>0</c> height is trusted as genuinely closed and Tier 3 estimation is never triggered.
        /// </summary>
        public static float ResolveKeyboardHeightWithFallback(
            bool keyboardVisible,
            Rect nativeKeyboardArea,
            float platformMeasuredHeightPx,
            float screenWidth,
            float screenHeight,
            float visibleElapsedSeconds,
            float fallbackDelaySeconds = 0.20f,
            bool platformMeasurementReliable = false)
        {
            float maxValidHeight = screenHeight > 1f ? screenHeight * 0.90f : float.MaxValue;

            if (keyboardVisible)
            {
                float areaHeight = nativeKeyboardArea.height > 1f
                    ? nativeKeyboardArea.height
                    : nativeKeyboardArea.yMax;
                if (areaHeight > 1f && areaHeight < maxValidHeight)
                {
                    return areaHeight;
                }
            }

            if (platformMeasuredHeightPx > 1f && platformMeasuredHeightPx < maxValidHeight)
            {
                return platformMeasuredHeightPx;
            }

            if (platformMeasurementReliable)
            {
                return 0f;
            }

            if (keyboardVisible && screenHeight > 1f && visibleElapsedSeconds >= fallbackDelaySeconds)
            {
                bool isLandscape = screenWidth >= screenHeight;
                float ratio = isLandscape ? 0.48f : 0.38f;
                return screenHeight * ratio;
            }

            return 0f;
        }

        /// <summary>
        /// Normalizes Unity's <see cref="TouchScreenKeyboard.area"/> rectangle (top-left origin on iOS/iPadOS
        /// or bottom-left origin) into Unity bottom-left screen coordinates suitable for overlap testing against
        /// <see cref="RectTransformUtility.WorldToScreenPoint"/> bounds.
        /// </summary>
        public static Rect NormalizeNativeKeyboardAreaToScreenRect(
            Rect nativeKeyboardArea,
            float screenWidth,
            float screenHeight,
            bool areaUsesTopLeftOrigin = true)
        {
            if (nativeKeyboardArea.height <= 1f) return Rect.zero;
            if (screenHeight > 1f && nativeKeyboardArea.height >= screenHeight * 0.90f) return Rect.zero;

            bool isFullWidthDocked = nativeKeyboardArea.width <= 1f
                || screenWidth <= 1f
                || nativeKeyboardArea.width >= screenWidth * 0.85f;

            if (isFullWidthDocked)
            {
                float width = screenWidth > 1f ? screenWidth : nativeKeyboardArea.width;
                // Handle both bottom-left docked rects (y ~= 0) and top-left docked/raised-split rects.
                if (!areaUsesTopLeftOrigin || screenHeight <= 1f || nativeKeyboardArea.y <= 1f)
                {
                    float yBottom = nativeKeyboardArea.y <= 1f ? 0f : Mathf.Max(0f, nativeKeyboardArea.y);
                    return new Rect(0f, yBottom, width, nativeKeyboardArea.height);
                }

                float flippedBottom = Mathf.Clamp(
                    screenHeight - (nativeKeyboardArea.y + nativeKeyboardArea.height),
                    0f,
                    screenHeight);
                return new Rect(0f, flippedBottom, width, nativeKeyboardArea.height);
            }

            // Narrower floating keyboard (e.g. iPadOS floating keyboard)
            if (areaUsesTopLeftOrigin && screenHeight > 1f)
            {
                float flippedBottom = Mathf.Clamp(
                    screenHeight - (nativeKeyboardArea.y + nativeKeyboardArea.height),
                    0f,
                    screenHeight);
                return new Rect(nativeKeyboardArea.x, flippedBottom, nativeKeyboardArea.width, nativeKeyboardArea.height);
            }

            return nativeKeyboardArea;
        }

        /// <summary>
        /// Pure deterministic 2D occlusion solver computing the required Canvas local Y shift to uncover
        /// <paramref name="unshiftedInputScreenRect"/> from <paramref name="keyboardScreenRectBottomLeft"/>
        /// (both in Unity bottom-left screen coordinates). Supports docked keyboards and iPad floating/split
        /// keyboards: returns 0 when the keyboard does not overlap the input horizontally or sits above it.
        /// </summary>
        public static float ComputeAvoidanceOffsetYForKeyboardRect(
            Rect unshiftedInputScreenRect,
            Rect keyboardScreenRectBottomLeft,
            float extraPadding,
            float canvasScaleFactor,
            float screenHeight = 0f)
        {
            if (keyboardScreenRectBottomLeft.height <= 1f) return 0f;

            // For floating keyboards (narrower than full screen), verify horizontal overlap first.
            if (unshiftedInputScreenRect.width > 0.5f && keyboardScreenRectBottomLeft.width > 0.5f)
            {
                if (unshiftedInputScreenRect.xMax <= keyboardScreenRectBottomLeft.xMin
                    || unshiftedInputScreenRect.xMin >= keyboardScreenRectBottomLeft.xMax)
                {
                    return 0f;
                }
            }

            // If a floating/split keyboard sits strictly above the input field, it does not occlude the input.
            if (unshiftedInputScreenRect.height > 0.5f
                && keyboardScreenRectBottomLeft.yMin >= unshiftedInputScreenRect.yMax)
            {
                return 0f;
            }

            float desiredShiftY = ComputeAvoidanceOffsetY(
                unshiftedInputScreenRect.yMin,
                keyboardScreenRectBottomLeft.yMax,
                extraPadding,
                canvasScaleFactor);

            if (desiredShiftY > 0f
                && screenHeight > 1f
                && unshiftedInputScreenRect.yMax > 0f
                && unshiftedInputScreenRect.yMax < screenHeight)
            {
                float scale = canvasScaleFactor > 0.001f ? canvasScaleFactor : 1f;
                float maxSafeShiftLocal = Mathf.Max(0f, screenHeight - unshiftedInputScreenRect.yMax) / scale;
                if (desiredShiftY > maxSafeShiftLocal)
                {
                    desiredShiftY = maxSafeShiftLocal;
                }
            }

            return desiredShiftY;
        }

#if UNITY_ANDROID && !UNITY_EDITOR && ZM_UIKIT_ANDROID_JNI
        private static int GetAndroidSdkInt()
        {
            if (s_AndroidSdkInt >= 0) return s_AndroidSdkInt;
            try
            {
                using (var versionClass = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    s_AndroidSdkInt = versionClass.GetStatic<int>("SDK_INT");
                }
            }
            catch
            {
                s_AndroidSdkInt = 0;
            }
            return s_AndroidSdkInt;
        }

        private static int GetAndroidImeInsetType()
        {
            if (s_AndroidImeInsetType >= 0) return s_AndroidImeInsetType;
            try
            {
                using (var typeClass = new AndroidJavaClass("android.view.WindowInsets$Type"))
                {
                    s_AndroidImeInsetType = typeClass.CallStatic<int>("ime");
                }
            }
            catch
            {
                s_AndroidImeInsetType = 0;
            }
            return s_AndroidImeInsetType;
        }

        private static IntPtr LookupAndroidMethod(string className, string methodName, string signature)
        {
            IntPtr cls = IntPtr.Zero;
            try
            {
                cls = AndroidJNI.FindClass(className);
                if (cls == IntPtr.Zero) return IntPtr.Zero;
                IntPtr id = AndroidJNI.GetMethodID(cls, methodName, signature);
                if (AndroidJNI.ExceptionOccurred() != IntPtr.Zero)
                {
                    AndroidJNI.ExceptionClear();
                    return IntPtr.Zero;
                }
                return id;
            }
            catch
            {
                if (AndroidJNI.ExceptionOccurred() != IntPtr.Zero) AndroidJNI.ExceptionClear();
                return IntPtr.Zero;
            }
            finally
            {
                if (cls != IntPtr.Zero) AndroidJNI.DeleteLocalRef(cls);
            }
        }

        private static IntPtr LookupAndroidField(string className, string fieldName, string signature)
        {
            IntPtr cls = IntPtr.Zero;
            try
            {
                cls = AndroidJNI.FindClass(className);
                if (cls == IntPtr.Zero) return IntPtr.Zero;
                IntPtr id = AndroidJNI.GetFieldID(cls, fieldName, signature);
                if (AndroidJNI.ExceptionOccurred() != IntPtr.Zero)
                {
                    AndroidJNI.ExceptionClear();
                    return IntPtr.Zero;
                }
                return id;
            }
            catch
            {
                if (AndroidJNI.ExceptionOccurred() != IntPtr.Zero) AndroidJNI.ExceptionClear();
                return IntPtr.Zero;
            }
            finally
            {
                if (cls != IntPtr.Zero) AndroidJNI.DeleteLocalRef(cls);
            }
        }

        private static void EnsureAndroidJniCache()
        {
            if (s_AndroidJniCacheInitialized) return;
            s_AndroidJniCacheInitialized = true;

            try
            {
                int sdk = GetAndroidSdkInt();
                if (sdk >= 30)
                {
                    GetAndroidImeInsetType();
                }

                s_UnityPlayerClass = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                s_VisibleRect = new AndroidJavaObject("android.graphics.Rect");

                IntPtr unityPlayerRawClass = s_UnityPlayerClass.GetRawClass();
                if (unityPlayerRawClass != IntPtr.Zero)
                {
                    s_FieldCurrentActivity = AndroidJNI.GetStaticFieldID(
                        unityPlayerRawClass,
                        "currentActivity",
                        "Landroid/app/Activity;");
                    if (AndroidJNI.ExceptionOccurred() != IntPtr.Zero)
                    {
                        AndroidJNI.ExceptionClear();
                        s_FieldCurrentActivity = IntPtr.Zero;
                    }
                }

                s_MethodGetWindow = LookupAndroidMethod("android/app/Activity", "getWindow", "()Landroid/view/Window;");
                s_MethodGetDecorView = LookupAndroidMethod("android/view/Window", "getDecorView", "()Landroid/view/View;");
                s_MethodGetHeight = LookupAndroidMethod("android/view/View", "getHeight", "()I");
                s_MethodGetVisibleDisplayFrame = LookupAndroidMethod(
                    "android/view/View",
                    "getWindowVisibleDisplayFrame",
                    "(Landroid/graphics/Rect;)V");
                s_FieldRectBottom = LookupAndroidField("android/graphics/Rect", "bottom", "I");

                if (sdk >= 30 && s_AndroidImeInsetType != 0)
                {
                    s_MethodGetRootWindowInsets = LookupAndroidMethod(
                        "android/view/View",
                        "getRootWindowInsets",
                        "()Landroid/view/WindowInsets;");
                    s_MethodGetInsets = LookupAndroidMethod(
                        "android/view/WindowInsets",
                        "getInsets",
                        "(I)Landroid/graphics/Insets;");
                    s_FieldInsetsBottom = LookupAndroidField("android/graphics/Insets", "bottom", "I");
                }

                s_AndroidJniFastPathReady = s_FieldCurrentActivity != IntPtr.Zero
                    && s_MethodGetWindow != IntPtr.Zero
                    && s_MethodGetDecorView != IntPtr.Zero
                    && s_MethodGetHeight != IntPtr.Zero;
            }
            catch
            {
                if (AndroidJNI.ExceptionOccurred() != IntPtr.Zero) AndroidJNI.ExceptionClear();
                s_AndroidJniFastPathReady = false;
            }
        }

        private static float QueryAndroidKeyboardHeightPx(out bool jniSucceeded)
        {
            jniSucceeded = false;
            EnsureAndroidJniCache();
            if (!s_AndroidJniFastPathReady || s_UnityPlayerClass == null) return 0f;

            IntPtr activity = IntPtr.Zero;
            IntPtr window = IntPtr.Zero;
            IntPtr decorView = IntPtr.Zero;
            IntPtr rootInsets = IntPtr.Zero;
            IntPtr imeInsets = IntPtr.Zero;

            try
            {
                IntPtr unityPlayerRawClass = s_UnityPlayerClass.GetRawClass();
                if (unityPlayerRawClass == IntPtr.Zero) return 0f;

                activity = AndroidJNI.GetStaticObjectField(unityPlayerRawClass, s_FieldCurrentActivity);
                if (activity == IntPtr.Zero) return 0f;

                window = AndroidJNI.CallObjectMethod(activity, s_MethodGetWindow, s_EmptyJniArgs);
                if (window == IntPtr.Zero) return 0f;

                decorView = AndroidJNI.CallObjectMethod(window, s_MethodGetDecorView, s_EmptyJniArgs);
                if (decorView == IntPtr.Zero) return 0f;

                int screenHeight = Screen.height;
                int decorHeight = AndroidJNI.CallIntMethod(decorView, s_MethodGetHeight, s_EmptyJniArgs);
                int baseHeight = decorHeight > 0 ? decorHeight : screenHeight;
                if (baseHeight <= 0 || screenHeight <= 0) return 0f;

                float viewToScreenScale = (float)screenHeight / baseHeight;
                float bestHeightPx = 0f;
                bool measuredImeInset = false;
                bool measuredAnySource = false;

                // Tier 1: Android 11+ (API 30+) WindowInsets.Type.ime().bottom
                // Returns live per-frame interpolated height during IME slide-in/out and exact 0 when hidden.
                if (s_AndroidSdkInt >= 30
                    && s_AndroidImeInsetType != 0
                    && s_MethodGetRootWindowInsets != IntPtr.Zero
                    && s_MethodGetInsets != IntPtr.Zero
                    && s_FieldInsetsBottom != IntPtr.Zero)
                {
                    rootInsets = AndroidJNI.CallObjectMethod(decorView, s_MethodGetRootWindowInsets, s_EmptyJniArgs);
                    if (rootInsets != IntPtr.Zero)
                    {
                        s_IntJniArg[0].i = s_AndroidImeInsetType;
                        imeInsets = AndroidJNI.CallObjectMethod(rootInsets, s_MethodGetInsets, s_IntJniArg);
                        if (imeInsets != IntPtr.Zero)
                        {
                            int imeBottomViewPx = AndroidJNI.GetIntField(imeInsets, s_FieldInsetsBottom);
                            measuredImeInset = true;
                            measuredAnySource = true;
                            if (imeBottomViewPx > 0)
                            {
                                bestHeightPx = imeBottomViewPx * viewToScreenScale;
                                s_AndroidImeInsetEverNonZero = true;
                            }
                        }
                    }
                }

                // Tier 2: Legacy API 24-29 / fallback via DecorView.getWindowVisibleDisplayFrame.
                // Once WindowInsets.Type.ime() has reported a real non-zero height on API 30+, avoid
                // letting coarse VisibleDisplayFrame hold back WindowInsets' smooth per-frame descent.
                bool shouldQueryVisibleFrame = (!measuredImeInset || !s_AndroidImeInsetEverNonZero)
                    && s_VisibleRect != null
                    && s_MethodGetVisibleDisplayFrame != IntPtr.Zero
                    && s_FieldRectBottom != IntPtr.Zero;

                if (shouldQueryVisibleFrame)
                {
                    IntPtr rectRaw = s_VisibleRect.GetRawObject();
                    if (rectRaw != IntPtr.Zero)
                    {
                        s_ObjJniArg[0].l = rectRaw;
                        AndroidJNI.CallVoidMethod(decorView, s_MethodGetVisibleDisplayFrame, s_ObjJniArg);
                        int visibleBottom = AndroidJNI.GetIntField(rectRaw, s_FieldRectBottom);
                        measuredAnySource = true;
                        int occludedViewPx = baseHeight - visibleBottom;
                        float frameHeightPx = occludedViewPx > 0 ? occludedViewPx * viewToScreenScale : 0f;
                        // Ignore small status/navigation/gesture bar insets (< 12% screen height)
                        if (frameHeightPx > screenHeight * 0.12f && frameHeightPx > bestHeightPx)
                        {
                            bestHeightPx = frameHeightPx;
                        }
                    }
                }

                if (AndroidJNI.ExceptionOccurred() != IntPtr.Zero)
                {
                    AndroidJNI.ExceptionClear();
                    return 0f;
                }

                if (measuredAnySource)
                {
                    jniSucceeded = true;
                    s_AndroidJniVerifiedWorking = true;
                }

                return bestHeightPx < screenHeight * 0.90f ? bestHeightPx : 0f;
            }
            catch
            {
                if (AndroidJNI.ExceptionOccurred() != IntPtr.Zero) AndroidJNI.ExceptionClear();
                return 0f;
            }
            finally
            {
                if (imeInsets != IntPtr.Zero) AndroidJNI.DeleteLocalRef(imeInsets);
                if (rootInsets != IntPtr.Zero) AndroidJNI.DeleteLocalRef(rootInsets);
                if (decorView != IntPtr.Zero) AndroidJNI.DeleteLocalRef(decorView);
                if (window != IntPtr.Zero) AndroidJNI.DeleteLocalRef(window);
                if (activity != IntPtr.Zero) AndroidJNI.DeleteLocalRef(activity);
            }
        }
#endif

        /// <summary>
        /// Resolves a safe <see cref="RectTransform"/> to shift upward when the mobile soft keyboard opens.
        /// Automatically climbs past any active parent <see cref="LayoutGroup"/> (which would otherwise overwrite
        /// <c>anchoredPosition</c> on layout rebuild) and, when <paramref name="configuredTarget"/> is null,
        /// climbs above any <see cref="ScrollRect"/>, <see cref="Mask"/>, or <see cref="RectMask2D"/> clipping
        /// ancestors without ever selecting the root <see cref="Canvas"/>.
        /// </summary>
        public static RectTransform ResolveSafeAvoidanceTarget(RectTransform configuredTarget, Transform inputTransform)
        {
            if (configuredTarget != null)
            {
                if (IsRootCanvas(configuredTarget)) return null;

                RectTransform candidate = configuredTarget;
                while (IsControlledByParentLayoutGroup(candidate))
                {
                    RectTransform parentRt = candidate.parent as RectTransform;
                    if (parentRt == null || IsRootCanvas(parentRt)) break;
                    candidate = parentRt;
                }
                return candidate;
            }

            if (inputTransform == null) return null;

            RectTransform fallbackCandidate = null;
            Transform cursor = inputTransform.parent != null && !IsRootCanvas(inputTransform.parent as RectTransform)
                ? inputTransform.parent
                : inputTransform;

            while (cursor != null)
            {
                RectTransform rt = cursor as RectTransform;
                if (rt == null || IsRootCanvas(rt)) break;

                fallbackCandidate = rt;
                if (!IsControlledByParentLayoutGroup(rt) && !IsInsideClippingOrScrollAncestor(rt))
                {
                    return rt;
                }

                cursor = cursor.parent;
            }

            return fallbackCandidate;
        }

        private static bool IsRootCanvas(RectTransform rt)
        {
            if (rt == null) return false;
            Canvas c = rt.GetComponent<Canvas>();
            return c != null && c.isRootCanvas;
        }

        private static bool IsControlledByParentLayoutGroup(RectTransform rt)
        {
            if (rt == null || rt.parent == null) return false;
            ILayoutIgnorer ignorer = rt.GetComponent<ILayoutIgnorer>();
            if (ignorer != null && ignorer.ignoreLayout) return false;

            LayoutGroup parentLayout = rt.parent.GetComponent<LayoutGroup>();
            return parentLayout != null && parentLayout.isActiveAndEnabled;
        }

        private static bool IsInsideClippingOrScrollAncestor(RectTransform candidate)
        {
            Transform p = candidate != null ? candidate.parent : null;
            while (p != null)
            {
                if (IsRootCanvas(p as RectTransform)) break;

                RectMask2D rectMask = p.GetComponent<RectMask2D>();
                if (rectMask != null && rectMask.isActiveAndEnabled) return true;

                Mask mask = p.GetComponent<Mask>();
                if (mask != null && mask.isActiveAndEnabled) return true;

                ScrollRect scroll = p.GetComponent<ScrollRect>();
                if (scroll != null && scroll.isActiveAndEnabled) return true;

                p = p.parent;
            }
            return false;
        }

        /// <summary>
        /// Pure deterministic math helper converting screen-space keyboard overlap into Canvas local Y shift.
        /// </summary>
        public static float ComputeAvoidanceOffsetY(
            float inputBottomScreenY,
            float keyboardTopScreenY,
            float extraPadding,
            float canvasScaleFactor)
        {
            float overlapScreenPx = (keyboardTopScreenY + Mathf.Max(0f, extraPadding)) - inputBottomScreenY;
            if (overlapScreenPx <= 0f) return 0f;
            float scale = canvasScaleFactor > 0.001f ? canvasScaleFactor : 1f;
            return overlapScreenPx / scale;
        }

        public void OnWindowVisibilityChanged(bool isVisible, ZMVisibilityReason reason)
        {
            if (!isVisible)
            {
                DeactivateInputField();
                StopKeyboardMonitoringImmediate();
            }
        }

        private void SyncNativeCharacterLimit()
        {
            // Disable TMP's native UTF-16 charLimit when SafeGraphemeLimit is active so TMP never cuts surrogates.
            if (m_SafeGraphemeLimit > 0 && characterLimit != 0)
            {
                characterLimit = 0;
            }
        }

        private void HandleValueChanged(string currentText)
        {
            if (m_SuppressValueClamp || m_SafeGraphemeLimit <= 0 || string.IsNullOrEmpty(currentText))
            {
                return;
            }

            string clamped = ZMEmojiPreprocessor.SafeTruncate(currentText, m_SafeGraphemeLimit, m_CountMode);
            if (!string.Equals(clamped, currentText, StringComparison.Ordinal))
            {
                m_SuppressValueClamp = true;
                try
                {
                    SetTextWithoutNotify(clamped);
                    int clampedPos = Mathf.Min(stringPosition, clamped.Length);
                    stringPosition = clampedPos;
                    selectionStringAnchorPosition = clampedPos;
                    selectionStringFocusPosition = clampedPos;
                    ForceLabelUpdate();
                }
                finally
                {
                    m_SuppressValueClamp = false;
                }
            }
        }

        private void EnforceGraphemeLimitOnCurrentText()
        {
            if (m_SafeGraphemeLimit <= 0 || string.IsNullOrEmpty(text)) return;
            HandleValueChanged(text);
        }

        private void StartKeyboardMonitoring()
        {
            if (!m_EnableKeyboardAvoidance) return;

            RectTransform target = ResolveSafeAvoidanceTarget(m_AvoidanceTarget, transform);
            if (target == null) return;

            if (m_ActiveAvoidanceTarget != null && !ReferenceEquals(m_ActiveAvoidanceTarget, target))
            {
                StopKeyboardMonitoringImmediate();
            }

            AcquireTargetState(target);
            m_KeyboardVisibleSince = -1f;
            m_PendingFocusGraceFrames = PendingFocusGraceMinFrames;
            m_PendingFocusGraceElapsed = 0f;
            m_KeyboardOpenedInSession = false;
            m_KeyboardDismissedBySystem = false;
            m_ZeroHeightConsecutiveFrames = 0;
            m_AvoidancePhase = AvoidancePhase.Monitoring;
            ZMUITickManager.Register(this);
        }

        /// <summary>
        /// Transitions the avoidance panel into a smooth critically-damped glide back to its original position,
        /// keeping <see cref="ZMUITickManager"/> active until the shift cleanly settles to 0.
        /// </summary>
        private void BeginSmoothReturn()
        {
            m_KeyboardVisibleSince = -1f;
            m_PendingFocusGraceFrames = 0;
            m_PendingFocusGraceElapsed = 0f;
            m_KeyboardOpenedInSession = false;
            m_ZeroHeightConsecutiveFrames = 0;

            RectTransform target = m_ActiveAvoidanceTarget;
            if (target == null
                || !s_TargetStates.TryGetValue(target, out TargetAvoidanceState state)
                || !ReferenceEquals(state.ActiveOwner, this))
            {
                m_ActiveAvoidanceTarget = null;
                m_AvoidancePhase = AvoidancePhase.Idle;
                ZMUITickManager.Unregister(this);
                return;
            }

            if (Mathf.Abs(state.CurrentShiftY) < ShiftSnapEpsilon
                || m_AvoidanceTweenDuration <= 0.0001f
                || !Application.isPlaying)
            {
                FinishReturnToRest(target, state);
                return;
            }

            state.TargetShiftY = 0f;
            m_AvoidancePhase = AvoidancePhase.Returning;
            ZMUITickManager.Register(this);
        }

        private void StopKeyboardMonitoringImmediate()
        {
            m_AvoidancePhase = AvoidancePhase.Idle;
            m_KeyboardVisibleSince = -1f;
            m_PendingFocusGraceFrames = 0;
            m_PendingFocusGraceElapsed = 0f;
            m_KeyboardOpenedInSession = false;
            m_KeyboardDismissedBySystem = false;
            m_ZeroHeightConsecutiveFrames = 0;
            ZMUITickManager.Unregister(this);

            RectTransform target = m_ActiveAvoidanceTarget;
            m_ActiveAvoidanceTarget = null;
            if (target == null) return;

            if (!s_TargetStates.TryGetValue(target, out TargetAvoidanceState state)) return;
            if (!ReferenceEquals(state.ActiveOwner, this)) return;

            target.anchoredPosition = state.OriginalAnchoredPos;
            state.ActiveOwner = null;
            state.CurrentShiftY = 0f;
            state.TargetShiftY = 0f;
            state.VelocityY = 0f;
            s_TargetStates.Remove(target);
        }

        private void FinishReturnToRest(RectTransform target, TargetAvoidanceState state)
        {
            if (target != null)
            {
                target.anchoredPosition = state.OriginalAnchoredPos;
                if (s_TargetStates.TryGetValue(target, out TargetAvoidanceState cur)
                    && ReferenceEquals(cur.ActiveOwner, this))
                {
                    cur.ActiveOwner = null;
                    cur.CurrentShiftY = 0f;
                    cur.TargetShiftY = 0f;
                    cur.VelocityY = 0f;
                    s_TargetStates.Remove(target);
                }
            }

            m_ActiveAvoidanceTarget = null;
            m_AvoidancePhase = AvoidancePhase.Idle;
            ZMUITickManager.Unregister(this);
        }

        private void RelinquishOwnershipWithoutRestore()
        {
            m_AvoidancePhase = AvoidancePhase.Idle;
            m_KeyboardVisibleSince = -1f;
            m_PendingFocusGraceFrames = 0;
            m_PendingFocusGraceElapsed = 0f;
            m_KeyboardOpenedInSession = false;
            m_KeyboardDismissedBySystem = false;
            m_ZeroHeightConsecutiveFrames = 0;
            m_ActiveAvoidanceTarget = null;
            ZMUITickManager.Unregister(this);
        }

        private void AcquireTargetState(RectTransform target)
        {
            if (s_TargetStates.TryGetValue(target, out TargetAvoidanceState existing))
            {
                if (existing.ActiveOwner != null && !ReferenceEquals(existing.ActiveOwner, this))
                {
                    existing.ActiveOwner.RelinquishOwnershipWithoutRestore();
                }

                existing.ActiveOwner = this;
                existing.CurrentShiftY = target.anchoredPosition.y - existing.OriginalAnchoredPos.y;
            }
            else
            {
                s_TargetStates[target] = new TargetAvoidanceState
                {
                    OriginalAnchoredPos = target.anchoredPosition,
                    ActiveOwner = this,
                    CurrentShiftY = 0f,
                    TargetShiftY = 0f,
                    VelocityY = 0f
                };
            }

            m_ActiveAvoidanceTarget = target;
        }

        private void StepTargetShiftSmooth(
            RectTransform target,
            TargetAvoidanceState state,
            float desiredShiftY,
            float dt)
        {
            state.TargetShiftY = desiredShiftY;

            if (m_AvoidanceTweenDuration <= 0.0001f || !Application.isPlaying || dt <= 0f)
            {
                state.CurrentShiftY = desiredShiftY;
                state.VelocityY = 0f;
                target.anchoredPosition = state.OriginalAnchoredPos + new Vector2(0f, desiredShiftY);
                return;
            }

            float diff = desiredShiftY - state.CurrentShiftY;
            if (Mathf.Abs(diff) < ShiftSnapEpsilon && Mathf.Abs(state.VelocityY) < 5f)
            {
                state.CurrentShiftY = desiredShiftY;
                state.VelocityY = 0f;
                target.anchoredPosition = state.OriginalAnchoredPos + new Vector2(0f, desiredShiftY);
                return;
            }

            float smoothTime = Mathf.Clamp(m_AvoidanceTweenDuration * 0.38f, 0.025f, 0.15f);
            float vel = state.VelocityY;
            float nextShift = Mathf.SmoothDamp(
                state.CurrentShiftY,
                desiredShiftY,
                ref vel,
                smoothTime,
                Mathf.Infinity,
                dt);

            if (Mathf.Abs(desiredShiftY - nextShift) < ShiftSnapEpsilon)
            {
                nextShift = desiredShiftY;
                vel = 0f;
            }

            state.CurrentShiftY = nextShift;
            state.VelocityY = vel;
            target.anchoredPosition = state.OriginalAnchoredPos + new Vector2(0f, nextShift);
        }

        private void GetUnshiftedInputScreenRect(
            RectTransform effectiveTarget,
            Vector2 originalTargetAnchoredPos,
            out Rect unshiftedInputScreenRect,
            out float screenPxPerTargetLocalY)
        {
            unshiftedInputScreenRect = Rect.zero;
            screenPxPerTargetLocalY = GetCanvasScaleFactor();

            if (!(transform is RectTransform inputRt)) return;

            Camera cam = ZMVertexChannelPacker.ResolveCanvasCamera(this);
            inputRt.GetWorldCorners(m_WorldCorners);
            Vector3 appliedWorldShift = Vector3.zero;

            if (effectiveTarget != null)
            {
                Transform targetParent = effectiveTarget.parent;
                Vector3 unitUpWorld = targetParent != null
                    ? targetParent.TransformVector(Vector3.up)
                    : Vector3.up;

                Vector2 p0 = RectTransformUtility.WorldToScreenPoint(cam, effectiveTarget.position);
                Vector2 p1 = RectTransformUtility.WorldToScreenPoint(cam, effectiveTarget.position + unitUpWorld);
                float measuredScale = Mathf.Abs(p1.y - p0.y);
                if (measuredScale > 0.001f)
                {
                    screenPxPerTargetLocalY = measuredScale;
                }

                // Subtract current visual shift of effectiveTarget so calculation is always anchored
                // to the unshifted baseline (eliminates feedback-loop oscillation).
                if (transform.IsChildOf(effectiveTarget))
                {
                    float appliedLocalDeltaY = effectiveTarget.anchoredPosition.y - originalTargetAnchoredPos.y;
                    if (Mathf.Abs(appliedLocalDeltaY) > 0.0001f)
                    {
                        appliedWorldShift = unitUpWorld * appliedLocalDeltaY;
                    }
                }
            }

            float minX = float.MaxValue;
            float maxX = float.MinValue;
            float minY = float.MaxValue;
            float maxY = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, m_WorldCorners[i] - appliedWorldShift);
                if (sp.x < minX) minX = sp.x;
                if (sp.x > maxX) maxX = sp.x;
                if (sp.y < minY) minY = sp.y;
                if (sp.y > maxY) maxY = sp.y;
            }

            unshiftedInputScreenRect = Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private float GetCanvasScaleFactor()
        {
            Canvas c = GetComponentInParent<Canvas>();
            if (c == null) return 1f;
            Canvas root = c.rootCanvas != null ? c.rootCanvas : c;
            return root.scaleFactor > 0.001f ? root.scaleFactor : 1f;
        }
    }
}
