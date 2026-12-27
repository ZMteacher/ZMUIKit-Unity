using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Tests
{
    /// <summary>
    /// PlayMode verification for ZMUI v2.0 synergy on ZMUIKit standalone:
    /// - Dynamic post-mount ZMWindowVisibilityScope automatically discovers active child observers;
    /// - ZMToggle, ZMProgressBar, ZMTabGroup, ZMPolygonImage, ZMText.RollNumberTo, and ZMMarquee
    ///   all cleanly hibernate / snap to target state with 0 active ticks on visibility hide;
    /// - Continuous ZMMarquee automatically resumes on visibility restore while one-shot animations stay idle.
    /// </summary>
    public sealed class ZMUIKitSynergyV2RuntimeTests
    {
        [SetUp]
        public void SetUp()
        {
            ZMUITickManager.ResetStatics();
        }

        [TearDown]
        public void TearDown()
        {
            ZMUITickManager.ResetStatics();
        }

        [UnityTest]
        public IEnumerator PlayMode_DynamicVisibilityScope_HibernatesAllAnimatedWidgets_AndResumesMarquee()
        {
            var canvasGo = new GameObject("DynamicScopeWindow", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                TMP_FontAsset font = TMP_Settings.defaultFontAsset;

                // 1. Continuous ZMMarquee (overflowing text -> actively ticking)
                var marqueeGo = new GameObject("Marquee", typeof(RectTransform));
                marqueeGo.transform.SetParent(canvasGo.transform, false);
                RectTransform marqueeRt = marqueeGo.GetComponent<RectTransform>();
                marqueeRt.sizeDelta = new Vector2(80f, 36f);
                var marqueeTxtGo = new GameObject("Text", typeof(RectTransform));
                marqueeTxtGo.transform.SetParent(marqueeGo.transform, false);
                ZMText marqueeTxt = marqueeTxtGo.AddComponent<ZMText>();
                if (font != null) marqueeTxt.font = font;
                marqueeTxt.fontSize = 24f;
                ZMMarquee marquee = marqueeGo.AddComponent<ZMMarquee>();
                marquee.Viewport = marqueeRt;
                marquee.Text = marqueeTxt;
                marquee.SetText("This is a very long marquee notification text that definitely overflows an 80px viewport!");

                // 2. ZMText running RollNumberTo
                var rollGo = new GameObject("RollText", typeof(RectTransform));
                rollGo.transform.SetParent(canvasGo.transform, false);
                ZMText rollTxt = rollGo.AddComponent<ZMText>();
                if (font != null) rollTxt.font = font;
                rollTxt.SetInt(100L);
                rollTxt.RollNumberTo(8888L, duration: 2.0f, abbreviated: false);

                // 3. ZMProgressBar animating catch-up
                var barGo = new GameObject("HpBar", typeof(RectTransform));
                barGo.transform.SetParent(canvasGo.transform, false);
                ZMProgressBar bar = barGo.AddComponent<ZMProgressBar>();
                bar.BufferMode = ZMProgressBufferMode.DamageCatchUp;
                bar.BufferHoldDelay = 0.5f;
                bar.SetRange(100f, 100f, instant: true);
                bar.SetValue(25f, instant: false);

                // 4. ZMTabGroup with sliding indicator
                var tabGroupGo = new GameObject("TabGroup", typeof(RectTransform));
                tabGroupGo.transform.SetParent(canvasGo.transform, false);
                ZMTabGroup tabGroup = tabGroupGo.AddComponent<ZMTabGroup>();
                tabGroup.IndicatorDuration = 1.0f;

                var tab0Go = new GameObject("Tab0", typeof(RectTransform), typeof(ZMImage), typeof(ZMToggle));
                tab0Go.transform.SetParent(tabGroupGo.transform, false);
                tab0Go.GetComponent<RectTransform>().anchoredPosition = new Vector2(-100f, 0f);
                tab0Go.GetComponent<RectTransform>().sizeDelta = new Vector2(100f, 40f);

                var tab1Go = new GameObject("Tab1", typeof(RectTransform), typeof(ZMImage), typeof(ZMToggle));
                tab1Go.transform.SetParent(tabGroupGo.transform, false);
                tab1Go.GetComponent<RectTransform>().anchoredPosition = new Vector2(100f, 0f);
                tab1Go.GetComponent<RectTransform>().sizeDelta = new Vector2(100f, 40f);

                var indGo = new GameObject("Indicator", typeof(RectTransform));
                indGo.transform.SetParent(tabGroupGo.transform, false);
                RectTransform indRt = indGo.GetComponent<RectTransform>();
                indRt.sizeDelta = new Vector2(100f, 4f);
                tabGroup.Indicator = indRt;
                tabGroup.CollectToggles();
                tabGroup.SelectIndex(0, instant: true);
                tabGroup.SelectIndex(1, instant: false);

                // 5. ZMPolygonImage morphing
                var polyGo = new GameObject("Radar", typeof(RectTransform));
                polyGo.transform.SetParent(canvasGo.transform, false);
                ZMPolygonImage poly = polyGo.AddComponent<ZMPolygonImage>();
                poly.SetValues(new[] { 0.2f, 0.2f, 0.2f, 0.2f, 0.2f, 0.2f }, animated: false);
                poly.SetValues(new[] { 0.9f, 0.8f, 0.7f, 0.6f, 0.5f, 0.4f }, animated: true, duration: 2.0f);

                // 6. ZMToggle in pressed state
                ZMToggle toggle0 = tab0Go.GetComponent<ZMToggle>();
                toggle0.OnPointerDown(new PointerEventData(EventSystem.current)
                {
                    button = PointerEventData.InputButton.Left
                });

                yield return null;

                Assert.IsTrue(marquee.IsScrolling);
                Assert.IsTrue(rollTxt.IsRollingNumber);
                Assert.IsTrue(bar.IsAnimating);
                Assert.IsTrue(tabGroup.IsIndicatorAnimating);
                Assert.IsTrue(poly.IsAnimating);
                Assert.GreaterOrEqual(ZMUITickManager.ActiveCount, 5);

                // Dynamically add ZMWindowVisibilityScope AFTER all children already ran OnEnable!
                ZMWindowVisibilityScope scope = canvasGo.AddComponent<ZMWindowVisibilityScope>();
                Assert.GreaterOrEqual(scope.ObserverCount, 6,
                    "Dynamically mounted ZMWindowVisibilityScope must auto-discover active descendant observers.");

                // Simulate ZMUI fullscreen occlusion hide
                scope.NotifyVisibilityChanged(false, ZMVisibilityReason.SmartHideByFullscreenCover);

                Assert.IsFalse(rollTxt.IsRollingNumber, "ZMText.RollNumberTo must snap and stop ticking on hide.");
                Assert.AreEqual(8888L, rollTxt.CurrentNumericValue, "ZMText.RollNumberTo must immediately converge to target value.");
                Assert.IsFalse(bar.IsAnimating, "ZMProgressBar must stop ticking on hide.");
                Assert.AreEqual(0.25f, bar.DisplayedFillNormalized, 0.001f);
                Assert.AreEqual(0.25f, bar.DisplayedBufferNormalized, 0.001f);
                Assert.IsFalse(tabGroup.IsIndicatorAnimating, "ZMTabGroup indicator must snap and stop ticking on hide.");
                Assert.AreEqual(100f, indRt.anchoredPosition.x, 0.5f);
                Assert.IsFalse(poly.IsAnimating, "ZMPolygonImage must snap and stop ticking on hide.");
                Assert.AreEqual(0.9f, poly.GetDisplayedValue(0), 0.001f);
                Assert.AreEqual(Vector3.one, toggle0.transform.localScale, "ZMToggle must restore scale on hide.");
                Assert.AreEqual(0, ZMUITickManager.ActiveCount,
                    "All ticking ZMUIKit widgets must hibernate to 0 active ticks when window is hidden.");

                // Simulate ZMUI restore from fullscreen cover
                scope.NotifyVisibilityChanged(true, ZMVisibilityReason.SmartRestoreFromCover);
                yield return null;

                Assert.IsTrue(marquee.IsScrolling);
                Assert.GreaterOrEqual(marquee.TickSlotIndex, 0, "Continuous ZMMarquee must automatically resume ticking on restore.");
                Assert.AreEqual(1, ZMUITickManager.ActiveCount,
                    "Only continuous ZMMarquee should resume; one-shot transitions must remain settled at 0 ticks.");
            }
            finally
            {
                Object.Destroy(canvasGo);
            }
        }
    }
}
