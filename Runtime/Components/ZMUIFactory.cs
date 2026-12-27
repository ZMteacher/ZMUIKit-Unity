using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZM.UIKit.Core;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// Deterministic, zero-reflection, one-line C# factory for all 22 ready-to-use ZMUIKit UI controls
    /// plus <see cref="EnsureCanvas"/>. Automatically builds complete child hierarchies, binds every
    /// serialized slot (0 null references), applies commercial dark-theme SDF defaults, enables
    /// <c>TexCoord1 | TexCoord2 | TexCoord3</c> on the owning Canvas, and disables <c>raycastTarget</c>
    /// on all pure display graphics.
    /// </summary>
    public static class ZMUIFactory
    {
        private const int UILayer = 5;

        /// <summary>
        /// Optional project-wide default <see cref="TMP_FontAsset"/> used by all factory methods
        /// when the caller does not pass an explicit font.
        /// </summary>
        public static TMP_FontAsset DefaultFont { get; set; }

        /// <summary>
        /// Optional Editor-registered font resolver hook so Runtime assembly stays 100% free of UnityEditor references.
        /// </summary>
        public static Func<TMP_FontAsset> FallbackFontResolver { get; set; }

        /// <summary>
        /// Resolves the best available <see cref="TMP_FontAsset"/> (preferring explicit override,
        /// <see cref="DefaultFont"/>, <see cref="FallbackFontResolver"/>, or TMP default).
        /// </summary>
        public static TMP_FontAsset ResolveFont(TMP_FontAsset explicitFont = null)
        {
            if (explicitFont != null) return explicitFont;
            if (DefaultFont != null) return DefaultFont;

            TMP_FontAsset resolved = FallbackFontResolver?.Invoke();
            if (resolved != null) return resolved;

            if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
            {
                return TMP_Settings.defaultFontAsset;
            }
            return null;
        }

        /// <summary>
        /// Finds an active owning <see cref="Canvas"/> for <paramref name="preferredParent"/> or creates
        /// a 1920x1080 ScaleWithScreenSize Canvas with SDF <c>TexCoord1|2|3</c> channels and an EventSystem.
        /// </summary>
        public static Canvas EnsureCanvas(Transform preferredParent = null, Vector2? referenceResolution = null)
        {
            if (preferredParent != null)
            {
                Canvas parentCanvas = preferredParent.GetComponentInParent<Canvas>();
                if (parentCanvas != null)
                {
                    ZMVertexChannelPacker.EnsureCanvasChannels(parentCanvas);
                    EnsureEventSystem();
                    return parentCanvas.rootCanvas != null ? parentCanvas.rootCanvas : parentCanvas;
                }
            }

            Canvas existing = UnityEngine.Object.FindObjectOfType<Canvas>();
            if (existing != null && existing.gameObject.activeInHierarchy)
            {
                Canvas root = existing.rootCanvas != null ? existing.rootCanvas : existing;
                ZMVertexChannelPacker.EnsureCanvasChannels(root);
                EnsureEventSystem();
                return root;
            }

            var canvasGo = new GameObject("Canvas");
            canvasGo.layer = UILayer;
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = referenceResolution ?? new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            ZMVertexChannelPacker.EnsureCanvasChannels(canvas);
            EnsureEventSystem();
            return canvas;
        }

        // =========================================================================
        // 1. Base & Form Controls
        // =========================================================================

        public static ZMText CreateText(
            Transform parent,
            string text = "ZMUIKit 文本",
            float fontSize = 26f,
            Color? color = null,
            TMP_FontAsset font = null,
            string name = "ZMText")
        {
            GameObject go = CreateNode(name, parent, new Vector2(240f, 50f));
            ZMText cmp = go.AddComponent<ZMText>();
            ApplyFont(cmp, font);
            cmp.text = text ?? string.Empty;
            cmp.fontSize = fontSize;
            cmp.color = color ?? Color.white;
            cmp.alignment = TextAlignmentOptions.MidlineLeft;
            cmp.raycastTarget = false;
            return cmp;
        }

        public static ZMImage CreateImage(
            Transform parent,
            Vector2? size = null,
            Color? color = null,
            float cornerRadius = 14f,
            ZMShapeMode shapeMode = ZMShapeMode.RoundedRect,
            string name = "ZMImage")
        {
            GameObject go = CreateNode(name, parent, size ?? new Vector2(128f, 128f));
            ZMImage img = go.AddComponent<ZMImage>();
            img.ShapeMode = shapeMode;
            img.SetCornerRadii(cornerRadius);
            img.color = color ?? new Color(0.145f, 0.388f, 0.922f, 1f);
            img.raycastTarget = false;
            EnsureCanvasChannelsFor(go);
            return img;
        }

        public static ZMRawImage CreateRawImage(
            Transform parent,
            Vector2? size = null,
            Texture texture = null,
            float cornerRadius = 14f,
            ZMShapeMode shapeMode = ZMShapeMode.RoundedRect,
            string name = "ZMRawImage")
        {
            GameObject go = CreateNode(name, parent, size ?? new Vector2(128f, 128f));
            ZMRawImage raw = go.AddComponent<ZMRawImage>();
            raw.ShapeMode = shapeMode;
            raw.SetCornerRadii(cornerRadius);
            if (texture != null) raw.texture = texture;
            raw.raycastTarget = false;
            EnsureCanvasChannelsFor(go);
            return raw;
        }

        public static ZMButton CreateButton(
            Transform parent,
            string label = "确认按钮",
            Vector2? size = null,
            Color? bgColor = null,
            float cornerRadius = 12f,
            TMP_FontAsset font = null,
            string name = "ZMButton")
        {
            GameObject go = CreateNode(name, parent, size ?? new Vector2(190f, 54f));
            ZMImage bg = go.AddComponent<ZMImage>();
            bg.raycastTarget = true;
            bg.raycastPadding = ZMUIKitSettings.DefaultButtonRaycastPadding;
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(cornerRadius);
            bg.color = bgColor ?? new Color(0.145f, 0.388f, 0.922f, 1f);

            ZMButton btn = go.AddComponent<ZMButton>();
            btn.targetGraphic = bg;
            btn.EnablePressScale = true;
            btn.PressedScale = ZMUIKitSettings.DefaultButtonPressedScale;

            GameObject labelGo = CreateStretchedChild("Label", go.transform);
            ZMText lbl = labelGo.AddComponent<ZMText>();
            ApplyFont(lbl, font);
            lbl.text = label ?? string.Empty;
            lbl.fontSize = 22f;
            lbl.fontStyle = FontStyles.Bold;
            lbl.alignment = TextAlignmentOptions.Center;
            lbl.color = Color.white;
            lbl.raycastTarget = false;

            EnsureCanvasChannelsFor(go);
            return btn;
        }

        public static ZMEmojiButton CreateEmojiButton(
            Transform parent,
            string emoji = "🚀",
            string label = "立即加入",
            ZMEmojiButtonStyle style = ZMEmojiButtonStyle.Primary,
            float fontSize = 19f,
            TMP_FontAsset font = null,
            string name = "ZMEmojiButton")
        {
            GameObject go = CreateNode(name, parent, new Vector2(156f, 44f));
            ZMEmojiButton btn = go.AddComponent<ZMEmojiButton>();
            btn.PressedScale = ZMUIKitSettings.DefaultButtonPressedScale;
            btn.IconHitPadding = ZMUIKitSettings.DefaultButtonRaycastPadding;
            btn.EnsureVisualChildren(ResolveFont(font));
            btn.ConfigureCapsule(emoji, label, style, fontSize);
            EnsureCanvasChannelsFor(go);
            return btn;
        }

        public static ZMInput CreateInput(
            Transform parent,
            string placeholder = "请输入文本（支持 Emoji 安全限长）...",
            int safeGraphemeLimit = 32,
            Vector2? size = null,
            TMP_FontAsset font = null,
            string name = "ZMInput")
        {
            GameObject go = CreateNode(name, parent, size ?? new Vector2(300f, 48f));
            ZMImage bg = go.AddComponent<ZMImage>();
            bg.raycastTarget = true;
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(10f);
            bg.color = new Color(0.094f, 0.129f, 0.196f, 1f);
            bg.SetOutline(1.5f, new Color(0.247f, 0.341f, 0.490f, 1f));

            ZMInput input = go.AddComponent<ZMInput>();
            input.targetGraphic = bg;

            GameObject viewportGo = CreateStretchedChild("Text Area", go.transform);
            RectTransform viewportRt = viewportGo.GetComponent<RectTransform>();
            viewportRt.offsetMin = new Vector2(14f, 6f);
            viewportRt.offsetMax = new Vector2(-14f, -6f);
            viewportGo.AddComponent<RectMask2D>();

            GameObject placeholderGo = CreateStretchedChild("Placeholder", viewportGo.transform);
            ZMText ph = placeholderGo.AddComponent<ZMText>();
            ApplyFont(ph, font);
            ph.text = placeholder ?? string.Empty;
            ph.fontSize = 19f;
            ph.fontStyle = FontStyles.Italic;
            ph.color = new Color(0.58f, 0.64f, 0.72f, 0.75f);
            ph.alignment = TextAlignmentOptions.MidlineLeft;
            ph.raycastTarget = false;

            GameObject textGo = CreateStretchedChild("Text", viewportGo.transform);
            ZMText text = textGo.AddComponent<ZMText>();
            ApplyFont(text, font);
            text.text = string.Empty;
            text.fontSize = 19f;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.raycastTarget = false;

            input.textViewport = viewportRt;
            input.textComponent = text;
            input.placeholder = ph;
            input.SafeGraphemeLimit = safeGraphemeLimit;

            EnsureCanvasChannelsFor(go);
            return input;
        }

        public static ZMToggle CreateToggle(
            Transform parent,
            string label = "双态开关",
            bool isOn = true,
            Vector2? size = null,
            TMP_FontAsset font = null,
            string name = "ZMToggle")
        {
            GameObject go = CreateNode(name, parent, size ?? new Vector2(180f, 48f));
            ZMImage bg = go.AddComponent<ZMImage>();
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(10f);
            bg.color = new Color(0.200f, 0.255f, 0.333f, 1f);
            bg.SetOutline(1.5f, new Color(0.30f, 0.38f, 0.52f, 1f));
            bg.raycastTarget = true;
            bg.raycastPadding = ZMUIKitSettings.DefaultButtonRaycastPadding;

            GameObject checkGo = CreateChild("ActiveHighlight", go.transform, new Vector2(14f, 14f));
            RectTransform checkRt = checkGo.GetComponent<RectTransform>();
            checkRt.anchorMin = new Vector2(0f, 0.5f);
            checkRt.anchorMax = new Vector2(0f, 0.5f);
            checkRt.pivot = new Vector2(0.5f, 0.5f);
            checkRt.anchoredPosition = new Vector2(22f, 0f);
            ZMImage checkImg = checkGo.AddComponent<ZMImage>();
            checkImg.ShapeMode = ZMShapeMode.Circle;
            checkImg.color = new Color(0.204f, 0.827f, 0.600f, 1f);
            checkImg.SetOutline(2f, Color.white);
            checkImg.raycastTarget = false;

            GameObject offGo = CreateChild("InactiveDot", go.transform, new Vector2(14f, 14f));
            RectTransform offRt = offGo.GetComponent<RectTransform>();
            offRt.anchorMin = new Vector2(0f, 0.5f);
            offRt.anchorMax = new Vector2(0f, 0.5f);
            offRt.pivot = new Vector2(0.5f, 0.5f);
            offRt.anchoredPosition = new Vector2(22f, 0f);
            ZMImage offImg = offGo.AddComponent<ZMImage>();
            offImg.ShapeMode = ZMShapeMode.Circle;
            offImg.color = new Color(0.35f, 0.42f, 0.52f, 0.7f);
            offImg.raycastTarget = false;

            GameObject labelGo = CreateStretchedChild("Label", go.transform);
            RectTransform labelRt = labelGo.GetComponent<RectTransform>();
            labelRt.offsetMin = new Vector2(40f, 0f);
            labelRt.offsetMax = new Vector2(-12f, 0f);
            ZMText lbl = labelGo.AddComponent<ZMText>();
            ApplyFont(lbl, font);
            lbl.text = label ?? string.Empty;
            lbl.fontSize = 20f;
            lbl.color = Color.white;
            lbl.alignment = TextAlignmentOptions.MidlineLeft;
            lbl.raycastTarget = false;

            ZMToggle toggle = go.AddComponent<ZMToggle>();
            toggle.targetGraphic = bg;
            toggle.TargetColorGraphic = bg;
            toggle.UseColorTransition = true;
            toggle.TargetText = lbl;
            toggle.UseTextStyleTransition = true;
            toggle.PressedScale = ZMUIKitSettings.DefaultButtonPressedScale;
            toggle.ActiveObjects = new[] { checkGo };
            toggle.InactiveObjects = new[] { offGo };
            toggle.SetIsOn(isOn, sendCallback: false);

            EnsureCanvasChannelsFor(go);
            return toggle;
        }

        public static ZMDropdown CreateDropdown(
            Transform parent,
            string[] options = null,
            int initialIndex = 0,
            Vector2? size = null,
            TMP_FontAsset font = null,
            string name = "ZMDropdown")
        {
            GameObject go = CreateNode(name, parent, size ?? new Vector2(280f, 46f));
            ZMImage bg = go.AddComponent<ZMImage>();
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(12f);
            bg.color = new Color(0.118f, 0.161f, 0.231f, 1f);
            bg.SetOutline(1.5f, new Color(0.247f, 0.341f, 0.490f, 1f));
            bg.raycastTarget = true;
            bg.raycastPadding = ZMUIKitSettings.DefaultButtonRaycastPadding;

            GameObject captionGo = CreateStretchedChild("CaptionText", go.transform);
            RectTransform captionRt = captionGo.GetComponent<RectTransform>();
            captionRt.offsetMin = new Vector2(16f, 2f);
            captionRt.offsetMax = new Vector2(-40f, -2f);
            ZMText caption = captionGo.AddComponent<ZMText>();
            ApplyFont(caption, font);
            caption.fontSize = 19f;
            caption.fontStyle = FontStyles.Bold;
            caption.color = Color.white;
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            caption.enableWordWrapping = false;
            caption.overflowMode = TextOverflowModes.Ellipsis;
            caption.raycastTarget = false;

            GameObject arrowGo = CreateChild("Arrow", go.transform, new Vector2(28f, 28f));
            RectTransform arrowRt = arrowGo.GetComponent<RectTransform>();
            arrowRt.anchorMin = new Vector2(1f, 0.5f);
            arrowRt.anchorMax = new Vector2(1f, 0.5f);
            arrowRt.pivot = new Vector2(0.5f, 0.5f);
            arrowRt.anchoredPosition = new Vector2(-20f, 0f);
            ZMText arrowText = arrowGo.AddComponent<ZMText>();
            ApplyFont(arrowText, font);
            arrowText.text = "v";
            arrowText.fontSize = 18f;
            arrowText.fontStyle = FontStyles.Bold;
            arrowText.color = new Color(0.58f, 0.72f, 0.96f, 1f);
            arrowText.alignment = TextAlignmentOptions.Center;
            arrowText.raycastTarget = false;

            ZMDropdown dropdown = go.AddComponent<ZMDropdown>();
            dropdown.targetGraphic = bg;
            dropdown.BackgroundImage = bg;
            dropdown.CaptionText = caption;
            dropdown.ArrowRect = arrowRt;
            dropdown.PressedScale = ZMUIKitSettings.DefaultButtonPressedScale;
            dropdown.SetOptions(
                options != null && options.Length > 0
                    ? options
                    : new[] { "🔥 极高画质 (60 FPS)", "⚡ 流畅画质 (120 FPS)", "💚 省电模式 (30 FPS)" },
                initialIndex: initialIndex,
                notify: false);

            EnsureCanvasChannelsFor(go);
            return dropdown;
        }

        public static ZMProgressBar CreateSlider(
            Transform parent,
            float value = 75f,
            float maxValue = 100f,
            float minValue = 0f,
            bool wholeNumbers = true,
            Vector2? size = null,
            TMP_FontAsset font = null,
            string name = "ZMSlider")
        {
            GameObject go = CreateNode(name, parent, size ?? new Vector2(340f, 34f));
            ZMImage bg = go.AddComponent<ZMImage>();
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(11f);
            bg.color = new Color(0.086f, 0.125f, 0.196f, 1f);
            bg.SetOutline(1.5f, new Color(0.247f, 0.341f, 0.490f, 1f));
            bg.raycastTarget = true;

            GameObject trackGo = CreateStretchedChild("Track", go.transform);
            RectTransform trackRt = trackGo.GetComponent<RectTransform>();
            trackRt.offsetMin = new Vector2(4f, 4f);
            trackRt.offsetMax = new Vector2(-4f, -4f);

            GameObject fillGo = CreateStretchedChild("MainFill", trackGo.transform);
            ZMImage fill = fillGo.AddComponent<ZMImage>();
            fill.ShapeMode = ZMShapeMode.RoundedRect;
            fill.SetCornerRadii(9f);
            fill.color = new Color(0.220f, 0.741f, 0.973f, 1f);
            fill.raycastTarget = false;

            float norm = maxValue > minValue ? Mathf.Clamp01((value - minValue) / (maxValue - minValue)) : 0f;
            GameObject handleGo = CreateChild("Handle", trackGo.transform, new Vector2(30f, 30f));
            RectTransform handleRt = handleGo.GetComponent<RectTransform>();
            handleRt.anchorMin = new Vector2(norm, 0.5f);
            handleRt.anchorMax = new Vector2(norm, 0.5f);
            handleRt.pivot = new Vector2(0.5f, 0.5f);
            handleRt.anchoredPosition = Vector2.zero;
            ZMImage handleImg = handleGo.AddComponent<ZMImage>();
            handleImg.ShapeMode = ZMShapeMode.Circle;
            handleImg.color = Color.white;
            handleImg.SetOutline(3f, new Color(0.145f, 0.388f, 0.922f, 1f));
            handleImg.raycastTarget = false;

            GameObject txtGo = CreateStretchedChild("ValueText", go.transform);
            ZMText txt = txtGo.AddComponent<ZMText>();
            ApplyFont(txt, font);
            txt.text = $"{Mathf.RoundToInt(norm * 100f)}%";
            txt.fontSize = 17f;
            txt.fontStyle = FontStyles.Bold;
            txt.color = Color.white;
            txt.alignment = TextAlignmentOptions.Center;
            txt.raycastTarget = false;

            ZMProgressBar slider = go.AddComponent<ZMProgressBar>();
            slider.BackgroundImage = bg;
            slider.FillImage = fill;
            slider.ValueText = txt;
            slider.HandleRect = handleRt;
            slider.BufferMode = ZMProgressBufferMode.None;
            slider.TextFormat = ZMProgressTextFormat.Percent;
            slider.BaseCornerRadius = 9f;
            slider.InteractableDrag = true;
            slider.WholeNumbers = wholeNumbers;
            slider.SetRange(value, maxValue, instant: true, minValue: minValue);

            EnsureCanvasChannelsFor(go);
            return slider;
        }

        public static ZMProgressBar CreateProgressBar(
            Transform parent,
            float value = 650f,
            float maxValue = 1000f,
            Vector2? size = null,
            ZMProgressBufferMode bufferMode = ZMProgressBufferMode.DamageCatchUp,
            TMP_FontAsset font = null,
            string name = "ZMProgressBar")
        {
            GameObject go = CreateNode(name, parent, size ?? new Vector2(360f, 32f));
            ZMImage bg = go.AddComponent<ZMImage>();
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(14f);
            bg.color = new Color(0.08f, 0.11f, 0.18f, 1f);
            bg.SetOutline(1.5f, new Color(0.247f, 0.341f, 0.490f, 1f));
            bg.raycastTarget = false;

            GameObject trackGo = CreateStretchedChild("Track", go.transform);
            RectTransform trackRt = trackGo.GetComponent<RectTransform>();
            trackRt.offsetMin = new Vector2(3f, 3f);
            trackRt.offsetMax = new Vector2(-3f, -3f);

            GameObject bufGo = CreateStretchedChild("BufferFill", trackGo.transform);
            ZMImage buf = bufGo.AddComponent<ZMImage>();
            buf.ShapeMode = ZMShapeMode.RoundedRect;
            buf.SetCornerRadii(11f);
            buf.color = new Color(0.98f, 0.80f, 0.25f, 1f);
            buf.raycastTarget = false;

            GameObject fillGo = CreateStretchedChild("MainFill", trackGo.transform);
            ZMImage fill = fillGo.AddComponent<ZMImage>();
            fill.ShapeMode = ZMShapeMode.RoundedRect;
            fill.SetCornerRadii(11f);
            fill.color = new Color(0.90f, 0.22f, 0.27f, 1f);
            fill.raycastTarget = false;

            GameObject txtGo = CreateStretchedChild("ValueText", go.transform);
            ZMText txt = txtGo.AddComponent<ZMText>();
            ApplyFont(txt, font);
            txt.text = $"{Mathf.RoundToInt(value)}/{Mathf.RoundToInt(maxValue)}";
            txt.fontSize = 18f;
            txt.fontStyle = FontStyles.Bold;
            txt.color = Color.white;
            txt.alignment = TextAlignmentOptions.Center;
            txt.raycastTarget = false;

            ZMProgressBar bar = go.AddComponent<ZMProgressBar>();
            bar.BackgroundImage = bg;
            bar.BufferImage = buf;
            bar.FillImage = fill;
            bar.ValueText = txt;
            bar.BufferMode = bufferMode;
            bar.TextFormat = ZMProgressTextFormat.CurrentOverMax;
            bar.BaseCornerRadius = 11f;
            bar.SetRange(value, maxValue, instant: true);

            EnsureCanvasChannelsFor(go);
            return bar;
        }

        public static ZMEmptyRaycast CreateEmptyRaycast(
            Transform parent,
            Vector2? size = null,
            string name = "ZMEmptyRaycast")
        {
            GameObject go = CreateNode(name, parent, size ?? new Vector2(160f, 160f));
            ZMEmptyRaycast empty = go.AddComponent<ZMEmptyRaycast>();
            empty.raycastTarget = true;
            return empty;
        }

        // =========================================================================
        // 2. Commercial Containers & System Components
        // =========================================================================

        public static ZMTabGroup CreateTabGroup(
            Transform parent,
            string[] tabLabels = null,
            Vector2? size = null,
            TMP_FontAsset font = null,
            string name = "ZMTabGroup")
        {
            Vector2 finalSize = size ?? new Vector2(460f, 52f);
            string[] labels = tabLabels != null && tabLabels.Length > 0
                ? tabLabels
                : new[] { "综合", "属性", "记录" };

            GameObject go = CreateNode(name, parent, finalSize);
            ZMImage barBg = go.AddComponent<ZMImage>();
            barBg.ShapeMode = ZMShapeMode.RoundedRect;
            barBg.SetCornerRadii(12f);
            barBg.color = new Color(0.086f, 0.125f, 0.196f, 1f);
            barBg.SetOutline(1.5f, new Color(0.247f, 0.341f, 0.490f, 1f));
            barBg.raycastTarget = false;

            ZMTabGroup group = go.AddComponent<ZMTabGroup>();
            float spacing = 8f;
            float tabW = Mathf.Max(48f, (finalSize.x - 16f - (labels.Length - 1) * spacing) / labels.Length);
            float tabH = Mathf.Max(28f, finalSize.y - 12f);
            float startX = -((labels.Length - 1) * (tabW + spacing)) * 0.5f;

            for (int i = 0; i < labels.Length; i++)
            {
                GameObject tabGo = CreateChild($"Tab_{i + 1}", go.transform, new Vector2(tabW, tabH));
                RectTransform tabRt = tabGo.GetComponent<RectTransform>();
                tabRt.anchorMin = new Vector2(0.5f, 0.5f);
                tabRt.anchorMax = new Vector2(0.5f, 0.5f);
                tabRt.pivot = new Vector2(0.5f, 0.5f);
                tabRt.anchoredPosition = new Vector2(startX + i * (tabW + spacing), 2f);

                ZMImage tabBg = tabGo.AddComponent<ZMImage>();
                tabBg.ShapeMode = ZMShapeMode.RoundedRect;
                tabBg.SetCornerRadii(8f);
                tabBg.color = new Color(0.145f, 0.200f, 0.290f, 0.6f);
                tabBg.raycastTarget = true;

                GameObject lblGo = CreateStretchedChild("Label", tabGo.transform);
                ZMText lbl = lblGo.AddComponent<ZMText>();
                ApplyFont(lbl, font);
                lbl.text = labels[i];
                lbl.fontSize = 19f;
                lbl.color = Color.white;
                lbl.alignment = TextAlignmentOptions.Center;
                lbl.raycastTarget = false;

                ZMToggle tog = tabGo.AddComponent<ZMToggle>();
                tabBg.raycastPadding = Vector4.zero;
                tog.targetGraphic = tabBg;
                tog.TargetColorGraphic = tabBg;
                tog.UseColorTransition = true;
                tog.OnColor = new Color(0.145f, 0.388f, 0.922f, 0.35f);
                tog.OffColor = new Color(0.145f, 0.200f, 0.290f, 0f);
                tog.TargetText = lbl;
                tog.UseTextStyleTransition = true;
                tog.PressedScale = ZMUIKitSettings.DefaultButtonPressedScale;
                tog.Group = group;
            }

            GameObject indGo = CreateChild("SlidingIndicator", go.transform, new Vector2(tabW, 4f));
            RectTransform indRt = indGo.GetComponent<RectTransform>();
            indRt.anchorMin = new Vector2(0.5f, 0f);
            indRt.anchorMax = new Vector2(0.5f, 0f);
            indRt.pivot = new Vector2(0.5f, 0f);
            indRt.anchoredPosition = new Vector2(startX, 2f);

            ZMImage indImg = indGo.AddComponent<ZMImage>();
            indImg.ShapeMode = ZMShapeMode.RoundedRect;
            indImg.SetCornerRadii(2f);
            indImg.color = new Color(0.220f, 0.741f, 0.973f, 1f);
            indImg.raycastTarget = false;

            group.Indicator = indRt;
            group.MatchIndicatorWidth = true;
            group.CollectToggles();
            group.SelectIndex(0, instant: true);

            EnsureCanvasChannelsFor(go);
            return group;
        }

        public static ZMLoopScrollView CreateLoopScrollView(
            Transform parent,
            Vector2? size = null,
            ZMScrollDirection direction = ZMScrollDirection.Vertical,
            float defaultItemSize = 64f,
            float spacing = 10f,
            TMP_FontAsset font = null,
            string name = "ZMLoopScrollView")
        {
            Vector2 finalSize = size ?? new Vector2(420f, 320f);
            GameObject go = CreateNode(name, parent, finalSize);
            ZMImage bg = go.AddComponent<ZMImage>();
            bg.color = new Color(0.08f, 0.11f, 0.18f, 0.92f);
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(12f);
            bg.SetOutline(1.5f, new Color(0.247f, 0.341f, 0.490f, 1f));
            bg.raycastTarget = true;

            ScrollRect sr = go.AddComponent<ScrollRect>();
            sr.horizontal = direction == ZMScrollDirection.Horizontal;
            sr.vertical = direction == ZMScrollDirection.Vertical;
            sr.movementType = ScrollRect.MovementType.Elastic;

            GameObject viewportGo = CreateStretchedChild("Viewport", go.transform);
            RectTransform vpRt = viewportGo.GetComponent<RectTransform>();
            vpRt.offsetMin = new Vector2(8f, 8f);
            vpRt.offsetMax = new Vector2(-8f, -8f);
            viewportGo.AddComponent<RectMask2D>();

            GameObject contentGo = CreateChild("Content", viewportGo.transform, new Vector2(0f, 300f));
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            if (direction == ZMScrollDirection.Vertical)
            {
                contentRt.anchorMin = new Vector2(0f, 1f);
                contentRt.anchorMax = new Vector2(1f, 1f);
                contentRt.pivot = new Vector2(0.5f, 1f);
                contentRt.sizeDelta = new Vector2(0f, 300f);
            }
            else
            {
                contentRt.anchorMin = new Vector2(0f, 0f);
                contentRt.anchorMax = new Vector2(0f, 1f);
                contentRt.pivot = new Vector2(0f, 0.5f);
                contentRt.sizeDelta = new Vector2(300f, 0f);
            }
            contentRt.anchoredPosition = Vector2.zero;

            GameObject itemGo = CreateChild("ItemTemplate", contentGo.transform, new Vector2(Mathf.Max(120f, finalSize.x - 40f), defaultItemSize));
            RectTransform itemRt = itemGo.GetComponent<RectTransform>();
            ZMImage itemBg = itemGo.AddComponent<ZMImage>();
            itemBg.color = new Color(0.14f, 0.19f, 0.28f, 1f);
            itemBg.ShapeMode = ZMShapeMode.RoundedRect;
            itemBg.SetCornerRadii(8f);
            itemBg.raycastTarget = false;

            GameObject labelGo = CreateStretchedChild("Label", itemGo.transform);
            RectTransform labelRt = labelGo.GetComponent<RectTransform>();
            labelRt.offsetMin = new Vector2(14f, 0f);
            labelRt.offsetMax = new Vector2(-14f, 0f);
            ZMText label = labelGo.AddComponent<ZMText>();
            ApplyFont(label, font);
            label.text = "无限循环列表项模板";
            label.fontSize = 20f;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
            itemGo.SetActive(false);

            sr.viewport = vpRt;
            sr.content = contentRt;

            ZMLoopScrollView loopScroll = go.AddComponent<ZMLoopScrollView>();
            loopScroll.Direction = direction;
            loopScroll.DefaultItemSize = defaultItemSize;
            loopScroll.Spacing = spacing;
            loopScroll.ItemTemplate = itemRt;

            EnsureCanvasChannelsFor(go);
            return loopScroll;
        }

        public static ZMMarquee CreateMarquee(
            Transform parent,
            string text = "ZMUIKit 智能休眠跑马灯：未超框 0-Tick 自动休眠，超框平滑滚动广播！",
            Vector2? size = null,
            TMP_FontAsset font = null,
            string name = "ZMMarquee")
        {
            GameObject go = CreateNode(name, parent, size ?? new Vector2(440f, 40f));
            ZMImage bg = go.AddComponent<ZMImage>();
            bg.ShapeMode = ZMShapeMode.RoundedRect;
            bg.SetCornerRadii(10f);
            bg.color = new Color(0.086f, 0.125f, 0.196f, 0.94f);
            bg.SetOutline(1f, new Color(0.247f, 0.341f, 0.490f, 1f));
            bg.raycastTarget = false;

            GameObject viewportGo = CreateStretchedChild("Viewport", go.transform);
            RectTransform vpRt = viewportGo.GetComponent<RectTransform>();
            vpRt.offsetMin = new Vector2(14f, 2f);
            vpRt.offsetMax = new Vector2(-14f, -2f);
            viewportGo.AddComponent<RectMask2D>();

            GameObject txtGo = CreateStretchedChild("Text", viewportGo.transform);
            ZMText txt = txtGo.AddComponent<ZMText>();
            ApplyFont(txt, font);
            txt.text = text ?? string.Empty;
            txt.fontSize = 19f;
            txt.color = Color.white;
            txt.alignment = TextAlignmentOptions.MidlineLeft;
            txt.enableWordWrapping = false;
            txt.raycastTarget = false;

            ZMMarquee marquee = go.AddComponent<ZMMarquee>();
            marquee.Viewport = vpRt;
            marquee.Text = txt;

            EnsureCanvasChannelsFor(go);
            return marquee;
        }

        public static ZMPolygonImage CreatePolygonImage(
            Transform parent,
            float[] values = null,
            int sides = 6,
            Vector2? size = null,
            string name = "ZMPolygonImage")
        {
            GameObject go = CreateNode(name, parent, size ?? new Vector2(240f, 240f));
            ZMPolygonImage poly = go.AddComponent<ZMPolygonImage>();
            poly.Sides = Mathf.Clamp(sides, 3, 12);
            poly.DrawWebGrid = true;
            poly.WebRings = 3;
            poly.DrawAxisSpokes = true;
            poly.DrawOutline = true;
            poly.CenterColor = new Color(0.220f, 0.741f, 0.973f, 0.62f);
            poly.OuterColor = new Color(0.145f, 0.388f, 0.922f, 0.24f);
            poly.OutlineColor = new Color(0.490f, 0.827f, 0.988f, 1f);
            poly.SetValues(values ?? new[] { 0.92f, 0.78f, 0.85f, 0.72f, 0.88f, 0.66f }, animated: false);
            poly.raycastTarget = false;
            return poly;
        }

        public static ZMEmojiPicker CreateEmojiPicker(
            Transform parent,
            Vector2? size = null,
            string name = "ZMEmojiPicker")
        {
            GameObject go = CreateNode(name, parent, size ?? new Vector2(460f, 320f));
            ZMImage panelBg = go.AddComponent<ZMImage>();
            panelBg.raycastTarget = true;
            panelBg.ShapeMode = ZMShapeMode.RoundedRect;
            panelBg.SetCornerRadii(12f);
            panelBg.color = new Color(0.12f, 0.13f, 0.16f, 0.95f);

            ScrollRect scroll = go.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;

            GameObject viewportGo = CreateStretchedChild("Viewport", go.transform);
            RectTransform viewportRt = viewportGo.GetComponent<RectTransform>();
            viewportRt.offsetMin = new Vector2(12f, 12f);
            viewportRt.offsetMax = new Vector2(-12f, -12f);
            viewportGo.AddComponent<RectMask2D>();

            GameObject contentGo = CreateChild("Content", viewportGo.transform, new Vector2(0f, 300f));
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;

            GridLayoutGroup grid = contentGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(48f, 48f);
            grid.spacing = new Vector2(8f, 8f);
            grid.padding = new RectOffset(6, 6, 6, 6);
            grid.constraint = GridLayoutGroup.Constraint.Flexible;

            ContentSizeFitter fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewportRt;
            scroll.content = contentRt;

            ZMEmojiPicker picker = go.AddComponent<ZMEmojiPicker>();
            picker.ConfigureContainers(contentRt);

            EnsureCanvasChannelsFor(go);
            return picker;
        }

        public static ZMGuideMask CreateGuideMask(
            Transform parent,
            Color? maskColor = null,
            string name = "ZMGuideMask")
        {
            GameObject go = CreateNode(name, parent, Vector2.zero);
            StretchFullScreen(go.GetComponent<RectTransform>());
            ZMGuideMask mask = go.AddComponent<ZMGuideMask>();
            mask.color = maskColor ?? new Color(0f, 0f, 0f, 0.72f);
            mask.SetHoleImmediate(Vector2.zero, new Vector2(240f, 92f), 14f, ZMGuideShape.RoundedRect);
            return mask;
        }

        public static ZMRedDot CreateRedDot(
            Transform parent,
            string redDotPath = null,
            Vector2? size = null,
            TMP_FontAsset font = null,
            string name = "ZMRedDot")
        {
            GameObject go = CreateNode(name, parent, size ?? new Vector2(32f, 32f));
            GameObject visualGo = CreateStretchedChild("BadgeVisual", go.transform);
            ZMImage dotBg = visualGo.AddComponent<ZMImage>();
            dotBg.color = new Color(0.94f, 0.24f, 0.24f, 1f);
            dotBg.ShapeMode = ZMShapeMode.Circle;
            dotBg.SetOutline(2f, Color.white);
            dotBg.raycastTarget = false;

            GameObject countGo = CreateStretchedChild("Count", visualGo.transform);
            ZMText countText = countGo.AddComponent<ZMText>();
            ApplyFont(countText, font);
            countText.text = "1";
            countText.fontSize = 16f;
            countText.fontStyle = FontStyles.Bold;
            countText.color = Color.white;
            countText.alignment = TextAlignmentOptions.Center;
            countText.raycastTarget = false;

            ZMRedDot redDot = go.AddComponent<ZMRedDot>();
            redDot.ConfigureVisuals(visualGo, countText);
            if (!string.IsNullOrEmpty(redDotPath))
            {
                redDot.RedDotPath = redDotPath;
            }

            EnsureCanvasChannelsFor(go);
            return redDot;
        }

        public static ZMSafeArea CreateSafeArea(Transform parent, string name = "ZMSafeArea")
        {
            GameObject go = CreateNode(name, parent, Vector2.zero);
            StretchFullScreen(go.GetComponent<RectTransform>());
            return go.AddComponent<ZMSafeArea>();
        }

        public static ZMTooltip CreateTooltip(Transform parent, TMP_FontAsset font = null, string name = "ZMTooltip")
        {
            GameObject go = CreateNode(name, parent, Vector2.zero);
            StretchFullScreen(go.GetComponent<RectTransform>());
            TMP_FontAsset resolved = ResolveFont(font);
            if (resolved != null) ZMTooltip.DefaultFont = resolved;
            ZMTooltip tooltip = go.AddComponent<ZMTooltip>();
            EnsureCanvasChannelsFor(go);
            return tooltip;
        }

        public static ZMToast CreateToast(Transform parent, TMP_FontAsset font = null, string name = "ZMToast")
        {
            GameObject go = CreateNode(name, parent, Vector2.zero);
            StretchFullScreen(go.GetComponent<RectTransform>());
            TMP_FontAsset resolved = ResolveFont(font);
            if (resolved != null) ZMToast.DefaultFont = resolved;
            ZMToast toast = go.AddComponent<ZMToast>();
            EnsureCanvasChannelsFor(go);
            return toast;
        }

        public static ZMNavigationGroup CreateNavigationGroup(
            Transform parent,
            Vector2? size = null,
            string name = "ZMNavigationGroup")
        {
            GameObject go = CreateNode(name, parent, size ?? new Vector2(400f, 300f));
            return go.AddComponent<ZMNavigationGroup>();
        }

        // =========================================================================
        // Internal Helpers
        // =========================================================================

        private static GameObject CreateNode(string name, Transform parent, Vector2 size)
        {
            Transform targetParent = parent != null ? parent : EnsureCanvas().transform;
            var go = new GameObject(string.IsNullOrEmpty(name) ? "UIElement" : name, typeof(RectTransform));
            go.layer = UILayer;
            go.transform.SetParent(targetParent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;
            rt.anchoredPosition3D = Vector3.zero;
            rt.sizeDelta = size;
            return go;
        }

        private static GameObject CreateChild(string name, Transform parent, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = UILayer;
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;
            rt.anchoredPosition3D = Vector3.zero;
            rt.sizeDelta = size;
            return go;
        }

        private static GameObject CreateStretchedChild(string name, Transform parent)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.layer = UILayer;
            child.transform.SetParent(parent, false);
            RectTransform rt = child.GetComponent<RectTransform>();
            rt.localScale = Vector3.one;
            rt.anchoredPosition3D = Vector3.zero;
            StretchFullScreen(rt);
            return child;
        }

        private static void StretchFullScreen(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void ApplyFont(ZMText text, TMP_FontAsset explicitFont)
        {
            if (text == null) return;
            TMP_FontAsset font = ResolveFont(explicitFont);
            if (font != null)
            {
                text.font = font;
            }
        }

        private static void EnsureCanvasChannelsFor(GameObject go)
        {
            Canvas canvas = go.GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                ZMVertexChannelPacker.EnsureCanvasChannels(canvas);
            }
        }

        private static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindObjectOfType<EventSystem>() == null)
            {
                var esGo = new GameObject("EventSystem");
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<StandaloneInputModule>();
            }
        }
    }
}
