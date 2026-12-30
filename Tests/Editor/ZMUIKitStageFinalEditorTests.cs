using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.Diagnostics;
using ZM.UIKit.Editor;
using ZM.UIKit.Editor.AI;
using ZM.UIKit.Editor.FontTools;
using ZM.UIKit.SPI;
using ZM.UIKit.Synergy;
using Object = UnityEngine.Object;

namespace ZM.UIKit.Tests.Editor
{
    public sealed class ZMUIKitStageFinalEditorTests
    {
        // =========================================================================
        // 1. SFNT Binary Header Validator Tests (COLRv0 / CBDT / sbix vs COLRv1 / OT-SVG)
        // =========================================================================

        [Test]
        public void EmojiFontValidator_AcceptsColrV0_Cbdt_Sbix_AndMonochrome()
        {
            byte[] colrV0 = BuildSyntheticSfnt(
                ("CPAL", new byte[] { 0x00, 0x00, 0x00, 0x01 }),
                ("COLR", new byte[] { 0x00, 0x00, 0x00, 0x00 })); // uint16 version = 0
            ZMEmojiFontValidationResult resColr0 = ZMEmojiFontValidator.ValidateSfntBytes(colrV0, "Fluent_COLRv0.ttf");
            Assert.IsTrue(resColr0.IsValid, resColr0.DiagnosticMessage);
            Assert.AreEqual(ZMEmojiFontTableKind.SupportedColrV0, resColr0.DetectedKind);
            Assert.AreEqual(0, resColr0.ColrVersion);

            byte[] cbdt = BuildSyntheticSfnt(
                ("CBLC", new byte[] { 0x00, 0x03, 0x00, 0x00 }),
                ("CBDT", new byte[] { 0x00, 0x03, 0x00, 0x00 }));
            ZMEmojiFontValidationResult resCbdt = ZMEmojiFontValidator.ValidateSfntBytes(cbdt, "NotoColorEmoji-CBDT.ttf");
            Assert.IsTrue(resCbdt.IsValid, resCbdt.DiagnosticMessage);
            Assert.AreEqual(ZMEmojiFontTableKind.SupportedCbdtCblc, resCbdt.DetectedKind);

            byte[] sbix = BuildSyntheticSfnt(("sbix", new byte[] { 0x00, 0x01, 0x00, 0x00 }));
            ZMEmojiFontValidationResult resSbix = ZMEmojiFontValidator.ValidateSfntBytes(sbix, "Color_sbix.ttf");
            Assert.IsTrue(resSbix.IsValid, resSbix.DiagnosticMessage);
            Assert.AreEqual(ZMEmojiFontTableKind.SupportedSbix, resSbix.DetectedKind);

            byte[] mono = BuildSyntheticSfnt(
                ("head", new byte[8]),
                ("cmap", new byte[8]));
            ZMEmojiFontValidationResult resMono = ZMEmojiFontValidator.ValidateSfntBytes(mono, "Regular.ttf");
            Assert.IsTrue(resMono.IsValid, resMono.DiagnosticMessage);
            Assert.AreEqual(ZMEmojiFontTableKind.MonochromeStandard, resMono.DetectedKind);
        }

        [Test]
        public void EmojiFontValidator_BlocksUnsupportedColrV1_AndOtSvgTables()
        {
            byte[] colrV1 = BuildSyntheticSfnt(
                ("CPAL", new byte[] { 0x00, 0x00, 0x00, 0x01 }),
                ("COLR", new byte[] { 0x00, 0x01, 0x00, 0x00 })); // uint16 version = 1 (COLRv1)
            ZMEmojiFontValidationResult resV1 = ZMEmojiFontValidator.ValidateSfntBytes(colrV1, "NotoColorEmoji-COLRv1.ttf");
            Assert.IsFalse(resV1.IsValid, "COLRv1 must be blocked for Unity FreeType.");
            Assert.AreEqual(ZMEmojiFontTableKind.UnsupportedColrV1, resV1.DetectedKind);
            Assert.AreEqual(1, resV1.ColrVersion);

            byte[] otSvg = BuildSyntheticSfnt(
                ("head", new byte[8]),
                ("SVG ", new byte[] { 0x00, 0x00, 0x00, 0x00 }));
            ZMEmojiFontValidationResult resSvg = ZMEmojiFontValidator.ValidateSfntBytes(otSvg, "Twemoji-SVG.otf");
            Assert.IsFalse(resSvg.IsValid, "OT-SVG ('SVG ') table must be blocked for Unity FreeType.");
            Assert.AreEqual(ZMEmojiFontTableKind.UnsupportedOtSvg, resSvg.DetectedKind);
            Assert.IsTrue(resSvg.HasSvg);

            // Invalid/truncated buffer
            ZMEmojiFontValidationResult resInvalid = ZMEmojiFontValidator.ValidateSfntBytes(new byte[] { 1, 2, 3 }, "Bad.ttf");
            Assert.IsFalse(resInvalid.IsValid);
            Assert.AreEqual(ZMEmojiFontTableKind.InvalidSfnt, resInvalid.DetectedKind);
        }

        // =========================================================================
        // 2. Gradient 1x32 LUT Baker & Style Preset Global Apply Tests
        // =========================================================================

        [Test]
        public void TextGradientBaker_Produces1x32TextureMatchingTopAndBottomStops()
        {
            Gradient g = ZMTextGradientBakerWindow.CreatePresetGradient(ZMGradientPresetKind.ImperialGold3Stop);
            Texture2D tex = ZMTextGradientBakerWindow.BakeGradientToTexture2D(g, width: 1, height: 32, vertical: true);
            try
            {
                Assert.AreEqual(1, tex.width);
                Assert.AreEqual(32, tex.height);
                Assert.AreEqual(TextureWrapMode.Clamp, tex.wrapMode);

                Color topExpected = g.Evaluate(0f);
                Color bottomExpected = g.Evaluate(1f);
                Color topPixel = tex.GetPixel(0, 31);
                Color bottomPixel = tex.GetPixel(0, 0);

                Assert.AreEqual(topExpected.r, topPixel.r, 0.02f);
                Assert.AreEqual(topExpected.g, topPixel.g, 0.02f);
                Assert.AreEqual(topExpected.b, topPixel.b, 0.02f);

                Assert.AreEqual(bottomExpected.r, bottomPixel.r, 0.02f);
                Assert.AreEqual(bottomExpected.g, bottomPixel.g, 0.02f);
                Assert.AreEqual(bottomExpected.b, bottomPixel.b, 0.02f);
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        [Test]
        public void StylePresetEditor_AppliesStyleChangesToMatchingSceneZMText()
        {
            var preset = ScriptableObject.CreateInstance<ZMTextStylePreset>();
            preset.FontSize = 42f;
            preset.FaceColor = new Color(1f, 0.8f, 0.2f, 1f);
            preset.CharacterSpacing = 2.5f;

            var canvasGo = new GameObject("StylePresetTestCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var txtGo = new GameObject("StyledText", typeof(RectTransform), typeof(ZMText));
                txtGo.transform.SetParent(canvasGo.transform, false);
                ZMText zmText = txtGo.GetComponent<ZMText>();
                zmText.ApplyStylePreset(preset);

                // Modify preset (including outline preset) and propagate globally to open scenes
                Assert.AreEqual(ZMTextOutlineMode.Outer, preset.OutlineMode,
                    "Default ZMTextStylePreset.OutlineMode must be Outer (1-Pass).");
                preset.FontSize = 54f;
                preset.FaceColor = Color.cyan;
                preset.UseOutline = true;
                preset.OutlineMode = ZMTextOutlineMode.OuterTwoPass;
                preset.OutlineColor = Color.red;
                preset.OutlineWidth = 0.22f;
                ZMTextStylePresetEditor.ApplyPresetToOpenScenesAndPrefabs(
                    preset,
                    includePrefabs: false,
                    out int sceneCount,
                    out _,
                    out _);

                Assert.GreaterOrEqual(sceneCount, 1);
                Assert.AreEqual(54f, zmText.fontSize, 0.01f);
                Assert.AreEqual(Color.cyan, zmText.color);
                Assert.IsTrue(zmText.UseOutline);
                Assert.AreEqual(ZMTextOutlineMode.OuterTwoPass, zmText.OutlineMode);
                Assert.AreEqual(Color.red, zmText.OutlineColor);
                Assert.AreEqual(0.22f, zmText.OutlineWidth, 0.001f);

                // Verify Scheme A summary pill labels across all 4 outline modes
                Assert.AreEqual("外描边(单Pass) · 0.22", ZMTextStylePresetEditor.FormatOutlinePill(ZMTextOutlineMode.Outer, 0.22f));
                Assert.AreEqual("连笔外描边(双Pass) · 0.22", ZMTextStylePresetEditor.FormatOutlinePill(ZMTextOutlineMode.OuterTwoPass, 0.22f));
                Assert.AreEqual("居中描边 · 0.22", ZMTextStylePresetEditor.FormatOutlinePill(ZMTextOutlineMode.Center, 0.22f));
                Assert.AreEqual("内描边 · 0.22", ZMTextStylePresetEditor.FormatOutlinePill(ZMTextOutlineMode.Inner, 0.22f));
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(preset);
            }
        }

        // =========================================================================
        // 3. Overdraw Heatmap Shader & Pre-Build JSON Audit Report Tests
        // =========================================================================

        [Test]
        public void OverdrawHeatmap_ShaderExists_AndTogglesCleanlyWithoutLeak()
        {
            Shader overdrawShader = Shader.Find(ZMUIProfilerWindow.OverdrawShaderName);
            Assert.IsNotNull(overdrawShader, "ZMUI_Overdraw.shader ('ZM/UI/Debug/Overdraw') must compile and be discoverable.");

            var canvasGo = new GameObject("OverdrawCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var imgGo = new GameObject("SampleImg", typeof(RectTransform), typeof(ZMImage));
                imgGo.transform.SetParent(canvasGo.transform, false);

                bool enabled = ZMUIProfilerWindow.SetOverdrawHeatmapPreview(true);
                Assert.IsTrue(enabled, "Overdraw heatmap preview must activate cleanly.");
                Assert.IsTrue(ZMUIProfilerWindow.IsOverdrawPreviewEnabled);

                bool disabled = ZMUIProfilerWindow.SetOverdrawHeatmapPreview(false);
                Assert.IsFalse(disabled, "Overdraw heatmap preview must deactivate cleanly.");
                Assert.IsFalse(ZMUIProfilerWindow.IsOverdrawPreviewEnabled);

                ZMUIProfilerWindow.ClassifyOverdrawTierColor(2, out string safeLabel);
                ZMUIProfilerWindow.ClassifyOverdrawTierColor(4, out string warnLabel);
                ZMUIProfilerWindow.ClassifyOverdrawTierColor(6, out string critLabel);
                Assert.AreEqual("安全", safeLabel);
                Assert.AreEqual("警告", warnLabel);
                Assert.AreEqual("高危", critLabel);
            }
            finally
            {
                ZMUIProfilerWindow.SetOverdrawHeatmapPreview(false);
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void BuildPreprocessor_WritesStructuredJsonAuditReport()
        {
            string tempJsonPath = Path.Combine(Path.GetTempPath(), $"zmuikit_audit_test_{Guid.NewGuid():N}.json");
            var canvasGo = new GameObject("AuditCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                // Add a redundant RaycastTarget graphic & a localized ZMText in current scene
                var imgGo = new GameObject("RedundantBanner", typeof(RectTransform), typeof(Image));
                imgGo.transform.SetParent(canvasGo.transform, false);
                imgGo.GetComponent<Image>().raycastTarget = true;

                var txtGo = new GameObject("LocalizedTitle", typeof(RectTransform), typeof(ZMText));
                txtGo.transform.SetParent(canvasGo.transform, false);
                ZMText t = txtGo.GetComponent<ZMText>();
                t.SetLocalizationKey("audit.missing.key");

                ZMBuildAuditReport report = ZMTmpBuildPreprocessor.RunBuildAudit(
                    clearDynamicFonts: false,
                    writeJsonReport: true,
                    customOutputPath: tempJsonPath);

                Assert.IsTrue(File.Exists(tempJsonPath), "Audit JSON report file must be written to disk.");
                string json = File.ReadAllText(tempJsonPath);
                Assert.IsTrue(json.Contains("emojiLiteFlagCompliancePassed"));
                Assert.IsTrue(json.Contains("redundantRaycastTargetCount"));
                Assert.IsTrue(report.emojiLiteFlagCompliancePassed, "Built-in ZMEmoji_Lite must pass region flag compliance.");
                Assert.GreaterOrEqual(report.totalZMTextCount, 1);
                Assert.GreaterOrEqual(report.totalLocalizationKeyCount, 1);
                Assert.GreaterOrEqual(report.redundantRaycastTargetCount, 1);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                if (File.Exists(tempJsonPath))
                {
                    File.Delete(tempJsonPath);
                }
            }
        }

        // =========================================================================
        // 4. Native 4-Direction Raycast Padding & Global Hitbox Overlay EditMode Tests
        // =========================================================================

        [Test]
        public void NativeRaycastPadding_ZeroRedundantCustomFields_AndSettingsAssetDefaultFalse()
        {
            BindingFlags allMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            Type[] refactoredTypes = { typeof(ZMButton), typeof(ZMImage), typeof(ZMRawImage), typeof(ZMEmptyRaycast) };
            for (int i = 0; i < refactoredTypes.Length; i++)
            {
                Type t = refactoredTypes[i];
                Assert.IsNull(t.GetField("m_RaycastExtraPadding", allMembers), $"{t.Name} must not contain m_RaycastExtraPadding.");
                Assert.IsNull(t.GetProperty("RaycastExtraPadding", allMembers), $"{t.Name} must not contain RaycastExtraPadding.");
                Assert.IsNull(t.GetField("m_ExtraRaycastPadding", allMembers), $"{t.Name} must not contain m_ExtraRaycastPadding.");
                Assert.IsNull(t.GetProperty("ExtraRaycastPadding", allMembers), $"{t.Name} must not contain ExtraRaycastPadding.");
            }

            // Default persisted asset must exist in Resources/ZMUIKit/ZMUIKitSettings.asset and default to false / Disabled
            ZMUIKitSettings asset = Resources.Load<ZMUIKitSettings>(ZMUIKitSettings.ResourcePath);
            Assert.IsNotNull(asset, "ZMUIKitSettings.asset must be loadable via Resources.Load(ZMUIKit/ZMUIKitSettings).");
            Assert.IsFalse(asset.ShowRaycastHitboxesPersisted, "Default persisted ShowRaycastHitboxes must be false.");
            Assert.AreEqual(ZMRtlArabicGlobalPolicy.Disabled, asset.RtlArabicSupportPersisted,
                "Default persisted RtlArabicSupport must be Disabled.");
            ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
            Assert.AreEqual(ZMRtlArabicGlobalPolicy.Disabled, ZMUIKitSettings.RtlArabicSupport,
                "Default runtime RtlArabicSupport must be Disabled.");

            // ZMEmptyRaycast must still classify as ValidInteractive without implementing ICanvasRaycastFilter
            var canvasGo = new GameObject("EmptyClassifyCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var emptyGo = new GameObject("EmptyHit", typeof(RectTransform), typeof(ZMEmptyRaycast));
                emptyGo.transform.SetParent(canvasGo.transform, false);
                ZMEmptyRaycast empty = emptyGo.GetComponent<ZMEmptyRaycast>();
                empty.raycastTarget = true;
                Assert.AreEqual(ZMRaycastStatus.ValidInteractive, ZMUIRaycastAnalyzer.ClassifyGraphic(empty));
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }

            // Runtime scripts must have ZERO UnityEditor references
            string runtimeDir = Path.GetFullPath("Packages/com.zm.uikit/Runtime");
            string[] csFiles = Directory.GetFiles(runtimeDir, "*.cs", SearchOption.AllDirectories);
            for (int i = 0; i < csFiles.Length; i++)
            {
                string src = File.ReadAllText(csFiles[i]);
                Assert.IsFalse(src.Contains("using UnityEditor"), $"Runtime file must not reference UnityEditor: {csFiles[i]}");
            }
        }

        [Test]
        public void RaycastHitboxOverlay_EditModeToggle_BuildsAsymmetricVerticesAndDestroysCleanly()
        {
            ZMUIKitSettings.ShowRaycastHitboxes = false;
            ZMRaycastHitboxOverlay.DestroyAllOverlays();
            ZMUITickManager.ResetStatics();

            var canvasGo = new GameObject("EditModeHitboxCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var btnGo = new GameObject("EditBtn", typeof(RectTransform));
                btnGo.transform.SetParent(canvasGo.transform, false);
                RectTransform rt = btnGo.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(32f, 32f);

                ZMImage img = btnGo.AddComponent<ZMImage>();
                img.raycastTarget = true;
                img.raycastPadding = new Vector4(-10f, -20f, -40f, -5f);

                ZMButton btn = btnGo.AddComponent<ZMButton>();
                btn.targetGraphic = img;

                // Enable -> auto-creates overlay on Canvas with non-empty asymmetric vertices
                ZMUIKitSettings.ShowRaycastHitboxes = true;

                ZMRaycastHitboxOverlay overlay = canvasGo.GetComponentInChildren<ZMRaycastHitboxOverlay>();
                Assert.IsNotNull(overlay, "EditMode toggle ON must mount ZMRaycastHitboxOverlay on Canvas.");
                Assert.IsFalse(overlay.raycastTarget);
                Assert.IsTrue((overlay.gameObject.hideFlags & (HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild))
                    == (HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild));

                MethodInfo populateMethod = typeof(ZMRaycastHitboxOverlay).GetMethod(
                    "OnPopulateMesh",
                    BindingFlags.Instance | BindingFlags.NonPublic,
                    null,
                    new[] { typeof(VertexHelper) },
                    null);
                Assert.IsNotNull(populateMethod);

                var vh = new VertexHelper();
                try
                {
                    populateMethod.Invoke(overlay, new object[] { vh });
                    Assert.Greater(vh.currentVertCount, 0, "EditMode overlay must build non-empty vertices.");
                }
                finally
                {
                    vh.Dispose();
                }

                // Disable -> immediately destroyed, 0 overlays, 0 ticks
                ZMUIKitSettings.ShowRaycastHitboxes = false;
                Assert.AreEqual(0, ZMRaycastHitboxOverlay.ActiveOverlayCount);
                Assert.AreEqual(0, Object.FindObjectsOfType<ZMRaycastHitboxOverlay>().Length);
                Assert.AreEqual(0, ZMUITickManager.ActiveCount);
            }
            finally
            {
                ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: true);
                ZMRaycastHitboxOverlay.DestroyAllOverlays();
                Object.DestroyImmediate(canvasGo);
                ZMUITickManager.ResetStatics();
            }
        }

        // =========================================================================
        // 5. ZMButton 1.05 Press-Scale, Default 20px Hit Padding & Top Pivot Tests
        // =========================================================================

        [Test]
        public void ZMButton_DefaultSerializedPressedScale_DefaultHitPadding20_AndDemoSceneIntegrity()
        {
            var canvasGo = new GameObject("ButtonDefaultsCanvas", typeof(RectTransform), typeof(Canvas));
            var go = new GameObject("NewZMButton", typeof(RectTransform), typeof(ZMImage), typeof(ZMButton));
            var toggleGo = new GameObject("NewZMToggle", typeof(RectTransform), typeof(ZMImage), typeof(ZMToggle));
            var dropdownGo = new GameObject("NewZMDropdown", typeof(RectTransform), typeof(ZMImage), typeof(ZMDropdown));
            try
            {
                ZMButton btn = go.GetComponent<ZMButton>();
                ZMImage btnImg = go.GetComponent<ZMImage>();
                Assert.AreEqual(ZMButton.DefaultPressedScale, btn.PressedScale, 0.0001f, "Default ZMButton.PressedScale must be 1.05f.");
                Assert.AreEqual(new Vector4(-20f, -20f, -20f, -20f), btnImg.raycastPadding,
                    "Mounting ZMButton on a fresh ZMImage must default native raycastPadding to (-20,-20,-20,-20).");

                var so = new SerializedObject(btn);
                SerializedProperty scaleProp = so.FindProperty("m_PressedScale");
                Assert.IsNotNull(scaleProp);
                Assert.AreEqual(1.05f, scaleProp.floatValue, 0.0001f, "Serialized m_PressedScale default must be 1.05f.");

                // Factory-created ZMButton & ZMEmojiButton defaults
                ZMButton factoryBtn = ZMUIFactory.CreateButton(canvasGo.transform, "FactoryBtn");
                Assert.AreEqual(1.05f, factoryBtn.PressedScale, 0.0001f);
                Assert.AreEqual(new Vector4(-20f, -20f, -20f, -20f), factoryBtn.targetGraphic.raycastPadding);
                Assert.AreEqual(new Vector2(0.5f, 0.5f), factoryBtn.GetComponent<RectTransform>().pivot);

                ZMEmojiButton factoryEmojiBtn = ZMUIFactory.CreateEmojiButton(canvasGo.transform);
                Assert.AreEqual(1.05f, factoryEmojiBtn.PressedScale, 0.0001f);
                Assert.AreEqual(new Vector4(-20f, -20f, -20f, -20f), factoryEmojiBtn.IconHitPadding);
                Assert.AreEqual(new Vector4(-20f, -20f, -20f, -20f), factoryEmojiBtn.BackgroundImage.raycastPadding);
                Assert.AreEqual(new Vector2(0.5f, 0.5f), factoryEmojiBtn.GetComponent<RectTransform>().pivot);

                // ZMToggle & ZMDropdown press scale defaults aligned to 1.05f
                Assert.AreEqual(1.05f, toggleGo.GetComponent<ZMToggle>().PressedScale, 0.0001f);
                var ddSo = new SerializedObject(dropdownGo.GetComponent<ZMDropdown>());
                Assert.AreEqual(1.05f, ddSo.FindProperty("m_PressedScale").floatValue, 0.0001f);

                // Verify serialized Demo scene assets: 1.05 scale, -20 hit padding, and all buttons centered pivot (0.5, 0.5)
                string demoSceneFullPath = Path.GetFullPath("Assets/ZMUIKitDemo/ZMUIKitDemo.unity");
                if (File.Exists(demoSceneFullPath))
                {
                    string yaml = File.ReadAllText(demoSceneFullPath);
                    Assert.IsFalse(yaml.Contains("m_PressedScale: 0.94"),
                        "ZMUIKitDemo.unity must not retain legacy m_PressedScale: 0.94.");
                    Assert.IsFalse(yaml.Contains("m_PressedScale: 1.1\n") || yaml.Contains("m_PressedScale: 1.1\r"),
                        "ZMUIKitDemo.unity must not retain legacy m_PressedScale: 1.1.");
                    Assert.IsTrue(yaml.Contains("m_PressedScale: 1.05"),
                        "ZMUIKitDemo.unity must serialize interactive buttons with m_PressedScale: 1.05.");

                    UnityEngine.SceneManagement.Scene demoScene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                        "Assets/ZMUIKitDemo/ZMUIKitDemo.unity",
                        UnityEditor.SceneManagement.OpenSceneMode.Additive);
                    try
                    {
                        GameObject[] roots = demoScene.GetRootGameObjects();
                        int buttonCount = 0;
                        int headerButtonsChecked = 0;
                        string[] expectedHeaderButtons =
                        {
                            "ToggleHitboxOverlayButton",
                            "TabCoreButton",
                            "TabAdvancedButton",
                            "TabExtensionsButton",
                            "ExitDemoButton"
                        };

                        for (int r = 0; r < roots.Length; r++)
                        {
                            ZMButton[] sceneBtns = roots[r].GetComponentsInChildren<ZMButton>(includeInactive: true);
                            for (int b = 0; b < sceneBtns.Length; b++)
                            {
                                ZMButton sb = sceneBtns[b];
                                buttonCount++;
                                RectTransform srt = sb.GetComponent<RectTransform>();
                                Assert.AreEqual(new Vector2(0.5f, 0.5f), srt.pivot,
                                    $"Demo ZMButton '{sb.name}' must have centered pivot (0.5, 0.5) for symmetric press scaling.");
                                Assert.AreEqual(1.05f, sb.PressedScale, 0.0001f,
                                    $"Demo ZMButton '{sb.name}' must serialize PressedScale = 1.05f.");

                                Graphic g = sb.targetGraphic != null ? sb.targetGraphic : sb.GetComponent<Graphic>();
                                Assert.IsNotNull(g, $"Demo ZMButton '{sb.name}' must have a targetGraphic.");
                                Assert.LessOrEqual(g.raycastPadding.x, -20f, $"Demo ZMButton '{sb.name}' Left raycastPadding must expand >= 20px.");
                                Assert.LessOrEqual(g.raycastPadding.y, -20f, $"Demo ZMButton '{sb.name}' Bottom raycastPadding must expand >= 20px.");
                                Assert.LessOrEqual(g.raycastPadding.z, -20f, $"Demo ZMButton '{sb.name}' Right raycastPadding must expand >= 20px.");
                                Assert.LessOrEqual(g.raycastPadding.w, -20f, $"Demo ZMButton '{sb.name}' Top raycastPadding must expand >= 20px.");

                                if (Array.IndexOf(expectedHeaderButtons, sb.name) >= 0)
                                {
                                    headerButtonsChecked++;
                                }
                            }
                        }

                        Assert.GreaterOrEqual(buttonCount, 30, "Expected Demo scene to contain >= 30 ZMButton instances.");
                        Assert.AreEqual(expectedHeaderButtons.Length, headerButtonsChecked,
                            "All 5 HeaderBar top buttons must exist and pass centered-pivot & default checks.");
                    }
                    finally
                    {
                        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(demoScene, true);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(toggleGo);
                Object.DestroyImmediate(dropdownGo);
            }
        }

        [Test]
        public void AllCustomEditors_BindAllSerializedProperties_AndEnumsExposeChineseInspectorNames()
        {
            // 1. Verify all public Inspector-exposed enums carry Chinese [InspectorName]
            Type[] enumTypes =
            {
                typeof(ZMTextOutlineMode),
                typeof(ZMButtonSoundMode),
                typeof(ZMShapeMode),
                typeof(ZMMirrorMode),
                typeof(ZMLengthCountMode),
                typeof(ZMScrollDirection),
                typeof(ZMGuideShape),
                typeof(ZMRedDotDisplayMode),
                typeof(ZMProgressBufferMode),
                typeof(ZMProgressTextFormat),
                typeof(ZMTooltipPlacement),
                typeof(ZMTooltipTriggerMode),
                typeof(ZMToastTone),
                typeof(ZMEmojiButtonMode),
                typeof(ZMEmojiButtonStyle),
                typeof(ZMRtlArabicGlobalPolicy),
                typeof(ZMArabicRtlMode)
            };

            for (int i = 0; i < enumTypes.Length; i++)
            {
                FieldInfo[] fields = enumTypes[i].GetFields(BindingFlags.Public | BindingFlags.Static);
                Assert.Greater(fields.Length, 0);
                for (int j = 0; j < fields.Length; j++)
                {
                    InspectorNameAttribute attr = fields[j].GetCustomAttribute<InspectorNameAttribute>();
                    Assert.IsNotNull(attr, $"Enum {enumTypes[i].Name}.{fields[j].Name} must have [InspectorName].");
                    Assert.IsTrue(ContainsCjk(attr.displayName),
                        $"Enum {enumTypes[i].Name}.{fields[j].Name} [InspectorName] must be Chinese, got '{attr.displayName}'.");
                }
            }

            // 2. Instantiate every CustomEditor and assert all SerializedProperty fields bind cleanly
            var canvasGo = new GameObject("EditorVerifyCanvas", typeof(RectTransform), typeof(Canvas));
            ZMTextStylePreset preset = ScriptableObject.CreateInstance<ZMTextStylePreset>();
            ZMUIKitSettings settings = ScriptableObject.CreateInstance<ZMUIKitSettings>();
            var createdEditors = new List<UnityEditor.Editor>(18);
            try
            {
                Object[] targets =
                {
                    CreateChildComponent<ZMText>(canvasGo.transform),
                    CreateChildComponent<ZMButton>(canvasGo.transform),
                    CreateChildComponent<ZMImage>(canvasGo.transform),
                    CreateChildComponent<ZMRawImage>(canvasGo.transform),
                    CreateChildComponent<ZMInput>(canvasGo.transform),
                    CreateChildComponent<ZMEmptyRaycast>(canvasGo.transform),
                    CreateChildComponent<ZMSafeArea>(canvasGo.transform),
                    CreateChildComponent<ZMEmojiPicker>(canvasGo.transform),
                    CreateChildComponent<ZMLoopScrollView>(canvasGo.transform),
                    CreateChildComponent<ZMGuideMask>(canvasGo.transform),
                    CreateChildComponent<ZMRedDot>(canvasGo.transform),
                    CreateChildComponent<ZMNavigationGroup>(canvasGo.transform),
                    CreateChildComponent<ZMWindowVisibilityScope>(canvasGo.transform),
                    CreateChildComponent<ZMWindowAssetScope>(canvasGo.transform),
                    CreateChildComponent<ZMUIRaycastVisualizer>(canvasGo.transform),
                    CreateChildComponent<ZMRaycastHitboxOverlay>(canvasGo.transform),
                    CreateChildComponent<ZMToggle>(canvasGo.transform),
                    CreateChildComponent<ZMTabGroup>(canvasGo.transform),
                    CreateChildComponent<ZMProgressBar>(canvasGo.transform),
                    CreateChildComponent<ZMTooltip>(canvasGo.transform),
                    CreateChildComponent<ZMTooltipTrigger>(canvasGo.transform),
                    CreateChildComponent<ZMToast>(canvasGo.transform),
                    CreateChildComponent<ZMRichTextLink>(canvasGo.transform),
                    CreateChildComponent<ZMMarquee>(canvasGo.transform),
                    CreateChildComponent<ZMPolygonImage>(canvasGo.transform),
                    CreateChildComponent<ZMEmojiButton>(canvasGo.transform),
                    preset,
                    settings
                };

                for (int i = 0; i < targets.Length; i++)
                {
                    UnityEditor.Editor ed = UnityEditor.Editor.CreateEditor(targets[i]);
                    Assert.IsNotNull(ed, $"Failed to create CustomEditor for {targets[i].GetType().Name}.");
                    createdEditors.Add(ed);
                    Assert.IsTrue(ed.GetType().Namespace == "ZM.UIKit.Editor",
                        $"Target {targets[i].GetType().Name} must use a ZM.UIKit.Editor CustomEditor, got {ed.GetType().FullName}.");

                    FieldInfo[] propFields = ed.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    for (int f = 0; f < propFields.Length; f++)
                    {
                        if (propFields[f].FieldType == typeof(SerializedProperty))
                        {
                            object val = propFields[f].GetValue(ed);
                            Assert.IsNotNull(val, $"{ed.GetType().Name}.{propFields[f].Name} SerializedProperty failed to bind (null).");
                        }
                    }
                }
            }
            finally
            {
                for (int i = 0; i < createdEditors.Count; i++)
                {
                    if (createdEditors[i] != null) Object.DestroyImmediate(createdEditors[i]);
                }
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(preset);
                Object.DestroyImmediate(settings);
            }
        }

        private sealed class SchemeARegressionWindow : EditorWindow
        {
            public List<UnityEditor.Editor> Editors;
            public ZMUIKitSettings SettingsAsset;
            public int RenderedPasses;
            public Exception CaughtException;

            private Vector2 m_ScrollPos;

            private void OnGUI()
            {
                if (Editors == null) return;
                try
                {
                    m_ScrollPos = EditorGUILayout.BeginScrollView(m_ScrollPos);
                    for (int i = 0; i < Editors.Count; i++)
                    {
                        if (Editors[i] != null)
                        {
                            Editors[i].OnInspectorGUI();
                        }
                    }

                    if (SettingsAsset != null)
                    {
                        ZMUIKitSettingsEditor.DrawSettingsGUI(SettingsAsset, showAssetLocateRow: true);
                    }
                    EditorGUILayout.EndScrollView();

                    if (Event.current != null && Event.current.type == EventType.Repaint)
                    {
                        RenderedPasses++;
                    }
                }
                catch (Exception ex)
                {
                    CaughtException = ex;
                }
            }
        }

        [UnityTest]
        public IEnumerator All18CustomEditors_AndSettingsProvider_RenderSchemeA_AcrossFoldoutAndToggleStates()
        {
            var canvasGo = new GameObject("SchemeARegressionCanvas", typeof(RectTransform), typeof(Canvas));
            ZMTextStylePreset preset = ScriptableObject.CreateInstance<ZMTextStylePreset>();
            ZMUIKitSettings settings = ScriptableObject.CreateInstance<ZMUIKitSettings>();
            var createdEditors = new List<UnityEditor.Editor>(18);
            SchemeARegressionWindow win = null;

            try
            {
                ZMText zmText = CreateChildComponent<ZMText>(canvasGo.transform);
                ZMButton zmButton = CreateChildComponent<ZMButton>(canvasGo.transform);
                ZMImage zmImage = CreateChildComponent<ZMImage>(canvasGo.transform);
                ZMRawImage zmRawImage = CreateChildComponent<ZMRawImage>(canvasGo.transform);
                ZMInput zmInput = CreateChildComponent<ZMInput>(canvasGo.transform);
                ZMEmptyRaycast zmEmpty = CreateChildComponent<ZMEmptyRaycast>(canvasGo.transform);
                ZMSafeArea zmSafeArea = CreateChildComponent<ZMSafeArea>(canvasGo.transform);
                ZMEmojiPicker zmEmoji = CreateChildComponent<ZMEmojiPicker>(canvasGo.transform);
                ZMLoopScrollView zmScroll = CreateChildComponent<ZMLoopScrollView>(canvasGo.transform);
                ZMGuideMask zmGuide = CreateChildComponent<ZMGuideMask>(canvasGo.transform);
                ZMRedDot zmRedDot = CreateChildComponent<ZMRedDot>(canvasGo.transform);
                ZMNavigationGroup zmNav = CreateChildComponent<ZMNavigationGroup>(canvasGo.transform);
                ZMWindowVisibilityScope zmVisScope = CreateChildComponent<ZMWindowVisibilityScope>(canvasGo.transform);
                ZMWindowAssetScope zmAssetScope = CreateChildComponent<ZMWindowAssetScope>(canvasGo.transform);
                ZMUIRaycastVisualizer zmVisualizer = CreateChildComponent<ZMUIRaycastVisualizer>(canvasGo.transform);
                ZMRaycastHitboxOverlay zmOverlay = CreateChildComponent<ZMRaycastHitboxOverlay>(canvasGo.transform);
                ZMToggle zmToggle = CreateChildComponent<ZMToggle>(canvasGo.transform);
                ZMTabGroup zmTabGroup = CreateChildComponent<ZMTabGroup>(canvasGo.transform);
                ZMProgressBar zmProgressBar = CreateChildComponent<ZMProgressBar>(canvasGo.transform);
                ZMTooltip zmTooltip = CreateChildComponent<ZMTooltip>(canvasGo.transform);
                ZMTooltipTrigger zmTooltipTrigger = CreateChildComponent<ZMTooltipTrigger>(canvasGo.transform);
                ZMToast zmToast = CreateChildComponent<ZMToast>(canvasGo.transform);
                ZMRichTextLink zmRichLink = CreateChildComponent<ZMRichTextLink>(canvasGo.transform);
                ZMMarquee zmMarquee = CreateChildComponent<ZMMarquee>(canvasGo.transform);
                ZMPolygonImage zmPolygon = CreateChildComponent<ZMPolygonImage>(canvasGo.transform);
                ZMEmojiButton zmEmojiBtn = CreateChildComponent<ZMEmojiButton>(canvasGo.transform);
                ZMDropdown zmDropdown = CreateChildComponent<ZMDropdown>(canvasGo.transform);

                Object[] targets =
                {
                    zmText, zmButton, zmImage, zmRawImage, zmInput,
                    zmEmpty, zmSafeArea, zmEmoji, zmScroll, zmGuide,
                    zmRedDot, zmNav, zmVisScope, zmAssetScope, zmVisualizer, zmOverlay,
                    zmToggle, zmTabGroup, zmProgressBar, zmTooltip, zmTooltipTrigger,
                    zmToast, zmRichLink, zmMarquee, zmPolygon, zmEmojiBtn, zmDropdown,
                    preset, settings
                };

                for (int i = 0; i < targets.Length; i++)
                {
                    UnityEditor.Editor ed = UnityEditor.Editor.CreateEditor(targets[i]);
                    Assert.IsNotNull(ed);
                    createdEditors.Add(ed);
                }

                // State A: Feature toggles OFF, cards collapsed
                ZMEditorGUI.SetAllCardsExpanded(zmButton, ZMButtonEditor.CardIds, false);
                ZMEditorGUI.SetAllCardsExpanded(zmImage, ZMImageEditor.CardIds, false);
                ZMEditorGUI.SetAllCardsExpanded(zmText, ZMTextEditor.CardIds, false);
                ZMEditorGUI.SetAllCardsExpanded(zmInput, ZMInputEditor.CardIds, false);
                Assert.IsFalse(ZMEditorGUI.GetCardExpanded(ZMEditorGUI.MakeCardKey(ZMButtonEditor.CardIds[0], zmButton)));

                win = ScriptableObject.CreateInstance<SchemeARegressionWindow>();
                win.Editors = createdEditors;
                win.SettingsAsset = settings;
                win.position = new Rect(40f, 40f, 420f, 760f);
                win.Show();
                win.Repaint();
                yield return null;
                yield return null;
                Assert.IsNull(win.CaughtException, $"Collapsed Scheme A pass threw: {win.CaughtException}");

                // State B: Feature toggles ON, independent 2x2 corner matrix active, all cards expanded
                zmImage.ShapeMode = ZMShapeMode.RoundedRect;
                zmImage.CornerRadii = new Vector4(16f, 16f, 8f, 8f); // X=TL, Y=TR, Z=BR, W=BL
                zmImage.OutlineWidth = 2.5f;
                zmImage.GrayscaleWeight = 0.25f;
                zmImage.MirrorMode = ZMMirrorMode.Horizontal;
                zmImage.EnableRtlMirror = true;

                zmRawImage.ShapeMode = ZMShapeMode.RoundedRect;
                zmRawImage.CornerRadii = new Vector4(12f, 12f, 4f, 4f);
                zmRawImage.OutlineWidth = 1.5f;
                zmRawImage.GrayscaleWeight = 0.5f;

                var btnSo = new SerializedObject(zmButton);
                btnSo.FindProperty("m_EnablePressScale").boolValue = true;
                btnSo.FindProperty("m_PressedScale").floatValue = 1.05f;
                btnSo.FindProperty("m_EnableLongPress").boolValue = true;
                btnSo.FindProperty("m_LongPressRepeat").boolValue = true;
                btnSo.FindProperty("m_EnableDoubleClick").boolValue = true;
                btnSo.ApplyModifiedPropertiesWithoutUndo();

                var txtSo = new SerializedObject(zmText);
                txtSo.FindProperty("m_UseOutline").boolValue = true;
                txtSo.FindProperty("m_OutlineWidth").floatValue = 0.22f;
                txtSo.FindProperty("m_UseShadow").boolValue = true;
                txtSo.FindProperty("m_EnableEmojiPreprocess").boolValue = true;
                txtSo.FindProperty("m_ArabicRtlMode").enumValueIndex = (int)ZMArabicRtlMode.ForceOn;
                txtSo.FindProperty("m_EnableArabicRtl").boolValue = true;
                txtSo.ApplyModifiedPropertiesWithoutUndo();

                var inpSo = new SerializedObject(zmInput);
                inpSo.FindProperty("m_SafeGraphemeLimit").intValue = 32;
                inpSo.FindProperty("m_EnableKeyboardAvoidance").boolValue = true;
                inpSo.ApplyModifiedPropertiesWithoutUndo();

                // Recreate ZMImage/ZMRawImage editors so OnEnable picks up non-uniform corners -> 2x2 matrix
                Object.DestroyImmediate(createdEditors[2]);
                createdEditors[2] = UnityEditor.Editor.CreateEditor(zmImage);
                Object.DestroyImmediate(createdEditors[3]);
                createdEditors[3] = UnityEditor.Editor.CreateEditor(zmRawImage);

                ZMEditorGUI.SetAllCardsExpanded(zmButton, ZMButtonEditor.CardIds, true);
                ZMEditorGUI.SetAllCardsExpanded(zmImage, ZMImageEditor.CardIds, true);
                ZMEditorGUI.SetAllCardsExpanded(zmRawImage, ZMRawImageEditor.CardIds, true);
                ZMEditorGUI.SetAllCardsExpanded(zmText, ZMTextEditor.CardIds, true);
                ZMEditorGUI.SetAllCardsExpanded(zmInput, ZMInputEditor.CardIds, true);
                ZMEditorGUI.SetAllCardsExpanded(zmDropdown, ZMDropdownEditor.CardIds, true);
                zmProgressBar.InteractableDrag = true;
                ZMEditorGUI.SetAllCardsExpanded(zmProgressBar, ZMProgressBarEditor.CardIds, true);
                Assert.IsTrue(ZMEditorGUI.GetCardExpanded(ZMEditorGUI.MakeCardKey(ZMImageEditor.CardIds[0], zmImage)));

                win.Repaint();
                yield return null;
                yield return null;
                Assert.IsNull(win.CaughtException, $"Expanded Scheme A pass threw: {win.CaughtException}");

                // Verify corner radii channel integrity (X=TL=16, Y=TR=16, Z=BR=8, W=BL=8)
                Assert.AreEqual(new Vector4(16f, 16f, 8f, 8f), zmImage.CornerRadii);
                Assert.AreEqual("16", ZMEditorGUI.FormatNumber(16f));
                Assert.AreEqual("2.5", ZMEditorGUI.FormatNumber(2.5f));
            }
            finally
            {
                if (win != null) win.Close();
                for (int i = 0; i < createdEditors.Count; i++)
                {
                    if (createdEditors[i] != null) Object.DestroyImmediate(createdEditors[i]);
                }
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(preset);
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void AllInheritedCustomEditors_RenderNativeSectionStrictlyBeforeZMUIKitCards()
        {
            string editorDir = Path.GetFullPath("Packages/com.zm.uikit/Editor");
            Assert.IsTrue(Directory.Exists(editorDir), $"Editor directory not found: {editorDir}");

            string[] requiredNativeTopFiles =
            {
                "ZMButtonEditor.cs",
                "ZMImageEditor.cs",
                "ZMRawImageEditor.cs",
                "ZMTextEditor.cs",
                "ZMInputEditor.cs",
                "ZMEmptyRaycastEditor.cs",
                "ZMToggleEditor.cs",
                "ZMPolygonImageEditor.cs",
                "ZMEmojiButtonEditor.cs",
                "ZMDropdownEditor.cs"
            };

            for (int i = 0; i < requiredNativeTopFiles.Length; i++)
            {
                string filePath = Path.Combine(editorDir, requiredNativeTopFiles[i]);
                Assert.IsTrue(File.Exists(filePath), $"Missing CustomEditor file: {filePath}");
                string src = File.ReadAllText(filePath);
                int nativeIdx = src.IndexOf("ZMEditorGUI.BeginNativeSection(", StringComparison.Ordinal);
                int bannerIdx = src.IndexOf("ZMEditorGUI.DrawBrandBanner(", StringComparison.Ordinal);
                Assert.Greater(nativeIdx, 0, $"{requiredNativeTopFiles[i]} must render ZMEditorGUI.BeginNativeSection.");
                Assert.Greater(bannerIdx, 0, $"{requiredNativeTopFiles[i]} must render ZMEditorGUI.DrawBrandBanner.");
                Assert.Less(nativeIdx, bannerIdx,
                    $"{requiredNativeTopFiles[i]} must place native Unity properties ABOVE the ZMUIKit cards.");
            }

            // Also verify no CustomEditor in Packages/com.zm.uikit/Editor ever places BeginNativeSection after DrawBrandBanner
            string[] allEditorFiles = Directory.GetFiles(editorDir, "*Editor*.cs", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < allEditorFiles.Length; i++)
            {
                string src = File.ReadAllText(allEditorFiles[i]);
                int nativeIdx = src.IndexOf("ZMEditorGUI.BeginNativeSection(", StringComparison.Ordinal);
                int bannerIdx = src.IndexOf("ZMEditorGUI.DrawBrandBanner(", StringComparison.Ordinal);
                if (nativeIdx >= 0 && bannerIdx >= 0)
                {
                    Assert.Less(nativeIdx, bannerIdx,
                        $"{Path.GetFileName(allEditorFiles[i])} places BeginNativeSection after DrawBrandBanner.");
                }
            }
        }

        // =========================================================================
        // 6. 4-Layer Emoji / RTL Mirror / Arabic BiDi Governance Regression Tests
        // =========================================================================

        [Test]
        public void FourLayerGovernance_NewComponentDefaults_AreDisabledAndZeroOverhead()
        {
            ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
            ZMUIKitServices.ResetAll();

            var canvasGo = new GameObject("GovernanceDefaultsCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                // Layer 1: Global default must be Disabled
                Assert.AreEqual(ZMRtlArabicGlobalPolicy.Disabled, ZMUIKitSettings.RtlArabicSupport);

                // Layer 2: Fresh ZMText (AddComponent + Reset + ZMUIFactory + ZMUIMenuOptions)
                ZMText rawText = CreateChildComponent<ZMText>(canvasGo.transform);
                InvokeComponentReset(rawText);
                Assert.IsFalse(rawText.EnableEmojiPreprocess, "ZMText.EnableEmojiPreprocess must default to false.");
                Assert.IsFalse(rawText.EnableRtlPreprocess, "ZMText.EnableRtlPreprocess must default to false.");
                Assert.AreEqual(ZMArabicRtlMode.Auto, rawText.ArabicRtlMode, "ZMText.ArabicRtlMode must default to Auto.");
                Assert.IsFalse(rawText.IsArabicRtlEffective(), "Auto ZMText under global Disabled must not activate Arabic/BiDi.");
                Assert.IsFalse(rawText.EnableArabicRtl, "Legacy EnableArabicRtl getter must return false under default Disabled+Auto.");

                ZMText factoryText = ZMUIFactory.CreateText(canvasGo.transform);
                Assert.IsFalse(factoryText.EnableEmojiPreprocess, "ZMUIFactory.CreateText must keep Emoji disabled by default.");
                Assert.AreEqual(ZMArabicRtlMode.Auto, factoryText.ArabicRtlMode);
                Assert.IsFalse(factoryText.IsArabicRtlEffective());

                Selection.activeGameObject = null;
                ZMUIMenuOptions.CreateZMText(new MenuCommand(canvasGo));
                ZMText menuText = Selection.activeGameObject.GetComponent<ZMText>();
                Assert.IsNotNull(menuText);
                Assert.IsFalse(menuText.EnableEmojiPreprocess, "MenuItem CreateZMText must keep Emoji disabled by default.");
                Assert.AreEqual(ZMArabicRtlMode.Auto, menuText.ArabicRtlMode);

                // Under default state, neither Arabic shaping nor Emoji sprite rewrite runs
                TMPro.ITextPreprocessor pre = rawText;
                const string arabicSample = "مرحبا VIP 8";
                const string emojiSample = "Hi \U0001F600\U0001F525";
                Assert.AreSame(arabicSample, pre.PreprocessText(arabicSample),
                    "Default ZMText under global Disabled must O(1) bypass Arabic/BiDi shaping.");
                Assert.IsFalse(rawText.LastPreprocessRanArabicShaping);
                Assert.AreSame(emojiSample, pre.PreprocessText(emojiSample),
                    "Default ZMText must not rewrite Emoji when EnableEmojiPreprocess is false.");
                Assert.IsFalse(rawText.LastPreprocessRanEmojiRewrite);

                // Specialized ZMEmojiButton explicitly opts in to Emoji preprocessing on its ContentText
                ZMEmojiButton emojiBtn = ZMUIFactory.CreateEmojiButton(canvasGo.transform);
                Assert.IsNotNull(emojiBtn.ContentText);
                Assert.IsTrue(emojiBtn.ContentText.EnableEmojiPreprocess,
                    "Specialized ZMEmojiButton must explicitly enable Emoji preprocessing on its ContentText.");

                // Fresh ZMImage (AddComponent + Reset + ZMUIFactory + ZMUIMenuOptions)
                ZMImage rawImg = CreateChildComponent<ZMImage>(canvasGo.transform);
                InvokeComponentReset(rawImg);
                Assert.AreEqual(ZMMirrorMode.None, rawImg.MirrorMode, "ZMImage.MirrorMode must default to None.");
                Assert.IsFalse(rawImg.EnableRtlMirror, "ZMImage.EnableRtlMirror must default to false.");
                Assert.IsFalse(rawImg.IsRtlMirrorEffective());

                ZMImage factoryImg = ZMUIFactory.CreateImage(canvasGo.transform);
                Assert.AreEqual(ZMMirrorMode.None, factoryImg.MirrorMode);
                Assert.IsFalse(factoryImg.EnableRtlMirror);
            }
            finally
            {
                ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
                ZMUIKitServices.ResetAll();
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void FourLayerGovernance_GlobalPolicyAndComponent3StateMatrix_AndLegacyCompatibility()
        {
            ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
            ZMUIKitServices.ResetAll();

            var canvasGo = new GameObject("GovernanceMatrixCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var locBridge = new DefaultDictionaryLocalizationBridge();
                ZMUIKitServices.RegisterLocalizationBridge(locBridge);

                ZMText txt = CreateChildComponent<ZMText>(canvasGo.transform);
                TMPro.ITextPreprocessor pre = txt;
                const string arabicInput = "مرحبا VIP 8";

                var policies = new[]
                {
                    ZMRtlArabicGlobalPolicy.Disabled,
                    ZMRtlArabicGlobalPolicy.AutoByLanguage,
                    ZMRtlArabicGlobalPolicy.AlwaysEnabled
                };
                var modes = new[]
                {
                    ZMArabicRtlMode.Auto,
                    ZMArabicRtlMode.ForceOff,
                    ZMArabicRtlMode.ForceOn
                };
                var langRtlStates = new[] { false, true };

                for (int p = 0; p < policies.Length; p++)
                {
                    ZMUIKitSettings.RtlArabicSupport = policies[p];
                    for (int l = 0; l < langRtlStates.Length; l++)
                    {
                        locBridge.SetLanguage(langRtlStates[l] ? "ar-SA" : "en-US", isRightToLeft: langRtlStates[l], globalFontScale: 1f);
                        for (int m = 0; m < modes.Length; m++)
                        {
                            txt.ArabicRtlMode = modes[m];
                            bool expectedActive =
                                modes[m] == ZMArabicRtlMode.ForceOn
                                || (modes[m] == ZMArabicRtlMode.Auto && (
                                    policies[p] == ZMRtlArabicGlobalPolicy.AlwaysEnabled
                                    || (policies[p] == ZMRtlArabicGlobalPolicy.AutoByLanguage && langRtlStates[l])));

                            string caseLabel = $"Policy={policies[p]}, LangRTL={langRtlStates[l]}, Mode={modes[m]}";
                            Assert.AreEqual(expectedActive, txt.IsArabicRtlEffective(), $"IsArabicRtlEffective mismatch ({caseLabel}).");

                            string output = pre.PreprocessText(arabicInput);
                            Assert.AreEqual(expectedActive, txt.LastPreprocessRanArabicShaping, $"Preprocess trigger mismatch ({caseLabel}).");
                            if (expectedActive)
                            {
                                Assert.AreNotEqual(arabicInput, output, $"Expected Arabic shaping output ({caseLabel}).");
                                Assert.IsTrue(output.Contains("VIP 8"), $"Embedded LTR must remain intact ({caseLabel}).");
                            }
                            else
                            {
                                Assert.AreSame(arabicInput, output, $"Inactive state must bypass without allocation ({caseLabel}).");
                            }
                        }
                    }
                }

                // Legacy bool API & legacy serialized field m_EnableArabicRtl migration
                ZMUIKitSettings.RtlArabicSupport = ZMRtlArabicGlobalPolicy.Disabled;
                txt.EnableArabicRtl = true;
                Assert.AreEqual(ZMArabicRtlMode.ForceOn, txt.ArabicRtlMode, "Legacy EnableArabicRtl=true must map to ForceOn.");
                Assert.IsTrue(txt.IsArabicRtlEffective());

                txt.EnableArabicRtl = false;
                Assert.AreEqual(ZMArabicRtlMode.ForceOff, txt.ArabicRtlMode, "Legacy EnableArabicRtl=false must map to ForceOff.");
                Assert.IsFalse(txt.IsArabicRtlEffective());

                // Simulate legacy scene/prefab with m_ArabicRtlMode=Auto(0) and m_EnableArabicRtl=true
                var legacySo = new SerializedObject(txt);
                legacySo.FindProperty("m_ArabicRtlMode").enumValueIndex = (int)ZMArabicRtlMode.Auto;
                legacySo.FindProperty("m_EnableArabicRtl").boolValue = true;
                legacySo.ApplyModifiedPropertiesWithoutUndo();
                Assert.AreEqual(ZMArabicRtlMode.ForceOn, txt.ArabicRtlMode,
                    "Legacy serialized m_EnableArabicRtl=true with default Auto must transparently resolve as ForceOn.");
                Assert.IsTrue(txt.IsArabicRtlEffective());
            }
            finally
            {
                ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
                ZMUIKitServices.ResetAll();
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void FourLayerGovernance_CodepointFastScanCoverage_AndZeroGcInEditMode()
        {
            // All required RTL & BiDi Unicode blocks must be detected
            Assert.IsTrue(ZMArabicPreprocessor.ContainsRtlOrBidi("שלום"), "Hebrew U+0590..U+05FF must be detected.");
            Assert.IsTrue(ZMArabicPreprocessor.ContainsRtlOrBidi("مرحبا"), "Arabic U+0600..U+06FF must be detected.");
            Assert.IsTrue(ZMArabicPreprocessor.ContainsRtlOrBidi("A\u0750B"), "Arabic Supplement U+0750..U+08FF must be detected.");
            Assert.IsTrue(ZMArabicPreprocessor.ContainsRtlOrBidi("A\u08A0B"), "Arabic Extended-A U+0750..U+08FF must be detected.");
            Assert.IsTrue(ZMArabicPreprocessor.ContainsRtlOrBidi("A\uFB50B"), "Arabic Presentation Forms-A U+FB50..U+FDFF must be detected.");
            Assert.IsTrue(ZMArabicPreprocessor.ContainsRtlOrBidi("A\uFE8EB"), "Arabic Presentation Forms-B U+FE70..U+FEFF must be detected.");
            Assert.IsTrue(ZMArabicPreprocessor.ContainsRtlOrBidi("A\u200FB"), "BiDi RLM (U+200F) must be detected.");
            Assert.IsTrue(ZMArabicPreprocessor.ContainsRtlOrBidi("A\u202EB"), "BiDi RLO (U+202E) must be detected.");
            Assert.IsTrue(ZMArabicPreprocessor.ContainsRtlOrBidi("A\u2067B"), "BiDi RLI (U+2067) must be detected.");

            // Plain ASCII / CJK / numbers / punctuation must return false
            const string pureAscii = "ZMUIKit Score +12,500 (VIP 8) [100%]";
            const string pureCjk = "商业级 UI 工具包：中文汉字、数字 12345 与全角标点！";
            Assert.IsFalse(ZMArabicPreprocessor.ContainsRtlOrBidi(pureAscii));
            Assert.IsFalse(ZMArabicPreprocessor.ContainsRtlOrBidi(pureCjk));

            // Emoji fast-scan coverage: plain ASCII/CJK -> false; surrogate / BMP emoji / VS16 / <sprite -> true
            Assert.IsFalse(ZMEmojiPreprocessor.ContainsPotentialEmojiOrSpriteTag(pureAscii));
            Assert.IsFalse(ZMEmojiPreprocessor.ContainsPotentialEmojiOrSpriteTag(pureCjk));
            Assert.IsTrue(ZMEmojiPreprocessor.ContainsPotentialEmojiOrSpriteTag("Hi \U0001F600"));
            Assert.IsTrue(ZMEmojiPreprocessor.ContainsPotentialEmojiOrSpriteTag("Love \u2764\uFE0F"));
            Assert.IsTrue(ZMEmojiPreprocessor.ContainsPotentialEmojiOrSpriteTag("Star \u2728"));
            Assert.IsTrue(ZMEmojiPreprocessor.ContainsPotentialEmojiOrSpriteTag("Icon <sprite index=3>"));

            // Zero-GC verification after warmup
            var arabicProc = new ZMArabicPreprocessor();
            arabicProc.Process(pureAscii, true);
            arabicProc.Process(pureCjk, true);
            ZMEmojiPreprocessor.ContainsPotentialEmojiOrSpriteTag(pureAscii);
            ZMEmojiPreprocessor.ContainsPotentialEmojiOrSpriteTag(pureCjk);

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 500; i++)
            {
                Assert.AreSame(pureAscii, arabicProc.Process(pureAscii, true));
                Assert.AreSame(pureCjk, arabicProc.Process(pureCjk, true));
                Assert.IsFalse(ZMEmojiPreprocessor.ContainsPotentialEmojiOrSpriteTag(pureAscii));
                Assert.IsFalse(ZMEmojiPreprocessor.ContainsPotentialEmojiOrSpriteTag(pureCjk));
            }
            long delta = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0L, delta, $"Codepoint fast-scan short-circuit must allocate 0 GC bytes, got {delta}.");
        }

        [Test]
        public void FourLayerGovernance_InspectorFoldoutDefaults_AndSerializedPropertyPathsMatch()
        {
            var canvasGo = new GameObject("GovernanceInspectorCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                ZMText zmText = CreateChildComponent<ZMText>(canvasGo.transform);
                ZMImage zmImage = CreateChildComponent<ZMImage>(canvasGo.transform);
                ZMMarquee zmMarquee = CreateChildComponent<ZMMarquee>(canvasGo.transform);

                // Verify Localization & Rich Mixing cards default to collapsed (defaultExpanded: false)
                string textCardKey = ZMEditorGUI.MakeCardKey(ZMTextEditor.CardIds[3], zmText);
                string imgCardKey = ZMEditorGUI.MakeCardKey(ZMImageEditor.CardIds[3], zmImage);
                string mqCardKey = ZMEditorGUI.MakeCardKey(ZMMarqueeEditor.CardIds[2], zmMarquee);
                SessionState.EraseBool(textCardKey + ".init");
                SessionState.EraseBool(imgCardKey + ".init");
                SessionState.EraseBool(mqCardKey + ".init");
                Assert.IsFalse(ZMEditorGUI.GetCardExpanded(textCardKey, defaultExpanded: false));
                Assert.IsFalse(ZMEditorGUI.GetCardExpanded(imgCardKey, defaultExpanded: false));
                Assert.IsFalse(ZMEditorGUI.GetCardExpanded(mqCardKey, defaultExpanded: false));

                // Verify serialized property paths exist and match Inspector bindings
                using (var textSo = new SerializedObject(zmText))
                {
                    Assert.IsNotNull(textSo.FindProperty("m_EnableEmojiPreprocess"));
                    Assert.IsNotNull(textSo.FindProperty("m_StripRegionFlags"));
                    Assert.IsNotNull(textSo.FindProperty("m_EnableRtlPreprocess"));
                    Assert.IsNotNull(textSo.FindProperty("m_ArabicRtlMode"));
                    Assert.IsNotNull(textSo.FindProperty("m_EnableArabicRtl"));
                }
                using (var imgSo = new SerializedObject(zmImage))
                {
                    Assert.IsNotNull(imgSo.FindProperty("m_MirrorMode"));
                    Assert.IsNotNull(imgSo.FindProperty("m_EnableRtlMirror"));
                }

                // Verify source code declares the unified Localization & Rich Mixing foldout card title
                string textEditorSrc = File.ReadAllText(Path.GetFullPath("Packages/com.zm.uikit/Editor/ZMTextEditor.cs"));
                string imgEditorSrc = File.ReadAllText(Path.GetFullPath("Packages/com.zm.uikit/Editor/ZMImageEditor.cs"));
                Assert.IsTrue(textEditorSrc.Contains("全球化与高级混排 (Localization & Rich Mixing)"));
                Assert.IsTrue(imgEditorSrc.Contains("全球化与高级混排 (Localization & Rich Mixing)"));
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void FourLayerGovernance_DemoSceneDefaultsAndShowcases_AreProperlyConfigured()
        {
            string demoSceneFullPath = Path.GetFullPath("Assets/ZMUIKitDemo/ZMUIKitDemo.unity");
            if (!File.Exists(demoSceneFullPath)) return;

            UnityEngine.SceneManagement.Scene demoScene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                "Assets/ZMUIKitDemo/ZMUIKitDemo.unity",
                UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                GameObject[] roots = demoScene.GetRootGameObjects();
                int totalTexts = 0;
                int defaultOffEmojiTexts = 0;
                bool foundEmojiShowcase = false;
                bool foundChatPreview = false;
                bool foundArabicShowcase = false;
                bool foundRegularTitle = false;

                for (int r = 0; r < roots.Length; r++)
                {
                    ZMText[] texts = roots[r].GetComponentsInChildren<ZMText>(includeInactive: true);
                    for (int i = 0; i < texts.Length; i++)
                    {
                        ZMText t = texts[i];
                        totalTexts++;
                        if (!t.EnableEmojiPreprocess) defaultOffEmojiTexts++;
                        Assert.IsFalse(t.EnableRtlPreprocess, $"Demo ZMText '{t.name}' must default EnableRtlPreprocess to false.");

                        if (t.name == "EmojiMixedText")
                        {
                            foundEmojiShowcase = true;
                            Assert.IsTrue(t.EnableEmojiPreprocess, "Card 1 EmojiMixedText showcase must opt in to Emoji.");
                            Assert.AreEqual(ZMArabicRtlMode.Auto, t.ArabicRtlMode);
                        }
                        else if (t.name == "ChatPreviewText")
                        {
                            foundChatPreview = true;
                            Assert.IsTrue(t.EnableEmojiPreprocess, "Card 4 ChatPreviewText showcase must opt in to Emoji.");
                        }
                        else if (t.name == "ArabicMixedText")
                        {
                            foundArabicShowcase = true;
                            Assert.AreEqual(ZMArabicRtlMode.ForceOn, t.ArabicRtlMode, "Card 8 ArabicMixedText must opt in to ForceOn.");
                            Assert.IsTrue(t.EnableEmojiPreprocess, "Card 8 ArabicMixedText contains Emoji and must opt in.");
                        }
                        else if (t.name == "Title")
                        {
                            foundRegularTitle = true;
                            Assert.IsFalse(t.EnableEmojiPreprocess, "HeaderBar Title must use default Emoji OFF.");
                            Assert.AreEqual(ZMArabicRtlMode.Auto, t.ArabicRtlMode);
                        }
                        else
                        {
                            Assert.AreEqual(ZMArabicRtlMode.Auto, t.ArabicRtlMode,
                                $"Regular Demo ZMText '{t.name}' must use default ArabicRtlMode.Auto.");
                        }
                    }

                    ZMImage[] images = roots[r].GetComponentsInChildren<ZMImage>(includeInactive: true);
                    for (int i = 0; i < images.Length; i++)
                    {
                        Assert.IsFalse(images[i].EnableRtlMirror,
                            $"Regular Demo ZMImage '{images[i].name}' must default EnableRtlMirror to false.");
                    }
                }

                Assert.Greater(totalTexts, 100);
                Assert.Greater(defaultOffEmojiTexts, 80, "Majority of regular Demo UI texts must have Emoji disabled by default.");
                Assert.IsTrue(foundEmojiShowcase, "Expected Card 1 EmojiMixedText.");
                Assert.IsTrue(foundChatPreview, "Expected Card 4 ChatPreviewText.");
                Assert.IsTrue(foundArabicShowcase, "Expected Card 8 ArabicMixedText.");
                Assert.IsTrue(foundRegularTitle, "Expected HeaderBar Title.");
            }
            finally
            {
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(demoScene, true);
            }
        }

        // =========================================================================
        // 8. Top-Level ZMUIKit Menu Bar, Global Interaction Defaults & Safe Batch Sync
        // =========================================================================

        [Test]
        public void TopLevelZMUIKitMenu_SettingsProvider_AndPersistedInteractionDefaults_AreValid()
        {
            // 1. Verify top-level ZM/ZMUIKit menu is streamlined to exactly two entries:
            //    [0] ZM/ZMUIKit/控制中心 (Control Center) and [20] ZM/ZMUIKit/全局显示实时点击热区.
            MethodInfo openControlCenter = typeof(ZMUIKitWindow).GetMethod(
                nameof(ZMUIKitWindow.Open),
                BindingFlags.Public | BindingFlags.Static);
            MethodInfo openSettings = typeof(ZMUIKitSettingsEditor).GetMethod(
                nameof(ZMUIKitSettingsEditor.OpenSettingsMenu),
                BindingFlags.Public | BindingFlags.Static);
            MethodInfo selectAsset = typeof(ZMUIKitSettingsEditor).GetMethod(
                nameof(ZMUIKitSettingsEditor.SelectSettingsAssetMenu),
                BindingFlags.Public | BindingFlags.Static);
            MethodInfo toggleHitbox = typeof(ZMUIKitSettingsEditor).GetMethod(
                nameof(ZMUIKitSettingsEditor.ToggleShowRaycastHitboxesMenu),
                BindingFlags.Public | BindingFlags.Static);

            Assert.IsNotNull(openControlCenter);
            Assert.IsNotNull(openSettings, "OpenSettingsMenu method must remain callable via code.");
            Assert.IsNotNull(selectAsset, "SelectSettingsAssetMenu method must remain callable via Settings panel & code.");
            Assert.IsNotNull(toggleHitbox);

            MenuItem controlCenterAttr = openControlCenter.GetCustomAttribute<MenuItem>();
            MenuItem settingsAttr = openSettings.GetCustomAttribute<MenuItem>();
            MenuItem selectAttr = selectAsset.GetCustomAttribute<MenuItem>();
            MenuItem hitboxAttr = toggleHitbox.GetCustomAttribute<MenuItem>();

            Assert.IsNotNull(controlCenterAttr);
            Assert.IsNull(settingsAttr, "OpenSettingsMenu must be consolidated into ZMUIKit Control Center rather than cluttering top menu.");
            Assert.IsNull(selectAttr, "SelectSettingsAssetMenu must not clutter the top menu bar (integrated into Settings & Control Center).");
            Assert.IsNotNull(hitboxAttr);
            Assert.AreEqual("ZM/ZMUIKit/控制中心 (Control Center)", controlCenterAttr.menuItem);
            Assert.AreEqual(0, controlCenterAttr.priority);
            Assert.AreEqual("ZM/ZMUIKit/全局显示实时点击热区", hitboxAttr.menuItem);
            Assert.AreEqual(20, hitboxAttr.priority);
            Assert.Less(controlCenterAttr.priority, hitboxAttr.priority, "Control Center must appear before Hitbox toggle.");

            // Verify all consolidated tool windows keep their public static API intact while exposing NO top-level ZMUIKit/ [MenuItem]
            (Type type, string methodName)[] consolidatedToolMethods =
            {
                (typeof(ZMUIKitSettingsEditor), nameof(ZMUIKitSettingsEditor.OpenSettingsMenu)),
                (typeof(ZMUIProfilerWindow), nameof(ZMUIProfilerWindow.OpenWindow)),
                (typeof(ZMUIKitMigrationWindow), nameof(ZMUIKitMigrationWindow.OpenWindow)),
                (typeof(ZMFontAssetBakerWindow), nameof(ZMFontAssetBakerWindow.ShowWindow)),
                (typeof(ZMTextGradientBakerWindow), nameof(ZMTextGradientBakerWindow.OpenWindow)),
                (typeof(ZMEmojiAtlasBuilderWindow), nameof(ZMEmojiAtlasBuilderWindow.OpenWindow)),
                (typeof(ZMAISkillInstaller), nameof(ZMAISkillInstaller.InstallSkillMenu))
            };
            for (int i = 0; i < consolidatedToolMethods.Length; i++)
            {
                MethodInfo mi = consolidatedToolMethods[i].type.GetMethod(consolidatedToolMethods[i].methodName, BindingFlags.Public | BindingFlags.Static);
                Assert.IsNotNull(mi, $"Public API {consolidatedToolMethods[i].type.Name}.{consolidatedToolMethods[i].methodName} must remain preserved.");
                MenuItem attr = mi.GetCustomAttribute<MenuItem>();
                Assert.IsNull(attr, $"{consolidatedToolMethods[i].type.Name}.{consolidatedToolMethods[i].methodName} must be consolidated into Control Center without a top-level [MenuItem].");
            }

            // Verify redundant/internal methods keep their public API intact while exposing no top-level [MenuItem]
            (Type type, string methodName)[] cleanedMenus =
            {
                (typeof(ZMUIKitSettingsEditor), nameof(ZMUIKitSettingsEditor.SelectSettingsAssetMenu)),
                (typeof(ZMTmpBuildPreprocessor), nameof(ZMTmpBuildPreprocessor.RunManualPreBuildAudit)),
                (typeof(ZMUIBindHelperWindow), nameof(ZMUIBindHelperWindow.OpenWindow)),
                (typeof(ZMComponentIconBinder), nameof(ZMComponentIconBinder.BindAllIcons))
            };
            for (int i = 0; i < cleanedMenus.Length; i++)
            {
                MethodInfo mi = cleanedMenus[i].type.GetMethod(cleanedMenus[i].methodName, BindingFlags.Public | BindingFlags.Static);
                Assert.IsNotNull(mi, $"Public API {cleanedMenus[i].type.Name}.{cleanedMenus[i].methodName} must remain preserved.");
                MenuItem attr = mi.GetCustomAttribute<MenuItem>();
                Assert.IsNull(attr, $"{cleanedMenus[i].type.Name}.{cleanedMenus[i].methodName} should not expose a redundant top-level [MenuItem].");
            }

            // Verify GameObject/ZMUIKit/ZMButton menu label is no longer hardcoding (1.05x)
            MethodInfo createBtnMenu = typeof(ZMUIMenuOptions).GetMethod(
                nameof(ZMUIMenuOptions.CreateZMButton),
                BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(createBtnMenu);
            MenuItem createBtnAttr = createBtnMenu.GetCustomAttribute<MenuItem>();
            Assert.IsNotNull(createBtnAttr);
            Assert.IsTrue(createBtnAttr.menuItem.StartsWith(ZMUIMenuOptions.MenuRoot, StringComparison.Ordinal));
            Assert.IsFalse(createBtnAttr.menuItem.Contains("1.05x"),
                "ZMButton creation menu label should not hardcode '(1.05x)' now that pressed scale is globally configurable.");

            // 2. Verify Project/ZMUIKit SettingsProvider builds cleanly
            SettingsProvider provider = ZMUIKitSettingsEditor.CreateZMUIKitSettingsProvider();
            Assert.IsNotNull(provider);
            Assert.AreEqual("Project/ZMUIKit", provider.settingsPath);
            Assert.AreEqual(SettingsScope.Project, provider.scope);
            Assert.AreEqual("ZMUIKit", provider.label);

            // 3. Verify SelectSettingsAssetMenu selects the persisted ZMUIKitSettings asset
            Object prevSelection = Selection.activeObject;
            try
            {
                ZMUIKitSettingsEditor.SelectSettingsAssetMenu();
                ZMUIKitSettings selected = Selection.activeObject as ZMUIKitSettings;
                Assert.IsNotNull(selected, "SelectSettingsAssetMenu must select ZMUIKitSettings asset.");
                Assert.AreEqual(20f, selected.DefaultButtonHitExpansionPersisted, 0.0001f);
                Assert.AreEqual(1.05f, selected.DefaultButtonPressedScalePersisted, 0.0001f);
            }
            finally
            {
                Selection.activeObject = prevSelection;
            }

            // 4. Verify Resources asset + static defaults + clamping + ClearRuntimeOverride/ResetStatics
            ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
            ZMUIKitSettings asset = Resources.Load<ZMUIKitSettings>(ZMUIKitSettings.ResourcePath);
            Assert.IsNotNull(asset);
            Assert.AreEqual(20f, asset.DefaultButtonHitExpansionPersisted, 0.0001f);
            Assert.AreEqual(1.05f, asset.DefaultButtonPressedScalePersisted, 0.0001f);
            Assert.AreEqual(20f, ZMUIKitSettings.DefaultButtonHitExpansion, 0.0001f);
            Assert.AreEqual(new Vector4(-20f, -20f, -20f, -20f), ZMUIKitSettings.DefaultButtonRaycastPadding);
            Assert.AreEqual(1.05f, ZMUIKitSettings.DefaultButtonPressedScale, 0.0001f);

            try
            {
                ZMUIKitSettings.DefaultButtonHitExpansion = 999f;
                Assert.AreEqual(60f, ZMUIKitSettings.DefaultButtonHitExpansion, 0.0001f);
                ZMUIKitSettings.DefaultButtonHitExpansion = -10f;
                Assert.AreEqual(0f, ZMUIKitSettings.DefaultButtonHitExpansion, 0.0001f);
                Assert.AreEqual(Vector4.zero, ZMUIKitSettings.DefaultButtonRaycastPadding);

                ZMUIKitSettings.DefaultButtonPressedScale = 0.2f;
                Assert.AreEqual(0.80f, ZMUIKitSettings.DefaultButtonPressedScale, 0.0001f);
                ZMUIKitSettings.DefaultButtonPressedScale = 3.0f;
                Assert.AreEqual(1.50f, ZMUIKitSettings.DefaultButtonPressedScale, 0.0001f);

                ZMUIKitSettings.ResetStatics();
                Assert.AreEqual(20f, ZMUIKitSettings.DefaultButtonHitExpansion, 0.0001f);
                Assert.AreEqual(1.05f, ZMUIKitSettings.DefaultButtonPressedScale, 0.0001f);
            }
            finally
            {
                ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
            }
        }

        [Test]
        public void InteractionDefaults_DynamicChanges_PropagateToFactory_Reset_AndBlueprintCompiler()
        {
            string tempDir = "Assets/__ZMUIKit_InteractionDefaultsTestTmp";
            string prefabPath8 = tempDir + "/BlueprintBtn_8px_096.prefab";
            string prefabPath0 = tempDir + "/BlueprintBtn_0px_Explicit.prefab";
            var canvasGo = new GameObject("InteractionDefaultsCanvas", typeof(RectTransform), typeof(Canvas));

            try
            {
                // Case A: Change global defaults to hitExpansion=8f, pressedScale=0.96f
                ZMUIKitSettings.DefaultButtonHitExpansion = 8f;
                ZMUIKitSettings.DefaultButtonPressedScale = 0.96f;

                Vector4 expectedPad8 = new Vector4(-8f, -8f, -8f, -8f);

                // 1) ZMUIFactory
                ZMButton factoryBtn = ZMUIFactory.CreateButton(canvasGo.transform, "Factory8");
                Assert.AreEqual(0.96f, factoryBtn.PressedScale, 0.0001f);
                Assert.AreEqual(expectedPad8, factoryBtn.targetGraphic.raycastPadding);

                ZMEmojiButton factoryEmoji = ZMUIFactory.CreateEmojiButton(canvasGo.transform);
                Assert.AreEqual(0.96f, factoryEmoji.PressedScale, 0.0001f);
                Assert.AreEqual(expectedPad8, factoryEmoji.IconHitPadding);
                Assert.AreEqual(expectedPad8, factoryEmoji.BackgroundImage.raycastPadding);

                ZMToggle factoryToggle = ZMUIFactory.CreateToggle(canvasGo.transform);
                Assert.AreEqual(0.96f, factoryToggle.PressedScale, 0.0001f);
                Assert.AreEqual(expectedPad8, factoryToggle.targetGraphic.raycastPadding);

                ZMDropdown factoryDropdown = ZMUIFactory.CreateDropdown(canvasGo.transform);
                Assert.AreEqual(0.96f, factoryDropdown.PressedScale, 0.0001f);
                Assert.AreEqual(expectedPad8, factoryDropdown.BackgroundImage.raycastPadding);

                // 2) Component Reset()
                var resetBtnGo = new GameObject("ResetBtn8", typeof(RectTransform), typeof(ZMImage), typeof(ZMButton));
                resetBtnGo.transform.SetParent(canvasGo.transform, false);
                ZMImage resetBtnImg = resetBtnGo.GetComponent<ZMImage>();
                ZMButton resetBtn = resetBtnGo.GetComponent<ZMButton>();
                resetBtnImg.raycastPadding = Vector4.zero;
                resetBtn.PressedScale = 1.25f;
                InvokeComponentReset(resetBtn);
                Assert.AreEqual(0.96f, resetBtn.PressedScale, 0.0001f);
                Assert.AreEqual(expectedPad8, resetBtnImg.raycastPadding);

                var resetEmojiGo = new GameObject("ResetEmoji8", typeof(RectTransform), typeof(ZMImage), typeof(ZMEmojiButton));
                resetEmojiGo.transform.SetParent(canvasGo.transform, false);
                ZMImage resetEmojiImg = resetEmojiGo.GetComponent<ZMImage>();
                ZMEmojiButton resetEmoji = resetEmojiGo.GetComponent<ZMEmojiButton>();
                resetEmojiImg.raycastPadding = Vector4.zero;
                resetEmoji.IconHitPadding = Vector4.zero;
                InvokeComponentReset(resetEmoji);
                Assert.AreEqual(0.96f, resetEmoji.PressedScale, 0.0001f);
                Assert.AreEqual(expectedPad8, resetEmojiImg.raycastPadding);
                Assert.AreEqual(expectedPad8, resetEmoji.IconHitPadding);

                var resetToggleGo = new GameObject("ResetToggle8", typeof(RectTransform), typeof(ZMImage), typeof(ZMToggle));
                resetToggleGo.transform.SetParent(canvasGo.transform, false);
                ZMImage resetToggleImg = resetToggleGo.GetComponent<ZMImage>();
                ZMToggle resetToggle = resetToggleGo.GetComponent<ZMToggle>();
                resetToggleImg.raycastPadding = Vector4.zero;
                InvokeComponentReset(resetToggle);
                Assert.AreEqual(0.96f, resetToggle.PressedScale, 0.0001f);
                Assert.AreEqual(expectedPad8, resetToggleImg.raycastPadding);

                var resetDdGo = new GameObject("ResetDd8", typeof(RectTransform), typeof(ZMImage), typeof(ZMDropdown));
                resetDdGo.transform.SetParent(canvasGo.transform, false);
                ZMImage resetDdImg = resetDdGo.GetComponent<ZMImage>();
                ZMDropdown resetDd = resetDdGo.GetComponent<ZMDropdown>();
                resetDdImg.raycastPadding = Vector4.zero;
                InvokeComponentReset(resetDd);
                Assert.AreEqual(0.96f, resetDd.PressedScale, 0.0001f);
                Assert.AreEqual(expectedPad8, resetDdImg.raycastPadding);

                // 3) Blueprint Compiler (no explicit pressedScale / hitPadding -> inherits 8f and 0.96f)
                string jsonInherited = @"{
                    ""name"": ""BlueprintDefaultsRoot"",
                    ""root"": {
                        ""type"": ""Panel"",
                        ""name"": ""Root"",
                        ""children"": [
                            { ""type"": ""ZMButton"", ""name"": ""DefaultBtn"", ""label"": ""Auto"" },
                            { ""type"": ""ZMButton"", ""name"": ""ExplicitBtn"", ""label"": ""Custom"", ""pressedScale"": 1.12, ""hitPadding"": [-4, -6, -8, -10] }
                        ]
                    }
                }";
                ZMUIBlueprintCompileResult res8 = ZMUIKitBlueprintCompiler.CompileFromJson(jsonInherited, prefabPath8);
                Assert.IsTrue(res8.success, string.Join(" | ", res8.errors));

                GameObject loaded8 = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath8);
                Assert.IsNotNull(loaded8);
                ZMButton bpDefaultBtn = loaded8.transform.Find("DefaultBtn").GetComponent<ZMButton>();
                ZMButton bpExplicitBtn = loaded8.transform.Find("ExplicitBtn").GetComponent<ZMButton>();
                Assert.AreEqual(0.96f, bpDefaultBtn.PressedScale, 0.0001f);
                Assert.AreEqual(expectedPad8, bpDefaultBtn.targetGraphic.raycastPadding);
                Assert.AreEqual(1.12f, bpExplicitBtn.PressedScale, 0.0001f);
                Assert.AreEqual(new Vector4(-4f, -6f, -8f, -10f), bpExplicitBtn.targetGraphic.raycastPadding);

                // Case B: Change global default hit expansion to 0f (zero expansion)
                ZMUIKitSettings.DefaultButtonHitExpansion = 0f;
                ZMUIKitSettings.DefaultButtonPressedScale = 0.92f;

                ZMButton factoryBtn0 = ZMUIFactory.CreateButton(canvasGo.transform, "Factory0");
                Assert.AreEqual(0.92f, factoryBtn0.PressedScale, 0.0001f);
                Assert.AreEqual(Vector4.zero, factoryBtn0.targetGraphic.raycastPadding);

                string jsonZero = @"{
                    ""name"": ""BlueprintZeroRoot"",
                    ""root"": {
                        ""type"": ""Panel"",
                        ""name"": ""RootZero"",
                        ""children"": [
                            { ""type"": ""ZMButton"", ""name"": ""ZeroBtn"", ""label"": ""Zero"" }
                        ]
                    }
                }";
                ZMUIBlueprintCompileResult res0 = ZMUIKitBlueprintCompiler.CompileFromJson(jsonZero, prefabPath0);
                Assert.IsTrue(res0.success, string.Join(" | ", res0.errors));
                GameObject loaded0 = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath0);
                Assert.IsNotNull(loaded0);
                ZMButton bpZeroBtn = loaded0.transform.Find("ZeroBtn").GetComponent<ZMButton>();
                Assert.AreEqual(0.92f, bpZeroBtn.PressedScale, 0.0001f);
                Assert.AreEqual(Vector4.zero, bpZeroBtn.targetGraphic.raycastPadding);
            }
            finally
            {
                ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
                Object.DestroyImmediate(canvasGo);
                if (AssetDatabase.IsValidFolder(tempDir))
                {
                    AssetDatabase.DeleteAsset(tempDir);
                    AssetDatabase.Refresh();
                }
            }
        }

        [Test]
        public void BatchSyncTool_UpdatesSymmetricButtonsAndInteractiveScales_WhilePreservingAsymmetricCustomHitboxes()
        {
            string tempDir = "Assets/__ZMUIKit_BatchSyncTestTmp";
            string prefabPath = tempDir + "/SyncTestPrefab.prefab";
            var canvasGo = new GameObject("BatchSyncCanvas", typeof(RectTransform), typeof(Canvas));

            try
            {
                ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);

                // 1. Symmetric button with default (-20,-20,-20,-20)
                ZMButton symmetricBtn = ZMUIFactory.CreateButton(canvasGo.transform, label: "SymmetricBtn", name: "SymmetricBtn");
                Assert.AreEqual(new Vector4(-20f, -20f, -20f, -20f), symmetricBtn.targetGraphic.raycastPadding);

                // 2. Symmetric button with zero (0,0,0,0)
                ZMButton zeroBtn = ZMUIFactory.CreateButton(canvasGo.transform, label: "ZeroSymmetricBtn", name: "ZeroSymmetricBtn");
                zeroBtn.targetGraphic.raycastPadding = Vector4.zero;

                // 3. Asymmetric custom hitbox button (-20, -20, -36, -20) -> MUST NOT BE OVERWRITTEN!
                ZMButton customAsymBtn = ZMUIFactory.CreateButton(canvasGo.transform, label: "AsymmetricCustomBtn", name: "AsymmetricCustomBtn");
                Vector4 customAsymPadding = new Vector4(-20f, -20f, -36f, -20f);
                customAsymBtn.targetGraphic.raycastPadding = customAsymPadding;

                // 4. ZMEmojiButton with symmetric padding + ZMEmojiButton with asymmetric IconHitPadding
                ZMEmojiButton symEmojiBtn = ZMUIFactory.CreateEmojiButton(canvasGo.transform, name: "SymEmojiBtn");
                ZMEmojiButton asymEmojiBtn = ZMUIFactory.CreateEmojiButton(canvasGo.transform, name: "AsymEmojiBtn");
                asymEmojiBtn.BackgroundImage.raycastPadding = customAsymPadding;
                asymEmojiBtn.IconHitPadding = customAsymPadding;

                // 5. ZMToggle & ZMDropdown
                ZMToggle toggle = ZMUIFactory.CreateToggle(canvasGo.transform, name: "SyncToggle");
                ZMDropdown dropdown = ZMUIFactory.CreateDropdown(canvasGo.transform, name: "SyncDropdown");

                // Save a prefab copy to also test Prefab batch sync
                string fullTempDir = Path.GetFullPath(tempDir);
                if (!Directory.Exists(fullTempDir))
                {
                    Directory.CreateDirectory(fullTempDir);
                    AssetDatabase.Refresh();
                }
                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(canvasGo, prefabPath);
                Assert.IsNotNull(savedPrefab);

                // Verify predicate directly
                Assert.IsTrue(ZMUIKitSettingsEditor.IsSymmetricExpansionPadding(new Vector4(-20f, -20f, -20f, -20f)));
                Assert.IsTrue(ZMUIKitSettingsEditor.IsSymmetricExpansionPadding(Vector4.zero));
                Assert.IsFalse(ZMUIKitSettingsEditor.IsSymmetricExpansionPadding(customAsymPadding));
                Assert.IsFalse(ZMUIKitSettingsEditor.IsSymmetricExpansionPadding(new Vector4(5f, 5f, 5f, 5f)));

                // Run batch sync on scene hierarchy (target: expansion=10f, scale=0.95f)
                ZMInteractionDefaultsSyncReport sceneReport = ZMUIKitSettingsEditor.SyncInteractionDefaultsToObjects(
                    new Object[] { canvasGo },
                    hitExpansionOverride: 10f,
                    pressedScaleOverride: 0.95f,
                    recordUndo: true);

                Vector4 expectedPad10 = new Vector4(-10f, -10f, -10f, -10f);
                Assert.AreEqual(expectedPad10, symmetricBtn.targetGraphic.raycastPadding,
                    "Symmetric (-20) button must update to (-10).");
                Assert.AreEqual(0.95f, symmetricBtn.PressedScale, 0.0001f);

                Assert.AreEqual(expectedPad10, zeroBtn.targetGraphic.raycastPadding,
                    "Zero symmetric button must update to (-10) on explicit sync.");
                Assert.AreEqual(0.95f, zeroBtn.PressedScale, 0.0001f);

                Assert.AreEqual(customAsymPadding, customAsymBtn.targetGraphic.raycastPadding,
                    "Asymmetric custom hitbox (-20,-20,-36,-20) MUST remain untouched!");
                Assert.AreEqual(0.95f, customAsymBtn.PressedScale, 0.0001f);

                Assert.AreEqual(expectedPad10, symEmojiBtn.BackgroundImage.raycastPadding);
                Assert.AreEqual(expectedPad10, symEmojiBtn.IconHitPadding);
                Assert.AreEqual(0.95f, symEmojiBtn.PressedScale, 0.0001f);

                Assert.AreEqual(customAsymPadding, asymEmojiBtn.BackgroundImage.raycastPadding,
                    "Asymmetric ZMEmojiButton BackgroundImage padding MUST remain untouched!");
                Assert.AreEqual(customAsymPadding, asymEmojiBtn.IconHitPadding,
                    "Asymmetric ZMEmojiButton IconHitPadding MUST remain untouched!");
                Assert.AreEqual(0.95f, asymEmojiBtn.PressedScale, 0.0001f);

                Assert.AreEqual(0.95f, toggle.PressedScale, 0.0001f);
                Assert.AreEqual(0.95f, dropdown.PressedScale, 0.0001f);

                Assert.GreaterOrEqual(sceneReport.UpdatedHitPaddingCount, 4);
                Assert.AreEqual(3, sceneReport.SkippedCustomHitPaddingCount,
                    "Expected 3 asymmetric custom paddings skipped (1 ZMButton + 1 ZMEmojiButton BG + 1 ZMEmojiButton IconHitPadding).");
                Assert.AreEqual(7, sceneReport.UpdatedPressedScaleCount);

                // Run batch sync on Prefab asset (target: expansion=12f, scale=0.94f)
                ZMInteractionDefaultsSyncReport prefabReport = ZMUIKitSettingsEditor.SyncInteractionDefaultsToObjects(
                    new Object[] { savedPrefab },
                    hitExpansionOverride: 12f,
                    pressedScaleOverride: 0.94f,
                    recordUndo: false);

                Assert.AreEqual(1, prefabReport.ModifiedPrefabCount);
                Assert.AreEqual(3, prefabReport.SkippedCustomHitPaddingCount);

                GameObject reloadedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                Assert.IsNotNull(reloadedPrefab);
                Vector4 expectedPad12 = new Vector4(-12f, -12f, -12f, -12f);
                Assert.AreEqual(expectedPad12, reloadedPrefab.transform.Find("SymmetricBtn").GetComponent<ZMButton>().targetGraphic.raycastPadding);
                Assert.AreEqual(0.94f, reloadedPrefab.transform.Find("SymmetricBtn").GetComponent<ZMButton>().PressedScale, 0.0001f);
                Assert.AreEqual(customAsymPadding, reloadedPrefab.transform.Find("AsymmetricCustomBtn").GetComponent<ZMButton>().targetGraphic.raycastPadding,
                    "Prefab asymmetric custom hitbox (-20,-20,-36,-20) MUST remain untouched!");
                Assert.AreEqual(0.94f, reloadedPrefab.transform.Find("SyncToggle").GetComponent<ZMToggle>().PressedScale, 0.0001f);
                Assert.AreEqual(0.94f, reloadedPrefab.transform.Find("SyncDropdown").GetComponent<ZMDropdown>().PressedScale, 0.0001f);

                // Also verify SyncInteractionDefaultsToOpenScenes directly
                ZMInteractionDefaultsSyncReport openScenesReport = ZMUIKitSettingsEditor.SyncInteractionDefaultsToOpenScenes(
                    hitExpansionOverride: 14f,
                    pressedScaleOverride: 0.93f,
                    recordUndo: false);
                Vector4 expectedPad14 = new Vector4(-14f, -14f, -14f, -14f);
                Assert.GreaterOrEqual(openScenesReport.ModifiedSceneCount, 1);
                Assert.AreEqual(expectedPad14, symmetricBtn.targetGraphic.raycastPadding);
                Assert.AreEqual(0.93f, symmetricBtn.PressedScale, 0.0001f);
                Assert.AreEqual(customAsymPadding, customAsymBtn.targetGraphic.raycastPadding,
                    "Open-scene batch sync MUST preserve asymmetric custom hitbox (-20,-20,-36,-20)!");
            }
            finally
            {
                ZMUIKitSettings.ClearRuntimeOverride(syncOverlays: false);
                Object.DestroyImmediate(canvasGo);
                if (AssetDatabase.IsValidFolder(tempDir))
                {
                    AssetDatabase.DeleteAsset(tempDir);
                    AssetDatabase.Refresh();
                }
            }
        }

        private static void InvokeComponentReset(Component component)
        {
            MethodInfo resetMethod = component.GetType().GetMethod(
                "Reset",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(resetMethod, $"{component.GetType().Name} must define Reset().");
            resetMethod.Invoke(component, null);
        }

        private static T CreateChildComponent<T>(Transform parent) where T : Component
        {
            var go = new GameObject(typeof(T).Name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.AddComponent<T>();
        }

        private static bool ContainsCjk(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] >= '\u4E00' && s[i] <= '\u9FFF') return true;
            }
            return false;
        }

        // =========================================================================
        // Helper: Minimal Big-Endian SFNT Binary Builder
        // =========================================================================

        private static byte[] BuildSyntheticSfnt(params (string tag, byte[] payload)[] tables)
        {
            int numTables = tables.Length;
            int headerSize = 12;
            int dirSize = numTables * 16;
            int currentOffset = headerSize + dirSize;

            var offsets = new List<int>(numTables);
            for (int i = 0; i < numTables; i++)
            {
                offsets.Add(currentOffset);
                int paddedLen = (tables[i].payload.Length + 3) & ~3;
                currentOffset += paddedLen;
            }

            byte[] buf = new byte[currentOffset];
            // sfntVersion = 0x00010000 (TrueType)
            WriteUInt32BE(buf, 0, 0x00010000U);
            WriteUInt16BE(buf, 4, (ushort)numTables);

            for (int i = 0; i < numTables; i++)
            {
                int rec = headerSize + i * 16;
                byte[] tagBytes = Encoding.ASCII.GetBytes(tables[i].tag);
                Buffer.BlockCopy(tagBytes, 0, buf, rec, 4);
                WriteUInt32BE(buf, rec + 4, 0U); // checksum
                WriteUInt32BE(buf, rec + 8, (uint)offsets[i]);
                WriteUInt32BE(buf, rec + 12, (uint)tables[i].payload.Length);
                Buffer.BlockCopy(tables[i].payload, 0, buf, offsets[i], tables[i].payload.Length);
            }

            return buf;
        }

        private static void WriteUInt16BE(byte[] buf, int offset, ushort val)
        {
            buf[offset] = (byte)(val >> 8);
            buf[offset + 1] = (byte)(val & 0xFF);
        }

        private static void WriteUInt32BE(byte[] buf, int offset, uint val)
        {
            buf[offset] = (byte)(val >> 24);
            buf[offset + 1] = (byte)((val >> 16) & 0xFF);
            buf[offset + 2] = (byte)((val >> 8) & 0xFF);
            buf[offset + 3] = (byte)(val & 0xFF);
        }
    }
}
