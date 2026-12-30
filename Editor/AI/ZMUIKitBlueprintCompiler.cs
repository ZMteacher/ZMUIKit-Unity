using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using ZM.UIKit.Components;
using ZM.UIKit.Core;
using ZM.UIKit.Diagnostics;
using ZM.UIKit.SPI;
using ZM.UIKit.Synergy;

namespace ZM.UIKit.Editor.AI
{
    [Serializable]
    public sealed class ZMUIBlueprintCompileResult
    {
        public bool success;
        public string blueprintPath = string.Empty;
        public string prefabPath = string.Empty;
        public string rootName = string.Empty;
        public int nodeCount;
        public int boundNodeCount;
        public int estimatedBatches;
        public string[] warnings = Array.Empty<string>();
        public string[] errors = Array.Empty<string>();

        public string ToJson(bool pretty = true) => JsonUtility.ToJson(this, pretty);
    }

    /// <summary>
    /// Deterministic JSON Blueprint -> Unity Prefab compiler powered exclusively by <see cref="ZMUIFactory"/>.
    /// Eliminates raw YAML prefab authoring by AI agents and guarantees valid SDF Canvas channels,
    /// compliant fonts, zero null references, standard <c>[ZM*]</c> binding prefixes, and clean RectTransforms.
    /// </summary>
    public static class ZMUIKitBlueprintCompiler
    {
        private const int UILayer = 5;

        public static ZMUIBlueprintCompileResult CompileFromFile(
            string blueprintJsonPath,
            string outPrefabAssetPath,
            TMP_FontAsset overrideFont = null)
        {
            var result = new ZMUIBlueprintCompileResult
            {
                blueprintPath = blueprintJsonPath ?? string.Empty,
                prefabPath = NormalizeAssetPath(outPrefabAssetPath)
            };

            if (string.IsNullOrWhiteSpace(blueprintJsonPath) || !File.Exists(blueprintJsonPath))
            {
                result.success = false;
                result.errors = new[] { $"Blueprint JSON file not found: '{blueprintJsonPath}'." };
                return result;
            }

            string json = File.ReadAllText(blueprintJsonPath, Encoding.UTF8);
            ZMUIBlueprintCompileResult compiled = CompileFromJson(json, outPrefabAssetPath, overrideFont);
            compiled.blueprintPath = Path.GetFullPath(blueprintJsonPath).Replace('\\', '/');
            return compiled;
        }

        public static ZMUIBlueprintCompileResult CompileFromJson(
            string json,
            string outPrefabAssetPath,
            TMP_FontAsset overrideFont = null)
        {
            var result = new ZMUIBlueprintCompileResult
            {
                prefabPath = NormalizeAssetPath(outPrefabAssetPath)
            };
            var warnings = new List<string>();
            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(json))
            {
                errors.Add("Blueprint JSON content is empty.");
                return FinalizeResult(result, warnings, errors);
            }

            if (string.IsNullOrWhiteSpace(result.prefabPath) ||
                !result.prefabPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"outPrefabAssetPath must end with '.prefab', got '{outPrefabAssetPath}'.");
                return FinalizeResult(result, warnings, errors);
            }

            Dictionary<string, object> doc;
            try
            {
                object parsed = MiniJson.Deserialize(json);
                doc = parsed as Dictionary<string, object>;
                if (doc == null)
                {
                    errors.Add("Blueprint JSON root must be a JSON object.");
                    return FinalizeResult(result, warnings, errors);
                }
            }
            catch (Exception ex)
            {
                errors.Add($"Failed to parse Blueprint JSON: {ex.Message}");
                return FinalizeResult(result, warnings, errors);
            }

            Dictionary<string, object> rootSpec = GetDict(doc, "root") ?? doc;
            string rootName = GetString(doc, "name") ?? GetString(rootSpec, "name") ?? Path.GetFileNameWithoutExtension(result.prefabPath);
            if (string.IsNullOrWhiteSpace(rootName)) rootName = "ZMUIBlueprintRoot";

            Vector2 refRes = GetVector2(doc, "referenceResolution", new Vector2(1920f, 1080f));
            bool includeCanvas = GetBool(doc, "includeCanvas", false);
            bool attachScopes = GetBool(doc, "attachWindowScopes", false);
            TMP_FontAsset resolvedFont = ZMUIFactory.ResolveFont(overrideFont);

            // Build inside a hidden temporary Canvas so SDF channels & layout work reliably
            GameObject stageCanvasGo = null;
            try
            {
                stageCanvasGo = new GameObject("__ZMUIKit_BlueprintStage__", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                stageCanvasGo.hideFlags = HideFlags.HideAndDontSave;
                stageCanvasGo.layer = UILayer;

                Canvas stageCanvas = stageCanvasGo.GetComponent<Canvas>();
                stageCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                ZMVertexChannelPacker.EnsureCanvasChannels(stageCanvas);

                RectTransform stageRt = stageCanvasGo.GetComponent<RectTransform>();
                stageRt.sizeDelta = refRes;

                CanvasScaler scaler = stageCanvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = refRes;

                int nodeCount = 0;
                int boundCount = 0;

                GameObject rootGo = BuildNodeRecursive(
                    rootSpec,
                    stageCanvasGo.transform,
                    isRoot: true,
                    rootNameOverride: rootName,
                    defaultRootSize: refRes,
                    font: resolvedFont,
                    warnings: warnings,
                    errors: errors,
                    ref nodeCount,
                    ref boundCount);

                if (rootGo == null || errors.Count > 0)
                {
                    return FinalizeResult(result, warnings, errors);
                }

                if (includeCanvas)
                {
                    Canvas rootCanvas = rootGo.GetComponent<Canvas>() ?? rootGo.AddComponent<Canvas>();
                    rootCanvas.overrideSorting = false;
                    ZMVertexChannelPacker.EnsureCanvasChannels(rootCanvas);
                    if (rootGo.GetComponent<GraphicRaycaster>() == null)
                    {
                        rootGo.AddComponent<GraphicRaycaster>();
                    }
                }

                if (attachScopes)
                {
                    if (rootGo.GetComponent<ZMWindowVisibilityScope>() == null)
                    {
                        rootGo.AddComponent<ZMWindowVisibilityScope>();
                    }
                    if (rootGo.GetComponent<ZMWindowAssetScope>() == null)
                    {
                        rootGo.AddComponent<ZMWindowAssetScope>();
                    }
                }

                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(stageRt);

                ZMCanvasAnalysisReport batchReport = ZMCanvasBatchAnalyzer.AnalyzeCanvas(stageCanvas);
                result.estimatedBatches = batchReport.EstimatedBatchCount;
                result.rootName = rootGo.name;
                result.nodeCount = nodeCount;
                result.boundNodeCount = boundCount;

                // Ensure destination directory exists on disk
                string fullPrefabPath = Path.GetFullPath(result.prefabPath);
                string dir = Path.GetDirectoryName(fullPrefabPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                    AssetDatabase.Refresh();
                }

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(rootGo, result.prefabPath, out bool saveOk);
                if (!saveOk || saved == null)
                {
                    errors.Add($"PrefabUtility.SaveAsPrefabAsset failed for '{result.prefabPath}'.");
                    return FinalizeResult(result, warnings, errors);
                }

                AssetDatabase.SaveAssets();
                result.success = true;
                return FinalizeResult(result, warnings, errors);
            }
            catch (Exception ex)
            {
                errors.Add($"Blueprint compilation exception: {ex.Message}");
                return FinalizeResult(result, warnings, errors);
            }
            finally
            {
                if (stageCanvasGo != null)
                {
                    UnityEngine.Object.DestroyImmediate(stageCanvasGo);
                }
            }
        }

        private static GameObject BuildNodeRecursive(
            Dictionary<string, object> spec,
            Transform parent,
            bool isRoot,
            string rootNameOverride,
            Vector2 defaultRootSize,
            TMP_FontAsset font,
            List<string> warnings,
            List<string> errors,
            ref int nodeCount,
            ref int boundCount)
        {
            string type = GetString(spec, "type") ?? (isRoot ? "Panel" : "Container");
            string rawName = GetString(spec, "name") ?? (isRoot ? rootNameOverride : type);
            if (isRoot && !string.IsNullOrWhiteSpace(rootNameOverride) && string.IsNullOrWhiteSpace(GetString(spec, "name")))
            {
                rawName = rootNameOverride;
            }

            GameObject go = CreateComponentByType(type, rawName, parent, spec, font, warnings);
            if (go == null)
            {
                errors.Add($"Unsupported blueprint node type '{type}' on node '{rawName}'.");
                return null;
            }

            nodeCount++;

            // Apply RectTransform positioning & sizing
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt != null)
            {
                Dictionary<string, object> rectSpec = GetDict(spec, "rect");
                if (rectSpec != null)
                {
                    ApplyRectSpec(rt, rectSpec);
                }
                else if (isRoot)
                {
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    if (defaultRootSize.x > 0f && defaultRootSize.y > 0f)
                    {
                        rt.sizeDelta = Vector2.zero;
                    }
                }

                // Always guarantee strict Linter compliance: scale = (1,1,1), posZ = 0
                rt.localScale = Vector3.one;
                Vector3 p3 = rt.anchoredPosition3D;
                p3.z = 0f;
                rt.anchoredPosition3D = p3;
            }

            // Apply optional LayoutElement sizing hints
            ApplyLayoutElement(go, spec);

            // Apply optional ZMUI 2.0 [ZM*] binding prefix
            string explicitPrefix = GetString(spec, "bindPrefix");
            bool autoPrefix = GetBool(spec, "zmuiBindPrefix", false);
            if (!string.IsNullOrWhiteSpace(explicitPrefix))
            {
                if (!go.name.StartsWith(explicitPrefix, StringComparison.Ordinal))
                {
                    go.name = explicitPrefix + go.name;
                }
                boundCount++;
            }
            else if (autoPrefix)
            {
                if (ZMUIBindHelperWindow.ApplyBindPrefixToNode(go, recordUndo: false))
                {
                    boundCount++;
                }
                else if (ZMUIBindHelperWindow.TryResolveRule(go, out _, out _))
                {
                    boundCount++;
                }
            }

            // Recurse into children
            List<object> children = GetList(spec, "children");
            if (children != null)
            {
                for (int i = 0; i < children.Count; i++)
                {
                    if (children[i] is Dictionary<string, object> childSpec)
                    {
                        BuildNodeRecursive(
                            childSpec,
                            go.transform,
                            isRoot: false,
                            rootNameOverride: null,
                            defaultRootSize: Vector2.zero,
                            font: font,
                            warnings: warnings,
                            errors: errors,
                            ref nodeCount,
                            ref boundCount);
                    }
                }
            }

            if (spec.ContainsKey("active"))
            {
                go.SetActive(GetBool(spec, "active", true));
            }

            return go;
        }

        private static GameObject CreateComponentByType(
            string type,
            string name,
            Transform parent,
            Dictionary<string, object> spec,
            TMP_FontAsset font,
            List<string> warnings)
        {
            string key = (type ?? string.Empty).Trim();

            if (EqualsCI(key, "Container"))
            {
                var go = new GameObject(name, typeof(RectTransform));
                go.layer = UILayer;
                go.transform.SetParent(parent, false);
                return go;
            }

            if (EqualsCI(key, "VStack") || EqualsCI(key, "HStack"))
            {
                var go = new GameObject(name, typeof(RectTransform));
                go.layer = UILayer;
                go.transform.SetParent(parent, false);
                if (spec.ContainsKey("color") || spec.ContainsKey("cornerRadius") || spec.ContainsKey("outlineWidth"))
                {
                    ZMImage bg = go.AddComponent<ZMImage>();
                    bg.ShapeMode = ZMShapeMode.RoundedRect;
                    bg.SetCornerRadii(GetFloat(spec, "cornerRadius", 12f));
                    bg.color = GetColor(spec, "color", new Color(0.086f, 0.125f, 0.196f, 0.96f));
                    bg.raycastTarget = GetBool(spec, "raycastTarget", false);
                    ApplySdfProps(bg, spec);
                }

                HorizontalOrVerticalLayoutGroup layout = EqualsCI(key, "VStack")
                    ? (HorizontalOrVerticalLayoutGroup)go.AddComponent<VerticalLayoutGroup>()
                    : go.AddComponent<HorizontalLayoutGroup>();
                layout.spacing = GetFloat(spec, "spacing", 12f);
                layout.padding = GetRectOffset(spec, "padding", new RectOffset(16, 16, 16, 16));
                layout.childAlignment = GetTextAnchor(spec, "childAlignment", TextAnchor.UpperLeft);
                layout.childControlWidth = GetBool(spec, "childControlWidth", true);
                layout.childControlHeight = GetBool(spec, "childControlHeight", false);
                layout.childForceExpandWidth = GetBool(spec, "childForceExpandWidth", true);
                layout.childForceExpandHeight = GetBool(spec, "childForceExpandHeight", false);
                return go;
            }

            if (EqualsCI(key, "Panel") || EqualsCI(key, "ZMImage"))
            {
                Color defaultCol = EqualsCI(key, "Panel")
                    ? new Color(0.067f, 0.094f, 0.153f, 0.96f)
                    : new Color(0.145f, 0.388f, 0.922f, 1f);
                float defaultRad = EqualsCI(key, "Panel") ? 16f : 14f;
                ZMImage img = ZMUIFactory.CreateImage(
                    parent,
                    color: GetColor(spec, "color", defaultCol),
                    cornerRadius: GetFloat(spec, "cornerRadius", defaultRad),
                    shapeMode: GetShapeMode(spec, "shapeMode", ZMShapeMode.RoundedRect),
                    name: name);
                ApplySdfProps(img, spec);
                if (spec.ContainsKey("raycastTarget")) img.raycastTarget = GetBool(spec, "raycastTarget", false);
                ApplyRaycastPadding(img, spec);
                return img.gameObject;
            }

            if (EqualsCI(key, "ZMRawImage"))
            {
                ZMRawImage raw = ZMUIFactory.CreateRawImage(
                    parent,
                    cornerRadius: GetFloat(spec, "cornerRadius", 14f),
                    shapeMode: GetShapeMode(spec, "shapeMode", ZMShapeMode.RoundedRect),
                    name: name);
                if (spec.ContainsKey("color")) raw.color = GetColor(spec, "color", Color.white);
                if (spec.ContainsKey("cornerRadii")) raw.CornerRadii = GetVector4(spec, "cornerRadii", raw.CornerRadii);
                if (spec.ContainsKey("outlineWidth")) raw.OutlineWidth = GetFloat(spec, "outlineWidth", 0f);
                if (spec.ContainsKey("outlineColor")) raw.OutlineColor = GetColor(spec, "outlineColor", Color.white);
                if (spec.ContainsKey("grayscale")) raw.GrayscaleWeight = GetFloat(spec, "grayscale", 0f);
                if (spec.ContainsKey("raycastTarget")) raw.raycastTarget = GetBool(spec, "raycastTarget", false);
                ApplyRaycastPadding(raw, spec);
                return raw.gameObject;
            }

            if (EqualsCI(key, "ZMText"))
            {
                ZMText txt = ZMUIFactory.CreateText(
                    parent,
                    text: GetString(spec, "text") ?? GetString(spec, "label") ?? "ZMUIKit 文本",
                    fontSize: GetFloat(spec, "fontSize", 24f),
                    color: GetColor(spec, "color", GetColor(spec, "textColor", Color.white)),
                    font: font,
                    name: name);
                ApplyTextProps(txt, spec);
                return txt.gameObject;
            }

            if (EqualsCI(key, "ZMButton"))
            {
                ZMButton btn = ZMUIFactory.CreateButton(
                    parent,
                    label: GetString(spec, "label") ?? GetString(spec, "text") ?? "确认",
                    bgColor: GetColor(spec, "color", new Color(0.145f, 0.388f, 0.922f, 1f)),
                    cornerRadius: GetFloat(spec, "cornerRadius", 12f),
                    font: font,
                    name: name);
                if (btn.targetGraphic is ZMImage bg)
                {
                    ApplySdfProps(bg, spec);
                    ApplyRaycastPadding(bg, spec);
                }
                ZMText lbl = btn.GetComponentInChildren<ZMText>(includeInactive: true);
                if (lbl != null)
                {
                    if (spec.ContainsKey("fontSize")) lbl.fontSize = GetFloat(spec, "fontSize", lbl.fontSize);
                    if (spec.ContainsKey("textColor")) lbl.color = GetColor(spec, "textColor", lbl.color);
                }
                if (spec.ContainsKey("pressedScale")) btn.PressedScale = GetFloat(spec, "pressedScale", ZMUIKitSettings.DefaultButtonPressedScale);
                if (spec.ContainsKey("enablePressScale")) btn.EnablePressScale = GetBool(spec, "enablePressScale", true);
                if (spec.ContainsKey("soundKey"))
                {
                    btn.SoundMode = ZMButtonSoundMode.Override;
                    btn.SoundKey = GetString(spec, "soundKey");
                }
                if (spec.ContainsKey("cooldownOverride") || spec.ContainsKey("passDragToParentScroll"))
                {
                    var so = new SerializedObject(btn);
                    if (spec.ContainsKey("cooldownOverride"))
                    {
                        SerializedProperty p = so.FindProperty("m_CooldownOverride");
                        if (p != null) p.floatValue = GetFloat(spec, "cooldownOverride", -1f);
                    }
                    if (spec.ContainsKey("passDragToParentScroll"))
                    {
                        SerializedProperty p = so.FindProperty("m_PassDragToParentScroll");
                        if (p != null) p.boolValue = GetBool(spec, "passDragToParentScroll", true);
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                return btn.gameObject;
            }

            if (EqualsCI(key, "ZMEmojiButton"))
            {
                ZMEmojiButtonStyle style = ParseEnum(GetString(spec, "style"), ZMEmojiButtonStyle.Primary);
                ZMEmojiButton btn = ZMUIFactory.CreateEmojiButton(
                    parent,
                    emoji: GetString(spec, "emoji") ?? "🚀",
                    label: GetString(spec, "label") ?? GetString(spec, "text") ?? "立即加入",
                    style: style,
                    fontSize: GetFloat(spec, "fontSize", 19f),
                    font: font,
                    name: name);
                if (spec.ContainsKey("mode"))
                {
                    btn.Mode = ZMEmojiButton.ParseMode(GetString(spec, "mode"));
                }
                if (spec.ContainsKey("reactionCount") || spec.ContainsKey("isReacted"))
                {
                    btn.SetReaction(GetInt(spec, "reactionCount", 0), GetBool(spec, "isReacted", false), notify: false);
                }
                if (spec.ContainsKey("pressedScale")) btn.PressedScale = GetFloat(spec, "pressedScale", ZMUIKitSettings.DefaultButtonPressedScale);
                ApplyRaycastPadding(btn.BackgroundImage, spec);
                return btn.gameObject;
            }

            if (EqualsCI(key, "ZMInput"))
            {
                ZMInput input = ZMUIFactory.CreateInput(
                    parent,
                    placeholder: GetString(spec, "placeholder") ?? "请输入文本...",
                    safeGraphemeLimit: GetInt(spec, "safeGraphemeLimit", 32),
                    font: font,
                    name: name);
                if (spec.ContainsKey("text")) input.text = GetString(spec, "text");
                return input.gameObject;
            }

            if (EqualsCI(key, "ZMToggle"))
            {
                ZMToggle toggle = ZMUIFactory.CreateToggle(
                    parent,
                    label: GetString(spec, "label") ?? GetString(spec, "text") ?? "开关",
                    isOn: GetBool(spec, "isOn", true),
                    font: font,
                    name: name);
                if (spec.ContainsKey("onColor")) toggle.OnColor = GetColor(spec, "onColor", toggle.OnColor);
                if (spec.ContainsKey("offColor")) toggle.OffColor = GetColor(spec, "offColor", toggle.OffColor);
                if (spec.ContainsKey("pressedScale")) toggle.PressedScale = GetFloat(spec, "pressedScale", ZMUIKitSettings.DefaultButtonPressedScale);
                ApplyRaycastPadding(toggle.targetGraphic, spec);
                toggle.SetIsOn(GetBool(spec, "isOn", true), sendCallback: false);
                return toggle.gameObject;
            }

            if (EqualsCI(key, "ZMTabGroup"))
            {
                string[] tabs = GetStringArray(spec, "tabs");
                ZMTabGroup group = ZMUIFactory.CreateTabGroup(parent, tabLabels: tabs, font: font, name: name);
                if (spec.ContainsKey("selectedIndex"))
                {
                    group.SelectIndex(GetInt(spec, "selectedIndex", 0), instant: true);
                }
                return group.gameObject;
            }

            if (EqualsCI(key, "ZMProgressBar"))
            {
                float maxVal = GetFloat(spec, "maxValue", 1000f);
                float val = GetFloat(spec, "value", 650f);
                ZMProgressBufferMode bufMode = ParseEnum(GetString(spec, "bufferMode"), ZMProgressBufferMode.DamageCatchUp);
                ZMProgressBar bar = ZMUIFactory.CreateProgressBar(parent, val, maxVal, bufferMode: bufMode, font: font, name: name);
                if (spec.ContainsKey("textFormat")) bar.TextFormat = ParseEnum(GetString(spec, "textFormat"), bar.TextFormat);
                if (spec.ContainsKey("fillColor") && bar.FillImage != null) bar.FillImage.color = GetColor(spec, "fillColor", bar.FillImage.color);
                if (spec.ContainsKey("bufferColor") && bar.BufferImage != null) bar.BufferImage.color = GetColor(spec, "bufferColor", bar.BufferImage.color);
                bar.SetRange(val, maxVal, instant: true, minValue: GetFloat(spec, "minValue", 0f));
                return bar.gameObject;
            }

            if (EqualsCI(key, "ZMSlider"))
            {
                float minVal = GetFloat(spec, "minValue", 0f);
                float maxVal = GetFloat(spec, "maxValue", 100f);
                float val = GetFloat(spec, "value", 75f);
                ZMProgressBar slider = ZMUIFactory.CreateSlider(
                    parent,
                    value: val,
                    maxValue: maxVal,
                    minValue: minVal,
                    wholeNumbers: GetBool(spec, "wholeNumbers", true),
                    font: font,
                    name: name);
                if (spec.ContainsKey("fillColor") && slider.FillImage != null) slider.FillImage.color = GetColor(spec, "fillColor", slider.FillImage.color);
                return slider.gameObject;
            }

            if (EqualsCI(key, "ZMDropdown"))
            {
                string[] options = GetStringArray(spec, "options");
                ZMDropdown dd = ZMUIFactory.CreateDropdown(
                    parent,
                    options: options,
                    initialIndex: GetInt(spec, "selectedIndex", 0),
                    font: font,
                    name: name);
                if (spec.ContainsKey("pressedScale")) dd.PressedScale = GetFloat(spec, "pressedScale", ZMUIKitSettings.DefaultButtonPressedScale);
                ApplyRaycastPadding(dd.BackgroundImage, spec);
                return dd.gameObject;
            }

            if (EqualsCI(key, "ZMEmptyRaycast"))
            {
                ZMEmptyRaycast empty = ZMUIFactory.CreateEmptyRaycast(parent, name: name);
                ApplyRaycastPadding(empty, spec);
                return empty.gameObject;
            }

            if (EqualsCI(key, "ZMLoopScrollView"))
            {
                ZMScrollDirection dir = ParseEnum(GetString(spec, "direction"), ZMScrollDirection.Vertical);
                ZMLoopScrollView scroll = ZMUIFactory.CreateLoopScrollView(
                    parent,
                    direction: dir,
                    defaultItemSize: GetFloat(spec, "defaultItemSize", 64f),
                    spacing: GetFloat(spec, "spacing", 10f),
                    font: font,
                    name: name);
                if (spec.ContainsKey("constraintCount")) scroll.ConstraintCount = GetInt(spec, "constraintCount", 1);
                if (spec.ContainsKey("crossAxisSpacing")) scroll.CrossAxisSpacing = GetFloat(spec, "crossAxisSpacing", 10f);
                if (spec.ContainsKey("fixedCrossAxisItemSize")) scroll.FixedCrossAxisItemSize = GetFloat(spec, "fixedCrossAxisItemSize", 0f);
                if (spec.ContainsKey("bufferCount")) scroll.BufferCount = GetInt(spec, "bufferCount", 2);
                return scroll.gameObject;
            }

            if (EqualsCI(key, "ZMMarquee"))
            {
                ZMMarquee mq = ZMUIFactory.CreateMarquee(
                    parent,
                    text: GetString(spec, "text") ?? "ZMUIKit 智能休眠跑马灯广播",
                    font: font,
                    name: name);
                if (spec.ContainsKey("scrollSpeed")) mq.ScrollSpeed = GetFloat(spec, "scrollSpeed", 72f);
                if (spec.ContainsKey("loopSpacing")) mq.LoopSpacing = GetFloat(spec, "loopSpacing", 64f);
                return mq.gameObject;
            }

            if (EqualsCI(key, "ZMPolygonImage"))
            {
                float[] values = GetFloatArray(spec, "values");
                int sides = GetInt(spec, "sides", values != null && values.Length >= 3 ? values.Length : 6);
                ZMPolygonImage poly = ZMUIFactory.CreatePolygonImage(parent, values: values, sides: sides, name: name);
                if (spec.ContainsKey("drawWebGrid")) poly.DrawWebGrid = GetBool(spec, "drawWebGrid", true);
                if (spec.ContainsKey("webRings")) poly.WebRings = GetInt(spec, "webRings", 3);
                if (spec.ContainsKey("drawOutline")) poly.DrawOutline = GetBool(spec, "drawOutline", true);
                if (spec.ContainsKey("centerColor")) poly.CenterColor = GetColor(spec, "centerColor", poly.CenterColor);
                if (spec.ContainsKey("outerColor")) poly.OuterColor = GetColor(spec, "outerColor", poly.OuterColor);
                if (spec.ContainsKey("outlineColor")) poly.OutlineColor = GetColor(spec, "outlineColor", poly.OutlineColor);
                return poly.gameObject;
            }

            if (EqualsCI(key, "ZMEmojiPicker"))
            {
                return ZMUIFactory.CreateEmojiPicker(parent, name: name).gameObject;
            }

            if (EqualsCI(key, "ZMGuideMask"))
            {
                return ZMUIFactory.CreateGuideMask(parent, maskColor: GetColor(spec, "color", new Color(0f, 0f, 0f, 0.72f)), name: name).gameObject;
            }

            if (EqualsCI(key, "ZMRedDot"))
            {
                ZMRedDot dot = ZMUIFactory.CreateRedDot(parent, redDotPath: GetString(spec, "redDotPath"), font: font, name: name);
                if (spec.ContainsKey("displayMode")) dot.DisplayMode = ParseEnum(GetString(spec, "displayMode"), dot.DisplayMode);
                if (spec.ContainsKey("maxDisplayCount"))
                {
                    var so = new SerializedObject(dot);
                    SerializedProperty p = so.FindProperty("m_MaxDisplayCount");
                    if (p != null) p.intValue = GetInt(spec, "maxDisplayCount", 99);
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                return dot.gameObject;
            }

            if (EqualsCI(key, "ZMSafeArea"))
            {
                return ZMUIFactory.CreateSafeArea(parent, name: name).gameObject;
            }

            if (EqualsCI(key, "ZMTooltip"))
            {
                return ZMUIFactory.CreateTooltip(parent, font: font, name: name).gameObject;
            }

            if (EqualsCI(key, "ZMToast"))
            {
                return ZMUIFactory.CreateToast(parent, font: font, name: name).gameObject;
            }

            if (EqualsCI(key, "ZMNavigationGroup"))
            {
                return ZMUIFactory.CreateNavigationGroup(parent, name: name).gameObject;
            }

            warnings.Add($"Unknown node type '{type}'.");
            return null;
        }

        private static void ApplySdfProps(ZMImage img, Dictionary<string, object> spec)
        {
            if (img == null || spec == null) return;
            if (spec.ContainsKey("shapeMode")) img.ShapeMode = GetShapeMode(spec, "shapeMode", img.ShapeMode);
            if (spec.ContainsKey("cornerRadii"))
            {
                img.CornerRadii = GetVector4(spec, "cornerRadii", img.CornerRadii);
            }
            else if (spec.ContainsKey("cornerRadius"))
            {
                img.SetCornerRadii(GetFloat(spec, "cornerRadius", 12f));
            }

            if (spec.ContainsKey("outlineWidth") || spec.ContainsKey("outlineColor"))
            {
                float w = GetFloat(spec, "outlineWidth", img.OutlineWidth > 0f ? img.OutlineWidth : 1.5f);
                Color c = GetColor(spec, "outlineColor", new Color(0.247f, 0.341f, 0.490f, 1f));
                img.SetOutline(w, c);
            }

            if (spec.ContainsKey("grayscale"))
            {
                img.GrayscaleWeight = GetFloat(spec, "grayscale", 0f);
            }

            if (spec.ContainsKey("mirrorMode"))
            {
                img.MirrorMode = ParseEnum(GetString(spec, "mirrorMode"), ZMMirrorMode.None);
            }

            if (spec.ContainsKey("enableRtlMirror"))
            {
                img.EnableRtlMirror = GetBool(spec, "enableRtlMirror", false);
            }
        }

        private static void ApplyTextProps(ZMText txt, Dictionary<string, object> spec)
        {
            if (txt == null || spec == null) return;
            if (spec.ContainsKey("fontStyle"))
            {
                string style = GetString(spec, "fontStyle") ?? string.Empty;
                FontStyles fs = FontStyles.Normal;
                if (style.IndexOf("Bold", StringComparison.OrdinalIgnoreCase) >= 0) fs |= FontStyles.Bold;
                if (style.IndexOf("Italic", StringComparison.OrdinalIgnoreCase) >= 0) fs |= FontStyles.Italic;
                if (style.IndexOf("Underline", StringComparison.OrdinalIgnoreCase) >= 0) fs |= FontStyles.Underline;
                txt.fontStyle = fs;
            }

            if (spec.ContainsKey("alignment"))
            {
                txt.alignment = ParseTextAlignment(GetString(spec, "alignment"), txt.alignment);
            }

            if (spec.ContainsKey("enableWordWrapping"))
            {
                ZMUnityCompat.SetWordWrapping(txt, GetBool(spec, "enableWordWrapping", true));
            }

            if (spec.ContainsKey("enableEmojiPreprocess"))
            {
                txt.EnableEmojiPreprocess = GetBool(spec, "enableEmojiPreprocess", false);
            }

            if (spec.ContainsKey("enableRtlPreprocess"))
            {
                txt.EnableRtlPreprocess = GetBool(spec, "enableRtlPreprocess", false);
            }

            if (spec.ContainsKey("arabicRtlMode"))
            {
                txt.ArabicRtlMode = ParseEnum(GetString(spec, "arabicRtlMode"), ZMArabicRtlMode.Auto);
            }
            else if (spec.ContainsKey("enableArabicRtl"))
            {
                txt.EnableArabicRtl = GetBool(spec, "enableArabicRtl", false);
            }

            if (spec.ContainsKey("outlineMode") || spec.ContainsKey("textOutlineWidth"))
            {
                string modeStr = GetString(spec, "outlineMode");
                bool enabled = !EqualsCI(modeStr, "None");
                ZMTextOutlineMode mode = ParseEnum(modeStr, ZMTextOutlineMode.Outer);
                float width = GetFloat(spec, "textOutlineWidth", 0.2f);
                Color col = GetColor(spec, "textOutlineColor", new Color(0.05f, 0.08f, 0.14f, 0.95f));
                txt.SetOutline(enabled, col, width, mode);
            }

            if (spec.ContainsKey("raycastTarget"))
            {
                txt.raycastTarget = GetBool(spec, "raycastTarget", false);
            }
        }

        private static void ApplyRaycastPadding(Graphic g, Dictionary<string, object> spec)
        {
            if (g == null || spec == null) return;
            if (spec.ContainsKey("raycastPadding"))
            {
                g.raycastPadding = GetVector4(spec, "raycastPadding", g.raycastPadding);
                return;
            }

            if (spec.ContainsKey("hitPadding"))
            {
                object raw = spec["hitPadding"];
                if (raw is List<object>)
                {
                    g.raycastPadding = GetVector4(spec, "hitPadding", g.raycastPadding);
                }
                else if (raw != null)
                {
                    float v = GetFloat(spec, "hitPadding", 0f);
                    float signed = v > 0f ? -v : v;
                    g.raycastPadding = Mathf.Approximately(signed, 0f)
                        ? Vector4.zero
                        : new Vector4(signed, signed, signed, signed);
                }
            }
        }

        private static void ApplyRectSpec(RectTransform rt, Dictionary<string, object> rect)
        {
            string preset = GetString(rect, "preset");
            if (!string.IsNullOrWhiteSpace(preset))
            {
                ApplyAnchorPreset(rt, preset);
            }

            if (rect.ContainsKey("anchorMin")) rt.anchorMin = GetVector2(rect, "anchorMin", rt.anchorMin);
            if (rect.ContainsKey("anchorMax")) rt.anchorMax = GetVector2(rect, "anchorMax", rt.anchorMax);
            if (rect.ContainsKey("pivot")) rt.pivot = GetVector2(rect, "pivot", rt.pivot);
            if (rect.ContainsKey("sizeDelta")) rt.sizeDelta = GetVector2(rect, "sizeDelta", rt.sizeDelta);
            if (rect.ContainsKey("anchoredPosition")) rt.anchoredPosition = GetVector2(rect, "anchoredPosition", rt.anchoredPosition);
            if (rect.ContainsKey("offsetMin")) rt.offsetMin = GetVector2(rect, "offsetMin", rt.offsetMin);
            if (rect.ContainsKey("offsetMax")) rt.offsetMax = GetVector2(rect, "offsetMax", rt.offsetMax);
        }

        private static void ApplyAnchorPreset(RectTransform rt, string preset)
        {
            if (EqualsCI(preset, "StretchAll"))
            {
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            }
            else if (EqualsCI(preset, "TopStretch"))
            {
                rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
            }
            else if (EqualsCI(preset, "BottomStretch"))
            {
                rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
            }
            else if (EqualsCI(preset, "LeftStretch"))
            {
                rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 0.5f);
            }
            else if (EqualsCI(preset, "RightStretch"))
            {
                rt.anchorMin = new Vector2(1f, 0f); rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 0.5f);
            }
            else if (EqualsCI(preset, "Center"))
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
            }
            else if (EqualsCI(preset, "TopLeft"))
            {
                rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
            }
            else if (EqualsCI(preset, "TopRight"))
            {
                rt.anchorMin = new Vector2(1f, 1f); rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
            }
            else if (EqualsCI(preset, "BottomLeft"))
            {
                rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
            }
            else if (EqualsCI(preset, "BottomRight"))
            {
                rt.anchorMin = new Vector2(1f, 0f); rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
            }
        }

        private static void ApplyLayoutElement(GameObject go, Dictionary<string, object> spec)
        {
            if (!spec.ContainsKey("preferredWidth") && !spec.ContainsKey("preferredHeight") &&
                !spec.ContainsKey("flexibleWidth") && !spec.ContainsKey("flexibleHeight") &&
                !spec.ContainsKey("minWidth") && !spec.ContainsKey("minHeight"))
            {
                return;
            }

            LayoutElement le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            if (spec.ContainsKey("minWidth")) le.minWidth = GetFloat(spec, "minWidth", -1f);
            if (spec.ContainsKey("minHeight")) le.minHeight = GetFloat(spec, "minHeight", -1f);
            if (spec.ContainsKey("preferredWidth")) le.preferredWidth = GetFloat(spec, "preferredWidth", -1f);
            if (spec.ContainsKey("preferredHeight")) le.preferredHeight = GetFloat(spec, "preferredHeight", -1f);
            if (spec.ContainsKey("flexibleWidth")) le.flexibleWidth = GetFloat(spec, "flexibleWidth", -1f);
            if (spec.ContainsKey("flexibleHeight")) le.flexibleHeight = GetFloat(spec, "flexibleHeight", -1f);
        }

        private static ZMUIBlueprintCompileResult FinalizeResult(
            ZMUIBlueprintCompileResult res,
            List<string> warnings,
            List<string> errors)
        {
            res.warnings = warnings.ToArray();
            res.errors = errors.ToArray();
            if (errors.Count > 0) res.success = false;
            return res;
        }

        internal static string NormalizeAssetPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            return path.Trim().Replace('\\', '/');
        }

        // =========================================================================
        // Value Conversion Helpers
        // =========================================================================

        private static bool EqualsCI(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static Dictionary<string, object> GetDict(Dictionary<string, object> d, string key) =>
            d != null && d.TryGetValue(key, out object v) ? v as Dictionary<string, object> : null;

        private static List<object> GetList(Dictionary<string, object> d, string key) =>
            d != null && d.TryGetValue(key, out object v) ? v as List<object> : null;

        private static string GetString(Dictionary<string, object> d, string key) =>
            d != null && d.TryGetValue(key, out object v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : null;

        private static bool GetBool(Dictionary<string, object> d, string key, bool fallback)
        {
            if (d == null || !d.TryGetValue(key, out object v) || v == null) return fallback;
            if (v is bool b) return b;
            return bool.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), out bool parsed) ? parsed : fallback;
        }

        private static int GetInt(Dictionary<string, object> d, string key, int fallback)
        {
            if (d == null || !d.TryGetValue(key, out object v) || v == null) return fallback;
            if (v is long l) return (int)l;
            if (v is double dbl) return (int)Math.Round(dbl);
            return int.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), out int parsed) ? parsed : fallback;
        }

        private static float GetFloat(Dictionary<string, object> d, string key, float fallback)
        {
            if (d == null || !d.TryGetValue(key, out object v) || v == null) return fallback;
            if (v is double dbl) return (float)dbl;
            if (v is long l) return l;
            return float.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                ? parsed : fallback;
        }

        private static Vector2 GetVector2(Dictionary<string, object> d, string key, Vector2 fallback)
        {
            List<object> list = GetList(d, key);
            if (list == null || list.Count < 2) return fallback;
            return new Vector2(ToFloat(list[0], fallback.x), ToFloat(list[1], fallback.y));
        }

        private static Vector4 GetVector4(Dictionary<string, object> d, string key, Vector4 fallback)
        {
            List<object> list = GetList(d, key);
            if (list == null || list.Count < 4) return fallback;
            return new Vector4(
                ToFloat(list[0], fallback.x),
                ToFloat(list[1], fallback.y),
                ToFloat(list[2], fallback.z),
                ToFloat(list[3], fallback.w));
        }

        private static RectOffset GetRectOffset(Dictionary<string, object> d, string key, RectOffset fallback)
        {
            List<object> list = GetList(d, key);
            if (list == null || list.Count < 4) return fallback;
            return new RectOffset(
                Mathf.RoundToInt(ToFloat(list[0], 0f)),
                Mathf.RoundToInt(ToFloat(list[1], 0f)),
                Mathf.RoundToInt(ToFloat(list[2], 0f)),
                Mathf.RoundToInt(ToFloat(list[3], 0f)));
        }

        private static string[] GetStringArray(Dictionary<string, object> d, string key)
        {
            List<object> list = GetList(d, key);
            if (list == null) return null;
            var arr = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                arr[i] = list[i] != null ? Convert.ToString(list[i], CultureInfo.InvariantCulture) : string.Empty;
            }
            return arr;
        }

        private static float[] GetFloatArray(Dictionary<string, object> d, string key)
        {
            List<object> list = GetList(d, key);
            if (list == null) return null;
            var arr = new float[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                arr[i] = ToFloat(list[i], 0f);
            }
            return arr;
        }

        private static Color GetColor(Dictionary<string, object> d, string key, Color fallback)
        {
            if (d == null || !d.TryGetValue(key, out object v) || v == null) return fallback;
            if (v is string hex && ColorUtility.TryParseHtmlString(hex.Trim(), out Color parsed))
            {
                return parsed;
            }
            if (v is List<object> arr && arr.Count >= 3)
            {
                float r = ToFloat(arr[0], fallback.r);
                float g = ToFloat(arr[1], fallback.g);
                float b = ToFloat(arr[2], fallback.b);
                float a = arr.Count >= 4 ? ToFloat(arr[3], 1f) : 1f;
                return new Color(r, g, b, a);
            }
            return fallback;
        }

        private static ZMShapeMode GetShapeMode(Dictionary<string, object> d, string key, ZMShapeMode fallback)
        {
            return ParseEnum(GetString(d, key), fallback);
        }

        private static TextAnchor GetTextAnchor(Dictionary<string, object> d, string key, TextAnchor fallback)
        {
            return ParseEnum(GetString(d, key), fallback);
        }

        private static TextAlignmentOptions ParseTextAlignment(string raw, TextAlignmentOptions fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            if (Enum.TryParse(raw.Trim(), ignoreCase: true, out TextAlignmentOptions parsed)) return parsed;
            if (EqualsCI(raw, "MidlineCenter")) return TextAlignmentOptions.Center;
            return fallback;
        }

        private static T ParseEnum<T>(string raw, T fallback) where T : struct
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            return Enum.TryParse(raw.Trim(), ignoreCase: true, out T parsed) ? parsed : fallback;
        }

        private static float ToFloat(object v, float fallback)
        {
            if (v == null) return fallback;
            if (v is double d) return (float)d;
            if (v is long l) return l;
            return float.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                ? parsed : fallback;
        }

        // =========================================================================
        // Zero-Dependency Strict RFC-8259 Recursive JSON Parser (No Depth Limit)
        // =========================================================================

        private sealed class MiniJson
        {
            private readonly string m_Src;
            private int m_Pos;

            private MiniJson(string src) { m_Src = src; }

            public static object Deserialize(string json)
            {
                var p = new MiniJson(json);
                object val = p.ParseValue();
                p.SkipWhitespace();
                if (p.m_Pos < p.m_Src.Length)
                {
                    throw new FormatException($"Unexpected trailing character at index {p.m_Pos}.");
                }
                return val;
            }

            private void SkipWhitespace()
            {
                while (m_Pos < m_Src.Length && char.IsWhiteSpace(m_Src[m_Pos])) m_Pos++;
            }

            private object ParseValue()
            {
                SkipWhitespace();
                if (m_Pos >= m_Src.Length) throw new FormatException("Unexpected end of JSON.");
                char c = m_Src[m_Pos];
                if (c == '{') return ParseObject();
                if (c == '[') return ParseArray();
                if (c == '"') return ParseString();
                if (c == 't') { ExpectLiteral("true"); return true; }
                if (c == 'f') { ExpectLiteral("false"); return false; }
                if (c == 'n') { ExpectLiteral("null"); return null; }
                if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();
                throw new FormatException($"Unexpected token '{c}' at index {m_Pos}.");
            }

            private Dictionary<string, object> ParseObject()
            {
                m_Pos++; // '{'
                var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                SkipWhitespace();
                if (m_Pos < m_Src.Length && m_Src[m_Pos] == '}') { m_Pos++; return dict; }

                while (true)
                {
                    SkipWhitespace();
                    if (m_Pos >= m_Src.Length || m_Src[m_Pos] != '"')
                        throw new FormatException($"Expected string key at index {m_Pos}.");
                    string key = ParseString();
                    SkipWhitespace();
                    if (m_Pos >= m_Src.Length || m_Src[m_Pos] != ':')
                        throw new FormatException($"Expected ':' after key '{key}' at index {m_Pos}.");
                    m_Pos++;
                    dict[key] = ParseValue();
                    SkipWhitespace();
                    if (m_Pos >= m_Src.Length) throw new FormatException("Unterminated JSON object.");
                    if (m_Src[m_Pos] == '}') { m_Pos++; return dict; }
                    if (m_Src[m_Pos] != ',') throw new FormatException($"Expected ',' or '}}' at index {m_Pos}.");
                    m_Pos++;
                }
            }

            private List<object> ParseArray()
            {
                m_Pos++; // '['
                var list = new List<object>();
                SkipWhitespace();
                if (m_Pos < m_Src.Length && m_Src[m_Pos] == ']') { m_Pos++; return list; }

                while (true)
                {
                    list.Add(ParseValue());
                    SkipWhitespace();
                    if (m_Pos >= m_Src.Length) throw new FormatException("Unterminated JSON array.");
                    if (m_Src[m_Pos] == ']') { m_Pos++; return list; }
                    if (m_Src[m_Pos] != ',') throw new FormatException($"Expected ',' or ']' at index {m_Pos}.");
                    m_Pos++;
                }
            }

            private string ParseString()
            {
                m_Pos++; // '"'
                var sb = new StringBuilder();
                while (m_Pos < m_Src.Length)
                {
                    char c = m_Src[m_Pos++];
                    if (c == '"') return sb.ToString();
                    if (c == '\\')
                    {
                        if (m_Pos >= m_Src.Length) throw new FormatException("Unterminated escape sequence.");
                        char esc = m_Src[m_Pos++];
                        switch (esc)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u':
                                if (m_Pos + 4 > m_Src.Length) throw new FormatException("Invalid unicode escape.");
                                string hex = m_Src.Substring(m_Pos, 4);
                                sb.Append((char)Convert.ToInt32(hex, 16));
                                m_Pos += 4;
                                break;
                            default:
                                throw new FormatException($"Invalid escape '\\{esc}'.");
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                throw new FormatException("Unterminated JSON string.");
            }

            private object ParseNumber()
            {
                int start = m_Pos;
                bool isFloat = false;
                if (m_Src[m_Pos] == '-') m_Pos++;
                while (m_Pos < m_Src.Length)
                {
                    char c = m_Src[m_Pos];
                    if (c >= '0' && c <= '9') { m_Pos++; continue; }
                    if (c == '.' || c == 'e' || c == 'E' || c == '+' || c == '-')
                    {
                        isFloat = true;
                        m_Pos++;
                        continue;
                    }
                    break;
                }

                string token = m_Src.Substring(start, m_Pos - start);
                if (!isFloat && long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l))
                {
                    return l;
                }
                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                {
                    return d;
                }
                throw new FormatException($"Invalid number '{token}'.");
            }

            private void ExpectLiteral(string lit)
            {
                if (m_Pos + lit.Length > m_Src.Length || string.CompareOrdinal(m_Src, m_Pos, lit, 0, lit.Length) != 0)
                {
                    throw new FormatException($"Expected '{lit}' at index {m_Pos}.");
                }
                m_Pos += lit.Length;
            }
        }
    }
}
