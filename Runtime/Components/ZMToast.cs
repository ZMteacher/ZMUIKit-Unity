using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ZM.UIKit.Core;

namespace ZM.UIKit.Components
{
    public enum ZMToastTone : byte
    {
        [InspectorName("普通提示 (Info)")]
        Info = 0,
        [InspectorName("成功 (Success)")]
        Success = 1,
        [InspectorName("警示 (Warning)")]
        Warning = 2,
        [InspectorName("错误 (Error)")]
        Error = 3
    }

    /// <summary>
    /// Zero-GC pooled lightweight toast notification &amp; anti-spam floating message queue with:
    /// - One-liner static API: <see cref="Show(string, ZMToastTone, float)"/> (auto-spawns non-blocking host if absent);
    /// - Internal <see cref="Stack{T}"/> object pooling (zero repeated Instantiate/Destroy);
    /// - Anti-spam deduplicate merge: repeated identical messages refresh TTL, pulse 1.12x scale, and update
    ///   trailing <c>×N</c> badge via 0-GC <see cref="ZMZeroGcFormatter"/> + <c>SetCharArray</c>;
    /// - Smooth upward stacking driven on-demand by <see cref="ZMUITickManager"/> (0 CPU when queue is empty).
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMToast.png")]
#endif
    [DisallowMultipleComponent]
    public class ZMToast : MonoBehaviour, IZMTickable
    {
        public const int DefaultSubCanvasSortingOrder = 29500;

        private sealed class ToastEntry
        {
            public GameObject Root;
            public RectTransform Rect;
            public CanvasGroup Group;
            public ZMImage Background;
            public ZMText Label;

            public string RawMessage;
            public string PreprocessedMessage;
            public ZMToastTone Tone;
            public int MergeCount;
            public float RemainingTime;
            public float FadeOutTime;
            public float CurrentY;
            public float TargetY;
            public float AppliedScale = 1f;
            public float PulseTimer;
            public bool Entering;
            public float EnterTimer;
            public bool Exiting;
            public readonly char[] TextBuf = new char[256];
        }

        private static ZMToast s_ActiveInstance;
        private static TMP_FontAsset s_DefaultFont;

        private static readonly Color ColInfoBg = new Color(0.06f, 0.12f, 0.24f, 0.96f);
        private static readonly Color ColInfoBorder = new Color(0.22f, 0.74f, 0.97f, 0.95f);
        private static readonly Color ColSuccessBg = new Color(0.05f, 0.18f, 0.13f, 0.96f);
        private static readonly Color ColSuccessBorder = new Color(0.20f, 0.83f, 0.60f, 0.95f);
        private static readonly Color ColWarnBg = new Color(0.22f, 0.15f, 0.04f, 0.96f);
        private static readonly Color ColWarnBorder = new Color(0.96f, 0.62f, 0.04f, 0.95f);
        private static readonly Color ColErrorBg = new Color(0.24f, 0.07f, 0.09f, 0.96f);
        private static readonly Color ColErrorBorder = new Color(0.94f, 0.27f, 0.27f, 0.95f);

        [SerializeField] private bool m_DeduplicateMerge = true;
        [Range(1, 8)]
        [SerializeField] private int m_MaxVisibleCount = 4;
        [SerializeField] private float m_DefaultDuration = 1.6f;
        [SerializeField] private float m_FadeOutDuration = 0.22f;

        [SerializeField] private float m_BaseAnchorY = 120f;
        [SerializeField] private float m_StackSpacing = 58f;
        [SerializeField] private float m_StackLerpSpeed = 14f;
        [SerializeField] private float m_MergePulseScale = 1.12f;
        [SerializeField] private float m_MaxWidth = 680f;
        [SerializeField] private TMP_FontAsset m_FontAsset;
        [SerializeField] private bool m_EnableEmojiPreprocess;

        public int TickSlotIndex { get; set; } = -1;
        public int ActiveCount => m_Active.Count;
        public int PooledCount => m_Pool.Count;

        public bool DeduplicateMerge
        {
            get => m_DeduplicateMerge;
            set => m_DeduplicateMerge = value;
        }

        public int MaxVisibleCount
        {
            get => m_MaxVisibleCount;
            set => m_MaxVisibleCount = Mathf.Clamp(value, 1, 8);
        }

        public float BaseAnchorY
        {
            get => m_BaseAnchorY;
            set => m_BaseAnchorY = value;
        }

        public TMP_FontAsset FontAsset
        {
            get => m_FontAsset;
            set => m_FontAsset = value;
        }

        public bool EnableEmojiPreprocess
        {
            get => m_EnableEmojiPreprocess;
            set
            {
                m_EnableEmojiPreprocess = value;
                for (int i = 0; i < m_Active.Count; i++)
                {
                    if (m_Active[i]?.Label != null) m_Active[i].Label.EnableEmojiPreprocess = value;
                }
            }
        }

        public static ZMToast ActiveInstance => s_ActiveInstance;

        public static TMP_FontAsset DefaultFont
        {
            get => s_DefaultFont;
            set => s_DefaultFont = value;
        }

        private readonly List<ToastEntry> m_Active = new List<ToastEntry>(8);
        private readonly Stack<ToastEntry> m_Pool = new Stack<ToastEntry>(8);
        private RectTransform m_Container;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatics()
        {
            s_ActiveInstance = null;
            s_DefaultFont = null;
        }

        public static ZMToast Show(string message, ZMToastTone tone = ZMToastTone.Info, float duration = 1.6f)
        {
            if (string.IsNullOrEmpty(message)) return s_ActiveInstance;

            ZMToast host = EnsureInstance();
            if (host == null) return null;

            host.ShowToast(message, tone, duration);
            return host;
        }

        public static void ClearAll()
        {
            if (s_ActiveInstance != null)
            {
                s_ActiveInstance.ClearActiveToasts();
            }
        }

        private void Awake()
        {
            if (s_ActiveInstance == null)
            {
                s_ActiveInstance = this;
            }
            EnsureHostContainer();
        }

        private void OnEnable()
        {
            EnsureIsolatedSubCanvas();
        }

        private void OnDisable()
        {
            ZMUITickManager.Unregister(this);
        }

        private void OnDestroy()
        {
            ZMUITickManager.Unregister(this);
            if (ReferenceEquals(s_ActiveInstance, this))
            {
                s_ActiveInstance = null;
            }
        }

        public void ShowToast(string message, ZMToastTone tone = ZMToastTone.Info, float duration = -1f)
        {
            if (string.IsNullOrEmpty(message)) return;
            EnsureHostContainer();

            float life = duration > 0f ? duration : m_DefaultDuration;

            // Anti-spam deduplicate merge: refresh existing active toast & bump ×N badge with 0-GC
            if (m_DeduplicateMerge)
            {
                for (int i = m_Active.Count - 1; i >= 0; i--)
                {
                    ToastEntry existing = m_Active[i];
                    if (!existing.Exiting
                        && existing.Tone == tone
                        && string.Equals(existing.RawMessage, message, StringComparison.Ordinal))
                    {
                        existing.MergeCount++;
                        existing.RemainingTime = life;
                        existing.PulseTimer = 0.22f;
                        WriteMergedLabelZeroGc(existing);
                        if (ShouldResizeForMergeCount(existing.MergeCount))
                        {
                            ResizeEntryToFit(existing);
                        }
                        ZMUITickManager.Register(this);
                        return;
                    }
                }
            }

            // Enforce max visible queue cap: accelerate oldest non-exiting toast out
            int nonExiting = 0;
            ToastEntry oldest = null;
            for (int i = 0; i < m_Active.Count; i++)
            {
                if (!m_Active[i].Exiting)
                {
                    if (oldest == null) oldest = m_Active[i];
                    nonExiting++;
                }
            }
            if (nonExiting >= m_MaxVisibleCount && oldest != null)
            {
                oldest.RemainingTime = 0f;
                oldest.Exiting = true;
                oldest.FadeOutTime = Mathf.Min(oldest.FadeOutTime, 0.12f);
            }

            ToastEntry entry = RentEntry();
            if (entry.Label != null)
            {
                entry.Label.EnableEmojiPreprocess = m_EnableEmojiPreprocess;
            }
            entry.RawMessage = message;
            entry.Tone = tone;
            entry.MergeCount = 1;
            entry.RemainingTime = life;
            entry.FadeOutTime = Mathf.Max(0.05f, m_FadeOutDuration);
            entry.Exiting = false;
            entry.Entering = true;
            entry.EnterTimer = 0f;
            entry.PulseTimer = 0f;
            entry.CurrentY = m_BaseAnchorY - 22f;
            entry.TargetY = m_BaseAnchorY;

            ApplyToneVisuals(entry, tone);

            // Preprocess ONCE (eliminates double PreprocessText on first show) and feed via SetCharArray
            string preprocessed = entry.Label.textPreprocessor != null
                ? entry.Label.textPreprocessor.PreprocessText(message)
                : message;
            entry.PreprocessedMessage = preprocessed;

            if (preprocessed != null && preprocessed.Length <= entry.TextBuf.Length)
            {
                for (int c = 0; c < preprocessed.Length; c++)
                {
                    entry.TextBuf[c] = preprocessed[c];
                }
                entry.Label.SetCharArray(entry.TextBuf, 0, preprocessed.Length);
            }
            else
            {
                entry.Label.text = preprocessed ?? string.Empty;
            }

            ResizeEntryToFit(entry);

            entry.Group.alpha = Application.isPlaying ? 0f : 1f;
            entry.AppliedScale = Application.isPlaying ? 0.92f : 1f;
            entry.Rect.localScale = new Vector3(entry.AppliedScale, entry.AppliedScale, 1f);
            entry.Rect.anchoredPosition = new Vector2(0f, Application.isPlaying ? entry.CurrentY : m_BaseAnchorY);
            entry.Root.SetActive(true);
            entry.Rect.SetAsLastSibling();

            m_Active.Add(entry);
            RecomputeStackTargets();

            if (!Application.isPlaying)
            {
                for (int i = 0; i < m_Active.Count; i++)
                {
                    m_Active[i].CurrentY = m_Active[i].TargetY;
                    m_Active[i].Rect.anchoredPosition = new Vector2(0f, m_Active[i].CurrentY);
                    m_Active[i].Group.alpha = 1f;
                    m_Active[i].AppliedScale = 1f;
                    m_Active[i].Rect.localScale = Vector3.one;
                }
            }

            ZMUITickManager.Register(this);
        }

        public void ClearActiveToasts()
        {
            for (int i = m_Active.Count - 1; i >= 0; i--)
            {
                RecycleEntry(m_Active[i]);
            }
            m_Active.Clear();
            ZMUITickManager.Unregister(this);
        }

        public int GetActiveMergeCount(int index)
        {
            if (index < 0 || index >= m_Active.Count) return 0;
            return m_Active[index].MergeCount;
        }

        public string GetActiveRawMessage(int index)
        {
            if (index < 0 || index >= m_Active.Count) return null;
            return m_Active[index].RawMessage;
        }

        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            if (m_Active.Count == 0)
            {
                ZMUITickManager.Unregister(this);
                return;
            }

            float dt = Mathf.Max(0f, unscaledDeltaTime);
            float lerpFactor = 1f - Mathf.Exp(-m_StackLerpSpeed * dt);

            for (int i = m_Active.Count - 1; i >= 0; i--)
            {
                ToastEntry e = m_Active[i];

                // Smooth vertical stack movement with snap & zero Transform dirtying during steady hold
                float deltaY = Mathf.Abs(e.CurrentY - e.TargetY);
                if (deltaY > 0.05f)
                {
                    e.CurrentY = Mathf.Lerp(e.CurrentY, e.TargetY, lerpFactor);
                    if (Mathf.Abs(e.CurrentY - e.TargetY) <= 0.05f)
                    {
                        e.CurrentY = e.TargetY;
                    }
                    e.Rect.anchoredPosition = new Vector2(0f, e.CurrentY);
                }
                else if (deltaY > 0f)
                {
                    e.CurrentY = e.TargetY;
                    e.Rect.anchoredPosition = new Vector2(0f, e.CurrentY);
                }

                // Enter pop-in & merge pulse: only touch localScale while animating (0 dirtying during hold)
                bool scaleChanged = false;
                float baseScale = 1f;
                if (e.Entering)
                {
                    e.EnterTimer += dt;
                    float et = Mathf.Clamp01(e.EnterTimer / 0.14f);
                    e.Group.alpha = et;
                    baseScale = Mathf.Lerp(0.92f, 1f, et);
                    scaleChanged = true;
                    if (et >= 1f)
                    {
                        e.Entering = false;
                        e.Group.alpha = 1f;
                        baseScale = 1f;
                    }
                }

                // Deduplicate merge Q-bounce scale pulse (1.12x -> 1.0x)
                if (e.PulseTimer > 0f)
                {
                    e.PulseTimer = Mathf.Max(0f, e.PulseTimer - dt);
                    float pt = e.PulseTimer / 0.22f;
                    float pulse = Mathf.Sin(pt * Mathf.PI);
                    baseScale = Mathf.Lerp(1f, m_MergePulseScale, pulse);
                    scaleChanged = true;
                }
                else if (Mathf.Abs(e.AppliedScale - 1f) > 0.0005f && !e.Entering)
                {
                    baseScale = 1f;
                    scaleChanged = true;
                }

                if (scaleChanged && Mathf.Abs(e.AppliedScale - baseScale) > 0.0005f)
                {
                    e.AppliedScale = baseScale;
                    e.Rect.localScale = new Vector3(baseScale, baseScale, 1f);
                }

                // Lifetime & fade-out
                if (!e.Exiting)
                {
                    e.RemainingTime -= dt;
                    if (e.RemainingTime <= 0f)
                    {
                        e.Exiting = true;
                        e.TargetY += 26f;
                    }
                }
                else
                {
                    e.FadeOutTime -= dt;
                    float alpha = m_FadeOutDuration > 0.001f
                        ? Mathf.Clamp01(e.FadeOutTime / m_FadeOutDuration)
                        : 0f;
                    e.Group.alpha = alpha;

                    if (e.FadeOutTime <= 0f)
                    {
                        m_Active.RemoveAt(i);
                        RecycleEntry(e);
                        RecomputeStackTargets();
                    }
                }
            }

            if (m_Active.Count == 0)
            {
                ZMUITickManager.Unregister(this);
            }
        }

        private void RecomputeStackTargets()
        {
            int visualRank = 0;
            for (int i = m_Active.Count - 1; i >= 0; i--)
            {
                ToastEntry e = m_Active[i];
                if (e.Exiting) continue;
                e.TargetY = m_BaseAnchorY + visualRank * m_StackSpacing;
                visualRank++;
            }
        }

        /// <summary>
        /// Zero-GC merge badge formatter: writes preprocessed text + " ×N" into per-entry char[] and calls SetCharArray.
        /// </summary>
        private static void WriteMergedLabelZeroGc(ToastEntry entry)
        {
            string baseStr = entry.PreprocessedMessage ?? entry.RawMessage ?? string.Empty;
            int maxBase = Mathf.Min(baseStr.Length, entry.TextBuf.Length - 16);
            int pos = 0;
            for (int i = 0; i < maxBase; i++)
            {
                entry.TextBuf[pos++] = baseStr[i];
            }

            entry.TextBuf[pos++] = ' ';
            entry.TextBuf[pos++] = '×';
            pos += ZMZeroGcFormatter.WriteInt(entry.TextBuf, pos, entry.MergeCount, false);

            entry.Label.SetCharArray(entry.TextBuf, 0, pos);
        }

        private static bool ShouldResizeForMergeCount(int mergeCount)
        {
            return mergeCount == 2
                || mergeCount == 10
                || mergeCount == 100
                || mergeCount == 1000
                || mergeCount == 10000;
        }

        private void ResizeEntryToFit(ToastEntry entry)
        {
            if (entry.Label == null || entry.Rect == null) return;

            float maxTextW = Mathf.Max(180f, m_MaxWidth - 44f);
            Vector2 pref = entry.Label.GetPreferredValues(maxTextW, 96f);
            float w = Mathf.Clamp(pref.x + 48f, 180f, m_MaxWidth);
            float h = Mathf.Clamp(pref.y + 22f, 44f, 88f);
            entry.Rect.sizeDelta = new Vector2(w, h);
            entry.Background.SetCornerRadii(h * 0.5f);
        }

        private static void ApplyToneVisuals(ToastEntry entry, ZMToastTone tone)
        {
            if (entry.Background == null) return;
            switch (tone)
            {
                case ZMToastTone.Success:
                    entry.Background.color = ColSuccessBg;
                    entry.Background.SetOutline(1.5f, ColSuccessBorder);
                    break;
                case ZMToastTone.Warning:
                    entry.Background.color = ColWarnBg;
                    entry.Background.SetOutline(1.5f, ColWarnBorder);
                    break;
                case ZMToastTone.Error:
                    entry.Background.color = ColErrorBg;
                    entry.Background.SetOutline(1.5f, ColErrorBorder);
                    break;
                default:
                    entry.Background.color = ColInfoBg;
                    entry.Background.SetOutline(1.5f, ColInfoBorder);
                    break;
            }
        }

        private ToastEntry RentEntry()
        {
            while (m_Pool.Count > 0)
            {
                ToastEntry pooled = m_Pool.Pop();
                if (pooled != null && pooled.Root != null)
                {
                    return pooled;
                }
            }

            return CreateEntry();
        }

        private void RecycleEntry(ToastEntry entry)
        {
            if (entry == null || entry.Root == null) return;
            entry.Root.SetActive(false);
            entry.RawMessage = null;
            entry.PreprocessedMessage = null;
            entry.MergeCount = 0;
            m_Pool.Push(entry);
        }

        private ToastEntry CreateEntry()
        {
            var go = new GameObject("ZMToastItem", typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(m_Container, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(320f, 46f);

            CanvasGroup cg = go.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            ZMImage bg = go.AddComponent<ZMImage>();
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(23f);
            bg.raycastTarget = false;

            var labelGo = new GameObject("Message", typeof(RectTransform));
            labelGo.layer = gameObject.layer;
            labelGo.transform.SetParent(go.transform, false);
            RectTransform labelRt = labelGo.GetComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(22f, 6f);
            labelRt.offsetMax = new Vector2(-22f, -6f);

            ZMText label = labelGo.AddComponent<ZMText>();
            TMP_FontAsset font = m_FontAsset != null ? m_FontAsset : ZMTooltip.ResolvePreferredFont(transform);
            if (font != null) label.font = font;
            label.fontSize = 20f;
            label.fontStyle = FontStyles.Bold;
            label.color = new Color(0.97f, 0.98f, 0.99f, 1f);
            label.alignment = TextAlignmentOptions.Center;
            ZMUnityCompat.SetWordWrapping(label, false);
            label.raycastTarget = false;
            label.EnableEmojiPreprocess = m_EnableEmojiPreprocess;

            go.SetActive(false);

            return new ToastEntry
            {
                Root = go,
                Rect = rt,
                Group = cg,
                Background = bg,
                Label = label
            };
        }

        private void EnsureHostContainer()
        {
            if (m_Container == null)
            {
                m_Container = transform as RectTransform;
            }

            EnsureIsolatedSubCanvas();

            CanvasGroup hostCg = GetComponent<CanvasGroup>();
            if (hostCg == null)
            {
                hostCg = gameObject.AddComponent<CanvasGroup>();
            }
            hostCg.blocksRaycasts = false;
            hostCg.interactable = false;

            if (m_FontAsset == null && s_DefaultFont != null)
            {
                m_FontAsset = s_DefaultFont;
            }
        }

        /// <summary>
        /// Isolates ZMToast on its own Sub-Canvas (static/dynamic batching separation) without GraphicRaycaster,
        /// inherits host sortingLayerID / UICamera render settings, elevates sortingOrder safely above host windows,
        /// and explicitly enables SDF AdditionalShaderChannels (TexCoord1|2|3).
        /// </summary>
        private void EnsureIsolatedSubCanvas(Canvas referenceCanvas = null)
        {
            Canvas subCanvas = GetComponent<Canvas>();
            if (subCanvas == null)
            {
                subCanvas = gameObject.AddComponent<Canvas>();
            }

            if (transform.parent != null)
            {
                Canvas hostCanvas = transform.parent.GetComponentInParent<Canvas>();
                int minOrder = subCanvas.sortingOrder > 0 ? subCanvas.sortingOrder : DefaultSubCanvasSortingOrder;
                ZMVertexChannelPacker.SyncSubCanvasWithHost(subCanvas, hostCanvas, minOrder);
            }
            else
            {
                int minOrder = subCanvas.sortingOrder > 0 ? subCanvas.sortingOrder : DefaultSubCanvasSortingOrder;
                ZMVertexChannelPacker.SyncStandaloneCanvasWithReference(subCanvas, referenceCanvas, minOrder);
            }
        }

        private static ZMToast EnsureInstance()
        {
            if (s_ActiveInstance != null)
            {
                s_ActiveInstance.EnsureIsolatedSubCanvas();
                return s_ActiveInstance;
            }

            ZMToast existing = ZMUnityCompat.FindFirstObject<ZMToast>(includeInactive: true);
            if (existing != null)
            {
                s_ActiveInstance = existing;
                if (!existing.gameObject.activeSelf) existing.gameObject.SetActive(true);
                existing.transform.SetAsLastSibling();
                existing.EnsureIsolatedSubCanvas();
                return existing;
            }

            Canvas rootCanvas = FindTopCanvas();
            if (rootCanvas == null) return null;

            var hostGo = new GameObject("ZMToastHost", typeof(RectTransform));
            hostGo.layer = rootCanvas.gameObject.layer;
            hostGo.transform.SetParent(rootCanvas.transform, false);
            RectTransform rt = hostGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            hostGo.transform.SetAsLastSibling();

            ZMToast toast = hostGo.AddComponent<ZMToast>();
            toast.EnsureIsolatedSubCanvas(rootCanvas);
            s_ActiveInstance = toast;
            return toast;
        }

        private static Canvas FindTopCanvas()
        {
            return ZMVertexChannelPacker.FindPreferredActiveRootCanvas();
        }
    }
}
