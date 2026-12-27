using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.Editor;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Editor.Tests
{
    /// <summary>
    /// EditMode regression tests for ZMUI v2.0 synergy enhancements on ZMUIKit:
    /// 1) Pure display components default raycastTarget = false via Reset();
    /// 2) Prefab Stage canvas guard enables TexCoord1|2|3 on preview root &amp; prefab root Canvas;
    /// 3) ZMSafeArea prevents duplicate notch inset when nested under an active parent ZMSafeArea;
    /// 4) UICamera coordinate camera resolution &amp; Sub-Canvas sortingLayerID/sortingOrder elevation.
    /// </summary>
    public sealed class ZMUIKitSynergyV2EditorTests
    {
        [TearDown]
        public void TearDown()
        {
            ZMTooltip.ResetStatics();
            ZMToast.ResetStatics();
            ZMUITickManager.ResetStatics();
        }

        [Test]
        public void DisplayComponents_Reset_SetsRaycastTargetFalse()
        {
            var root = new GameObject("DisplayResetRoot", typeof(RectTransform));
            try
            {
                var textGo = new GameObject("Text", typeof(RectTransform));
                textGo.transform.SetParent(root.transform, false);
                ZMText zmText = textGo.AddComponent<ZMText>();
                InvokeReset(zmText);
                Assert.IsFalse(zmText.raycastTarget, "ZMText.Reset() must default raycastTarget to false.");

                var imgGo = new GameObject("Image", typeof(RectTransform));
                imgGo.transform.SetParent(root.transform, false);
                ZMImage zmImage = imgGo.AddComponent<ZMImage>();
                InvokeReset(zmImage);
                Assert.IsFalse(zmImage.raycastTarget, "ZMImage.Reset() must default raycastTarget to false.");

                var rawGo = new GameObject("RawImage", typeof(RectTransform));
                rawGo.transform.SetParent(root.transform, false);
                ZMRawImage zmRaw = rawGo.AddComponent<ZMRawImage>();
                InvokeReset(zmRaw);
                Assert.IsFalse(zmRaw.raycastTarget, "ZMRawImage.Reset() must default raycastTarget to false.");

                var polyGo = new GameObject("Polygon", typeof(RectTransform));
                polyGo.transform.SetParent(root.transform, false);
                ZMPolygonImage zmPoly = polyGo.AddComponent<ZMPolygonImage>();
                InvokeReset(zmPoly);
                Assert.IsFalse(zmPoly.raycastTarget, "ZMPolygonImage.Reset() must default raycastTarget to false.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PrefabStageCanvasGuard_EnablesSdfChannelsOnPreviewAndPrefabCanvases()
        {
            var envRoot = new GameObject("Canvas (Environment)", typeof(RectTransform), typeof(Canvas));
            try
            {
                Canvas envCanvas = envRoot.GetComponent<Canvas>();
                envCanvas.additionalShaderChannels = AdditionalCanvasShaderChannels.None;

                var prefabRoot = new GameObject("TestWindow", typeof(RectTransform), typeof(Canvas));
                prefabRoot.transform.SetParent(envRoot.transform, false);
                Canvas prefabCanvas = prefabRoot.GetComponent<Canvas>();
                prefabCanvas.additionalShaderChannels = AdditionalCanvasShaderChannels.None;

                var imgGo = new GameObject("Card", typeof(RectTransform), typeof(ZMImage));
                imgGo.transform.SetParent(prefabRoot.transform, false);
                ZMImage img = imgGo.GetComponent<ZMImage>();
                img.ShapeMode = ZMShapeMode.RoundedRect;
                img.SetCornerRadii(12f);

                // Reset channels to simulate freshly opened Prefab Stage
                envCanvas.additionalShaderChannels = AdditionalCanvasShaderChannels.None;
                prefabCanvas.additionalShaderChannels = AdditionalCanvasShaderChannels.None;

                bool changed = ZMPrefabStageCanvasGuard.EnsurePrefabRootHierarchyChannels(prefabRoot);
                Assert.IsTrue(changed);

                const AdditionalCanvasShaderChannels required = ZMVertexChannelPacker.RequiredSdfCanvasChannels;
                Assert.AreEqual(required, envCanvas.additionalShaderChannels & required,
                    "Prefab Stage environment Canvas must have TexCoord1|2|3 enabled.");
                Assert.AreEqual(required, prefabCanvas.additionalShaderChannels & required,
                    "Window prefab root Canvas must have TexCoord1|2|3 enabled.");
            }
            finally
            {
                Object.DestroyImmediate(envRoot);
            }
        }

        [Test]
        public void ZMSafeArea_SkipIfParentAdapted_PreventsDuplicateNotchInset()
        {
            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var outerGo = new GameObject("OuterSafeArea", typeof(RectTransform), typeof(ZMSafeArea));
                outerGo.transform.SetParent(canvasGo.transform, false);

                var innerGo = new GameObject("InnerSafeArea", typeof(RectTransform), typeof(ZMSafeArea));
                innerGo.transform.SetParent(outerGo.transform, false);

                ZMSafeArea outer = outerGo.GetComponent<ZMSafeArea>();
                ZMSafeArea inner = innerGo.GetComponent<ZMSafeArea>();

                Assert.IsTrue(inner.SkipIfParentAdapted, "SkipIfParentAdapted should default to true.");
                Assert.IsFalse(outer.IsParentAlreadyAdapted());
                Assert.IsTrue(inner.IsParentAlreadyAdapted());

                inner.ApplySafeArea(force: true);
                Assert.IsTrue(inner.IsSkippedByParent);
                RectTransform innerRt = innerGo.GetComponent<RectTransform>();
                Assert.AreEqual(Vector2.zero, innerRt.anchorMin);
                Assert.AreEqual(Vector2.one, innerRt.anchorMax);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void UICamera_ResolveCanvasCamera_AndSubCanvasSortingElevation()
        {
            var camGo = new GameObject("UICamera", typeof(Camera));
            var rootGo = new GameObject("HighLayerWindow", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                Camera uiCam = camGo.GetComponent<Camera>();
                Canvas rootCanvas = rootGo.GetComponent<Canvas>();
                rootCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                rootCanvas.worldCamera = uiCam;
                rootCanvas.sortingOrder = 29200;

                var ddGo = new GameObject("QualityDropdown", typeof(RectTransform), typeof(ZMDropdown));
                ddGo.transform.SetParent(rootGo.transform, false);
                ZMDropdown dropdown = ddGo.GetComponent<ZMDropdown>();

                // ResolveCanvasCamera returns UICamera for ScreenSpaceCamera, null for Overlay
                Assert.AreSame(uiCam, ZMVertexChannelPacker.ResolveCanvasCamera(dropdown));

                // Dropdown Sub-Canvas elevates above high-order host window (+50) and inherits sortingLayerID
                dropdown.Show(instant: true);
                Assert.IsNotNull(dropdown.DropdownSubCanvas);
                Assert.AreEqual(rootCanvas.sortingLayerID, dropdown.DropdownSubCanvas.sortingLayerID);
                Assert.AreEqual(29250, dropdown.DropdownSubCanvas.sortingOrder,
                    "Dropdown Sub-Canvas must elevate to Max(Default, hostCanvas.sortingOrder + 50).");
                Assert.AreEqual(
                    ZMVertexChannelPacker.RequiredSdfCanvasChannels,
                    dropdown.DropdownSubCanvas.additionalShaderChannels & ZMVertexChannelPacker.RequiredSdfCanvasChannels);

                // Overlay Canvas resolves camera to null
                rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                Assert.IsNull(ZMVertexChannelPacker.ResolveCanvasCamera(dropdown));
            }
            finally
            {
                Object.DestroyImmediate(rootGo);
                Object.DestroyImmediate(camGo);
            }
        }

        private static void InvokeReset(Component component)
        {
            MethodInfo resetMethod = component.GetType().GetMethod(
                "Reset",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(resetMethod, $"{component.GetType().Name} must define Reset().");
            resetMethod.Invoke(component, null);
        }
    }
}
