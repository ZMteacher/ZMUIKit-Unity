#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;

namespace ZM.UIKit.Samples.ArabicRtlDemo.Editor
{
    public static class ZMArabicRtlDemoSceneGenerator
    {
        [MenuItem("Tools/ZMUIKit/Samples/Generate Arabic RTL Demo Scene", false, 210)]
        public static void GenerateScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera", typeof(Camera));
            camGo.GetComponent<Camera>().backgroundColor = new Color(0.06f, 0.09f, 0.14f, 1f);
            camGo.tag = "MainCamera";

            var esGo = new GameObject("EventSystem");
            ZMEventSystemInputAdapter.EnsureEventSystemInputModule(esGo);

            var canvasGo = new GameObject("ArabicRtlCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            ZMVertexChannelPacker.EnsureCanvasChannels(canvas);

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);

            var controller = canvasGo.AddComponent<ZMArabicRtlDemoController>();

            controller.TitleText = CreateText("TitleText", canvasGo.transform, new Vector2(0f, 160f), new Vector2(880f, 64f), 34f);
            controller.TitleText.ArabicRtlMode = ZMArabicRtlMode.ForceOn;
            controller.MixedBidiText = CreateText("MixedBidiText", canvasGo.transform, new Vector2(0f, 60f), new Vector2(880f, 96f), 30f);
            controller.MixedBidiText.ArabicRtlMode = ZMArabicRtlMode.ForceOn;
            controller.MixedBidiText.EnableEmojiPreprocess = true;
            controller.StatusText = CreateText("StatusText", canvasGo.transform, new Vector2(0f, -40f), new Vector2(880f, 44f), 20f);

            controller.EnglishButton = CreateButton("BtnEN", canvasGo.transform, "English (en-US)", new Vector2(-240f, -140f));
            controller.ChineseButton = CreateButton("BtnZH", canvasGo.transform, "中文 (zh-CN)", new Vector2(0f, -140f));
            controller.ArabicButton = CreateButton("BtnAR", canvasGo.transform, "العربية (ar-SA)", new Vector2(240f, -140f));
            ZMText arBtnLabel = controller.ArabicButton.GetComponentInChildren<ZMText>();
            if (arBtnLabel != null) arBtnLabel.ArabicRtlMode = ZMArabicRtlMode.ForceOn;

            Selection.activeGameObject = canvasGo;
            Debug.Log("[ZMUIKit] Generated 03-ArabicRTL-Demo scene. Assign an Arabic-capable TMP_FontAsset and press Play!");
        }

        private static ZMText CreateText(string name, Transform parent, Vector2 pos, Vector2 size, float fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            ZMText t = go.AddComponent<ZMText>();
            TMP_FontAsset font = ZMUIFactory.ResolveFont();
            if (font != null) t.font = font;
            t.fontSize = fontSize;
            t.color = Color.white;
            t.raycastTarget = false;
            return t;
        }

        private static ZMButton CreateButton(string name, Transform parent, string label, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(210f, 50f);
            ZMImage bg = go.AddComponent<ZMImage>();
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(10f);
            bg.color = new Color(0.16f, 0.45f, 0.78f, 1f);
            bg.raycastTarget = true;
            bg.raycastPadding = ZMButton.DefaultRaycastPadding;

            ZMButton btn = go.AddComponent<ZMButton>();
            btn.targetGraphic = bg;

            ZMText txt = CreateText("Label", go.transform, Vector2.zero, new Vector2(200f, 46f), 20f);
            txt.text = label;
            txt.alignment = TextAlignmentOptions.Center;
            return btn;
        }
    }
}
#endif
