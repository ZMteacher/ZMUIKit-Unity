using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.TextCore;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.Diagnostics;
using ZM.UIKit.SPI;
using ZM.UIKit.Synergy;
using Object = UnityEngine.Object;

namespace ZM.UIKit.Tests
{
    public sealed class ZMUIKitStageFinalRuntimeTests
    {
        // =========================================================================
        // 1. 0-GC Hot-Path Assertions (ZMText SetInt / SetCountdown / SetAbbreviatedNumber + ZMImage Mesh)
        // =========================================================================

        [Test]
        public void ZeroGc_ZMTextFormattersAndZMImageMeshRefresh_AllocateZeroBytesAfterWarmup()
        {
            var canvasGo = new GameObject("ZeroGcCanvas", typeof(RectTransform), typeof(Canvas));
            TMP_FontAsset font = null;
            try
            {
                font = CreateSyntheticFont("ZeroGcFont", " 0123456789:,.-+KMBTd万亿兆");
                var textGo = new GameObject("CounterText", typeof(RectTransform), typeof(ZMText));
                textGo.transform.SetParent(canvasGo.transform, false);
                ZMText zmText = textGo.GetComponent<ZMText>();
                zmText.font = font;
                zmText.EnableEmojiPreprocess = false;

                // Warm up TMP char array & formatter JIT paths
                for (int w = 0; w < 5; w++)
                {
                    zmText.SetInt(123456 + w, useThousandsSeparator: true);
                    zmText.SetCountdown(3661 + w, ZMTimeFormat.HHMMSS);
                    zmText.SetAbbreviatedNumber(1500000L + w * 1000L, ZMAbbrevLocale.Western, 1);
                }

                // Force initial vertex buffer creation on ZMImage
                var imgGo = new GameObject("SdfImg", typeof(RectTransform), typeof(ZMImage));
                imgGo.transform.SetParent(canvasGo.transform, false);
                ZMImage zmImg = imgGo.GetComponent<ZMImage>();
                zmImg.rectTransform.sizeDelta = new Vector2(128f, 64f);
                zmImg.ShapeMode = ZMShapeMode.RoundedRect;
                zmImg.SetCornerRadii(12f);
                zmImg.SetOutline(2f, Color.white);
                zmImg.GrayscaleWeight = 0.5f;

                MethodInfo populateMethod = typeof(ZMImage).GetMethod(
                    "OnPopulateMesh",
                    BindingFlags.Instance | BindingFlags.NonPublic,
                    null,
                    new[] { typeof(VertexHelper) },
                    null);
                Assert.IsNotNull(populateMethod);

                var vh = new VertexHelper();
                object[] vhArgs = { vh };
                try
                {
                    // Warm up ZMVertexPool & VertexHelper buffers
                    populateMethod.Invoke(zmImg, vhArgs);
                    vh.Clear();
                    populateMethod.Invoke(zmImg, vhArgs);

                    long beforeText = GC.GetAllocatedBytesForCurrentThread();
                    for (int i = 0; i < 100; i++)
                    {
                        zmText.SetInt(i * 1000L, useThousandsSeparator: true);
                        zmText.SetCountdown(i * 37, ZMTimeFormat.HHMMSS);
                        zmText.SetAbbreviatedNumber(10000L + i * 25000L, ZMAbbrevLocale.Western, 1);
                    }
                    long textDelta = GC.GetAllocatedBytesForCurrentThread() - beforeText;

                    long beforeMesh = GC.GetAllocatedBytesForCurrentThread();
                    for (int i = 0; i < 100; i++)
                    {
                        vh.Clear();
                        zmImg.GrayscaleWeight = (i % 10) * 0.1f;
                        populateMethod.Invoke(zmImg, vhArgs);
                    }
                    long meshDelta = GC.GetAllocatedBytesForCurrentThread() - beforeMesh;

                    Assert.AreEqual(0L, textDelta,
                        $"ZMText SetInt/SetCountdown/SetAbbreviatedNumber x100 must allocate 0 GC bytes, actual={textDelta}.");
                    Assert.AreEqual(0L, meshDelta,
                        $"ZMImage SDF mesh refresh x100 via ZMVertexPool must allocate 0 GC bytes, actual={meshDelta}.");
                }
                finally
                {
                    vh.Dispose();
                }
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                if (font != null)
                {
                    if (font.material != null) Object.DestroyImmediate(font.material);
                    if (font.atlasTextures != null)
                    {
                        for (int i = 0; i < font.atlasTextures.Length; i++)
                        {
                            if (font.atlasTextures[i] != null) Object.DestroyImmediate(font.atlasTextures[i]);
                        }
                    }
                    Object.DestroyImmediate(font);
                }
                ZMMaterialPool.ClearAll();
            }
        }

        // =========================================================================
        // 2. 50-Node ZMImage Single-DrawCall Shared Material Batching Assertion
        // =========================================================================

        [Test]
        public void Batching_50ZMImagesWithDistinctSdfParams_ShareSingleMaterialInstance()
        {
            ZMMaterialPool.ClearAll();
            var canvasGo = new GameObject("Batch50Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                int firstMaterialId = 0;
                for (int i = 0; i < 50; i++)
                {
                    var go = new GameObject($"ZMImg_{i}", typeof(RectTransform), typeof(ZMImage));
                    go.transform.SetParent(canvasGo.transform, false);
                    ZMImage img = go.GetComponent<ZMImage>();
                    img.rectTransform.sizeDelta = new Vector2(40f + (i % 7) * 8f, 40f + (i % 5) * 8f);
                    img.ShapeMode = (i % 2 == 0) ? ZMShapeMode.RoundedRect : ZMShapeMode.Circle;
                    img.CornerRadii = new Vector4(i % 16, (i + 3) % 16, (i + 7) % 16, (i + 11) % 16);
                    img.SetOutline((i % 5) * 0.8f, new Color32((byte)(i * 5), (byte)(255 - i * 4), 180, 255));
                    img.GrayscaleWeight = (i % 11) * 0.1f;

                    Material matForRender = img.materialForRendering;
                    Assert.IsNotNull(matForRender, $"ZMImage #{i} must have a valid materialForRendering.");
                    if (i == 0)
                    {
                        firstMaterialId = matForRender.GetInstanceID();
                    }
                    else
                    {
                        Assert.AreEqual(firstMaterialId, matForRender.GetInstanceID(),
                            $"ZMImage #{i} broke batching with a different Material instance ID.");
                    }
                }

                Assert.AreEqual(1, ZMMaterialPool.CachedMaterialCount,
                    "All 50 distinct SDF ZMImage widgets must share exactly 1 pooled Material in ZMMaterialPool.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                ZMMaterialPool.ClearAll();
            }
        }

        // =========================================================================
        // 3. ZMText Rich-Text Safe 0-Update Typewriter Tests
        // =========================================================================

        [Test]
        public void ZMText_PlayTypewriter_SkipsRichTextTagsAndCountsSpriteAsSingleCharAndUnregistersTick()
        {
            bool prevIgnoreLogs = LogAssert.ignoreFailingMessages;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                LogAssert.ignoreFailingMessages = true;
            }

            InvokeStaticReset(typeof(ZMUITickManager), "ResetStatics");
            var canvasGo = new GameObject("TypewriterCanvas", typeof(RectTransform), typeof(Canvas));
            TMP_FontAsset font = null;
            try
            {
                font = CreateSyntheticFont("TypewriterFont", " ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz!0123456789");
                var go = new GameObject("StoryText", typeof(RectTransform), typeof(ZMText));
                go.transform.SetParent(canvasGo.transform, false);

                ZMText zmText = go.GetComponent<ZMText>();
                zmText.EnableEmojiPreprocess = true;
                zmText.font = font;
                // 5 visible glyphs: 'H', 'i', ' ', <sprite>, '!' (rich-text <color> & <b> tags must be skipped cleanly)
                zmText.text = "<color=#FFD700><b>Hi</b></color> \U0001F525!";

                bool completed = false;
                zmText.PlayTypewriter(charsPerSecond: 10f, onComplete: () => completed = true);

                Assert.IsTrue(zmText.IsTypewriting);
                Assert.AreEqual(0, zmText.maxVisibleCharacters);
                Assert.AreEqual(5, zmText.textInfo.characterCount,
                    "Rich-text tags must not inflate visible characterCount; Emoji sprite must count as 1 visible glyph.");
                Assert.GreaterOrEqual(zmText.TickSlotIndex, 0, "Active typewriter must register in ZMUITickManager.");
                Assert.AreEqual(1, ZMUITickManager.ActiveCount);

                // Advance 0.25s at 10 chars/sec -> floor(2.5) = 2 visible chars ('H', 'i')
                ZMUITickManager.TickManual(0.25f, 0.25f);
                Assert.AreEqual(2, zmText.maxVisibleCharacters);
                Assert.IsFalse(completed);

                // Advance another 0.2s -> 4 visible chars ('H', 'i', ' ', <sprite>)
                ZMUITickManager.TickManual(0.20f, 0.20f);
                Assert.AreEqual(4, zmText.maxVisibleCharacters);
                Assert.IsFalse(completed);

                // Advance another 0.15s -> reaches 5.5 >= 5 -> completes and unregisters tick!
                ZMUITickManager.TickManual(0.15f, 0.15f);
                Assert.IsTrue(completed, "Typewriter onComplete callback must fire once all visible glyphs appear.");
                Assert.IsFalse(zmText.IsTypewriting);
                Assert.AreEqual(int.MaxValue, zmText.maxVisibleCharacters);
                Assert.AreEqual(-1, zmText.TickSlotIndex, "Completed typewriter must unregister from ZMUITickManager.");
                Assert.AreEqual(0, ZMUITickManager.ActiveCount);

                // Verify SkipTypewriter completes immediately & unregisters
                bool skipCompleted = false;
                zmText.PlayTypewriter(charsPerSecond: 5f, onComplete: () => skipCompleted = true);
                Assert.AreEqual(1, ZMUITickManager.ActiveCount);
                zmText.SkipTypewriter();
                Assert.IsTrue(skipCompleted);
                Assert.IsFalse(zmText.IsTypewriting);
                Assert.AreEqual(int.MaxValue, zmText.maxVisibleCharacters);
                Assert.AreEqual(0, ZMUITickManager.ActiveCount);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                if (font != null)
                {
                    if (font.material != null) Object.DestroyImmediate(font.material);
                    if (font.atlasTextures != null)
                    {
                        for (int i = 0; i < font.atlasTextures.Length; i++)
                        {
                            if (font.atlasTextures[i] != null) Object.DestroyImmediate(font.atlasTextures[i]);
                        }
                    }
                    Object.DestroyImmediate(font);
                }
                InvokeStaticReset(typeof(ZMUITickManager), "ResetStatics");
                ZMEmojiService.ResetStatics();
                LogAssert.ignoreFailingMessages = prevIgnoreLogs;
            }
        }

        // =========================================================================
        // 4. Synergy Scopes: ZMWindowVisibilityScope & ZMWindowAssetScope Tests
        // =========================================================================

        private sealed class CountingMockAssetProvider : IUIAssetProvider
        {
            private readonly Dictionary<int, bool> m_ActiveIds = new Dictionary<int, bool>();
            private readonly Sprite m_MockSprite;
            private readonly Texture2D m_MockTexture;
            private int m_NextId = 1;

            public int LoadCount { get; private set; }
            public int ReleaseCount { get; private set; }
            public int ActiveHandleCount => m_ActiveIds.Count;

            public CountingMockAssetProvider(Sprite sprite, Texture2D texture)
            {
                m_MockSprite = sprite;
                m_MockTexture = texture;
            }

            public UIAssetHandle<T> LoadSync<T>(string key) where T : Object
            {
                Object asset = typeof(T) == typeof(Sprite) ? (Object)m_MockSprite : m_MockTexture;
                if (!(asset is T typed)) return default;

                int id = m_NextId++;
                m_ActiveIds[id] = true;
                LoadCount++;
                return new UIAssetHandle<T>(typed, id, 1U, this);
            }

            public void LoadAsync<T>(string key, Action<UIAssetHandle<T>> onCompleted, CancellationToken ct = default)
                where T : Object
            {
                if (ct.IsCancellationRequested) return;
                onCompleted?.Invoke(LoadSync<T>(key));
            }

            public void Release(in UIAssetHandle handle)
            {
                if (m_ActiveIds.Remove(handle.NativeId))
                {
                    ReleaseCount++;
                }
            }
        }

        [UnityTest]
        public IEnumerator SynergyScopes_VisibilitySuspendsTicks_AndAssetScopeBulkReleasesHandlesOnce()
        {
            ZMUIKitServices.ResetAll();
            InvokeStaticReset(typeof(ZMUITickManager), "ResetStatics");

            Texture2D tex = new Texture2D(8, 8);
            Sprite spr = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f));
            var provider = new CountingMockAssetProvider(spr, tex);
            ZMUIKitServices.RegisterAssetProvider(provider);

            TMP_FontAsset font = CreateSyntheticFont("ScopeFont", " ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz");
            var canvasGo = new GameObject("SynergyCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var windowGo = new GameObject("MockWindowRoot", typeof(RectTransform), typeof(ZMWindowVisibilityScope), typeof(ZMWindowAssetScope));
                windowGo.transform.SetParent(canvasGo.transform, false);
                ZMWindowVisibilityScope visScope = windowGo.GetComponent<ZMWindowVisibilityScope>();
                ZMWindowAssetScope assetScope = windowGo.GetComponent<ZMWindowAssetScope>();

                var txtGo = new GameObject("WindowStory", typeof(RectTransform), typeof(ZMText));
                txtGo.transform.SetParent(windowGo.transform, false);
                ZMText zmText = txtGo.GetComponent<ZMText>();
                zmText.font = font;
                zmText.text = "HelloWorld";

                var imgGo = new GameObject("AvatarImg", typeof(RectTransform), typeof(ZMImage));
                imgGo.transform.SetParent(windowGo.transform, false);
                ZMImage zmImg = imgGo.GetComponent<ZMImage>();

                var rawGo = new GameObject("BannerRaw", typeof(RectTransform), typeof(ZMRawImage));
                rawGo.transform.SetParent(windowGo.transform, false);
                ZMRawImage zmRaw = rawGo.GetComponent<ZMRawImage>();

                yield return null;

                // 1. Visibility scope suspends & resumes ZMText typewriter cleanly
                zmText.PlayTypewriter(10f);
                Assert.AreEqual(1, ZMUITickManager.ActiveCount);
                Assert.GreaterOrEqual(zmText.TickSlotIndex, 0);

                visScope.NotifyVisibilityChanged(false, ZMVisibilityReason.SmartHideByFullscreenCover);
                Assert.AreEqual(-1, zmText.TickSlotIndex, "SmartHide must unregister child ZMText from ZMUITickManager.");
                Assert.AreEqual(0, ZMUITickManager.ActiveCount);

                visScope.NotifyVisibilityChanged(true, ZMVisibilityReason.SmartRestoreFromCover);
                Assert.GreaterOrEqual(zmText.TickSlotIndex, 0, "SmartRestore must resume child ZMText typewriter.");
                Assert.AreEqual(1, ZMUITickManager.ActiveCount);
                zmText.SkipTypewriter();

                // 2. Asset scope tracks handles from ZMImage & ZMRawImage and releases all once on window release/destroy
                zmImg.SetSpriteAsync("hero_avatar");
                zmRaw.SetTextureAsync("event_banner");
                Assert.AreEqual(2, provider.LoadCount);
                Assert.AreEqual(2, assetScope.TrackedCount);
                Assert.AreEqual(2, provider.ActiveHandleCount);

                assetScope.ReleaseAllHandles();
                Assert.AreEqual(0, assetScope.TrackedCount);
                Assert.AreEqual(0, provider.ActiveHandleCount);
                Assert.AreEqual(2, provider.ReleaseCount);

                // Destroying window afterwards must NOT double-release handles!
                Object.DestroyImmediate(windowGo);
                Assert.AreEqual(2, provider.ReleaseCount, "Destroying window after ReleaseAllHandles must not double-release.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(spr);
                Object.DestroyImmediate(tex);
                if (font != null)
                {
                    if (font.material != null) Object.DestroyImmediate(font.material);
                    if (font.atlasTextures != null)
                    {
                        for (int i = 0; i < font.atlasTextures.Length; i++)
                        {
                            if (font.atlasTextures[i] != null) Object.DestroyImmediate(font.atlasTextures[i]);
                        }
                    }
                    Object.DestroyImmediate(font);
                }
                ZMUIKitServices.ResetAll();
                InvokeStaticReset(typeof(ZMUITickManager), "ResetStatics");
            }
        }

        // =========================================================================
        // 5. No-Domain-Reload 5-Cycle SubsystemRegistration Reset Assertion
        // =========================================================================

        private sealed class DummyTickable : IZMTickable
        {
            public int TickSlotIndex { get; set; } = -1;
            public void OnZMTick(float deltaTime, float unscaledDeltaTime) { }
        }

        [Test]
        public void NoDomainReload_5ConsecutiveSubsystemResets_LeaveZeroResidualState()
        {
            for (int round = 0; round < 5; round++)
            {
                // Populate all static subsystems
                ZMUIKitServices.RegisterLocalizationBridge(new DefaultDictionaryLocalizationBridge());
                ZMUIKitServices.RedDots.SetCount($"Main/Round{round}/Leaf", round + 1);

                var tickable = new DummyTickable();
                ZMUITickManager.Register(tickable);
                Assert.AreEqual(1, ZMUITickManager.ActiveCount);

                List<UIVertex> rented = ZMVertexPool.Rent(32);
                ZMVertexPool.Return(rented);
                Assert.AreEqual(1, ZMVertexPool.PooledCount);

                ZMMaterialPool.AcquireDefaultSdf(out ZMMaterialKey key);
                Assert.AreEqual(1, ZMMaterialPool.CachedMaterialCount);

                ZMUIKitSettings.RtlArabicSupport = ZMRtlArabicGlobalPolicy.AlwaysEnabled;
                Assert.AreEqual(ZMRtlArabicGlobalPolicy.AlwaysEnabled, ZMUIKitSettings.RtlArabicSupport);

                // Simulate Unity's SubsystemRegistration static reset (Disable Domain Reload)
                ZMUIKitServices.ResetAll();
                InvokeStaticReset(typeof(ZMUITickManager), "ResetStatics");
                InvokeStaticReset(typeof(ZMVertexPool), "ResetStatics");
                InvokeStaticReset(typeof(ZMMaterialPool), "ResetStatics");
                ZMUIKitSettings.ResetStatics();
                ZMRaycastHitboxOverlay.ResetStatics();
                ZMEmojiService.ResetStatics();
                ZMNavigationGroup.ResetStatics();

                // Assert zero residual state after every single round
                Assert.IsFalse(ZMUIKitServices.HasCustomLocalization, $"Round {round}: custom localization leaked.");
                Assert.AreEqual(ZMRtlArabicGlobalPolicy.Disabled, ZMUIKitSettings.RtlArabicSupport, $"Round {round}: RtlArabicSupport leaked.");
                Assert.AreEqual(0, ZMUIKitServices.RedDots.GetCount($"Main/Round{round}/Leaf"), $"Round {round}: red dot leaked.");
                Assert.AreEqual(0, ZMUITickManager.ActiveCount, $"Round {round}: TickManager leaked.");
                Assert.AreEqual(0, ZMVertexPool.PooledCount, $"Round {round}: VertexPool leaked.");
                Assert.AreEqual(0, ZMMaterialPool.CachedMaterialCount, $"Round {round}: MaterialPool leaked.");
                Assert.AreEqual(0, ZMMaterialPool.CachedTmpEffectMaterialCount, $"Round {round}: TmpEffectPool leaked.");
                Assert.AreEqual(0, ZMRaycastHitboxOverlay.ActiveOverlayCount, $"Round {round}: HitboxOverlay leaked.");
                Assert.AreEqual(0, ZMNavigationGroup.StackDepth, $"Round {round}: NavigationGroup stack leaked.");
                _ = key;
            }
        }

        // =========================================================================
        // 6. 4-Layer Emoji / RTL / Arabic BiDi Governance Runtime Regression Tests
        // =========================================================================

        [Test]
        public void FourLayerGovernance_ZeroGcFastScanShortCircuit_AndNoEmojiSubMeshOnPlainText()
        {
            ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
            ZMUIKitServices.ResetAll();
            ZMEmojiService.ResetStatics();

            var canvasGo = new GameObject("GovernanceZeroGcCanvas", typeof(RectTransform), typeof(Canvas));
            TMP_FontAsset font = null;
            try
            {
                font = CreateSyntheticFont("GovPlainFont", " 0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz中文测试纯文本");
                var txtGo = new GameObject("EnabledBothText", typeof(RectTransform), typeof(ZMText));
                txtGo.transform.SetParent(canvasGo.transform, false);
                ZMText zmText = txtGo.GetComponent<ZMText>();
                zmText.font = font;

                // Explicitly turn ON BOTH Color Emoji and Arabic/BiDi ForceOn
                ZMUIKitSettings.RtlArabicSupport = ZMRtlArabicGlobalPolicy.AlwaysEnabled;
                zmText.EnableEmojiPreprocess = true;
                zmText.ArabicRtlMode = ZMArabicRtlMode.ForceOn;

                ITextPreprocessor pre = zmText;
                const string plainAscii = "Hello ZMUIKit 12345 Score +99,888";
                const string plainCjk = "这是一段纯中文测试文本，包含标点与数字 123456！";

                // Warm up JIT
                Assert.AreSame(plainAscii, pre.PreprocessText(plainAscii));
                Assert.AreSame(plainCjk, pre.PreprocessText(plainCjk));

                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 200; i++)
                {
                    string outA = pre.PreprocessText(plainAscii);
                    string outC = pre.PreprocessText(plainCjk);
                    if (!ReferenceEquals(outA, plainAscii) || !ReferenceEquals(outC, plainCjk))
                    {
                        Assert.Fail("Plain LTR text must return exact reference without rewriting.");
                    }
                }
                long delta = GC.GetAllocatedBytesForCurrentThread() - before;

                Assert.AreEqual(0L, delta,
                    $"Enabled Emoji + Arabic ForceOn on pure ASCII/CJK text must allocate 0 GC bytes via fast-scan short-circuit, got {delta}.");
                Assert.IsFalse(zmText.LastPreprocessRanArabicShaping, "Pure ASCII/CJK must never enter Arabic shaping state machine.");
                Assert.IsFalse(zmText.LastPreprocessRanEmojiRewrite, "Pure ASCII/CJK must never trigger Emoji rewrite.");

                // Render plain text -> must produce ZERO Emoji Sprite sub-meshes (strictly 1-Pass, no dual-pass color mix overhead)
                zmText.text = plainAscii;
                zmText.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                TMP_SubMeshUI[] subMeshes = txtGo.GetComponentsInChildren<TMP_SubMeshUI>(includeInactive: true);
                for (int i = 0; i < subMeshes.Length; i++)
                {
                    Assert.IsNull(subMeshes[i].spriteAsset,
                        "Plain ASCII/CJK text with EnableEmojiPreprocess=true must not spawn any Sprite TMP_SubMeshUI.");
                }
            }
            finally
            {
                ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
                ZMUIKitServices.ResetAll();
                ZMEmojiService.ResetStatics();
                Object.DestroyImmediate(canvasGo);
                if (font != null)
                {
                    if (font.material != null) Object.DestroyImmediate(font.material);
                    if (font.atlasTextures != null)
                    {
                        for (int i = 0; i < font.atlasTextures.Length; i++)
                        {
                            if (font.atlasTextures[i] != null) Object.DestroyImmediate(font.atlasTextures[i]);
                        }
                    }
                    Object.DestroyImmediate(font);
                }
            }
        }

        [Test]
        public void FourLayerGovernance_ZMImageRtlMirror_DefaultOff_AndFlipsVerticesOnlyWhenOptInAndGlobalActive()
        {
            ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
            ZMUIKitServices.ResetAll();

            var canvasGo = new GameObject("RtlMirrorImageCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var imgGo = new GameObject("ArrowIcon", typeof(RectTransform), typeof(ZMImage));
                imgGo.transform.SetParent(canvasGo.transform, false);
                RectTransform rt = imgGo.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(100f, 40f);
                ZMImage img = imgGo.GetComponent<ZMImage>();

                Assert.IsFalse(img.EnableRtlMirror, "ZMImage.EnableRtlMirror must default to false.");
                Assert.AreEqual(ZMMirrorMode.None, img.MirrorMode, "ZMImage.MirrorMode must default to None.");

                // Even with global AlwaysEnabled + Arabic language, ordinary ZMImage (EnableRtlMirror=false) NEVER mirrors
                var locBridge = new DefaultDictionaryLocalizationBridge();
                locBridge.SetLanguage("ar-SA", isRightToLeft: true, globalFontScale: 1f);
                ZMUIKitServices.RegisterLocalizationBridge(locBridge);
                ZMUIKitSettings.RtlArabicSupport = ZMRtlArabicGlobalPolicy.AlwaysEnabled;

                Assert.IsFalse(img.IsRtlMirrorEffective(), "Ordinary ZMImage with EnableRtlMirror=false must never mirror.");

                MethodInfo populateMethod = typeof(ZMImage).GetMethod(
                    "OnPopulateMesh",
                    BindingFlags.Instance | BindingFlags.NonPublic,
                    null,
                    new[] { typeof(VertexHelper) },
                    null);
                Assert.IsNotNull(populateMethod);

                // Opt-in directional arrow: under Disabled -> NOT mirrored; under AutoByLanguage(RTL) -> mirrored!
                img.EnableRtlMirror = true;

                ZMUIKitSettings.RtlArabicSupport = ZMRtlArabicGlobalPolicy.Disabled;
                Assert.IsFalse(img.IsRtlMirrorEffective(), "Global Disabled must O(1) bypass ZMImage RTL mirror.");

                var vhNormal = new VertexHelper();
                var vhFlipped = new VertexHelper();
                var normalVerts = new List<UIVertex>(16);
                var flippedVerts = new List<UIVertex>(16);
                try
                {
                    populateMethod.Invoke(img, new object[] { vhNormal });
                    vhNormal.GetUIVertexStream(normalVerts);

                    ZMUIKitSettings.RtlArabicSupport = ZMRtlArabicGlobalPolicy.AutoByLanguage;
                    Assert.IsTrue(img.IsRtlMirrorEffective(), "AutoByLanguage + RTL language + EnableRtlMirror=true must activate mirror.");

                    populateMethod.Invoke(img, new object[] { vhFlipped });
                    vhFlipped.GetUIVertexStream(flippedVerts);

                    Assert.AreEqual(normalVerts.Count, flippedVerts.Count);
                    Assert.GreaterOrEqual(normalVerts.Count, 6);
                    // Vertex 0 position X must reflect across center (0) while keeping UV0 intact (horizontal flip!)
                    Assert.AreEqual(-normalVerts[0].position.x, flippedVerts[0].position.x, 0.01f,
                        "RTL horizontal flip must mirror vertex X around rect center.");
                    Assert.AreEqual(normalVerts[0].uv0.x, flippedVerts[0].uv0.x, 0.001f);

                    // Switch back to LTR language under AutoByLanguage -> mirror deactivates
                    locBridge.SetLanguage("en-US", isRightToLeft: false, globalFontScale: 1f);
                    Assert.IsFalse(img.IsRtlMirrorEffective(), "AutoByLanguage + LTR language must deactivate RTL mirror.");
                }
                finally
                {
                    vhNormal.Dispose();
                    vhFlipped.Dispose();
                }
            }
            finally
            {
                ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
                ZMUIKitServices.ResetAll();
                Object.DestroyImmediate(canvasGo);
            }
        }

        [UnityTest]
        public IEnumerator ZMButton_ExplicitZeroRaycastPadding_IsNeverOverwrittenAtRuntime_EvenWhenGlobalDefaultIs20()
        {
            ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
            ZMUIKitSettings.DefaultButtonHitExpansion = 20f;
            ZMUIKitSettings.DefaultButtonPressedScale = 1.05f;

            var canvasGo = new GameObject("ZeroPaddingRuntimeCanvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            try
            {
                // Explicitly construct a compact button with raycastPadding = Vector4.zero
                ZMButton compactBtn = ZMUIFactory.CreateButton(canvasGo.transform, "CompactZeroBtn", new Vector2(40f, 40f));
                compactBtn.targetGraphic.raycastPadding = Vector4.zero;

                // Toggle disable -> re-enable across frames to prove OnEnable / runtime lifecycle NEVER overwrites Vector4.zero
                compactBtn.gameObject.SetActive(false);
                yield return null;
                compactBtn.gameObject.SetActive(true);
                yield return null;

                Assert.AreEqual(Vector4.zero, compactBtn.targetGraphic.raycastPadding,
                    "Explicit Vector4.zero raycastPadding must NEVER be overwritten by global DefaultButtonHitExpansion (20px) at runtime.");

                // Also verify ZMEmojiButton in Capsule mode with explicit zero padding stays zero at runtime
                ZMEmojiButton compactEmoji = ZMUIFactory.CreateEmojiButton(canvasGo.transform, name: "CompactEmojiZero");
                compactEmoji.BackgroundImage.raycastPadding = Vector4.zero;
                compactEmoji.gameObject.SetActive(false);
                yield return null;
                compactEmoji.gameObject.SetActive(true);
                yield return null;

                Assert.AreEqual(Vector4.zero, compactEmoji.BackgroundImage.raycastPadding,
                    "Explicit Vector4.zero on ZMEmojiButton must NEVER be overwritten at runtime.");

                // Verify factory honors dynamic runtime change to 8f & 0.96f without touching existing compactBtn
                ZMUIKitSettings.DefaultButtonHitExpansion = 8f;
                ZMUIKitSettings.DefaultButtonPressedScale = 0.96f;
                ZMButton runtimeBtn = ZMUIFactory.CreateButton(canvasGo.transform, "RuntimeConfiguredBtn");
                yield return null;

                Assert.AreEqual(new Vector4(-8f, -8f, -8f, -8f), runtimeBtn.targetGraphic.raycastPadding);
                Assert.AreEqual(0.96f, runtimeBtn.PressedScale, 0.0001f);
                Assert.AreEqual(Vector4.zero, compactBtn.targetGraphic.raycastPadding,
                    "Changing global defaults at runtime must not retroactively overwrite existing zero-padding buttons.");
            }
            finally
            {
                ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
                Object.DestroyImmediate(canvasGo);
            }
        }

        private static void InvokeStaticReset(Type type, string methodName)
        {
            MethodInfo mi = type.GetMethod(methodName, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(mi, $"Expected static reset method {type.Name}.{methodName}.");
            mi.Invoke(null, null);
        }

        private static TMP_FontAsset CreateSyntheticFont(string name, string chars)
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
            synth.material = new Material(sdfShader) { name = name + "_Mat", mainTexture = tex };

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
    }
}
