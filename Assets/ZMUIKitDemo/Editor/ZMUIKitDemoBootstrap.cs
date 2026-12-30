using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ZM.UIKit.Demo.Editor
{
    /// <summary>
    /// 当用户打开工程或切回已打开的 Unity Editor 触发脚本编译后，若当前场景为未修改的空 Untitled 场景，
    /// 自动打开 ZMUIKit 交互式 Demo 场景；同时提供顶部菜单随时一键打开或重建场景。
    /// </summary>
    [InitializeOnLoad]
    public static class ZMUIKitDemoBootstrap
    {
        private const string SessionAutoOpenedKey = "ZMUIKit_DemoAutoOpened_v1";

        static ZMUIKitDemoBootstrap()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += TryAutoOpenDemoScene;
        }

        private static void TryAutoOpenDemoScene()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SessionState.GetBool(SessionAutoOpenedKey, false)) return;
            if (!File.Exists(Path.GetFullPath(ZMUIKitDemoSceneBuilder.DemoScenePath))) return;

            Scene active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && !active.isDirty)
            {
                SessionState.SetBool(SessionAutoOpenedKey, true);
                EditorSceneManager.OpenScene(ZMUIKitDemoSceneBuilder.DemoScenePath, OpenSceneMode.Single);
                Debug.Log("[ZMUIKit] 已自动为您打开交互式 Demo 场景：Assets/ZMUIKitDemo/ZMUIKitDemo.unity，点击上方 ▶ Play 即可体验！");
            }
        }

        [MenuItem("ZM/ZMUIKit/Demo 开发工具/打开交互示例场景", false, 200)]
        public static void OpenDemoSceneMenu()
        {
            if (!File.Exists(Path.GetFullPath(ZMUIKitDemoSceneBuilder.DemoScenePath)))
            {
                ZMUIKitDemoSceneBuilder.BuildInteractiveDemoScene();
            }

            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(ZMUIKitDemoSceneBuilder.DemoScenePath, OpenSceneMode.Single);
            }
        }

        [MenuItem("ZM/ZMUIKit/Demo 开发工具/重建示例场景", false, 201)]
        public static void RebuildDemoSceneMenu()
        {
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog(
                "确认重建 ZMUIKit Demo 场景",
                "该操作会重新生成并覆盖 Assets/ZMUIKitDemo/ZMUIKitDemo.unity。\n是否继续？",
                "确认重建",
                "取消"))
            {
                return;
            }

            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                ZMUIKitDemoSceneBuilder.BuildInteractiveDemoScene();
                EditorSceneManager.OpenScene(ZMUIKitDemoSceneBuilder.DemoScenePath, OpenSceneMode.Single);
            }
        }
    }
}
