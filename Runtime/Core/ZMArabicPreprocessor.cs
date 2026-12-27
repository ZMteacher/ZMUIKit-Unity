using System;
using System.Collections.Generic;
using System.Text;
using ZM.UIKit.Components;

namespace ZM.UIKit.Core
{
    /// <summary>
    /// Built-in zero-dependency Arabic Contextual Shaper + Lightweight BiDi Reordering Preprocessor.
    /// - Converts standard Arabic block (U+0621..U+064A) into Presentation Forms-B (U+FE70..U+FEFF)
    ///   using Isolated / Final / Initial / Medial contextual rules;
    /// - Handles mandatory Lam-Alef ligatures (لا / لأ / لإ / لآ) and skips Tashkeel diacritics transparently;
    /// - Reorders RTL lines for visual Left-to-Right TMP rendering while keeping embedded LTR runs
    ///   (English words, player IDs, numbers, percentages like "+1250", "VIP 8") in forward LTR order;
    /// - Preserves TMP rich-text tags (&lt;color=...&gt;, &lt;/color&gt;, &lt;size=...&gt;, &lt;sprite index=N&gt;) intact without reversing them.
    /// </summary>
    public sealed class ZMArabicPreprocessor : IZMTextPreprocessor
    {
        private readonly struct ArabicForms
        {
            public readonly char Isolated;
            public readonly char Final;
            public readonly char Initial;
            public readonly char Medial;
            public readonly bool JoinsLeft; // True for dual-joining letters; false for right-joining only

            public ArabicForms(char isolated, char finalForm, char initial, char medial, bool joinsLeft)
            {
                Isolated = isolated;
                Final = finalForm;
                Initial = initial;
                Medial = medial;
                JoinsLeft = joinsLeft;
            }
        }

        private enum TokenKind : byte
        {
            Rtl = 0,
            Ltr = 1,
            Neutral = 2,
            SpriteTag = 3,
            OpenTag = 4,
            CloseTag = 5
        }

        private struct TagSpan
        {
            public int Start;
            public int Length;
            public TokenKind Kind;
        }

        private struct LineToken
        {
            public TokenKind Kind;
            public int Start;
            public int Length;
            public int TagIndex;
        }

        // Lookup table indexed by (codePoint - 0x0621), covering U+0621 (Hamza) through U+064A (Yeh)
        private static readonly ArabicForms[] s_FormsTable = BuildFormsTable();

        // Reusable zero-temp-container buffers (only the final output string is allocated per call)
        private char[] m_TaggedChars = new char[128];
        private int m_TaggedLen;
        private char[] m_ShapedChars = new char[128];
        private int m_ShapedLen;
        private char[] m_OutputChars = new char[128];
        private int m_OutputLen;

        private readonly StringBuilder m_LineResult = new StringBuilder(128);
        private readonly List<TagSpan> m_ExtractedTags = new List<TagSpan>(16);
        private readonly List<LineToken> m_Tokens = new List<LineToken>(32);
        private readonly List<LineToken> m_VisualTokens = new List<LineToken>(32);
        private readonly Stack<int> m_OpenTagIndexStack = new Stack<int>(8);

        private const char TagPlaceholderBase = '\uE800';
        private const int MaxTagPlaceholders = 256;

        /// <summary>
        /// Processes a string with Arabic contextual shaping and lightweight BiDi reordering.
        /// Pure LTR strings without RTL/Arabic/Hebrew/BiDi code points return unchanged (0-GC fast-path).
        /// </summary>
        public string Process(string input, bool isRightToLeft)
        {
            if (string.IsNullOrEmpty(input)) return input;
            if (!ContainsRtlOrBidi(input, 0, input.Length)) return input;

            // Process line-by-line so multi-line paragraphs preserve line order top-to-bottom
            if (input.IndexOf('\n') < 0)
            {
                ProcessSingleLineToOutputBuffer(input, 0, input.Length);
                return new string(m_OutputChars, 0, m_OutputLen);
            }

            m_LineResult.Clear();
            if (m_LineResult.Capacity < input.Length + 16)
            {
                m_LineResult.Capacity = input.Length + 16;
            }

            int start = 0;
            int len = input.Length;
            while (start <= len)
            {
                int nl = input.IndexOf('\n', start);
                int end = nl >= 0 ? nl : len;
                bool hasCr = end > start && input[end - 1] == '\r';
                int lineLen = hasCr ? (end - start - 1) : (end - start);

                if (lineLen > 0)
                {
                    if (ContainsRtlOrBidi(input, start, lineLen))
                    {
                        ProcessSingleLineToOutputBuffer(input, start, lineLen);
                        m_LineResult.Append(m_OutputChars, 0, m_OutputLen);
                    }
                    else
                    {
                        m_LineResult.Append(input, start, lineLen);
                    }
                }

                if (nl < 0) break;
                if (hasCr) m_LineResult.Append('\r');
                m_LineResult.Append('\n');
                start = nl + 1;
            }

            return m_LineResult.ToString();
        }

        /// <summary>
        /// Zero-GC single-pass fast-scan checking whether <paramref name="text"/> contains any Arabic,
        /// Hebrew, or BiDi control code point. Pure ASCII/CJK/Latin strings return <c>false</c> with 0 allocations.
        /// </summary>
        public static bool ContainsRtlOrBidi(string text)
        {
            return !string.IsNullOrEmpty(text) && ContainsRtlOrBidi(text, 0, text.Length);
        }

        public static bool ContainsRtlOrBidi(string text, int start, int length)
        {
            if (string.IsNullOrEmpty(text) || length <= 0) return false;
            int end = start + length;
            for (int i = start; i < end; i++)
            {
                char c = text[i];
                if (c < 0x0590) continue; // O(1) fast skip for ASCII, Latin, Greek, Cyrillic, etc.
                if (IsRtlOrBidiCodePoint(c))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Returns true if <paramref name="c"/> is in Arabic (<c>U+0600..U+06FF</c>, <c>U+0750..U+08FF</c>,
        /// <c>U+FB50..U+FDFF</c>, <c>U+FE70..U+FEFF</c>), Hebrew (<c>U+0590..U+05FF</c>),
        /// or a Unicode BiDi control character (<c>U+200E..U+200F</c>, <c>U+202A..U+202E</c>, <c>U+2066..U+2069</c>).
        /// </summary>
        public static bool IsRtlOrBidiCodePoint(char c)
        {
            if (c < 0x0590) return false;
            if (c <= 0x05FF) return true; // Hebrew U+0590..U+05FF
            if (c <= 0x06FF) return true; // Arabic U+0600..U+06FF (includes U+061C ALM)
            if (c >= 0x0750 && c <= 0x08FF) return true; // Arabic Supplement & Extended U+0750..U+08FF
            if (c >= 0x200E && c <= 0x2069)
            {
                return c <= 0x200F
                    || (c >= 0x202A && c <= 0x202E)
                    || c >= 0x2066;
            }
            if (c >= 0xFB50 && c <= 0xFDFF) return true; // Arabic Presentation Forms-A
            if (c >= 0xFE70 && c <= 0xFEFF) return true; // Arabic Presentation Forms-B
            return false;
        }

        public static bool ContainsArabic(string text)
        {
            return !string.IsNullOrEmpty(text) && ContainsArabic(text, 0, text.Length);
        }

        private static bool ContainsArabic(string text, int start, int length)
        {
            int end = start + length;
            for (int i = start; i < end; i++)
            {
                char c = text[i];
                if (c < 0x0600) continue;
                if ((c <= 0x06FF)
                    || (c >= 0x0750 && c <= 0x08FF)
                    || (c >= 0xFB50 && c <= 0xFDFF)
                    || (c >= 0xFE70 && c <= 0xFEFF))
                {
                    return true;
                }
            }
            return false;
        }

        private static void EnsureCapacity(ref char[] buffer, int needed)
        {
            if (buffer.Length >= needed) return;
            int nextSize = buffer.Length;
            while (nextSize < needed) nextSize <<= 1;
            Array.Resize(ref buffer, nextSize);
        }

        private void ProcessSingleLineToOutputBuffer(string source, int lineStart, int lineLen)
        {
            // Step 1: Extract TMP rich-text tags (<...>) into PUA placeholders without allocating tag Substrings
            m_ExtractedTags.Clear();
            ExtractRichTextTags(source, lineStart, lineLen);

            // Step 2: Apply Arabic contextual 4-form shaping + Lam-Alef ligatures into m_ShapedChars (0-GC)
            ShapeArabic();

            // Step 3: Tokenize as (Start, Length) slices, reorder BiDi & restore tags directly into m_OutputChars (0-GC)
            ReorderBiDiAndRestoreTags(source);
        }

        private void ExtractRichTextTags(string source, int lineStart, int lineLen)
        {
            EnsureCapacity(ref m_TaggedChars, lineLen);
            m_TaggedLen = 0;

            int end = lineStart + lineLen;
            int i = lineStart;

            while (i < end)
            {
                char ch = source[i];
                if (ch == '<')
                {
                    int close = source.IndexOf('>', i + 1, end - (i + 1));
                    if (close > i && m_ExtractedTags.Count < MaxTagPlaceholders)
                    {
                        int tagIdx = m_ExtractedTags.Count;
                        int tagLen = close - i + 1;
                        m_ExtractedTags.Add(new TagSpan
                        {
                            Start = i,
                            Length = tagLen,
                            Kind = ClassifyTag(source, i, tagLen)
                        });
                        m_TaggedChars[m_TaggedLen++] = (char)(TagPlaceholderBase + tagIdx);
                        i = close + 1;
                        continue;
                    }
                }

                m_TaggedChars[m_TaggedLen++] = ch;
                i++;
            }
        }

        private void ShapeArabic()
        {
            EnsureCapacity(ref m_ShapedChars, m_TaggedLen);
            m_ShapedLen = 0;

            char[] input = m_TaggedChars;
            int len = m_TaggedLen;

            for (int i = 0; i < len; i++)
            {
                char curr = input[i];

                if (!IsShapeableArabic(curr))
                {
                    m_ShapedChars[m_ShapedLen++] = curr;
                    continue;
                }

                // Determine whether previous non-tashkeel character connects to the left
                bool prevConnects = HasPreviousLeftJoiningLetter(input, i);

                // Mandatory Lam-Alef ligature check: Lam (U+0644) followed by Alef variant (ignoring intermediate tashkeel)
                if (curr == '\u0644')
                {
                    int nextIdx = FindNextNonTashkeelIndex(input, len, i + 1);
                    if (nextIdx >= 0 && TryGetLamAlefLigature(input[nextIdx], prevConnects, out char ligature))
                    {
                        m_ShapedChars[m_ShapedLen++] = ligature;
                        // Preserve any intermediate tashkeel diacritics between Lam and Alef
                        for (int t = i + 1; t < nextIdx; t++)
                        {
                            m_ShapedChars[m_ShapedLen++] = input[t];
                        }
                        i = nextIdx;
                        continue;
                    }
                }

                ArabicForms forms = GetForms(curr);
                bool nextConnects = forms.JoinsLeft && HasNextRightJoiningLetter(input, len, i);

                char shaped;
                if (prevConnects && nextConnects) shaped = forms.Medial;
                else if (prevConnects) shaped = forms.Final;
                else if (nextConnects) shaped = forms.Initial;
                else shaped = forms.Isolated;

                m_ShapedChars[m_ShapedLen++] = shaped;
            }
        }

        private void ReorderBiDiAndRestoreTags(string source)
        {
            m_Tokens.Clear();
            char[] shaped = m_ShapedChars;
            int len = m_ShapedLen;
            int i = 0;

            while (i < len)
            {
                char c = shaped[i];

                if (IsTagPlaceholder(c, out int tagIdx))
                {
                    m_Tokens.Add(new LineToken
                    {
                        Kind = m_ExtractedTags[tagIdx].Kind,
                        TagIndex = tagIdx
                    });
                    i++;
                    continue;
                }

                if (IsRtlChar(c))
                {
                    int start = i;
                    i++;
                    while (i < len && (IsRtlChar(shaped[i]) || IsTashkeel(shaped[i])))
                    {
                        i++;
                    }
                    m_Tokens.Add(new LineToken
                    {
                        Kind = TokenKind.Rtl,
                        Start = start,
                        Length = i - start,
                        TagIndex = -1
                    });
                    continue;
                }

                if (IsLtrRunStart(shaped, len, i))
                {
                    int start = i;
                    i++;
                    while (i < len && IsLtrRunContinuation(shaped, len, i))
                    {
                        i++;
                    }
                    // Trim trailing spaces from LTR run so spaces stay neutral between runs
                    int end = i;
                    while (end > start + 1 && shaped[end - 1] == ' ')
                    {
                        end--;
                    }
                    m_Tokens.Add(new LineToken
                    {
                        Kind = TokenKind.Ltr,
                        Start = start,
                        Length = end - start,
                        TagIndex = -1
                    });
                    i = end;
                    continue;
                }

                // Neutral character (space, punctuation, mirrored brackets)
                int nStart = i;
                i++;
                while (i < len
                    && !IsTagPlaceholder(shaped[i], out _)
                    && !IsRtlChar(shaped[i])
                    && !IsLtrRunStart(shaped, len, i))
                {
                    i++;
                }

                m_Tokens.Add(new LineToken
                {
                    Kind = TokenKind.Neutral,
                    Start = nStart,
                    Length = i - nStart,
                    TagIndex = -1
                });
            }

            // Emit tokens in RTL visual order (right-to-left => reverse token sequence),
            // while swapping OpenTag/CloseTag order so <color=...> ALWAYS precedes </color> for TMP!
            m_OpenTagIndexStack.Clear();
            m_VisualTokens.Clear();

            for (int t = m_Tokens.Count - 1; t >= 0; t--)
            {
                LineToken tok = m_Tokens[t];
                if (tok.Kind == TokenKind.CloseTag)
                {
                    // Find matching opening tag earlier in logical order so it opens first visually
                    int openIdx = FindMatchingOpenTag(m_Tokens, t);
                    if (openIdx >= 0)
                    {
                        m_VisualTokens.Add(m_Tokens[openIdx]);
                        m_OpenTagIndexStack.Push(tok.TagIndex);
                        continue;
                    }
                }
                else if (tok.Kind == TokenKind.OpenTag && m_OpenTagIndexStack.Count > 0)
                {
                    m_VisualTokens.Add(new LineToken
                    {
                        Kind = TokenKind.CloseTag,
                        TagIndex = m_OpenTagIndexStack.Pop()
                    });
                    continue;
                }

                m_VisualTokens.Add(tok);
            }

            while (m_OpenTagIndexStack.Count > 0)
            {
                m_VisualTokens.Add(new LineToken
                {
                    Kind = TokenKind.CloseTag,
                    TagIndex = m_OpenTagIndexStack.Pop()
                });
            }

            // Compute exact output length and write directly into m_OutputChars (zero per-token allocations)
            int totalOutLen = 0;
            for (int t = 0; t < m_VisualTokens.Count; t++)
            {
                LineToken vt = m_VisualTokens[t];
                totalOutLen += vt.TagIndex >= 0 ? m_ExtractedTags[vt.TagIndex].Length : vt.Length;
            }

            EnsureCapacity(ref m_OutputChars, totalOutLen);
            m_OutputLen = 0;

            for (int t = 0; t < m_VisualTokens.Count; t++)
            {
                LineToken vt = m_VisualTokens[t];
                if (vt.TagIndex >= 0)
                {
                    TagSpan span = m_ExtractedTags[vt.TagIndex];
                    source.CopyTo(span.Start, m_OutputChars, m_OutputLen, span.Length);
                    m_OutputLen += span.Length;
                }
                else if (vt.Kind == TokenKind.Rtl)
                {
                    AppendReversedWithDiacritics(shaped, vt.Start, vt.Length);
                }
                else if (vt.Kind == TokenKind.Neutral)
                {
                    AppendMirroredAndReversedNeutral(shaped, vt.Start, vt.Length);
                }
                else
                {
                    Array.Copy(shaped, vt.Start, m_OutputChars, m_OutputLen, vt.Length);
                    m_OutputLen += vt.Length;
                }
            }
        }

        private static int FindMatchingOpenTag(List<LineToken> tokens, int closeIdx)
        {
            int depth = 0;
            for (int i = closeIdx - 1; i >= 0; i--)
            {
                if (tokens[i].Kind == TokenKind.CloseTag) depth++;
                else if (tokens[i].Kind == TokenKind.OpenTag)
                {
                    if (depth == 0) return i;
                    depth--;
                }
            }
            return -1;
        }

        private static TokenKind ClassifyTag(string source, int start, int length)
        {
            if (length >= 2 && source[start] == '<' && source[start + 1] == '/')
            {
                return TokenKind.CloseTag;
            }
            if (StartsWithOrdinalIgnoreCase(source, start, length, "<sprite")
                || StartsWithOrdinalIgnoreCase(source, start, length, "<br")
                || StartsWithOrdinalIgnoreCase(source, start, length, "<space"))
            {
                return TokenKind.SpriteTag;
            }
            return TokenKind.OpenTag;
        }

        private static bool StartsWithOrdinalIgnoreCase(string source, int start, int length, string prefix)
        {
            int pLen = prefix.Length;
            if (length < pLen) return false;
            return string.Compare(source, start, prefix, 0, pLen, StringComparison.OrdinalIgnoreCase) == 0;
        }

        private void AppendReversedWithDiacritics(char[] s, int start, int length)
        {
            int i = start + length - 1;
            while (i >= start)
            {
                // Keep trailing diacritics attached right after their base glyph in visual order
                int clusterEnd = i;
                while (i > start && IsTashkeel(s[i]))
                {
                    i--;
                }
                int clusterStart = i;
                for (int k = clusterStart; k <= clusterEnd; k++)
                {
                    m_OutputChars[m_OutputLen++] = s[k];
                }
                i = clusterStart - 1;
            }
        }

        private void AppendMirroredAndReversedNeutral(char[] s, int start, int length)
        {
            for (int i = 0; i < length; i++)
            {
                m_OutputChars[m_OutputLen++] = MirrorBracket(s[start + length - 1 - i]);
            }
        }

        private static char MirrorBracket(char c)
        {
            switch (c)
            {
                case '(': return ')';
                case ')': return '(';
                case '[': return ']';
                case ']': return '[';
                case '{': return '}';
                case '}': return '{';
                case '«': return '»';
                case '»': return '«';
                default: return c;
            }
        }

        private static bool IsTagPlaceholder(char c, out int index)
        {
            if (c >= TagPlaceholderBase && c < TagPlaceholderBase + MaxTagPlaceholders)
            {
                index = c - TagPlaceholderBase;
                return true;
            }
            index = -1;
            return false;
        }

        private static bool IsRtlChar(char c)
        {
            if (c < 0x0590) return false;
            return (c <= 0x05FF)
                || (c >= 0x0600 && c <= 0x06FF && !IsTashkeel(c))
                || (c >= 0x0750 && c <= 0x08FF)
                || (c >= 0xFB50 && c <= 0xFDFF)
                || (c >= 0xFE70 && c <= 0xFEFF);
        }

        private static bool IsLtrRunStart(char[] s, int len, int idx)
        {
            char c = s[idx];
            if (IsAsciiLetterOrDigit(c)) return true;

            // Signed numbers like "+1250", "-50%"
            if ((c == '+' || c == '-') && idx + 1 < len && char.IsDigit(s[idx + 1]))
            {
                return true;
            }

            return false;
        }

        private static bool IsLtrRunContinuation(char[] s, int len, int idx)
        {
            char c = s[idx];
            if (IsAsciiLetterOrDigit(c)) return true;
            if (c == '%' || c == '.' || c == ',' || c == ':' || c == '_' || c == '/' || c == '+' || c == '-')
            {
                // Keep punctuation inside LTR run if followed by LTR or '%' terminator
                if (c == '%') return true;
                return idx + 1 < len && IsAsciiLetterOrDigit(s[idx + 1]);
            }
            if (c == ' ')
            {
                // Keep single space linking two LTR words/tokens (e.g. "VIP 8", "ZMUIKit v2.0")
                return idx + 1 < len && IsLtrRunStart(s, len, idx + 1);
            }
            return false;
        }

        private static bool IsAsciiLetterOrDigit(char c)
        {
            return (c >= 'A' && c <= 'Z')
                || (c >= 'a' && c <= 'z')
                || (c >= '0' && c <= '9');
        }

        private static bool IsTashkeel(char c)
        {
            return (c >= 0x064B && c <= 0x065F) || c == 0x0670;
        }

        private static bool IsShapeableArabic(char c)
        {
            if (c < 0x0621 || c > 0x064A) return false;
            return s_FormsTable[c - 0x0621].Isolated != '\0';
        }

        private static ArabicForms GetForms(char c)
        {
            return s_FormsTable[c - 0x0621];
        }

        private bool HasPreviousLeftJoiningLetter(char[] s, int index)
        {
            for (int i = index - 1; i >= 0; i--)
            {
                char c = s[i];
                if (IsTashkeel(c)) continue;
                if (IsTagPlaceholder(c, out int tagIdx))
                {
                    if (tagIdx >= 0 && tagIdx < m_ExtractedTags.Count
                        && m_ExtractedTags[tagIdx].Kind == TokenKind.SpriteTag)
                    {
                        return false;
                    }
                    continue;
                }
                if (!IsShapeableArabic(c)) return false;
                return GetForms(c).JoinsLeft;
            }
            return false;
        }

        private static bool HasNextRightJoiningLetter(char[] s, int len, int index)
        {
            int nextIdx = FindNextNonTashkeelIndex(s, len, index + 1);
            if (nextIdx < 0) return false;
            return IsShapeableArabic(s[nextIdx]);
        }

        private static int FindNextNonTashkeelIndex(char[] s, int len, int startIndex)
        {
            for (int i = startIndex; i < len; i++)
            {
                if (IsTashkeel(s[i])) continue;
                return i;
            }
            return -1;
        }

        private static bool TryGetLamAlefLigature(char alefChar, bool prevConnects, out char ligature)
        {
            switch (alefChar)
            {
                case '\u0622': // Alef with Madda Above (لآ)
                    ligature = prevConnects ? '\uFEF6' : '\uFEF5';
                    return true;
                case '\u0623': // Alef with Hamza Above (لأ)
                    ligature = prevConnects ? '\uFEF8' : '\uFEF7';
                    return true;
                case '\u0625': // Alef with Hamza Below (لإ)
                    ligature = prevConnects ? '\uFEFA' : '\uFEF9';
                    return true;
                case '\u0627': // Alef (لا)
                    ligature = prevConnects ? '\uFEFC' : '\uFEFB';
                    return true;
                default:
                    ligature = '\0';
                    return false;
            }
        }

        private static ArabicForms[] BuildFormsTable()
        {
            var t = new ArabicForms[0x064A - 0x0621 + 1];

            void Set(char c, char iso, char fin, char ini, char med, bool joinsLeft)
            {
                t[c - 0x0621] = new ArabicForms(iso, fin, ini, med, joinsLeft);
            }

            // Right-joining only (JoinsLeft = false)
            Set('\u0621', '\uFE80', '\uFE80', '\uFE80', '\uFE80', false); // Hamza
            Set('\u0622', '\uFE81', '\uFE82', '\uFE81', '\uFE82', false); // Alef Madda
            Set('\u0623', '\uFE83', '\uFE84', '\uFE83', '\uFE84', false); // Alef Hamza Above
            Set('\u0624', '\uFE85', '\uFE86', '\uFE85', '\uFE86', false); // Waw Hamza
            Set('\u0625', '\uFE87', '\uFE88', '\uFE87', '\uFE88', false); // Alef Hamza Below
            Set('\u0627', '\uFE8D', '\uFE8E', '\uFE8D', '\uFE8E', false); // Alef
            Set('\u0629', '\uFE93', '\uFE94', '\uFE93', '\uFE94', false); // Teh Marbuta
            Set('\u062F', '\uFEA9', '\uFEAA', '\uFEA9', '\uFEAA', false); // Dal
            Set('\u0630', '\uFEAB', '\uFEAC', '\uFEAB', '\uFEAC', false); // Thal
            Set('\u0631', '\uFEAD', '\uFEAE', '\uFEAD', '\uFEAE', false); // Reh
            Set('\u0632', '\uFEAF', '\uFEB0', '\uFEAF', '\uFEB0', false); // Zain
            Set('\u0648', '\uFEED', '\uFEEE', '\uFEED', '\uFEEE', false); // Waw
            Set('\u0649', '\uFEEF', '\uFEF0', '\uFEEF', '\uFEF0', false); // Alef Maksura

            // Dual-joining letters (JoinsLeft = true)
            Set('\u0626', '\uFE89', '\uFE8A', '\uFE8B', '\uFE8C', true);  // Yeh Hamza
            Set('\u0628', '\uFE8F', '\uFE90', '\uFE91', '\uFE92', true);  // Beh
            Set('\u062A', '\uFE95', '\uFE96', '\uFE97', '\uFE98', true);  // Teh
            Set('\u062B', '\uFE99', '\uFE9A', '\uFE9B', '\uFE9C', true);  // Theh
            Set('\u062C', '\uFE9D', '\uFE9E', '\uFE9F', '\uFEA0', true);  // Jeem
            Set('\u062D', '\uFEA1', '\uFEA2', '\uFEA3', '\uFEA4', true);  // Hah
            Set('\u062E', '\uFEA5', '\uFEA6', '\uFEA7', '\uFEA8', true);  // Khah
            Set('\u0633', '\uFEB1', '\uFEB2', '\uFEB3', '\uFEB4', true);  // Seen
            Set('\u0634', '\uFEB5', '\uFEB6', '\uFEB7', '\uFEB8', true);  // Sheen
            Set('\u0635', '\uFEB9', '\uFEBA', '\uFEBB', '\uFEBC', true);  // Sad
            Set('\u0636', '\uFEBD', '\uFEBE', '\uFEBF', '\uFEC0', true);  // Dad
            Set('\u0637', '\uFEC1', '\uFEC2', '\uFEC3', '\uFEC4', true);  // Tah
            Set('\u0638', '\uFEC5', '\uFEC6', '\uFEC7', '\uFEC8', true);  // Zah
            Set('\u0639', '\uFEC9', '\uFECA', '\uFECB', '\uFECC', true);  // Ain
            Set('\u063A', '\uFECD', '\uFECE', '\uFECF', '\uFED0', true);  // Ghain
            Set('\u0640', '\u0640', '\u0640', '\u0640', '\u0640', true);  // Tatweel
            Set('\u0641', '\uFED1', '\uFED2', '\uFED3', '\uFED4', true);  // Feh
            Set('\u0642', '\uFED5', '\uFED6', '\uFED7', '\uFED8', true);  // Qaf
            Set('\u0643', '\uFED9', '\uFEDA', '\uFEDB', '\uFEDC', true);  // Kaf
            Set('\u0644', '\uFEDD', '\uFEDE', '\uFEDF', '\uFEE0', true);  // Lam
            Set('\u0645', '\uFEE1', '\uFEE2', '\uFEE3', '\uFEE4', true);  // Meem
            Set('\u0646', '\uFEE5', '\uFEE6', '\uFEE7', '\uFEE8', true);  // Noon
            Set('\u0647', '\uFEE9', '\uFEEA', '\uFEEB', '\uFEEC', true);  // Heh
            Set('\u064A', '\uFEF1', '\uFEF2', '\uFEF3', '\uFEF4', true);  // Yeh

            return t;
        }
    }
}
