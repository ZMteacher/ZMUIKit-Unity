using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.Demo;
using ZM.UIKit.Editor;

namespace ZM.UIKit.Demo.Editor
{
    /// <summary>
    /// 一键构建 ZMUIKit v2.0 双页签交互式 Demo 场景、非交互导入 TMP Essentials、
    /// 烘焙持久化 CJK &amp; Arabic SDF 字体、生成防裁剪材质并绑定全部 14 个组件专属图标。
    /// </summary>
    public static class ZMUIKitDemoSceneBuilder
    {
        public const string DemoRootDir = "Assets/ZMUIKitDemo";
        public const string DemoScenePath = "Assets/ZMUIKitDemo/ZMUIKitDemo.unity";
        public const string DemoFontAssetPath = "Assets/ZMUIKitDemo/Fonts/ZMUIKitDemo_CJK_SDF.asset";
        public const string DemoArabicFontAssetPath = "Assets/ZMUIKitDemo/Fonts/ZMUIKitDemo_Arabic_SDF.asset";

        // 现代深色高对比仪表盘配色
        private static readonly Color ColBg = Hex("#0F172A");
        private static readonly Color ColCardBg = Hex("#1E293B");
        private static readonly Color ColCardBorder = Hex("#334155");
        private static readonly Color ColSubPanel = Hex("#0F172A");
        private static readonly Color ColTextPrimary = Hex("#F8FAFC");
        private static readonly Color ColTextMuted = Hex("#94A3B8");
        private static readonly Color ColAccentSky = Hex("#38BDF8");
        private static readonly Color ColAccentGreen = Hex("#4ADE80");
        private static readonly Color ColBtnBlue = Hex("#2563EB");
        private static readonly Color ColBtnGreen = Hex("#16A34A");
        private static readonly Color ColBtnPurple = Hex("#7C3AED");
        private static readonly Color ColBtnAmber = Hex("#D97706");
        private static readonly Color ColBtnSlate = Hex("#334155");
        private static readonly Color ColBtnRed = Hex("#DC2626");

        public static void ImportTmpEssentialsFromCli()
        {
            try
            {
                bool imported = EnsureTmpEssentialsImported();
                Debug.Log($"[ZMUIKitDemo] TMP Essentials ready={imported}");
                EditorApplication.Exit(imported ? 0 : 1);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(2);
            }
        }

        /// <summary>
        /// Non-destructively updates <c>Assets/ZMUIKitDemo/ZMUIKitDemo.unity</c> so regular UI nodes use the
        /// new 4-layer governance defaults (Emoji OFF, RTL Mirror OFF, Arabic Auto) while dedicated Emoji &amp;
        /// Arabic RTL showcase nodes explicitly opt in, leaving fonts, GUIDs, and button settings untouched.
        /// </summary>
        public static void SyncDemoSceneGovernanceDefaultsFromCli()
        {
            try
            {
                Scene scene = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
                if (!scene.IsValid())
                {
                    throw new InvalidOperationException($"Failed to open {DemoScenePath}.");
                }

                var emojiShowcasePaths = new HashSet<string>(StringComparer.Ordinal)
                {
                    "EmojiMixedText",
                    "ChatPreviewText",
                    "ChatZMInput/Text Area/Text",
                    "ChatZMInput/Text Area/Placeholder",
                    "ToggleEmojiButton/Label",
                    "CircleAvatar/InnerText",
                    "PillBadge/InnerText",
                    "AsymmetricCard/InnerText",
                    "Template_System/ItemLabel",
                    "Template_Chat/ItemLabel",
                    "Template_Milestone/ItemLabel",
                    "ArabicMixedText",
                    "MarqueeText",
                    "InlineChatText",
                    "HeroSummaryText",
                    "TabBerserker/Label",
                    "TabRanger/Label",
                    "TabMageLocked/Label",
                    "QualityDropdown/CaptionText",
                    "SwordSlot/SlotLabel",
                    "ShieldSlot/SlotLabel",
                    "BottomGemSlot/SlotLabel",
                    "EdgeRingSlot/SlotLabel"
                };

                ZMText[] texts = UnityEngine.Object.FindObjectsOfType<ZMText>(includeInactive: true);
                int optInEmojiCount = 0;
                int optInArabicCount = 0;

                for (int i = 0; i < texts.Length; i++)
                {
                    ZMText t = texts[i];
                    if (t == null) continue;

                    bool isEmojiButtonChild = t.GetComponentInParent<ZMEmojiButton>() != null;
                    string relName = t.transform.parent != null
                        ? $"{t.transform.parent.name}/{t.name}"
                        : t.name;
                    string grandRelName = (t.transform.parent != null && t.transform.parent.parent != null)
                        ? $"{t.transform.parent.parent.name}/{t.transform.parent.name}/{t.name}"
                        : relName;

                    bool shouldEnableEmoji = isEmojiButtonChild
                        || emojiShowcasePaths.Contains(t.name)
                        || emojiShowcasePaths.Contains(relName)
                        || emojiShowcasePaths.Contains(grandRelName);

                    bool isArabicShowcase = string.Equals(t.name, "ArabicMixedText", StringComparison.Ordinal);

                    var tSo = new SerializedObject(t);
                    tSo.FindProperty("m_EnableEmojiPreprocess").boolValue = shouldEnableEmoji;
                    tSo.FindProperty("m_EnableRtlPreprocess").boolValue = false;
                    tSo.FindProperty("m_ArabicRtlMode").enumValueIndex = isArabicShowcase
                        ? (int)ZMArabicRtlMode.ForceOn
                        : (int)ZMArabicRtlMode.Auto;
                    tSo.FindProperty("m_EnableArabicRtl").boolValue = isArabicShowcase;
                    tSo.ApplyModifiedPropertiesWithoutUndo();

                    if (!shouldEnableEmoji && !string.IsNullOrEmpty(t.text)
                        && ZMEmojiPreprocessor.ContainsPotentialEmoji(t.text))
                    {
                        t.text = StripDecorativeEmojis(t.text);
                    }
                    EditorUtility.SetDirty(t);

                    if (shouldEnableEmoji) optInEmojiCount++;
                    if (isArabicShowcase) optInArabicCount++;
                }

                ZMImage[] images = UnityEngine.Object.FindObjectsOfType<ZMImage>(includeInactive: true);
                for (int i = 0; i < images.Length; i++)
                {
                    ZMImage img = images[i];
                    if (img == null) continue;
                    var imgSo = new SerializedObject(img);
                    SerializedProperty rtlMirrorProp = imgSo.FindProperty("m_EnableRtlMirror");
                    if (rtlMirrorProp != null) rtlMirrorProp.boolValue = false;
                    imgSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(img);
                }

                ZMTooltip[] tooltips = UnityEngine.Object.FindObjectsOfType<ZMTooltip>(includeInactive: true);
                for (int i = 0; i < tooltips.Length; i++)
                {
                    tooltips[i].EnableEmojiPreprocess = true;
                    EditorUtility.SetDirty(tooltips[i]);
                }

                ZMToast[] toasts = UnityEngine.Object.FindObjectsOfType<ZMToast>(includeInactive: true);
                for (int i = 0; i < toasts.Length; i++)
                {
                    toasts[i].EnableEmojiPreprocess = true;
                    EditorUtility.SetDirty(toasts[i]);
                }

                ZMMarquee[] marquees = UnityEngine.Object.FindObjectsOfType<ZMMarquee>(includeInactive: true);
                for (int i = 0; i < marquees.Length; i++)
                {
                    var mqSo = new SerializedObject(marquees[i]);
                    SerializedProperty autoRtlProp = mqSo.FindProperty("m_AutoDetectRtl");
                    if (autoRtlProp != null) autoRtlProp.boolValue = false;
                    mqSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(marquees[i]);
                }

                EditorSceneManager.SaveScene(scene, DemoScenePath);
                AssetDatabase.SaveAssets();
                VerifyDemoSceneIntegrity();
                Debug.Log($"[ZMUIKitDemo] Synced governance defaults on {DemoScenePath}: {texts.Length} ZMText ({optInEmojiCount} Emoji opt-in, {optInArabicCount} Arabic ForceOn), {images.Length} ZMImage (RTL Mirror OFF).");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(11);
            }
        }

        private static string StripDecorativeEmojis(string text)
        {
            var sb = new StringBuilder(text.Length);
            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                if (char.IsHighSurrogate(c))
                {
                    i += (i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) ? 2 : 1;
                    continue;
                }
                if (c == '\uFE0F' || c == '\uFE0E' || c == '\u200D'
                    || (c >= 0x2600 && c <= 0x27BF))
                {
                    i++;
                    continue;
                }
                sb.Append(c);
                i++;
            }
            return sb.ToString().TrimEnd();
        }

        public static void BuildAndVerifyDemoFromCli()
        {
            try
            {
                ZM.UIKit.Editor.ZMComponentIconBinder.BindAllIcons();
                ZM.UIKit.Editor.ZMUIKitSettingsEditor.EnsureDefaultPackageSettingsAsset();
                ZMUIKitAndroidBuilder.EnsureAllCoreShadersIncluded();
                BuildInteractiveDemoScene();
                VerifyDemoSceneIntegrity();
                Debug.Log("[ZMUIKitDemo] v2.0 Demo scene, icons, settings, shaders, and fonts built and verified with 0 errors.");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(3);
            }
        }

        /// <summary>
        /// Batchmode (with GPU) visual verification helper: renders Card 8 Arabic RTL showcase into a closeup PNG.
        /// </summary>
        public static void RenderArabicCloseupFromCli()
        {
            try
            {
                EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
                Canvas canvas = UnityEngine.Object.FindObjectOfType<Canvas>();
                if (canvas != null && canvas.rootCanvas != null) canvas = canvas.rootCanvas;
                Camera cam = UnityEngine.Object.FindObjectOfType<Camera>();
                GameObject coreGrid = GameObject.Find("DashboardGrid");
                GameObject advGrid = FindInactiveByName("AdvancedGrid");
                if (coreGrid != null) coreGrid.SetActive(false);
                if (advGrid != null) advGrid.SetActive(true);

                // Switch Canvas to ScreenSpaceCamera temporarily so Camera.Render captures UI at 1920x1080
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 10f;
                cam.orthographic = true;
                cam.orthographicSize = 540f;
                cam.transform.position = new Vector3(0f, 0f, -10f);

                Canvas.ForceUpdateCanvases();
                ZMText[] texts = UnityEngine.Object.FindObjectsOfType<ZMText>(includeInactive: false);
                for (int i = 0; i < texts.Length; i++)
                {
                    texts[i].ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                }

                // Render full 1920x1080 Tab 2 and crop bottom-right Card 8 (Arabic showcase) into high-res PNG
                var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                var fullTex = new Texture2D(1920, 1080, TextureFormat.RGBA32, false);
                fullTex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                fullTex.Apply();

                // Card 8 sits in bottom-right quadrant: x in [950..1910], y in [10..530] (Unity Texture2D y=0 is bottom)
                int cropX = 950;
                int cropY = 10;
                int cropW = 960;
                int cropH = 520;
                var cropTex = new Texture2D(cropW, cropH, TextureFormat.RGBA32, false);
                cropTex.SetPixels(fullTex.GetPixels(cropX, cropY, cropW, cropH));
                cropTex.Apply();

                File.WriteAllBytes("/tmp/arabic_outline_closeup.png", cropTex.EncodeToPNG());

                // Also crop a zoomed closeup strictly around the Arabic text box (inside Card 8)
                int zoomX = 1000;
                int zoomY = 235;
                int zoomW = 860;
                int zoomH = 195;
                var zoomTex = new Texture2D(zoomW, zoomH, TextureFormat.RGBA32, false);
                zoomTex.SetPixels(fullTex.GetPixels(zoomX, zoomY, zoomW, zoomH));
                zoomTex.Apply();
                File.WriteAllBytes("/tmp/arabic_outline_zoom.png", zoomTex.EncodeToPNG());

                RenderTexture.active = prev;
                cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(fullTex);
                UnityEngine.Object.DestroyImmediate(cropTex);
                UnityEngine.Object.DestroyImmediate(zoomTex);

                Debug.Log("[ZMUIKitDemo] Rendered Arabic 2-Pass outer outline closeups to /tmp/arabic_outline_closeup.png and /tmp/arabic_outline_zoom.png");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(4);
            }
        }

        /// <summary>
        /// Batchmode (with GPU) visual verification helper: renders a side-by-side / top-bottom comparison PNG
        /// to <c>/tmp/zmtext_1pass_2pass_verify.png</c> comparing default 1-Pass Pure Outer Outline on CJK/Latin/Numbers
        /// against 2-Pass Anti-Cut Outer Outline on cursive Arabic ligatures.
        /// </summary>
        public static void RenderOutline1Pass2PassVerifyFromCli()
        {
            try
            {
                TMP_FontAsset cjkFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DemoFontAssetPath);
                TMP_FontAsset arabicFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DemoArabicFontAssetPath);
                if (cjkFont == null)
                {
                    throw new InvalidOperationException($"Missing CJK demo font at {DemoFontAssetPath}");
                }
                if (arabicFont == null)
                {
                    throw new InvalidOperationException($"Missing Arabic demo font at {DemoArabicFontAssetPath}");
                }

                // Ensure CJK font has Arabic fallback cleanly without mutating saved assets
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                var camGo = new GameObject("VerifyCamera", typeof(Camera));
                Camera cam = camGo.GetComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = ColBg;
                cam.orthographic = true;
                cam.orthographicSize = 360f;
                cam.transform.position = new Vector3(0f, 0f, -10f);

                var canvasGo = new GameObject("VerifyCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 10f;
                canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1
                    | AdditionalCanvasShaderChannels.TexCoord2
                    | AdditionalCanvasShaderChannels.TexCoord3;

                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1440f, 720f);
                scaler.matchWidthOrHeight = 0.5f;

                RectTransform root = canvasGo.GetComponent<RectTransform>();

                // Header banner
                ZMText title = CreateZMText("HeaderTitle", root, cjkFont,
                    "ZMText 纯外描边 GPU 实机特写校验：默认单 Pass (中英/数字) vs 按需双 Pass (阿语连笔防断裂)",
                    25f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.MidlineLeft);
                SetRectOffsets(title.rectTransform, new Vector2(0f, 0.87f), new Vector2(1f, 0.98f), new Vector2(40f, 0f), new Vector2(-40f, 0f));

                // Top Row Card: 1-Pass Pure Outer Outline (Default ZMTextOutlineMode.Outer)
                GameObject topCard = CreateStretchedRect("TopRow_1PassOuter", root);
                SetRectOffsets(topCard.GetComponent<RectTransform>(), new Vector2(0f, 0.46f), new Vector2(1f, 0.85f), new Vector2(40f, 0f), new Vector2(-40f, 0f));
                ZMImage topBg = topCard.AddComponent<ZMImage>();
                topBg.color = ColCardBg;
                topBg.ShapeMode = ZMShapeMode.RoundedRect;
                topBg.CornerRadii = new Vector4(18f, 18f, 18f, 18f);
                topBg.SetOutline(2f, ColAccentSky);

                ZMText topBadge = CreateZMText("TopBadge", topCard.transform, cjkFont,
                    "上半行 · 默认档位：外描边 (单Pass · 不吃字芯)  |  ZMTextOutlineMode.Outer  |  passCount = 1  |  _FaceDilate = +0.22",
                    19f, FontStyles.Bold, ColAccentSky, TextAlignmentOptions.MidlineLeft);
                SetRectOffsets(topBadge.rectTransform, new Vector2(0f, 0.74f), new Vector2(1f, 0.96f), new Vector2(28f, 0f), new Vector2(-28f, 0f));

                ZMText topSample = CreateZMText("TopSample1Pass", topCard.transform, cjkFont,
                    "ZMUIKit 商业文本 12,500 · 纯外描边字芯完整不缩水！",
                    48f, FontStyles.Normal, Color.white, TextAlignmentOptions.MidlineLeft);
                topSample.SetOutline(true, new Color(0.86f, 0.15f, 0.15f, 1f), 0.22f, ZMTextOutlineMode.Outer);
                SetRectOffsets(topSample.rectTransform, new Vector2(0f, 0.24f), new Vector2(1f, 0.74f), new Vector2(28f, 0f), new Vector2(-28f, 0f));

                ZMText topRef = CreateZMText("TopRefNoOutline", topCard.transform, cjkFont,
                    "无描边字芯参照（同字体零污染）：ZMUIKit 商业文本 12,500 · 笔画粗细完全一致 ✅",
                    21f, FontStyles.Normal, ColAccentGreen, TextAlignmentOptions.MidlineLeft);
                SetRectOffsets(topRef.rectTransform, new Vector2(0f, 0.04f), new Vector2(1f, 0.24f), new Vector2(28f, 0f), new Vector2(-28f, 0f));

                // Bottom Row Card: 2-Pass Anti-Cut Outer Outline (ZMTextOutlineMode.OuterTwoPass)
                GameObject botCard = CreateStretchedRect("BottomRow_2PassOuterArabic", root);
                SetRectOffsets(botCard.GetComponent<RectTransform>(), new Vector2(0f, 0.05f), new Vector2(1f, 0.43f), new Vector2(40f, 0f), new Vector2(-40f, 0f));
                ZMImage botBg = botCard.AddComponent<ZMImage>();
                botBg.color = ColCardBg;
                botBg.ShapeMode = ZMShapeMode.RoundedRect;
                botBg.CornerRadii = new Vector4(18f, 18f, 18f, 18f);
                botBg.SetOutline(2f, Hex("#F59E0B"));

                ZMText botBadge = CreateZMText("BottomBadge", botCard.transform, cjkFont,
                    "下半行 · 按需可选：连笔外描边 (双Pass · 阿语连笔专用)  |  ZMTextOutlineMode.OuterTwoPass  |  passCount = 2  |  笔画贯通零裂口",
                    19f, FontStyles.Bold, Hex("#FBBF24"), TextAlignmentOptions.MidlineLeft);
                SetRectOffsets(botBadge.rectTransform, new Vector2(0f, 0.74f), new Vector2(1f, 0.96f), new Vector2(28f, 0f), new Vector2(-28f, 0f));

                ZMText botSample = CreateZMText("BottomSample2PassArabic", botCard.transform, arabicFont,
                    "مرحباً بك في ZMUIKit · رصيدك +12,500 · الإسلام و السلام · اللاعب جاهز بدون خطأ",
                    40f, FontStyles.Normal, Color.white, TextAlignmentOptions.MidlineRight);
                botSample.EnableArabicRtl = true;
                botSample.characterSpacing = 0f;
                botSample.overflowMode = TextOverflowModes.Overflow;
                botSample.SetOutline(true, new Color(0.86f, 0.15f, 0.15f, 1f), 0.22f, ZMTextOutlineMode.OuterTwoPass);
                SetRectOffsets(botSample.rectTransform, new Vector2(0f, 0.24f), new Vector2(1f, 0.74f), new Vector2(28f, 0f), new Vector2(-28f, 0f));

                ZMText botMeta = CreateZMText("BottomMeta", botCard.transform, cjkFont,
                    "底层分层：Pass 1 绘制统一外扩底描边 + Pass 2 叠加完整字芯，完全消除相邻重叠连笔字符描边断裂线 ✅",
                    20f, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.MidlineLeft);
                SetRectOffsets(botMeta.rectTransform, new Vector2(0f, 0.04f), new Vector2(1f, 0.24f), new Vector2(28f, 0f), new Vector2(-28f, 0f));

                Canvas.ForceUpdateCanvases();
                topSample.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                botSample.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);

                // Runtime GPU material assertions before capture
                if (topSample.fontSharedMaterial == null || topSample.fontSharedMaterial.passCount != 1)
                {
                    throw new InvalidOperationException(
                        $"Expected 1-Pass material for Outer mode, got passCount={topSample.fontSharedMaterial?.passCount}");
                }
                if (botSample.fontSharedMaterial == null || botSample.fontSharedMaterial.passCount != 2
                    || botSample.fontSharedMaterial.shader.name != ZMMaterialPool.TmpOuter2PassShaderName)
                {
                    throw new InvalidOperationException(
                        $"Expected 2-Pass material '{ZMMaterialPool.TmpOuter2PassShaderName}' for OuterTwoPass mode, got shader={botSample.fontSharedMaterial?.shader?.name}, passCount={botSample.fontSharedMaterial?.passCount}");
                }

                var rt = new RenderTexture(1440, 720, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(1440, 720, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, 1440, 720), 0, 0);
                tex.Apply();

                File.WriteAllBytes("/tmp/zmtext_1pass_2pass_verify.png", tex.EncodeToPNG());

                RenderTexture.active = prev;
                cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);

                Debug.Log($"[ZMUIKitDemo] Rendered 1-Pass vs 2-Pass verification PNG to /tmp/zmtext_1pass_2pass_verify.png "
                    + $"(Outer: shader={topSample.fontSharedMaterial.shader.name}, passCount={topSample.fontSharedMaterial.passCount}, dilate={topSample.fontSharedMaterial.GetFloat("_FaceDilate"):0.00}; "
                    + $"OuterTwoPass: shader={botSample.fontSharedMaterial.shader.name}, passCount={botSample.fontSharedMaterial.passCount}, dilate={botSample.fontSharedMaterial.GetFloat("_FaceDilate"):0.00})");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(5);
            }
        }

        /// <summary>
        /// Batchmode (with GPU) visual capture of Demo Tab 3 (全场景扩展 v3.0) at 1920x1080 into /tmp/zmuikit_v3_demo_tab3.png.
        /// Displays live <zmbtn> inline capsules, reaction pills, marquee, sliding tab indicator + 6D radar,
        /// dual-layer SDF progress bars, adaptive flipped ZMTooltip with pointer arrow, and deduplicated ZMToast ×3.
        /// </summary>
        public static void CaptureV3Tab3ScreenshotFromCli()
        {
            try
            {
                EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
                TMP_FontAsset cjkFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DemoFontAssetPath);
                if (cjkFont != null)
                {
                    ZMTooltip.DefaultFont = cjkFont;
                    ZMToast.DefaultFont = cjkFont;
                }

                Canvas canvas = UnityEngine.Object.FindObjectOfType<Canvas>();
                if (canvas != null && canvas.rootCanvas != null) canvas = canvas.rootCanvas;
                Camera cam = UnityEngine.Object.FindObjectOfType<Camera>();
                GameObject coreGrid = FindInactiveByName("DashboardGrid");
                GameObject advGrid = FindInactiveByName("AdvancedGrid");
                GameObject extGrid = FindInactiveByName("ExtensionsGrid");
                if (coreGrid != null) coreGrid.SetActive(false);
                if (advGrid != null) advGrid.SetActive(false);
                if (extGrid != null) extGrid.SetActive(true);

                // Highlight Tab 3 header button
                GameObject tabCoreBtn = FindInactiveByName("TabCoreButton");
                GameObject tabAdvBtn = FindInactiveByName("TabAdvancedButton");
                GameObject tabExtBtn = FindInactiveByName("TabExtensionsButton");
                if (tabCoreBtn != null && tabCoreBtn.GetComponent<ZMImage>() != null) tabCoreBtn.GetComponent<ZMImage>().color = ColBtnSlate;
                if (tabAdvBtn != null && tabAdvBtn.GetComponent<ZMImage>() != null) tabAdvBtn.GetComponent<ZMImage>().color = ColBtnSlate;
                if (tabExtBtn != null && tabExtBtn.GetComponent<ZMImage>() != null) tabExtBtn.GetComponent<ZMImage>().color = ColBtnBlue;

                // Bind 1920x1080 RenderTexture FIRST so CanvasScaler computes exact 1920x1080 RectTransforms
                // BEFORE ForceMeshUpdate / SyncInlineButtonsImmediate / ZMTooltip placement!
                var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;

                // Switch Canvas to ScreenSpaceCamera for 1920x1080 GPU RenderTexture capture
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 10f;
                cam.orthographic = true;
                cam.orthographicSize = 540f;
                cam.transform.position = new Vector3(0f, 0f, -10f);

                Canvas.ForceUpdateCanvases();

                // Force-sync inline <zmbtn> chat buttons in Card 9
                GameObject chatGo = FindInactiveByName("InlineChatText");
                if (chatGo != null && chatGo.TryGetComponent<ZMText>(out ZMText chatText))
                {
                    chatText.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                    chatText.SyncInlineButtonsImmediate();
                }

                // Snap Card 10 sliding indicator to Tab 0
                GameObject tabGrpGo = FindInactiveByName("HeroTabGroup");
                if (tabGrpGo != null && tabGrpGo.TryGetComponent<ZMTabGroup>(out ZMTabGroup heroTabs))
                {
                    heroTabs.SelectIndex(0, instant: true);
                }

                // Showcase Card 11 dual-layer catch-up HP bar (Main=58%, Trailing Amber Buffer=88%)
                GameObject hpBarGo = FindInactiveByName("HpProgressBar");
                if (hpBarGo != null && hpBarGo.TryGetComponent<ZMProgressBar>(out ZMProgressBar hpBar))
                {
                    hpBar.SetValue(880f, instant: true);
                    hpBar.SetValue(580f, instant: false);
                }

                // Pop adaptive auto-flipped ZMTooltip on the Right-Edge slot in Card 12 (preferred Right -> auto-flips Left!)
                GameObject edgeRingGo = FindInactiveByName("EdgeRingSlot");
                ZMTooltip demoTooltip = UnityEngine.Object.FindObjectOfType<ZMTooltip>(includeInactive: true);
                if (edgeRingGo != null && demoTooltip != null)
                {
                    demoTooltip.ShowTooltip(
                        edgeRingGo.GetComponent<RectTransform>(),
                        "👑 破界星辰冠冕 · 传说",
                        "紧贴屏幕右侧自动翻转至左侧 ←\n暴击率 +18% · 攻击力 +420 · 点空白 0 Overdraw 关闭 ✨",
                        ZMTooltipPlacement.Right,
                        instant: true);
                }

                // Show deduplicated anti-spam ZMToast ×3 + Success toast floating cleanly at center
                ZMToast demoToast = UnityEngine.Object.FindObjectOfType<ZMToast>(includeInactive: true);
                if (demoToast != null)
                {
                    demoToast.BaseAnchorY = -58f;
                    demoToast.ClearActiveToasts();
                    demoToast.ShowToast("已申请加入炼狱副本队伍 🚀", ZMToastTone.Success, 3f);
                    demoToast.ShowToast("体力不足，请先补充体力 ⚡", ZMToastTone.Warning, 3f);
                    demoToast.ShowToast("体力不足，请先补充体力 ⚡", ZMToastTone.Warning, 3f);
                    demoToast.ShowToast("体力不足，请先补充体力 ⚡", ZMToastTone.Warning, 3f);
                }

                Canvas.ForceUpdateCanvases();
                ZMText[] texts = UnityEngine.Object.FindObjectsOfType<ZMText>(includeInactive: false);
                for (int i = 0; i < texts.Length; i++)
                {
                    texts[i].ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                }
                if (chatGo != null && chatGo.TryGetComponent<ZMText>(out ZMText chatText2))
                {
                    chatText2.SyncInlineButtonsImmediate();
                    for (int bi = 0; bi < chatText2.ActiveInlineButtonCount; bi++)
                    {
                        ZMEmojiButton b = chatText2.GetActiveInlineButton(bi);
                        RectTransform brt = b.GetComponent<RectTransform>();
                        Debug.Log($"[ZMUIKitDemo] InlineBtn[{bi}] id={b.InlineButtonId} pos={brt.anchoredPosition} size={brt.sizeDelta}");
                    }
                }

                // Force-refresh all child ZMTexts inside inline buttons too
                ZMText[] textsAfter = UnityEngine.Object.FindObjectsOfType<ZMText>(includeInactive: false);
                for (int i = 0; i < textsAfter.Length; i++)
                {
                    textsAfter[i].ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                }

                Canvas.ForceUpdateCanvases();
                cam.Render();

                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                var fullTex = new Texture2D(1920, 1080, TextureFormat.RGBA32, false);
                fullTex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                fullTex.Apply();

                File.WriteAllBytes("/tmp/zmuikit_v3_demo_tab3.png", fullTex.EncodeToPNG());

                RenderTexture.active = prev;
                cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(fullTex);

                Debug.Log("[ZMUIKitDemo] Captured 1920x1080 Demo Tab 3 screenshot to /tmp/zmuikit_v3_demo_tab3.png");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(5);
            }
        }

        private sealed class ZMInspectorCaptureWindow : EditorWindow
        {
            private readonly List<UnityEditor.Editor> m_Editors = new List<UnityEditor.Editor>(4);
            private readonly List<UnityEngine.Object> m_Targets = new List<UnityEngine.Object>(4);
            private GameObject m_TempCanvas;
            private int m_FrameCount;
            private bool m_Captured;

            public void SetupAndRun()
            {
                m_TempCanvas = new GameObject("InspectorCaptureCanvas", typeof(RectTransform), typeof(Canvas));

                // 1. ZMEmojiButton
                var emojiBtnGo = new GameObject("ZMEmojiButton", typeof(RectTransform));
                emojiBtnGo.transform.SetParent(m_TempCanvas.transform, false);
                ZMEmojiButton emojiBtn = emojiBtnGo.AddComponent<ZMEmojiButton>();
                emojiBtn.EnsureVisualChildren();
                emojiBtn.ConfigureCapsule("🚀", "立即加入", ZMEmojiButtonStyle.Primary, 18f);
                ZMEditorGUI.SetAllCardsExpanded(emojiBtn, ZMEmojiButtonEditor.CardIds, true);

                // 2. ZMProgressBar
                var barGo = new GameObject("ZMProgressBar", typeof(RectTransform));
                barGo.transform.SetParent(m_TempCanvas.transform, false);
                ZMProgressBar bar = barGo.AddComponent<ZMProgressBar>();
                bar.BufferMode = ZMProgressBufferMode.DamageCatchUp;
                bar.SetRange(650f, 1000f, instant: true);
                ZMEditorGUI.SetAllCardsExpanded(bar, ZMProgressBarEditor.CardIds, true);

                // 3. ZMTabGroup
                var tabGo = new GameObject("ZMTabGroup", typeof(RectTransform));
                tabGo.transform.SetParent(m_TempCanvas.transform, false);
                ZMTabGroup tabGroup = tabGo.AddComponent<ZMTabGroup>();
                var indGo = new GameObject("SlidingIndicator", typeof(RectTransform));
                indGo.transform.SetParent(tabGo.transform, false);
                tabGroup.Indicator = indGo.GetComponent<RectTransform>();
                ZMEditorGUI.SetAllCardsExpanded(tabGroup, ZMTabGroupEditor.CardIds, true);

                // 4. ZMPolygonImage
                var polyGo = new GameObject("ZMPolygonImage", typeof(RectTransform));
                polyGo.transform.SetParent(m_TempCanvas.transform, false);
                ZMPolygonImage poly = polyGo.AddComponent<ZMPolygonImage>();
                ZMEditorGUI.SetAllCardsExpanded(poly, ZMPolygonImageEditor.CardIds, true);

                m_Targets.Add(emojiBtn);
                m_Targets.Add(bar);
                m_Targets.Add(tabGroup);
                m_Targets.Add(poly);

                for (int i = 0; i < m_Targets.Count; i++)
                {
                    m_Editors.Add(UnityEditor.Editor.CreateEditor(m_Targets[i]));
                }

                EditorApplication.update -= OnEditorTick;
                EditorApplication.update += OnEditorTick;
            }

            private void OnGUI()
            {
                Color bg = EditorGUIUtility.isProSkin
                    ? new Color(0.22f, 0.22f, 0.22f, 1f)
                    : new Color(0.76f, 0.76f, 0.76f, 1f);
                EditorGUI.DrawRect(new Rect(0f, 0f, position.width, position.height), bg);

                float pad = 10f;
                float gap = 10f;
                float colW = Mathf.Floor((position.width - pad * 2f - gap * 3f) / 4f);

                for (int i = 0; i < m_Editors.Count; i++)
                {
                    Rect colRect = new Rect(pad + i * (colW + gap), pad, colW, position.height - pad * 2f);
                    EditorGUI.DrawRect(colRect, new Color(0.235f, 0.235f, 0.235f, 1f));
                    GUILayout.BeginArea(colRect);
                    EditorGUIUtility.labelWidth = 148f;
                    EditorGUIUtility.wideMode = true;
                    EditorGUILayout.InspectorTitlebar(true, m_Targets[i], expandable: false);
                    GUILayout.BeginVertical(new GUIStyle { padding = new RectOffset(6, 6, 4, 6) });
                    if (m_Editors[i] != null)
                    {
                        m_Editors[i].OnInspectorGUI();
                    }
                    GUILayout.EndVertical();
                    GUILayout.EndArea();
                }
            }

            private void OnEditorTick()
            {
                if (m_Captured) return;
                m_FrameCount++;
                Repaint();

                if (m_FrameCount < 8) return;
                m_Captured = true;
                EditorApplication.update -= OnEditorTick;

                try
                {
                    GrabWindowPixels("/tmp/zmuikit_v3_inspectors.png");
                    Cleanup();
                    Debug.Log("[ZMUIKitDemo] Captured ProSkin native IMGUI Inspectors to /tmp/zmuikit_v3_inspectors.png");
                    EditorApplication.Exit(0);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                    Cleanup();
                    EditorApplication.Exit(6);
                }
            }

            private void GrabWindowPixels(string outputPath)
            {
                FieldInfo parentField = typeof(EditorWindow).GetField("m_Parent", BindingFlags.Instance | BindingFlags.NonPublic);
                object hostView = parentField?.GetValue(this);
                if (hostView == null)
                {
                    throw new InvalidOperationException("EditorWindow.m_Parent (GUIView) is null.");
                }

                Type guiViewType = hostView.GetType();
                MethodInfo grabMethod = null;
                while (guiViewType != null && grabMethod == null)
                {
                    grabMethod = guiViewType.GetMethod("GrabPixels", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    guiViewType = guiViewType.BaseType;
                }
                if (grabMethod == null)
                {
                    throw new InvalidOperationException("GUIView.GrabPixels method not found.");
                }

                int w = Mathf.RoundToInt(position.width);
                int h = Mathf.RoundToInt(position.height);
                var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
                rt.Create();
                try
                {
                    grabMethod.Invoke(hostView, new object[] { rt, new Rect(0f, 0f, w, h) });
                    RenderTexture prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;

                    // Flip vertically if RenderTexture grabbed upside-down (OpenGL/Metal GUIView convention)
                    Color[] pixels = tex.GetPixels();
                    Color[] flipped = new Color[pixels.Length];
                    for (int y = 0; y < h; y++)
                    {
                        Array.Copy(pixels, y * w, flipped, (h - 1 - y) * w, w);
                    }
                    tex.SetPixels(flipped);
                    tex.Apply();

                    File.WriteAllBytes(outputPath, tex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(tex);
                }
                finally
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }
            }

            private void Cleanup()
            {
                for (int i = 0; i < m_Editors.Count; i++)
                {
                    if (m_Editors[i] != null) UnityEngine.Object.DestroyImmediate(m_Editors[i]);
                }
                m_Editors.Clear();
                if (m_TempCanvas != null) UnityEngine.Object.DestroyImmediate(m_TempCanvas);
                Close();
            }
        }

        /// <summary>
        /// Captures 4 real Unity 2022.3 Dark ProSkin Inspector panels side-by-side via GUIView.GrabPixels
        /// into /tmp/zmuikit_v3_inspectors.png.
        /// </summary>
        public static void CaptureV3InspectorsScreenshotFromCli()
        {
            try
            {
                ZMComponentIconBinder.BindAllIcons();
                var win = ScriptableObject.CreateInstance<ZMInspectorCaptureWindow>();
                win.titleContent = new GUIContent("ZMUIKit v3.0 Inspectors");
                win.position = new Rect(40f, 40f, 1760f, 980f);
                win.ShowPopup();
                win.SetupAndRun();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(7);
            }
        }

        /// <summary>
        /// Batchmode (with GPU) visual capture of Demo Tab 3 Capstone Showcase at 1920x1080 into /tmp/zmuikit_capstone_demo.png:
        /// displays an actively expanded ZMDropdown (isolated Sub-Canvas with crisp single-pass SDF rounded corners)
        /// alongside the interactive SDF Slider with circular Handle, dual-layer catch-up HP bar, and all Tab 3 modules.
        /// </summary>
        public static void CaptureCapstoneDemoScreenshotFromCli()
        {
            try
            {
                EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
                TMP_FontAsset cjkFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DemoFontAssetPath);
                if (cjkFont != null)
                {
                    ZMTooltip.DefaultFont = cjkFont;
                    ZMToast.DefaultFont = cjkFont;
                }

                Canvas canvas = UnityEngine.Object.FindObjectOfType<Canvas>();
                if (canvas != null && canvas.rootCanvas != null) canvas = canvas.rootCanvas;
                Camera cam = UnityEngine.Object.FindObjectOfType<Camera>();
                GameObject coreGrid = FindInactiveByName("DashboardGrid");
                GameObject advGrid = FindInactiveByName("AdvancedGrid");
                GameObject extGrid = FindInactiveByName("ExtensionsGrid");
                if (coreGrid != null) coreGrid.SetActive(false);
                if (advGrid != null) advGrid.SetActive(false);
                if (extGrid != null) extGrid.SetActive(true);

                GameObject tabCoreBtn = FindInactiveByName("TabCoreButton");
                GameObject tabAdvBtn = FindInactiveByName("TabAdvancedButton");
                GameObject tabExtBtn = FindInactiveByName("TabExtensionsButton");
                if (tabCoreBtn != null && tabCoreBtn.GetComponent<ZMImage>() != null) tabCoreBtn.GetComponent<ZMImage>().color = ColBtnSlate;
                if (tabAdvBtn != null && tabAdvBtn.GetComponent<ZMImage>() != null) tabAdvBtn.GetComponent<ZMImage>().color = ColBtnSlate;
                if (tabExtBtn != null && tabExtBtn.GetComponent<ZMImage>() != null) tabExtBtn.GetComponent<ZMImage>().color = ColBtnBlue;

                var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;

                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 10f;
                cam.orthographic = true;
                cam.orthographicSize = 540f;
                cam.transform.position = new Vector3(0f, 0f, -10f);

                Canvas.ForceUpdateCanvases();

                // Force-sync inline <zmbtn> chat buttons in Card 9
                GameObject chatGo = FindInactiveByName("InlineChatText");
                if (chatGo != null && chatGo.TryGetComponent<ZMText>(out ZMText chatText))
                {
                    chatText.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                    chatText.SyncInlineButtonsImmediate();
                }

                // Snap Card 10 sliding indicator to Tab 0
                GameObject tabGrpGo = FindInactiveByName("HeroTabGroup");
                if (tabGrpGo != null && tabGrpGo.TryGetComponent<ZMTabGroup>(out ZMTabGroup heroTabs))
                {
                    heroTabs.SelectIndex(0, instant: true);
                }

                // Card 11: dual-layer catch-up HP bar (Main=58%, Trailing Amber Buffer=86%)
                GameObject hpBarGo = FindInactiveByName("HpProgressBar");
                if (hpBarGo != null && hpBarGo.TryGetComponent<ZMProgressBar>(out ZMProgressBar hpBar))
                {
                    hpBar.SetValue(860f, instant: true);
                    hpBar.SetValue(580f, instant: false);
                }

                // Card 11: SDF Slider at 72% with visible circular handle
                GameObject sliderGo = FindInactiveByName("VolumeSdfSlider");
                if (sliderGo != null && sliderGo.TryGetComponent<ZMProgressBar>(out ZMProgressBar volSlider))
                {
                    volSlider.SetValue(72f, instant: true);
                }

                // Card 11: Expand ZMDropdown live in its isolated Sub-Canvas!
                GameObject ddGo = FindInactiveByName("QualityDropdown");
                if (ddGo != null && ddGo.TryGetComponent<ZMDropdown>(out ZMDropdown qualityDropdown))
                {
                    qualityDropdown.SetValueWithoutNotify(0);
                    qualityDropdown.Show(instant: true);
                }

                // Card 12: Adaptive auto-flipped ZMTooltip on Right-Edge slot (no overlap with Card 11 dropdown)
                GameObject edgeRingGo = FindInactiveByName("EdgeRingSlot");
                ZMTooltip demoTooltip = UnityEngine.Object.FindObjectOfType<ZMTooltip>(includeInactive: true);
                if (edgeRingGo != null && demoTooltip != null)
                {
                    demoTooltip.ShowTooltip(
                        edgeRingGo.GetComponent<RectTransform>(),
                        "👑 破界星辰冠冕 · 传说",
                        "紧贴屏幕右侧自动翻转至左侧 ←\n暴击率 +18% · 攻击力 +420 ✨",
                        ZMTooltipPlacement.Right,
                        instant: true);
                }

                Canvas.ForceUpdateCanvases();
                ZMText[] texts = UnityEngine.Object.FindObjectsOfType<ZMText>(includeInactive: false);
                for (int i = 0; i < texts.Length; i++)
                {
                    texts[i].ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                }
                if (chatGo != null && chatGo.TryGetComponent<ZMText>(out ZMText chatText2))
                {
                    chatText2.SyncInlineButtonsImmediate();
                }
                ZMText[] textsAfter = UnityEngine.Object.FindObjectsOfType<ZMText>(includeInactive: false);
                for (int i = 0; i < textsAfter.Length; i++)
                {
                    textsAfter[i].ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                }

                Canvas.ForceUpdateCanvases();
                cam.Render();

                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                var fullTex = new Texture2D(1920, 1080, TextureFormat.RGBA32, false);
                fullTex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                fullTex.Apply();

                File.WriteAllBytes("/tmp/zmuikit_capstone_demo.png", fullTex.EncodeToPNG());

                RenderTexture.active = prev;
                cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(fullTex);

                Debug.Log("[ZMUIKitDemo] Captured 1920x1080 Capstone Demo screenshot to /tmp/zmuikit_capstone_demo.png");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(8);
            }
        }

        private sealed class ZMCapstoneInspectorCaptureWindow : EditorWindow
        {
            private readonly List<UnityEditor.Editor> m_Editors = new List<UnityEditor.Editor>(2);
            private readonly List<UnityEngine.Object> m_Targets = new List<UnityEngine.Object>(2);
            private ZMUIBindHelperWindow m_BindHelper;
            private GameObject m_TempCanvas;
            private int m_FrameCount;
            private bool m_Captured;

            public void SetupAndRun()
            {
                m_TempCanvas = new GameObject("CapstoneInspectorCanvas", typeof(RectTransform), typeof(Canvas));

                // Column 1: ZMDropdown Inspector (with new ZMDropdown.png icon)
                var ddGo = new GameObject("QualityDropdown", typeof(RectTransform));
                ddGo.transform.SetParent(m_TempCanvas.transform, false);
                ZMImage ddBg = ddGo.AddComponent<ZMImage>();
                var capGo = new GameObject("CaptionText", typeof(RectTransform));
                capGo.transform.SetParent(ddGo.transform, false);
                ZMText capTxt = capGo.AddComponent<ZMText>();
                var arrowGo = new GameObject("Arrow", typeof(RectTransform));
                arrowGo.transform.SetParent(ddGo.transform, false);
                ZMDropdown dd = ddGo.AddComponent<ZMDropdown>();
                dd.targetGraphic = ddBg;
                dd.BackgroundImage = ddBg;
                dd.CaptionText = capTxt;
                dd.ArrowRect = arrowGo.GetComponent<RectTransform>();
                dd.SetOptions(new[] { "🔥 极高画质 (60帧)", "⚡ 竞技高刷 (120帧)", "💚 节能省电 (30帧)" }, 0, false);
                ZMEditorGUI.SetAllCardsExpanded(dd, ZMDropdownEditor.CardIds, true);

                // Column 2: Upgraded ZMProgressBar Inspector with Slider Drag card expanded
                var barGo = new GameObject("VolumeSdfSlider", typeof(RectTransform));
                barGo.transform.SetParent(m_TempCanvas.transform, false);
                ZMImage barBg = barGo.AddComponent<ZMImage>();
                var fillGo = new GameObject("MainFill", typeof(RectTransform));
                fillGo.transform.SetParent(barGo.transform, false);
                ZMImage barFill = fillGo.AddComponent<ZMImage>();
                var handleGo = new GameObject("Handle", typeof(RectTransform));
                handleGo.transform.SetParent(barGo.transform, false);
                var valTxtGo = new GameObject("ValueText", typeof(RectTransform));
                valTxtGo.transform.SetParent(barGo.transform, false);
                ZMText barTxt = valTxtGo.AddComponent<ZMText>();
                ZMProgressBar bar = barGo.AddComponent<ZMProgressBar>();
                bar.BackgroundImage = barBg;
                bar.FillImage = barFill;
                bar.HandleRect = handleGo.GetComponent<RectTransform>();
                bar.ValueText = barTxt;
                bar.InteractableDrag = true;
                bar.WholeNumbers = true;
                bar.BufferMode = ZMProgressBufferMode.None;
                bar.TextFormat = ZMProgressTextFormat.Percent;
                bar.SetRange(72f, 100f, instant: true, minValue: 0f);
                ZMEditorGUI.SetAllCardsExpanded(bar, ZMProgressBarEditor.CardIds, true);

                // Column 3: ZMUIBindHelperWindow scanning a sample window root
                var sampleWin = new GameObject("SettingsWindow", typeof(RectTransform));
                sampleWin.transform.SetParent(m_TempCanvas.transform, false);
                var n1 = new GameObject("[ZMText]Title", typeof(RectTransform), typeof(ZMText));
                n1.transform.SetParent(sampleWin.transform, false);
                var n2 = new GameObject("[ZMDropdown]Quality", typeof(RectTransform), typeof(ZMDropdown));
                n2.transform.SetParent(sampleWin.transform, false);
                var n3 = new GameObject("[ZMBar]Volume", typeof(RectTransform), typeof(ZMProgressBar));
                n3.transform.SetParent(sampleWin.transform, false);
                var n4 = new GameObject("[ZMBtn]Confirm", typeof(RectTransform), typeof(ZMButton));
                n4.transform.SetParent(sampleWin.transform, false);
                var n5 = new GameObject("CancelBtn", typeof(RectTransform), typeof(ZMButton));
                n5.transform.SetParent(sampleWin.transform, false);

                m_BindHelper = ScriptableObject.CreateInstance<ZMUIBindHelperWindow>();
                m_BindHelper.SetTargetRoot(sampleWin);

                m_Targets.Add(dd);
                m_Targets.Add(bar);
                for (int i = 0; i < m_Targets.Count; i++)
                {
                    m_Editors.Add(UnityEditor.Editor.CreateEditor(m_Targets[i]));
                }

                EditorApplication.update -= OnEditorTick;
                EditorApplication.update += OnEditorTick;
            }

            private void OnGUI()
            {
                Color bg = EditorGUIUtility.isProSkin
                    ? new Color(0.22f, 0.22f, 0.22f, 1f)
                    : new Color(0.76f, 0.76f, 0.76f, 1f);
                EditorGUI.DrawRect(new Rect(0f, 0f, position.width, position.height), bg);

                float pad = 10f;
                float gap = 10f;
                float totalW = position.width - pad * 2f - gap * 2f;
                float col1W = Mathf.Floor(totalW * 0.31f);
                float col2W = Mathf.Floor(totalW * 0.31f);
                float col3W = totalW - col1W - col2W;

                float[] widths = { col1W, col2W, col3W };
                float cursorX = pad;

                for (int i = 0; i < 2; i++)
                {
                    Rect colRect = new Rect(cursorX, pad, widths[i], position.height - pad * 2f);
                    EditorGUI.DrawRect(colRect, new Color(0.235f, 0.235f, 0.235f, 1f));
                    GUILayout.BeginArea(colRect);
                    EditorGUIUtility.labelWidth = 152f;
                    EditorGUIUtility.wideMode = true;
                    EditorGUILayout.InspectorTitlebar(true, m_Targets[i], expandable: false);
                    GUILayout.BeginVertical(new GUIStyle { padding = new RectOffset(6, 6, 4, 6) });
                    if (m_Editors[i] != null) m_Editors[i].OnInspectorGUI();
                    GUILayout.EndVertical();
                    GUILayout.EndArea();
                    cursorX += widths[i] + gap;
                }

                // Column 3: ZMUIBindHelperWindow embedded panel
                Rect col3Rect = new Rect(cursorX, pad, widths[2], position.height - pad * 2f);
                EditorGUI.DrawRect(col3Rect, new Color(0.235f, 0.235f, 0.235f, 1f));
                GUILayout.BeginArea(col3Rect);
                EditorGUIUtility.labelWidth = 175f;
                EditorGUIUtility.wideMode = true;
                GUILayout.BeginVertical(new GUIStyle { padding = new RectOffset(8, 8, 6, 6) });
                if (m_BindHelper != null) m_BindHelper.DrawEmbeddedContent();
                GUILayout.EndVertical();
                GUILayout.EndArea();
            }

            private void OnEditorTick()
            {
                if (m_Captured) return;
                m_FrameCount++;
                Repaint();
                if (m_FrameCount < 8) return;

                m_Captured = true;
                EditorApplication.update -= OnEditorTick;

                try
                {
                    GrabWindowPixels("/tmp/zmuikit_capstone_inspector.png");
                    Cleanup();
                    Debug.Log("[ZMUIKitDemo] Captured Capstone ProSkin Inspectors + Binding Helper to /tmp/zmuikit_capstone_inspector.png");
                    EditorApplication.Exit(0);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                    Cleanup();
                    EditorApplication.Exit(9);
                }
            }

            private void GrabWindowPixels(string outputPath)
            {
                FieldInfo parentField = typeof(EditorWindow).GetField("m_Parent", BindingFlags.Instance | BindingFlags.NonPublic);
                object hostView = parentField?.GetValue(this);
                if (hostView == null) throw new InvalidOperationException("EditorWindow.m_Parent (GUIView) is null.");

                Type guiViewType = hostView.GetType();
                MethodInfo grabMethod = null;
                while (guiViewType != null && grabMethod == null)
                {
                    grabMethod = guiViewType.GetMethod("GrabPixels", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    guiViewType = guiViewType.BaseType;
                }
                if (grabMethod == null) throw new InvalidOperationException("GUIView.GrabPixels method not found.");

                int w = Mathf.RoundToInt(position.width);
                int h = Mathf.RoundToInt(position.height);
                var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
                rt.Create();
                try
                {
                    grabMethod.Invoke(hostView, new object[] { rt, new Rect(0f, 0f, w, h) });
                    RenderTexture prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;

                    Color[] pixels = tex.GetPixels();
                    Color[] flipped = new Color[pixels.Length];
                    for (int y = 0; y < h; y++)
                    {
                        Array.Copy(pixels, y * w, flipped, (h - 1 - y) * w, w);
                    }
                    tex.SetPixels(flipped);
                    tex.Apply();

                    File.WriteAllBytes(outputPath, tex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(tex);
                }
                finally
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }
            }

            private void Cleanup()
            {
                for (int i = 0; i < m_Editors.Count; i++)
                {
                    if (m_Editors[i] != null) UnityEngine.Object.DestroyImmediate(m_Editors[i]);
                }
                m_Editors.Clear();
                if (m_BindHelper != null) UnityEngine.Object.DestroyImmediate(m_BindHelper);
                if (m_TempCanvas != null) UnityEngine.Object.DestroyImmediate(m_TempCanvas);
                Close();
            }
        }

        /// <summary>
        /// Captures ZMDropdown Inspector (with new icon), upgraded ZMProgressBar Slider Inspector,
        /// and ZMUIBindHelperWindow side-by-side via native GUIView.GrabPixels into /tmp/zmuikit_capstone_inspector.png.
        /// </summary>
        public static void CaptureCapstoneInspectorsFromCli()
        {
            try
            {
                ZMComponentIconBinder.BindAllIcons();
                var win = ScriptableObject.CreateInstance<ZMCapstoneInspectorCaptureWindow>();
                win.titleContent = new GUIContent("ZMUIKit Capstone Inspectors & Binding Helper");
                win.position = new Rect(40f, 40f, 1780f, 1020f);
                win.ShowPopup();
                win.SetupAndRun();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(10);
            }
        }

        private static GameObject FindInactiveByName(string name)
        {
            Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == name && all[i].gameObject.scene.IsValid())
                {
                    return all[i].gameObject;
                }
            }
            return null;
        }

        public static bool EnsureTmpEssentialsImported()
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset") != null)
            {
                return true;
            }

            string packageCacheRoot = Path.GetFullPath("Library/PackageCache");
            if (!Directory.Exists(packageCacheRoot))
            {
                Debug.LogError("[ZMUIKitDemo] Library/PackageCache not found.");
                return false;
            }

            string[] dirs = Directory.GetDirectories(packageCacheRoot, "com.unity.textmeshpro*");
            for (int i = 0; i < dirs.Length; i++)
            {
                string pkg = Path.Combine(dirs[i], "Package Resources", "TMP Essential Resources.unitypackage");
                if (File.Exists(pkg))
                {
                    AssetDatabase.ImportPackage(pkg, interactive: false);
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    return AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset") != null;
                }
            }

            Debug.LogError("[ZMUIKitDemo] Could not locate TMP Essential Resources.unitypackage.");
            return false;
        }

        public static void BuildInteractiveDemoScene()
        {
            EnsureTmpEssentialsImported();
            TMP_FontAsset arabicFont = BuildOrLoadArabicFontAsset();
            TMP_FontAsset cjkFont = BuildOrLoadCjkFontAsset(arabicFont);
            CleanDefaultFontMaterials(cjkFont, arabicFont);
            RegisterFallbackFontsInTmpSettings(cjkFont, arabicFont);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Re-load font asset AFTER NewScene (NewScene runs UnloadUnusedAssets which can unload unreferenced loaded assets!)
            cjkFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DemoFontAssetPath);
            if (cjkFont == null || cjkFont.material == null)
            {
                throw new InvalidOperationException("Failed to load ZMUIKitDemo_CJK_SDF after NewScene.");
            }

            // 1. Main Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ColBg;
            cam.orthographic = true;
            camGo.AddComponent<AudioListener>();

            // 2. 唯一 EventSystem（挂载 ZMEventSystemInputAdapter 兼容 Legacy / New Input System / Both）
            var esGo = new GameObject("EventSystem");
            ZMEventSystemInputAdapter.EnsureEventSystemInputModule(esGo);

            // 3. 根 Canvas (1920x1080 Scale With Screen Size, Match = 0.5)
            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.layer = 5;
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            ZMVertexChannelPacker.EnsureCanvasChannels(canvas);
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            GameObject bgGo = CreateStretchedRect("Backdrop", canvasGo.transform);
            ZMImage bgImg = bgGo.AddComponent<ZMImage>();
            bgImg.color = ColBg;
            bgImg.raycastTarget = false;

            // 4. SafeArea 容器
            GameObject safeRoot = CreateStretchedRect("SafeAreaRoot", canvasGo.transform);
            ZMSafeArea safeArea = safeRoot.AddComponent<ZMSafeArea>();
            safeArea.MaxAspectRatio = 2.2f;

            ZMUIKitDemoController controller = safeRoot.AddComponent<ZMUIKitDemoController>();
            var so = new SerializedObject(controller);
            so.FindProperty("m_DemoCjkFont").objectReferenceValue = cjkFont;

            // 5. 顶部标题栏 + 双页签切换按钮 + 退出按钮
            GameObject headerGo = CreateAnchoredRect("HeaderBar", safeRoot.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -20f), new Vector2(-64f, 104f));
            ZMImage headerBg = headerGo.AddComponent<ZMImage>();
            headerBg.color = ColCardBg;
            headerBg.ShapeMode = ZMShapeMode.RoundedRect;
            headerBg.SetCornerRadii(14f);
            headerBg.SetOutline(1.5f, ColCardBorder);
            headerBg.raycastTarget = false;

            ZMText titleText = CreateZMText("Title", headerGo.transform, cjkFont,
                "ZMUIKit v3.0 商业级 UI 工具包 Demo", 31f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
            SetRectOffsets(titleText.rectTransform, new Vector2(0f, 0.45f), new Vector2(1f, 1f), new Vector2(28f, 4f), new Vector2(-920f, -10f));

            ZMText subtitleText = CreateZMText("Subtitle", headerGo.transform, cjkFont,
                "三大页签全场景演示 · 顶部菜单 ZM -> ZMUIKit -> 全局显示实时点击热区 持久化显示实时交互热区",
                16.5f, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Left);
            SetRectOffsets(subtitleText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.48f), new Vector2(28f, 10f), new Vector2(-920f, -2f));

            ZMButton hitboxBtn = CreateActionButton("ToggleHitboxOverlayButton", headerGo.transform, cjkFont, "实时热区", ColBtnSlate, 18f);
            RectTransform hitboxRt = hitboxBtn.GetComponent<RectTransform>();
            hitboxRt.anchorMin = new Vector2(1f, 0.5f);
            hitboxRt.anchorMax = new Vector2(1f, 0.5f);
            hitboxRt.pivot = new Vector2(0.5f, 0.5f);
            hitboxRt.anchoredPosition = new Vector2(-822f, 0f);
            hitboxRt.sizeDelta = new Vector2(148f, 52f);
            SetButtonCooldown(hitboxBtn, 0f);

            ZMButton tabCoreBtn = CreateActionButton("TabCoreButton", headerGo.transform, cjkFont, "核心底座 (v1.0)", ColBtnBlue, 18f);
            RectTransform tabCoreRt = tabCoreBtn.GetComponent<RectTransform>();
            tabCoreRt.anchorMin = new Vector2(1f, 0.5f);
            tabCoreRt.anchorMax = new Vector2(1f, 0.5f);
            tabCoreRt.pivot = new Vector2(0.5f, 0.5f);
            tabCoreRt.anchoredPosition = new Vector2(-651f, 0f);
            tabCoreRt.sizeDelta = new Vector2(174f, 52f);
            SetButtonCooldown(tabCoreBtn, 0f);

            ZMButton tabAdvBtn = CreateActionButton("TabAdvancedButton", headerGo.transform, cjkFont, "商业进阶 (v2.0)", ColBtnSlate, 18f);
            RectTransform tabAdvRt = tabAdvBtn.GetComponent<RectTransform>();
            tabAdvRt.anchorMin = new Vector2(1f, 0.5f);
            tabAdvRt.anchorMax = new Vector2(1f, 0.5f);
            tabAdvRt.pivot = new Vector2(0.5f, 0.5f);
            tabAdvRt.anchoredPosition = new Vector2(-465f, 0f);
            tabAdvRt.sizeDelta = new Vector2(174f, 52f);
            SetButtonCooldown(tabAdvBtn, 0f);

            ZMButton tabExtBtn = CreateActionButton("TabExtensionsButton", headerGo.transform, cjkFont, "全场景扩展 (v3.0)", ColBtnSlate, 18f);
            RectTransform tabExtRt = tabExtBtn.GetComponent<RectTransform>();
            tabExtRt.anchorMin = new Vector2(1f, 0.5f);
            tabExtRt.anchorMax = new Vector2(1f, 0.5f);
            tabExtRt.pivot = new Vector2(0.5f, 0.5f);
            tabExtRt.anchoredPosition = new Vector2(-262f, 0f);
            tabExtRt.sizeDelta = new Vector2(208f, 52f);
            SetButtonCooldown(tabExtBtn, 0f);

            ZMButton exitBtn = CreateActionButton("ExitDemoButton", headerGo.transform, cjkFont, "退出 Demo", ColBtnRed, 18f);
            RectTransform exitRt = exitBtn.GetComponent<RectTransform>();
            exitRt.anchorMin = new Vector2(1f, 0.5f);
            exitRt.anchorMax = new Vector2(1f, 0.5f);
            exitRt.pivot = new Vector2(0.5f, 0.5f);
            exitRt.anchoredPosition = new Vector2(-83f, 0f);
            exitRt.sizeDelta = new Vector2(126f, 52f);
            SetButtonCooldown(exitBtn, 0f);

            so.FindProperty("m_ToggleHitboxOverlayButton").objectReferenceValue = hitboxBtn;
            so.FindProperty("m_ToggleHitboxOverlayBg").objectReferenceValue = hitboxBtn.GetComponent<ZMImage>();
            so.FindProperty("m_ToggleHitboxOverlayLabel").objectReferenceValue = hitboxBtn.GetComponentInChildren<ZMText>();
            so.FindProperty("m_TabCoreButton").objectReferenceValue = tabCoreBtn;
            so.FindProperty("m_TabAdvancedButton").objectReferenceValue = tabAdvBtn;
            so.FindProperty("m_TabExtensionsButton").objectReferenceValue = tabExtBtn;
            so.FindProperty("m_TabCoreBg").objectReferenceValue = tabCoreBtn.GetComponent<ZMImage>();
            so.FindProperty("m_TabAdvancedBg").objectReferenceValue = tabAdvBtn.GetComponent<ZMImage>();
            so.FindProperty("m_TabExtensionsBg").objectReferenceValue = tabExtBtn.GetComponent<ZMImage>();
            so.FindProperty("m_ExitDemoButton").objectReferenceValue = exitBtn;

            // 6. Tab 1：核心底座 2×2 仪表盘容器
            GameObject coreGrid = CreateStretchedRect("DashboardGrid", safeRoot.transform);
            RectTransform coreRt = coreGrid.GetComponent<RectTransform>();
            coreRt.offsetMin = new Vector2(32f, 24f);
            coreRt.offsetMax = new Vector2(-32f, -142f);

            RectTransform card1 = CreateCard("Card1_ZMText", coreGrid.transform, new Vector2(0f, 0.512f), new Vector2(0.493f, 1f));
            RectTransform card2 = CreateCard("Card2_ZMButton", coreGrid.transform, new Vector2(0.507f, 0.512f), new Vector2(1f, 1f));
            RectTransform card3 = CreateCard("Card3_ZMImageSDF", coreGrid.transform, new Vector2(0f, 0f), new Vector2(0.493f, 0.488f));
            RectTransform card4 = CreateCard("Card4_ZMInputEmoji", coreGrid.transform, new Vector2(0.507f, 0f), new Vector2(1f, 0.488f));

            BuildCard1(card1, cjkFont, so);
            BuildCard2(card2, cjkFont, so);
            BuildCard3(card3, cjkFont, so);
            BuildCard4(card4, cjkFont, so);

            // 7. Tab 2：商业进阶 v2.0 2×2 仪表盘容器（默认隐藏）
            GameObject advGrid = CreateStretchedRect("AdvancedGrid", safeRoot.transform);
            RectTransform advRt = advGrid.GetComponent<RectTransform>();
            advRt.offsetMin = new Vector2(32f, 24f);
            advRt.offsetMax = new Vector2(-32f, -142f);

            RectTransform card5 = CreateCard("Card5_ZMLoopScrollView", advGrid.transform, new Vector2(0f, 0.512f), new Vector2(0.493f, 1f));
            RectTransform card6 = CreateCard("Card6_ZMRedDot", advGrid.transform, new Vector2(0.507f, 0.512f), new Vector2(1f, 1f));
            RectTransform card7 = CreateCard("Card7_ZMGuideMask", advGrid.transform, new Vector2(0f, 0f), new Vector2(0.493f, 0.488f));
            RectTransform card8 = CreateCard("Card8_ArabicRtlOutline", advGrid.transform, new Vector2(0.507f, 0f), new Vector2(1f, 0.488f));

            BuildCard5_ZMLoopScrollView(card5, cjkFont, so);
            BuildCard6_ZMRedDot(card6, cjkFont, so);
            BuildCard7_ZMGuideMask(card7, cjkFont, so);
            BuildCard8_ArabicRtlOutline(card8, cjkFont, so);

            // 8. Tab 3：全场景扩展 v3.0 2×2 仪表盘容器（默认隐藏）
            GameObject extGrid = CreateStretchedRect("ExtensionsGrid", safeRoot.transform);
            RectTransform extRt = extGrid.GetComponent<RectTransform>();
            extRt.offsetMin = new Vector2(32f, 24f);
            extRt.offsetMax = new Vector2(-32f, -142f);

            RectTransform card9 = CreateCard("Card9_ZMEmojiButtonChat", extGrid.transform, new Vector2(0f, 0.512f), new Vector2(0.493f, 1f));
            RectTransform card10 = CreateCard("Card10_TabGroupRadar", extGrid.transform, new Vector2(0.507f, 0.512f), new Vector2(1f, 1f));
            RectTransform card11 = CreateCard("Card11_ZMProgressBar", extGrid.transform, new Vector2(0f, 0f), new Vector2(0.493f, 0.488f));
            RectTransform card12 = CreateCard("Card12_TooltipToast", extGrid.transform, new Vector2(0.507f, 0f), new Vector2(1f, 0.488f));

            // 9. 全屏单 Pass SDF 新手引导遮罩层（挂载于根 Canvas 下、SafeAreaRoot 之后，确保刘海与超宽屏全屏遮盖零漏边）
            GameObject guideOverlayGo = CreateStretchedRect("ZMGuideMaskOverlay", canvasGo.transform);
            ZMGuideMask guideMask = guideOverlayGo.AddComponent<ZMGuideMask>();
            guideMask.color = new Color(0.02f, 0.04f, 0.09f, 0.78f);
            guideMask.Feather = 8f;
            guideOverlayGo.SetActive(false);

            GameObject tooltipHostGo = CreateStretchedRect("ZMTooltipHost", safeRoot.transform);
            Canvas tooltipSubCanvas = tooltipHostGo.AddComponent<Canvas>();
            tooltipSubCanvas.overrideSorting = true;
            tooltipSubCanvas.sortingOrder = ZMTooltip.DefaultSubCanvasSortingOrder;
            ZMVertexChannelPacker.EnsureCanvasChannels(tooltipSubCanvas);
            tooltipHostGo.AddComponent<GraphicRaycaster>();
            ZMTooltip demoTooltip = tooltipHostGo.AddComponent<ZMTooltip>();
            demoTooltip.EnableEmojiPreprocess = true;
            tooltipHostGo.SetActive(false);

            GameObject toastHostGo = CreateStretchedRect("ZMToastHost", safeRoot.transform);
            Canvas toastSubCanvas = toastHostGo.AddComponent<Canvas>();
            toastSubCanvas.overrideSorting = true;
            toastSubCanvas.sortingOrder = ZMToast.DefaultSubCanvasSortingOrder;
            ZMVertexChannelPacker.EnsureCanvasChannels(toastSubCanvas);
            ZMToast demoToast = toastHostGo.AddComponent<ZMToast>();
            demoToast.FontAsset = cjkFont;
            demoToast.BaseAnchorY = 300f;
            demoToast.EnableEmojiPreprocess = true;

            BuildCard9_EmojiButtonChatMarquee(card9, cjkFont, so);
            BuildCard10_TabGroupRadar(card10, cjkFont, so);
            BuildCard11_ProgressBar(card11, cjkFont, so);
            BuildCard12_TooltipToast(card12, cjkFont, demoTooltip, so);

            advGrid.SetActive(false);
            extGrid.SetActive(false);

            so.FindProperty("m_CoreTabRoot").objectReferenceValue = coreGrid;
            so.FindProperty("m_AdvancedTabRoot").objectReferenceValue = advGrid;
            so.FindProperty("m_ExtensionsTabRoot").objectReferenceValue = extGrid;
            so.FindProperty("m_GuideMask").objectReferenceValue = guideMask;
            so.FindProperty("m_DemoTooltip").objectReferenceValue = demoTooltip;
            so.FindProperty("m_DemoToast").objectReferenceValue = demoToast;
            so.ApplyModifiedPropertiesWithoutUndo();

            EnsureDirectoryExists(DemoRootDir);
            EditorSceneManager.SaveScene(scene, DemoScenePath);
            AddSceneToBuildSettings(DemoScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void BuildCard1(RectTransform card, TMP_FontAsset font, SerializedObject ctrlSo)
        {
            CreateCardHeader(card, font, "1. ZMText 全彩 Emoji 混排 & 0-GC 动态数值", "无需配置即享全彩 Emoji，SetCountdown / SetAbbreviated 全程 0-GC");

            GameObject emojiBox = CreateStretchedRect("EmojiShowcaseBox", card);
            SetRectOffsets(emojiBox.GetComponent<RectTransform>(), new Vector2(0f, 0.56f), new Vector2(1f, 0.78f), new Vector2(24f, 0f), new Vector2(-24f, 0f));
            AddSubPanelStyle(emojiBox);

            ZMText emojiText = CreateZMText("EmojiMixedText", emojiBox.transform, font,
                "开箱即用彩色混排：欢迎体验 ZMUIKit 😀 😂 👍 ❤️ 🔥 🎉 🏆 🚀",
                22f, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.MidlineLeft);
            emojiText.EnableEmojiPreprocess = true;
            SetRectOffsets(emojiText.rectTransform, Vector2.zero, Vector2.one, new Vector2(18f, 8f), new Vector2(-18f, -8f));

            GameObject leftMetric = CreateStretchedRect("CountdownBox", card);
            SetRectOffsets(leftMetric.GetComponent<RectTransform>(), new Vector2(0f, 0.24f), new Vector2(0.485f, 0.52f), new Vector2(24f, 0f), new Vector2(0f, 0f));
            AddSubPanelStyle(leftMetric);

            ZMText cdLabel = CreateZMText("Label", leftMetric.transform, font, "0-GC 实时倒计时 (SetCountdown)", 16f, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Center);
            SetRectOffsets(cdLabel.rectTransform, new Vector2(0f, 0.58f), new Vector2(1f, 1f), new Vector2(8f, 0f), new Vector2(-8f, -6f));

            ZMText cdValue = CreateZMText("CountdownValue", leftMetric.transform, font, "01:59:59", 36f, FontStyles.Bold, ColAccentSky, TextAlignmentOptions.Center);
            SetRectOffsets(cdValue.rectTransform, new Vector2(0f, 0.05f), new Vector2(1f, 0.60f), new Vector2(8f, 4f), new Vector2(-8f, 0f));

            GameObject rightMetric = CreateStretchedRect("GoldBox", card);
            SetRectOffsets(rightMetric.GetComponent<RectTransform>(), new Vector2(0.515f, 0.24f), new Vector2(1f, 0.52f), new Vector2(0f, 0f), new Vector2(-24f, 0f));
            AddSubPanelStyle(rightMetric);

            ZMText goldLabel = CreateZMText("Label", rightMetric.transform, font, "0-GC 大数缩写 (SetAbbreviated)", 16f, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Center);
            SetRectOffsets(goldLabel.rectTransform, new Vector2(0f, 0.58f), new Vector2(1f, 1f), new Vector2(8f, 0f), new Vector2(-8f, -6f));

            ZMText goldValue = CreateZMText("GoldValue", rightMetric.transform, font, "12.5万", 36f, FontStyles.Bold, ColAccentGreen, TextAlignmentOptions.Center);
            SetRectOffsets(goldValue.rectTransform, new Vector2(0f, 0.05f), new Vector2(1f, 0.60f), new Vector2(8f, 4f), new Vector2(-8f, 0f));

            ZMButton addGoldBtn = CreateActionButton("AddGoldButton", card, font, "+12.5万 金币 (0-GC 滚动跳字)", ColBtnBlue, 22f);
            SetRectOffsets(addGoldBtn.GetComponent<RectTransform>(), new Vector2(0f, 0.05f), new Vector2(1f, 0.19f), new Vector2(24f, 0f), new Vector2(-24f, 0f));
            SetButtonCooldown(addGoldBtn, 0f);

            ctrlSo.FindProperty("m_CountdownText").objectReferenceValue = cdValue;
            ctrlSo.FindProperty("m_GoldText").objectReferenceValue = goldValue;
            ctrlSo.FindProperty("m_AddGoldButton").objectReferenceValue = addGoldBtn;
        }

        private static void BuildCard2(RectTransform card, TMP_FontAsset font, SerializedObject ctrlSo)
        {
            CreateCardHeader(card, font, "2. ZMButton 手势全家桶 & 原生四向热区", "防连点 CD · 长按加速连发 · 双击 · 直接调 Graphic 原生 Raycast Padding (零 Update)");

            GameObject statusBox = CreateStretchedRect("GestureStatusBox", card);
            SetRectOffsets(statusBox.GetComponent<RectTransform>(), new Vector2(0f, 0.63f), new Vector2(1f, 0.78f), new Vector2(24f, 0f), new Vector2(-24f, 0f));
            AddSubPanelStyle(statusBox);

            ZMText statusText = CreateZMText("GestureStatusText", statusBox.transform, font,
                "点击或按住下方按钮体验手势交互  |  触发 0 次 · 拦截 0 次 · Lv.1",
                19f, FontStyles.Normal, ColAccentSky, TextAlignmentOptions.MidlineLeft);
            SetRectOffsets(statusText.rectTransform, Vector2.zero, Vector2.one, new Vector2(16f, 4f), new Vector2(-16f, -4f));

            ZMButton cdBtn = CreateActionButton("CooldownButton", card, font, "防连点测试 (0.8s 冷却)", ColBtnBlue, 20f);
            SetRectOffsets(cdBtn.GetComponent<RectTransform>(), new Vector2(0f, 0.36f), new Vector2(0.485f, 0.57f), new Vector2(24f, 0f), new Vector2(0f, 0f));
            SetButtonCooldown(cdBtn, 0.8f);

            ZMButton lpBtn = CreateActionButton("LongPressButton", card, font, "按住连续升级 (加速连发)", ColBtnGreen, 20f);
            SetRectOffsets(lpBtn.GetComponent<RectTransform>(), new Vector2(0.515f, 0.36f), new Vector2(1f, 0.57f), new Vector2(0f, 0f), new Vector2(-24f, 0f));
            var lpSo = new SerializedObject(lpBtn);
            lpSo.FindProperty("m_EnableLongPress").boolValue = true;
            lpSo.FindProperty("m_LongPressThreshold").floatValue = 0.32f;
            lpSo.FindProperty("m_LongPressRepeat").boolValue = true;
            lpSo.FindProperty("m_RepeatInitialInterval").floatValue = 0.22f;
            lpSo.FindProperty("m_RepeatMinInterval").floatValue = 0.05f;
            lpSo.ApplyModifiedPropertiesWithoutUndo();

            ZMButton dcBtn = CreateActionButton("DoubleClickButton", card, font, "快速双击触发", ColBtnPurple, 20f);
            SetRectOffsets(dcBtn.GetComponent<RectTransform>(), new Vector2(0f, 0.07f), new Vector2(0.485f, 0.28f), new Vector2(24f, 0f), new Vector2(0f, 0f));
            var dcSo = new SerializedObject(dcBtn);
            dcSo.FindProperty("m_EnableDoubleClick").boolValue = true;
            dcSo.FindProperty("m_DoubleClickInterval").floatValue = 0.32f;
            dcSo.FindProperty("m_CooldownOverride").floatValue = 0f;
            dcSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject hitAreaBox = CreateStretchedRect("ExpandedHitContainer", card);
            SetRectOffsets(hitAreaBox.GetComponent<RectTransform>(), new Vector2(0.515f, 0.07f), new Vector2(1f, 0.28f), new Vector2(0f, 0f), new Vector2(-24f, 0f));
            AddSubPanelStyle(hitAreaBox);

            var smallGo = new GameObject("SmallIconExpandedHitBtn", typeof(RectTransform));
            smallGo.layer = 5;
            smallGo.transform.SetParent(hitAreaBox.transform, false);
            RectTransform smallRt = smallGo.GetComponent<RectTransform>();
            smallRt.anchorMin = new Vector2(0f, 0.5f);
            smallRt.anchorMax = new Vector2(0f, 0.5f);
            smallRt.pivot = new Vector2(0.5f, 0.5f);
            smallRt.anchoredPosition = new Vector2(44f, 0f);
            smallRt.sizeDelta = new Vector2(32f, 32f);

            ZMImage smallImg = smallGo.AddComponent<ZMImage>();
            smallImg.color = ColBtnAmber;
            smallImg.ShapeMode = ZMShapeMode.Circle;
            smallImg.SetOutline(2f, ColTextPrimary);
            smallImg.raycastTarget = true;
            // 直接调节 Unity Graphic 原生四向独立 Raycast Padding (Left, Bottom, Right, Top；负值外扩)
            smallImg.raycastPadding = new Vector4(-20f, -20f, -36f, -20f);

            ZMButton smallBtn = smallGo.AddComponent<ZMButton>();
            smallBtn.targetGraphic = smallImg;
            SetButtonCooldown(smallBtn, 0f);

            ZMText smallIconLabel = CreateZMText("Icon", smallGo.transform, font, "+", 22f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
            SetRectOffsets(smallIconLabel.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            ZMText hitTip = CreateZMText("HitAreaTip", hitAreaBox.transform, font,
                "32×32 小图标 · 原生 Raycast Padding (-20,-20,-36,-20)\n直接调 Graphic 四向数值 · 点顶部「实时热区」看绿/白框",
                15.5f, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.MidlineLeft);
            SetRectOffsets(hitTip.rectTransform, Vector2.zero, Vector2.one, new Vector2(88f, 6f), new Vector2(-12f, -6f));

            ctrlSo.FindProperty("m_GestureStatusText").objectReferenceValue = statusText;
            ctrlSo.FindProperty("m_CooldownButton").objectReferenceValue = cdBtn;
            ctrlSo.FindProperty("m_LongPressButton").objectReferenceValue = lpBtn;
            ctrlSo.FindProperty("m_DoubleClickButton").objectReferenceValue = dcBtn;
            ctrlSo.FindProperty("m_ExpandedHitButton").objectReferenceValue = smallBtn;
        }

        private static void BuildCard3(RectTransform card, TMP_FontAsset font, SerializedObject ctrlSo)
        {
            CreateCardHeader(card, font, "3. ZMImage 单 Pass 4 顶点 SDF 圆角 / 描边 / 置灰", "无需圆角切图与 Mask，动态参数走顶点通道，共享材质 1 DrawCall 合批");

            GameObject showcaseRoot = CreateStretchedRect("SdfShowcaseRoot", card);
            SetRectOffsets(showcaseRoot.GetComponent<RectTransform>(), new Vector2(0f, 0.34f), new Vector2(1f, 0.77f), new Vector2(24f, 0f), new Vector2(-24f, 0f));

            ZMImage circleImg = CreateSdfSampleSlot(
                showcaseRoot.transform, font, "CircleAvatar",
                new Vector2(0f, 0f), new Vector2(0.32f, 1f),
                new Vector2(104f, 104f), ZMShapeMode.Circle, Vector4.zero,
                3f, ColAccentSky, Hex("#1D4ED8"), "😎", "正圆头像 (Circle)");

            ZMImage pillImg = CreateSdfSampleSlot(
                showcaseRoot.transform, font, "PillBadge",
                new Vector2(0.34f, 0f), new Vector2(0.66f, 1f),
                new Vector2(176f, 68f), ZMShapeMode.RoundedRect, new Vector4(34f, 34f, 34f, 34f),
                2f, Hex("#FACC15"), Hex("#15803D"), "VIP 99 🏆", "胶囊徽章 (Pill)");

            ZMImage asymImg = CreateSdfSampleSlot(
                showcaseRoot.transform, font, "AsymmetricCard",
                new Vector2(0.68f, 0f), new Vector2(1f, 1f),
                new Vector2(176f, 92f), ZMShapeMode.RoundedRect, new Vector4(28f, 4f, 28f, 4f),
                2.5f, Hex("#F472B6"), Hex("#6D28D9"), "SDF ✨", "非对称描边卡");

            ZMText sdfStatus = CreateZMText("SdfStatusText", card, font,
                "状态：全彩 (Grayscale=0) · 共享材质 1 DrawCall 合批",
                17f, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.MidlineLeft);
            SetRectOffsets(sdfStatus.rectTransform, new Vector2(0f, 0.21f), new Vector2(1f, 0.32f), new Vector2(24f, 0f), new Vector2(-24f, 0f));

            ZMButton grayBtn = CreateActionButton("ToggleGrayscaleButton", card, font, "一键切换置灰 (Grayscale)", ColBtnSlate, 20f);
            SetRectOffsets(grayBtn.GetComponent<RectTransform>(), new Vector2(0f, 0.05f), new Vector2(0.485f, 0.19f), new Vector2(24f, 0f), new Vector2(0f, 0f));
            SetButtonCooldown(grayBtn, 0.1f);

            ZMButton radiusBtn = CreateActionButton("CycleRadiusButton", card, font, "切换圆角预设", ColBtnBlue, 20f);
            SetRectOffsets(radiusBtn.GetComponent<RectTransform>(), new Vector2(0.515f, 0.05f), new Vector2(1f, 0.19f), new Vector2(0f, 0f), new Vector2(-24f, 0f));
            SetButtonCooldown(radiusBtn, 0.1f);

            ctrlSo.FindProperty("m_SdfShowcaseRoot").objectReferenceValue = showcaseRoot;
            ctrlSo.FindProperty("m_SdfCircleImage").objectReferenceValue = circleImg;
            ctrlSo.FindProperty("m_SdfPillImage").objectReferenceValue = pillImg;
            ctrlSo.FindProperty("m_SdfAsymImage").objectReferenceValue = asymImg;
            ctrlSo.FindProperty("m_SdfStatusText").objectReferenceValue = sdfStatus;
            ctrlSo.FindProperty("m_ToggleGrayscaleButton").objectReferenceValue = grayBtn;
            ctrlSo.FindProperty("m_CycleRadiusButton").objectReferenceValue = radiusBtn;
        }

        private static void BuildCard4(RectTransform card, TMP_FontAsset font, SerializedObject ctrlSo)
        {
            CreateCardHeader(card, font, "4. ZMInput 安全限长 + ZMEmojiPicker 聊天闭环", "按字素簇限长绝不劈断 Emoji 代理对，点击 😀 打开彩色表情面板");

            GameObject chatBox = CreateStretchedRect("ChatPreviewBox", card);
            SetRectOffsets(chatBox.GetComponent<RectTransform>(), new Vector2(0f, 0.27f), new Vector2(1f, 0.78f), new Vector2(24f, 0f), new Vector2(-24f, 0f));
            AddSubPanelStyle(chatBox);

            ZMText chatText = CreateZMText("ChatPreviewText", chatBox.transform, font,
                "系统：欢迎体验聊天闭环！点下方 😀 插入彩色表情并发送吧 🔥\n小助手：输入框按字素簇限长 15，连续插入多个 Emoji 绝不乱码 👍",
                20f, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.TopLeft);
            chatText.EnableEmojiPreprocess = true;
            chatText.lineSpacing = 12f;
            SetRectOffsets(chatText.rectTransform, Vector2.zero, Vector2.one, new Vector2(16f, 12f), new Vector2(-16f, -12f));

            GameObject inputBar = CreateStretchedRect("InputBar", card);
            SetRectOffsets(inputBar.GetComponent<RectTransform>(), new Vector2(0f, 0.05f), new Vector2(1f, 0.21f), new Vector2(24f, 0f), new Vector2(-24f, 0f));

            GameObject inputGo = CreateStretchedRect("ChatZMInput", inputBar.transform);
            SetRectOffsets(inputGo.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0.56f, 1f), Vector2.zero, Vector2.zero);

            ZMImage inputBg = inputGo.AddComponent<ZMImage>();
            inputBg.color = ColSubPanel;
            inputBg.ShapeMode = ZMShapeMode.RoundedRect;
            inputBg.SetCornerRadii(10f);
            inputBg.SetOutline(1.5f, ColCardBorder);
            inputBg.raycastTarget = true;

            ZMInput zmInput = inputGo.AddComponent<ZMInput>();
            zmInput.targetGraphic = inputBg;

            GameObject viewportGo = CreateStretchedRect("Text Area", inputGo.transform);
            RectTransform vpRt = viewportGo.GetComponent<RectTransform>();
            vpRt.offsetMin = new Vector2(14f, 6f);
            vpRt.offsetMax = new Vector2(-14f, -6f);
            viewportGo.AddComponent<RectMask2D>();

            ZMText placeholder = CreateZMText("Placeholder", viewportGo.transform, font,
                "输入中英或插入 Emoji (限15字素)...", 19f, FontStyles.Italic, ColTextMuted, TextAlignmentOptions.MidlineLeft);
            placeholder.EnableEmojiPreprocess = true;
            SetRectOffsets(placeholder.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            ZMText inputText = CreateZMText("Text", viewportGo.transform, font,
                string.Empty, 20f, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.MidlineLeft);
            inputText.EnableEmojiPreprocess = true;
            SetRectOffsets(inputText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            zmInput.textViewport = vpRt;
            zmInput.textComponent = inputText;
            zmInput.placeholder = placeholder;
            zmInput.SafeGraphemeLimit = 15;
            zmInput.caretColor = ColAccentSky;
            zmInput.shouldHideMobileInput = true;
            zmInput.AvoidanceTarget = card;
            var inputSo = new SerializedObject(zmInput);
            inputSo.FindProperty("m_HideMobileInput").boolValue = true;
            inputSo.FindProperty("m_AvoidanceTarget").objectReferenceValue = card;
            inputSo.FindProperty("m_EnableKeyboardAvoidance").boolValue = true;
            inputSo.FindProperty("m_KeyboardExtraPadding").floatValue = 16f;
            inputSo.ApplyModifiedPropertiesWithoutUndo();

            ZMText counterText = CreateZMText("GraphemeCounter", inputBar.transform, font,
                "0 / 15", 18f, FontStyles.Bold, ColAccentSky, TextAlignmentOptions.Center);
            SetRectOffsets(counterText.rectTransform, new Vector2(0.565f, 0f), new Vector2(0.675f, 1f), Vector2.zero, Vector2.zero);

            ZMButton emojiBtn = CreateActionButton("ToggleEmojiButton", inputBar.transform, font, "😀 表情", ColBtnAmber, 19f);
            ZMText emojiBtnLbl = emojiBtn.GetComponentInChildren<ZMText>();
            if (emojiBtnLbl != null) emojiBtnLbl.EnableEmojiPreprocess = true;
            SetRectOffsets(emojiBtn.GetComponent<RectTransform>(), new Vector2(0.68f, 0f), new Vector2(0.835f, 1f), Vector2.zero, Vector2.zero);
            SetButtonCooldown(emojiBtn, 0.1f);

            ZMButton sendBtn = CreateActionButton("SendChatButton", inputBar.transform, font, "发送", ColBtnGreen, 19f);
            SetRectOffsets(sendBtn.GetComponent<RectTransform>(), new Vector2(0.85f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            SetButtonCooldown(sendBtn, 0.1f);

            GameObject pickerPanel = CreateStretchedRect("EmojiPickerPopup", card);
            SetRectOffsets(pickerPanel.GetComponent<RectTransform>(), new Vector2(0.06f, 0.24f), new Vector2(0.94f, 0.86f), Vector2.zero, Vector2.zero);
            ZMImage pickerBg = pickerPanel.AddComponent<ZMImage>();
            pickerBg.color = Hex("#0B1120");
            pickerBg.ShapeMode = ZMShapeMode.RoundedRect;
            pickerBg.SetCornerRadii(14f);
            pickerBg.SetOutline(2f, ColAccentSky);
            pickerBg.raycastTarget = true;

            ScrollRect scroll = pickerPanel.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 32f;

            GameObject pickerVp = CreateStretchedRect("Viewport", pickerPanel.transform);
            RectTransform pickerVpRt = pickerVp.GetComponent<RectTransform>();
            pickerVpRt.offsetMin = new Vector2(14f, 14f);
            pickerVpRt.offsetMax = new Vector2(-14f, -14f);
            pickerVp.AddComponent<RectMask2D>();

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.layer = 5;
            contentGo.transform.SetParent(pickerVp.transform, false);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 300f);

            GridLayoutGroup grid = contentGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(46f, 46f);
            grid.spacing = new Vector2(8f, 8f);
            grid.padding = new RectOffset(6, 6, 6, 6);

            ContentSizeFitter fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = pickerVpRt;
            scroll.content = contentRt;

            ZMEmojiPicker picker = pickerPanel.AddComponent<ZMEmojiPicker>();
            picker.ConfigureContainers(contentRt);
            picker.TargetInput = zmInput;

            pickerPanel.SetActive(false);

            ctrlSo.FindProperty("m_ChatPreviewText").objectReferenceValue = chatText;
            ctrlSo.FindProperty("m_ChatInput").objectReferenceValue = zmInput;
            ctrlSo.FindProperty("m_GraphemeCountText").objectReferenceValue = counterText;
            ctrlSo.FindProperty("m_ToggleEmojiPickerButton").objectReferenceValue = emojiBtn;
            ctrlSo.FindProperty("m_SendChatButton").objectReferenceValue = sendBtn;
            ctrlSo.FindProperty("m_EmojiPickerPanel").objectReferenceValue = pickerPanel;
            ctrlSo.FindProperty("m_EmojiPicker").objectReferenceValue = picker;
        }

        // =========================================================================
        // Tab 2 · v2.0 商业进阶四大核心卡片
        // =========================================================================

        private static void BuildCard5_ZMLoopScrollView(RectTransform card, TMP_FontAsset font, SerializedObject ctrlSo)
        {
            CreateCardHeader(card, font, "5. ZMLoopScrollView 多模板混排与增量追加", "3 类异构模板分桶池 (0 Update / 0-GC) + AppendItems 零闪烁尾部追加");

            ZMText statsText = CreateZMText("ScrollStatsText", card, font,
                "总数据 10000 条 · 实际活跃节点 0 个 · 池缓存 0 个",
                16.5f, FontStyles.Normal, ColAccentSky, TextAlignmentOptions.MidlineLeft);
            SetRectOffsets(statsText.rectTransform, new Vector2(0f, 0.70f), new Vector2(1f, 0.79f), new Vector2(24f, 0f), new Vector2(-24f, 0f));

            // ZMLoopScrollView 容器
            GameObject scrollGo = CreateStretchedRect("VirtualZMLoopScrollView", card);
            SetRectOffsets(scrollGo.GetComponent<RectTransform>(), new Vector2(0f, 0.21f), new Vector2(1f, 0.69f), new Vector2(24f, 0f), new Vector2(-24f, 0f));
            ZMImage scrollBg = scrollGo.AddComponent<ZMImage>();
            scrollBg.color = ColSubPanel;
            scrollBg.ShapeMode = ZMShapeMode.RoundedRect;
            scrollBg.SetCornerRadii(10f);
            scrollBg.SetOutline(1f, ColCardBorder);
            scrollBg.raycastTarget = true;

            ScrollRect sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 36f;

            GameObject vpGo = CreateStretchedRect("Viewport", scrollGo.transform);
            RectTransform vpRt = vpGo.GetComponent<RectTransform>();
            vpRt.offsetMin = new Vector2(8f, 8f);
            vpRt.offsetMax = new Vector2(-8f, -8f);
            vpGo.AddComponent<RectMask2D>();

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.layer = 5;
            contentGo.transform.SetParent(vpGo.transform, false);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 400f);

            sr.viewport = vpRt;
            sr.content = contentRt;

            // 3 种异构视觉模板（系统公告 / 玩家聊天气泡 / 高亮里程碑与追加消息）
            RectTransform tpl0 = CreateDemoScrollTemplate("Template_System", contentGo.transform, font, 58f,
                ColSubPanel, new Color(0.247f, 0.341f, 0.490f, 1f), ColAccentSky, "系统");
            RectTransform tpl1 = CreateDemoScrollTemplate("Template_Chat", contentGo.transform, font, 82f,
                ColCardBg, new Color(0.145f, 0.388f, 0.922f, 0.85f), ColTextPrimary, "聊天");
            RectTransform tpl2 = CreateDemoScrollTemplate("Template_Milestone", contentGo.transform, font, 68f,
                new Color(0.133f, 0.220f, 0.380f, 1f), new Color(0.220f, 0.741f, 0.973f, 1f), new Color(0.99f, 0.88f, 0.42f, 1f), "高亮");

            ZMLoopScrollView zmScroll = scrollGo.AddComponent<ZMLoopScrollView>();
            zmScroll.SetItemTemplates(tpl0, tpl1, tpl2);
            zmScroll.DefaultItemSize = 64f;
            zmScroll.Spacing = 8f;

            // 跳转 & 增量追加按钮栏
            ZMButton jumpBtn = CreateActionButton("JumpTo5000Button", card, font, "跳至 #5000", ColBtnBlue, 18f);
            SetRectOffsets(jumpBtn.GetComponent<RectTransform>(), new Vector2(0f, 0.05f), new Vector2(0.35f, 0.18f), new Vector2(24f, 0f), new Vector2(-4f, 0f));
            SetButtonCooldown(jumpBtn, 0.1f);

            ZMButton appendBtn = CreateActionButton("AppendItemButton", card, font, "+1 追加消息", ColBtnGreen, 18f);
            SetRectOffsets(appendBtn.GetComponent<RectTransform>(), new Vector2(0.36f, 0.05f), new Vector2(0.73f, 0.18f), new Vector2(4f, 0f), new Vector2(-4f, 0f));
            SetButtonCooldown(appendBtn, 0.05f);

            ZMButton topBtn = CreateActionButton("ScrollTopButton", card, font, "回顶", ColBtnSlate, 18f);
            SetRectOffsets(topBtn.GetComponent<RectTransform>(), new Vector2(0.74f, 0.05f), new Vector2(1f, 0.18f), new Vector2(4f, 0f), new Vector2(-24f, 0f));
            SetButtonCooldown(topBtn, 0.1f);

            ctrlSo.FindProperty("m_VirtualScroll").objectReferenceValue = zmScroll;
            ctrlSo.FindProperty("m_ScrollStatsText").objectReferenceValue = statsText;
            ctrlSo.FindProperty("m_ScrollJump5000Button").objectReferenceValue = jumpBtn;
            ctrlSo.FindProperty("m_ScrollAppendButton").objectReferenceValue = appendBtn;
            ctrlSo.FindProperty("m_ScrollTopButton").objectReferenceValue = topBtn;
        }

        private static RectTransform CreateDemoScrollTemplate(
            string name,
            Transform parent,
            TMP_FontAsset font,
            float height,
            Color bgColor,
            Color borderColor,
            Color textColor,
            string tagLabel)
        {
            var tplGo = new GameObject(name, typeof(RectTransform));
            tplGo.layer = 5;
            tplGo.transform.SetParent(parent, false);
            RectTransform tplRt = tplGo.GetComponent<RectTransform>();
            tplRt.sizeDelta = new Vector2(780f, height);

            ZMImage tplBg = tplGo.AddComponent<ZMImage>();
            tplBg.color = bgColor;
            tplBg.ShapeMode = ZMShapeMode.RoundedRect;
            tplBg.SetCornerRadii(8f);
            tplBg.SetOutline(1.2f, borderColor);
            tplBg.raycastTarget = false;

            var accentBarGo = new GameObject("AccentBar", typeof(RectTransform));
            accentBarGo.layer = 5;
            accentBarGo.transform.SetParent(tplGo.transform, false);
            RectTransform barRt = accentBarGo.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 0.18f);
            barRt.anchorMax = new Vector2(0f, 0.82f);
            barRt.pivot = new Vector2(0f, 0.5f);
            barRt.sizeDelta = new Vector2(5f, 0f);
            barRt.anchoredPosition = new Vector2(8f, 0f);
            ZMImage barImg = accentBarGo.AddComponent<ZMImage>();
            barImg.color = borderColor;
            barImg.ShapeMode = ZMShapeMode.RoundedRect;
            barImg.SetCornerRadii(2.5f);
            barImg.raycastTarget = false;

            ZMText tplLabel = CreateZMText("ItemLabel", tplGo.transform, font, $"[{tagLabel}] #0000 · 虚拟节点", 18f, FontStyles.Normal, textColor, TextAlignmentOptions.MidlineLeft);
            tplLabel.EnableEmojiPreprocess = true;
            SetRectOffsets(tplLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(22f, 4f), new Vector2(-14f, -4f));
            tplGo.SetActive(false);
            return tplRt;
        }

        private static void BuildCard6_ZMRedDot(RectTransform card, TMP_FontAsset font, SerializedObject ctrlSo)
        {
            CreateCardHeader(card, font, "6. ZMRedDotTree 前缀树红点实时冒泡", "修改叶子节点自动 O(depth) 0-GC 聚合父级红点，超 99 自动展示 99+");

            // 状态文本
            GameObject statusBox = CreateStretchedRect("RedDotStatusBox", card);
            SetRectOffsets(statusBox.GetComponent<RectTransform>(), new Vector2(0f, 0.65f), new Vector2(1f, 0.78f), new Vector2(24f, 0f), new Vector2(-24f, 0f));
            AddSubPanelStyle(statusBox);

            ZMText statusText = CreateZMText("RedDotStatusText", statusBox.transform, font,
                "Trie 汇总：装备 0 + 材料 0 -> 背包总红点 0 (超 99 自动显示 99+)",
                17.5f, FontStyles.Normal, ColAccentSky, TextAlignmentOptions.MidlineLeft);
            SetRectOffsets(statusText.rectTransform, Vector2.zero, Vector2.one, new Vector2(16f, 4f), new Vector2(-16f, -4f));

            // 三个层级节点卡片（父：背包总红点，子：装备红点 / 材料红点）
            GameObject treeRow = CreateStretchedRect("RedDotHierarchyRow", card);
            SetRectOffsets(treeRow.GetComponent<RectTransform>(), new Vector2(0f, 0.30f), new Vector2(1f, 0.61f), new Vector2(24f, 0f), new Vector2(-24f, 0f));

            ZMRedDot bagDot = CreateRedDotDemoSlot(treeRow.transform, font, "BagTotalSlot",
                new Vector2(0f, 0f), new Vector2(0.32f, 1f), "背包总入口\nMain/Bag", "Main/Bag", Hex("#1D4ED8"));
            ZMRedDot equipDot = CreateRedDotDemoSlot(treeRow.transform, font, "EquipSlot",
                new Vector2(0.34f, 0f), new Vector2(0.66f, 1f), "装备页签\nMain/Bag/Equip", "Main/Bag/Equip", Hex("#0F766E"));
            ZMRedDot matDot = CreateRedDotDemoSlot(treeRow.transform, font, "MaterialSlot",
                new Vector2(0.68f, 0f), new Vector2(1f, 1f), "材料页签\nMain/Bag/Material", "Main/Bag/Material", Hex("#6D28D9"));

            // 4 个操作按钮
            ZMButton addEquipBtn = CreateActionButton("AddEquipBtn", card, font, "+1 装备", ColBtnGreen, 18.5f);
            SetRectOffsets(addEquipBtn.GetComponent<RectTransform>(), new Vector2(0f, 0.06f), new Vector2(0.24f, 0.22f), new Vector2(24f, 0f), new Vector2(-4f, 0f));
            SetButtonCooldown(addEquipBtn, 0f);

            ZMButton addMatBtn = CreateActionButton("AddMaterialBtn", card, font, "+1 材料", ColBtnPurple, 18.5f);
            SetRectOffsets(addMatBtn.GetComponent<RectTransform>(), new Vector2(0.25f, 0.06f), new Vector2(0.49f, 0.22f), new Vector2(4f, 0f), new Vector2(-4f, 0f));
            SetButtonCooldown(addMatBtn, 0f);

            ZMButton add50Btn = CreateActionButton("Add50Btn", card, font, "+50 压测 99+", ColBtnAmber, 18.5f);
            SetRectOffsets(add50Btn.GetComponent<RectTransform>(), new Vector2(0.50f, 0.06f), new Vector2(0.75f, 0.22f), new Vector2(4f, 0f), new Vector2(-4f, 0f));
            SetButtonCooldown(add50Btn, 0f);

            ZMButton clearBtn = CreateActionButton("ClearRedDotBtn", card, font, "一键清空", ColBtnSlate, 18.5f);
            SetRectOffsets(clearBtn.GetComponent<RectTransform>(), new Vector2(0.76f, 0.06f), new Vector2(1f, 0.22f), new Vector2(4f, 0f), new Vector2(-24f, 0f));
            SetButtonCooldown(clearBtn, 0f);

            ctrlSo.FindProperty("m_BagTotalRedDot").objectReferenceValue = bagDot;
            ctrlSo.FindProperty("m_EquipRedDot").objectReferenceValue = equipDot;
            ctrlSo.FindProperty("m_MaterialRedDot").objectReferenceValue = matDot;
            ctrlSo.FindProperty("m_RedDotStatusText").objectReferenceValue = statusText;
            ctrlSo.FindProperty("m_AddEquipRedDotButton").objectReferenceValue = addEquipBtn;
            ctrlSo.FindProperty("m_AddMaterialRedDotButton").objectReferenceValue = addMatBtn;
            ctrlSo.FindProperty("m_Add50RedDotButton").objectReferenceValue = add50Btn;
            ctrlSo.FindProperty("m_ClearRedDotButton").objectReferenceValue = clearBtn;
        }

        private static ZMRedDot CreateRedDotDemoSlot(
            Transform parent,
            TMP_FontAsset font,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string title,
            string redDotPath,
            Color badgeBgColor)
        {
            GameObject slot = CreateStretchedRect(name, parent);
            SetRectOffsets(slot.GetComponent<RectTransform>(), anchorMin, anchorMax, Vector2.zero, Vector2.zero);
            ZMImage bg = slot.AddComponent<ZMImage>();
            bg.color = badgeBgColor;
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(12f);
            bg.SetOutline(1.5f, ColCardBorder);
            bg.raycastTarget = false;

            ZMText titleText = CreateZMText("SlotTitle", slot.transform, font, title, 18f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
            SetRectOffsets(titleText.rectTransform, Vector2.zero, Vector2.one, new Vector2(8f, 8f), new Vector2(-8f, -8f));

            // 右上角 ZMRedDot 徽章
            var dotGo = new GameObject("ZMRedDotBadge", typeof(RectTransform));
            dotGo.layer = 5;
            dotGo.transform.SetParent(slot.transform, false);
            RectTransform dotRt = dotGo.GetComponent<RectTransform>();
            dotRt.anchorMin = new Vector2(1f, 1f);
            dotRt.anchorMax = new Vector2(1f, 1f);
            dotRt.pivot = new Vector2(0.5f, 0.5f);
            dotRt.anchoredPosition = new Vector2(-14f, -14f);
            dotRt.sizeDelta = new Vector2(44f, 30f);

            GameObject visualGo = CreateStretchedRect("BadgeVisual", dotGo.transform);
            ZMImage dotBg = visualGo.AddComponent<ZMImage>();
            dotBg.color = ColBtnRed;
            dotBg.ShapeMode = ZMShapeMode.RoundedRect;
            dotBg.SetCornerRadii(15f);
            dotBg.SetOutline(2f, Color.white);
            dotBg.raycastTarget = false;

            ZMText countText = CreateZMText("Count", visualGo.transform, font, "0", 16f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            SetRectOffsets(countText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            ZMRedDot redDot = dotGo.AddComponent<ZMRedDot>();
            redDot.RedDotPath = redDotPath;
            redDot.DisplayMode = ZMRedDotDisplayMode.Number;
            redDot.ConfigureVisuals(visualGo, countText);
            return redDot;
        }

        private static void BuildCard7_ZMGuideMask(RectTransform card, TMP_FontAsset font, SerializedObject ctrlSo)
        {
            CreateCardHeader(card, font, "7. ZMGuideMask 单 Pass SDF 新手引导挖洞", "4 顶点软羽化圆角/圆形镂空，洞内点击精准透传，洞外全屏防误点拦截");

            GameObject statusBox = CreateStretchedRect("GuideStatusBox", card);
            SetRectOffsets(statusBox.GetComponent<RectTransform>(), new Vector2(0f, 0.56f), new Vector2(1f, 0.77f), new Vector2(24f, 0f), new Vector2(-24f, 0f));
            AddSubPanelStyle(statusBox);

            ZMText guideStatus = CreateZMText("GuideStatusText", statusBox.transform, font,
                "点击下方「启动新手引导挖洞」开启全屏 SDF 聚焦遮罩，仅高亮按钮可被点击触发！",
                18.5f, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.MidlineLeft);
            SetRectOffsets(guideStatus.rectTransform, Vector2.zero, Vector2.one, new Vector2(16f, 8f), new Vector2(-16f, -8f));

            ZMButton startBtn = CreateActionButton("StartGuideButton", card, font, "启动新手引导挖洞", ColBtnBlue, 21f);
            SetRectOffsets(startBtn.GetComponent<RectTransform>(), new Vector2(0f, 0.14f), new Vector2(0.485f, 0.44f), new Vector2(24f, 0f), new Vector2(0f, 0f));
            SetButtonCooldown(startBtn, 0.1f);

            ZMButton targetBtn = CreateActionButton("GuideTargetRewardButton", card, font, "领取新手奖励", ColBtnGreen, 21f);
            SetRectOffsets(targetBtn.GetComponent<RectTransform>(), new Vector2(0.515f, 0.14f), new Vector2(1f, 0.44f), new Vector2(0f, 0f), new Vector2(-24f, 0f));
            SetButtonCooldown(targetBtn, 0.1f);

            ctrlSo.FindProperty("m_StartGuideButton").objectReferenceValue = startBtn;
            ctrlSo.FindProperty("m_GuideTargetButton").objectReferenceValue = targetBtn;
            ctrlSo.FindProperty("m_GuideStatusText").objectReferenceValue = guideStatus;
        }

        private static void BuildCard8_ArabicRtlOutline(RectTransform card, TMP_FontAsset font, SerializedObject ctrlSo)
        {
            CreateCardHeader(card, font, "8. 阿语 RTL 连字/BiDi 混排 & 独立描边合批", "零插件四态连字 + Lam-Alef + 英文/数字/Emoji 保护 · 单文本独立描边不污染全局");

            GameObject arabicBox = CreateStretchedRect("ArabicShowcaseBox", card);
            SetRectOffsets(arabicBox.GetComponent<RectTransform>(), new Vector2(0f, 0.37f), new Vector2(1f, 0.78f), new Vector2(24f, 0f), new Vector2(-24f, 0f));
            AddSubPanelStyle(arabicBox);

            ZMText arabicText = CreateZMText("ArabicMixedText", arabicBox.transform, font,
                "مرحباً بك في ZMUIKit · رصيدك +12,500 VIP 8 🏆✨\nالإسلام و السلام · اللاعب جاهز بدون خطأ 🔥",
                23f, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.MidlineRight);
            arabicText.ArabicRtlMode = ZMArabicRtlMode.ForceOn;
            arabicText.EnableEmojiPreprocess = true;
            arabicText.characterSpacing = 0f;
            arabicText.lineSpacing = 2f;
            arabicText.overflowMode = TextOverflowModes.Overflow;
            arabicText.margin = new Vector4(12f, 2f, 18f, 2f);
            // 阿语连笔显式开启双 Pass 连笔防切割外描边（OuterTwoPass，红边白芯），开箱即见连笔 100% 贯通不断裂且下方兄弟文本零污染！
            arabicText.SetOutline(true, new Color(0.86f, 0.15f, 0.15f, 1f), 0.22f, ZMTextOutlineMode.OuterTwoPass);
            SetRectOffsets(arabicText.rectTransform, new Vector2(0f, 0.28f), new Vector2(1f, 1f), new Vector2(20f, 2f), new Vector2(-20f, -4f));

            ZMText siblingText = CreateZMText("SiblingZeroPollutionText", arabicBox.transform, font,
                "兄弟文本对照行（与上方共享同一字体资产 · 上方已开粗外描边，我绝不变样）",
                16f, FontStyles.Normal, ColAccentGreen, TextAlignmentOptions.MidlineLeft);
            SetRectOffsets(siblingText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.28f), new Vector2(18f, 4f), new Vector2(-18f, -2f));

            ZMText statusText = CreateZMText("ArabicStatusText", card, font,
                "阿语连字 + BiDi: ON  |  连笔外描边 (双Pass): ON (连笔贯通·兄弟零污染)",
                17f, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.MidlineLeft);
            SetRectOffsets(statusText.rectTransform, new Vector2(0f, 0.23f), new Vector2(1f, 0.36f), new Vector2(24f, 0f), new Vector2(-24f, 0f));

            ZMButton rtlBtn = CreateActionButton("ToggleArabicRtlButton", card, font, "切换阿语塑形 (ON/OFF)", ColBtnPurple, 19f);
            SetRectOffsets(rtlBtn.GetComponent<RectTransform>(), new Vector2(0f, 0.06f), new Vector2(0.485f, 0.22f), new Vector2(24f, 0f), new Vector2(0f, 0f));
            SetButtonCooldown(rtlBtn, 0.1f);

            ZMButton outlineBtn = CreateActionButton("ToggleSoloOutlineButton", card, font, "测试 ZMText 独立描边", ColBtnAmber, 19f);
            SetRectOffsets(outlineBtn.GetComponent<RectTransform>(), new Vector2(0.515f, 0.06f), new Vector2(1f, 0.22f), new Vector2(0f, 0f), new Vector2(-24f, 0f));
            SetButtonCooldown(outlineBtn, 0.1f);

            ctrlSo.FindProperty("m_ArabicShowcaseText").objectReferenceValue = arabicText;
            ctrlSo.FindProperty("m_ArabicSiblingText").objectReferenceValue = siblingText;
            ctrlSo.FindProperty("m_ArabicStatusText").objectReferenceValue = statusText;
            ctrlSo.FindProperty("m_ToggleArabicRtlButton").objectReferenceValue = rtlBtn;
            ctrlSo.FindProperty("m_ToggleSoloOutlineButton").objectReferenceValue = outlineBtn;
        }

        // =========================================================================
        // Tab 3 · v3.0 全场景扩展四大商业卡片 (Cards 9 ~ 12)
        // =========================================================================

        private static void BuildCard9_EmojiButtonChatMarquee(RectTransform card, TMP_FontAsset font, SerializedObject ctrlSo)
        {
            CreateCardHeader(card, font, "9. ZMEmojiButton 内嵌交互 + 超链接 + 跑马灯",
                "聊天流 <zmbtn> 自动换行对齐与对象池复用 · <link> 超链接 · 表情回应点赞 · 超框自动滚动");

            // 1. 顶部智能休眠跑马灯全服广播条
            GameObject marqueeBox = CreateStretchedRect("BroadcastMarqueeBox", card);
            SetRectOffsets(marqueeBox.GetComponent<RectTransform>(), new Vector2(0f, 0.66f), new Vector2(1f, 0.78f), new Vector2(24f, 0f), new Vector2(-24f, 0f));
            AddSubPanelStyle(marqueeBox);

            GameObject mqVp = CreateStretchedRect("MarqueeViewport", marqueeBox.transform);
            RectTransform mqVpRt = mqVp.GetComponent<RectTransform>();
            mqVpRt.offsetMin = new Vector2(14f, 4f);
            mqVpRt.offsetMax = new Vector2(-14f, -4f);
            mqVp.AddComponent<RectMask2D>();

            ZMText mqText = CreateZMText("MarqueeText", mqVp.transform, font,
                "【全服广播】ZMUIKit v3.0 全新上线！ZMMarquee 超框平滑滚动、未超框自动 0-CPU 休眠 · 玩家【剑心】通关炼狱副本赢得传说宝箱 🏆✨",
                17.5f, FontStyles.Bold, Hex("#FDE047"), TextAlignmentOptions.MidlineLeft);
            mqText.EnableEmojiPreprocess = true;
            mqText.enableWordWrapping = false;
            mqText.overflowMode = TextOverflowModes.Overflow;
            SetRectOffsets(mqText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            ZMMarquee marquee = mqVp.AddComponent<ZMMarquee>();
            marquee.Viewport = mqVpRt;
            marquee.Text = mqText;
            marquee.ScrollSpeed = 68f;
            marquee.EdgePauseDuration = 1.0f;

            // 2. 中部聊天富文本流（内嵌 <zmbtn> 胶囊、纯表情礼盒按钮与 <link> 玩家昵称超链接）
            GameObject chatStreamBox = CreateStretchedRect("InlineChatBox", card);
            SetRectOffsets(chatStreamBox.GetComponent<RectTransform>(), new Vector2(0f, 0.25f), new Vector2(1f, 0.63f), new Vector2(24f, 0f), new Vector2(-24f, 0f));
            AddSubPanelStyle(chatStreamBox);

            ZMText inlineChat = CreateZMText("InlineChatText", chatStreamBox.transform, font,
                "<link=\"player:101\"><color=#38BDF8><u>【战神阿飞】</u></color></link>：炼狱副本三缺一！<zmbtn id=\"team:88\" emoji=\"🚀\" style=\"primary\">立即加入</zmbtn>\n" +
                "<link=\"player:202\"><color=#4ADE80><u>【财神小七】</u></color></link>：发了个大红包 <zmbtn id=\"hb:02\" emoji=\"🔥\" style=\"danger\">抢红包</zmbtn>  点礼盒拆奖 <zmbtn id=\"gift:01\" emoji=\"🎁\" mode=\"icon\"/>",
                19.5f, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.TopLeft);
            inlineChat.EnableEmojiPreprocess = true;
            inlineChat.EnableInlineButtons = true;
            inlineChat.lineSpacing = 26f;
            inlineChat.overflowMode = TextOverflowModes.Overflow;
            inlineChat.raycastTarget = true;
            SetRectOffsets(inlineChat.rectTransform, Vector2.zero, Vector2.one, new Vector2(18f, 14f), new Vector2(-18f, -14f));

            ZMRichTextLink richLink = inlineChat.gameObject.AddComponent<ZMRichTextLink>();
            richLink.TargetText = inlineChat;

            // 3. 底部飞书 / Discord 风格表情回应胶囊排
            GameObject reactRow = CreateStretchedRect("ReactionBar", card);
            SetRectOffsets(reactRow.GetComponent<RectTransform>(), new Vector2(0f, 0.05f), new Vector2(1f, 0.21f), new Vector2(24f, 0f), new Vector2(-24f, 0f));

            ZMEmojiButton reactThumb = CreateReactionPill("ReactionThumb", reactRow.transform, font, new Vector2(0f, 0.5f), new Vector2(48f, 0f), new Vector2(96f, 44f), "👍", 12, true);
            ZMEmojiButton reactParty = CreateReactionPill("ReactionParty", reactRow.transform, font, new Vector2(0f, 0.5f), new Vector2(156f, 0f), new Vector2(96f, 44f), "🎉", 5, false);
            ZMEmojiButton reactFire = CreateReactionPill("ReactionFire", reactRow.transform, font, new Vector2(0f, 0.5f), new Vector2(264f, 0f), new Vector2(96f, 44f), "🔥", 8, false);

            ZMText reactTip = CreateZMText("ReactionTip", reactRow.transform, font,
                "点击内嵌胶囊 / 礼盒 / 玩家昵称 / 表情回应实时弹 Toast",
                15.5f, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.MidlineRight);
            SetRectOffsets(reactTip.rectTransform, Vector2.zero, Vector2.one, new Vector2(326f, 0f), Vector2.zero);

            ctrlSo.FindProperty("m_BroadcastMarquee").objectReferenceValue = marquee;
            ctrlSo.FindProperty("m_InlineChatText").objectReferenceValue = inlineChat;
            ctrlSo.FindProperty("m_InlineChatLink").objectReferenceValue = richLink;
            ctrlSo.FindProperty("m_ReactThumbButton").objectReferenceValue = reactThumb;
            ctrlSo.FindProperty("m_ReactPartyButton").objectReferenceValue = reactParty;
            ctrlSo.FindProperty("m_ReactFireButton").objectReferenceValue = reactFire;
        }

        private static ZMEmojiButton CreateReactionPill(
            string name,
            Transform parent,
            TMP_FontAsset font,
            Vector2 anchor,
            Vector2 anchoredPos,
            Vector2 size,
            string emoji,
            int count,
            bool isReacted)
        {
            GameObject go = CreateAnchoredRect(name, parent, anchor, anchor, new Vector2(0.5f, 0.5f), anchoredPos, size);
            ZMEmojiButton btn = go.AddComponent<ZMEmojiButton>();
            btn.EnsureVisualChildren(font);
            btn.ConfigureReaction(emoji, count, isReacted, 18.5f);
            SetButtonCooldown(btn, 0f);
            return btn;
        }

        private static void BuildCard10_TabGroupRadar(RectTransform card, TMP_FontAsset font, SerializedObject ctrlSo)
        {
            CreateCardHeader(card, font, "10. ZMTabGroup 滑块页签 + ZMPolygonImage 六维雷达图",
                "平滑滑动指示底条 · OnBeforeSwitch 拦截未解锁页签 · 0 贴图 1-DrawCall 蛛网径向渐变雷达");

            // 1. 顶部 3 职业页签栏 + 滑动指示底条
            GameObject tabBar = CreateStretchedRect("HeroTabGroup", card);
            SetRectOffsets(tabBar.GetComponent<RectTransform>(), new Vector2(0f, 0.63f), new Vector2(1f, 0.78f), new Vector2(24f, 0f), new Vector2(-24f, 0f));
            AddSubPanelStyle(tabBar);

            ZMTabGroup tabGroup = tabBar.AddComponent<ZMTabGroup>();
            ZMToggle t0 = CreateHeroTabToggle("TabBerserker", tabBar.transform, font, new Vector2(0.01f, 0.14f), new Vector2(0.325f, 0.92f), "⚔️ 狂战士", true);
            ZMToggle t1 = CreateHeroTabToggle("TabRanger", tabBar.transform, font, new Vector2(0.34f, 0.14f), new Vector2(0.655f, 0.92f), "🎯 疾风游侠", false);
            ZMToggle t2 = CreateHeroTabToggle("TabMageLocked", tabBar.transform, font, new Vector2(0.67f, 0.14f), new Vector2(0.99f, 0.92f), "⚠️ 魔导师(未解锁)", false);

            GameObject indGo = CreateAnchoredRect("SlidingIndicator", tabBar.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-270f, 3f), new Vector2(240f, 4.5f));
            ZMImage indImg = indGo.AddComponent<ZMImage>();
            indImg.color = ColAccentSky;
            indImg.ShapeMode = ZMShapeMode.RoundedRect;
            indImg.SetCornerRadii(2.25f);
            indImg.raycastTarget = false;

            tabGroup.Indicator = indGo.GetComponent<RectTransform>();
            tabGroup.MatchIndicatorWidth = true;
            tabGroup.IndicatorWidthPadding = -24f;
            tabGroup.IndicatorDuration = 0.22f;
            tabGroup.CollectToggles();

            // 2. 下方左半区：1-DrawCall 六维蛛网雷达图 + 6 维环绕标签
            GameObject radarPanel = CreateStretchedRect("RadarSubPanel", card);
            SetRectOffsets(radarPanel.GetComponent<RectTransform>(), new Vector2(0f, 0.05f), new Vector2(0.55f, 0.60f), new Vector2(24f, 0f), new Vector2(0f, 0f));
            AddSubPanelStyle(radarPanel);

            GameObject polyGo = CreateAnchoredRect("HeroRadarChart", radarPanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(158f, 158f));
            ZMPolygonImage radar = polyGo.AddComponent<ZMPolygonImage>();
            radar.raycastTarget = false;
            radar.Sides = 6;
            radar.WebRings = 3;
            radar.DrawWebGrid = true;
            radar.DrawAxisSpokes = true;
            radar.DrawOutline = true;
            radar.OutlineWidth = 2.6f;
            radar.WebLineWidth = 1.3f;
            radar.SetValues(new[] { 0.96f, 0.72f, 0.58f, 0.88f, 0.92f, 0.65f }, animated: false);

            string[] axisLabels = { "攻击", "防御", "敏捷", "暴击", "生命", "续航" };
            for (int i = 0; i < 6; i++)
            {
                float rad = (90f - i * 60f) * Mathf.Deg2Rad;
                Vector2 offset = new Vector2(Mathf.Cos(rad) * 102f, Mathf.Sin(rad) * 95f);
                ZMText axLbl = CreateZMText($"AxisLabel_{i}", radarPanel.transform, font, axisLabels[i], 15f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
                RectTransform axRt = axLbl.rectTransform;
                axRt.anchorMin = new Vector2(0.5f, 0.5f);
                axRt.anchorMax = new Vector2(0.5f, 0.5f);
                axRt.pivot = new Vector2(0.5f, 0.5f);
                axRt.anchoredPosition = offset;
                axRt.sizeDelta = new Vector2(54f, 24f);
            }

            // 3. 下方右半区：当前职业属性摘要卡
            GameObject summaryPanel = CreateStretchedRect("HeroSummaryPanel", card);
            SetRectOffsets(summaryPanel.GetComponent<RectTransform>(), new Vector2(0.57f, 0.05f), new Vector2(1f, 0.60f), Vector2.zero, new Vector2(-24f, 0f));
            AddSubPanelStyle(summaryPanel);

            ZMText summaryText = CreateZMText("HeroSummaryText", summaryPanel.transform, font,
                "<color=#38BDF8><b>⚔️ 狂战士 · 近战霸主</b></color>\n攻击 96 · 生命 92 · 暴击 88\n\n<color=#94A3B8>底网 + 渐变面 + 轮廓线\n合入单网格 · 1 DrawCall</color>",
                18f, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.MidlineLeft);
            summaryText.EnableEmojiPreprocess = true;
            summaryText.lineSpacing = 8f;
            SetRectOffsets(summaryText.rectTransform, Vector2.zero, Vector2.one, new Vector2(18f, 12f), new Vector2(-18f, -12f));

            ctrlSo.FindProperty("m_HeroTabGroup").objectReferenceValue = tabGroup;
            ctrlSo.FindProperty("m_HeroRadarChart").objectReferenceValue = radar;
            ctrlSo.FindProperty("m_HeroSummaryText").objectReferenceValue = summaryText;
        }

        private static ZMToggle CreateHeroTabToggle(
            string name,
            Transform parent,
            TMP_FontAsset font,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string title,
            bool isOn)
        {
            GameObject go = CreateStretchedRect(name, parent);
            SetRectOffsets(go.GetComponent<RectTransform>(), anchorMin, anchorMax, Vector2.zero, Vector2.zero);

            ZMImage bg = go.AddComponent<ZMImage>();
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(8f);
            bg.raycastTarget = true;

            ZMText label = CreateZMText("Label", go.transform, font, title, 18f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
            label.EnableEmojiPreprocess = true;
            SetRectOffsets(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(6f, 2f), new Vector2(-6f, -2f));

            ZMToggle toggle = go.AddComponent<ZMToggle>();
            toggle.targetGraphic = bg;
            toggle.TargetColorGraphic = bg;
            toggle.UseColorTransition = true;
            toggle.OnColor = new Color(0.145f, 0.302f, 0.565f, 1f);
            toggle.OffColor = new Color(0.118f, 0.161f, 0.231f, 0.7f);
            toggle.TargetText = label;
            toggle.UseTextStyleTransition = true;
            toggle.TextOnColor = ColTextPrimary;
            toggle.TextOffColor = ColTextMuted;
            toggle.CooldownOverride = 0f;
            toggle.SetIsOnWithoutNotify(isOn);
            return toggle;
        }

        private static void BuildCard11_ProgressBar(RectTransform card, TMP_FontAsset font, SerializedObject ctrlSo)
        {
            CreateCardHeader(card, font, "11. ZMProgressBar 血条 / SDF 滑条 & ZMDropdown 下拉框",
                "1%~5% SDF 防变形血条 · 可拖拽圆角滑块把手 · Sub-Canvas 动静隔离 SDF 下拉菜单");

            // 1. 双层追赶血条 + 3 按钮
            ZMProgressBar hpBar = CreateDemoProgressBar(
                "HpProgressBar", card, font,
                new Vector2(0f, 0.65f), new Vector2(1f, 0.77f), new Vector2(24f, 0f), new Vector2(-24f, 0f),
                Hex("#EF4444"), Hex("#FBBF24"), ZMProgressBufferMode.DamageCatchUp, ZMProgressTextFormat.CurrentOverMax, 1000f, 650f);

            ZMButton critBtn = CreateActionButton("HpCritButton", card, font, "暴击扣血", ColBtnRed, 16.5f);
            SetRectOffsets(critBtn.GetComponent<RectTransform>(), new Vector2(0f, 0.52f), new Vector2(0.32f, 0.62f), new Vector2(24f, 0f), Vector2.zero);
            SetButtonCooldown(critBtn, 0.05f);

            ZMButton lowBtn = CreateActionButton("HpLowPercentButton", card, font, "极限 3%", ColBtnAmber, 16.5f);
            SetRectOffsets(lowBtn.GetComponent<RectTransform>(), new Vector2(0.34f, 0.52f), new Vector2(0.66f, 0.62f), Vector2.zero, Vector2.zero);
            SetButtonCooldown(lowBtn, 0.05f);

            ZMButton healBtn = CreateActionButton("HpHealButton", card, font, "满血恢复", ColBtnGreen, 16.5f);
            SetRectOffsets(healBtn.GetComponent<RectTransform>(), new Vector2(0.68f, 0.52f), new Vector2(1f, 0.62f), Vector2.zero, new Vector2(-24f, 0f));
            SetButtonCooldown(healBtn, 0.05f);

            // 2. 中间行左：可拖拽 SDF 滑条 (ZMProgressBar Slider 模式 + 圆形把手)；中间行右：ZMDropdown 单 Pass SDF 圆角下拉选择框
            ZMText sliderTitle = CreateZMText("SliderLabel", card, font, "SDF 可拖拽音量滑条 (拖拽把手)", 14.5f, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.MidlineLeft);
            SetRectOffsets(sliderTitle.rectTransform, new Vector2(0f, 0.41f), new Vector2(0.49f, 0.49f), new Vector2(24f, 0f), Vector2.zero);

            ZMProgressBar volSlider = CreateDemoSdfSlider(
                "VolumeSdfSlider", card, font,
                new Vector2(0f, 0.27f), new Vector2(0.49f, 0.40f), new Vector2(24f, 0f), Vector2.zero,
                72f);

            ZMText ddTitle = CreateZMText("DropdownLabel", card, font, "ZMDropdown (Sub-Canvas 自动翻转)", 14.5f, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.MidlineLeft);
            SetRectOffsets(ddTitle.rectTransform, new Vector2(0.52f, 0.41f), new Vector2(1f, 0.49f), Vector2.zero, new Vector2(-24f, 0f));

            ZMDropdown qualityDropdown = CreateDemoDropdown(
                "QualityDropdown", card, font,
                new Vector2(0.52f, 0.26f), new Vector2(1f, 0.41f), Vector2.zero, new Vector2(-24f, 0f));

            // 3. 底部行：跨级经验条 + Lv.12 徽章 + 跨级触发按钮
            GameObject expRow = CreateStretchedRect("ExpRow", card);
            SetRectOffsets(expRow.GetComponent<RectTransform>(), new Vector2(0f, 0.05f), new Vector2(1f, 0.19f), new Vector2(24f, 0f), new Vector2(-24f, 0f));

            GameObject lvBadge = CreateStretchedRect("LevelBadge", expRow.transform);
            SetRectOffsets(lvBadge.GetComponent<RectTransform>(), new Vector2(0f, 0.08f), new Vector2(0.13f, 0.92f), Vector2.zero, Vector2.zero);
            ZMImage lvBg = lvBadge.AddComponent<ZMImage>();
            lvBg.color = Hex("#1D4ED8");
            lvBg.ShapeMode = ZMShapeMode.RoundedRect;
            lvBg.SetCornerRadii(10f);
            lvBg.SetOutline(1.5f, ColAccentSky);
            lvBg.raycastTarget = false;

            ZMText lvText = CreateZMText("ExpLevelText", lvBadge.transform, font, "Lv.12", 17f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
            SetRectOffsets(lvText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            ZMProgressBar expBar = CreateDemoProgressBar(
                "ExpProgressBar", expRow.transform, font,
                new Vector2(0.15f, 0.12f), new Vector2(0.68f, 0.88f), Vector2.zero, Vector2.zero,
                Hex("#22C55E"), Hex("#38BDF8"), ZMProgressBufferMode.None, ZMProgressTextFormat.Percent, 100f, 40f);

            ZMButton expBtn = CreateActionButton("ExpCrossLevelButton", expRow.transform, font, "跨级 +145%", ColBtnBlue, 16.5f);
            SetRectOffsets(expBtn.GetComponent<RectTransform>(), new Vector2(0.70f, 0.05f), new Vector2(1f, 0.95f), Vector2.zero, Vector2.zero);
            SetButtonCooldown(expBtn, 0.1f);

            ctrlSo.FindProperty("m_HpProgressBar").objectReferenceValue = hpBar;
            ctrlSo.FindProperty("m_HpCritButton").objectReferenceValue = critBtn;
            ctrlSo.FindProperty("m_HpLowPercentButton").objectReferenceValue = lowBtn;
            ctrlSo.FindProperty("m_HpHealButton").objectReferenceValue = healBtn;
            ctrlSo.FindProperty("m_VolumeSlider").objectReferenceValue = volSlider;
            ctrlSo.FindProperty("m_QualityDropdown").objectReferenceValue = qualityDropdown;
            ctrlSo.FindProperty("m_ExpProgressBar").objectReferenceValue = expBar;
            ctrlSo.FindProperty("m_ExpLevelText").objectReferenceValue = lvText;
            ctrlSo.FindProperty("m_ExpCrossLevelButton").objectReferenceValue = expBtn;
        }

        private static ZMProgressBar CreateDemoSdfSlider(
            string name,
            Transform parent,
            TMP_FontAsset font,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            float initialValue)
        {
            GameObject go = CreateStretchedRect(name, parent);
            SetRectOffsets(go.GetComponent<RectTransform>(), anchorMin, anchorMax, offsetMin, offsetMax);

            ZMImage bg = go.AddComponent<ZMImage>();
            bg.color = ColSubPanel;
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(12f);
            bg.SetOutline(1.5f, ColCardBorder);
            bg.raycastTarget = true;

            GameObject track = CreateStretchedRect("Track", go.transform);
            SetRectOffsets(track.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(6f, 6f), new Vector2(-6f, -6f));

            GameObject fillGo = CreateStretchedRect("MainFill", track.transform);
            ZMImage fill = fillGo.AddComponent<ZMImage>();
            fill.color = Hex("#0EA5E9");
            fill.ShapeMode = ZMShapeMode.RoundedRect;
            fill.SetCornerRadii(9f);
            fill.raycastTarget = false;

            var handleGo = new GameObject("Handle", typeof(RectTransform));
            handleGo.layer = 5;
            handleGo.transform.SetParent(track.transform, false);
            RectTransform handleRt = handleGo.GetComponent<RectTransform>();
            handleRt.sizeDelta = new Vector2(30f, 30f);
            ZMImage handleImg = handleGo.AddComponent<ZMImage>();
            handleImg.ShapeMode = ZMShapeMode.Circle;
            handleImg.color = Color.white;
            handleImg.SetOutline(3f, Hex("#2563EB"));
            handleImg.raycastTarget = false;

            ZMText valTxt = CreateZMText("ValueText", go.transform, font, "72%", 16f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
            SetRectOffsets(valTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            ZMProgressBar slider = go.AddComponent<ZMProgressBar>();
            slider.BackgroundImage = bg;
            slider.FillImage = fill;
            slider.ValueText = valTxt;
            slider.HandleRect = handleRt;
            slider.BufferMode = ZMProgressBufferMode.None;
            slider.TextFormat = ZMProgressTextFormat.Percent;
            slider.BaseCornerRadius = 9f;
            slider.InteractableDrag = true;
            slider.WholeNumbers = true;
            slider.SetRange(initialValue, 100f, instant: true, minValue: 0f);
            return slider;
        }

        private static ZMDropdown CreateDemoDropdown(
            string name,
            Transform parent,
            TMP_FontAsset font,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            GameObject go = CreateStretchedRect(name, parent);
            SetRectOffsets(go.GetComponent<RectTransform>(), anchorMin, anchorMax, offsetMin, offsetMax);

            ZMImage bg = go.AddComponent<ZMImage>();
            bg.color = Hex("#152036");
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(12f);
            bg.SetOutline(1.5f, Hex("#38BDF8"));
            bg.raycastTarget = true;

            ZMText caption = CreateZMText("CaptionText", go.transform, font, "🔥 极高画质 (60帧)", 16.5f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.MidlineLeft);
            caption.EnableEmojiPreprocess = true;
            SetRectOffsets(caption.rectTransform, Vector2.zero, Vector2.one, new Vector2(14f, 2f), new Vector2(-36f, -2f));
            caption.enableWordWrapping = false;
            caption.overflowMode = TextOverflowModes.Ellipsis;

            var arrowGo = new GameObject("Arrow", typeof(RectTransform));
            arrowGo.layer = 5;
            arrowGo.transform.SetParent(go.transform, false);
            RectTransform arrowRt = arrowGo.GetComponent<RectTransform>();
            arrowRt.anchorMin = new Vector2(1f, 0.5f);
            arrowRt.anchorMax = new Vector2(1f, 0.5f);
            arrowRt.pivot = new Vector2(0.5f, 0.5f);
            arrowRt.sizeDelta = new Vector2(26f, 26f);
            arrowRt.anchoredPosition = new Vector2(-18f, 0f);
            ZMText arrowTxt = arrowGo.AddComponent<ZMText>();
            arrowTxt.font = font;
            arrowTxt.text = "v";
            arrowTxt.fontSize = 17f;
            arrowTxt.fontStyle = FontStyles.Bold;
            arrowTxt.color = ColAccentSky;
            arrowTxt.alignment = TextAlignmentOptions.Center;
            arrowTxt.raycastTarget = false;

            ZMDropdown dd = go.AddComponent<ZMDropdown>();
            dd.targetGraphic = bg;
            dd.BackgroundImage = bg;
            dd.CaptionText = caption;
            dd.ArrowRect = arrowRt;
            dd.OptionItemHeight = 40f;
            dd.ItemFontSize = 16.5f;
            dd.SetOptions(new[]
            {
                "🔥 极高画质 (60帧)",
                "⚡ 竞技高刷 (120帧)",
                "💚 节能省电 (30帧)"
            }, initialIndex: 0, notify: false);
            return dd;
        }

        private static ZMProgressBar CreateDemoProgressBar(
            string name,
            Transform parent,
            TMP_FontAsset font,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Color fillCol,
            Color bufferCol,
            ZMProgressBufferMode mode,
            ZMProgressTextFormat textFmt,
            float maxVal,
            float curVal)
        {
            GameObject go = CreateStretchedRect(name, parent);
            SetRectOffsets(go.GetComponent<RectTransform>(), anchorMin, anchorMax, offsetMin, offsetMax);

            ZMImage bg = go.AddComponent<ZMImage>();
            bg.color = ColSubPanel;
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(14f);
            bg.SetOutline(1.5f, ColCardBorder);
            bg.raycastTarget = false;

            GameObject track = CreateStretchedRect("Track", go.transform);
            SetRectOffsets(track.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(4f, 4f), new Vector2(-4f, -4f));

            GameObject bufGo = CreateStretchedRect("BufferFill", track.transform);
            ZMImage buf = bufGo.AddComponent<ZMImage>();
            buf.color = bufferCol;
            buf.ShapeMode = ZMShapeMode.RoundedRect;
            buf.SetCornerRadii(11f);
            buf.raycastTarget = false;

            GameObject fillGo = CreateStretchedRect("MainFill", track.transform);
            ZMImage fill = fillGo.AddComponent<ZMImage>();
            fill.color = fillCol;
            fill.ShapeMode = ZMShapeMode.RoundedRect;
            fill.SetCornerRadii(11f);
            fill.raycastTarget = false;

            ZMText valTxt = CreateZMText("ValueText", go.transform, font, string.Empty, 17.5f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
            SetRectOffsets(valTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            ZMProgressBar bar = go.AddComponent<ZMProgressBar>();
            bar.BackgroundImage = bg;
            bar.BufferImage = buf;
            bar.FillImage = fill;
            bar.ValueText = valTxt;
            bar.BufferMode = mode;
            bar.TextFormat = textFmt;
            bar.BaseCornerRadius = 11f;
            bar.BufferHoldDelay = 0.35f;
            bar.BufferCatchUpSpeed = 1.4f;
            bar.SetRange(curVal, maxVal, instant: true);
            return bar;
        }

        private static void BuildCard12_TooltipToast(RectTransform card, TMP_FontAsset font, ZMTooltip tooltip, SerializedObject ctrlSo)
        {
            CreateCardHeader(card, font, "12. ZMTooltip 四向防出屏气泡 & ZMToast 防刷屏队列",
                "紧贴屏幕边缘自动翻转对准目标 · 0 Overdraw 空白关闭 · 相同飘字 0-GC 合并 ×N 角标");

            // 1. 4 个不同边缘方位的装备槽位（含紧贴右侧与底部的边界测试槽位）
            GameObject slotsPanel = CreateStretchedRect("TooltipSlotsPanel", card);
            SetRectOffsets(slotsPanel.GetComponent<RectTransform>(), new Vector2(0f, 0.36f), new Vector2(1f, 0.78f), new Vector2(24f, 0f), new Vector2(-24f, 0f));
            AddSubPanelStyle(slotsPanel);

            CreateTooltipItemSlot(slotsPanel.transform, font, "SwordSlot",
                new Vector2(0.02f, 0.14f), new Vector2(0.24f, 0.86f),
                "⚔️\n破晓神剑", Hex("#1D4ED8"), tooltip,
                "⚔️ 破晓神剑 · 神话", "物理攻击 +680 · 附带灼烧特效 🔥\n点击外部空白零 Overdraw 自动关闭", ZMTooltipPlacement.Top);

            CreateTooltipItemSlot(slotsPanel.transform, font, "ShieldSlot",
                new Vector2(0.26f, 0.14f), new Vector2(0.48f, 0.86f),
                "🛡️\n苍穹圣盾", Hex("#0F766E"), tooltip,
                "🛡️ 苍穹圣盾 · 史诗", "护甲 +520 · 格挡减伤 30% ✨\n首选上方弹出，空间充足保持居中", ZMTooltipPlacement.Top);

            CreateTooltipItemSlot(slotsPanel.transform, font, "BottomGemSlot",
                new Vector2(0.50f, 0.14f), new Vector2(0.72f, 0.86f),
                "💎\n底部防出屏", Hex("#6D28D9"), tooltip,
                "💎 底部边界自适应宝石", "首选下方弹出时检测底部边距，\n不足时自动翻转至上方并反转箭头 ↑", ZMTooltipPlacement.Bottom);

            CreateTooltipItemSlot(slotsPanel.transform, font, "EdgeRingSlot",
                new Vector2(0.74f, 0.14f), new Vector2(0.98f, 0.86f),
                "👑\n边缘自适应", Hex("#B45309"), tooltip,
                "👑 破界星辰冠冕 · 传说", "紧贴屏幕右侧自动翻转至左侧 ←\n暴击率 +18% · 攻击力 +420 ✨", ZMTooltipPlacement.Right);

            ZMText tipHint = CreateZMText("TooltipToastHint", card, font,
                "点击上方任意装备查看自动翻转箭头气泡 · 点击下方按钮测试 0-GC 合并飘字与多色队列",
                16f, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.MidlineLeft);
            SetRectOffsets(tipHint.rectTransform, new Vector2(0f, 0.22f), new Vector2(1f, 0.34f), new Vector2(24f, 0f), new Vector2(-24f, 0f));

            ZMButton spamBtn = CreateActionButton("ToastSpamButton", card, font, "连点防刷屏合并 Toast (×N)", ColBtnAmber, 18.5f);
            SetRectOffsets(spamBtn.GetComponent<RectTransform>(), new Vector2(0f, 0.05f), new Vector2(0.53f, 0.20f), new Vector2(24f, 0f), Vector2.zero);
            SetButtonCooldown(spamBtn, 0f);

            ZMButton cycleBtn = CreateActionButton("ToastCycleButton", card, font, "随机多色飘字队列", ColBtnPurple, 18.5f);
            SetRectOffsets(cycleBtn.GetComponent<RectTransform>(), new Vector2(0.55f, 0.05f), new Vector2(1f, 0.20f), Vector2.zero, new Vector2(-24f, 0f));
            SetButtonCooldown(cycleBtn, 0f);

            ctrlSo.FindProperty("m_ToastSpamButton").objectReferenceValue = spamBtn;
            ctrlSo.FindProperty("m_ToastCycleButton").objectReferenceValue = cycleBtn;
        }

        private static void CreateTooltipItemSlot(
            Transform parent,
            TMP_FontAsset font,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string label,
            Color bgColor,
            ZMTooltip tooltip,
            string tipTitle,
            string tipBody,
            ZMTooltipPlacement preferred)
        {
            GameObject go = CreateStretchedRect(name, parent);
            SetRectOffsets(go.GetComponent<RectTransform>(), anchorMin, anchorMax, Vector2.zero, Vector2.zero);

            ZMImage bg = go.AddComponent<ZMImage>();
            bg.color = bgColor;
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(12f);
            bg.SetOutline(1.5f, ColCardBorder);
            bg.raycastTarget = true;
            bg.raycastPadding = ZMButton.DefaultRaycastPadding;

            ZMButton btn = go.AddComponent<ZMButton>();
            btn.targetGraphic = bg;
            SetButtonCooldown(btn, 0f);

            ZMText txt = CreateZMText("SlotLabel", go.transform, font, label, 18f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
            txt.EnableEmojiPreprocess = true;
            SetRectOffsets(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(6f, 6f), new Vector2(-6f, -6f));

            ZMTooltipTrigger trigger = go.AddComponent<ZMTooltipTrigger>();
            trigger.Title = tipTitle;
            trigger.Body = tipBody;
            trigger.PreferredPlacement = preferred;
            trigger.TriggerMode = ZMTooltipTriggerMode.Click;
            trigger.CustomTooltip = tooltip;
        }

        private static ZMImage CreateSdfSampleSlot(
            Transform parent,
            TMP_FontAsset font,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 shapeSize,
            ZMShapeMode mode,
            Vector4 radii,
            float outlineW,
            Color outlineCol,
            Color fillCol,
            string innerText,
            string caption)
        {
            GameObject slot = CreateStretchedRect(name + "_Slot", parent);
            SetRectOffsets(slot.GetComponent<RectTransform>(), anchorMin, anchorMax, Vector2.zero, Vector2.zero);
            AddSubPanelStyle(slot);

            var shapeGo = new GameObject(name, typeof(RectTransform));
            shapeGo.layer = 5;
            shapeGo.transform.SetParent(slot.transform, false);
            RectTransform rt = shapeGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.62f);
            rt.anchorMax = new Vector2(0.5f, 0.62f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = shapeSize;

            ZMImage img = shapeGo.AddComponent<ZMImage>();
            img.color = fillCol;
            img.ShapeMode = mode;
            if (mode == ZMShapeMode.RoundedRect) img.CornerRadii = radii;
            img.SetOutline(outlineW, outlineCol);
            img.raycastTarget = false;

            ZMText inside = CreateZMText("InnerText", shapeGo.transform, font, innerText, 24f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
            inside.EnableEmojiPreprocess = true;
            SetRectOffsets(inside.rectTransform, Vector2.zero, Vector2.one, new Vector2(6f, 4f), new Vector2(-6f, -4f));

            ZMText cap = CreateZMText("Caption", slot.transform, font, caption, 16f, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Center);
            SetRectOffsets(cap.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.26f), new Vector2(6f, 4f), new Vector2(-6f, 0f));

            return img;
        }

        private static RectTransform CreateCard(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            GameObject go = CreateStretchedRect(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            ZMImage cardImg = go.AddComponent<ZMImage>();
            cardImg.color = ColCardBg;
            cardImg.ShapeMode = ZMShapeMode.RoundedRect;
            cardImg.SetCornerRadii(16f);
            cardImg.SetOutline(1.5f, ColCardBorder);
            cardImg.raycastTarget = false;
            return rt;
        }

        private static void CreateCardHeader(RectTransform card, TMP_FontAsset font, string title, string desc)
        {
            ZMText titleTmp = CreateZMText("CardTitle", card, font, title, 22.5f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
            SetRectOffsets(titleTmp.rectTransform, new Vector2(0f, 0.88f), new Vector2(1f, 1f), new Vector2(24f, 0f), new Vector2(-24f, -12f));

            ZMText descTmp = CreateZMText("CardDesc", card, font, desc, 15.5f, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Left);
            SetRectOffsets(descTmp.rectTransform, new Vector2(0f, 0.80f), new Vector2(1f, 0.89f), new Vector2(24f, 0f), new Vector2(-24f, 0f));
        }

        private static ZMButton CreateActionButton(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string labelText,
            Color bgColor,
            float fontSize)
        {
            GameObject go = CreateStretchedRect(name, parent);
            ZMImage bg = go.AddComponent<ZMImage>();
            bg.color = bgColor;
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(10f);
            bg.raycastTarget = true;
            bg.raycastPadding = ZMButton.DefaultRaycastPadding;

            ZMButton btn = go.AddComponent<ZMButton>();
            btn.targetGraphic = bg;

            ZMText label = CreateZMText("Label", go.transform, font, labelText, fontSize, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
            SetRectOffsets(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(10f, 4f), new Vector2(-10f, -4f));

            return btn;
        }

        private static void SetButtonCooldown(ZMButton button, float cooldownSeconds)
        {
            var so = new SerializedObject(button);
            so.FindProperty("m_CooldownOverride").floatValue = cooldownSeconds;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static ZMText CreateZMText(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string content,
            float fontSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            ZMText tmp = go.AddComponent<ZMText>();
            if (font != null)
            {
                tmp.font = font;
                if (font.material != null)
                {
                    tmp.fontSharedMaterial = font.material;
                }
                var tmpSo = new SerializedObject(tmp);
                SerializedProperty fontProp = tmpSo.FindProperty("m_fontAsset");
                if (fontProp != null) fontProp.objectReferenceValue = font;
                SerializedProperty matProp = tmpSo.FindProperty("m_sharedMaterial");
                if (matProp != null && font.material != null) matProp.objectReferenceValue = font.material;
                tmpSo.ApplyModifiedPropertiesWithoutUndo();
            }
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.enableWordWrapping = true;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            EditorUtility.SetDirty(tmp);
            return tmp;
        }

        private static void AddSubPanelStyle(GameObject go)
        {
            ZMImage img = go.AddComponent<ZMImage>();
            img.color = ColSubPanel;
            img.ShapeMode = ZMShapeMode.RoundedRect;
            img.SetCornerRadii(10f);
            img.SetOutline(1f, ColCardBorder);
            img.raycastTarget = false;
        }

        private static GameObject CreateStretchedRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return go;
        }

        private static GameObject CreateAnchoredRect(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return go;
        }

        private static void SetRectOffsets(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        private static TMP_FontAsset BuildOrLoadCjkFontAsset(TMP_FontAsset arabicFallback)
        {
            string fullPath = Path.GetFullPath(DemoFontAssetPath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            if (File.Exists(fullPath))
            {
                AssetDatabase.DeleteAsset(DemoFontAssetPath);
            }

            string fontFile = FindSystemCjkFontFile();
            if (string.IsNullOrEmpty(fontFile))
            {
                throw new InvalidOperationException("No system CJK TrueType/TTC font found for baking ZMUIKitDemo_CJK_SDF.");
            }

            Font osFont = new Font(fontFile);
            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                osFont,
                34,
                4,
                GlyphRenderMode.SDFAA,
                2048,
                2048,
                AtlasPopulationMode.Dynamic,
                enableMultiAtlasSupport: true);

            if (fontAsset == null)
            {
                UnityEngine.Object.DestroyImmediate(osFont);
                throw new InvalidOperationException($"TMP_FontAsset.CreateFontAsset failed for font: {fontFile}");
            }

            fontAsset.name = Path.GetFileNameWithoutExtension(DemoFontAssetPath);

            string prebakeChars = BuildDemoPrebakeCharacterSet();
            fontAsset.TryAddCharacters(prebakeChars, out string missingChars);
            if (!string.IsNullOrEmpty(missingChars))
            {
                Debug.LogWarning($"[ZMUIKitDemo] Prebake CJK missing chars ({missingChars.Length}): {missingChars}");
            }

            fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;
            if (arabicFallback != null)
            {
                fontAsset.fallbackFontAssetTable = new List<TMP_FontAsset> { arabicFallback };
            }

            ClearSourceFontFileRef(fontAsset);
            PersistTmpFontAsset(fontAsset, DemoFontAssetPath);
            UnityEngine.Object.DestroyImmediate(osFont);

            Debug.Log($"[ZMUIKitDemo] Baked CJK SDF font from {Path.GetFileName(fontFile)} with {fontAsset.characterTable.Count} pre-baked glyphs.");
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DemoFontAssetPath);
        }

        private static TMP_FontAsset BuildOrLoadArabicFontAsset()
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DemoArabicFontAssetPath);
            string fontFile = FindSystemArabicFontFile();
            if (existing != null && (string.IsNullOrEmpty(fontFile) || fontFile.IndexOf("IBMPlexSansArabic", StringComparison.OrdinalIgnoreCase) < 0))
            {
                return existing;
            }

            string fullPath = Path.GetFullPath(DemoArabicFontAssetPath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            if (File.Exists(fullPath))
            {
                AssetDatabase.DeleteAsset(DemoArabicFontAssetPath);
            }

            if (string.IsNullOrEmpty(fontFile))
            {
                Debug.LogWarning("[ZMUIKitDemo] No system Arabic font found; skipping ZMUIKitDemo_Arabic_SDF.");
                return null;
            }

            Font osFont = new Font(fontFile);
            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                osFont,
                64,
                6,
                GlyphRenderMode.SDFAA,
                2048,
                1024,
                AtlasPopulationMode.Dynamic,
                enableMultiAtlasSupport: true);

            if (fontAsset == null)
            {
                UnityEngine.Object.DestroyImmediate(osFont);
                throw new InvalidOperationException($"TMP_FontAsset.CreateFontAsset failed for Arabic font: {fontFile}");
            }

            fontAsset.name = Path.GetFileNameWithoutExtension(DemoArabicFontAssetPath);
            // Critical: synthetic boldSpacing pulls cursive Arabic ligatures apart with 1-2px gaps!
            fontAsset.boldSpacing = 0f;

            // 预烘焙标准阿拉伯字母 (U+0621..U+0652) + 完整连字 Presentation Forms-B (U+FE70..U+FEFC) + 标点
            var sb = new StringBuilder(420);
            for (int cp = 0x0621; cp <= 0x0652; cp++) sb.Append((char)cp);
            for (int cp = 0xFE70; cp <= 0xFEFC; cp++) sb.Append((char)cp);
            sb.Append('\u060C').Append('\u061B').Append('\u061F').Append('\u0670');

            fontAsset.TryAddCharacters(sb.ToString(), out _);

            // 微调 U+FE80..U+FEFC 连笔字形的 horizontalAdvance，抵消 SDF 0.5 等值面边缘微缩，实现 0 接缝一体连笔
            TightenArabicCursiveGlyphAdvance(fontAsset, 1.35f);

            fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;
            ClearSourceFontFileRef(fontAsset);
            PersistTmpFontAsset(fontAsset, DemoArabicFontAssetPath);
            UnityEngine.Object.DestroyImmediate(osFont);

            Debug.Log($"[ZMUIKitDemo] Baked Arabic SDF font from {Path.GetFileName(fontFile)} with {fontAsset.characterTable.Count} glyphs (64pt SDFAA, cursive seam-tightened, boldSpacing=0).");
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DemoArabicFontAssetPath);
        }

        private static void TightenArabicCursiveGlyphAdvance(TMP_FontAsset fontAsset, float overlapPx)
        {
            if (fontAsset == null || fontAsset.characterTable == null || fontAsset.glyphTable == null) return;

            var glyphByIndex = new Dictionary<uint, UnityEngine.TextCore.Glyph>(fontAsset.glyphTable.Count);
            for (int i = 0; i < fontAsset.glyphTable.Count; i++)
            {
                UnityEngine.TextCore.Glyph g = fontAsset.glyphTable[i];
                if (g != null) glyphByIndex[g.index] = g;
            }

            int adjusted = 0;
            for (int i = 0; i < fontAsset.characterTable.Count; i++)
            {
                TMP_Character ch = fontAsset.characterTable[i];
                if (ch == null) continue;
                uint u = ch.unicode;
                // Only tighten Arabic Presentation Forms-B connecting glyphs (U+FE80..U+FEFC)
                if (u < 0xFE80 || u > 0xFEFC) continue;
                if (!glyphByIndex.TryGetValue(ch.glyphIndex, out UnityEngine.TextCore.Glyph glyph)) continue;

                UnityEngine.TextCore.GlyphMetrics m = glyph.metrics;
                if (m.horizontalAdvance > overlapPx + 4f)
                {
                    m.horizontalAdvance -= overlapPx;
                    glyph.metrics = m;
                    adjusted++;
                }
            }

            fontAsset.ReadFontAssetDefinition();
            Debug.Log($"[ZMUIKitDemo] Tightened {adjusted} Arabic Presentation Forms-B cursive glyph advances by -{overlapPx:F2}px for seamless SDF joins.");
        }

        private static void ClearSourceFontFileRef(TMP_FontAsset fontAsset)
        {
            var fontSo = new SerializedObject(fontAsset);
            SerializedProperty srcFontProp = fontSo.FindProperty("m_SourceFontFile");
            if (srcFontProp != null)
            {
                srcFontProp.objectReferenceValue = null;
                fontSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void PersistTmpFontAsset(TMP_FontAsset fontAsset, string assetPath)
        {
            AssetDatabase.CreateAsset(fontAsset, assetPath);

            if (fontAsset.material != null)
            {
                fontAsset.material.name = fontAsset.name + "_Material";
                ZMMaterialPool.ResetTmpFontDefaultMaterial(fontAsset.material);
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            if (fontAsset.atlasTextures != null)
            {
                for (int i = 0; i < fontAsset.atlasTextures.Length; i++)
                {
                    Texture2D tex = fontAsset.atlasTextures[i];
                    if (tex == null) continue;
                    tex.name = $"{fontAsset.name}_Atlas_{i}";
                    AssetDatabase.AddObjectToAsset(tex, fontAsset);
                }
            }

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            UnityEngine.Object[] subs = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            bool hasMat = false;
            bool hasTex = false;
            for (int i = 0; i < subs.Length; i++)
            {
                if (subs[i] is Material) hasMat = true;
                if (subs[i] is Texture2D) hasTex = true;
            }
            if (!hasMat || !hasTex)
            {
                throw new InvalidOperationException($"{assetPath} persistence check failed (hasMat={hasMat}, hasTex={hasTex}).");
            }
        }

        private static void CleanDefaultFontMaterials(params TMP_FontAsset[] extraFonts)
        {
            var fontsToClean = new List<TMP_FontAsset>();
            if (extraFonts != null)
            {
                for (int i = 0; i < extraFonts.Length; i++)
                {
                    if (extraFonts[i] != null) fontsToClean.Add(extraFonts[i]);
                }
            }

            TMP_FontAsset liberation = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            if (liberation != null) fontsToClean.Add(liberation);

            for (int i = 0; i < fontsToClean.Count; i++)
            {
                Material mat = fontsToClean[i].material;
                if (mat == null) continue;
                ZMMaterialPool.ResetTmpFontDefaultMaterial(mat);
                ShaderUtilities.UpdateShaderRatios(mat);
                EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();
        }

        private static void RegisterFallbackFontsInTmpSettings(TMP_FontAsset cjkFont, TMP_FontAsset arabicFont)
        {
            TMP_Settings settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
            if (settings == null) return;

            var so = new SerializedObject(settings);
            SerializedProperty fallbacksProp = so.FindProperty("m_fallbackFontAssets");
            if (fallbacksProp != null && fallbacksProp.isArray)
            {
                // Prune any stale null/missing fallback entries from prior re-bakes
                for (int i = fallbacksProp.arraySize - 1; i >= 0; i--)
                {
                    if (fallbacksProp.GetArrayElementAtIndex(i).objectReferenceValue == null)
                    {
                        fallbacksProp.DeleteArrayElementAtIndex(i);
                    }
                }
                AppendUniqueObject(fallbacksProp, cjkFont);
                AppendUniqueObject(fallbacksProp, arabicFont);
            }

            SerializedProperty defaultSpriteProp = so.FindProperty("m_defaultSpriteAsset");
            TMP_SpriteAsset liteEmoji = Resources.Load<TMP_SpriteAsset>(ZMEmojiService.DefaultLiteSpriteAssetPath);
            if (defaultSpriteProp != null && liteEmoji != null)
            {
                UnityEngine.Object currentDefault = defaultSpriteProp.objectReferenceValue;
                if (currentDefault == null || string.Equals(currentDefault.name, "EmojiOne", StringComparison.Ordinal))
                {
                    defaultSpriteProp.objectReferenceValue = liteEmoji;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        private static void AppendUniqueObject(SerializedProperty arrayProp, UnityEngine.Object obj)
        {
            if (obj == null) return;
            for (int i = 0; i < arrayProp.arraySize; i++)
            {
                if (arrayProp.GetArrayElementAtIndex(i).objectReferenceValue == obj) return;
            }
            int idx = arrayProp.arraySize;
            arrayProp.InsertArrayElementAtIndex(idx);
            arrayProp.GetArrayElementAtIndex(idx).objectReferenceValue = obj;
        }

        private static void VerifyDemoSceneIntegrity()
        {
            Scene opened = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
            if (!opened.IsValid())
            {
                throw new InvalidOperationException("Failed to reopen Demo scene for verification.");
            }

            Canvas.ForceUpdateCanvases();

            ZMUIKitDemoController ctrl = UnityEngine.Object.FindObjectOfType<ZMUIKitDemoController>();
            if (ctrl == null)
            {
                throw new InvalidOperationException("ZMUIKitDemoController missing in Demo scene.");
            }

            var so = new SerializedObject(ctrl);
            SerializedProperty iter = so.GetIterator();
            while (iter.NextVisible(true))
            {
                if (iter.propertyType == SerializedPropertyType.ObjectReference && iter.objectReferenceValue == null)
                {
                    throw new InvalidOperationException($"Null serialized reference on ZMUIKitDemoController: {iter.name}");
                }
            }

            TMP_FontAsset expectedCjkFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DemoFontAssetPath);
            TMP_FontAsset expectedArabicFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DemoArabicFontAssetPath);
            TMP_FontAsset liberationFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");

            // 校验全部默认字体共享材质未被污染（零 OUTLINE_ON / UNDERLAY_ON）
            TMP_FontAsset[] checkFonts = { expectedCjkFont, expectedArabicFont, liberationFont };
            for (int i = 0; i < checkFonts.Length; i++)
            {
                if (checkFonts[i] != null && checkFonts[i].material != null)
                {
                    if (checkFonts[i].material.IsKeywordEnabled("OUTLINE_ON") || checkFonts[i].material.IsKeywordEnabled("UNDERLAY_ON"))
                    {
                        throw new InvalidOperationException($"Default font material polluted on '{checkFonts[i].name}'!");
                    }
                }
            }

            ZMText[] texts = UnityEngine.Object.FindObjectsOfType<ZMText>(includeInactive: true);
            int spriteRenderedTexts = 0;
            int missingGlyphCount = 0;
            for (int i = 0; i < texts.Length; i++)
            {
                ZMText t = texts[i];
                if (expectedCjkFont != null && t.font != expectedCjkFont)
                {
                    throw new InvalidOperationException($"ZMText '{t.name}' primary font is '{(t.font != null ? t.font.name : "null")}', expected '{expectedCjkFont.name}'.");
                }

                // 校验每一个中文/可见字符均在预烘焙字库或 Fallback 中存在（EditMode 0 方块字！）
                string raw = t.text;
                if (!string.IsNullOrEmpty(raw))
                {
                    for (int k = 0; k < raw.Length; k++)
                    {
                        char ch = raw[k];
                        if (ch >= 0x4E00 && ch <= 0x9FFF)
                        {
                            if (!t.font.HasCharacter(ch, searchFallbacks: true))
                            {
                                missingGlyphCount++;
                                Debug.LogError($"[ZMUIKitDemo] Missing CJK glyph '{ch}' (U+{(int)ch:X4}) on ZMText '{t.name}'.");
                            }
                        }
                    }
                }

                if (!t.gameObject.activeInHierarchy) continue;

                t.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
                Rect r = t.rectTransform.rect;
                if (r.width <= 0f || r.height <= 0f)
                {
                    throw new InvalidOperationException($"Zero-sized RectTransform on ZMText '{t.name}': {r.size}");
                }

                for (int c = 0; c < t.textInfo.characterCount; c++)
                {
                    if (t.textInfo.characterInfo[c].elementType == TMP_TextElementType.Sprite)
                    {
                        spriteRenderedTexts++;
                        break;
                    }
                }
            }

            if (missingGlyphCount > 0)
            {
                throw new InvalidOperationException($"Demo scene has {missingGlyphCount} missing CJK glyph(s)!");
            }

            if (spriteRenderedTexts < 3)
            {
                throw new InvalidOperationException($"Expected >= 3 ZMText nodes rendering Emoji sprites, got {spriteRenderedTexts}.");
            }

            Debug.Log($"[ZMUIKitDemo] Verification passed: {texts.Length} ZMText nodes (all using {expectedCjkFont.name}), 0 missing CJK glyphs, {spriteRenderedTexts} render live Emoji sprites, 0 null refs.");
        }

        private static string FindSystemCjkFontFile()
        {
            string[] candidates =
            {
                "/System/Library/Fonts/Hiragino Sans GB.ttc",
                "/System/Library/Fonts/STHeiti Medium.ttc",
                "/System/Library/Fonts/Supplemental/Arial Unicode.ttf",
                "/System/Library/Fonts/STHeiti Light.ttc"
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i])) return candidates[i];
            }

            string[] osPaths = Font.GetPathsToOSFonts();
            if (osPaths != null)
            {
                string[] keys = { "PingFang", "Hiragino", "Heiti", "msyh", "simhei", "NotoSansCJK", "Arial Unicode" };
                for (int k = 0; k < keys.Length; k++)
                {
                    for (int i = 0; i < osPaths.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(osPaths[i])
                            && osPaths[i].IndexOf(keys[k], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return osPaths[i];
                        }
                    }
                }
            }

            return null;
        }

        private static string FindSystemArabicFontFile()
        {
            string[] candidates =
            {
                "/tmp/arabic_fonts_check/IBMPlexSansArabic-Medium.ttf",
                "/tmp/arabic_fonts_check/IBMPlexSansArabic-Regular.ttf",
                "/tmp/arabic_fonts_check/Amiri-Regular.ttf",
                "/tmp/arabic_fonts_check/NotoNaskhArabic-Regular.ttf",
                "/System/Library/Fonts/Supplemental/Arial.ttf",
                "/System/Library/Fonts/Supplemental/Arial Unicode.ttf"
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i])) return candidates[i];
            }
            return null;
        }

        private static string BuildDemoPrebakeCharacterSet()
        {
            const string ascii =
                " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";

            // 高频现代中文 UI & 商业游戏常用 1500+ 字集（确保覆盖“升”、“并”及全部常见 UI/聊天用字）
            const string commonChinese1500 =
                "的一是在不了有和人这中大为上个国我以要他时来用们生到作地于出就分对成会可主发年动同工也能下过子说产种面而方后多定行学法所民得经十三之进着等部度家电力里如水化高自二理起小物现实加量都两体制机当使点从业本去把性好应开它合还因由其些然前外天政四日那社义事平形相全表间样与关各重新线内数正心反你明看原又么利比或但质气第向道命此变条只没结解问意建月公无系军很情者最立代想已通并提直题党程展五果料象员革位入常文总次品式活设及管特件长求老头基资边流路级少图山统接知较将组见计别她手角期根论运农指几九区强放决西被干做必战先回则任取据处队南给色光门即保治北造百规热领七海口东导器压志世金增争济阶油思术极交受联什认六共权收证改清己美再采转更单风切打白教速花带安场身车例真务具万每目至达走积示议声报斗完类八离华名确才科张信马节话米整空元况今集温传土许步群广石记需段研界拉林律叫且究观越织装影算低持音众书布复容儿须际商非验连断深难近矿千周委素技备半办青省列习响约支般史感劳便团往酸历市克何除消构府称太准精值号率族维划选标写存候毛亲快效斯院查江型眼王按格养易置派层片始却专状育厂京识适属圆包火住调满县局照参红细引听该铁价严" +
                "首底液官德随病苏失尔死讲配女黄推显谈罪神艺呢席含企望密批营项防举球英氧势告李台落木友值号率族维划选标写存候毛亲快效斯院查江型眼王按格养易置派层片始却专状育厂京识适属圆包火住调满县局照参红细引听该铁价严" +
                "龙飞升并停退进击攻防血蓝攻速暴击闪避命中格挡护甲魔抗生命法力经验等级技能天赋装备武器防具饰品宝石强化精炼锻造合成升级升星突破觉醒进阶洗练附魔镶嵌拆卸出售购买回购商店商城背包仓库邮箱好友公会联盟战队队伍匹配排位竞技战场副本关卡任务主线支线日常成就称号排行抽奖祈愿招募卡池保底十连单抽签到登录福利活动限时折扣礼包首充月卡战令通行证皮肤外观坐骑宠物伙伴英雄角色职业属性面板状态增益减益冷却消耗范围目标施放取消确认返回关闭开启隐藏显示切换刷新重置清空搜索筛选排序详情说明提示警告错误成功失败加载等待连接断开重连网络延迟帧率画质音效音乐音量静音语言文字字体大小描边阴影颜色透明亮度对比安全区域刘海挖孔横屏竖屏自动手动绑定解绑注册注销启用禁用默认自定义预设模板示例演示测试调试分析性能诊断渲染合批顶点材质贴图图集通道遮罩裁剪滚动列表网格循环复用缓存池化红点通知徽章气泡聊天消息发送接收表情符号输入编辑复制粘贴删除清空截断字素代理阿语连字混排方向左中右上下前后内外大小高低宽窄长短轻重快慢新旧好坏真假对错有无多少增减加乘除余" +
                "零一二三四五六七八九十百千万亿兆点分秒时天周月年岁纪代号名姓氏称呼爸妈父母兄弟姐妹夫妻男女老少爷奶叔伯姨姑朋友同学老师学生医生护士警察司机厨师老板员工客户玩家用户会员贵族特权积分金币钻石水晶点券铜币银币元宝体力精力活力耐力声望荣誉功勋贡献活跃度亲密度好感度胜率连胜段位赛季榜单冠军亚军季军奖励宝箱钥匙碎片图纸材料矿石药水食物道具消耗品任务品收藏品纪念品限定绝版稀有史诗传说神话普通优秀精良完美极品" +
                "春夏秋冬东南西北风霜雨雪雷电云雾山川河流湖海森林草原沙漠冰雪火山星空太阳月亮星星银河宇宙地球世界大陆王国帝国城市村庄城堡神殿遗迹地牢迷宫深渊秘境" +
                "欢喜快乐开心微笑哭泣生气愤怒惊讶害怕紧张激动期待感谢抱歉对不起没关系请稍候正在处理操作完成恭喜获得解锁激活领取使用穿戴卸下替换升级强化消耗不足余额不够条件未满人数已满次数用尽时间到期敬请期待即将开放版本更新维护公告系统消息世界频道公会频道私聊频道组队频道附近频道" +
                "·×—…：，。！？（）【】「」“”‘’→←↑↓★☆";

            var set = new HashSet<char>();
            foreach (char c in ascii) set.Add(c);
            foreach (char c in commonChinese1500) set.Add(c);

            // 动态扫描整个仓库 Assets/ 与 Packages/com.zm.uikit/ 中所有源码、场景与文档的中文及全角标点，保证 0 缺字！
            string[] scanRoots =
            {
                Path.GetFullPath("Assets"),
                Path.GetFullPath("Packages/com.zm.uikit")
            };
            for (int r = 0; r < scanRoots.Length; r++)
            {
                if (!Directory.Exists(scanRoots[r])) continue;
                string[] files = Directory.GetFiles(scanRoots[r], "*.*", SearchOption.AllDirectories);
                for (int f = 0; f < files.Length; f++)
                {
                    string ext = Path.GetExtension(files[f]);
                    if (!string.Equals(ext, ".cs", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(ext, ".unity", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(ext, ".md", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    try
                    {
                        string content = File.ReadAllText(files[f], Encoding.UTF8);
                        for (int i = 0; i < content.Length; i++)
                        {
                            char ch = content[i];
                            if ((ch >= 0x4E00 && ch <= 0x9FFF)
                                || (ch >= 0x3000 && ch <= 0x303F)
                                || (ch >= 0xFF00 && ch <= 0xFFEF))
                            {
                                set.Add(ch);
                            }
                        }
                    }
                    catch
                    {
                        // ignore unreadable transient files
                    }
                }
            }

            var arr = new char[set.Count];
            set.CopyTo(arr);
            Array.Sort(arr);
            return new string(arr);
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].path, scenePath, StringComparison.Ordinal))
                {
                    list[i].enabled = true;
                    EditorBuildSettings.scenes = list.ToArray();
                    return;
                }
            }
            list.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static void EnsureDirectoryExists(string assetDir)
        {
            string full = Path.GetFullPath(assetDir);
            if (!Directory.Exists(full)) Directory.CreateDirectory(full);
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }
    }
}
