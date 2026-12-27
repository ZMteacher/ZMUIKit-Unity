using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Configures all ZMUIKit Editor component icons (Editor GUI &amp; Legacy GUI, alphaIsTransparency, no mipmaps)
    /// and binds them permanently into each runtime MonoScript's .cs.meta via <see cref="MonoImporter.SetIcon"/>.
    /// </summary>
    public static class ZMComponentIconBinder
    {
        private static readonly (string ScriptPath, string IconPath)[] s_Bindings =
        {
            ("Packages/com.zm.uikit/Runtime/Components/ZMText.cs", "Packages/com.zm.uikit/Editor/Icons/ZMText.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMButton.cs", "Packages/com.zm.uikit/Editor/Icons/ZMButton.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMImage.cs", "Packages/com.zm.uikit/Editor/Icons/ZMImage.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMRawImage.cs", "Packages/com.zm.uikit/Editor/Icons/ZMRawImage.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMInput.cs", "Packages/com.zm.uikit/Editor/Icons/ZMInput.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMSafeArea.cs", "Packages/com.zm.uikit/Editor/Icons/ZMSafeArea.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMEmojiPicker.cs", "Packages/com.zm.uikit/Editor/Icons/ZMEmojiPicker.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMEmptyRaycast.cs", "Packages/com.zm.uikit/Editor/Icons/ZMEmptyRaycast.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMTextStylePreset.cs", "Packages/com.zm.uikit/Editor/Icons/ZMTextStylePreset.png"),
            ("Packages/com.zm.uikit/Runtime/Diagnostics/ZMUIRaycastVisualizer.cs", "Packages/com.zm.uikit/Editor/Icons/ZMUIRaycastVisualizer.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMLoopScrollView.cs", "Packages/com.zm.uikit/Editor/Icons/ZMLoopScrollView.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMGuideMask.cs", "Packages/com.zm.uikit/Editor/Icons/ZMGuideMask.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMRedDot.cs", "Packages/com.zm.uikit/Editor/Icons/ZMRedDot.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMNavigationGroup.cs", "Packages/com.zm.uikit/Editor/Icons/ZMNavigationGroup.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMToggle.cs", "Packages/com.zm.uikit/Editor/Icons/ZMToggle.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMTabGroup.cs", "Packages/com.zm.uikit/Editor/Icons/ZMTabGroup.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMProgressBar.cs", "Packages/com.zm.uikit/Editor/Icons/ZMProgressBar.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMTooltip.cs", "Packages/com.zm.uikit/Editor/Icons/ZMTooltip.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMTooltipTrigger.cs", "Packages/com.zm.uikit/Editor/Icons/ZMTooltipTrigger.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMToast.cs", "Packages/com.zm.uikit/Editor/Icons/ZMToast.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMRichTextLink.cs", "Packages/com.zm.uikit/Editor/Icons/ZMRichTextLink.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMMarquee.cs", "Packages/com.zm.uikit/Editor/Icons/ZMMarquee.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMPolygonImage.cs", "Packages/com.zm.uikit/Editor/Icons/ZMPolygonImage.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMEmojiButton.cs", "Packages/com.zm.uikit/Editor/Icons/ZMEmojiButton.png"),
            ("Packages/com.zm.uikit/Runtime/Components/ZMDropdown.cs", "Packages/com.zm.uikit/Editor/Icons/ZMDropdown.png")
        };

        [MenuItem("ZMUIKit/重新绑定组件图标 (Rebind Component Icons)", false, 80)]
        public static void BindAllIcons()
        {
            int boundCount = 0;
            for (int i = 0; i < s_Bindings.Length; i++)
            {
                string scriptPath = s_Bindings[i].ScriptPath;
                string iconPath = s_Bindings[i].IconPath;

                ConfigureIconTextureImporter(iconPath);

                Texture2D iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
                MonoImporter monoImporter = AssetImporter.GetAtPath(scriptPath) as MonoImporter;
                if (iconTex == null || monoImporter == null)
                {
                    Debug.LogWarning($"[ZMUIKit] Icon bind skipped: script={scriptPath} ({monoImporter != null}), icon={iconPath} ({iconTex != null})");
                    continue;
                }

                if (monoImporter.GetIcon() != iconTex)
                {
                    monoImporter.SetIcon(iconTex);
                    monoImporter.SaveAndReimport();
                }
                boundCount++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[ZMUIKit] Bound custom semantic icons for {boundCount}/{s_Bindings.Length} ZMUIKit scripts.");
        }

        private static void ConfigureIconTextureImporter(string iconPath)
        {
            if (!(AssetImporter.GetAtPath(iconPath) is TextureImporter importer)) return;

            bool dirty = false;
            if (importer.textureType != TextureImporterType.GUI)
            {
                importer.textureType = TextureImporterType.GUI;
                dirty = true;
            }
            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                dirty = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                dirty = true;
            }
            if (importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                dirty = true;
            }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }
    }
}
