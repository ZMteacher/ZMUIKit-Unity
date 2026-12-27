#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using ZM.UIKit.Editor;

namespace ZM.UIKit.Samples.FullEmojiPack.Editor
{
    /// <summary>
    /// Interactive SFNT binary table directory validator menu for the 02-FullEmojiPack sample.
    /// Delegates binary parsing to <see cref="ZM.UIKit.Editor.ZMEmojiFontValidator"/> to enforce
    /// Unity FreeType compatibility (accepting COLRv0 / CBDT / sbix, blocking COLRv1 &amp; OT-SVG).
    /// </summary>
    public static class ZMFullEmojiFontValidatorMenu
    {
        [MenuItem("Tools/ZMUIKit/Samples/Validate Color Emoji Fonts (SFNT)", false, 205)]
        public static void ValidateAllProjectFonts()
        {
            string[] guids = AssetDatabase.FindAssets("t:Font", new[] { "Assets" });
            int checkedCount = 0;
            int supportedColorCount = 0;
            int blockedCount = 0;

            for (int i = 0; i < guids.Length; i++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(assetPath)) continue;

                string ext = Path.GetExtension(assetPath);
                if (!string.Equals(ext, ".ttf", System.StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(ext, ".otf", System.StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(ext, ".ttc", System.StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                checkedCount++;
                ZMEmojiFontValidationResult res = ZMEmojiFontValidator.ValidateFontFile(Path.GetFullPath(assetPath));
                if (!res.IsValid)
                {
                    blockedCount++;
                    Debug.LogError($"[ZMUIKit][FullEmojiPack] UNSUPPORTED FONT '{assetPath}' ({res.DetectedKind}): {res.DiagnosticMessage}");
                }
                else if (res.DetectedKind == ZMEmojiFontTableKind.SupportedColrV0
                    || res.DetectedKind == ZMEmojiFontTableKind.SupportedCbdtCblc
                    || res.DetectedKind == ZMEmojiFontTableKind.SupportedSbix)
                {
                    supportedColorCount++;
                    Debug.Log($"[ZMUIKit][FullEmojiPack] VERIFIED COLOR FONT '{assetPath}' ({res.DetectedKind}): {res.DiagnosticMessage}");
                }
            }

            Debug.Log(
                $"[ZMUIKit][FullEmojiPack] SFNT Font Audit finished: scanned={checkedCount}, " +
                $"verifiedColorEmojiFonts={supportedColorCount}, blockedIncompatible={blockedCount}.");
        }
    }
}
#endif
