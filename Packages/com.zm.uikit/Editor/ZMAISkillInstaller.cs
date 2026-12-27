using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ZM.UIKit.Editor
{
    public sealed class ZMAISkillInstallResult
    {
        public bool Success;
        public string SourceDir;
        public string[] InstalledTargets = Array.Empty<string>();
        public int CopiedFileCount;
        public string ErrorMessage;
    }

    /// <summary>
    /// One-click installer deploying the bundled <c>Skills~/zmuikit/</c> cross-platform Agent Skill package
    /// into the host Unity project's <c>.agents/skills/zmuikit/</c> and <c>.claude/skills/zmuikit/</c> folders.
    /// </summary>
    public static class ZMAISkillInstaller
    {
        public const string SkillFolderName = "zmuikit";

        [MenuItem("ZMUIKit/安装 AI 技能包 (Install AI Skill)", false, 81)]
        public static void InstallSkillMenu()
        {
            ZMAISkillInstallResult result = InstallSkillToProject(targetProjectRoot: null, interactive: true);
            if (result.Success)
            {
                Debug.Log($"[ZMUIKit] 已安装 AI Skill ({result.CopiedFileCount} 个文件) 至：\n- " +
                    string.Join("\n- ", result.InstalledTargets));
            }
            else
            {
                Debug.LogError("[ZMUIKit] 安装 AI Skill 失败：" + result.ErrorMessage);
            }
        }

        /// <summary>
        /// Copies <c>Skills~/zmuikit/</c> from the <c>com.zm.uikit</c> package into
        /// <c>&lt;projectRoot&gt;/.agents/skills/zmuikit</c> and <c>&lt;projectRoot&gt;/.claude/skills/zmuikit</c>.
        /// </summary>
        public static ZMAISkillInstallResult InstallSkillToProject(string targetProjectRoot = null, bool interactive = false)
        {
            var result = new ZMAISkillInstallResult();

            string sourceDir = ResolveBundledSkillDirectory();
            result.SourceDir = sourceDir;

            if (string.IsNullOrEmpty(sourceDir) || !Directory.Exists(sourceDir))
            {
                result.Success = false;
                result.ErrorMessage = $"Could not locate bundled 'Skills~/{SkillFolderName}' directory inside com.zm.uikit package.";
                if (interactive && !Application.isBatchMode)
                {
                    EditorUtility.DisplayDialog("ZMUIKit AI Skill 安装失败", result.ErrorMessage, "确定");
                }
                return result;
            }

            string projectRoot = !string.IsNullOrWhiteSpace(targetProjectRoot)
                ? Path.GetFullPath(targetProjectRoot)
                : Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

            string[] targets =
            {
                Path.Combine(projectRoot, ".agents", "skills", SkillFolderName),
                Path.Combine(projectRoot, ".claude", "skills", SkillFolderName)
            };

            try
            {
                int totalCopied = 0;
                var normalizedTargets = new List<string>(targets.Length);

                for (int i = 0; i < targets.Length; i++)
                {
                    string dst = Path.GetFullPath(targets[i]);
                    totalCopied += CopyDirectoryRecursive(sourceDir, dst);
                    normalizedTargets.Add(dst.Replace('\\', '/'));
                }

                result.Success = true;
                result.InstalledTargets = normalizedTargets.ToArray();
                result.CopiedFileCount = totalCopied;

                if (interactive && !Application.isBatchMode)
                {
                    EditorUtility.DisplayDialog(
                        "ZMUIKit AI Skill 安装成功",
                        $"已将 zmuikit 技能包同步部署到当前工程（共写入 {totalCopied} 个文件）：\n\n" +
                        "• .agents/skills/zmuikit/\n" +
                        "• .claude/skills/zmuikit/\n\n" +
                        "工程内的 AI Agent（Claude Code / Codex / Cursor / Antigravity 等）现在可直接按 ZMUIKit 商业规范构建与质检 UI！",
                        "太好了");
                }

                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
                if (interactive && !Application.isBatchMode)
                {
                    EditorUtility.DisplayDialog("ZMUIKit AI Skill 安装失败", ex.Message, "确定");
                }
                return result;
            }
        }

        public static string ResolveBundledSkillDirectory()
        {
            var pkgInfo = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(ZMAISkillInstaller).Assembly);
            if (pkgInfo != null && !string.IsNullOrEmpty(pkgInfo.resolvedPath))
            {
                string candidate = Path.Combine(pkgInfo.resolvedPath, "Skills~", SkillFolderName);
                if (Directory.Exists(candidate))
                {
                    return Path.GetFullPath(candidate);
                }
            }

            string localFallback = Path.GetFullPath(Path.Combine("Packages", "com.zm.uikit", "Skills~", SkillFolderName));
            return Directory.Exists(localFallback) ? localFallback : null;
        }

        private static int CopyDirectoryRecursive(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);
            int copied = 0;

            string[] files = Directory.GetFiles(sourceDir);
            for (int i = 0; i < files.Length; i++)
            {
                string srcFile = files[i];
                if (srcFile.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                string fileName = Path.GetFileName(srcFile);
                string dstFile = Path.Combine(destDir, fileName);
                File.Copy(srcFile, dstFile, overwrite: true);
                copied++;
            }

            string[] subDirs = Directory.GetDirectories(sourceDir);
            for (int i = 0; i < subDirs.Length; i++)
            {
                string subName = Path.GetFileName(subDirs[i]);
                copied += CopyDirectoryRecursive(subDirs[i], Path.Combine(destDir, subName));
            }

            return copied;
        }
    }
}
