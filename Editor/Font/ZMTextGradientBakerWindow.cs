using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using ZM.UIKit.Components;

namespace ZM.UIKit.Editor.FontTools
{
    public enum ZMGradientPresetKind
    {
        ImperialGold3Stop = 0,
        LegendaryFlame5Stop = 1,
        CyberNeon5Stop = 2,
        SilverChrome4Stop = 3
    }

    /// <summary>
    /// Bakes any multi-stop <see cref="Gradient"/> (3-stop / 5-stop metallic shimmer, etc.) into a lightweight
    /// 1x32 PNG LUT texture and creates a matching TMP <see cref="Material"/> Preset bound to <c>_FaceTex</c>
    /// (with zero vertex doubling and full batching across texts sharing the preset).
    /// </summary>
    public sealed class ZMTextGradientBakerWindow : EditorWindow
    {
        private readonly ZMTextGradientBakerView m_View = new ZMTextGradientBakerView();

        public static void OpenWindow()
        {
            var win = GetWindow<ZMTextGradientBakerWindow>("Text Gradient LUT Baker");
            win.minSize = new Vector2(460f, 440f);
            win.Show();
        }

        private void OnEnable()
        {
            m_View.EnsureInitialized();
        }

        private void OnDisable()
        {
            m_View.Dispose();
        }

        private void OnGUI()
        {
            m_View.DrawGUI();
        }

        /// <summary>
        /// Creates a built-in commercial multi-stop metallic or glow gradient preset.
        /// </summary>
        public static Gradient CreatePresetGradient(ZMGradientPresetKind kind)
        {
            var g = new Gradient();
            switch (kind)
            {
                case ZMGradientPresetKind.LegendaryFlame5Stop:
                    g.SetKeys(
                        new[]
                        {
                            new GradientColorKey(new Color(1.00f, 0.98f, 0.78f), 0.00f),
                            new GradientColorKey(new Color(1.00f, 0.80f, 0.20f), 0.28f),
                            new GradientColorKey(new Color(1.00f, 0.48f, 0.08f), 0.56f),
                            new GradientColorKey(new Color(0.85f, 0.16f, 0.06f), 0.82f),
                            new GradientColorKey(new Color(0.45f, 0.05f, 0.05f), 1.00f)
                        },
                        new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
                    break;

                case ZMGradientPresetKind.CyberNeon5Stop:
                    g.SetKeys(
                        new[]
                        {
                            new GradientColorKey(new Color(0.75f, 1.00f, 1.00f), 0.00f),
                            new GradientColorKey(new Color(0.18f, 0.90f, 1.00f), 0.25f),
                            new GradientColorKey(new Color(0.48f, 0.42f, 1.00f), 0.55f),
                            new GradientColorKey(new Color(0.95f, 0.25f, 0.85f), 0.82f),
                            new GradientColorKey(new Color(0.55f, 0.08f, 0.45f), 1.00f)
                        },
                        new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
                    break;

                case ZMGradientPresetKind.SilverChrome4Stop:
                    g.SetKeys(
                        new[]
                        {
                            new GradientColorKey(new Color(1.00f, 1.00f, 1.00f), 0.00f),
                            new GradientColorKey(new Color(0.84f, 0.89f, 0.95f), 0.35f),
                            new GradientColorKey(new Color(0.52f, 0.58f, 0.68f), 0.65f),
                            new GradientColorKey(new Color(0.82f, 0.86f, 0.92f), 1.00f)
                        },
                        new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
                    break;

                default: // ImperialGold3Stop
                    g.SetKeys(
                        new[]
                        {
                            new GradientColorKey(new Color(1.00f, 0.96f, 0.70f), 0.00f),
                            new GradientColorKey(new Color(0.98f, 0.74f, 0.18f), 0.52f),
                            new GradientColorKey(new Color(0.68f, 0.36f, 0.06f), 1.00f)
                        },
                        new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
                    break;
            }
            return g;
        }

        /// <summary>
        /// Samples <paramref name="gradient"/> into an uncompressed RGBA32 Texture2D (default 1x32 vertical).
        /// For vertical gradients, top pixels (y = height - 1) correspond to t = 0 and bottom pixels (y = 0) to t = 1.
        /// </summary>
        public static Texture2D BakeGradientToTexture2D(
            Gradient gradient,
            int width = 1,
            int height = 32,
            bool vertical = true)
        {
            if (gradient == null) throw new ArgumentNullException(nameof(gradient));
            width = Mathf.Clamp(width, 1, 256);
            height = Mathf.Clamp(height, 1, 256);

            var tex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float t;
                    if (vertical)
                    {
                        t = height > 1 ? 1f - (y / (float)(height - 1)) : 0f;
                    }
                    else
                    {
                        t = width > 1 ? (x / (float)(width - 1)) : 0f;
                    }
                    pixels[y * width + x] = gradient.Evaluate(t);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        /// <summary>
        /// Writes a 1xN (or Nx1) gradient LUT PNG to disk, configures crisp LUT importer settings,
        /// and optionally generates a TMP Material Preset with <c>_FaceTex</c> bound.
        /// </summary>
        public static void BakeGradientLutAndMaterial(
            Gradient gradient,
            string pngAssetPath,
            TMP_FontAsset fontAsset,
            string materialAssetPath,
            int sampleCount,
            bool vertical,
            Vector2 faceUvSpeed,
            ZMTextStylePreset optionalStylePreset,
            out Texture2D importedLutTexture,
            out Material createdMaterialPreset)
        {
            importedLutTexture = null;
            createdMaterialPreset = null;

            string fullPngPath = Path.GetFullPath(pngAssetPath);
            string dir = Path.GetDirectoryName(fullPngPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            int width = vertical ? 1 : sampleCount;
            int height = vertical ? sampleCount : 1;
            Texture2D rawTex = BakeGradientToTexture2D(gradient, width, height, vertical);
            try
            {
                File.WriteAllBytes(fullPngPath, rawTex.EncodeToPNG());
            }
            finally
            {
                DestroyImmediate(rawTex);
            }

            AssetDatabase.ImportAsset(pngAssetPath, ImportAssetOptions.ForceUpdate);

            if (AssetImporter.GetAtPath(pngAssetPath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            importedLutTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(pngAssetPath);

            if (fontAsset != null && fontAsset.material != null && !string.IsNullOrEmpty(materialAssetPath))
            {
                string matDir = Path.GetDirectoryName(Path.GetFullPath(materialAssetPath));
                if (!string.IsNullOrEmpty(matDir) && !Directory.Exists(matDir))
                {
                    Directory.CreateDirectory(matDir);
                }

                Material existing = AssetDatabase.LoadAssetAtPath<Material>(materialAssetPath);
                Shader fullSdfShader = Shader.Find("TextMeshPro/Distance Field") ?? fontAsset.material.shader;

                Material mat;
                if (existing != null)
                {
                    mat = existing;
                    mat.shader = fullSdfShader;
                    mat.CopyPropertiesFromMaterial(fontAsset.material);
                }
                else
                {
                    mat = new Material(fontAsset.material);
                    if (fullSdfShader != null)
                    {
                        mat.shader = fullSdfShader;
                    }
                    AssetDatabase.CreateAsset(mat, materialAssetPath);
                }

                if (mat.HasProperty("_FaceTex"))
                {
                    mat.SetTexture("_FaceTex", importedLutTexture);
                    mat.SetTextureScale("_FaceTex", Vector2.one);
                    mat.SetTextureOffset("_FaceTex", Vector2.zero);
                }
                if (mat.HasProperty("_FaceColor"))
                {
                    mat.SetColor("_FaceColor", Color.white);
                }
                if (mat.HasProperty("_FaceUVSpeedX"))
                {
                    mat.SetFloat("_FaceUVSpeedX", faceUvSpeed.x);
                }
                if (mat.HasProperty("_FaceUVSpeedY"))
                {
                    mat.SetFloat("_FaceUVSpeedY", faceUvSpeed.y);
                }

                ShaderUtilities.UpdateShaderRatios(mat);
                EditorUtility.SetDirty(mat);
                createdMaterialPreset = mat;

                if (optionalStylePreset != null)
                {
                    Undo.RecordObject(optionalStylePreset, "Bind Gradient LUT Material Preset");
                    optionalStylePreset.DefaultFontAsset = fontAsset;
                    optionalStylePreset.FontMaterialPreset = mat;
                    EditorUtility.SetDirty(optionalStylePreset);
                }

                AssetDatabase.SaveAssets();
            }
        }
    }

    /// <summary>
    /// Shared IMGUI workbench view reused by both <see cref="ZMTextGradientBakerWindow"/>
    /// and the Asset Baker tab inside <see cref="ZMUIKitWindow"/>.
    /// </summary>
    internal sealed class ZMTextGradientBakerView : IDisposable
    {
        private Gradient m_Gradient;
        private int m_LutHeight = 32;
        private bool m_VerticalGradient = true;
        private TMP_FontAsset m_TargetFontAsset;
        private ZMTextStylePreset m_OptionalStylePreset;
        private Vector2 m_FaceUvSpeed = new Vector2(0f, 0f);
        private string m_OutputFolder = "Assets/ZMUIKit_Generated/TextGradients";
        private string m_PresetName = "ZMText_GoldMetal";
        private string m_StatusMessage = "配置任意多色 Gradient，点击下方按钮一键烘焙 1×32 PNG LUT 与 TMP Material Preset（不翻倍顶点）。";
        private Texture2D m_PreviewTex;

        public void EnsureInitialized()
        {
            if (m_Gradient == null)
            {
                m_Gradient = ZMTextGradientBakerWindow.CreatePresetGradient(ZMGradientPresetKind.ImperialGold3Stop);
            }
            if (m_PreviewTex == null)
            {
                RebuildPreviewTexture();
            }
        }

        public void Dispose()
        {
            if (m_PreviewTex != null)
            {
                UnityEngine.Object.DestroyImmediate(m_PreviewTex);
                m_PreviewTex = null;
            }
        }

        public void DrawGUI()
        {
            EnsureInitialized();

            EditorGUILayout.LabelField("ZMUIKit · 1×32 LUT 多色金属流光渐变字烘焙器", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "通过 1×32 轻量 PNG LUT 绑定至 TMP Material Preset 的 _FaceTex 通道实现三色/五色金属流光字：" +
                "不拆分网格、不翻倍顶点数，同预设文本 100% 合批。",
                MessageType.Info);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("快速商业流光预设", EditorStyles.miniBoldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("三色尊贵金")) ApplyPreset(ZMGradientPresetKind.ImperialGold3Stop, "ZMText_GoldMetal");
                if (GUILayout.Button("五色传说烈焰")) ApplyPreset(ZMGradientPresetKind.LegendaryFlame5Stop, "ZMText_LegendFlame");
                if (GUILayout.Button("五色赛博霓虹")) ApplyPreset(ZMGradientPresetKind.CyberNeon5Stop, "ZMText_CyberNeon");
                if (GUILayout.Button("四色钛银金属")) ApplyPreset(ZMGradientPresetKind.SilverChrome4Stop, "ZMText_SilverChrome");
            }

            EditorGUILayout.Space(6f);
            EditorGUI.BeginChangeCheck();
            m_Gradient = EditorGUILayout.GradientField(new GUIContent("Gradient (多色色带)"), m_Gradient);
            m_LutHeight = EditorGUILayout.IntPopup("LUT 采样精度", m_LutHeight, new[] { "1×16", "1×32 (推荐)", "1×64" }, new[] { 16, 32, 64 });
            m_VerticalGradient = EditorGUILayout.Toggle(new GUIContent("纵向渐变 (上->下)", "默认开启生成 1×N 贴图；关闭生成 N×1 横向流光贴图"), m_VerticalGradient);
            if (EditorGUI.EndChangeCheck())
            {
                RebuildPreviewTexture();
            }

            if (m_PreviewTex != null)
            {
                Rect previewRect = GUILayoutUtility.GetRect(120f, 36f, GUILayout.ExpandWidth(true));
                EditorGUI.DrawPreviewTexture(previewRect, m_PreviewTex, null, ScaleMode.StretchToFill);
            }

            EditorGUILayout.Space(8f);
            m_TargetFontAsset = (TMP_FontAsset)EditorGUILayout.ObjectField(
                new GUIContent("Target TMP_FontAsset", "指定后自动基于该字体图集生成可直接赋给 ZMText 的 Material Preset"),
                m_TargetFontAsset,
                typeof(TMP_FontAsset),
                false);
            m_OptionalStylePreset = (ZMTextStylePreset)EditorGUILayout.ObjectField(
                new GUIContent("Bind to StylePreset (可选)", "烘焙完成后自动绑定至该 ZMTextStylePreset.FontMaterialPreset"),
                m_OptionalStylePreset,
                typeof(ZMTextStylePreset),
                false);
            m_FaceUvSpeed = EditorGUILayout.Vector2Field(new GUIContent("Face UV Scroll Speed (流光速度)"), m_FaceUvSpeed);
            m_OutputFolder = EditorGUILayout.TextField("Output Folder", m_OutputFolder);
            m_PresetName = EditorGUILayout.TextField("Asset Base Name", m_PresetName);

            EditorGUILayout.Space(10f);
            if (GUILayout.Button("一键烘焙 1×32 LUT PNG + TMP Material Preset", GUILayout.Height(34f)))
            {
                ExecuteBake();
            }

            EditorGUILayout.Space(6f);
            EditorGUILayout.HelpBox(m_StatusMessage, MessageType.None);
        }

        private void ApplyPreset(ZMGradientPresetKind kind, string defaultName)
        {
            m_Gradient = ZMTextGradientBakerWindow.CreatePresetGradient(kind);
            m_PresetName = defaultName;
            RebuildPreviewTexture();
        }

        private void RebuildPreviewTexture()
        {
            if (m_PreviewTex != null)
            {
                UnityEngine.Object.DestroyImmediate(m_PreviewTex);
            }

            int w = m_VerticalGradient ? 1 : m_LutHeight;
            int h = m_VerticalGradient ? m_LutHeight : 1;
            m_PreviewTex = ZMTextGradientBakerWindow.BakeGradientToTexture2D(m_Gradient, w, h, m_VerticalGradient);
        }

        private void ExecuteBake()
        {
            if (string.IsNullOrWhiteSpace(m_OutputFolder) || !m_OutputFolder.StartsWith("Assets", StringComparison.Ordinal))
            {
                m_StatusMessage = "错误：Output Folder 必须位于 Assets/ 目录下。";
                return;
            }

            string safeName = string.IsNullOrWhiteSpace(m_PresetName) ? "ZMText_GradientLUT" : m_PresetName.Trim();
            string pngAssetPath = $"{m_OutputFolder.TrimEnd('/')}/{safeName}_LUT.png";
            string matAssetPath = m_TargetFontAsset != null
                ? $"{m_OutputFolder.TrimEnd('/')}/{safeName}_MatPreset.mat"
                : null;

            ZMTextGradientBakerWindow.BakeGradientLutAndMaterial(
                m_Gradient,
                pngAssetPath,
                m_TargetFontAsset,
                matAssetPath,
                m_LutHeight,
                m_VerticalGradient,
                m_FaceUvSpeed,
                m_OptionalStylePreset,
                out Texture2D lutTex,
                out Material matPreset);

            if (matPreset != null)
            {
                EditorGUIUtility.PingObject(matPreset);
                Selection.activeObject = matPreset;
                m_StatusMessage = $"烘焙成功！LUT: {pngAssetPath} ({lutTex.width}×{lutTex.height}) | Material Preset: {matAssetPath}";
            }
            else if (lutTex != null)
            {
                EditorGUIUtility.PingObject(lutTex);
                Selection.activeObject = lutTex;
                m_StatusMessage = $"LUT PNG 烘焙成功：{pngAssetPath} ({lutTex.width}×{lutTex.height})。指定 Target TMP_FontAsset 可同步生成 Material Preset。";
            }
        }
    }
}
