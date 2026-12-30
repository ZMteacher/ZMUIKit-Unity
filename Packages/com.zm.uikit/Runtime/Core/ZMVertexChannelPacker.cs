using System.Collections.Generic;
using UnityEngine;

namespace ZM.UIKit.Core
{
    /// <summary>
    /// Vertex channel protocol &amp; packing utilities for single-pass SDF UI rendering.
    ///
    /// Layout for ZMUI_SDF.shader:
    /// - uv0.xy: Sprite/Texture Atlas UV
    /// - uv0.zw: Local normalized UV (0..1 across widget Rect)
    /// - uv1.xy: Rect pixel dimensions (width, height)
    /// - uv1.z : Outline width in pixels
    /// - uv1.w : Edge AA softness multiplier
    /// - uv2   : Corner radii (TL, TR, BR, BL) in pixels
    /// - uv3.x : Grayscale weight (0..1)
    /// - uv3.y : Shape mode (0 = None, 1 = RoundedRect, 2 = Circle)
    /// - uv3.z : Packed Outline R/G (R * 256 + G)
    /// - uv3.w : Packed Outline B/A (B * 256 + A)
    /// </summary>
    public static class ZMVertexChannelPacker
    {
        public const AdditionalCanvasShaderChannels RequiredSdfCanvasChannels =
            AdditionalCanvasShaderChannels.TexCoord1
            | AdditionalCanvasShaderChannels.TexCoord2
            | AdditionalCanvasShaderChannels.TexCoord3;

        private static readonly List<Canvas> s_AncestorCanvasScratch = new List<Canvas>(8);
        private static bool s_AncestorCanvasScratchInUse;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_AncestorCanvasScratch.Clear();
            s_AncestorCanvasScratchInUse = false;
        }

        /// <summary>
        /// Ensures the specified <see cref="Canvas"/> (including nested sub-Canvases, which do not inherit
        /// <see cref="Canvas.additionalShaderChannels"/> from their parent Canvas) enables the
        /// <see cref="AdditionalCanvasShaderChannels"/> required by ZMUI_SDF.
        /// </summary>
        public static bool EnsureCanvasChannels(Canvas canvas)
        {
            if (canvas == null) return false;
            bool changed = false;

            AdditionalCanvasShaderChannels ownCurrent = canvas.additionalShaderChannels;
            if ((ownCurrent & RequiredSdfCanvasChannels) != RequiredSdfCanvasChannels)
            {
                canvas.additionalShaderChannels = ownCurrent | RequiredSdfCanvasChannels;
                changed = true;
            }

            if (!canvas.overrideSorting)
            {
                Canvas rootCanvas = canvas.rootCanvas;
                if (rootCanvas != null && !ReferenceEquals(rootCanvas, canvas))
                {
                    AdditionalCanvasShaderChannels rootCurrent = rootCanvas.additionalShaderChannels;
                    if ((rootCurrent & RequiredSdfCanvasChannels) != RequiredSdfCanvasChannels)
                    {
                        rootCanvas.additionalShaderChannels = rootCurrent | RequiredSdfCanvasChannels;
                        changed = true;
                    }
                }
            }

            return changed;
        }

        /// <summary>
        /// Ensures every ancestor <see cref="Canvas"/> in the hierarchy of <paramref name="component"/>
        /// (including Prefab Stage temporary preview root Canvases and window root Canvases) enables
        /// <see cref="RequiredSdfCanvasChannels"/> with zero GC allocation.
        /// </summary>
        public static bool EnsureAllAncestorCanvasChannels(Component component)
        {
            if (component == null) return false;

            bool acquired = !s_AncestorCanvasScratchInUse;
            List<Canvas> list = acquired ? s_AncestorCanvasScratch : new List<Canvas>(4);
            if (acquired) s_AncestorCanvasScratchInUse = true;

            try
            {
                list.Clear();
                component.GetComponentsInParent(includeInactive: true, list);
                bool changed = false;
                for (int i = 0; i < list.Count; i++)
                {
                    if (EnsureCanvasChannels(list[i]))
                    {
                        changed = true;
                    }
                }
                return changed;
            }
            finally
            {
                list.Clear();
                if (acquired) s_AncestorCanvasScratchInUse = false;
            }
        }

        /// <summary>
        /// Resolves the exact event/projection <see cref="Camera"/> for a UI component under either
        /// <see cref="RenderMode.ScreenSpaceOverlay"/> (<c>null</c>) or <see cref="RenderMode.ScreenSpaceCamera"/> /
        /// <see cref="RenderMode.WorldSpace"/> (<c>rootCanvas.worldCamera</c>).
        /// </summary>
        public static Camera ResolveCanvasCamera(Component component, Camera fallbackEventCamera = null)
        {
            Canvas canvas = component != null ? component.GetComponentInParent<Canvas>() : null;
            Canvas rootCanvas = canvas != null ? (canvas.rootCanvas != null ? canvas.rootCanvas : canvas) : null;
            if (rootCanvas == null)
            {
                return fallbackEventCamera;
            }

            if (rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                return null;
            }

            return rootCanvas.worldCamera != null ? rootCanvas.worldCamera : fallbackEventCamera;
        }

        /// <summary>
        /// Configures a child Sub-Canvas to inherit its host <see cref="Canvas"/> sorting layer,
        /// elevate its sortingOrder safely above the host (<c>Mathf.Max(minSortingOrder, hostCanvas.sortingOrder + 50)</c>),
        /// and enable <see cref="RequiredSdfCanvasChannels"/>.
        /// </summary>
        public static void SyncSubCanvasWithHost(Canvas subCanvas, Canvas hostCanvas, int minSortingOrder)
        {
            if (subCanvas == null) return;

            subCanvas.overrideSorting = true;
            if (hostCanvas != null)
            {
                subCanvas.sortingLayerID = hostCanvas.sortingLayerID;
                subCanvas.sortingOrder = Mathf.Max(minSortingOrder, hostCanvas.sortingOrder + 50);
            }
            else if (subCanvas.sortingOrder < minSortingOrder)
            {
                subCanvas.sortingOrder = minSortingOrder;
            }

            EnsureCanvasChannels(subCanvas);
        }

        /// <summary>
        /// Finds the preferred active root <see cref="Canvas"/> in the scene, prioritizing active
        /// <see cref="RenderMode.ScreenSpaceCamera"/> canvases with a valid <see cref="Canvas.worldCamera"/> (e.g. ZMUI UICamera).
        /// </summary>
        public static Canvas FindPreferredActiveRootCanvas(Canvas preferredHint = null)
        {
            if (preferredHint != null)
            {
                Canvas hintRoot = preferredHint.rootCanvas != null ? preferredHint.rootCanvas : preferredHint;
                if (hintRoot != null && hintRoot.isActiveAndEnabled)
                {
                    return hintRoot;
                }
            }

            Canvas[] canvases = ZMUnityCompat.FindAllObjects<Canvas>();
            Canvas bestCameraRoot = null;
            int bestCameraOrder = int.MinValue;
            Canvas bestAnyRoot = null;
            int bestAnyOrder = int.MinValue;

            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas c = canvases[i];
                if (c == null || !c.isActiveAndEnabled) continue;
                Canvas root = c.rootCanvas != null ? c.rootCanvas : c;
                if (root == null || !root.isActiveAndEnabled) continue;

                if (root.renderMode == RenderMode.ScreenSpaceCamera && root.worldCamera != null)
                {
                    if (bestCameraRoot == null || root.sortingOrder >= bestCameraOrder)
                    {
                        bestCameraRoot = root;
                        bestCameraOrder = root.sortingOrder;
                    }
                }

                if (bestAnyRoot == null || root.sortingOrder >= bestAnyOrder)
                {
                    bestAnyRoot = root;
                    bestAnyOrder = root.sortingOrder;
                }
            }

            return bestCameraRoot != null ? bestCameraRoot : bestAnyRoot;
        }

        /// <summary>
        /// Synchronizes a standalone root <see cref="Canvas"/> (e.g. global <c>ZMToast</c> / <c>ZMTooltip</c>)
        /// with an active <see cref="RenderMode.ScreenSpaceCamera"/> UICamera canvas so render mode, camera,
        /// plane distance, sorting layer, sorting order, and SDF shader channels remain aligned.
        /// </summary>
        public static void SyncStandaloneCanvasWithReference(Canvas standaloneCanvas, Canvas referenceCanvas, int minSortingOrder)
        {
            if (standaloneCanvas == null) return;

            Canvas refRoot = referenceCanvas != null
                ? (referenceCanvas.rootCanvas != null ? referenceCanvas.rootCanvas : referenceCanvas)
                : FindPreferredActiveRootCanvas();

            if (refRoot != null && !ReferenceEquals(refRoot, standaloneCanvas))
            {
                standaloneCanvas.renderMode = refRoot.renderMode;
                if (refRoot.renderMode != RenderMode.ScreenSpaceOverlay)
                {
                    standaloneCanvas.worldCamera = refRoot.worldCamera;
                    standaloneCanvas.planeDistance = refRoot.planeDistance;
                }
                standaloneCanvas.sortingLayerID = refRoot.sortingLayerID;
                standaloneCanvas.sortingOrder = Mathf.Max(minSortingOrder, refRoot.sortingOrder + 50);
            }
            else if (standaloneCanvas.sortingOrder < minSortingOrder)
            {
                standaloneCanvas.sortingOrder = minSortingOrder;
            }

            EnsureCanvasChannels(standaloneCanvas);
        }

        /// <summary>
        /// Losslessly packs two 8-bit color channels into a single IEEE-754 FP32 value (0..65535 integer range).
        /// </summary>
        public static float PackByte2(byte high, byte low)
        {
            return high * 256.0f + low;
        }

        /// <summary>
        /// Unpacks two 8-bit channels previously encoded with <see cref="PackByte2"/>.
        /// </summary>
        public static void UnpackByte2(float packed, out byte high, out byte low)
        {
            int hi = Mathf.FloorToInt(packed * (1.0f / 256.0f));
            int lo = Mathf.RoundToInt(packed - hi * 256.0f);
            high = (byte)Mathf.Clamp(hi, 0, 255);
            low = (byte)Mathf.Clamp(lo, 0, 255);
        }

        /// <summary>
        /// Writes all SDF parameters into a rented vertex list in-place (0-GC).
        /// </summary>
        public static void WriteSdfChannels(
            List<UIVertex> vertices,
            in Rect rect,
            Vector4 cornerRadii,
            float outlineWidth,
            Color32 outlineColor,
            float softness,
            float grayscaleWeight,
            byte shapeMode)
        {
            int count = vertices.Count;
            if (count == 0) return;

            float width = Mathf.Max(rect.width, 0.0001f);
            float height = Mathf.Max(rect.height, 0.0001f);
            float invW = 1.0f / width;
            float invH = 1.0f / height;
            float xMin = rect.xMin;
            float yMin = rect.yMin;

            Vector4 uv1 = new Vector4(width, height, Mathf.Max(0f, outlineWidth), Mathf.Max(0.5f, softness));
            Vector4 uv2 = new Vector4(
                Mathf.Max(0f, cornerRadii.x),
                Mathf.Max(0f, cornerRadii.y),
                Mathf.Max(0f, cornerRadii.z),
                Mathf.Max(0f, cornerRadii.w));
            Vector4 uv3 = new Vector4(
                Mathf.Clamp01(grayscaleWeight),
                shapeMode,
                PackByte2(outlineColor.r, outlineColor.g),
                PackByte2(outlineColor.b, outlineColor.a));

            for (int i = 0; i < count; i++)
            {
                UIVertex v = vertices[i];
                float localU = (v.position.x - xMin) * invW;
                float localV = (v.position.y - yMin) * invH;
                v.uv0 = new Vector4(v.uv0.x, v.uv0.y, localU, localV);
                v.uv1 = uv1;
                v.uv2 = uv2;
                v.uv3 = uv3;
                vertices[i] = v;
            }
        }
    }
}
