using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using ZM.UIKit.Components;
using ZM.UIKit.Editor.FontTools;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Tab 4 (<see cref="ZMUIKitWorkspaceTab.AssetBaker"/>):
    /// 100% native UI Toolkit Asset Baking Center (zero IMGUIContainer splicing) with an animated
    /// sliding 3-tool segmented bar and directional sub-page transitions, delegating directly to
    /// <see cref="ZMFontAssetBakerWindow"/>, <see cref="ZMTextGradientBakerWindow"/>, and <see cref="ZMEmojiAtlasBuilder"/>.
    /// </summary>
    public sealed partial class ZMUIKitWindow
    {
        private VisualElement m_BakerSubStage;

        // Font Baker state
        private Font m_FontSource;
        private ZMFontBakePreset m_FontPreset = ZMFontBakePreset.CjkDynamic;
        private ZMFontBakeOptions m_FontOptions = ZMFontBakeOptions.FromPreset(ZMFontBakePreset.CjkDynamic);
        private string m_FontOutputPath = "Assets/Fonts/MyGame_CJK_SDF.asset";
        private string m_FontStatusMessage = "选择源字体 (.ttf / .otf) 与商用预设模板，点击下方按钮一键烘焙商业级 TMP 字体资产。";
        private ZMUIKitBannerTone m_FontStatusTone = ZMUIKitBannerTone.Accent;
        private TMP_FontAsset m_ReplaceOldFont;
        private TMP_FontAsset m_ReplaceNewFont;
        private string m_ReplaceFolder = "Assets";
        private bool m_ReplaceInOpenScenes = true;

        // Gradient LUT Baker state
        private ZMGradientPresetKind m_GradientPresetKind = ZMGradientPresetKind.ImperialGold3Stop;
        private Gradient m_Gradient;
        private int m_GradientLutHeight = 32;
        private bool m_GradientVertical = true;
        private TMP_FontAsset m_GradientTargetFont;
        private ZMTextStylePreset m_GradientStylePreset;
        private Vector2 m_GradientUvSpeed = Vector2.zero;
        private string m_GradientOutputFolder = "Assets/ZMUIKit_Generated/TextGradients";
        private string m_GradientPresetName = "ZMText_GoldMetal";
        private string m_GradientStatusMessage = "选择预设或自定义多色色带，一键烘焙 1×32 PNG LUT 与 TMP Material Preset（不翻倍顶点）。";
        private ZMUIKitBannerTone m_GradientStatusTone = ZMUIKitBannerTone.Accent;
        private Texture2D m_GradientPreviewTex;
        private readonly Dictionary<ZMGradientPresetKind, Texture2D> m_GradientSwatchCache = new Dictionary<ZMGradientPresetKind, Texture2D>(4);

        // Emoji Atlas Builder state
        private string m_EmojiSourceDir = string.Empty;
        private string m_EmojiOutputPng = "Assets/Resources/Emoji/CustomEmoji_Atlas.png";
        private string m_EmojiOutputSpriteAsset = "Assets/Resources/Emoji/CustomEmoji_SpriteAsset.asset";
        private int m_EmojiCellSize = 56;
        private int m_EmojiPadding = 2;
        private bool m_EmojiExcludeFlags = true;
        private string m_EmojiStatusMessage;
        private ZMUIKitBannerTone m_EmojiStatusTone = ZMUIKitBannerTone.Accent;

        private void DisposeAssetBakerResources()
        {
            if (m_GradientPreviewTex != null)
            {
                DestroyImmediate(m_GradientPreviewTex);
                m_GradientPreviewTex = null;
            }
            foreach (Texture2D tex in m_GradientSwatchCache.Values)
            {
                if (tex != null) DestroyImmediate(tex);
            }
            m_GradientSwatchCache.Clear();
        }

        private void EnsureGradientPreviewReady()
        {
            if (m_Gradient == null)
            {
                m_Gradient = ZMTextGradientBakerWindow.CreatePresetGradient(m_GradientPresetKind);
            }
            RebuildGradientPreviewTexture();
        }

        private void RebuildGradientPreviewTexture()
        {
            if (m_GradientPreviewTex != null)
            {
                DestroyImmediate(m_GradientPreviewTex);
                m_GradientPreviewTex = null;
            }
            if (m_Gradient == null) return;
            // Render a crisp horizontal/vertical preview texture
            int w = m_GradientVertical ? 1 : m_GradientLutHeight;
            int h = m_GradientVertical ? m_GradientLutHeight : 1;
            m_GradientPreviewTex = ZMTextGradientBakerWindow.BakeGradientToTexture2D(m_Gradient, w, h, m_GradientVertical);
            m_GradientPreviewTex.hideFlags = HideFlags.HideAndDontSave;
        }

        private Texture2D GetOrCreateGradientPresetSwatch(ZMGradientPresetKind kind)
        {
            if (m_GradientSwatchCache.TryGetValue(kind, out Texture2D cached) && cached != null)
            {
                return cached;
            }
            Gradient g = ZMTextGradientBakerWindow.CreatePresetGradient(kind);
            Texture2D tex = ZMTextGradientBakerWindow.BakeGradientToTexture2D(g, width: 32, height: 1, vertical: false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            m_GradientSwatchCache[kind] = tex;
            return tex;
        }

        private void BuildAssetBakerWorkspace(VisualElement container)
        {
            Button popoutBtn = CreateActionButton(
                "弹出独立窗口",
                primary: true,
                OpenActiveBakerStandaloneWindow,
                ZMUIKitIconKind.External,
                small: true,
                elementName: "zmuikit-popout-baker-btn");

            container.Add(CreatePageHeader(
                "资产烘焙中心",
                "一站式商业字体 SDF 烘焙、1×32 金属流光渐变 LUT 与全彩表情图集构建工作台（全原生 UI + 完整预设参数）",
                popoutBtn));

            string[] toolLabels =
            {
                "字体资产烘焙 (Font Baker)",
                "文字渐变 LUT 烘焙 (1×32 FaceTex)",
                "全彩表情图集构建器 (Emoji Atlas)"
            };

            VisualElement segGroup = CreateAnimatedSegmentedControl(
                "zmuikit-baker-seg",
                "zmuikit-baker-seg-slider",
                "zmuikit-baker-subtab",
                "seg.baker",
                toolLabels,
                m_BakerSubTab,
                (prevIdx, nextIdx) =>
                {
                    m_BakerSubTab = nextIdx;
                    RebuildBakerSubStage(animate: true, slideDirection: nextIdx >= prevIdx ? 1f : -1f);
                });
            container.Add(segGroup);

            m_BakerSubStage = new VisualElement { name = "zmuikit-baker-substage" };
            container.Add(m_BakerSubStage);
            RebuildBakerSubStage(animate: false, slideDirection: 1f);
        }

        private void RebuildBakerSubStage(bool animate, float slideDirection)
        {
            if (m_BakerSubStage == null) return;
            m_BakerSubStage.Clear();

            if (m_BakerSubTab == 0)
            {
                BuildFontBakerSubPage(m_BakerSubStage);
            }
            else if (m_BakerSubTab == 1)
            {
                BuildGradientBakerSubPage(m_BakerSubStage);
            }
            else
            {
                BuildEmojiAtlasSubPage(m_BakerSubStage);
            }

            if (animate)
            {
                PlayStageTransition(m_BakerSubStage, "baker.subpage", 0.18f, 12f * slideDirection);
            }
            else
            {
                m_Motion.Cancel("baker.subpage");
                m_BakerSubStage.style.opacity = 1f;
                m_BakerSubStage.style.translate = new Translate(0f, 0f);
            }
        }

        // =========================================================================
        // Sub-Tab 0: Font Asset Baker
        // =========================================================================
        private void BuildFontBakerSubPage(VisualElement host)
        {
            // 1. Commercial 4-Preset Selector Cards
            var presetCard = CreateCard(
                "商业多语种防坑预设 (Preset Templates)",
                "自动持久化 Material / Atlas 子资产、强制 faceInfo.scale=1、净化默认材质并支持阿语连笔无缝校准");

            var row1 = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 10 } };
            VisualElement pCjk = BuildModeOptionCard(
                "CJK Dynamic",
                "44pt / Pad 5 / 1024 多图集动态烘焙 + 打包清缓存，兼顾极小包体与生僻字无方块。",
                ZMUIKitIconKind.Font,
                selected: m_FontPreset == ZMFontBakePreset.CjkDynamic,
                badgeText: "中文推荐",
                badgeClass: "zmui-badge-green",
                onClick: () => SelectFontPreset(ZMFontBakePreset.CjkDynamic));
            pCjk.style.marginRight = 10;
            row1.Add(pCjk);

            VisualElement pAr = BuildModeOptionCard(
                "Arabic Seamless",
                "自动填入完整阿语码位，boldSpacing=0 并自动执行连笔无缝重叠校准，消除 1~2px 接缝。",
                ZMUIKitIconKind.Globe,
                selected: m_FontPreset == ZMFontBakePreset.ArabicStaticSeamless,
                badgeText: "阿语专供",
                badgeClass: "zmui-badge-accent",
                onClick: () => SelectFontPreset(ZMFontBakePreset.ArabicStaticSeamless));
            row1.Add(pAr);
            presetCard.Add(row1);

            var row2 = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            VisualElement pLatin = BuildModeOptionCard(
                "Latin / Numbers HD",
                "80pt / Pad 8 高清静态烘焙，适用于伤害数字、暴击艺术字与欧美西文 UI。",
                ZMUIKitIconKind.Sparkle,
                selected: m_FontPreset == ZMFontBakePreset.LatinNumbersStaticHD,
                badgeText: "高清数字",
                badgeClass: "zmui-badge-amber",
                onClick: () => SelectFontPreset(ZMFontBakePreset.LatinNumbersStaticHD));
            pLatin.style.marginRight = 10;
            row2.Add(pLatin);

            VisualElement pScan = BuildModeOptionCard(
                "Project Scan Static",
                "递归扫描目录内代码、场景、预制体与配表提取去重字符，烘焙最小包体静态字库。",
                ZMUIKitIconKind.Folder,
                selected: m_FontPreset == ZMFontBakePreset.ProjectScanStatic,
                badgeText: "极限包体",
                badgeClass: "zmui-badge-muted",
                onClick: () => SelectFontPreset(ZMFontBakePreset.ProjectScanStatic));
            row2.Add(pScan);
            presetCard.Add(row2);
            host.Add(presetCard);

            // 2. Source Font & Bake Parameters
            var paramCard = CreateCard(
                "源字体与烘焙参数",
                "已按上方预设自动配置最优参数，可按项目美术需求微调");

            var srcFontField = new ObjectField
            {
                name = "zmuikit-font-source-field",
                objectType = typeof(Font),
                allowSceneObjects = false,
                value = m_FontSource
            };
            srcFontField.AddToClassList("zmui-object-field");

            VisualElement outPathWrap = CreatePathBrowseRow(
                m_FontOutputPath,
                v => m_FontOutputPath = v,
                () => EditorUtility.SaveFilePanelInProject(
                    "Save TMP Font Asset",
                    Path.GetFileNameWithoutExtension(m_FontOutputPath),
                    "asset",
                    "Choose destination for baked TMP_FontAsset"),
                fieldName: "zmuikit-font-output-field",
                browseBtnName: "zmuikit-font-output-browse-btn");
            TextField outPathField = outPathWrap.Q<TextField>("zmuikit-font-output-field");

            srcFontField.RegisterValueChangedCallback(evt =>
            {
                m_FontSource = evt.newValue as Font;
                if (m_FontSource != null)
                {
                    string srcPath = AssetDatabase.GetAssetPath(m_FontSource);
                    if (!string.IsNullOrEmpty(srcPath))
                    {
                        string dir = Path.GetDirectoryName(srcPath)?.Replace('\\', '/') ?? "Assets";
                        string baseName = Path.GetFileNameWithoutExtension(srcPath);
                        m_FontOutputPath = $"{dir}/{baseName}_SDF.asset";
                        outPathField.SetValueWithoutNotify(m_FontOutputPath);
                    }
                }
                RebuildBakerSubStage(animate: false, slideDirection: 1f);
            });

            paramCard.Add(CreateSettingRow("源字体 (.ttf / .otf)", "拖入商业字体源文件", srcFontField));
            paramCard.Add(CreateSettingRow("输出资产路径", "自动随源字体命名，支持自定义目录", outPathWrap));

            // Sampling Point Size
            paramCard.Add(CreateIntSliderSettingRow(
                "Sampling Point Size",
                "字形采样像素尺寸（20 ~ 128）",
                m_FontOptions.SamplingPointSize, 20, 128,
                v => m_FontOptions.SamplingPointSize = v));

            // SDF Padding
            paramCard.Add(CreateIntSliderSettingRow(
                "SDF Padding (~10%)",
                "描边/阴影可用距离场边距（2 ~ 16）",
                m_FontOptions.Padding, 2, 16,
                v => m_FontOptions.Padding = v));

            // Atlas Width / Height inline segmented selectors
            int[] atlasSizes = { 512, 1024, 2048, 4096 };
            paramCard.Add(CreateSettingRow(
                "Atlas Width",
                "单张 SDF 纹理宽度",
                CreateInlineIntSeg(atlasSizes, m_FontOptions.AtlasWidth, v =>
                {
                    m_FontOptions.AtlasWidth = v;
                    RebuildBakerSubStage(animate: false, slideDirection: 1f);
                })));

            paramCard.Add(CreateSettingRow(
                "Atlas Height",
                "单张 SDF 纹理高度",
                CreateInlineIntSeg(atlasSizes, m_FontOptions.AtlasHeight, v =>
                {
                    m_FontOptions.AtlasHeight = v;
                    RebuildBakerSubStage(animate: false, slideDirection: 1f);
                })));

            paramCard.Add(CreateToggleSettingRow(
                "Dynamic Population Mode",
                "动态字库模式（运行期按需增补字形）",
                m_FontOptions.IsDynamic,
                "font.dynamic",
                v =>
                {
                    m_FontOptions.IsDynamic = v;
                    RebuildBakerSubStage(animate: false, slideDirection: 1f);
                }));

            paramCard.Add(CreateToggleSettingRow(
                "Multi-Atlas Textures",
                "允许自动扩展多张图集避免字形溢出",
                m_FontOptions.EnableMultiAtlas,
                "font.multiatlas",
                v => m_FontOptions.EnableMultiAtlas = v));

            if (m_FontOptions.IsDynamic)
            {
                paramCard.Add(CreateToggleSettingRow(
                    "Clear Dynamic Data On Build",
                    "打包前自动清空编辑器预览缓存，大幅减小包体",
                    m_FontOptions.ClearDynamicDataOnBuild,
                    "font.clearonbuild",
                    v => m_FontOptions.ClearDynamicDataOnBuild = v));
            }

            if (m_FontPreset == ZMFontBakePreset.ArabicStaticSeamless)
            {
                var ovRow = new VisualElement();
                ovRow.AddToClassList("zmui-field-row");
                var ovSlider = new Slider(0f, 4f) { value = m_FontOptions.ArabicCursiveOverlapPx };
                Action<float> syncOvFill = AttachFilledSliderVisuals(ovSlider);
                var ovField = new FloatField { value = m_FontOptions.ArabicCursiveOverlapPx };
                ovField.AddToClassList("zmui-input");
                ovField.AddToClassList("zmui-num-field");
                ovSlider.RegisterValueChangedCallback(evt =>
                {
                    m_FontOptions.ArabicCursiveOverlapPx = Mathf.Clamp(evt.newValue, 0f, 4f);
                    syncOvFill(m_FontOptions.ArabicCursiveOverlapPx);
                    ovField.SetValueWithoutNotify(m_FontOptions.ArabicCursiveOverlapPx);
                });
                ovField.RegisterValueChangedCallback(evt =>
                {
                    m_FontOptions.ArabicCursiveOverlapPx = Mathf.Clamp(evt.newValue, 0f, 4f);
                    ovSlider.SetValueWithoutNotify(m_FontOptions.ArabicCursiveOverlapPx);
                    syncOvFill(m_FontOptions.ArabicCursiveOverlapPx);
                });
                ovRow.Add(ovSlider);
                ovRow.Add(ovField);
                paramCard.Add(CreateSettingRow(
                    "Cursive Overlap Calibration (px)",
                    "微调阿语连笔字形 horizontalAdvance，消除 SDF 接缝",
                    ovRow));
            }

            if (m_FontPreset == ZMFontBakePreset.ProjectScanStatic)
            {
                var scanField = new TextField { value = m_FontOptions.ScanRootFolder };
                scanField.AddToClassList("zmui-input");
                scanField.RegisterValueChangedCallback(evt => m_FontOptions.ScanRootFolder = evt.newValue);
                paramCard.Add(CreateSettingRow("Scan Root Folder", "递归扫描字符集的根目录", scanField));
            }

            var extraField = new TextField { value = m_FontOptions.ExtraCustomChars };
            extraField.AddToClassList("zmui-input");
            extraField.RegisterValueChangedCallback(evt => m_FontOptions.ExtraCustomChars = evt.newValue);
            paramCard.Add(CreateSettingRow("Extra Custom Characters (可选)", "额外强制烘焙的自定义字符", extraField, isLast: true));

            // Primary Bake Button
            var bakeBtnRow = new VisualElement { style = { marginTop = 14 } };
            bakeBtnRow.AddToClassList("zmui-row");
            Button bakeBtn = CreateActionButton(
                "一键烘焙 Commercial TMP_FontAsset",
                primary: true,
                ExecuteFontBake,
                ZMUIKitIconKind.Sparkle,
                small: false,
                elementName: "zmuikit-font-bake-btn");
            bakeBtn.style.flexGrow = 1;
            bakeBtn.style.height = 36;
            bakeBtn.SetEnabled(m_FontSource != null && !string.IsNullOrEmpty(m_FontOutputPath));
            bakeBtnRow.Add(bakeBtn);
            paramCard.Add(bakeBtnRow);

            if (!string.IsNullOrEmpty(m_FontStatusMessage))
            {
                var statusBanner = CreateAlertBanner(m_FontStatusMessage, m_FontStatusTone,
                    m_FontStatusTone == ZMUIKitBannerTone.Success ? ZMUIKitIconKind.ShieldCheck : ZMUIKitIconKind.InfoCircle);
                statusBanner.style.marginTop = 10;
                statusBanner.style.marginBottom = 0;
                paramCard.Add(statusBanner);
            }

            host.Add(paramCard);

            // 3. Batch Replace Old Font -> New Font Tool
            var replaceCard = CreateCard(
                "快捷工具 · 一键批量替换场景 / 预制体旧字体",
                "扫描已打开场景与指定目录下的全部 ZMText / TMP_Text 并同步材质引用（支持 Undo）");

            var oldFontField = new ObjectField { objectType = typeof(TMP_FontAsset), allowSceneObjects = false, value = m_ReplaceOldFont };
            oldFontField.AddToClassList("zmui-object-field");
            oldFontField.RegisterValueChangedCallback(evt =>
            {
                m_ReplaceOldFont = evt.newValue as TMP_FontAsset;
                RebuildBakerSubStage(animate: false, slideDirection: 1f);
            });
            replaceCard.Add(CreateSettingRow("待替换旧字体 (Old TMP_FontAsset)", "需要被替换的旧字体资产", oldFontField));

            var newFontField = new ObjectField { objectType = typeof(TMP_FontAsset), allowSceneObjects = false, value = m_ReplaceNewFont };
            newFontField.AddToClassList("zmui-object-field");
            newFontField.RegisterValueChangedCallback(evt =>
            {
                m_ReplaceNewFont = evt.newValue as TMP_FontAsset;
                RebuildBakerSubStage(animate: false, slideDirection: 1f);
            });
            replaceCard.Add(CreateSettingRow("目标新字体 (New TMP_FontAsset)", "烘焙成功后会自动填入此处", newFontField));

            var repFolderField = new TextField { value = m_ReplaceFolder };
            repFolderField.AddToClassList("zmui-input");
            repFolderField.RegisterValueChangedCallback(evt => m_ReplaceFolder = evt.newValue);
            replaceCard.Add(CreateSettingRow("Target Prefab/Scene Folder", "需要批量替换的工程相对目录", repFolderField));

            replaceCard.Add(CreateToggleSettingRow(
                "Include Currently Open Scenes",
                "同时替换当前已打开场景中的文本组件",
                m_ReplaceInOpenScenes,
                "font.replaceOpenScenes",
                v => m_ReplaceInOpenScenes = v,
                isLast: true));

            var repBtnRow = new VisualElement { style = { marginTop = 12 } };
            repBtnRow.AddToClassList("zmui-row");
            Button repBtn = CreateActionButton(
                "一键批量替换所有 ZMText / TMP_Text 字体引用",
                primary: true,
                () =>
                {
                    int replaced = ZMFontAssetBakerWindow.BatchReplaceFont(m_ReplaceOldFont, m_ReplaceNewFont, m_ReplaceFolder, m_ReplaceInOpenScenes);
                    m_FontStatusMessage = $"批量替换完成：共替换 {replaced} 个 ZMText / TMP_Text 组件（{m_ReplaceOldFont.name} -> {m_ReplaceNewFont.name}）。";
                    m_FontStatusTone = ZMUIKitBannerTone.Success;
                    RebuildBakerSubStage(animate: false, slideDirection: 1f);
                    ShowToast(m_FontStatusMessage, ZMUIKitBannerTone.Success);
                },
                ZMUIKitIconKind.Refresh,
                small: false);
            repBtn.style.flexGrow = 1;
            repBtn.SetEnabled(m_ReplaceOldFont != null && m_ReplaceNewFont != null && m_ReplaceOldFont != m_ReplaceNewFont);
            repBtnRow.Add(repBtn);
            replaceCard.Add(repBtnRow);

            host.Add(replaceCard);
        }

        private void SelectFontPreset(ZMFontBakePreset preset)
        {
            m_FontPreset = preset;
            m_FontOptions = ZMFontBakeOptions.FromPreset(preset);
            RebuildBakerSubStage(animate: false, slideDirection: 1f);
        }

        private void ExecuteFontBake()
        {
            try
            {
                TMP_FontAsset baked = ZMFontAssetBakerWindow.BakeFontAsset(m_FontSource, m_FontOutputPath, m_FontOptions);
                if (baked != null)
                {
                    m_ReplaceNewFont = baked;
                    Selection.activeObject = baked;
                    EditorGUIUtility.PingObject(baked);
                    m_FontStatusMessage = $"烘焙成功！输出：{m_FontOutputPath}（字形数={baked.characterTable.Count}，图集数={baked.atlasTextures?.Length ?? 0}，材质与贴图子资产已校验持久化）";
                    m_FontStatusTone = ZMUIKitBannerTone.Success;
                    RebuildBakerSubStage(animate: false, slideDirection: 1f);
                    ShowToast(m_FontStatusMessage, ZMUIKitBannerTone.Success);
                }
            }
            catch (Exception ex)
            {
                m_FontStatusMessage = "烘焙失败：" + ex.Message;
                m_FontStatusTone = ZMUIKitBannerTone.Danger;
                Debug.LogException(ex);
                RebuildBakerSubStage(animate: false, slideDirection: 1f);
                ShowToast(m_FontStatusMessage, ZMUIKitBannerTone.Danger);
            }
        }

        // =========================================================================
        // Sub-Tab 1: Text Gradient LUT Baker (1x32 FaceTex)
        // =========================================================================
        private void BuildGradientBakerSubPage(VisualElement host)
        {
            EnsureGradientPreviewReady();

            // 1. 4 Commercial Gradient Presets with live mini gradient strips
            var presetCard = CreateCard(
                "快速商业流光预设 (Metallic & Glow Presets)",
                "通过 1×32 轻量 PNG LUT 绑定至 TMP Material Preset 的 _FaceTex 通道：零顶点翻倍，同预设文本 100% 合批");

            var gGrid1 = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 10 } };
            gGrid1.Add(BuildGradientPresetCard(ZMGradientPresetKind.ImperialGold3Stop, "三色尊贵金", "经典标题金", "ZMText_GoldMetal", marginRight: 10));
            gGrid1.Add(BuildGradientPresetCard(ZMGradientPresetKind.LegendaryFlame5Stop, "五色传说烈焰", "SSR 传说", "ZMText_LegendFlame", marginRight: 0));
            presetCard.Add(gGrid1);

            var gGrid2 = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            gGrid2.Add(BuildGradientPresetCard(ZMGradientPresetKind.CyberNeon5Stop, "五色赛博霓虹", "科幻流光", "ZMText_CyberNeon", marginRight: 10));
            gGrid2.Add(BuildGradientPresetCard(ZMGradientPresetKind.SilverChrome4Stop, "四色钛银金属", "冷冽金属", "ZMText_SilverChrome", marginRight: 0));
            presetCard.Add(gGrid2);
            host.Add(presetCard);

            // 2. Gradient Editor & Live LUT Preview
            var editCard = CreateCard("色带编辑与材质预设输出", "实时预览当前 LUT 采样色带并绑定至目标 TMP 字体与 ZMTextStylePreset");

            var previewStrip = new VisualElement { name = "zmuikit-gradient-preview-strip" };
            previewStrip.AddToClassList("zmui-gradient-preview");
            if (m_GradientPreviewTex != null)
            {
                previewStrip.style.backgroundImage = Background.FromTexture2D(m_GradientPreviewTex);
            }

            var gradField = new GradientField { name = "zmuikit-gradient-field", value = m_Gradient };
            gradField.AddToClassList("zmui-gradient-field");
            gradField.RegisterValueChangedCallback(evt =>
            {
                m_Gradient = evt.newValue;
                RebuildGradientPreviewTexture();
                if (m_GradientPreviewTex != null)
                {
                    previewStrip.style.backgroundImage = Background.FromTexture2D(m_GradientPreviewTex);
                }
            });
            editCard.Add(CreateSettingRow("Gradient (多色色带)", "点击色带自由增删颜色停靠点", gradField));

            int[] lutHeights = { 16, 32, 64 };
            string[] lutLabels = { "1×16", "1×32 (推荐)", "1×64" };
            editCard.Add(CreateSettingRow(
                "LUT 采样精度",
                "1×32 兼顾平滑金属过渡与极小内存占用",
                CreateInlineLabeledIntSeg(lutHeights, lutLabels, m_GradientLutHeight, v =>
                {
                    m_GradientLutHeight = v;
                    RebuildBakerSubStage(animate: false, slideDirection: 1f);
                })));

            editCard.Add(CreateToggleSettingRow(
                "纵向渐变 (上 → 下)",
                "默认开启生成 1×N 纵向渐变贴图；关闭生成 N×1 横向流光贴图",
                m_GradientVertical,
                "grad.vertical",
                v =>
                {
                    m_GradientVertical = v;
                    RebuildGradientPreviewTexture();
                    if (m_GradientPreviewTex != null)
                    {
                        previewStrip.style.backgroundImage = Background.FromTexture2D(m_GradientPreviewTex);
                    }
                }));

            editCard.Add(previewStrip);

            // Target Font, StylePreset, UV Speed, Output Folder, Name
            var targetFontField = new ObjectField { objectType = typeof(TMP_FontAsset), allowSceneObjects = false, value = m_GradientTargetFont };
            targetFontField.AddToClassList("zmui-object-field");
            targetFontField.RegisterValueChangedCallback(evt => m_GradientTargetFont = evt.newValue as TMP_FontAsset);
            editCard.Add(CreateSettingRow("Target TMP_FontAsset", "指定后自动生成可直接赋给 ZMText 的 Material Preset", targetFontField));

            var stylePresetField = new ObjectField { objectType = typeof(ZMTextStylePreset), allowSceneObjects = false, value = m_GradientStylePreset };
            stylePresetField.AddToClassList("zmui-object-field");
            stylePresetField.RegisterValueChangedCallback(evt => m_GradientStylePreset = evt.newValue as ZMTextStylePreset);
            editCard.Add(CreateSettingRow("Bind to StylePreset (可选)", "烘焙完成后自动绑定至该样式预设的 FontMaterialPreset", stylePresetField));

            var uvField = new Vector2Field { name = "zmuikit-gradient-uv-field", value = m_GradientUvSpeed };
            uvField.AddToClassList("zmui-vector2-field");
            uvField.RegisterValueChangedCallback(evt => m_GradientUvSpeed = evt.newValue);
            editCard.Add(CreateSettingRow("Face UV Scroll Speed (流光速度)", "非零值可驱动 Shader 金属扫光滚动效果", uvField));

            var folderField = new TextField { value = m_GradientOutputFolder };
            folderField.AddToClassList("zmui-input");
            folderField.RegisterValueChangedCallback(evt => m_GradientOutputFolder = evt.newValue);
            editCard.Add(CreateSettingRow("Output Folder", "必须位于 Assets/ 目录下", folderField));

            var nameField = new TextField { value = m_GradientPresetName };
            nameField.AddToClassList("zmui-input");
            nameField.RegisterValueChangedCallback(evt => m_GradientPresetName = evt.newValue);
            editCard.Add(CreateSettingRow("Asset Base Name", "自动生成 _LUT.png 与 _MatPreset.mat", nameField, isLast: true));

            var btnRow = new VisualElement { style = { marginTop = 14 } };
            btnRow.AddToClassList("zmui-row");
            Button bakeGradBtn = CreateActionButton(
                "一键烘焙 1×32 LUT PNG + TMP Material Preset",
                primary: true,
                ExecuteGradientBake,
                ZMUIKitIconKind.Palette,
                small: false,
                elementName: "zmuikit-gradient-bake-btn");
            bakeGradBtn.style.flexGrow = 1;
            bakeGradBtn.style.height = 36;
            btnRow.Add(bakeGradBtn);
            editCard.Add(btnRow);

            if (!string.IsNullOrEmpty(m_GradientStatusMessage))
            {
                var statusBanner = CreateAlertBanner(m_GradientStatusMessage, m_GradientStatusTone,
                    m_GradientStatusTone == ZMUIKitBannerTone.Success ? ZMUIKitIconKind.ShieldCheck : ZMUIKitIconKind.InfoCircle);
                statusBanner.style.marginTop = 10;
                statusBanner.style.marginBottom = 0;
                editCard.Add(statusBanner);
            }

            host.Add(editCard);
        }

        private VisualElement BuildGradientPresetCard(ZMGradientPresetKind kind, string title, string badge, string assetName, float marginRight)
        {
            var swatch = new VisualElement { pickingMode = PickingMode.Ignore };
            swatch.AddToClassList("zmui-gradient-swatch-mini");
            Texture2D swatchTex = GetOrCreateGradientPresetSwatch(kind);
            if (swatchTex != null)
            {
                swatch.style.backgroundImage = Background.FromTexture2D(swatchTex);
            }

            VisualElement card = BuildModeOptionCard(
                title,
                $"输出名：{assetName}",
                ZMUIKitIconKind.Palette,
                selected: m_GradientPresetKind == kind,
                badgeText: badge,
                badgeClass: kind == ZMGradientPresetKind.ImperialGold3Stop ? "zmui-badge-amber" : "zmui-badge-accent",
                onClick: () =>
                {
                    m_GradientPresetKind = kind;
                    m_Gradient = ZMTextGradientBakerWindow.CreatePresetGradient(kind);
                    m_GradientPresetName = assetName;
                    RebuildGradientPreviewTexture();
                    RebuildBakerSubStage(animate: false, slideDirection: 1f);
                },
                extraMiddleVisual: swatch);
            card.style.marginRight = marginRight;
            return card;
        }

        private void ExecuteGradientBake()
        {
            if (string.IsNullOrWhiteSpace(m_GradientOutputFolder) || !m_GradientOutputFolder.StartsWith("Assets", StringComparison.Ordinal))
            {
                m_GradientStatusMessage = "错误：Output Folder 必须位于 Assets/ 目录下。";
                m_GradientStatusTone = ZMUIKitBannerTone.Danger;
                RebuildBakerSubStage(animate: false, slideDirection: 1f);
                ShowToast(m_GradientStatusMessage, ZMUIKitBannerTone.Danger);
                return;
            }

            string safeName = string.IsNullOrWhiteSpace(m_GradientPresetName) ? "ZMText_GradientLUT" : m_GradientPresetName.Trim();
            string pngAssetPath = $"{m_GradientOutputFolder.TrimEnd('/')}/{safeName}_LUT.png";
            string matAssetPath = m_GradientTargetFont != null
                ? $"{m_GradientOutputFolder.TrimEnd('/')}/{safeName}_MatPreset.mat"
                : null;

            ZMTextGradientBakerWindow.BakeGradientLutAndMaterial(
                m_Gradient,
                pngAssetPath,
                m_GradientTargetFont,
                matAssetPath,
                m_GradientLutHeight,
                m_GradientVertical,
                m_GradientUvSpeed,
                m_GradientStylePreset,
                out Texture2D lutTex,
                out Material matPreset);

            if (matPreset != null)
            {
                EditorGUIUtility.PingObject(matPreset);
                Selection.activeObject = matPreset;
                m_GradientStatusMessage = $"烘焙成功！LUT: {pngAssetPath} ({lutTex.width}×{lutTex.height}) | Material Preset: {matAssetPath}";
                m_GradientStatusTone = ZMUIKitBannerTone.Success;
            }
            else if (lutTex != null)
            {
                EditorGUIUtility.PingObject(lutTex);
                Selection.activeObject = lutTex;
                m_GradientStatusMessage = $"LUT PNG 烘焙成功：{pngAssetPath} ({lutTex.width}×{lutTex.height})。指定 Target TMP_FontAsset 可同步生成 Material Preset。";
                m_GradientStatusTone = ZMUIKitBannerTone.Success;
            }

            RebuildBakerSubStage(animate: false, slideDirection: 1f);
            ShowToast(m_GradientStatusMessage, m_GradientStatusTone);
        }

        // =========================================================================
        // Sub-Tab 2: Emoji Atlas Builder
        // =========================================================================
        private void BuildEmojiAtlasSubPage(VisualElement host)
        {
            var card = CreateCard(
                "全彩表情图集 & TMP_SpriteAsset 构建器",
                "支持 1f600.png / U+1F600.png / emoji_u1f600.png 或自定义工作室名称，自动持久化内嵌 Material 子资产");

            VisualElement srcWrap = CreatePathBrowseRow(
                m_EmojiSourceDir,
                v =>
                {
                    m_EmojiSourceDir = v;
                    RebuildBakerSubStage(animate: false, slideDirection: 1f);
                },
                () => EditorUtility.OpenFolderPanel("Select Emoji PNG Folder", m_EmojiSourceDir, string.Empty),
                fieldName: "zmuikit-emoji-source-field",
                browseBtnName: "zmuikit-emoji-browse-btn");
            card.Add(CreateSettingRow("Source PNG Folder", "包含散图 PNG 的磁盘目录", srcWrap));

            var pngField = new TextField { value = m_EmojiOutputPng };
            pngField.AddToClassList("zmui-input");
            pngField.RegisterValueChangedCallback(evt => m_EmojiOutputPng = evt.newValue);
            card.Add(CreateSettingRow("Output Atlas PNG", "合并后的全彩图集输出路径", pngField));

            var assetField = new TextField { value = m_EmojiOutputSpriteAsset };
            assetField.AddToClassList("zmui-input");
            assetField.RegisterValueChangedCallback(evt => m_EmojiOutputSpriteAsset = evt.newValue);
            card.Add(CreateSettingRow("Output SpriteAsset", "配套生成的 TMP_SpriteAsset 资产路径", assetField));

            card.Add(CreateIntSliderSettingRow("Cell Size (px)", "单个表情网格像素尺寸（24 ~ 128）", m_EmojiCellSize, 24, 128, v => m_EmojiCellSize = v));
            card.Add(CreateIntSliderSettingRow("Cell Padding (px)", "网格间隔像素（0 ~ 8，防采样渗色）", m_EmojiPadding, 0, 8, v => m_EmojiPadding = v));

            card.Add(CreateToggleSettingRow(
                "Exclude Regional Indicator Flags (U+1F1E6..U+1F1FF)",
                "自动过滤地区旗帜区段（国内/出海发行合规强烈推荐）",
                m_EmojiExcludeFlags,
                "emoji.excludeFlags",
                v => m_EmojiExcludeFlags = v,
                isLast: true));

            var btnRow = new VisualElement { style = { marginTop = 14 } };
            btnRow.AddToClassList("zmui-row");
            Button buildBtn = CreateActionButton(
                "构建 Emoji Atlas & TMP_SpriteAsset",
                primary: true,
                ExecuteEmojiAtlasBuild,
                ZMUIKitIconKind.Emoji,
                small: false,
                elementName: "zmuikit-emoji-build-btn");
            buildBtn.style.flexGrow = 1;
            buildBtn.style.height = 36;
            buildBtn.SetEnabled(!string.IsNullOrEmpty(m_EmojiSourceDir));
            btnRow.Add(buildBtn);
            card.Add(btnRow);

            if (!string.IsNullOrEmpty(m_EmojiStatusMessage))
            {
                var statusBanner = CreateAlertBanner(m_EmojiStatusMessage, m_EmojiStatusTone,
                    m_EmojiStatusTone == ZMUIKitBannerTone.Success ? ZMUIKitIconKind.ShieldCheck : ZMUIKitIconKind.Alert);
                statusBanner.style.marginTop = 10;
                statusBanner.style.marginBottom = 0;
                card.Add(statusBanner);
            }

            host.Add(card);
        }

        private void ExecuteEmojiAtlasBuild()
        {
            try
            {
                ZMEmojiBuildReport report = ZMEmojiAtlasBuilder.BuildFromDirectory(
                    m_EmojiSourceDir,
                    m_EmojiOutputPng,
                    m_EmojiOutputSpriteAsset,
                    m_EmojiCellSize,
                    m_EmojiPadding,
                    m_EmojiExcludeFlags);

                m_EmojiStatusMessage =
                    $"构建成功！收录表情 {report.IncludedCount} 枚（跳过旗帜 {report.SkippedFlagsCount}）· " +
                    $"图集 {report.AtlasWidth}×{report.AtlasHeight} ({report.PngFileSizeBytes / 1024.0:F1} KB) · " +
                    $"内嵌材质校验={report.HasPersistedMaterialSubAsset} · 输出：{report.SpriteAssetPath}";
                m_EmojiStatusTone = ZMUIKitBannerTone.Success;

                UnityEngine.Object asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(report.SpriteAssetPath);
                if (asset != null) EditorGUIUtility.PingObject(asset);
            }
            catch (Exception ex)
            {
                m_EmojiStatusMessage = "构建失败：" + ex.Message;
                m_EmojiStatusTone = ZMUIKitBannerTone.Danger;
                Debug.LogException(ex);
            }

            RebuildBakerSubStage(animate: false, slideDirection: 1f);
            ShowToast(m_EmojiStatusMessage, m_EmojiStatusTone);
        }

        // =========================================================================
        // Shared Baker Field Helpers
        // =========================================================================
        private static VisualElement CreateIntSliderSettingRow(
            string label,
            string hint,
            int initialValue,
            int minVal,
            int maxVal,
            Action<int> onChanged)
        {
            var wrap = new VisualElement();
            wrap.AddToClassList("zmui-field-row");

            var slider = new SliderInt(minVal, maxVal) { value = Mathf.Clamp(initialValue, minVal, maxVal) };
            Action<int> syncFill = AttachFilledIntSliderVisuals(slider);

            var intField = new IntegerField { value = slider.value };
            intField.AddToClassList("zmui-input");
            intField.AddToClassList("zmui-num-field");

            slider.RegisterValueChangedCallback(evt =>
            {
                syncFill(evt.newValue);
                intField.SetValueWithoutNotify(evt.newValue);
                onChanged?.Invoke(evt.newValue);
            });
            intField.RegisterValueChangedCallback(evt =>
            {
                int clamped = Mathf.Clamp(evt.newValue, minVal, maxVal);
                slider.SetValueWithoutNotify(clamped);
                syncFill(clamped);
                intField.SetValueWithoutNotify(clamped);
                onChanged?.Invoke(clamped);
            });

            wrap.Add(slider);
            wrap.Add(intField);
            return CreateSettingRow(label, hint, wrap);
        }

        private static VisualElement CreateInlineIntSeg(int[] values, int currentValue, Action<int> onChanged)
        {
            string[] labels = new string[values.Length];
            for (int i = 0; i < values.Length; i++) labels[i] = values[i].ToString();
            return CreateInlineLabeledIntSeg(values, labels, currentValue, onChanged);
        }

        private static VisualElement CreateInlineLabeledIntSeg(int[] values, string[] labels, int currentValue, Action<int> onChanged)
        {
            var row = new VisualElement();
            row.AddToClassList("zmui-inline-seg");
            for (int i = 0; i < values.Length; i++)
            {
                int val = values[i];
                var btn = new Button(() => onChanged?.Invoke(val)) { text = labels[i] };
                btn.AddToClassList("zmui-inline-seg-btn");
                if (val == currentValue) btn.AddToClassList("zmui-inline-seg-btn-active");
                row.Add(btn);
            }
            return row;
        }

        private void OpenActiveBakerStandaloneWindow()
        {
            if (m_BakerSubTab == 0)
            {
                ZMFontAssetBakerWindow.ShowWindow();
            }
            else if (m_BakerSubTab == 1)
            {
                ZMTextGradientBakerWindow.OpenWindow();
            }
            else
            {
                ZMEmojiAtlasBuilderWindow.OpenWindow();
            }
        }
    }
}
