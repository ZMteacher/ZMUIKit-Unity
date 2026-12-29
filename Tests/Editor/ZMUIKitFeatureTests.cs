using System;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.Diagnostics;
using ZM.UIKit.Editor;
using Object = UnityEngine.Object;

namespace ZM.UIKit.Tests.Editor
{
    public sealed class ZMUIKitFeatureTests
    {
        private const string TempPrefabPath = "Assets/__ZMUIKit_MigrationTest_Temp.prefab";

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(Path.GetFullPath(TempPrefabPath)))
            {
                AssetDatabase.DeleteAsset(TempPrefabPath);
            }
            ZMEmojiService.ResetStatics();
        }

        // =========================================================================
        // 1. Built-in Lite Emoji Asset & Compliance Tests
        // =========================================================================

        [Test]
        public void EmojiLite_ResourcesAsset_HasPersistedMaterial_Under500KB_AndNoFlags()
        {
            TMP_SpriteAsset spriteAsset = Resources.Load<TMP_SpriteAsset>(ZMEmojiService.DefaultLiteSpriteAssetPath);
            Assert.IsNotNull(spriteAsset, "ZMEmoji_Lite must load from Resources/Emoji/ZMEmoji_Lite.");
            Assert.IsNotNull(spriteAsset.spriteSheet, "ZMEmoji_Lite spriteSheet texture must not be null.");
            Assert.IsNotNull(spriteAsset.material, "ZMEmoji_Lite material must not be null.");
            Assert.AreEqual(spriteAsset.spriteSheet, spriteAsset.material.mainTexture,
                "ZMEmoji_Lite material mainTexture must match spriteSheet.");

            // Verify persisted Material sub-asset inside the .asset file on disk
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(ZMEmojiAtlasBuilder.DefaultLiteSpriteAssetPath);
            bool foundMaterialSubAsset = false;
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is Material)
                {
                    foundMaterialSubAsset = true;
                    break;
                }
            }
            Assert.IsTrue(foundMaterialSubAsset, "ZMEmoji_Lite.asset must contain a persisted Material sub-asset.");

            // Verify PNG size <= 500 KB
            string pngFullPath = Path.GetFullPath(ZMEmojiAtlasBuilder.DefaultLitePngAssetPath);
            Assert.IsTrue(File.Exists(pngFullPath), "ZMEmoji_Lite.png must exist on disk.");
            long pngBytes = new FileInfo(pngFullPath).Length;
            Assert.LessOrEqual(pngBytes, 500 * 1024, $"ZMEmoji_Lite.png must be <= 500 KB, actual={pngBytes} bytes.");

            // Verify emoji count >= 64 and ZERO Regional Indicator flags (U+1F1E6..U+1F1FF)
            Assert.GreaterOrEqual(spriteAsset.spriteCharacterTable.Count, 64);
            for (int i = 0; i < spriteAsset.spriteCharacterTable.Count; i++)
            {
                uint unicode = spriteAsset.spriteCharacterTable[i].unicode;
                Assert.IsFalse(
                    ZMEmojiPreprocessor.IsRegionalIndicatorCodePoint((int)unicode),
                    $"Forbidden Regional Indicator flag U+{unicode:X} found in ZMEmoji_Lite.");
            }

            // Verify key high-frequency emojis exist and preprocessor rewrites to <sprite index=N>
            int[] mustHave = { 0x1F600, 0x1F44D, 0x2764, 0x1F525, 0x1F389 };
            for (int i = 0; i < mustHave.Length; i++)
            {
                Assert.IsTrue(ZMEmojiService.TryGetSpriteIndex(spriteAsset, mustHave[i], out int idx) && idx >= 0,
                    $"Missing expected emoji U+{mustHave[i]:X} in ZMEmoji_Lite.");
            }

            var pre = new ZMEmojiPreprocessor(stripRegionFlags: true, spriteAsset: spriteAsset, rewriteUnicodeToSpriteTags: true);
            string processed = pre.PreprocessText("Hi \U0001F600\U0001F44D\u2764\uFE0F\U0001F525");
            Assert.IsFalse(processed.Contains("\uFE0F"), "VS16 must be stripped.");
            Assert.IsTrue(processed.Contains("<sprite index="), "Known emojis must rewrite to TMP sprite tags.");
        }

        // =========================================================================
        // 2. ZMInput Grapheme Cluster Limit & Keyboard Avoidance Tests
        // =========================================================================

        [Test]
        public void ZMInput_GraphemeClampAndInsert_NeverSplitsSurrogatesOrZwjClusters()
        {
            var go = new GameObject("TestZMInput", typeof(RectTransform), typeof(ZMInput));
            try
            {
                ZMInput input = go.GetComponent<ZMInput>();
                // Mixed English + Chinese + Arabic with diacritic + Surrogate Emoji + Skin Tone + ZWJ Family
                string complex = "Hi中م\u064E\U0001F600\U0001F44D\U0001F3FD\U0001F468\u200D\U0001F469\u200D\U0001F467\u200D\U0001F466!";
                // Visual grapheme count: H(1) i(2) 中(3) مَ(4) 😀(5) 👍🏽(6) 👨‍👩‍👧‍👦(7) !(8)

                input.SafeGraphemeLimit = 0;
                input.SetTextSafe(complex);
                Assert.AreEqual(8, input.GetGraphemeCount());

                for (int limit = 1; limit <= 8; limit++)
                {
                    input.SafeGraphemeLimit = limit;
                    string clamped = input.SanitizeAndClampText(complex);
                    AssertValidUtf16(clamped);
                    Assert.LessOrEqual(ZMEmojiPreprocessor.CountUnits(clamped.AsSpan()), limit);
                }

                // Verify InsertTextAtCaret respects SafeGraphemeLimit without splitting Emoji
                input.SafeGraphemeLimit = 3;
                input.SetTextSafe("A\U0001F600");
                input.stringPosition = input.text.Length;
                input.selectionStringAnchorPosition = input.text.Length;
                input.InsertTextAtCaret("\U0001F525\U0001F389");
                Assert.AreEqual("A\U0001F600\U0001F525", input.text);
                Assert.AreEqual(3, input.GetGraphemeCount());
                AssertValidUtf16(input.text);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ZMInput_ComputeAvoidanceOffsetY_ConvertsScreenOverlapToCanvasUnits()
        {
            // Input bottom at y=200px, keyboard top at y=600px, padding=20px, canvasScale=2.0 -> (620 - 200) / 2 = 210
            float shift = ZMInput.ComputeAvoidanceOffsetY(200f, 600f, 20f, 2f);
            Assert.AreEqual(210f, shift, 0.001f);

            // No overlap when input bottom is above keyboard + padding
            float noShift = ZMInput.ComputeAvoidanceOffsetY(700f, 600f, 20f, 1f);
            Assert.AreEqual(0f, noShift, 0.001f);
        }

        [Test]
        public void ZMInput_ResolveKeyboardHeightWithFallback_HandlesNativeJniAndZeroFallback()
        {
            // 1. Native TouchScreenKeyboard.area wins when valid (e.g. iOS)
            float nativeH = ZMInput.ResolveKeyboardHeightWithFallback(
                keyboardVisible: true,
                nativeKeyboardArea: new Rect(0f, 0f, 1170f, 840f),
                platformMeasuredHeightPx: 500f,
                screenWidth: 1170f,
                screenHeight: 2532f,
                visibleElapsedSeconds: 0.5f);
            Assert.AreEqual(840f, nativeH, 0.001f);

            // 2. Android JNI height wins when TouchScreenKeyboard.area is Rect.zero
            float jniH = ZMInput.ResolveKeyboardHeightWithFallback(
                keyboardVisible: true,
                nativeKeyboardArea: Rect.zero,
                platformMeasuredHeightPx: 540f,
                screenWidth: 2400f,
                screenHeight: 1080f,
                visibleElapsedSeconds: 0.05f);
            Assert.AreEqual(540f, jniH, 0.001f);

            // 3. Before grace delay, zero JNI returns 0 (avoids premature jump during IME slide-in)
            float graceH = ZMInput.ResolveKeyboardHeightWithFallback(
                keyboardVisible: true,
                nativeKeyboardArea: Rect.zero,
                platformMeasuredHeightPx: 0f,
                screenWidth: 2400f,
                screenHeight: 1080f,
                visibleElapsedSeconds: 0.05f,
                fallbackDelaySeconds: 0.20f);
            Assert.AreEqual(0f, graceH, 0.001f);

            // 4. After grace delay, landscape falls back to 48% and portrait falls back to 38%
            float landscapeFallback = ZMInput.ResolveKeyboardHeightWithFallback(
                keyboardVisible: true,
                nativeKeyboardArea: Rect.zero,
                platformMeasuredHeightPx: 0f,
                screenWidth: 2400f,
                screenHeight: 1080f,
                visibleElapsedSeconds: 0.25f,
                fallbackDelaySeconds: 0.20f);
            Assert.AreEqual(1080f * 0.48f, landscapeFallback, 0.01f);

            float portraitFallback = ZMInput.ResolveKeyboardHeightWithFallback(
                keyboardVisible: true,
                nativeKeyboardArea: Rect.zero,
                platformMeasuredHeightPx: 0f,
                screenWidth: 1080f,
                screenHeight: 2400f,
                visibleElapsedSeconds: 0.25f,
                fallbackDelaySeconds: 0.20f);
            Assert.AreEqual(2400f * 0.38f, portraitFallback, 0.01f);

            // 5. Keyboard closed & JNI 0 returns 0
            float closedH = ZMInput.ResolveKeyboardHeightWithFallback(
                keyboardVisible: false,
                nativeKeyboardArea: Rect.zero,
                platformMeasuredHeightPx: 0f,
                screenWidth: 2400f,
                screenHeight: 1080f,
                visibleElapsedSeconds: 1.0f);
            Assert.AreEqual(0f, closedH, 0.001f);

            // 6. Reliable platform measurement (e.g. Android JNI WindowInsets succeeded) reporting 0
            // must NEVER trigger 48%/38% Tier 3 fake fallback even when keyboardVisible stays true
            // (regression for IME down-arrow dismiss locking panel in mid-air).
            float reliableZeroLandscape = ZMInput.ResolveKeyboardHeightWithFallback(
                keyboardVisible: true,
                nativeKeyboardArea: Rect.zero,
                platformMeasuredHeightPx: 0f,
                screenWidth: 2400f,
                screenHeight: 1080f,
                visibleElapsedSeconds: 2.0f,
                fallbackDelaySeconds: 0.20f,
                platformMeasurementReliable: true);
            Assert.AreEqual(0f, reliableZeroLandscape, 0.001f,
                "Reliable JNI 0px must never be overridden by 48% landscape fallback.");

            float reliableZeroPortrait = ZMInput.ResolveKeyboardHeightWithFallback(
                keyboardVisible: true,
                nativeKeyboardArea: Rect.zero,
                platformMeasuredHeightPx: 0f,
                screenWidth: 1080f,
                screenHeight: 2400f,
                visibleElapsedSeconds: 2.0f,
                fallbackDelaySeconds: 0.20f,
                platformMeasurementReliable: true);
            Assert.AreEqual(0f, reliableZeroPortrait, 0.001f,
                "Reliable JNI 0px must never be overridden by 38% portrait fallback.");
        }

        [Test]
        public void ZMInput_IosDockedAndIpadFloatingKeyboardRect_ComputesAccurate2DOcclusion()
        {
            // 1. iPhone portrait docked keyboard (top-left TouchScreenKeyboard.area origin: y = 2532 - 840 = 1692)
            Rect iphoneTopLeftArea = new Rect(0f, 1692f, 1170f, 840f);
            Rect iphoneBottomLeft = ZMInput.NormalizeNativeKeyboardAreaToScreenRect(
                iphoneTopLeftArea,
                screenWidth: 1170f,
                screenHeight: 2532f,
                areaUsesTopLeftOrigin: true);
            Assert.AreEqual(0f, iphoneBottomLeft.yMin, 0.01f);
            Assert.AreEqual(840f, iphoneBottomLeft.yMax, 0.01f);

            // Also verify bottom-left docked origin normalizes identically
            Rect iphoneAlreadyBottomLeft = ZMInput.NormalizeNativeKeyboardAreaToScreenRect(
                new Rect(0f, 0f, 1170f, 840f),
                screenWidth: 1170f,
                screenHeight: 2532f,
                areaUsesTopLeftOrigin: true);
            Assert.AreEqual(0f, iphoneAlreadyBottomLeft.yMin, 0.01f);
            Assert.AreEqual(840f, iphoneAlreadyBottomLeft.yMax, 0.01f);

            Rect iphoneInput = new Rect(100f, 140f, 970f, 110f);
            float iphoneShift = ZMInput.ComputeAvoidanceOffsetYForKeyboardRect(
                iphoneInput,
                iphoneBottomLeft,
                extraPadding: 16f,
                canvasScaleFactor: 2f,
                screenHeight: 2532f);
            // (840 + 16 - 140) / 2 = 358
            Assert.AreEqual(358f, iphoneShift, 0.01f);

            // 2. iPad landscape (2388 x 1668) floating keyboard on the LEFT side:
            // right-side input must NOT be pushed upward (zero horizontal overlap).
            Rect ipadRightInput = new Rect(1280f, 160f, 920f, 90f);
            Rect ipadFloatingLeftArea = new Rect(80f, 920f, 640f, 520f); // top-left -> bottom-left y=[228..748]
            Rect ipadFloatingLeftBl = ZMInput.NormalizeNativeKeyboardAreaToScreenRect(
                ipadFloatingLeftArea,
                screenWidth: 2388f,
                screenHeight: 1668f,
                areaUsesTopLeftOrigin: true);
            Assert.AreEqual(228f, ipadFloatingLeftBl.yMin, 0.01f);
            Assert.AreEqual(748f, ipadFloatingLeftBl.yMax, 0.01f);

            float noShiftLeftFloat = ZMInput.ComputeAvoidanceOffsetYForKeyboardRect(
                ipadRightInput,
                ipadFloatingLeftBl,
                extraPadding: 16f,
                canvasScaleFactor: 1f,
                screenHeight: 1668f);
            Assert.AreEqual(0f, noShiftLeftFloat, 0.001f,
                "iPad floating keyboard on the opposite side must not push the input.");

            // 3. iPad floating keyboard dragged over the RIGHT-side input -> exact overlap push-up
            Rect ipadFloatingOverRight = ZMInput.NormalizeNativeKeyboardAreaToScreenRect(
                new Rect(1320f, 960f, 640f, 520f), // bottom-left y=[188..708]
                screenWidth: 2388f,
                screenHeight: 1668f,
                areaUsesTopLeftOrigin: true);
            float overlapFloatShift = ZMInput.ComputeAvoidanceOffsetYForKeyboardRect(
                ipadRightInput,
                ipadFloatingOverRight,
                extraPadding: 16f,
                canvasScaleFactor: 1f,
                screenHeight: 1668f);
            // (708 + 16) - 160 = 564
            Assert.AreEqual(564f, overlapFloatShift, 0.01f);

            // 4. iPad floating keyboard placed ABOVE the right-side input -> does not occlude input -> 0 shift
            Rect ipadFloatingAboveRight = ZMInput.NormalizeNativeKeyboardAreaToScreenRect(
                new Rect(1320f, 120f, 640f, 520f), // bottom-left y=[1028..1548], strictly above input yMax=250
                screenWidth: 2388f,
                screenHeight: 1668f,
                areaUsesTopLeftOrigin: true);
            float noShiftAboveFloat = ZMInput.ComputeAvoidanceOffsetYForKeyboardRect(
                ipadRightInput,
                ipadFloatingAboveRight,
                extraPadding: 16f,
                canvasScaleFactor: 1f,
                screenHeight: 1668f);
            Assert.AreEqual(0f, noShiftAboveFloat, 0.001f,
                "iPad floating keyboard strictly above the input must not push the input.");
        }

        [Test]
        public void ZMInput_ResolveSafeAvoidanceTarget_EscapesLayoutGroupAndRectMask2D()
        {
            var canvasGo = new GameObject("AvoidCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var panelGo = new GameObject("DialogPanel", typeof(RectTransform));
                panelGo.transform.SetParent(canvasGo.transform, false);

                var scrollGo = new GameObject("ScrollView", typeof(RectTransform), typeof(ScrollRect));
                scrollGo.transform.SetParent(panelGo.transform, false);

                var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
                viewportGo.transform.SetParent(scrollGo.transform, false);

                var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
                contentGo.transform.SetParent(viewportGo.transform, false);

                var rowGo = new GameObject("InputRow", typeof(RectTransform));
                rowGo.transform.SetParent(contentGo.transform, false);

                var inputGo = new GameObject("Input", typeof(RectTransform), typeof(ZMInput));
                inputGo.transform.SetParent(rowGo.transform, false);

                // Null configuredTarget must climb above VerticalLayoutGroup, RectMask2D, and ScrollRect (never root Canvas)
                RectTransform autoResolved = ZMInput.ResolveSafeAvoidanceTarget(null, inputGo.transform);
                Assert.AreSame(scrollGo.GetComponent<RectTransform>(), autoResolved,
                    "Auto-resolved avoidance target must climb above LayoutGroup and RectMask2D to the movable container.");

                // Explicit target directly inside VerticalLayoutGroup must climb to the LayoutGroup container itself
                RectTransform climbedFromLayout = ZMInput.ResolveSafeAvoidanceTarget(
                    rowGo.GetComponent<RectTransform>(),
                    inputGo.transform);
                Assert.AreSame(contentGo.GetComponent<RectTransform>(), climbedFromLayout,
                    "Configured target managed by a parent LayoutGroup must climb to avoid LayoutRebuilder snap-back.");

                // Explicit safe panel target must be honored directly
                RectTransform explicitPanel = ZMInput.ResolveSafeAvoidanceTarget(
                    panelGo.GetComponent<RectTransform>(),
                    inputGo.transform);
                Assert.AreSame(panelGo.GetComponent<RectTransform>(), explicitPanel);

                // Root Canvas itself must never be shifted
                Assert.IsNull(ZMInput.ResolveSafeAvoidanceTarget(canvasGo.GetComponent<RectTransform>(), inputGo.transform));
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        // =========================================================================
        // 3. Lossless Migration Wizard Tests
        // =========================================================================

        [Test]
        public void Migrator_UpgradesNativeComponentsLosslessly_PreservingRefsAndOnClick()
        {
            bool prevIgnoreLogs = LogAssert.ignoreFailingMessages;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                // Unity's Prefab preview renderer logs a graphics-device error under -nographics batchmode.
                LogAssert.ignoreFailingMessages = true;
            }

            try
            {
                var root = new GameObject("LegacyPanel", typeof(RectTransform));
                try
                {
                    var holder = root.AddComponent<ZMMigrationRefHolder>();

                    var btnGo = new GameObject("ConfirmBtn", typeof(RectTransform));
                    btnGo.transform.SetParent(root.transform, false);
                    Image img = btnGo.AddComponent<Image>();
                    img.color = Color.cyan;
                    Button btn = btnGo.AddComponent<Button>();
                    btn.targetGraphic = img;

                    var labelGo = new GameObject("Label", typeof(RectTransform));
                    labelGo.transform.SetParent(btnGo.transform, false);
                    TextMeshProUGUI tmp = labelGo.AddComponent<TextMeshProUGUI>();
                    tmp.text = "Confirm";
                    tmp.fontSize = 30f;

                    holder.TargetButton = btn;
                    holder.TargetImage = img;
                    holder.TargetText = tmp;

                    // Wire a real persistent Button.onClick listener
                    UnityEventTools.AddPersistentListener(btn.onClick, holder.OnButtonClicked);

                    PrefabUtility.SaveAsPrefabAsset(root, TempPrefabPath);
                }
                finally
                {
                    Object.DestroyImmediate(root);
                }

                var options = new ZMMigrationOptions();

                // Step A: Dry-Run must detect all 3 components without modifying the file
                ZMMigrationAssetReport dryReport = ZMUIKitMigrator.MigrateAssetFile(TempPrefabPath, options, dryRun: true);
                Assert.AreEqual(1, dryReport.ButtonCount);
                Assert.AreEqual(1, dryReport.ImageCount);
                Assert.AreEqual(1, dryReport.TmpTextCount);
                Assert.IsFalse(dryReport.Modified);

                // Step B: Execute real lossless migration
                ZMMigrationAssetReport execReport = ZMUIKitMigrator.MigrateAssetFile(TempPrefabPath, options, dryRun: false);
                Assert.IsTrue(execReport.Modified);

                // Step C: Reload migrated Prefab from disk and verify types, references, fields, and onClick
                GameObject migrated = AssetDatabase.LoadAssetAtPath<GameObject>(TempPrefabPath);
                Assert.IsNotNull(migrated);

                ZMMigrationRefHolder reloadedHolder = migrated.GetComponent<ZMMigrationRefHolder>();
                Assert.IsNotNull(reloadedHolder);

                ZMButton zmButton = migrated.GetComponentInChildren<ZMButton>(true);
                ZMImage zmImage = migrated.GetComponentInChildren<ZMImage>(true);
                ZMText zmText = migrated.GetComponentInChildren<ZMText>(true);

                Assert.IsNotNull(zmButton, "Button must be upgraded to ZMButton.");
                Assert.IsNotNull(zmImage, "Image must be upgraded to ZMImage.");
                Assert.IsNotNull(zmText, "TextMeshProUGUI must be upgraded to ZMText.");

                Assert.AreSame(zmButton, reloadedHolder.TargetButton, "External Button reference must survive intact.");
                Assert.AreSame(zmImage, reloadedHolder.TargetImage, "External Image reference must survive intact.");
                Assert.AreSame(zmText, reloadedHolder.TargetText, "External TextMeshProUGUI reference must survive intact.");

                Assert.AreEqual(Color.cyan, zmImage.color, "Image color property must be preserved.");
                Assert.AreEqual("Confirm", zmText.text, "TMP text property must be preserved.");
                Assert.AreEqual(30f, zmText.fontSize, 0.01f, "TMP fontSize property must be preserved.");

                Assert.AreEqual(1, zmButton.onClick.GetPersistentEventCount(),
                    "Persistent Button.onClick listener count must be preserved.");
                Assert.AreSame(reloadedHolder, zmButton.onClick.GetPersistentTarget(0),
                    "Persistent onClick target object must be preserved.");
                Assert.AreEqual("OnButtonClicked", zmButton.onClick.GetPersistentMethodName(0),
                    "Persistent onClick method name must be preserved.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = prevIgnoreLogs;
            }
        }

        // =========================================================================
        // 4. ZMUIProfiler Diagnostics Tests (Raycast Audit + Batch/Overdraw)
        // =========================================================================

        [Test]
        public void Profiler_IdentifiesRedundantRaycastsAndBatchBreakReasons()
        {
            var canvasGo = new GameObject("ProfilerTestCanvas", typeof(RectTransform), typeof(Canvas));
            Texture2D texA = new Texture2D(4, 4);
            Texture2D texB = new Texture2D(4, 4);
            Material customMat = new Material(Shader.Find("UI/Default"));

            try
            {
                Canvas canvas = canvasGo.GetComponent<Canvas>();

                // 1. Valid interactive button graphic
                var validBtnGo = new GameObject("ValidBtn", typeof(RectTransform));
                validBtnGo.transform.SetParent(canvasGo.transform, false);
                ZMImage btnImg = validBtnGo.AddComponent<ZMImage>();
                btnImg.raycastTarget = true;
                btnImg.rectTransform.sizeDelta = new Vector2(100f, 100f);
                ZMButton btn = validBtnGo.AddComponent<ZMButton>();
                btn.targetGraphic = btnImg;

                // 2. Redundant non-interactive decorative image with raycastTarget = true + overlapping bounds + custom material & non-zero Z
                var decoGo = new GameObject("RedundantDeco", typeof(RectTransform));
                decoGo.transform.SetParent(canvasGo.transform, false);
                RawImage decoImg = decoGo.AddComponent<RawImage>();
                decoImg.raycastTarget = true;
                decoImg.texture = texA;
                decoImg.material = customMat;
                decoImg.rectTransform.sizeDelta = new Vector2(100f, 100f);
                decoImg.rectTransform.localPosition = new Vector3(0f, 0f, 5f);

                // 3. Another decorative RawImage with different texture (triggers TextureMismatch + MaterialMismatch)
                var deco2Go = new GameObject("DiffTexDeco", typeof(RectTransform));
                deco2Go.transform.SetParent(canvasGo.transform, false);
                RawImage decoImg2 = deco2Go.AddComponent<RawImage>();
                decoImg2.raycastTarget = false;
                decoImg2.texture = texB;
                decoImg2.rectTransform.sizeDelta = new Vector2(100f, 100f);

                Assert.AreEqual(ZMRaycastStatus.ValidInteractive, ZMUIRaycastAnalyzer.ClassifyGraphic(btnImg));
                Assert.AreEqual(ZMRaycastStatus.RedundantWarning, ZMUIRaycastAnalyzer.ClassifyGraphic(decoImg));
                Assert.AreEqual(ZMRaycastStatus.Disabled, ZMUIRaycastAnalyzer.ClassifyGraphic(decoImg2));

                ZMCanvasAnalysisReport report = ZMCanvasBatchAnalyzer.AnalyzeCanvas(canvas);
                Assert.AreEqual(3, report.TotalVisibleGraphics);
                Assert.GreaterOrEqual(report.EstimatedBatchCount, 2);
                Assert.GreaterOrEqual(report.BatchBreaks.Count, 2);

                ZMBatchBreakReason combinedReasons = ZMBatchBreakReason.None;
                for (int i = 0; i < report.BatchBreaks.Count; i++)
                {
                    combinedReasons |= report.BatchBreaks[i].Reasons;
                }

                Assert.IsTrue((combinedReasons & ZMBatchBreakReason.MaterialMismatch) != 0,
                    "Expected MaterialMismatch batch break.");
                Assert.IsTrue((combinedReasons & ZMBatchBreakReason.TextureMismatch) != 0,
                    "Expected TextureMismatch batch break.");
                Assert.IsTrue((combinedReasons & ZMBatchBreakReason.NonZeroLocalZ) != 0,
                    "Expected NonZeroLocalZ batch break.");

                Assert.GreaterOrEqual(report.OverdrawHotspots.Count, 1);
                Assert.GreaterOrEqual(report.OverdrawHotspots[0].OverlapCount, 2,
                    "Overlapping graphics must report Overdraw overlap count.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(texA);
                Object.DestroyImmediate(texB);
                Object.DestroyImmediate(customMat);
            }
        }

        private static void AssertValidUtf16(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]))
                {
                    Assert.IsTrue(i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]),
                        $"Orphaned high surrogate at index {i}");
                    i++;
                }
                else
                {
                    Assert.IsFalse(char.IsLowSurrogate(s[i]),
                        $"Orphaned low surrogate at index {i}");
                }
            }
        }
    }
}
