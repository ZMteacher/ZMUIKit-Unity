using UnityEngine;
using UnityEngine.UIElements;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Procedural HiDPI GPU vector icon kinds for <see cref="ZMUIKitWindow"/> (zero external PNG/SVG dependencies).
    /// </summary>
    public enum ZMUIKitIconKind
    {
        BrandLogo = 0,
        Interaction = 1,
        Globe = 2,
        Activity = 3,
        Layers = 4,
        Migration = 5,
        Components = 6,
        ShieldCheck = 7,
        Alert = 8,
        Check = 9,
        External = 10,
        Refresh = 11,
        Folder = 12,
        SlashOff = 13,
        Sparkle = 14,
        InfoCircle = 15,
        Sliders = 16,
        Font = 17,
        Palette = 18,
        Emoji = 19,
        Close = 20
    }

    /// <summary>
    /// Procedural <c>Painter2D</c> vector icon VisualElement (safe no-op placeholder on Unity 2021.3).
    /// </summary>
    public sealed class ZMUIKitVectorIcon : VisualElement
    {
        private ZMUIKitIconKind m_Kind;
        private Color m_StrokeColor;
        private readonly float m_LineWidth;

        public ZMUIKitIconKind Kind
        {
            get => m_Kind;
            set
            {
                if (m_Kind == value) return;
                m_Kind = value;
                MarkDirtyRepaint();
            }
        }

        public Color StrokeColor
        {
            get => m_StrokeColor;
            set
            {
                if (m_StrokeColor == value) return;
                m_StrokeColor = value;
                MarkDirtyRepaint();
            }
        }

        public ZMUIKitVectorIcon(ZMUIKitIconKind kind, Color strokeColor, float size = 16f, float lineWidth = 1.75f)
        {
            m_Kind = kind;
            m_StrokeColor = strokeColor;
            m_LineWidth = lineWidth;

            pickingMode = PickingMode.Ignore;
            style.width = size;
            style.height = size;
            style.flexShrink = 0;

#if UNITY_2022_1_OR_NEWER
            generateVisualContent += OnGenerateVisualContent;
#endif
        }

#if UNITY_2022_1_OR_NEWER
        private void OnGenerateVisualContent(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            if (r.width <= 1f || r.height <= 1f) return;

            Painter2D p = mgc.painter2D;
            p.strokeColor = m_StrokeColor;
            p.fillColor = m_StrokeColor;
            p.lineWidth = m_LineWidth;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            float w = r.width;
            float h = r.height;
            Vector2 Pt(float nx, float ny) => new Vector2(r.x + nx * w, r.y + ny * h);

            switch (m_Kind)
            {
                case ZMUIKitIconKind.BrandLogo:
                    DrawRect(p, Pt(0.12f, 0.12f), w * 0.76f, h * 0.76f);
                    DrawRect(p, Pt(0.26f, 0.26f), w * 0.20f, h * 0.20f);
                    DrawRect(p, Pt(0.54f, 0.26f), w * 0.20f, h * 0.20f);
                    DrawLine(p, Pt(0.26f, 0.64f), Pt(0.74f, 0.64f));
                    DrawLine(p, Pt(0.26f, 0.76f), Pt(0.58f, 0.76f));
                    break;

                case ZMUIKitIconKind.Interaction:
                    DrawRect(p, Pt(0.14f, 0.14f), w * 0.72f, h * 0.72f);
                    p.BeginPath();
                    p.Arc(Pt(0.50f, 0.50f), w * 0.15f, 0f, 360f);
                    p.Stroke();
                    DrawLine(p, Pt(0.50f, 0.06f), Pt(0.50f, 0.24f));
                    DrawLine(p, Pt(0.50f, 0.76f), Pt(0.50f, 0.94f));
                    DrawLine(p, Pt(0.06f, 0.50f), Pt(0.24f, 0.50f));
                    DrawLine(p, Pt(0.76f, 0.50f), Pt(0.94f, 0.50f));
                    break;

                case ZMUIKitIconKind.Globe:
                    p.BeginPath();
                    p.Arc(Pt(0.50f, 0.50f), w * 0.38f, 0f, 360f);
                    p.Stroke();
                    DrawLine(p, Pt(0.12f, 0.50f), Pt(0.88f, 0.50f));
                    DrawLine(p, Pt(0.50f, 0.12f), Pt(0.50f, 0.88f));
                    DrawPolyline(p, Pt(0.50f, 0.12f), Pt(0.32f, 0.50f), Pt(0.50f, 0.88f));
                    DrawPolyline(p, Pt(0.50f, 0.12f), Pt(0.68f, 0.50f), Pt(0.50f, 0.88f));
                    break;

                case ZMUIKitIconKind.Activity:
                    DrawPolyline(p,
                        Pt(0.08f, 0.52f),
                        Pt(0.28f, 0.52f),
                        Pt(0.40f, 0.18f),
                        Pt(0.58f, 0.84f),
                        Pt(0.72f, 0.52f),
                        Pt(0.92f, 0.52f));
                    break;

                case ZMUIKitIconKind.Layers:
                    p.BeginPath();
                    p.MoveTo(Pt(0.50f, 0.14f));
                    p.LineTo(Pt(0.88f, 0.34f));
                    p.LineTo(Pt(0.50f, 0.54f));
                    p.LineTo(Pt(0.12f, 0.34f));
                    p.ClosePath();
                    p.Stroke();
                    DrawPolyline(p, Pt(0.14f, 0.55f), Pt(0.50f, 0.73f), Pt(0.86f, 0.55f));
                    DrawPolyline(p, Pt(0.14f, 0.72f), Pt(0.50f, 0.90f), Pt(0.86f, 0.72f));
                    break;

                case ZMUIKitIconKind.Migration:
                    DrawLine(p, Pt(0.16f, 0.34f), Pt(0.84f, 0.34f));
                    DrawPolyline(p, Pt(0.64f, 0.18f), Pt(0.84f, 0.34f), Pt(0.64f, 0.50f));
                    DrawLine(p, Pt(0.84f, 0.68f), Pt(0.16f, 0.68f));
                    DrawPolyline(p, Pt(0.36f, 0.52f), Pt(0.16f, 0.68f), Pt(0.36f, 0.84f));
                    break;

                case ZMUIKitIconKind.Components:
                    DrawRect(p, Pt(0.14f, 0.14f), w * 0.28f, h * 0.28f);
                    DrawRect(p, Pt(0.58f, 0.14f), w * 0.28f, h * 0.28f);
                    DrawRect(p, Pt(0.14f, 0.58f), w * 0.28f, h * 0.28f);
                    DrawRect(p, Pt(0.58f, 0.58f), w * 0.28f, h * 0.28f);
                    break;

                case ZMUIKitIconKind.ShieldCheck:
                    p.BeginPath();
                    p.Arc(Pt(0.50f, 0.50f), w * 0.40f, 0f, 360f);
                    p.Stroke();
                    DrawPolyline(p, Pt(0.32f, 0.52f), Pt(0.45f, 0.65f), Pt(0.70f, 0.37f));
                    break;

                case ZMUIKitIconKind.Alert:
                    DrawLine(p, Pt(0.50f, 0.22f), Pt(0.50f, 0.58f));
                    DrawDot(p, Pt(0.50f, 0.76f), w * 0.075f);
                    break;

                case ZMUIKitIconKind.Check:
                    DrawPolyline(p, Pt(0.18f, 0.54f), Pt(0.42f, 0.76f), Pt(0.84f, 0.26f));
                    break;

                case ZMUIKitIconKind.External:
                    DrawPolyline(p, Pt(0.55f, 0.20f), Pt(0.82f, 0.20f), Pt(0.82f, 0.47f));
                    DrawLine(p, Pt(0.38f, 0.62f), Pt(0.82f, 0.20f));
                    DrawPolyline(p, Pt(0.46f, 0.26f), Pt(0.20f, 0.26f), Pt(0.20f, 0.80f), Pt(0.74f, 0.80f), Pt(0.74f, 0.54f));
                    break;

                case ZMUIKitIconKind.Refresh:
                    p.BeginPath();
                    p.Arc(Pt(0.50f, 0.50f), w * 0.35f, 35f, 315f);
                    p.Stroke();
                    DrawPolyline(p, Pt(0.64f, 0.16f), Pt(0.84f, 0.22f), Pt(0.77f, 0.42f));
                    break;

                case ZMUIKitIconKind.Folder:
                    DrawPolyline(p,
                        Pt(0.10f, 0.28f),
                        Pt(0.38f, 0.28f),
                        Pt(0.47f, 0.18f),
                        Pt(0.74f, 0.18f),
                        Pt(0.83f, 0.28f),
                        Pt(0.90f, 0.28f),
                        Pt(0.86f, 0.82f),
                        Pt(0.14f, 0.82f),
                        Pt(0.10f, 0.28f));
                    break;

                case ZMUIKitIconKind.SlashOff:
                    p.BeginPath();
                    p.Arc(Pt(0.50f, 0.50f), w * 0.36f, 0f, 360f);
                    p.Stroke();
                    DrawLine(p, Pt(0.24f, 0.24f), Pt(0.76f, 0.76f));
                    break;

                case ZMUIKitIconKind.Sparkle:
                    DrawLine(p, Pt(0.50f, 0.10f), Pt(0.50f, 0.90f));
                    DrawLine(p, Pt(0.10f, 0.50f), Pt(0.90f, 0.50f));
                    DrawLine(p, Pt(0.25f, 0.25f), Pt(0.75f, 0.75f));
                    DrawLine(p, Pt(0.75f, 0.25f), Pt(0.25f, 0.75f));
                    break;

                case ZMUIKitIconKind.InfoCircle:
                    p.BeginPath();
                    p.Arc(Pt(0.50f, 0.50f), w * 0.40f, 0f, 360f);
                    p.Stroke();
                    DrawDot(p, Pt(0.50f, 0.33f), w * 0.06f);
                    DrawLine(p, Pt(0.50f, 0.47f), Pt(0.50f, 0.70f));
                    break;

                case ZMUIKitIconKind.Sliders:
                    DrawLine(p, Pt(0.14f, 0.28f), Pt(0.86f, 0.28f));
                    DrawDot(p, Pt(0.36f, 0.28f), w * 0.09f);
                    DrawLine(p, Pt(0.14f, 0.52f), Pt(0.86f, 0.52f));
                    DrawDot(p, Pt(0.68f, 0.52f), w * 0.09f);
                    DrawLine(p, Pt(0.14f, 0.76f), Pt(0.86f, 0.76f));
                    DrawDot(p, Pt(0.44f, 0.76f), w * 0.09f);
                    break;

                case ZMUIKitIconKind.Font:
                    DrawPolyline(p, Pt(0.20f, 0.82f), Pt(0.50f, 0.18f), Pt(0.80f, 0.82f));
                    DrawLine(p, Pt(0.31f, 0.60f), Pt(0.69f, 0.60f));
                    break;

                case ZMUIKitIconKind.Palette:
                    p.BeginPath();
                    p.Arc(Pt(0.50f, 0.50f), w * 0.40f, 0f, 360f);
                    p.Stroke();
                    DrawDot(p, Pt(0.34f, 0.40f), w * 0.08f);
                    DrawDot(p, Pt(0.54f, 0.30f), w * 0.08f);
                    DrawDot(p, Pt(0.68f, 0.49f), w * 0.08f);
                    break;

                case ZMUIKitIconKind.Emoji:
                    p.BeginPath();
                    p.Arc(Pt(0.50f, 0.50f), w * 0.40f, 0f, 360f);
                    p.Stroke();
                    DrawDot(p, Pt(0.36f, 0.40f), w * 0.06f);
                    DrawDot(p, Pt(0.64f, 0.40f), w * 0.06f);
                    p.BeginPath();
                    p.Arc(Pt(0.50f, 0.54f), w * 0.18f, 15f, 165f);
                    p.Stroke();
                    break;

                case ZMUIKitIconKind.Close:
                    DrawLine(p, Pt(0.24f, 0.24f), Pt(0.76f, 0.76f));
                    DrawLine(p, Pt(0.76f, 0.24f), Pt(0.24f, 0.76f));
                    break;
            }
        }

        private static void DrawRect(Painter2D p, Vector2 topLeft, float w, float h)
        {
            p.BeginPath();
            p.MoveTo(topLeft);
            p.LineTo(new Vector2(topLeft.x + w, topLeft.y));
            p.LineTo(new Vector2(topLeft.x + w, topLeft.y + h));
            p.LineTo(new Vector2(topLeft.x, topLeft.y + h));
            p.ClosePath();
            p.Stroke();
        }

        private static void DrawLine(Painter2D p, Vector2 a, Vector2 b)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        private static void DrawDot(Painter2D p, Vector2 center, float radius)
        {
            p.BeginPath();
            p.Arc(center, radius, 0f, 360f);
            p.Fill();
        }

        private static void DrawPolyline(Painter2D p, params Vector2[] pts)
        {
            if (pts == null || pts.Length < 2) return;
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++)
            {
                p.LineTo(pts[i]);
            }
            p.Stroke();
        }
#endif
    }
}
