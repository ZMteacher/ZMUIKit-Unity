#if ZM_UIKIT_UNITY_LOCALIZATION
using System;
using System.Collections.Generic;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Samples.Adapters
{
    /// <summary>
    /// Official Unity Localization package bridge implementing <see cref="IUILocalizationBridge"/>.
    /// Automatically compiles when <c>com.unity.localization &gt;= 1.3.0</c> is installed (<c>ZM_UIKIT_UNITY_LOCALIZATION</c>).
    /// </summary>
    public sealed class UnityLocalizationBridge : IUILocalizationBridge, IDisposable
    {
        private readonly string m_DefaultStringTable;
        private readonly Dictionary<string, string> m_StyleFontKeys = new Dictionary<string, string>(8);
        private string m_CurrentLanguageCode = "en-US";
        private bool m_IsRightToLeft;
        private float m_GlobalFontScale = 1f;

        public string CurrentLanguageCode => m_CurrentLanguageCode;
        public bool IsRightToLeft => m_IsRightToLeft;
        public float GlobalFontScale => m_GlobalFontScale;

        public event Action<ZMLanguageChangedEventArgs> OnLanguageChanged;

        public UnityLocalizationBridge(string defaultStringTable = "UI_Strings")
        {
            m_DefaultStringTable = defaultStringTable;
            SyncLocaleState(LocalizationSettings.SelectedLocale, fireEvent: false);
            LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;
        }

        public void SetFontKeyForStyle(string languageCode, string styleTag, string fontAssetKey)
        {
            string lookupKey = $"{languageCode}::{styleTag ?? string.Empty}";
            m_StyleFontKeys[lookupKey] = fontAssetKey;
        }

        public void SetGlobalFontScale(float scale)
        {
            float next = scale > 0.1f ? scale : 1f;
            if (Math.Abs(next - m_GlobalFontScale) < 0.001f) return;
            m_GlobalFontScale = next;
            OnLanguageChanged?.Invoke(new ZMLanguageChangedEventArgs(
                m_CurrentLanguageCode, m_CurrentLanguageCode, m_IsRightToLeft, m_GlobalFontScale));
        }

        public bool TryGetString(string key, out string localizedText)
        {
            if (string.IsNullOrEmpty(key))
            {
                localizedText = null;
                return false;
            }

            StringTable table = LocalizationSettings.StringDatabase.GetTable(m_DefaultStringTable);
            if (table != null)
            {
                StringTableEntry entry = table.GetEntry(key);
                if (entry != null)
                {
                    localizedText = entry.GetLocalizedString();
                    return true;
                }
            }

            localizedText = null;
            return false;
        }

        public string GetFontAssetKey(string styleTag = null)
        {
            if (m_StyleFontKeys.TryGetValue($"{m_CurrentLanguageCode}::{styleTag ?? string.Empty}", out string key))
            {
                return key;
            }
            if (m_StyleFontKeys.TryGetValue($"{m_CurrentLanguageCode}::", out string fallback))
            {
                return fallback;
            }
            return null;
        }

        public void Dispose()
        {
            LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;
            OnLanguageChanged = null;
        }

        private void HandleSelectedLocaleChanged(Locale newLocale)
        {
            SyncLocaleState(newLocale, fireEvent: true);
        }

        private void SyncLocaleState(Locale locale, bool fireEvent)
        {
            string prev = m_CurrentLanguageCode;
            string code = locale != null ? locale.Identifier.Code : "en-US";
            m_CurrentLanguageCode = string.IsNullOrEmpty(code) ? "en-US" : code;
            m_IsRightToLeft = IsRtlLanguageCode(m_CurrentLanguageCode);

            if (fireEvent)
            {
                OnLanguageChanged?.Invoke(new ZMLanguageChangedEventArgs(
                    prev, m_CurrentLanguageCode, m_IsRightToLeft, m_GlobalFontScale));
            }
        }

        private static bool IsRtlLanguageCode(string code)
        {
            return code.StartsWith("ar", StringComparison.OrdinalIgnoreCase)
                || code.StartsWith("he", StringComparison.OrdinalIgnoreCase)
                || code.StartsWith("fa", StringComparison.OrdinalIgnoreCase)
                || code.StartsWith("ur", StringComparison.OrdinalIgnoreCase);
        }
    }
}
#endif
