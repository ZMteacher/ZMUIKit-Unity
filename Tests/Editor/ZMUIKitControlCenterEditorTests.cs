using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using ZM.UIKit.Core;
using ZM.UIKit.Diagnostics;
using ZM.UIKit.Editor;

namespace ZM.UIKit.Tests.Editor
{
    /// <summary>
    /// Dedicated EditMode test suite for <see cref="ZMUIKitWindow"/> (ZMUIKit Control Center):
    /// - Verifies Deep Graphite-Blue UI Toolkit shell (Header, Sidebar with gliding indicator + quick actions,
    ///   Page Stage transitions, Fixed Footer, 2 status capsules, 5 sidebar tabs, ZERO IMGUIContainer splicing);
    /// - Switches through all 5 workspace tabs &amp; animated sliding sub-tabs cleanly with 0 exceptions;
    /// - Verifies live single-source write-back to <see cref="ZMUIKitSettings"/> for Interaction Defaults,
    ///   Real-Time Hitbox Switch, and Global RTL/Arabic policy;
    /// - Enforces strict package isolation (0 references to ZM.UI) and streamlined 2-entry top-level ZM/ZMUIKit/ menu compliance.
    /// </summary>
    public sealed class ZMUIKitControlCenterEditorTests
    {
        [UnityTest]
        public IEnumerator ZMUIKitWindow_OpensWithAnimatedNativeShell_ZeroIMGUI_AndSwitchesAllTabsCleanly()
        {
            ZMUIKitWindow win = null;
            try
            {
                win = ZMUIKitWindow.OpenWindow();
                Assert.IsNotNull(win, "ZMUIKitWindow.OpenWindow() must return a valid EditorWindow.");
                Assert.AreEqual("ZMUIKit Control Center", win.titleContent.text);
                Assert.AreEqual(new Vector2(960f, 620f), win.minSize);

                yield return null;

                VisualElement root = win.rootVisualElement;
                Assert.IsNotNull(root, "rootVisualElement must be created.");
                Assert.Greater(root.styleSheets.count, 0, "ZMUIKitControlCenter.uss stylesheet must be attached.");

                VisualElement shellRoot = root.Q<VisualElement>("zmuikit-control-center-root");
                Assert.IsNotNull(shellRoot, "Shell root element must exist.");
                Assert.IsTrue(shellRoot.ClassListContains("zmui-root"));

                // Header assertions: Brand title, v1.1.0 badge, and 2 streamlined status capsules (no multi-theme switcher)
                Label brandTitle = root.Q<Label>("zmuikit-brand-title");
                Assert.IsNotNull(brandTitle);
                Assert.AreEqual("ZMUIKit 控制中心", brandTitle.text);

                Label versionBadge = root.Q<Label>("zmuikit-version-badge");
                Assert.IsNotNull(versionBadge);
                Assert.AreEqual("v1.1.0", versionBadge.text);

                VisualElement headerChips = root.Q<VisualElement>("zmuikit-header-chips");
                Assert.IsNotNull(headerChips);
                Assert.AreEqual(2, headerChips.childCount, "Header right must contain 2 streamlined status capsules (components + config sync).");
                Assert.IsNotNull(root.Q<VisualElement>("zmuikit-components-chip"));
                Assert.IsNotNull(root.Q<VisualElement>("zmuikit-save-chip"));

                // Sidebar assertions: gliding nav slider, 5 navigation tabs, quick actions, bottom watermark, and fixed footer
                VisualElement navSlider = root.Q<VisualElement>("zmuikit-nav-slider");
                Assert.IsNotNull(navSlider, "Gliding sidebar nav slider must exist.");

                VisualElement navList = root.Q<VisualElement>("zmuikit-nav-list");
                Assert.IsNotNull(navList);
                Assert.AreEqual(5, navList.childCount, "Left sidebar must contain exactly 5 workspace navigation tabs.");

                Assert.IsNotNull(root.Q<VisualElement>("zmuikit-sidebar-quick"), "Sidebar quick-action strip must exist.");
                Assert.IsNotNull(root.Q<VisualElement>("zmuikit-footer"), "Fixed bottom footer bar must exist.");
                Assert.IsNotNull(root.Q<VisualElement>("zmuikit-page-stage"), "Animated page stage must exist.");

                Label sidebarBrand = root.Q<Label>("zmuikit-sidebar-brand");
                Assert.IsNotNull(sidebarBrand);
                Assert.AreEqual("ZM Series · ZMUIKit v1.1.0", sidebarBrand.text);

                // Switch across all 5 workspaces & verify ZERO IMGUIContainer splicing + clean transition state
                ZMUIKitWorkspaceTab[] allTabs =
                {
                    ZMUIKitWorkspaceTab.Interaction,
                    ZMUIKitWorkspaceTab.Globalization,
                    ZMUIKitWorkspaceTab.Profiler,
                    ZMUIKitWorkspaceTab.AssetBaker,
                    ZMUIKitWorkspaceTab.MigrationAndSkill
                };

                for (int i = 0; i < allTabs.Length; i++)
                {
                    win.SelectWorkspace(allTabs[i]);
                    Assert.AreEqual(allTabs[i], win.ActiveTab);
                    AssertZeroUserImguiContainers(root, $"Tab {allTabs[i]}");

                    win.Repaint();
                    yield return null;

                    win.FlushAnimationsImmediate();
                    Assert.AreEqual(0, win.ActiveTweenCount, "All tweens must settle cleanly to 0 idle CPU.");
                    Assert.AreEqual(i * 46f, win.NavSliderTop, 0.01f, $"Nav slider must settle at tab {i} pitch.");
                }

                // Verify Profiler sub-tabs (0, 1, 2) with gliding segmented slider & zero IMGUIContainer splicing
                win.SelectWorkspace(ZMUIKitWorkspaceTab.Profiler);
                yield return null;
                Assert.IsNotNull(root.Q<VisualElement>("zmuikit-profiler-seg-slider"), "Profiler segmented slider must exist.");
                for (int s = 0; s < 3; s++)
                {
                    Button subBtn = root.Q<Button>($"zmuikit-profiler-subtab-{s}");
                    Assert.IsNotNull(subBtn, $"Missing Profiler sub-tab button {s}.");
                    SubmitButton(subBtn);
                    win.Repaint();
                    yield return null;
                    Assert.IsTrue(subBtn.ClassListContains("zmui-seg-item-active"),
                        $"Profiler sub-tab {s} must become active immediately after click.");
                    AssertZeroUserImguiContainers(root, $"Profiler sub-tab {s}");
                }

                // Verify Asset Baker sub-tabs (0, 1, 2) with gliding segmented slider, native controls & zero IMGUIContainer splicing
                win.SelectWorkspace(ZMUIKitWorkspaceTab.AssetBaker);
                yield return null;
                Assert.IsNotNull(root.Q<VisualElement>("zmuikit-baker-seg-slider"), "Asset Baker segmented slider must exist.");

                SubmitButton(root.Q<Button>("zmuikit-baker-subtab-0"));
                yield return null;
                Assert.IsNotNull(root.Q<ObjectField>("zmuikit-font-source-field"), "Font Baker native ObjectField must exist.");
                Assert.IsNotNull(root.Q<Button>("zmuikit-font-bake-btn"), "Font Baker primary button must exist.");
                AssertZeroUserImguiContainers(root, "Asset Baker Font sub-tab");

                SubmitButton(root.Q<Button>("zmuikit-baker-subtab-1"));
                yield return null;
                Assert.IsNotNull(root.Q<GradientField>("zmuikit-gradient-field"), "Gradient LUT Baker native GradientField must exist.");
                Assert.IsNotNull(root.Q<VisualElement>("zmuikit-gradient-preview-strip"), "Gradient LUT live preview strip must exist.");
                AssertZeroUserImguiContainers(root, "Asset Baker Gradient LUT sub-tab");

                SubmitButton(root.Q<Button>("zmuikit-baker-subtab-2"));
                yield return null;
                Assert.IsNotNull(root.Q<TextField>("zmuikit-emoji-source-field"), "Emoji Atlas Baker native source field must exist.");
                Assert.IsNotNull(root.Q<Button>("zmuikit-emoji-build-btn"), "Emoji Atlas Baker primary button must exist.");
                AssertZeroUserImguiContainers(root, "Asset Baker Emoji sub-tab");

                // Verify Migration & AI Skill workspace renders Official Demo Samples card + native migration panel + AI skill tiles with zero IMGUIContainer splicing
                win.SelectWorkspace(ZMUIKitWorkspaceTab.MigrationAndSkill);
                yield return null;
                Assert.IsNotNull(root.Q<VisualElement>("zmuikit-demo-samples-card"));
                Assert.IsNotNull(root.Q<VisualElement>("zmuikit-demo-primary-tile"));
                Assert.IsNotNull(root.Q<Button>("zmuikit-demo-import-btn"));
                Assert.IsNotNull(root.Q<Button>("zmuikit-demo-open-btn"));
                Assert.IsNotNull(root.Q<VisualElement>("zmuikit-migration-panel"));
                Assert.IsNotNull(root.Q<Button>("zmuikit-migration-dryrun-btn"));
                Assert.IsNotNull(root.Q<Button>("zmuikit-migration-execute-btn"));
                Assert.IsNotNull(root.Q<VisualElement>("zmuikit-skill-agents-tile"));
                Assert.IsNotNull(root.Q<VisualElement>("zmuikit-skill-claude-tile"));
                Assert.IsNotNull(root.Q<VisualElement>("zmuikit-skill-agentsmd-tile"));
                Assert.IsNotNull(root.Q<VisualElement>("zmuikit-skill-autosync-switch"));
                Assert.IsNotNull(root.Q<Button>("zmuikit-install-skill-btn"));
                Assert.IsNotNull(root.Q<Button>("zmuikit-uninstall-skill-btn"));
                AssertZeroUserImguiContainers(root, "Migration & AI Skill tab");

                win.FlushAnimationsImmediate();
                Assert.AreEqual(0, win.ActiveTweenCount);
            }
            finally
            {
                ZMUIProfilerWindow.SetOverdrawHeatmapPreview(false);
                if (win != null) win.Close();
            }
        }

        [UnityTest]
        public IEnumerator ZMUIKitWindow_MutatingControls_WritesBackDirectlyToZMUIKitSettingsSingleSource()
        {
            ZMUIKitSettings asset = ZMUIKitSettingsEditor.LoadOrCreateSettingsAsset();
            Assert.IsNotNull(asset, "ZMUIKitSettings.asset must exist.");

            bool origShowHitboxes = asset.ShowRaycastHitboxesPersisted;
            float origHitExp = asset.DefaultButtonHitExpansionPersisted;
            float origPressedScale = asset.DefaultButtonPressedScalePersisted;
            ZMRtlArabicGlobalPolicy origRtlPolicy = asset.RtlArabicSupportPersisted;

            ZMUIKitWindow win = null;
            try
            {
                win = ZMUIKitWindow.OpenWindow();
                win.SelectWorkspace(ZMUIKitWorkspaceTab.Interaction);
                yield return null;

                VisualElement root = win.rootVisualElement;

                // 1. Mutate DefaultButtonHitExpansion via Control Center FloatField -> verify live write-back
                FloatField hitExpField = root.Q<FloatField>("zmuikit-hit-expansion-field");
                Assert.IsNotNull(hitExpField, "Missing DefaultButtonHitExpansion FloatField.");
                hitExpField.value = 14f;
                Assert.AreEqual(14f, ZMUIKitSettings.DefaultButtonHitExpansion, 0.001f);
                Assert.AreEqual(14f, asset.DefaultButtonHitExpansionPersisted, 0.001f);

                Label interactionBadge = root.Q<Label>("zmuikit-interaction-badge");
                Assert.IsNotNull(interactionBadge);
                Assert.IsTrue(interactionBadge.text.Contains("+14px"), $"Expected badge to reflect +14px, got '{interactionBadge.text}'.");

                // 2. Mutate DefaultButtonPressedScale via Control Center FloatField -> verify live write-back
                FloatField scaleField = root.Q<FloatField>("zmuikit-pressed-scale-field");
                Assert.IsNotNull(scaleField, "Missing DefaultButtonPressedScale FloatField.");
                scaleField.value = 0.94f;
                Assert.AreEqual(0.94f, ZMUIKitSettings.DefaultButtonPressedScale, 0.001f);
                Assert.AreEqual(0.94f, asset.DefaultButtonPressedScalePersisted, 0.001f);
                Assert.IsTrue(interactionBadge.text.Contains("0.94x"), $"Expected badge to reflect 0.94x, got '{interactionBadge.text}'.");

                // 3. Toggle ShowRaycastHitboxes via animated .zmui-switch -> verify live write-back both ON and OFF
                VisualElement hitboxSwitch = root.Q<VisualElement>("zmuikit-hitbox-switch");
                Assert.IsNotNull(hitboxSwitch, "Missing .zmui-switch for ShowRaycastHitboxes.");
                Assert.IsTrue(hitboxSwitch.ClassListContains("zmui-switch"));

                ClickVisualElement(hitboxSwitch);
                Assert.IsTrue(ZMUIKitSettings.ShowRaycastHitboxes, "Clicking hitbox switch must enable ShowRaycastHitboxes.");
                Assert.IsTrue(asset.ShowRaycastHitboxesPersisted, "Persisted ShowRaycastHitboxes must write back true.");

                ClickVisualElement(hitboxSwitch);
                Assert.IsFalse(ZMUIKitSettings.ShowRaycastHitboxes, "Clicking hitbox switch again must disable ShowRaycastHitboxes.");
                Assert.IsFalse(asset.ShowRaycastHitboxesPersisted, "Persisted ShowRaycastHitboxes must write back false.");

                // 4. Switch to Tab 2 (Globalization) & mutate RtlArabicSupport across all 3 mode cards
                win.SelectWorkspace(ZMUIKitWorkspaceTab.Globalization);
                yield return null;

                VisualElement autoCard = root.Q<VisualElement>("zmuikit-rtl-card-auto");
                Assert.IsNotNull(autoCard, "Missing AutoByLanguage mode card.");
                Assert.IsTrue(autoCard.ClassListContains("zmui-mode-card"));
                ClickVisualElement(autoCard);
                Assert.AreEqual(ZMRtlArabicGlobalPolicy.AutoByLanguage, ZMUIKitSettings.RtlArabicSupport);
                Assert.AreEqual(ZMRtlArabicGlobalPolicy.AutoByLanguage, asset.RtlArabicSupportPersisted);

                VisualElement alwaysCard = root.Q<VisualElement>("zmuikit-rtl-card-always");
                Assert.IsNotNull(alwaysCard, "Missing AlwaysEnabled mode card.");
                ClickVisualElement(alwaysCard);
                Assert.AreEqual(ZMRtlArabicGlobalPolicy.AlwaysEnabled, ZMUIKitSettings.RtlArabicSupport);
                Assert.AreEqual(ZMRtlArabicGlobalPolicy.AlwaysEnabled, asset.RtlArabicSupportPersisted);

                VisualElement disabledCard = root.Q<VisualElement>("zmuikit-rtl-card-disabled");
                Assert.IsNotNull(disabledCard, "Missing Disabled mode card.");
                ClickVisualElement(disabledCard);
                Assert.AreEqual(ZMRtlArabicGlobalPolicy.Disabled, ZMUIKitSettings.RtlArabicSupport);
                Assert.AreEqual(ZMRtlArabicGlobalPolicy.Disabled, asset.RtlArabicSupportPersisted);
            }
            finally
            {
                if (win != null) win.Close();

                ZMUIKitSettingsEditor.SetShowRaycastHitboxes(origShowHitboxes);
                ZMUIKitSettingsEditor.SetInteractionDefaults(origHitExp, origPressedScale);
                ZMUIKitSettingsEditor.SetRtlArabicSupport(origRtlPolicy);
                ZMRaycastHitboxOverlay.DestroyAllOverlays();
                ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
            }
        }

        [Test]
        public void ZMUIKitEditorAssembly_ZeroCrossPackageDependencyOnZMUI_AndTopLevelMenuStrictCompliance()
        {
            string asmdefPath = Path.GetFullPath("Packages/com.zm.uikit/Editor/ZM.UIKit.Editor.asmdef");
            Assert.IsTrue(File.Exists(asmdefPath), $"Missing asmdef: {asmdefPath}");
            string asmdefJson = File.ReadAllText(asmdefPath);
            Assert.IsFalse(asmdefJson.Contains("\"ZM.UI\""), "ZM.UIKit.Editor.asmdef must NEVER reference ZM.UI.");
            Assert.IsFalse(asmdefJson.Contains("\"ZM.UI.Editor\""), "ZM.UIKit.Editor.asmdef must NEVER reference ZM.UI.Editor.");

            var legacyTopMenus = new List<string>();
            var foundTopMenus = new Dictionary<string, int>(StringComparer.Ordinal);
            var foundValidateMenus = new HashSet<string>(StringComparer.Ordinal);
            Type[] editorTypes = typeof(ZMUIKitWindow).Assembly.GetTypes();
            for (int t = 0; t < editorTypes.Length; t++)
            {
                MethodInfo[] methods = editorTypes[t].GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                for (int m = 0; m < methods.Length; m++)
                {
                    foreach (MenuItem mi in methods[m].GetCustomAttributes<MenuItem>())
                    {
                        if (mi.menuItem.StartsWith("ZMUIKit/", StringComparison.Ordinal))
                        {
                            legacyTopMenus.Add($"{editorTypes[t].Name}.{methods[m].Name} -> {mi.menuItem}");
                            continue;
                        }

                        if (mi.menuItem.StartsWith("ZM/ZMUIKit/", StringComparison.Ordinal))
                        {
                            if (mi.validate)
                            {
                                foundValidateMenus.Add(mi.menuItem);
                            }
                            else
                            {
                                foundTopMenus[mi.menuItem] = mi.priority;
                            }
                        }
                    }
                }
            }

            Assert.AreEqual(0, legacyTopMenus.Count,
                $"Zero legacy top-level ZMUIKit/ menus may remain in ZM.UIKit.Editor assembly, found: {string.Join(", ", legacyTopMenus)}");
            Assert.AreEqual("ZM/ZMUIKit/控制中心 (Control Center)", ZMUIKitWindow.ControlCenterMenuPath);
            Assert.AreEqual("ZM/ZMUIKit/全局显示实时点击热区", ZMUIKitSettingsEditor.ShowHitboxesMenuPath);
            Assert.AreEqual(2, foundTopMenus.Count,
                $"Expected strictly 2 top-level ZM/ZMUIKit/ menus in ZM.UIKit.Editor assembly, found {foundTopMenus.Count}: {string.Join(", ", foundTopMenus.Keys)}");
            Assert.IsTrue(foundTopMenus.TryGetValue("ZM/ZMUIKit/控制中心 (Control Center)", out int ccPriority));
            Assert.AreEqual(0, ccPriority);
            Assert.IsTrue(foundTopMenus.TryGetValue("ZM/ZMUIKit/全局显示实时点击热区", out int hbPriority));
            Assert.AreEqual(20, hbPriority);
            Assert.IsTrue(foundValidateMenus.Contains("ZM/ZMUIKit/全局显示实时点击热区"),
                "ZM/ZMUIKit/全局显示实时点击热区 must register a validate [MenuItem] for checked state sync.");

            bool origHitbox = ZMUIKitSettings.ShowRaycastHitboxes;
            try
            {
                ZMUIKitSettingsEditor.SetShowRaycastHitboxes(true);
                Assert.IsTrue(Menu.GetChecked(ZMUIKitSettingsEditor.ShowHitboxesMenuPath),
                    "Menu.GetChecked must return true when ShowRaycastHitboxes is enabled.");

                ZMUIKitSettingsEditor.SetShowRaycastHitboxes(false);
                Assert.IsFalse(Menu.GetChecked(ZMUIKitSettingsEditor.ShowHitboxesMenuPath),
                    "Menu.GetChecked must return false when ShowRaycastHitboxes is disabled.");
            }
            finally
            {
                ZMUIKitSettingsEditor.SetShowRaycastHitboxes(origHitbox);
                ZMRaycastHitboxOverlay.DestroyAllOverlays();
                ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
            }

            // 3. Verify ControlCenter source files contain ZERO IMGUIContainer instantiations
            string ccDir = Path.GetFullPath("Packages/com.zm.uikit/Editor/ControlCenter");
            Assert.IsTrue(Directory.Exists(ccDir));
            string[] ccScripts = Directory.GetFiles(ccDir, "*.cs", SearchOption.AllDirectories);
            for (int i = 0; i < ccScripts.Length; i++)
            {
                string src = File.ReadAllText(ccScripts[i]);
                Assert.IsFalse(src.Contains("new IMGUIContainer"),
                    $"ControlCenter script must not instantiate IMGUIContainer: {Path.GetFileName(ccScripts[i])}");
            }
        }

        [Test]
        public void ZMUIKitSampleManager_DiscoversOfficial3TabDemoSample_AndValidatesSelfContainedAssets()
        {
            List<ZMSampleDescriptor> samples = ZMUIKitSampleManager.GetOfficialSamples();
            Assert.GreaterOrEqual(samples.Count, 5, "Expected at least 5 official UPM samples in com.zm.uikit/package.json.");
            Assert.IsTrue(ZMUIKitSampleManager.TryGetPrimaryDemoSample(out ZMSampleDescriptor primary),
                "Primary 3-Tab Showcase Demo sample must be discoverable via Sample.FindByPackage.");
            Assert.IsTrue(primary.IsPrimaryDemo);
            StringAssert.Contains("01", primary.DisplayName);
            StringAssert.Contains("01-ShowcaseDemo", primary.ResolvedPath.Replace('\\', '/'));

            // Verify Sample directory is 100% self-contained with matching .meta files and zero host-project dependencies
            string sampleDir = Path.GetFullPath(primary.ResolvedPath);
            Assert.IsTrue(Directory.Exists(sampleDir), $"Missing sample directory: {sampleDir}");

            string scenePath = Path.Combine(sampleDir, ZMUIKitSampleManager.PrimaryDemoSceneFileName);
            string ctrlPath = Path.Combine(sampleDir, "Runtime", "ZMUIKitShowcaseDemoController.cs");
            string asmdefPath = Path.Combine(sampleDir, "Runtime", "ZM.UIKit.Samples.ShowcaseDemo.asmdef");
            string cjkFontPath = Path.Combine(sampleDir, "Fonts", "ZMUIKitShowcase_CJK_SDF.asset");
            string arabicFontPath = Path.Combine(sampleDir, "Fonts", "ZMUIKitShowcase_Arabic_SDF.asset");

            string[] requiredAssets = { scenePath, ctrlPath, asmdefPath, cjkFontPath, arabicFontPath };
            for (int i = 0; i < requiredAssets.Length; i++)
            {
                Assert.IsTrue(File.Exists(requiredAssets[i]), $"Missing Sample asset: {requiredAssets[i]}");
                Assert.IsTrue(File.Exists(requiredAssets[i] + ".meta"), $"Missing Sample .meta: {requiredAssets[i]}.meta");
            }

            // Ensure legacy menu-polluting Editor folder was removed from 01-ShowcaseDemo
            Assert.IsFalse(Directory.Exists(Path.Combine(sampleDir, "Editor")),
                "01-ShowcaseDemo must not contain legacy Editor menu-polluting scripts.");

            // Ensure zero hardcoded Assets/ZMUIKitDemo paths & zero TMP Essentials shader GUID references
            string ctrlSrc = File.ReadAllText(ctrlPath);
            Assert.IsFalse(ctrlSrc.Contains("Assets/ZMUIKitDemo"), "Sample controller must not hardcode Assets/ZMUIKitDemo.");
            Assert.IsFalse(ctrlSrc.Contains("[MenuItem("), "Sample controller must not register top-bar MenuItems.");
            Assert.IsFalse(ctrlSrc.Contains("Input.GetKeyDown"), "Sample controller must use ZMEventSystemInputAdapter instead of legacy Input.GetKeyDown.");
            StringAssert.Contains("namespace ZM.UIKit.Samples.ShowcaseDemo", ctrlSrc);
            StringAssert.Contains("class ZMUIKitShowcaseDemoController", ctrlSrc);

            string sceneYaml = File.ReadAllText(scenePath);
            Assert.IsFalse(sceneYaml.Contains("Assets/ZMUIKitDemo"), "Sample scene must not reference Assets/ZMUIKitDemo.");
            Assert.IsFalse(sceneYaml.Contains("05b1885767d794308b0cf7c28515120d"), "Sample scene must not point to dev repo ZMUIKitDemoController GUID.");
            Assert.IsFalse(sceneYaml.Contains("f81cc7e90d9d7475e91dbe72a8d2cb1b"), "Sample scene must not point to dev repo CJK font GUID.");
            Assert.IsFalse(sceneYaml.Contains("ZMUIKit -> Show Raycast Hitboxes"), "Sample scene subtitle must use updated ZM/ZMUIKit menu path.");
            StringAssert.Contains("ZM/ZMUIKit ->", sceneYaml, "Sample scene subtitle must reference ZM/ZMUIKit menu.");
            StringAssert.Contains("6f4a8d2c9e17453b8a01e7f3c5d92b4a", sceneYaml, "Sample scene EventSystem must attach ZMEventSystemInputAdapter.");

            // Verify both custom TMP SDF shaders support Unity 2023.2+/Unity 6 TEXCOORD0.w xScale packing
            string pkgRoot = Directory.GetParent(Directory.GetParent(sampleDir).FullName).FullName;
            string[] tmpShaders =
            {
                Path.Combine(pkgRoot, "Shaders", "ZMTMP_SDF_Mobile.shader"),
                Path.Combine(pkgRoot, "Shaders", "ZMTMP_SDF_Outer2Pass.shader")
            };
            for (int i = 0; i < tmpShaders.Length; i++)
            {
                Assert.IsTrue(File.Exists(tmpShaders[i]), $"Missing TMP shader: {tmpShaders[i]}");
                string shaderSrc = File.ReadAllText(tmpShaders[i]);
                StringAssert.Contains("#if UNITY_VERSION >= 202320", shaderSrc,
                    $"{Path.GetFileName(tmpShaders[i])} must branch on UNITY_VERSION >= 202320 for Unity 6 TMP UV0.w xScale.");
                StringAssert.Contains("float4 texcoord0 : TEXCOORD0;", shaderSrc);
                StringAssert.Contains("input.texcoord0.w", shaderSrc);
                StringAssert.Contains("input.texcoord1.y", shaderSrc);
            }

            string cjkYaml = File.ReadAllText(cjkFontPath);
            string arabicYaml = File.ReadAllText(arabicFontPath);
            Assert.IsFalse(cjkYaml.Contains("fe393ace9b354375a9cb14cdbbc28be4"), "Sample CJK font must not depend on TMP Essentials TMP_SDF-Mobile.shader GUID.");
            Assert.IsFalse(arabicYaml.Contains("fe393ace9b354375a9cb14cdbbc28be4"), "Sample Arabic font must not depend on TMP Essentials TMP_SDF-Mobile.shader GUID.");
            Assert.IsFalse(cjkYaml.Contains("1d5d3aad9008543878c7d0ddbd450d82"), "Sample CJK font must use 1-Pass ZMTMP_SDF_Mobile (not 2-Pass shader which URP drops).");
            Assert.IsFalse(arabicYaml.Contains("1d5d3aad9008543878c7d0ddbd450d82"), "Sample Arabic font must use 1-Pass ZMTMP_SDF_Mobile (not 2-Pass shader which URP drops).");
            StringAssert.Contains("a9e7c3b142f5489d9b1e6c2a8f4d0e71", cjkYaml, "Sample CJK font must reference package-internal 1-Pass ZMTMP_SDF_Mobile.shader.");
            StringAssert.Contains("a9e7c3b142f5489d9b1e6c2a8f4d0e71", arabicYaml, "Sample Arabic font must reference package-internal 1-Pass ZMTMP_SDF_Mobile.shader.");

            // Verify Samples 02..04 ship isolated .asmdef files and Sample 05 adapters are 100% macro-guarded
            string samplesRoot = Directory.GetParent(sampleDir).FullName;
            Assert.IsTrue(File.Exists(Path.Combine(samplesRoot, "02-FullEmojiPack", "Runtime", "ZM.UIKit.Samples.FullEmojiPack.asmdef")));
            Assert.IsTrue(File.Exists(Path.Combine(samplesRoot, "02-FullEmojiPack", "Editor", "ZM.UIKit.Samples.FullEmojiPack.Editor.asmdef")));
            Assert.IsTrue(File.Exists(Path.Combine(samplesRoot, "03-ArabicRTL-Demo", "Runtime", "ZM.UIKit.Samples.ArabicRtlDemo.asmdef")));
            Assert.IsTrue(File.Exists(Path.Combine(samplesRoot, "03-ArabicRTL-Demo", "Editor", "ZM.UIKit.Samples.ArabicRtlDemo.Editor.asmdef")));
            Assert.IsTrue(File.Exists(Path.Combine(samplesRoot, "04-ZMUI-ZMAsset-Bridge", "Runtime", "ZM.UIKit.Samples.EcosystemBridge.asmdef")));
            Assert.IsTrue(File.Exists(Path.Combine(samplesRoot, "04-ZMUI-ZMAsset-Bridge", "Editor", "ZM.UIKit.Samples.EcosystemBridge.Editor.asmdef")));

            string[] adapterFiles = Directory.GetFiles(Path.Combine(samplesRoot, "05-ThirdParty-Adapters"), "*.cs", SearchOption.AllDirectories);
            Assert.GreaterOrEqual(adapterFiles.Length, 7);
            for (int i = 0; i < adapterFiles.Length; i++)
            {
                string firstLine = File.ReadAllLines(adapterFiles[i])[0].Trim();
                StringAssert.StartsWith("#if ZM_UIKIT_", firstLine,
                    $"Third-party adapter '{Path.GetFileName(adapterFiles[i])}' must start with a #if ZM_UIKIT_* macro guard.");
            }

            // Verify ZMEventSystemInputAdapter attaches compatible input module cleanly without throwing
            var esGo = new GameObject("ZMInputAdapterTestES");
            try
            {
                ZM.UIKit.Components.ZMEventSystemInputAdapter.EnsureEventSystemInputModule(esGo);
                Assert.IsNotNull(esGo.GetComponent<UnityEngine.EventSystems.EventSystem>());
                Assert.IsNotNull(esGo.GetComponent<ZM.UIKit.Components.ZMEventSystemInputAdapter>());
                Assert.IsNotNull(esGo.GetComponent<UnityEngine.EventSystems.BaseInputModule>());
                _ = ZM.UIKit.Components.ZMEventSystemInputAdapter.WasEscapePressedThisFrame();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(esGo);
            }

            // In dev repo, FindAvailableDemoSceneAssetPath must intelligently find Assets/ZMUIKitDemo/ZMUIKitDemo.unity
            if (ZMUIKitSampleManager.IsDevRepoDemoSceneAvailable())
            {
                string resolvedScene = ZMUIKitSampleManager.FindAvailableDemoSceneAssetPath(out _);
                Assert.IsFalse(string.IsNullOrEmpty(resolvedScene), "Dev repo must resolve an available Demo scene path.");
            }
        }

        private static void AssertZeroUserImguiContainers(VisualElement root, string context)
        {
            List<IMGUIContainer> containers = root.Query<IMGUIContainer>().ToList();
            for (int i = 0; i < containers.Count; i++)
            {
                bool insideUnityBuiltInField = false;
                VisualElement cursor = containers[i].parent;
                while (cursor != null)
                {
                    if (cursor is ColorField || cursor is GradientField)
                    {
                        insideUnityBuiltInField = true;
                        break;
                    }
                    cursor = cursor.parent;
                }
                Assert.IsTrue(insideUnityBuiltInField,
                    $"{context} contains a non-builtin IMGUIContainer ('{containers[i].name}').");
            }
        }

        [UnityTest]
        public IEnumerator ZMUIKitWindow_RealGeometryLayout_ZeroCardOverflow_ZeroDraggerBorder_AndFilledSlidersSync()
        {
            ZMUIKitSettings asset = ZMUIKitSettingsEditor.LoadOrCreateSettingsAsset();
            Assert.IsNotNull(asset);

            float origHitExp = asset.DefaultButtonHitExpansionPersisted;
            float origPressedScale = asset.DefaultButtonPressedScalePersisted;

            ZMUIKitWindow win = null;
            try
            {
                win = ZMUIKitWindow.OpenWindow();

                Vector2[] testSizes =
                {
                    new Vector2(960f, 620f),
                    new Vector2(1280f, 760f)
                };

                ZMUIKitWorkspaceTab[] allTabs =
                {
                    ZMUIKitWorkspaceTab.Interaction,
                    ZMUIKitWorkspaceTab.Globalization,
                    ZMUIKitWorkspaceTab.Profiler,
                    ZMUIKitWorkspaceTab.AssetBaker,
                    ZMUIKitWorkspaceTab.MigrationAndSkill
                };

                for (int szIdx = 0; szIdx < testSizes.Length; szIdx++)
                {
                    Vector2 sz = testSizes[szIdx];
                    win.position = new Rect(40f, 40f, sz.x, sz.y);
                    win.Repaint();
                    yield return null;
                    yield return null;

                    VisualElement root = win.rootVisualElement;
                    Assert.IsNotNull(root);

                    for (int t = 0; t < allTabs.Length; t++)
                    {
                        ZMUIKitWorkspaceTab tab = allTabs[t];
                        win.SelectWorkspace(tab);
                        win.FlushAnimationsImmediate();
                        yield return WaitForLayoutSettled(win);

                        string ctx = $"{sz.x}x{sz.y} / {tab}";
                        AssertZeroOverflowAndValidSliders(root, ctx);

                        if (tab == ZMUIKitWorkspaceTab.Profiler)
                        {
                            for (int s = 0; s < 3; s++)
                            {
                                Button subBtn = root.Q<Button>($"zmuikit-profiler-subtab-{s}");
                                Assert.IsNotNull(subBtn);
                                SubmitButton(subBtn);
                                win.FlushAnimationsImmediate();
                                yield return WaitForLayoutSettled(win);
                                AssertZeroOverflowAndValidSliders(root, $"{ctx} / SubTab {s}");
                            }
                        }
                        else if (tab == ZMUIKitWorkspaceTab.AssetBaker)
                        {
                            for (int s = 0; s < 3; s++)
                            {
                                Button subBtn = root.Q<Button>($"zmuikit-baker-subtab-{s}");
                                Assert.IsNotNull(subBtn);
                                SubmitButton(subBtn);
                                win.FlushAnimationsImmediate();
                                yield return WaitForLayoutSettled(win);
                                AssertZeroOverflowAndValidSliders(root, $"{ctx} / SubTab {s}");

                                if (s == 1)
                                {
                                    VisualElement stage = root.Q<VisualElement>("zmuikit-page-stage");
                                    List<ObjectField> gradObjFields = stage.Query<ObjectField>().ToList();
                                    Assert.GreaterOrEqual(gradObjFields.Count, 2,
                                        $"[{ctx} / SubTab 1] Expected >= 2 ObjectFields (Target TMP_FontAsset & StylePreset).");
                                    Vector2Field uvField = stage.Q<Vector2Field>("zmuikit-gradient-uv-field");
                                    Assert.IsNotNull(uvField,
                                        $"[{ctx} / SubTab 1] Missing Face UV Scroll Speed Vector2Field.");
                                }
                            }
                        }
                    }
                }

                // Explicitly verify .zm-slider-fill width percentage updates in sync with slider value changes
                win.SelectWorkspace(ZMUIKitWorkspaceTab.Interaction);
                win.FlushAnimationsImmediate();
                yield return WaitForLayoutSettled(win);

                VisualElement interactionRoot = win.rootVisualElement;
                Slider hitSlider = interactionRoot.Q<Slider>("zmuikit-hit-expansion-slider");
                Assert.IsNotNull(hitSlider, "Missing hit expansion slider.");
                VisualElement hitFill = hitSlider.Q("zm-slider-fill");
                Assert.IsNotNull(hitFill, "Filled slider must contain .zm-slider-fill inside #unity-tracker.");
                Assert.IsTrue(hitFill.ClassListContains("zm-slider-fill"));

                // Set to 30 out of [0, 60] => expect 50% fill
                hitSlider.value = 30f;
                Assert.AreEqual(LengthUnit.Percent, hitFill.style.width.value.unit);
                Assert.AreEqual(50f, hitFill.style.width.value.value, 0.5f, "Fill width must sync to 50% at 30/60.");

                // Set via companion FloatField to 60 => expect 100% fill
                FloatField hitField = interactionRoot.Q<FloatField>("zmuikit-hit-expansion-field");
                Assert.IsNotNull(hitField);
                hitField.value = 60f;
                Assert.AreEqual(100f, hitFill.style.width.value.value, 0.5f, "Fill width must sync to 100% when companion FloatField is set to max.");

                // Set via companion FloatField to 0 => expect 0% fill
                hitField.value = 0f;
                Assert.AreEqual(0f, hitFill.style.width.value.value, 0.5f, "Fill width must sync to 0% when companion FloatField is set to min.");

                // Also verify SliderInt in Asset Baker -> Font Baker updates .zm-slider-fill
                win.SelectWorkspace(ZMUIKitWorkspaceTab.AssetBaker);
                win.FlushAnimationsImmediate();
                yield return WaitForLayoutSettled(win);
                Button fontSubBtn = interactionRoot.Q<Button>("zmuikit-baker-subtab-0");
                if (fontSubBtn != null) SubmitButton(fontSubBtn);
                win.FlushAnimationsImmediate();
                yield return WaitForLayoutSettled(win);

                List<SliderInt> intSliders = interactionRoot.Query<SliderInt>().ToList();
                Assert.GreaterOrEqual(intSliders.Count, 2, "Font Baker must contain SliderInt controls.");
                SliderInt ptSlider = intSliders[0];
                VisualElement ptFill = ptSlider.Q("zm-slider-fill");
                Assert.IsNotNull(ptFill, "SliderInt must contain .zm-slider-fill inside #unity-tracker.");
                ptSlider.value = ptSlider.highValue;
                Assert.AreEqual(100f, ptFill.style.width.value.value, 0.5f);
                ptSlider.value = ptSlider.lowValue;
                Assert.AreEqual(0f, ptFill.style.width.value.value, 0.5f);
            }
            finally
            {
                ZMUIProfilerWindow.SetOverdrawHeatmapPreview(false);
                if (win != null) win.Close();
                ZMUIKitSettingsEditor.SetInteractionDefaults(origHitExp, origPressedScale);
                ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
            }
        }

        private static IEnumerator WaitForLayoutSettled(EditorWindow win)
        {
            for (int frame = 0; frame < 6; frame++)
            {
                win.rootVisualElement.MarkDirtyRepaint();
                win.Repaint();
                yield return null;

                List<VisualElement> cards = win.rootVisualElement.Query(className: "zmui-card").ToList();
                if (cards.Count > 0 && cards[0].worldBound.width > 50f)
                {
                    break;
                }
            }
        }

        private static void AssertZeroOverflowAndValidSliders(VisualElement root, string context)
        {
            Rect rootBounds = root.worldBound;
            Assert.Greater(rootBounds.width, 100f, $"[{context}] Window rootVisualElement did not finish layout.");

            // Assertion 1: Zero right-edge overflow on every card and every visible child inside every card
            List<VisualElement> cards = root.Query(className: "zmui-card").ToList();
            Assert.Greater(cards.Count, 0, $"[{context}] Expected at least 1 .zmui-card.");

            for (int c = 0; c < cards.Count; c++)
            {
                VisualElement card = cards[c];
                if (card.resolvedStyle.display == DisplayStyle.None) continue;

                Rect cardBounds = card.worldBound;
                Assert.Greater(cardBounds.width, 50f, $"[{context}] Card #{c} failed to compute width.");
                Assert.LessOrEqual(
                    cardBounds.xMax,
                    rootBounds.xMax - 8f,
                    $"[{context}] Card #{c} overflows window right edge: card.xMax={cardBounds.xMax:F1}, root.xMax={rootBounds.xMax:F1}");

                List<VisualElement> descendants = card.Query<VisualElement>().ToList();
                for (int d = 0; d < descendants.Count; d++)
                {
                    VisualElement child = descendants[d];
                    if (child == card) continue;
                    if (child.resolvedStyle.display == DisplayStyle.None) continue;
                    if (child.name == "unity-dragger-border") continue;

                    // Only inspect leaf controls and key interactive elements (skip internal clipped text spans inside ScrollView/TextInput)
                    bool isCheckTarget = child is FloatField
                        || child is IntegerField
                        || child is TextField
                        || child is Slider
                        || child is SliderInt
                        || child is Button
                        || child is ObjectField
                        || child is ColorField
                        || child is GradientField
                        || child.ClassListContains("zmui-switch")
                        || child.ClassListContains("zmui-mode-card")
                        || child.ClassListContains("zmui-badge-green")
                        || child.ClassListContains("zmui-badge-accent")
                        || child.ClassListContains("zmui-badge-amber")
                        || child.ClassListContains("zmui-badge-muted");

                    if (!isCheckTarget) continue;

                    Rect cb = child.worldBound;
                    if (cb.width <= 0.1f || cb.height <= 0.1f) continue;

                    Assert.LessOrEqual(
                        cb.xMax,
                        cardBounds.xMax + 1f,
                        $"[{context}] Control '{child.GetType().Name}' (name='{child.name}') overflows Card #{c} right border: child.xMax={cb.xMax:F1}, card.xMax={cardBounds.xMax:F1}");
                }
            }

            // Assertion 2 & 3: Every workspace Slider / SliderInt (excluding ScrollView internal Scroller)
            // hides #unity-dragger-border, aligns dragger center Y with tracker center Y, AND contains .zm-slider-fill
            VisualElement pageStage = root.Q<VisualElement>("zmuikit-page-stage");
            Assert.IsNotNull(pageStage, $"[{context}] Missing zmuikit-page-stage.");

            List<Slider> floatSliders = pageStage.Query<Slider>().ToList();
            for (int i = 0; i < floatSliders.Count; i++)
            {
                if (floatSliders[i].GetFirstAncestorOfType<Scroller>() != null) continue;
                AssertSliderStructure(floatSliders[i], context);
            }

            List<SliderInt> intSliders = pageStage.Query<SliderInt>().ToList();
            for (int i = 0; i < intSliders.Count; i++)
            {
                if (intSliders[i].GetFirstAncestorOfType<Scroller>() != null) continue;
                AssertSliderStructure(intSliders[i], context);
            }

            // Assertion 4: Vertical centering & single-line height consistency for ObjectField, Vector2Field,
            // TextField/FloatField/IntegerField, and icon+text action buttons
            AssertFieldVerticalCentering(pageStage, context);
        }

        private static void AssertFieldVerticalCentering(VisualElement pageStage, string context)
        {
            // 1. ObjectField: single-line height <= 34px, icon / label / selector center Y aligned with input center Y <= 2.0px
            List<ObjectField> objectFields = pageStage.Query<ObjectField>().ToList();
            for (int i = 0; i < objectFields.Count; i++)
            {
                ObjectField objField = objectFields[i];
                if (objField.resolvedStyle.display == DisplayStyle.None) continue;
                if (objField.worldBound.width <= 1f) continue;

                Assert.LessOrEqual(
                    objField.worldBound.height,
                    34f,
                    $"[{context}] ObjectField #{i} ('{objField.name}') height stretched vertically: {objField.worldBound.height:F1}px > 34px.");

                VisualElement input = objField.Q(className: "unity-object-field__input");
                VisualElement icon = objField.Q(className: "unity-object-field-display__icon");
                VisualElement label = objField.Q(className: "unity-object-field-display__label");
                VisualElement selector = objField.Q(className: "unity-object-field__selector");

                Assert.IsNotNull(input, $"[{context}] ObjectField #{i} missing .unity-object-field__input.");
                Assert.IsNotNull(label, $"[{context}] ObjectField #{i} missing .unity-object-field-display__label.");
                Assert.IsNotNull(selector, $"[{context}] ObjectField #{i} missing .unity-object-field__selector.");

                float inputCenterY = input.worldBound.center.y;
                if (icon != null && icon.worldBound.height > 0.5f)
                {
                    Assert.LessOrEqual(
                        Mathf.Abs(icon.worldBound.center.y - inputCenterY),
                        2.0f,
                        $"[{context}] ObjectField #{i} icon center.y ({icon.worldBound.center.y:F2}) misaligned with input center.y ({inputCenterY:F2}).");
                }

                Assert.LessOrEqual(
                    Mathf.Abs(label.worldBound.center.y - inputCenterY),
                    2.0f,
                    $"[{context}] ObjectField #{i} label center.y ({label.worldBound.center.y:F2}) misaligned with input center.y ({inputCenterY:F2}).");
                Assert.AreEqual(
                    TextAnchor.MiddleLeft,
                    label.resolvedStyle.unityTextAlign,
                    $"[{context}] ObjectField #{i} label must use MiddleLeft text alignment.");
                Assert.AreEqual(0f, label.resolvedStyle.paddingTop, 0.5f, $"[{context}] ObjectField #{i} label paddingTop must be 0.");
                Assert.AreEqual(0f, label.resolvedStyle.paddingBottom, 0.5f, $"[{context}] ObjectField #{i} label paddingBottom must be 0.");

                Assert.LessOrEqual(
                    Mathf.Abs(selector.worldBound.center.y - inputCenterY),
                    2.0f,
                    $"[{context}] ObjectField #{i} selector center.y ({selector.worldBound.center.y:F2}) misaligned with input center.y ({inputCenterY:F2}).");
            }

            // 2. Vector2Field: X & Y axis labels vertically centered with their companion FloatField inputs (<= 2.0px)
            List<Vector2Field> vector2Fields = pageStage.Query<Vector2Field>().ToList();
            for (int i = 0; i < vector2Fields.Count; i++)
            {
                Vector2Field vecField = vector2Fields[i];
                if (vecField.resolvedStyle.display == DisplayStyle.None) continue;
                if (vecField.worldBound.width <= 1f) continue;

                Assert.LessOrEqual(
                    vecField.worldBound.height,
                    34f,
                    $"[{context}] Vector2Field '{vecField.name}' height stretched vertically: {vecField.worldBound.height:F1}px > 34px.");

                List<VisualElement> axisFields = vecField.Query(className: "unity-composite-field__field").ToList();
                Assert.AreEqual(2, axisFields.Count, $"[{context}] Vector2Field '{vecField.name}' expected 2 axis subfields (X/Y).");

                for (int a = 0; a < axisFields.Count; a++)
                {
                    VisualElement axisField = axisFields[a];
                    VisualElement axisLabel = axisField.Q(className: "unity-base-field__label");
                    VisualElement axisInput = axisField.Q(className: "unity-base-text-field__input");
                    Assert.IsNotNull(axisLabel, $"[{context}] Vector2Field '{vecField.name}' axis #{a} missing label.");
                    Assert.IsNotNull(axisInput, $"[{context}] Vector2Field '{vecField.name}' axis #{a} missing text input.");

                    Assert.LessOrEqual(
                        Mathf.Abs(axisLabel.worldBound.center.y - axisInput.worldBound.center.y),
                        2.0f,
                        $"[{context}] Vector2Field '{vecField.name}' axis #{a} ('{axisField.name}') label center.y ({axisLabel.worldBound.center.y:F2}) misaligned with input center.y ({axisInput.worldBound.center.y:F2}).");
                    Assert.AreEqual(
                        TextAnchor.MiddleCenter,
                        axisLabel.resolvedStyle.unityTextAlign,
                        $"[{context}] Vector2Field '{vecField.name}' axis #{a} label must use MiddleCenter alignment.");
                    Assert.AreEqual(0f, axisLabel.resolvedStyle.paddingTop, 0.5f, $"[{context}] Vector2Field axis #{a} label paddingTop must be 0.");
                    Assert.AreEqual(0f, axisLabel.resolvedStyle.paddingBottom, 0.5f, $"[{context}] Vector2Field axis #{a} label paddingBottom must be 0.");
                }
            }

            // 3. Single-line TextField / FloatField / IntegerField height & inner text centering
            List<TextField> textFields = pageStage.Query<TextField>().ToList();
            for (int i = 0; i < textFields.Count; i++)
            {
                TextField tf = textFields[i];
                if (tf.multiline || tf.resolvedStyle.display == DisplayStyle.None || tf.worldBound.width <= 1f) continue;
                Assert.LessOrEqual(
                    tf.worldBound.height,
                    34f,
                    $"[{context}] TextField '{tf.name}' height stretched: {tf.worldBound.height:F1}px > 34px.");
            }

            // 4. Icon + Text buttons (e.g. primary bake buttons) must align icon & text on the same horizontal centerline
            List<Button> buttons = pageStage.Query<Button>().ToList();
            for (int i = 0; i < buttons.Count; i++)
            {
                Button btn = buttons[i];
                if (btn.resolvedStyle.display == DisplayStyle.None || btn.worldBound.width <= 1f) continue;
                ZMUIKitVectorIcon btnIcon = btn.Q<ZMUIKitVectorIcon>();
                Label btnLabel = btn.Q<Label>();
                if (btnIcon == null || btnLabel == null) continue;
                if (btnIcon.worldBound.height <= 0.5f || btnLabel.worldBound.height <= 0.5f) continue;

                float btnCenterY = btn.worldBound.center.y;
                Assert.LessOrEqual(
                    Mathf.Abs(btnIcon.worldBound.center.y - btnCenterY),
                    2.0f,
                    $"[{context}] Button '{btn.name}' icon center.y ({btnIcon.worldBound.center.y:F2}) misaligned with button center.y ({btnCenterY:F2}).");
                Assert.LessOrEqual(
                    Mathf.Abs(btnLabel.worldBound.center.y - btnCenterY),
                    2.0f,
                    $"[{context}] Button '{btn.name}' label center.y ({btnLabel.worldBound.center.y:F2}) misaligned with button center.y ({btnCenterY:F2}).");
            }
        }

        private static void AssertSliderStructure(VisualElement slider, string context)
        {
            VisualElement draggerBorder = slider.Q("unity-dragger-border");
            if (draggerBorder != null)
            {
                Assert.AreEqual(
                    DisplayStyle.None,
                    draggerBorder.resolvedStyle.display,
                    $"[{context}] Slider '{slider.name}' #unity-dragger-border must have display: none.");
            }

            VisualElement tracker = slider.Q("unity-tracker");
            Assert.IsNotNull(tracker, $"[{context}] Slider '{slider.name}' missing #unity-tracker.");

            VisualElement fill = tracker.Q("zm-slider-fill");
            Assert.IsNotNull(fill, $"[{context}] Slider '{slider.name}' missing .zm-slider-fill inside #unity-tracker.");
            Assert.IsTrue(fill.ClassListContains("zm-slider-fill"));

            VisualElement dragger = slider.Q("unity-dragger");
            Assert.IsNotNull(dragger, $"[{context}] Slider '{slider.name}' missing #unity-dragger.");
            if (tracker.worldBound.height > 0.5f && dragger.worldBound.height > 0.5f)
            {
                float trackerCenterY = tracker.worldBound.center.y;
                float draggerCenterY = dragger.worldBound.center.y;
                Assert.LessOrEqual(
                    Mathf.Abs(trackerCenterY - draggerCenterY),
                    1.5f,
                    $"[{context}] Slider '{slider.name}' dragger center Y ({draggerCenterY:F1}) misaligned with tracker center Y ({trackerCenterY:F1}).");
            }
        }

        private static void ClickVisualElement(VisualElement element)
        {
            Assert.IsNotNull(element);
            using (ClickEvent evt = ClickEvent.GetPooled())
            {
                evt.target = element;
                element.SendEvent(evt);
            }
        }

        private static void SubmitButton(Button button)
        {
            Assert.IsNotNull(button);
            using (NavigationSubmitEvent evt = NavigationSubmitEvent.GetPooled())
            {
                evt.target = button;
                button.SendEvent(evt);
            }
        }
    }
}
