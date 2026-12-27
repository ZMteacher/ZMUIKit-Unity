using System;
using UnityEngine;
using ZM.UIKit.Core;

namespace ZM.UIKit.SPI
{
    /// <summary>
    /// Global SPI service registry for ZMUIKit.
    /// Lazily instantiates zero-config default fallbacks in Standalone mode and resets cleanly
    /// on <see cref="RuntimeInitializeLoadType.SubsystemRegistration"/> for Disable Domain Reload support.
    /// </summary>
    public static class ZMUIKitServices
    {
        private static IUIAssetProvider s_AssetProvider;
        private static IUIAudioPlayer s_AudioPlayer;
        private static IUILocalizationBridge s_LocalizationBridge;
        private static IUITweenDriver s_TweenDriver;
        private static ZMRedDotTree s_RedDots;

        public static IUIAssetProvider AssetProvider =>
            s_AssetProvider ??= new DefaultResourcesAssetProvider();

        public static IUIAudioPlayer AudioPlayer =>
            s_AudioPlayer ??= new DefaultAudioPlayer();

        public static IUILocalizationBridge Localization =>
            s_LocalizationBridge ??= new DefaultDictionaryLocalizationBridge();

        public static IUITweenDriver TweenDriver =>
            s_TweenDriver ??= new DefaultCurveTweenDriver();

        public static ZMRedDotTree RedDots =>
            s_RedDots ??= new ZMRedDotTree();

        public static bool HasCustomAssetProvider => s_AssetProvider != null;
        public static bool HasCustomAudioPlayer => s_AudioPlayer != null;
        public static bool HasCustomLocalization => s_LocalizationBridge != null;
        public static bool HasCustomTweenDriver => s_TweenDriver != null;

        public static void RegisterAssetProvider(IUIAssetProvider provider)
        {
            if (provider == null) throw new ArgumentNullException(nameof(provider));
            if (!ReferenceEquals(s_AssetProvider, provider))
            {
                (s_AssetProvider as IDisposable)?.Dispose();
                s_AssetProvider = provider;
            }
        }

        public static void RegisterAudioPlayer(IUIAudioPlayer player)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            if (!ReferenceEquals(s_AudioPlayer, player))
            {
                (s_AudioPlayer as IDisposable)?.Dispose();
                s_AudioPlayer = player;
            }
        }

        public static void RegisterLocalizationBridge(IUILocalizationBridge bridge)
        {
            if (bridge == null) throw new ArgumentNullException(nameof(bridge));
            if (!ReferenceEquals(s_LocalizationBridge, bridge))
            {
                (s_LocalizationBridge as IDisposable)?.Dispose();
                s_LocalizationBridge = bridge;
            }
        }

        public static void RegisterTweenDriver(IUITweenDriver driver)
        {
            if (driver == null) throw new ArgumentNullException(nameof(driver));
            if (!ReferenceEquals(s_TweenDriver, driver))
            {
                (s_TweenDriver as IDisposable)?.Dispose();
                s_TweenDriver = driver;
            }
        }

        /// <summary>
        /// Disposes and clears all registered SPI services. Automatically invoked by Unity before scene load
        /// when Domain Reload is disabled.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetAll()
        {
            (s_AssetProvider as IDisposable)?.Dispose();
            (s_AudioPlayer as IDisposable)?.Dispose();
            (s_LocalizationBridge as IDisposable)?.Dispose();
            (s_TweenDriver as IDisposable)?.Dispose();
            s_RedDots?.Dispose();

            s_AssetProvider = null;
            s_AudioPlayer = null;
            s_LocalizationBridge = null;
            s_TweenDriver = null;
            s_RedDots = null;
        }
    }
}
