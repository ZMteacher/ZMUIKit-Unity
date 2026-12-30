using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.Diagnostics;
using ZM.UIKit.SPI;
using Object = UnityEngine.Object;

namespace ZM.UIKit.Tests
{
    /// <summary>
    /// End-to-end PlayMode coroutine tests validating live frame ticks, auto-unregistration from ZMUITickManager,
    /// pooling, tooltip pop-in/dismiss, toast merging, radar morphing, and inline <c>&lt;zmbtn&gt;</c> interaction.
    /// </summary>
    public sealed class ZMUIKitV3RuntimeTests
    {
        [UnityTest]
        public IEnumerator PlayMode_TabGroup_ProgressBar_Radar_Tooltip_Toast_AndInlineButtons_RunAndAutoSleep()
        {
            ZMUITickManager.ResetStatics();
            ZMTooltip.ResetStatics();
            ZMToast.ResetStatics();

            var canvasGo = new GameObject("V3PlayModeCanvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            TMP_FontAsset font = CreatePlayModeTestFont();

            try
            {
                // 1. ZMTabGroup sliding indicator live animation
                var tabGrpGo = new GameObject("TabGrp", typeof(RectTransform));
                tabGrpGo.transform.SetParent(canvasGo.transform, false);
                ZMTabGroup tabGroup = tabGrpGo.AddComponent<ZMTabGroup>();

                var indGo = new GameObject("Ind", typeof(RectTransform));
                indGo.transform.SetParent(tabGrpGo.transform, false);
                tabGroup.Indicator = indGo.GetComponent<RectTransform>();
                tabGroup.IndicatorDuration = 0.08f;

                for (int i = 0; i < 2; i++)
                {
                    var tGo = new GameObject($"T{i}", typeof(RectTransform), typeof(ZMImage), typeof(ZMToggle));
                    tGo.transform.SetParent(tabGrpGo.transform, false);
                    tGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(i * 140f, 0f);
                    tGo.GetComponent<RectTransform>().sizeDelta = new Vector2(120f, 40f);
                }
                tabGroup.CollectToggles();
                tabGroup.SelectIndex(0, instant: true);
                tabGroup.SelectIndex(1, instant: false);
                Assert.IsTrue(tabGroup.IsIndicatorAnimating);

                // 2. ZMProgressBar cross-level live animation
                var barGo = new GameObject("Bar", typeof(RectTransform));
                barGo.transform.SetParent(canvasGo.transform, false);
                var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(ZMImage));
                fillGo.transform.SetParent(barGo.transform, false);
                ZMProgressBar bar = barGo.AddComponent<ZMProgressBar>();
                bar.FillImage = fillGo.GetComponent<ZMImage>();
                bar.SetNormalized(0.5f, instant: true);
                int lvlUps = 0;
                bar.PlayCrossLevel(1, 0.25f, 0.06f, _ => lvlUps++);

                // 3. ZMPolygonImage live morph
                var polyGo = new GameObject("Poly", typeof(RectTransform), typeof(ZMPolygonImage));
                polyGo.transform.SetParent(canvasGo.transform, false);
                ZMPolygonImage poly = polyGo.GetComponent<ZMPolygonImage>();
                poly.SetValues(new[] { 0.4f, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f }, animated: true, duration: 0.08f);

                // 4. ZMTooltip pop-in & dismiss
                ZMTooltip.DefaultFont = font;
                var targetGo = new GameObject("TargetBtn", typeof(RectTransform));
                targetGo.transform.SetParent(canvasGo.transform, false);
                ZMTooltip tip = ZMTooltip.Show(targetGo.GetComponent<RectTransform>(), "Title", "Body", ZMTooltipPlacement.Top);
                Assert.IsNotNull(tip);
                Assert.IsTrue(tip.IsShowing);

                // 5. ZMToast deduplicate merge & expiry recycle
                ZMToast.DefaultFont = font;
                ZMToast toast = ZMToast.Show("Test Toast", ZMToastTone.Success, 0.12f);
                ZMToast.Show("Test Toast", ZMToastTone.Success, 0.12f);
                Assert.AreEqual(1, toast.ActiveCount);
                Assert.AreEqual(2, toast.GetActiveMergeCount(0));

                // 6. ZMText <zmbtn> inline click & recycle
                var chatGo = new GameObject("InlineChat", typeof(RectTransform), typeof(ZMText));
                chatGo.transform.SetParent(canvasGo.transform, false);
                chatGo.GetComponent<RectTransform>().sizeDelta = new Vector2(500f, 100f);
                ZMText chat = chatGo.GetComponent<ZMText>();
                if (font != null) chat.font = font;
                chat.EnableInlineButtons = true;
                string clickedId = null;
                chat.OnInlineButtonClicked.AddListener((id, _) => clickedId = id);
                chat.text = "Hello <zmbtn id=\"go:1\" emoji=\"🚀\" style=\"primary\">Go</zmbtn>";
                chat.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);

                // Wait for animations and toast fade-out to complete over real frames
                float waited = 0f;
                while (waited < 0.6f)
                {
                    yield return null;
                    waited += Time.unscaledDeltaTime;
                }

                Assert.IsFalse(tabGroup.IsIndicatorAnimating);
                Assert.AreEqual(1, lvlUps);
                Assert.AreEqual(0.25f, bar.DisplayedFillNormalized, 0.02f);
                Assert.IsFalse(poly.IsAnimating);
                Assert.AreEqual(0.4f, poly.GetDisplayedValue(0), 0.02f);
                Assert.AreEqual(0, toast.ActiveCount);
                Assert.GreaterOrEqual(toast.PooledCount, 1);

                Assert.AreEqual(1, chat.ActiveInlineButtonCount);
                chat.GetActiveInlineButton(0).onClick.Invoke();
                Assert.AreEqual("go:1", clickedId);

                // Dismiss tooltip & disable chat -> verify 0 active ticks and pooled inline button
                ZMTooltip.Hide();
                Assert.IsFalse(tip.IsShowing);
                chatGo.SetActive(false);
                Assert.AreEqual(0, chat.ActiveInlineButtonCount);
                Assert.AreEqual(1, chat.PooledInlineButtonCount);

                yield return null;
                Assert.AreEqual(0, ZMUITickManager.ActiveCount, "All v3.0 modules must auto-sleep with 0 active ticks when idle.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                if (font != null) Object.DestroyImmediate(font);
                ZMTooltip.ResetStatics();
                ZMToast.ResetStatics();
                ZMUITickManager.ResetStatics();
            }
        }

        private sealed class ScrollItemLifecycleProbe : MonoBehaviour
        {
            public static int TotalEnables;
            public static int TotalDisables;

            private void OnEnable() => TotalEnables++;
            private void OnDisable() => TotalDisables++;
        }

        [UnityTest]
        public IEnumerator PerfRegression_ZMLoopScrollView_InPlaceRecycling_AvoidsOnDisableOnEnableChurn()
        {
            ScrollItemLifecycleProbe.TotalEnables = 0;
            ScrollItemLifecycleProbe.TotalDisables = 0;

            var canvasGo = new GameObject("ScrollPerfCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
                scrollGo.transform.SetParent(canvasGo.transform, false);
                scrollGo.GetComponent<RectTransform>().sizeDelta = new Vector2(400f, 300f);

                var vpGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
                vpGo.transform.SetParent(scrollGo.transform, false);
                RectTransform vpRt = vpGo.GetComponent<RectTransform>();
                vpRt.anchorMin = Vector2.zero;
                vpRt.anchorMax = Vector2.one;
                vpRt.sizeDelta = Vector2.zero;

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

                var tplGo = new GameObject("Tpl", typeof(RectTransform), typeof(ZMImage), typeof(ScrollItemLifecycleProbe));
                tplGo.transform.SetParent(contentGo.transform, false);
                tplGo.GetComponent<RectTransform>().sizeDelta = new Vector2(380f, 60f);
                tplGo.SetActive(false);

                ZMLoopScrollView scroll = scrollGo.AddComponent<ZMLoopScrollView>();
                scroll.ItemTemplate = tplGo.GetComponent<RectTransform>();
                scroll.DefaultItemSize = 60f;
                scroll.Spacing = 8f;

                int maxBoundIndex = -1;
                scroll.OnBindItemRect = (idx, _) =>
                {
                    if (idx > maxBoundIndex) maxBoundIndex = idx;
                };

                yield return null;
                Canvas.ForceUpdateCanvases();

                scroll.SetItemCount(500);
                yield return null;

                // Warm up past leading buffer (m_BufferCount = 2) so both leading & trailing buffers are full
                for (int w = 0; w < 4; w++)
                {
                    contentRt.anchoredPosition += new Vector2(0f, 68f);
                    sr.onValueChanged.Invoke(sr.normalizedPosition);
                    yield return null;
                }

                int enablesAfterInit = ScrollItemLifecycleProbe.TotalEnables;
                int disablesAfterInit = ScrollItemLifecycleProbe.TotalDisables;

                // Scroll steadily down by 68px (exact 1-row stride) across 30 frames
                for (int f = 0; f < 30; f++)
                {
                    contentRt.anchoredPosition += new Vector2(0f, 68f);
                    sr.onValueChanged.Invoke(sr.normalizedPosition);
                    yield return null;
                }

                Assert.GreaterOrEqual(maxBoundIndex, 30, "Scroll must have recycled and bound rows past index 30.");
                Assert.AreEqual(disablesAfterInit, ScrollItemLifecycleProbe.TotalDisables,
                    "In-place recycling must NOT call SetActive(false) / OnDisable when leaving items hand off directly to entering items.");
                Assert.AreEqual(enablesAfterInit, ScrollItemLifecycleProbe.TotalEnables,
                    "In-place recycling must NOT trigger redundant OnEnable calls during steady-state scrolling.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void PerfRegression_ZMText_PlainTextHasZeroTextChangedSubscription_AndInlineSubscribesOnDemand()
        {
            var canvasGo = new GameObject("TextEventCanvas", typeof(RectTransform), typeof(Canvas));
            TMP_FontAsset font = CreatePlayModeTestFont();
            try
            {
                // 10 plain texts must have ZERO global TMPro_EventManager.TEXT_CHANGED_EVENT subscriptions
                for (int i = 0; i < 10; i++)
                {
                    var go = new GameObject($"Plain_{i}", typeof(RectTransform), typeof(ZMText));
                    go.transform.SetParent(canvasGo.transform, false);
                    ZMText txt = go.GetComponent<ZMText>();
                    if (font != null) txt.font = font;
                    txt.text = "普通纯中文测试文本 12345";
                    txt.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                    Assert.IsFalse(txt.IsListeningTmpTextChanged,
                        "Plain ZMText must NOT subscribe to TMPro_EventManager.TEXT_CHANGED_EVENT.");
                }

                // Inline <zmbtn> text subscribes on demand and unsubscribes once reverted to plain text
                var inlineGo = new GameObject("InlineText", typeof(RectTransform), typeof(ZMText));
                inlineGo.transform.SetParent(canvasGo.transform, false);
                inlineGo.GetComponent<RectTransform>().sizeDelta = new Vector2(400f, 80f);
                ZMText inlineTxt = inlineGo.GetComponent<ZMText>();
                if (font != null) inlineTxt.font = font;
                inlineTxt.text = "点击加入 <zmbtn id=\"join:1\" emoji=\"🚀\">立即加入</zmbtn>";
                inlineTxt.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);

                Assert.IsTrue(inlineTxt.IsListeningTmpTextChanged,
                    "ZMText with active <zmbtn> must subscribe to TEXT_CHANGED_EVENT.");
                Assert.AreEqual(1, inlineTxt.ActiveInlineButtonCount);

                inlineTxt.text = "恢复为纯文本";
                inlineTxt.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);

                Assert.AreEqual(0, inlineTxt.ActiveInlineButtonCount);
                Assert.IsFalse(inlineTxt.IsListeningTmpTextChanged,
                    "ZMText must immediately unsubscribe from TEXT_CHANGED_EVENT when <zmbtn> buttons are cleared.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                if (font != null) Object.DestroyImmediate(font);
            }
        }

        [Test]
        public void PerfRegression_ZMEmojiPreprocessor_PureChineseFastSkipsWithNeedsCleaningFalse()
        {
            TMP_SpriteAsset lite = ZMEmojiService.GetDefaultSpriteAsset();
            Assert.IsNotNull(lite, "Default ZMEmoji_Lite sprite asset must be available.");

            var pre = new ZMEmojiPreprocessor(stripRegionFlags: true, spriteAsset: lite, rewriteUnicodeToSpriteTags: true);

            const string pureChinese = "这是一段纯中文测试文本，包含常用汉字、标点符号与数字 1234567890！";
            Assert.IsFalse(pre.NeedsCleaning(pureChinese),
                "Pure Chinese text must fast-skip via 256-bit BMP page bitmap (NeedsCleaning == false).");
            Assert.AreSame(pureChinese, pre.PreprocessText(pureChinese),
                "Pure Chinese text must return the exact same string reference (0-GC).");

            const string mixedEmoji = "中文混排表情测试 ❤️🔥🚀";
            Assert.IsTrue(pre.NeedsCleaning(mixedEmoji), "Text containing BMP or surrogate Emoji must return NeedsCleaning == true.");
            string rewritten = pre.PreprocessText(mixedEmoji);
            Assert.IsTrue(rewritten.Contains("<sprite index="), $"Expected rewritten sprite tags, got: {rewritten}");
        }

        [UnityTest]
        public IEnumerator PerfRegression_ToastTooltipOverlay_SubCanvasIsolation_SdfChannels_AndTooltipOutsideDismiss()
        {
            ZMUIKitSettings.ShowRaycastHitboxes = false;
            ZMRaycastHitboxOverlay.DestroyAllOverlays();
            ZMTooltip.ResetStatics();
            ZMToast.ResetStatics();
            ZMUITickManager.ResetStatics();

            var canvasGo = new GameObject("RootCanvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            Canvas rootCanvas = canvasGo.GetComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var esGo = new GameObject("PerfEventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            TMP_FontAsset font = CreatePlayModeTestFont();

            try
            {
                ZMToast.DefaultFont = font;
                ZMTooltip.DefaultFont = font;

                // 1. ZMToast: isolated Sub-Canvas, sortingOrder 29500, TexCoord1|2|3 enabled, NO GraphicRaycaster
                ZMToast toast = ZMToast.Show("独立 Sub-Canvas 飘字测试", ZMToastTone.Success, 1.5f);
                Assert.IsNotNull(toast);
                Canvas toastCanvas = toast.GetComponent<Canvas>();
                Assert.IsNotNull(toastCanvas, "ZMToast host must own an isolated Sub-Canvas.");
                Assert.IsTrue(toastCanvas.overrideSorting, "ZMToast Sub-Canvas must enable overrideSorting.");
                Assert.AreEqual(ZMToast.DefaultSubCanvasSortingOrder, toastCanvas.sortingOrder);
                Assert.AreEqual(
                    ZMVertexChannelPacker.RequiredSdfCanvasChannels,
                    toastCanvas.additionalShaderChannels & ZMVertexChannelPacker.RequiredSdfCanvasChannels,
                    "ZMToast Sub-Canvas must explicitly enable TexCoord1|2|3 for ZMImage SDF rendering.");
                Assert.IsNull(toast.GetComponent<GraphicRaycaster>(),
                    "ZMToast Sub-Canvas must NOT attach a GraphicRaycaster.");

                // 2. ZMTooltip: isolated Sub-Canvas, sortingOrder 29000, TexCoord1|2|3 enabled, HAS GraphicRaycaster, outside click dismisses
                var targetGo = new GameObject("TooltipAnchor", typeof(RectTransform));
                targetGo.transform.SetParent(canvasGo.transform, false);
                RectTransform targetRt = targetGo.GetComponent<RectTransform>();
                targetRt.anchoredPosition = Vector2.zero;
                targetRt.sizeDelta = new Vector2(100f, 40f);

                ZMTooltip tip = ZMTooltip.Show(targetRt, "提示标题", "这是独立 Sub-Canvas 下的 Tooltip 气泡。", ZMTooltipPlacement.Top);
                Assert.IsNotNull(tip);
                Assert.IsTrue(tip.IsShowing);

                Canvas tipCanvas = tip.GetComponent<Canvas>();
                Assert.IsNotNull(tipCanvas, "ZMTooltip host must own an isolated Sub-Canvas.");
                Assert.IsTrue(tipCanvas.overrideSorting, "ZMTooltip Sub-Canvas must enable overrideSorting.");
                Assert.AreEqual(ZMTooltip.DefaultSubCanvasSortingOrder, tipCanvas.sortingOrder);
                Assert.AreEqual(
                    ZMVertexChannelPacker.RequiredSdfCanvasChannels,
                    tipCanvas.additionalShaderChannels & ZMVertexChannelPacker.RequiredSdfCanvasChannels,
                    "ZMTooltip Sub-Canvas must explicitly enable TexCoord1|2|3 for ZMImage SDF rendering.");
                Assert.IsNotNull(tip.GetComponent<GraphicRaycaster>(),
                    "ZMTooltip Sub-Canvas MUST attach a GraphicRaycaster for outside-click dismissal.");

                yield return null;
                Canvas.ForceUpdateCanvases();

                // Simulate clicking empty space outside the tooltip panel -> raycast hits DismissBackdrop and closes tooltip
                EventSystem es = esGo.GetComponent<EventSystem>();
                var ped = new PointerEventData(es)
                {
                    position = new Vector2(8f, 8f),
                    button = PointerEventData.InputButton.Left
                };
                var rayResults = new List<RaycastResult>(8);
                es.RaycastAll(ped, rayResults);
                Assert.Greater(rayResults.Count, 0, "GraphicRaycaster on ZMTooltip Sub-Canvas must hit DismissBackdrop.");
                ExecuteEvents.Execute(rayResults[0].gameObject, ped, ExecuteEvents.pointerDownHandler);
                Assert.IsFalse(tip.IsShowing, "Clicking outside empty space must dismiss ZMTooltip.");
                Assert.IsFalse(tip.gameObject.activeSelf);

                // 3. ZMRaycastHitboxOverlay: isolated Sub-Canvas, sortingOrder 30000, NO GraphicRaycaster
                ZMUIKitSettings.ShowRaycastHitboxes = true;
                yield return null;
                ZMRaycastHitboxOverlay overlay = canvasGo.GetComponentInChildren<ZMRaycastHitboxOverlay>();
                Assert.IsNotNull(overlay);
                Canvas overlayCanvas = overlay.GetComponent<Canvas>();
                Assert.IsNotNull(overlayCanvas, "ZMRaycastHitboxOverlay must own an isolated Sub-Canvas.");
                Assert.IsTrue(overlayCanvas.overrideSorting);
                Assert.AreEqual(ZMRaycastHitboxOverlay.DefaultSubCanvasSortingOrder, overlayCanvas.sortingOrder);
                Assert.IsNull(overlay.GetComponent<GraphicRaycaster>(),
                    "ZMRaycastHitboxOverlay Sub-Canvas must NOT attach a GraphicRaycaster.");

                ZMUIKitSettings.ShowRaycastHitboxes = false;
                ZMToast.ClearAll();
            }
            finally
            {
                ZMUIKitSettings.ShowRaycastHitboxes = false;
                ZMRaycastHitboxOverlay.DestroyAllOverlays();
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(esGo);
                if (font != null) Object.DestroyImmediate(font);
                ZMTooltip.ResetStatics();
                ZMToast.ResetStatics();
                ZMUITickManager.ResetStatics();
            }
        }

        [UnityTest]
        public IEnumerator PerfRegression_ZMMarquee_VisibilityScope_AndBatchAnalyzerDepthMerge()
        {
            ZMUITickManager.ResetStatics();
            var canvasGo = new GameObject("MarqueeBatchCanvas", typeof(RectTransform), typeof(Canvas));
            TMP_FontAsset font = CreatePlayModeTestFont();
            try
            {
                // 1. ZMMarquee implements IZMWindowVisibilityObserver -> pauses tick on SmartHide and resumes on Show
                ZMWindowVisibilityScope scope = canvasGo.AddComponent<ZMWindowVisibilityScope>();
                var mqGo = new GameObject("Marquee", typeof(RectTransform));
                mqGo.transform.SetParent(canvasGo.transform, false);
                mqGo.GetComponent<RectTransform>().sizeDelta = new Vector2(120f, 36f);

                var txtGo = new GameObject("Label", typeof(RectTransform), typeof(ZMText));
                txtGo.transform.SetParent(mqGo.transform, false);
                ZMText label = txtGo.GetComponent<ZMText>();
                if (font != null) label.font = font;
                label.fontSize = 24f;
                label.text = "This is a very long broadcast marquee message that definitely overflows 120px!";

                ZMMarquee marquee = mqGo.AddComponent<ZMMarquee>();
                marquee.Viewport = mqGo.GetComponent<RectTransform>();
                marquee.Text = label;
                yield return null;
                marquee.EvaluateScrollNeed();

                Assert.IsTrue(marquee.IsScrolling);
                Assert.GreaterOrEqual(ZMUITickManager.ActiveCount, 1);

                scope.NotifyVisibilityChanged(false, ZMVisibilityReason.SmartHideByFullscreenCover);
                Assert.AreEqual(0, ZMUITickManager.ActiveCount, "ZMMarquee must pause ticking when window is SmartHidden.");

                scope.NotifyVisibilityChanged(true, ZMVisibilityReason.SmartRestoreFromCover);
                Assert.GreaterOrEqual(ZMUITickManager.ActiveCount, 1, "ZMMarquee must resume ticking when window is restored.");

                // 2. ZMCanvasBatchAnalyzer merges non-overlapping same-material ZMImages via UGUI Depth sorting
                mqGo.SetActive(false);
                for (int i = 0; i < 10; i++)
                {
                    var imgGo = new GameObject($"BatchImg_{i}", typeof(RectTransform), typeof(ZMImage));
                    imgGo.transform.SetParent(canvasGo.transform, false);
                    RectTransform rt = imgGo.GetComponent<RectTransform>();
                    rt.sizeDelta = new Vector2(40f, 40f);
                    rt.anchoredPosition = new Vector2(i * 60f, 0f);
                    ZMImage img = imgGo.GetComponent<ZMImage>();
                    img.ShapeMode = ZMShapeMode.RoundedRect;
                    img.SetCornerRadii(8f);
                }

                Canvas.ForceUpdateCanvases();
                ZMCanvasAnalysisReport report = ZMCanvasBatchAnalyzer.AnalyzeCanvas(canvasGo.GetComponent<Canvas>());
                Assert.AreEqual(10, report.TotalVisibleGraphics);
                Assert.AreEqual(1, report.EstimatedBatchCount,
                    "10 non-overlapping SDF ZMImages sharing the same pooled material must estimate 1 merged batch.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                if (font != null) Object.DestroyImmediate(font);
                ZMUITickManager.ResetStatics();
            }
        }

        [UnityTest]
        public IEnumerator PlayMode_Capstone_Dropdown_SliderBounce_AndRollNumberTo_RunAndAutoSleep()
        {
            ZMUITickManager.ResetStatics();

            var canvasGo = new GameObject("CapstonePlayCanvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            TMP_FontAsset font = CreatePlayModeTestFont();

            try
            {
                // 1. ZMDropdown animated arrow 0 -> 180 -> 0 & Sub-Canvas isolation
                var ddGo = new GameObject("Dropdown", typeof(RectTransform));
                ddGo.transform.SetParent(canvasGo.transform, false);
                ddGo.GetComponent<RectTransform>().sizeDelta = new Vector2(260f, 44f);
                ZMImage ddBg = ddGo.AddComponent<ZMImage>();
                var capGo = new GameObject("Cap", typeof(RectTransform), typeof(ZMText));
                capGo.transform.SetParent(ddGo.transform, false);
                ZMText capTxt = capGo.GetComponent<ZMText>();
                if (font != null) capTxt.font = font;
                var arrowGo = new GameObject("Arrow", typeof(RectTransform));
                arrowGo.transform.SetParent(ddGo.transform, false);
                ZMDropdown dd = ddGo.AddComponent<ZMDropdown>();
                dd.BackgroundImage = ddBg;
                dd.CaptionText = capTxt;
                dd.ArrowRect = arrowGo.GetComponent<RectTransform>();
                dd.SetOptions(new[] { "🔥 60 FPS", "⚡ 120 FPS", "💚 30 FPS" }, 0, false);

                dd.Show(instant: false);
                Assert.IsTrue(dd.IsExpanded);
                Assert.IsNotNull(dd.DropdownSubCanvas);
                Assert.IsTrue(dd.DropdownSubCanvas.overrideSorting);

                // 2. ZMText RollNumberTo live animation
                var rollGo = new GameObject("RollText", typeof(RectTransform), typeof(ZMText));
                rollGo.transform.SetParent(canvasGo.transform, false);
                ZMText rollTxt = rollGo.GetComponent<ZMText>();
                if (font != null) rollTxt.font = font;
                rollTxt.SetInt(1000L);
                rollTxt.RollNumberTo(5000L, duration: 0.12f, abbreviated: false);
                Assert.IsTrue(rollTxt.IsRollingNumber);

                // 3. ZMProgressBar Slider handle Q-bounce live animation
                var sliderGo = new GameObject("Slider", typeof(RectTransform));
                sliderGo.transform.SetParent(canvasGo.transform, false);
                sliderGo.GetComponent<RectTransform>().sizeDelta = new Vector2(300f, 32f);
                ZMImage sBg = sliderGo.AddComponent<ZMImage>();
                var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(ZMImage));
                fillGo.transform.SetParent(sliderGo.transform, false);
                var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(ZMImage));
                handleGo.transform.SetParent(sliderGo.transform, false);
                ZMProgressBar slider = sliderGo.AddComponent<ZMProgressBar>();
                slider.BackgroundImage = sBg;
                slider.FillImage = fillGo.GetComponent<ZMImage>();
                slider.HandleRect = handleGo.GetComponent<RectTransform>();
                slider.InteractableDrag = true;
                slider.SetRange(50f, 100f, instant: true);

                var ptrEvt = new PointerEventData(null)
                {
                    button = PointerEventData.InputButton.Left,
                    position = Vector2.zero
                };
                slider.OnPointerDown(ptrEvt);
                yield return null;
                slider.OnPointerUp(ptrEvt);

                float waited = 0f;
                while (waited < 0.35f)
                {
                    yield return null;
                    waited += Time.unscaledDeltaTime;
                }

                Assert.IsFalse(rollTxt.IsRollingNumber);
                Assert.AreEqual(5000L, rollTxt.CurrentNumericValue);
                Assert.AreEqual(180f, arrowGo.GetComponent<RectTransform>().localEulerAngles.z, 2f);

                dd.Hide(instant: false);
                waited = 0f;
                while (waited < 0.25f)
                {
                    yield return null;
                    waited += Time.unscaledDeltaTime;
                }

                Assert.IsFalse(dd.IsExpanded);
                Assert.AreEqual(0, ZMUITickManager.ActiveCount,
                    "All capstone animations (ZMDropdown, ZMProgressBar Slider, ZMText.RollNumberTo) must auto-sleep with 0 active ticks.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                if (font != null) Object.DestroyImmediate(font);
                ZMUITickManager.ResetStatics();
            }
        }

        [UnityTest]
        public IEnumerator ZMText_InlineZmbtnButtons_ActivateFromHiddenTab_VisibleBoundsRenderedAndClickable()
        {
            ZMUITickManager.ResetStatics();
            var canvasGo = new GameObject("ZMTextInlineBtnCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            TMP_FontAsset font = CreatePlayModeTestFont();

            try
            {
                // Start with hidden tab panel (mirrors Tab 3 PanelExtensions starting inactive)
                var tabPanel = new GameObject("HiddenTabPanel", typeof(RectTransform));
                tabPanel.transform.SetParent(canvasGo.transform, false);
                tabPanel.SetActive(false);

                var chatGo = new GameObject("InlineChatText", typeof(RectTransform), typeof(ZMText));
                chatGo.transform.SetParent(tabPanel.transform, false);
                RectTransform chatRt = chatGo.GetComponent<RectTransform>();
                chatRt.anchorMin = new Vector2(0.5f, 0.5f);
                chatRt.anchorMax = new Vector2(0.5f, 0.5f);
                chatRt.pivot = new Vector2(0.5f, 0.5f);
                chatRt.sizeDelta = new Vector2(820f, 160f);

                ZMText chat = chatGo.GetComponent<ZMText>();
                if (font != null) chat.font = font;
                chat.fontSize = 20f;
                chat.EnableEmojiPreprocess = true;
                chat.EnableInlineButtons = true;
                chat.text =
                    "<link=\"player:101\">PlayerA</link>: Ready <zmbtn id=\"team:88\" emoji=\"🚀\" style=\"primary\">Join</zmbtn>\n" +
                    "<link=\"player:202\">PlayerB</link>: Bonus <zmbtn id=\"hb:02\" emoji=\"🔥\" style=\"danger\">Grab</zmbtn> Gift <zmbtn id=\"gift:01\" emoji=\"🎁\" mode=\"icon\"/>";

                var clickedIds = new List<string>(3);
                chat.OnInlineButtonClicked.AddListener((id, _) => clickedIds.Add(id));

                // Activate hidden tab and wait 2 real frames (no manual ForceMeshUpdate required)
                tabPanel.SetActive(true);
                yield return null;
                yield return null;

                Assert.AreEqual(3, chat.ActiveInlineButtonCount, "All 3 <zmbtn> slots must be active after showing hidden tab.");
                Rect parentRect = chatRt.rect;
                string[] expectedIds = { "team:88", "hb:02", "gift:01" };

                for (int i = 0; i < 3; i++)
                {
                    ZMEmojiButton btn = chat.GetActiveInlineButton(i);
                    Assert.IsNotNull(btn, $"Inline button {i} must not be null.");
                    Assert.IsTrue(btn.gameObject.activeInHierarchy, $"Inline button {i} ({expectedIds[i]}) must be activeInHierarchy (regression guard for Unity 6 uppercase link hash).");
                    RectTransform brt = btn.GetComponent<RectTransform>();
                    Assert.GreaterOrEqual(brt.sizeDelta.x, 22f, $"Inline button {i} width must be non-zero.");
                    Assert.GreaterOrEqual(brt.sizeDelta.y, 16f, $"Inline button {i} height must be non-zero.");
                    Assert.GreaterOrEqual(brt.anchoredPosition.x, parentRect.xMin - 40f, $"Inline button {i} X must lie inside parent text bounds.");
                    Assert.LessOrEqual(brt.anchoredPosition.x, parentRect.xMax + 40f, $"Inline button {i} X must lie inside parent text bounds.");
                    Assert.GreaterOrEqual(brt.anchoredPosition.y, parentRect.yMin - 40f, $"Inline button {i} Y must lie inside parent text bounds.");
                    Assert.LessOrEqual(brt.anchoredPosition.y, parentRect.yMax + 40f, $"Inline button {i} Y must lie inside parent text bounds.");
                    Assert.IsNotNull(btn.BackgroundImage, $"Inline button {i} must have BackgroundImage.");
                    Assert.IsNotNull(btn.ContentText, $"Inline button {i} must have ContentText.");
                    Assert.IsFalse(string.IsNullOrEmpty(btn.ContentText.text), $"Inline button {i} ContentText must be non-empty.");

                    btn.onClick.Invoke();
                }

                CollectionAssert.AreEqual(expectedIds, clickedIds, "Clicking each inline <zmbtn> must invoke OnInlineButtonClicked with its exact id.");

                // Switch tab away -> buttons recycle cleanly; switch back -> all 3 become visible again from pool
                tabPanel.SetActive(false);
                Assert.AreEqual(0, chat.ActiveInlineButtonCount);
                Assert.AreEqual(3, chat.PooledInlineButtonCount);

                tabPanel.SetActive(true);
                yield return null;
                yield return null;

                Assert.AreEqual(3, chat.ActiveInlineButtonCount);
                for (int i = 0; i < 3; i++)
                {
                    Assert.IsTrue(chat.GetActiveInlineButton(i).gameObject.activeInHierarchy,
                        $"Re-pooled inline button {i} must be activeInHierarchy after re-opening tab.");
                }
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                if (font != null) Object.DestroyImmediate(font);
                ZMUITickManager.ResetStatics();
            }
        }

        private static TMP_FontAsset CreatePlayModeTestFont()
        {
            if (Shader.Find("TextMeshPro/Mobile/Distance Field") != null)
            {
                string[] paths = Font.GetPathsToOSFonts();
                if (paths != null)
                {
                    for (int i = 0; i < paths.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(paths[i]) && paths[i].EndsWith(".ttf", System.StringComparison.OrdinalIgnoreCase))
                        {
                            Font f = new Font(paths[i]);
                            TMP_FontAsset fa = TMP_FontAsset.CreateFontAsset(f, 32, 4, GlyphRenderMode.SDFAA, 512, 512);
                            if (fa != null) return fa;
                            Object.DestroyImmediate(f);
                        }
                    }
                }
            }
            return null;
        }
    }
}
