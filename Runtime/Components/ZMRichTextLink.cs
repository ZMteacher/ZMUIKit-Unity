using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// Clickable rich-text <c>&lt;link="id"&gt;text&lt;/link&gt;</c> handler for <see cref="ZMText"/> with:
    /// - Automatic Overlay vs Camera Canvas event camera resolution;
    /// - Built-in anti-spam cooldown &amp; decoupled <see cref="IUIAudioPlayer"/> click sound key;
    /// - Automatic filtering of internal <c>__zmbtn_</c> inline button placeholder anchors;
    /// - Zero Update() overhead (pure pointer event driven).
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMRichTextLink.png")]
#endif
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ZMText))]
    public class ZMRichTextLink : MonoBehaviour, IPointerClickHandler
    {
        [Serializable]
        public sealed class RichTextLinkEvent : UnityEvent<string, string> { }

        [SerializeField] private ZMText m_TargetText;
        [SerializeField] private float m_ClickCooldown = 0.2f;
        [SerializeField] private ZMButtonSoundMode m_SoundMode = ZMButtonSoundMode.Default;
        [SerializeField] private string m_SoundKey;
        [SerializeField] private RichTextLinkEvent m_OnLinkClicked = new RichTextLinkEvent();

        public RichTextLinkEvent OnLinkClicked => m_OnLinkClicked;

        public ZMText TargetText
        {
            get => m_TargetText != null ? m_TargetText : (m_TargetText = GetComponent<ZMText>());
            set => m_TargetText = value;
        }

        public float ClickCooldown
        {
            get => m_ClickCooldown;
            set => m_ClickCooldown = Mathf.Max(0f, value);
        }

        public ZMButtonSoundMode SoundMode
        {
            get => m_SoundMode;
            set => m_SoundMode = value;
        }

        public string SoundKey
        {
            get => m_SoundKey;
            set => m_SoundKey = value;
        }

        private float m_LastClickTime = -999f;

        private void Awake()
        {
            if (m_TargetText == null)
            {
                m_TargetText = GetComponent<ZMText>();
            }
            if (m_TargetText != null && !m_TargetText.raycastTarget)
            {
                m_TargetText.raycastTarget = true;
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;

            ZMText text = TargetText;
            if (text == null) return;

            Camera cam = ResolveEventCamera(text, eventData.pressEventCamera);
            TryHandleClickAtScreenPosition(eventData.position, cam);
        }

        /// <summary>
        /// Performs link hit-testing at <paramref name="screenPosition"/> and invokes <see cref="OnLinkClicked"/> if matched.
        /// </summary>
        public bool TryHandleClickAtScreenPosition(Vector2 screenPosition, Camera eventCamera)
        {
            ZMText text = TargetText;
            if (text == null) return false;

            float now = Time.unscaledTime;
            if (m_ClickCooldown > 0f && (now - m_LastClickTime) < m_ClickCooldown)
            {
                return false;
            }

            int linkIndex = TMP_TextUtilities.FindIntersectingLink(text, screenPosition, eventCamera);
            if (linkIndex < 0 || text.textInfo == null || linkIndex >= text.textInfo.linkCount)
            {
                return false;
            }

            TMP_LinkInfo linkInfo = text.textInfo.linkInfo[linkIndex];
            string linkId = linkInfo.GetLinkID();
            if (string.IsNullOrEmpty(linkId) || linkId.StartsWith(ZMText.InlineButtonLinkPrefix, StringComparison.Ordinal))
            {
                return false;
            }

            string linkText = linkInfo.GetLinkText();
            m_LastClickTime = now;
            PlayClickSound();
            m_OnLinkClicked?.Invoke(linkId, linkText);
            return true;
        }

        private static Camera ResolveEventCamera(ZMText text, Camera pointerCamera)
        {
            return ZMVertexChannelPacker.ResolveCanvasCamera(text, pointerCamera);
        }

        private void PlayClickSound()
        {
            switch (m_SoundMode)
            {
                case ZMButtonSoundMode.Mute:
                    return;
                case ZMButtonSoundMode.Override:
                    ZMUIKitServices.AudioPlayer.PlayUISound(m_SoundKey);
                    break;
                default:
                    ZMUIKitServices.AudioPlayer.PlayDefaultSound(ZMUIControlSoundKind.ButtonClick);
                    break;
            }
        }
    }
}
