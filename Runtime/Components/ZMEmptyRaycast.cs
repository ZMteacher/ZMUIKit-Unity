using UnityEngine;
using UnityEngine.UI;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// Zero-vertex, zero-DrawCall, zero-GPU-Overdraw raycast hit target.
    /// Control 4-direction hit-area expansion or shrinkage directly via Unity's native
    /// <see cref="Graphic.raycastPadding"/> (Left, Bottom, Right, Top; negative = expand outward).
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMEmptyRaycast.png")]
#endif
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasRenderer))]
    public class ZMEmptyRaycast : MaskableGraphic
    {
        public override void SetMaterialDirty()
        {
            // Intentionally no-op: ZMEmptyRaycast emits zero geometry.
        }

        public override void SetVerticesDirty()
        {
            // Intentionally no-op: ZMEmptyRaycast emits zero geometry.
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
        }
    }
}
