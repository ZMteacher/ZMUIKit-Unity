using TMPro;
using UnityEngine;
using ZM.UIKit.Core;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// Reusable typography style preset for <see cref="ZMText"/>.
    /// Centralizes font, material preset (including 1x32 Face LUT gradients), size, spacing,
    /// pooled outline configuration, and global scale behavior.
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMTextStylePreset.png")]
#endif
    [CreateAssetMenu(menuName = "ZMUIKit/文本样式预设 (ZMTextStylePreset)", fileName = "ZMTextStyle_New")]
    public sealed class ZMTextStylePreset : ScriptableObject
    {
        [Tooltip("可选：多语言样式标签，透传给 IUILocalizationBridge.GetFontAssetKey(styleTag) 以按语种动态切换字体。")]
        public string StyleTag;

        public TMP_FontAsset DefaultFontAsset;
        public Material FontMaterialPreset;
        public float FontSize = 28f;
        public FontStyles FontStyle = FontStyles.Normal;
        public Color FaceColor = Color.white;
        public bool EnableVertexGradient;
        public VertexGradient VertexGradient = new VertexGradient(Color.white);
        public float CharacterSpacing;
        public float LineSpacing;
        public bool AllowGlobalFontScale = true;

        public bool UseOutline;
        public ZMTextOutlineMode OutlineMode = ZMTextOutlineMode.Outer;
        public Color OutlineColor = Color.black;
        [Range(0f, 0.5f)] public float OutlineWidth = 0.18f;
    }
}
