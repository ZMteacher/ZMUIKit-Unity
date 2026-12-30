using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using ZM.UIKit.Core;

namespace ZM.UIKit.Demo.Editor
{
    /// <summary>
    /// 移动端真机防裁剪加固与 Android IL2CPP ARM64 APK 一键构建器。
    /// </summary>
    public static class ZMUIKitAndroidBuilder
    {
        public const string SdfDefaultMatAssetPath = "Packages/com.zm.uikit/Resources/Materials/ZMUI_SDF_Default.mat";
        public const string GuideMaskDefaultMatAssetPath = "Packages/com.zm.uikit/Resources/Materials/ZMUI_GuideMask_Default.mat";
        public const string TmpOuter2PassDefaultMatAssetPath = "Packages/com.zm.uikit/Resources/Materials/ZMTMP_SDF_Outer2Pass_Default.mat";
        public const string DefaultApkOutputPath = "Builds/ZMUIKitDemo.apk";

        [MenuItem("ZM/ZMUIKit/Demo 开发工具/构建 Android Demo APK (IL2CPP ARM64)", false, 220)]
        public static void BuildAndroidDemoFromMenu()
        {
            BuildAndroidApkInternal(DefaultApkOutputPath);
        }

        /// <summary>
        /// Batchmode 入口：完成 Shader 防裁剪资产、AlwaysIncludedShaders、Android PlayerSettings 加固并输出 APK。
        /// </summary>
        public static void BuildAndroidDemoFromCli()
        {
            try
            {
                string outputPath = GetCliArg("-zmApkOutput") ?? DefaultApkOutputPath;
                BuildAndroidApkInternal(outputPath);
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        private static void BuildAndroidApkInternal(string outputApkPath)
        {
            // 0. 绑定全部组件专属图标、确保全局配置资产就绪，并重建 Demo 场景
            ZM.UIKit.Editor.ZMComponentIconBinder.BindAllIcons();
            ZM.UIKit.Editor.ZMUIKitSettingsEditor.EnsureDefaultPackageSettingsAsset();
            ZMUIKitDemoSceneBuilder.BuildInteractiveDemoScene();

            // 1. 生成 Packages/com.zm.uikit/Resources/Materials/ 模板材质（根治真机 Shader 裁剪）
            EnsureSdfTemplateMaterialAsset();
            EnsureGuideMaskTemplateMaterialAsset();
            EnsureTmpOuter2PassTemplateMaterialAsset();

            // 2. 将核心 UI / TMP Shader 写入 GraphicsSettings.m_AlwaysIncludedShaders 双重防裁剪
            EnsureAlwaysIncludedShaders(new[]
            {
                ZMMaterialPool.SdfShaderName,
                ZMMaterialPool.TmpOuter2PassShaderName,
                ZM.UIKit.Components.ZMGuideMask.GuideMaskShaderName,
                "TextMeshPro/Sprite",
                "TextMeshPro/Mobile/Distance Field",
                "UI/Default"
            });

            // 3. 显式配置 Unity 内置 Android SDK / NDK / OpenJDK / Gradle 路径，避免 Batchmode 找不到工具链
            ConfigureAndroidToolchainPrefs();

            // 4. 配置移动端体验最佳的横屏、SafeArea 延伸与 IL2CPP ARM64 参数
            ConfigureMobilePlayerSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string fullOutput = Path.GetFullPath(outputApkPath);
            string outDir = Path.GetDirectoryName(fullOutput);
            if (!string.IsNullOrEmpty(outDir) && !Directory.Exists(outDir))
            {
                Directory.CreateDirectory(outDir);
            }

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            }

            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ZMUIKitDemoSceneBuilder.DemoScenePath },
                locationPathName = fullOutput,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            Debug.Log($"[ZMUIKitAndroidBuilder] Starting Android IL2CPP ARM64 build -> {fullOutput}");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Android build failed: result={summary.result}, errors={summary.totalErrors}, warnings={summary.totalWarnings}");
            }

            long apkBytes = File.Exists(fullOutput) ? new FileInfo(fullOutput).Length : 0L;
            Debug.Log(
                $"[ZMUIKitAndroidBuilder] Android APK build SUCCEEDED! " +
                $"size={apkBytes / (1024.0 * 1024.0):F2} MB ({apkBytes} bytes), " +
                $"time={summary.totalTime.TotalSeconds:F1}s, warnings={summary.totalWarnings}, path={fullOutput}");
        }

        public static void EnsureSdfTemplateMaterialAsset()
        {
            Shader sdfShader = Shader.Find(ZMMaterialPool.SdfShaderName);
            if (sdfShader == null)
            {
                throw new InvalidOperationException($"Cannot locate shader '{ZMMaterialPool.SdfShaderName}'.");
            }

            Material existing = AssetDatabase.LoadAssetAtPath<Material>(SdfDefaultMatAssetPath);
            if (existing != null)
            {
                if (existing.shader != sdfShader)
                {
                    existing.shader = sdfShader;
                    EditorUtility.SetDirty(existing);
                }
                return;
            }

            string fullDir = Path.GetDirectoryName(Path.GetFullPath(SdfDefaultMatAssetPath));
            if (!string.IsNullOrEmpty(fullDir) && !Directory.Exists(fullDir))
            {
                Directory.CreateDirectory(fullDir);
            }

            var mat = new Material(sdfShader)
            {
                name = "ZMUI_SDF_Default"
            };
            AssetDatabase.CreateAsset(mat, SdfDefaultMatAssetPath);
            EditorUtility.SetDirty(mat);
            Debug.Log($"[ZMUIKitAndroidBuilder] Created SDF anti-stripping template material: {SdfDefaultMatAssetPath}");
        }

        public static void EnsureGuideMaskTemplateMaterialAsset()
        {
            Shader guideShader = Shader.Find(ZM.UIKit.Components.ZMGuideMask.GuideMaskShaderName);
            if (guideShader == null)
            {
                throw new InvalidOperationException($"Cannot locate shader '{ZM.UIKit.Components.ZMGuideMask.GuideMaskShaderName}'.");
            }

            Material existing = AssetDatabase.LoadAssetAtPath<Material>(GuideMaskDefaultMatAssetPath);
            if (existing != null)
            {
                if (existing.shader != guideShader)
                {
                    existing.shader = guideShader;
                    EditorUtility.SetDirty(existing);
                }
                return;
            }

            string fullDir = Path.GetDirectoryName(Path.GetFullPath(GuideMaskDefaultMatAssetPath));
            if (!string.IsNullOrEmpty(fullDir) && !Directory.Exists(fullDir))
            {
                Directory.CreateDirectory(fullDir);
            }

            var mat = new Material(guideShader)
            {
                name = "ZMUI_GuideMask_Default"
            };
            AssetDatabase.CreateAsset(mat, GuideMaskDefaultMatAssetPath);
            EditorUtility.SetDirty(mat);
            Debug.Log($"[ZMUIKitAndroidBuilder] Created GuideMask anti-stripping template material: {GuideMaskDefaultMatAssetPath}");
        }

        public static void EnsureTmpOuter2PassTemplateMaterialAsset()
        {
            Shader outerShader = Shader.Find(ZMMaterialPool.TmpOuter2PassShaderName);
            if (outerShader == null)
            {
                throw new InvalidOperationException($"Cannot locate shader '{ZMMaterialPool.TmpOuter2PassShaderName}'.");
            }

            Material existing = AssetDatabase.LoadAssetAtPath<Material>(TmpOuter2PassDefaultMatAssetPath);
            if (existing != null)
            {
                if (existing.shader != outerShader)
                {
                    existing.shader = outerShader;
                    EditorUtility.SetDirty(existing);
                }
                return;
            }

            string fullDir = Path.GetDirectoryName(Path.GetFullPath(TmpOuter2PassDefaultMatAssetPath));
            if (!string.IsNullOrEmpty(fullDir) && !Directory.Exists(fullDir))
            {
                Directory.CreateDirectory(fullDir);
            }

            var mat = new Material(outerShader)
            {
                name = "ZMTMP_SDF_Outer2Pass_Default"
            };
            AssetDatabase.CreateAsset(mat, TmpOuter2PassDefaultMatAssetPath);
            EditorUtility.SetDirty(mat);
            Debug.Log($"[ZMUIKitAndroidBuilder] Created TMP 2-Pass Outer Outline template material: {TmpOuter2PassDefaultMatAssetPath}");
        }

        public static void EnsureAllCoreShadersIncluded()
        {
            EnsureSdfTemplateMaterialAsset();
            EnsureGuideMaskTemplateMaterialAsset();
            EnsureTmpOuter2PassTemplateMaterialAsset();
            EnsureAlwaysIncludedShaders(new[]
            {
                ZMMaterialPool.SdfShaderName,
                ZMMaterialPool.TmpOuter2PassShaderName,
                ZM.UIKit.Components.ZMGuideMask.GuideMaskShaderName,
                "TextMeshPro/Sprite",
                "TextMeshPro/Mobile/Distance Field",
                "UI/Default"
            });
        }

        private static void EnsureAlwaysIncludedShaders(string[] shaderNames)
        {
            UnityEngine.Object gfxObj = AssetDatabase.LoadMainAssetAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gfxObj == null) return;

            var so = new SerializedObject(gfxObj);
            SerializedProperty arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr == null || !arr.isArray) return;

            int added = 0;
            for (int s = 0; s < shaderNames.Length; s++)
            {
                Shader shader = Shader.Find(shaderNames[s]);
                if (shader == null)
                {
                    Debug.LogWarning($"[ZMUIKitAndroidBuilder] AlwaysIncludedShader not found: {shaderNames[s]}");
                    continue;
                }

                bool present = false;
                for (int i = 0; i < arr.arraySize; i++)
                {
                    if (arr.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                    {
                        present = true;
                        break;
                    }
                }

                if (!present)
                {
                    int idx = arr.arraySize;
                    arr.InsertArrayElementAtIndex(idx);
                    arr.GetArrayElementAtIndex(idx).objectReferenceValue = shader;
                    added++;
                }
            }

            if (added > 0)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
                Debug.Log($"[ZMUIKitAndroidBuilder] Added {added} shader(s) to GraphicsSettings AlwaysIncludedShaders.");
            }
        }

        private static void ConfigureAndroidToolchainPrefs()
        {
            string editorAppPath = EditorApplication.applicationPath; // .../Unity.exe (Windows) or .../Unity.app (macOS)
            string editorRoot = Path.GetDirectoryName(editorAppPath);
            string winAndroidPlayer = Path.Combine(editorRoot, "Data", "PlaybackEngines", "AndroidPlayer");
            string macAndroidPlayer = Path.Combine(editorRoot, "PlaybackEngines", "AndroidPlayer");
            string androidPlayer = Directory.Exists(winAndroidPlayer) ? winAndroidPlayer : macAndroidPlayer;

            string sdkPath = Path.Combine(androidPlayer, "SDK");
            string ndkPath = Path.Combine(androidPlayer, "NDK");
            string jdkPath = Path.Combine(androidPlayer, "OpenJDK");
            string gradlePath = Path.Combine(androidPlayer, "Tools", "gradle");

            if (Directory.Exists(sdkPath))
            {
                EditorPrefs.SetBool("SdkUseEmbedded", true);
                EditorPrefs.SetString("AndroidSdkRoot", sdkPath);
            }
            if (Directory.Exists(ndkPath))
            {
                EditorPrefs.SetBool("NdkUseEmbedded", true);
                EditorPrefs.SetString("AndroidNdkRoot", ndkPath);
                EditorPrefs.SetString("AndroidNdkRootR23b", ndkPath);
            }
            if (Directory.Exists(jdkPath))
            {
                EditorPrefs.SetBool("JdkUseEmbedded", true);
                EditorPrefs.SetString("JdkPath", jdkPath);
            }
            if (Directory.Exists(gradlePath))
            {
                EditorPrefs.SetBool("GradleUseEmbedded", true);
                EditorPrefs.SetString("GradlePath", gradlePath);
            }

            Debug.Log($"[ZMUIKitAndroidBuilder] Android toolchain configured: SDK={sdkPath}, NDK={ndkPath}, JDK={jdkPath}");
        }

        private static void ConfigureMobilePlayerSettings()
        {
            PlayerSettings.companyName = "ZM";
            PlayerSettings.productName = "ZMUIKit Demo";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.zm.uikit.demo");
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.Android.bundleVersionCode = 1;

            // 宽屏 2x2 仪表盘强制横屏自动旋转 + 允许延伸至刘海/挖孔安全区让 ZMSafeArea 真实生效
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.statusBarHidden = true;
            PlayerSettings.Android.renderOutsideSafeArea = true;

            // 锁定最稳的 OpenGLES3（避免部分 Adreno/MIUI 机型 Vulkan 交换链兼容性问题）
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });

            // IL2CPP + ARM64（实机验证 link.xml 与 AOT 兼容性）
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Android, ManagedStrippingLevel.Medium);
        }

        private static string GetCliArg(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], key, StringComparison.Ordinal))
                {
                    return args[i + 1];
                }
            }
            return null;
        }
    }
}
