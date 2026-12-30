using System;
using UnityEditor;
using UnityEngine;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Editor window for packing custom studio emoji PNGs and/or compliant Unicode Emoji sets into
    /// a single atlas + <see cref="TMPro.TMP_SpriteAsset"/> with embedded Material sub-asset.
    /// </summary>
    public sealed class ZMEmojiAtlasBuilderWindow : EditorWindow
    {
        private readonly ZMEmojiAtlasBuilderView m_View = new ZMEmojiAtlasBuilderView();

        public static void OpenWindow()
        {
            ZMEmojiAtlasBuilderWindow win = GetWindow<ZMEmojiAtlasBuilderWindow>("ZM Emoji Atlas Builder");
            win.minSize = new Vector2(460f, 300f);
            win.Show();
        }

        private void OnGUI()
        {
            m_View.DrawGUI();
        }
    }

    /// <summary>
    /// Shared IMGUI workbench view reused by both <see cref="ZMEmojiAtlasBuilderWindow"/>
    /// and the Asset Baker tab inside <see cref="ZMUIKitWindow"/>.
    /// </summary>
    internal sealed class ZMEmojiAtlasBuilderView
    {
        private string m_SourceDirectory = string.Empty;
        private string m_OutputPngAssetPath = "Assets/Resources/Emoji/CustomEmoji_Atlas.png";
        private string m_OutputSpriteAssetPath = "Assets/Resources/Emoji/CustomEmoji_SpriteAsset.asset";
        private int m_CellSize = 56;
        private int m_Padding = 2;
        private bool m_ExcludeRegionFlags = true;
        private string m_LastSummary;

        public void DrawGUI()
        {
            EditorGUILayout.LabelField("ZMUIKit Emoji Atlas & TMP_SpriteAsset Builder", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Supports PNG filenames like 1f600.png, U+1F600.png, emoji_u1f600.png, or custom studio names (e.g. guild_smile.png). " +
                "Automatically embeds a persistent Material sub-asset to avoid blank sprites after reload.",
                MessageType.Info);

            EditorGUILayout.Space(6f);

            using (new EditorGUILayout.HorizontalScope())
            {
                m_SourceDirectory = EditorGUILayout.TextField("Source PNG Folder", m_SourceDirectory);
                if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
                {
                    string picked = EditorUtility.OpenFolderPanel("Select Emoji PNG Folder", m_SourceDirectory, string.Empty);
                    if (!string.IsNullOrEmpty(picked))
                    {
                        m_SourceDirectory = picked;
                    }
                }
            }

            m_OutputPngAssetPath = EditorGUILayout.TextField("Output Atlas PNG", m_OutputPngAssetPath);
            m_OutputSpriteAssetPath = EditorGUILayout.TextField("Output SpriteAsset", m_OutputSpriteAssetPath);
            m_CellSize = EditorGUILayout.IntSlider("Cell Size (px)", m_CellSize, 24, 128);
            m_Padding = EditorGUILayout.IntSlider("Cell Padding (px)", m_Padding, 0, 8);

            EditorGUILayout.Space(4f);
            m_ExcludeRegionFlags = EditorGUILayout.ToggleLeft(
                "Exclude Regional Indicator Flags (U+1F1E6..U+1F1FF) [Compliance Recommended]",
                m_ExcludeRegionFlags);

            EditorGUILayout.Space(10f);
            using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(m_SourceDirectory)))
            {
                if (GUILayout.Button("Build Emoji Atlas & TMP_SpriteAsset", GUILayout.Height(32f)))
                {
                    RunBuild();
                }
            }

            if (!string.IsNullOrEmpty(m_LastSummary))
            {
                EditorGUILayout.Space(8f);
                EditorGUILayout.HelpBox(m_LastSummary, MessageType.None);
            }
        }

        private void RunBuild()
        {
            try
            {
                ZMEmojiBuildReport report = ZMEmojiAtlasBuilder.BuildFromDirectory(
                    m_SourceDirectory,
                    m_OutputPngAssetPath,
                    m_OutputSpriteAssetPath,
                    m_CellSize,
                    m_Padding,
                    m_ExcludeRegionFlags);

                m_LastSummary =
                    $"Build Succeeded!\n" +
                    $"- Included Emojis: {report.IncludedCount} (Skipped Flags: {report.SkippedFlagsCount})\n" +
                    $"- Atlas Size: {report.AtlasWidth}x{report.AtlasHeight} ({report.PngFileSizeBytes / 1024.0:F1} KB)\n" +
                    $"- Embedded Material Verified: {report.HasPersistedMaterialSubAsset}\n" +
                    $"- Output: {report.SpriteAssetPath}";

                UnityEngine.Object asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(report.SpriteAssetPath);
                if (asset != null)
                {
                    EditorGUIUtility.PingObject(asset);
                }
            }
            catch (Exception ex)
            {
                m_LastSummary = "Build Failed: " + ex.Message;
                Debug.LogException(ex);
            }
        }
    }
}
