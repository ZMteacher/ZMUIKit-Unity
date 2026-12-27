namespace ZM.UIKit.Core
{
    /// <summary>
    /// On-demand tick contract managed by <see cref="ZMUITickManager"/>.
    /// Components register only while actively animating/repeating and unregister immediately when idle.
    /// </summary>
    public interface IZMTickable
    {
        /// <summary>
        /// Internal slot index maintained by <see cref="ZMUITickManager"/>.
        /// Must be initialized to -1 by implementors and never mutated externally.
        /// </summary>
        int TickSlotIndex { get; set; }

        /// <summary>
        /// Per-frame callback invoked while registered.
        /// </summary>
        void OnZMTick(float deltaTime, float unscaledDeltaTime);
    }
}
