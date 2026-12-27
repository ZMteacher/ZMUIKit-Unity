using System;
using System.Collections.Generic;
using System.Threading;
using TMPro;
using UnityEngine;
using ZM.UIKit.SPI;
using ZM.UIKit.Synergy;

namespace ZM.UIKit.Samples.FullEmojiPack
{
    /// <summary>
    /// Remote hot-update loader for the Full Unicode 15.1 Color Emoji <see cref="TMP_FontAsset"/> (COLRv0 / CBDT).
    /// Loads the font asynchronously through <see cref="ZMUIKitServices.AssetProvider"/> (ZMAsset / Addressables / YooAsset),
    /// injects it into <see cref="TMP_Settings.fallbackFontAssets"/>, and cleanly detaches &amp; releases the handle on unload.
    /// </summary>
    public sealed class ZMFullEmojiHotUpdateLoader : MonoBehaviour
    {
        [Tooltip("Remote asset key pointing to the COLRv0 or CBDT TMP_FontAsset in your hot-update bundle.")]
        public string FullEmojiFontAssetKey = "Fonts/NotoColorEmoji_CBDT_TMP";

        [Tooltip("Load automatically in Start().")]
        public bool LoadOnStart = true;

        private UIAssetHandle<TMP_FontAsset> m_LoadedFontHandle;
        private IZMWindowAssetScope m_AssetScope;
        private CancellationTokenSource m_Cts;

        public bool IsLoaded => m_LoadedFontHandle.IsValid;

        private void Start()
        {
            if (LoadOnStart && !string.IsNullOrEmpty(FullEmojiFontAssetKey))
            {
                LoadAndInjectAsync(FullEmojiFontAssetKey);
            }
        }

        public void LoadAndInjectAsync(string assetKey, Action<bool> onComplete = null)
        {
            UnloadAndDetach();

            m_Cts = new CancellationTokenSource();
            CancellationToken ct = m_Cts.Token;

            ZMUIKitServices.AssetProvider.LoadAsync<TMP_FontAsset>(assetKey, handle =>
            {
                if (this == null || ct.IsCancellationRequested || !handle.IsValid)
                {
                    handle.Release();
                    onComplete?.Invoke(false);
                    return;
                }

                m_LoadedFontHandle = handle;
                m_AssetScope = GetComponentInParent<IZMWindowAssetScope>();
                if (m_AssetScope != null)
                {
                    UIAssetHandle untyped = handle.ToUntyped();
                    m_AssetScope.TrackHandle(in untyped);
                }

                InjectIntoTmpGlobalFallback(handle.Asset);
                onComplete?.Invoke(true);
            }, ct);
        }

        public void UnloadAndDetach()
        {
            if (m_Cts != null)
            {
                m_Cts.Cancel();
                m_Cts.Dispose();
                m_Cts = null;
            }

            if (m_LoadedFontHandle.IsValid)
            {
                RemoveFromTmpGlobalFallback(m_LoadedFontHandle.Asset);

                if (m_AssetScope != null)
                {
                    UIAssetHandle untyped = m_LoadedFontHandle.ToUntyped();
                    m_AssetScope.UntrackAndRelease(in untyped);
                }
                else
                {
                    m_LoadedFontHandle.Release();
                }

                m_LoadedFontHandle = default;
                m_AssetScope = null;
            }
        }

        private void OnDestroy()
        {
            UnloadAndDetach();
        }

        public static void InjectIntoTmpGlobalFallback(TMP_FontAsset emojiFont)
        {
            if (emojiFont == null || TMP_Settings.instance == null) return;

            List<TMP_FontAsset> fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks == null) return;

            if (!fallbacks.Contains(emojiFont))
            {
                fallbacks.Add(emojiFont);
            }
        }

        public static void RemoveFromTmpGlobalFallback(TMP_FontAsset emojiFont)
        {
            if (emojiFont == null || TMP_Settings.instance == null) return;
            TMP_Settings.fallbackFontAssets?.Remove(emojiFont);
        }
    }
}
