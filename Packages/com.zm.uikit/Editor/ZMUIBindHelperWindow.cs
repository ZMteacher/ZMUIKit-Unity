using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using ZM.UIKit.Components;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// ZMUI (ZMUIFrameWork) binding &amp; codegen helper window + Hierarchy context menu:
    /// 1) Batch-normalizes GameObject names with standard [ZM...] prefixes (with Undo);
    /// 2) Scans any UI Window/Prefab root and generates zero-transform.Find [SerializeField] strongly-typed C# binding code;
    /// 3) Exports a ready-to-paste ZMUIFrameWork code-generator component mapping dictionary covering all ZMUIKit widgets.
    /// </summary>
    public sealed class ZMUIBindHelperWindow : EditorWindow
    {
        public readonly struct BindRule
        {
            public readonly string Prefix;
            public readonly Type ComponentType;
            public readonly string FieldSuffix;
            public readonly string BindSnippet;
            public readonly string UnbindSnippet;

            public BindRule(
                string prefix,
                Type componentType,
                string fieldSuffix,
                string bindSnippet,
                string unbindSnippet)
            {
                Prefix = prefix;
                ComponentType = componentType;
                FieldSuffix = fieldSuffix;
                BindSnippet = bindSnippet;
                UnbindSnippet = unbindSnippet;
            }
        }

        public readonly struct ScannedBindNode
        {
            public readonly GameObject Target;
            public readonly Component Component;
            public readonly BindRule Rule;
            public readonly string FieldName;
            public readonly string RelativePath;
            public readonly bool HasStandardPrefix;

            public ScannedBindNode(
                GameObject target,
                Component component,
                BindRule rule,
                string fieldName,
                string relativePath,
                bool hasStandardPrefix)
            {
                Target = target;
                Component = component;
                Rule = rule;
                FieldName = fieldName;
                RelativePath = relativePath;
                HasStandardPrefix = hasStandardPrefix;
            }
        }

        // Priority-ordered rules aligned strictly with ZMUI v2.0 real component class names
        // (derived types such as ZMEmojiButton MUST precede base types such as ZMButton)
        public static readonly BindRule[] AllRules =
        {
            new BindRule("[ZMEmojiButton]", typeof(ZMEmojiButton), "EmojiButton", "{0}.onClick.AddListener(On{1}Click);", "{0}.onClick.RemoveAllListeners();"),
            new BindRule("[ZMButton]", typeof(ZMButton), "Btn", "{0}.onClick.AddListener(On{1}Click);", "{0}.onClick.RemoveAllListeners();"),
            new BindRule("[ZMDropdown]", typeof(ZMDropdown), "Dropdown", "{0}.OnValueChanged.AddListener(On{1}Changed);", "{0}.OnValueChanged.RemoveAllListeners();"),
            new BindRule("[ZMTabGroup]", typeof(ZMTabGroup), "TabGroup", "{0}.OnTabChanged.AddListener(On{1}TabChanged);", "{0}.OnTabChanged.RemoveAllListeners();"),
            new BindRule("[ZMToggle]", typeof(ZMToggle), "Toggle", "{0}.OnValueChanged.AddListener(On{1}Toggled);", "{0}.OnValueChanged.RemoveAllListeners();"),
            new BindRule("[ZMProgressBar]", typeof(ZMProgressBar), "Bar", "{0}.OnValueChanged.AddListener(On{1}ProgressChanged);", "{0}.OnValueChanged.RemoveAllListeners();"),
            new BindRule("[ZMInput]", typeof(ZMInput), "Input", "{0}.onEndEdit.AddListener(On{1}Submit);", "{0}.onEndEdit.RemoveAllListeners();"),
            new BindRule("[ZMLoopScrollView]", typeof(ZMLoopScrollView), "Scroll", "{0}.OnBindItemRect = OnBind{1}Item;", "{0}.SetItemCount(0);"),
            new BindRule("[ZMRedDot]", typeof(ZMRedDot), "RedDot", "// {0}.RedDotPath = \"Main/{1}\";", string.Empty),
            new BindRule("[ZMMarquee]", typeof(ZMMarquee), "Marquee", string.Empty, string.Empty),
            new BindRule("[ZMPolygonImage]", typeof(ZMPolygonImage), "Radar", string.Empty, string.Empty),
            new BindRule("[ZMEmojiPicker]", typeof(ZMEmojiPicker), "EmojiPicker", string.Empty, string.Empty),
            new BindRule("[ZMGuideMask]", typeof(ZMGuideMask), "GuideMask", string.Empty, string.Empty),
            new BindRule("[ZMTooltip]", typeof(ZMTooltip), "Tooltip", string.Empty, string.Empty),
            new BindRule("[ZMToast]", typeof(ZMToast), "Toast", string.Empty, string.Empty),
            new BindRule("[ZMSafeArea]", typeof(ZMSafeArea), "SafeArea", string.Empty, string.Empty),
            new BindRule("[ZMNavigationGroup]", typeof(ZMNavigationGroup), "NavGroup", string.Empty, string.Empty),
            new BindRule("[ZMText]", typeof(ZMText), "Text", string.Empty, "{0}.SkipTypewriter(); {0}.SkipNumberRoll();"),
            new BindRule("[ZMRawImage]", typeof(ZMRawImage), "RawImg", string.Empty, string.Empty),
            new BindRule("[ZMImage]", typeof(ZMImage), "Img", string.Empty, string.Empty),
            new BindRule("[ZMEmptyRaycast]", typeof(ZMEmptyRaycast), "Raycast", string.Empty, string.Empty)
        };

        // Legacy short prefixes recognized during normalization so older prefabs cleanly upgrade to ZMUI v2.0 naming
        private static readonly string[] s_LegacyPrefixes =
        {
            "[ZMEmojiBtn]",
            "[ZMBtn]",
            "[ZMTab]",
            "[ZMBar]",
            "[ZMScroll]",
            "[ZMRadar]",
            "[ZMNav]",
            "[ZMRawImg]",
            "[ZMImg]",
            "[ZMRaycast]"
        };

        private static readonly string[] s_CardIds =
        {
            "ZMUIBindHelper.Target",
            "ZMUIBindHelper.Codegen",
            "ZMUIBindHelper.Dictionary"
        };

        private GameObject m_TargetRoot;
        private bool m_OnlyPrefixedNodes;
        private readonly List<ScannedBindNode> m_ScannedNodes = new List<ScannedBindNode>(32);
        private string m_GeneratedBinderCode = string.Empty;
        private string m_MappingDictCode = string.Empty;
        private string m_StatusMessage = "请选择一个 UI 窗口或 Prefab 根节点，开始扫描绑定。";
        private Vector2 m_ScrollPos;
        private Vector2 m_CodeScrollPos;
        private Vector2 m_DictScrollPos;

        /// <summary>
        /// Opens the ZMUI binding helper window programmatically.
        /// In ZMUI v2.0 projects, UIKit mappings are natively built into ZMUI Control Center (embedding <see cref="DrawEmbeddedContent"/>),
        /// while standalone prefixing remains available via Hierarchy right-click <c>GameObject/ZMUIKit/Add [ZM] Bind Prefix</c>.
        /// </summary>
        public static void OpenWindow()
        {
            var win = GetWindow<ZMUIBindHelperWindow>("ZMUI 绑定联动助手");
            win.minSize = new Vector2(560f, 520f);
            if (Selection.activeGameObject != null)
            {
                win.SetTargetRoot(Selection.activeGameObject);
            }
            win.Show();
        }

        [MenuItem("GameObject/ZMUIKit/Add [ZM] Bind Prefix", false, 45)]
        public static void AddBindPrefixMenu(MenuCommand command)
        {
            GameObject[] targets = Selection.gameObjects;
            if ((targets == null || targets.Length == 0) && command?.context is GameObject ctx)
            {
                targets = new[] { ctx };
            }

            if (targets == null || targets.Length == 0)
            {
                Debug.LogWarning("[ZMUIKit] 请先在 Hierarchy 中选中至少一个包含 ZMUIKit 组件的节点。");
                return;
            }

            int renamed = 0;
            for (int i = 0; i < targets.Length; i++)
            {
                if (ApplyBindPrefixToNode(targets[i], recordUndo: true))
                {
                    renamed++;
                }
            }

            Debug.Log($"[ZMUIKit] 已为 {renamed}/{targets.Length} 个节点规范化添加 [ZM] 绑定前缀。");
        }

        public void SetTargetRoot(GameObject root)
        {
            m_TargetRoot = root;
            RefreshScanAndCode();
        }

        private void OnEnable()
        {
            m_MappingDictCode = BuildZMUIFrameworkMappingDictionaryCode();
            if (m_TargetRoot == null && Selection.activeGameObject != null)
            {
                m_TargetRoot = Selection.activeGameObject;
            }
            RefreshScanAndCode();
        }

        private void OnSelectionChange()
        {
            if (m_TargetRoot == null && Selection.activeGameObject != null)
            {
                m_TargetRoot = Selection.activeGameObject;
                RefreshScanAndCode();
                Repaint();
            }
        }

        public void DrawEmbeddedContent()
        {
            DrawMainBody();
        }

        private void OnGUI()
        {
            m_ScrollPos = EditorGUILayout.BeginScrollView(m_ScrollPos);
            GUILayout.BeginVertical(new GUIStyle { padding = new RectOffset(8, 8, 6, 8) });
            DrawMainBody();
            GUILayout.EndVertical();
            EditorGUILayout.EndScrollView();
        }

        private void DrawMainBody()
        {
            ZMEditorGUI.DrawBrandBanner(
                "✦ ZMUI (ZMUIFrameWork) 自动绑定联动助手",
                () => ZMEditorGUI.SetAllCardsExpanded(this, s_CardIds, true),
                () => ZMEditorGUI.SetAllCardsExpanded(this, s_CardIds, false));

            // Card 1: Target & Prefix Standardization
            int prefixedCount = 0;
            for (int i = 0; i < m_ScannedNodes.Count; i++)
            {
                if (m_ScannedNodes[i].HasStandardPrefix) prefixedCount++;
            }
            string targetPill = m_TargetRoot != null
                ? $"已扫到 {m_ScannedNodes.Count} 个组件 · 已含前缀 {prefixedCount}"
                : "未选择根节点";

            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(s_CardIds[0], this),
                "1. UI 节点扫描与 [ZM] 前缀一键规范化",
                targetPill,
                m_ScannedNodes.Count > 0 ? ZMEditorGUI.PillTone.Emerald : ZMEditorGUI.PillTone.Muted,
                m_ScannedNodes.Count > 0 ? ZMEditorGUI.AccentTone.Emerald : ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUI.BeginChangeCheck();
                m_TargetRoot = (GameObject)EditorGUILayout.ObjectField(
                    new GUIContent("目标 UI 窗口 / 根节点", "拖入场景中的 UI 根节点或 Prefab 实例"),
                    m_TargetRoot,
                    typeof(GameObject),
                    allowSceneObjects: true);
                m_OnlyPrefixedNodes = EditorGUILayout.Toggle(
                    new GUIContent("仅生成已含 [ZM...] 前缀的节点", "关闭时扫描整棵子树全部 ZMUIKit 组件；开启后与 ZMUIFrameWork 命名规范严格对齐"),
                    m_OnlyPrefixedNodes);
                if (EditorGUI.EndChangeCheck())
                {
                    RefreshScanAndCode();
                }

                GUILayout.Space(4f);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("读取当前选中节点", GUILayout.Height(24f)))
                {
                    if (Selection.activeGameObject != null)
                    {
                        m_TargetRoot = Selection.activeGameObject;
                        RefreshScanAndCode();
                    }
                    else
                    {
                        m_StatusMessage = "Hierarchy 当前未选中任何 GameObject。";
                    }
                }
                if (GUILayout.Button("一键规范化添加 [ZM] 前缀 (Undo)", GUILayout.Height(24f)))
                {
                    if (m_TargetRoot != null)
                    {
                        int count = NormalizePrefixesInHierarchy(m_TargetRoot, includeRoot: false, recordUndo: true);
                        RefreshScanAndCode();
                        m_StatusMessage = $"已为「{m_TargetRoot.name}」子树中 {count} 个节点添加标准 [ZM] 前缀（支持 Cmd+Z 一步撤销）。";
                    }
                }
                EditorGUILayout.EndHorizontal();

                if (m_ScannedNodes.Count > 0)
                {
                    ZMEditorGUI.DrawSubDivider();
                    int previewLimit = Mathf.Min(8, m_ScannedNodes.Count);
                    for (int i = 0; i < previewLimit; i++)
                    {
                        ScannedBindNode n = m_ScannedNodes[i];
                        EditorGUILayout.BeginHorizontal();
                        EditorGUILayout.LabelField($"{n.Rule.Prefix}", EditorStyles.miniBoldLabel, GUILayout.Width(104f));
                        EditorGUILayout.LabelField($"{n.Component.GetType().Name}  {n.FieldName}", EditorStyles.miniLabel);
                        EditorGUILayout.LabelField(n.HasStandardPrefix ? "已规范" : "待加前缀", EditorStyles.miniLabel, GUILayout.Width(54f));
                        EditorGUILayout.EndHorizontal();
                    }
                    if (m_ScannedNodes.Count > previewLimit)
                    {
                        EditorGUILayout.LabelField($"... 其余 {m_ScannedNodes.Count - previewLimit} 个节点已省略，均已纳入下方代码生成。", EditorStyles.miniLabel);
                    }
                }

                ZMEditorGUI.DrawCardTip(m_StatusMessage);
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 2: Zero-Find [SerializeField] Strong-Type C# Code Generator
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(s_CardIds[1], this),
                "2. 零 transform.Find [SerializeField] 强类型绑定代码",
                m_ScannedNodes.Count > 0 ? $"{m_ScannedNodes.Count} 个强类型字段" : "待扫描",
                m_ScannedNodes.Count > 0 ? ZMEditorGUI.PillTone.Blue : ZMEditorGUI.PillTone.Muted,
                ZMEditorGUI.AccentTone.Blue,
                defaultExpanded: true))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("重新生成绑定代码", GUILayout.Height(24f)))
                {
                    RefreshScanAndCode();
                }
                if (GUILayout.Button("一键复制 [SerializeField] 绑定代码", GUILayout.Height(24f)))
                {
                    EditorGUIUtility.systemCopyBuffer = m_GeneratedBinderCode;
                    m_StatusMessage = "已复制零 transform.Find 强类型绑定 C# 代码到剪贴板！";
                }
                EditorGUILayout.EndHorizontal();

                GUILayout.Space(4f);
                m_CodeScrollPos = EditorGUILayout.BeginScrollView(m_CodeScrollPos, GUILayout.Height(170f));
                EditorGUILayout.TextArea(m_GeneratedBinderCode, EditorStyles.textArea, GUILayout.ExpandHeight(true));
                EditorGUILayout.EndScrollView();
            }
            ZMEditorGUI.EndFeatureCard();

            // Card 3: ZMUIFrameWork Codegen Mapping Dictionary & ZMUI v2.0 Direct Injection
            if (ZMEditorGUI.BeginFeatureCard(
                ZMEditorGUI.MakeCardKey(s_CardIds[2], this),
                "3. ZMUI v2.0 / ZMUIFrameWork 代码生成器全组件映射字典",
                $"{AllRules.Length} 类 ZMUIKit 组件",
                ZMEditorGUI.PillTone.Emerald,
                ZMEditorGUI.AccentTone.Emerald,
                defaultExpanded: true))
            {
                if (IsZMUIv2EditorSettingsAvailable())
                {
                    if (GUILayout.Button("一键注入 ZMUI v2.0 (UIEditorSettings) 组件映射", GUILayout.Height(28f)))
                    {
                        int added = TryInjectIntoZMUIv2Settings();
                        m_StatusMessage = added > 0
                            ? $"已成功向 ZMUI v2.0 UIEditorSettings 注入 {added} 项 ZMUIKit 组件映射！"
                            : (added == 0
                                ? "ZMUI v2.0 UIEditorSettings 中已包含全部 ZMUIKit 组件映射，无需重复注入。"
                                : "调用 ZMUI v2.0 UIEditorSettings.InjectUIKitMappings() 失败，请检查版本兼容性。");
                    }
                    GUILayout.Space(4f);
                }

                if (GUILayout.Button("一键复制 ZMUIFrameWork 组件映射字典", GUILayout.Height(24f)))
                {
                    EditorGUIUtility.systemCopyBuffer = m_MappingDictCode;
                    m_StatusMessage = "已复制 ZMUIFrameWork 代码生成器映射字典到剪贴板！";
                }

                GUILayout.Space(4f);
                m_DictScrollPos = EditorGUILayout.BeginScrollView(m_DictScrollPos, GUILayout.Height(150f));
                EditorGUILayout.TextArea(m_MappingDictCode, EditorStyles.textArea, GUILayout.ExpandHeight(true));
                EditorGUILayout.EndScrollView();
                ZMEditorGUI.DrawCardTip("前缀已严格对齐 ZMUI v2.0 真实组件类名（如 [ZMButton] / [ZMToggle] / [ZMProgressBar]），可直接一键注入或粘贴至代码生成器配置表。");
            }
            ZMEditorGUI.EndFeatureCard();
        }

        // =========================================================================
        // Public Static APIs (Also Covered by Automated EditMode Tests)
        // =========================================================================

        public static bool TryResolveRule(GameObject go, out BindRule rule, out Component matchedComponent)
        {
            rule = default;
            matchedComponent = null;
            if (go == null) return false;

            for (int i = 0; i < AllRules.Length; i++)
            {
                Component comp = go.GetComponent(AllRules[i].ComponentType);
                if (comp != null)
                {
                    rule = AllRules[i];
                    matchedComponent = comp;
                    return true;
                }
            }
            return false;
        }

        public static bool ApplyBindPrefixToNode(GameObject go, bool recordUndo)
        {
            if (!TryResolveRule(go, out BindRule rule, out _)) return false;

            string current = go.name ?? string.Empty;
            if (current.StartsWith(rule.Prefix, StringComparison.Ordinal))
            {
                return false;
            }

            string cleanBase = StripAnyKnownPrefix(current);
            string nextName = rule.Prefix + cleanBase;

            if (recordUndo)
            {
                Undo.RecordObject(go, "Add [ZM] Bind Prefix");
            }
            go.name = nextName;
            EditorUtility.SetDirty(go);
            return true;
        }

        public static int NormalizePrefixesInHierarchy(GameObject root, bool includeRoot, bool recordUndo)
        {
            if (root == null) return 0;
            int renamed = 0;
            Transform[] all = root.GetComponentsInChildren<Transform>(includeInactive: true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (!includeRoot && t == root.transform) continue;
                if (ApplyBindPrefixToNode(t.gameObject, recordUndo))
                {
                    renamed++;
                }
            }
            return renamed;
        }

        public static List<ScannedBindNode> ScanHierarchy(GameObject root, bool onlyPrefixed)
        {
            var results = new List<ScannedBindNode>(32);
            if (root == null) return results;

            var usedNames = new HashSet<string>(StringComparer.Ordinal);
            Transform[] all = root.GetComponentsInChildren<Transform>(includeInactive: true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == root.transform) continue;

                if (!TryResolveRule(t.gameObject, out BindRule rule, out Component comp)) continue;

                bool hasPrefix = t.name.StartsWith(rule.Prefix, StringComparison.Ordinal);
                if (onlyPrefixed && !hasPrefix) continue;

                string stem = StripAnyKnownPrefix(t.name);
                string sanitized = SanitizeIdentifier(stem);
                string baseField = "m_" + sanitized;
                if (!baseField.EndsWith(rule.FieldSuffix, StringComparison.OrdinalIgnoreCase))
                {
                    baseField += rule.FieldSuffix;
                }

                string uniqueField = baseField;
                int suffix = 2;
                while (!usedNames.Add(uniqueField))
                {
                    uniqueField = baseField + "_" + suffix++;
                }

                results.Add(new ScannedBindNode(
                    t.gameObject,
                    comp,
                    rule,
                    uniqueField,
                    GetRelativePath(t, root.transform),
                    hasPrefix));
            }

            return results;
        }

        public static string GenerateSerializeFieldBinderCode(GameObject root, bool onlyPrefixed)
        {
            if (root == null)
            {
                return "// 请先选择一个 UI 窗口根节点。";
            }

            List<ScannedBindNode> nodes = ScanHierarchy(root, onlyPrefixed);
            string className = SanitizeIdentifier(StripAnyKnownPrefix(root.name)) + "UIBinder";

            var sb = new StringBuilder(1024);
            sb.AppendLine("using UnityEngine;");
            sb.AppendLine("using ZM.UIKit.Components;");
            sb.AppendLine("using ZM.UIKit.Synergy;");
            sb.AppendLine();
            sb.AppendLine($"/// <summary>零 transform.Find 强类型组件绑定器（由 ZMUIBindHelperWindow 自动生成）。</summary>");
            sb.AppendLine($"public sealed class {className} : MonoBehaviour");
            sb.AppendLine("{");

            for (int i = 0; i < nodes.Count; i++)
            {
                ScannedBindNode n = nodes[i];
                sb.AppendLine($"    [SerializeField] private {n.Component.GetType().Name} {n.FieldName}; // {n.RelativePath}");
            }

            sb.AppendLine();
            sb.AppendLine("    public void BindListeners()");
            sb.AppendLine("    {");
            for (int i = 0; i < nodes.Count; i++)
            {
                ScannedBindNode n = nodes[i];
                if (string.IsNullOrEmpty(n.Rule.BindSnippet)) continue;
                string stem = n.FieldName.StartsWith("m_", StringComparison.Ordinal)
                    ? n.FieldName.Substring(2)
                    : n.FieldName;
                sb.AppendLine("        " + string.Format(n.Rule.BindSnippet, n.FieldName, stem));
            }
            sb.AppendLine("    }");
            sb.AppendLine();
            sb.AppendLine("    public void UnbindListeners()");
            sb.AppendLine("    {");
            for (int i = 0; i < nodes.Count; i++)
            {
                ScannedBindNode n = nodes[i];
                if (string.IsNullOrEmpty(n.Rule.UnbindSnippet)) continue;
                string stem = n.FieldName.StartsWith("m_", StringComparison.Ordinal)
                    ? n.FieldName.Substring(2)
                    : n.FieldName;
                sb.AppendLine("        " + string.Format(n.Rule.UnbindSnippet, n.FieldName, stem));
            }
            sb.AppendLine("        GetComponent<ZMWindowAssetScope>()?.ReleaseAllHandles();");
            sb.AppendLine("    }");
            sb.AppendLine("}");
            return sb.ToString();
        }

        public static string BuildZMUIFrameworkMappingDictionaryCode()
        {
            var sb = new StringBuilder(1024);
            sb.AppendLine("// 可直接复制到 ZMUIFrameWork 代码生成器组件映射配置表中：");
            sb.AppendLine("public static readonly Dictionary<string, Type> ZMUIKitComponentMap = new Dictionary<string, Type>");
            sb.AppendLine("{");
            for (int i = 0; i < AllRules.Length; i++)
            {
                BindRule r = AllRules[i];
                string comma = i + 1 < AllRules.Length ? "," : string.Empty;
                sb.AppendLine($"    {{ \"{r.Prefix}\", typeof(ZM.UIKit.Components.{r.ComponentType.Name}) }}{comma}");
            }
            sb.AppendLine("};");
            return sb.ToString();
        }

        private void RefreshScanAndCode()
        {
            m_ScannedNodes.Clear();
            if (m_TargetRoot != null)
            {
                m_ScannedNodes.AddRange(ScanHierarchy(m_TargetRoot, m_OnlyPrefixedNodes));
                m_GeneratedBinderCode = GenerateSerializeFieldBinderCode(m_TargetRoot, m_OnlyPrefixedNodes);
                m_StatusMessage = $"已扫描「{m_TargetRoot.name}」：发现 {m_ScannedNodes.Count} 个 ZMUIKit 组件，零 transform.Find 代码已就绪。";
            }
            else
            {
                m_GeneratedBinderCode = "// 请先选择一个 UI 窗口或 Prefab 根节点。";
            }
        }

        /// <summary>
        /// Zero-dependency reflection check determining whether <c>ZM.UI.Editor.UIEditorSettings</c>
        /// (from ZMUI v2.0 <c>com.zm.ui</c>) is installed and exposes <c>InjectUIKitMappings()</c>.
        /// </summary>
        public static bool IsZMUIv2EditorSettingsAvailable()
        {
            return TryResolveZMUIv2Settings(out _, out _);
        }

        /// <summary>
        /// Invokes <c>ZM.UI.Editor.UIEditorSettings.instance.InjectUIKitMappings()</c> via zero-dependency reflection.
        /// Returns the number of newly added mappings (&gt;= 0), or <c>-1</c> if ZMUI v2.0 is not installed.
        /// </summary>
        public static int TryInjectIntoZMUIv2Settings()
        {
            if (!TryResolveZMUIv2Settings(out object settingsInstance, out MethodInfo injectMethod))
            {
                return -1;
            }

            object result = injectMethod.Invoke(settingsInstance, null);
            return result is int count ? count : 0;
        }

        private static bool TryResolveZMUIv2Settings(out object instance, out MethodInfo injectMethod)
        {
            instance = null;
            injectMethod = null;

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type settingsType = assemblies[i].GetType("ZM.UI.Editor.UIEditorSettings", throwOnError: false);
                if (settingsType == null) continue;

                PropertyInfo instanceProp = settingsType.GetProperty(
                    "instance",
                    BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);
                MethodInfo method = settingsType.GetMethod(
                    "InjectUIKitMappings",
                    BindingFlags.Public | BindingFlags.Instance,
                    binder: null,
                    types: Type.EmptyTypes,
                    modifiers: null);

                if (instanceProp == null || method == null) continue;

                instance = instanceProp.GetValue(null);
                if (instance != null)
                {
                    injectMethod = method;
                    return true;
                }
            }

            return false;
        }

        private static string StripAnyKnownPrefix(string name)
        {
            if (string.IsNullOrEmpty(name)) return "Node";
            string trimmed = name.Trim();
            for (int i = 0; i < AllRules.Length; i++)
            {
                if (trimmed.StartsWith(AllRules[i].Prefix, StringComparison.Ordinal))
                {
                    return trimmed.Substring(AllRules[i].Prefix.Length).Trim();
                }
            }
            for (int i = 0; i < s_LegacyPrefixes.Length; i++)
            {
                if (trimmed.StartsWith(s_LegacyPrefixes[i], StringComparison.Ordinal))
                {
                    return trimmed.Substring(s_LegacyPrefixes[i].Length).Trim();
                }
            }
            return trimmed;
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
                if (char.IsLetterOrDigit(c) || c == '_')
                {
                    sb.Append(c);
                }
            }
            if (sb.Length == 0 || char.IsDigit(sb[0]))
            {
                sb.Insert(0, '_');
            }
            return sb.ToString();
        }
    }
}
