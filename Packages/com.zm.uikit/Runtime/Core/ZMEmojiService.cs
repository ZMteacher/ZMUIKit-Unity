using System.Collections.Generic;
using TMPro;
using UnityEngine;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Core
{
    /// <summary>
    /// Zero-configuration Emoji sprite asset service.
    /// Automatically loads <c>Resources/Emoji/ZMEmoji_Lite</c> on demand, caches O(1) Unicode-to-SpriteIndex
    /// lookup tables per <see cref="TMP_SpriteAsset"/>, and resets cleanly on SubsystemRegistration.
    /// </summary>
    public static class ZMEmojiService
    {
        internal sealed class EmojiLookupData
        {
            public readonly Dictionary<int, int> CodePointToSpriteIndex;
            // 256-bit bitmap covering all 256 BMP high-byte pages (codepoint >> 8 for U+0000..U+FFFF).
            // Occupies 32 bytes and enables O(1) bit-test fast skip for all CJK (U+4E00..U+9FFF) & non-emoji BMP chars!
            public readonly uint[] BmpPageMask = new uint[8];
            public bool HasBmpCodePoints;

            public EmojiLookupData(int capacity)
            {
                CodePointToSpriteIndex = new Dictionary<int, int>(capacity);
            }

            public bool MayContainBmpChar(char c)
            {
                int page = c >> 8;
                return (BmpPageMask[page >> 5] & (1u << (page & 31))) != 0;
            }
        }

        public const string DefaultLiteSpriteAssetPath = "Emoji/ZMEmoji_Lite";

        private static UIAssetHandle<TMP_SpriteAsset> s_DefaultHandle;
        private static TMP_SpriteAsset s_DefaultAsset;
        private static bool s_DefaultAttempted;

        private static readonly Dictionary<int, EmojiLookupData> s_UnicodeLookupCache =
            new Dictionary<int, EmojiLookupData>(4);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatics()
        {
            if (s_DefaultHandle.IsValid)
            {
                s_DefaultHandle.Release();
                s_DefaultHandle = default;
            }
            s_DefaultAsset = null;
            s_DefaultAttempted = false;
            s_UnicodeLookupCache.Clear();
        }

        /// <summary>
        /// Returns the built-in Lite Emoji <see cref="TMP_SpriteAsset"/> (loaded via SPI or Resources fallback).
        /// Safe in both EditMode and PlayMode.
        /// </summary>
        public static TMP_SpriteAsset GetDefaultSpriteAsset()
        {
            if (s_DefaultAsset != null) return s_DefaultAsset;
            if (s_DefaultAttempted && Application.isPlaying) return null;

            s_DefaultAttempted = true;

            if (Application.isPlaying)
            {
                UIAssetHandle<TMP_SpriteAsset> handle =
                    ZMUIKitServices.AssetProvider.LoadSync<TMP_SpriteAsset>(DefaultLiteSpriteAssetPath);
                if (handle.IsValid)
                {
                    s_DefaultHandle = handle;
                    s_DefaultAsset = handle.Asset;
                    return s_DefaultAsset;
                }
            }

            s_DefaultAsset = Resources.Load<TMP_SpriteAsset>(DefaultLiteSpriteAssetPath);
            return s_DefaultAsset;
        }

        /// <summary>
        /// Allows host projects to override the default Emoji sprite asset at runtime (e.g. after loading a Full pack).
        /// </summary>
        public static void SetDefaultSpriteAsset(TMP_SpriteAsset spriteAsset)
        {
            if (s_DefaultHandle.IsValid)
            {
                s_DefaultHandle.Release();
                s_DefaultHandle = default;
            }

            s_DefaultAsset = spriteAsset;
            s_DefaultAttempted = true;
            if (spriteAsset != null)
            {
                InvalidateLookup(spriteAsset);
            }
        }

        /// <summary>
        /// O(1) lookup from Unicode scalar code point to sprite character index inside <paramref name="spriteAsset"/>.
        /// </summary>
        public static bool TryGetSpriteIndex(TMP_SpriteAsset spriteAsset, int codePoint, out int spriteIndex)
        {
            if (spriteAsset == null || codePoint <= 0)
            {
                spriteIndex = -1;
                return false;
            }

            EmojiLookupData data = GetOrBuildUnicodeLookup(spriteAsset);
            if (codePoint <= 0xFFFF && (!data.HasBmpCodePoints || !data.MayContainBmpChar((char)codePoint)))
            {
                spriteIndex = -1;
                return false;
            }

            return data.CodePointToSpriteIndex.TryGetValue(codePoint, out spriteIndex);
        }

        internal static EmojiLookupData GetLookupData(TMP_SpriteAsset spriteAsset)
        {
            return spriteAsset != null ? GetOrBuildUnicodeLookup(spriteAsset) : null;
        }

        public static void InvalidateLookup(TMP_SpriteAsset spriteAsset)
        {
            if (spriteAsset != null)
            {
                s_UnicodeLookupCache.Remove(spriteAsset.GetInstanceID());
            }
        }

        private static EmojiLookupData GetOrBuildUnicodeLookup(TMP_SpriteAsset spriteAsset)
        {
            int id = spriteAsset.GetInstanceID();
            if (s_UnicodeLookupCache.TryGetValue(id, out EmojiLookupData cached))
            {
                return cached;
            }

            List<TMP_SpriteCharacter> table = spriteAsset.spriteCharacterTable;
            int count = table != null ? table.Count : 0;
            var data = new EmojiLookupData(count > 0 ? count : 16);

            for (int i = 0; i < count; i++)
            {
                TMP_SpriteCharacter ch = table[i];
                if (ch == null) continue;

                int unicode = (int)ch.unicode;
                if (unicode > 0 && !data.CodePointToSpriteIndex.ContainsKey(unicode))
                {
                    data.CodePointToSpriteIndex[unicode] = i;
                    if (unicode <= 0xFFFF)
                    {
                        int page = unicode >> 8;
                        data.BmpPageMask[page >> 5] |= 1u << (page & 31);
                        data.HasBmpCodePoints = true;
                    }
                }
            }

            s_UnicodeLookupCache[id] = data;
            return data;
        }
    }
}
