using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Tab 5 (<see cref="ZMUIKitWorkspaceTab.MigrationAndSkill"/>):
    /// 100% native UI Toolkit workspace (zero IMGUIContainer splicing):
    /// Upper section runs lossless In-Place YAML Migration via <see cref="ZMUIKitMigrator"/>;
    /// Lower section detects &amp; deploys cross-platform AI Skills via <see cref="ZMAISkillInstaller"/>.
    /// </summary>
    public sealed partial class ZMUIKitWindow
    {
        private string m_MigrationTargetFolder = "Assets";
        private bool m_MigrationUseSelection;
        private bool m_MigrationIncludeScenes = true;
        private readonly ZMMigrationOptions m_MigrationOptions = new ZMMigrationOptions();
        private readonly List<ZMMigrationAssetReport> m_MigrationReports = new List<ZMMigrationAssetReport>(32);
        private string m_MigrationStatusMessage;
        private ZMUIKitBannerTone m_MigrationStatusTone = ZMUIKitBannerTone.Accent;

        private void BuildMigrationAndSkillWorkspace(VisualElement container)
        {
            Button refreshBtn = CreateActionButton(
                "刷新检测状态",
                primary: false,
                () =>
                {
                    RebuildMainWorkspace(animateEntrance: false);
                    ShowToast("已刷新宿主工程 AI 技能包安装状态", ZMUIKitBannerTone.Accent);
                },
                ZMUIKitIconKind.Refresh,
                small: true);

            container.Add(CreatePageHeader(
                "迁移与 AI 技能",
                "官方全功能交互示例一键导入、存量 UGUI / TMP 工程无损原地 YAML 升级与跨平台 AI Agent 技能包同步",
                refreshBtn));

            // =========================================================================
            // Top Section: Official Interactive Demo & UPM Samples One-Click Importer
            // =========================================================================
            container.Add(BuildOfficialDemoSamplesCard());

            // =========================================================================
            // Upper Section: Native UI Toolkit In-Place YAML Migration Wizard
            // =========================================================================
            Button popoutMigrationBtn = CreateActionButton(
                "弹出独立迁移窗",
                primary: false,
                () => ZMUIKitMigrationWindow.OpenWindow(),
                ZMUIKitIconKind.External,
                small: true,
                elementName: "zmuikit-popout-migration-btn");

            var migrationCard = CreateCard(
                "无损迁移向导 (In-Place YAML Migration)",
                "直接替换 Prefab / Scene YAML 中的 m_Script GUID，100% 保留原有 fileID、外部脚本引用与 Button.onClick 持久化事件",
                popoutMigrationBtn);

            migrationCard.name = "zmuikit-migration-panel";

            // Scope controls
            migrationCard.Add(CreateToggleSettingRow(
                "仅迁移 Project 中当前选中的预制体 / 场景",
                "开启后直接处理 Selection.objects；关闭后按下方指定目录扫描",
                m_MigrationUseSelection,
                "mig.useSelection",
                v =>
                {
                    m_MigrationUseSelection = v;
                    RebuildMainWorkspace(animateEntrance: false);
                }));

            if (!m_MigrationUseSelection)
            {
                VisualElement folderWrap = CreatePathBrowseRow(
                    m_MigrationTargetFolder,
                    v => m_MigrationTargetFolder = v,
                    () =>
                    {
                        string picked = EditorUtility.OpenFolderPanel("选择迁移扫描目录", Application.dataPath, string.Empty);
                        if (string.IsNullOrEmpty(picked)) return null;
                        string norm = picked.Replace('\\', '/');
                        string dataPath = Application.dataPath.Replace('\\', '/');
                        return norm.StartsWith(dataPath) ? "Assets" + norm.Substring(dataPath.Length) : null;
                    },
                    fieldName: "zmuikit-migration-folder-field",
                    browseBtnName: "zmuikit-migration-folder-browse-btn");

                migrationCard.Add(CreateSettingRow("目标扫描目录 (Assets/...)", "递归扫描该目录下的 .prefab（及可选 .unity）资产", folderWrap));

                migrationCard.Add(CreateToggleSettingRow(
                    "包含场景文件 (.unity)",
                    "勾选后同步扫描并升级场景内的 UGUI / TMP 组件",
                    m_MigrationIncludeScenes,
                    "mig.includeScenes",
                    v => m_MigrationIncludeScenes = v));
            }

            // 2-column grid of 6 component upgrade toggles
            migrationCard.Add(new Label("组件无损升级映射 (Component Upgrades)")
            {
                style = { fontSize = 12, color = ZMUIKitEditorStyle.TextSecondary, unityFontStyleAndWeight = FontStyle.Bold, marginTop = 10, marginBottom = 8 }
            });

            var optRow1 = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 8 } };
            optRow1.Add(CreateMigrationOptionTile("TextMeshProUGUI → ZMText", "无损 YAML GUID 替换", m_MigrationOptions.UpgradeTmpText, "mig.tmp", v => m_MigrationOptions.UpgradeTmpText = v, marginRight: 8));
            optRow1.Add(CreateMigrationOptionTile("UnityEngine.UI.Button → ZMButton", "保留 100% onClick 事件", m_MigrationOptions.UpgradeButton, "mig.btn", v => m_MigrationOptions.UpgradeButton = v, marginRight: 0));
            migrationCard.Add(optRow1);

            var optRow2 = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 8 } };
            optRow2.Add(CreateMigrationOptionTile("UnityEngine.UI.Image → ZMImage", "保留 Sprite/颜色与引用", m_MigrationOptions.UpgradeImage, "mig.img", v => m_MigrationOptions.UpgradeImage = v, marginRight: 8));
            optRow2.Add(CreateMigrationOptionTile("UnityEngine.UI.RawImage → ZMRawImage", "保留 Texture 与 UV 矩形", m_MigrationOptions.UpgradeRawImage, "mig.raw", v => m_MigrationOptions.UpgradeRawImage = v, marginRight: 0));
            migrationCard.Add(optRow2);

            var optRow3 = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 12 } };
            optRow3.Add(CreateMigrationOptionTile("TMP_InputField → ZMInput", "无损升级安全限长输入框", m_MigrationOptions.UpgradeTmpInputField, "mig.inp", v => m_MigrationOptions.UpgradeTmpInputField = v, marginRight: 8));
            optRow3.Add(CreateMigrationOptionTile("Legacy UGUI Text → ZMText", "仅限 Prefab 字段安全拷贝", m_MigrationOptions.ConvertLegacyUguiText, "mig.legacy", v => m_MigrationOptions.ConvertLegacyUguiText = v, marginRight: 0));
            migrationCard.Add(optRow3);

            // Migration CTA buttons
            var migActions = new VisualElement();
            migActions.AddToClassList("zmui-row");

            Button dryRunBtn = CreateActionButton(
                "Dry-Run 扫描预览",
                primary: false,
                () => ExecuteMigrationBatch(dryRun: true),
                ZMUIKitIconKind.Refresh,
                small: false,
                elementName: "zmuikit-migration-dryrun-btn");
            dryRunBtn.style.marginRight = 10;
            dryRunBtn.style.flexGrow = 1;
            migActions.Add(dryRunBtn);

            Button execBtn = CreateActionButton(
                "执行原地无损迁移 (In-Place)",
                primary: true,
                () =>
                {
                    if (EditorUtility.DisplayDialog(
                        "Confirm ZMUIKit Migration",
                        "This will upgrade matched Prefabs/Scenes in-place. Make sure your project is under Git version control before proceeding.",
                        "Migrate Now",
                        "Cancel"))
                    {
                        ExecuteMigrationBatch(dryRun: false);
                    }
                },
                ZMUIKitIconKind.Migration,
                small: false,
                elementName: "zmuikit-migration-execute-btn");
            execBtn.style.flexGrow = 1;
            migActions.Add(execBtn);
            migrationCard.Add(migActions);

            if (!string.IsNullOrEmpty(m_MigrationStatusMessage))
            {
                var stBanner = CreateAlertBanner(m_MigrationStatusMessage, m_MigrationStatusTone,
                    m_MigrationStatusTone == ZMUIKitBannerTone.Success ? ZMUIKitIconKind.ShieldCheck : ZMUIKitIconKind.InfoCircle);
                stBanner.style.marginTop = 10;
                stBanner.style.marginBottom = 0;
                migrationCard.Add(stBanner);
            }

            // Matched assets preview list
            int matchedShown = 0;
            for (int i = 0; i < m_MigrationReports.Count; i++)
            {
                if (m_MigrationReports[i].TotalMatched > 0) matchedShown++;
            }

            if (matchedShown > 0)
            {
                var repList = new VisualElement { style = { marginTop = 10 } };
                repList.AddToClassList("zmui-list-container");

                int idx = 0;
                for (int i = 0; i < m_MigrationReports.Count; i++)
                {
                    ZMMigrationAssetReport rep = m_MigrationReports[i];
                    if (rep.TotalMatched == 0) continue;

                    var row = new VisualElement();
                    row.AddToClassList("zmui-list-row");
                    if ((idx & 1) == 1) row.AddToClassList("zmui-list-row-alt");
                    if (idx == matchedShown - 1) row.AddToClassList("zmui-list-row-last");

                    var left = new VisualElement { style = { flexGrow = 1, flexShrink = 1, flexBasis = 0, minWidth = 0, marginRight = 10 } };
                    left.Add(new Label(rep.AssetPath)
                    {
                        style = { fontSize = 11, color = ZMUIKitEditorStyle.TextLight, unityFontStyleAndWeight = FontStyle.Bold }
                    });
                    left.Add(new Label($"TMP:{rep.TmpTextCount} · Btn:{rep.ButtonCount} · Img:{rep.ImageCount} · Raw:{rep.RawImageCount} · Input:{rep.TmpInputCount} · LegacyText:{rep.LegacyTextCount}")
                    {
                        style = { fontSize = 11, color = ZMUIKitEditorStyle.TextMuted, marginTop = 2 }
                    });
                    row.Add(left);

                    string assetPath = rep.AssetPath;
                    var pingBtn = new Button(() =>
                    {
                        Object obj = AssetDatabase.LoadAssetAtPath<Object>(assetPath);
                        if (obj != null) EditorGUIUtility.PingObject(obj);
                    }) { text = "定位" };
                    pingBtn.AddToClassList("zmui-btn-mini");
                    row.Add(pingBtn);

                    repList.Add(row);
                    idx++;
                }

                migrationCard.Add(repList);
            }

            container.Add(migrationCard);

            // =========================================================================
            // Lower Section: AI Rules & Skill Automatic Lossless Synchronizer
            // =========================================================================
            ZMAISkillProjectStatus aiStatus = ZMAISkillInstaller.GetProjectAiSyncStatus(targetProjectRoot: null);

            string skillBadgeText;
            string skillBadgeClass;
            if (aiStatus.DisabledByEnvironment)
            {
                skillBadgeText = "环境变量已禁用自动同步";
                skillBadgeClass = "zmui-badge-amber";
            }
            else if (aiStatus.IsFullyDeployed && aiStatus.IsUpToDate)
            {
                skillBadgeText = "已同步 (最新)";
                skillBadgeClass = "zmui-badge-green";
            }
            else if (aiStatus.IsFullyDeployed || aiStatus.IsPartiallyDeployed)
            {
                skillBadgeText = aiStatus.IsFullyDeployed ? "发现新版本待同步" : "部分已部署";
                skillBadgeClass = "zmui-badge-amber";
            }
            else
            {
                skillBadgeText = "未部署";
                skillBadgeClass = "zmui-badge-muted";
            }

            var skillBadge = new Label(skillBadgeText) { name = "zmuikit-skill-status-badge" };
            skillBadge.AddToClassList(skillBadgeClass);

            var skillCard = CreateCard(
                "AI 规范与技能自动同步 (AI Rules & Skill Sync)",
                "首次通过 UPM 导入或包升级时，自动无损同步双端 Skills 与 AGENTS.md 受管区块（绝不覆盖宿主自有规则）",
                skillBadge);

            skillCard.Add(CreateToggleSettingRow(
                "导入 / 升级时自动同步 AI 规范",
                "基于 .zm-skill-stamp SHA-256 指纹 <0.2ms 快速短路（0 写入/0 日志）；支持 ZM_DISABLE_AUTO_SKILL_INSTALL=1 只读 CI 开关",
                aiStatus.AutoSyncEnabled,
                "skill.autoSync",
                v =>
                {
                    ZMAISkillInstaller.SetAutoSyncEnabled(v, targetProjectRoot: null);
                    ShowToast(v ? "已开启导入 / 升级时自动同步 AI 规范" : "已关闭自动同步（仍可随时点击下方按钮手动同步）",
                        ZMUIKitBannerTone.Accent);
                },
                isLast: false,
                switchName: "zmuikit-skill-autosync-switch"));

            var targetsRow1 = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 10, marginBottom = 8 } };
            targetsRow1.Add(BuildSkillTargetStatusTile(
                ".agents/skills/zmuikit/SKILL.md",
                aiStatus.AgentsInstalled,
                aiStatus.AgentsSkillFilePath,
                installedHint: "已检测到 SKILL.md",
                missingHint: "尚未部署",
                marginRight: 10,
                elementName: "zmuikit-skill-agents-tile"));
            targetsRow1.Add(BuildSkillTargetStatusTile(
                ".claude/skills/zmuikit/SKILL.md",
                aiStatus.ClaudeInstalled,
                aiStatus.ClaudeSkillFilePath,
                installedHint: "已检测到 SKILL.md",
                missingHint: "尚未部署",
                marginRight: 0,
                elementName: "zmuikit-skill-claude-tile"));
            skillCard.Add(targetsRow1);

            var targetsRow2 = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 12 } };
            targetsRow2.Add(BuildSkillTargetStatusTile(
                "AGENTS.md (受管区块 <!-- ZMUIKIT-AI-RULES -->)",
                aiStatus.AgentsMdInjected,
                aiStatus.AgentsMdPath,
                installedHint: "已无损合并 ZMUIKIT 受管区块",
                missingHint: "尚未注入受管区块",
                marginRight: 0,
                elementName: "zmuikit-skill-agentsmd-tile"));
            skillCard.Add(targetsRow2);

            var actionRow = new VisualElement();
            actionRow.AddToClassList("zmui-row");

            Button installBtn = CreateActionButton(
                "立即同步 / 更新",
                primary: true,
                () =>
                {
                    ZMAISkillInstallResult res = ZMAISkillInstaller.InstallSkillToProject(targetProjectRoot: null, interactive: false);
                    RebuildMainWorkspace(animateEntrance: false);
                    if (res.Success)
                    {
                        ShowToast($"AI 规范同步成功：已写入 {res.CopiedFileCount} 个技能文件并无损更新 AGENTS.md 受管区块", ZMUIKitBannerTone.Success);
                    }
                    else
                    {
                        ShowToast("AI 规范同步失败：" + res.ErrorMessage, ZMUIKitBannerTone.Danger);
                    }
                },
                ZMUIKitIconKind.Sparkle,
                small: false,
                elementName: "zmuikit-install-skill-btn");
            installBtn.style.marginRight = 8;
            actionRow.Add(installBtn);

            Button uninstallBtn = CreateActionButton(
                "移除已注入规范",
                primary: false,
                () =>
                {
                    ZMAISkillUninstallResult res = ZMAISkillInstaller.UninstallFromProject(targetProjectRoot: null, interactive: false);
                    RebuildMainWorkspace(animateEntrance: false);
                    if (res.Success)
                    {
                        ShowToast("已无损移除 ZMUIKit 技能目录与 AGENTS.md 受管区块（宿主自有规则已保留）", ZMUIKitBannerTone.Accent);
                    }
                    else
                    {
                        ShowToast("移除 AI 规范失败：" + res.ErrorMessage, ZMUIKitBannerTone.Danger);
                    }
                },
                ZMUIKitIconKind.SlashOff,
                small: false,
                elementName: "zmuikit-uninstall-skill-btn",
                danger: true);
            actionRow.Add(uninstallBtn);
            skillCard.Add(actionRow);

            string resolvedSourceDisplay = string.IsNullOrEmpty(aiStatus.SourceDir)
                ? "未定位到 Skills~/zmuikit"
                : aiStatus.SourceDir.Replace('\\', '/');
            string fpDisplay = string.IsNullOrEmpty(aiStatus.CurrentFingerprint) ? "-" : aiStatus.CurrentFingerprint;
            string syncedFpDisplay = string.IsNullOrEmpty(aiStatus.LastSyncedFingerprint) ? "尚未记录" : aiStatus.LastSyncedFingerprint;

            skillCard.Add(new Label($"源目录：{resolvedSourceDisplay}\n包指纹：{fpDisplay}  ·  上次同步：{syncedFpDisplay}")
            {
                name = "zmuikit-skill-meta-label",
                style =
                {
                    fontSize = 11,
                    color = ZMUIKitEditorStyle.TextMuted,
                    whiteSpace = WhiteSpace.Normal,
                    marginTop = 8
                }
            });

            var compBanner = CreateAlertBanner(
                $"内置 {CommercialComponentCount} 项商业组件：ZMText · ZMImage · ZMRawImage · ZMButton · ZMEmojiButton · ZMInput · ZMToggle · ZMDropdown · ZMSlider · ZMProgressBar · ZMEmptyRaycast · ZMTabGroup · ZMLoopScrollView · ZMMarquee · ZMPolygonImage · ZMEmojiPicker · ZMGuideMask · ZMRedDot · ZMSafeArea · ZMTooltip · ZMToast · ZMNavigationGroup（右键 GameObject -> ZMUIKit/ 一键成品创建）",
                ZMUIKitBannerTone.Accent,
                ZMUIKitIconKind.Components);
            compBanner.style.marginTop = 12;
            compBanner.style.marginBottom = 0;
            skillCard.Add(compBanner);

            container.Add(skillCard);
        }

        private VisualElement CreateMigrationOptionTile(
            string title,
            string desc,
            bool value,
            string motionKey,
            System.Action<bool> onChanged,
            float marginRight)
        {
            var box = new VisualElement
            {
                style = { flexGrow = 1, flexBasis = 0, marginRight = marginRight }
            };
            box.AddToClassList("zmui-subbox");
            box.AddToClassList("zmui-row-between");

            var textCol = new VisualElement { style = { flexShrink = 1, marginRight = 10 } };
            textCol.Add(new Label(title) { style = { fontSize = 12, unityFontStyleAndWeight = FontStyle.Bold, color = ZMUIKitEditorStyle.TextLight } });
            textCol.Add(new Label(desc) { style = { fontSize = 11, color = ZMUIKitEditorStyle.TextMuted, marginTop = 2 } });
            box.Add(textCol);

            box.Add(CreateAnimatedSwitch(value, motionKey, onChanged));
            return box;
        }

        private void ExecuteMigrationBatch(bool dryRun)
        {
            List<string> paths = GatherMigrationAssetPaths();
            m_MigrationReports.Clear();

            int affectedAssets = 0;
            int totalComponents = 0;

            try
            {
                for (int i = 0; i < paths.Count; i++)
                {
                    EditorUtility.DisplayProgressBar(
                        dryRun ? "ZMUIKit Dry-Run Scan" : "ZMUIKit Lossless Migration",
                        paths[i],
                        (i + 1f) / Mathf.Max(1, paths.Count));

                    ZMMigrationAssetReport rep = ZMUIKitMigrator.MigrateAssetFile(paths[i], m_MigrationOptions, dryRun);
                    m_MigrationReports.Add(rep);
                    if (rep.TotalMatched > 0)
                    {
                        affectedAssets++;
                        totalComponents += rep.TotalMatched;
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            if (!dryRun)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            m_MigrationStatusMessage = dryRun
                ? $"Dry-Run 扫描完成：共扫描 {paths.Count} 个资产，在 {affectedAssets} 个资产中发现 {totalComponents} 个可无损升级组件。"
                : $"原地无损迁移完成：已在 {affectedAssets} 个资产中成功升级 {totalComponents} 个组件。";
            m_MigrationStatusTone = dryRun ? ZMUIKitBannerTone.Accent : ZMUIKitBannerTone.Success;

            RebuildMainWorkspace(animateEntrance: false);
            ShowToast(m_MigrationStatusMessage, m_MigrationStatusTone);
        }

        private List<string> GatherMigrationAssetPaths()
        {
            if (!m_MigrationUseSelection)
            {
                return ZMUIKitMigrator.CollectTargetAssetPaths(m_MigrationTargetFolder, m_MigrationIncludeScenes);
            }

            var paths = new List<string>(Selection.objects.Length);
            for (int i = 0; i < Selection.objects.Length; i++)
            {
                string path = AssetDatabase.GetAssetPath(Selection.objects[i]);
                if (string.IsNullOrEmpty(path)) continue;

                if (AssetDatabase.IsValidFolder(path))
                {
                    paths.AddRange(ZMUIKitMigrator.CollectTargetAssetPaths(path, m_MigrationIncludeScenes));
                }
                else
                {
                    paths.Add(path);
                }
            }
            return paths;
        }

        private static VisualElement BuildSkillTargetStatusTile(
            string displayPath,
            bool installed,
            string fullPath,
            string installedHint,
            string missingHint,
            float marginRight,
            string elementName)
        {
            var box = new VisualElement
            {
                name = elementName,
                tooltip = fullPath,
                style = { flexGrow = 1, flexBasis = 0, minWidth = 0, overflow = Overflow.Hidden, marginRight = marginRight }
            };
            box.AddToClassList("zmui-subbox");
            box.AddToClassList("zmui-row-between");

            var left = new VisualElement { style = { flexGrow = 1, flexShrink = 1, minWidth = 0, marginRight = 8 } };
            left.AddToClassList("zmui-row");

            var iconBadge = new VisualElement();
            iconBadge.AddToClassList(installed ? "zmui-health-badge-ok" : "zmui-health-badge-warn");
            iconBadge.Add(new ZMUIKitVectorIcon(
                installed ? ZMUIKitIconKind.Check : ZMUIKitIconKind.Alert,
                installed ? ZMUIKitEditorStyle.TextGreen : ZMUIKitEditorStyle.TextAmber,
                11f,
                1.8f));
            left.Add(iconBadge);

            var textCol = new VisualElement { style = { flexGrow = 1, flexShrink = 1, minWidth = 0 } };
            textCol.Add(new Label(displayPath)
            {
                style = { fontSize = 12, unityFontStyleAndWeight = FontStyle.Bold, color = ZMUIKitEditorStyle.TextLight, whiteSpace = WhiteSpace.Normal }
            });
            textCol.Add(new Label(installed ? installedHint : missingHint)
            {
                style = { fontSize = 11, color = installed ? ZMUIKitEditorStyle.TextGreen : ZMUIKitEditorStyle.TextAmber, marginTop = 2, whiteSpace = WhiteSpace.Normal }
            });
            left.Add(textCol);

            box.Add(left);

            var statusPill = new Label(installed ? "就绪" : "待安装");
            statusPill.AddToClassList(installed ? "zmui-badge-green" : "zmui-badge-amber");
            statusPill.style.flexShrink = 0;
            box.Add(statusPill);

            return box;
        }

        private VisualElement BuildOfficialDemoSamplesCard()
        {
            List<ZMSampleDescriptor> officialSamples = ZMUIKitSampleManager.GetOfficialSamples();
            bool hasPrimary = ZMUIKitSampleManager.TryGetPrimaryDemoSample(out ZMSampleDescriptor primarySample);
            string availableScenePath = ZMUIKitSampleManager.FindAvailableDemoSceneAssetPath(out bool sceneFromSample);
            bool hasReadyScene = !string.IsNullOrEmpty(availableScenePath);
            bool isPrimaryImported = hasPrimary && primarySample.IsImported;

            string badgeText;
            string badgeClass;
            if (isPrimaryImported)
            {
                badgeText = "已导入 Demo Sample";
                badgeClass = "zmui-badge-green";
            }
            else if (hasReadyScene)
            {
                badgeText = "本仓 Demo 就绪";
                badgeClass = "zmui-badge-accent";
            }
            else
            {
                badgeText = "未导入";
                badgeClass = "zmui-badge-muted";
            }

            var statusBadge = new Label(badgeText) { name = "zmuikit-demo-status-badge" };
            statusBadge.AddToClassList(badgeClass);

            var card = CreateCard(
                "官方交互式示例 Demo (UPM Samples)",
                "一键导入全功能 3-Tab 商业交互演示工程（覆盖全部 22+ 组件、软键盘避让、刘海屏抠洞、Emoji 选择器与阿语混排，无需 TMP Essential Resources）",
                statusBadge);
            card.name = "zmuikit-demo-samples-card";

            // Highlight tile for the primary 3-Tab Showcase Demo
            var primaryTile = new VisualElement
            {
                name = "zmuikit-demo-primary-tile",
                style = { marginBottom = 10, overflow = Overflow.Hidden }
            };
            primaryTile.AddToClassList("zmui-subbox");
            primaryTile.AddToClassList("zmui-row-between");

            var leftCol = new VisualElement { style = { flexGrow = 1, flexShrink = 1, minWidth = 0, marginRight = 10 } };
            leftCol.AddToClassList("zmui-row");

            var iconBadge = new VisualElement();
            iconBadge.AddToClassList(hasReadyScene ? "zmui-health-badge-ok" : "zmui-health-badge-warn");
            iconBadge.Add(new ZMUIKitVectorIcon(
                hasReadyScene ? ZMUIKitIconKind.Check : ZMUIKitIconKind.Sparkle,
                hasReadyScene ? ZMUIKitEditorStyle.TextGreen : ZMUIKitEditorStyle.TextAmber,
                11f,
                1.8f));
            leftCol.Add(iconBadge);

            var textCol = new VisualElement { style = { flexGrow = 1, flexShrink = 1, minWidth = 0 } };
            string primaryTitle = hasPrimary
                ? primarySample.DisplayName
                : "01 - Full 3-Tab Interactive Demo";
            textCol.Add(new Label(primaryTitle)
            {
                style =
                {
                    fontSize = 12,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    color = ZMUIKitEditorStyle.TextLight,
                    whiteSpace = WhiteSpace.Normal
                }
            });

            string primaryHint;
            if (sceneFromSample && hasReadyScene)
            {
                primaryHint = $"已导入至工程 · 场景路径：{availableScenePath}";
            }
            else if (hasReadyScene)
            {
                primaryHint = $"检测到本仓开发示例场景：{availableScenePath}（也可一键导入独立 UPM Sample 验证）";
            }
            else
            {
                primaryHint = "点击下方「一键导入完整 Demo」即可导入至 Assets/Samples/ZMUIKit/ 并直接打开运行";
            }

            textCol.Add(new Label(primaryHint)
            {
                name = "zmuikit-demo-scene-hint",
                style =
                {
                    fontSize = 11,
                    color = hasReadyScene ? ZMUIKitEditorStyle.TextGreen : ZMUIKitEditorStyle.TextMuted,
                    marginTop = 2,
                    whiteSpace = WhiteSpace.Normal
                }
            });
            leftCol.Add(textCol);
            primaryTile.Add(leftCol);

            var primaryPill = new Label(isPrimaryImported ? "已导入" : (hasReadyScene ? "可直开" : "推荐导入"));
            primaryPill.AddToClassList(isPrimaryImported ? "zmui-badge-green" : "zmui-badge-accent");
            primaryPill.style.flexShrink = 0;
            primaryTile.Add(primaryPill);
            card.Add(primaryTile);

            // Action buttons row: One-click Import + Open Demo Scene
            var btnRow = new VisualElement();
            btnRow.AddToClassList("zmui-row");

            Button importBtn = CreateActionButton(
                isPrimaryImported ? "重新导入完整 Demo" : "一键导入完整 Demo",
                primary: !hasReadyScene || !isPrimaryImported,
                () =>
                {
                    bool ok = ZMUIKitSampleManager.ImportPrimaryDemoSample(
                        overwriteIfImported: isPrimaryImported,
                        out string importedScenePath,
                        out string msg);
                    RebuildMainWorkspace(animateEntrance: false);
                    ShowToast(msg, ok ? ZMUIKitBannerTone.Success : ZMUIKitBannerTone.Danger);
                    if (ok && !string.IsNullOrEmpty(importedScenePath))
                    {
                        Object sceneAsset = AssetDatabase.LoadAssetAtPath<Object>(importedScenePath);
                        if (sceneAsset != null) EditorGUIUtility.PingObject(sceneAsset);
                    }
                },
                ZMUIKitIconKind.Sparkle,
                small: false,
                elementName: "zmuikit-demo-import-btn");
            importBtn.style.marginRight = 10;
            importBtn.style.flexGrow = 1;
            btnRow.Add(importBtn);

            Button openBtn = CreateActionButton(
                "打开 Demo 场景",
                primary: hasReadyScene,
                () =>
                {
                    bool ok = ZMUIKitSampleManager.OpenDemoScene(out _, out string msg);
                    ShowToast(msg, ok ? ZMUIKitBannerTone.Success : ZMUIKitBannerTone.Warning);
                },
                ZMUIKitIconKind.External,
                small: false,
                elementName: "zmuikit-demo-open-btn");
            openBtn.style.flexGrow = 1;
            openBtn.SetEnabled(hasReadyScene);
            btnRow.Add(openBtn);
            card.Add(btnRow);

            // Official UPM Samples catalog list (from Sample.FindByPackage("com.zm.uikit", null))
            if (officialSamples.Count > 0)
            {
                var sampleList = new VisualElement
                {
                    name = "zmuikit-demo-samples-list",
                    style = { marginTop = 10 }
                };
                sampleList.AddToClassList("zmui-list-container");

                for (int i = 0; i < officialSamples.Count; i++)
                {
                    ZMSampleDescriptor s = officialSamples[i];
                    var row = new VisualElement();
                    row.AddToClassList("zmui-list-row");
                    if ((i & 1) == 1) row.AddToClassList("zmui-list-row-alt");
                    if (i == officialSamples.Count - 1) row.AddToClassList("zmui-list-row-last");

                    var infoCol = new VisualElement { style = { flexGrow = 1, flexShrink = 1, flexBasis = 0, minWidth = 0, marginRight = 10 } };
                    infoCol.Add(new Label(s.IsPrimaryDemo ? $"{s.DisplayName}  ★ 首推" : s.DisplayName)
                    {
                        style =
                        {
                            fontSize = 11,
                            color = s.IsPrimaryDemo ? ZMUIKitEditorStyle.AccentTextColor : ZMUIKitEditorStyle.TextLight,
                            unityFontStyleAndWeight = FontStyle.Bold,
                            whiteSpace = WhiteSpace.Normal
                        }
                    });
                    if (!string.IsNullOrEmpty(s.Description))
                    {
                        infoCol.Add(new Label(s.Description)
                        {
                            style =
                            {
                                fontSize = 11,
                                color = ZMUIKitEditorStyle.TextMuted,
                                marginTop = 2,
                                whiteSpace = WhiteSpace.Normal
                            }
                        });
                    }
                    row.Add(infoCol);

                    var stateBadge = new Label(s.IsImported ? "已导入" : "包内可用");
                    stateBadge.AddToClassList(s.IsImported ? "zmui-badge-green" : "zmui-badge-muted");
                    stateBadge.style.flexShrink = 0;
                    row.Add(stateBadge);

                    sampleList.Add(row);
                }

                card.Add(sampleList);
            }

            return card;
        }
    }
}
