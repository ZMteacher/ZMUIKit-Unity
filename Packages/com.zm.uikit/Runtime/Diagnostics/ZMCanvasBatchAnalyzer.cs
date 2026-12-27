using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ZM.UIKit.Diagnostics
{
    [Flags]
    public enum ZMBatchBreakReason : byte
    {
        None = 0,
        MaterialMismatch = 1 << 0,
        TextureMismatch = 1 << 1,
        MaskStencilBoundary = 1 << 2,
        NonZeroLocalZ = 1 << 3
    }

    public sealed class ZMBatchBreakRecord
    {
        public Graphic PreviousGraphic;
        public Graphic CurrentGraphic;
        public ZMBatchBreakReason Reasons;
        public int BatchIndex;
    }

    public sealed class ZMOverdrawHotspot
    {
        public Graphic Graphic;
        public int OverlapCount;
        public Rect CanvasBounds;
    }

    public sealed class ZMCanvasAnalysisReport
    {
        public Canvas Canvas;
        public int TotalVisibleGraphics;
        public int EstimatedBatchCount;
        public readonly List<ZMBatchBreakRecord> BatchBreaks = new List<ZMBatchBreakRecord>(32);
        public readonly List<ZMOverdrawHotspot> OverdrawHotspots = new List<ZMOverdrawHotspot>(64);
    }

    /// <summary>
    /// Static Canvas UGUI Depth-sorted batching and AABB Overdraw analyzer.
    /// Simulates Unity UGUI's real Canvas Depth + (Material, Texture, Mask) grouping rules so non-overlapping
    /// same-material graphics merge into a single batch (matching real GPU DrawCalls closely), while pinpointing
    /// exact batch-break causes (Material mismatch, Texture/Atlas switch, Mask/Stencil boundary, non-zero Local Z)
    /// plus bounding-box overlap hotspots. Zero UnityEditor references.
    /// </summary>
    public static class ZMCanvasBatchAnalyzer
    {
        private struct BatchNode
        {
            public Graphic Graphic;
            public Rect CanvasBounds;
            public Material Material;
            public Texture Texture;
            public int MaterialId;
            public int TextureId;
            public int MaskHash;
            public bool HasNonZeroZ;
            public int HierarchyIndex;
            public int Depth;
        }

        private static readonly Vector3[] s_Corners = new Vector3[4];

        public static ZMCanvasAnalysisReport AnalyzeCanvas(Canvas canvas)
        {
            var report = new ZMCanvasAnalysisReport { Canvas = canvas };
            if (canvas == null) return report;

            var visibleGraphics = new List<Graphic>(64);
            CollectVisibleGraphicsInDrawOrder(canvas.transform, canvas, visibleGraphics);

            int count = visibleGraphics.Count;
            report.TotalVisibleGraphics = count;
            if (count == 0)
            {
                report.EstimatedBatchCount = 0;
                return report;
            }

            // 1. Precompute Canvas-space AABB bounds, material/texture keys, mask scopes, and UGUI Depth
            Matrix4x4 worldToCanvas = canvas.transform.worldToLocalMatrix;
            var nodes = new BatchNode[count];

            for (int i = 0; i < count; i++)
            {
                Graphic g = visibleGraphics[i];
                Material mat = g.materialForRendering;
                Texture tex = g.mainTexture;
                Rect bounds = ComputeCanvasBounds(g.rectTransform, worldToCanvas);
                int maskHash = ComputeMaskScopeHash(g.transform, canvas.transform);
                bool nonZeroZ = Mathf.Abs(g.rectTransform.localPosition.z) > 0.001f;

                int depth = 0;
                bool hasArea = bounds.width > 0.01f && bounds.height > 0.01f;
                if (hasArea)
                {
                    for (int j = 0; j < i; j++)
                    {
                        Rect prevBounds = nodes[j].CanvasBounds;
                        if (prevBounds.width <= 0.01f || prevBounds.height <= 0.01f) continue;
                        if (!bounds.Overlaps(prevBounds)) continue;

                        bool canShareBatch = !nonZeroZ
                            && !nodes[j].HasNonZeroZ
                            && nodes[j].Material == mat
                            && nodes[j].Texture == tex
                            && nodes[j].MaskHash == maskHash;

                        int candidateDepth = canShareBatch ? nodes[j].Depth : nodes[j].Depth + 1;
                        if (candidateDepth > depth)
                        {
                            depth = candidateDepth;
                        }
                    }
                }

                nodes[i] = new BatchNode
                {
                    Graphic = g,
                    CanvasBounds = bounds,
                    Material = mat,
                    Texture = tex,
                    MaterialId = mat != null ? mat.GetInstanceID() : 0,
                    TextureId = tex != null ? tex.GetInstanceID() : 0,
                    MaskHash = maskHash,
                    HasNonZeroZ = nonZeroZ,
                    HierarchyIndex = i,
                    Depth = depth
                };
            }

            // 2. Canvas-space AABB Overdraw overlap hotspot computation (using original visible list)
            for (int i = 0; i < count; i++)
            {
                Rect rA = nodes[i].CanvasBounds;
                if (rA.width <= 0.01f || rA.height <= 0.01f) continue;

                int overlaps = 0;
                for (int j = 0; j < count; j++)
                {
                    if (i == j) continue;
                    Rect rB = nodes[j].CanvasBounds;
                    if (rB.width <= 0.01f || rB.height <= 0.01f) continue;
                    if (rA.Overlaps(rB))
                    {
                        overlaps++;
                    }
                }

                report.OverdrawHotspots.Add(new ZMOverdrawHotspot
                {
                    Graphic = nodes[i].Graphic,
                    OverlapCount = overlaps,
                    CanvasBounds = rA
                });
            }

            report.OverdrawHotspots.Sort((a, b) => b.OverlapCount.CompareTo(a.OverlapCount));

            // 3. Sort by UGUI Canvas batch key: (Depth, MaterialId, TextureId, MaskHash, HierarchyIndex)
            Array.Sort(nodes, CompareBatchNodes);

            // 4. Count merged batches and record exact batch-break transitions
            int batchIndex = 1;
            BatchNode prev = nodes[0];

            if (prev.HasNonZeroZ)
            {
                report.BatchBreaks.Add(new ZMBatchBreakRecord
                {
                    PreviousGraphic = null,
                    CurrentGraphic = prev.Graphic,
                    Reasons = ZMBatchBreakReason.NonZeroLocalZ,
                    BatchIndex = batchIndex
                });
            }

            for (int i = 1; i < count; i++)
            {
                BatchNode curr = nodes[i];
                ZMBatchBreakReason reasons = EvaluateBreakReasons(in prev, in curr);

                if (reasons != ZMBatchBreakReason.None)
                {
                    batchIndex++;
                    report.BatchBreaks.Add(new ZMBatchBreakRecord
                    {
                        PreviousGraphic = prev.Graphic,
                        CurrentGraphic = curr.Graphic,
                        Reasons = reasons,
                        BatchIndex = batchIndex
                    });
                }

                prev = curr;
            }

            report.EstimatedBatchCount = batchIndex;
            return report;
        }

        private static int CompareBatchNodes(BatchNode a, BatchNode b)
        {
            int cmp = a.Depth.CompareTo(b.Depth);
            if (cmp != 0) return cmp;
            cmp = a.MaterialId.CompareTo(b.MaterialId);
            if (cmp != 0) return cmp;
            cmp = a.TextureId.CompareTo(b.TextureId);
            if (cmp != 0) return cmp;
            cmp = a.MaskHash.CompareTo(b.MaskHash);
            if (cmp != 0) return cmp;
            return a.HierarchyIndex.CompareTo(b.HierarchyIndex);
        }

        private static ZMBatchBreakReason EvaluateBreakReasons(in BatchNode prev, in BatchNode curr)
        {
            ZMBatchBreakReason reasons = ZMBatchBreakReason.None;

            if (prev.Material != curr.Material)
            {
                reasons |= ZMBatchBreakReason.MaterialMismatch;
            }

            if (prev.Texture != curr.Texture)
            {
                reasons |= ZMBatchBreakReason.TextureMismatch;
            }

            if (prev.MaskHash != curr.MaskHash)
            {
                reasons |= ZMBatchBreakReason.MaskStencilBoundary;
            }

            if (curr.HasNonZeroZ)
            {
                reasons |= ZMBatchBreakReason.NonZeroLocalZ;
            }

            return reasons;
        }

        private static void CollectVisibleGraphicsInDrawOrder(Transform current, Canvas rootCanvas, List<Graphic> output)
        {
            if (current == null || !current.gameObject.activeSelf) return;

            // Stop recursing into nested sub-canvases (each sub-canvas forms its own batching root)
            if (current != rootCanvas.transform && current.TryGetComponent(out Canvas subCanvas) && subCanvas.enabled)
            {
                return;
            }

            if (current.TryGetComponent(out Graphic g) && IsVisibleGraphic(g))
            {
                output.Add(g);
            }

            int childCount = current.childCount;
            for (int i = 0; i < childCount; i++)
            {
                CollectVisibleGraphicsInDrawOrder(current.GetChild(i), rootCanvas, output);
            }
        }

        private static bool IsVisibleGraphic(Graphic g)
        {
            if (g == null || !g.isActiveAndEnabled) return false;
            if (g.canvasRenderer != null && g.canvasRenderer.cull) return false;
            if (g.color.a <= 0.001f) return false;
            // ZMEmptyRaycast emits 0 vertices and contributes 0 batches/overdraw
            if (g is Components.ZMEmptyRaycast) return false;
            return true;
        }

        private static int ComputeMaskScopeHash(Transform node, Transform stopAt)
        {
            int hash = 17;
            Transform t = node;
            while (t != null)
            {
                if (t.TryGetComponent(out Mask mask) && mask.enabled)
                {
                    hash = hash * 31 + mask.GetInstanceID();
                }
                if (t.TryGetComponent(out RectMask2D rectMask) && rectMask.enabled)
                {
                    hash = hash * 31 + rectMask.GetInstanceID();
                }
                if (t == stopAt) break;
                t = t.parent;
            }
            return hash;
        }

        private static Rect ComputeCanvasBounds(RectTransform rt, Matrix4x4 worldToCanvas)
        {
            rt.GetWorldCorners(s_Corners);
            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float maxX = float.MinValue;
            float maxY = float.MinValue;

            for (int i = 0; i < 4; i++)
            {
                Vector3 local = worldToCanvas.MultiplyPoint3x4(s_Corners[i]);
                if (local.x < minX) minX = local.x;
                if (local.y < minY) minY = local.y;
                if (local.x > maxX) maxX = local.x;
                if (local.y > maxY) maxY = local.y;
            }

            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }
    }
}
