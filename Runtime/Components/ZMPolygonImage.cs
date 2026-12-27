using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// Texture-free single-DrawCall multi-dimensional attribute radar chart inheriting <see cref="MaskableGraphic"/>:
    /// - Supports 3..12 dimensions (default 6) with normalized [0..1] values;
    /// - Combines background spider-web rings, radial axis spokes, radial-gradient attribute fill polygon,
    ///   and perimeter vector outline stroke inside a single <see cref="VertexHelper"/> mesh (1 DrawCall, 0-GC);
    /// - Smooth animated morphing via <see cref="SetValues"/> driven on-demand by <see cref="ZMUITickManager"/> (zero Update()).
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMPolygonImage.png")]
#endif
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasRenderer))]
    public class ZMPolygonImage : MaskableGraphic, IZMTickable, IZMWindowVisibilityObserver
    {
        public const int MinSides = 3;
        public const int MaxSides = 12;

        [Range(MinSides, MaxSides)]
        [SerializeField] private int m_Sides = 6;
        [SerializeField] private float m_StartAngleDegrees = 90f;
        [SerializeField] private float[] m_Values = { 0.85f, 0.72f, 0.90f, 0.65f, 0.78f, 0.88f };

        [SerializeField] private Color m_CenterColor = new Color(0.22f, 0.74f, 0.97f, 0.25f);
        [SerializeField] private Color m_OuterColor = new Color(0.22f, 0.74f, 0.97f, 0.78f);

        [SerializeField] private bool m_DrawOutline = true;
        [SerializeField] private float m_OutlineWidth = 2.6f;
        [SerializeField] private Color m_OutlineColor = new Color(0.38f, 0.86f, 1f, 1f);

        [SerializeField] private bool m_DrawWebGrid = true;
        [Range(1, 8)]
        [SerializeField] private int m_WebRings = 3;
        [SerializeField] private bool m_DrawAxisSpokes = true;
        [SerializeField] private float m_WebLineWidth = 1.4f;
        [SerializeField] private Color m_WebLineColor = new Color(0.45f, 0.56f, 0.72f, 0.42f);

        [SerializeField] private float m_DefaultAnimationDuration = 0.28f;

        public int TickSlotIndex { get; set; } = -1;
        public bool IsAnimating => m_IsAnimating;

        public int Sides
        {
            get => m_Sides;
            set
            {
                int clamped = Mathf.Clamp(value, MinSides, MaxSides);
                if (m_Sides == clamped) return;
                m_Sides = clamped;
                SyncValuesArrayLength();
                SetVerticesDirty();
            }
        }

        public float StartAngleDegrees
        {
            get => m_StartAngleDegrees;
            set { m_StartAngleDegrees = value; SetVerticesDirty(); }
        }

        public Color CenterColor
        {
            get => m_CenterColor;
            set { m_CenterColor = value; SetVerticesDirty(); }
        }

        public Color OuterColor
        {
            get => m_OuterColor;
            set { m_OuterColor = value; SetVerticesDirty(); }
        }

        public bool DrawOutline
        {
            get => m_DrawOutline;
            set { m_DrawOutline = value; SetVerticesDirty(); }
        }

        public float OutlineWidth
        {
            get => m_OutlineWidth;
            set { m_OutlineWidth = Mathf.Max(0f, value); SetVerticesDirty(); }
        }

        public Color OutlineColor
        {
            get => m_OutlineColor;
            set { m_OutlineColor = value; SetVerticesDirty(); }
        }

        public bool DrawWebGrid
        {
            get => m_DrawWebGrid;
            set { m_DrawWebGrid = value; SetVerticesDirty(); }
        }

        public int WebRings
        {
            get => m_WebRings;
            set { m_WebRings = Mathf.Clamp(value, 1, 8); SetVerticesDirty(); }
        }

        public bool DrawAxisSpokes
        {
            get => m_DrawAxisSpokes;
            set { m_DrawAxisSpokes = value; SetVerticesDirty(); }
        }

        public float WebLineWidth
        {
            get => m_WebLineWidth;
            set { m_WebLineWidth = Mathf.Max(0.25f, value); SetVerticesDirty(); }
        }

        public Color WebLineColor
        {
            get => m_WebLineColor;
            set { m_WebLineColor = value; SetVerticesDirty(); }
        }

        public float DefaultAnimationDuration
        {
            get => m_DefaultAnimationDuration;
            set => m_DefaultAnimationDuration = Mathf.Max(0f, value);
        }

        // Pre-allocated scratch tables (0-GC OnPopulateMesh!)
        private readonly float[] m_CosTable = new float[MaxSides];
        private readonly float[] m_SinTable = new float[MaxSides];
        private readonly Vector2[] m_RingPoints = new Vector2[MaxSides];
        private readonly Vector2[] m_DataPoints = new Vector2[MaxSides];
        private readonly float[] m_DisplayValues = new float[MaxSides];
        private readonly float[] m_AnimStartValues = new float[MaxSides];
        private readonly float[] m_AnimTargetValues = new float[MaxSides];

        private bool m_DisplayInitialized;
        private bool m_IsAnimating;
        private float m_AnimElapsed;
        private float m_AnimDuration;
        private ZMWindowVisibilityScope m_VisibilityScope;

        protected override void Awake()
        {
            base.Awake();
            SyncValuesArrayLength();
            SyncDisplayValuesFromSerialized();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            SyncValuesArrayLength();
            if (!m_DisplayInitialized)
            {
                SyncDisplayValuesFromSerialized();
            }
            if (Application.isPlaying)
            {
                RegisterVisibilityScope();
            }
            SetVerticesDirty();
        }

        protected override void OnDisable()
        {
            UnregisterVisibilityScope();
            StopAnimation();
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
            if (!isVisible && m_IsAnimating)
            {
                for (int i = 0; i < m_Sides; i++)
                {
                    m_DisplayValues[i] = m_AnimTargetValues[i];
                }
                SetVerticesDirty();
                StopAnimation();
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

        public float GetDisplayedValue(int index)
        {
            if (index < 0 || index >= m_Sides) return 0f;
            if (!m_DisplayInitialized) SyncDisplayValuesFromSerialized();
            return m_DisplayValues[index];
        }

        /// <summary>
        /// Sets radar attribute values (normalized 0..1) with optional smooth morphing via <see cref="ZMUITickManager"/>.
        /// </summary>
        public void SetValues(IReadOnlyList<float> values, bool animated = true, float duration = -1f)
        {
            if (values == null || values.Count == 0) return;
            SyncValuesArrayLength();
            if (!m_DisplayInitialized)
            {
                SyncDisplayValuesFromSerialized();
            }

            int count = Mathf.Min(m_Sides, values.Count);
            for (int i = 0; i < count; i++)
            {
                float v = Mathf.Clamp01(values[i]);
                m_Values[i] = v;
                m_AnimStartValues[i] = m_DisplayValues[i];
                m_AnimTargetValues[i] = v;
            }
            for (int i = count; i < m_Sides; i++)
            {
                m_AnimStartValues[i] = m_DisplayValues[i];
                m_AnimTargetValues[i] = m_Values[i];
            }

            float dur = duration >= 0f ? duration : m_DefaultAnimationDuration;
            if (!animated || dur <= 0.0001f)
            {
                StopAnimation();
                for (int i = 0; i < m_Sides; i++)
                {
                    m_DisplayValues[i] = m_AnimTargetValues[i];
                }
                SetVerticesDirty();
                return;
            }

            m_AnimElapsed = 0f;
            m_AnimDuration = dur;
            m_IsAnimating = true;
            ZMUITickManager.Register(this);
        }

        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            if (!m_IsAnimating)
            {
                StopAnimation();
                return;
            }

            m_AnimElapsed += Mathf.Max(0f, unscaledDeltaTime);
            float t = m_AnimDuration > 0f ? Mathf.Clamp01(m_AnimElapsed / m_AnimDuration) : 1f;
            float inv = 1f - t;
            float eased = 1f - inv * inv * inv; // OutCubic

            for (int i = 0; i < m_Sides; i++)
            {
                m_DisplayValues[i] = Mathf.LerpUnclamped(m_AnimStartValues[i], m_AnimTargetValues[i], eased);
            }

            SetVerticesDirty();

            if (t >= 1f)
            {
                for (int i = 0; i < m_Sides; i++)
                {
                    m_DisplayValues[i] = m_AnimTargetValues[i];
                }
                StopAnimation();
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            int sides = Mathf.Clamp(m_Sides, MinSides, MaxSides);
            if (!m_DisplayInitialized)
            {
                SyncDisplayValuesFromSerialized();
            }

            Rect rect = GetPixelAdjustedRect();
            float radius = Mathf.Min(rect.width, rect.height) * 0.5f;
            if (radius <= 0.5f) return;

            Vector2 center = rect.center;
            float angleStep = -360f / sides; // Clockwise from start angle (90 deg = top)
            for (int i = 0; i < sides; i++)
            {
                float rad = (m_StartAngleDegrees + angleStep * i) * Mathf.Deg2Rad;
                m_CosTable[i] = Mathf.Cos(rad);
                m_SinTable[i] = Mathf.Sin(rad);
            }

            // 1. Background Spider-Web Grid Rings & Radial Axis Spokes (drawn first -> behind fill)
            if (m_DrawWebGrid && m_WebLineWidth > 0.05f && m_WebLineColor.a > 0.001f)
            {
                Color32 webCol = MultiplyByTint(m_WebLineColor);
                float halfW = m_WebLineWidth * 0.5f;
                int rings = Mathf.Clamp(m_WebRings, 1, 8);

                for (int r = 1; r <= rings; r++)
                {
                    float ringRadius = radius * (r / (float)rings);
                    for (int i = 0; i < sides; i++)
                    {
                        m_RingPoints[i] = new Vector2(
                            center.x + m_CosTable[i] * ringRadius,
                            center.y + m_SinTable[i] * ringRadius);
                    }

                    for (int i = 0; i < sides; i++)
                    {
                        Vector2 a = m_RingPoints[i];
                        Vector2 b = m_RingPoints[(i + 1) % sides];
                        AddLineSegmentQuad(vh, a, b, halfW, webCol);
                    }
                }

                if (m_DrawAxisSpokes)
                {
                    for (int i = 0; i < sides; i++)
                    {
                        Vector2 outerPt = new Vector2(
                            center.x + m_CosTable[i] * radius,
                            center.y + m_SinTable[i] * radius);
                        AddLineSegmentQuad(vh, center, outerPt, halfW * 0.85f, webCol);
                    }
                }
            }

            // 2. Attribute Filled Polygon Fan (Radial Center -> Outer Gradient)
            for (int i = 0; i < sides; i++)
            {
                float val = Mathf.Clamp01(m_DisplayValues[i]);
                float r = radius * val;
                m_DataPoints[i] = new Vector2(
                    center.x + m_CosTable[i] * r,
                    center.y + m_SinTable[i] * r);
            }

            Color32 centerCol = MultiplyByTint(m_CenterColor);
            Color32 outerCol = MultiplyByTint(m_OuterColor);

            int fanBaseIdx = vh.currentVertCount;
            UIVertex v = UIVertex.simpleVert;
            v.uv0 = new Vector2(0.5f, 0.5f);
            v.position = new Vector3(center.x, center.y, 0f);
            v.color = centerCol;
            vh.AddVert(v);

            for (int i = 0; i < sides; i++)
            {
                Vector2 pt = m_DataPoints[i];
                v.position = new Vector3(pt.x, pt.y, 0f);
                v.color = outerCol;
                v.uv0 = new Vector2(0.5f + m_CosTable[i] * 0.5f, 0.5f + m_SinTable[i] * 0.5f);
                vh.AddVert(v);
            }

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                vh.AddTriangle(fanBaseIdx, fanBaseIdx + 1 + i, fanBaseIdx + 1 + next);
            }

            // 3. Vector Perimeter Outline Stroke (drawn last -> crisp on top)
            if (m_DrawOutline && m_OutlineWidth > 0.05f && m_OutlineColor.a > 0.001f)
            {
                Color32 outlineCol = MultiplyByTint(m_OutlineColor);
                float halfW = m_OutlineWidth * 0.5f;
                for (int i = 0; i < sides; i++)
                {
                    Vector2 a = m_DataPoints[i];
                    Vector2 b = m_DataPoints[(i + 1) % sides];
                    AddLineSegmentQuad(vh, a, b, halfW, outlineCol);
                }
            }
        }

        private Color32 MultiplyByTint(Color c)
        {
            Color tint = color;
            return new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a * tint.a);
        }

        private static void AddLineSegmentQuad(VertexHelper vh, Vector2 a, Vector2 b, float halfThickness, Color32 col)
        {
            Vector2 dir = b - a;
            float lenSq = dir.x * dir.x + dir.y * dir.y;
            if (lenSq < 0.0001f) return;

            float invLen = 1f / Mathf.Sqrt(lenSq);
            float nx = -dir.y * invLen * halfThickness;
            float ny = dir.x * invLen * halfThickness;

            int baseIdx = vh.currentVertCount;
            UIVertex v = UIVertex.simpleVert;
            v.color = col;
            v.uv0 = Vector2.zero;

            v.position = new Vector3(a.x - nx, a.y - ny, 0f);
            vh.AddVert(v);
            v.position = new Vector3(a.x + nx, a.y + ny, 0f);
            vh.AddVert(v);
            v.position = new Vector3(b.x + nx, b.y + ny, 0f);
            vh.AddVert(v);
            v.position = new Vector3(b.x - nx, b.y - ny, 0f);
            vh.AddVert(v);

            vh.AddTriangle(baseIdx, baseIdx + 1, baseIdx + 2);
            vh.AddTriangle(baseIdx, baseIdx + 2, baseIdx + 3);
        }

        private void SyncValuesArrayLength()
        {
            int sides = Mathf.Clamp(m_Sides, MinSides, MaxSides);
            if (m_Values != null && m_Values.Length == sides) return;

            float[] next = new float[sides];
            for (int i = 0; i < sides; i++)
            {
                next[i] = (m_Values != null && i < m_Values.Length) ? Mathf.Clamp01(m_Values[i]) : 0.75f;
            }
            m_Values = next;
        }

        private void SyncDisplayValuesFromSerialized()
        {
            SyncValuesArrayLength();
            for (int i = 0; i < m_Sides; i++)
            {
                m_DisplayValues[i] = Mathf.Clamp01(m_Values[i]);
                m_AnimStartValues[i] = m_DisplayValues[i];
                m_AnimTargetValues[i] = m_DisplayValues[i];
            }
            m_DisplayInitialized = true;
        }

        private void StopAnimation()
        {
            m_IsAnimating = false;
            ZMUITickManager.Unregister(this);
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            raycastTarget = false;
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            m_Sides = Mathf.Clamp(m_Sides, MinSides, MaxSides);
            m_OutlineWidth = Mathf.Max(0f, m_OutlineWidth);
            m_WebRings = Mathf.Clamp(m_WebRings, 1, 8);
            m_WebLineWidth = Mathf.Max(0.25f, m_WebLineWidth);
            m_DefaultAnimationDuration = Mathf.Max(0f, m_DefaultAnimationDuration);
            SyncValuesArrayLength();
            SyncDisplayValuesFromSerialized();
            SetVerticesDirty();
        }
#endif
    }
}
