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
    /// - Returns <c>true</c> everywhere outside (blocks accidental clicks across the rest of the screen).
    /// Zero persistent Update(); smooth <see cref="FocusOn"/> transitions run on-demand via <see cref="ZMUITickManager"/>.
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMGuideMask.png")]
#endif
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasRenderer))]
    public class ZMGuideMask : MaskableGraphic, ICanvasRaycastFilter, IZMTickable
    {
        public const string GuideMaskShaderName = "ZM/UI/GuideMask";
        public const string GuideMaskDefaultMaterialResourcePath = "Materials/ZMUI_GuideMask_Default";

        private static readonly int s_HoleCenterId = Shader.PropertyToID("_HoleCenter");
        private static readonly int s_HoleHalfSizeId = Shader.PropertyToID("_HoleHalfSize");
        private static readonly int s_HoleRadiusId = Shader.PropertyToID("_HoleRadius");
        private static readonly int s_FeatherId = Shader.PropertyToID("_Feather");
        private static readonly int s_ShapeModeId = Shader.PropertyToID("_ShapeMode");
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

        private readonly Vector3[] m_TargetCorners = new Vector3[4];
        private Material m_InstanceMaterial;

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

        public float Feather
        {
            get => m_Feather;
            set
            {
                m_Feather = Mathf.Max(0.5f, value);
                SyncShaderUniforms();
            }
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
            SyncShaderUniforms();
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            EnsureCanvasChannels();
        }

        protected override void OnDisable()
        {
            StopAnimation();
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            StopAnimation();
            if (m_InstanceMaterial != null)
            {
                if (Application.isPlaying) Destroy(m_InstanceMaterial);
                else DestroyImmediate(m_InstanceMaterial);
                m_InstanceMaterial = null;
            }
            base.OnDestroy();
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

            m_Shape = shape;
            ComputeLocalBoundsForTarget(target, padding, out Vector2 center, out Vector2 size);

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            if (transitionDuration <= 0.001f || !Application.isPlaying)
            {
                StopAnimation();
                SetHoleImmediate(center, size, cornerRadius, shape);
                return;
            }

            // Start zoomed slightly wide when newly shown for a crisp spotlight focus feel
            m_StartCenter = m_HoleSize.sqrMagnitude > 1f ? m_HoleCenter : center;
            m_StartSize = m_HoleSize.sqrMagnitude > 1f ? m_HoleSize : size * 2.2f;
            m_StartRadius = m_CornerRadius;

            m_TargetCenter = center;
            m_TargetSize = size;
            m_TargetRadius = Mathf.Max(0f, cornerRadius);
            m_AnimElapsed = 0f;
            m_AnimDuration = transitionDuration;
            m_IsAnimating = true;

            EnsureRuntimeMaterial();
            SyncShaderUniforms();
            ZMUITickManager.Register(this);
        }

        public void SetHoleImmediate(Vector2 localCenter, Vector2 size, float cornerRadius = 12f, ZMGuideShape shape = ZMGuideShape.RoundedRect)
        {
            StopAnimation();
            m_Shape = shape;
            m_HoleCenter = localCenter;
            m_HoleSize = new Vector2(Mathf.Max(0f, size.x), Mathf.Max(0f, size.y));
            m_CornerRadius = Mathf.Max(0f, cornerRadius);
            EnsureRuntimeMaterial();
            SyncShaderUniforms();
        }

        public void ShowMask()
        {
            gameObject.SetActive(true);
            SyncShaderUniforms();
        }

        public void HideMask()
        {
            StopAnimation();
            gameObject.SetActive(false);
        }

        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            if (!m_IsAnimating)
            {
                StopAnimation();
                return;
            }

            m_AnimElapsed += unscaledDeltaTime;
            float t = Mathf.Clamp01(m_AnimElapsed / Mathf.Max(0.001f, m_AnimDuration));
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);

            m_HoleCenter = Vector2.LerpUnclamped(m_StartCenter, m_TargetCenter, eased);
            m_HoleSize = Vector2.LerpUnclamped(m_StartSize, m_TargetSize, eased);
            m_CornerRadius = Mathf.LerpUnclamped(m_StartRadius, m_TargetRadius, eased);
            SyncShaderUniforms();

            if (t >= 1f)
            {
                StopAnimation();
            }
        }

        /// <summary>
        /// Returns <c>false</c> inside the spotlight cutout (allowing clicks to pass through to target UI),
        /// and <c>true</c> everywhere outside (blocking accidental clicks).
        /// </summary>
        public bool IsRaycastLocationValid(Vector2 sp, Camera eventCamera)
        {
            if (!isActiveAndEnabled) return false;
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

        private void SyncShaderUniforms()
        {
            if (m_InstanceMaterial == null) return;
            m_InstanceMaterial.SetVector(s_HoleCenterId, new Vector4(m_HoleCenter.x, m_HoleCenter.y, 0f, 0f));
            m_InstanceMaterial.SetVector(s_HoleHalfSizeId, new Vector4(m_HoleSize.x * 0.5f, m_HoleSize.y * 0.5f, 0f, 0f));
            m_InstanceMaterial.SetFloat(s_HoleRadiusId, m_CornerRadius);
            m_InstanceMaterial.SetFloat(s_FeatherId, Mathf.Max(0.5f, m_Feather));
            m_InstanceMaterial.SetFloat(s_ShapeModeId, m_Shape == ZMGuideShape.Circle ? 1f : 0f);
        }

        private void StopAnimation()
        {
            m_IsAnimating = false;
            ZMUITickManager.Unregister(this);
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            SyncShaderUniforms();
        }
#endif
    }
}
