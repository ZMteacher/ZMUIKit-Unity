#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using ZM.UIKit.Components;

namespace ZM.UIKit.Samples.EcosystemBridge.Editor
{
    public readonly struct ZMCodegenRule
    {
        public readonly string TagPrefix;
        public readonly Type ComponentType;
        public readonly string FieldSuffix;
        public readonly string BindSnippetFormat;
        public readonly string CleanupSnippetFormat;

        public ZMCodegenRule(
            string tagPrefix,
            Type componentType,
            string fieldSuffix,
            string bindSnippetFormat,
            string cleanupSnippetFormat)
        {
            TagPrefix = tagPrefix;
            ComponentType = componentType;
            FieldSuffix = fieldSuffix;
            BindSnippetFormat = bindSnippetFormat;
            CleanupSnippetFormat = cleanupSnippetFormat;
        }
    }

    public readonly struct ZMCodegenNodeBinding
    {
        public readonly string FieldName;
        public readonly string ComponentTypeName;
        public readonly string RelativePath;
        public readonly string BindLine;
        public readonly string CleanupLine;

        public ZMCodegenNodeBinding(
            string fieldName,
            string componentTypeName,
            string relativePath,
            string bindLine,
            string cleanupLine)
        {
            FieldName = fieldName;
            ComponentTypeName = componentTypeName;
            RelativePath = relativePath;
            BindLine = bindLine;
            CleanupLine = cleanupLine;
        }
    }

    /// <summary>
    /// Reference extension rules for ZMUI's automated UI Window code generator.
    /// Recognizes [ZMText], [ZMButton], [ZMImage], [ZMInput], [ZMLoopScrollView], and [ZMRedDot] hierarchy prefixes
    /// and emits strongly-typed component declarations, listener bindings, and scope cleanup hooks.
    /// </summary>
    public static class ZMUIKitCodegenRulesTemplate
    {
        public static readonly ZMCodegenRule[] Rules =
        {
            new ZMCodegenRule(
                "[ZMEmojiBtn]",
                typeof(ZMEmojiButton),
                "ZMEmojiButton",
                "AddButtonClickListener({0}, On{1}EmojiButtonClick);",
                "{0}.onClick.RemoveAllListeners();"),
            new ZMCodegenRule(
                "[ZMBtn]",
                typeof(ZMButton),
                "ZMButton",
                "AddButtonClickListener({0}, On{1}ButtonClick);",
                "{0}.onClick.RemoveAllListeners();"),
            new ZMCodegenRule(
                "[ZMButton]",
                typeof(ZMButton),
                "ZMButton",
                "AddButtonClickListener({0}, On{1}ButtonClick);",
                "{0}.onClick.RemoveAllListeners();"),
            new ZMCodegenRule(
                "[ZMDropdown]",
                typeof(ZMDropdown),
                "ZMDropdown",
                "{0}.OnValueChanged.AddListener(On{1}DropdownChanged);",
                "{0}.OnValueChanged.RemoveAllListeners();"),
            new ZMCodegenRule(
                "[ZMTab]",
                typeof(ZMTabGroup),
                "ZMTabGroup",
                "{0}.OnTabChanged.AddListener(On{1}TabChanged);",
                "{0}.OnTabChanged.RemoveAllListeners();"),
            new ZMCodegenRule(
                "[ZMToggle]",
                typeof(ZMToggle),
                "ZMToggle",
                "{0}.OnValueChanged.AddListener(On{1}ToggleChanged);",
                "{0}.OnValueChanged.RemoveAllListeners();"),
            new ZMCodegenRule(
                "[ZMBar]",
                typeof(ZMProgressBar),
                "ZMProgressBar",
                "{0}.OnValueChanged.AddListener(On{1}ProgressChanged);",
                "{0}.OnValueChanged.RemoveAllListeners();"),
            new ZMCodegenRule(
                "[ZMText]",
                typeof(ZMText),
                "ZMText",
                "// {0}.SetLocalizationKey(\"key_{1}\");",
                "{0}.SkipTypewriter(); {0}.SkipNumberRoll();"),
            new ZMCodegenRule(
                "[ZMImg]",
                typeof(ZMImage),
                "ZMImage",
                "// {0}.SetSpriteAsync(\"ui_icon_{1}\");",
                string.Empty),
            new ZMCodegenRule(
                "[ZMImage]",
                typeof(ZMImage),
                "ZMImage",
                "// {0}.SetSpriteAsync(\"ui_icon_{1}\");",
                string.Empty),
            new ZMCodegenRule(
                "[ZMInput]",
                typeof(ZMInput),
                "ZMInput",
                "{0}.onEndEdit.AddListener(On{1}InputSubmit);",
                "{0}.onEndEdit.RemoveAllListeners();"),
            new ZMCodegenRule(
                "[ZMLoopScrollView]",
                typeof(ZMLoopScrollView),
                "ZMLoopScrollView",
                "{0}.OnBindItemRect = OnBind{1}ScrollItem;",
                "{0}.SetItemCount(0);"),
            new ZMCodegenRule(
                "[ZMRedDot]",
                typeof(ZMRedDot),
                "ZMRedDot",
                "// {0}.RedDotPath = \"Main/{1}\";",
                string.Empty),
            new ZMCodegenRule(
                "[ZMMarquee]",
                typeof(ZMMarquee),
                "ZMMarquee",
                string.Empty,
                string.Empty),
            new ZMCodegenRule(
                "[ZMRadar]",
                typeof(ZMPolygonImage),
                "ZMPolygonImage",
                string.Empty,
                string.Empty)
        };

        [MenuItem("Tools/ZMUIKit/Samples/Preview ZMUI Window Codegen (Selected)", false, 215)]
        public static void PreviewCodegenForSelected()
        {
            GameObject selected = Selection.activeGameObject;
            if (selected == null)
            {
                Debug.LogWarning("[ZMUIKit][Codegen] Please select a Window root GameObject in the Hierarchy.");
                return;
            }

            string code = GenerateWindowComponentCode(selected, selected.name + "DataComponent");
            Debug.Log($"[ZMUIKit][Codegen] Generated snippet for '{selected.name}':\n{code}");
        }

        public static List<ZMCodegenNodeBinding> CollectBindings(GameObject windowRoot)
        {
            var results = new List<ZMCodegenNodeBinding>(16);
            if (windowRoot == null) return results;

            Transform[] transforms = windowRoot.GetComponentsInChildren<Transform>(includeInactive: true);
            for (int i = 0; i < transforms.Length; i++)
            {
                Transform t = transforms[i];
                if (t == windowRoot.transform) continue;

                for (int r = 0; r < Rules.Length; r++)
                {
                    ZMCodegenRule rule = Rules[r];
                    if (!t.name.StartsWith(rule.TagPrefix, StringComparison.Ordinal)) continue;
                    if (t.GetComponent(rule.ComponentType) == null) continue;

                    string rawStem = t.name.Substring(rule.TagPrefix.Length).Trim();
                    string sanitized = SanitizeIdentifier(rawStem);
                    string fieldName = sanitized + rule.FieldSuffix;
                    string relPath = GetRelativePath(t, windowRoot.transform);
                    string bind = string.IsNullOrEmpty(rule.BindSnippetFormat)
                        ? string.Empty
                        : string.Format(rule.BindSnippetFormat, fieldName, sanitized);
                    string cleanup = string.IsNullOrEmpty(rule.CleanupSnippetFormat)
                        ? string.Empty
                        : string.Format(rule.CleanupSnippetFormat, fieldName, sanitized);

                    results.Add(new ZMCodegenNodeBinding(
                        fieldName,
                        rule.ComponentType.Name,
                        relPath,
                        bind,
                        cleanup));
                    break;
                }
            }

            return results;
        }

        public static string GenerateWindowComponentCode(GameObject windowRoot, string className)
        {
            List<ZMCodegenNodeBinding> bindings = CollectBindings(windowRoot);
            var sb = new StringBuilder(1024);
            sb.AppendLine("using UnityEngine;");
            sb.AppendLine("using ZM.UIKit.Components;");
            sb.AppendLine("using ZM.UIKit.SPI;");
            sb.AppendLine("using ZM.UIKit.Synergy;");
            sb.AppendLine();
            sb.AppendLine($"public sealed class {SanitizeIdentifier(className)} : MonoBehaviour");
            sb.AppendLine("{");

            for (int i = 0; i < bindings.Count; i++)
            {
                sb.AppendLine($"    public {bindings[i].ComponentTypeName} {bindings[i].FieldName}; // {bindings[i].RelativePath}");
            }

            sb.AppendLine();
            sb.AppendLine("    public void BindUI()");
            sb.AppendLine("    {");
            for (int i = 0; i < bindings.Count; i++)
            {
                if (!string.IsNullOrEmpty(bindings[i].BindLine))
                {
                    sb.AppendLine($"        {bindings[i].BindLine}");
                }
            }
            sb.AppendLine("    }");
            sb.AppendLine();
            sb.AppendLine("    public void ReleaseUI()");
            sb.AppendLine("    {");
            for (int i = 0; i < bindings.Count; i++)
            {
                if (!string.IsNullOrEmpty(bindings[i].CleanupLine))
                {
                    sb.AppendLine($"        {bindings[i].CleanupLine}");
                }
            }
            sb.AppendLine("        GetComponent<ZMWindowAssetScope>()?.ReleaseAllHandles();");
            sb.AppendLine("    }");
            sb.AppendLine("}");
            return sb.ToString();
        }

        private static string GetRelativePath(Transform node, Transform root)
        {
            string path = node.name;
            Transform cur = node.parent;
            while (cur != null && cur != root)
            {
                path = cur.name + "/" + path;
                cur = cur.parent;
            }
            return path;
        }

        private static string SanitizeIdentifier(string name)
        {
            if (string.IsNullOrEmpty(name)) return "Node";
            var sb = new StringBuilder(name.Length);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (char.IsLetterOrDigit(c) || c == '_') sb.Append(c);
            }
            if (sb.Length == 0 || char.IsDigit(sb[0])) sb.Insert(0, '_');
            return sb.ToString();
        }
    }
}
#endif
