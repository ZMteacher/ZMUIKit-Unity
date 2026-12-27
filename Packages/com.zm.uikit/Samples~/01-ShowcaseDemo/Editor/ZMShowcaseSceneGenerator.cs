#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;

namespace ZM.UIKit.Samples.ShowcaseDemo.Editor
{
    /// <summary>
    /// One-click generator creating a self-contained dual-tab ZMUIKit Showcase Scene in any host Unity project.
    /// </summary>
    public static class ZMShowcaseSceneGenerator
    {
        [MenuItem("Tools/ZMUIKit/Samples/Generate Showcase Demo Scene", false, 200)]
        public static void GenerateShowcaseScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera", typeof(Camera));
            Camera cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.08f, 0.13f, 1f);
            camGo.tag = "MainCamera";

            var esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            _ = esGo;

            var canvasGo = new GameObject("ZMShowcaseCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            ZMVertexChannelPacker.EnsureCanvasChannels(canvas);

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            var controller = canvasGo.AddComponent<ZMShowcaseController>();

            // Header bar
            GameObject header = CreatePanel("Header", canvasGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -64f), Vector2.zero, new Color(0.10f, 0.14f, 0.22f, 1f));
            controller.ToggleHitboxOverlayButton = CreateButton("ToggleHitboxBtn", header.transform, "Show Hitboxes", new Vector2(-340f, 0f), new Vector2(180f, 42f));
            controller.TabCoreButton = CreateButton("TabCoreBtn", header.transform, "Core v1.0", new Vector2(-120f, 0f), new Vector2(200f, 42f));
            controller.TabCommercialButton = CreateButton("TabCommercialBtn", header.transform, "Commercial v2.0", new Vector2(120f, 0f), new Vector2(200f, 42f));

            // Tab 1: Core Panel
            GameObject corePanel = CreatePanel("TabCorePanel", canvasGo.transform, Vector2.zero, Vector2.one, new Vector2(24f, 24f), new Vector2(-24f, -84f), new Color(0.09f, 0.12f, 0.19f, 0.95f));
            controller.TabCorePanel = corePanel;
            controller.GrayscaleTargetRoot = corePanel;

            controller.CounterText = CreateText("CounterText", corePanel.transform, "128K", new Vector2(-280f, 180f), new Vector2(360f, 52f), 36f);
            controller.IncrementButton = CreateButton("IncrementBtn", corePanel.transform, "+2.5K (Hold for Repeat)", new Vector2(-280f, 100f), new Vector2(280f, 48f));
            controller.ToggleGrayscaleButton = CreateButton("GrayscaleBtn", corePanel.transform, "Toggle SDF Grayscale", new Vector2(-280f, 36f), new Vector2(280f, 48f));

            // Small icon button demonstrating Unity native 4-direction asymmetric Graphic.raycastPadding
            ZMButton smallHitBtn = CreateButton("AsymmetricHitboxBtn", corePanel.transform, "+", new Vector2(-390f, -64f), new Vector2(32f, 32f));
            if (smallHitBtn.targetGraphic is ZMImage smallHitImg)
            {
                smallHitImg.ShapeMode = ZMShapeMode.Circle;
                smallHitImg.color = new Color(0.85f, 0.47f, 0.02f, 1f);
                smallHitImg.raycastPadding = new Vector4(-20f, -20f, -36f, -20f);
            }
            controller.ExpandedHitButton = smallHitBtn;
            CreateText("AsymmetricHitboxTip", corePanel.transform,
                "32x32 icon · Native Graphic.raycastPadding (-20,-20,-36,-20)\nEdit L/B/R/T on Graphic directly · Click 'Show Hitboxes'",
                new Vector2(-140f, -64f), new Vector2(400f, 56f), 15f);

            controller.TypewriterText = CreateText("TypewriterText", corePanel.transform, "Click below for 0-Update Rich-Text Typewriter \U0001F525", new Vector2(220f, 160f), new Vector2(520f, 76f), 24f);
            controller.TypewriterText.EnableEmojiPreprocess = true;
            controller.PlayTypewriterButton = CreateButton("TypewriterBtn", corePanel.transform, "Play Typewriter", new Vector2(220f, 80f), new Vector2(220f, 46f));

            // Tab 2: Commercial Panel
            GameObject commPanel = CreatePanel("TabCommercialPanel", canvasGo.transform, Vector2.zero, Vector2.one, new Vector2(24f, 24f), new Vector2(-24f, -84f), new Color(0.09f, 0.12f, 0.19f, 0.95f));
            controller.TabCommercialPanel = commPanel;

            controller.AddRedDotButton = CreateButton("AddRedDotBtn", commPanel.transform, "Add Mail RedDot (+15)", new Vector2(-260f, 180f), new Vector2(260f, 48f));
            controller.ClearRedDotButton = CreateButton("ClearRedDotBtn", commPanel.transform, "Clear Mail RedDot", new Vector2(-260f, 118f), new Vector2(260f, 48f));
            controller.StartGuideButton = CreateButton("GuideBtn", commPanel.transform, "Toggle Spotlight Guide", new Vector2(-260f, 56f), new Vector2(260f, 48f));

            // RedDot badge on AddRedDotButton
            var rdGo = new GameObject("MailRedDot", typeof(RectTransform));
            rdGo.transform.SetParent(controller.AddRedDotButton.transform, false);
            RectTransform rdRt = rdGo.GetComponent<RectTransform>();
            rdRt.anchorMin = new Vector2(1f, 1f);
            rdRt.anchorMax = new Vector2(1f, 1f);
            rdRt.anchoredPosition = new Vector2(-6f, -6f);
            rdRt.sizeDelta = new Vector2(36f, 36f);
            ZMImage rdBg = rdGo.AddComponent<ZMImage>();
            rdBg.ShapeMode = ZMShapeMode.Circle;
            rdBg.color = new Color(0.94f, 0.24f, 0.24f, 1f);
            rdBg.raycastTarget = false;
            ZMText rdCount = CreateText("Count", rdGo.transform, "0", Vector2.zero, new Vector2(34f, 34f), 16f);
            ZMRedDot rd = rdGo.AddComponent<ZMRedDot>();
            rd.ConfigureVisuals(rdGo, rdCount);
            controller.MailRootRedDot = rd;

            // Virtual scroll list
            GameObject scrollGo = CreatePanel("VirtualScroll", commPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(20f, -210f), new Vector2(540f, 210f), new Color(0.06f, 0.08f, 0.14f, 1f));
            ScrollRect sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            GameObject vpGo = CreatePanel("Viewport", scrollGo.transform, Vector2.zero, Vector2.one, new Vector2(8f, 8f), new Vector2(-8f, -8f), Color.clear);
            vpGo.AddComponent<RectMask2D>();
            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(vpGo.transform, false);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            sr.viewport = vpGo.GetComponent<RectTransform>();
            sr.content = contentRt;

            var tplGo = new GameObject("RowTemplate", typeof(RectTransform));
            tplGo.transform.SetParent(contentGo.transform, false);
            tplGo.GetComponent<RectTransform>().sizeDelta = new Vector2(480f, 56f);
            ZMImage tplBg = tplGo.AddComponent<ZMImage>();
            tplBg.ShapeMode = ZMShapeMode.RoundedRect;
            tplBg.SetCornerRadii(8f);
            tplBg.color = new Color(0.14f, 0.19f, 0.28f, 1f);
            tplBg.raycastTarget = false;
            ZMText rowLabel = CreateText("RowLabel", tplGo.transform, "Row", Vector2.zero, new Vector2(450f, 44f), 20f);
            rowLabel.EnableEmojiPreprocess = true;
            tplGo.SetActive(false);

            ZMLoopScrollView zmScroll = scrollGo.AddComponent<ZMLoopScrollView>();
            zmScroll.ItemTemplate = tplGo.GetComponent<RectTransform>();
            controller.VirtualScroll = zmScroll;
            controller.JumpScrollButton = CreateButton("Jump500Btn", commPanel.transform, "Smooth Scroll -> #500", new Vector2(-260f, -12f), new Vector2(260f, 48f));

            // Guide Mask
            var guideGo = new GameObject("ZMGuideMask", typeof(RectTransform));
            guideGo.transform.SetParent(canvasGo.transform, false);
            RectTransform guideRt = guideGo.GetComponent<RectTransform>();
            guideRt.anchorMin = Vector2.zero;
            guideRt.anchorMax = Vector2.one;
            guideRt.offsetMin = Vector2.zero;
            guideRt.offsetMax = Vector2.zero;
            ZMGuideMask mask = guideGo.AddComponent<ZMGuideMask>();
            mask.color = new Color(0f, 0f, 0f, 0.72f);
            controller.GuideMask = mask;

            Selection.activeGameObject = canvasGo;
            Debug.Log("[ZMUIKit] Generated 01-ShowcaseDemo scene. Press Play to interact!");
        }

        private static GameObject CreatePanel(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color bg)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
            if (bg.a > 0.001f)
            {
                ZMImage img = go.AddComponent<ZMImage>();
                img.color = bg;
                img.ShapeMode = ZMShapeMode.RoundedRect;
                img.SetCornerRadii(12f);
                img.raycastTarget = false;
            }
            return go;
        }

        private static ZMButton CreateButton(string name, Transform parent, string label, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            ZMImage bg = go.AddComponent<ZMImage>();
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(10f);
            bg.color = new Color(0.18f, 0.48f, 0.85f, 1f);
            bg.raycastTarget = true;
            bg.raycastPadding = ZMButton.DefaultRaycastPadding;

            ZMButton btn = go.AddComponent<ZMButton>();
            btn.targetGraphic = bg;
            CreateText("Label", go.transform, label, Vector2.zero, size, 20f);
            return btn;
        }

        private static ZMText CreateText(string name, Transform parent, string content, Vector2 pos, Vector2 size, float fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            ZMText txt = go.AddComponent<ZMText>();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.alignment = TextAlignmentOptions.Center;
            txt.color = Color.white;
            txt.raycastTarget = false;
            return txt;
        }
    }
}
#endif
