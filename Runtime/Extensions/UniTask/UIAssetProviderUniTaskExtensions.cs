using System.Threading;
using Cysharp.Threading.Tasks;

namespace ZM.UIKit.SPI
{
    /// <summary>
    /// Optional UniTask async bridge for <see cref="IUIAssetProvider"/>.
    /// Automatically compiles only when <c>com.cysharp.unitask &gt;= 2.3.0</c> is installed.
    /// </summary>
    public static class UIAssetProviderUniTaskExtensions
    {
        public static UniTask<UIAssetHandle<T>> LoadUniTaskAsync<T>(
            this IUIAssetProvider provider,
            string key,
            CancellationToken ct = default)
            where T : UnityEngine.Object
        {
            var utcs = AutoResetUniTaskCompletionSource<UIAssetHandle<T>>.Create();
            provider.LoadAsync<T>(key, handle => utcs.TrySetResult(handle), ct);
            return utcs.Task;
        }
    }
}
