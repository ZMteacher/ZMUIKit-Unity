using UnityEngine;
using UnityEngine.UI;
using ZM.UIKit.Core;

namespace ZM.UIKit.Components
{
    public enum ZMGuideShape : byte
    {
        [InspectorName("圆角矩形")]
        RoundedRect = 0,
        [InspectorName("圆形 / 椭圆")]
        Circle = 1
    }

    /// <summary>
    /// Single-pass 4-vertex SDF tutorial spotlight mask with feathered Circle or RoundedRect cutout.
    /// Implements <see cref="ICanvasRaycastFilter"/>:
    /// - Returns <c>false</c> inside the highlighted cutout (passes clicks cleanly to the target button underneath);
    /// - Returns <c>true</c> everywhere outside (blocks accidental clicks across the rest of the screen),
    ///   and optionally blocks all input during animated transitions (<see cref="BlockInputWhileAnimating"/>).
    /// Uses <c>_MaskRect</c> + quad UV in the shader so GPU visual cutout and C# raycast filtering share
    /// 100% identical local <see cref="RectTransform"/> coordinates under any nesting, asymmetric
    /// <see cref="ZMSafeArea"/>, scale, or pivot.
    /// Supports automatic full-bleed expansion to the root <see cref="Canvas"/> (<see cref="FullBleedToRootCanvas"/>),
    /// dynamic target tracking across 180° landscape flips / layout shifts (<see cref="TrackTarget"/>),
    /// and 0-GC safe-area bubble clamping (<see cref="ClampRectToSafeArea"/>).
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMGuideMask.png")]
#endif
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasRenderer))]
    public class ZMGuideMask : MaskableGraphic, ICanvasRaycastFilter, IZMTickable, IZMSafeAreaChangeListener
    {
        public const string GuideMaskShaderName = "ZM/UI/GuideMask";
        public const string GuideMaskDefaultMaterialResourcePath = "Materials/ZMUI_GuideMask_Default";

        private const float TargetTrackEpsilonSq = 0.25f; // 0.5px squared

        private static readonly int s_MaskRectId = Shader.PropertyToID("_MaskRect");
        private static readonly int s_HoleCenterId = Shader.PropertyToID("_HoleCenter");
        private static readonly int s_HoleHalfSizeId = Shader.PropertyToID("_HoleHalfSize");
        private static readonly int s_HoleRadiusId = Shader.PropertyToID("_HoleRadius");
        private static readonly int s_FeatherId = Shader.PropertyToID("_Feather");
        private static readonly int s_ShapeModeId = Shader.PropertyToID("_ShapeMode");
        private static readonly Vector3[] s_ClampCorners = new Vector3[4];
        private static Shader s_CachedGuideShader;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_CachedGuideShader = null;
        }

        [SerializeField] private ZMGuideShape m_Shape = ZMGuideShape.RoundedRect;
        [SerializeField] private Vector2 m_HoleCenter;
        [SerializeField] private Vector2 m_HoleSize = new Vector2(200f, 80f);
        [SerializeField] private float m_CornerRadius = 12f;
        [SerializeField] private float m_Feather = 8f;
        [Tooltip("开启后，即使遮罩被嵌套在 ZMSafeArea 等非全屏容器内，也会自动向外扩展铺满根 Canvas 物理全屏，消除刘海与超宽屏漏边。")]
        [SerializeField] private bool m_FullBleedToRootCanvas = true;
        [Tooltip("开启后，聚焦目标因 180° 横屏翻转、安全区变更或布局重排发生位移时，挖洞自动跟随目标位置。")]
        [SerializeField] private bool m_TrackTarget = true;
        [Tooltip("开启后，聚光灯缩圈/飞移过渡动画期间拦截全屏点击，防止误触底层按钮。")]
        [SerializeField] private bool m_BlockInputWhileAnimating = true;

        private readonly Vector3[] m_TargetCorners = new Vector3[4];
        private readonly Vector3[] m_RootCorners = new Vector3[4];
        private Material m_InstanceMaterial;

        // Focused target tracking & first-focus state
        private RectTransform m_FocusedTarget;
        private Vector2 m_FocusedPadding;
        private float m_FocusedCornerRadius = 12f;
        private ZMGuideShape m_FocusedShape = ZMGuideShape.RoundedRect;
        private bool m_HasFocusedOnce;
        private bool m_ApplyingFullBleed;

        // On-demand transition state
        private bool m_IsAnimating;
        private Vector2 m_StartCenter;
        private Vector2 m_StartSize;
        private float m_StartRadius;
        private Vector2 m_TargetCenter;
        private Vector2 m_TargetSize;
        private float m_TargetRadius;
        private float m_AnimElapsed;
        private float m_AnimDuration;

        public int TickSlotIndex { get; set; } = -1;

        public ZMGuideShape Shape
        {
            get => m_Shape;
            set
            {
                m_Shape = value;
                SyncShaderUniforms();
            }
        }

        public Vector2 HoleCenter => m_HoleCenter;
        public Vector2 HoleSize => m_HoleSize;
        public float CornerRadius => m_CornerRadius;
        public bool IsAnimating => m_IsAnimating;
        public RectTransform FocusedTarget => m_FocusedTarget;

        public float Feather
        {
            get => m_Feather;
            set
            {
                m_Feather = Mathf.Max(0.5f, value);
                SyncShaderUniforms();
            }
        }

        public bool FullBleedToRootCanvas
        {
            get => m_FullBleedToRootCanvas;
            set
            {
                if (m_FullBleedToRootCanvas == value) return;
                m_FullBleedToRootCanvas = value;
                if (isActiveAndEnabled)
                {
                    ApplyFullBleedIfNeeded();
                    RefreshFocusedTargetImmediate();
                    SyncShaderUniforms();
                }
            }
        }

        public bool TrackTarget
        {
            get => m_TrackTarget;
            set
            {
                if (m_TrackTarget == value) return;
                m_TrackTarget = value;
                if (m_TrackTarget && isActiveAndEnabled && m_FocusedTarget != null)
                {
                    RefreshFocusedTargetImmediate();
                }
                UpdateTickRegistration();
            }
        }

        public bool BlockInputWhileAnimating
        {
            get => m_BlockInputWhileAnimating;
            set => m_BlockInputWhileAnimating = value;
        }

        public override Material defaultMaterial
        {
            get
            {
                EnsureRuntimeMaterial();
                return m_InstanceMaterial != null ? m_InstanceMaterial : base.defaultMaterial;
            }
        }

        protected override void Awake()
        {
            base.Awake();
            if (color == Color.white)
            {
                color = new Color(0f, 0f, 0f, 0.72f);
            }
            raycastTarget = true;
            EnsureRuntimeMaterial();
            SyncShaderUniforms();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            EnsureRuntimeMaterial();
            EnsureCanvasChannels();
            ApplyFullBleedIfNeeded();
            SyncShaderUniforms();
            ZMScreenSafeAreaMonitor.Subscribe(this);
            UpdateTickRegistration();
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            EnsureCanvasChannels();
            if (isActiveAndEnabled && !m_ApplyingFullBleed)
            {
                ApplyFullBleedIfNeeded();
                RefreshFocusedTargetImmediate();
                SyncShaderUniforms();
            }
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (!isActiveAndEnabled) return;

            if (!m_ApplyingFullBleed)
            {
                ApplyFullBleedIfNeeded();
            }
            RefreshFocusedTargetImmediate();
            SyncShaderUniforms();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            base.OnPopulateMesh(vh);
            SyncMaskRectUniform();
        }

        protected override void OnDisable()
        {
            StopAnimationAndTracking();
            m_FocusedTarget = null;
            m_HasFocusedOnce = false;
            ZMScreenSafeAreaMonitor.Unsubscribe(this);
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            StopAnimationAndTracking();
            m_FocusedTarget = null;
            m_HasFocusedOnce = false;
            ZMScreenSafeAreaMonitor.Unsubscribe(this);
            if (m_InstanceMaterial != null)
            {
                if (Application.isPlaying) Destroy(m_InstanceMaterial);
                else DestroyImmediate(m_InstanceMaterial);
                m_InstanceMaterial = null;
            }
            base.OnDestroy();
        }

        public void OnScreenSafeAreaChanged()
        {
            if (!isActiveAndEnabled) return;
            ApplyFullBleedIfNeeded();
            RefreshFocusedTargetImmediate();
            SyncShaderUniforms();
        }

        /// <summary>
        /// Highlights a target <see cref="RectTransform"/> with optional padding and smooth zoom transition.
        /// </summary>
        public void FocusOn(
            RectTransform target,
            Vector2 padding,
            float cornerRadius = 12f,
            float transitionDuration = 0.25f,
            ZMGuideShape shape = ZMGuideShape.RoundedRect)
        {
            if (target == null) return;

            m_FocusedTarget = target;
            m_FocusedPadding = padding;
            m_FocusedCornerRadius = Mathf.Max(0f, cornerRadius);
            m_FocusedShape = shape;
            m_Shape = shape;

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            ApplyFullBleedIfNeeded();
            ComputeLocalBoundsForTarget(target, padding, out Vector2 center, out Vector2 size);

            if (transitionDuration <= 0.001f || !Application.isPlaying)
            {
                m_IsAnimating = false;
                m_HoleCenter = center;
                m_HoleSize = new Vector2(Mathf.Max(0f, size.x), Mathf.Max(0f, size.y));
                m_CornerRadius = m_FocusedCornerRadius;
                m_TargetCenter = m_HoleCenter;
                m_TargetSize = m_HoleSize;
                m_TargetRadius = m_CornerRadius;
                m_HasFocusedOnce = true;

                EnsureRuntimeMaterial();
                SyncShaderUniforms();
                UpdateTickRegistration();
                return;
            }

            // First focus starts zoomed 2.2x in-place around the target; subsequent focuses glide smoothly from previous hole
            if (m_HasFocusedOnce)
            {
                m_StartCenter = m_HoleCenter;
                m_StartSize = m_HoleSize;
                m_StartRadius = m_CornerRadius;
            }
            else
            {
                m_StartCenter = center;
                m_StartSize = size * 2.2f;
                m_StartRadius = m_FocusedCornerRadius * 2.2f;
                m_HoleCenter = m_StartCenter;
                m_HoleSize = m_StartSize;
                m_CornerRadius = m_StartRadius;
            }
            m_HasFocusedOnce = true;

            m_TargetCenter = center;
            m_TargetSize = size;
            m_TargetRadius = m_FocusedCornerRadius;
            m_AnimElapsed = 0f;
            m_AnimDuration = transitionDuration;
            m_IsAnimating = true;

            EnsureRuntimeMaterial();
            SyncShaderUniforms();
            UpdateTickRegistration();
        }

        public void SetHoleImmediate(Vector2 localCenter, Vector2 size, float cornerRadius = 12f, ZMGuideShape shape = ZMGuideShape.RoundedRect)
        {
            m_IsAnimating = false;
            m_FocusedTarget = null;
            m_Shape = shape;
            m_HoleCenter = localCenter;
            m_HoleSize = new Vector2(Mathf.Max(0f, size.x), Mathf.Max(0f, size.y));
            m_CornerRadius = Mathf.Max(0f, cornerRadius);
            m_TargetCenter = m_HoleCenter;
            m_TargetSize = m_HoleSize;
            m_TargetRadius = m_CornerRadius;
            m_HasFocusedOnce = true;

            EnsureRuntimeMaterial();
            SyncShaderUniforms();
            UpdateTickRegistration();
        }

        public void ShowMask()
        {
            gameObject.SetActive(true);
            ApplyFullBleedIfNeeded();
            SyncShaderUniforms();
        }

        public void HideMask()
        {
            StopAnimationAndTracking();
            m_FocusedTarget = null;
            m_HasFocusedOnce = false;
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Ensures this mask stretches across the full physical root <see cref="Canvas"/> bounds when
        /// <see cref="FullBleedToRootCanvas"/> is enabled, even if mistakenly nested inside an inset
        /// <see cref="ZMSafeArea"/> or sub-window container.
        /// </summary>
        public void ApplyFullBleedIfNeeded()
        {
            if (!m_FullBleedToRootCanvas || m_ApplyingFullBleed) return;

            RectTransform selfRt = rectTransform;
            if (selfRt == null) return;

            RectTransform parentRt = selfRt.parent as RectTransform;
            if (parentRt == null) return;

            Canvas selfCanvas = canvas != null ? canvas : GetComponentInParent<Canvas>();
            if (selfCanvas == null) return;

            Canvas rootCanvas = selfCanvas.rootCanvas != null ? selfCanvas.rootCanvas : selfCanvas;
            RectTransform rootRt = rootCanvas.transform as RectTransform;
            if (rootRt == null) return;

            // Fast path: directly under full-screen root Canvas -> keep standard full stretch with zero extra math
            if (ReferenceEquals(parentRt, rootRt))
            {
                ApplyStretchRectIfChanged(selfRt, Vector2.zero, Vector2.zero);
                return;
            }

            Rect rootRect = rootRt.rect;
            if (rootRect.width <= 0.01f || rootRect.height <= 0.01f) return;

            rootRt.GetWorldCorners(m_RootCorners);
            Matrix4x4 parentWorldToLocal = parentRt.worldToLocalMatrix;

            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float maxX = float.MinValue;
            float maxY = float.MinValue;

            for (int i = 0; i < 4; i++)
            {
                Vector3 local = parentWorldToLocal.MultiplyPoint3x4(m_RootCorners[i]);
                if (local.x < minX) minX = local.x;
                if (local.y < minY) minY = local.y;
                if (local.x > maxX) maxX = local.x;
                if (local.y > maxY) maxY = local.y;
            }

            if (maxX <= minX || maxY <= minY) return;

            Rect parentRect = parentRt.rect;
            Vector2 desiredOffsetMin = new Vector2(minX - parentRect.xMin, minY - parentRect.yMin);
            Vector2 desiredOffsetMax = new Vector2(maxX - parentRect.xMax, maxY - parentRect.yMax);

            ApplyStretchRectIfChanged(selfRt, desiredOffsetMin, desiredOffsetMax);
        }

        private void ApplyStretchRectIfChanged(RectTransform rt, Vector2 desiredOffsetMin, Vector2 desiredOffsetMax)
        {
            const float epsSq = 0.0001f;
            bool needChange = (rt.anchorMin - Vector2.zero).sqrMagnitude > epsSq
                || (rt.anchorMax - Vector2.one).sqrMagnitude > epsSq
                || (rt.offsetMin - desiredOffsetMin).sqrMagnitude > epsSq
                || (rt.offsetMax - desiredOffsetMax).sqrMagnitude > epsSq;

            if (!needChange) return;

            m_ApplyingFullBleed = true;
            try
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = desiredOffsetMin;
                rt.offsetMax = desiredOffsetMax;
            }
            finally
            {
                m_ApplyingFullBleed = false;
            }
        }

        /// <summary>
        /// Immediately re-evaluates the focused target's local cutout bounds (e.g. after safe-area or resolution change).
        /// </summary>
        public void RefreshFocusedTargetImmediate()
        {
            if (!m_TrackTarget) return;
            if (m_FocusedTarget == null)
            {
                UpdateTickRegistration();
                return;
            }

            ComputeLocalBoundsForTarget(m_FocusedTarget, m_FocusedPadding, out Vector2 currentCenter, out Vector2 currentSize);
            if (m_IsAnimating)
            {
                m_TargetCenter = currentCenter;
                m_TargetSize = currentSize;
            }
            else if ((currentCenter - m_HoleCenter).sqrMagnitude > TargetTrackEpsilonSq
                || (currentSize - m_HoleSize).sqrMagnitude > TargetTrackEpsilonSq)
            {
                m_HoleCenter = currentCenter;
                m_HoleSize = currentSize;
                m_TargetCenter = currentCenter;
                m_TargetSize = currentSize;
                SyncShaderUniforms();
            }
        }

        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            bool hasValidTarget = m_FocusedTarget != null;
            if (!hasValidTarget && m_FocusedTarget is object)
            {
                // Target UnityEngine.Object was destroyed -> drop managed reference cleanly
                m_FocusedTarget = null;
            }

            if (m_TrackTarget && hasValidTarget)
            {
                ComputeLocalBoundsForTarget(m_FocusedTarget, m_FocusedPadding, out Vector2 currentCenter, out Vector2 currentSize);
                if (m_IsAnimating)
                {
                    if ((currentCenter - m_TargetCenter).sqrMagnitude > TargetTrackEpsilonSq
                        || (currentSize - m_TargetSize).sqrMagnitude > TargetTrackEpsilonSq)
                    {
                        m_TargetCenter = currentCenter;
                        m_TargetSize = currentSize;
                    }
                }
                else if ((currentCenter - m_HoleCenter).sqrMagnitude > TargetTrackEpsilonSq
                    || (currentSize - m_HoleSize).sqrMagnitude > TargetTrackEpsilonSq)
                {
                    m_HoleCenter = currentCenter;
                    m_HoleSize = currentSize;
                    m_TargetCenter = currentCenter;
                    m_TargetSize = currentSize;
                    SyncShaderUniforms();
                }
            }

            if (m_IsAnimating)
            {
                m_AnimElapsed += unscaledDeltaTime;
                float t = Mathf.Clamp01(m_AnimElapsed / Mathf.Max(0.001f, m_AnimDuration));
                float eased = 1f - (1f - t) * (1f - t) * (1f - t);

                m_HoleCenter = Vector2.LerpUnclamped(m_StartCenter, m_TargetCenter, eased);
                m_HoleSize = Vector2.LerpUnclamped(m_StartSize, m_TargetSize, eased);
                m_CornerRadius = Mathf.LerpUnclamped(m_StartRadius, m_TargetRadius, eased);
                SyncShaderUniforms();

                if (t >= 1f)
                {
                    m_HoleCenter = m_TargetCenter;
                    m_HoleSize = m_TargetSize;
                    m_CornerRadius = m_TargetRadius;
                    m_IsAnimating = false;
                    SyncShaderUniforms();
                }
            }

            if (!ShouldRemainTicking())
            {
                ZMUITickManager.Unregister(this);
            }
        }

        /// <summary>
        /// Zero-GC utility clamping any tutorial bubble / finger hint <see cref="RectTransform"/>
        /// inside the current <see cref="Screen.safeArea"/> (mapped onto <paramref name="rootCanvas"/>)
        /// with optional inward <paramref name="padding"/> so tooltips never clip into notches or rounded corners.
        /// Returns <c>true</c> if the rect was shifted into the safe area.
        /// </summary>
        public static bool ClampRectToSafeArea(RectTransform tipRect, Canvas rootCanvas = null, Vector2 padding = default)
        {
            if (tipRect == null) return false;

            if (rootCanvas == null)
            {
                Canvas parentCanvas = tipRect.GetComponentInParent<Canvas>();
                rootCanvas = parentCanvas != null
                    ? (parentCanvas.rootCanvas != null ? parentCanvas.rootCanvas : parentCanvas)
                    : null;
            }
            if (rootCanvas == null) return false;

            RectTransform rootRt = rootCanvas.transform as RectTransform;
            if (rootRt == null) return false;

            Rect rootRect = rootRt.rect;
            if (rootRect.width <= 0.01f || rootRect.height <= 0.01f) return false;

            int screenW = ZMScreenSafeAreaMonitor.CurrentScreenWidth;
            int screenH = ZMScreenSafeAreaMonitor.CurrentScreenHeight;
            if (screenW <= 0 || screenH <= 0) return false;

            Rect safeArea = ZMScreenSafeAreaMonitor.CurrentSafeArea;
            float normMinX = Mathf.Clamp01(safeArea.xMin / screenW);
            float normMaxX = Mathf.Clamp01(safeArea.xMax / screenW);
            float normMinY = Mathf.Clamp01(safeArea.yMin / screenH);
            float normMaxY = Mathf.Clamp01(safeArea.yMax / screenH);

            float safeMinX = Mathf.Lerp(rootRect.xMin, rootRect.xMax, normMinX) + padding.x;
            float safeMaxX = Mathf.Lerp(rootRect.xMin, rootRect.xMax, normMaxX) - padding.x;
            float safeMinY = Mathf.Lerp(rootRect.yMin, rootRect.yMax, normMinY) + padding.y;
            float safeMaxY = Mathf.Lerp(rootRect.yMin, rootRect.yMax, normMaxY) - padding.y;

            if (safeMinX > safeMaxX)
            {
                float mid = (safeMinX + safeMaxX) * 0.5f;
                safeMinX = mid;
                safeMaxX = mid;
            }
            if (safeMinY > safeMaxY)
            {
                float mid = (safeMinY + safeMaxY) * 0.5f;
                safeMinY = mid;
                safeMaxY = mid;
            }

            tipRect.GetWorldCorners(s_ClampCorners);
            Matrix4x4 rootWorldToLocal = rootRt.worldToLocalMatrix;

            float tipMinX = float.MaxValue;
            float tipMinY = float.MaxValue;
            float tipMaxX = float.MinValue;
            float tipMaxY = float.MinValue;

            for (int i = 0; i < 4; i++)
            {
                Vector3 local = rootWorldToLocal.MultiplyPoint3x4(s_ClampCorners[i]);
                if (local.x < tipMinX) tipMinX = local.x;
                if (local.y < tipMinY) tipMinY = local.y;
                if (local.x > tipMaxX) tipMaxX = local.x;
                if (local.y > tipMaxY) tipMaxY = local.y;
            }

            float dx = 0f;
            float tipW = tipMaxX - tipMinX;
            float safeW = safeMaxX - safeMinX;
            if (tipW >= safeW)
            {
                dx = ((safeMinX + safeMaxX) - (tipMinX + tipMaxX)) * 0.5f;
            }
            else if (tipMinX < safeMinX)
            {
                dx = safeMinX - tipMinX;
            }
            else if (tipMaxX > safeMaxX)
            {
                dx = safeMaxX - tipMaxX;
            }

            float dy = 0f;
            float tipH = tipMaxY - tipMinY;
            float safeH = safeMaxY - safeMinY;
            if (tipH >= safeH)
            {
                dy = ((safeMinY + safeMaxY) - (tipMinY + tipMaxY)) * 0.5f;
            }
            else if (tipMinY < safeMinY)
            {
                dy = safeMinY - tipMinY;
            }
            else if (tipMaxY > safeMaxY)
            {
                dy = safeMaxY - tipMaxY;
            }

            if (Mathf.Abs(dx) < 0.001f && Mathf.Abs(dy) < 0.001f)
            {
                return false;
            }

            Vector3 worldDelta = rootRt.TransformVector(new Vector3(dx, dy, 0f));
            tipRect.position += worldDelta;
            return true;
        }

        /// <summary>
        /// Returns <c>false</c> inside the spotlight cutout (allowing clicks to pass through to target UI),
        /// and <c>true</c> everywhere outside (blocking accidental clicks).
        /// While animating with <see cref="BlockInputWhileAnimating"/> enabled, returns <c>true</c> globally.
        /// </summary>
        public bool IsRaycastLocationValid(Vector2 sp, Camera eventCamera)
        {
            if (!isActiveAndEnabled) return false;
            if (m_IsAnimating && m_BlockInputWhileAnimating) return true;

            Camera resolvedCam = ZMVertexChannelPacker.ResolveCanvasCamera(this, eventCamera);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, sp, resolvedCam, out Vector2 localPoint))
            {
                return true;
            }

            return !IsLocalPointInsideCutout(localPoint);
        }

        public bool IsLocalPointInsideCutout(Vector2 localPoint)
        {
            Vector2 halfSize = m_HoleSize * 0.5f;
            if (halfSize.x <= 0.01f || halfSize.y <= 0.01f) return false;

            Vector2 p = localPoint - m_HoleCenter;
            if (m_Shape == ZMGuideShape.Circle)
            {
                float radius = Mathf.Max(halfSize.x, halfSize.y);
                return p.sqrMagnitude <= radius * radius;
            }

            // Rounded rectangle SDF check (dist <= 0 means inside cutout)
            float r = Mathf.Min(m_CornerRadius, Mathf.Min(halfSize.x, halfSize.y));
            Vector2 q = new Vector2(Mathf.Abs(p.x) - halfSize.x + r, Mathf.Abs(p.y) - halfSize.y + r);
            float outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude;
            float inside = Mathf.Min(Mathf.Max(q.x, q.y), 0f);
            float dist = outside + inside - r;
            return dist <= 0f;
        }

        private void ComputeLocalBoundsForTarget(RectTransform target, Vector2 padding, out Vector2 center, out Vector2 size)
        {
            target.GetWorldCorners(m_TargetCorners);

            Canvas targetCanvas = target.GetComponentInParent<Canvas>();
            Canvas targetRoot = targetCanvas != null ? (targetCanvas.rootCanvas != null ? targetCanvas.rootCanvas : targetCanvas) : null;
            Canvas selfCanvas = canvas != null ? canvas : GetComponentInParent<Canvas>();
            Canvas selfRoot = selfCanvas != null ? (selfCanvas.rootCanvas != null ? selfCanvas.rootCanvas : selfCanvas) : null;

            Camera targetCam = ZMVertexChannelPacker.ResolveCanvasCamera(target);
            Camera selfCam = ZMVertexChannelPacker.ResolveCanvasCamera(this);
            bool useScreenProjection = targetRoot != null && selfRoot != null && !ReferenceEquals(targetRoot, selfRoot)
                && (targetCam != null || selfCam != null);

            Matrix4x4 worldToLocal = rectTransform.worldToLocalMatrix;

            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float maxX = float.MinValue;
            float maxY = float.MinValue;

            for (int i = 0; i < 4; i++)
            {
                Vector2 local;
                if (useScreenProjection)
                {
                    Vector2 screenPt = RectTransformUtility.WorldToScreenPoint(targetCam, m_TargetCorners[i]);
                    if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPt, selfCam, out local))
                    {
                        Vector3 fallback = worldToLocal.MultiplyPoint3x4(m_TargetCorners[i]);
                        local = new Vector2(fallback.x, fallback.y);
                    }
                }
                else
                {
                    Vector3 pt = worldToLocal.MultiplyPoint3x4(m_TargetCorners[i]);
                    local = new Vector2(pt.x, pt.y);
                }

                if (local.x < minX) minX = local.x;
                if (local.y < minY) minY = local.y;
                if (local.x > maxX) maxX = local.x;
                if (local.y > maxY) maxY = local.y;
            }

            minX -= padding.x;
            maxX += padding.x;
            minY -= padding.y;
            maxY += padding.y;

            center = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
            size = new Vector2(Mathf.Max(0f, maxX - minX), Mathf.Max(0f, maxY - minY));
        }

        private void EnsureCanvasChannels()
        {
            if (canvas != null)
            {
                ZMVertexChannelPacker.EnsureCanvasChannels(canvas);
            }
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                ZMVertexChannelPacker.EnsureAllAncestorCanvasChannels(this);
            }
#endif
        }

        private void EnsureRuntimeMaterial()
        {
            if (m_InstanceMaterial != null) return;

            if (s_CachedGuideShader == null)
            {
                Material template = Resources.Load<Material>(GuideMaskDefaultMaterialResourcePath);
                if (template != null && template.shader != null && template.shader.isSupported)
                {
                    s_CachedGuideShader = template.shader;
                }
                else
                {
                    s_CachedGuideShader = Shader.Find(GuideMaskShaderName);
                }
            }

            if (s_CachedGuideShader != null)
            {
                m_InstanceMaterial = new Material(s_CachedGuideShader)
                {
                    name = "ZMGuideMask_RuntimeMat",
                    hideFlags = HideFlags.HideAndDontSave
                };
                SetMaterialDirty();
            }
        }

        private void SyncMaskRectUniform()
        {
            if (m_InstanceMaterial == null) return;
            Rect r = rectTransform.rect;
            m_InstanceMaterial.SetVector(s_MaskRectId, new Vector4(r.xMin, r.yMin, r.width, r.height));
        }

        private void SyncShaderUniforms()
        {
            if (m_InstanceMaterial == null) return;
            SyncMaskRectUniform();
            m_InstanceMaterial.SetVector(s_HoleCenterId, new Vector4(m_HoleCenter.x, m_HoleCenter.y, 0f, 0f));
            m_InstanceMaterial.SetVector(s_HoleHalfSizeId, new Vector4(m_HoleSize.x * 0.5f, m_HoleSize.y * 0.5f, 0f, 0f));
            m_InstanceMaterial.SetFloat(s_HoleRadiusId, m_CornerRadius);
            m_InstanceMaterial.SetFloat(s_FeatherId, Mathf.Max(0.5f, m_Feather));
            m_InstanceMaterial.SetFloat(s_ShapeModeId, m_Shape == ZMGuideShape.Circle ? 1f : 0f);
        }

        private bool ShouldRemainTicking()
        {
            return isActiveAndEnabled && (m_IsAnimating || (m_TrackTarget && m_FocusedTarget != null));
        }

        private void UpdateTickRegistration()
        {
            if (ShouldRemainTicking())
            {
                ZMUITickManager.Register(this);
            }
            else
            {
                ZMUITickManager.Unregister(this);
            }
        }

        private void StopAnimationAndTracking()
        {
            m_IsAnimating = false;
            ZMUITickManager.Unregister(this);
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            if (isActiveAndEnabled && !m_ApplyingFullBleed)
            {
                ApplyFullBleedIfNeeded();
            }
            SyncShaderUniforms();
        }
#endif
    }
}
