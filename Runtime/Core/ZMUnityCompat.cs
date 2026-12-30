using TMPro;
using UnityEngine;

namespace ZM.UIKit.Core
{
    /// <summary>
    /// Cross-version Unity compatibility shims eliminating Unity 6 (<c>6000.x</c> / <c>com.unity.ugui 2.0+</c>)
    /// deprecation warnings (<c>CS0618</c>) while preserving 100% Unity 2021.3 &amp; 2022.3 LTS compatibility.
    /// </summary>
    public static class ZMUnityCompat
    {
        public static T FindFirstObject<T>(bool includeInactive = false) where T : Object
        {
#if UNITY_2023_1_OR_NEWER
            return Object.FindFirstObjectByType<T>(includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude);
#else
            return Object.FindObjectOfType<T>(includeInactive);
#endif
        }

        public static T[] FindAllObjects<T>(bool includeInactive = false) where T : Object
        {
#if UNITY_2023_1_OR_NEWER
            return Object.FindObjectsByType<T>(
                includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);
#else
            return Object.FindObjectsOfType<T>(includeInactive);
#endif
        }

        public static void SetWordWrapping(TMP_Text text, bool wrap)
        {
            if (text == null) return;
#if ZM_UIKIT_UGUI_2 || UNITY_2023_2_OR_NEWER
            text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
#else
            text.enableWordWrapping = wrap;
#endif
        }
    }
}
