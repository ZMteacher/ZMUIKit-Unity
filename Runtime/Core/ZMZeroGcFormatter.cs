using System;

namespace ZM.UIKit.Core
{
    public enum ZMTimeFormat : byte
    {
        HHMMSS = 0,
        MMSS = 1,
        CompactAuto = 2,
        DaysHHMM = 3
    }

    public enum ZMAbbrevLocale : byte
    {
        Auto = 0,
        Western = 1,
        ChineseSimplified = 2,
        ChineseTraditional = 3
    }

    /// <summary>
    /// Zero-GC numeric, countdown, and abbreviated number formatters writing directly into caller-owned char[].
    /// Pairs with TMP_Text.SetCharArray(buffer, 0, length) to completely eliminate heap allocations.
    /// </summary>
    public static class ZMZeroGcFormatter
    {
        private static readonly char[] s_WesternSuffixes = { 'K', 'M', 'B', 'T' };
        private static readonly char[] s_ZhCnSuffixes = { '万', '亿', '兆' };
        private static readonly char[] s_ZhTwSuffixes = { '萬', '億', '兆' };

        /// <summary>
        /// Writes a 64-bit signed integer (including long.MinValue) into <paramref name="buffer"/> with 0-GC.
        /// </summary>
        public static int WriteInt(char[] buffer, int offset, long value, bool useThousandsSeparator = false)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));

            if (value == 0)
            {
                buffer[offset] = '0';
                return 1;
            }

            int pos = offset;
            ulong absVal;
            if (value < 0)
            {
                buffer[pos++] = '-';
                absVal = (ulong)(-(value + 1)) + 1UL;
            }
            else
            {
                absVal = (ulong)value;
            }

            int digitStart = pos;
            int group = 0;
            while (absVal > 0UL)
            {
                if (useThousandsSeparator && group == 3)
                {
                    buffer[pos++] = ',';
                    group = 0;
                }

                ulong next = absVal / 10UL;
                buffer[pos++] = (char)('0' + (absVal - next * 10UL));
                absVal = next;
                group++;
            }

            Reverse(buffer, digitStart, pos - 1);
            return pos - offset;
        }

        /// <summary>
        /// Writes a floating-point value with fixed decimal places (0..6) and optional trailing-zero trimming with 0-GC.
        /// </summary>
        public static int WriteFloat(
            char[] buffer,
            int offset,
            double value,
            int decimals = 2,
            bool trimTrailingZeros = false)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));

            if (double.IsNaN(value))
            {
                return WriteLiteral(buffer, offset, "NaN");
            }

            if (double.IsPositiveInfinity(value))
            {
                return WriteLiteral(buffer, offset, "Inf");
            }

            if (double.IsNegativeInfinity(value))
            {
                return WriteLiteral(buffer, offset, "-Inf");
            }

            if (decimals < 0) decimals = 0;
            if (decimals > 6) decimals = 6;

            int pos = offset;
            bool negative = value < 0.0;
            double absVal = negative ? -value : value;

            long scale = 1;
            for (int i = 0; i < decimals; i++)
            {
                scale *= 10;
            }

            // Round at the requested decimal precision first so carry-overs (e.g. 9.999 -> 10.00) are exact.
            double scaled = Math.Round(absVal * scale, MidpointRounding.AwayFromZero);
            long totalScaled = scaled >= long.MaxValue ? long.MaxValue : (long)scaled;

            if (negative && totalScaled > 0)
            {
                buffer[pos++] = '-';
            }

            long intPart = totalScaled / scale;
            long fracPart = totalScaled % scale;

            pos += WriteInt(buffer, pos, intPart, false);

            if (decimals > 0)
            {
                int dotPos = pos;
                buffer[pos++] = '.';

                int fracEnd = pos + decimals;
                long rem = fracPart;
                for (int i = fracEnd - 1; i >= pos; i--)
                {
                    long next = rem / 10;
                    buffer[i] = (char)('0' + (rem - next * 10));
                    rem = next;
                }
                pos = fracEnd;

                if (trimTrailingZeros)
                {
                    while (pos > dotPos + 1 && buffer[pos - 1] == '0')
                    {
                        pos--;
                    }
                    if (pos == dotPos + 1)
                    {
                        pos = dotPos;
                    }
                }
            }

            return pos - offset;
        }

        /// <summary>
        /// Writes a countdown timer (HH:MM:SS, MM:SS, CompactAuto, or DaysHHMM) into <paramref name="buffer"/> with 0-GC.
        /// Negative inputs clamp to 0.
        /// </summary>
        public static int WriteCountdown(
            char[] buffer,
            int offset,
            int totalSeconds,
            ZMTimeFormat format = ZMTimeFormat.HHMMSS)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));

            if (totalSeconds < 0) totalSeconds = 0;

            int pos = offset;
            if (format == ZMTimeFormat.DaysHHMM)
            {
                int days = totalSeconds / 86400;
                int rem = totalSeconds - days * 86400;
                int hours = rem / 3600;
                int mins = (rem - hours * 3600) / 60;

                if (days > 0)
                {
                    pos += WriteInt(buffer, pos, days, false);
                    buffer[pos++] = 'd';
                    buffer[pos++] = ' ';
                }

                pos += WriteTwoDigits(buffer, pos, hours);
                buffer[pos++] = ':';
                pos += WriteTwoDigits(buffer, pos, mins);
                return pos - offset;
            }

            if (format == ZMTimeFormat.MMSS)
            {
                int totalMinutes = totalSeconds / 60;
                int seconds = totalSeconds - totalMinutes * 60;
                pos += WriteTwoDigits(buffer, pos, totalMinutes);
                buffer[pos++] = ':';
                pos += WriteTwoDigits(buffer, pos, seconds);
                return pos - offset;
            }

            int h = totalSeconds / 3600;
            int remSec = totalSeconds - h * 3600;
            int m = remSec / 60;
            int s = remSec - m * 60;

            bool includeHours = format == ZMTimeFormat.HHMMSS || h > 0;
            if (includeHours)
            {
                pos += WriteTwoDigits(buffer, pos, h);
                buffer[pos++] = ':';
            }

            pos += WriteTwoDigits(buffer, pos, m);
            buffer[pos++] = ':';
            pos += WriteTwoDigits(buffer, pos, s);
            return pos - offset;
        }

        /// <summary>
        /// Writes a compact localized abbreviated number (Western K/M/B/T or Chinese 万/亿/兆) with 0-GC.
        /// </summary>
        public static int WriteAbbreviated(
            char[] buffer,
            int offset,
            long value,
            ZMAbbrevLocale locale = ZMAbbrevLocale.Western,
            int decimals = 1,
            string languageCodeHint = null)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));

            ZMAbbrevLocale resolved = ResolveLocale(locale, languageCodeHint);

            if (resolved == ZMAbbrevLocale.ChineseSimplified || resolved == ZMAbbrevLocale.ChineseTraditional)
            {
                char[] suffixes = resolved == ZMAbbrevLocale.ChineseTraditional ? s_ZhTwSuffixes : s_ZhCnSuffixes;
                return WriteAbbreviatedByBase(buffer, offset, value, 10000.0, suffixes, decimals);
            }

            return WriteAbbreviatedByBase(buffer, offset, value, 1000.0, s_WesternSuffixes, decimals);
        }

        private static int WriteAbbreviatedByBase(
            char[] buffer,
            int offset,
            long value,
            double step,
            char[] suffixes,
            int decimals)
        {
            double absVal = value == long.MinValue ? 9223372036854775808.0 : Math.Abs((double)value);
            if (absVal < step)
            {
                return WriteInt(buffer, offset, value, false);
            }

            int tier = -1;
            double scaled = absVal;
            while (scaled >= step && tier + 1 < suffixes.Length)
            {
                scaled /= step;
                tier++;
            }

            int pos = offset;
            if (value < 0)
            {
                buffer[pos++] = '-';
            }

            pos += WriteFloat(buffer, pos, scaled, decimals, trimTrailingZeros: true);
            buffer[pos++] = suffixes[tier];
            return pos - offset;
        }

        private static ZMAbbrevLocale ResolveLocale(ZMAbbrevLocale locale, string languageCodeHint)
        {
            if (locale != ZMAbbrevLocale.Auto) return locale;
            if (string.IsNullOrEmpty(languageCodeHint)) return ZMAbbrevLocale.Western;

            if (languageCodeHint.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
            {
                if (languageCodeHint.IndexOf("TW", StringComparison.OrdinalIgnoreCase) >= 0
                    || languageCodeHint.IndexOf("HK", StringComparison.OrdinalIgnoreCase) >= 0
                    || languageCodeHint.IndexOf("Hant", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return ZMAbbrevLocale.ChineseTraditional;
                }
                return ZMAbbrevLocale.ChineseSimplified;
            }

            return ZMAbbrevLocale.Western;
        }

        private static int WriteTwoDigits(char[] buffer, int offset, int value)
        {
            if (value >= 100)
            {
                return WriteInt(buffer, offset, value, false);
            }

            int tens = value / 10;
            int ones = value - tens * 10;
            buffer[offset] = (char)('0' + tens);
            buffer[offset + 1] = (char)('0' + ones);
            return 2;
        }

        private static int WriteLiteral(char[] buffer, int offset, string literal)
        {
            for (int i = 0; i < literal.Length; i++)
            {
                buffer[offset + i] = literal[i];
            }
            return literal.Length;
        }

        private static void Reverse(char[] buffer, int left, int right)
        {
            while (left < right)
            {
                char tmp = buffer[left];
                buffer[left++] = buffer[right];
                buffer[right--] = tmp;
            }
        }
    }
}
