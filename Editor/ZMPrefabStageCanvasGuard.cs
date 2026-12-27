using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ZM.UIKit.Components;
using ZM.UIKit.Core;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Lightweight editor guard ensuring Prefab Stage temporary preview root Canvases (and prefab root Canvases
    /// containing ZMUIKit SDF widgets such as <see cref="ZMImage"/>, <see cref="ZMRawImage"/>, or <see cref="ZMGuideMask"/>)
    /// automatically enable <c>TexCoord1 | TexCoord2 | TexCoord3</c> so rounded corners &amp; outlines render WYSIWYG
    /// immediately upon double-clicking any window prefab, without dirtying unrelated assets.
    /// </summary>
    [InitializeOnLoad]
    public static class ZMPrefabStageCanvasGuard
    {
        private static readonly List<Canvas> s_CanvasScratch = new List<Canvas>(8);

        static ZMPrefabStageCanvasGuard()
        {
            PrefabStage.prefabStageOpened -= OnPrefabStageOpened;
            PrefabStage.prefabStageOpened += OnPrefabStageOpened;

            EditorApplication.delayCall += () =>
            {
                PrefabStage activeStage = PrefabStageUtility.GetCurrentPrefabStage();
                if (activeStage != null)
                {
                    EnsurePrefabStageChannels(activeStage);
                }
            };
        }

        private static void OnPrefabStageOpened(PrefabStage stage)
        {
            EnsurePrefabStageChannels(stage);
        }

        /// <summary>
        /// Ensures required SDF shader channels on the Prefab Stage's temporary environment Canvas,
        /// and on any prefab-owned Canvas hosting ZMUIKit SDF widgets. Never dirties unrelated assets.
        /// </summary>
        public static bool EnsurePrefabStageChannels(PrefabStage stage)
        {
            if (stage == null || stage.prefabContentsRoot == null) return false;
            return EnsurePrefabRootHierarchyChannels(stage.prefabContentsRoot);
        }

        /// <summary>
        /// Ensures SDF shader channels on ancestor preview Canvases of <paramref name="prefabContentsRoot"/>,
        /// as well as any Canvas inside <paramref name="prefabContentsRoot"/> if it contains ZMUIKit SDF widgets
        /// or is itself a UI window root Canvas.
        /// </summary>
        public static bool EnsurePrefabRootHierarchyChannels(GameObject prefabContentsRoot)
        {
            if (prefabContentsRoot == null) return false;

            bool changed = false;

            // 1. Always ensure the Prefab Stage temporary environment preview Canvas (parent outside prefab root)
            //    has TexCoord1|2|3 ready (never dirties the prefab asset itself).
            Transform parent = prefabContentsRoot.transform.parent;
            while (parent != null)
            {
                Canvas envCanvas = parent.GetComponent<Canvas>();
                if (envCanvas != null && ZMVertexChannelPacker.EnsureCanvasChannels(envCanvas))
                {
                    changed = true;
                }
                parent = parent.parent;
            }

            // 2. Check whether this prefab contains any ZMUIKit SDF widgets (ZMImage / ZMRawImage / ZMGuideMask).
            bool hasSdfWidget =
                prefabContentsRoot.GetComponentInChildren<ZMImage>(includeInactive: true) != null
                || prefabContentsRoot.GetComponentInChildren<ZMRawImage>(includeInactive: true) != null
                || prefabContentsRoot.GetComponentInChildren<ZMGuideMask>(includeInactive: true) != null;

            if (!hasSdfWidget)
            {
                return changed;
            }

            // 3. Ensure prefab root Canvas (e.g. ZMUI Window prefab root) and nested Canvases have TexCoord1|2|3.
            s_CanvasScratch.Clear();
            prefabContentsRoot.GetComponentsInChildren(includeInactive: true, s_CanvasScratch);
            for (int i = 0; i < s_CanvasScratch.Count; i++)
            {
                if (ZMVertexChannelPacker.EnsureCanvasChannels(s_CanvasScratch[i]))
                {
                    changed = true;
                }
            }
            s_CanvasScratch.Clear();

            return changed;
        }
    }
}
