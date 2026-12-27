using System;
using System.Threading;
#if UNITY_2023_1_OR_NEWER
using UnityEngine;
#endif

namespace ZM.UIKit.SPI
{
    /// <summary>
    /// Pluggable asset loader SPI for Sprites, Textures, TMP_FontAssets, TMP_SpriteAssets, Materials, and AudioClips.
    /// </summary>
    public interface IUIAssetProvider
    {
        /// <summary>Synchronously loads an asset and returns a reference-counted handle.</summary>
        UIAssetHandle<T> LoadSync<T>(string key) where T : UnityEngine.Object;

        /// <summary>
        /// Asynchronously loads an asset and invokes <paramref name="onCompleted"/> upon completion.
        /// If <paramref name="ct"/> is cancelled before completion, the provider must release internally and skip callback.
        /// </summary>
        void LoadAsync<T>(string key, Action<UIAssetHandle<T>> onCompleted, CancellationToken ct = default)
            where T : UnityEngine.Object;

        /// <summary>
        /// Releases a previously acquired handle. Implementations must be idempotent (guarding double-release via NativeId + Version).
        /// </summary>
        void Release(in UIAssetHandle handle);
    }

    public static class UIAssetProviderExtensions
    {
#if UNITY_2023_1_OR_NEWER
        public static Awaitable<UIAssetHandle<T>> LoadAwaitableAsync<T>(
            this IUIAssetProvider provider,
            string key,
            CancellationToken ct = default)
            where T : UnityEngine.Object
        {
            var acs = new AwaitableCompletionSource<UIAssetHandle<T>>();
            provider.LoadAsync<T>(key, handle => acs.SetResult(handle), ct);
            return acs.Awaitable;
        }
#endif
    }
}
