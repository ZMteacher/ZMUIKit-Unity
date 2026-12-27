using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;

namespace ZM.UIKit.Tests.Runtime
{
    /// <summary>
    /// PlayMode tests for the upgraded ZMLoopScrollView:
    /// 1) Multi-template heterogeneous bucketed pool (3 templates + variable heights) high-speed scrolling;
    /// 2) Zero-flicker AppendItems (0 OnDisable/OnEnable & 0 rebind on existing visible rows + near-end auto-scroll);
    /// 3) Single-item RefreshItem and dynamic UpdateItemSize prefix-sum recalculation;
    /// 4) FixedCrossAxisItemSize multi-column Grid layout positioning.
    /// </summary>
    public sealed class ZMLoopScrollViewUpgradeRuntimeTests
    {
        private sealed class TemplateTag : MonoBehaviour
        {
            public int TemplateId;
            public int EnableCount;
            public int DisableCount;

            public static int GlobalEnables;
            public static int GlobalDisables;

            private void OnEnable()
            {
                EnableCount++;
                GlobalEnables++;
            }

            private void OnDisable()
            {
                DisableCount++;
                GlobalDisables++;
            }
        }

        [SetUp]
        public void SetUp()
        {
            ZMUITickManager.ResetStatics();
            TemplateTag.GlobalEnables = 0;
            TemplateTag.GlobalDisables = 0;
        }

        [TearDown]
        public void TearDown()
        {
            ZMUITickManager.ResetStatics();
        }

        private static (GameObject canvasGo, ZMLoopScrollView scroll, ScrollRect sr, RectTransform contentRt) CreateScrollRig(
            Vector2 viewportSize)
        {
            var canvasGo = new GameObject("LoopScrollUpgradeCanvas", typeof(RectTransform), typeof(Canvas));
            var scrollGo = new GameObject("ZMLoopScrollView", typeof(RectTransform), typeof(ScrollRect));
            scrollGo.transform.SetParent(canvasGo.transform, false);
            scrollGo.GetComponent<RectTransform>().sizeDelta = viewportSize;

            var vpGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            vpGo.transform.SetParent(scrollGo.transform, false);
            RectTransform vpRt = vpGo.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = Vector2.zero;
            vpRt.offsetMax = Vector2.zero;

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(vpGo.transform, false);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);

            ScrollRect sr = scrollGo.GetComponent<ScrollRect>();
            sr.viewport = vpRt;
            sr.content = contentRt;
            sr.vertical = true;
            sr.horizontal = false;

            ZMLoopScrollView scroll = scrollGo.AddComponent<ZMLoopScrollView>();
            return (canvasGo, scroll, sr, contentRt);
        }

        private static RectTransform CreateTaggedTemplate(Transform parent, string name, int tplId, float height)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TemplateTag));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(380f, height);
            go.GetComponent<TemplateTag>().TemplateId = tplId;
            go.SetActive(false);
            return go.GetComponent<RectTransform>();
        }

        [UnityTest]
        public IEnumerator MultiTemplate_3HeterogeneousTemplates_HighSpeedScroll_MatchesBucketsAndReusesCleanly()
        {
            var (canvasGo, scroll, sr, contentRt) = CreateScrollRig(new Vector2(400f, 360f));
            try
            {
                RectTransform tpl0 = CreateTaggedTemplate(contentRt, "Tpl_System", 0, 56f);
                RectTransform tpl1 = CreateTaggedTemplate(contentRt, "Tpl_Chat", 1, 88f);
                RectTransform tpl2 = CreateTaggedTemplate(contentRt, "Tpl_Banner", 2, 72f);

                scroll.SetItemTemplates(tpl0, tpl1, tpl2);
                scroll.Spacing = 8f;
                scroll.ItemTemplateIndexProvider = idx => idx % 3;
                scroll.ItemSizeProvider = idx =>
                {
                    int t = idx % 3;
                    return t == 0 ? 56f : (t == 1 ? 88f : 72f);
                };

                int mismatchCount = 0;
                int maxBound = -1;
                scroll.OnBindItemRect = (idx, rt) =>
                {
                    TemplateTag tag = rt.GetComponent<TemplateTag>();
                    if (tag == null || tag.TemplateId != (idx % 3))
                    {
                        mismatchCount++;
                    }
                    if (idx > maxBound) maxBound = idx;
                };

                yield return null;
                Canvas.ForceUpdateCanvases();

                Assert.AreEqual(3, scroll.TemplateCount);
                scroll.SetItemCount(3000);
                yield return null;

                // Scroll rapidly across 40 frames (3-row stride = 56+8+88+8+72+8 = 240px per step, symmetric buckets!)
                for (int w = 0; w < 3; w++)
                {
                    contentRt.anchoredPosition += new Vector2(0f, 240f);
                    sr.onValueChanged.Invoke(sr.normalizedPosition);
                    yield return null;
                }

                int enablesAfterWarmup = TemplateTag.GlobalEnables;
                int disablesAfterWarmup = TemplateTag.GlobalDisables;

                for (int f = 0; f < 40; f++)
                {
                    contentRt.anchoredPosition += new Vector2(0f, 240f);
                    sr.onValueChanged.Invoke(sr.normalizedPosition);
                    yield return null;
                }

                Assert.AreEqual(0, mismatchCount, "Every bound row must come from its exact matching template bucket.");
                Assert.Greater(maxBound, 100, "High-speed scroll must bind items well past index 100.");
                Assert.Less(scroll.ActiveItemCount + scroll.PooledItemCount, 32,
                    "Total active + pooled nodes across 3 template buckets must stay compact.");
                Assert.AreEqual(disablesAfterWarmup, TemplateTag.GlobalDisables,
                    "Symmetric multi-template scrolling should hand off same-bucket nodes in-place with 0 SetActive(false) churn.");
                Assert.AreEqual(enablesAfterWarmup, TemplateTag.GlobalEnables,
                    "Symmetric multi-template scrolling should avoid redundant OnEnable churn.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [UnityTest]
        public IEnumerator AppendItems_ZeroFlickerOnExistingVisibleNodes_AndAutoScrollsWhenNearEnd()
        {
            var (canvasGo, scroll, _, contentRt) = CreateScrollRig(new Vector2(400f, 320f));
            try
            {
                RectTransform tpl = CreateTaggedTemplate(contentRt, "ChatTpl", 0, 60f);
                scroll.ItemTemplate = tpl;
                scroll.Spacing = 8f;
                scroll.ItemSizeProvider = idx => 60f + (idx % 2) * 16f;

                var bindCounts = new Dictionary<int, int>();
                scroll.OnBindItemRect = (idx, _) =>
                {
                    bindCounts.TryGetValue(idx, out int c);
                    bindCounts[idx] = c + 1;
                };

                yield return null;
                Canvas.ForceUpdateCanvases();

                scroll.SetItemCount(30);
                yield return null;

                Assert.IsTrue(scroll.TryGetActiveItem(0, out RectTransform row0));
                int row0BindBefore = bindCounts[0];
                int enablesBefore = TemplateTag.GlobalEnables;
                int disablesBefore = TemplateTag.GlobalDisables;

                // Append 10 items at tail while viewport is at top: existing visible rows must suffer 0 recycle & 0 rebind
                scroll.AppendItems(10, scrollToBottomIfNearEnd: false);
                yield return null;

                Assert.AreEqual(40, scroll.ItemCount);
                Assert.AreEqual(row0BindBefore, bindCounts[0], "AppendItems must NOT rebind existing visible rows.");
                Assert.AreEqual(enablesBefore, TemplateTag.GlobalEnables, "AppendItems at offscreen tail must cause 0 OnEnable.");
                Assert.AreEqual(disablesBefore, TemplateTag.GlobalDisables, "AppendItems at offscreen tail must cause 0 OnDisable.");

                // Scroll to bottom, then append 3 more with scrollToBottomIfNearEnd = true
                scroll.ScrollToEnd(0f);
                yield return null;

                scroll.AppendItems(3, scrollToBottomIfNearEnd: true, nearEndThreshold: 32f);
                yield return null;

                Assert.AreEqual(43, scroll.ItemCount);
                Assert.IsTrue(scroll.TryGetActiveItem(42, out RectTransform lastRow),
                    "AppendItems(scrollToBottomIfNearEnd: true) must reveal & bind the newly appended last item.");
                Assert.IsNotNull(lastRow);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [UnityTest]
        public IEnumerator RefreshItem_And_UpdateItemSize_RecalculateLocallyWithZeroSetActiveChurn()
        {
            var (canvasGo, scroll, _, contentRt) = CreateScrollRig(new Vector2(400f, 360f));
            try
            {
                RectTransform tpl = CreateTaggedTemplate(contentRt, "FoldTpl", 0, 60f);
                var heights = new List<float>();
                for (int i = 0; i < 40; i++) heights.Add(60f);

                scroll.ItemTemplate = tpl;
                scroll.Spacing = 10f;
                scroll.ItemSizeProvider = idx => heights[idx];

                var boundLog = new List<int>();
                scroll.OnBindItemRect = (idx, _) => boundLog.Add(idx);

                yield return null;
                Canvas.ForceUpdateCanvases();

                scroll.SetItemCount(heights.Count);
                yield return null;

                // 1. RefreshItem: only active target index is rebound; offscreen index is a no-op
                boundLog.Clear();
                scroll.RefreshItem(2);
                scroll.RefreshItem(39);
                Assert.AreEqual(1, boundLog.Count, "RefreshItem must only invoke bind on the active item.");
                Assert.AreEqual(2, boundLog[0]);

                // 2. UpdateItemSize: expand index 1 from 60 -> 140 (+80px)
                Assert.IsTrue(scroll.TryGetActiveItem(1, out RectTransform item1));
                Assert.IsTrue(scroll.TryGetActiveItem(2, out RectTransform item2));
                TemplateTag tag1 = item1.GetComponent<TemplateTag>();
                TemplateTag tag2 = item2.GetComponent<TemplateTag>();
                float item2YBefore = item2.anchoredPosition.y;
                int tag1DisablesBefore = tag1.DisableCount;
                int tag2DisablesBefore = tag2.DisableCount;

                heights[1] = 140f;
                scroll.UpdateItemSize(1);
                yield return null;

                Assert.AreEqual(140f, item1.sizeDelta.y, 0.01f, "Expanded item 1 must update its height immediately.");
                Assert.AreEqual(item2YBefore - 80f, item2.anchoredPosition.y, 0.01f,
                    "Following item 2 must shift downward by exactly 80px after UpdateItemSize(1).");
                Assert.AreEqual(tag1DisablesBefore, tag1.DisableCount,
                    "Expanded item 1 must stay active in-place without SetActive(false) flicker.");
                Assert.AreEqual(tag2DisablesBefore, tag2.DisableCount,
                    "Surviving visible item 2 must shift in-place without SetActive(false) flicker.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [UnityTest]
        public IEnumerator GridLayout_FixedCrossAxisItemSize_CentersColumnsAccurately()
        {
            var (canvasGo, scroll, _, contentRt) = CreateScrollRig(new Vector2(400f, 360f));
            try
            {
                RectTransform tpl = CreateTaggedTemplate(contentRt, "GridCell", 0, 80f);
                scroll.ItemTemplate = tpl;
                scroll.ConstraintCount = 3;
                scroll.CrossAxisSpacing = 12f;
                scroll.FixedCrossAxisItemSize = 100f;
                scroll.Padding = new RectOffset(8, 8, 8, 8);
                scroll.DefaultItemSize = 80f;

                yield return null;
                Canvas.ForceUpdateCanvases();

                scroll.SetItemCount(12);
                yield return null;

                Assert.IsTrue(scroll.TryGetActiveItem(0, out RectTransform cell0));
                Assert.IsTrue(scroll.TryGetActiveItem(1, out RectTransform cell1));
                Assert.IsTrue(scroll.TryGetActiveItem(2, out RectTransform cell2));

                Assert.AreEqual(100f, cell0.sizeDelta.x, 0.01f);
                Assert.AreEqual(100f, cell1.sizeDelta.x, 0.01f);
                Assert.AreEqual(112f, cell1.anchoredPosition.x - cell0.anchoredPosition.x, 0.01f);
                Assert.AreEqual(112f, cell2.anchoredPosition.x - cell1.anchoredPosition.x, 0.01f);
                // Available width = 400 - 16 = 384, grid width = 3*100 + 2*12 = 324 -> centered startX = 8 + 30 = 38
                Assert.AreEqual(38f, cell0.anchoredPosition.x, 0.5f);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
