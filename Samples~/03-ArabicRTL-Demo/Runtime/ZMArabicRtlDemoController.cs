using System.Collections.Generic;
using TMPro;
using UnityEngine;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Samples.ArabicRtlDemo
{
    /// <summary>
    /// Standalone runtime controller demonstrating dynamic Arabic / Chinese / English language switching,
    /// font hot-swapping via <see cref="IUILocalizationBridge"/>, and BiDi rich-text formatting.
    /// Zero Update().
    /// </summary>
    public sealed class ZMArabicRtlDemoController : MonoBehaviour
    {
        public ZMText TitleText;
        public ZMText MixedBidiText;
        public ZMText StatusText;
        public ZMButton EnglishButton;
        public ZMButton ChineseButton;
        public ZMButton ArabicButton;

        [Header("可选：按语种热切换字体键名（Resources 或 AssetProvider）")]
        public string ArabicFontKey = string.Empty;
        public string ChineseFontKey = string.Empty;
        public string EnglishFontKey = string.Empty;

        private DefaultDictionaryLocalizationBridge m_Bridge;
        private ZMRtlArabicGlobalPolicy m_PrevRtlPolicy;

        private void Start()
        {
            m_PrevRtlPolicy = ZMUIKitSettings.RtlArabicSupport;
            ZMUIKitSettings.RtlArabicSupport = ZMRtlArabicGlobalPolicy.AutoByLanguage;

            m_Bridge = new DefaultDictionaryLocalizationBridge();
            ZMUIKitServices.RegisterLocalizationBridge(m_Bridge);

            if (EnglishButton != null) EnglishButton.onClick.AddListener(() => SwitchLanguage("en-US"));
            if (ChineseButton != null) ChineseButton.onClick.AddListener(() => SwitchLanguage("zh-CN"));
            if (ArabicButton != null) ArabicButton.onClick.AddListener(() => SwitchLanguage("ar-SA"));

            if (TitleText != null) TitleText.SetLocalizationKey("demo.title");
            if (MixedBidiText != null)
            {
                MixedBidiText.EnableEmojiPreprocess = true;
                MixedBidiText.SetLocalizationKey("demo.mixed_bidi");
            }

            SwitchLanguage("ar-SA");
        }

        private void OnDestroy()
        {
            ZMUIKitSettings.RtlArabicSupport = m_PrevRtlPolicy;
        }

        public void SwitchLanguage(string languageCode)
        {
            if (m_Bridge == null) return;

            bool isArabic = languageCode.StartsWith("ar", System.StringComparison.OrdinalIgnoreCase);
            var table = new Dictionary<string, string>(4);

            if (isArabic)
            {
                table["demo.title"] = "السلام عليكم · عرض العربية RTL";
                table["demo.mixed_bidi"] = "رصيدك <color=#FFD700>+1250</color> VIP 8 \U0001F525 مرحبا باللاعب";
                m_Bridge.SetFontAssetKey(ArabicFontKey);
            }
            else if (languageCode.StartsWith("zh", System.StringComparison.OrdinalIgnoreCase))
            {
                table["demo.title"] = "ZMUIKit 全球化多语言切换演示";
                table["demo.mixed_bidi"] = "当前余额 <color=#FFD700>+1250</color> VIP 8 \U0001F525 欢迎回来";
                m_Bridge.SetFontAssetKey(ChineseFontKey);
            }
            else
            {
                table["demo.title"] = "ZMUIKit Globalization & RTL Demo";
                table["demo.mixed_bidi"] = "Balance <color=#FFD700>+1250</color> VIP 8 \U0001F525 Welcome Player";
                m_Bridge.SetFontAssetKey(EnglishFontKey);
            }

            m_Bridge.SetStrings(table);
            m_Bridge.SetLanguage(languageCode, isRightToLeft: isArabic, globalFontScale: 1f);

            ApplyRtlPresentation(TitleText, isArabic);
            ApplyRtlPresentation(MixedBidiText, isArabic);

            if (StatusText != null)
            {
                StatusText.text = $"Active Locale: {languageCode} | RTL={isArabic}";
            }
        }

        private static void ApplyRtlPresentation(ZMText textComp, bool isArabic)
        {
            if (textComp == null) return;
            textComp.ArabicRtlMode = isArabic ? ZMArabicRtlMode.ForceOn : ZMArabicRtlMode.Auto;
            textComp.alignment = isArabic ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
            textComp.RefreshLocalization();
        }
    }
}
