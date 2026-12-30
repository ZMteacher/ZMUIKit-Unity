using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ZM.UIKit.Core;

namespace ZM.UIKit.Diagnostics
{
    /// <summary>
    /// Convenience runtime debug facade aliasing <see cref="ZMUIKitSettings.ShowRaycastHitboxes"/>.
    /// </summary>
    public static class ZMUIKitDebug
    {
        public static bool ShowRaycastHitboxes
        {
            get => ZMUIKitSettings.ShowRaycastHitboxes;
            set => ZMUIKitSettings.ShowRaycastHitboxes = value;
        }
    }

    /// <summary>
    /// Real-time, single-mesh batched raycast hitbox visualization overlay (<see cref="MaskableGraphic"/>).
    /// - When <see cref="ZMUIKitSettings.ShowRaycastHitboxes"/> is <c>false</c>: 0 mounted components, 0 CPU polling,
    ///   0 DrawCalls, and 0 GC;
    /// - When <see cref="ZMUIKitSettings.ShowRaycastHitboxes"/> is <c>true</c>: mounts one topmost overlay per active
    ///   root <see cref="Canvas"/> using <see cref="Texture2D.whiteTexture"/> (1 DrawCall) and <see cref="ZMVertexPool"/>
    ///   (0 GC) to draw exact native 4-direction <see cref="Graphic.raycastPadding"/> hitboxes in real time across
    ///   EditMode, PlayMode, and mobile devices.
    /// - Marked <see cref="HideFlags.DontSaveInEditor"/> | <see cref="HideFlags.DontSaveInBuild"/> so scene files are
    ///   never dirtied or polluted.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ZMRaycastHitboxOverlay : MaskableGraphic
    {
        public const string OverlayObjectName = "[ZMRaycastHitboxOverlay]";
        public const int DefaultSubCanvasSortingOrder = 30000;

        private const HideFlags OverlayHideFlags =
            HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild | HideFlags.HideInHierarchy;

        private const float HitboxBorderWidth = 2.5f;
        private const float VisualInnerBorderWidth = 1.5f;
        private const float CanvasRescanIntervalSeconds = 0.25f;
        private const float HashCheckIntervalSeconds = 0.10f;
        private const float StatusCacheTtlSeconds = 0.25f;
        private const int MaxSafeVertexCount = 64000;

        private struct CachedGraphicStatus
        {
            public ZMRaycastStatus Status;
            public float ExpireTime;
        }

        // Emerald green valid interactive hitbox border + translucent fill
        private static readonly Color32 ColValidBorder = new Color32(34, 235, 100, 235);
        private static readonly Color32 ColValidFill = new Color32(34, 230, 96, 36);

        // Crisp white inner visual-rect outline when native raycastPadding != Vector4.zero
        private static readonly Color32 ColVisualInnerBorder = new Color32(255, 255, 255, 215);

        // Warning red border + faint fill for redundant raycastTarget == true graphics
        private static readonly Color32 ColRedundantBorder = new Color32(255, 56, 56, 240);
        private static readonly Color32 ColRedundantFill = new Color32(255, 56, 56, 24);

        private static readonly List<ZMRaycastHitboxOverlay> s_ActiveOverlays = new List<ZMRaycastHitboxOverlay>(8);
        private static readonly List<Graphic> s_GraphicScratch = new List<Graphic>(128);
        private static readonly List<GameObject> s_RootGoScratch = new List<GameObject>(32);
        private static readonly List<Canvas> s_CanvasScratch = new List<Canvas>(16);
        private static readonly HashSet<Canvas> s_RootCanvasScratch = new HashSet<Canvas>();
        private static readonly Dictionary<int, CachedGraphicStatus> s_StatusCache = new Dictionary<int, CachedGraphicStatus>(128);
        private static readonly OverlayTickDriver s_TickDriver = new OverlayTickDriver();

        private static bool s_SceneHookRegistered;
        private static float s_CanvasRescanAccumulator;
        private static float s_HashCheckAccumulator;
        private static float s_StatusCacheClock;

        private Canvas m_OwnerRootCanvas;
        private int m_LastStateHash;
        private bool m_HasLastStateHash;

        public static int ActiveOverlayCount => s_ActiveOverlays.Count;

        public override Texture mainTexture => Texture2D.whiteTexture;

        private sealed class OverlayTickDriver : IZMTickable
        {
            public int TickSlotIndex { get; set; } = -1;

            public void OnZMTick(float deltaTime, float unscaledDeltaTime)
            {
                if (!ZMUIKitSettings.ShowRaycastHitboxes)
                {
                    SyncGlobalState(false);
                    return;
                }

                float dt = Mathf.Max(0f, unscaledDeltaTime);
                s_StatusCacheClock += dt;
                s_CanvasRescanAccumulator += dt;
                if (s_CanvasRescanAccumulator >= CanvasRescanIntervalSeconds || s_ActiveOverlays.Count == 0)
                {
                    s_CanvasRescanAccumulator = 0f;
                    EnsureOverlaysForAllActiveRootCanvases(includeDontDestroyOnLoadScan: false);
                }

                s_HashCheckAccumulator += dt;
                if (s_HashCheckAccumulator >= HashCheckIntervalSeconds)
                {
                    s_HashCheckAccumulator = 0f;
                    RefreshActiveOverlays(forceRebuild: false);
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatics()
        {
            UnregisterRuntimeHooks();
            s_ActiveOverlays.Clear();
            s_GraphicScratch.Clear();
            s_RootGoScratch.Clear();
            s_CanvasScratch.Clear();
            s_RootCanvasScratch.Clear();
            s_StatusCache.Clear();
            s_CanvasRescanAccumulator = 0f;
            s_HashCheckAccumulator = 0f;
            s_StatusCacheClock = 0f;
            s_TickDriver.TickSlotIndex = -1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnAfterSceneLoad()
        {
            // Zero overhead when disabled in ZMUIKitSettings.asset!
            if (ZMUIKitSettings.ShowRaycastHitboxes)
            {
                SyncGlobalState(true);
            }
        }

        /// <summary>
        /// Synchronizes overlay existence and tick driver registration with <paramref name="enabled"/>.
        /// Safe in both EditMode and PlayMode.
        /// </summary>
        public static void SyncGlobalState(bool enabled)
        {
            if (enabled)
            {
                s_StatusCache.Clear();
                EnsureOverlaysForAllActiveRootCanvases(includeDontDestroyOnLoadScan: true);
                RefreshActiveOverlays(forceRebuild: true);

                if (Application.isPlaying)
                {
                    RegisterRuntimeHooks();
                }
            }
            else
            {
                UnregisterRuntimeHooks();
                DestroyAllOverlays();
                s_StatusCache.Clear();
            }
        }

        /// <summary>
        /// Refreshes active overlays when canvas set or hitbox geometry changes.
        /// Returns <c>true</c> if any overlay was created, removed, or dirtied.
        /// </summary>
        public static bool RefreshEditorOverlays()
        {
            if (!ZMUIKitSettings.ShowRaycastHitboxes)
            {
                if (s_ActiveOverlays.Count > 0)
                {
                    DestroyAllOverlays();
                    return true;
                }
                return false;
            }

            bool canvasChanged = EnsureOverlaysForAllActiveRootCanvases(includeDontDestroyOnLoadScan: false);
            bool meshChanged = RefreshActiveOverlays(forceRebuild: false);
            return canvasChanged || meshChanged;
        }

        /// <summary>
        /// Immediately destroys all active and orphaned <see cref="ZMRaycastHitboxOverlay"/> instances.
        /// </summary>
        public static void DestroyAllOverlays()
        {
            while (s_ActiveOverlays.Count > 0)
            {
                int last = s_ActiveOverlays.Count - 1;
                ZMRaycastHitboxOverlay ov = s_ActiveOverlays[last];
                s_ActiveOverlays.RemoveAt(last);
                DestroyOverlayInstance(ov);
            }

            // Sweep any orphaned overlay instances left after reload or scene transitions
            ZMRaycastHitboxOverlay[] stray = ZMUnityCompat.FindAllObjects<ZMRaycastHitboxOverlay>();
            for (int i = 0; i < stray.Length; i++)
            {
                DestroyOverlayInstance(stray[i]);
            }
        }

        private static void DestroyOverlayInstance(ZMRaycastHitboxOverlay overlay)
        {
            if (overlay == null) return;
            GameObject go = overlay.gameObject;
            if (go == null) return;

            // Immediately deactivate & detach so synchronous callers/tests see 0 overlays on the exact same frame
            go.SetActive(false);
            if (go.transform.parent != null)
            {
                go.transform.SetParent(null, false);
            }

            if (Application.isPlaying)
            {
                Destroy(go);
            }
            else
            {
                DestroyImmediate(go);
            }
        }

        private static void RegisterRuntimeHooks()
        {
            ZMUITickManager.Register(s_TickDriver);
            if (!s_SceneHookRegistered)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                s_SceneHookRegistered = true;
            }
        }

        private static void UnregisterRuntimeHooks()
        {
            ZMUITickManager.Unregister(s_TickDriver);
            if (s_SceneHookRegistered)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                s_SceneHookRegistered = false;
            }
            s_CanvasRescanAccumulator = 0f;
            s_HashCheckAccumulator = 0f;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!ZMUIKitSettings.ShowRaycastHitboxes) return;
            s_StatusCache.Clear();
            EnsureOverlaysForAllActiveRootCanvases(includeDontDestroyOnLoadScan: true);
            RefreshActiveOverlays(forceRebuild: true);
        }

        private static bool EnsureOverlaysForAllActiveRootCanvases(bool includeDontDestroyOnLoadScan)
        {
            bool changed = false;

            // Prune destroyed or inactive root canvas overlays first
            for (int i = s_ActiveOverlays.Count - 1; i >= 0; i--)
            {
                ZMRaycastHitboxOverlay ov = s_ActiveOverlays[i];
                if (ov == null || ov.m_OwnerRootCanvas == null || !ov.m_OwnerRootCanvas.isActiveAndEnabled)
                {
                    s_ActiveOverlays.RemoveAt(i);
                    DestroyOverlayInstance(ov);
                    changed = true;
                }
            }

            s_RootCanvasScratch.Clear();

            if (includeDontDestroyOnLoadScan)
            {
                Canvas[] canvases = ZMUnityCompat.FindAllObjects<Canvas>();
                for (int i = 0; i < canvases.Length; i++)
                {
                    Canvas c = canvases[i];
                    if (c == null || !c.isActiveAndEnabled) continue;
                    Canvas root = c.isRootCanvas ? c : c.rootCanvas;
                    if (root == null || !root.isActiveAndEnabled) continue;
                    s_RootCanvasScratch.Add(root);
                }
            }
            else
            {
                // 0-GC scene root traversal using pre-allocated Lists (eliminates periodic FindObjectsOfType array GC)
                int sceneCount = SceneManager.sceneCount;
                for (int s = 0; s < sceneCount; s++)
                {
                    Scene scene = SceneManager.GetSceneAt(s);
                    if (!scene.isLoaded) continue;
                    s_RootGoScratch.Clear();
                    scene.GetRootGameObjects(s_RootGoScratch);
                    for (int r = 0; r < s_RootGoScratch.Count; r++)
                    {
                        GameObject rootGo = s_RootGoScratch[r];
                        if (rootGo == null || !rootGo.activeInHierarchy) continue;
                        s_CanvasScratch.Clear();
                        rootGo.GetComponentsInChildren(includeInactive: false, s_CanvasScratch);
                        for (int cIdx = 0; cIdx < s_CanvasScratch.Count; cIdx++)
                        {
                            Canvas c = s_CanvasScratch[cIdx];
                            if (c == null || !c.isActiveAndEnabled) continue;
                            Canvas root = c.isRootCanvas ? c : c.rootCanvas;
                            if (root == null || !root.isActiveAndEnabled) continue;
                            s_RootCanvasScratch.Add(root);
                        }
                    }
                }
                s_RootGoScratch.Clear();
                s_CanvasScratch.Clear();
            }

            foreach (Canvas root in s_RootCanvasScratch)
            {
                if (FindExistingOverlayForCanvas(root) != null) continue;

                ZMRaycastHitboxOverlay created = CreateOverlayOnCanvas(root);
                if (created != null)
                {
                    s_ActiveOverlays.Add(created);
                    changed = true;
                }
            }

            s_RootCanvasScratch.Clear();
            return changed;
        }

        private static ZMRaycastHitboxOverlay FindExistingOverlayForCanvas(Canvas rootCanvas)
        {
            for (int i = 0; i < s_ActiveOverlays.Count; i++)
            {
                ZMRaycastHitboxOverlay ov = s_ActiveOverlays[i];
                if (ov != null && ReferenceEquals(ov.m_OwnerRootCanvas, rootCanvas))
                {
                    return ov;
                }
            }

            // Re-attach to an existing overlay under this Canvas if domain reload occurred
            ZMRaycastHitboxOverlay existing = rootCanvas.GetComponentInChildren<ZMRaycastHitboxOverlay>(includeInactive: false);
            if (existing != null)
            {
                existing.m_OwnerRootCanvas = rootCanvas;
                s_ActiveOverlays.Add(existing);
                return existing;
            }

            return null;
        }

        private static ZMRaycastHitboxOverlay CreateOverlayOnCanvas(Canvas rootCanvas)
        {
            var go = new GameObject(OverlayObjectName, typeof(RectTransform))
            {
                layer = rootCanvas.gameObject.layer,
                hideFlags = OverlayHideFlags
            };

            Transform t = go.transform;
            t.SetParent(rootCanvas.transform, worldPositionStays: false);
            t.SetAsLastSibling();

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localPosition = Vector3.zero;
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one;

            // Isolate debug overlay on its own Sub-Canvas (static/dynamic separation) inheriting sortingLayerID with NO GraphicRaycaster
            Canvas subCanvas = go.AddComponent<Canvas>();
            ZMVertexChannelPacker.SyncSubCanvasWithHost(subCanvas, rootCanvas, DefaultSubCanvasSortingOrder);

            ZMRaycastHitboxOverlay overlay = go.AddComponent<ZMRaycastHitboxOverlay>();
            overlay.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            overlay.raycastTarget = false;
            overlay.maskable = false;
            overlay.m_OwnerRootCanvas = rootCanvas;
            overlay.m_HasLastStateHash = false;
            return overlay;
        }

        private static bool RefreshActiveOverlays(bool forceRebuild)
        {
            bool anyDirty = false;

            for (int i = s_ActiveOverlays.Count - 1; i >= 0; i--)
            {
                ZMRaycastHitboxOverlay ov = s_ActiveOverlays[i];
                if (ov == null || ov.m_OwnerRootCanvas == null || !ov.m_OwnerRootCanvas.isActiveAndEnabled)
                {
                    s_ActiveOverlays.RemoveAt(i);
                    DestroyOverlayInstance(ov);
                    anyDirty = true;
                    continue;
                }

                // Keep overlay topmost within its root Canvas
                Transform parent = ov.m_OwnerRootCanvas.transform;
                if (ov.transform.parent != parent)
                {
                    ov.transform.SetParent(parent, worldPositionStays: false);
                    forceRebuild = true;
                }

                int lastIndex = parent.childCount - 1;
                if (ov.transform.GetSiblingIndex() != lastIndex)
                {
                    ov.transform.SetAsLastSibling();
                }

                int stateHash = ov.ComputeCanvasHitboxStateHash();
                if (forceRebuild || !ov.m_HasLastStateHash || stateHash != ov.m_LastStateHash)
                {
                    ov.m_LastStateHash = stateHash;
                    ov.m_HasLastStateHash = true;
                    ov.SetVerticesDirty();
                    anyDirty = true;
                }
            }

            return anyDirty;
        }

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
            maskable = false;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
            maskable = false;
            if (m_OwnerRootCanvas == null && canvas != null)
            {
                m_OwnerRootCanvas = canvas.isRootCanvas ? canvas : canvas.rootCanvas;
            }
            if (!s_ActiveOverlays.Contains(this))
            {
                s_ActiveOverlays.Add(this);
            }
            m_HasLastStateHash = false;
        }

        protected override void OnDisable()
        {
            s_ActiveOverlays.Remove(this);
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            s_ActiveOverlays.Remove(this);
            base.OnDestroy();
        }

        /// <summary>
        /// Zero-GC fingerprint of all active raycast-enabled graphics under this root Canvas,
        /// capturing transform/rect/padding/cull/status changes for instant real-time updates.
        /// </summary>
        private static void ResolveVisualStyle(
            out Color32 validBorder,
            out Color32 validFill,
            out Color32 visualInnerBorder,
            out Color32 redundantBorder,
            out Color32 redundantFill,
            out float borderWidth)
        {
            ZMUIKitSettings settings = ZMUIKitSettings.GetOrLoadAsset();
            if (settings == null)
            {
                validBorder = ColValidBorder;
                validFill = ColValidFill;
                visualInnerBorder = ColVisualInnerBorder;
                redundantBorder = ColRedundantBorder;
                redundantFill = ColRedundantFill;
                borderWidth = HitboxBorderWidth;
                return;
            }

            Color valid = settings.ValidHitboxColor;
            Color redundant = settings.RedundantRaycastColor;
            Color visual = settings.VisualBoundsColor;
            float fillAlpha = settings.HitboxFillAlpha;

            validBorder = valid;
            validFill = new Color(valid.r, valid.g, valid.b, fillAlpha);
            visualInnerBorder = visual;
            redundantBorder = redundant;
            redundantFill = new Color(redundant.r, redundant.g, redundant.b, fillAlpha * 0.67f);
            borderWidth = settings.HitboxBorderWidth;
        }

        private static int PackColor32(Color32 c)
        {
            return c.r | (c.g << 8) | (c.b << 16) | (c.a << 24);
        }

        private static ZMRaycastStatus ClassifyGraphicCached(Graphic g)
        {
            if (!Application.isPlaying)
            {
                return ZMUIRaycastAnalyzer.ClassifyGraphic(g);
            }

            int id = g.GetInstanceID();
            if (s_StatusCache.TryGetValue(id, out CachedGraphicStatus cached) && s_StatusCacheClock < cached.ExpireTime)
            {
                return cached.Status;
            }

            ZMRaycastStatus status = ZMUIRaycastAnalyzer.ClassifyGraphic(g);
            s_StatusCache[id] = new CachedGraphicStatus
            {
                Status = status,
                ExpireTime = s_StatusCacheClock + StatusCacheTtlSeconds
            };
            return status;
        }

        private int ComputeCanvasHitboxStateHash()
        {
            if (m_OwnerRootCanvas == null) return 0;

            s_GraphicScratch.Clear();
            m_OwnerRootCanvas.GetComponentsInChildren(includeInactive: false, s_GraphicScratch);

            unchecked
            {
                int hash = 17;
                ResolveVisualStyle(
                    out Color32 vb,
                    out Color32 vf,
                    out Color32 vib,
                    out Color32 rb,
                    out Color32 rf,
                    out float bw);
                hash = hash * 31 + PackColor32(vb);
                hash = hash * 31 + PackColor32(vf);
                hash = hash * 31 + PackColor32(vib);
                hash = hash * 31 + PackColor32(rb);
                hash = hash * 31 + PackColor32(rf);
                hash = hash * 31 + bw.GetHashCode();
                Rect selfRect = rectTransform.rect;
                hash = hash * 31 + selfRect.width.GetHashCode();
                hash = hash * 31 + selfRect.height.GetHashCode();

                Matrix4x4 w2l = rectTransform.worldToLocalMatrix;
                hash = hash * 31 + w2l.m00.GetHashCode();
                hash = hash * 31 + w2l.m03.GetHashCode();
                hash = hash * 31 + w2l.m11.GetHashCode();
                hash = hash * 31 + w2l.m13.GetHashCode();

                for (int i = 0; i < s_GraphicScratch.Count; i++)
                {
                    Graphic g = s_GraphicScratch[i];
                    if (g == null || !g.isActiveAndEnabled || !g.raycastTarget) continue;
                    if (ReferenceEquals(g, this) || g is ZMRaycastHitboxOverlay) continue;

                    bool culled = g.canvasRenderer != null && g.canvasRenderer.cull;
                    hash = hash * 31 + g.GetInstanceID();
                    hash = hash * 31 + (culled ? 1 : 0);
                    if (culled) continue;

                    Rect r = g.rectTransform.rect;
                    Vector4 pad = g.raycastPadding;
                    Matrix4x4 l2w = g.rectTransform.localToWorldMatrix;

                    hash = hash * 31 + r.x.GetHashCode();
                    hash = hash * 31 + r.y.GetHashCode();
                    hash = hash * 31 + r.width.GetHashCode();
                    hash = hash * 31 + r.height.GetHashCode();

                    hash = hash * 31 + pad.x.GetHashCode();
                    hash = hash * 31 + pad.y.GetHashCode();
                    hash = hash * 31 + pad.z.GetHashCode();
                    hash = hash * 31 + pad.w.GetHashCode();

                    hash = hash * 31 + l2w.m00.GetHashCode();
                    hash = hash * 31 + l2w.m01.GetHashCode();
                    hash = hash * 31 + l2w.m03.GetHashCode();
                    hash = hash * 31 + l2w.m10.GetHashCode();
                    hash = hash * 31 + l2w.m11.GetHashCode();
                    hash = hash * 31 + l2w.m13.GetHashCode();

                    hash = hash * 31 + (int)ClassifyGraphicCached(g);
                }

                s_GraphicScratch.Clear();
                return hash;
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            if (!ZMUIKitSettings.ShowRaycastHitboxes) return;

            Canvas root = m_OwnerRootCanvas != null
                ? m_OwnerRootCanvas
                : (canvas != null ? (canvas.isRootCanvas ? canvas : canvas.rootCanvas) : null);
            if (root == null) return;

            s_GraphicScratch.Clear();
            root.GetComponentsInChildren(includeInactive: false, s_GraphicScratch);
            if (s_GraphicScratch.Count == 0) return;

            Matrix4x4 overlayWorldToLocal = rectTransform.worldToLocalMatrix;
            ResolveVisualStyle(
                out Color32 validBorder,
                out Color32 validFill,
                out Color32 visualInnerBorder,
                out Color32 redundantBorder,
                out Color32 redundantFill,
                out float borderWidth);

            using (ZMVertexPool.RentScope(out List<UIVertex> verts, Mathf.Min(s_GraphicScratch.Count * 54, 4096)))
            {
                for (int i = 0; i < s_GraphicScratch.Count; i++)
                {
                    if (verts.Count + 60 > MaxSafeVertexCount) break;

                    Graphic g = s_GraphicScratch[i];
                    if (g == null || !g.isActiveAndEnabled || !g.raycastTarget) continue;
                    if (ReferenceEquals(g, this) || g is ZMRaycastHitboxOverlay) continue;
                    if (g.canvasRenderer != null && g.canvasRenderer.cull) continue;

                    ZMRaycastStatus status = ClassifyGraphicCached(g);
                    if (status == ZMRaycastStatus.Disabled) continue;

                    RectTransform targetRt = g.rectTransform;
                    Rect visualRect = targetRt.rect;
                    Vector4 pad = g.raycastPadding;

                    // Unity native Graphic.raycastPadding: (Left, Bottom, Right, Top); negative expands outward
                    float hitXMin = visualRect.xMin + pad.x;
                    float hitYMin = visualRect.yMin + pad.y;
                    float hitXMax = visualRect.xMax - pad.z;
                    float hitYMax = visualRect.yMax - pad.w;

                    if (hitXMax <= hitXMin || hitYMax <= hitYMin) continue;

                    Matrix4x4 toOverlay = overlayWorldToLocal * targetRt.localToWorldMatrix;

                    Vector3 h0 = TransformFlat(in toOverlay, hitXMin, hitYMin);
                    Vector3 h1 = TransformFlat(in toOverlay, hitXMin, hitYMax);
                    Vector3 h2 = TransformFlat(in toOverlay, hitXMax, hitYMax);
                    Vector3 h3 = TransformFlat(in toOverlay, hitXMax, hitYMin);

                    if (status == ZMRaycastStatus.ValidInteractive)
                    {
                        AddFilledQuad(verts, h0, h1, h2, h3, validFill);
                        AddWireframeQuad(verts, h0, h1, h2, h3, borderWidth, validBorder);
                    }
                    else
                    {
                        AddFilledQuad(verts, h0, h1, h2, h3, redundantFill);
                        AddWireframeQuad(verts, h0, h1, h2, h3, borderWidth, redundantBorder);
                    }

                    // Draw crisp thin white inner border for original visual bounds whenever native raycastPadding is non-zero
                    if (pad != Vector4.zero && visualRect.width > 0f && visualRect.height > 0f)
                    {
                        Vector3 v0 = TransformFlat(in toOverlay, visualRect.xMin, visualRect.yMin);
                        Vector3 v1 = TransformFlat(in toOverlay, visualRect.xMin, visualRect.yMax);
                        Vector3 v2 = TransformFlat(in toOverlay, visualRect.xMax, visualRect.yMax);
                        Vector3 v3 = TransformFlat(in toOverlay, visualRect.xMax, visualRect.yMin);

                        AddWireframeQuad(verts, v0, v1, v2, v3, VisualInnerBorderWidth, visualInnerBorder);
                    }
                }

                s_GraphicScratch.Clear();

                if (verts.Count > 0)
                {
                    vh.AddUIVertexTriangleStream(verts);
                }
            }
        }

        private static Vector3 TransformFlat(in Matrix4x4 matrix, float x, float y)
        {
            Vector3 p = matrix.MultiplyPoint3x4(new Vector3(x, y, 0f));
            p.z = 0f;
            return p;
        }

        private static void AddFilledQuad(
            List<UIVertex> verts,
            Vector3 p0,
            Vector3 p1,
            Vector3 p2,
            Vector3 p3,
            Color32 color)
        {
            UIVertex v0 = MakeVertex(p0, color);
            UIVertex v1 = MakeVertex(p1, color);
            UIVertex v2 = MakeVertex(p2, color);
            UIVertex v3 = MakeVertex(p3, color);

            verts.Add(v0);
            verts.Add(v1);
            verts.Add(v2);

            verts.Add(v0);
            verts.Add(v2);
            verts.Add(v3);
        }

        private static void AddWireframeQuad(
            List<UIVertex> verts,
            Vector3 p0,
            Vector3 p1,
            Vector3 p2,
            Vector3 p3,
            float thickness,
            Color32 color)
        {
            float halfT = thickness * 0.5f;
            AddLineSegment(verts, p0, p1, halfT, color);
            AddLineSegment(verts, p1, p2, halfT, color);
            AddLineSegment(verts, p2, p3, halfT, color);
            AddLineSegment(verts, p3, p0, halfT, color);
        }

        private static void AddLineSegment(
            List<UIVertex> verts,
            Vector3 a,
            Vector3 b,
            float halfThickness,
            Color32 color)
        {
            Vector3 delta = b - a;
            float sqrLen = delta.sqrMagnitude;
            if (sqrLen < 1e-6f) return;

            float invLen = 1f / Mathf.Sqrt(sqrLen);
            Vector3 dir = delta * invLen;
            Vector3 normal = new Vector3(-dir.y * halfThickness, dir.x * halfThickness, 0f);
            Vector3 cap = dir * halfThickness;

            Vector3 aExt = a - cap;
            Vector3 bExt = b + cap;

            UIVertex v0 = MakeVertex(aExt - normal, color);
            UIVertex v1 = MakeVertex(aExt + normal, color);
            UIVertex v2 = MakeVertex(bExt + normal, color);
            UIVertex v3 = MakeVertex(bExt - normal, color);

            verts.Add(v0);
            verts.Add(v1);
            verts.Add(v2);

            verts.Add(v0);
            verts.Add(v2);
            verts.Add(v3);
        }

        private static UIVertex MakeVertex(Vector3 position, Color32 color)
        {
            UIVertex v = UIVertex.simpleVert;
            v.position = position;
            v.color = color;
            v.uv0 = Vector4.zero;
            return v;
        }
    }
}
