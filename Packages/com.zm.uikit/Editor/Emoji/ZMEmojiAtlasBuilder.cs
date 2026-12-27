using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;
using ZM.UIKit.Core;

namespace ZM.UIKit.Editor
{
    public sealed class ZMEmojiBuildReport
    {
        public int SourceFileCount;
        public int IncludedCount;
        public int SkippedFlagsCount;
        public int AtlasWidth;
        public int AtlasHeight;
        public long PngFileSizeBytes;
        public string PngAssetPath;
        public string SpriteAssetPath;
        public bool HasPersistedMaterialSubAsset;
    }

    /// <summary>
    /// Builds a packed full-color Emoji PNG atlas and a <see cref="TMP_SpriteAsset"/> with an embedded
    /// persistent <see cref="Material"/> sub-asset and baseline-aligned glyph metrics.
    /// Supports both EditorWindow usage and Unity Batchmode CLI invocation.
    /// </summary>
    public static class ZMEmojiAtlasBuilder
    {
        private struct EmojiSourceEntry
        {
            public string FilePath;
            public string Name;
            public uint Unicode;
        }

        public const string DefaultLitePngAssetPath = "Packages/com.zm.uikit/Resources/Emoji/ZMEmoji_Lite.png";
        public const string DefaultLiteSpriteAssetPath = "Packages/com.zm.uikit/Resources/Emoji/ZMEmoji_Lite.asset";

        /// <summary>
        /// Batchmode entry point:
        /// -executeMethod ZM.UIKit.Editor.ZMEmojiAtlasBuilder.BuildBuiltInLiteAtlasFromCli -zmEmojiSourceDir "&lt;dir&gt;"
        /// </summary>
        public static void BuildBuiltInLiteAtlasFromCli()
        {
            string sourceDir = GetCliArg("-zmEmojiSourceDir");
            if (string.IsNullOrEmpty(sourceDir) || !Directory.Exists(sourceDir))
            {
                Debug.LogError($"[ZMUIKit] Invalid or missing -zmEmojiSourceDir argument: '{sourceDir}'");
                EditorApplication.Exit(1);
                return;
            }

            try
            {
                ZMEmojiBuildReport report = BuildFromDirectory(
                    sourceDir,
                    DefaultLitePngAssetPath,
                    DefaultLiteSpriteAssetPath,
                    cellSize: 56,
                    padding: 2,
                    excludeRegionFlags: true);

                Debug.Log(
                    $"[ZMUIKit] Built ZMEmoji_Lite successfully: {report.IncludedCount} emojis, " +
                    $"{report.AtlasWidth}x{report.AtlasHeight}, {report.PngFileSizeBytes / 1024.0:F1} KB, " +
                    $"skippedFlags={report.SkippedFlagsCount}, persistedMaterial={report.HasPersistedMaterialSubAsset}");

                if (!report.HasPersistedMaterialSubAsset)
                {
                    Debug.LogError("[ZMUIKit] Material sub-asset verification failed!");
                    EditorApplication.Exit(2);
                    return;
                }

                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(3);
            }
        }

        public static ZMEmojiBuildReport BuildFromDirectory(
            string sourceDirectory,
            string outputPngAssetPath,
            string outputSpriteAssetPath,
            int cellSize = 56,
            int padding = 2,
            bool excludeRegionFlags = true)
        {
            if (string.IsNullOrEmpty(sourceDirectory) || !Directory.Exists(sourceDirectory))
            {
                throw new DirectoryNotFoundException($"Emoji source directory not found: {sourceDirectory}");
            }

            cellSize = Mathf.Clamp(cellSize, 16, 128);
            padding = Mathf.Clamp(padding, 0, 16);

            string[] files = Directory.GetFiles(sourceDirectory, "*.png", SearchOption.TopDirectoryOnly);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            var entries = new List<EmojiSourceEntry>(files.Length);
            int skippedFlags = 0;

            for (int i = 0; i < files.Length; i++)
            {
                string file = files[i];
                string stem = Path.GetFileNameWithoutExtension(file);
                if (TryParseCodePoints(stem, out List<int> codePoints) && codePoints.Count > 0)
                {
                    if (excludeRegionFlags && ContainsRegionFlag(codePoints))
                    {
                        skippedFlags++;
                        continue;
                    }

                    // Keep single-codepoint entries (skip unsupported multi-codepoint flag/ZWJ filenames unless custom)
                    if (codePoints.Count == 1)
                    {
                        entries.Add(new EmojiSourceEntry
                        {
                            FilePath = file,
                            Name = codePoints[0].ToString("x", CultureInfo.InvariantCulture),
                            Unicode = (uint)codePoints[0]
                        });
                    }
                }
                else
                {
                    // Custom studio emoji named by alias (e.g. "guild_smile.png")
                    entries.Add(new EmojiSourceEntry
                    {
                        FilePath = file,
                        Name = stem,
                        Unicode = 0u
                    });
                }
            }

            if (entries.Count == 0)
            {
                throw new InvalidOperationException("No valid PNG emoji images found in source directory.");
            }

            ComputeOptimalPotAtlasSize(entries.Count, cellSize, padding, out int atlasW, out int atlasH, out int cols);

            var atlasTex = new Texture2D(atlasW, atlasH, TextureFormat.RGBA32, mipChain: false);
            var clearPixels = new Color32[atlasW * atlasH];
            atlasTex.SetPixels32(clearPixels);

            int stride = cellSize + padding;
            var glyphRects = new GlyphRect[entries.Count];

            for (int i = 0; i < entries.Count; i++)
            {
                byte[] bytes = File.ReadAllBytes(entries[i].FilePath);
                var src = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
                try
                {
                    if (!src.LoadImage(bytes, markNonReadable: false))
                    {
                        throw new InvalidOperationException($"Failed to decode PNG: {entries[i].FilePath}");
                    }

                    Color32[] resized = ResampleBilinear(src, cellSize, cellSize);

                    int col = i % cols;
                    int rowFromTop = i / cols;
                    int x = padding + col * stride;
                    int yFromTop = padding + rowFromTop * stride;
                    int y = atlasH - yFromTop - cellSize; // Unity Texture2D origin is bottom-left

                    atlasTex.SetPixels32(x, y, cellSize, cellSize, resized);
                    glyphRects[i] = new GlyphRect(x, y, cellSize, cellSize);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(src);
                }
            }

            atlasTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            byte[] pngData = atlasTex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(atlasTex);

            string fullPngPath = Path.GetFullPath(outputPngAssetPath);
            string pngDir = Path.GetDirectoryName(fullPngPath);
            if (!string.IsNullOrEmpty(pngDir) && !Directory.Exists(pngDir))
            {
                Directory.CreateDirectory(pngDir);
            }
            File.WriteAllBytes(fullPngPath, pngData);

            AssetDatabase.ImportAsset(outputPngAssetPath, ImportAssetOptions.ForceUpdate);
            ConfigureAtlasTextureImporter(outputPngAssetPath);

            Texture2D importedAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>(outputPngAssetPath);
            if (importedAtlas == null)
            {
                throw new InvalidOperationException($"Failed to load imported atlas Texture2D at: {outputPngAssetPath}");
            }

            CreateOrUpdateSpriteAsset(outputSpriteAssetPath, importedAtlas, entries, glyphRects, cellSize);

            // Verify persisted Material sub-asset by reloading all sub-assets from disk
            bool hasPersistedMaterial = false;
            UnityEngine.Object[] allSubAssets = AssetDatabase.LoadAllAssetsAtPath(outputSpriteAssetPath);
            for (int i = 0; i < allSubAssets.Length; i++)
            {
                if (allSubAssets[i] is Material mat && mat.mainTexture == importedAtlas)
                {
                    hasPersistedMaterial = true;
                    break;
                }
            }

            return new ZMEmojiBuildReport
            {
                SourceFileCount = files.Length,
                IncludedCount = entries.Count,
                SkippedFlagsCount = skippedFlags,
                AtlasWidth = atlasW,
                AtlasHeight = atlasH,
                PngFileSizeBytes = pngData.Length,
                PngAssetPath = outputPngAssetPath,
                SpriteAssetPath = outputSpriteAssetPath,
                HasPersistedMaterialSubAsset = hasPersistedMaterial
            };
        }

        private static void CreateOrUpdateSpriteAsset(
            string spriteAssetPath,
            Texture2D atlasTexture,
            List<EmojiSourceEntry> entries,
            GlyphRect[] glyphRects,
            int cellSize)
        {
            string fullAssetPath = Path.GetFullPath(spriteAssetPath);
            string assetDir = Path.GetDirectoryName(fullAssetPath);
            if (!string.IsNullOrEmpty(assetDir) && !Directory.Exists(assetDir))
            {
                Directory.CreateDirectory(assetDir);
            }

            if (File.Exists(fullAssetPath))
            {
                AssetDatabase.DeleteAsset(spriteAssetPath);
            }

            TMP_SpriteAsset spriteAsset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            spriteAsset.name = Path.GetFileNameWithoutExtension(spriteAssetPath);
            spriteAsset.spriteSheet = atlasTexture;

            // Set TMP_SpriteAsset version to "1.1.0" so TMP uses spriteGlyphTable/spriteCharacterTable directly
            PropertyInfo versionProp = typeof(TMP_SpriteAsset).GetProperty(
                "version",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (versionProp != null && versionProp.CanWrite)
            {
                versionProp.SetValue(spriteAsset, "1.1.0");
            }
            else
            {
                FieldInfo versionField = typeof(TMP_SpriteAsset).GetField(
                    "m_Version",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                versionField?.SetValue(spriteAsset, "1.1.0");
            }

            List<TMP_SpriteGlyph> glyphs = spriteAsset.spriteGlyphTable;
            List<TMP_SpriteCharacter> characters = spriteAsset.spriteCharacterTable;
            glyphs.Clear();
            characters.Clear();

            float bearingY = Mathf.Round(cellSize * 0.80f);
            for (int i = 0; i < entries.Count; i++)
            {
                uint glyphIdx = (uint)i;
                var glyph = new TMP_SpriteGlyph
                {
                    index = glyphIdx,
                    metrics = new GlyphMetrics(cellSize, cellSize, 0f, bearingY, cellSize),
                    glyphRect = glyphRects[i],
                    scale = 1.0f,
                    atlasIndex = 0
                };
                glyphs.Add(glyph);

                var character = new TMP_SpriteCharacter(entries[i].Unicode, glyph)
                {
                    name = entries[i].Name,
                    scale = 1.15f
                };
                characters.Add(character);
            }

            AssetDatabase.CreateAsset(spriteAsset, spriteAssetPath);

            Shader spriteShader = Shader.Find("TextMeshPro/Sprite");
            if (spriteShader == null)
            {
                spriteShader = Shader.Find("UI/Default");
            }

            var material = new Material(spriteShader)
            {
                name = spriteAsset.name + "_Material",
                mainTexture = atlasTexture
            };

            spriteAsset.material = material;
            AssetDatabase.AddObjectToAsset(material, spriteAsset);

            spriteAsset.UpdateLookupTables();
            EditorUtility.SetDirty(material);
            EditorUtility.SetDirty(spriteAsset);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(spriteAssetPath, ImportAssetOptions.ForceUpdate);
        }

        private static void ConfigureAtlasTextureImporter(string pngAssetPath)
        {
            if (!(AssetImporter.GetAtPath(pngAssetPath) is TextureImporter importer)) return;

            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.sRGBTexture = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        private static void ComputeOptimalPotAtlasSize(
            int count,
            int cellSize,
            int padding,
            out int width,
            out int height,
            out int cols)
        {
            int stride = cellSize + padding;
            int[] sizes = { 256, 512, 1024, 2048 };

            int bestArea = int.MaxValue;
            width = 1024;
            height = 1024;
            cols = 1;

            for (int wIdx = 0; wIdx < sizes.Length; wIdx++)
            {
                int w = sizes[wIdx];
                int c = (w - padding) / stride;
                if (c <= 0) continue;

                for (int hIdx = 0; hIdx < sizes.Length; hIdx++)
                {
                    int h = sizes[hIdx];
                    int r = (h - padding) / stride;
                    if (r <= 0 || c * r < count) continue;

                    int area = w * h;
                    bool betterAspect = Mathf.Abs(w - h) < Mathf.Abs(width - height)
                        || (Mathf.Abs(w - h) == Mathf.Abs(width - height) && w >= h);
                    if (area < bestArea || (area == bestArea && betterAspect))
                    {
                        bestArea = area;
                        width = w;
                        height = h;
                        cols = c;
                    }
                }
            }
        }

        private static Color32[] ResampleBilinear(Texture2D src, int dstW, int dstH)
        {
            int srcW = src.width;
            int srcH = src.height;
            Color32[] srcPixels = src.GetPixels32();
            var dst = new Color32[dstW * dstH];

            for (int y = 0; y < dstH; y++)
            {
                float v = (y + 0.5f) / dstH * srcH - 0.5f;
                int y0 = Mathf.Clamp(Mathf.FloorToInt(v), 0, srcH - 1);
                int y1 = Mathf.Clamp(y0 + 1, 0, srcH - 1);
                float fy = Mathf.Clamp01(v - y0);

                for (int x = 0; x < dstW; x++)
                {
                    float u = (x + 0.5f) / dstW * srcW - 0.5f;
                    int x0 = Mathf.Clamp(Mathf.FloorToInt(u), 0, srcW - 1);
                    int x1 = Mathf.Clamp(x0 + 1, 0, srcW - 1);
                    float fx = Mathf.Clamp01(u - x0);

                    Color32 c00 = srcPixels[y0 * srcW + x0];
                    Color32 c10 = srcPixels[y0 * srcW + x1];
                    Color32 c01 = srcPixels[y1 * srcW + x0];
                    Color32 c11 = srcPixels[y1 * srcW + x1];

                    // Premultiplied-alpha bilinear interpolation avoids dark fringes around transparent emoji edges
                    dst[y * dstW + x] = BilerpPremultiplied(c00, c10, c01, c11, fx, fy);
                }
            }

            return dst;
        }

        private static Color32 BilerpPremultiplied(Color32 c00, Color32 c10, Color32 c01, Color32 c11, float fx, float fy)
        {
            float w00 = (1f - fx) * (1f - fy);
            float w10 = fx * (1f - fy);
            float w01 = (1f - fx) * fy;
            float w11 = fx * fy;

            float a00 = c00.a / 255f;
            float a10 = c10.a / 255f;
            float a01 = c01.a / 255f;
            float a11 = c11.a / 255f;

            float a = a00 * w00 + a10 * w10 + a01 * w01 + a11 * w11;
            if (a <= 0.0001f) return new Color32(0, 0, 0, 0);

            float r = (c00.r * a00 * w00 + c10.r * a10 * w10 + c01.r * a01 * w01 + c11.r * a11 * w11) / a;
            float g = (c00.g * a00 * w00 + c10.g * a10 * w10 + c01.g * a01 * w01 + c11.g * a11 * w11) / a;
            float b = (c00.b * a00 * w00 + c10.b * a10 * w10 + c01.b * a01 * w01 + c11.b * a11 * w11) / a;

            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));
        }

        private static bool TryParseCodePoints(string fileStem, out List<int> codePoints)
        {
            codePoints = new List<int>(2);
            if (string.IsNullOrEmpty(fileStem)) return false;

            string s = fileStem.Trim();
            if (s.StartsWith("emoji_u", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(7);
            }
            else if (s.StartsWith("U+", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(2);
            }
            else if ((s[0] == 'u' || s[0] == 'U') && s.Length >= 4 && IsHexString(s.Substring(1)))
            {
                s = s.Substring(1);
            }

            string[] parts = s.Split(new[] { '_', '-' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;

            for (int i = 0; i < parts.Length; i++)
            {
                string token = parts[i];
                if (token.StartsWith("U+", StringComparison.OrdinalIgnoreCase))
                {
                    token = token.Substring(2);
                }

                if (token.Length < 4 || token.Length > 6 || !IsHexString(token))
                {
                    codePoints.Clear();
                    return false;
                }

                if (int.TryParse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int cp) && cp > 0)
                {
                    codePoints.Add(cp);
                }
                else
                {
                    codePoints.Clear();
                    return false;
                }
            }

            return codePoints.Count > 0;
        }

        private static bool IsHexString(string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool isHex = (c >= '0' && c <= '9')
                    || (c >= 'a' && c <= 'f')
                    || (c >= 'A' && c <= 'F');
                if (!isHex) return false;
            }
            return value.Length > 0;
        }

        private static bool ContainsRegionFlag(List<int> codePoints)
        {
            for (int i = 0; i < codePoints.Count; i++)
            {
                if (ZMEmojiPreprocessor.IsRegionalIndicatorCodePoint(codePoints[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private static string GetCliArg(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], key, StringComparison.Ordinal))
                {
                    return args[i + 1];
                }
            }
            return null;
        }
    }
}
