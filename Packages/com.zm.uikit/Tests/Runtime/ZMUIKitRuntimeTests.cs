using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.Diagnostics;
using Object = UnityEngine.Object;

namespace ZM.UIKit.Tests
{
    public sealed class ZMUIKitRuntimeTests
    {
        [Test]
        public void ZMImage_DifferentSdfParameters_ShareSinglePooledMaterial()
        {
            var root = new GameObject("TestCanvas", typeof(Canvas));
            try
            {
                var goA = new GameObject("ImgA", typeof(RectTransform), typeof(ZMImage));
                goA.transform.SetParent(root.transform, false);
                ZMImage imgA = goA.GetComponent<ZMImage>();
                imgA.ShapeMode = ZMShapeMode.RoundedRect;
                imgA.SetCornerRadii(12f);
                imgA.GrayscaleWeight = 0.25f;

                var goB = new GameObject("ImgB", typeof(RectTransform), typeof(ZMImage));
                goB.transform.SetParent(root.transform, false);
                ZMImage imgB = goB.GetComponent<ZMImage>();
                imgB.ShapeMode = ZMShapeMode.Circle;
                imgB.SetOutline(3f, Color.yellow);
                imgB.GrayscaleWeight = 0.8f;

                Assert.IsNotNull(imgA.defaultMaterial);
                Assert.AreEqual(
                    imgA.defaultMaterial.GetInstanceID(),
                    imgB.defaultMaterial.GetInstanceID(),
                    "ZMImage widgets with distinct SDF radii/outline/grayscale must share a single pooled Material.");
            }
            finally
            {
                Object.DestroyImmediate(root);
                ZMMaterialPool.ClearAll();
            }
        }

        [Test]
        public void ZMText_AutoBindsLiteEmoji_AndRendersSpriteCharacters()
        {
            bool prevIgnoreLogs = LogAssert.ignoreFailingMessages;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                LogAssert.ignoreFailingMessages = true;
            }

            var root = new GameObject("EmojiCanvas", typeof(Canvas));
            Font osFont = null;
            TMP_FontAsset dynamicFont = null;
            TMP_Settings tempTmpSettings = null;
            FieldInfo settingsInstanceField = typeof(TMP_Settings).GetField(
                "s_Instance",
                BindingFlags.Static | BindingFlags.NonPublic);

            try
            {
                if (TMP_Settings.instance == null && settingsInstanceField != null)
                {
                    tempTmpSettings = ScriptableObject.CreateInstance<TMP_Settings>();
                    settingsInstanceField.SetValue(null, tempTmpSettings);
                }

                dynamicFont = CreateTestDynamicFontAsset(out osFont);
                Assert.IsNotNull(dynamicFont, "Must be able to create a test TMP_FontAsset.");

                var textGo = new GameObject("EmojiText", typeof(RectTransform), typeof(ZMText));
                textGo.transform.SetParent(root.transform, false);
                ZMText zmText = textGo.GetComponent<ZMText>();
                zmText.EnableEmojiPreprocess = true;
                zmText.font = dynamicFont;
                zmText.text = "Hi \U0001F600\U0001F44D\u2764\uFE0F\U0001F525";
                zmText.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);

                TMP_SpriteAsset activeSprite = zmText.spriteAsset != null
                    ? zmText.spriteAsset
                    : (TMP_Settings.instance != null ? TMP_Settings.defaultSpriteAsset : null);
                Assert.IsNotNull(activeSprite, "ZMText must resolve a valid Emoji spriteAsset (component or TMP_Settings default).");
                Assert.IsNotNull(activeSprite.material, "Resolved Emoji spriteAsset must have a valid material.");

                int spriteCharCount = 0;
                int charCount = zmText.textInfo.characterCount;
                for (int i = 0; i < charCount; i++)
                {
                    if (zmText.textInfo.characterInfo[i].elementType == TMP_TextElementType.Sprite)
                    {
                        spriteCharCount++;
                    }
                }

                Assert.AreEqual(4, spriteCharCount,
                    $"Expected 4 rendered Emoji Sprite characters in textInfo, got {spriteCharCount}.");
            }
            finally
            {
                Object.DestroyImmediate(root);
                if (dynamicFont != null) Object.DestroyImmediate(dynamicFont);
                if (osFont != null) Object.DestroyImmediate(osFont);
                if (tempTmpSettings != null)
                {
                    settingsInstanceField?.SetValue(null, null);
                    Object.DestroyImmediate(tempTmpSettings);
                }
                ZMEmojiService.ResetStatics();
                LogAssert.ignoreFailingMessages = prevIgnoreLogs;
            }
        }

        private static TMP_FontAsset CreateTestDynamicFontAsset(out Font createdFont)
        {
            createdFont = null;

            // If TMP Essential Resources shaders are present in the project, use standard CreateFontAsset
            if (Shader.Find("TextMeshPro/Mobile/Distance Field") != null)
            {
                string[] paths = Font.GetPathsToOSFonts();
                if (paths != null)
                {
                    for (int i = 0; i < paths.Length; i++)
                    {
                        string p = paths[i];
                        if (string.IsNullOrEmpty(p) || !p.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)) continue;
                        Font f = new Font(p);
                        TMP_FontAsset fa = TMP_FontAsset.CreateFontAsset(f, 32, 4, GlyphRenderMode.SDFAA, 512, 512);
                        if (fa != null)
                        {
                            createdFont = f;
                            return fa;
                        }
                        Object.DestroyImmediate(f);
                    }
                }
            }

            // Minimal standalone fallback (works in clean UPM host projects without TMP Essential Resources imported)
            TMP_FontAsset synth = ScriptableObject.CreateInstance<TMP_FontAsset>();
            FieldInfo verField = typeof(TMP_FontAsset).GetField("m_Version", BindingFlags.Instance | BindingFlags.NonPublic);
            verField?.SetValue(synth, "1.1.0");

            synth.faceInfo = new FaceInfo
            {
                familyName = "ZMTestSynth",
                pointSize = 32,
                scale = 1f,
                lineHeight = 36f,
                ascentLine = 28f,
                capLine = 24f,
                meanLine = 18f,
                baseline = 0f,
                descentLine = -8f,
                tabWidth = 16f
            };
            synth.atlasPopulationMode = AtlasPopulationMode.Static;
            synth.atlasTextures = new[] { new Texture2D(16, 16, TextureFormat.Alpha8, false) };
            synth.material = new Material(Shader.Find("UI/Default")) { mainTexture = synth.atlasTextures[0] };

            string ascii = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz\u2026\u25A1";
            for (int i = 0; i < ascii.Length; i++)
            {
                uint idx = (uint)(i + 1);
                var glyph = new Glyph(idx, new GlyphMetrics(14f, 24f, 0f, 24f, 16f), new GlyphRect(0, 0, 8, 8), 1f, 0);
                synth.glyphTable.Add(glyph);
                synth.characterTable.Add(new TMP_Character(ascii[i], glyph));
            }
            synth.ReadFontAssetDefinition();
            return synth;
        }

        [Test]
        public void ZMEmojiPicker_SelectCodePoint_InsertsIntoZMInputAndTracksRecent()
        {
            PlayerPrefs.DeleteKey("ZMUIKit_RecentEmojis");
            var root = new GameObject("PickerCanvas", typeof(Canvas));
            try
            {
                var inputGo = new GameObject("Input", typeof(RectTransform), typeof(ZMInput));
                inputGo.transform.SetParent(root.transform, false);
                ZMInput input = inputGo.GetComponent<ZMInput>();
                input.SafeGraphemeLimit = 4;
                input.SetTextSafe("Hi");
                input.stringPosition = input.text.Length;
                input.selectionStringAnchorPosition = input.text.Length;

                var gridGo = new GameObject("Grid", typeof(RectTransform));
                gridGo.transform.SetParent(root.transform, false);

                var pickerGo = new GameObject("Picker", typeof(RectTransform));
                pickerGo.transform.SetParent(root.transform, false);
                ZMEmojiPicker picker = pickerGo.AddComponent<ZMEmojiPicker>();
                picker.ConfigureContainers(gridGo.GetComponent<RectTransform>());
                picker.TargetInput = input;
                picker.Rebuild();

                Assert.GreaterOrEqual(gridGo.transform.childCount, 64, "ZMEmojiPicker must populate emoji grid cells.");

                string selectedEventPayload = null;
                picker.OnEmojiSelected += s => selectedEventPayload = s;

                picker.SelectCodePoint(0x1F600);
                picker.SelectCodePoint(0x1F525);

                Assert.AreEqual("\U0001F525", selectedEventPayload);
                Assert.AreEqual("Hi\U0001F600\U0001F525", input.text);
                Assert.AreEqual(4, input.GetGraphemeCount());
                Assert.AreEqual(2, picker.RecentCodePoints.Count);
                Assert.AreEqual(0x1F525, picker.RecentCodePoints[0]);
                Assert.AreEqual(0x1F600, picker.RecentCodePoints[1]);
            }
            finally
            {
                Object.DestroyImmediate(root);
                ZMEmojiService.ResetStatics();
            }
        }

        [UnityTest]
        public IEnumerator ZMButton_NativeAsymmetricRaycastPadding_HitsAllFourBoundariesAndRejectsOutside()
        {
            bool prevIgnoreLogs = LogAssert.ignoreFailingMessages;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                LogAssert.ignoreFailingMessages = true;
            }

            var canvasGo = new GameObject("RaycastCanvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            var esGo = new GameObject("TestEventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            try
            {
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                EventSystem eventSystem = esGo.GetComponent<EventSystem>();

                // 32x32 visual button ([-16, +16] x [-16, +16]) with native asymmetric raycastPadding (-10, -20, -40, -5):
                // Hitbox local bounds: x in [-26, +56], y in [-36, +21]
                var btnGo = new GameObject("SmallIconBtn", typeof(RectTransform));
                btnGo.transform.SetParent(canvasGo.transform, false);
                RectTransform rt = btnGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(32f, 32f);

                ZMImage img = btnGo.AddComponent<ZMImage>();
                img.raycastTarget = true;
                img.ShapeMode = ZMShapeMode.Circle;
                img.raycastPadding = new Vector4(-10f, -20f, -40f, -5f);

                ZMButton btn = btnGo.AddComponent<ZMButton>();
                btn.targetGraphic = img;
                var cooldownField = typeof(ZMButton).GetField("m_CooldownOverride", BindingFlags.Instance | BindingFlags.NonPublic);
                cooldownField?.SetValue(btn, 0f);

                // Separate ZMEmptyRaycast off to the side to also verify native asymmetric padding on ZMEmptyRaycast
                var emptyGo = new GameObject("EmptyHitTarget", typeof(RectTransform));
                emptyGo.transform.SetParent(canvasGo.transform, false);
                RectTransform emptyRt = emptyGo.GetComponent<RectTransform>();
                emptyRt.anchorMin = new Vector2(0.5f, 0.5f);
                emptyRt.anchorMax = new Vector2(0.5f, 0.5f);
                emptyRt.pivot = new Vector2(0.5f, 0.5f);
                emptyRt.anchoredPosition = new Vector2(240f, 0f);
                emptyRt.sizeDelta = new Vector2(20f, 20f);
                ZMEmptyRaycast empty = emptyGo.AddComponent<ZMEmptyRaycast>();
                empty.raycastTarget = true;
                empty.raycastPadding = new Vector4(-10f, -20f, -40f, -5f);

                // Wait one frame so Canvas assigns valid graphic.depth >= 0 and EventSystem.current initializes
                yield return null;
                Canvas.ForceUpdateCanvases();

                Assert.GreaterOrEqual(img.depth, 0, "Graphic.depth must be assigned after one frame.");
                Assert.AreEqual(new Vector4(-10f, -20f, -40f, -5f), img.raycastPadding);

                int clickCount = 0;
                btn.onClick.AddListener(() => clickCount++);

                Vector2 center = RectTransformUtility.WorldToScreenPoint(null, rt.position);
                float scale = canvas.scaleFactor > 0.001f ? canvas.scaleFactor : 1f;
                var results = new List<RaycastResult>(8);

                // Center (0, 0) -> HIT
                AssertRaycastHit(eventSystem, center, btnGo, results, expectedHit: true, "center (0,0)");

                // Left boundary: xMin = -26 -> (-24, 0) HIT & clicks; (-29, 0) MISS
                Vector2 ptLeftIn = center + new Vector2(-24f * scale, 0f);
                AssertRaycastHit(eventSystem, ptLeftIn, btnGo, results, expectedHit: true, "left inside (-24,0)");
                SimulateFullClick(eventSystem, btnGo, ptLeftIn);
                Assert.AreEqual(1, clickCount, "Click inside Left=-10 padding must trigger ZMButton.onClick.");
                AssertRaycastHit(eventSystem, center + new Vector2(-29f * scale, 0f), btnGo, results, expectedHit: false, "left outside (-29,0)");

                // Bottom boundary: yMin = -36 -> (0, -34) HIT & clicks; (0, -39) MISS
                Vector2 ptBottomIn = center + new Vector2(0f, -34f * scale);
                AssertRaycastHit(eventSystem, ptBottomIn, btnGo, results, expectedHit: true, "bottom inside (0,-34)");
                SimulateFullClick(eventSystem, btnGo, ptBottomIn);
                Assert.AreEqual(2, clickCount, "Click inside Bottom=-20 padding must trigger ZMButton.onClick.");
                AssertRaycastHit(eventSystem, center + new Vector2(0f, -39f * scale), btnGo, results, expectedHit: false, "bottom outside (0,-39)");

                // Right boundary: xMax = +56 -> (+53, 0) HIT & clicks; (+59, 0) MISS
                Vector2 ptRightIn = center + new Vector2(53f * scale, 0f);
                AssertRaycastHit(eventSystem, ptRightIn, btnGo, results, expectedHit: true, "right inside (+53,0)");
                SimulateFullClick(eventSystem, btnGo, ptRightIn);
                Assert.AreEqual(3, clickCount, "Click inside Right=-40 padding must trigger ZMButton.onClick.");
                AssertRaycastHit(eventSystem, center + new Vector2(59f * scale, 0f), btnGo, results, expectedHit: false, "right outside (+59,0)");

                // Top boundary: yMax = +21 -> (0, +19) HIT & clicks; (0, +24) MISS
                Vector2 ptTopIn = center + new Vector2(0f, 19f * scale);
                AssertRaycastHit(eventSystem, ptTopIn, btnGo, results, expectedHit: true, "top inside (0,+19)");
                SimulateFullClick(eventSystem, btnGo, ptTopIn);
                Assert.AreEqual(4, clickCount, "Click inside Top=-5 padding must trigger ZMButton.onClick.");
                AssertRaycastHit(eventSystem, center + new Vector2(0f, 24f * scale), btnGo, results, expectedHit: false, "top outside (0,+24)");

                // Verify ZMEmptyRaycast native asymmetric padding too (halfSize=10 -> right xMax = +50)
                Vector2 emptyCenter = RectTransformUtility.WorldToScreenPoint(null, emptyRt.position);
                AssertRaycastHit(eventSystem, emptyCenter + new Vector2(46f * scale, 0f), emptyGo, results, expectedHit: true, "ZMEmptyRaycast right inside (+46,0)");
                AssertRaycastHit(eventSystem, emptyCenter + new Vector2(54f * scale, 0f), emptyGo, results, expectedHit: false, "ZMEmptyRaycast right outside (+54,0)");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(esGo);
                ZMMaterialPool.ClearAll();
                LogAssert.ignoreFailingMessages = prevIgnoreLogs;
            }
        }

        [UnityTest]
        public IEnumerator ZMRaycastHitboxOverlay_GlobalToggle_SpawnsAsymmetricMeshAndCleansUpZeroResidual()
        {
            ZMUIKitSettings.ShowRaycastHitboxes = false;
            ZMRaycastHitboxOverlay.DestroyAllOverlays();
            ZMUITickManager.ResetStatics();

            var canvasGo = new GameObject("HitboxOverlayCanvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;

                // 1. Valid interactive button with asymmetric 4-direction native raycastPadding
                var btnGo = new GameObject("AsymmetricBtn", typeof(RectTransform));
                btnGo.transform.SetParent(canvasGo.transform, false);
                RectTransform btnRt = btnGo.GetComponent<RectTransform>();
                btnRt.anchorMin = new Vector2(0.5f, 0.5f);
                btnRt.anchorMax = new Vector2(0.5f, 0.5f);
                btnRt.anchoredPosition = Vector2.zero;
                btnRt.sizeDelta = new Vector2(32f, 32f);

                ZMImage btnImg = btnGo.AddComponent<ZMImage>();
                btnImg.raycastTarget = true;
                btnImg.raycastPadding = new Vector4(-10f, -20f, -40f, -5f);

                ZMButton btn = btnGo.AddComponent<ZMButton>();
                btn.targetGraphic = btnImg;

                // 2. Redundant raycastTarget graphic (no interactive handler)
                var redundantGo = new GameObject("RedundantBanner", typeof(RectTransform));
                redundantGo.transform.SetParent(canvasGo.transform, false);
                RectTransform redRt = redundantGo.GetComponent<RectTransform>();
                redRt.anchorMin = new Vector2(0.5f, 0.5f);
                redRt.anchorMax = new Vector2(0.5f, 0.5f);
                redRt.anchoredPosition = new Vector2(-200f, 0f);
                redRt.sizeDelta = new Vector2(40f, 40f);
                Image redImg = redundantGo.AddComponent<Image>();
                redImg.raycastTarget = true;

                // 3. Disabled raycast graphic (must be ignored)
                var decoGo = new GameObject("IgnoredDeco", typeof(RectTransform));
                decoGo.transform.SetParent(canvasGo.transform, false);
                ZMImage decoImg = decoGo.AddComponent<ZMImage>();
                decoImg.raycastTarget = false;

                yield return null;
                Canvas.ForceUpdateCanvases();

                // Disabled state: 0 overlays, 0 ticks
                Assert.IsFalse(ZMUIKitSettings.ShowRaycastHitboxes);
                Assert.AreEqual(0, ZMRaycastHitboxOverlay.ActiveOverlayCount);
                Assert.AreEqual(0, ZMUITickManager.ActiveCount);

                // Enable via one-line runtime API
                ZMUIKitSettings.ShowRaycastHitboxes = true;
                Assert.IsTrue(ZMUIKitDebug.ShowRaycastHitboxes);

                yield return null;
                Canvas.ForceUpdateCanvases();

                ZMRaycastHitboxOverlay overlay = canvasGo.GetComponentInChildren<ZMRaycastHitboxOverlay>();
                Assert.IsNotNull(overlay, "Enabling ZMUIKitSettings.ShowRaycastHitboxes must auto-mount ZMRaycastHitboxOverlay on Canvas.");
                Assert.IsFalse(overlay.raycastTarget, "Overlay must never block raycasts.");
                Assert.AreSame(Texture2D.whiteTexture, overlay.mainTexture, "Overlay must batch using Texture2D.whiteTexture.");
                Assert.AreEqual(canvasGo.transform.childCount - 1, overlay.transform.GetSiblingIndex(), "Overlay must stay topmost.");
                Assert.IsTrue((overlay.gameObject.hideFlags & (HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild))
                    == (HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild),
                    "Overlay GameObject must carry DontSaveInEditor | DontSaveInBuild HideFlags.");
                Assert.GreaterOrEqual(ZMUITickManager.ActiveCount, 1, "Overlay driver must register in ZMUITickManager while enabled.");

                // Inspect generated mesh vertices directly
                MethodInfo populateMethod = typeof(ZMRaycastHitboxOverlay).GetMethod(
                    "OnPopulateMesh",
                    BindingFlags.Instance | BindingFlags.NonPublic,
                    null,
                    new[] { typeof(VertexHelper) },
                    null);
                Assert.IsNotNull(populateMethod);

                var vh = new VertexHelper();
                var verts = new List<UIVertex>(256);
                try
                {
                    populateMethod.Invoke(overlay, new object[] { vh });
                    vh.GetUIVertexStream(verts);
                    Assert.Greater(verts.Count, 0, "Overlay must emit non-empty hitbox mesh vertices.");

                    bool hasGreenValid = false;
                    bool hasWhiteVisualInner = false;
                    bool hasRedRedundant = false;
                    float greenMinX = float.MaxValue;
                    float greenMaxX = float.MinValue;
                    float greenMinY = float.MaxValue;
                    float greenMaxY = float.MinValue;

                    for (int i = 0; i < verts.Count; i++)
                    {
                        Color32 c = verts[i].color;
                        Vector3 p = verts[i].position;
                        if (c.g > 200 && c.r < 80)
                        {
                            hasGreenValid = true;
                            if (p.x < greenMinX) greenMinX = p.x;
                            if (p.x > greenMaxX) greenMaxX = p.x;
                            if (p.y < greenMinY) greenMinY = p.y;
                            if (p.y > greenMaxY) greenMaxY = p.y;
                        }
                        else if (c.r > 240 && c.g > 240 && c.b > 240)
                        {
                            hasWhiteVisualInner = true;
                        }
                        else if (c.r > 220 && c.g < 80)
                        {
                            hasRedRedundant = true;
                        }
                    }

                    Assert.IsTrue(hasGreenValid, "Overlay must emit emerald green vertices for valid interactive hitbox.");
                    Assert.IsTrue(hasWhiteVisualInner, "Overlay must emit white inner frame vertices when raycastPadding != zero.");
                    Assert.IsTrue(hasRedRedundant, "Overlay must emit red warning vertices for redundant raycastTarget.");

                    // Asymmetric hitbox expected local bounds: x in [-26, +56], y in [-36, +21] (border extends by half-width 1.25px)
                    Assert.AreEqual(-26f, greenMinX, 2.0f, "Left asymmetric hitbox bound mismatch.");
                    Assert.AreEqual(56f, greenMaxX, 2.0f, "Right asymmetric hitbox bound mismatch.");
                    Assert.AreEqual(-36f, greenMinY, 2.0f, "Bottom asymmetric hitbox bound mismatch.");
                    Assert.AreEqual(21f, greenMaxY, 2.0f, "Top asymmetric hitbox bound mismatch.");

                    // Mutate raycastPadding dynamically and verify real-time update
                    btnImg.raycastPadding = new Vector4(-30f, -20f, -60f, -5f);
                    yield return null;
                    vh.Clear();
                    verts.Clear();
                    populateMethod.Invoke(overlay, new object[] { vh });
                    vh.GetUIVertexStream(verts);

                    float updatedMaxX = float.MinValue;
                    for (int i = 0; i < verts.Count; i++)
                    {
                        if (verts[i].color.g > 200 && verts[i].color.r < 80 && verts[i].position.x > updatedMaxX)
                        {
                            updatedMaxX = verts[i].position.x;
                        }
                    }
                    Assert.AreEqual(76f, updatedMaxX, 2.0f, "Real-time right hitbox bound must expand to +76 after padding edit.");
                }
                finally
                {
                    vh.Dispose();
                }

                // Disable via one-line runtime API -> immediate cleanup & zero ZMUITickManager residual
                ZMUIKitSettings.ShowRaycastHitboxes = false;
                Assert.AreEqual(0, ZMRaycastHitboxOverlay.ActiveOverlayCount, "ActiveOverlayCount must drop to 0 immediately.");
                Assert.AreEqual(0, ZMUITickManager.ActiveCount, "ZMUITickManager must have 0 active ticks after disabling overlay.");
                Assert.AreEqual(0, Object.FindObjectsOfType<ZMRaycastHitboxOverlay>().Length,
                    "No active ZMRaycastHitboxOverlay instances may remain after disabling.");

                yield return null;
                Assert.AreEqual(0, Object.FindObjectsOfType<ZMRaycastHitboxOverlay>().Length);
                Assert.AreEqual(0, ZMUITickManager.ActiveCount);
            }
            finally
            {
                ZMUIKitSettings.ShowRaycastHitboxes = false;
                ZMRaycastHitboxOverlay.DestroyAllOverlays();
                Object.DestroyImmediate(canvasGo);
                ZMUITickManager.ResetStatics();
            }
        }

        private static void AssertRaycastHit(
            EventSystem eventSystem,
            Vector2 screenPos,
            GameObject target,
            List<RaycastResult> results,
            bool expectedHit,
            string label)
        {
            results.Clear();
            var ped = new PointerEventData(eventSystem) { position = screenPos };
            eventSystem.RaycastAll(ped, results);

            bool hit = false;
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].gameObject == target)
                {
                    hit = true;
                    break;
                }
            }

            Assert.AreEqual(expectedHit, hit, $"EventSystem.RaycastAll mismatch at {label} (screenPos={screenPos}).");
        }

        private static void SimulateFullClick(EventSystem eventSystem, GameObject target, Vector2 screenPos)
        {
            var ped = new PointerEventData(eventSystem)
            {
                position = screenPos,
                pressPosition = screenPos,
                button = PointerEventData.InputButton.Left
            };
            ExecuteEvents.Execute(target, ped, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(target, ped, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(target, ped, ExecuteEvents.pointerClickHandler);
        }

        // =========================================================================
        // v2.0 PlayMode Regression Tests: ZMText Pooled Outline, ZMLoopScrollView, ZMGuideMask, ZMNavigationGroup
        // =========================================================================

        [Test]
        public void ZMText_IndependentOutline_DoesNotPolluteSibling_AndSharesPooledMaterialAcrossSameStyle()
        {
            var root = new GameObject("OutlineTestCanvas", typeof(Canvas));
            Font osFont = null;
            TMP_FontAsset testFont = null;
            try
            {
                testFont = CreateTestDynamicFontAsset(out osFont);
                Assert.IsNotNull(testFont);
                ZMMaterialPool.ResetTmpFontDefaultMaterial(testFont.material);

                ZMText textA = CreateBasicZMText("TextA", root.transform, testFont);
                ZMText textB = CreateBasicZMText("TextB", root.transform, testFont);
                ZMText textC = CreateBasicZMText("TextC", root.transform, testFont);

                // Enable outline ONLY on TextA
                textA.SetOutline(true, Color.red, 0.2f);

                Assert.IsNotNull(textA.fontSharedMaterial);
                Assert.IsTrue(textA.fontSharedMaterial.IsKeywordEnabled("OUTLINE_ON"),
                    "TextA must have OUTLINE_ON enabled on its pooled material.");
                Assert.AreNotSame(testFont.material, textA.fontSharedMaterial,
                    "TextA must use a pooled clone, never mutating font.material.");

                // TextB (sibling sharing the exact same TMP_FontAsset) MUST remain completely unpolluted
                Assert.IsFalse(testFont.material.IsKeywordEnabled("OUTLINE_ON"),
                    "Base font.material must NEVER be polluted when TextA enables outline.");
                Assert.IsFalse(textB.fontSharedMaterial.IsKeywordEnabled("OUTLINE_ON"),
                    "Sibling TextB must remain free of OUTLINE_ON (zero global pollution).");

                // Enable identical outline parameters on TextC -> MUST share the exact same pooled Material as TextA (1 DrawCall!)
                textC.SetOutline(true, Color.red, 0.2f);
                Assert.AreSame(textA.fontSharedMaterial, textC.fontSharedMaterial,
                    "TextA and TextC with identical outline settings must share a single pooled Material instance.");

                // 1. Default outline mode MUST be Outer (1-Pass): native 1-Pass TMP SDF shader + positive _FaceDilate == _OutlineWidth
                Assert.AreEqual(ZMTextOutlineMode.Outer, textA.OutlineMode, "Default outline mode must be Outer (1-Pass).");
                Assert.AreEqual(1, textA.fontSharedMaterial.passCount,
                    "Default Outer outline mode must remain strictly 1-Pass (zero extra render pass overhead).");
                Assert.AreNotEqual(ZMMaterialPool.TmpOuter2PassShaderName, textA.fontSharedMaterial.shader.name,
                    "Default Outer outline mode must stay on the font's native 1-Pass SDF shader.");
                if (textA.fontSharedMaterial.HasProperty("_FaceDilate"))
                {
                    Assert.Greater(textA.fontSharedMaterial.GetFloat("_FaceDilate"), 0f,
                        "Default Outer 1-Pass mode must apply positive _FaceDilate so the face never erodes.");
                    Assert.AreEqual(0.2f, textA.fontSharedMaterial.GetFloat("_FaceDilate"), 0.001f,
                        "Default Outer 1-Pass mode must apply positive _FaceDilate compensation equal to _OutlineWidth.");
                }

                // 2. Switching to OuterTwoPass (2-Pass) must use ZM/TMP/SDF Outer 2-Pass, pool separately from Outer, and share across matching components
                textC.OutlineMode = ZMTextOutlineMode.OuterTwoPass;
                Assert.AreNotSame(textA.fontSharedMaterial, textC.fontSharedMaterial,
                    "Outer (1-Pass) and OuterTwoPass (2-Pass) must never collide in ZMMaterialPool.");
                Assert.AreEqual(ZMMaterialPool.TmpOuter2PassShaderName, textC.fontSharedMaterial.shader.name,
                    "OuterTwoPass mode must switch to the 2-Pass SDF Outer Outline shader.");
                Assert.AreEqual(2, textC.fontSharedMaterial.passCount,
                    "OuterTwoPass shader must have strictly 2 passes.");
                if (textC.fontSharedMaterial.HasProperty("_FaceDilate"))
                {
                    Assert.AreEqual(0.2f, textC.fontSharedMaterial.GetFloat("_FaceDilate"), 0.001f,
                        "OuterTwoPass mode must also apply positive _FaceDilate compensation equal to _OutlineWidth.");
                }

                ZMText textD = CreateBasicZMText("TextD", root.transform, testFont);
                textD.SetOutline(true, Color.red, 0.2f, ZMTextOutlineMode.OuterTwoPass);
                Assert.AreSame(textC.fontSharedMaterial, textD.fontSharedMaterial,
                    "Multiple ZMText instances using identical OuterTwoPass parameters must share one pooled 2-Pass material.");

                // 3. Switching to Center (1-Pass, _FaceDilate == 0) and Inner (1-Pass, _FaceDilate < 0)
                textC.OutlineMode = ZMTextOutlineMode.Center;
                Assert.AreNotSame(textA.fontSharedMaterial, textC.fontSharedMaterial, "Outer and Center modes must pool separately.");
                Assert.AreEqual(1, textC.fontSharedMaterial.passCount, "Center outline mode must be 1-Pass.");
                if (textC.fontSharedMaterial.HasProperty("_FaceDilate"))
                {
                    Assert.AreEqual(0f, textC.fontSharedMaterial.GetFloat("_FaceDilate"), 0.001f,
                        "Center outline mode must keep _FaceDilate at 0.");
                }

                textC.OutlineMode = ZMTextOutlineMode.Inner;
                Assert.AreEqual(1, textC.fontSharedMaterial.passCount, "Inner outline mode must be 1-Pass.");
                if (textC.fontSharedMaterial.HasProperty("_FaceDilate"))
                {
                    Assert.Less(textC.fontSharedMaterial.GetFloat("_FaceDilate"), 0f,
                        "Inner outline mode must apply negative _FaceDilate.");
                    Assert.AreEqual(-0.2f, textC.fontSharedMaterial.GetFloat("_FaceDilate"), 0.001f,
                        "Inner outline mode must apply negative _FaceDilate == -_OutlineWidth.");
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
                if (testFont != null) Object.DestroyImmediate(testFont);
                if (osFont != null) Object.DestroyImmediate(osFont);
                ZMMaterialPool.ClearAll();
            }
        }

        [UnityTest]
        public IEnumerator ZMText_FallbackSubMeshUI_SyncsPooledOutlineWithoutTouchingEmojiOrBaseFonts()
        {
            bool prevIgnoreLogs = LogAssert.ignoreFailingMessages;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                LogAssert.ignoreFailingMessages = true;
            }

            var root = new GameObject("SubMeshOutlineCanvas", typeof(RectTransform), typeof(Canvas));
            TMP_FontAsset mainFont = null;
            TMP_FontAsset cjkFallbackFont = null;
            try
            {
                mainFont = CreateSyntheticSdfFontAsset("ZMTest_LatinMain", " ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz");
                cjkFallbackFont = CreateSyntheticSdfFontAsset("ZMTest_CjkFallback", "中文测试");
                mainFont.fallbackFontAssetTable = new List<TMP_FontAsset> { cjkFallbackFont };

                var textGo = new GameObject("MixedOutlineText", typeof(RectTransform), typeof(ZMText));
                textGo.transform.SetParent(root.transform, false);
                ZMText zmText = textGo.GetComponent<ZMText>();
                zmText.EnableEmojiPreprocess = true;
                zmText.font = mainFont;
                zmText.fontSharedMaterial = mainFont.material;
                zmText.text = "ABC 中文 \U0001F600";
                zmText.SetOutline(true, Color.red, 0.22f);

                zmText.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                yield return null;
                Canvas.ForceUpdateCanvases();
                zmText.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);

                // 1. Primary mesh gets pooled 1-Pass Outer OUTLINE_ON material without mutating mainFont.material
                Assert.AreEqual(ZMTextOutlineMode.Outer, zmText.OutlineMode, "Default outline mode must be Outer (1-Pass).");
                Assert.IsTrue(zmText.fontSharedMaterial.IsKeywordEnabled("OUTLINE_ON"),
                    "Primary ZMText material must enable OUTLINE_ON.");
                Assert.AreEqual(1, zmText.fontSharedMaterial.passCount,
                    "Primary ZMText material in default Outer mode must be 1-Pass.");
                Assert.AreNotSame(mainFont.material, zmText.fontSharedMaterial);
                Assert.IsFalse(mainFont.material.IsKeywordEnabled("OUTLINE_ON"),
                    "Main font default material must NOT be polluted.");

                // 2. Inspect child TMP_SubMeshUI nodes in default Outer (1-Pass) mode: CJK SDF fallback must get pooled 1-Pass OUTLINE_ON; Emoji Sprite sub-mesh must stay Sprite shader untouched!
                TMP_SubMeshUI[] subMeshes = textGo.GetComponentsInChildren<TMP_SubMeshUI>(includeInactive: true);
                bool checkedCjkSubMesh = false;
                bool checkedEmojiSubMesh = false;

                for (int i = 0; i < subMeshes.Length; i++)
                {
                    TMP_SubMeshUI sub = subMeshes[i];
                    if (sub.spriteAsset != null)
                    {
                        checkedEmojiSubMesh = true;
                        Assert.IsNotNull(sub.sharedMaterial);
                        Assert.IsFalse(sub.sharedMaterial.IsKeywordEnabled("OUTLINE_ON"),
                            "Emoji Sprite TMP_SubMeshUI must NOT be overwritten with SDF OUTLINE_ON.");
                    }
                    else if (sub.fontAsset == cjkFallbackFont)
                    {
                        checkedCjkSubMesh = true;
                        Assert.IsNotNull(sub.sharedMaterial);
                        Assert.IsTrue(sub.sharedMaterial.IsKeywordEnabled("OUTLINE_ON"),
                            "Fallback CJK TMP_SubMeshUI must receive pooled OUTLINE_ON material.");
                        Assert.AreEqual(1, sub.sharedMaterial.passCount,
                            "Fallback SDF TMP_SubMeshUI must synchronize as 1-Pass in default Outer mode.");
                        if (sub.sharedMaterial.HasProperty("_FaceDilate"))
                        {
                            Assert.Greater(sub.sharedMaterial.GetFloat("_FaceDilate"), 0f,
                                "Fallback SDF TMP_SubMeshUI must also receive positive _FaceDilate in Outer mode.");
                        }
                        Assert.AreNotSame(cjkFallbackFont.material, sub.sharedMaterial,
                            "Fallback CJK TMP_SubMeshUI must use pooled clone, not cjkFallbackFont.material.");
                    }
                }

                Assert.IsTrue(checkedCjkSubMesh, "Expected a fallback CJK TMP_SubMeshUI to be generated for '中文'.");
                Assert.IsTrue(checkedEmojiSubMesh, "Expected an Emoji Sprite TMP_SubMeshUI to be generated for '😀'.");
                Assert.IsFalse(cjkFallbackFont.material.IsKeywordEnabled("OUTLINE_ON"),
                    "Fallback CJK font default material must NOT be polluted.");

                // 3. Switch to OuterTwoPass (2-Pass): both primary mesh and CJK fallback sub-mesh must upgrade to 2-Pass while Emoji remains untouched
                zmText.OutlineMode = ZMTextOutlineMode.OuterTwoPass;
                zmText.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                Assert.AreEqual(ZMMaterialPool.TmpOuter2PassShaderName, zmText.fontSharedMaterial.shader.name);
                Assert.AreEqual(2, zmText.fontSharedMaterial.passCount,
                    "Primary ZMText material in OuterTwoPass mode must be 2-Pass.");

                bool checkedCjkTwoPass = false;
                for (int i = 0; i < subMeshes.Length; i++)
                {
                    TMP_SubMeshUI sub = subMeshes[i];
                    if (sub == null) continue;
                    if (sub.spriteAsset != null)
                    {
                        Assert.IsFalse(sub.sharedMaterial.IsKeywordEnabled("OUTLINE_ON"),
                            "Emoji Sprite TMP_SubMeshUI must remain untouched in OuterTwoPass mode.");
                    }
                    else if (sub.fontAsset == cjkFallbackFont)
                    {
                        checkedCjkTwoPass = true;
                        Assert.AreEqual(ZMMaterialPool.TmpOuter2PassShaderName, sub.sharedMaterial.shader.name,
                            "Fallback SDF TMP_SubMeshUI must synchronize to 2-Pass shader in OuterTwoPass mode.");
                        Assert.AreEqual(2, sub.sharedMaterial.passCount,
                            "Fallback SDF TMP_SubMeshUI must have passCount == 2 in OuterTwoPass mode.");
                    }
                }
                Assert.IsTrue(checkedCjkTwoPass, "Expected fallback CJK TMP_SubMeshUI to sync to OuterTwoPass.");
            }
            finally
            {
                Object.DestroyImmediate(root);
                if (mainFont != null) Object.DestroyImmediate(mainFont);
                if (cjkFallbackFont != null) Object.DestroyImmediate(cjkFallbackFont);
                ZMMaterialPool.ClearAll();
                ZMEmojiService.ResetStatics();
                LogAssert.ignoreFailingMessages = prevIgnoreLogs;
            }
        }

        private static TMP_FontAsset CreateSyntheticSdfFontAsset(string name, string chars)
        {
            Shader sdfShader = Shader.Find("TextMeshPro/Mobile/Distance Field") ?? Shader.Find("UI/Default");
            TMP_FontAsset synth = ScriptableObject.CreateInstance<TMP_FontAsset>();
            synth.name = name;
            FieldInfo verField = typeof(TMP_FontAsset).GetField("m_Version", BindingFlags.Instance | BindingFlags.NonPublic);
            verField?.SetValue(synth, "1.1.0");

            synth.faceInfo = new FaceInfo
            {
                familyName = name,
                pointSize = 32,
                scale = 1f,
                lineHeight = 36f,
                ascentLine = 28f,
                capLine = 24f,
                meanLine = 18f,
                baseline = 0f,
                descentLine = -8f,
                tabWidth = 16f
            };
            synth.atlasPopulationMode = AtlasPopulationMode.Static;
            Texture2D tex = new Texture2D(32, 32, TextureFormat.Alpha8, false);
            synth.atlasTextures = new[] { tex };
            synth.material = new Material(sdfShader) { name = name + "_DefaultMat", mainTexture = tex };
            ZMMaterialPool.ResetTmpFontDefaultMaterial(synth.material);

            for (int i = 0; i < chars.Length; i++)
            {
                uint idx = (uint)(i + 1);
                var glyph = new Glyph(idx, new GlyphMetrics(14f, 24f, 0f, 24f, 16f), new GlyphRect(0, 0, 8, 8), 1f, 0);
                synth.glyphTable.Add(glyph);
                synth.characterTable.Add(new TMP_Character(chars[i], glyph));
            }
            synth.ReadFontAssetDefinition();
            return synth;
        }

        [UnityTest]
        public IEnumerator ZMLoopScrollView_10000VariableHeightItems_RecyclesFewNodesAndScrollsTo5000()
        {
            var canvasGo = new GameObject("ScrollTestCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var scrollGo = new GameObject("TestZMLoopScrollView", typeof(RectTransform), typeof(ScrollRect));
                scrollGo.transform.SetParent(canvasGo.transform, false);
                RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
                scrollRt.sizeDelta = new Vector2(400f, 320f);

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

                var tplGo = new GameObject("ItemTpl", typeof(RectTransform));
                tplGo.transform.SetParent(contentGo.transform, false);
                tplGo.GetComponent<RectTransform>().sizeDelta = new Vector2(380f, 60f);
                tplGo.SetActive(false);

                ZMLoopScrollView zmScroll = scrollGo.AddComponent<ZMLoopScrollView>();
                zmScroll.ItemTemplate = tplGo.GetComponent<RectTransform>();
                zmScroll.ItemSizeProvider = idx => (idx % 3 == 0) ? 56f : ((idx % 3 == 1) ? 84f : 70f);

                var boundIndices = new HashSet<int>();
                zmScroll.OnBindItemRect = (idx, rt) => boundIndices.Add(idx);

                yield return null;
                Canvas.ForceUpdateCanvases();

                zmScroll.SetItemCount(10000);
                Assert.AreEqual(10000, zmScroll.ItemCount);
                Assert.Greater(zmScroll.ActiveItemCount, 0);
                Assert.Less(zmScroll.ActiveItemCount, 24,
                    $"10,000 items must only instantiate a small visible+buffer window, got {zmScroll.ActiveItemCount}.");
                Assert.IsTrue(boundIndices.Contains(0), "Initial viewport must bind index 0.");

                boundIndices.Clear();
                zmScroll.ScrollToIndex(5000, duration: 0f);
                Assert.IsTrue(boundIndices.Contains(5000), "ScrollToIndex(5000) must recycle and bind index 5000.");
                Assert.Less(zmScroll.ActiveItemCount + zmScroll.PooledItemCount, 30,
                    "Scrolling to 5000 must reuse pooled nodes without leaking new GameObjects.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [UnityTest]
        public IEnumerator ZMGuideMask_RealGraphicRaycaster_PassesClicksInsideCutoutAndBlocksOutside()
        {
            bool prevIgnoreLogs = LogAssert.ignoreFailingMessages;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                LogAssert.ignoreFailingMessages = true;
            }

            var canvasGo = new GameObject("GuideRaycastCanvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            var esGo = new GameObject("GuideTestES", typeof(EventSystem), typeof(StandaloneInputModule));
            try
            {
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                EventSystem es = esGo.GetComponent<EventSystem>();

                // Target button underneath at center (120x60)
                var targetGo = new GameObject("TargetBtn", typeof(RectTransform));
                targetGo.transform.SetParent(canvasGo.transform, false);
                RectTransform targetRt = targetGo.GetComponent<RectTransform>();
                targetRt.anchorMin = new Vector2(0.5f, 0.5f);
                targetRt.anchorMax = new Vector2(0.5f, 0.5f);
                targetRt.anchoredPosition = Vector2.zero;
                targetRt.sizeDelta = new Vector2(120f, 60f);
                Image targetImg = targetGo.AddComponent<Image>();
                targetImg.raycastTarget = true;

                // Full-screen ZMGuideMask on top of TargetBtn
                var maskGo = new GameObject("FullGuideMask", typeof(RectTransform));
                maskGo.transform.SetParent(canvasGo.transform, false);
                RectTransform maskRt = maskGo.GetComponent<RectTransform>();
                maskRt.anchorMin = Vector2.zero;
                maskRt.anchorMax = Vector2.one;
                maskRt.offsetMin = Vector2.zero;
                maskRt.offsetMax = Vector2.zero;
                ZMGuideMask mask = maskGo.AddComponent<ZMGuideMask>();

                yield return null;
                Canvas.ForceUpdateCanvases();

                mask.FocusOn(targetRt, new Vector2(8f, 8f), 8f, transitionDuration: 0f);

                Vector2 center = RectTransformUtility.WorldToScreenPoint(null, targetRt.position);
                float scale = canvas.scaleFactor > 0.001f ? canvas.scaleFactor : 1f;
                var results = new List<RaycastResult>(8);

                // Inside cutout -> top raycast hit MUST pass through mask to TargetBtn
                es.RaycastAll(new PointerEventData(es) { position = center }, results);
                Assert.Greater(results.Count, 0);
                Assert.AreEqual(targetGo, results[0].gameObject, "Click inside ZMGuideMask cutout must pass through to underlying target button.");

                // Outside cutout (+200px right) -> top raycast hit MUST be blocked by ZMGuideMask
                results.Clear();
                es.RaycastAll(new PointerEventData(es) { position = center + new Vector2(200f * scale, 0f) }, results);
                Assert.Greater(results.Count, 0);
                Assert.AreEqual(maskGo, results[0].gameObject, "Click outside ZMGuideMask cutout must be blocked by ZMGuideMask.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(esGo);
                LogAssert.ignoreFailingMessages = prevIgnoreLogs;
            }
        }

        [UnityTest]
        public IEnumerator ZMNavigationGroup_ModalStackAndFocusRecovery_RestoresPreviousLayerFocus()
        {
            ZMNavigationGroup.ResetStatics();
            var canvasGo = new GameObject("NavCanvas", typeof(RectTransform), typeof(Canvas));
            var esGo = new GameObject("NavES", typeof(EventSystem), typeof(StandaloneInputModule));
            try
            {
                EventSystem es = esGo.GetComponent<EventSystem>();
                yield return null;

                // Base window with 2 buttons
                var baseWin = new GameObject("BaseWindow", typeof(RectTransform));
                baseWin.transform.SetParent(canvasGo.transform, false);
                Button baseBtnA = CreateSimpleButton("BaseBtnA", baseWin.transform);
                Button baseBtnB = CreateSimpleButton("BaseBtnB", baseWin.transform);
                ZMNavigationGroup baseNav = baseWin.AddComponent<ZMNavigationGroup>();
                baseNav.DefaultSelectable = baseBtnA;
                baseNav.PushGroup();

                Assert.AreEqual(baseBtnA.gameObject, es.currentSelectedGameObject, "Base group should focus default button A.");

                // Move focus to baseBtnB, then push modal popup group
                es.SetSelectedGameObject(baseBtnB.gameObject);
                yield return null;

                var popupWin = new GameObject("PopupWindow", typeof(RectTransform));
                popupWin.transform.SetParent(canvasGo.transform, false);
                Button popupBtn = CreateSimpleButton("PopupConfirm", popupWin.transform);
                ZMNavigationGroup popupNav = popupWin.AddComponent<ZMNavigationGroup>();
                popupNav.DefaultSelectable = popupBtn;
                popupNav.PushGroup();

                Assert.AreEqual(2, ZMNavigationGroup.StackDepth);
                Assert.AreEqual(popupBtn.gameObject, es.currentSelectedGameObject, "Popup group must take focus.");

                // Simulate clicking empty space losing selection -> focus guardian recovers on next tick
                es.SetSelectedGameObject(null);
                yield return null;
                Assert.AreEqual(popupBtn.gameObject, es.currentSelectedGameObject, "ZMNavigationGroup must recover lost null focus.");

                // Pop popup -> must restore memorized baseBtnB (not default baseBtnA)!
                popupNav.PopGroup();
                Assert.AreEqual(1, ZMNavigationGroup.StackDepth);
                Assert.AreEqual(baseBtnB.gameObject, es.currentSelectedGameObject,
                    "PopGroup must restore the lower window's last focused control (BaseBtnB).");
            }
            finally
            {
                ZMNavigationGroup.ResetStatics();
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(esGo);
            }
        }

        [Test]
        public void ZMButton_DefaultPressScale_Is1Point05_EnlargesOnPointerDown_AndReboundsOnPointerUp()
        {
            ZMUITickManager.ResetStatics();
            var canvasGo = new GameObject("PressScaleCanvas", typeof(RectTransform), typeof(Canvas));
            var esGo = new GameObject("PressScaleES", typeof(EventSystem), typeof(StandaloneInputModule));
            try
            {
                var btnGo = new GameObject("ScaleBtn", typeof(RectTransform), typeof(ZMImage), typeof(ZMButton));
                btnGo.transform.SetParent(canvasGo.transform, false);
                ZMButton btn = btnGo.GetComponent<ZMButton>();
                btn.targetGraphic = btnGo.GetComponent<ZMImage>();

                Assert.IsTrue(btn.EnablePressScale, "ZMButton should enable press scale by default.");
                Assert.AreEqual(1.05f, btn.PressedScale, 0.0001f, "ZMButton default PressedScale must be 1.05f.");
                Assert.AreEqual(Vector3.one, btn.transform.localScale);

                var ped = new PointerEventData(esGo.GetComponent<EventSystem>())
                {
                    position = Vector2.zero,
                    pressPosition = Vector2.zero,
                    button = PointerEventData.InputButton.Left
                };

                // Pointer down -> scales up smoothly to 1.05x
                btn.OnPointerDown(ped);
                ZMUITickManager.TickManual(0.05f, 0.05f);
                Assert.Greater(btn.transform.localScale.x, 1.0f, "Pressing ZMButton must enlarge localScale above 1.0.");
                ZMUITickManager.TickManual(0.15f, 0.15f);
                Assert.AreEqual(1.05f, btn.transform.localScale.x, 0.001f, "Pressed ZMButton must settle at 1.05x.");
                Assert.AreEqual(1.05f, btn.transform.localScale.y, 0.001f, "Pressed ZMButton must settle at 1.05y.");
                Assert.AreEqual(1.05f, btn.transform.localScale.z, 0.001f, "Pressed ZMButton must settle at 1.05z.");

                // Pointer up -> rebounds smoothly back to 1.0x
                btn.OnPointerUp(ped);
                ZMUITickManager.TickManual(0.20f, 0.20f);
                Assert.AreEqual(1.0f, btn.transform.localScale.x, 0.001f, "Released ZMButton must rebound to 1.0x.");
                Assert.AreEqual(1.0f, btn.transform.localScale.y, 0.001f, "Released ZMButton must rebound to 1.0y.");
                Assert.AreEqual(1.0f, btn.transform.localScale.z, 0.001f, "Released ZMButton must rebound to 1.0z.");
                Assert.AreEqual(0, ZMUITickManager.ActiveCount, "Tween must unregister cleanly after rebound completes.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(esGo);
                ZMUITickManager.ResetStatics();
            }
        }

        [UnityTest]
        public IEnumerator ZMButton_DefaultHitArea20_HitsInside20PxExpansionAndRejectsOutside()
        {
            bool prevIgnoreLogs = LogAssert.ignoreFailingMessages;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                LogAssert.ignoreFailingMessages = true;
            }

            var canvasGo = new GameObject("DefaultHit20Canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            var esGo = new GameObject("DefaultHit20ES", typeof(EventSystem), typeof(StandaloneInputModule));

            try
            {
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                EventSystem eventSystem = esGo.GetComponent<EventSystem>();

                // 80x40 visual button ([-40, +40] x [-20, +20]) with default -20 padding:
                // Effective hitbox local bounds: x in [-60, +60], y in [-40, +40]
                ZMButton btn = ZMUIFactory.CreateButton(canvasGo.transform, "Hit20", new Vector2(80f, 40f));
                RectTransform rt = btn.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;

                var cooldownField = typeof(ZMButton).GetField("m_CooldownOverride", BindingFlags.Instance | BindingFlags.NonPublic);
                cooldownField?.SetValue(btn, 0f);

                Assert.AreEqual(new Vector4(-20f, -20f, -20f, -20f), btn.targetGraphic.raycastPadding,
                    "Default ZMButton hit padding must be (-20, -20, -20, -20).");
                Assert.AreEqual(1.05f, btn.PressedScale, 0.0001f);

                yield return null;
                Canvas.ForceUpdateCanvases();

                int clicks = 0;
                btn.onClick.AddListener(() => clicks++);

                Vector2 center = RectTransformUtility.WorldToScreenPoint(null, rt.position);
                float scale = canvas.scaleFactor > 0.001f ? canvas.scaleFactor : 1f;
                var results = new List<RaycastResult>(8);

                // All 4 boundaries inside +20px expansion must hit and invoke onClick
                Vector2[] insidePoints =
                {
                    center + new Vector2(-58f * scale, 0f),
                    center + new Vector2(58f * scale, 0f),
                    center + new Vector2(0f, -38f * scale),
                    center + new Vector2(0f, 38f * scale)
                };
                for (int i = 0; i < insidePoints.Length; i++)
                {
                    AssertRaycastHit(eventSystem, insidePoints[i], btn.gameObject, results, expectedHit: true, $"default20 inside[{i}]");
                    SimulateFullClick(eventSystem, btn.gameObject, insidePoints[i]);
                }
                Assert.AreEqual(4, clicks, "Clicks within 20px outside all 4 edges must trigger ZMButton.onClick.");

                // Outside +20px expansion must miss
                AssertRaycastHit(eventSystem, center + new Vector2(-63f * scale, 0f), btn.gameObject, results, expectedHit: false, "left outside -63");
                AssertRaycastHit(eventSystem, center + new Vector2(63f * scale, 0f), btn.gameObject, results, expectedHit: false, "right outside +63");
                AssertRaycastHit(eventSystem, center + new Vector2(0f, -43f * scale), btn.gameObject, results, expectedHit: false, "bottom outside -43");
                AssertRaycastHit(eventSystem, center + new Vector2(0f, 43f * scale), btn.gameObject, results, expectedHit: false, "top outside +43");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(esGo);
                ZMMaterialPool.ClearAll();
                LogAssert.ignoreFailingMessages = prevIgnoreLogs;
            }
        }

        [Test]
        public void ZMButton_NonCenterPivot_ScalesAroundVisualCenterWithZeroDriftUnderInterruptionsAndLayoutGroup()
        {
            ZMUITickManager.ResetStatics();
            var canvasGo = new GameObject("PivotCompCanvas", typeof(RectTransform), typeof(Canvas));
            var esGo = new GameObject("PivotCompES", typeof(EventSystem), typeof(StandaloneInputModule));
            try
            {
                // 1. Standalone non-center pivot (1.0, 0.5) right-aligned button
                var btnGo = new GameObject("RightPivotBtn", typeof(RectTransform), typeof(ZMImage), typeof(ZMButton));
                btnGo.transform.SetParent(canvasGo.transform, false);
                RectTransform rt = btnGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(1f, 0.5f);
                rt.anchorMax = new Vector2(1f, 0.5f);
                rt.pivot = new Vector2(1f, 0.5f);
                rt.sizeDelta = new Vector2(200f, 52f);
                rt.anchoredPosition = new Vector2(-20f, 0f);

                ZMButton btn = btnGo.GetComponent<ZMButton>();
                btn.targetGraphic = btnGo.GetComponent<ZMImage>();
                Canvas.ForceUpdateCanvases();

                Vector2 initialPos = rt.anchoredPosition;
                Vector3 initialVisualCenter = GetWorldVisualCenter(rt);

                var ped = new PointerEventData(esGo.GetComponent<EventSystem>())
                {
                    position = Vector2.zero,
                    pressPosition = Vector2.zero,
                    button = PointerEventData.InputButton.Left
                };

                // Press down and verify geometric center remains invariant both mid-tween and settled at 1.05x
                btn.OnPointerDown(ped);
                ZMUITickManager.TickManual(0.03f, 0.03f);
                Vector3 midCenter = GetWorldVisualCenter(rt);
                Assert.AreEqual(initialVisualCenter.x, midCenter.x, 0.01f, "Mid-tween visual center X must stay fixed.");
                Assert.AreEqual(initialVisualCenter.y, midCenter.y, 0.01f, "Mid-tween visual center Y must stay fixed.");

                ZMUITickManager.TickManual(0.15f, 0.15f);
                Assert.AreEqual(1.05f, rt.localScale.x, 0.001f);
                Vector3 pressedCenter = GetWorldVisualCenter(rt);
                Assert.AreEqual(initialVisualCenter.x, pressedCenter.x, 0.01f, "Settled pressed visual center X must stay fixed.");
                Assert.AreEqual(initialVisualCenter.y, pressedCenter.y, 0.01f, "Settled pressed visual center Y must stay fixed.");

                // High-frequency mid-tween interruption stress test (20 cycles)
                for (int i = 0; i < 20; i++)
                {
                    btn.OnPointerUp(ped);
                    ZMUITickManager.TickManual(0.02f, 0.02f);
                    btn.OnPointerDown(ped);
                    ZMUITickManager.TickManual(0.03f, 0.03f);
                    Vector3 stressCenter = GetWorldVisualCenter(rt);
                    Assert.AreEqual(initialVisualCenter.x, stressCenter.x, 0.02f, $"Stress cycle {i} center X drifted.");
                    Assert.AreEqual(initialVisualCenter.y, stressCenter.y, 0.02f, $"Stress cycle {i} center Y drifted.");
                }

                // Final release -> settles back to exact initial scale and anchoredPosition (zero drift)
                btn.OnPointerUp(ped);
                ZMUITickManager.TickManual(0.25f, 0.25f);
                Assert.AreEqual(1.0f, rt.localScale.x, 0.001f);
                Assert.AreEqual(initialPos.x, rt.anchoredPosition.x, 0.001f, "Final anchoredPosition.x must have zero drift.");
                Assert.AreEqual(initialPos.y, rt.anchoredPosition.y, 0.001f, "Final anchoredPosition.y must have zero drift.");

                // 2. Non-center pivot inside HorizontalLayoutGroup + mid-press LayoutRebuilder rebuild
                var rowGo = new GameObject("LayoutRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                rowGo.transform.SetParent(canvasGo.transform, false);
                RectTransform rowRt = rowGo.GetComponent<RectTransform>();
                rowRt.sizeDelta = new Vector2(400f, 60f);

                var layoutBtnGo = new GameObject("LayoutPivotBtn", typeof(RectTransform), typeof(ZMImage), typeof(ZMButton));
                layoutBtnGo.transform.SetParent(rowGo.transform, false);
                RectTransform layoutBtnRt = layoutBtnGo.GetComponent<RectTransform>();
                layoutBtnRt.pivot = new Vector2(0f, 1f);
                layoutBtnRt.sizeDelta = new Vector2(140f, 48f);
                ZMButton layoutBtn = layoutBtnGo.GetComponent<ZMButton>();
                layoutBtn.targetGraphic = layoutBtnGo.GetComponent<ZMImage>();

                LayoutRebuilder.ForceRebuildLayoutImmediate(rowRt);
                Vector2 layoutSlotPos = layoutBtnRt.anchoredPosition;

                layoutBtn.OnPointerDown(ped);
                ZMUITickManager.TickManual(0.15f, 0.15f);
                // Force layout rebuild while button is pressed
                LayoutRebuilder.ForceRebuildLayoutImmediate(rowRt);
                layoutBtn.OnPointerUp(ped);
                ZMUITickManager.TickManual(0.25f, 0.25f);

                Assert.AreEqual(1.0f, layoutBtnRt.localScale.x, 0.001f);
                Assert.AreEqual(layoutSlotPos.x, layoutBtnRt.anchoredPosition.x, 0.001f, "LayoutGroup button X must have zero drift.");
                Assert.AreEqual(layoutSlotPos.y, layoutBtnRt.anchoredPosition.y, 0.001f, "LayoutGroup button Y must have zero drift.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(esGo);
                ZMUITickManager.ResetStatics();
            }
        }

        private static Vector3 GetWorldVisualCenter(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            return (corners[0] + corners[2]) * 0.5f;
        }

        private static ZMText CreateBasicZMText(string name, Transform parent, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(ZMText));
            go.transform.SetParent(parent, false);
            ZMText t = go.GetComponent<ZMText>();
            t.font = font;
            t.text = "Hello";
            return t;
        }

        private static Button CreateSimpleButton(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            return go.GetComponent<Button>();
        }
    }
}
