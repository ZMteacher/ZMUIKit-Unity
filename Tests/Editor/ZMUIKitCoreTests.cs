using System;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Tests.Editor
{
    public sealed class ZMUIKitCoreTests
    {
        [TearDown]
        public void TearDown()
        {
            ZMUIKitServices.ResetAll();
        }

        // =========================================================================
        // 1. ZMZeroGcFormatter Tests
        // =========================================================================

        [Test]
        public void Formatter_WriteInt_HandlesBoundaryValuesAndThousandsSeparator()
        {
            char[] buf = new char[64];

            Assert.AreEqual("0", FormatInt(buf, 0, false));
            Assert.AreEqual("-1", FormatInt(buf, -1, false));
            Assert.AreEqual("1234567", FormatInt(buf, 1234567, false));
            Assert.AreEqual("1,234,567", FormatInt(buf, 1234567, true));
            Assert.AreEqual("-1,234,567", FormatInt(buf, -1234567, true));
            Assert.AreEqual(long.MaxValue.ToString(), FormatInt(buf, long.MaxValue, false));
            Assert.AreEqual(long.MinValue.ToString(), FormatInt(buf, long.MinValue, false));
        }

        [Test]
        public void Formatter_WriteFloat_HandlesRoundingCarryAndTrim()
        {
            char[] buf = new char[64];

            Assert.AreEqual("0.00", FormatFloat(buf, 0.0, 2, false));
            Assert.AreEqual("0.00", FormatFloat(buf, -0.0001, 2, false));
            Assert.AreEqual("3.14", FormatFloat(buf, 3.14159, 2, false));
            Assert.AreEqual("10.00", FormatFloat(buf, 9.999, 2, false));
            Assert.AreEqual("10", FormatFloat(buf, 9.999, 2, true));
            Assert.AreEqual("10.05", FormatFloat(buf, 10.050, 3, true));
            Assert.AreEqual("10", FormatFloat(buf, 10.0, 1, true));
            Assert.AreEqual("-2.5", FormatFloat(buf, -2.500, 3, true));
            Assert.AreEqual("NaN", FormatFloat(buf, double.NaN, 2, false));
            Assert.AreEqual("Inf", FormatFloat(buf, double.PositiveInfinity, 2, false));
            Assert.AreEqual("-Inf", FormatFloat(buf, double.NegativeInfinity, 2, false));
        }

        [Test]
        public void Formatter_WriteCountdown_FormatsAllModes()
        {
            char[] buf = new char[64];

            Assert.AreEqual("00:00:00", FormatCountdown(buf, -10, ZMTimeFormat.HHMMSS));
            Assert.AreEqual("01:01:01", FormatCountdown(buf, 3661, ZMTimeFormat.HHMMSS));
            Assert.AreEqual("61:01", FormatCountdown(buf, 3661, ZMTimeFormat.MMSS));
            Assert.AreEqual("09:05", FormatCountdown(buf, 545, ZMTimeFormat.CompactAuto));
            Assert.AreEqual("02:00:05", FormatCountdown(buf, 7205, ZMTimeFormat.CompactAuto));
            Assert.AreEqual("2d 03:04", FormatCountdown(buf, 2 * 86400 + 3 * 3600 + 4 * 60, ZMTimeFormat.DaysHHMM));
        }

        [Test]
        public void Formatter_WriteAbbreviated_SupportsWesternAndChineseLocales()
        {
            char[] buf = new char[64];

            Assert.AreEqual("999", FormatAbbrev(buf, 999, ZMAbbrevLocale.Western));
            Assert.AreEqual("1.5K", FormatAbbrev(buf, 1500, ZMAbbrevLocale.Western));
            Assert.AreEqual("-2.5M", FormatAbbrev(buf, -2500000, ZMAbbrevLocale.Western));
            Assert.AreEqual("1.2B", FormatAbbrev(buf, 1200000000, ZMAbbrevLocale.Western));
            Assert.AreEqual("1.3万", FormatAbbrev(buf, 12500, ZMAbbrevLocale.ChineseSimplified));
            Assert.AreEqual("1.5亿", FormatAbbrev(buf, 150000000, ZMAbbrevLocale.ChineseSimplified));
            Assert.AreEqual("1.5億", FormatAbbrev(buf, 150000000, ZMAbbrevLocale.ChineseTraditional));
        }

        [Test]
        public void Formatter_HotPath_AllocatesZeroGcBytes()
        {
            char[] buf = new char[64];
            // Warm up JIT
            ZMZeroGcFormatter.WriteInt(buf, 0, 123456, true);
            ZMZeroGcFormatter.WriteFloat(buf, 0, 123.456, 2, true);
            ZMZeroGcFormatter.WriteCountdown(buf, 0, 3661, ZMTimeFormat.HHMMSS);
            ZMZeroGcFormatter.WriteAbbreviated(buf, 0, 1500000, ZMAbbrevLocale.Western, 1);

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
            {
                ZMZeroGcFormatter.WriteInt(buf, 0, i * 1000L - 50000L, true);
                ZMZeroGcFormatter.WriteFloat(buf, 0, i * 0.125, 2, true);
                ZMZeroGcFormatter.WriteCountdown(buf, 0, i * 17, ZMTimeFormat.HHMMSS);
                ZMZeroGcFormatter.WriteAbbreviated(buf, 0, i * 25000L, ZMAbbrevLocale.ChineseSimplified, 1);
            }
            long after = GC.GetAllocatedBytesForCurrentThread();

            Assert.AreEqual(0L, after - before, "ZMZeroGcFormatter hot path must allocate 0 GC bytes.");
        }

        // =========================================================================
        // 2. ZMEmojiPreprocessor & Grapheme Safety Tests
        // =========================================================================

        [Test]
        public void EmojiPreprocessor_AsciiFastPath_ReturnsSameReference()
        {
            var preprocessor = new ZMEmojiPreprocessor(stripRegionFlags: true);
            string ascii = "Hello ZMUIKit 12345!";
            string processed = preprocessor.PreprocessText(ascii);
            Assert.IsTrue(ReferenceEquals(ascii, processed), "ASCII fast-path must not allocate a new string.");
        }

        [Test]
        public void EmojiPreprocessor_StripsVs16AndPreservesRichTextTags()
        {
            var preprocessor = new ZMEmojiPreprocessor(stripRegionFlags: false);
            string input = "<color=#FF0000>Hi \u2764\uFE0F</color> <sprite=0>";
            string output = preprocessor.PreprocessText(input);

            Assert.AreEqual("<color=#FF0000>Hi \u2764</color> <sprite=0>", output);
            Assert.IsFalse(output.Contains("\uFE0F"));
        }

        [Test]
        public void EmojiPreprocessor_StripsRegionalFlags_WhenComplianceEnabled()
        {
            var stripping = new ZMEmojiPreprocessor(stripRegionFlags: true);
            string usFlag = "\U0001F1FA\U0001F1F8";
            string input = "Team " + usFlag + " Win";

            Assert.AreEqual("Team  Win", stripping.PreprocessText(input));

            var keeping = new ZMEmojiPreprocessor(stripRegionFlags: false);
            Assert.AreEqual(input, keeping.PreprocessText(input));
        }

        [Test]
        public void EmojiPreprocessor_MapsZwjSequenceViaFlatTrie()
        {
            // Minimal flat Trie mapping U+1F468 + U+200D + U+1F4BB (Technologist) -> PUA U+E001
            var nodes = new[]
            {
                new ZMEmojiTrieNode { CodePoint = 0, FirstChildIndex = 1, ChildCount = 1, MappedPuaCode = 0 },
                new ZMEmojiTrieNode { CodePoint = 0x1F468, FirstChildIndex = 2, ChildCount = 1, MappedPuaCode = 0 },
                new ZMEmojiTrieNode { CodePoint = 0x200D, FirstChildIndex = 3, ChildCount = 1, MappedPuaCode = 0 },
                new ZMEmojiTrieNode { CodePoint = 0x1F4BB, FirstChildIndex = -1, ChildCount = 0, MappedPuaCode = 0xE001 }
            };

            var preprocessor = new ZMEmojiPreprocessor(stripRegionFlags: false, trieNodes: nodes);
            string input = "Dev \U0001F468\u200D\U0001F4BB!";
            string output = preprocessor.PreprocessText(input);

            Assert.AreEqual("Dev \uE001!", output);
        }

        [Test]
        public void EmojiPreprocessor_SafeTruncate_NeverSplitsSurrogatePairsOrZwjClusters()
        {
            // A (1) + 😀 (2 chars, 1 cluster) + 👍🏽 (4 chars, 1 cluster) + 👨‍👩‍👧‍👦 (11 chars, 1 cluster) + 中 (1)
            string sample = "A\U0001F600\U0001F44D\U0001F3FD\U0001F468\u200D\U0001F469\u200D\U0001F467\u200D\U0001F466中";

            Assert.AreEqual(5, ZMEmojiPreprocessor.CountUnits(sample.AsSpan(), ZMLengthCountMode.GraphemeCluster));
            Assert.AreEqual(9, ZMEmojiPreprocessor.CountUnits(sample.AsSpan(), ZMLengthCountMode.WeightedDisplayWidth));

            for (int limit = 0; limit <= 6; limit++)
            {
                string truncated = ZMEmojiPreprocessor.SafeTruncate(sample, limit, ZMLengthCountMode.GraphemeCluster);
                AssertValidUtf16(truncated);
            }

            Assert.AreEqual("A\U0001F600", ZMEmojiPreprocessor.SafeTruncate(sample, 2, ZMLengthCountMode.GraphemeCluster));
            Assert.AreEqual("A\U0001F600\U0001F44D\U0001F3FD", ZMEmojiPreprocessor.SafeTruncate(sample, 3, ZMLengthCountMode.GraphemeCluster));
        }

        // =========================================================================
        // 3. ZMUITickScheduler Iteration Safety Tests
        // =========================================================================

        private sealed class MockTickable : IZMTickable
        {
            public int TickSlotIndex { get; set; } = -1;
            public int CallCount;
            public Action OnTickCallback;

            public void OnZMTick(float deltaTime, float unscaledDeltaTime)
            {
                CallCount++;
                OnTickCallback?.Invoke();
            }
        }

        [Test]
        public void TickScheduler_HandlesAddAndRemoveDuringIterationSafely()
        {
            var scheduler = new ZMUITickScheduler();
            var a = new MockTickable();
            var b = new MockTickable();
            var c = new MockTickable();
            var d = new MockTickable();

            // During tick 1: 'a' unregisters itself and registers 'd'
            a.OnTickCallback = () =>
            {
                scheduler.Unregister(a);
                scheduler.Register(d);
            };

            scheduler.Register(a);
            scheduler.Register(b);
            scheduler.Register(c);
            Assert.AreEqual(3, scheduler.ActiveCount);

            // Tick 1: a, b, c all execute once; d is deferred until flush
            scheduler.Tick(0.016f, 0.016f);
            Assert.AreEqual(1, a.CallCount);
            Assert.AreEqual(1, b.CallCount);
            Assert.AreEqual(1, c.CallCount);
            Assert.AreEqual(0, d.CallCount);
            Assert.AreEqual(-1, a.TickSlotIndex);
            Assert.AreEqual(3, scheduler.ActiveCount);

            // Tick 2: b, c, d execute; a does not
            scheduler.Tick(0.016f, 0.016f);
            Assert.AreEqual(1, a.CallCount);
            Assert.AreEqual(2, b.CallCount);
            Assert.AreEqual(2, c.CallCount);
            Assert.AreEqual(1, d.CallCount);
        }

        // =========================================================================
        // 4. ZMVertexPool Tests
        // =========================================================================

        [Test]
        public void VertexPool_ReusesReturnedListsAndRejectsOversizedLists()
        {
            ZMVertexPool.Clear();

            List<UIVertex> first;
            using (ZMVertexPool.RentScope(out first, 64))
            {
                first.Add(UIVertex.simpleVert);
                Assert.AreEqual(1, first.Count);
            }

            Assert.AreEqual(1, ZMVertexPool.PooledCount);

            List<UIVertex> second = ZMVertexPool.Rent(64);
            Assert.IsTrue(ReferenceEquals(first, second), "Pool must reuse the previously returned list instance.");
            Assert.AreEqual(0, second.Count);
            ZMVertexPool.Return(second);

            var huge = new List<UIVertex>(ZMVertexPool.MaxRetainedCapacity + 128);
            int beforeHuge = ZMVertexPool.PooledCount;
            ZMVertexPool.Return(huge);
            Assert.AreEqual(beforeHuge, ZMVertexPool.PooledCount, "Oversized list must not be retained in pool.");
        }

        // =========================================================================
        // 5. ZMUIKitServices Static Reset (No-Domain-Reload) Tests
        // =========================================================================

        private sealed class DisposableMockAssetProvider : IUIAssetProvider, IDisposable
        {
            public bool Disposed;
            public UIAssetHandle<T> LoadSync<T>(string key) where T : UnityEngine.Object => default;
            public void LoadAsync<T>(string key, Action<UIAssetHandle<T>> onCompleted, CancellationToken ct = default)
                where T : UnityEngine.Object => onCompleted?.Invoke(default);
            public void Release(in UIAssetHandle handle) { }
            public void Dispose() => Disposed = true;
        }

        [Test]
        public void Services_ResetAll_DisposesCustomProvidersAndRestoresLazyFallbacks()
        {
            var custom = new DisposableMockAssetProvider();
            ZMUIKitServices.RegisterAssetProvider(custom);
            Assert.IsTrue(ReferenceEquals(custom, ZMUIKitServices.AssetProvider));

            ZMUIKitServices.ResetAll();

            Assert.IsTrue(custom.Disposed, "ResetAll must dispose registered IDisposable services.");
            Assert.IsFalse(ZMUIKitServices.HasCustomAssetProvider);
            Assert.IsInstanceOf<DefaultResourcesAssetProvider>(ZMUIKitServices.AssetProvider);
        }

        // =========================================================================
        // 6. Vertex Packing & SafeArea Determinism Tests
        // =========================================================================

        [Test]
        public void VertexChannelPacker_PackByte2_IsLosslessAcrossFullRange()
        {
            byte[] samples = { 0, 1, 64, 127, 128, 200, 254, 255 };
            for (int i = 0; i < samples.Length; i++)
            {
                for (int j = 0; j < samples.Length; j++)
                {
                    float packed = ZMVertexChannelPacker.PackByte2(samples[i], samples[j]);
                    ZMVertexChannelPacker.UnpackByte2(packed, out byte hi, out byte lo);
                    Assert.AreEqual(samples[i], hi);
                    Assert.AreEqual(samples[j], lo);
                }
            }
        }

        [Test]
        public void SafeArea_ComputeNormalizedAnchors_ClampsUltrawideAspectRatio()
        {
            // Simulate 32:9 ultrawide monitor (3840x1080) clamped to 16:9 (1.7778)
            ZMSafeArea.ComputeNormalizedAnchors(
                new Rect(0, 0, 3840, 1080),
                3840,
                1080,
                true, true, true, true,
                16f / 9f,
                out Vector2 min,
                out Vector2 max);

            Assert.AreEqual(0.25f, min.x, 0.001f);
            Assert.AreEqual(0.75f, max.x, 0.001f);
            Assert.AreEqual(0f, min.y, 0.001f);
            Assert.AreEqual(1f, max.y, 0.001f);
        }

        // Helpers
        private static string FormatInt(char[] buf, long v, bool sep)
        {
            int len = ZMZeroGcFormatter.WriteInt(buf, 0, v, sep);
            return new string(buf, 0, len);
        }

        private static string FormatFloat(char[] buf, double v, int dec, bool trim)
        {
            int len = ZMZeroGcFormatter.WriteFloat(buf, 0, v, dec, trim);
            return new string(buf, 0, len);
        }

        private static string FormatCountdown(char[] buf, int sec, ZMTimeFormat fmt)
        {
            int len = ZMZeroGcFormatter.WriteCountdown(buf, 0, sec, fmt);
            return new string(buf, 0, len);
        }

        private static string FormatAbbrev(char[] buf, long v, ZMAbbrevLocale loc)
        {
            int len = ZMZeroGcFormatter.WriteAbbreviated(buf, 0, v, loc, 1);
            return new string(buf, 0, len);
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
