using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.Editor;
using ZM.UIKit.Editor.AI;
using Object = UnityEngine.Object;

namespace ZM.UIKit.Tests.Editor
{
    /// <summary>
    /// Comprehensive EditMode verification suite for:
    /// 1) ZMUIFactory all 22 component factory methods (0 null refs, display raycastTarget == false);
    /// 2) ZMUIKitAgentCLI end-to-end closed loop (CompileBlueprint -> AuditAsset -> RenderPreview PNG);
    /// 3) ZMAISkillInstaller one-click deployment to .agents/skills/zmuikit & .claude/skills/zmuikit;
    /// 4) Case-sensitive documentation link validation across READMEs, llms.txt, Documentation~, and SKILL.md.
    /// </summary>
    public sealed class ZMUIKitAIToolchainAndDocsEditorTests
    {
        public const string PreviewOutputPngPath = "/tmp/zmuikit_ai_blueprint_preview.png";

        [SetUp]
        public void SetUp()
        {
            ZMUITickManager.ResetStatics();
            ZMTooltip.ResetStatics();
            ZMToast.ResetStatics();
        }

        [TearDown]
        public void TearDown()
        {
            ZMUITickManager.ResetStatics();
            ZMTooltip.ResetStatics();
            ZMToast.ResetStatics();
        }

        [Test]
        public void ZMUIFactory_All22FactoryMethods_CreateValidComponentsWithDisplayRaycastDisabled()
        {
            var canvasGo = new GameObject("FactoryTestCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Transform root = canvasGo.transform;

            try
            {
                Canvas ensured = ZMUIFactory.EnsureCanvas(root);
                Assert.AreSame(canvas, ensured);
                Assert.AreEqual(
                    ZMVertexChannelPacker.RequiredSdfCanvasChannels,
                    canvas.additionalShaderChannels & ZMVertexChannelPacker.RequiredSdfCanvasChannels);

                ZMText txt = ZMUIFactory.CreateText(root);
                Assert.IsNotNull(txt);
                Assert.IsFalse(txt.raycastTarget, "Pure display ZMText must have raycastTarget = false.");

                ZMImage img = ZMUIFactory.CreateImage(root);
                Assert.IsNotNull(img);
                Assert.IsFalse(img.raycastTarget, "Pure display ZMImage must have raycastTarget = false.");

                ZMRawImage raw = ZMUIFactory.CreateRawImage(root);
                Assert.IsNotNull(raw);
                Assert.IsFalse(raw.raycastTarget, "Pure display ZMRawImage must have raycastTarget = false.");

                ZMButton btn = ZMUIFactory.CreateButton(root);
                Assert.IsNotNull(btn.targetGraphic);
                Assert.IsTrue(btn.targetGraphic.raycastTarget);
                Assert.IsFalse(btn.GetComponentInChildren<ZMText>(true).raycastTarget);

                ZMEmojiButton emojiBtn = ZMUIFactory.CreateEmojiButton(root);
                Assert.IsNotNull(emojiBtn.BackgroundImage);
                Assert.IsNotNull(emojiBtn.ContentText);
                Assert.IsFalse(emojiBtn.ContentText.raycastTarget);

                ZMInput input = ZMUIFactory.CreateInput(root);
                Assert.IsNotNull(input.textViewport);
                Assert.IsNotNull(input.textComponent);
                Assert.IsNotNull(input.placeholder);
                Assert.IsFalse(input.textComponent.raycastTarget);

                ZMToggle toggle = ZMUIFactory.CreateToggle(root);
                Assert.IsNotNull(toggle.TargetText);
                Assert.IsNotNull(toggle.TargetColorGraphic);
                Assert.Greater(toggle.ActiveObjects.Length, 0);
                Assert.IsFalse(toggle.TargetText.raycastTarget);

                ZMTabGroup tabGroup = ZMUIFactory.CreateTabGroup(root);
                Assert.IsNotNull(tabGroup.Indicator);
                Assert.GreaterOrEqual(tabGroup.Toggles.Count, 3);
                Assert.IsFalse(tabGroup.GetComponent<ZMImage>().raycastTarget);

                ZMProgressBar hpBar = ZMUIFactory.CreateProgressBar(root);
                Assert.IsNotNull(hpBar.BackgroundImage);
                Assert.IsNotNull(hpBar.FillImage);
                Assert.IsNotNull(hpBar.BufferImage);
                Assert.IsNotNull(hpBar.ValueText);
                Assert.IsFalse(hpBar.BackgroundImage.raycastTarget);
                Assert.IsFalse(hpBar.FillImage.raycastTarget);
                Assert.IsFalse(hpBar.ValueText.raycastTarget);

                ZMProgressBar slider = ZMUIFactory.CreateSlider(root);
                Assert.IsTrue(slider.InteractableDrag);
                Assert.IsNotNull(slider.HandleRect);
                Assert.IsTrue(slider.BackgroundImage.raycastTarget);
                Assert.IsFalse(slider.FillImage.raycastTarget);

                ZMDropdown dd = ZMUIFactory.CreateDropdown(root);
                Assert.IsNotNull(dd.BackgroundImage);
                Assert.IsNotNull(dd.CaptionText);
                Assert.IsNotNull(dd.ArrowRect);
                Assert.GreaterOrEqual(dd.Options.Count, 3);
                Assert.IsFalse(dd.CaptionText.raycastTarget);

                ZMEmptyRaycast empty = ZMUIFactory.CreateEmptyRaycast(root);
                Assert.IsTrue(empty.raycastTarget);

                ZMLoopScrollView scroll = ZMUIFactory.CreateLoopScrollView(root);
                Assert.IsNotNull(scroll.ScrollRect);
                Assert.IsNotNull(scroll.ScrollRect.viewport);
                Assert.IsNotNull(scroll.ScrollRect.content);
                Assert.IsNotNull(scroll.ItemTemplate);

                ZMMarquee marquee = ZMUIFactory.CreateMarquee(root);
                Assert.IsNotNull(marquee.Viewport);
                Assert.IsNotNull(marquee.Text);
                Assert.IsFalse(marquee.Text.raycastTarget);

                ZMPolygonImage radar = ZMUIFactory.CreatePolygonImage(root);
                Assert.IsNotNull(radar);
                Assert.IsFalse(radar.raycastTarget);

                ZMEmojiPicker picker = ZMUIFactory.CreateEmojiPicker(root);
                Assert.IsNotNull(picker);

                ZMGuideMask mask = ZMUIFactory.CreateGuideMask(root);
                Assert.IsNotNull(mask);

                ZMRedDot redDot = ZMUIFactory.CreateRedDot(root, "Main/Test");
                Assert.AreEqual("Main/Test", redDot.RedDotPath);
                Assert.IsFalse(redDot.GetComponentInChildren<ZMText>(true).raycastTarget);

                ZMSafeArea safe = ZMUIFactory.CreateSafeArea(root);
                Assert.IsNotNull(safe);

                ZMTooltip tooltip = ZMUIFactory.CreateTooltip(root);
                Assert.IsNotNull(tooltip);

                ZMToast toast = ZMUIFactory.CreateToast(root);
                Assert.IsNotNull(toast);

                ZMNavigationGroup nav = ZMUIFactory.CreateNavigationGroup(root);
                Assert.IsNotNull(nav);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void ZMUIKitAgentCLI_CompileAuditAndRenderPreview_EndToEndClosedLoop()
        {
            string tempAssetDir = "Assets/_TempZMUIKitAITest";
            string prefabAssetPath = $"{tempAssetDir}/HeroInspectPanel.prefab";
            string tempSysDir = Path.Combine(Path.GetTempPath(), "zmuikit_cli_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempSysDir);
            string blueprintPath = Path.Combine(tempSysDir, "hero_blueprint.json");
            string compileReceiptPath = Path.Combine(tempSysDir, "compile_receipt.json");
            string auditReportPath = Path.Combine(tempSysDir, "audit_report.json");
            string renderReceiptPath = Path.Combine(tempSysDir, "render_receipt.json");

            const string blueprintJson = @"{
  ""schemaVersion"": ""1.0"",
  ""name"": ""HeroInspectPanel"",
  ""referenceResolution"": [1280, 720],
  ""includeCanvas"": false,
  ""attachWindowScopes"": true,
  ""root"": {
    ""type"": ""Panel"",
    ""name"": ""HeroInspectPanel"",
    ""color"": ""#0F172AF5"",
    ""cornerRadius"": 20,
    ""outlineWidth"": 2,
    ""outlineColor"": ""#38BDF8B0"",
    ""rect"": { ""preset"": ""Center"", ""sizeDelta"": [1140, 620] },
    ""children"": [
      {
        ""type"": ""ZMText"",
        ""name"": ""Title"",
        ""zmuiBindPrefix"": true,
        ""text"": ""ZMUIKit AI 蓝图编译实机预览 · 星辰剑圣 ✨"",
        ""fontSize"": 30,
        ""fontStyle"": ""Bold"",
        ""color"": ""#F8FAFCFF"",
        ""outlineMode"": ""Outer"",
        ""textOutlineWidth"": 0.16,
        ""textOutlineColor"": ""#020617FF"",
        ""rect"": { ""preset"": ""TopStretch"", ""offsetMin"": [32, -74], ""offsetMax"": [-240, -20] }
      },
      {
        ""type"": ""ZMRedDot"",
        ""name"": ""NoticeDot"",
        ""zmuiBindPrefix"": true,
        ""redDotPath"": ""Hero/Upgrade"",
        ""rect"": { ""preset"": ""TopRight"", ""anchoredPosition"": [-36, -34], ""sizeDelta"": [34, 34] }
      },
      {
        ""type"": ""ZMTabGroup"",
        ""name"": ""Category"",
        ""zmuiBindPrefix"": true,
        ""tabs"": [""综合属性"", ""装备强化"", ""战绩日志""],
        ""selectedIndex"": 0,
        ""rect"": { ""preset"": ""TopLeft"", ""anchoredPosition"": [32, -92], ""sizeDelta"": [490, 50] }
      },
      {
        ""type"": ""ZMPolygonImage"",
        ""name"": ""Radar"",
        ""zmuiBindPrefix"": true,
        ""sides"": 6,
        ""values"": [0.95, 0.78, 0.88, 0.72, 0.92, 0.66],
        ""rect"": { ""preset"": ""TopLeft"", ""anchoredPosition"": [64, -172], ""sizeDelta"": [260, 260] }
      },
      {
        ""type"": ""ZMEmojiButton"",
        ""name"": ""LikeHero"",
        ""zmuiBindPrefix"": true,
        ""emoji"": ""🔥"",
        ""label"": ""战力点赞"",
        ""style"": ""Gold"",
        ""rect"": { ""preset"": ""BottomLeft"", ""anchoredPosition"": [42, 34], ""sizeDelta"": [190, 48] }
      },
      {
        ""type"": ""ZMToggle"",
        ""name"": ""AutoEquip"",
        ""zmuiBindPrefix"": true,
        ""label"": ""自动穿戴最优装备"",
        ""isOn"": true,
        ""rect"": { ""preset"": ""BottomLeft"", ""anchoredPosition"": [252, 34], ""sizeDelta"": [240, 48] }
      },
      {
        ""type"": ""ZMProgressBar"",
        ""name"": ""Hp"",
        ""zmuiBindPrefix"": true,
        ""value"": 820,
        ""maxValue"": 1000,
        ""bufferMode"": ""DamageCatchUp"",
        ""rect"": { ""preset"": ""TopRight"", ""anchoredPosition"": [-36, -104], ""sizeDelta"": [540, 34] }
      },
      {
        ""type"": ""ZMSlider"",
        ""name"": ""EffectVolume"",
        ""zmuiBindPrefix"": true,
        ""value"": 78,
        ""maxValue"": 100,
        ""wholeNumbers"": true,
        ""rect"": { ""preset"": ""TopRight"", ""anchoredPosition"": [-36, -158], ""sizeDelta"": [540, 34] }
      },
      {
        ""type"": ""ZMDropdown"",
        ""name"": ""Quality"",
        ""zmuiBindPrefix"": true,
        ""options"": [""极高画质 (60 FPS)"", ""流畅模式 (120 FPS)"", ""省电模式 (30 FPS)""],
        ""selectedIndex"": 0,
        ""rect"": { ""preset"": ""TopRight"", ""anchoredPosition"": [-36, -214], ""sizeDelta"": [540, 46] }
      },
      {
        ""type"": ""ZMLoopScrollView"",
        ""name"": ""BattleFeed"",
        ""zmuiBindPrefix"": true,
        ""direction"": ""Vertical"",
        ""defaultItemSize"": 58,
        ""spacing"": 8,
        ""rect"": { ""preset"": ""TopRight"", ""anchoredPosition"": [-36, -278], ""sizeDelta"": [540, 220] }
      },
      {
        ""type"": ""ZMButton"",
        ""name"": ""Confirm"",
        ""zmuiBindPrefix"": true,
        ""label"": ""一键突破进阶 🚀"",
        ""color"": ""#2563EBFF"",
        ""rect"": { ""preset"": ""BottomRight"", ""anchoredPosition"": [-36, 32], ""sizeDelta"": [230, 54] }
      }
    ]
  }
}";

            try
            {
                File.WriteAllText(blueprintPath, blueprintJson);

                TMP_FontAsset resolvedFont = ZMUIFactory.ResolveFont();
                TMP_FontAsset tempFontAsset = null;
                bool usingTempFont = resolvedFont == null ||
                    resolvedFont.name.IndexOf("LiberationSans", StringComparison.OrdinalIgnoreCase) >= 0;
                if (usingTempFont)
                {
                    if (!Directory.Exists(tempAssetDir)) Directory.CreateDirectory(tempAssetDir);
                    TMP_FontAsset baseFont = TMP_Settings.defaultFontAsset;
                    tempFontAsset = baseFont != null
                        ? Object.Instantiate(baseFont)
                        : ScriptableObject.CreateInstance<TMP_FontAsset>();
                    tempFontAsset.name = "TestHostProject_SDF";
                    AssetDatabase.CreateAsset(tempFontAsset, $"{tempAssetDir}/TestHostProject_SDF.asset");
                    AssetDatabase.SaveAssets();
                    resolvedFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{tempAssetDir}/TestHostProject_SDF.asset");
                }

                // 1. CompileBlueprint
                ZMUIBlueprintCompileResult compileRes = ZMUIKitAgentCLI.CompileBlueprint(
                    blueprintPath,
                    prefabAssetPath,
                    compileReceiptPath,
                    overrideFont: resolvedFont);

                Assert.IsTrue(compileRes.success, "CompileBlueprint failed: " + string.Join("; ", compileRes.errors));
                Assert.IsTrue(File.Exists(prefabAssetPath), "Compiled .prefab must exist on disk.");
                Assert.IsTrue(File.Exists(compileReceiptPath), "Compile receipt JSON must be written.");
                Assert.GreaterOrEqual(compileRes.nodeCount, 12);
                Assert.GreaterOrEqual(compileRes.boundNodeCount, 10);

                // 2. AuditAsset
                ZMUIAuditReport audit = ZMUIKitAgentCLI.AuditAsset(
                    prefabAssetPath,
                    auditReportPath,
                    recommendedFont: usingTempFont ? resolvedFont : null);
                Assert.IsTrue(audit.success, "AuditAsset must pass with 0 errors. Report:\n" + audit.ToJson(true));
                Assert.AreEqual(0, audit.issueCount, "Blueprint-compiled prefab must have 0 linter/raycast/channel issues:\n" + audit.ToJson(true));
                Assert.AreEqual(0, audit.redundantRaycastCount, "Blueprint-compiled prefab must have 0 redundant raycasts.");
                Assert.Greater(audit.estimatedBatches, 0, "AuditAsset must compute positive estimatedBatches.");
                Assert.IsTrue(File.Exists(auditReportPath), "Audit report JSON must be written.");

                // 3. RenderPreview (only overwrite shared /tmp preview PNG when rendering with a real project font)
                string previewOut = usingTempFont ? Path.Combine(tempSysDir, "host_preview.png") : PreviewOutputPngPath;
                ZMUIRenderPreviewReport render = ZMUIKitAgentCLI.RenderPreview(
                    prefabAssetPath,
                    previewOut,
                    width: 1280,
                    height: 720,
                    receiptJsonPath: renderReceiptPath);

                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                {
                    Assert.IsTrue(render.success, "RenderPreview failed: " + string.Join("; ", render.errors));
                    Assert.IsTrue(render.pngSaved, "RenderPreview must save PNG when GPU is available.");
                    Assert.IsTrue(File.Exists(previewOut), "Rendered preview PNG must exist on disk.");

                    byte[] bytes = File.ReadAllBytes(previewOut);
                    Assert.Greater(bytes.Length, 4096, "Rendered PNG must be non-trivial size.");

                    var tex = new Texture2D(2, 2);
                    try
                    {
                        Assert.IsTrue(tex.LoadImage(bytes), "Rendered file must decode as valid PNG.");
                        Assert.AreEqual(1280, tex.width);
                        Assert.AreEqual(720, tex.height);

                        // Verify image is not a flat single-color blank frame
                        Color32[] pixels = tex.GetPixels32();
                        Color32 first = pixels[0];
                        int diffCount = 0;
                        for (int i = 0; i < pixels.Length; i += 37)
                        {
                            if (Mathf.Abs(pixels[i].r - first.r) > 8 ||
                                Mathf.Abs(pixels[i].g - first.g) > 8 ||
                                Mathf.Abs(pixels[i].b - first.b) > 8)
                            {
                                diffCount++;
                            }
                        }
                        Assert.Greater(diffCount, 200, "Rendered preview PNG must contain visible UI pixels.");
                    }
                    finally
                    {
                        Object.DestroyImmediate(tex);
                    }
                }
            }
            finally
            {
                if (AssetDatabase.IsValidFolder(tempAssetDir))
                {
                    AssetDatabase.DeleteAsset(tempAssetDir);
                    AssetDatabase.Refresh();
                }
                if (Directory.Exists(tempSysDir))
                {
                    Directory.Delete(tempSysDir, recursive: true);
                }
            }
        }

        [Test]
        public void ZMAISkillInstaller_InstallSkillToProject_DeploysAllSkillFilesToBothAgentDirectories()
        {
            string tempProjectRoot = Path.Combine(Path.GetTempPath(), "zmuikit_skill_deploy_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempProjectRoot);

            try
            {
                ZMAISkillInstallResult res = ZMAISkillInstaller.InstallSkillToProject(tempProjectRoot, interactive: false);
                Assert.IsTrue(res.Success, "ZMAISkillInstaller failed: " + res.ErrorMessage);
                Assert.AreEqual(2, res.InstalledTargets.Length);
                Assert.GreaterOrEqual(res.CopiedFileCount, 10, "Should copy >= 5 files into each of the 2 target roots.");

                string[] expectedRelativeFiles =
                {
                    "SKILL.md",
                    "references/components-api.md",
                    "references/zmui-v2-workflow.md",
                    "references/recipes.md",
                    "references/project-rules-snippet.md"
                };

                string[] roots =
                {
                    Path.Combine(tempProjectRoot, ".agents", "skills", "zmuikit"),
                    Path.Combine(tempProjectRoot, ".claude", "skills", "zmuikit")
                };

                for (int r = 0; r < roots.Length; r++)
                {
                    for (int f = 0; f < expectedRelativeFiles.Length; f++)
                    {
                        string full = Path.Combine(roots[r], expectedRelativeFiles[f]);
                        Assert.IsTrue(File.Exists(full), $"Expected deployed skill file missing: {full}");
                    }
                }
                Assert.IsTrue(File.Exists(Path.Combine(tempProjectRoot, "AGENTS.md")), "AGENTS.md should be created/merged.");
                string agentsMd = File.ReadAllText(Path.Combine(tempProjectRoot, "AGENTS.md"));
                Assert.IsTrue(agentsMd.Contains(ZMAISkillInstaller.ManagedBeginMarker));
                Assert.IsTrue(agentsMd.Contains(ZMAISkillInstaller.ManagedEndMarker));
            }
            finally
            {
                if (Directory.Exists(tempProjectRoot))
                {
                    Directory.Delete(tempProjectRoot, recursive: true);
                }
            }
        }

        [Test]
        public void ZMAISkillInstaller_AutoSync_DeploysAllTargets_AndIsFingerprintIdempotent()
        {
            string tempProjectRoot = Path.Combine(Path.GetTempPath(), "zmuikit_autosync_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempProjectRoot);

            try
            {
                ZMAISkillInstallResult first = ZMAISkillInstaller.TryAutoSyncForProject(
                    tempProjectRoot,
                    packageRootOverride: null,
                    ignoreBatchMode: true,
                    ignoreSelfRepoCheck: true);
                Assert.IsTrue(first.Success, first.ErrorMessage);
                Assert.IsFalse(first.SkippedUpToDate, "First auto-sync on clean project must deploy files.");
                Assert.IsNotEmpty(first.SyncFingerprint);

                string agentsSkill = Path.Combine(tempProjectRoot, ".agents", "skills", "zmuikit", "SKILL.md");
                string claudeSkill = Path.Combine(tempProjectRoot, ".claude", "skills", "zmuikit", "SKILL.md");
                string agentsMd = Path.Combine(tempProjectRoot, "AGENTS.md");
                string settingsJson = Path.Combine(tempProjectRoot, "ProjectSettings", "ZMUIKitEditorSettings.json");

                Assert.IsTrue(File.Exists(agentsSkill));
                Assert.IsTrue(File.Exists(claudeSkill));
                Assert.IsTrue(File.Exists(agentsMd));
                Assert.IsTrue(File.Exists(settingsJson));

                ZMAISkillProjectStatus status = ZMAISkillInstaller.GetProjectAiSyncStatus(tempProjectRoot);
                Assert.IsTrue(status.IsFullyDeployed);
                Assert.IsTrue(status.IsUpToDate);
                Assert.IsTrue(status.AutoSyncEnabled);

                // Shift timestamps backwards and re-run auto-sync: must skip with 0 disk writes
                DateTime sentinelTime = DateTime.UtcNow.AddMinutes(-10);
                File.SetLastWriteTimeUtc(agentsSkill, sentinelTime);
                File.SetLastWriteTimeUtc(agentsMd, sentinelTime);
                File.SetLastWriteTimeUtc(settingsJson, sentinelTime);

                ZMAISkillInstallResult second = ZMAISkillInstaller.TryAutoSyncForProject(
                    tempProjectRoot,
                    packageRootOverride: null,
                    ignoreBatchMode: true,
                    ignoreSelfRepoCheck: true);
                Assert.IsTrue(second.Success);
                Assert.IsTrue(second.SkippedUpToDate, "Second auto-sync with identical fingerprint must skip.");
                Assert.AreEqual(sentinelTime, File.GetLastWriteTimeUtc(agentsSkill), "Idempotent sync must not rewrite SKILL.md.");
                Assert.AreEqual(sentinelTime, File.GetLastWriteTimeUtc(agentsMd), "Idempotent sync must not rewrite AGENTS.md.");
                Assert.AreEqual(sentinelTime, File.GetLastWriteTimeUtc(settingsJson), "Idempotent sync must not rewrite settings json.");
            }
            finally
            {
                if (Directory.Exists(tempProjectRoot))
                {
                    Directory.Delete(tempProjectRoot, recursive: true);
                }
            }
        }

        [Test]
        public void ZMAISkillInstaller_PackageUpgrade_UpdatesFilesAndCleansStaleArtifacts()
        {
            string tempProjectRoot = Path.Combine(Path.GetTempPath(), "zmuikit_upgrade_proj_" + Guid.NewGuid().ToString("N"));
            string mockPkgRoot = Path.Combine(Path.GetTempPath(), "zmuikit_upgrade_pkg_" + Guid.NewGuid().ToString("N"));
            string mockSkillDir = Path.Combine(mockPkgRoot, "Skills~", "zmuikit");
            string mockRefDir = Path.Combine(mockSkillDir, "references");
            Directory.CreateDirectory(tempProjectRoot);
            Directory.CreateDirectory(mockRefDir);

            try
            {
                File.WriteAllText(Path.Combine(mockPkgRoot, "package.json"), "{\"name\":\"com.zm.uikit\",\"version\":\"1.1.0\"}");
                File.WriteAllText(Path.Combine(mockSkillDir, "SKILL.md"), "# ZMUIKit v1.1.0");
                File.WriteAllText(Path.Combine(mockRefDir, "project-rules-snippet.md"), "## ZMUIKit Rules v1.1.0");
                File.WriteAllText(Path.Combine(mockRefDir, "obsolete-v1.md"), "stale file to be removed in v1.2.0");

                ZMAISkillInstallResult r1 = ZMAISkillInstaller.TryAutoSyncForProject(
                    tempProjectRoot,
                    packageRootOverride: mockPkgRoot,
                    ignoreBatchMode: true,
                    ignoreSelfRepoCheck: true);
                Assert.IsTrue(r1.Success, r1.ErrorMessage);
                Assert.IsFalse(r1.SkippedUpToDate);
                Assert.IsTrue(File.Exists(Path.Combine(tempProjectRoot, ".agents", "skills", "zmuikit", "references", "obsolete-v1.md")));
                Assert.IsTrue(File.Exists(Path.Combine(tempProjectRoot, ".claude", "skills", "zmuikit", "references", "obsolete-v1.md")));

                // Upgrade mock package to v1.2.0 and remove obsolete-v1.md
                File.WriteAllText(Path.Combine(mockPkgRoot, "package.json"), "{\"name\":\"com.zm.uikit\",\"version\":\"1.2.0\"}");
                File.WriteAllText(Path.Combine(mockSkillDir, "SKILL.md"), "# ZMUIKit v1.2.0 Upgraded");
                File.WriteAllText(Path.Combine(mockRefDir, "project-rules-snippet.md"), "## ZMUIKit Rules v1.2.0");
                File.Delete(Path.Combine(mockRefDir, "obsolete-v1.md"));

                ZMAISkillProjectStatus preUpgradeStatus = ZMAISkillInstaller.GetProjectAiSyncStatus(tempProjectRoot, mockPkgRoot);
                Assert.IsTrue(preUpgradeStatus.IsFullyDeployed);
                Assert.IsFalse(preUpgradeStatus.IsUpToDate, "Status must detect version/fingerprint change before upgrade sync.");

                ZMAISkillInstallResult r2 = ZMAISkillInstaller.TryAutoSyncForProject(
                    tempProjectRoot,
                    packageRootOverride: mockPkgRoot,
                    ignoreBatchMode: true,
                    ignoreSelfRepoCheck: true);
                Assert.IsTrue(r2.Success, r2.ErrorMessage);
                Assert.IsFalse(r2.SkippedUpToDate);
                Assert.AreNotEqual(r1.SyncFingerprint, r2.SyncFingerprint);
                Assert.GreaterOrEqual(r2.DeletedStaleFileCount, 2, "Stale file must be cleaned from both .agents and .claude.");

                Assert.IsFalse(File.Exists(Path.Combine(tempProjectRoot, ".agents", "skills", "zmuikit", "references", "obsolete-v1.md")));
                Assert.IsFalse(File.Exists(Path.Combine(tempProjectRoot, ".claude", "skills", "zmuikit", "references", "obsolete-v1.md")));
                StringAssert.Contains("v1.2.0 Upgraded", File.ReadAllText(Path.Combine(tempProjectRoot, ".agents", "skills", "zmuikit", "SKILL.md")));
                StringAssert.Contains("ZMUIKit Rules v1.2.0", File.ReadAllText(Path.Combine(tempProjectRoot, "AGENTS.md")));
            }
            finally
            {
                if (Directory.Exists(tempProjectRoot)) Directory.Delete(tempProjectRoot, recursive: true);
                if (Directory.Exists(mockPkgRoot)) Directory.Delete(mockPkgRoot, recursive: true);
            }
        }

        [Test]
        public void ZMAISkillInstaller_AutoSyncDisabled_SkipsAutoSync_ButManualSyncStillWorks()
        {
            string tempProjectRoot = Path.Combine(Path.GetTempPath(), "zmuikit_disabled_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempProjectRoot);

            try
            {
                ZMAISkillInstaller.SetAutoSyncEnabled(false, tempProjectRoot);
                Assert.IsFalse(ZMAISkillInstaller.GetAutoSyncEnabled(tempProjectRoot));

                ZMAISkillInstallResult autoRes = ZMAISkillInstaller.TryAutoSyncForProject(
                    tempProjectRoot,
                    packageRootOverride: null,
                    ignoreBatchMode: true,
                    ignoreSelfRepoCheck: true);
                Assert.IsTrue(autoRes.Success);
                Assert.IsTrue(autoRes.SkippedUpToDate);
                Assert.IsFalse(File.Exists(Path.Combine(tempProjectRoot, "AGENTS.md")));
                Assert.IsFalse(Directory.Exists(Path.Combine(tempProjectRoot, ".agents")));

                ZMAISkillInstallResult manualRes = ZMAISkillInstaller.InstallSkillToProject(tempProjectRoot, interactive: false);
                Assert.IsTrue(manualRes.Success, manualRes.ErrorMessage);
                Assert.IsTrue(File.Exists(Path.Combine(tempProjectRoot, "AGENTS.md")));
                Assert.IsTrue(File.Exists(Path.Combine(tempProjectRoot, ".agents", "skills", "zmuikit", "SKILL.md")));
                Assert.IsTrue(File.Exists(Path.Combine(tempProjectRoot, ".claude", "skills", "zmuikit", "SKILL.md")));
            }
            finally
            {
                if (Directory.Exists(tempProjectRoot)) Directory.Delete(tempProjectRoot, recursive: true);
            }
        }

        [Test]
        public void ZMAISkillInstaller_ThreePackageCoexistence_AndLosslessUninstall_PreservesAllOtherRules()
        {
            string tempProjectRoot = Path.Combine(Path.GetTempPath(), "zmuikit_coexist_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempProjectRoot);

            try
            {
                string agentsMdPath = Path.Combine(tempProjectRoot, "AGENTS.md");
                string hostAndSiblings =
                    "# Host Custom Project Rules\n\n" +
                    "- Always follow Studio XYZ naming conventions.\n\n" +
                    "<!-- ZMDEBUGKIT-AI-RULES:BEGIN -->\n" +
                    "## ZMDebugKit Unity Logging & Diagnostics Rules\n- Use ZM.DebugerKit.Log.\n" +
                    "<!-- ZMDEBUGKIT-AI-RULES:END -->\n\n" +
                    "<!-- ZMUI-AI-RULES:BEGIN -->\n" +
                    "## ZMUI v2.0 Unity UI Rules\n- Call BindGeneratedComponents() in OnAwake.\n" +
                    "<!-- ZMUI-AI-RULES:END -->\n";
                File.WriteAllText(agentsMdPath, hostAndSiblings);

                string siblingSkill = Path.Combine(tempProjectRoot, ".agents", "skills", "zmdebugkit", "SKILL.md");
                Directory.CreateDirectory(Path.GetDirectoryName(siblingSkill));
                File.WriteAllText(siblingSkill, "# Sibling ZMDebugKit Skill");

                // 1. Deploy ZMUIKit alongside host rules + ZMDEBUGKIT + ZMUI
                ZMAISkillInstallResult installRes = ZMAISkillInstaller.InstallSkillToProject(tempProjectRoot, interactive: false);
                Assert.IsTrue(installRes.Success, installRes.ErrorMessage);

                string merged = File.ReadAllText(agentsMdPath);
                StringAssert.Contains("# Host Custom Project Rules", merged);
                StringAssert.Contains("Studio XYZ naming conventions", merged);
                StringAssert.Contains("<!-- ZMDEBUGKIT-AI-RULES:BEGIN -->", merged);
                StringAssert.Contains("<!-- ZMUI-AI-RULES:BEGIN -->", merged);
                StringAssert.Contains(ZMAISkillInstaller.ManagedBeginMarker, merged);
                StringAssert.Contains(ZMAISkillInstaller.ManagedEndMarker, merged);

                // 2. Lossless uninstall removes only ZMUIKit files and block
                ZMAISkillUninstallResult uninstallRes = ZMAISkillInstaller.UninstallFromProject(tempProjectRoot, interactive: false);
                Assert.IsTrue(uninstallRes.Success, uninstallRes.ErrorMessage);
                Assert.IsTrue(uninstallRes.AgentsMarkdownUpdated);
                Assert.IsFalse(uninstallRes.AgentsMarkdownDeleted);
                Assert.IsFalse(Directory.Exists(Path.Combine(tempProjectRoot, ".agents", "skills", "zmuikit")));
                Assert.IsFalse(Directory.Exists(Path.Combine(tempProjectRoot, ".claude", "skills", "zmuikit")));
                Assert.IsTrue(File.Exists(siblingSkill), "Sibling package skill must never be deleted.");

                string afterUninstall = File.ReadAllText(agentsMdPath);
                StringAssert.Contains("# Host Custom Project Rules", afterUninstall);
                StringAssert.Contains("Studio XYZ naming conventions", afterUninstall);
                StringAssert.Contains("<!-- ZMDEBUGKIT-AI-RULES:BEGIN -->", afterUninstall);
                StringAssert.Contains("<!-- ZMUI-AI-RULES:BEGIN -->", afterUninstall);
                Assert.IsFalse(afterUninstall.Contains(ZMAISkillInstaller.ManagedBeginMarker));
                Assert.IsFalse(afterUninstall.Contains(ZMAISkillInstaller.ManagedEndMarker));

                // 3. Uninstall on a clean ZMUIKit-only project deletes AGENTS.md and prunes empty .agents/.claude dirs
                string soloRoot = Path.Combine(tempProjectRoot, "solo");
                Directory.CreateDirectory(soloRoot);
                Assert.IsTrue(ZMAISkillInstaller.InstallSkillToProject(soloRoot, interactive: false).Success);
                ZMAISkillUninstallResult soloUninstall = ZMAISkillInstaller.UninstallFromProject(soloRoot, interactive: false);
                Assert.IsTrue(soloUninstall.Success);
                Assert.IsTrue(soloUninstall.AgentsMarkdownDeleted);
                Assert.IsFalse(File.Exists(Path.Combine(soloRoot, "AGENTS.md")));
                Assert.IsFalse(Directory.Exists(Path.Combine(soloRoot, ".agents")));
                Assert.IsFalse(Directory.Exists(Path.Combine(soloRoot, ".claude")));
            }
            finally
            {
                if (Directory.Exists(tempProjectRoot)) Directory.Delete(tempProjectRoot, recursive: true);
            }
        }

        [Test]
        public void Documentation_AllMarkdownLinksAndCaseSensitivePaths_AreValid()
        {
            string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var docsToCheck = new List<string>
            {
                "Packages/com.zm.uikit/README.md",
                "Packages/com.zm.uikit/Documentation~/ZMUIKit-Manual.md",
                "Packages/com.zm.uikit/Documentation~/API-Reference.md",
                "Packages/com.zm.uikit/Documentation~/Best-Practices.md",
                "Packages/com.zm.uikit/Documentation~/AI-Integration-Spec.md",
                "Packages/com.zm.uikit/Documentation~/llms.txt",
                "Packages/com.zm.uikit/Skills~/zmuikit/SKILL.md"
            };
            // Root README.md & llms.txt only exist inside the ZMUIKit monorepo, not when com.zm.uikit is embedded in a host project
            if (File.Exists(Path.Combine(repoRoot, "llms.txt")))
            {
                docsToCheck.Insert(0, "llms.txt");
                docsToCheck.Insert(0, "README.md");
            }

            // Verify SKILL.md progressive-disclosure line budget (<= 150 lines)
            string skillMdFull = Path.Combine(repoRoot, "Packages/com.zm.uikit/Skills~/zmuikit/SKILL.md");
            Assert.IsTrue(File.Exists(skillMdFull), "SKILL.md must exist.");
            int skillLineCount = File.ReadAllLines(skillMdFull).Length;
            Assert.LessOrEqual(skillLineCount, 150, $"SKILL.md must stay <= 150 lines, got {skillLineCount}.");

            var linkRegex = new Regex(@"\[[^\]]+\]\(([^)]+)\)", RegexOptions.Compiled);
            var brokenLinks = new List<string>();

            for (int d = 0; d < docsToCheck.Count; d++)
            {
                string docFull = Path.Combine(repoRoot, docsToCheck[d]);
                Assert.IsTrue(File.Exists(docFull), $"Required documentation file missing: {docsToCheck[d]}");

                string docDir = Path.GetDirectoryName(docFull);
                string content = File.ReadAllText(docFull);
                MatchCollection matches = linkRegex.Matches(content);

                for (int m = 0; m < matches.Count; m++)
                {
                    string target = matches[m].Groups[1].Value.Trim();
                    if (string.IsNullOrEmpty(target)) continue;
                    if (target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                        target.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                        target.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
                        target.StartsWith("#", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    int hashIdx = target.IndexOf('#');
                    if (hashIdx >= 0) target = target.Substring(0, hashIdx);
                    if (string.IsNullOrEmpty(target)) continue;

                    string resolved = Path.GetFullPath(Path.Combine(docDir, target));
                    if (!ExistsCaseSensitive(resolved))
                    {
                        brokenLinks.Add($"{docsToCheck[d]} -> '{target}' (resolved: '{resolved}')");
                    }
                }
            }

            Assert.AreEqual(0, brokenLinks.Count,
                "Broken or case-mismatched documentation links found:\n" + string.Join("\n", brokenLinks));
        }

        private static bool ExistsCaseSensitive(string fullPath)
        {
            if (!File.Exists(fullPath) && !Directory.Exists(fullPath)) return false;

            string current = Path.GetFullPath(fullPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string root = Path.GetPathRoot(current);

            while (!string.Equals(current, root, StringComparison.Ordinal))
            {
                string parent = Path.GetDirectoryName(current);
                string leaf = Path.GetFileName(current);
                if (string.IsNullOrEmpty(parent) || string.IsNullOrEmpty(leaf)) break;

                bool foundExact = false;
                foreach (string entry in Directory.EnumerateFileSystemEntries(parent))
                {
                    if (string.Equals(Path.GetFileName(entry), leaf, StringComparison.Ordinal))
                    {
                        foundExact = true;
                        break;
                    }
                }

                if (!foundExact) return false;
                current = parent;
            }

            return true;
        }
    }
}
