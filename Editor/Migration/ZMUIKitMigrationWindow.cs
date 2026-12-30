using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Interactive lossless Migration Wizard supporting Dry-Run preview and one-click in-place
    /// upgrade of native UGUI/TMP components to ZMUIKit components without breaking references or onClick events.
    /// </summary>
    public sealed class ZMUIKitMigrationWindow : EditorWindow
    {
        private readonly ZMUIKitMigrationView m_View = new ZMUIKitMigrationView();

        public static void OpenWindow()
        {
            ZMUIKitMigrationWindow win = GetWindow<ZMUIKitMigrationWindow>("ZMUIKit Migration Wizard");
            win.minSize = new Vector2(540f, 420f);
            win.Show();
        }

        private void OnGUI()
        {
            m_View.DrawGUI(useInternalScrollView: true);
        }
    }

    /// <summary>
    /// Shared IMGUI workbench view reused by both <see cref="ZMUIKitMigrationWindow"/>
    /// and the Migration &amp; AI Skill tab inside <see cref="ZMUIKitWindow"/>.
    /// </summary>
    internal sealed class ZMUIKitMigrationView
    {
        private string m_TargetFolder = "Assets";
        private bool m_UseSelectedAssets;
        private bool m_IncludeScenes = true;
        private readonly ZMMigrationOptions m_Options = new ZMMigrationOptions();
        private readonly List<ZMMigrationAssetReport> m_LastReports = new List<ZMMigrationAssetReport>(32);
        private Vector2 m_ScrollPos;
        private string m_StatusMessage;

        public event System.Action<string> OnStatusChanged;

        public void DrawGUI(bool useInternalScrollView)
        {
            EditorGUILayout.LabelField("ZMUIKit Lossless Migration Wizard", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Upgrades TextMeshProUGUI -> ZMText, Button -> ZMButton, Image -> ZMImage, RawImage -> ZMRawImage, " +
                "and TMP_InputField -> ZMInput in-place via YAML m_Script GUID replacement, preserving 100% of external " +
                "script references, Button.onClick persistent events, and Prefab Variant overrides.",
                MessageType.Info);

            EditorGUILayout.Space(6f);

            m_UseSelectedAssets = EditorGUILayout.Toggle("Use Selected Prefabs/Scenes", m_UseSelectedAssets);
            if (!m_UseSelectedAssets)
            {
                m_TargetFolder = EditorGUILayout.TextField("Target Folder (Assets/...)", m_TargetFolder);
                m_IncludeScenes = EditorGUILayout.Toggle("Include Scene Files (.unity)", m_IncludeScenes);
            }

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Component Upgrades", EditorStyles.boldLabel);
            m_Options.UpgradeTmpText = EditorGUILayout.ToggleLeft("TextMeshProUGUI -> ZMText (Lossless YAML)", m_Options.UpgradeTmpText);
            m_Options.UpgradeButton = EditorGUILayout.ToggleLeft("UnityEngine.UI.Button -> ZMButton (Lossless YAML)", m_Options.UpgradeButton);
            m_Options.UpgradeImage = EditorGUILayout.ToggleLeft("UnityEngine.UI.Image -> ZMImage (Lossless YAML)", m_Options.UpgradeImage);
            m_Options.UpgradeRawImage = EditorGUILayout.ToggleLeft("UnityEngine.UI.RawImage -> ZMRawImage (Lossless YAML)", m_Options.UpgradeRawImage);
            m_Options.UpgradeTmpInputField = EditorGUILayout.ToggleLeft("TMP_InputField -> ZMInput (Lossless YAML)", m_Options.UpgradeTmpInputField);
            m_Options.ConvertLegacyUguiText = EditorGUILayout.ToggleLeft("Legacy UGUI Text -> ZMText (Prefabs Only, Field Copy)", m_Options.ConvertLegacyUguiText);

            EditorGUILayout.Space(8f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Dry-Run Scan Preview", GUILayout.Height(30f)))
                {
                    ExecuteBatch(dryRun: true);
                }

                if (GUILayout.Button("Execute In-Place Migration", GUILayout.Height(30f)))
                {
                    if (EditorUtility.DisplayDialog(
                        "Confirm ZMUIKit Migration",
                        "This will upgrade matched Prefabs/Scenes in-place. Make sure your project is under Git version control before proceeding.",
                        "Migrate Now",
                        "Cancel"))
                    {
                        ExecuteBatch(dryRun: false);
                    }
                }
            }

            if (!string.IsNullOrEmpty(m_StatusMessage))
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.HelpBox(m_StatusMessage, MessageType.None);
            }

            EditorGUILayout.Space(6f);
            if (useInternalScrollView)
            {
                m_ScrollPos = EditorGUILayout.BeginScrollView(m_ScrollPos);
            }
            for (int i = 0; i < m_LastReports.Count; i++)
            {
                ZMMigrationAssetReport rep = m_LastReports[i];
                if (rep.TotalMatched == 0) continue;

                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(
                        $"{rep.AssetPath}  [TMP:{rep.TmpTextCount} Btn:{rep.ButtonCount} Img:{rep.ImageCount} Raw:{rep.RawImageCount} Inp:{rep.TmpInputCount} LegacyTxt:{rep.LegacyTextCount}]",
                        EditorStyles.miniLabel);

                    if (GUILayout.Button("Ping", GUILayout.Width(48f)))
                    {
                        Object obj = AssetDatabase.LoadAssetAtPath<Object>(rep.AssetPath);
                        if (obj != null) EditorGUIUtility.PingObject(obj);
                    }
                }
            }
            if (useInternalScrollView)
            {
                EditorGUILayout.EndScrollView();
            }
        }

        private void ExecuteBatch(bool dryRun)
        {
            List<string> paths = GatherAssetPaths();
            m_LastReports.Clear();

            int affectedAssets = 0;
            int totalComponents = 0;

            try
            {
                for (int i = 0; i < paths.Count; i++)
                {
                    EditorUtility.DisplayProgressBar(
                        dryRun ? "ZMUIKit Dry-Run Scan" : "ZMUIKit Lossless Migration",
                        paths[i],
                        (i + 1f) / Mathf.Max(1, paths.Count));

                    ZMMigrationAssetReport rep = ZMUIKitMigrator.MigrateAssetFile(paths[i], m_Options, dryRun);
                    m_LastReports.Add(rep);
                    if (rep.TotalMatched > 0)
                    {
                        affectedAssets++;
                        totalComponents += rep.TotalMatched;
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            if (!dryRun)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            m_StatusMessage = dryRun
                ? $"Dry-Run Complete: scanned {paths.Count} assets, found {totalComponents} upgradable components across {affectedAssets} assets."
                : $"Migration Complete: upgraded {totalComponents} components across {affectedAssets} assets.";
            OnStatusChanged?.Invoke(m_StatusMessage);
        }

        private List<string> GatherAssetPaths()
        {
            if (!m_UseSelectedAssets)
            {
                return ZMUIKitMigrator.CollectTargetAssetPaths(m_TargetFolder, m_IncludeScenes);
            }

            var paths = new List<string>(Selection.objects.Length);
            for (int i = 0; i < Selection.objects.Length; i++)
            {
                string path = AssetDatabase.GetAssetPath(Selection.objects[i]);
                if (string.IsNullOrEmpty(path)) continue;

                if (AssetDatabase.IsValidFolder(path))
                {
                    paths.AddRange(ZMUIKitMigrator.CollectTargetAssetPaths(path, m_IncludeScenes));
                }
                else
                {
                    paths.Add(path);
                }
            }
            return paths;
        }
    }
}
