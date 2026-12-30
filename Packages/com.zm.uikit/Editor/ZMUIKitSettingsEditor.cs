using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.Diagnostics;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Summary returned by safe batch-sync operations applying global Interaction Defaults
    /// to open scenes or selected GameObjects / Prefabs.
    /// </summary>
    public struct ZMInteractionDefaultsSyncReport
    {
        public int VisitedObjects;
        public int UpdatedHitPaddingCount;
        public int SkippedCustomHitPaddingCount;
        public int UpdatedPressedScaleCount;
        public int ModifiedPrefabCount;
        public int ModifiedSceneCount;
    }

    /// <summary>
    /// Global Editor configuration controller for <see cref="ZMUIKitSettings"/>:
    /// - Top menu bar entry <c>ZM/ZMUIKit</c> (Control Center, Real-time Hitbox toggle);
    /// - <c>Project Settings -&gt; ZMUIKit</c> (<see cref="SettingsProvider"/>) Scheme A panel (with built-in Locate Asset button);
    /// - Safe Undo-aware batch synchronization of Interaction Defaults preserving asymmetric custom hitboxes;
    /// - Real-time EditMode synchronization so Inspector <c>Graphic.raycastPadding</c> edits reflect immediately
    ///   in Scene &amp; Game views while guaranteeing 0 overhead when disabled.
    /// </summary>
    [InitializeOnLoad]
    public static class ZMUIKitSettingsEditor
    {
        public const string SettingsMenuPath = "ZM/ZMUIKit/全局设置 (Settings...)";
        public const string SelectSettingsAssetMenuPath = "ZM/ZMUIKit/定位配置文件 (Select Settings Asset)";
        public const string ShowHitboxesMenuPath = "ZM/ZMUIKit/全局显示实时点击热区";
        public const string ProjectSettingsPath = "Project/ZMUIKit";

        public static readonly string[] CardIds =
        {
            "ZMUIKitSettings.HitboxSwitch",
            "ZMUIKitSettings.HitboxStyle",
            "ZMUIKitSettings.RtlArabicSupport",
            "ZMUIKitSettings.InteractionDefaults",
            "ZMUIKitSettings.AISkillAutoSync"
        };

        private static bool s_PendingDeferredSync;
        private static GUIStyle s_SettingsPaddingStyle;
        private static string s_LastSyncSummary;
        private static string s_CachedSkillStamp;

        static ZMUIKitSettingsEditor()
        {
            ZMUIKitSettings.OnShowRaycastHitboxesChanged -= OnShowHitboxesChanged;
            ZMUIKitSettings.OnShowRaycastHitboxesChanged += OnShowHitboxesChanged;

            ZMUIKitSettings.OnAssetValidatedInEditor -= OnAssetValidatedInEditor;
            ZMUIKitSettings.OnAssetValidatedInEditor += OnAssetValidatedInEditor;

            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;

            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.sceneOpened += OnSceneOpened;

            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;

            EditorApplication.delayCall += InitializeAfterReload;
        }

        private static void InitializeAfterReload()
        {
            bool enabled = ZMUIKitSettings.ShowRaycastHitboxes;
            Menu.SetChecked(ShowHitboxesMenuPath, enabled);
            if (!Application.isPlaying)
            {
                ZMRaycastHitboxOverlay.SyncGlobalState(enabled);
                if (enabled)
                {
                    RepaintEditorViews();
                }
            }
        }

        public static void OpenSettingsMenu()
        {
            SettingsService.OpenProjectSettings(ProjectSettingsPath);
        }

        /// <summary>
        /// Pings and selects the active <see cref="ZMUIKitSettings"/> asset in the Project window.
        /// Exposed inside <c>Project Settings -&gt; ZMUIKit</c> instead of cluttering the top menu bar.
        /// </summary>
        public static void SelectSettingsAssetMenu()
        {
            ZMUIKitSettings settings = LoadOrCreateSettingsAsset();
            if (settings != null)
            {
                EditorGUIUtility.PingObject(settings);
                Selection.activeObject = settings;
            }
        }

        [MenuItem(ShowHitboxesMenuPath, false, 20)]
        public static void ToggleShowRaycastHitboxesMenu()
        {
            SetShowRaycastHitboxes(!ZMUIKitSettings.ShowRaycastHitboxes);
        }

        [MenuItem(ShowHitboxesMenuPath, true)]
        private static bool ValidateShowRaycastHitboxesMenu()
        {
            Menu.SetChecked(ShowHitboxesMenuPath, ZMUIKitSettings.ShowRaycastHitboxes);
            return true;
        }

        /// <summary>
        /// Persists <paramref name="enabled"/> into <c>ZMUIKitSettings.asset</c> and immediately updates
        /// EditMode/PlayMode overlays and menu check state.
        /// </summary>
        public static void SetShowRaycastHitboxes(bool enabled)
        {
            ZMUIKitSettings asset = LoadOrCreateSettingsAsset();
            if (asset != null)
            {
                Undo.RecordObject(asset, "Toggle ZMUIKit Show Raycast Hitboxes");
                asset.ShowRaycastHitboxesPersisted = enabled;
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssets();
                ZMUIKitSettings.ApplyPersistedValue(asset, enabled);
            }
            else
            {
                ZMUIKitSettings.ShowRaycastHitboxes = enabled;
            }

            Menu.SetChecked(ShowHitboxesMenuPath, enabled);
            RepaintEditorViews();
        }

        /// <summary>
        /// Persists <paramref name="policy"/> into <c>ZMUIKitSettings.asset</c> and immediately updates
        /// runtime/editor global RTL &amp; Arabic Support state.
        /// </summary>
        public static void SetRtlArabicSupport(ZMRtlArabicGlobalPolicy policy)
        {
            ZMUIKitSettings asset = LoadOrCreateSettingsAsset();
            if (asset != null)
            {
                Undo.RecordObject(asset, "Change ZMUIKit RTL & Arabic Global Policy");
                asset.RtlArabicSupportPersisted = policy;
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssets();
                ZMUIKitSettings.ApplyPersistedRtlArabicSupport(asset, policy);
            }
            else
            {
                ZMUIKitSettings.RtlArabicSupport = policy;
            }

            RepaintEditorViews();
        }

        /// <summary>
        /// Persists interaction default parameters (<paramref name="hitExpansion"/> and <paramref name="pressedScale"/>)
        /// into <c>ZMUIKitSettings.asset</c> and synchronizes static defaults.
        /// </summary>
        public static void SetInteractionDefaults(float hitExpansion, float pressedScale)
        {
            float clampedHit = Mathf.Clamp(hitExpansion, ZMUIKitSettings.MinButtonHitExpansion, ZMUIKitSettings.MaxButtonHitExpansion);
            float clampedScale = Mathf.Clamp(pressedScale, ZMUIKitSettings.MinButtonPressedScale, ZMUIKitSettings.MaxButtonPressedScale);

            ZMUIKitSettings asset = LoadOrCreateSettingsAsset();
            if (asset != null)
            {
                Undo.RecordObject(asset, "Change ZMUIKit Interaction Defaults");
                asset.DefaultButtonHitExpansionPersisted = clampedHit;
                asset.DefaultButtonPressedScalePersisted = clampedScale;
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssets();
                ZMUIKitSettings.ApplyPersistedInteractionDefaults(asset, clampedHit, clampedScale);
            }
            else
            {
                ZMUIKitSettings.DefaultButtonHitExpansion = clampedHit;
                ZMUIKitSettings.DefaultButtonPressedScale = clampedScale;
            }

            RepaintEditorViews();
        }

        /// <summary>
        /// Returns <c>true</c> only when <paramref name="padding"/> represents a uniform 4-direction outward expansion
        /// (or zero): <c>x == y == z == w &amp;&amp; x &lt;= 0f</c>. Asymmetric custom hitboxes (e.g. <c>(-20,-20,-36,-20)</c>)
        /// and positive inset paddings return <c>false</c> and are strictly preserved during batch sync.
        /// </summary>
        public static bool IsSymmetricExpansionPadding(Vector4 padding)
        {
            const float eps = 0.0001f;
            return padding.x <= 0f
                && Mathf.Abs(padding.x - padding.y) <= eps
                && Mathf.Abs(padding.y - padding.z) <= eps
                && Mathf.Abs(padding.z - padding.w) <= eps;
        }

        /// <summary>
        /// Safely synchronizes configured (or overridden) Interaction Defaults to all currently loaded scenes.
        /// Updates symmetric button target <see cref="Graphic.raycastPadding"/> (and symmetric <see cref="ZMEmojiButton.IconHitPadding"/>),
        /// strictly skips asymmetric custom hitboxes, and syncs <c>PressedScale</c> on interactive controls.
        /// </summary>
        public static ZMInteractionDefaultsSyncReport SyncInteractionDefaultsToOpenScenes(
            float? hitExpansionOverride = null,
            float? pressedScaleOverride = null,
            bool recordUndo = true)
        {
            float hitExpansion = Mathf.Clamp(
                hitExpansionOverride ?? ZMUIKitSettings.DefaultButtonHitExpansion,
                ZMUIKitSettings.MinButtonHitExpansion,
                ZMUIKitSettings.MaxButtonHitExpansion);
            float pressedScale = Mathf.Clamp(
                pressedScaleOverride ?? ZMUIKitSettings.DefaultButtonPressedScale,
                ZMUIKitSettings.MinButtonPressedScale,
                ZMUIKitSettings.MaxButtonPressedScale);

            var report = new ZMInteractionDefaultsSyncReport();
            var visitedComponents = new HashSet<int>();
            var visitedGraphics = new HashSet<int>();

            int undoGroup = -1;
            if (recordUndo)
            {
                Undo.IncrementCurrentGroup();
                undoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("Sync ZMUIKit Interaction Defaults to Open Scenes");
            }

            int sceneCount = SceneManager.sceneCount;
            for (int i = 0; i < sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isLoaded) continue;

                bool sceneModified = false;
                GameObject[] roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    if (SyncInteractionDefaultsInHierarchy(
                        roots[r],
                        hitExpansion,
                        pressedScale,
                        recordUndo,
                        visitedComponents,
                        visitedGraphics,
                        ref report))
                    {
                        sceneModified = true;
                    }
                }

                if (sceneModified)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    report.ModifiedSceneCount++;
                }
            }

            if (recordUndo && undoGroup >= 0)
            {
                Undo.CollapseUndoOperations(undoGroup);
            }

            if (ZMUIKitSettings.ShowRaycastHitboxes)
            {
                ZMRaycastHitboxOverlay.RefreshEditorOverlays();
            }
            RepaintEditorViews();
            return report;
        }

        /// <summary>
        /// Safely synchronizes Interaction Defaults to the current Editor <see cref="Selection.objects"/>
        /// (scene GameObjects and/or Prefab assets).
        /// </summary>
        public static ZMInteractionDefaultsSyncReport SyncInteractionDefaultsToSelection(
            float? hitExpansionOverride = null,
            float? pressedScaleOverride = null,
            bool recordUndo = true)
        {
            return SyncInteractionDefaultsToObjects(Selection.objects, hitExpansionOverride, pressedScaleOverride, recordUndo);
        }

        /// <summary>
        /// Safely synchronizes Interaction Defaults to an explicit array of scene GameObjects and/or Prefab assets.
        /// </summary>
        public static ZMInteractionDefaultsSyncReport SyncInteractionDefaultsToObjects(
            UnityEngine.Object[] targets,
            float? hitExpansionOverride = null,
            float? pressedScaleOverride = null,
            bool recordUndo = true)
        {
            var report = new ZMInteractionDefaultsSyncReport();
            if (targets == null || targets.Length == 0)
            {
                return report;
            }

            float hitExpansion = Mathf.Clamp(
                hitExpansionOverride ?? ZMUIKitSettings.DefaultButtonHitExpansion,
                ZMUIKitSettings.MinButtonHitExpansion,
                ZMUIKitSettings.MaxButtonHitExpansion);
            float pressedScale = Mathf.Clamp(
                pressedScaleOverride ?? ZMUIKitSettings.DefaultButtonPressedScale,
                ZMUIKitSettings.MinButtonPressedScale,
                ZMUIKitSettings.MaxButtonPressedScale);

            var visitedComponents = new HashSet<int>();
            var visitedGraphics = new HashSet<int>();
            var visitedPrefabPaths = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            var dirtyScenes = new HashSet<Scene>();

            int undoGroup = -1;
            if (recordUndo)
            {
                Undo.IncrementCurrentGroup();
                undoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("Sync ZMUIKit Interaction Defaults to Selection");
            }

            for (int i = 0; i < targets.Length; i++)
            {
                UnityEngine.Object targetObj = targets[i];
                if (targetObj == null) continue;

                string assetPath = AssetDatabase.GetAssetPath(targetObj);
                if (!string.IsNullOrEmpty(assetPath)
                    && assetPath.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
                {
                    if (!visitedPrefabPaths.Add(assetPath)) continue;

                    GameObject prefabRoot = PrefabUtility.LoadPrefabContents(assetPath);
                    if (prefabRoot == null) continue;

                    try
                    {
                        var prefabVisitedComps = new HashSet<int>();
                        var prefabVisitedGraphics = new HashSet<int>();
                        bool prefabModified = SyncInteractionDefaultsInHierarchy(
                            prefabRoot,
                            hitExpansion,
                            pressedScale,
                            recordUndo: false,
                            prefabVisitedComps,
                            prefabVisitedGraphics,
                            ref report);

                        if (prefabModified)
                        {
                            PrefabUtility.SaveAsPrefabAsset(prefabRoot, assetPath);
                            report.ModifiedPrefabCount++;
                        }
                    }
                    finally
                    {
                        PrefabUtility.UnloadPrefabContents(prefabRoot);
                    }
                    continue;
                }

                GameObject go = targetObj as GameObject;
                if (go == null && targetObj is Component comp)
                {
                    go = comp.gameObject;
                }

                if (go == null) continue;

                bool modified = SyncInteractionDefaultsInHierarchy(
                    go,
                    hitExpansion,
                    pressedScale,
                    recordUndo,
                    visitedComponents,
                    visitedGraphics,
                    ref report);

                if (modified && go.scene.IsValid() && go.scene.isLoaded)
                {
                    dirtyScenes.Add(go.scene);
                }
            }

            foreach (Scene dirtyScene in dirtyScenes)
            {
                EditorSceneManager.MarkSceneDirty(dirtyScene);
                report.ModifiedSceneCount++;
            }

            if (recordUndo && undoGroup >= 0)
            {
                Undo.CollapseUndoOperations(undoGroup);
            }

            if (report.ModifiedPrefabCount > 0)
            {
                AssetDatabase.SaveAssets();
            }

            if (ZMUIKitSettings.ShowRaycastHitboxes)
            {
                ZMRaycastHitboxOverlay.RefreshEditorOverlays();
            }
            RepaintEditorViews();
            return report;
        }

        private static bool SyncInteractionDefaultsInHierarchy(
            GameObject root,
            float hitExpansion,
            float pressedScale,
            bool recordUndo,
            HashSet<int> visitedComponents,
            HashSet<int> visitedGraphics,
            ref ZMInteractionDefaultsSyncReport report)
        {
            if (root == null) return false;

            Vector4 targetPadding = ZMUIKitSettings.ComputeRaycastPadding(hitExpansion);
            bool modifiedAny = false;

            ZMButton[] buttons = root.GetComponentsInChildren<ZMButton>(includeInactive: true);
            for (int i = 0; i < buttons.Length; i++)
            {
                ZMButton btn = buttons[i];
                if (btn == null || !visitedComponents.Add(btn.GetInstanceID())) continue;

                report.VisitedObjects++;

                if (!Mathf.Approximately(btn.PressedScale, pressedScale))
                {
                    if (recordUndo) Undo.RecordObject(btn, "Sync ZMUIKit Interaction Defaults");
                    btn.PressedScale = pressedScale;
                    EditorUtility.SetDirty(btn);
                    modifiedAny = true;
                    report.UpdatedPressedScaleCount++;
                }

                Graphic g = btn.targetGraphic != null ? btn.targetGraphic : btn.GetComponent<Graphic>();
                if (g != null && visitedGraphics.Add(g.GetInstanceID()))
                {
                    if (IsSymmetricExpansionPadding(g.raycastPadding))
                    {
                        if (g.raycastPadding != targetPadding)
                        {
                            if (recordUndo) Undo.RecordObject(g, "Sync ZMUIKit Interaction Defaults");
                            g.raycastPadding = targetPadding;
                            EditorUtility.SetDirty(g);
                            modifiedAny = true;
                            report.UpdatedHitPaddingCount++;
                        }
                    }
                    else
                    {
                        report.SkippedCustomHitPaddingCount++;
                    }
                }

                if (btn is ZMEmojiButton emojiBtn)
                {
                    if (IsSymmetricExpansionPadding(emojiBtn.IconHitPadding))
                    {
                        if (emojiBtn.IconHitPadding != targetPadding)
                        {
                            if (recordUndo) Undo.RecordObject(emojiBtn, "Sync ZMUIKit Interaction Defaults");
                            emojiBtn.IconHitPadding = targetPadding;
                            EditorUtility.SetDirty(emojiBtn);
                            modifiedAny = true;
                            report.UpdatedHitPaddingCount++;
                        }
                    }
                    else
                    {
                        report.SkippedCustomHitPaddingCount++;
                    }
                }
            }

            ZMToggle[] toggles = root.GetComponentsInChildren<ZMToggle>(includeInactive: true);
            for (int i = 0; i < toggles.Length; i++)
            {
                ZMToggle toggle = toggles[i];
                if (toggle == null || !visitedComponents.Add(toggle.GetInstanceID())) continue;

                report.VisitedObjects++;

                if (!Mathf.Approximately(toggle.PressedScale, pressedScale))
                {
                    if (recordUndo) Undo.RecordObject(toggle, "Sync ZMUIKit Interaction Defaults");
                    toggle.PressedScale = pressedScale;
                    EditorUtility.SetDirty(toggle);
                    modifiedAny = true;
                    report.UpdatedPressedScaleCount++;
                }
            }

            ZMDropdown[] dropdowns = root.GetComponentsInChildren<ZMDropdown>(includeInactive: true);
            for (int i = 0; i < dropdowns.Length; i++)
            {
                ZMDropdown dropdown = dropdowns[i];
                if (dropdown == null || !visitedComponents.Add(dropdown.GetInstanceID())) continue;

                report.VisitedObjects++;

                if (!Mathf.Approximately(dropdown.PressedScale, pressedScale))
                {
                    if (recordUndo) Undo.RecordObject(dropdown, "Sync ZMUIKit Interaction Defaults");
                    dropdown.PressedScale = pressedScale;
                    EditorUtility.SetDirty(dropdown);
                    modifiedAny = true;
                    report.UpdatedPressedScaleCount++;
                }
            }

            return modifiedAny;
        }

        private static string FormatSyncSummary(string scopeLabel, ZMInteractionDefaultsSyncReport report)
        {
            return $"[{scopeLabel}] 扫描 {report.VisitedObjects} 项：更新热区 {report.UpdatedHitPaddingCount} · " +
                   $"更新按压缩放 {report.UpdatedPressedScaleCount} · 跳过非对称定制热区 {report.SkippedCustomHitPaddingCount}";
        }

        /// <summary>
        /// Loads the existing host override or package <see cref="ZMUIKitSettings"/> asset,
        /// or creates one automatically (package Resources if writable, otherwise host Assets/Resources).
        /// </summary>
        public static ZMUIKitSettings LoadOrCreateSettingsAsset()
        {
            ZMUIKitSettings hostAsset = AssetDatabase.LoadAssetAtPath<ZMUIKitSettings>(ZMUIKitSettings.HostOverrideAssetPath);
            if (hostAsset != null)
            {
                return hostAsset;
            }

            ZMUIKitSettings pkgAsset = AssetDatabase.LoadAssetAtPath<ZMUIKitSettings>(ZMUIKitSettings.PackageAssetPath);
            if (pkgAsset != null)
            {
                string pkgFullPath = Path.GetFullPath(ZMUIKitSettings.PackageAssetPath);
                if (IsPathWritable(pkgFullPath))
                {
                    return pkgAsset;
                }

                return CreateAssetAtPath(ZMUIKitSettings.HostOverrideAssetPath, pkgAsset);
            }

            string defaultTargetPath = IsPackageDirectoryWritable()
                ? ZMUIKitSettings.PackageAssetPath
                : ZMUIKitSettings.HostOverrideAssetPath;

            return CreateAssetAtPath(defaultTargetPath, template: null);
        }

        /// <summary>
        /// Batchmode / build helper ensuring the default <c>Packages/com.zm.uikit/Resources/ZMUIKit/ZMUIKitSettings.asset</c>
        /// exists with default <c>m_ShowRaycastHitboxes = false</c>.
        /// </summary>
        public static ZMUIKitSettings EnsureDefaultPackageSettingsAsset()
        {
            ZMUIKitSettings existing = AssetDatabase.LoadAssetAtPath<ZMUIKitSettings>(ZMUIKitSettings.PackageAssetPath);
            if (existing != null)
            {
                return existing;
            }

            return CreateAssetAtPath(ZMUIKitSettings.PackageAssetPath, template: null);
        }

        private static ZMUIKitSettings CreateAssetAtPath(string assetPath, ZMUIKitSettings template)
        {
            string fullPath = Path.GetFullPath(assetPath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            ZMUIKitSettings settings = ScriptableObject.CreateInstance<ZMUIKitSettings>();
            if (template != null)
            {
                settings.ShowRaycastHitboxesPersisted = template.ShowRaycastHitboxesPersisted;
                settings.ValidHitboxColor = template.ValidHitboxColor;
                settings.RedundantRaycastColor = template.RedundantRaycastColor;
                settings.VisualBoundsColor = template.VisualBoundsColor;
                settings.HitboxBorderWidth = template.HitboxBorderWidth;
                settings.HitboxFillAlpha = template.HitboxFillAlpha;
                settings.RtlArabicSupportPersisted = template.RtlArabicSupportPersisted;
                settings.DefaultButtonHitExpansionPersisted = template.DefaultButtonHitExpansionPersisted;
                settings.DefaultButtonPressedScalePersisted = template.DefaultButtonPressedScalePersisted;
            }
            else
            {
                settings.ShowRaycastHitboxesPersisted = false;
                settings.ResetHitboxVisualDefaults();
                settings.RtlArabicSupportPersisted = ZMRtlArabicGlobalPolicy.Disabled;
                settings.ResetInteractionDefaults();
            }

            AssetDatabase.CreateAsset(settings, assetPath);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<ZMUIKitSettings>(assetPath);
        }

        private static bool IsPackageDirectoryWritable()
        {
            string pkgResourcesFull = Path.GetFullPath("Packages/com.zm.uikit/Resources");
            return Directory.Exists(pkgResourcesFull) && IsPathWritable(pkgResourcesFull);
        }

        private static bool IsPathWritable(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath)) return false;
            if (fullPath.IndexOf("PackageCache", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (File.Exists(fullPath))
            {
                return (File.GetAttributes(fullPath) & FileAttributes.ReadOnly) == 0;
            }
            return true;
        }

        private static void OnShowHitboxesChanged(bool enabled)
        {
            Menu.SetChecked(ShowHitboxesMenuPath, enabled);
            if (!Application.isPlaying)
            {
                RepaintEditorViews();
            }
        }

        private static void OnAssetValidatedInEditor(bool enabled)
        {
            if (s_PendingDeferredSync) return;
            s_PendingDeferredSync = true;
            EditorApplication.delayCall += () =>
            {
                s_PendingDeferredSync = false;
                bool current = ZMUIKitSettings.ShowRaycastHitboxes;
                Menu.SetChecked(ShowHitboxesMenuPath, current);
                ZMRaycastHitboxOverlay.SyncGlobalState(current);
                RepaintEditorViews();
            };
        }

        private static void OnEditorUpdate()
        {
            if (Application.isPlaying || !ZMUIKitSettings.ShowRaycastHitboxes) return;

            if (ZMRaycastHitboxOverlay.RefreshEditorOverlays())
            {
                Canvas.ForceUpdateCanvases();
                RepaintEditorViews();
            }
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            switch (state)
            {
                case PlayModeStateChange.ExitingEditMode:
                    ZMRaycastHitboxOverlay.DestroyAllOverlays();
                    break;
                case PlayModeStateChange.EnteredPlayMode:
                    ZMUIKitSettings.OnShowRaycastHitboxesChanged -= OnShowHitboxesChanged;
                    ZMUIKitSettings.OnShowRaycastHitboxesChanged += OnShowHitboxesChanged;
                    Menu.SetChecked(ShowHitboxesMenuPath, ZMUIKitSettings.ShowRaycastHitboxes);
                    break;
                case PlayModeStateChange.EnteredEditMode:
                    ZMUIKitSettings.OnShowRaycastHitboxesChanged -= OnShowHitboxesChanged;
                    ZMUIKitSettings.OnShowRaycastHitboxesChanged += OnShowHitboxesChanged;
                    ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
                    bool persisted = ZMUIKitSettings.ShowRaycastHitboxes;
                    Menu.SetChecked(ShowHitboxesMenuPath, persisted);
                    ZMRaycastHitboxOverlay.SyncGlobalState(persisted);
                    RepaintEditorViews();
                    break;
            }
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            if (Application.isPlaying || !ZMUIKitSettings.ShowRaycastHitboxes) return;
            ZMRaycastHitboxOverlay.SyncGlobalState(true);
            RepaintEditorViews();
        }

        private static void OnBeforeAssemblyReload()
        {
            if (!Application.isPlaying)
            {
                ZMRaycastHitboxOverlay.DestroyAllOverlays();
            }
        }

        private static void RepaintEditorViews()
        {
            if (Application.isBatchMode) return;
            SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        [SettingsProvider]
        public static SettingsProvider CreateZMUIKitSettingsProvider()
        {
            var provider = new SettingsProvider(ProjectSettingsPath, SettingsScope.Project)
            {
                label = "ZMUIKit",
                keywords = new[]
                {
                    "ZMUIKit", "Raycast", "Hitbox", "Padding", "UI", "Debug",
                    "Interaction", "Button", "PressedScale", "Scale", "Expansion",
                    "RTL", "Arabic", "BiDi", "Emoji",
                    "AI", "Skill", "AutoInstall", "Claude", "Agents",
                    "热区", "射线", "点击", "默认热区", "按压缩放", "交互默认", "阿语", "镜像", "AI技能", "自动安装"
                },
                guiHandler = _ =>
                {
                    ZMUIKitSettings asset = LoadOrCreateSettingsAsset();
                    if (asset == null)
                    {
                        ZMEditorGUI.DrawCardTip("无法加载或创建 ZMUIKitSettings.asset 配置文件。", ZMEditorGUI.AccentTone.Amber);
                        return;
                    }

                    s_SettingsPaddingStyle ??= new GUIStyle { padding = new RectOffset(8, 8, 4, 8) };
                    using (new EditorGUILayout.VerticalScope(s_SettingsPaddingStyle))
                    {
                        DrawSettingsGUI(asset, showAssetLocateRow: true);
                    }
                }
            };

            return provider;
        }

        /// <summary>
        /// Shared Scheme A localized Chinese GUI drawer used by both <c>Project Settings -&gt; ZMUIKit</c>
        /// and <see cref="ZMUIKitSettingsAssetEditor"/> Inspector.
        /// </summary>
        public static void DrawSettingsGUI(ZMUIKitSettings asset, bool showAssetLocateRow)
        {
            if (asset == null) return;

            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUIKit 全局配置中心",
                () => ZMEditorGUI.SetAllCardsExpanded(asset, CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(asset, CardIds, false),
                "打开控制中心",
                () => ZMUIKitWindow.OpenWindow());

            if (showAssetLocateRow)
            {
                string assetPath = AssetDatabase.GetAssetPath(asset);
                using (new EditorGUILayout.HorizontalScope())
                {
                    ZMEditorGUI.DrawMiniPath("配置文件", assetPath);
                    GUILayout.FlexibleSpace();
                    if (ZMEditorGUI.DrawCompactButton("定位配置文件", 22f, GUILayout.Width(104f)))
                    {
                        EditorGUIUtility.PingObject(asset);
                        Selection.activeObject = asset;
                    }
                }
                GUILayout.Space(4f);
            }

            var so = new SerializedObject(asset);

            // Card: Interaction Defaults (Default Hit Expansion & Default Pressed Scale + Safe Batch Sync)
            so.Update();
            SerializedProperty defaultHitExpProp = so.FindProperty("m_DefaultButtonHitExpansion");
            SerializedProperty defaultScaleProp = so.FindProperty("m_DefaultButtonPressedScale");

            float hitExpVal = defaultHitExpProp != null ? defaultHitExpProp.floatValue : asset.DefaultButtonHitExpansionPersisted;
            float pressedScaleVal = defaultScaleProp != null ? defaultScaleProp.floatValue : asset.DefaultButtonPressedScalePersisted;
            string interactionPill = $"热区 {(hitExpVal > 0f ? "+" : string.Empty)}{ZMEditorGUI.FormatNumber(hitExpVal)}px · 缩放 {pressedScaleVal:0.00}x";

            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[3], asset),
                "交互默认参数 (Interaction Defaults)",
                interactionPill,
                ZMEditorGUI.PillTone.Emerald,
                ZMEditorGUI.AccentTone.Emerald,
                defaultExpanded: true))
            {
                EditorGUI.BeginChangeCheck();
                float nextHitExp = EditorGUILayout.Slider(
                    new GUIContent("默认按钮热区外扩 (px)", "新建、Reset 及蓝图生成的按钮默认四向点击热区外扩像素（0 ~ 60 px，写入 Graphic.raycastPadding 负值）"),
                    hitExpVal,
                    ZMUIKitSettings.MinButtonHitExpansion,
                    ZMUIKitSettings.MaxButtonHitExpansion);
                float nextPressedScale = EditorGUILayout.Slider(
                    new GUIContent("默认按钮按压缩放", "新建、Reset 及蓝图生成的交互控件默认按压缩放倍数（0.80 ~ 1.50；>1.0 放大，<1.0 内缩）"),
                    pressedScaleVal,
                    ZMUIKitSettings.MinButtonPressedScale,
                    ZMUIKitSettings.MaxButtonPressedScale);

                if (EditorGUI.EndChangeCheck())
                {
                    if (defaultHitExpProp != null) defaultHitExpProp.floatValue = nextHitExp;
                    if (defaultScaleProp != null) defaultScaleProp.floatValue = nextPressedScale;
                    so.ApplyModifiedProperties();
                    ZMUIKitSettings.ApplyPersistedInteractionDefaults(asset, nextHitExp, nextPressedScale);
                    EditorUtility.SetDirty(asset);
                    AssetDatabase.SaveAssets();
                    RepaintEditorViews();
                }

                ZMEditorGUI.DrawCardTip(
                    "作用于新建、Reset 及蓝图生成的交互控件，运行时零额外开销；显式设为 (0,0,0,0) 的紧凑热区在运行时不会被强行覆盖。",
                    ZMEditorGUI.AccentTone.Blue);

                ZMEditorGUI.DrawSubDivider();

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (ZMEditorGUI.DrawCompactButton("同步到当前打开场景", 24f, GUILayout.Width(136f)))
                    {
                        ZMInteractionDefaultsSyncReport report = SyncInteractionDefaultsToOpenScenes(
                            asset.DefaultButtonHitExpansionPersisted,
                            asset.DefaultButtonPressedScalePersisted,
                            recordUndo: true);
                        s_LastSyncSummary = FormatSyncSummary("当前打开场景", report);
                        Debug.Log("[ZMUIKit] " + s_LastSyncSummary);
                    }

                    if (ZMEditorGUI.DrawCompactButton("同步到选中对象/预制体", 24f, GUILayout.Width(152f)))
                    {
                        ZMInteractionDefaultsSyncReport report = SyncInteractionDefaultsToSelection(
                            asset.DefaultButtonHitExpansionPersisted,
                            asset.DefaultButtonPressedScalePersisted,
                            recordUndo: true);
                        s_LastSyncSummary = FormatSyncSummary("选中对象/预制体", report);
                        Debug.Log("[ZMUIKit] " + s_LastSyncSummary);
                    }

                    GUILayout.FlexibleSpace();

                    if (ZMEditorGUI.DrawCompactButton("恢复交互默认", 24f, GUILayout.Width(96f)))
                    {
                        Undo.RecordObject(asset, "Reset ZMUIKit Interaction Defaults");
                        asset.ResetInteractionDefaults();
                        ZMUIKitSettings.ApplyPersistedInteractionDefaults(
                            asset,
                            asset.DefaultButtonHitExpansionPersisted,
                            asset.DefaultButtonPressedScalePersisted);
                        EditorUtility.SetDirty(asset);
                        AssetDatabase.SaveAssets();
                        RepaintEditorViews();
                    }
                }

                if (!string.IsNullOrEmpty(s_LastSyncSummary))
                {
                    ZMEditorGUI.DrawCardTip(s_LastSyncSummary, ZMEditorGUI.AccentTone.Emerald);
                }
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 1: Real-Time Click Hitbox Master Switch
            bool currentShow = ZMUIKitSettings.ShowRaycastHitboxes;
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[0], asset),
                "全局显示实时点击热区",
                currentShow,
                out bool nextShow,
                "实时合批渲染",
                ZMEditorGUI.PillTone.Emerald,
                "已关闭 · 0 开销",
                ZMEditorGUI.AccentTone.Emerald))
            {
                ZMEditorGUI.DrawCardTip(
                    "• 有效热区线框：实时读取 Unity 原生四向 Graphic.raycastPadding（负值外扩、正值内缩）。\n" +
                    "• 原始视觉边界框：当 raycastPadding ≠ 0 时自动绘出控件原始视觉矩形。\n" +
                    "• 无交互冗余警示：标出开启 raycastTarget 但无交互监听的冗余挡射线节点。\n" +
                    "• 跨端零开销同步：关闭后 0 组件、0 CPU 轮询、0 DrawCall、0 GC；真机支持 ZMUIKitSettings.ShowRaycastHitboxes 动态开关。",
                    currentShow ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Blue);
            }
            ZMEditorGUI.EndFeatureCard();

            if (nextShow != currentShow)
            {
                SetShowRaycastHitboxes(nextShow);
            }

            // Card 2: Hitbox Wireframe Visual Style
            so.Update();
            SerializedProperty validColorProp = so.FindProperty("m_ValidHitboxColor");
            SerializedProperty redundantColorProp = so.FindProperty("m_RedundantRaycastColor");
            SerializedProperty visualBoundsColorProp = so.FindProperty("m_VisualBoundsColor");
            SerializedProperty borderWidthProp = so.FindProperty("m_HitboxBorderWidth");
            SerializedProperty fillAlphaProp = so.FindProperty("m_HitboxFillAlpha");

            float bw = borderWidthProp != null ? borderWidthProp.floatValue : asset.HitboxBorderWidth;
            float fa = fillAlphaProp != null ? fillAlphaProp.floatValue : asset.HitboxFillAlpha;
            string stylePill = $"线宽 {ZMEditorGUI.FormatNumber(bw)}px · 填充 {Mathf.RoundToInt(fa * 100f)}%";

            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[1], asset),
                "热区线框外观样式",
                stylePill,
                ZMEditorGUI.PillTone.Blue,
                ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUI.BeginChangeCheck();
                if (validColorProp != null)
                {
                    EditorGUILayout.PropertyField(
                        validColorProp,
                        new GUIContent("有效点击热区线框颜色", "具备按钮/交互处理器或 ZMEmptyRaycast 的有效点击热区边框颜色"));
                }
                if (redundantColorProp != null)
                {
                    EditorGUILayout.PropertyField(
                        redundantColorProp,
                        new GUIContent("无交互冗余射线警示色", "开启了 raycastTarget 但没有交互监听的冗余挡射线节点警示边框颜色"));
                }
                if (visualBoundsColorProp != null)
                {
                    EditorGUILayout.PropertyField(
                        visualBoundsColorProp,
                        new GUIContent("原始视觉边界框颜色", "当 raycastPadding 非零时，用于标注控件原始视觉矩形的内框颜色"));
                }

                ZMEditorGUI.DrawSubDivider();

                if (borderWidthProp != null)
                {
                    EditorGUILayout.PropertyField(
                        borderWidthProp,
                        new GUIContent("热区线框粗细 (px)", "实时热区边框描边像素宽度（1 ~ 6 px）"));
                }
                if (fillAlphaProp != null)
                {
                    EditorGUILayout.PropertyField(
                        fillAlphaProp,
                        new GUIContent("热区半透明填充度", "热区矩形内部半透明填充的不透明度（0 ~ 0.5）"));
                }

                if (EditorGUI.EndChangeCheck())
                {
                    so.ApplyModifiedProperties();
                    EditorUtility.SetDirty(asset);
                    AssetDatabase.SaveAssets();
                    if (ZMUIKitSettings.ShowRaycastHitboxes)
                    {
                        ZMRaycastHitboxOverlay.RefreshEditorOverlays();
                        RepaintEditorViews();
                    }
                }

                ZMEditorGUI.DrawSubDivider();

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (ZMEditorGUI.DrawCompactButton("恢复默认外观颜色", 24f, GUILayout.Width(132f)))
                    {
                        Undo.RecordObject(asset, "Reset ZMUIKit Hitbox Visual Defaults");
                        asset.ResetHitboxVisualDefaults();
                        EditorUtility.SetDirty(asset);
                        AssetDatabase.SaveAssets();
                        if (ZMUIKitSettings.ShowRaycastHitboxes)
                        {
                            ZMRaycastHitboxOverlay.RefreshEditorOverlays();
                            RepaintEditorViews();
                        }
                    }

                    GUILayout.FlexibleSpace();
                }
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 3: Global RTL & Arabic Support Master Gate
            ZMRtlArabicGlobalPolicy currentRtlPolicy = ZMUIKitSettings.RtlArabicSupport;
            string rtlPill;
            ZMEditorGUI.PillTone rtlPillTone;
            ZMEditorGUI.AccentTone rtlAccent;
            switch (currentRtlPolicy)
            {
                case ZMRtlArabicGlobalPolicy.AutoByLanguage:
                    rtlPill = "按 RTL 语种自动激活";
                    rtlPillTone = ZMEditorGUI.PillTone.Blue;
                    rtlAccent = ZMEditorGUI.AccentTone.Blue;
                    break;
                case ZMRtlArabicGlobalPolicy.AlwaysEnabled:
                    rtlPill = "始终启用";
                    rtlPillTone = ZMEditorGUI.PillTone.Emerald;
                    rtlAccent = ZMEditorGUI.AccentTone.Emerald;
                    break;
                default:
                    rtlPill = "已关闭 · 0 开销";
                    rtlPillTone = ZMEditorGUI.PillTone.Muted;
                    rtlAccent = ZMEditorGUI.AccentTone.Muted;
                    break;
            }

            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[2], asset),
                "全局 RTL 与阿语支持 (RTL & Arabic Support)",
                rtlPill,
                rtlPillTone,
                rtlAccent,
                defaultExpanded: true))
            {
                so.Update();
                SerializedProperty rtlPolicyProp = so.FindProperty("m_RtlArabicSupport");
                if (rtlPolicyProp != null)
                {
                    EditorGUI.BeginChangeCheck();
                    EditorGUILayout.PropertyField(
                        rtlPolicyProp,
                        new GUIContent(
                            "RTL & Arabic Support",
                            "全局工程总闸：Disabled（默认关闭，组件非 ForceOn 时 O(1) 零开销短路）/ AutoByLanguage（当前 RTL 语种自动激活）/ AlwaysEnabled（始终启用）。"));
                    if (EditorGUI.EndChangeCheck())
                    {
                        so.ApplyModifiedProperties();
                        ZMRtlArabicGlobalPolicy nextPolicy = (ZMRtlArabicGlobalPolicy)rtlPolicyProp.enumValueIndex;
                        ZMUIKitSettings.ApplyPersistedRtlArabicSupport(asset, nextPolicy);
                        EditorUtility.SetDirty(asset);
                        AssetDatabase.SaveAssets();
                        RepaintEditorViews();
                    }
                }

                ZMEditorGUI.DrawCardTip(
                    "• Disabled（默认）：所有处于 Auto 模式的 ZMText / ZMImage 在入口处 O(1) 短路，彻底零阿语塑形、BiDi 与镜像开销。\n" +
                    "• AutoByLanguage：仅当 IUILocalizationBridge.IsRightToLeft 为 true 时自动激活 Auto 组件。\n" +
                    "• AlwaysEnabled：始终为 Auto 组件启用阿语连字/BiDi（对纯 ASCII/中文仍自动命中零 GC 码点快扫短路）。",
                    rtlAccent == ZMEditorGUI.AccentTone.Muted ? ZMEditorGUI.AccentTone.Blue : rtlAccent);
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 4: AI Skill & AGENTS.md Auto-Install & Fingerprint Sync
            bool envDisabled = ZMAISkillInstaller.IsDisabledByEnvironment();
            bool autoInstallPref = ZMAISkillInstaller.GetAutoSyncEnabled(targetProjectRoot: null);
            if (s_CachedSkillStamp == null)
            {
                s_CachedSkillStamp = ZMAISkillInstaller.ComputeSkillFingerprint();
            }

            string aiSkillEnabledPill = envDisabled
                ? "环境变量已禁用"
                : (string.IsNullOrEmpty(s_CachedSkillStamp) ? "自动热同步" : s_CachedSkillStamp);
            ZMEditorGUI.PillTone aiSkillPillTone = envDisabled
                ? ZMEditorGUI.PillTone.Amber
                : ZMEditorGUI.PillTone.Emerald;
            ZMEditorGUI.AccentTone aiSkillAccent = envDisabled
                ? ZMEditorGUI.AccentTone.Amber
                : ZMEditorGUI.AccentTone.Emerald;

            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(CardIds[4], asset),
                "AI 技能包与规范自动同步 (Auto-Install AI Skill)",
                autoInstallPref,
                out bool nextAutoInstallPref,
                aiSkillEnabledPill,
                aiSkillPillTone,
                "已关闭 · 仅手动同步",
                aiSkillAccent))
            {
                ZMEditorGUI.DrawCardTip(
                    "• 导入 UPM 包或打开工程时，通过 [InitializeOnLoadMethod] 纯 System.IO 自动无损同步至 .agents/skills/zmuikit、.claude/skills/zmuikit 及 AGENTS.md 受管区块。\n" +
                    "• 基于 package.json 版本号 + Skills~ 文件内容 SHA-256 指纹（.zm-skill-stamp）校验：未变化时 <0.2ms 短路（0 写入 / 0 日志），升级或文件缺失时自动自愈。\n" +
                    "• 只读 CI 流水线可设置环境变量 ZM_DISABLE_AUTO_SKILL_INSTALL=1（或 true）全局跳过；亦可在 ZM -> ZMUIKit -> 控制中心「迁移与 AI 技能」管理或无损卸载。",
                    envDisabled ? ZMEditorGUI.AccentTone.Amber : ZMEditorGUI.AccentTone.Blue);

                if (envDisabled)
                {
                    ZMEditorGUI.DrawCardTip(
                        "检测到环境变量 ZM_DISABLE_AUTO_SKILL_INSTALL 已生效，当前编辑器的自动同步已跳过（手动强制重同步仍可用）。",
                        ZMEditorGUI.AccentTone.Amber);
                }

                ZMEditorGUI.DrawSubDivider();

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (ZMEditorGUI.DrawCompactButton("立即强制重同步 (Force Re-sync)", 24f, GUILayout.Width(212f)))
                    {
                        ZMAISkillInstallResult res = ZMAISkillInstaller.InstallSkillToProject(targetProjectRoot: null, interactive: false);
                        s_CachedSkillStamp = res.Stamp;
                        if (res.Success)
                        {
                            Debug.Log($"[ZMUIKit] 已强制重同步 AI Skill ({res.Stamp}，写入 {res.CopiedFileCount} 个文件) -> .agents/skills/zmuikit, .claude/skills/zmuikit & AGENTS.md");
                        }
                        else
                        {
                            Debug.LogError("[ZMUIKit] 强制重同步 AI Skill 失败：" + res.ErrorMessage);
                        }
                    }

                    GUILayout.FlexibleSpace();
                }
            }
            ZMEditorGUI.EndFeatureCard();

            if (nextAutoInstallPref != autoInstallPref)
            {
                ZMAISkillInstaller.SetAutoSyncEnabled(nextAutoInstallPref, targetProjectRoot: null);
                if (nextAutoInstallPref && !envDisabled && !ZMAISkillInstaller.IsSelfSdkDevelopmentRepository(Path.GetFullPath(Path.Combine(Application.dataPath, ".."))))
                {
                    ZMAISkillInstaller.TryAutoInstall();
                    s_CachedSkillStamp = ZMAISkillInstaller.ComputeSkillFingerprint();
                }
            }
        }
    }

    /// <summary>
    /// Custom Inspector for <see cref="ZMUIKitSettings"/> ScriptableObject asset.
    /// </summary>
    [CustomEditor(typeof(ZMUIKitSettings))]
    public sealed class ZMUIKitSettingsAssetEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            ZMUIKitSettingsEditor.DrawSettingsGUI((ZMUIKitSettings)target, showAssetLocateRow: false);
        }
    }
}
