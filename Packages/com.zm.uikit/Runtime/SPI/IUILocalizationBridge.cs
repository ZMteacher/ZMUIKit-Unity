using System;

namespace ZM.UIKit.SPI
{
    public readonly struct ZMLanguageChangedEventArgs
    {
        public readonly string PreviousLanguageCode;
        public readonly string CurrentLanguageCode;
        public readonly bool IsRightToLeft;
        public readonly float GlobalFontScale;

        public ZMLanguageChangedEventArgs(
            string previousLanguageCode,
            string currentLanguageCode,
            bool isRightToLeft,
            float globalFontScale)
        {
            PreviousLanguageCode = previousLanguageCode;
            CurrentLanguageCode = currentLanguageCode;
            IsRightToLeft = isRightToLeft;
            GlobalFontScale = globalFontScale;
        }
    }

    /// <summary>
    /// Globalization SPI providing O(1) dictionary string lookup, font mapping, RTL flag, and language change events.
    /// </summary>
    public interface IUILocalizationBridge
    {
        string CurrentLanguageCode { get; }
        bool IsRightToLeft { get; }
        float GlobalFontScale { get; }

        /// <summary>O(1) dictionary lookup for localized text. Must avoid linear list scans.</summary>
        bool TryGetString(string key, out string localizedText);

        /// <summary>Returns an optional font asset key for the current language and style tag.</summary>
        string GetFontAssetKey(string styleTag = null);

        /// <summary>Raised when active language, RTL flag, or global font scale changes.</summary>
        event Action<ZMLanguageChangedEventArgs> OnLanguageChanged;
    }
}
