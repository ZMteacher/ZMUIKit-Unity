using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ZM.UIKit.Editor
{
    public enum ZMEmojiFontTableKind : byte
    {
        MonochromeStandard = 0,
        SupportedColrV0 = 1,
        SupportedCbdtCblc = 2,
        SupportedSbix = 3,
        UnsupportedColrV1 = 4,
        UnsupportedOtSvg = 5,
        InvalidSfnt = 6
    }

    public sealed class ZMEmojiFontValidationResult
    {
        public string SourceName;
        public bool IsValid;
        public ZMEmojiFontTableKind DetectedKind;
        public bool HasColr;
        public int ColrVersion;
        public bool HasCpal;
        public bool HasCbdt;
        public bool HasCblc;
        public bool HasSbix;
        public bool HasSvg;
        public string DiagnosticMessage;
    }

    /// <summary>
    /// Binary SFNT Table Directory validator guarding Unity projects against incompatible color Emoji fonts.
    /// Unity's embedded FreeType rasterizer supports <c>COLRv0</c>, <c>CBDT/CBLC</c>, and <c>sbix</c>,
    /// while <c>COLRv1</c> and <c>OT-SVG</c> (<c>SVG </c>) tables silently render as blank tofu boxes.
    /// Automatically inspects imported <c>.ttf</c>/<c>.otf</c>/<c>.ttc</c> font assets.
    /// </summary>
    public sealed class ZMEmojiFontValidator : AssetPostprocessor
    {
        private const uint TagTrueType = 0x00010000U;
        private const uint TagOtto = 0x4F54544FU;     // 'OTTO'
        private const uint TagTrue = 0x74727565U;     // 'true'
        private const uint TagTyp1 = 0x74797031U;     // 'typ1'
        private const uint TagTtcf = 0x74746366U;     // 'ttcf'

        private const uint TagColr = 0x434F4C52U;     // 'COLR'
        private const uint TagCpal = 0x4350414CU;     // 'CPAL'
        private const uint TagCbdt = 0x43424454U;     // 'CBDT'
        private const uint TagCblc = 0x43424C43U;     // 'CBLC'
        private const uint TagSbix = 0x73626978U;     // 'sbix'
        private const uint TagSvg  = 0x53564720U;     // 'SVG '

        public static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            if (importedAssets == null) return;

            for (int i = 0; i < importedAssets.Length; i++)
            {
                string assetPath = importedAssets[i];
                if (string.IsNullOrEmpty(assetPath)) continue;

                string ext = Path.GetExtension(assetPath);
                if (!string.Equals(ext, ".ttf", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(ext, ".otf", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(ext, ".ttc", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string fullPath = Path.GetFullPath(assetPath);
                if (!File.Exists(fullPath)) continue;

                ZMEmojiFontValidationResult result = ValidateFontFile(fullPath);
                if (!result.IsValid && (result.DetectedKind == ZMEmojiFontTableKind.UnsupportedColrV1
                    || result.DetectedKind == ZMEmojiFontTableKind.UnsupportedOtSvg))
                {
                    Debug.LogError(
                        $"[ZMUIKit][ZMEmojiFontValidator] Blocked incompatible color font '{assetPath}': {result.DiagnosticMessage}");
                }
            }
        }

        /// <summary>
        /// Reads and validates a font file from disk.
        /// </summary>
        public static ZMEmojiFontValidationResult ValidateFontFile(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                return new ZMEmojiFontValidationResult
                {
                    SourceName = filePath ?? string.Empty,
                    IsValid = false,
                    DetectedKind = ZMEmojiFontTableKind.InvalidSfnt,
                    DiagnosticMessage = "Font file does not exist."
                };
            }

            byte[] bytes = File.ReadAllBytes(filePath);
            return ValidateSfntBytes(bytes, Path.GetFileName(filePath));
        }

        /// <summary>
        /// Parses SFNT (or TTC) binary headers and Table Directory records to verify Unity FreeType color table compatibility.
        /// Accepts <c>COLR v0</c>, <c>CBDT/CBLC</c>, <c>sbix</c>, and standard monochrome fonts.
        /// Rejects <c>COLR v1+</c> and <c>SVG </c> (OT-SVG) tables.
        /// </summary>
        public static ZMEmojiFontValidationResult ValidateSfntBytes(byte[] data, string sourceName = null)
        {
            var result = new ZMEmojiFontValidationResult
            {
                SourceName = sourceName ?? "<memory>",
                ColrVersion = -1
            };

            if (data == null || data.Length < 12)
            {
                result.IsValid = false;
                result.DetectedKind = ZMEmojiFontTableKind.InvalidSfnt;
                result.DiagnosticMessage = "Buffer too small to contain a valid SFNT header (< 12 bytes).";
                return result;
            }

            uint sfntVersion = ReadUInt32BE(data, 0);
            var faceOffsets = new List<int>(4);

            if (sfntVersion == TagTtcf)
            {
                if (data.Length < 16)
                {
                    result.IsValid = false;
                    result.DetectedKind = ZMEmojiFontTableKind.InvalidSfnt;
                    result.DiagnosticMessage = "Truncated TrueType Collection (ttcf) header.";
                    return result;
                }

                uint numFonts = ReadUInt32BE(data, 8);
                int maxFaces = (int)Math.Min(numFonts, 64U);
                for (int i = 0; i < maxFaces; i++)
                {
                    int entryOffset = 12 + i * 4;
                    if (entryOffset + 4 > data.Length) break;
                    uint offset = ReadUInt32BE(data, entryOffset);
                    if (offset + 12 <= (uint)data.Length)
                    {
                        faceOffsets.Add((int)offset);
                    }
                }
            }
            else if (IsKnownSfntTag(sfntVersion))
            {
                faceOffsets.Add(0);
            }
            else
            {
                result.IsValid = false;
                result.DetectedKind = ZMEmojiFontTableKind.InvalidSfnt;
                result.DiagnosticMessage = $"Unrecognized SFNT signature 0x{sfntVersion:X8}.";
                return result;
            }

            for (int f = 0; f < faceOffsets.Count; f++)
            {
                InspectFaceDirectory(data, faceOffsets[f], result);
            }

            // Decision hierarchy: block COLRv1 or OT-SVG first
            if (result.HasColr && result.ColrVersion >= 1)
            {
                result.IsValid = false;
                result.DetectedKind = ZMEmojiFontTableKind.UnsupportedColrV1;
                result.DiagnosticMessage =
                    $"Detected OpenType 'COLR' v{result.ColrVersion} table in '{result.SourceName}'. " +
                    "Unity's FreeType rasterizer does not reliably support COLRv1 vector gradients and will render blank tofu boxes. " +
                    "Please switch to a COLRv0, CBDT/CBLC (e.g. NotoColorEmoji-CBDT.ttf), or sbix color font.";
                return result;
            }

            if (result.HasSvg)
            {
                result.IsValid = false;
                result.DetectedKind = ZMEmojiFontTableKind.UnsupportedOtSvg;
                result.DiagnosticMessage =
                    $"Detected OpenType 'SVG ' (OT-SVG) table in '{result.SourceName}'. " +
                    "Unity's FreeType rasterizer cannot render OT-SVG glyphs. " +
                    "Please switch to a COLRv0, CBDT/CBLC, or sbix color font.";
                return result;
            }

            if (result.HasColr && result.ColrVersion == 0)
            {
                result.IsValid = true;
                result.DetectedKind = ZMEmojiFontTableKind.SupportedColrV0;
                result.DiagnosticMessage = $"Valid Unity-compatible COLRv0 color font ({result.SourceName}).";
                return result;
            }

            if (result.HasCbdt || result.HasCblc)
            {
                result.IsValid = true;
                result.DetectedKind = ZMEmojiFontTableKind.SupportedCbdtCblc;
                result.DiagnosticMessage = $"Valid Unity-compatible CBDT/CBLC bitmap color font ({result.SourceName}).";
                return result;
            }

            if (result.HasSbix)
            {
                result.IsValid = true;
                result.DetectedKind = ZMEmojiFontTableKind.SupportedSbix;
                result.DiagnosticMessage = $"Valid Unity-compatible sbix color font ({result.SourceName}).";
                return result;
            }

            result.IsValid = true;
            result.DetectedKind = ZMEmojiFontTableKind.MonochromeStandard;
            result.DiagnosticMessage = $"Standard monochrome SFNT font ({result.SourceName}).";
            return result;
        }

        private static void InspectFaceDirectory(byte[] data, int faceOffset, ZMEmojiFontValidationResult result)
        {
            if (faceOffset < 0 || faceOffset + 12 > data.Length) return;

            ushort numTables = ReadUInt16BE(data, faceOffset + 4);
            int tableDirStart = faceOffset + 12;

            for (int i = 0; i < numTables; i++)
            {
                int recOffset = tableDirStart + i * 16;
                if (recOffset + 16 > data.Length) break;

                uint tag = ReadUInt32BE(data, recOffset);
                uint tableOffset = ReadUInt32BE(data, recOffset + 8);
                uint tableLength = ReadUInt32BE(data, recOffset + 12);

                switch (tag)
                {
                    case TagColr:
                        result.HasColr = true;
                        if (tableLength >= 2 && tableOffset + 2 <= (uint)data.Length)
                        {
                            ushort version = ReadUInt16BE(data, (int)tableOffset);
                            if (version > result.ColrVersion)
                            {
                                result.ColrVersion = version;
                            }
                        }
                        break;
                    case TagCpal:
                        result.HasCpal = true;
                        break;
                    case TagCbdt:
                        result.HasCbdt = true;
                        break;
                    case TagCblc:
                        result.HasCblc = true;
                        break;
                    case TagSbix:
                        result.HasSbix = true;
                        break;
                    case TagSvg:
                        result.HasSvg = true;
                        break;
                }
            }
        }

        private static bool IsKnownSfntTag(uint sig)
        {
            return sig == TagTrueType || sig == TagOtto || sig == TagTrue || sig == TagTyp1;
        }

        private static ushort ReadUInt16BE(byte[] data, int offset)
        {
            return (ushort)((data[offset] << 8) | data[offset + 1]);
        }

        private static uint ReadUInt32BE(byte[] data, int offset)
        {
            return ((uint)data[offset] << 24)
                | ((uint)data[offset + 1] << 16)
                | ((uint)data[offset + 2] << 8)
                | data[offset + 3];
        }
    }
}
