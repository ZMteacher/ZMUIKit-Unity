using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZM.UIKit.Core;

namespace ZM.UIKit.Components
{
    public enum ZMTooltipPlacement : byte
    {
        [InspectorName("上方 (Top)")]
        Top = 0,
        [InspectorName("下方 (Bottom)")]
        Bottom = 1,
        [InspectorName("左侧 (Left)")]
        Left = 2,
        [InspectorName("右侧 (Right)")]
        Right = 3
    }

    public readonly struct ZMTooltipLayoutResult
    {
        public readonly Vector2 TooltipPosition;
        public readonly ZMTooltipPlacement ResolvedPlacement;
        public readonly Vector2 ArrowLocalPosition;
        public readonly float ArrowRotationZ;

        public ZMTooltipLayoutResult(
            Vector2 tooltipPosition,
            ZMTooltipPlacement resolvedPlacement,
            Vector2 arrowLocalPosition,
            float arrowRotationZ)
        {
            TooltipPosition = tooltipPosition;
            ResolvedPlacement = resolvedPlacement;
            ArrowLocalPosition = arrowLocalPosition;
            ArrowRotationZ = arrowRotationZ;
        }
    }

    /// <summary>
    /// Internal zero-Overdraw outside-click dismiss handler attached to a full-screen <see cref="ZMEmptyRaycast"/>.
    /// </summary>
    internal sealed class ZMTooltipDismissBackdrop : MonoBehaviour, IPointerDownHandler
    {
        public ZMTooltip Owner;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (Owner != null)
            {
                Owner.HideTooltip();
            }
        }
    }

    /// <summary>
    /// Screen-edge adaptive floating tooltip bubble with:
    /// - 4-direction auto-flip (<see cref="ZMTooltipPlacement"/>) and screen-padding clamping (100% never clips off-screen);
    /// - Optional directional pointer arrow auto-rotated and aligned precisely to target center;
    /// - Zero-Overdraw outside click dismissal via full-screen <see cref="ZMEmptyRaycast"/> (0 vertices);
    /// - Lightweight 0.9 -&gt; 1.0 pop-in animation driven on-demand by <see cref="ZMUITickManager"/> (zero Update());
    /// - Zero-config static <see cref="Show(RectTransform, string, string, ZMTooltipPlacement)"/> auto-builds a commercial dark SDF card if none exists.
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMTooltip.png")]
#endif
    [DisallowMultipleComponent]
    public class ZMTooltip : MonoBehaviour, IZMTickable
    {
        public const int DefaultSubCanvasSortingOrder = 29000;

        private static ZMTooltip s_ActiveInstance;
        private static TMP_FontAsset s_DefaultFont;

        [SerializeField] private RectTransform m_PanelRect;
        [SerializeField] private ZMText m_TitleText;
        [SerializeField] private ZMText m_BodyText;
        [SerializeField] private RectTransform m_Arrow;
        [SerializeField] private CanvasGroup m_CanvasGroup;
        [SerializeField] private ZMEmptyRaycast m_DismissBackdrop;

        [SerializeField] private Vector2 m_MaxSize = new Vector2(360f, 260f);
        [SerializeField] private Vector2 m_Padding = new Vector2(18f, 14f);
        [SerializeField] private float m_TargetGap = 14f;
        [SerializeField] private float m_ScreenPadding = 16f;
        [SerializeField] private float m_ArrowEdgeMargin = 20f;

        [SerializeField] private float m_PopDuration = 0.14f;
        [SerializeField] private float m_PopStartScale = 0.9f;
        [SerializeField] private bool m_CloseOnOutsideClick = true;
        [SerializeField] private bool m_EnableEmojiPreprocess;

        public int TickSlotIndex { get; set; } = -1;
        public bool IsShowing => m_IsShowing;
        public ZMTooltipPlacement LastResolvedPlacement => m_LastResolvedPlacement;
        public RectTransform PanelRect => m_PanelRect;
        public RectTransform Arrow => m_Arrow;
        public ZMText TitleText => m_TitleText;
        public ZMText BodyText => m_BodyText;

        public bool EnableEmojiPreprocess
        {
            get => m_EnableEmojiPreprocess;
            set
            {
                m_EnableEmojiPreprocess = value;
                if (m_TitleText != null) m_TitleText.EnableEmojiPreprocess = value;
                if (m_BodyText != null) m_BodyText.EnableEmojiPreprocess = value;
            }
        }

        public static ZMTooltip ActiveInstance => s_ActiveInstance;

        public static TMP_FontAsset DefaultFont
        {
            get => s_DefaultFont;
            set => s_DefaultFont = value;
        }

        private bool m_IsShowing;
        private bool m_IsAnimating;
        private float m_AnimElapsed;
        private ZMTooltipPlacement m_LastResolvedPlacement = ZMTooltipPlacement.Top;
        private readonly Vector3[] m_WorldCorners = new Vector3[4];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatics()
        {
            s_ActiveInstance = null;
            s_DefaultFont = null;
        }

        public static ZMTooltip Show(
            RectTransform target,
            string title,
            string body,
            ZMTooltipPlacement preferred = ZMTooltipPlacement.Top)
        {
            if (target == null) return null;

            ZMTooltip instance = EnsureInstance(target);
            if (instance == null) return null;

            instance.ShowTooltip(target, title, body, preferred);
            return instance;
        }

        public static void Hide()
        {
            if (s_ActiveInstance != null)
            {
                s_ActiveInstance.HideTooltip();
            }
        }

        private void Awake()
        {
            if (s_ActiveInstance == null)
            {
                s_ActiveInstance = this;
            }
            EnsureIsolatedSubCanvas();
            EnsureDismissBackdropWired();
        }

        private void OnEnable()
        {
            EnsureIsolatedSubCanvas();
        }

        private void OnDisable()
        {
            m_IsAnimating = false;
            ZMUITickManager.Unregister(this);
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(s_ActiveInstance, this))
            {
                s_ActiveInstance = null;
            }
        }

        public void ShowTooltip(
            RectTransform target,
            string title,
            string body,
            ZMTooltipPlacement preferred = ZMTooltipPlacement.Top,
            bool instant = false)
        {
            if (target == null) return;

            EnsureVisualStructure(target);
            EnsureDismissBackdropWired();

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }
            EnsureIsolatedSubCanvas(target.GetComponentInParent<Canvas>());
            transform.SetAsLastSibling();

            if (m_DismissBackdrop != null)
            {
                m_DismissBackdrop.gameObject.SetActive(m_CloseOnOutsideClick);
                m_DismissBackdrop.raycastTarget = m_CloseOnOutsideClick;
            }

            if (m_TitleText != null)
            {
                m_TitleText.EnableEmojiPreprocess = m_EnableEmojiPreprocess;
                bool hasTitle = !string.IsNullOrEmpty(title);
                m_TitleText.gameObject.SetActive(hasTitle);
                m_TitleText.text = hasTitle ? title : string.Empty;
            }

            if (m_BodyText != null)
            {
                m_BodyText.EnableEmojiPreprocess = m_EnableEmojiPreprocess;
                m_BodyText.text = body ?? string.Empty;
            }

            Vector2 panelSize = MeasureAndResizePanel(title, body);

            RectTransform containerRt = m_PanelRect.parent as RectTransform;
            if (containerRt != null)
            {
                Rect targetRectInContainer = ComputeTargetRectInSpace(target, containerRt);
                Rect canvasRect = containerRt.rect;

                ZMTooltipLayoutResult layout = ComputePlacement(
                    canvasRect,
                    targetRectInContainer,
                    panelSize,
                    preferred,
                    m_TargetGap,
                    m_ScreenPadding,
                    m_ArrowEdgeMargin);

                m_LastResolvedPlacement = layout.ResolvedPlacement;
                m_PanelRect.anchorMin = new Vector2(0.5f, 0.5f);
                m_PanelRect.anchorMax = new Vector2(0.5f, 0.5f);
                m_PanelRect.pivot = new Vector2(0.5f, 0.5f);
                m_PanelRect.anchoredPosition = layout.TooltipPosition;

                if (m_Arrow != null)
                {
                    m_Arrow.gameObject.SetActive(true);
                    m_Arrow.anchoredPosition = layout.ArrowLocalPosition;
                    m_Arrow.localRotation = Quaternion.Euler(0f, 0f, layout.ArrowRotationZ);
                }
            }

            m_IsShowing = true;

            if (instant || m_PopDuration <= 0.0001f || !Application.isPlaying)
            {
                m_IsAnimating = false;
                ZMUITickManager.Unregister(this);
                m_PanelRect.localScale = Vector3.one;
                if (m_CanvasGroup != null) m_CanvasGroup.alpha = 1f;
            }
            else
            {
                m_AnimElapsed = 0f;
                m_IsAnimating = true;
                m_PanelRect.localScale = Vector3.one * m_PopStartScale;
                if (m_CanvasGroup != null) m_CanvasGroup.alpha = 0f;
                ZMUITickManager.Register(this);
            }
        }

        public void HideTooltip()
        {
            m_IsShowing = false;
            m_IsAnimating = false;
            ZMUITickManager.Unregister(this);

            if (m_DismissBackdrop != null)
            {
                m_DismissBackdrop.gameObject.SetActive(false);
            }
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            if (!m_IsAnimating || m_PanelRect == null)
            {
                m_IsAnimating = false;
                ZMUITickManager.Unregister(this);
                return;
            }

            m_AnimElapsed += unscaledDeltaTime;
            float t = m_PopDuration > 0f ? Mathf.Clamp01(m_AnimElapsed / m_PopDuration) : 1f;
            float inv = 1f - t;
            float eased = 1f - inv * inv * inv;

            float scale = Mathf.Lerp(m_PopStartScale, 1f, eased);
            m_PanelRect.localScale = new Vector3(scale, scale, 1f);
            if (m_CanvasGroup != null)
            {
                m_CanvasGroup.alpha = eased;
            }

            if (t >= 1f)
            {
                m_PanelRect.localScale = Vector3.one;
                if (m_CanvasGroup != null) m_CanvasGroup.alpha = 1f;
                m_IsAnimating = false;
                ZMUITickManager.Unregister(this);
            }
        }

        /// <summary>
        /// Pure deterministic 4-direction auto-flip &amp; screen-edge clamping solver.
        /// Guarantees the tooltip box stays strictly inside <paramref name="boundsRect"/> padded by <paramref name="screenPadding"/>
        /// and aligns the pointer arrow directly at the target center.
        /// </summary>
        public static ZMTooltipLayoutResult ComputePlacement(
            Rect boundsRect,
            Rect targetRect,
            Vector2 tooltipSize,
            ZMTooltipPlacement preferred,
            float gap = 14f,
            float screenPadding = 16f,
            float arrowMargin = 20f)
        {
            float halfW = tooltipSize.x * 0.5f;
            float halfH = tooltipSize.y * 0.5f;

            float minX = boundsRect.xMin + screenPadding + halfW;
            float maxX = boundsRect.xMax - screenPadding - halfW;
            float minY = boundsRect.yMin + screenPadding + halfH;
            float maxY = boundsRect.yMax - screenPadding - halfH;

            if (minX > maxX)
            {
                float midX = boundsRect.center.x;
                minX = midX;
                maxX = midX;
            }
            if (minY > maxY)
            {
                float midY = boundsRect.center.y;
                minY = midY;
                maxY = midY;
            }

            ZMTooltipPlacement resolved = preferred;

            switch (preferred)
            {
                case ZMTooltipPlacement.Top:
                {
                    float topCenterY = targetRect.yMax + gap + halfH;
                    float bottomCenterY = targetRect.yMin - gap - halfH;
                    if (topCenterY > maxY && bottomCenterY >= minY)
                    {
                        resolved = ZMTooltipPlacement.Bottom;
                    }
                    break;
                }
                case ZMTooltipPlacement.Bottom:
                {
                    float bottomCenterY = targetRect.yMin - gap - halfH;
                    float topCenterY = targetRect.yMax + gap + halfH;
                    if (bottomCenterY < minY && topCenterY <= maxY)
                    {
                        resolved = ZMTooltipPlacement.Top;
                    }
                    break;
                }
                case ZMTooltipPlacement.Left:
                {
                    float leftCenterX = targetRect.xMin - gap - halfW;
                    float rightCenterX = targetRect.xMax + gap + halfW;
                    if (leftCenterX < minX && rightCenterX <= maxX)
                    {
                        resolved = ZMTooltipPlacement.Right;
                    }
                    break;
                }
                case ZMTooltipPlacement.Right:
                {
                    float rightCenterX = targetRect.xMax + gap + halfW;
                    float leftCenterX = targetRect.xMin - gap - halfW;
                    if (rightCenterX > maxX && leftCenterX >= minX)
                    {
                        resolved = ZMTooltipPlacement.Left;
                    }
                    break;
                }
            }

            Vector2 pos;
            switch (resolved)
            {
                case ZMTooltipPlacement.Top:
                    pos = new Vector2(targetRect.center.x, targetRect.yMax + gap + halfH);
                    break;
                case ZMTooltipPlacement.Bottom:
                    pos = new Vector2(targetRect.center.x, targetRect.yMin - gap - halfH);
                    break;
                case ZMTooltipPlacement.Left:
                    pos = new Vector2(targetRect.xMin - gap - halfW, targetRect.center.y);
                    break;
                default: // Right
                    pos = new Vector2(targetRect.xMax + gap + halfW, targetRect.center.y);
                    break;
            }

            pos.x = Mathf.Clamp(pos.x, minX, maxX);
            pos.y = Mathf.Clamp(pos.y, minY, maxY);

            // Compute arrow position along the side facing the target, clamped within corner margins
            float maxArrowX = Mathf.Max(0f, halfW - arrowMargin);
            float maxArrowY = Mathf.Max(0f, halfH - arrowMargin);
            Vector2 arrowPos;
            float arrowRotZ;

            switch (resolved)
            {
                case ZMTooltipPlacement.Top:
                    arrowPos = new Vector2(Mathf.Clamp(targetRect.center.x - pos.x, -maxArrowX, maxArrowX), -halfH);
                    arrowRotZ = 45f;
                    break;
                case ZMTooltipPlacement.Bottom:
                    arrowPos = new Vector2(Mathf.Clamp(targetRect.center.x - pos.x, -maxArrowX, maxArrowX), halfH);
                    arrowRotZ = 225f;
                    break;
                case ZMTooltipPlacement.Left:
                    arrowPos = new Vector2(halfW, Mathf.Clamp(targetRect.center.y - pos.y, -maxArrowY, maxArrowY));
                    arrowRotZ = 135f;
                    break;
                default: // Right
                    arrowPos = new Vector2(-halfW, Mathf.Clamp(targetRect.center.y - pos.y, -maxArrowY, maxArrowY));
                    arrowRotZ = 315f;
                    break;
            }

            return new ZMTooltipLayoutResult(pos, resolved, arrowPos, arrowRotZ);
        }

        private Rect ComputeTargetRectInSpace(RectTransform target, RectTransform space)
        {
            target.GetWorldCorners(m_WorldCorners);

            Canvas targetCanvas = target.GetComponentInParent<Canvas>();
            Canvas targetRoot = targetCanvas != null ? (targetCanvas.rootCanvas != null ? targetCanvas.rootCanvas : targetCanvas) : null;
            Canvas spaceCanvas = space.GetComponentInParent<Canvas>();
            Canvas spaceRoot = spaceCanvas != null ? (spaceCanvas.rootCanvas != null ? spaceCanvas.rootCanvas : spaceCanvas) : null;

            Camera targetCam = ZMVertexChannelPacker.ResolveCanvasCamera(target);
            Camera spaceCam = ZMVertexChannelPacker.ResolveCanvasCamera(space);
            bool useScreenProjection = targetRoot != null && spaceRoot != null && !ReferenceEquals(targetRoot, spaceRoot)
                && (targetCam != null || spaceCam != null);

            float xMin = float.MaxValue;
            float xMax = float.MinValue;
            float yMin = float.MaxValue;
            float yMax = float.MinValue;

            for (int i = 0; i < 4; i++)
            {
                Vector2 local;
                if (useScreenProjection)
                {
                    Vector2 screenPt = RectTransformUtility.WorldToScreenPoint(targetCam, m_WorldCorners[i]);
                    if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(space, screenPt, spaceCam, out local))
                    {
                        Vector3 fallback = space.InverseTransformPoint(m_WorldCorners[i]);
                        local = new Vector2(fallback.x, fallback.y);
                    }
                }
                else
                {
                    Vector3 pt = space.InverseTransformPoint(m_WorldCorners[i]);
                    local = new Vector2(pt.x, pt.y);
                }

                if (local.x < xMin) xMin = local.x;
                if (local.x > xMax) xMax = local.x;
                if (local.y < yMin) yMin = local.y;
                if (local.y > yMax) yMax = local.y;
            }

            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        private Vector2 MeasureAndResizePanel(string title, string body)
        {
            if (m_PanelRect == null) return new Vector2(280f, 120f);

            float maxTextW = Mathf.Max(120f, m_MaxSize.x - m_Padding.x * 2f);
            float titleW = 0f;
            float titleH = 0f;
            bool hasTitle = !string.IsNullOrEmpty(title);

            if (m_TitleText != null && hasTitle)
            {
                Vector2 pref = m_TitleText.GetPreferredValues(title, maxTextW, 80f);
                titleW = Mathf.Min(maxTextW, pref.x);
                titleH = Mathf.Max(26f, pref.y);
            }

            float bodyW = 0f;
            float bodyH = 0f;
            if (m_BodyText != null && !string.IsNullOrEmpty(body))
            {
                Vector2 pref = m_BodyText.GetPreferredValues(body, maxTextW, m_MaxSize.y);
                bodyW = Mathf.Min(maxTextW, pref.x);
                bodyH = Mathf.Max(22f, pref.y);
            }

            float contentW = Mathf.Clamp(Mathf.Max(titleW, bodyW), 140f, maxTextW);
            float gapBetween = (hasTitle && bodyH > 0f) ? 6f : 0f;
            float panelW = contentW + m_Padding.x * 2f;
            float panelH = Mathf.Clamp(titleH + gapBetween + bodyH + m_Padding.y * 2f, 56f, m_MaxSize.y + m_Padding.y * 2f);

            m_PanelRect.sizeDelta = new Vector2(panelW, panelH);

            if (m_TitleText != null && hasTitle)
            {
                RectTransform tRt = m_TitleText.rectTransform;
                tRt.anchorMin = new Vector2(0f, 1f);
                tRt.anchorMax = new Vector2(1f, 1f);
                tRt.pivot = new Vector2(0.5f, 1f);
                tRt.anchoredPosition = new Vector2(0f, -m_Padding.y);
                tRt.sizeDelta = new Vector2(-m_Padding.x * 2f, titleH);
            }

            if (m_BodyText != null)
            {
                RectTransform bRt = m_BodyText.rectTransform;
                bRt.anchorMin = new Vector2(0f, 0f);
                bRt.anchorMax = new Vector2(1f, 1f);
                bRt.offsetMin = new Vector2(m_Padding.x, m_Padding.y);
                bRt.offsetMax = new Vector2(-m_Padding.x, -(m_Padding.y + (hasTitle ? titleH + gapBetween : 0f)));
            }

            return new Vector2(panelW, panelH);
        }

        private void EnsureDismissBackdropWired()
        {
            if (m_DismissBackdrop == null) return;
            ZMTooltipDismissBackdrop handler = m_DismissBackdrop.GetComponent<ZMTooltipDismissBackdrop>();
            if (handler == null)
            {
                handler = m_DismissBackdrop.gameObject.AddComponent<ZMTooltipDismissBackdrop>();
            }
            handler.Owner = this;
        }

        /// <summary>
        /// Isolates ZMTooltip on its own Sub-Canvas (static/dynamic batching separation), inherits host
        /// sortingLayerID / UICamera render settings, elevates sortingOrder safely above host windows,
        /// enables SDF AdditionalShaderChannels (TexCoord1|2|3), and ensures GraphicRaycaster is present.
        /// </summary>
        private void EnsureIsolatedSubCanvas(Canvas referenceCanvas = null)
        {
            Canvas subCanvas = GetComponent<Canvas>();
            if (subCanvas == null)
            {
                subCanvas = gameObject.AddComponent<Canvas>();
            }

            if (transform.parent != null)
            {
                Canvas hostCanvas = transform.parent.GetComponentInParent<Canvas>();
                int minOrder = subCanvas.sortingOrder > 0 ? subCanvas.sortingOrder : DefaultSubCanvasSortingOrder;
                ZMVertexChannelPacker.SyncSubCanvasWithHost(subCanvas, hostCanvas, minOrder);
            }
            else
            {
                int minOrder = subCanvas.sortingOrder > 0 ? subCanvas.sortingOrder : DefaultSubCanvasSortingOrder;
                ZMVertexChannelPacker.SyncStandaloneCanvasWithReference(subCanvas, referenceCanvas, minOrder);
            }

            if (GetComponent<GraphicRaycaster>() == null)
            {
                gameObject.AddComponent<GraphicRaycaster>();
            }
        }

        private static ZMTooltip EnsureInstance(RectTransform target)
        {
            Canvas targetCanvas = target != null ? target.GetComponentInParent<Canvas>() : null;
            if (s_ActiveInstance != null)
            {
                s_ActiveInstance.EnsureIsolatedSubCanvas(targetCanvas);
                return s_ActiveInstance;
            }

            ZMTooltip existing = ZMUnityCompat.FindFirstObject<ZMTooltip>(includeInactive: true);
            if (existing != null)
            {
                s_ActiveInstance = existing;
                existing.EnsureIsolatedSubCanvas(targetCanvas);
                return existing;
            }

            Canvas rootCanvas = ZMVertexChannelPacker.FindPreferredActiveRootCanvas(targetCanvas);
            if (rootCanvas == null) return null;

            var hostGo = new GameObject("ZMTooltipHost", typeof(RectTransform));
            hostGo.layer = rootCanvas.gameObject.layer;
            hostGo.transform.SetParent(rootCanvas.transform, false);
            RectTransform hostRt = hostGo.GetComponent<RectTransform>();
            hostRt.anchorMin = Vector2.zero;
            hostRt.anchorMax = Vector2.one;
            hostRt.offsetMin = Vector2.zero;
            hostRt.offsetMax = Vector2.zero;

            ZMTooltip tooltip = hostGo.AddComponent<ZMTooltip>();
            tooltip.EnsureIsolatedSubCanvas(rootCanvas);
            tooltip.EnsureVisualStructure(target);
            s_ActiveInstance = tooltip;
            return tooltip;
        }

        private void EnsureVisualStructure(RectTransform referenceTarget)
        {
            if (m_PanelRect != null && m_BodyText != null) return;

            TMP_FontAsset resolvedFont = ResolvePreferredFont(referenceTarget);

            if (m_DismissBackdrop == null)
            {
                var bgGo = new GameObject("DismissBackdrop", typeof(RectTransform));
                bgGo.layer = gameObject.layer;
                bgGo.transform.SetParent(transform, false);
                RectTransform bgRt = bgGo.GetComponent<RectTransform>();
                bgRt.anchorMin = Vector2.zero;
                bgRt.anchorMax = Vector2.one;
                bgRt.offsetMin = Vector2.zero;
                bgRt.offsetMax = Vector2.zero;

                m_DismissBackdrop = bgGo.AddComponent<ZMEmptyRaycast>();
                m_DismissBackdrop.raycastTarget = true;
            }

            if (m_PanelRect == null)
            {
                var panelGo = new GameObject("TooltipPanel", typeof(RectTransform));
                panelGo.layer = gameObject.layer;
                panelGo.transform.SetParent(transform, false);
                m_PanelRect = panelGo.GetComponent<RectTransform>();
                m_PanelRect.sizeDelta = new Vector2(300f, 110f);

                m_CanvasGroup = panelGo.AddComponent<CanvasGroup>();
                m_CanvasGroup.blocksRaycasts = true;

                ZMImage bg = panelGo.AddComponent<ZMImage>();
                bg.color = new Color(0.06f, 0.09f, 0.16f, 0.97f);
                bg.ShapeMode = ZMShapeMode.RoundedRect;
                bg.SetCornerRadii(12f);
                bg.SetOutline(1.5f, new Color(0.22f, 0.74f, 0.97f, 0.95f));
                bg.raycastTarget = true;
            }

            if (m_Arrow == null)
            {
                var arrowGo = new GameObject("Arrow", typeof(RectTransform));
                arrowGo.layer = gameObject.layer;
                arrowGo.transform.SetParent(m_PanelRect, false);
                m_Arrow = arrowGo.GetComponent<RectTransform>();
                m_Arrow.anchorMin = new Vector2(0.5f, 0.5f);
                m_Arrow.anchorMax = new Vector2(0.5f, 0.5f);
                m_Arrow.pivot = new Vector2(0.5f, 0.5f);
                m_Arrow.sizeDelta = new Vector2(14f, 14f);

                ZMImage arrowImg = arrowGo.AddComponent<ZMImage>();
                arrowImg.color = new Color(0.06f, 0.09f, 0.16f, 0.97f);
                arrowImg.ShapeMode = ZMShapeMode.RoundedRect;
                arrowImg.SetCornerRadii(2f);
                arrowImg.SetOutline(1.5f, new Color(0.22f, 0.74f, 0.97f, 0.95f));
                arrowImg.raycastTarget = false;
                arrowGo.transform.SetAsFirstSibling();
            }

            if (m_TitleText == null)
            {
                var titleGo = new GameObject("Title", typeof(RectTransform));
                titleGo.layer = gameObject.layer;
                titleGo.transform.SetParent(m_PanelRect, false);
                m_TitleText = titleGo.AddComponent<ZMText>();
                if (resolvedFont != null) m_TitleText.font = resolvedFont;
                m_TitleText.fontSize = 20f;
                m_TitleText.fontStyle = FontStyles.Bold;
                m_TitleText.color = new Color(0.97f, 0.98f, 0.99f, 1f);
                m_TitleText.alignment = TextAlignmentOptions.TopLeft;
                ZMUnityCompat.SetWordWrapping(m_TitleText, true);
                m_TitleText.raycastTarget = false;
                m_TitleText.EnableEmojiPreprocess = m_EnableEmojiPreprocess;
            }

            if (m_BodyText == null)
            {
                var bodyGo = new GameObject("Body", typeof(RectTransform));
                bodyGo.layer = gameObject.layer;
                bodyGo.transform.SetParent(m_PanelRect, false);
                m_BodyText = bodyGo.AddComponent<ZMText>();
                if (resolvedFont != null) m_BodyText.font = resolvedFont;
                m_BodyText.fontSize = 17f;
                m_BodyText.color = new Color(0.79f, 0.84f, 0.91f, 1f);
                m_BodyText.alignment = TextAlignmentOptions.TopLeft;
                ZMUnityCompat.SetWordWrapping(m_BodyText, true);
                m_BodyText.lineSpacing = 4f;
                m_BodyText.raycastTarget = false;
                m_BodyText.EnableEmojiPreprocess = m_EnableEmojiPreprocess;
            }
        }

        internal static TMP_FontAsset ResolvePreferredFont(Transform hint)
        {
            if (s_DefaultFont != null) return s_DefaultFont;

            if (hint != null)
            {
                ZMText nearText = hint.GetComponentInChildren<ZMText>(includeInactive: true);
                if (nearText != null && nearText.font != null) return nearText.font;

                Canvas rootCanvas = hint.GetComponentInParent<Canvas>();
                if (rootCanvas != null)
                {
                    ZMText canvasText = rootCanvas.GetComponentInChildren<ZMText>(includeInactive: true);
                    if (canvasText != null && canvasText.font != null) return canvasText.font;
                }
            }

            return TMP_Settings.instance != null ? TMP_Settings.defaultFontAsset : null;
        }
    }
}
