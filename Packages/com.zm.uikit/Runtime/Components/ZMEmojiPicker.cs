using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.UI;
using ZM.UIKit.Core;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// Out-of-the-box Emoji Picker panel driven directly by <c>ZMEmoji_Lite</c> or any custom <see cref="TMP_SpriteAsset"/>.
    /// Renders all Emoji grid cells from the single atlas texture using normalized UV rects (1 DrawCall),
    /// reuses pooled <see cref="ZMButton"/> cells, tracks recently used emojis, and safely inserts Unicode
    /// strings at the active caret of a target <see cref="ZMInput"/> or <see cref="TMP_InputField"/>.
    /// Zero persistent Update().
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMEmojiPicker.png")]
#endif
    [DisallowMultipleComponent]
    public class ZMEmojiPicker : MonoBehaviour
    {
        private sealed class CellItem
        {
            public GameObject Root;
            public ZMButton Button;
            public RawImage Icon;
            public int CodePoint;
            public string FallbackSpriteTag;
        }

        [SerializeField] private TMP_SpriteAsset m_SpriteAsset;
        [SerializeField] private TMP_InputField m_TargetInput;
        [SerializeField] private RectTransform m_GridContainer;
        [SerializeField] private RectTransform m_RecentContainer;

        [SerializeField] private float m_CellSize = 48f;
        [SerializeField] private int m_MaxRecentCount = 12;
        [SerializeField] private string m_RecentPrefsKey = "ZMUIKit_RecentEmojis";
        [SerializeField] private bool m_AutoBuildOnEnable = true;

        public event Action<string> OnEmojiSelected;

        private readonly List<CellItem> m_MainCells = new List<CellItem>(144);
        private readonly List<CellItem> m_RecentCells = new List<CellItem>(16);
        private readonly List<int> m_RecentCodePoints = new List<int>(16);
        private bool m_Built;

        public TMP_SpriteAsset SpriteAsset
        {
            get => m_SpriteAsset != null ? m_SpriteAsset : ZMEmojiService.GetDefaultSpriteAsset();
            set
            {
                m_SpriteAsset = value;
                m_Built = false;
                if (isActiveAndEnabled) Rebuild();
            }
        }

        public TMP_InputField TargetInput
        {
            get => m_TargetInput;
            set => m_TargetInput = value;
        }

        public IReadOnlyList<int> RecentCodePoints => m_RecentCodePoints;

        private void OnEnable()
        {
            if (m_AutoBuildOnEnable && !m_Built)
            {
                LoadRecentFromPrefs();
                Rebuild();
            }
        }

        public void ConfigureContainers(RectTransform gridContainer, RectTransform recentContainer = null)
        {
            m_GridContainer = gridContainer;
            m_RecentContainer = recentContainer;
            ReparentPool(m_MainCells, m_GridContainer);
            ReparentPool(m_RecentCells, m_RecentContainer);
        }

        private static void ReparentPool(List<CellItem> pool, RectTransform parent)
        {
            if (parent == null) return;
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i].Root != null && pool[i].Root.transform.parent != parent)
                {
                    pool[i].Root.transform.SetParent(parent, false);
                }
            }
        }

        public void Rebuild()
        {
            TMP_SpriteAsset asset = SpriteAsset;
            if (asset == null || asset.spriteSheet == null || asset.spriteCharacterTable == null)
            {
                return;
            }

            if (m_GridContainer == null)
            {
                m_GridContainer = transform as RectTransform;
            }

            List<TMP_SpriteCharacter> chars = asset.spriteCharacterTable;
            int needed = chars.Count;
            EnsureCellPool(m_MainCells, m_GridContainer, needed);

            float texW = Mathf.Max(1f, asset.spriteSheet.width);
            float texH = Mathf.Max(1f, asset.spriteSheet.height);

            for (int i = 0; i < needed; i++)
            {
                TMP_SpriteCharacter ch = chars[i];
                CellItem cell = m_MainCells[i];

                if (ch == null)
                {
                    cell.Root.SetActive(false);
                    continue;
                }

                TMP_SpriteGlyph glyph = FindGlyph(asset, ch.glyphIndex);
                if (glyph == null)
                {
                    cell.Root.SetActive(false);
                    continue;
                }

                cell.Root.SetActive(true);
                cell.CodePoint = (int)ch.unicode;
                cell.FallbackSpriteTag = $"<sprite name=\"{ch.name}\">";
                ApplyGlyphToIcon(cell.Icon, asset.spriteSheet, glyph.glyphRect, texW, texH);
            }

            for (int i = needed; i < m_MainCells.Count; i++)
            {
                m_MainCells[i].Root.SetActive(false);
            }

            RefreshRecentRow();
            m_Built = true;
        }

        /// <summary>
        /// Programmatically selects a Unicode code point, updates MRU history, and inserts into <see cref="TargetInput"/>.
        /// </summary>
        public void SelectCodePoint(int codePoint)
        {
            if (codePoint <= 0) return;

            string emojiStr = char.ConvertFromUtf32(codePoint);
            RecordRecent(codePoint);
            InsertIntoTarget(emojiStr);
            OnEmojiSelected?.Invoke(emojiStr);
        }

        private void OnCellClicked(CellItem cell)
        {
            if (cell == null) return;

            if (cell.CodePoint > 0)
            {
                SelectCodePoint(cell.CodePoint);
            }
            else if (!string.IsNullOrEmpty(cell.FallbackSpriteTag))
            {
                InsertIntoTarget(cell.FallbackSpriteTag);
                OnEmojiSelected?.Invoke(cell.FallbackSpriteTag);
            }
        }

        private void InsertIntoTarget(string textToInsert)
        {
            if (m_TargetInput == null || string.IsNullOrEmpty(textToInsert)) return;

            if (m_TargetInput is ZMInput zmInput)
            {
                zmInput.InsertTextAtCaret(textToInsert);
                return;
            }

            string current = m_TargetInput.text ?? string.Empty;
            int caret = Mathf.Clamp(m_TargetInput.stringPosition, 0, current.Length);
            int anchor = Mathf.Clamp(m_TargetInput.selectionStringAnchorPosition, 0, current.Length);
            int start = Mathf.Min(caret, anchor);
            int end = Mathf.Max(caret, anchor);

            string updated = current.Substring(0, start) + textToInsert + current.Substring(end);
            m_TargetInput.text = updated;
            int nextPos = Mathf.Min(updated.Length, start + textToInsert.Length);
            m_TargetInput.stringPosition = nextPos;
            m_TargetInput.selectionStringAnchorPosition = nextPos;
            m_TargetInput.selectionStringFocusPosition = nextPos;
        }

        private void RecordRecent(int codePoint)
        {
            if (m_MaxRecentCount <= 0) return;

            m_RecentCodePoints.Remove(codePoint);
            m_RecentCodePoints.Insert(0, codePoint);
            while (m_RecentCodePoints.Count > m_MaxRecentCount)
            {
                m_RecentCodePoints.RemoveAt(m_RecentCodePoints.Count - 1);
            }

            SaveRecentToPrefs();
            RefreshRecentRow();
        }

        private void RefreshRecentRow()
        {
            if (m_RecentContainer == null) return;

            TMP_SpriteAsset asset = SpriteAsset;
            if (asset == null || asset.spriteSheet == null) return;

            int count = Mathf.Min(m_RecentCodePoints.Count, m_MaxRecentCount);
            EnsureCellPool(m_RecentCells, m_RecentContainer, count);

            float texW = Mathf.Max(1f, asset.spriteSheet.width);
            float texH = Mathf.Max(1f, asset.spriteSheet.height);

            for (int i = 0; i < count; i++)
            {
                int cp = m_RecentCodePoints[i];
                CellItem cell = m_RecentCells[i];

                if (!ZMEmojiService.TryGetSpriteIndex(asset, cp, out int charIdx)
                    || charIdx < 0
                    || charIdx >= asset.spriteCharacterTable.Count)
                {
                    cell.Root.SetActive(false);
                    continue;
                }

                TMP_SpriteCharacter ch = asset.spriteCharacterTable[charIdx];
                TMP_SpriteGlyph glyph = FindGlyph(asset, ch.glyphIndex);
                if (glyph == null)
                {
                    cell.Root.SetActive(false);
                    continue;
                }

                cell.Root.SetActive(true);
                cell.CodePoint = cp;
                cell.FallbackSpriteTag = $"<sprite name=\"{ch.name}\">";
                ApplyGlyphToIcon(cell.Icon, asset.spriteSheet, glyph.glyphRect, texW, texH);
            }

            for (int i = count; i < m_RecentCells.Count; i++)
            {
                m_RecentCells[i].Root.SetActive(false);
            }
        }

        private void EnsureCellPool(List<CellItem> pool, RectTransform parent, int needed)
        {
            while (pool.Count < needed)
            {
                int index = pool.Count;
                var go = new GameObject($"EmojiCell_{index}", typeof(RectTransform));
                go.layer = gameObject.layer;
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.SetParent(parent, false);
                rt.sizeDelta = new Vector2(m_CellSize, m_CellSize);

                RawImage icon = go.AddComponent<RawImage>();
                icon.raycastTarget = true;

                ZMButton btn = go.AddComponent<ZMButton>();
                btn.targetGraphic = icon;

                var cell = new CellItem
                {
                    Root = go,
                    Button = btn,
                    Icon = icon
                };

                btn.onClick.AddListener(() => OnCellClicked(cell));
                pool.Add(cell);
            }
        }

        private static TMP_SpriteGlyph FindGlyph(TMP_SpriteAsset asset, uint glyphIndex)
        {
            List<TMP_SpriteGlyph> glyphs = asset.spriteGlyphTable;
            if (glyphs == null) return null;

            if (glyphIndex < glyphs.Count && glyphs[(int)glyphIndex] != null && glyphs[(int)glyphIndex].index == glyphIndex)
            {
                return glyphs[(int)glyphIndex];
            }

            for (int i = 0; i < glyphs.Count; i++)
            {
                if (glyphs[i] != null && glyphs[i].index == glyphIndex)
                {
                    return glyphs[i];
                }
            }

            return null;
        }

        private static void ApplyGlyphToIcon(RawImage icon, Texture sheet, GlyphRect rect, float texW, float texH)
        {
            icon.texture = sheet;
            icon.uvRect = new Rect(
                rect.x / texW,
                rect.y / texH,
                rect.width / texW,
                rect.height / texH);
        }

        private void LoadRecentFromPrefs()
        {
            m_RecentCodePoints.Clear();
            if (!Application.isPlaying || string.IsNullOrEmpty(m_RecentPrefsKey)) return;

            string raw = PlayerPrefs.GetString(m_RecentPrefsKey, string.Empty);
            if (string.IsNullOrEmpty(raw)) return;

            string[] parts = raw.Split(',');
            for (int i = 0; i < parts.Length && m_RecentCodePoints.Count < m_MaxRecentCount; i++)
            {
                if (int.TryParse(parts[i], out int cp) && cp > 0 && !m_RecentCodePoints.Contains(cp))
                {
                    m_RecentCodePoints.Add(cp);
                }
            }
        }

        private void SaveRecentToPrefs()
        {
            if (!Application.isPlaying || string.IsNullOrEmpty(m_RecentPrefsKey)) return;

            if (m_RecentCodePoints.Count == 0)
            {
                PlayerPrefs.DeleteKey(m_RecentPrefsKey);
                return;
            }

            var parts = new string[m_RecentCodePoints.Count];
            for (int i = 0; i < m_RecentCodePoints.Count; i++)
            {
                parts[i] = m_RecentCodePoints[i].ToString();
            }
            PlayerPrefs.SetString(m_RecentPrefsKey, string.Join(",", parts));
        }
    }
}
