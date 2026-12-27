using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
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
        [Tooltip("移动端软键盘弹出遮挡输入框时，需要整体平滑上推的面板 RectTransform。")]
        [SerializeField] private RectTransform m_AvoidanceTarget;
        [SerializeField] private float m_KeyboardExtraPadding = 16f;
        [SerializeField] private float m_AvoidanceTweenDuration = 0.18f;

        private readonly Vector3[] m_WorldCorners = new Vector3[4];
        private ZMWindowVisibilityScope m_VisibilityScope;
        private Vector2 m_OriginalTargetAnchoredPos;
        private bool m_HasCapturedTargetPos;
        private float m_CurrentShiftY;
        private ZMTweenHandle m_AvoidanceTween;
        private bool m_IsMonitoringKeyboard;
        private bool m_SuppressValueClamp;
#if UNITY_ANDROID && !UNITY_EDITOR
        private float m_NextAndroidImePollTime;
        private float m_CachedAndroidKeyboardHeightPx;
#endif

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

        public RectTransform AvoidanceTarget
        {
            get => m_AvoidanceTarget;
            set
            {
                RestoreAvoidanceTarget(immediate: true);
                m_AvoidanceTarget = value;
                m_HasCapturedTargetPos = false;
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
            StopKeyboardMonitoring(restoreImmediately: true);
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
            StopKeyboardMonitoring(restoreImmediately: true);
            base.OnDestroy();
        }

        public override void OnSelect(BaseEventData eventData)
        {
            base.OnSelect(eventData);
            StartKeyboardMonitoring();
        }

        public override void OnDeselect(BaseEventData eventData)
        {
            base.OnDeselect(eventData);
            StopKeyboardMonitoring(restoreImmediately: false);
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
            if (!m_IsMonitoringKeyboard || !m_EnableKeyboardAvoidance || m_AvoidanceTarget == null)
            {
                StopKeyboardMonitoring(restoreImmediately: false);
                return;
            }

            if (!isFocused)
            {
                StopKeyboardMonitoring(restoreImmediately: false);
                return;
            }

            float desiredShiftY = 0f;
            float keyboardTopScreenY = ResolveSoftKeyboardTopScreenY();
            if (keyboardTopScreenY > 1f)
            {
                float inputBottomScreenY = GetInputBottomScreenY();
                float scaleFactor = GetCanvasScaleFactor();
                desiredShiftY = ComputeAvoidanceOffsetY(
                    inputBottomScreenY,
                    keyboardTopScreenY,
                    m_KeyboardExtraPadding,
                    scaleFactor);
            }

            ApplyTargetShiftY(desiredShiftY);
        }

        /// <summary>
        /// Resolves the screen-space Y top edge of the active mobile soft keyboard.
        /// Works around Unity's well-known Android bug where <see cref="TouchScreenKeyboard.area"/> returns (0,0,0,0)
        /// by querying Android <c>DecorView.getWindowVisibleDisplayFrame</c>.
        /// </summary>
        private float ResolveSoftKeyboardTopScreenY()
        {
            bool keyboardOpen = TouchScreenKeyboard.visible
                || (m_SoftKeyboard != null && m_SoftKeyboard.status == TouchScreenKeyboard.Status.Visible);

            if (keyboardOpen)
            {
                Rect keyboardArea = TouchScreenKeyboard.area;
                float areaHeight = keyboardArea.yMax > 0f ? keyboardArea.yMax : keyboardArea.height;
                if (areaHeight > 1f)
                {
                    return areaHeight;
                }
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            // On Android, TouchScreenKeyboard.area frequently reports 0x0 even while IME is open;
            // poll DecorView visible frame every ~0.1s while focused.
            float now = Time.unscaledTime;
            if (now >= m_NextAndroidImePollTime)
            {
                m_NextAndroidImePollTime = now + 0.1f;
                m_CachedAndroidKeyboardHeightPx = QueryAndroidKeyboardHeightPx();
            }
            return m_CachedAndroidKeyboardHeightPx;
#else
            return 0f;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static float QueryAndroidKeyboardHeightPx()
        {
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity == null) return 0f;
                    using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                    using (var decorView = window?.Call<AndroidJavaObject>("getDecorView"))
                    using (var visibleRect = new AndroidJavaObject("android.graphics.Rect"))
                    {
                        if (decorView == null) return 0f;
                        decorView.Call("getWindowVisibleDisplayFrame", visibleRect);
                        int visibleHeight = visibleRect.Call<int>("height");
                        int screenHeight = Screen.height;
                        int occludedPx = screenHeight - visibleHeight;
                        // Ignore small status/navigation bar insets (<15% screen height)
                        return occludedPx > screenHeight * 0.15f ? occludedPx : 0f;
                    }
                }
            }
            catch
            {
                return 0f;
            }
        }
#endif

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
                StopKeyboardMonitoring(restoreImmediately: true);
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
            if (!m_EnableKeyboardAvoidance || m_AvoidanceTarget == null) return;

            if (!m_HasCapturedTargetPos)
            {
                m_OriginalTargetAnchoredPos = m_AvoidanceTarget.anchoredPosition;
                m_HasCapturedTargetPos = true;
            }

            m_IsMonitoringKeyboard = true;
            ZMUITickManager.Register(this);
        }

        private void StopKeyboardMonitoring(bool restoreImmediately)
        {
            m_IsMonitoringKeyboard = false;
#if UNITY_ANDROID && !UNITY_EDITOR
            m_CachedAndroidKeyboardHeightPx = 0f;
            m_NextAndroidImePollTime = 0f;
#endif
            ZMUITickManager.Unregister(this);
            RestoreAvoidanceTarget(restoreImmediately);
        }

        private void ApplyTargetShiftY(float desiredShiftY)
        {
            if (Mathf.Abs(desiredShiftY - m_CurrentShiftY) < 0.5f) return;

            m_CurrentShiftY = desiredShiftY;
            Vector2 targetPos = m_OriginalTargetAnchoredPos + new Vector2(0f, m_CurrentShiftY);

            if (m_AvoidanceTween.IsValid)
            {
                ZMUIKitServices.TweenDriver.Kill(m_AvoidanceTween);
            }

            m_AvoidanceTween = ZMUIKitServices.TweenDriver.AnimateAnchoredPosition(
                m_AvoidanceTarget,
                targetPos,
                m_AvoidanceTweenDuration,
                ZMEaseType.OutCubic,
                ignoreTimeScale: true);
        }

        private void RestoreAvoidanceTarget(bool immediate)
        {
            if (m_AvoidanceTween.IsValid)
            {
                ZMUIKitServices.TweenDriver.Kill(m_AvoidanceTween);
                m_AvoidanceTween = default;
            }

            if (m_AvoidanceTarget == null || !m_HasCapturedTargetPos) return;

            m_CurrentShiftY = 0f;
            if (immediate || !Application.isPlaying)
            {
                m_AvoidanceTarget.anchoredPosition = m_OriginalTargetAnchoredPos;
            }
            else
            {
                m_AvoidanceTween = ZMUIKitServices.TweenDriver.AnimateAnchoredPosition(
                    m_AvoidanceTarget,
                    m_OriginalTargetAnchoredPos,
                    m_AvoidanceTweenDuration,
                    ZMEaseType.OutCubic,
                    ignoreTimeScale: true);
            }
        }

        private float GetInputBottomScreenY()
        {
            if (!(transform is RectTransform rt)) return 0f;
            rt.GetWorldCorners(m_WorldCorners);

            Camera cam = ZMVertexChannelPacker.ResolveCanvasCamera(this);
            Vector2 screenBL = RectTransformUtility.WorldToScreenPoint(cam, m_WorldCorners[0]);
            return screenBL.y;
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
