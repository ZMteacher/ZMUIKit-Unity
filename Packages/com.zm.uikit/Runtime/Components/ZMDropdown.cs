using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// Internal zero-Overdraw outside-click dismiss handler attached to <see cref="ZMDropdown"/>'s full-screen <see cref="ZMEmptyRaycast"/>.
    /// </summary>
    internal sealed class ZMDropdownDismissBackdrop : MonoBehaviour, IPointerDownHandler
    {
        public ZMDropdown Owner;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (Owner != null)
            {
                Owner.Hide();
            }
        }
    }

    /// <summary>
    /// Lightweight click &amp; hover bridge on pooled <see cref="ZMDropdown"/> option rows (zero per-row delegate closure allocations).
    /// </summary>
    internal sealed class ZMDropdownOptionRowBridge : MonoBehaviour,
        IPointerClickHandler,
        IPointerEnterHandler,
        IPointerExitHandler
    {
        public ZMDropdown Owner;
        public int OptionIndex;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && Owner != null)
            {
                Owner.HandleOptionRowClicked(OptionIndex);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Owner != null)
            {
                Owner.HandleOptionRowHover(OptionIndex, true);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (Owner != null)
            {
                Owner.HandleOptionRowHover(OptionIndex, false);
            }
        }
    }

    /// <summary>
    /// Single-pass SDF rounded Dropdown inheriting <see cref="Selectable"/> with:
    /// - Isolated Sub-Canvas (<c>overrideSorting = true</c>, <c>TexCoord1|2|3</c> enabled) + full-screen 0-Overdraw
    ///   <see cref="ZMEmptyRaycast"/> backdrop for zero root-Canvas rebuilds on expand/collapse;
    /// - Automatic bottom-edge detection and upward flip when downward expansion would clip off-screen;
    /// - Internal option-row object pool (zero Instantiate/Destroy churn across repeated toggles or SetOptions);
    /// - Automatic <see cref="ScrollRect"/> + <see cref="RectMask2D"/> scrolling when option count exceeds <see cref="MaxVisibleOptions"/>;
    /// - Smooth <c>0° &lt;-&gt; 180°</c> arrow rotation via <see cref="ZMUITickManager"/> (zero persistent Update()),
    ///   press-scale bounce via <see cref="IUITweenDriver"/>, and decoupled audio via <see cref="IUIAudioPlayer"/>;
    /// - Native full-color Emoji &amp; Arabic RTL support via <see cref="ZMText"/>.
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMDropdown.png")]
#endif
    [DisallowMultipleComponent]
    public class ZMDropdown : Selectable,
        IPointerClickHandler,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerExitHandler,
        ISubmitHandler,
        ICancelHandler,
        IZMTickable,
        IZMWindowVisibilityObserver
    {
        public const int DefaultSubCanvasSortingOrder = 28500;

        [Serializable]
        public sealed class DropdownEvent : UnityEvent<int> { }

        private sealed class OptionRowSlot
        {
            public GameObject Root;
            public RectTransform Rect;
            public ZMImage Background;
            public ZMText Label;
            public ZMImage SelectedIndicator;
            public ZMDropdownOptionRowBridge Bridge;
            public int BoundIndex = -1;
        }

        [SerializeField] private ZMImage m_BackgroundImage;
        [SerializeField] private ZMText m_CaptionText;
        [SerializeField] private RectTransform m_ArrowRect;

        [SerializeField] private List<string> m_Options = new List<string>
        {
            "🔥 极高画质 (60 FPS)",
            "⚡ 流畅画质 (120 FPS)",
            "💚 省电模式 (30 FPS)"
        };
        [SerializeField] private int m_Value;

        [SerializeField] private int m_SortingOrder = DefaultSubCanvasSortingOrder;
        [SerializeField] private int m_MaxVisibleOptions = 6;
        [SerializeField] private float m_OptionItemHeight = 44f;
        [SerializeField] private float m_DropdownGap = 6f;
        [SerializeField] private float m_ScreenPadding = 16f;

        [SerializeField] private float m_PanelCornerRadius = 12f;
        [SerializeField] private Color m_PanelBackgroundColor = new Color(0.067f, 0.102f, 0.173f, 1f);
        [SerializeField] private Color m_PanelOutlineColor = new Color(0.247f, 0.341f, 0.490f, 1f);
        [SerializeField] private Color m_ItemNormalColor = new Color(0.102f, 0.149f, 0.235f, 0f);
        [SerializeField] private Color m_ItemHoverColor = new Color(0.165f, 0.243f, 0.376f, 0.85f);
        [SerializeField] private Color m_ItemSelectedColor = new Color(0.145f, 0.388f, 0.922f, 0.34f);
        [SerializeField] private Color m_ItemTextColor = new Color(0.910f, 0.937f, 0.976f, 1f);
        [SerializeField] private Color m_ItemSelectedTextColor = new Color(0.490f, 0.827f, 0.988f, 1f);
        [SerializeField] private float m_ItemFontSize = 19f;

        [SerializeField] private float m_ArrowAnimDuration = 0.16f;
        [SerializeField] private bool m_EnablePressScale = true;
        [Range(0.5f, 1.5f)]
        [SerializeField] private float m_PressedScale = ZMButton.DefaultPressedScale;
        [SerializeField] private float m_ScaleDuration = 0.08f;
        [SerializeField] private ZMButtonSoundMode m_SoundMode = ZMButtonSoundMode.Default;
        [SerializeField] private string m_SoundKey;

        [SerializeField] private DropdownEvent m_OnValueChanged = new DropdownEvent();

        public DropdownEvent OnValueChanged => m_OnValueChanged;
        public int TickSlotIndex { get; set; } = -1;

        public ZMImage BackgroundImage { get => m_BackgroundImage; set => m_BackgroundImage = value; }
        public ZMText CaptionText { get => m_CaptionText; set => m_CaptionText = value; }
        public RectTransform ArrowRect { get => m_ArrowRect; set => m_ArrowRect = value; }

        public IReadOnlyList<string> Options => m_Options;
        public bool IsExpanded => m_IsExpanded;
        public bool IsFlippedUpward => m_IsFlippedUpward;
        public Canvas DropdownSubCanvas => m_DropdownCanvas;
        public ZMEmptyRaycast DismissBackdrop => m_DismissBackdrop;
        public RectTransform DropdownPanelRect => m_PanelRect;
        public int ActiveOptionRowCount => m_ActiveRows.Count;
        public int PooledOptionRowCount => m_RowPool.Count;

        public int SortingOrder
        {
            get => m_SortingOrder;
            set
            {
                m_SortingOrder = value;
                if (m_DropdownCanvas != null)
                {
                    m_DropdownCanvas.sortingOrder = m_SortingOrder;
                }
            }
        }

        public int MaxVisibleOptions
        {
            get => m_MaxVisibleOptions;
            set => m_MaxVisibleOptions = Mathf.Max(1, value);
        }

        public float OptionItemHeight
        {
            get => m_OptionItemHeight;
            set => m_OptionItemHeight = Mathf.Max(24f, value);
        }

        public float DropdownGap
        {
            get => m_DropdownGap;
            set => m_DropdownGap = Mathf.Max(0f, value);
        }

        public float ScreenPadding
        {
            get => m_ScreenPadding;
            set => m_ScreenPadding = Mathf.Max(0f, value);
        }

        public float ItemFontSize
        {
            get => m_ItemFontSize;
            set => m_ItemFontSize = Mathf.Max(10f, value);
        }

        public bool EnablePressScale
        {
            get => m_EnablePressScale;
            set => m_EnablePressScale = value;
        }

        public float PressedScale
        {
            get => m_PressedScale;
            set => m_PressedScale = Mathf.Clamp(value, 0.5f, 1.5f);
        }

        public int Value
        {
            get => m_Value;
            set => SetValueInternal(value, sendCallback: true);
        }

        public string CurrentOptionText =>
            (m_Options != null && m_Value >= 0 && m_Value < m_Options.Count)
                ? m_Options[m_Value]
                : string.Empty;

        // Runtime sub-canvas dropdown objects (created once lazily and reused)
        private GameObject m_DropdownLayerGo;
        private RectTransform m_DropdownLayerRect;
        private Canvas m_DropdownCanvas;
        private ZMEmptyRaycast m_DismissBackdrop;
        private RectTransform m_PanelRect;
        private ZMImage m_PanelBackground;
        private ScrollRect m_PanelScrollRect;
        private RectTransform m_ViewportRect;
        private RectTransform m_ContentRect;

        private readonly List<OptionRowSlot> m_ActiveRows = new List<OptionRowSlot>(8);
        private readonly Stack<OptionRowSlot> m_RowPool = new Stack<OptionRowSlot>(8);
        private readonly Vector3[] m_WorldCorners = new Vector3[4];

        private bool m_IsExpanded;
        private bool m_IsFlippedUpward;
        private int m_HoveredIndex = -1;

        // Arrow & pop-in animation driven strictly by ZMUITickManager
        private bool m_IsArrowAnimating;
        private float m_CurrentArrowAngle;
        private float m_TargetArrowAngle;
        private float m_ArrowStartAngle;
        private float m_ArrowAnimElapsed;

        private bool m_IsPanelPopping;
        private float m_PanelPopElapsed;

        private Vector3 m_OriginalScale = Vector3.one;
        private bool m_HasOriginalScale;
        private bool m_IsPointerDown;
        private ZMTweenHandle m_ScaleTween;
        private ZMWindowVisibilityScope m_VisibilityScope;

        protected override void Awake()
        {
            base.Awake();
            CaptureOriginalScale();
            if (m_BackgroundImage == null)
            {
                m_BackgroundImage = GetComponent<ZMImage>();
            }
            if (targetGraphic == null && m_BackgroundImage != null)
            {
                targetGraphic = m_BackgroundImage;
            }
            ClampValueIndex();
            RefreshShownValue();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            CaptureOriginalScale();
            RefreshShownValue();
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
            Hide(instant: true);
            CancelAnimationsAndRestoreScale();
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
            CancelAnimationsAndRestoreScale();
            if (m_DropdownLayerGo != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(m_DropdownLayerGo);
                }
                else
                {
                    DestroyImmediate(m_DropdownLayerGo);
                }
                m_DropdownLayerGo = null;
            }
            base.OnDestroy();
        }

        public void SetValueWithoutNotify(int index)
        {
            SetValueInternal(index, sendCallback: false);
        }

        public void SetOptions(IList<string> options, int initialIndex = 0, bool notify = false)
        {
            m_Options ??= new List<string>(8);
            m_Options.Clear();
            if (options != null)
            {
                for (int i = 0; i < options.Count; i++)
                {
                    m_Options.Add(options[i] ?? string.Empty);
                }
            }

            SetValueInternal(initialIndex, sendCallback: notify);
            if (m_IsExpanded)
            {
                RebuildPooledOptionRows();
                PositionDropdownPanel();
            }
        }

        public void AddOptions(IList<string> options)
        {
            if (options == null || options.Count == 0) return;
            m_Options ??= new List<string>(options.Count);
            for (int i = 0; i < options.Count; i++)
            {
                m_Options.Add(options[i] ?? string.Empty);
            }

            ClampValueIndex();
            RefreshShownValue();
            if (m_IsExpanded)
            {
                RebuildPooledOptionRows();
                PositionDropdownPanel();
            }
        }

        public void ClearOptions()
        {
            if (m_Options != null)
            {
                m_Options.Clear();
            }
            m_Value = 0;
            RefreshShownValue();
            if (m_IsExpanded)
            {
                Hide(instant: true);
            }
        }

        public void RefreshShownValue()
        {
            if (m_CaptionText == null) return;
            string caption = CurrentOptionText;
            if (!string.Equals(m_CaptionText.text, caption, StringComparison.Ordinal))
            {
                m_CaptionText.text = caption;
            }
        }

        public void Toggle()
        {
            if (m_IsExpanded) Hide();
            else Show();
        }

        public void Show(bool instant = false)
        {
            if (!IsActive() || !IsInteractable()) return;
            if (m_Options == null || m_Options.Count == 0) return;

            EnsureDropdownLayerBuilt();
            if (m_DropdownLayerGo == null) return;

            m_IsExpanded = true;
            m_HoveredIndex = -1;

            if (!m_DropdownLayerGo.activeSelf)
            {
                m_DropdownLayerGo.SetActive(true);
            }

            // Ensure isolated Sub-Canvas inherits host sortingLayerID, safely elevates sortingOrder above host,
            // and enables TexCoord1|2|3 SDF shader channels
            if (m_DropdownCanvas != null)
            {
                Canvas hostCanvas = GetComponentInParent<Canvas>();
                ZMVertexChannelPacker.SyncSubCanvasWithHost(m_DropdownCanvas, hostCanvas, m_SortingOrder);
            }

            RebuildPooledOptionRows();
            PositionDropdownPanel();

            if (m_DismissBackdrop != null)
            {
                m_DismissBackdrop.gameObject.SetActive(true);
                m_DismissBackdrop.raycastTarget = true;
            }

            if (instant || !Application.isPlaying || m_ArrowAnimDuration <= 0.0001f)
            {
                SetArrowAngleImmediate(180f);
                m_IsArrowAnimating = false;
                m_IsPanelPopping = false;
                if (m_PanelRect != null) m_PanelRect.localScale = Vector3.one;
                SyncTickRegistration();
            }
            else
            {
                StartArrowAnimation(180f);
                m_IsPanelPopping = true;
                m_PanelPopElapsed = 0f;
                if (m_PanelRect != null) m_PanelRect.localScale = new Vector3(1f, 0.88f, 1f);
                SyncTickRegistration();
            }
        }

        public void Hide(bool instant = false)
        {
            if (!m_IsExpanded && (m_DropdownLayerGo == null || !m_DropdownLayerGo.activeSelf))
            {
                return;
            }

            m_IsExpanded = false;
            m_HoveredIndex = -1;
            m_IsPanelPopping = false;
            RecycleAllActiveRows();

            if (m_DropdownLayerGo != null && m_DropdownLayerGo.activeSelf)
            {
                m_DropdownLayerGo.SetActive(false);
            }

            if (instant || !Application.isPlaying || m_ArrowAnimDuration <= 0.0001f)
            {
                SetArrowAngleImmediate(0f);
                m_IsArrowAnimating = false;
                SyncTickRegistration();
            }
            else
            {
                StartArrowAnimation(0f);
                SyncTickRegistration();
            }
        }

        // =========================================================================
        // Pointer & Keyboard Handlers
        // =========================================================================

        public override void OnPointerDown(PointerEventData eventData)
        {
            base.OnPointerDown(eventData);
            if (!IsActive() || !IsInteractable() || eventData.button != PointerEventData.InputButton.Left) return;

            m_IsPointerDown = true;
            if (m_EnablePressScale)
            {
                AnimateScaleTo(m_OriginalScale * m_PressedScale);
            }
        }

        public override void OnPointerUp(PointerEventData eventData)
        {
            base.OnPointerUp(eventData);
            if (m_IsPointerDown && m_EnablePressScale)
            {
                AnimateScaleTo(m_OriginalScale);
            }
            m_IsPointerDown = false;
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            base.OnPointerExit(eventData);
            if (m_IsPointerDown && m_EnablePressScale)
            {
                AnimateScaleTo(m_OriginalScale);
            }
            m_IsPointerDown = false;
        }

        public void OnPointerClick(PointerEventData eventData)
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

            PlayInteractionSound(ZMUIControlSoundKind.ButtonClick);
            Toggle();
        }

        public void OnSubmit(BaseEventData eventData)
        {
            if (!IsActive() || !IsInteractable()) return;
            PlayInteractionSound(ZMUIControlSoundKind.ButtonClick);
            Toggle();
        }

        public void OnCancel(BaseEventData eventData)
        {
            if (m_IsExpanded)
            {
                Hide();
            }
        }

        public void OnWindowVisibilityChanged(bool isVisible, ZMVisibilityReason reason)
        {
            if (!isVisible)
            {
                Hide(instant: true);
                CancelAnimationsAndRestoreScale();
            }
        }

        // =========================================================================
        // On-Demand ZMUITickManager Animation (Zero Update())
        // =========================================================================

        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            float dt = Mathf.Max(0f, unscaledDeltaTime);

            if (m_IsArrowAnimating)
            {
                m_ArrowAnimElapsed += dt;
                float t = m_ArrowAnimDuration > 0.0001f ? Mathf.Clamp01(m_ArrowAnimElapsed / m_ArrowAnimDuration) : 1f;
                float inv = 1f - t;
                float eased = 1f - inv * inv * inv;
                float angle = Mathf.Lerp(m_ArrowStartAngle, m_TargetArrowAngle, eased);
                SetArrowAngleImmediate(angle);
                if (t >= 1f)
                {
                    m_IsArrowAnimating = false;
                }
            }

            if (m_IsPanelPopping && m_PanelRect != null)
            {
                m_PanelPopElapsed += dt;
                float dur = Mathf.Max(0.06f, m_ArrowAnimDuration * 0.85f);
                float t = Mathf.Clamp01(m_PanelPopElapsed / dur);
                float inv = 1f - t;
                float eased = 1f - inv * inv * inv;
                float sy = Mathf.Lerp(0.88f, 1f, eased);
                m_PanelRect.localScale = new Vector3(1f, sy, 1f);
                if (t >= 1f)
                {
                    m_PanelRect.localScale = Vector3.one;
                    m_IsPanelPopping = false;
                }
            }

            SyncTickRegistration();
        }

        // =========================================================================
        // Pure Deterministic Screen-Edge Flip Solver (Unit-Testable)
        // =========================================================================

        /// <summary>
        /// Computes whether the dropdown menu should expand downward or flip upward to avoid clipping
        /// outside <paramref name="canvasRect"/> padded by <paramref name="screenPadding"/>.
        /// </summary>
        public static bool ComputeShouldFlipUpward(
            Rect canvasRect,
            Rect anchorRectInCanvas,
            float panelHeight,
            float gap,
            float screenPadding)
        {
            float downBottom = anchorRectInCanvas.yMin - gap - panelHeight;
            float safeMinY = canvasRect.yMin + screenPadding;
            if (downBottom >= safeMinY)
            {
                return false;
            }

            float upTop = anchorRectInCanvas.yMax + gap + panelHeight;
            float safeMaxY = canvasRect.yMax - screenPadding;
            if (upTop <= safeMaxY)
            {
                return true;
            }

            // Neither fits completely: pick the side with more available vertical room
            float spaceBelow = anchorRectInCanvas.yMin - gap - safeMinY;
            float spaceAbove = safeMaxY - (anchorRectInCanvas.yMax + gap);
            return spaceAbove > spaceBelow;
        }

        // =========================================================================
        // Internal Callbacks & Pooled Row Management
        // =========================================================================

        internal void HandleOptionRowClicked(int optionIndex)
        {
            SetValueInternal(optionIndex, sendCallback: true);
            PlayInteractionSound(ZMUIControlSoundKind.ToggleOn);
            Hide();
        }

        internal void HandleOptionRowHover(int optionIndex, bool isHovered)
        {
            m_HoveredIndex = isHovered ? optionIndex : (m_HoveredIndex == optionIndex ? -1 : m_HoveredIndex);
            RefreshActiveRowVisuals();
        }

        private void SetValueInternal(int index, bool sendCallback)
        {
            if (m_Options == null || m_Options.Count == 0)
            {
                m_Value = 0;
                RefreshShownValue();
                return;
            }

            int clamped = Mathf.Clamp(index, 0, m_Options.Count - 1);
            bool changed = m_Value != clamped;
            m_Value = clamped;
            RefreshShownValue();

            if (m_IsExpanded)
            {
                RefreshActiveRowVisuals();
            }

            if (changed && sendCallback)
            {
                m_OnValueChanged?.Invoke(m_Value);
            }
        }

        private void ClampValueIndex()
        {
            if (m_Options == null || m_Options.Count == 0)
            {
                m_Value = 0;
            }
            else
            {
                m_Value = Mathf.Clamp(m_Value, 0, m_Options.Count - 1);
            }
        }

        private void EnsureDropdownLayerBuilt()
        {
            if (m_DropdownLayerGo != null) return;

            m_DropdownLayerGo = new GameObject("ZMDropdown_SubCanvas", typeof(RectTransform));
            m_DropdownLayerGo.layer = gameObject.layer;
            m_DropdownLayerGo.transform.SetParent(transform, false);
            m_DropdownLayerRect = m_DropdownLayerGo.GetComponent<RectTransform>();
            m_DropdownLayerRect.anchorMin = Vector2.zero;
            m_DropdownLayerRect.anchorMax = Vector2.one;
            m_DropdownLayerRect.offsetMin = Vector2.zero;
            m_DropdownLayerRect.offsetMax = Vector2.zero;

            // Dedicated Sub-Canvas for 0 root-Canvas rebuilds, host sortingLayer inheritance & TexCoord1|2|3 SDF support
            m_DropdownCanvas = m_DropdownLayerGo.AddComponent<Canvas>();
            Canvas hostCanvas = GetComponentInParent<Canvas>();
            ZMVertexChannelPacker.SyncSubCanvasWithHost(m_DropdownCanvas, hostCanvas, m_SortingOrder);
            m_DropdownLayerGo.AddComponent<GraphicRaycaster>();

            // Full-screen 0-vertex, 0-Overdraw outside-click dismiss layer
            var backdropGo = new GameObject("DismissBackdrop", typeof(RectTransform));
            backdropGo.layer = gameObject.layer;
            backdropGo.transform.SetParent(m_DropdownLayerGo.transform, false);
            m_DismissBackdrop = backdropGo.AddComponent<ZMEmptyRaycast>();
            m_DismissBackdrop.raycastTarget = true;
            ZMDropdownDismissBackdrop dismissBridge = backdropGo.AddComponent<ZMDropdownDismissBackdrop>();
            dismissBridge.Owner = this;

            // Single-pass SDF rounded dropdown card
            var panelGo = new GameObject("DropdownPanel", typeof(RectTransform));
            panelGo.layer = gameObject.layer;
            panelGo.transform.SetParent(m_DropdownLayerGo.transform, false);
            m_PanelRect = panelGo.GetComponent<RectTransform>();

            m_PanelBackground = panelGo.AddComponent<ZMImage>();
            m_PanelBackground.color = m_PanelBackgroundColor;
            m_PanelBackground.ShapeMode = ZMShapeMode.RoundedRect;
            m_PanelBackground.SetCornerRadii(m_PanelCornerRadius);
            m_PanelBackground.SetOutline(1.5f, m_PanelOutlineColor);
            m_PanelBackground.raycastTarget = true;

            m_PanelScrollRect = panelGo.AddComponent<ScrollRect>();
            m_PanelScrollRect.horizontal = false;
            m_PanelScrollRect.vertical = true;
            m_PanelScrollRect.movementType = ScrollRect.MovementType.Clamped;
            m_PanelScrollRect.scrollSensitivity = 28f;

            // Viewport with RectMask2D
            var viewportGo = new GameObject("Viewport", typeof(RectTransform));
            viewportGo.layer = gameObject.layer;
            viewportGo.transform.SetParent(panelGo.transform, false);
            m_ViewportRect = viewportGo.GetComponent<RectTransform>();
            m_ViewportRect.anchorMin = Vector2.zero;
            m_ViewportRect.anchorMax = Vector2.one;
            m_ViewportRect.offsetMin = new Vector2(6f, 6f);
            m_ViewportRect.offsetMax = new Vector2(-6f, -6f);
            viewportGo.AddComponent<RectMask2D>();

            // Content container
            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.layer = gameObject.layer;
            contentGo.transform.SetParent(viewportGo.transform, false);
            m_ContentRect = contentGo.GetComponent<RectTransform>();
            m_ContentRect.anchorMin = new Vector2(0f, 1f);
            m_ContentRect.anchorMax = new Vector2(1f, 1f);
            m_ContentRect.pivot = new Vector2(0.5f, 1f);
            m_ContentRect.anchoredPosition = Vector2.zero;

            m_PanelScrollRect.viewport = m_ViewportRect;
            m_PanelScrollRect.content = m_ContentRect;

            m_DropdownLayerGo.SetActive(false);
        }

        private void RebuildPooledOptionRows()
        {
            if (m_ContentRect == null || m_Options == null) return;

            int count = m_Options.Count;
            while (m_ActiveRows.Count > count)
            {
                int last = m_ActiveRows.Count - 1;
                OptionRowSlot excess = m_ActiveRows[last];
                m_ActiveRows.RemoveAt(last);
                RecycleRowSlot(excess);
            }

            while (m_ActiveRows.Count < count)
            {
                m_ActiveRows.Add(RentRowSlot());
            }

            float itemH = Mathf.Max(24f, m_OptionItemHeight);
            const float spacing = 2f;
            float totalContentH = count > 0 ? (count * itemH + (count - 1) * spacing) : 0f;
            m_ContentRect.sizeDelta = new Vector2(0f, totalContentH);
            m_ContentRect.anchoredPosition = Vector2.zero;

            TMP_FontAsset resolvedFont = ResolveOptionFont();

            for (int i = 0; i < count; i++)
            {
                OptionRowSlot slot = m_ActiveRows[i];
                slot.BoundIndex = i;
                slot.Bridge.OptionIndex = i;

                slot.Rect.anchorMin = new Vector2(0f, 1f);
                slot.Rect.anchorMax = new Vector2(1f, 1f);
                slot.Rect.pivot = new Vector2(0.5f, 1f);
                slot.Rect.sizeDelta = new Vector2(0f, itemH);
                slot.Rect.anchoredPosition = new Vector2(0f, -(i * (itemH + spacing)));

                if (resolvedFont != null && slot.Label.font != resolvedFont)
                {
                    slot.Label.font = resolvedFont;
                }
                slot.Label.fontSize = m_ItemFontSize;
                if (!string.Equals(slot.Label.text, m_Options[i], StringComparison.Ordinal))
                {
                    slot.Label.text = m_Options[i];
                }

                if (!slot.Root.activeSelf)
                {
                    slot.Root.SetActive(true);
                }
            }

            RefreshActiveRowVisuals();
        }

        private void RefreshActiveRowVisuals()
        {
            for (int i = 0; i < m_ActiveRows.Count; i++)
            {
                OptionRowSlot slot = m_ActiveRows[i];
                bool isSelected = i == m_Value;
                bool isHovered = i == m_HoveredIndex;

                if (slot.Background != null)
                {
                    slot.Background.color = isSelected
                        ? m_ItemSelectedColor
                        : (isHovered ? m_ItemHoverColor : m_ItemNormalColor);
                }

                if (slot.Label != null)
                {
                    slot.Label.color = isSelected ? m_ItemSelectedTextColor : m_ItemTextColor;
                    slot.Label.fontStyle = isSelected ? FontStyles.Bold : FontStyles.Normal;
                }

                if (slot.SelectedIndicator != null)
                {
                    if (slot.SelectedIndicator.enabled != isSelected)
                    {
                        slot.SelectedIndicator.enabled = isSelected;
                    }
                }
            }
        }

        private void PositionDropdownPanel()
        {
            if (m_PanelRect == null || m_Options == null) return;

            RectTransform selfRt = (RectTransform)transform;
            Rect selfRect = selfRt.rect;
            float panelW = Mathf.Max(120f, selfRect.width);

            int count = m_Options.Count;
            int visibleCount = Mathf.Min(count, Mathf.Max(1, m_MaxVisibleOptions));
            float itemH = Mathf.Max(24f, m_OptionItemHeight);
            const float spacing = 2f;
            float contentVisibleH = visibleCount * itemH + Mathf.Max(0, visibleCount - 1) * spacing;
            float panelH = contentVisibleH + 12f; // 6px top + 6px bottom viewport padding

            if (m_PanelScrollRect != null)
            {
                m_PanelScrollRect.vertical = count > m_MaxVisibleOptions;
            }

            // Update panel visual styling in case Inspector colors/radii changed
            if (m_PanelBackground != null)
            {
                m_PanelBackground.color = m_PanelBackgroundColor;
                m_PanelBackground.SetCornerRadii(m_PanelCornerRadius);
                m_PanelBackground.SetOutline(1.5f, m_PanelOutlineColor);
            }

            // Compute whether downward expansion would overflow the root Canvas bottom edge
            Canvas rootCanvas = GetComponentInParent<Canvas>();
            if (rootCanvas != null && rootCanvas.rootCanvas != null)
            {
                rootCanvas = rootCanvas.rootCanvas;
            }

            bool flipUp = false;
            if (rootCanvas != null && rootCanvas.transform is RectTransform rootRt)
            {
                Rect anchorInRoot = ComputeRectInSpace(selfRt, rootRt);
                flipUp = ComputeShouldFlipUpward(rootRt.rect, anchorInRoot, panelH, m_DropdownGap, m_ScreenPadding);

                // Size full-screen 0-Overdraw dismiss backdrop to cover the entire root Canvas cleanly
                if (m_DismissBackdrop != null)
                {
                    Rect rootInLayer = ComputeRectInSpace(rootRt, m_DropdownLayerRect);
                    RectTransform bdRt = m_DismissBackdrop.rectTransform;
                    bdRt.anchorMin = new Vector2(0.5f, 0.5f);
                    bdRt.anchorMax = new Vector2(0.5f, 0.5f);
                    bdRt.pivot = new Vector2(0.5f, 0.5f);
                    bdRt.anchoredPosition = rootInLayer.center;
                    bdRt.sizeDelta = new Vector2(Mathf.Max(rootInLayer.width, 4000f), Mathf.Max(rootInLayer.height, 4000f));
                }
            }
            else if (m_DismissBackdrop != null)
            {
                RectTransform bdRt = m_DismissBackdrop.rectTransform;
                bdRt.anchorMin = new Vector2(0.5f, 0.5f);
                bdRt.anchorMax = new Vector2(0.5f, 0.5f);
                bdRt.pivot = new Vector2(0.5f, 0.5f);
                bdRt.anchoredPosition = Vector2.zero;
                bdRt.sizeDelta = new Vector2(8000f, 8000f);
            }

            m_IsFlippedUpward = flipUp;

            if (flipUp)
            {
                // Expand upward above the main capsule
                m_PanelRect.anchorMin = new Vector2(0.5f, 1f);
                m_PanelRect.anchorMax = new Vector2(0.5f, 1f);
                m_PanelRect.pivot = new Vector2(0.5f, 0f);
                m_PanelRect.sizeDelta = new Vector2(panelW, panelH);
                m_PanelRect.anchoredPosition = new Vector2(0f, m_DropdownGap);
            }
            else
            {
                // Expand downward below the main capsule
                m_PanelRect.anchorMin = new Vector2(0.5f, 0f);
                m_PanelRect.anchorMax = new Vector2(0.5f, 0f);
                m_PanelRect.pivot = new Vector2(0.5f, 1f);
                m_PanelRect.sizeDelta = new Vector2(panelW, panelH);
                m_PanelRect.anchoredPosition = new Vector2(0f, -m_DropdownGap);
            }
        }

        private Rect ComputeRectInSpace(RectTransform source, RectTransform targetSpace)
        {
            source.GetWorldCorners(m_WorldCorners);
            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float maxX = float.MinValue;
            float maxY = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3 local = targetSpace.InverseTransformPoint(m_WorldCorners[i]);
                if (local.x < minX) minX = local.x;
                if (local.y < minY) minY = local.y;
                if (local.x > maxX) maxX = local.x;
                if (local.y > maxY) maxY = local.y;
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private OptionRowSlot RentRowSlot()
        {
            if (m_RowPool.Count > 0)
            {
                return m_RowPool.Pop();
            }

            var rowGo = new GameObject("OptionRow", typeof(RectTransform));
            rowGo.layer = gameObject.layer;
            rowGo.transform.SetParent(m_ContentRect, false);
            RectTransform rowRt = rowGo.GetComponent<RectTransform>();

            ZMImage bg = rowGo.AddComponent<ZMImage>();
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(8f);
            bg.color = m_ItemNormalColor;
            bg.raycastTarget = true;

            ZMDropdownOptionRowBridge bridge = rowGo.AddComponent<ZMDropdownOptionRowBridge>();
            bridge.Owner = this;

            // Left emerald/sky active dot indicator
            var dotGo = new GameObject("SelectedDot", typeof(RectTransform));
            dotGo.layer = gameObject.layer;
            dotGo.transform.SetParent(rowGo.transform, false);
            RectTransform dotRt = dotGo.GetComponent<RectTransform>();
            dotRt.anchorMin = new Vector2(0f, 0.5f);
            dotRt.anchorMax = new Vector2(0f, 0.5f);
            dotRt.pivot = new Vector2(0.5f, 0.5f);
            dotRt.sizeDelta = new Vector2(8f, 8f);
            dotRt.anchoredPosition = new Vector2(14f, 0f);
            ZMImage dotImg = dotGo.AddComponent<ZMImage>();
            dotImg.ShapeMode = ZMShapeMode.Circle;
            dotImg.color = new Color(0.220f, 0.741f, 0.973f, 1f);
            dotImg.raycastTarget = false;
            dotImg.enabled = false;

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.layer = gameObject.layer;
            labelGo.transform.SetParent(rowGo.transform, false);
            RectTransform labelRt = labelGo.GetComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(26f, 2f);
            labelRt.offsetMax = new Vector2(-12f, -2f);

            ZMText label = labelGo.AddComponent<ZMText>();
            TMP_FontAsset font = ResolveOptionFont();
            if (font != null) label.font = font;
            label.fontSize = m_ItemFontSize;
            label.color = m_ItemTextColor;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            ZMUnityCompat.SetWordWrapping(label, false);
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.EnableEmojiPreprocess = m_CaptionText != null && m_CaptionText.EnableEmojiPreprocess;

            return new OptionRowSlot
            {
                Root = rowGo,
                Rect = rowRt,
                Background = bg,
                Label = label,
                SelectedIndicator = dotImg,
                Bridge = bridge,
                BoundIndex = -1
            };
        }

        private void RecycleRowSlot(OptionRowSlot slot)
        {
            if (slot == null) return;
            slot.BoundIndex = -1;
            if (slot.Root != null && slot.Root.activeSelf)
            {
                slot.Root.SetActive(false);
            }
            m_RowPool.Push(slot);
        }

        private void RecycleAllActiveRows()
        {
            for (int i = m_ActiveRows.Count - 1; i >= 0; i--)
            {
                RecycleRowSlot(m_ActiveRows[i]);
            }
            m_ActiveRows.Clear();
        }

        private TMP_FontAsset ResolveOptionFont()
        {
            if (m_CaptionText != null && m_CaptionText.font != null) return m_CaptionText.font;
            if (ZMTooltip.DefaultFont != null) return ZMTooltip.DefaultFont;
            return TMP_Settings.instance != null ? TMP_Settings.defaultFontAsset : null;
        }

        private void StartArrowAnimation(float targetAngle)
        {
            m_ArrowStartAngle = m_CurrentArrowAngle;
            m_TargetArrowAngle = targetAngle;
            m_ArrowAnimElapsed = 0f;
            m_IsArrowAnimating = !Mathf.Approximately(m_CurrentArrowAngle, targetAngle);
        }

        private void SetArrowAngleImmediate(float angle)
        {
            m_CurrentArrowAngle = angle;
            if (m_ArrowRect != null)
            {
                m_ArrowRect.localEulerAngles = new Vector3(0f, 0f, angle);
            }
        }

        private void SyncTickRegistration()
        {
            if (m_IsArrowAnimating || m_IsPanelPopping)
            {
                ZMUITickManager.Register(this);
            }
            else
            {
                ZMUITickManager.Unregister(this);
            }
        }

        private void AnimateScaleTo(Vector3 targetScale)
        {
            if (m_ScaleTween.IsValid)
            {
                ZMUIKitServices.TweenDriver.Kill(m_ScaleTween);
            }

            m_ScaleTween = ZMUIKitServices.TweenDriver.AnimateScale(
                transform,
                targetScale,
                m_ScaleDuration,
                ZMEaseType.OutBack,
                ignoreTimeScale: true);
        }

        private void CancelAnimationsAndRestoreScale()
        {
            m_IsArrowAnimating = false;
            m_IsPanelPopping = false;
            m_IsPointerDown = false;
            ZMUITickManager.Unregister(this);

            if (m_ScaleTween.IsValid)
            {
                ZMUIKitServices.TweenDriver.Kill(m_ScaleTween);
                m_ScaleTween = default;
            }
            if (m_HasOriginalScale)
            {
                transform.localScale = m_OriginalScale;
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

        private void PlayInteractionSound(ZMUIControlSoundKind kind)
        {
            switch (m_SoundMode)
            {
                case ZMButtonSoundMode.Mute:
                    return;
                case ZMButtonSoundMode.Override:
                    ZMUIKitServices.AudioPlayer.PlayUISound(m_SoundKey);
                    break;
                default:
                    ZMUIKitServices.AudioPlayer.PlayDefaultSound(kind);
                    break;
            }
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            m_PressedScale = ZMUIKitSettings.DefaultButtonPressedScale;
            Graphic g = targetGraphic != null ? targetGraphic : (m_BackgroundImage != null ? m_BackgroundImage : GetComponent<Graphic>());
            if (g != null && g.raycastPadding == Vector4.zero)
            {
                g.raycastPadding = ZMUIKitSettings.DefaultButtonRaycastPadding;
            }
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            m_MaxVisibleOptions = Mathf.Max(1, m_MaxVisibleOptions);
            m_OptionItemHeight = Mathf.Max(24f, m_OptionItemHeight);
            m_DropdownGap = Mathf.Max(0f, m_DropdownGap);
            m_ScreenPadding = Mathf.Max(0f, m_ScreenPadding);
            m_PanelCornerRadius = Mathf.Max(0f, m_PanelCornerRadius);
            m_ItemFontSize = Mathf.Max(10f, m_ItemFontSize);
            m_ArrowAnimDuration = Mathf.Max(0f, m_ArrowAnimDuration);
            m_PressedScale = Mathf.Clamp(m_PressedScale, 0.5f, 1.5f);
            ClampValueIndex();
            RefreshShownValue();
        }
#endif
    }
}
