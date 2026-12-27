using UnityEngine;
using UnityEngine.EventSystems;
using ZM.UIKit.Core;

namespace ZM.UIKit.Components
{
    public enum ZMTooltipTriggerMode : byte
    {
        [InspectorName("点击触发")]
        Click = 0,
        [InspectorName("长按触发")]
        LongPress = 1,
        [InspectorName("悬停触发")]
        Hover = 2
    }

    /// <summary>
    /// Zero-code trigger component attaching a <see cref="ZMTooltip"/> popup to any UI icon or button.
    /// Supports Click, LongPress (on-demand via <see cref="ZMUITickManager"/>, zero Update()), and Hover modes.
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMTooltipTrigger.png")]
#endif
    [DisallowMultipleComponent]
    public class ZMTooltipTrigger : MonoBehaviour,
        IPointerClickHandler,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerEnterHandler,
        IPointerExitHandler,
        IZMTickable
    {
        [SerializeField] private string m_Title = "道具详情";
        [TextArea(2, 5)]
        [SerializeField] private string m_Body = "支持彩色 Emoji ✨ 与富文本说明。";
        [SerializeField] private ZMTooltipPlacement m_PreferredPlacement = ZMTooltipPlacement.Top;
        [SerializeField] private ZMTooltipTriggerMode m_TriggerMode = ZMTooltipTriggerMode.Click;
        [SerializeField] private float m_LongPressDelay = 0.35f;
        [SerializeField] private ZMTooltip m_CustomTooltip;

        public int TickSlotIndex { get; set; } = -1;

        public string Title
        {
            get => m_Title;
            set => m_Title = value;
        }

        public string Body
        {
            get => m_Body;
            set => m_Body = value;
        }

        public ZMTooltipPlacement PreferredPlacement
        {
            get => m_PreferredPlacement;
            set => m_PreferredPlacement = value;
        }

        public ZMTooltipTriggerMode TriggerMode
        {
            get => m_TriggerMode;
            set => m_TriggerMode = value;
        }

        public float LongPressDelay
        {
            get => m_LongPressDelay;
            set => m_LongPressDelay = Mathf.Max(0.05f, value);
        }

        public ZMTooltip CustomTooltip
        {
            get => m_CustomTooltip;
            set => m_CustomTooltip = value;
        }

        private bool m_Holding;
        private float m_HoldElapsed;
        private bool m_LongPressShown;

        private void OnDisable()
        {
            CancelLongPress();
        }

        public void TriggerShow(bool instant = false)
        {
            RectTransform rt = transform as RectTransform;
            if (rt == null) return;

            if (m_CustomTooltip != null)
            {
                m_CustomTooltip.ShowTooltip(rt, m_Title, m_Body, m_PreferredPlacement, instant);
            }
            else
            {
                ZMTooltip tip = ZMTooltip.Show(rt, m_Title, m_Body, m_PreferredPlacement);
                if (tip != null && instant)
                {
                    tip.ShowTooltip(rt, m_Title, m_Body, m_PreferredPlacement, instant: true);
                }
            }
        }

        public void TriggerHide()
        {
            if (m_CustomTooltip != null)
            {
                m_CustomTooltip.HideTooltip();
            }
            else
            {
                ZMTooltip.Hide();
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (m_TriggerMode != ZMTooltipTriggerMode.Click) return;
            if (eventData.button != PointerEventData.InputButton.Left) return;
            TriggerShow();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (m_TriggerMode != ZMTooltipTriggerMode.LongPress) return;
            if (eventData.button != PointerEventData.InputButton.Left) return;

            m_Holding = true;
            m_HoldElapsed = 0f;
            m_LongPressShown = false;
            ZMUITickManager.Register(this);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (m_TriggerMode != ZMTooltipTriggerMode.LongPress) return;
            CancelLongPress();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (m_TriggerMode == ZMTooltipTriggerMode.Hover)
            {
                TriggerShow();
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (m_TriggerMode == ZMTooltipTriggerMode.Hover)
            {
                TriggerHide();
            }
            else if (m_TriggerMode == ZMTooltipTriggerMode.LongPress)
            {
                CancelLongPress();
            }
        }

        public void OnZMTick(float deltaTime, float unscaledDeltaTime)
        {
            if (!m_Holding || m_LongPressShown)
            {
                ZMUITickManager.Unregister(this);
                return;
            }

            m_HoldElapsed += unscaledDeltaTime;
            if (m_HoldElapsed >= m_LongPressDelay)
            {
                m_LongPressShown = true;
                m_Holding = false;
                ZMUITickManager.Unregister(this);
                TriggerShow();
            }
        }

        private void CancelLongPress()
        {
            m_Holding = false;
            m_HoldElapsed = 0f;
            ZMUITickManager.Unregister(this);
        }
    }
}
