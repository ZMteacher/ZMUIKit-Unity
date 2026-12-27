using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZM.UIKit.Tests
{
    /// <summary>
    /// Test-only MonoBehaviour inside the runtime test assembly (gated by UNITY_INCLUDE_TESTS) so Unity
    /// serializes it cleanly into Prefabs to verify lossless reference &amp; Button.onClick migration.
    /// </summary>
    public sealed class ZMMigrationRefHolder : MonoBehaviour
    {
        public Button TargetButton;
        public Image TargetImage;
        public TextMeshProUGUI TargetText;

        public void OnButtonClicked()
        {
        }
    }
}
