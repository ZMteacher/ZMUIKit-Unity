using UnityEngine;
using ZM.UIKit.Components;
using ZM.UIKit.SPI;
using ZM.UIKit.Synergy;

namespace ZM.UIKit.Samples.EcosystemBridge
{
    /// <summary>
    /// Reference bridge connecting ZMUI WindowBase SmartShowHide &amp; destroy lifecycles with:
    /// - <see cref="ZMWindowVisibilityScope"/> (auto-suspends ZMText typewriter, ZMButton long-press/scale,
    ///   ZMInput keyboard avoidance, and ZMLoopScrollView inertia when pseudo-hidden by a fullscreen cover);
    /// - <see cref="ZMWindowAssetScope"/> (tracks &amp; bulk-releases all dynamic UIAssetHandles on destroy/recycle);
    /// - <see cref="ZMNavigationGroup"/> (modal PC/gamepad focus stack push/pop).
    /// </summary>
    public static class ZMUIWindowBridgeTemplate
    {
        /// <summary>
        /// Ensures both synergy scope components exist on <paramref name="windowRoot"/> when a ZMUI window initializes.
        /// </summary>
        public static void AttachWindowScopes(GameObject windowRoot)
        {
            if (windowRoot == null) return;

            ZMWindowVisibilityScope visScope = windowRoot.GetComponent<ZMWindowVisibilityScope>();
            if (visScope == null)
            {
                visScope = windowRoot.AddComponent<ZMWindowVisibilityScope>();
            }
            visScope.CollectChildObservers(includeInactive: true);

            if (windowRoot.GetComponent<ZMWindowAssetScope>() == null)
            {
                windowRoot.AddComponent<ZMWindowAssetScope>();
            }
        }

        /// <summary>
        /// Call from ZMUI WindowBase.SetVisible(bool isVisible) / SmartShowHide to suspend/resume all child ZMUIKit ticks
        /// and keep gamepad focus stacks synchronized.
        /// </summary>
        public static void NotifyWindowVisibility(GameObject windowRoot, bool isVisible, bool isCoveredByPopup = false)
        {
            if (windowRoot == null) return;

            ZMWindowVisibilityScope scope = windowRoot.GetComponent<ZMWindowVisibilityScope>();
            if (scope == null)
            {
                scope = windowRoot.AddComponent<ZMWindowVisibilityScope>();
                scope.CollectChildObservers(includeInactive: true);
            }

            ZMVisibilityReason reason = isVisible
                ? (isCoveredByPopup ? ZMVisibilityReason.SmartRestoreFromCover : ZMVisibilityReason.WindowOpen)
                : (isCoveredByPopup ? ZMVisibilityReason.SmartHideByFullscreenCover : ZMVisibilityReason.WindowClose);

            scope.NotifyVisibilityChanged(isVisible, reason);

            ZMNavigationGroup navGroup = windowRoot.GetComponent<ZMNavigationGroup>();
            if (navGroup != null)
            {
                if (isVisible) navGroup.PushGroup();
                else navGroup.PopGroup();
            }
        }

        /// <summary>
        /// Call from ZMUI WindowBase.OnDestroy or pool recycle to immediately release all dynamic Sprite/Texture/Font handles
        /// owned by this window's <see cref="ZMWindowAssetScope"/>.
        /// </summary>
        public static void ReleaseWindowAssets(GameObject windowRoot)
        {
            if (windowRoot == null) return;
            windowRoot.GetComponent<ZMWindowAssetScope>()?.ReleaseAllHandles();
        }
    }
}
