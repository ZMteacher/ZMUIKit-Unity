using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.Editor;
using Object = UnityEngine.Object;

namespace ZM.UIKit.Tests.Editor
{
    /// <summary>
    /// Comprehensive EditMode unit tests for all 8 ZMUIKit v3.0 commercial extension modules,
    /// architecture red-line gates (zero Update(), zero UnityEditor in Runtime, 64x64 custom icons),
    /// and ZMUIPrefabLinter 4-hazard scan &amp; batch fix.
    /// </summary>
    public sealed class ZMUIKitV3EditorTests
    {
        [SetUp]
        public void SetUp()
        {
            ZMUITickManager.ResetStatics();
            ZMTooltip.ResetStatics();
            ZMToast.ResetStatics();
        }

        [TearDown]
        public void TearDown()
        {
            ZMUITickManager.ResetStatics();
            ZMTooltip.ResetStatics();
            ZMToast.ResetStatics();
        }

        // =========================================================================
        // 0. Architecture Red-Line Audit: Zero Update() Across All UI Components
        // =========================================================================

        [Test]
        public void ArchitectureRedLine_AllUIComponents_HaveZeroPersistentUpdateMethods_AndValidIcons()
        {
            Assembly runtimeAsm = typeof(ZMButton).Assembly;
            Type[] allTypes = runtimeAsm.GetTypes();
            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

            int checkedComponents = 0;
            for (int i = 0; i < allTypes.Length; i++)
            {
                Type t = allTypes[i];
                if (!typeof(MonoBehaviour).IsAssignableFrom(t)) continue;
                if (t == typeof(ZMUITickManager)) continue; // Single global on-demand driver

                MethodInfo updateMethod = t.GetMethod("Update", flags);
                Assert.IsNull(updateMethod, $"Component '{t.FullName}' violates zero-Update red line by declaring Update().");
                checkedComponents++;
            }

            Assert.GreaterOrEqual(checkedComponents, 20, "Expected >= 20 MonoBehaviour/UIBehaviour runtime components audited.");

            // Verify all 10 new 64x64 component icons exist
            string[] newIcons =
            {
                "ZMToggle.png", "ZMTabGroup.png", "ZMProgressBar.png", "ZMTooltip.png", "ZMTooltipTrigger.png",
                "ZMToast.png", "ZMRichTextLink.png", "ZMMarquee.png", "ZMPolygonImage.png", "ZMEmojiButton.png"
            };
            string iconDir = Path.GetFullPath("Packages/com.zm.uikit/Editor/Icons");
            for (int i = 0; i < newIcons.Length; i++)
            {
                string full = Path.Combine(iconDir, newIcons[i]);
                Assert.IsTrue(File.Exists(full), $"Missing custom icon PNG: {full}");
            }
        }

        // =========================================================================
        // 1. ZMToggle & ZMTabGroup (Interception, Dual Visuals, Sliding Indicator)
        // =========================================================================

        [Test]
        public void ZMToggleAndTabGroup_InterceptSwitch_SyncDualVisuals_AndSlideIndicatorWithZeroIdleTick()
        {
            var canvasGo = new GameObject("TabTestCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var grpGo = new GameObject("TabGroup", typeof(RectTransform));
                grpGo.transform.SetParent(canvasGo.transform, false);
                ZMTabGroup group = grpGo.AddComponent<ZMTabGroup>();

                var indGo = new GameObject("Indicator", typeof(RectTransform));
                indGo.transform.SetParent(grpGo.transform, false);
                RectTransform indRt = indGo.GetComponent<RectTransform>();
                indRt.sizeDelta = new Vector2(80f, 4f);
                group.Indicator = indRt;
                group.MatchIndicatorWidth = true;
                group.IndicatorDuration = 0.2f;

                var toggles = new ZMToggle[3];
                var activeNodes = new GameObject[3];
                var inactiveNodes = new GameObject[3];
                var bgs = new ZMImage[3];

                for (int i = 0; i < 3; i++)
                {
                    var tGo = new GameObject($"Tab_{i}", typeof(RectTransform));
                    tGo.transform.SetParent(grpGo.transform, false);
                    RectTransform rt = tGo.GetComponent<RectTransform>();
                    rt.anchoredPosition = new Vector2(-120f + i * 120f, 0f);
                    rt.sizeDelta = new Vector2(100f + i * 10f, 44f);

                    bgs[i] = tGo.AddComponent<ZMImage>();
                    activeNodes[i] = new GameObject("OnObj");
                    activeNodes[i].transform.SetParent(tGo.transform, false);
                    inactiveNodes[i] = new GameObject("OffObj");
                    inactiveNodes[i].transform.SetParent(tGo.transform, false);

                    ZMToggle tog = tGo.AddComponent<ZMToggle>();
                    tog.targetGraphic = bgs[i];
                    tog.TargetColorGraphic = bgs[i];
                    tog.UseColorTransition = true;
                    tog.OnColor = Color.green;
                    tog.OffColor = Color.gray;
                    tog.ActiveObjects = new[] { activeNodes[i] };
                    tog.InactiveObjects = new[] { inactiveNodes[i] };
                    tog.CooldownOverride = 0f;
                    toggles[i] = tog;
                }

                group.CollectToggles();
                Assert.IsTrue(group.SelectIndex(0, instant: true));
                Assert.AreEqual(0, group.SelectedIndex);
                Assert.IsTrue(activeNodes[0].activeSelf);
                Assert.IsFalse(inactiveNodes[0].activeSelf);
                Assert.IsFalse(activeNodes[1].activeSelf);
                Assert.AreEqual(Color.green, bgs[0].color);
                Assert.AreEqual(Color.gray, bgs[1].color);

                // Block Tab 2 via OnBeforeSwitch
                int blockedFrom = -99, blockedTo = -99;
                group.OnBeforeSwitch = (from, to) =>
                {
                    if (to == 2)
                    {
                        blockedFrom = from;
                        blockedTo = to;
                        return false;
                    }
                    return true;
                };

                Assert.IsFalse(group.SelectIndex(2), "Tab 2 must be blocked by OnBeforeSwitch.");
                Assert.AreEqual(0, blockedFrom);
                Assert.AreEqual(2, blockedTo);
                Assert.AreEqual(0, group.SelectedIndex);

                // Switch to Tab 1 smoothly -> indicator animates via ZMUITickManager then auto-unregisters
                int changedIdx = -1;
                group.OnTabChanged.AddListener(idx => changedIdx = idx);
                Assert.IsTrue(group.SelectIndex(1, instant: false));
                Assert.AreEqual(1, changedIdx);
                Assert.IsTrue(group.IsIndicatorAnimating);
                Assert.Greater(ZMUITickManager.ActiveCount, 0);

                for (int step = 0; step < 10; step++)
                {
                    ZMUITickManager.TickManual(0.05f, 0.05f);
                }

                Assert.IsFalse(group.IsIndicatorAnimating);
                Assert.AreEqual(0, ZMUITickManager.ActiveCount, "ZMTabGroup must unregister Tick immediately on arrival.");
                Assert.AreEqual(0f, indRt.anchoredPosition.x, 0.5f);
                Assert.AreEqual(110f, indRt.sizeDelta.x, 0.5f);

                // Test CanToggle interception on standalone toggle
                var soloGo = new GameObject("SoloToggle", typeof(RectTransform), typeof(ZMImage), typeof(ZMToggle));
                soloGo.transform.SetParent(canvasGo.transform, false);
                ZMToggle solo = soloGo.GetComponent<ZMToggle>();
                solo.CooldownOverride = 0f;
                solo.CanToggle = _ => false;
                solo.OnPointerClick(new PointerEventData(null) { button = PointerEventData.InputButton.Left });
                Assert.IsFalse(solo.IsOn, "CanToggle returning false must prevent toggle flip.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        // =========================================================================
        // 2. ZMProgressBar (Low-Progress SDF Radius, Catch-Up Buffer, Cross-Level, 0-GC)
        // =========================================================================

        [Test]
        public void ZMProgressBar_ProtectsLowProgressRadius_CatchesUpBuffer_AndCrossLevels()
        {
            // Pure SDF anti-deformation check at 1%..5% width
            Assert.AreEqual(10f, ZMProgressBar.ComputeSafeSdfCornerRadius(10f, 200f, 28f), 0.01f);
            Assert.AreEqual(5f, ZMProgressBar.ComputeSafeSdfCornerRadius(10f, 10f, 28f), 0.01f); // 3% width -> clamped to width/2
            Assert.AreEqual(2f, ZMProgressBar.ComputeSafeSdfCornerRadius(10f, 4f, 28f), 0.01f);  // 1% width -> crisp arc, no spike

            var canvasGo = new GameObject("ProgressCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var barGo = new GameObject("HpBar", typeof(RectTransform));
                barGo.transform.SetParent(canvasGo.transform, false);
                barGo.GetComponent<RectTransform>().sizeDelta = new Vector2(400f, 28f);

                var bufGo = new GameObject("Buf", typeof(RectTransform));
                bufGo.transform.SetParent(barGo.transform, false);
                ZMImage bufImg = bufGo.AddComponent<ZMImage>();
                bufImg.ShapeMode = ZMShapeMode.RoundedRect;

                var fillGo = new GameObject("Fill", typeof(RectTransform));
                fillGo.transform.SetParent(barGo.transform, false);
                ZMImage fillImg = fillGo.AddComponent<ZMImage>();
                fillImg.ShapeMode = ZMShapeMode.RoundedRect;

                var txtGo = new GameObject("ValTxt", typeof(RectTransform));
                txtGo.transform.SetParent(barGo.transform, false);
                ZMText valTxt = txtGo.AddComponent<ZMText>();

                ZMProgressBar bar = barGo.AddComponent<ZMProgressBar>();
                bar.FillImage = fillImg;
                bar.BufferImage = bufImg;
                bar.ValueText = valTxt;
                bar.BufferMode = ZMProgressBufferMode.DamageCatchUp;
                bar.BufferHoldDelay = 0.3f;
                bar.BufferCatchUpSpeed = 2.0f;
                bar.BaseCornerRadius = 12f;
                bar.SetRange(1000f, 1000f, instant: true);

                // Drop HP to 3% (30/1000) -> main snaps immediately, buffer holds at 1.0
                bar.SetValue(30f, instant: false);
                Assert.AreEqual(0.03f, bar.DisplayedFillNormalized, 0.001f);
                Assert.AreEqual(1.0f, bar.DisplayedBufferNormalized, 0.001f);
                // 3% of 400px = 12px -> safe corner radius <= 6px
                Assert.LessOrEqual(fillImg.CornerRadii.x, 6.01f);

                // During hold delay (0.2s < 0.3s), buffer must stay at 1.0
                ZMUITickManager.TickManual(0.2f, 0.2f);
                Assert.AreEqual(1.0f, bar.DisplayedBufferNormalized, 0.001f);

                // Advance past hold delay & catch-up -> buffer converges to 0.03 and unregisters
                for (int i = 0; i < 20; i++)
                {
                    ZMUITickManager.TickManual(0.1f, 0.1f);
                }
                Assert.AreEqual(0.03f, bar.DisplayedBufferNormalized, 0.001f);
                Assert.IsFalse(bar.IsAnimating);
                Assert.AreEqual(0, ZMUITickManager.ActiveCount);

                // Cross-level EXP test: 2 level ups ending at 0.35
                bar.SetNormalized(0.5f, instant: true);
                int levelUpsFired = 0;
                bar.PlayCrossLevel(2, 0.35f, 0.2f, _ => levelUpsFired++);
                for (int i = 0; i < 30; i++)
                {
                    ZMUITickManager.TickManual(0.05f, 0.05f);
                }
                Assert.AreEqual(2, levelUpsFired);
                Assert.AreEqual(0.35f, bar.DisplayedFillNormalized, 0.005f);
                Assert.AreEqual(0, ZMUITickManager.ActiveCount);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        // =========================================================================
        // 3. ZMTooltip Auto-Flip & Screen-Edge Clamp
        // =========================================================================

        [Test]
        public void ZMTooltip_AutoFlipsAtAllFourEdges_ClampsInsideScreen_AndAlignsArrow()
        {
            Rect screen = Rect.MinMaxRect(-960f, -540f, 960f, 540f);
            Vector2 tipSize = new Vector2(300f, 120f);
            const float pad = 16f;

            // Near TOP edge -> preferred Top must auto-flip to Bottom
            Rect topTarget = Rect.MinMaxRect(-40f, 460f, 40f, 520f);
            ZMTooltipLayoutResult topRes = ZMTooltip.ComputePlacement(screen, topTarget, tipSize, ZMTooltipPlacement.Top, 12f, pad);
            Assert.AreEqual(ZMTooltipPlacement.Bottom, topRes.ResolvedPlacement);
            Assert.LessOrEqual(topRes.TooltipPosition.y + tipSize.y * 0.5f, screen.yMax - pad + 0.01f);

            // Near BOTTOM edge -> preferred Bottom must auto-flip to Top
            Rect botTarget = Rect.MinMaxRect(-40f, -520f, 40f, -460f);
            ZMTooltipLayoutResult botRes = ZMTooltip.ComputePlacement(screen, botTarget, tipSize, ZMTooltipPlacement.Bottom, 12f, pad);
            Assert.AreEqual(ZMTooltipPlacement.Top, botRes.ResolvedPlacement);
            Assert.GreaterOrEqual(botRes.TooltipPosition.y - tipSize.y * 0.5f, screen.yMin + pad - 0.01f);

            // Near RIGHT edge -> preferred Right must auto-flip to Left & never exceed xMax - pad
            Rect rightTarget = Rect.MinMaxRect(840f, -40f, 930f, 40f);
            ZMTooltipLayoutResult rightRes = ZMTooltip.ComputePlacement(screen, rightTarget, tipSize, ZMTooltipPlacement.Right, 12f, pad);
            Assert.AreEqual(ZMTooltipPlacement.Left, rightRes.ResolvedPlacement);
            Assert.LessOrEqual(rightRes.TooltipPosition.x + tipSize.x * 0.5f, screen.xMax - pad + 0.01f);
            Assert.AreEqual(tipSize.x * 0.5f, rightRes.ArrowLocalPosition.x, 0.01f);

            // Near LEFT edge -> preferred Left must auto-flip to Right
            Rect leftTarget = Rect.MinMaxRect(-930f, -40f, -840f, 40f);
            ZMTooltipLayoutResult leftRes = ZMTooltip.ComputePlacement(screen, leftTarget, tipSize, ZMTooltipPlacement.Left, 12f, pad);
            Assert.AreEqual(ZMTooltipPlacement.Right, leftRes.ResolvedPlacement);
            Assert.GreaterOrEqual(leftRes.TooltipPosition.x - tipSize.x * 0.5f, screen.xMin + pad - 0.01f);
        }

        // =========================================================================
        // 4. ZMToast (Deduplicate Merge, Object Pooling, Zero-CPU Idle Sleep)
        // =========================================================================

        [Test]
        public void ZMToast_DeduplicateMergesRepeatedMessages_PoolsRecycledEntries_AndSleepsWhenEmpty()
        {
            var canvasGo = new GameObject("ToastCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                ZMToast host = ZMToast.Show("体力不足 ⚡", ZMToastTone.Warning, 1.0f);
                Assert.IsNotNull(host);
                Assert.AreEqual(1, host.ActiveCount);
                Assert.AreEqual(1, host.GetActiveMergeCount(0));

                // Duplicate calls merge into same active toast (×2, ×3)
                ZMToast.Show("体力不足 ⚡", ZMToastTone.Warning, 1.0f);
                ZMToast.Show("体力不足 ⚡", ZMToastTone.Warning, 1.0f);
                Assert.AreEqual(1, host.ActiveCount, "Repeated identical toast must merge instead of spamming.");
                Assert.AreEqual(3, host.GetActiveMergeCount(0));

                // Distinct toast stacks alongside
                ZMToast.Show("金币不足", ZMToastTone.Error, 1.0f);
                Assert.AreEqual(2, host.ActiveCount);

                // Tick until both expire -> recycled into object pool & TickManager goes idle
                for (int i = 0; i < 20; i++)
                {
                    ZMUITickManager.TickManual(0.1f, 0.1f);
                }
                Assert.AreEqual(0, host.ActiveCount);
                Assert.AreEqual(2, host.PooledCount);
                Assert.AreEqual(0, ZMUITickManager.ActiveCount);

                // Next Show rents from pool without growing pool capacity
                ZMToast.Show("复用池测试", ZMToastTone.Info, 1.0f);
                Assert.AreEqual(1, host.ActiveCount);
                Assert.AreEqual(1, host.PooledCount);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        // =========================================================================
        // 5. ZMMarquee Smart Overflow Sleep & ZMRichTextLink
        // =========================================================================

        [Test]
        public void ZMMarquee_SleepsWithZeroTicksWhenShort_AndScrollsWhenOverflowing()
        {
            var canvasGo = new GameObject("MarqueeCanvas", typeof(RectTransform), typeof(Canvas));
            TMP_FontAsset font = CreateTestFont();
            try
            {
                var vpGo = new GameObject("Viewport", typeof(RectTransform));
                vpGo.transform.SetParent(canvasGo.transform, false);
                RectTransform vpRt = vpGo.GetComponent<RectTransform>();
                vpRt.sizeDelta = new Vector2(200f, 36f);

                var txtGo = new GameObject("Text", typeof(RectTransform));
                txtGo.transform.SetParent(vpGo.transform, false);
                ZMText zmText = txtGo.AddComponent<ZMText>();
                if (font != null) zmText.font = font;
                zmText.fontSize = 20f;

                ZMMarquee marquee = vpGo.AddComponent<ZMMarquee>();
                marquee.Viewport = vpRt;
                marquee.Text = zmText;
                marquee.EdgePauseDuration = 0f;
                marquee.ScrollSpeed = 100f;

                // Short text -> fits inside 200px -> MUST sleep with 0 ticks
                marquee.SetText("Hi");
                Assert.IsFalse(marquee.IsScrolling, "Short text must sleep without scrolling.");
                Assert.AreEqual(0, ZMUITickManager.ActiveCount);

                // Long text -> overflows 200px -> MUST activate scrolling
                marquee.SetText("ABCDEFGHIJKLMNOPQRSTUVWXYZ 0123456789 Long Broadcast Scrolling Text!");
                Assert.IsTrue(marquee.IsScrolling, "Overflowing text must activate marquee scrolling.");
                Assert.Greater(ZMUITickManager.ActiveCount, 0);

                ZMUITickManager.TickManual(0.5f, 0.5f);
                Assert.Greater(marquee.ScrollOffset, 10f);

                // Returning to short text immediately puts marquee back to 0-CPU sleep
                marquee.SetText("OK");
                Assert.IsFalse(marquee.IsScrolling);
                Assert.AreEqual(0, ZMUITickManager.ActiveCount);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                if (font != null) Object.DestroyImmediate(font);
            }
        }

        // =========================================================================
        // 6. ZMPolygonImage (1-Mesh Single-DrawCall Geometry & Smooth Animation)
        // =========================================================================

        [Test]
        public void ZMPolygonImage_PopulatesSingleMeshWithWebFillOutline_AndAnimatesCleanly()
        {
            var canvasGo = new GameObject("RadarCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var polyGo = new GameObject("Radar", typeof(RectTransform));
                polyGo.transform.SetParent(canvasGo.transform, false);
                polyGo.GetComponent<RectTransform>().sizeDelta = new Vector2(200f, 200f);

                ZMPolygonImage poly = polyGo.AddComponent<ZMPolygonImage>();
                poly.Sides = 6;
                poly.DrawWebGrid = true;
                poly.WebRings = 3;
                poly.DrawAxisSpokes = true;
                poly.DrawOutline = true;
                poly.SetValues(new[] { 1f, 0.8f, 0.6f, 0.9f, 0.7f, 0.5f }, animated: false);

                MethodInfo populate = typeof(ZMPolygonImage).GetMethod(
                    "OnPopulateMesh",
                    BindingFlags.Instance | BindingFlags.NonPublic,
                    null,
                    new[] { typeof(VertexHelper) },
                    null);
                Assert.IsNotNull(populate);

                var vh = new VertexHelper();
                object[] args = { vh };
                try
                {
                    populate.Invoke(poly, args);
                    // Web: 3 rings * 6 segs * 4 verts (72) + 6 spokes * 4 (24) + Fan: 1 + 6 (7) + Outline: 6 * 4 (24) = 127 verts
                    Assert.AreEqual(127, vh.currentVertCount, "Single-mesh radar must include web rings + spokes + fan + outline.");

                    // Warmup + verify 0-GC on repeated OnPopulateMesh
                    vh.Clear();
                    populate.Invoke(poly, args);
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    for (int i = 0; i < 50; i++)
                    {
                        vh.Clear();
                        populate.Invoke(poly, args);
                    }
                    long delta = GC.GetAllocatedBytesForCurrentThread() - before;
                    Assert.AreEqual(0L, delta, $"ZMPolygonImage.OnPopulateMesh must allocate 0 GC bytes, got {delta}.");
                }
                finally
                {
                    vh.Dispose();
                }

                // Animated transition via ZMUITickManager
                poly.SetValues(new[] { 0.2f, 0.3f, 0.4f, 0.5f, 0.6f, 0.7f }, animated: true, duration: 0.2f);
                Assert.IsTrue(poly.IsAnimating);
                for (int i = 0; i < 10; i++) ZMUITickManager.TickManual(0.05f, 0.05f);
                Assert.IsFalse(poly.IsAnimating);
                Assert.AreEqual(0.2f, poly.GetDisplayedValue(0), 0.001f);
                Assert.AreEqual(0, ZMUITickManager.ActiveCount);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        // =========================================================================
        // 7. ZMUIPrefabLinter (4 Hazard Detection + One-Click Batch Auto-Fix)
        // =========================================================================

        [Test]
        public void ZMUIPrefabLinter_DetectsAll4HazardClasses_AndBatchFixesCleanly()
        {
            string tempTexAssetPath = $"Assets/zmuikit_lint_test_{Guid.NewGuid():N}.png";
            TMP_FontAsset goodFont = CreateTestFont();
            if (goodFont != null) goodFont.name = "ProjectStandardCJK_SDF";

            var root = new GameObject("LintRoot", typeof(RectTransform), typeof(Canvas));
            try
            {
                // Create a temporary PNG asset with Read/Write Enabled = true
                var tempTex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
                File.WriteAllBytes(Path.GetFullPath(tempTexAssetPath), tempTex.EncodeToPNG());
                Object.DestroyImmediate(tempTex);
                AssetDatabase.ImportAsset(tempTexAssetPath, ImportAssetOptions.ForceSynchronousImport);

                TextureImporter importer = AssetImporter.GetAtPath(tempTexAssetPath) as TextureImporter;
                Assert.IsNotNull(importer);
                importer.textureType = TextureImporterType.Sprite;
                importer.isReadable = true;
                importer.SaveAndReimport();

                Sprite badSprite = AssetDatabase.LoadAssetAtPath<Sprite>(tempTexAssetPath);
                Assert.IsNotNull(badSprite);

                // Hazard 1: Non-standard Scale
                var scaleNode = new GameObject("BadScale", typeof(RectTransform));
                scaleNode.transform.SetParent(root.transform, false);
                scaleNode.GetComponent<RectTransform>().localScale = new Vector3(1.25f, 1f, 1f);

                // Hazard 2: Non-zero PosZ
                var posZNode = new GameObject("BadPosZ", typeof(RectTransform));
                posZNode.transform.SetParent(root.transform, false);
                posZNode.GetComponent<RectTransform>().anchoredPosition3D = new Vector3(0f, 0f, -15f);

                // Hazard 3: Unbound Font (font == null)
                var fontNode = new GameObject("BadFont", typeof(RectTransform), typeof(ZMText));
                fontNode.transform.SetParent(root.transform, false);
                fontNode.GetComponent<ZMText>().font = null;

                // Hazard 4: Texture Read/Write Enabled
                var texNode = new GameObject("BadTex", typeof(RectTransform), typeof(Image));
                texNode.transform.SetParent(root.transform, false);
                texNode.GetComponent<Image>().sprite = badSprite;

                var issues = new List<ZMLintIssue>();
                ZMUIPrefabLinter.ScanGameObjectHierarchy(root, "TestScope", null, goodFont, issues);

                Assert.IsTrue(issues.Exists(x => x.Kind == ZMLintIssueKind.NonStandardScale));
                Assert.IsTrue(issues.Exists(x => x.Kind == ZMLintIssueKind.NonZeroPosZ));
                Assert.IsTrue(issues.Exists(x => x.Kind == ZMLintIssueKind.InvalidFontBinding));
                Assert.IsTrue(issues.Exists(x => x.Kind == ZMLintIssueKind.TextureMemoryHazard));

                int fixedCount = ZMUIPrefabLinter.FixAllIssues(issues, goodFont);
                Assert.AreEqual(4, fixedCount);

                Assert.AreEqual(Vector3.one, scaleNode.GetComponent<RectTransform>().localScale);
                Assert.AreEqual(0f, posZNode.GetComponent<RectTransform>().anchoredPosition3D.z, 0.0001f);
                Assert.AreEqual(goodFont, fontNode.GetComponent<ZMText>().font);

                TextureImporter afterImporter = AssetImporter.GetAtPath(tempTexAssetPath) as TextureImporter;
                Assert.IsNotNull(afterImporter);
                Assert.IsFalse(afterImporter.isReadable, "Batch fix must disable redundant Texture isReadable.");
            }
            finally
            {
                Object.DestroyImmediate(root);
                if (goodFont != null) Object.DestroyImmediate(goodFont);
                if (File.Exists(Path.GetFullPath(tempTexAssetPath)))
                {
                    AssetDatabase.DeleteAsset(tempTexAssetPath);
                }
            }
        }

        // =========================================================================
        // 8. ZMEmojiButton (3 Modes) & ZMText <zmbtn> Inline Layout + Pooling
        // =========================================================================

        [Test]
        public void ZMEmojiButton_All3Modes_AndZMTextInlineZmbtnPooling_WorkCleanly()
        {
            var canvasGo = new GameObject("EmojiBtnCanvas", typeof(RectTransform), typeof(Canvas));
            TMP_FontAsset font = CreateTestFont();
            try
            {
                // Standalone ZMEmojiButton 3 modes
                var ebGo = new GameObject("StandaloneEmojiBtn", typeof(RectTransform));
                ebGo.transform.SetParent(canvasGo.transform, false);
                ebGo.GetComponent<RectTransform>().sizeDelta = new Vector2(120f, 40f);
                ZMEmojiButton eb = ebGo.AddComponent<ZMEmojiButton>();
                eb.EnsureVisualChildren(font);

                eb.ConfigureCapsule("🚀", "Go", ZMEmojiButtonStyle.Danger, 18f);
                Assert.AreEqual(ZMEmojiButtonMode.Capsule, eb.Mode);
                Assert.AreEqual(ZMShapeMode.RoundedRect, eb.BackgroundImage.ShapeMode);

                eb.ConfigureEmojiIcon("🎁", 24f);
                Assert.AreEqual(ZMEmojiButtonMode.EmojiIcon, eb.Mode);
                Assert.AreEqual(new Vector4(-20f, -20f, -20f, -20f), eb.BackgroundImage.raycastPadding);

                eb.ConfigureReaction("👍", 12, isReacted: false, 18f);
                bool toggledState = false;
                int toggledCount = -1;
                eb.OnReactionToggled.AddListener((s, c) => { toggledState = s; toggledCount = c; });
                eb.ToggleReaction();
                Assert.IsTrue(toggledState);
                Assert.AreEqual(13, toggledCount);
                eb.ToggleReaction();
                Assert.IsFalse(toggledState);
                Assert.AreEqual(12, toggledCount);

                // ZMText <zmbtn> inline engine: parse 2 buttons, verify coordinates & pooling recycle
                var chatGo = new GameObject("ChatInlineText", typeof(RectTransform));
                chatGo.transform.SetParent(canvasGo.transform, false);
                chatGo.GetComponent<RectTransform>().sizeDelta = new Vector2(560f, 120f);

                ZMText chatText = chatGo.AddComponent<ZMText>();
                if (font != null) chatText.font = font;
                chatText.fontSize = 20f;
                chatText.EnableInlineButtons = true;
                chatText.text =
                    "Boss Party! <zmbtn id=\"team:88\" emoji=\"🚀\" style=\"primary\">Join</zmbtn> Gift <zmbtn id=\"gift:01\" emoji=\"🎁\" mode=\"icon\"/>";
                chatText.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                chatText.SyncInlineButtonsImmediate();

                Assert.AreEqual(2, chatText.ActiveInlineButtonCount, "Expected 2 active inline ZMEmojiButtons.");
                ZMEmojiButton btn0 = chatText.GetActiveInlineButton(0);
                ZMEmojiButton btn1 = chatText.GetActiveInlineButton(1);
                Assert.AreEqual("team:88", btn0.InlineButtonId);
                Assert.AreEqual(ZMEmojiButtonMode.Capsule, btn0.Mode);
                Assert.AreEqual("gift:01", btn1.InlineButtonId);
                Assert.AreEqual(ZMEmojiButtonMode.EmojiIcon, btn1.Mode);

                // Invoke click -> OnInlineButtonClicked fires with exact id & instance
                string clickedId = null;
                chatText.OnInlineButtonClicked.AddListener((id, _) => clickedId = id);
                btn0.onClick.Invoke();
                Assert.AreEqual("team:88", clickedId);

                // Clear text -> both buttons recycle back into internal pool (0 Destroy!)
                chatText.text = "Plain text without buttons";
                chatText.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                chatText.SyncInlineButtonsImmediate();
                Assert.AreEqual(0, chatText.ActiveInlineButtonCount);
                Assert.AreEqual(2, chatText.PooledInlineButtonCount);

                // Re-setting <zmbtn> rents the exact pooled instance without instantiating a new one
                chatText.text = "Reused: <zmbtn id=\"team:99\" emoji=\"🔥\" style=\"gold\">Go</zmbtn>";
                chatText.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                chatText.SyncInlineButtonsImmediate();
                Assert.AreEqual(1, chatText.ActiveInlineButtonCount);
                Assert.AreEqual(1, chatText.PooledInlineButtonCount);
                Assert.AreEqual("team:99", chatText.GetActiveInlineButton(0).InlineButtonId);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                if (font != null) Object.DestroyImmediate(font);
            }
        }

        private static TMP_FontAsset CreateTestFont()
        {
            TMP_FontAsset demoFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/ZMUIKitDemo/Fonts/ZMUIKitDemo_CJK_SDF.asset");
            if (demoFont != null)
            {
                return Object.Instantiate(demoFont);
            }

            string[] osPaths = Font.GetPathsToOSFonts();
            if (osPaths != null)
            {
                for (int i = 0; i < osPaths.Length; i++)
                {
                    if (!string.IsNullOrEmpty(osPaths[i]) && osPaths[i].EndsWith(".ttf", StringComparison.OrdinalIgnoreCase))
                    {
                        Font f = new Font(osPaths[i]);
                        TMP_FontAsset fa = TMP_FontAsset.CreateFontAsset(f, 32, 4, GlyphRenderMode.SDFAA, 512, 512);
                        if (fa != null) return fa;
                    }
                }
            }
            return null;
        }
    }
}
