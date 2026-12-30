using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace ZM.UIKit.Editor
{
    /// <summary>
    /// Outcome status returned by <see cref="ZMAISkillInstaller.TryAutoInstall"/> and
    /// <see cref="ZMAISkillInstaller.InstallSkillToProject"/>.
    /// </summary>
    public enum ZMAISkillSyncStatus
    {
        Installed = 0,
        Updated = 1,
        UpToDate = 2,
        Disabled = 3,
        Failed = 4
    }

    public sealed class ZMAISkillInstallResult
    {
        public bool Success;
        public ZMAISkillSyncStatus Status;
        public string Stamp = string.Empty;
        public string SourceDir;
        public string[] InstalledTargets = Array.Empty<string>();
        public int CopiedFileCount;
        public int DeletedStaleFileCount;
        public int RemovedFileCount;
        public string AgentsMarkdownPath;
        public bool AgentsMarkdownUpdated;
        public string SyncFingerprint = string.Empty;
        public bool SkippedUpToDate;
        public string ErrorMessage;
    }

    public sealed class ZMAISkillUninstallResult
    {
        public bool Success;
        public string[] RemovedTargets = Array.Empty<string>();
        public string AgentsMarkdownPath;
        public bool AgentsMarkdownUpdated;
        public bool AgentsMarkdownDeleted;
        public string ErrorMessage;
    }

    /// <summary>
    /// Detailed project-level AI rules &amp; skills deployment status snapshot used by
    /// <see cref="ZMUIKitWindow"/> Control Center and diagnostics tests.
    /// </summary>
    public sealed class ZMAISkillProjectStatus
    {
        public bool AgentsInstalled;
        public bool ClaudeInstalled;
        public bool AgentsMdInjected;
        public string AgentsSkillFilePath;
        public string ClaudeSkillFilePath;
        public string AgentsMdPath;
        public string SourceDir;
        public string CurrentFingerprint;
        public string LastSyncedFingerprint;
        public bool AutoSyncEnabled;
        public bool DisabledByEnvironment;
        public bool IsUpToDate;
        public bool IsSelfSdkRepository;

        public bool IsFullyDeployed => AgentsInstalled && ClaudeInstalled && AgentsMdInjected;
        public bool IsPartiallyDeployed => !IsFullyDeployed && (AgentsInstalled || ClaudeInstalled || AgentsMdInjected);
    }

    /// <summary>
    /// Persistent editor-only AI sync configuration stored at <c>ProjectSettings/ZMUIKitEditorSettings.json</c>
    /// (never included in player builds).
    /// </summary>
    [Serializable]
    internal sealed class ZMUIKitEditorAiSettings
    {
        internal const int CurrentSchemaVersion = 1;
        internal const string RelativeSettingsPath = "ProjectSettings/ZMUIKitEditorSettings.json";

        public int schemaVersion = CurrentSchemaVersion;
        public bool autoSyncAiRulesOnImport = true;
        public string lastSyncedAiRulesFingerprint = string.Empty;

        internal static string GetSettingsFullPath(string projectRoot)
        {
            string root = !string.IsNullOrWhiteSpace(projectRoot)
                ? Path.GetFullPath(projectRoot)
                : Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return Path.GetFullPath(Path.Combine(root, RelativeSettingsPath));
        }

        internal static ZMUIKitEditorAiSettings LoadOrDefault(string projectRoot = null)
        {
            string fullPath = GetSettingsFullPath(projectRoot);
            if (!File.Exists(fullPath))
            {
                return new ZMUIKitEditorAiSettings();
            }

            try
            {
                string json = File.ReadAllText(fullPath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return new ZMUIKitEditorAiSettings();
                }

                ZMUIKitEditorAiSettings loaded = JsonUtility.FromJson<ZMUIKitEditorAiSettings>(json);
                if (loaded == null || loaded.schemaVersion <= 0)
                {
                    return new ZMUIKitEditorAiSettings();
                }

                loaded.lastSyncedAiRulesFingerprint = loaded.lastSyncedAiRulesFingerprint ?? string.Empty;
                return loaded;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ZMUIKit] 编辑器 AI 同步配置文件解析失败，已安全回退默认值（{ex.GetType().Name}）。");
                return new ZMUIKitEditorAiSettings();
            }
        }

        internal bool Save(string projectRoot = null)
        {
            string fullPath = GetSettingsFullPath(projectRoot);
            try
            {
                string dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                schemaVersion = CurrentSchemaVersion;
                string json = JsonUtility.ToJson(this, true);
                File.WriteAllText(fullPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ZMUIKit] 保存编辑器 AI 同步配置失败：{ex.Message}");
                return false;
            }
        }
    }

    /// <summary>
    /// Automatic silent &amp; on-demand lossless AI rule / skill synchronizer for <c>com.zm.uikit</c>:
    /// - Automatically deploys <c>Skills~/zmuikit/</c> into <c>.agents/skills/zmuikit/</c> and <c>.claude/skills/zmuikit/</c>,
    ///   writes deterministic <c>.zm-skill-stamp</c> (<c>&lt;version&gt;:&lt;16-hex SHA-256&gt;</c>), and losslessly merges
    ///   a managed section into <c>AGENTS.md</c> (<c>&lt;!-- ZMUIKIT-AI-RULES:BEGIN/END --&gt;</c>) on UPM import or upgrade;
    /// - Pure <c>System.IO</c> without calling <c>AssetDatabase.Refresh()</c>; short-circuits in &lt;0.2ms with 0 disk writes
    ///   and 0 logs when stamps, skill files, and managed <c>AGENTS.md</c> block are already intact and up to date;
    /// - Respects <c>ZM_DISABLE_AUTO_SKILL_INSTALL</c> env var, <see cref="AutoInstallAISkill"/> (<c>EditorPrefs</c>),
    ///   <c>ProjectSettings/ZMUIKitEditorSettings.json</c>, <c>Application.isBatchMode</c>, and self-SDK repo guard;
    /// - Provides lossless uninstall that cleanly removes only ZMUIKit files and its managed <c>AGENTS.md</c> block.
    /// </summary>
    public static class ZMAISkillInstaller
    {
        public const string SkillFolderName = "zmuikit";
        public const string StampFileName = ".zm-skill-stamp";
        public const string DisableAutoInstallEnvVar = "ZM_DISABLE_AUTO_SKILL_INSTALL";
        public const string AutoInstallEditorPrefsKey = "ZMUIKit.AutoInstallAISkill";
        public const string ManagedBeginMarker = "<!-- ZMUIKIT-AI-RULES:BEGIN -->";
        public const string ManagedEndMarker = "<!-- ZMUIKIT-AI-RULES:END -->";
        public const string RelativeSettingsPath = ZMUIKitEditorAiSettings.RelativeSettingsPath;

        private const string DefaultCreatedHeader = "# Project AI Coding Rules (`AGENTS.md`)";
        private const string FallbackPackageVersion = "1.1.0";
        private const string InstallerScriptGuid = "1506e589084e94573a675a388c7d54ff";
        private static readonly Regex VersionRegex = new Regex("\"version\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.Compiled);
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        private static readonly byte[] ZeroByte = { 0 };
        private static readonly byte[] NewLineByte = { (byte)'\n' };

        /// <summary>
        /// Editor preference controlling whether importing/opening the project automatically syncs
        /// the bundled AI Skill &amp; AGENTS.md managed section. Defaults to <c>true</c>.
        /// </summary>
        public static bool AutoInstallAISkill
        {
            get => EditorPrefs.GetBool(AutoInstallEditorPrefsKey, true);
            set => EditorPrefs.SetBool(AutoInstallEditorPrefsKey, value);
        }

        /// <summary>
        /// Returns <c>true</c> when <c>ZM_DISABLE_AUTO_SKILL_INSTALL</c> is set to <c>"1"</c> or <c>"true"</c> (case-insensitive).
        /// </summary>
        public static bool IsDisabledByEnvironment()
        {
            string raw = Environment.GetEnvironmentVariable(DisableAutoInstallEnvVar);
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string trimmed = raw.Trim();
            return string.Equals(trimmed, "1", StringComparison.Ordinal)
                || string.Equals(trimmed, "true", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Automatic Editor load hook invoked on UPM package import, project open, and domain reload.
        /// Uses pure <c>System.IO</c> and never triggers <c>AssetDatabase.Refresh()</c>.
        /// Skips batchmode and the ZMUIKit self-SDK development repository; short-circuits in &lt;0.2ms
        /// with 0 disk writes and 0 console logs when already up to date.
        /// </summary>
        [InitializeOnLoadMethod]
        public static void AutoSyncOnEditorLoad()
        {
            if (Application.isBatchMode)
            {
                return;
            }

            try
            {
                string unityProjectRoot = GetUnityProjectRoot();
                if (string.IsNullOrEmpty(unityProjectRoot) || IsSelfSdkDevelopmentRepository(unityProjectRoot))
                {
                    return;
                }

                TryAutoInstall(projectRoot: unityProjectRoot, forceEnabled: null);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ZMUIKit] AI Skill auto-sync skipped: {ex.Message}");
            }
        }

        /// <summary>
        /// Attempts to automatically install or update the bundled AI Skill into
        /// <c>&lt;projectRoot&gt;/.agents/skills/zmuikit</c>, <c>&lt;projectRoot&gt;/.claude/skills/zmuikit</c>,
        /// and <c>&lt;projectRoot&gt;/AGENTS.md</c> using pure <c>System.IO</c> with SHA-256 fingerprint + missing-file verification.
        /// </summary>
        /// <param name="projectRoot">Target Unity project root directory; defaults to the current project root.</param>
        /// <param name="forceEnabled">
        /// Optional override for enablement: <c>null</c> respects <c>ZM_DISABLE_AUTO_SKILL_INSTALL</c>,
        /// <see cref="AutoInstallAISkill"/>, and per-project <c>ZMUIKitEditorSettings.json</c>;
        /// <c>true</c> forces auto-sync check; <c>false</c> returns <see cref="ZMAISkillSyncStatus.Disabled"/>.
        /// </param>
        public static ZMAISkillSyncStatus TryAutoInstall(string projectRoot = null, bool? forceEnabled = null)
        {
            string resolvedRoot = ResolveProjectRoot(projectRoot);
            bool enabled = forceEnabled.HasValue
                ? forceEnabled.Value
                : (!IsDisabledByEnvironment() && AutoInstallAISkill && GetAutoSyncEnabled(resolvedRoot));
            if (!enabled)
            {
                return ZMAISkillSyncStatus.Disabled;
            }

            string pkgRoot = ResolvePackageRootDirectory();
            ZMAISkillInstallResult res = SyncToProjectInternal(
                projectRoot: resolvedRoot,
                pkgRoot: pkgRoot,
                forceOverwrite: false,
                logAutoSync: true,
                interactive: false,
                persistFingerprint: true);

            return res.Status;
        }

        /// <summary>
        /// Attempts fingerprint-guarded automatic sync into <paramref name="targetProjectRoot"/>.
        /// Respects <c>ZM_DISABLE_AUTO_SKILL_INSTALL</c>, <c>autoSyncAiRulesOnImport</c>, skips batch mode
        /// and self-SDK repo unless overridden by tests, and performs zero disk writes when already synced and intact.
        /// </summary>
        public static ZMAISkillInstallResult TryAutoSyncForProject(
            string targetProjectRoot = null,
            string packageRootOverride = null,
            bool ignoreBatchMode = false,
            bool ignoreSelfRepoCheck = false)
        {
            var result = new ZMAISkillInstallResult();

            if (!ignoreBatchMode && Application.isBatchMode)
            {
                result.Success = true;
                result.Status = ZMAISkillSyncStatus.Disabled;
                result.SkippedUpToDate = true;
                return result;
            }

            string projectRoot = ResolveProjectRoot(targetProjectRoot);
            if (string.IsNullOrEmpty(projectRoot))
            {
                result.Success = false;
                result.Status = ZMAISkillSyncStatus.Failed;
                result.ErrorMessage = "无法解析目标 Unity 工程根目录。";
                return result;
            }

            if (!ignoreSelfRepoCheck && IsSelfSdkDevelopmentRepository(projectRoot))
            {
                result.Success = true;
                result.Status = ZMAISkillSyncStatus.Disabled;
                result.SkippedUpToDate = true;
                return result;
            }

            ZMUIKitEditorAiSettings settings = ZMUIKitEditorAiSettings.LoadOrDefault(projectRoot);
            if (IsDisabledByEnvironment() || !settings.autoSyncAiRulesOnImport)
            {
                result.Success = true;
                result.Status = ZMAISkillSyncStatus.Disabled;
                result.SkippedUpToDate = true;
                return result;
            }

            string pkgRoot = !string.IsNullOrWhiteSpace(packageRootOverride)
                ? Path.GetFullPath(packageRootOverride)
                : ResolvePackageRootDirectory();
            if (string.IsNullOrEmpty(pkgRoot))
            {
                result.Success = false;
                result.Status = ZMAISkillSyncStatus.Failed;
                result.ErrorMessage = "未定位到 com.zm.uikit 包目录。";
                return result;
            }

            return SyncToProjectInternal(
                projectRoot: projectRoot,
                pkgRoot: pkgRoot,
                forceOverwrite: false,
                logAutoSync: false,
                interactive: false,
                persistFingerprint: true);
        }

        /// <summary>
        /// Public static manual re-sync entry invoked from <c>ZM/ZMUIKit/控制中心 (Control Center) -&gt; 迁移与 AI 技能</c>
        /// and <c>Project Settings -&gt; ZMUIKit</c> (consolidated out of top menu bar to keep <c>ZM/ZMUIKit</c> clean).
        /// </summary>
        public static void InstallSkillMenu()
        {
            ZMAISkillInstallResult result = InstallSkillToProject(targetProjectRoot: null, interactive: true);
            if (result.Success)
            {
                Debug.Log($"[ZMUIKit] 已强制重同步 AI Skill ({result.Stamp}，写入 {result.CopiedFileCount} 个文件) 并无损同步 AGENTS.md 至：\n- " +
                    string.Join("\n- ", result.InstalledTargets));
            }
            else
            {
                Debug.LogError("[ZMUIKit] 强制重同步 AI Skill 失败：" + result.ErrorMessage);
            }
        }

        /// <summary>
        /// Force-syncs <c>Skills~/zmuikit/</c> from the <c>com.zm.uikit</c> package into
        /// <c>&lt;projectRoot&gt;/.agents/skills/zmuikit</c> and <c>&lt;projectRoot&gt;/.claude/skills/zmuikit</c>,
        /// cleans obsolete files, writes <c>.zm-skill-stamp</c>, losslessly merges the managed ZMUIKit section
        /// into <c>&lt;projectRoot&gt;/AGENTS.md</c>, and updates <c>ProjectSettings/ZMUIKitEditorSettings.json</c>.
        /// Always executes regardless of <see cref="AutoInstallAISkill"/> or <see cref="DisableAutoInstallEnvVar"/>.
        /// </summary>
        public static ZMAISkillInstallResult InstallSkillToProject(string targetProjectRoot = null, bool interactive = false)
        {
            return InstallSkillToProject(targetProjectRoot, packageRootOverride: null, interactive: interactive);
        }

        /// <summary>
        /// Overload allowing explicit package root override (for upgrade &amp; mirror-cleanup verification tests).
        /// </summary>
        public static ZMAISkillInstallResult InstallSkillToProject(
            string targetProjectRoot,
            string packageRootOverride,
            bool interactive = false)
        {
            string projectRoot = ResolveProjectRoot(targetProjectRoot);
            string pkgRoot = !string.IsNullOrWhiteSpace(packageRootOverride)
                ? Path.GetFullPath(packageRootOverride)
                : ResolvePackageRootDirectory();

            return SyncToProjectInternal(
                projectRoot: projectRoot,
                pkgRoot: pkgRoot,
                forceOverwrite: true,
                logAutoSync: false,
                interactive: interactive,
                persistFingerprint: true);
        }

        /// <summary>
        /// Losslessly uninstalls ZMUIKit AI Skills (<c>.agents/skills/zmuikit</c>, <c>.claude/skills/zmuikit</c>)
        /// and strips only the managed <c>ZMUIKIT-AI-RULES</c> block from <c>AGENTS.md</c>,
        /// preserving all host rules and sibling packages' managed blocks.
        /// </summary>
        public static ZMAISkillUninstallResult UninstallFromProject(string targetProjectRoot = null, bool interactive = false)
        {
            var result = new ZMAISkillUninstallResult();
            string projectRoot = ResolveProjectRoot(targetProjectRoot);
            if (string.IsNullOrEmpty(projectRoot) || !Directory.Exists(projectRoot))
            {
                result.Success = false;
                result.ErrorMessage = "目标工程根目录不存在。";
                if (interactive && !Application.isBatchMode)
                {
                    EditorUtility.DisplayDialog("ZMUIKit AI 规范卸载失败", result.ErrorMessage, "确定");
                }
                return result;
            }

            try
            {
                var removed = new List<string>(2);
                string agentsSkillsRoot = Path.Combine(projectRoot, ".agents", "skills");
                string claudeSkillsRoot = Path.Combine(projectRoot, ".claude", "skills");
                string agentsTarget = Path.GetFullPath(Path.Combine(agentsSkillsRoot, SkillFolderName));
                string claudeTarget = Path.GetFullPath(Path.Combine(claudeSkillsRoot, SkillFolderName));

                if (Directory.Exists(agentsTarget))
                {
                    DeleteDirectoryForce(agentsTarget);
                    removed.Add(agentsTarget.Replace('\\', '/'));
                }
                if (Directory.Exists(claudeTarget))
                {
                    DeleteDirectoryForce(claudeTarget);
                    removed.Add(claudeTarget.Replace('\\', '/'));
                }

                TryDeleteDirectoryIfEmpty(agentsSkillsRoot);
                TryDeleteDirectoryIfEmpty(Path.Combine(projectRoot, ".agents"));
                TryDeleteDirectoryIfEmpty(claudeSkillsRoot);
                TryDeleteDirectoryIfEmpty(Path.Combine(projectRoot, ".claude"));

                string agentsMdPath = Path.GetFullPath(Path.Combine(projectRoot, "AGENTS.md"));
                result.AgentsMarkdownPath = agentsMdPath.Replace('\\', '/');

                if (File.Exists(agentsMdPath))
                {
                    string existing = File.ReadAllText(agentsMdPath, Encoding.UTF8);
                    string stripped = StripManagedAgentsMarkdown(existing, out bool shouldDeleteFile);
                    if (shouldDeleteFile)
                    {
                        ClearReadOnlyIfExists(agentsMdPath);
                        File.Delete(agentsMdPath);
                        result.AgentsMarkdownUpdated = true;
                        result.AgentsMarkdownDeleted = true;
                    }
                    else if (!string.Equals(NormalizeLineEndings(existing), NormalizeLineEndings(stripped), StringComparison.Ordinal))
                    {
                        ClearReadOnlyIfExists(agentsMdPath);
                        File.WriteAllText(agentsMdPath, stripped, Utf8NoBom);
                        result.AgentsMarkdownUpdated = true;
                    }
                }

                string settingsPath = ZMUIKitEditorAiSettings.GetSettingsFullPath(projectRoot);
                if (File.Exists(settingsPath))
                {
                    ZMUIKitEditorAiSettings settings = ZMUIKitEditorAiSettings.LoadOrDefault(projectRoot);
                    if (!string.IsNullOrEmpty(settings.lastSyncedAiRulesFingerprint))
                    {
                        settings.lastSyncedAiRulesFingerprint = string.Empty;
                        settings.Save(projectRoot);
                    }
                }

                result.Success = true;
                result.RemovedTargets = removed.ToArray();

                if (interactive && !Application.isBatchMode)
                {
                    EditorUtility.DisplayDialog(
                        "ZMUIKit AI 规范已无损移除",
                        "已移除 ZMUIKit 的 .agents/.claude 技能目录与 AGENTS.md 受管区块（宿主原有规则及其他 ZM 包规范已完整保留）。",
                        "确定");
                }

                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
                if (interactive && !Application.isBatchMode)
                {
                    EditorUtility.DisplayDialog("ZMUIKit AI 规范卸载失败", ex.Message, "确定");
                }
                return result;
            }
        }

        public static bool GetAutoSyncEnabled(string targetProjectRoot = null)
        {
            string projectRoot = ResolveProjectRoot(targetProjectRoot);
            bool projectEnabled = ZMUIKitEditorAiSettings.LoadOrDefault(projectRoot).autoSyncAiRulesOnImport;
            return string.IsNullOrWhiteSpace(targetProjectRoot)
                ? (projectEnabled && AutoInstallAISkill)
                : projectEnabled;
        }

        public static void SetAutoSyncEnabled(bool enabled, string targetProjectRoot = null)
        {
            string projectRoot = ResolveProjectRoot(targetProjectRoot);
            ZMUIKitEditorAiSettings settings = ZMUIKitEditorAiSettings.LoadOrDefault(projectRoot);
            settings.autoSyncAiRulesOnImport = enabled;
            settings.Save(projectRoot);

            if (string.IsNullOrWhiteSpace(targetProjectRoot))
            {
                AutoInstallAISkill = enabled;
            }
        }

        public static void GetProjectSkillInstallStatus(
            string targetProjectRoot,
            out bool agentsInstalled,
            out bool claudeInstalled,
            out string agentsSkillFilePath,
            out string claudeSkillFilePath)
        {
            string projectRoot = ResolveProjectRoot(targetProjectRoot);
            agentsSkillFilePath = Path.GetFullPath(Path.Combine(projectRoot, ".agents", "skills", SkillFolderName, "SKILL.md"));
            claudeSkillFilePath = Path.GetFullPath(Path.Combine(projectRoot, ".claude", "skills", SkillFolderName, "SKILL.md"));
            agentsInstalled = File.Exists(agentsSkillFilePath);
            claudeInstalled = File.Exists(claudeSkillFilePath);
        }

        public static ZMAISkillProjectStatus GetProjectAiSyncStatus(
            string targetProjectRoot = null,
            string packageRootOverride = null)
        {
            string projectRoot = ResolveProjectRoot(targetProjectRoot);
            GetProjectSkillInstallStatus(
                projectRoot,
                out bool agentsInstalled,
                out bool claudeInstalled,
                out string agentsSkillPath,
                out string claudeSkillPath);

            string agentsMdPath = Path.GetFullPath(Path.Combine(projectRoot, "AGENTS.md"));
            bool agentsMdInjected = HasManagedAgentsBlock(agentsMdPath);

            string pkgRoot = !string.IsNullOrWhiteSpace(packageRootOverride)
                ? Path.GetFullPath(packageRootOverride)
                : ResolvePackageRootDirectory();
            string sourceDir = !string.IsNullOrEmpty(pkgRoot)
                ? Path.GetFullPath(Path.Combine(pkgRoot, "Skills~", SkillFolderName))
                : null;
            if (!string.IsNullOrEmpty(sourceDir) && !Directory.Exists(sourceDir))
            {
                sourceDir = null;
            }

            string currentFingerprint = !string.IsNullOrEmpty(sourceDir)
                ? ComputeSkillFingerprint(sourceDir)
                : string.Empty;

            ZMUIKitEditorAiSettings settings = ZMUIKitEditorAiSettings.LoadOrDefault(projectRoot);
            string agentsStamp = ReadStampFile(Path.Combine(projectRoot, ".agents", "skills", SkillFolderName, StampFileName));
            string claudeStamp = ReadStampFile(Path.Combine(projectRoot, ".claude", "skills", SkillFolderName, StampFileName));
            string recordedFp = !string.IsNullOrEmpty(settings.lastSyncedAiRulesFingerprint)
                ? settings.lastSyncedAiRulesFingerprint
                : (!string.IsNullOrEmpty(agentsStamp) ? agentsStamp : claudeStamp);

            bool stampsMatch = !string.IsNullOrEmpty(currentFingerprint)
                && string.Equals(agentsStamp, currentFingerprint, StringComparison.Ordinal)
                && string.Equals(claudeStamp, currentFingerprint, StringComparison.Ordinal);

            bool allDeployed = agentsInstalled && claudeInstalled && agentsMdInjected;
            bool isUpToDate = allDeployed
                && stampsMatch
                && (string.IsNullOrEmpty(settings.lastSyncedAiRulesFingerprint)
                    || string.Equals(settings.lastSyncedAiRulesFingerprint, currentFingerprint, StringComparison.Ordinal));

            return new ZMAISkillProjectStatus
            {
                AgentsInstalled = agentsInstalled,
                ClaudeInstalled = claudeInstalled,
                AgentsMdInjected = agentsMdInjected,
                AgentsSkillFilePath = agentsSkillPath,
                ClaudeSkillFilePath = claudeSkillPath,
                AgentsMdPath = agentsMdPath,
                SourceDir = sourceDir,
                CurrentFingerprint = currentFingerprint,
                LastSyncedFingerprint = recordedFp ?? string.Empty,
                AutoSyncEnabled = GetAutoSyncEnabled(targetProjectRoot),
                DisabledByEnvironment = IsDisabledByEnvironment(),
                IsUpToDate = isUpToDate,
                IsSelfSdkRepository = IsSelfSdkDevelopmentRepository(projectRoot)
            };
        }

        public static string ResolveBundledSkillDirectory()
        {
            string pkgRoot = ResolvePackageRootDirectory();
            if (!string.IsNullOrEmpty(pkgRoot))
            {
                string candidate = Path.Combine(pkgRoot, "Skills~", SkillFolderName);
                if (Directory.Exists(candidate))
                {
                    return Path.GetFullPath(candidate);
                }
            }

            string localFallback = Path.GetFullPath(Path.Combine("Packages", "com.zm.uikit", "Skills~", SkillFolderName));
            return Directory.Exists(localFallback) ? localFallback : null;
        }

        /// <summary>
        /// Computes the deterministic <c>&lt;version&gt;:&lt;16-hex&gt;</c> SHA-256 fingerprint from
        /// <c>package.json</c> version and all normalized files inside <c>Skills~/zmuikit/</c>.
        /// </summary>
        public static string ComputeSkillFingerprint(string sourceDir = null)
        {
            string resolvedSource = string.IsNullOrWhiteSpace(sourceDir)
                ? ResolveBundledSkillDirectory()
                : Path.GetFullPath(sourceDir);
            if (string.IsNullOrEmpty(resolvedSource) || !Directory.Exists(resolvedSource))
            {
                return string.Empty;
            }

            List<string> relativeFiles = CollectSourceRelativeFiles(resolvedSource);
            return ComputeSkillFingerprintInternal(resolvedSource, relativeFiles);
        }

        /// <summary>
        /// 4-level resilient package root resolution:
        /// 1. Compile-time <c>[CallerFilePath]</c> (zero async dependency, works on Unity cold start);
        /// 2. Script GUID via <c>AssetDatabase.GUIDToAssetPath</c>;
        /// 3. <c>PackageInfo.FindForAssembly</c>;
        /// 4. Embedded <c>Packages/com.zm.uikit</c> and <c>Library/PackageCache/com.zm.uikit*</c> scan.
        /// </summary>
        public static string ResolvePackageRootDirectory([CallerFilePath] string callerFilePath = null)
        {
            // 1. Compile-time caller file path (Editor/ZMAISkillInstaller.cs -> parent is package root)
            if (!string.IsNullOrWhiteSpace(callerFilePath))
            {
                try
                {
                    string fullScript = Path.GetFullPath(callerFilePath);
                    DirectoryInfo editorDir = Directory.GetParent(fullScript);
                    DirectoryInfo pkgDir = editorDir != null ? editorDir.Parent : null;
                    if (pkgDir != null && HasBundledSkills(pkgDir.FullName))
                    {
                        return pkgDir.FullName;
                    }
                }
                catch
                {
                    // Fall through to next strategy
                }
            }

            // 2. Script GUID resolution
            try
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(InstallerScriptGuid);
                if (!string.IsNullOrEmpty(assetPath))
                {
                    string fullByAsset = Path.GetFullPath(assetPath);
                    DirectoryInfo editorDir = Directory.GetParent(fullByAsset);
                    DirectoryInfo pkgDir = editorDir != null ? editorDir.Parent : null;
                    if (pkgDir != null && HasBundledSkills(pkgDir.FullName))
                    {
                        return pkgDir.FullName;
                    }
                }
            }
            catch
            {
                // Fall through
            }

            // 3. PackageManager PackageInfo.FindForAssembly
            try
            {
                UnityEditor.PackageManager.PackageInfo pkgInfo =
                    UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(ZMAISkillInstaller).Assembly);
                if (pkgInfo != null && !string.IsNullOrEmpty(pkgInfo.resolvedPath) && HasBundledSkills(pkgInfo.resolvedPath))
                {
                    return Path.GetFullPath(pkgInfo.resolvedPath);
                }
            }
            catch
            {
                // Fall through
            }

            // 4. Embedded Packages/ & Library/PackageCache/ scan
            string unityRoot = GetUnityProjectRoot();
            if (!string.IsNullOrEmpty(unityRoot))
            {
                string embedded = Path.Combine(unityRoot, "Packages", "com.zm.uikit");
                if (HasBundledSkills(embedded))
                {
                    return Path.GetFullPath(embedded);
                }

                string packageCacheDir = Path.Combine(unityRoot, "Library", "PackageCache");
                if (Directory.Exists(packageCacheDir))
                {
                    string[] dirs = Directory.GetDirectories(packageCacheDir, "com.zm.uikit*");
                    for (int i = 0; i < dirs.Length; i++)
                    {
                        if (HasBundledSkills(dirs[i]))
                        {
                            return Path.GetFullPath(dirs[i]);
                        }
                    }
                }
            }

            string cwdEmbedded = Path.GetFullPath(Path.Combine("Packages", "com.zm.uikit"));
            return HasBundledSkills(cwdEmbedded) ? cwdEmbedded : null;
        }

        public static bool IsSelfSdkDevelopmentRepository(string unityProjectRoot)
        {
            if (string.IsNullOrWhiteSpace(unityProjectRoot))
            {
                return false;
            }

            try
            {
                string root = Path.GetFullPath(unityProjectRoot);
                return Directory.Exists(Path.Combine(root, "Assets", "ZMUIKitDemo"))
                    && File.Exists(Path.Combine(root, "Packages", "com.zm.uikit", "package.json"));
            }
            catch
            {
                return false;
            }
        }

        internal static string MergeAgentsMarkdown(string existingContent, string managedSectionBody)
        {
            string cleanSection = NormalizeLineEndings(managedSectionBody ?? string.Empty).Trim();
            string managedBlock =
                ManagedBeginMarker + "\n" +
                cleanSection + "\n" +
                ManagedEndMarker;

            if (string.IsNullOrWhiteSpace(existingContent))
            {
                return DefaultCreatedHeader + "\n\n" + managedBlock + "\n";
            }

            string normalizedExisting = NormalizeLineEndings(existingContent);
            int beginIdx = normalizedExisting.IndexOf(ManagedBeginMarker, StringComparison.Ordinal);
            int endIdx = beginIdx >= 0
                ? normalizedExisting.IndexOf(ManagedEndMarker, beginIdx + ManagedBeginMarker.Length, StringComparison.Ordinal)
                : -1;

            if (beginIdx >= 0 && endIdx > beginIdx)
            {
                string prefix = normalizedExisting.Substring(0, beginIdx);
                string suffix = normalizedExisting.Substring(endIdx + ManagedEndMarker.Length);
                return prefix + managedBlock + suffix;
            }

            string trimmedEnd = normalizedExisting.TrimEnd('\r', '\n');
            return trimmedEnd + "\n\n" + managedBlock + "\n";
        }

        internal static string StripManagedAgentsMarkdown(string existingContent, out bool shouldDeleteFile)
        {
            if (string.IsNullOrWhiteSpace(existingContent))
            {
                shouldDeleteFile = true;
                return string.Empty;
            }

            string normalized = NormalizeLineEndings(existingContent);
            int beginIdx = normalized.IndexOf(ManagedBeginMarker, StringComparison.Ordinal);
            int endIdx = beginIdx >= 0
                ? normalized.IndexOf(ManagedEndMarker, beginIdx + ManagedBeginMarker.Length, StringComparison.Ordinal)
                : -1;

            if (beginIdx < 0 || endIdx <= beginIdx)
            {
                shouldDeleteFile = false;
                return existingContent;
            }

            string prefix = normalized.Substring(0, beginIdx).TrimEnd('\r', '\n');
            string suffix = normalized.Substring(endIdx + ManagedEndMarker.Length).TrimStart('\r', '\n');
            string combined = string.IsNullOrEmpty(prefix)
                ? suffix
                : (string.IsNullOrEmpty(suffix) ? prefix : (prefix + "\n\n" + suffix));

            string trimmed = combined.Trim();
            if (string.IsNullOrEmpty(trimmed) || string.Equals(trimmed, DefaultCreatedHeader, StringComparison.Ordinal))
            {
                shouldDeleteFile = true;
                return string.Empty;
            }

            shouldDeleteFile = false;
            return combined.TrimEnd('\r', '\n') + "\n";
        }

        internal static string BuildPackageSyncFingerprint(string packageRoot, string sourceDir)
        {
            return ComputeSkillFingerprint(sourceDir);
        }

        private static ZMAISkillInstallResult SyncToProjectInternal(
            string projectRoot,
            string pkgRoot,
            bool forceOverwrite,
            bool logAutoSync,
            bool interactive,
            bool persistFingerprint)
        {
            var result = new ZMAISkillInstallResult();

            string sourceDir = !string.IsNullOrEmpty(pkgRoot)
                ? Path.GetFullPath(Path.Combine(pkgRoot, "Skills~", SkillFolderName))
                : ResolveBundledSkillDirectory();
            result.SourceDir = sourceDir;

            if (string.IsNullOrEmpty(sourceDir) || !Directory.Exists(sourceDir))
            {
                result.Success = false;
                result.Status = ZMAISkillSyncStatus.Failed;
                result.ErrorMessage = $"Could not locate bundled 'Skills~/{SkillFolderName}' directory inside com.zm.uikit package.";
                if (interactive && !Application.isBatchMode)
                {
                    EditorUtility.DisplayDialog("ZMUIKit AI Skill 同步失败", result.ErrorMessage, "确定");
                }
                return result;
            }

            if (string.IsNullOrWhiteSpace(projectRoot))
            {
                result.Success = false;
                result.Status = ZMAISkillSyncStatus.Failed;
                result.ErrorMessage = "无法解析目标 Unity 工程根目录。";
                return result;
            }

            string[] targets =
            {
                Path.GetFullPath(Path.Combine(projectRoot, ".agents", "skills", SkillFolderName)),
                Path.GetFullPath(Path.Combine(projectRoot, ".claude", "skills", SkillFolderName))
            };
            string agentsMdPath = Path.GetFullPath(Path.Combine(projectRoot, "AGENTS.md"));

            try
            {
                List<string> relativeFiles = CollectSourceRelativeFiles(sourceDir);
                string expectedStamp = ComputeSkillFingerprintInternal(sourceDir, relativeFiles);
                result.Stamp = expectedStamp;
                result.SyncFingerprint = expectedStamp;
                result.AgentsMarkdownPath = agentsMdPath.Replace('\\', '/');

                var normalizedTargets = new string[targets.Length];
                for (int i = 0; i < targets.Length; i++)
                {
                    normalizedTargets[i] = targets[i].Replace('\\', '/');
                }
                result.InstalledTargets = normalizedTargets;

                bool allTargetsAndStampsExist = true;
                bool isUpToDate = !forceOverwrite;

                for (int i = 0; i < targets.Length; i++)
                {
                    string dst = targets[i];
                    string stampPath = Path.Combine(dst, StampFileName);
                    if (!Directory.Exists(dst) || !File.Exists(stampPath))
                    {
                        allTargetsAndStampsExist = false;
                        isUpToDate = false;
                        continue;
                    }

                    if (!isUpToDate) continue;

                    string existingStamp = File.ReadAllText(stampPath, Utf8NoBom).Trim();
                    if (!string.Equals(existingStamp, expectedStamp, StringComparison.Ordinal))
                    {
                        isUpToDate = false;
                        continue;
                    }

                    for (int f = 0; f < relativeFiles.Count; f++)
                    {
                        string expectedFile = Path.Combine(dst, relativeFiles[f].Replace('/', Path.DirectorySeparatorChar));
                        if (!File.Exists(expectedFile))
                        {
                            isUpToDate = false;
                            break;
                        }
                    }
                }

                if (isUpToDate && !HasManagedAgentsBlock(agentsMdPath))
                {
                    isUpToDate = false;
                }

                if (isUpToDate)
                {
                    result.Success = true;
                    result.Status = ZMAISkillSyncStatus.UpToDate;
                    result.SkippedUpToDate = true;
                    result.CopiedFileCount = 0;
                    result.DeletedStaleFileCount = 0;
                    result.RemovedFileCount = 0;
                    return result;
                }

                Directory.CreateDirectory(projectRoot);

                var expectedRelSet = new HashSet<string>(relativeFiles, StringComparer.OrdinalIgnoreCase);
                int totalCopied = 0;
                int totalRemoved = 0;

                for (int i = 0; i < targets.Length; i++)
                {
                    SyncSingleTarget(sourceDir, targets[i], relativeFiles, expectedRelSet, expectedStamp, out int copied, out int removed);
                    totalCopied += copied;
                    totalRemoved += removed;
                }

                // Losslessly merge managed section into <projectRoot>/AGENTS.md
                string sectionBody = LoadManagedAgentsSectionBody(sourceDir);
                string existingAgents = File.Exists(agentsMdPath) ? File.ReadAllText(agentsMdPath, Encoding.UTF8) : null;
                string mergedAgents = MergeAgentsMarkdown(existingAgents, sectionBody);
                bool agentsUpdated = WriteFileIfChanged(agentsMdPath, mergedAgents);

                if (persistFingerprint)
                {
                    ZMUIKitEditorAiSettings settings = ZMUIKitEditorAiSettings.LoadOrDefault(projectRoot);
                    if (!string.Equals(settings.lastSyncedAiRulesFingerprint, expectedStamp, StringComparison.Ordinal))
                    {
                        settings.lastSyncedAiRulesFingerprint = expectedStamp;
                        settings.Save(projectRoot);
                    }
                }

                ZMAISkillSyncStatus syncStatus = allTargetsAndStampsExist
                    ? ZMAISkillSyncStatus.Updated
                    : ZMAISkillSyncStatus.Installed;

                result.Success = true;
                result.Status = syncStatus;
                result.CopiedFileCount = totalCopied;
                result.DeletedStaleFileCount = totalRemoved;
                result.RemovedFileCount = totalRemoved;
                result.AgentsMarkdownUpdated = agentsUpdated;
                result.SkippedUpToDate = false;

                if (logAutoSync)
                {
                    string actionVerb = syncStatus == ZMAISkillSyncStatus.Installed ? "auto-installed" : "auto-updated";
                    Debug.Log($"[ZMUIKit] AI Skill {actionVerb} ({expectedStamp}) -> .agents/skills/{SkillFolderName}, .claude/skills/{SkillFolderName} & AGENTS.md（可在 ZM/ZMUIKit/控制中心「迁移与 AI 技能」管理）");
                }

                if (interactive && !Application.isBatchMode)
                {
                    EditorUtility.DisplayDialog(
                        "ZMUIKit AI Skill 同步成功",
                        $"已将 zmuikit 技能包与 AGENTS.md 受管规范同步部署到当前工程（指纹 {expectedStamp}，共写入 {totalCopied} 个技能文件）：\n\n" +
                        $"• .agents/skills/{SkillFolderName}/\n" +
                        $"• .claude/skills/{SkillFolderName}/\n" +
                        "• AGENTS.md (<!-- ZMUIKIT-AI-RULES --> 受管区块)\n\n" +
                        "提示：导入包或打开 Unity 时会自动按 SHA-256 指纹静默热同步，通常无需手动点击。",
                        "太好了");
                }

                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Status = ZMAISkillSyncStatus.Failed;
                result.ErrorMessage = ex.Message;
                if (interactive && !Application.isBatchMode)
                {
                    EditorUtility.DisplayDialog("ZMUIKit AI Skill 同步失败", ex.Message, "确定");
                }
                return result;
            }
        }

        private static string LoadManagedAgentsSectionBody(string sourceDir)
        {
            string snippetPath = Path.Combine(sourceDir, "references", "project-rules-snippet.md");
            if (File.Exists(snippetPath))
            {
                string raw = File.ReadAllText(snippetPath, Encoding.UTF8);
                string extracted = ExtractRulesBodyFromSnippet(raw);
                if (!string.IsNullOrWhiteSpace(extracted))
                {
                    return extracted;
                }
            }

            return "## Unity UI 开发铁律（ZMUIKit / `com.zm.uikit`）\n\n" +
                   "- 完整规范与 JSON Blueprint 闭环工作流请参阅 `.agents/skills/zmuikit/SKILL.md`（或 `.claude/skills/zmuikit/SKILL.md`）。\n" +
                   "- 新建 UI 统一使用 `ZM.UIKit.Components` 商业组件，严禁手写裸 `.prefab` YAML、严禁持久 `Update()` 与高频字符串拼接。";
        }

        internal static string ExtractRulesBodyFromSnippet(string rawSnippet)
        {
            if (string.IsNullOrWhiteSpace(rawSnippet))
            {
                return string.Empty;
            }

            string normalized = NormalizeLineEndings(rawSnippet).Trim();
            int fenceStart = normalized.IndexOf("```markdown\n", StringComparison.OrdinalIgnoreCase);
            if (fenceStart >= 0)
            {
                int contentStart = fenceStart + "```markdown\n".Length;
                int fenceEnd = normalized.IndexOf("\n```", contentStart, StringComparison.Ordinal);
                if (fenceEnd > contentStart)
                {
                    return normalized.Substring(contentStart, fenceEnd - contentStart).Trim();
                }
            }

            return normalized;
        }

        private static List<string> CollectSourceRelativeFiles(string sourceDir)
        {
            var result = new List<string>(8);
            CollectSourceFilesRecursive(sourceDir, string.Empty, result);
            result.Sort(StringComparer.Ordinal);
            return result;
        }

        private static void CollectSourceFilesRecursive(string currentDir, string relativePrefix, List<string> output)
        {
            string[] files = Directory.GetFiles(currentDir);
            for (int i = 0; i < files.Length; i++)
            {
                string fileName = Path.GetFileName(files[i]);
                if (ShouldIgnoreSourceFile(fileName)) continue;

                string rel = string.IsNullOrEmpty(relativePrefix)
                    ? fileName
                    : relativePrefix + "/" + fileName;
                output.Add(rel);
            }

            string[] subDirs = Directory.GetDirectories(currentDir);
            for (int i = 0; i < subDirs.Length; i++)
            {
                string dirName = Path.GetFileName(subDirs[i]);
                string nextPrefix = string.IsNullOrEmpty(relativePrefix)
                    ? dirName
                    : relativePrefix + "/" + dirName;
                CollectSourceFilesRecursive(subDirs[i], nextPrefix, output);
            }
        }

        private static bool ShouldIgnoreSourceFile(string fileName)
        {
            return fileName.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, ".DS_Store", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, "Thumbs.db", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, StampFileName, StringComparison.OrdinalIgnoreCase);
        }

        private static string ComputeSkillFingerprintInternal(string sourceDir, List<string> sortedRelativeFiles)
        {
            string version = ResolvePackageVersion(sourceDir);

            using (var sha = SHA256.Create())
            {
                byte[] versionBytes = Utf8NoBom.GetBytes(version);
                sha.TransformBlock(versionBytes, 0, versionBytes.Length, null, 0);
                sha.TransformBlock(NewLineByte, 0, NewLineByte.Length, null, 0);

                for (int i = 0; i < sortedRelativeFiles.Count; i++)
                {
                    string relPath = sortedRelativeFiles[i];
                    byte[] pathBytes = Utf8NoBom.GetBytes(relPath);
                    sha.TransformBlock(pathBytes, 0, pathBytes.Length, null, 0);
                    sha.TransformBlock(ZeroByte, 0, ZeroByte.Length, null, 0);

                    string fullFilePath = Path.Combine(sourceDir, relPath.Replace('/', Path.DirectorySeparatorChar));
                    byte[] rawBytes = File.ReadAllBytes(fullFilePath);
                    byte[] normalizedBytes = NormalizeLineEndingsIfText(rawBytes);
                    if (normalizedBytes.Length > 0)
                    {
                        sha.TransformBlock(normalizedBytes, 0, normalizedBytes.Length, null, 0);
                    }
                    sha.TransformBlock(ZeroByte, 0, ZeroByte.Length, null, 0);
                }

                sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                byte[] digest = sha.Hash;

                var hexChars = new char[16];
                const string HexAlphabet = "0123456789abcdef";
                for (int i = 0; i < 8; i++)
                {
                    byte b = digest[i];
                    hexChars[i * 2] = HexAlphabet[b >> 4];
                    hexChars[i * 2 + 1] = HexAlphabet[b & 0x0F];
                }

                return version + ":" + new string(hexChars);
            }
        }

        private static byte[] NormalizeLineEndingsIfText(byte[] raw)
        {
            if (raw == null || raw.Length == 0) return Array.Empty<byte>();

            int crlfCount = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                byte b = raw[i];
                if (b == 0)
                {
                    return raw;
                }
                if (b == (byte)'\r' && i + 1 < raw.Length && raw[i + 1] == (byte)'\n')
                {
                    crlfCount++;
                }
            }

            if (crlfCount == 0) return raw;

            byte[] normalized = new byte[raw.Length - crlfCount];
            int dstIdx = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                if (raw[i] == (byte)'\r' && i + 1 < raw.Length && raw[i + 1] == (byte)'\n')
                {
                    continue;
                }
                normalized[dstIdx++] = raw[i];
            }
            return normalized;
        }

        private static string ResolvePackageVersion(string sourceDir)
        {
            try
            {
                string packageJsonPath = Path.GetFullPath(Path.Combine(sourceDir, "..", "..", "package.json"));
                if (File.Exists(packageJsonPath))
                {
                    string json = File.ReadAllText(packageJsonPath, Utf8NoBom);
                    Match m = VersionRegex.Match(json);
                    if (m.Success && !string.IsNullOrWhiteSpace(m.Groups[1].Value))
                    {
                        return m.Groups[1].Value.Trim();
                    }
                }
            }
            catch
            {
                // Fallback below
            }

            try
            {
                UnityEditor.PackageManager.PackageInfo pkgInfo =
                    UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(ZMAISkillInstaller).Assembly);
                if (pkgInfo != null && !string.IsNullOrWhiteSpace(pkgInfo.version))
                {
                    return pkgInfo.version.Trim();
                }
            }
            catch
            {
                // Fallback below
            }

            return FallbackPackageVersion;
        }

        private static void SyncSingleTarget(
            string sourceDir,
            string destDir,
            List<string> relativeFiles,
            HashSet<string> expectedRelSet,
            string expectedStamp,
            out int copiedCount,
            out int removedCount)
        {
            Directory.CreateDirectory(destDir);
            copiedCount = 0;
            removedCount = 0;

            for (int i = 0; i < relativeFiles.Count; i++)
            {
                string rel = relativeFiles[i];
                string relOs = rel.Replace('/', Path.DirectorySeparatorChar);
                string srcFile = Path.Combine(sourceDir, relOs);
                string dstFile = Path.Combine(destDir, relOs);

                string dstParent = Path.GetDirectoryName(dstFile);
                if (!string.IsNullOrEmpty(dstParent) && !Directory.Exists(dstParent))
                {
                    Directory.CreateDirectory(dstParent);
                }

                ClearReadOnlyIfExists(dstFile);
                File.Copy(srcFile, dstFile, overwrite: true);
                copiedCount++;
            }

            removedCount = CleanObsoleteEntriesRecursive(destDir, string.Empty, expectedRelSet);

            string stampPath = Path.Combine(destDir, StampFileName);
            ClearReadOnlyIfExists(stampPath);
            File.WriteAllText(stampPath, expectedStamp, Utf8NoBom);
        }

        private static int CleanObsoleteEntriesRecursive(string currentDir, string relativePrefix, HashSet<string> expectedRelSet)
        {
            int removed = 0;

            string[] files = Directory.GetFiles(currentDir);
            for (int i = 0; i < files.Length; i++)
            {
                string filePath = files[i];
                string fileName = Path.GetFileName(filePath);
                if (string.IsNullOrEmpty(relativePrefix) && string.Equals(fileName, StampFileName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string rel = string.IsNullOrEmpty(relativePrefix)
                    ? fileName
                    : relativePrefix + "/" + fileName;

                if (!expectedRelSet.Contains(rel))
                {
                    ClearReadOnlyIfExists(filePath);
                    File.Delete(filePath);
                    removed++;
                }
            }

            string[] subDirs = Directory.GetDirectories(currentDir);
            for (int i = 0; i < subDirs.Length; i++)
            {
                string subDir = subDirs[i];
                string dirName = Path.GetFileName(subDir);
                string nextPrefix = string.IsNullOrEmpty(relativePrefix)
                    ? dirName
                    : relativePrefix + "/" + dirName;

                removed += CleanObsoleteEntriesRecursive(subDir, nextPrefix, expectedRelSet);

                if (Directory.GetFiles(subDir).Length == 0 && Directory.GetDirectories(subDir).Length == 0)
                {
                    Directory.Delete(subDir, recursive: false);
                }
            }

            return removed;
        }

        private static string ReadStampFile(string stampPath)
        {
            if (string.IsNullOrEmpty(stampPath) || !File.Exists(stampPath))
            {
                return string.Empty;
            }

            try
            {
                return File.ReadAllText(stampPath, Utf8NoBom).Trim();
            }
            catch
            {
                return string.Empty;
            }
        }

        private static bool HasManagedAgentsBlock(string agentsMdPath)
        {
            if (string.IsNullOrEmpty(agentsMdPath) || !File.Exists(agentsMdPath))
            {
                return false;
            }

            try
            {
                string text = File.ReadAllText(agentsMdPath, Encoding.UTF8);
                int beginIdx = text.IndexOf(ManagedBeginMarker, StringComparison.Ordinal);
                return beginIdx >= 0 && text.IndexOf(ManagedEndMarker, beginIdx + ManagedBeginMarker.Length, StringComparison.Ordinal) > beginIdx;
            }
            catch
            {
                return false;
            }
        }

        private static bool HasBundledSkills(string packageRoot)
        {
            return !string.IsNullOrWhiteSpace(packageRoot)
                && Directory.Exists(Path.Combine(packageRoot, "Skills~", SkillFolderName));
        }

        private static string ResolveProjectRoot(string targetProjectRoot)
        {
            if (!string.IsNullOrWhiteSpace(targetProjectRoot))
            {
                return Path.GetFullPath(targetProjectRoot);
            }

            return GetUnityProjectRoot();
        }

        private static string GetUnityProjectRoot()
        {
            string dataPath = Application.dataPath;
            if (string.IsNullOrWhiteSpace(dataPath))
            {
                return string.Empty;
            }

            string parent = Path.GetDirectoryName(dataPath);
            return string.IsNullOrEmpty(parent) ? string.Empty : Path.GetFullPath(parent);
        }

        private static bool WriteFileIfChanged(string fullPath, string content)
        {
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string normalizedNew = NormalizeLineEndings(content ?? string.Empty);
            if (File.Exists(fullPath))
            {
                string current = NormalizeLineEndings(File.ReadAllText(fullPath, Encoding.UTF8));
                if (string.Equals(current, normalizedNew, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            ClearReadOnlyIfExists(fullPath);
            File.WriteAllText(fullPath, normalizedNew, Utf8NoBom);
            return true;
        }

        private static void ClearReadOnlyIfExists(string filePath)
        {
            if (!File.Exists(filePath)) return;
            FileAttributes attrs = File.GetAttributes(filePath);
            if ((attrs & FileAttributes.ReadOnly) != 0)
            {
                File.SetAttributes(filePath, attrs & ~FileAttributes.ReadOnly);
            }
        }

        private static void DeleteDirectoryForce(string dirPath)
        {
            if (!Directory.Exists(dirPath)) return;
            string[] files = Directory.GetFiles(dirPath, "*", SearchOption.AllDirectories);
            for (int i = 0; i < files.Length; i++)
            {
                ClearReadOnlyIfExists(files[i]);
            }
            Directory.Delete(dirPath, recursive: true);
        }

        private static void TryDeleteDirectoryIfEmpty(string dirPath)
        {
            if (!Directory.Exists(dirPath))
            {
                return;
            }

            if (Directory.GetFiles(dirPath).Length == 0 && Directory.GetDirectories(dirPath).Length == 0)
            {
                Directory.Delete(dirPath, recursive: false);
            }
        }

        private static string NormalizeLineEndings(string input)
        {
            return string.IsNullOrEmpty(input) ? string.Empty : input.Replace("\r\n", "\n").Replace('\r', '\n');
        }
    }
}
