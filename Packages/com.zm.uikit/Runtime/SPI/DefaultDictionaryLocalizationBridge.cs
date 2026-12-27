using System;
using System.Collections.Generic;

namespace ZM.UIKit.SPI
{
    /// <summary>
    /// Default O(1) dictionary-backed <see cref="IUILocalizationBridge"/> for Standalone projects and unit tests.
    /// </summary>
    public sealed class DefaultDictionaryLocalizationBridge : IUILocalizationBridge, IDisposable
    {
        private readonly Dictionary<string, string> m_Table = new Dictionary<string, string>(64, StringComparer.Ordinal);
        private readonly Dictionary<string, string> m_FontKeys = new Dictionary<string, string>(8, StringComparer.Ordinal);

        private string m_CurrentLanguageCode = "en-US";
        private bool m_IsRightToLeft;
        private float m_GlobalFontScale = 1f;

        public string CurrentLanguageCode => m_CurrentLanguageCode;
        public bool IsRightToLeft => m_IsRightToLeft;
        public float GlobalFontScale => m_GlobalFontScale;

        public event Action<ZMLanguageChangedEventArgs> OnLanguageChanged;

        public bool TryGetString(string key, out string localizedText)
        {
            if (string.IsNullOrEmpty(key))
            {
                localizedText = null;
                return false;
            }
            return m_Table.TryGetValue(key, out localizedText);
        }

        public string GetFontAssetKey(string styleTag = null)
        {
            if (!string.IsNullOrEmpty(styleTag) && m_FontKeys.TryGetValue(styleTag, out string taggedKey))
            {
                return taggedKey;
            }
            return m_FontKeys.TryGetValue(string.Empty, out string defaultKey) ? defaultKey : null;
        }

        public void SetString(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;
            m_Table[key] = value ?? string.Empty;
        }

        public void SetStrings(IReadOnlyDictionary<string, string> entries, bool clearExisting = true)
        {
            if (clearExisting) m_Table.Clear();
            if (entries == null) return;

            foreach (KeyValuePair<string, string> kv in entries)
            {
                if (!string.IsNullOrEmpty(kv.Key))
                {
                    m_Table[kv.Key] = kv.Value ?? string.Empty;
                }
            }
        }

        public void SetFontAssetKey(string fontAssetKey, string styleTag = null)
        {
            string mapKey = styleTag ?? string.Empty;
            if (string.IsNullOrEmpty(fontAssetKey))
            {
                m_FontKeys.Remove(mapKey);
            }
            else
            {
                m_FontKeys[mapKey] = fontAssetKey;
            }
        }

        public void SetLanguage(string languageCode, bool isRightToLeft = false, float globalFontScale = 1f)
        {
            string prev = m_CurrentLanguageCode;
            m_CurrentLanguageCode = string.IsNullOrEmpty(languageCode) ? "en-US" : languageCode;
            m_IsRightToLeft = isRightToLeft;
            m_GlobalFontScale = globalFontScale > 0.1f ? globalFontScale : 1f;

            OnLanguageChanged?.Invoke(new ZMLanguageChangedEventArgs(
                prev,
                m_CurrentLanguageCode,
                m_IsRightToLeft,
                m_GlobalFontScale));
        }

        public void Dispose()
        {
            OnLanguageChanged = null;
            m_Table.Clear();
            m_FontKeys.Clear();
        }
    }
}
