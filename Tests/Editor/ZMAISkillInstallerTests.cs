using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using ZM.UIKit.Editor;

namespace ZM.UIKit.Tests.Editor
{
    /// <summary>
    /// EditMode test suite verifying automatic silent AI Skill installation, SHA-256 content-fingerprint
    /// fast short-circuit (0 writes / 0 logs), self-healing on stamp tampering or file deletion,
    /// read-only CI environment toggle, EditorPrefs toggle, and manual Force Re-sync compatibility.
    /// </summary>
    public sealed class ZMAISkillInstallerTests
    {
        private static readonly string[] ExpectedRelativeSkillFiles =
        {
            "SKILL.md",
            "references/components-api.md",
            "references/zmui-v2-workflow.md",
            "references/recipes.md",
            "references/project-rules-snippet.md"
        };

        private string m_TempProjectRoot;

        [SetUp]
        public void SetUp()
        {
            m_TempProjectRoot = Path.Combine(Path.GetTempPath(), "zmuikit_autoskill_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(m_TempProjectRoot);
        }

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(m_TempProjectRoot) && Directory.Exists(m_TempProjectRoot))
            {
                Directory.Delete(m_TempProjectRoot, recursive: true);
            }
        }

        [Test]
        public void TryAutoInstall_FirstTime_ReturnsInstalledAndWritesStampAndAllSkillFiles()
        {
            // Seed a stale legacy file without stamp to verify obsolete cleanup on first install
            string agentsRoot = GetAgentsTargetDir(m_TempProjectRoot);
            string claudeRoot = GetClaudeTargetDir(m_TempProjectRoot);
            string staleFile = Path.Combine(agentsRoot, "obsolete_legacy.md");
            Directory.CreateDirectory(agentsRoot);
            File.WriteAllText(staleFile, "stale");

            ZMAISkillSyncStatus status = ZMAISkillInstaller.TryAutoInstall(m_TempProjectRoot, forceEnabled: true);
            Assert.AreEqual(ZMAISkillSyncStatus.Installed, status);

            string expectedStamp = ZMAISkillInstaller.ComputeSkillFingerprint();
            Assert.IsTrue(
                Regex.IsMatch(expectedStamp, @"^\d+\.\d+\.\d+[^:]*:[0-9a-f]{16}$"),
                $"Stamp must match '<version>:<16-hex>' format, got '{expectedStamp}'.");

            Assert.IsFalse(File.Exists(staleFile), "Obsolete files in target directory must be cleaned during install.");

            AssertTargetFullyPopulated(agentsRoot, expectedStamp);
            AssertTargetFullyPopulated(claudeRoot, expectedStamp);
        }

        [Test]
        public void TryAutoInstall_WhenUpToDate_ReturnsUpToDateWithZeroWritesAndZeroLogs()
        {
            Assert.AreEqual(ZMAISkillSyncStatus.Installed, ZMAISkillInstaller.TryAutoInstall(m_TempProjectRoot, forceEnabled: true));

            string[] roots = { GetAgentsTargetDir(m_TempProjectRoot), GetClaudeTargetDir(m_TempProjectRoot) };
            DateTime fixedPastTime = new DateTime(2025, 1, 15, 8, 30, 0, DateTimeKind.Utc);
            var recordedFiles = new List<string>(16);

            for (int r = 0; r < roots.Length; r++)
            {
                string stampPath = Path.Combine(roots[r], ZMAISkillInstaller.StampFileName);
                File.SetLastWriteTimeUtc(stampPath, fixedPastTime);
                recordedFiles.Add(stampPath);

                for (int f = 0; f < ExpectedRelativeSkillFiles.Length; f++)
                {
                    string filePath = Path.Combine(roots[r], ExpectedRelativeSkillFiles[f]);
                    File.SetLastWriteTimeUtc(filePath, fixedPastTime);
                    recordedFiles.Add(filePath);
                }
            }

            var capturedLogs = new List<string>();
            Application.LogCallback onLog = (condition, _, _) => capturedLogs.Add(condition);
            Application.logMessageReceived += onLog;

            ZMAISkillSyncStatus secondStatus;
            double elapsedMs;
            try
            {
                var sw = Stopwatch.StartNew();
                secondStatus = ZMAISkillInstaller.TryAutoInstall(m_TempProjectRoot, forceEnabled: true);
                sw.Stop();
                elapsedMs = sw.Elapsed.TotalMilliseconds;
            }
            finally
            {
                Application.logMessageReceived -= onLog;
            }

            Assert.AreEqual(ZMAISkillSyncStatus.UpToDate, secondStatus);
            Assert.AreEqual(0, capturedLogs.Count,
                $"UpToDate fast short-circuit must emit 0 logs, got:\n{string.Join("\n", capturedLogs)}");

            for (int i = 0; i < recordedFiles.Count; i++)
            {
                DateTime actualUtc = File.GetLastWriteTimeUtc(recordedFiles[i]);
                Assert.AreEqual(fixedPastTime, actualUtc,
                    $"File '{recordedFiles[i]}' was rewritten during UpToDate check (expected 0 writes).");
            }

            // Warm-up sanity check: fast short-circuit should stay well within sub-millisecond budget
            Assert.Less(elapsedMs, 50.0, $"UpToDate check unexpectedly slow: {elapsedMs:0.000} ms");
        }

        [Test]
        public void TryAutoInstall_WhenStampTamperedOrFileDeleted_ReturnsUpdatedAndSelfHeals()
        {
            Assert.AreEqual(ZMAISkillSyncStatus.Installed, ZMAISkillInstaller.TryAutoInstall(m_TempProjectRoot, forceEnabled: true));

            string expectedStamp = ZMAISkillInstaller.ComputeSkillFingerprint();
            string agentsRoot = GetAgentsTargetDir(m_TempProjectRoot);
            string claudeRoot = GetClaudeTargetDir(m_TempProjectRoot);

            // Case 1: Tamper with stamp + drop an obsolete stray file -> must trigger Updated & self-heal
            string agentsStampPath = Path.Combine(agentsRoot, ZMAISkillInstaller.StampFileName);
            File.WriteAllText(agentsStampPath, "0.9.0:0000000000000000");
            string strayFile = Path.Combine(claudeRoot, "references", "removed_old_doc.md");
            File.WriteAllText(strayFile, "old");

            ZMAISkillSyncStatus statusAfterTamper = ZMAISkillInstaller.TryAutoInstall(m_TempProjectRoot, forceEnabled: true);
            Assert.AreEqual(ZMAISkillSyncStatus.Updated, statusAfterTamper);
            Assert.IsFalse(File.Exists(strayFile), "Obsolete stray file must be removed during Updated sync.");
            AssertTargetFullyPopulated(agentsRoot, expectedStamp);
            AssertTargetFullyPopulated(claudeRoot, expectedStamp);

            // Case 2: Delete a skill file while stamps still match -> must detect missing file and self-heal
            string deletedFile = Path.Combine(claudeRoot, "references", "recipes.md");
            File.Delete(deletedFile);
            Assert.IsFalse(File.Exists(deletedFile));

            ZMAISkillSyncStatus statusAfterDelete = ZMAISkillInstaller.TryAutoInstall(m_TempProjectRoot, forceEnabled: true);
            Assert.AreEqual(ZMAISkillSyncStatus.Updated, statusAfterDelete);
            Assert.IsTrue(File.Exists(deletedFile), "Missing skill file must be self-healed on Updated.");
            AssertTargetFullyPopulated(agentsRoot, expectedStamp);
            AssertTargetFullyPopulated(claudeRoot, expectedStamp);

            // Subsequent call returns UpToDate
            Assert.AreEqual(ZMAISkillSyncStatus.UpToDate, ZMAISkillInstaller.TryAutoInstall(m_TempProjectRoot, forceEnabled: true));
        }

        [Test]
        public void TryAutoInstall_WhenDisabledByEnvVarOrEditorPrefs_ReturnsDisabledAndWritesNothing()
        {
            string prevEnv = Environment.GetEnvironmentVariable(ZMAISkillInstaller.DisableAutoInstallEnvVar);
            bool prevPref = ZMAISkillInstaller.AutoInstallAISkill;

            try
            {
                ZMAISkillInstaller.AutoInstallAISkill = true;

                // Env var = "1"
                Environment.SetEnvironmentVariable(ZMAISkillInstaller.DisableAutoInstallEnvVar, "1");
                Assert.IsTrue(ZMAISkillInstaller.IsDisabledByEnvironment());
                Assert.AreEqual(ZMAISkillSyncStatus.Disabled, ZMAISkillInstaller.TryAutoInstall(m_TempProjectRoot));
                Assert.IsFalse(Directory.Exists(GetAgentsTargetDir(m_TempProjectRoot)));
                Assert.IsFalse(Directory.Exists(GetClaudeTargetDir(m_TempProjectRoot)));

                // Env var = "TRUE" (case-insensitive)
                Environment.SetEnvironmentVariable(ZMAISkillInstaller.DisableAutoInstallEnvVar, "TRUE");
                Assert.IsTrue(ZMAISkillInstaller.IsDisabledByEnvironment());
                Assert.AreEqual(ZMAISkillSyncStatus.Disabled, ZMAISkillInstaller.TryAutoInstall(m_TempProjectRoot));

                // Clear env var, disable via EditorPrefs AutoInstallAISkill = false
                Environment.SetEnvironmentVariable(ZMAISkillInstaller.DisableAutoInstallEnvVar, null);
                Assert.IsFalse(ZMAISkillInstaller.IsDisabledByEnvironment());
                ZMAISkillInstaller.AutoInstallAISkill = false;
                Assert.AreEqual(ZMAISkillSyncStatus.Disabled, ZMAISkillInstaller.TryAutoInstall(m_TempProjectRoot));
                Assert.IsFalse(Directory.Exists(GetAgentsTargetDir(m_TempProjectRoot)));

                // Manual Force Re-sync still succeeds even when auto-install is disabled
                Environment.SetEnvironmentVariable(ZMAISkillInstaller.DisableAutoInstallEnvVar, "1");
                ZMAISkillInstallResult manualResult = ZMAISkillInstaller.InstallSkillToProject(m_TempProjectRoot, interactive: false);
                Assert.IsTrue(manualResult.Success, manualResult.ErrorMessage);
                Assert.AreEqual(ZMAISkillSyncStatus.Installed, manualResult.Status);
                AssertTargetFullyPopulated(GetAgentsTargetDir(m_TempProjectRoot), manualResult.Stamp);
                AssertTargetFullyPopulated(GetClaudeTargetDir(m_TempProjectRoot), manualResult.Stamp);
            }
            finally
            {
                Environment.SetEnvironmentVariable(ZMAISkillInstaller.DisableAutoInstallEnvVar, prevEnv);
                ZMAISkillInstaller.AutoInstallAISkill = prevPref;
            }
        }

        [Test]
        public void ZMAISkillInstaller_ExposesInitializeOnLoadMethodAndControlCenterSyncApi()
        {
            MethodInfo autoEntry = typeof(ZMAISkillInstaller).GetMethod(
                nameof(ZMAISkillInstaller.AutoSyncOnEditorLoad),
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(autoEntry, "AutoSyncOnEditorLoad entry method must exist.");
            Assert.IsNotNull(
                autoEntry.GetCustomAttribute<InitializeOnLoadMethodAttribute>(),
                "AutoSyncOnEditorLoad must be decorated with [InitializeOnLoadMethod].");

            MethodInfo menuMethod = typeof(ZMAISkillInstaller).GetMethod(
                nameof(ZMAISkillInstaller.InstallSkillMenu),
                BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(menuMethod, "InstallSkillMenu public API must remain available.");
            Assert.IsNull(
                menuMethod.GetCustomAttribute<MenuItem>(),
                "InstallSkillMenu is consolidated inside ZM/ZMUIKit/控制中心 (Control Center) without cluttering the 2-entry top menu bar.");
            Assert.AreEqual("ZM/ZMUIKit/控制中心 (Control Center)", ZMUIKitWindow.ControlCenterMenuPath);
        }

        private static string GetAgentsTargetDir(string projectRoot)
        {
            return Path.Combine(projectRoot, ".agents", "skills", ZMAISkillInstaller.SkillFolderName);
        }

        private static string GetClaudeTargetDir(string projectRoot)
        {
            return Path.Combine(projectRoot, ".claude", "skills", ZMAISkillInstaller.SkillFolderName);
        }

        private static void AssertTargetFullyPopulated(string targetDir, string expectedStamp)
        {
            Assert.IsTrue(Directory.Exists(targetDir), $"Target dir missing: {targetDir}");
            string stampPath = Path.Combine(targetDir, ZMAISkillInstaller.StampFileName);
            Assert.IsTrue(File.Exists(stampPath), $"Stamp file missing: {stampPath}");
            Assert.AreEqual(expectedStamp, File.ReadAllText(stampPath).Trim());

            for (int i = 0; i < ExpectedRelativeSkillFiles.Length; i++)
            {
                string filePath = Path.Combine(targetDir, ExpectedRelativeSkillFiles[i]);
                Assert.IsTrue(File.Exists(filePath), $"Deployed skill file missing: {filePath}");
                Assert.Greater(new FileInfo(filePath).Length, 0, $"Deployed skill file is empty: {filePath}");
            }
        }
    }
}
