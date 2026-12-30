using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;

namespace ZM.UIKit.Diagnostics
{
    public enum ZMRaycastStatus : byte
    {
        Disabled = 0,
        ValidInteractive = 1,
        RedundantWarning = 2
    }

    public readonly struct ZMRaycastAuditEntry
    {
        public readonly Graphic Graphic;
        public readonly ZMRaycastStatus Status;

        public ZMRaycastAuditEntry(Graphic graphic, ZMRaycastStatus status)
        {
            Graphic = graphic;
            Status = status;
        }
    }

    /// <summary>
    /// Static RaycastTarget auditor separating valid interactive controls (green) from
    /// redundant non-interactive graphics that waste EventSystem raycast CPU (red).
    /// Zero UnityEditor references; safe in both EditMode and PlayMode.
    /// </summary>
    public static class ZMUIRaycastAnalyzer
    {
        private static readonly List<Component> s_ComponentScratch = new List<Component>(16);

        /// <summary>
        /// Classifies whether a <see cref="Graphic"/> genuinely needs <c>raycastTarget = true</c>.
        /// </summary>
        public static ZMRaycastStatus ClassifyGraphic(Graphic graphic)
        {
            if (graphic == null || !graphic.raycastTarget || graphic is ZMRaycastHitboxOverlay)
            {
                return ZMRaycastStatus.Disabled;
            }

            if (HasInteractiveHandler(graphic))
            {
                return ZMRaycastStatus.ValidInteractive;
            }

            return ZMRaycastStatus.RedundantWarning;
        }

        /// <summary>
        /// Scans all active <see cref="Graphic"/> instances under <paramref name="root"/> (or all active canvases if null).
        /// </summary>
        public static void ScanGraphics(List<ZMRaycastAuditEntry> results, Transform root = null)
        {
            results.Clear();
            Graphic[] graphics = root != null
                ? root.GetComponentsInChildren<Graphic>(includeInactive: false)
                : ZMUnityCompat.FindAllObjects<Graphic>();

            for (int i = 0; i < graphics.Length; i++)
            {
                Graphic g = graphics[i];
                if (g == null || !g.isActiveAndEnabled || g is ZMRaycastHitboxOverlay) continue;
                ZMRaycastStatus status = ClassifyGraphic(g);
                if (status != ZMRaycastStatus.Disabled)
                {
                    results.Add(new ZMRaycastAuditEntry(g, status));
                }
            }
        }

        private static bool HasInteractiveHandler(Graphic graphic)
        {
            // 1. Dedicated raycast hit targets or custom raycast filters on the graphic itself (e.g. ZMEmptyRaycast, ZMGuideMask)
            if (graphic is ZMEmptyRaycast)
            {
                return true;
            }

            if (graphic is ICanvasRaycastFilter && !(graphic is Image) && !(graphic is RawImage))
            {
                return true;
            }

            // 2. Check own GameObject for active Selectable, EventSystem handlers, or custom ICanvasRaycastFilter
            if (GameObjectHasInteractiveComponent(graphic.gameObject, graphic))
            {
                return true;
            }

            // 3. Check parent chain for active Selectable targeting this graphic, ScrollRect viewport,
            //    or parent pointer/drag/filter handler delegating hits from child graphics
            Transform parent = graphic.transform.parent;
            while (parent != null)
            {
                s_ComponentScratch.Clear();
                parent.GetComponents(s_ComponentScratch);

                bool parentHasOwnSelectableTarget = false;
                for (int i = 0; i < s_ComponentScratch.Count; i++)
                {
                    Component c = s_ComponentScratch[i];
                    if (c == null) continue;
                    if (c is Behaviour beh && !beh.isActiveAndEnabled) continue;

                    if (c is Selectable sel)
                    {
                        if (ReferenceEquals(sel.targetGraphic, graphic))
                        {
                            s_ComponentScratch.Clear();
                            return true;
                        }
                        if (sel is Toggle toggle && ReferenceEquals(toggle.graphic, graphic))
                        {
                            s_ComponentScratch.Clear();
                            return true;
                        }
                        if (sel.targetGraphic != null)
                        {
                            parentHasOwnSelectableTarget = true;
                        }
                    }
                    else if (c is ScrollRect sr)
                    {
                        if (sr.viewport != null && ReferenceEquals(sr.viewport.gameObject, graphic.gameObject))
                        {
                            s_ComponentScratch.Clear();
                            return true;
                        }
                    }
                }

                if (!parentHasOwnSelectableTarget)
                {
                    for (int i = 0; i < s_ComponentScratch.Count; i++)
                    {
                        Component c = s_ComponentScratch[i];
                        if (c == null) continue;
                        if (c is Behaviour beh && !beh.isActiveAndEnabled) continue;

                        if (c is IPointerClickHandler
                            || c is IPointerDownHandler
                            || c is IDragHandler
                            || (c is ICanvasRaycastFilter && !(c is Image) && !(c is RawImage) && !(c is RectMask2D) && !(c is Mask)))
                        {
                            s_ComponentScratch.Clear();
                            return true;
                        }
                    }
                }

                s_ComponentScratch.Clear();
                if (parentHasOwnSelectableTarget)
                {
                    // Stop ascending past a Selectable that already owns its own targetGraphic
                    // so decorative child labels/icons under a Button are still flagged as redundant.
                    break;
                }

                parent = parent.parent;
            }

            return false;
        }

        private static bool GameObjectHasInteractiveComponent(GameObject go, Graphic selfGraphic)
        {
            s_ComponentScratch.Clear();
            go.GetComponents(s_ComponentScratch);
            for (int i = 0; i < s_ComponentScratch.Count; i++)
            {
                Component c = s_ComponentScratch[i];
                if (c == null || ReferenceEquals(c, selfGraphic)) continue;
                if (c is Behaviour beh && !beh.isActiveAndEnabled) continue;

                if (c is Selectable
                    || c is IEventSystemHandler
                    || (c is ICanvasRaycastFilter && !(c is Image) && !(c is RawImage) && !(c is RectMask2D) && !(c is Mask)))
                {
                    s_ComponentScratch.Clear();
                    return true;
                }
            }
            s_ComponentScratch.Clear();
            return false;
        }
    }

    /// <summary>
    /// Optional runtime Gizmo visualizer rendering green (valid) and red (redundant) RaycastTarget boxes
    /// in SceneView and GameView (when Gizmos toggle is on). Zero Update().
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMUIRaycastVisualizer.png")]
#endif
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class ZMUIRaycastVisualizer : MonoBehaviour
    {
        private static readonly Vector3[] s_Corners = new Vector3[4];
        private static readonly List<ZMRaycastAuditEntry> s_Entries = new List<ZMRaycastAuditEntry>(128);

        public static bool OverlayEnabled
        {
            get => ZMUIKitSettings.ShowRaycastHitboxes;
            set => ZMUIKitSettings.ShowRaycastHitboxes = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Entries.Clear();
        }

        private void OnDrawGizmos()
        {
            if (!OverlayEnabled) return;

            ZMUIRaycastAnalyzer.ScanGraphics(s_Entries, transform);
            Color prev = Gizmos.color;

            for (int i = 0; i < s_Entries.Count; i++)
            {
                ZMRaycastAuditEntry entry = s_Entries[i];
                if (entry.Graphic == null) continue;

                entry.Graphic.rectTransform.GetWorldCorners(s_Corners);
                Gizmos.color = entry.Status == ZMRaycastStatus.ValidInteractive
                    ? new Color(0.15f, 0.92f, 0.35f, 0.9f)
                    : new Color(1.0f, 0.2f, 0.2f, 0.95f);

                Gizmos.DrawLine(s_Corners[0], s_Corners[1]);
                Gizmos.DrawLine(s_Corners[1], s_Corners[2]);
                Gizmos.DrawLine(s_Corners[2], s_Corners[3]);
                Gizmos.DrawLine(s_Corners[3], s_Corners[0]);
            }

            Gizmos.color = prev;
        }
    }
}
