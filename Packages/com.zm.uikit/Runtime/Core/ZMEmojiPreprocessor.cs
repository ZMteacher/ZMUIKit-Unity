using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace ZM.UIKit.Core
{
    /// <summary>
    /// Flat value-type Trie node reserved for zero-GC ZWJ / skin-tone Emoji sequence mapping to PUA code points.
    /// </summary>
    [Serializable]
    public struct ZMEmojiTrieNode
    {
        public int CodePoint;
        public int FirstChildIndex;
        public short ChildCount;
        public int MappedPuaCode;
    }

    public enum ZMLengthCountMode : byte
    {
        /// <summary>Every visual grapheme cluster (ASCII, CJK, single Emoji, or ZWJ Emoji) counts as 1.</summary>
        [InspectorName("字素簇计数 (中/英/Emoji 均计为 1)")]
        GraphemeCluster = 0,

        /// <summary>ASCII counts as 1; CJK and Emoji clusters count as 2 (ideal for nickname width limits).</summary>
        [InspectorName("显示宽度加权 (英文计 1，中文/Emoji 计 2)")]
        WeightedDisplayWidth = 1
    }

    /// <summary>
    /// Zero/low-allocation UTF-16 Emoji preprocessor and Grapheme Cluster boundary utility.
    /// - Fast-path returns pure ASCII strings untouched (0-GC).
    /// - Strips U+FE0F (VS16) and U+FE0E (VS15) outside rich-text tags to prevent missing-glyph tofu boxes in TMP.
    /// - Supports optional Regional/Subdivision Flag compliance stripping (U+1F1E6..U+1F1FF).
    /// - Rewrites matched Unicode emojis into <c>&lt;sprite index=N&gt;</c> when bound to a <see cref="TMP_SpriteAsset"/>
    ///   so Unity 2021 / 2022 / Unity 6 deterministically render full-color Emoji sprites.
    /// - Provides compact flat-array Trie hook for ZWJ Emoji sequences mapped to Private Use Area (PUA).
    /// - Guarantees safe length counting and truncation that NEVER splits UTF-16 surrogate pairs or ZWJ clusters.
    /// </summary>
    public sealed class ZMEmojiPreprocessor : ITextPreprocessor
    {
        private const int VariationSelector15 = 0xFE0E;
        private const int VariationSelector16 = 0xFE0F;
        private const int ZeroWidthJoiner = 0x200D;
        private const int CombiningEnclosingKeycap = 0x20E3;
        private const int RegionalIndicatorStart = 0x1F1E6;
        private const int RegionalIndicatorEnd = 0x1F1FF;
        private const int SkinToneStart = 0x1F3FB;
        private const int SkinToneEnd = 0x1F3FF;
        private const int BlackFlagCodePoint = 0x1F3F4;
        private const int TagCharStart = 0xE0020;
        private const int TagCharEnd = 0xE007F;

        private static readonly StringBuilder s_SharedBuffer = new StringBuilder(256);
        private static readonly char[] s_SharedIntScratch = new char[16];
        private static bool s_SharedInUse;

        private ZMEmojiTrieNode[] m_TrieNodes;
        private TMP_SpriteAsset m_SpriteAsset;
        private bool m_StripRegionFlags;
        private bool m_RewriteUnicodeToSpriteTags;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_SharedBuffer.Clear();
            s_SharedInUse = false;
        }

        public bool StripRegionFlags
        {
            get => m_StripRegionFlags;
            set => m_StripRegionFlags = value;
        }

        public bool RewriteUnicodeToSpriteTags
        {
            get => m_RewriteUnicodeToSpriteTags;
            set => m_RewriteUnicodeToSpriteTags = value;
        }

        public TMP_SpriteAsset SpriteAsset
        {
            get => m_SpriteAsset;
            set => m_SpriteAsset = value;
        }

        public ZMEmojiPreprocessor(
            bool stripRegionFlags = false,
            ZMEmojiTrieNode[] trieNodes = null,
            TMP_SpriteAsset spriteAsset = null,
            bool rewriteUnicodeToSpriteTags = true)
        {
            m_StripRegionFlags = stripRegionFlags;
            m_TrieNodes = trieNodes;
            m_SpriteAsset = spriteAsset;
            m_RewriteUnicodeToSpriteTags = rewriteUnicodeToSpriteTags;
        }

        public void SetTrieNodes(ZMEmojiTrieNode[] trieNodes)
        {
            m_TrieNodes = trieNodes;
        }

        /// <summary>
        /// Cleans variation selectors, optional regional flags, applies Trie ZWJ remapping, and rewrites matched
        /// Unicode emojis into TMP sprite tags while preserving existing rich-text tags verbatim.
        /// </summary>
        public string PreprocessText(string text)
        {
            return Preprocess(text, m_StripRegionFlags, m_SpriteAsset, m_RewriteUnicodeToSpriteTags, m_TrieNodes);
        }

        /// <summary>
        /// Checks whether <paramref name="text"/> requires any cleaning, flag stripping, Trie mapping,
        /// or Emoji sprite tag rewriting under this preprocessor's settings.
        /// Pure ASCII and pure CJK strings return <c>false</c> in O(N) with zero dictionary lookups.
        /// </summary>
        public bool NeedsCleaning(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            bool hasTrie = m_TrieNodes != null && m_TrieNodes.Length > 0;
            ZMEmojiService.EmojiLookupData lookup = (m_RewriteUnicodeToSpriteTags && m_SpriteAsset != null)
                ? ZMEmojiService.GetLookupData(m_SpriteAsset)
                : null;
            return NeedsCleaningInternal(text, m_StripRegionFlags, hasTrie, lookup);
        }

        /// <summary>
        /// Zero-GC single-pass fast-scan checking whether <paramref name="text"/> contains any UTF-16 surrogate pair,
        /// Emoji/variation-selector/ZWJ/keycap/PUA code point, or explicit <c>&lt;sprite</c> tag.
        /// Plain ASCII and CJK strings return <c>false</c> with 0 allocations and without loading any Emoji sprite asset.
        /// </summary>
        public static bool ContainsPotentialEmojiOrSpriteTag(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;

            int len = text.Length;
            for (int i = 0; i < len; i++)
            {
                char c = text[i];
                if (c < 0x00A9)
                {
                    if (c == '<' && len - i >= 7
                        && string.Compare(text, i, "<sprite", 0, 7, StringComparison.OrdinalIgnoreCase) == 0)
                    {
                        return true;
                    }
                    continue;
                }

                if (IsPotentialEmojiChar(c))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Zero-GC single-pass fast-scan checking whether <paramref name="text"/> contains any surrogate pair
        /// or BMP Emoji / VS15 / VS16 / ZWJ / Keycap / PUA character.
        /// </summary>
        public static bool ContainsPotentialEmoji(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;

            int len = text.Length;
            for (int i = 0; i < len; i++)
            {
                char c = text[i];
                if (c < 0x00A9) continue;
                if (IsPotentialEmojiChar(c)) return true;
            }
            return false;
        }

        private static bool IsPotentialEmojiChar(char c)
        {
            // Fast skip standard CJK Unified Ideographs (U+4E00..U+9FFF) & Hangul (U+AC00..U+D7AF)
            if (c >= 0x4E00 && c <= 0xD7FF) return false;
            // UTF-16 surrogate range (covers all SMP emojis U+1F000..U+1FFFF, regional flags, skin tones, etc.)
            if (c >= 0xD800 && c <= 0xDFFF) return true;
            // Variation selectors (VS15 / VS16) & PUA custom mapped emojis
            if (c == VariationSelector16 || c == VariationSelector15) return true;
            if (c >= 0xE000 && c <= 0xF8FF) return true;
            // Common BMP symbols / Dingbats / Arrows / Technical / Keycap / ZWJ
            if (c >= 0x200D && c <= 0x2BFF)
            {
                return c == ZeroWidthJoiner
                    || c == 0x203C || c == 0x2049 || c == CombiningEnclosingKeycap
                    || c == 0x2122 || c == 0x2139
                    || (c >= 0x2194 && c <= 0x21AA)
                    || (c >= 0x2300 && c <= 0x23FF)
                    || c == 0x24C2
                    || (c >= 0x25AA && c <= 0x27BF)
                    || (c >= 0x2934 && c <= 0x2935)
                    || (c >= 0x2B05 && c <= 0x2B55);
            }
            return c == 0x00A9 || c == 0x00AE || c == 0x3030 || c == 0x303D || c == 0x3297 || c == 0x3299;
        }

        /// <summary>
        /// Stateless shared entry point used by <see cref="Components.ZMText"/> when no per-instance custom Trie is needed,
        /// avoiding per-component preprocessor and StringBuilder allocations while remaining 100% reentrancy-safe.
        /// </summary>
        public static string Preprocess(
            string text,
            bool stripRegionFlags,
            TMP_SpriteAsset spriteAsset,
            bool rewriteUnicodeToSpriteTags = true,
            ZMEmojiTrieNode[] trieNodes = null)
        {
            if (string.IsNullOrEmpty(text)) return text;

            bool hasTrie = trieNodes != null && trieNodes.Length > 0;
            ZMEmojiService.EmojiLookupData lookup = (rewriteUnicodeToSpriteTags && spriteAsset != null)
                ? ZMEmojiService.GetLookupData(spriteAsset)
                : null;
            bool hasSpriteRewrite = lookup != null && lookup.CodePointToSpriteIndex.Count > 0;

            if (!NeedsCleaningInternal(text, stripRegionFlags, hasTrie, lookup))
            {
                return text;
            }

            bool acquiredShared = !s_SharedInUse;
            StringBuilder buffer;
            char[] intScratch;
            if (acquiredShared)
            {
                s_SharedInUse = true;
                buffer = s_SharedBuffer;
                intScratch = s_SharedIntScratch;
            }
            else
            {
                buffer = new StringBuilder(text.Length + 16);
                intScratch = new char[16];
            }

            try
            {
                buffer.Clear();
                if (buffer.Capacity < text.Length + 16)
                {
                    buffer.Capacity = text.Length + 16;
                }

                Dictionary<int, int> spriteMap = hasSpriteRewrite ? lookup.CodePointToSpriteIndex : null;
                bool hasBmpSprite = hasSpriteRewrite && lookup.HasBmpCodePoints;

                int len = text.Length;
                int i = 0;
                bool inTag = false;
                bool modified = false;

                while (i < len)
                {
                    char ch = text[i];

                    // Preserve TMP rich-text tags verbatim
                    if (ch == '<')
                    {
                        inTag = true;
                        buffer.Append(ch);
                        i++;
                        continue;
                    }

                    if (inTag)
                    {
                        buffer.Append(ch);
                        if (ch == '>') inTag = false;
                        i++;
                        continue;
                    }

                    int cp = ReadCodePoint(text, i, out int step);

                    // Strip VS15 / VS16 to eliminate empty glyph boxes in TMP
                    if (cp == VariationSelector16 || cp == VariationSelector15)
                    {
                        modified = true;
                        i += step;
                        continue;
                    }

                    // Compliance switch: strip regional indicator flags (U+1F1E6..U+1F1FF) and subdivision tag flags
                    if (stripRegionFlags)
                    {
                        if (IsRegionalIndicator(cp))
                        {
                            modified = true;
                            i += step;
                            continue;
                        }

                        if (cp == BlackFlagCodePoint && HasFollowingTagSequence(text, i + step))
                        {
                            modified = true;
                            i = SkipTagSequence(text, i + step);
                            continue;
                        }
                    }

                    // Compact flat Trie matching for multi-codepoint ZWJ / skin-tone sequences
                    if (hasTrie && TryMatchTrie(trieNodes, text, i, out int matchedEndIndex, out int mappedPua))
                    {
                        modified = true;
                        if (spriteMap != null && spriteMap.TryGetValue(mappedPua, out int puaSpriteIdx))
                        {
                            AppendSpriteTag(buffer, intScratch, puaSpriteIdx);
                        }
                        else
                        {
                            AppendCodePoint(buffer, mappedPua);
                        }
                        i = matchedEndIndex;
                        continue;
                    }

                    // Direct Unicode -> <sprite index=N> rewrite using single-lookup cached sprite map
                    if (spriteMap != null)
                    {
                        bool candidate = cp > 0xFFFF || (hasBmpSprite && lookup.MayContainBmpChar((char)cp));
                        if (candidate && spriteMap.TryGetValue(cp, out int spriteIndex))
                        {
                            modified = true;
                            AppendSpriteTag(buffer, intScratch, spriteIndex);
                            i += step;
                            continue;
                        }
                    }

                    // Copy codepoint (single char or valid surrogate pair)
                    buffer.Append(text, i, step);
                    i += step;
                }

                return modified ? buffer.ToString() : text;
            }
            finally
            {
                if (acquiredShared)
                {
                    buffer.Clear();
                    s_SharedInUse = false;
                }
            }
        }

        /// <summary>
        /// Counts visual grapheme clusters (or display-weighted units) with 0-GC, never splitting surrogates or ZWJ sequences.
        /// </summary>
        public static int CountUnits(ReadOnlySpan<char> text, ZMLengthCountMode mode = ZMLengthCountMode.GraphemeCluster)
        {
            int count = 0;
            int i = 0;
            int len = text.Length;

            while (i < len)
            {
                int next = GetNextGraphemeBoundary(text, i, out int firstCodePoint);
                count += GetClusterWeight(firstCodePoint, next - i, mode);
                i = next;
            }

            return count;
        }

        /// <summary>
        /// Safely truncates <paramref name="text"/> to at most <paramref name="maxUnits"/> visual clusters.
        /// Never splits UTF-16 surrogate pairs, variation selectors, skin-tone modifiers, or ZWJ Emoji sequences.
        /// </summary>
        public static string SafeTruncate(
            string text,
            int maxUnits,
            ZMLengthCountMode mode = ZMLengthCountMode.GraphemeCluster)
        {
            if (string.IsNullOrEmpty(text) || maxUnits <= 0) return string.Empty;

            ReadOnlySpan<char> span = text.AsSpan();
            int units = 0;
            int i = 0;
            int len = span.Length;

            while (i < len)
            {
                int next = GetNextGraphemeBoundary(span, i, out int firstCodePoint);
                int weight = GetClusterWeight(firstCodePoint, next - i, mode);
                if (units + weight > maxUnits)
                {
                    return i == 0 ? string.Empty : text.Substring(0, i);
                }

                units += weight;
                i = next;
            }

            return text;
        }

        /// <summary>
        /// Advances from <paramref name="startIndex"/> to the end of the current Extended Grapheme Cluster.
        /// </summary>
        public static int GetNextGraphemeBoundary(ReadOnlySpan<char> text, int startIndex, out int firstCodePoint)
        {
            int len = text.Length;
            if (startIndex >= len)
            {
                firstCodePoint = 0;
                return len;
            }

            int i = startIndex;
            firstCodePoint = ReadCodePoint(text, i, out int step);
            i += step;

            // Regional Indicator pair (2 indicators form 1 flag glyph)
            if (IsRegionalIndicator(firstCodePoint) && i < len)
            {
                int nextCp = ReadCodePoint(text, i, out int nextStep);
                if (IsRegionalIndicator(nextCp))
                {
                    i += nextStep;
                }
            }

            // Consume trailing extenders: VS15/VS16, skin tone modifiers, combining marks, keycap, tag sequences, and ZWJ chains
            while (i < len)
            {
                int cp = ReadCodePoint(text, i, out int s);

                if (cp == VariationSelector16
                    || cp == VariationSelector15
                    || cp == CombiningEnclosingKeycap
                    || IsSkinToneModifier(cp)
                    || IsCombiningMark(cp)
                    || IsTagChar(cp))
                {
                    i += s;
                    continue;
                }

                if (cp == ZeroWidthJoiner)
                {
                    i += s;
                    if (i < len)
                    {
                        ReadCodePoint(text, i, out int joinedStep);
                        i += joinedStep;
                    }
                    continue;
                }

                break;
            }

            return i;
        }

        /// <summary>
        /// Returns true if the code point belongs to the Regional Indicator Symbol block (U+1F1E6..U+1F1FF).
        /// </summary>
        public static bool IsRegionalIndicatorCodePoint(int codePoint)
        {
            return IsRegionalIndicator(codePoint);
        }

        private static void AppendSpriteTag(StringBuilder buffer, char[] intScratch, int spriteIndex)
        {
            buffer.Append("<sprite index=");
            int digits = ZMZeroGcFormatter.WriteInt(intScratch, 0, spriteIndex, false);
            buffer.Append(intScratch, 0, digits);
            buffer.Append('>');
        }

        private static bool NeedsCleaningInternal(
            string text,
            bool stripFlags,
            bool hasTrie,
            ZMEmojiService.EmojiLookupData lookup)
        {
            bool hasSpriteRewrite = lookup != null && lookup.CodePointToSpriteIndex.Count > 0;
            bool hasBmpSprite = hasSpriteRewrite && lookup.HasBmpCodePoints;

            int len = text.Length;
            for (int i = 0; i < len; i++)
            {
                char c = text[i];
                if (c < 0x80) continue; // Pure ASCII fast skip
                if (c == VariationSelector16 || c == VariationSelector15) return true;
                if (c == ZeroWidthJoiner && hasTrie) return true;
                if (char.IsHighSurrogate(c) && (stripFlags || hasTrie || hasSpriteRewrite)) return true;
                if (hasBmpSprite && lookup.MayContainBmpChar(c)) return true;
            }
            return false;
        }

        private static bool TryMatchTrie(
            ZMEmojiTrieNode[] trieNodes,
            string text,
            int startIndex,
            out int matchedEndIndex,
            out int mappedPua)
        {
            matchedEndIndex = startIndex;
            mappedPua = 0;
            if (trieNodes == null || trieNodes.Length == 0) return false;

            int nodeIndex = 0;
            int cursor = startIndex;
            int len = text.Length;
            bool found = false;

            while (cursor < len)
            {
                int cp = ReadCodePoint(text, cursor, out int step);
                if (cp == VariationSelector16 || cp == VariationSelector15)
                {
                    cursor += step;
                    continue;
                }

                int childIdx = FindChildBinarySearch(trieNodes, nodeIndex, cp);
                if (childIdx < 0) break;

                nodeIndex = childIdx;
                cursor += step;

                int pua = trieNodes[nodeIndex].MappedPuaCode;
                if (pua != 0)
                {
                    mappedPua = pua;
                    matchedEndIndex = cursor;
                    found = true;
                }
            }

            return found;
        }

        private static int FindChildBinarySearch(ZMEmojiTrieNode[] trieNodes, int parentIndex, int codePoint)
        {
            ZMEmojiTrieNode parent = trieNodes[parentIndex];
            if (parent.FirstChildIndex < 0 || parent.ChildCount <= 0) return -1;

            int lo = parent.FirstChildIndex;
            int hi = lo + parent.ChildCount - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int midCp = trieNodes[mid].CodePoint;
                if (midCp == codePoint) return mid;
                if (midCp < codePoint) lo = mid + 1;
                else hi = mid - 1;
            }
            return -1;
        }

        private static bool HasFollowingTagSequence(string text, int index)
        {
            if (index >= text.Length) return false;
            int cp = ReadCodePoint(text, index, out _);
            return IsTagChar(cp);
        }

        private static int SkipTagSequence(string text, int index)
        {
            int len = text.Length;
            while (index < len)
            {
                int cp = ReadCodePoint(text, index, out int step);
                if (!IsTagChar(cp)) break;
                index += step;
            }
            return index;
        }

        private static int ReadCodePoint(string text, int index, out int charCount)
        {
            char c = text[index];
            if (char.IsHighSurrogate(c) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
            {
                charCount = 2;
                return char.ConvertToUtf32(c, text[index + 1]);
            }
            charCount = 1;
            return c;
        }

        private static int ReadCodePoint(ReadOnlySpan<char> text, int index, out int charCount)
        {
            char c = text[index];
            if (char.IsHighSurrogate(c) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
            {
                charCount = 2;
                return char.ConvertToUtf32(c, text[index + 1]);
            }
            charCount = 1;
            return c;
        }

        private static void AppendCodePoint(StringBuilder sb, int codePoint)
        {
            if (codePoint <= 0xFFFF)
            {
                sb.Append((char)codePoint);
            }
            else
            {
                int adjusted = codePoint - 0x10000;
                sb.Append((char)(0xD800 + (adjusted >> 10)));
                sb.Append((char)(0xDC00 + (adjusted & 0x3FF)));
            }
        }

        private static int GetClusterWeight(int firstCodePoint, int clusterCharLen, ZMLengthCountMode mode)
        {
            if (mode == ZMLengthCountMode.GraphemeCluster) return 1;
            if (clusterCharLen == 1 && firstCodePoint <= 0x7F) return 1;
            return 2;
        }

        private static bool IsRegionalIndicator(int cp) => cp >= RegionalIndicatorStart && cp <= RegionalIndicatorEnd;
        private static bool IsSkinToneModifier(int cp) => cp >= SkinToneStart && cp <= SkinToneEnd;
        private static bool IsTagChar(int cp) => cp >= TagCharStart && cp <= TagCharEnd;

        private static bool IsCombiningMark(int cp)
        {
            return (cp >= 0x0300 && cp <= 0x036F)
                || (cp >= 0x064B && cp <= 0x065F) // Arabic Tashkeel diacritics
                || (cp >= 0x1AB0 && cp <= 0x1AFF)
                || (cp >= 0x1DC0 && cp <= 0x1DFF)
                || (cp >= 0x20D0 && cp <= 0x20FF)
                || (cp >= 0xFE20 && cp <= 0xFE2F);
        }
    }
}
