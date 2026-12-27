using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Components
{
    public enum ZMScrollDirection : byte
    {
        [InspectorName("垂直滚动")]
        Vertical = 0,
        [InspectorName("水平滚动")]
        Horizontal = 1
    }

    /// <summary>
    /// High-performance 0-GC virtualized infinite loop scroll list &amp; grid supporting:
    /// - Vertical &amp; Horizontal scrolling plus multi-column/row grid layout (stretch or fixed cross-axis size);
    /// - Native multi-template heterogeneous bucketed object pools (<see cref="ItemTemplates"/> + <see cref="ItemTemplateIndexProvider"/>);
    /// - Fixed-size and variable-size items (<see cref="ItemSizeProvider"/>, e.g. chat bubbles) via O(log N) prefix-sum binary search;
    /// - Same-frame per-template-bucket in-place coordinate handoff (0 SetActive/OnEnable churn on steady-state scrolling);
    /// - Zero-flicker incremental APIs: <see cref="AppendItems"/> (O(addCount)), <see cref="RefreshItem"/>, <see cref="UpdateItemSize"/>;
    /// - Pure event-driven recycling on <see cref="ScrollRect.onValueChanged"/> (0 persistent Update());
    /// - Smooth <see cref="ScrollToIndex"/> / <see cref="ScrollToEnd"/> driven on-demand via <see cref="ZMUITickManager"/>;
    /// - Automatic inertia stop on <see cref="IZMWindowVisibilityObserver"/> SmartShowHide.
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMLoopScrollView.png")]
#endif
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ScrollRect))]
    public class ZMLoopScrollView : MonoBehaviour, IZMTickable, IZMWindowVisibilityObserver
    {
        private struct ActiveSlot
        {
            public int TemplateIndex;
            public RectTransform Rect;
        }

        [SerializeField] private ScrollRect m_ScrollRect;
        [SerializeField] private RectTransform m_ItemTemplate;
        [SerializeField] private RectTransform[] m_ItemTemplates;
        [SerializeField] private ZMScrollDirection m_Direction = ZMScrollDirection.Vertical;
        [SerializeField] private float m_DefaultItemSize = 84f;
        [SerializeField] private float m_Spacing = 10f;
        [SerializeField] private int m_ConstraintCount = 1;
        [SerializeField] private float m_CrossAxisSpacing = 10f;
        [SerializeField] private float m_FixedCrossAxisItemSize = 0f;
        [SerializeField] private RectOffset m_Padding;
        [SerializeField] private int m_BufferCount = 2;

        /// <summary>Optional variable size provider returning primary-axis pixel size for each data index.</summary>
        public Func<int, float> ItemSizeProvider { get; set; }

        /// <summary>
        /// Optional template index provider for heterogeneous multi-template lists (returns 0..TemplateCount-1;
        /// out-of-range values are safely clamped). When null, template index 0 is used for all items.
        /// </summary>
        public Func<int, int> ItemTemplateIndexProvider { get; set; }

        /// <summary>Invoked when a pooled item becomes visible for a given data index.</summary>
        public Action<int, GameObject> OnBindItem { get; set; }

        /// <summary>Typed RectTransform variant of <see cref="OnBindItem"/>.</summary>
        public Action<int, RectTransform> OnBindItemRect { get; set; }

        /// <summary>Optional callback invoked right before an active item is returned to its template pool.</summary>
        public Action<int, RectTransform> OnRecycleItem { get; set; }

        public int TickSlotIndex { get; set; } = -1;

        public ScrollRect ScrollRect => m_ScrollRect != null ? m_ScrollRect : (m_ScrollRect = GetComponent<ScrollRect>());

        public RectTransform ItemTemplate
        {
            get => m_ItemTemplate;
            set
            {
                m_ItemTemplate = value;
                if (m_Initialized && m_ItemTemplate != null && m_ItemTemplate.gameObject.scene.IsValid())
                {
                    m_ItemTemplate.gameObject.SetActive(false);
                }
                EnsureTemplateBuckets(Mathf.Max(1, TemplateCount));
            }
        }

        public RectTransform[] ItemTemplates
        {
            get => m_ItemTemplates;
            set => SetItemTemplates(value);
        }

        public int TemplateCount
        {
            get
            {
                if (m_ItemTemplates != null && m_ItemTemplates.Length > 0)
                {
                    return m_ItemTemplates.Length;
                }
                return m_ItemTemplate != null ? 1 : 0;
            }
        }

        public ZMScrollDirection Direction
        {
            get => m_Direction;
            set => m_Direction = value;
        }

        public float DefaultItemSize
        {
            get => m_DefaultItemSize;
            set => m_DefaultItemSize = Mathf.Max(4f, value);
        }

        public float Spacing
        {
            get => m_Spacing;
            set => m_Spacing = Mathf.Max(0f, value);
        }

        public int ConstraintCount
        {
            get => Mathf.Max(1, m_ConstraintCount);
            set => m_ConstraintCount = Mathf.Max(1, value);
        }

        public float CrossAxisSpacing
        {
            get => m_CrossAxisSpacing;
            set => m_CrossAxisSpacing = Mathf.Max(0f, value);
        }

        /// <summary>
        /// Optional fixed cross-axis item size in pixels for multi-column/row Grid layouts.
        /// Set to <c>0</c> (default) to stretch items evenly across the available viewport width/height.
        /// </summary>
        public float FixedCrossAxisItemSize
        {
            get => m_FixedCrossAxisItemSize;
            set => m_FixedCrossAxisItemSize = Mathf.Max(0f, value);
        }

        public RectOffset Padding
        {
            get => m_Padding ?? (m_Padding = new RectOffset(8, 8, 8, 8));
            set => m_Padding = value ?? new RectOffset(8, 8, 8, 8);
        }

        public int BufferCount
        {
            get => Mathf.Max(0, m_BufferCount);
            set => m_BufferCount = Mathf.Max(0, value);
        }

        public int ItemCount => m_ItemCount;
        public int ActiveItemCount => m_ActiveItems.Count;

        public int PooledItemCount
        {
            get
            {
                int total = 0;
                for (int i = 0; i < m_TemplatePools.Count; i++)
                {
                    total += m_TemplatePools[i].Count;
                }
                return total;
            }
        }

        public int GetPooledItemCount(int templateIndex)
        {
            if (templateIndex < 0 || templateIndex >= m_TemplatePools.Count) return 0;
            return m_TemplatePools[templateIndex].Count;
        }

        public bool TryGetActiveItem(int index, out RectTransform item)
        {
            if (m_ActiveItems.TryGetValue(index, out ActiveSlot slot) && slot.Rect != null)
            {
                item = slot.Rect;
                return true;
            }
            item = null;
            return false;
        }

        private readonly Dictionary<int, ActiveSlot> m_ActiveItems = new Dictionary<int, ActiveSlot>(32);
        private readonly List<int> m_RecycleScratch = new List<int>(16);
        private readonly List<Stack<RectTransform>> m_TemplatePools = new List<Stack<RectTransform>>(4);
        private readonly List<List<RectTransform>> m_ReusableActiveByTemplate = new List<List<RectTransform>>(4);

        private UnityAction<Vector2> m_ScrollValueChangedDelegate;

        private float[] m_PrefixOffsets = Array.Empty<float>(); // length >= groupCount + 1
        private int m_ItemCount;
        private int m_GroupCount;
        private float m_TotalContentLength;
        private int m_LastStartIndex = -1;
        private int m_LastEndIndex = -1;
        private bool m_Initialized;

        // On-demand smooth scroll animation state
        private bool m_IsSmoothScrolling;
        private Vector2 m_ScrollStartPos;
        private Vector2 m_ScrollTargetPos;
        private float m_ScrollElapsed;
        private float m_ScrollDuration;

        private ZMWindowVisibilityScope m_VisibilityScope;

        private void Reset()
        {
            m_ScrollRect = GetComponent<ScrollRect>();
            m_Padding = new RectOffset(8, 8, 8, 8);
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            if (m_ScrollRect != null)
            {
                m_ScrollValueChangedDelegate ??= HandleScrollValueChanged;
                m_ScrollRect.onValueChanged.RemoveListener(m_ScrollValueChangedDelegate);
                m_ScrollRect.onValueChanged.AddListener(m_ScrollValueChangedDelegate);
            }

            if (Application.isPlaying)
            {
                m_VisibilityScope = GetComponentInParent<ZMWindowVisibilityScope>();
                m_VisibilityScope?.RegisterObserver(this);
            }

            if (m_ItemCount > 0)
            {
                UpdateVisibleItems(forceRebind: false, repositionExisting: false);
            }
        }

        private void OnDisable()
        {
            if (m_ScrollRect != null && m_ScrollValueChangedDelegate != null)
            {
                m_ScrollRect.onValueChanged.RemoveListener(m_ScrollValueChangedDelegate);
            }

            if (m_VisibilityScope != null)
            {
                m_VisibilityScope.UnregisterObserver(this);
                m_VisibilityScope = null;
            }

            StopSmoothScroll();
        }

        private void OnTransformParentChanged()
        {
            if (Application.isPlaying && isActiveAndEnabled)
            {
                if (m_VisibilityScope != null)
                {
                    m_VisibilityScope.UnregisterObserver(this);
                    m_VisibilityScope = null;
                }
                m_VisibilityScope = GetComponentInParent<ZMWindowVisibilityScope>();
                m_VisibilityScope?.RegisterObserver(this);
            }
        }

        private void OnDestroy()
        {
            StopSmoothScroll();
            m_ActiveItems.Clear();
            m_RecycleScratch.Clear();
            for (int i = 0; i < m_ReusableActiveByTemplate.Count; i++)
            {
                m_ReusableActiveByTemplate[i].Clear();
            }
            for (int i = 0; i < m_TemplatePools.Count; i++)
            {
                m_TemplatePools[i].Clear();
            }
        }

        /// <summary>
        /// Configures multiple heterogeneous item templates at runtime. Each template gets its own
        /// dedicated recycling pool bucket and same-frame in-place coordinate handoff list.
        /// </summary>
        public void SetItemTemplates(params RectTransform[] templates)
        {
            m_ItemTemplates = templates;
            if (templates != null && templates.Length > 0 && templates[0] != null)
            {
                m_ItemTemplate = templates[0];
            }

            HideSceneTemplates();
            EnsureTemplateBuckets(Mathf.Max(1, TemplateCount));
        }

        /// <summary>
        /// Sets total virtual item count (e.g. 10,000+) and rebuilds layout offsets in O(N) while instantiating only visible items.
        /// When <paramref name="keepPosition"/> is true, currently visible nodes with matching template indices are updated
        /// and rebound in-place with zero <c>SetActive(false-&gt;true)</c> screen flicker.
        /// </summary>
        public void SetItemCount(int count, bool keepPosition = false)
        {
            EnsureInitialized();
            if (m_ScrollRect == null || m_ScrollRect.content == null) return;

            StopSmoothScroll();
            m_ItemCount = Mathf.Max(0, count);
            RebuildLayoutMetrics();
            ApplyContentSize();

            if (!keepPosition)
            {
                m_ScrollRect.StopMovement();
                m_ScrollRect.content.anchoredPosition = Vector2.zero;
            }
            else
            {
                ClampContentPosition();
            }

            m_LastStartIndex = -1;
            m_LastEndIndex = -1;

            if (m_ItemCount == 0)
            {
                RecycleAllActive();
                return;
            }

            // In-place handoff update: items staying visible with the same template index avoid SetActive churn!
            UpdateVisibleItems(forceRebind: true, repositionExisting: true);
        }

        /// <summary>
        /// Appends <paramref name="addCount"/> new items at the tail in O(addCount) time without rescanning
        /// preceding prefix sums and with ZERO recycle/rebind/SetActive churn on already-visible items.
        /// Ideal for high-frequency world chat feeds and live battle logs.
        /// </summary>
        public void AppendItems(int addCount, bool scrollToBottomIfNearEnd = false, float nearEndThreshold = 32f)
        {
            if (addCount <= 0) return;
            EnsureInitialized();
            if (m_ScrollRect == null || m_ScrollRect.content == null) return;

            float viewportLen = GetViewportPrimarySize();
            float oldMaxScroll = Mathf.Max(0f, m_TotalContentLength - viewportLen);
            float currentScroll = GetCurrentScrollOffset();
            bool shouldScrollToEnd = scrollToBottomIfNearEnd &&
                (oldMaxScroll <= 0.01f || (oldMaxScroll - currentScroll) <= Mathf.Max(0f, nearEndThreshold));

            int oldItemCount = m_ItemCount;
            int oldGroupCount = m_GroupCount;
            int cols = ConstraintCount;

            m_ItemCount = oldItemCount + addCount;
            m_GroupCount = (m_ItemCount + cols - 1) / cols;

            float leadPad = m_Direction == ZMScrollDirection.Vertical ? m_Padding.top : m_Padding.left;
            float trailPad = m_Direction == ZMScrollDirection.Vertical ? m_Padding.bottom : m_Padding.right;

            if (ItemSizeProvider == null)
            {
                m_TotalContentLength = leadPad + trailPad + m_GroupCount * m_DefaultItemSize + Mathf.Max(0, m_GroupCount - 1) * m_Spacing;
            }
            else
            {
                EnsurePrefixCapacity(m_GroupCount + 1);

                int startGroup;
                float cursor;
                if (oldGroupCount == 0)
                {
                    startGroup = 0;
                    cursor = leadPad;
                    m_PrefixOffsets[0] = cursor;
                }
                else if (oldItemCount % cols != 0)
                {
                    // Last existing group was partially filled; recompute from that group forward
                    startGroup = oldGroupCount - 1;
                    cursor = m_PrefixOffsets[startGroup];
                }
                else
                {
                    // Previous last group omitted trailing m_Spacing; add it before starting new groups
                    startGroup = oldGroupCount;
                    cursor = m_PrefixOffsets[oldGroupCount] + m_Spacing;
                    m_PrefixOffsets[oldGroupCount] = cursor;
                }

                for (int g = startGroup; g < m_GroupCount; g++)
                {
                    float maxGroupSize = ComputeGroupPrimarySize(g, cols);
                    cursor += maxGroupSize;
                    if (g < m_GroupCount - 1) cursor += m_Spacing;
                    m_PrefixOffsets[g + 1] = cursor;
                }

                m_TotalContentLength = cursor + trailPad;
            }

            ApplyContentSize();

            if (shouldScrollToEnd)
            {
                StopSmoothScroll();
                m_ScrollRect.StopMovement();
                float newMaxScroll = Mathf.Max(0f, m_TotalContentLength - viewportLen);
                SetContentScrollOffset(newMaxScroll);
            }

            // Reset cached window bounds only if new items may fall inside viewport+buffer;
            // already-active items are untouched (0 OnDisable/OnEnable, 0 rebind) because forceRebind == false.
            UpdateVisibleItems(forceRebind: false, repositionExisting: false);
        }

        /// <summary>
        /// Rebinds a single data index if it is currently visible in the active window (0 layout recomputation).
        /// If its template index changed, swaps the node cleanly via the bucketed template pool.
        /// </summary>
        public void RefreshItem(int index)
        {
            if (index < 0 || index >= m_ItemCount) return;
            if (!m_ActiveItems.TryGetValue(index, out ActiveSlot slot) || slot.Rect == null) return;

            int desiredTpl = ResolveTemplateIndex(index);
            if (desiredTpl != slot.TemplateIndex)
            {
                EnsureTemplateBuckets(Mathf.Max(1, TemplateCount));
                ReturnToPool(index, slot.TemplateIndex, slot.Rect);
                RectTransform replacement = RentFromPool(desiredTpl);
                m_ActiveItems[index] = new ActiveSlot { TemplateIndex = desiredTpl, Rect = replacement };
                PositionItem(index, replacement);
                InvokeBind(index, replacement);
                return;
            }

            InvokeBind(index, slot.Rect);
        }

        /// <summary>
        /// Updates layout offsets starting from <paramref name="index"/>'s group forward after a dynamic item
        /// expands or collapses, smoothly repositioning currently visible items in-place with zero SetActive churn.
        /// </summary>
        public void UpdateItemSize(int index)
        {
            EnsureInitialized();
            if (index < 0 || index >= m_ItemCount || m_ScrollRect == null || m_ScrollRect.content == null) return;

            int cols = ConstraintCount;
            if (ItemSizeProvider == null)
            {
                if (m_ActiveItems.TryGetValue(index, out ActiveSlot activeSlot) && activeSlot.Rect != null)
                {
                    PositionItem(index, activeSlot.Rect);
                }
                return;
            }

            if (m_PrefixOffsets.Length < m_GroupCount + 1)
            {
                RebuildLayoutMetrics();
            }
            else
            {
                float trailPad = m_Direction == ZMScrollDirection.Vertical ? m_Padding.bottom : m_Padding.right;
                int startGroup = Mathf.Clamp(index / cols, 0, Mathf.Max(0, m_GroupCount - 1));
                float cursor = m_PrefixOffsets[startGroup];

                for (int g = startGroup; g < m_GroupCount; g++)
                {
                    float maxGroupSize = ComputeGroupPrimarySize(g, cols);
                    cursor += maxGroupSize;
                    if (g < m_GroupCount - 1) cursor += m_Spacing;
                    m_PrefixOffsets[g + 1] = cursor;
                }

                m_TotalContentLength = cursor + trailPad;
            }

            ApplyContentSize();
            ClampContentPosition();

            m_LastStartIndex = -1;
            m_LastEndIndex = -1;
            UpdateVisibleItems(forceRebind: false, repositionExisting: true);
        }

        /// <summary>
        /// Re-invokes bind callbacks on all currently visible items without reallocating nodes.
        /// </summary>
        public void RefreshVisibleItems()
        {
            if (m_ActiveItems.Count == 0)
            {
                UpdateVisibleItems(forceRebind: true, repositionExisting: false);
                return;
            }

            m_RecycleScratch.Clear();
            foreach (KeyValuePair<int, ActiveSlot> kv in m_ActiveItems)
            {
                m_RecycleScratch.Add(kv.Key);
            }

            for (int i = 0; i < m_RecycleScratch.Count; i++)
            {
                RefreshItem(m_RecycleScratch[i]);
            }
            m_RecycleScratch.Clear();
        }

        /// <summary>
        /// Scrolls to make <paramref name="index"/> visible at the leading edge of the viewport.
        /// If <paramref name="duration"/> &gt; 0, animates smoothly via <see cref="ZMUITickManager"/>.
        /// </summary>
        public void ScrollToIndex(int index, float duration = 0f)
        {
            EnsureInitialized();
            if (m_ItemCount <= 0 || m_ScrollRect == null || m_ScrollRect.content == null) return;

            int clampedIdx = Mathf.Clamp(index, 0, m_ItemCount - 1);
            int cols = ConstraintCount;
            int group = clampedIdx / cols;

            float targetOffset = GetGroupStartOffset(group);
            ScrollToOffsetInternal(targetOffset, duration);
        }

        /// <summary>
        /// Scrolls cleanly to the trailing end (bottom/right) of the content.
        /// </summary>
        public void ScrollToEnd(float duration = 0f)
        {
            EnsureInitialized();
            if (m_ItemCount <= 0 || m_ScrollRect == null || m_ScrollRect.content == null) return;

            float viewportLen = GetViewportPrimarySize();
            float maxScroll = Mathf.Max(0f, m_TotalContentLength - viewportLen);
            ScrollToOffsetInternal(maxScroll, duration);
        }

        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            if (!m_IsSmoothScrolling || m_ScrollRect == null || m_ScrollRect.content == null)
            {
                StopSmoothScroll();
                return;
            }

            m_ScrollElapsed += unscaledDeltaTime;
            float t = Mathf.Clamp01(m_ScrollElapsed / Mathf.Max(0.001f, m_ScrollDuration));
            float eased = 1f - (1f - t) * (1f - t) * (1f - t); // OutCubic

            m_ScrollRect.content.anchoredPosition = Vector2.LerpUnclamped(m_ScrollStartPos, m_ScrollTargetPos, eased);
            UpdateVisibleItems(forceRebind: false, repositionExisting: false);

            if (t >= 1f)
            {
                StopSmoothScroll();
            }
        }

        public void OnWindowVisibilityChanged(bool isVisible, ZMVisibilityReason reason)
        {
            if (!isVisible)
            {
                StopSmoothScroll();
                if (m_ScrollRect != null)
                {
                    m_ScrollRect.StopMovement();
                }
            }
        }

        private void ScrollToOffsetInternal(float targetOffset, float duration)
        {
            float viewportLen = GetViewportPrimarySize();
            float maxScroll = Mathf.Max(0f, m_TotalContentLength - viewportLen);
            targetOffset = Mathf.Clamp(targetOffset, 0f, maxScroll);

            Vector2 targetAnchoredPos = m_Direction == ZMScrollDirection.Vertical
                ? new Vector2(m_ScrollRect.content.anchoredPosition.x, targetOffset)
                : new Vector2(-targetOffset, m_ScrollRect.content.anchoredPosition.y);

            m_ScrollRect.StopMovement();

            if (duration <= 0.001f || !Application.isPlaying)
            {
                StopSmoothScroll();
                m_ScrollRect.content.anchoredPosition = targetAnchoredPos;
                UpdateVisibleItems(forceRebind: false, repositionExisting: false);
                return;
            }

            m_ScrollStartPos = m_ScrollRect.content.anchoredPosition;
            m_ScrollTargetPos = targetAnchoredPos;
            m_ScrollElapsed = 0f;
            m_ScrollDuration = duration;
            m_IsSmoothScrolling = true;
            ZMUITickManager.Register(this);
        }

        private void HandleScrollValueChanged(Vector2 normalizedPos)
        {
            UpdateVisibleItems(forceRebind: false, repositionExisting: false);
        }

        private void EnsureInitialized()
        {
            if (m_Initialized) return;
            m_Initialized = true;

            if (m_ScrollRect == null) m_ScrollRect = GetComponent<ScrollRect>();
            if (m_Padding == null) m_Padding = new RectOffset(8, 8, 8, 8);

            if (m_ScrollRect != null)
            {
                m_ScrollRect.vertical = m_Direction == ZMScrollDirection.Vertical;
                m_ScrollRect.horizontal = m_Direction == ZMScrollDirection.Horizontal;

                if (m_ScrollRect.content != null)
                {
                    RectTransform content = m_ScrollRect.content;
                    if (m_Direction == ZMScrollDirection.Vertical)
                    {
                        content.anchorMin = new Vector2(0f, 1f);
                        content.anchorMax = new Vector2(1f, 1f);
                        content.pivot = new Vector2(0.5f, 1f);
                    }
                    else
                    {
                        content.anchorMin = new Vector2(0f, 0f);
                        content.anchorMax = new Vector2(0f, 1f);
                        content.pivot = new Vector2(0f, 0.5f);
                    }
                }
            }

            HideSceneTemplates();
            EnsureTemplateBuckets(Mathf.Max(1, TemplateCount));
        }

        private void HideSceneTemplates()
        {
            if (m_ItemTemplate != null && m_ItemTemplate.gameObject.scene.IsValid())
            {
                m_ItemTemplate.gameObject.SetActive(false);
            }

            if (m_ItemTemplates != null)
            {
                for (int i = 0; i < m_ItemTemplates.Length; i++)
                {
                    RectTransform tpl = m_ItemTemplates[i];
                    if (tpl != null && tpl.gameObject.scene.IsValid())
                    {
                        tpl.gameObject.SetActive(false);
                    }
                }
            }
        }

        private void EnsureTemplateBuckets(int bucketCount)
        {
            int target = Mathf.Max(1, bucketCount);
            while (m_TemplatePools.Count < target)
            {
                m_TemplatePools.Add(new Stack<RectTransform>(16));
            }
            while (m_ReusableActiveByTemplate.Count < target)
            {
                m_ReusableActiveByTemplate.Add(new List<RectTransform>(16));
            }
        }

        private void EnsurePrefixCapacity(int needed)
        {
            if (m_PrefixOffsets.Length >= needed) return;
            int nextSize = Mathf.NextPowerOfTwo(Mathf.Max(16, needed));
            var next = new float[nextSize];
            if (m_PrefixOffsets.Length > 0)
            {
                Array.Copy(m_PrefixOffsets, next, m_PrefixOffsets.Length);
            }
            m_PrefixOffsets = next;
        }

        private float ComputeGroupPrimarySize(int group, int cols)
        {
            float maxGroupSize = 0f;
            int startIdx = group * cols;
            int endIdx = Mathf.Min(m_ItemCount, startIdx + cols);
            for (int idx = startIdx; idx < endIdx; idx++)
            {
                float sz = Mathf.Max(4f, ItemSizeProvider(idx));
                if (sz > maxGroupSize) maxGroupSize = sz;
            }
            return maxGroupSize;
        }

        private void RebuildLayoutMetrics()
        {
            int cols = ConstraintCount;
            m_GroupCount = m_ItemCount == 0 ? 0 : (m_ItemCount + cols - 1) / cols;

            float leadPad = m_Direction == ZMScrollDirection.Vertical ? m_Padding.top : m_Padding.left;
            float trailPad = m_Direction == ZMScrollDirection.Vertical ? m_Padding.bottom : m_Padding.right;

            if (m_GroupCount == 0)
            {
                m_TotalContentLength = leadPad + trailPad;
                return;
            }

            if (ItemSizeProvider == null)
            {
                // O(1) fixed-size math, zero prefix array needed
                m_TotalContentLength = leadPad + trailPad + m_GroupCount * m_DefaultItemSize + Mathf.Max(0, m_GroupCount - 1) * m_Spacing;
                return;
            }

            EnsurePrefixCapacity(m_GroupCount + 1);

            float cursor = leadPad;
            m_PrefixOffsets[0] = cursor;

            for (int g = 0; g < m_GroupCount; g++)
            {
                float maxGroupSize = ComputeGroupPrimarySize(g, cols);
                cursor += maxGroupSize;
                if (g < m_GroupCount - 1) cursor += m_Spacing;
                m_PrefixOffsets[g + 1] = cursor;
            }

            m_TotalContentLength = cursor + trailPad;
        }

        private void ApplyContentSize()
        {
            RectTransform content = m_ScrollRect.content;
            if (m_Direction == ZMScrollDirection.Vertical)
            {
                content.sizeDelta = new Vector2(content.sizeDelta.x, m_TotalContentLength);
            }
            else
            {
                content.sizeDelta = new Vector2(m_TotalContentLength, content.sizeDelta.y);
            }
        }

        private float GetCurrentScrollOffset()
        {
            if (m_ScrollRect == null || m_ScrollRect.content == null) return 0f;
            return m_Direction == ZMScrollDirection.Vertical
                ? Mathf.Max(0f, m_ScrollRect.content.anchoredPosition.y)
                : Mathf.Max(0f, -m_ScrollRect.content.anchoredPosition.x);
        }

        private void SetContentScrollOffset(float offset)
        {
            RectTransform content = m_ScrollRect.content;
            Vector2 pos = content.anchoredPosition;
            if (m_Direction == ZMScrollDirection.Vertical)
            {
                pos.y = offset;
            }
            else
            {
                pos.x = -offset;
            }
            content.anchoredPosition = pos;
        }

        private void ClampContentPosition()
        {
            RectTransform content = m_ScrollRect.content;
            float viewportLen = GetViewportPrimarySize();
            float maxScroll = Mathf.Max(0f, m_TotalContentLength - viewportLen);
            Vector2 pos = content.anchoredPosition;
            if (m_Direction == ZMScrollDirection.Vertical)
            {
                pos.y = Mathf.Clamp(pos.y, 0f, maxScroll);
            }
            else
            {
                pos.x = Mathf.Clamp(pos.x, -maxScroll, 0f);
            }
            content.anchoredPosition = pos;
        }

        private int ResolveTemplateIndex(int dataIndex)
        {
            int count = TemplateCount;
            if (count <= 1 || ItemTemplateIndexProvider == null) return 0;
            int idx = ItemTemplateIndexProvider(dataIndex);
            return Mathf.Clamp(idx, 0, count - 1);
        }

        private RectTransform GetTemplateRect(int templateIndex)
        {
            if (m_ItemTemplates != null && m_ItemTemplates.Length > 0)
            {
                int safe = Mathf.Clamp(templateIndex, 0, m_ItemTemplates.Length - 1);
                if (m_ItemTemplates[safe] != null) return m_ItemTemplates[safe];
            }
            return m_ItemTemplate;
        }

        private void UpdateVisibleItems(bool forceRebind, bool repositionExisting)
        {
            int tplCount = TemplateCount;
            if (m_ItemCount == 0 || tplCount == 0 || m_ScrollRect == null || m_ScrollRect.content == null)
            {
                return;
            }

            EnsureTemplateBuckets(tplCount);

            float scrollPos = GetCurrentScrollOffset();
            float viewportSize = GetViewportPrimarySize();

            int firstGroup = FindGroupIndexAtOffset(scrollPos) - BufferCount;
            int lastGroup = FindGroupIndexAtOffset(scrollPos + viewportSize) + BufferCount;

            firstGroup = Mathf.Clamp(firstGroup, 0, Mathf.Max(0, m_GroupCount - 1));
            lastGroup = Mathf.Clamp(lastGroup, 0, Mathf.Max(0, m_GroupCount - 1));

            int cols = ConstraintCount;
            int startIndex = firstGroup * cols;
            int endIndex = Mathf.Min(m_ItemCount - 1, (lastGroup + 1) * cols - 1);

            if (!forceRebind && !repositionExisting && startIndex == m_LastStartIndex && endIndex == m_LastEndIndex)
            {
                return;
            }

            m_LastStartIndex = startIndex;
            m_LastEndIndex = endIndex;

            // 1. Collect items leaving the visible + buffer window (or whose template index changed on forceRebind)
            //    into per-template-bucket in-frame handoff lists WITHOUT calling SetActive(false) yet,
            //    so entering items of the SAME template reuse them in-place with zero SetActive/OnEnable churn!
            m_RecycleScratch.Clear();
            for (int t = 0; t < m_ReusableActiveByTemplate.Count; t++)
            {
                m_ReusableActiveByTemplate[t].Clear();
            }

            foreach (KeyValuePair<int, ActiveSlot> kv in m_ActiveItems)
            {
                int idx = kv.Key;
                bool outOfRange = idx < startIndex || idx > endIndex;
                bool templateChanged = !outOfRange && forceRebind && kv.Value.TemplateIndex != ResolveTemplateIndex(idx);
                if (outOfRange || templateChanged)
                {
                    m_RecycleScratch.Add(idx);
                }
            }

            for (int i = 0; i < m_RecycleScratch.Count; i++)
            {
                int idx = m_RecycleScratch[i];
                ActiveSlot slot = m_ActiveItems[idx];
                m_ActiveItems.Remove(idx);
                if (slot.Rect != null)
                {
                    OnRecycleItem?.Invoke(idx, slot.Rect);
                    int bucket = Mathf.Clamp(slot.TemplateIndex, 0, m_ReusableActiveByTemplate.Count - 1);
                    m_ReusableActiveByTemplate[bucket].Add(slot.Rect);
                }
            }

            // 2. Bind items entering the window: prefer already-active handoff items from the SAME template bucket first
            for (int idx = startIndex; idx <= endIndex; idx++)
            {
                int tplIdx = ResolveTemplateIndex(idx);

                if (m_ActiveItems.TryGetValue(idx, out ActiveSlot existing))
                {
                    if (existing.Rect != null && existing.TemplateIndex == tplIdx)
                    {
                        if (forceRebind || repositionExisting)
                        {
                            PositionItem(idx, existing.Rect);
                        }
                        if (forceRebind)
                        {
                            InvokeBind(idx, existing.Rect);
                        }
                        continue;
                    }

                    // Template mismatch safety path when !forceRebind
                    m_ActiveItems.Remove(idx);
                    if (existing.Rect != null)
                    {
                        OnRecycleItem?.Invoke(idx, existing.Rect);
                        int oldBucket = Mathf.Clamp(existing.TemplateIndex, 0, m_ReusableActiveByTemplate.Count - 1);
                        m_ReusableActiveByTemplate[oldBucket].Add(existing.Rect);
                    }
                }

                RectTransform item;
                List<RectTransform> bucketHandoff = m_ReusableActiveByTemplate[tplIdx];
                int reusableCount = bucketHandoff.Count;
                if (reusableCount > 0)
                {
                    int last = reusableCount - 1;
                    item = bucketHandoff[last];
                    bucketHandoff.RemoveAt(last);
                    if (!item.gameObject.activeSelf)
                    {
                        item.gameObject.SetActive(true);
                    }
                }
                else
                {
                    item = RentFromPool(tplIdx);
                }

                m_ActiveItems[idx] = new ActiveSlot { TemplateIndex = tplIdx, Rect = item };
                PositionItem(idx, item);
                InvokeBind(idx, item);
            }

            // 3. Only deactivate and return leftover handoff items that were not claimed by same-template items this frame
            for (int t = 0; t < m_ReusableActiveByTemplate.Count; t++)
            {
                List<RectTransform> bucketList = m_ReusableActiveByTemplate[t];
                Stack<RectTransform> pool = m_TemplatePools[t];
                for (int i = 0; i < bucketList.Count; i++)
                {
                    RectTransform unused = bucketList[i];
                    if (unused != null)
                    {
                        unused.gameObject.SetActive(false);
                        pool.Push(unused);
                    }
                }
                bucketList.Clear();
            }
        }

        private void PositionItem(int index, RectTransform item)
        {
            int cols = ConstraintCount;
            int group = index / cols;
            int lane = index % cols;

            float primaryOffset = GetGroupStartOffset(group);
            float primarySize = GetItemPrimarySize(index);

            if (m_Direction == ZMScrollDirection.Vertical)
            {
                float contentW = GetContentCrossSize();
                float cellW;
                float startX;
                if (m_FixedCrossAxisItemSize > 0.01f)
                {
                    cellW = m_FixedCrossAxisItemSize;
                    float totalGridW = cols * cellW + (cols - 1) * m_CrossAxisSpacing;
                    float availW = Mathf.Max(0f, contentW - m_Padding.left - m_Padding.right);
                    startX = m_Padding.left + Mathf.Max(0f, (availW - totalGridW) * 0.5f);
                }
                else
                {
                    float usableW = Mathf.Max(1f, contentW - m_Padding.left - m_Padding.right - (cols - 1) * m_CrossAxisSpacing);
                    cellW = usableW / cols;
                    startX = m_Padding.left;
                }

                float x = startX + lane * (cellW + m_CrossAxisSpacing);

                item.anchorMin = new Vector2(0f, 1f);
                item.anchorMax = new Vector2(0f, 1f);
                item.pivot = new Vector2(0f, 1f);
                item.sizeDelta = new Vector2(cellW, primarySize);
                item.anchoredPosition = new Vector2(x, -primaryOffset);
            }
            else
            {
                float contentH = GetContentCrossSize();
                float cellH;
                float startY;
                if (m_FixedCrossAxisItemSize > 0.01f)
                {
                    cellH = m_FixedCrossAxisItemSize;
                    float totalGridH = cols * cellH + (cols - 1) * m_CrossAxisSpacing;
                    float availH = Mathf.Max(0f, contentH - m_Padding.top - m_Padding.bottom);
                    startY = m_Padding.top + Mathf.Max(0f, (availH - totalGridH) * 0.5f);
                }
                else
                {
                    float usableH = Mathf.Max(1f, contentH - m_Padding.top - m_Padding.bottom - (cols - 1) * m_CrossAxisSpacing);
                    cellH = usableH / cols;
                    startY = m_Padding.top;
                }

                float y = startY + lane * (cellH + m_CrossAxisSpacing);

                item.anchorMin = new Vector2(0f, 1f);
                item.anchorMax = new Vector2(0f, 1f);
                item.pivot = new Vector2(0f, 1f);
                item.sizeDelta = new Vector2(primarySize, cellH);
                item.anchoredPosition = new Vector2(primaryOffset, -y);
            }
        }

        private float GetItemPrimarySize(int index)
        {
            if (ItemSizeProvider != null)
            {
                return Mathf.Max(4f, ItemSizeProvider(index));
            }
            return m_DefaultItemSize;
        }

        private float GetGroupStartOffset(int group)
        {
            if (m_GroupCount == 0) return 0f;
            int g = Mathf.Clamp(group, 0, m_GroupCount - 1);
            if (ItemSizeProvider != null)
            {
                return m_PrefixOffsets[g];
            }

            float leadPad = m_Direction == ZMScrollDirection.Vertical ? m_Padding.top : m_Padding.left;
            return leadPad + g * (m_DefaultItemSize + m_Spacing);
        }

        private int FindGroupIndexAtOffset(float offset)
        {
            if (m_GroupCount <= 1) return 0;

            if (ItemSizeProvider == null)
            {
                float leadPad = m_Direction == ZMScrollDirection.Vertical ? m_Padding.top : m_Padding.left;
                float stride = Mathf.Max(1f, m_DefaultItemSize + m_Spacing);
                int idx = Mathf.FloorToInt((offset - leadPad) / stride);
                return Mathf.Clamp(idx, 0, m_GroupCount - 1);
            }

            // O(log N) binary search over prefix-sum offsets
            int lo = 0;
            int hi = m_GroupCount - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                float start = m_PrefixOffsets[mid];
                float end = m_PrefixOffsets[mid + 1];
                if (offset < start) hi = mid - 1;
                else if (offset >= end) lo = mid + 1;
                else return mid;
            }
            return Mathf.Clamp(lo, 0, m_GroupCount - 1);
        }

        private float GetViewportPrimarySize()
        {
            RectTransform vp = m_ScrollRect.viewport != null ? m_ScrollRect.viewport : (m_ScrollRect.transform as RectTransform);
            if (vp == null) return 400f;
            Rect r = vp.rect;
            float sz = m_Direction == ZMScrollDirection.Vertical ? r.height : r.width;
            return sz > 1f ? sz : 400f;
        }

        private float GetContentCrossSize()
        {
            RectTransform vp = m_ScrollRect.viewport != null ? m_ScrollRect.viewport : m_ScrollRect.content;
            if (vp == null) return 400f;
            Rect r = vp.rect;
            float sz = m_Direction == ZMScrollDirection.Vertical ? r.width : r.height;
            return sz > 1f ? sz : 400f;
        }

        private RectTransform RentFromPool(int templateIndex)
        {
            int safeBucket = Mathf.Clamp(templateIndex, 0, m_TemplatePools.Count - 1);
            Stack<RectTransform> pool = m_TemplatePools[safeBucket];
            while (pool.Count > 0)
            {
                RectTransform reused = pool.Pop();
                if (reused != null)
                {
                    if (!reused.gameObject.activeSelf) reused.gameObject.SetActive(true);
                    return reused;
                }
            }

            RectTransform template = GetTemplateRect(templateIndex);
            RectTransform created = Instantiate(template, m_ScrollRect.content);
            created.gameObject.SetActive(true);
            return created;
        }

        private void ReturnToPool(int index, int templateIndex, RectTransform item)
        {
            if (item == null) return;
            OnRecycleItem?.Invoke(index, item);
            item.gameObject.SetActive(false);
            int safeBucket = Mathf.Clamp(templateIndex, 0, m_TemplatePools.Count - 1);
            m_TemplatePools[safeBucket].Push(item);
        }

        private void RecycleAllActive()
        {
            if (m_ActiveItems.Count == 0) return;

            m_RecycleScratch.Clear();
            foreach (KeyValuePair<int, ActiveSlot> kv in m_ActiveItems)
            {
                m_RecycleScratch.Add(kv.Key);
            }

            for (int i = 0; i < m_RecycleScratch.Count; i++)
            {
                int idx = m_RecycleScratch[i];
                ActiveSlot slot = m_ActiveItems[idx];
                m_ActiveItems.Remove(idx);
                ReturnToPool(idx, slot.TemplateIndex, slot.Rect);
            }
            m_RecycleScratch.Clear();
        }

        private void InvokeBind(int index, RectTransform item)
        {
            OnBindItemRect?.Invoke(index, item);
            OnBindItem?.Invoke(index, item.gameObject);
        }

        private void StopSmoothScroll()
        {
            m_IsSmoothScrolling = false;
            ZMUITickManager.Unregister(this);
        }
    }
}
