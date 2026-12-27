using System;
using UnityEngine;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Components
{
    public enum ZMRedDotDisplayMode : byte
    {
        [InspectorName("纯红点模式")]
        DotOnly = 0,
        [InspectorName("数字角标模式")]
        Number = 1,
        [InspectorName("NEW 徽标模式")]
        NewBadge = 2
    }

    /// <summary>
    /// Zero-Update RedDot badge view binding a slash-delimited <see cref="RedDotPath"/> to <see cref="ZMUIKitServices.RedDots"/>.
    /// Supports <c>DotOnly</c>, 0-GC <c>Number</c> (with configurable cap such as <c>99+</c>), and <c>NewBadge</c>.
    /// Automatically subscribes on OnEnable and unsubscribes on OnDisable.
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMRedDot.png")]
#endif
    [DisallowMultipleComponent]
    public class ZMRedDot : MonoBehaviour
    {
        [SerializeField] private string m_RedDotPath = "Main/Bag";
        [SerializeField] private ZMRedDotDisplayMode m_DisplayMode = ZMRedDotDisplayMode.Number;
        [SerializeField] private int m_MaxDisplayCount = 99;
        [SerializeField] private GameObject m_VisualRoot;
        [SerializeField] private ZMText m_CountText;

        private readonly char[] m_CountBuffer = new char[16];
        private Action<int> m_ApplyCountDelegate;
        private string m_SubscribedPath;
        private int m_LastCount = -1;

        public string RedDotPath
        {
            get => m_RedDotPath;
            set
            {
                if (m_RedDotPath == value) return;
                UnsubscribeCurrent();
                m_RedDotPath = value;
                if (isActiveAndEnabled)
                {
                    SubscribeCurrent();
                }
            }
        }

        public ZMRedDotDisplayMode DisplayMode
        {
            get => m_DisplayMode;
            set
            {
                m_DisplayMode = value;
                ApplyCount(m_LastCount < 0 ? 0 : m_LastCount);
            }
        }

        public int CurrentCount => m_LastCount < 0 ? 0 : m_LastCount;

        public void ConfigureVisuals(GameObject visualRoot, ZMText countText)
        {
            m_VisualRoot = visualRoot;
            m_CountText = countText;
        }

        private void OnEnable()
        {
            SubscribeCurrent();
        }

        private void OnDisable()
        {
            UnsubscribeCurrent();
        }

        private void SubscribeCurrent()
        {
            if (string.IsNullOrEmpty(m_RedDotPath))
            {
                ApplyCount(0);
                return;
            }

            m_SubscribedPath = m_RedDotPath;
            m_ApplyCountDelegate ??= ApplyCount;
            ZMUIKitServices.RedDots.Subscribe(m_SubscribedPath, m_ApplyCountDelegate, notifyImmediately: true);
        }

        private void UnsubscribeCurrent()
        {
            if (!string.IsNullOrEmpty(m_SubscribedPath))
            {
                if (m_ApplyCountDelegate != null)
                {
                    ZMUIKitServices.RedDots.Unsubscribe(m_SubscribedPath, m_ApplyCountDelegate);
                }
                m_SubscribedPath = null;
            }
        }

        private void ApplyCount(int count)
        {
            m_LastCount = count;
            bool visible = count > 0;

            if (m_VisualRoot != null)
            {
                if (m_VisualRoot.activeSelf != visible)
                {
                    m_VisualRoot.SetActive(visible);
                }
            }

            if (m_CountText == null) return;

            if (!visible || m_DisplayMode == ZMRedDotDisplayMode.DotOnly)
            {
                if (m_CountText.gameObject.activeSelf)
                {
                    m_CountText.gameObject.SetActive(false);
                }
                return;
            }

            if (!m_CountText.gameObject.activeSelf)
            {
                m_CountText.gameObject.SetActive(true);
            }

            if (m_DisplayMode == ZMRedDotDisplayMode.NewBadge)
            {
                m_CountText.text = "NEW";
                return;
            }

            // 0-GC numeric badge formatting (e.g. "12" or "99+")
            int cap = Mathf.Max(1, m_MaxDisplayCount);
            if (count > cap)
            {
                int len = ZMZeroGcFormatter.WriteInt(m_CountBuffer, 0, cap, false);
                m_CountBuffer[len++] = '+';
                m_CountText.SetCharArray(m_CountBuffer, 0, len);
            }
            else
            {
                int len = ZMZeroGcFormatter.WriteInt(m_CountBuffer, 0, count, false);
                m_CountText.SetCharArray(m_CountBuffer, 0, len);
            }
        }
    }
}
