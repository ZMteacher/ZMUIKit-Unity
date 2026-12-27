using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZM.UIKit.Core;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Components
{
    /// <summary>
    /// Commercial-grade multi-state Toggle inheriting <see cref="Selectable"/> with:
    /// - Zero-code visual state syncing (active/inactive node groups, Graphic color tint, ZMText color/bold/scale);
    /// - Pre-toggle interception delegate (<see cref="CanToggle"/>) for locked tabs or conditional checks;
    /// - Optional <see cref="ZMTabGroup"/> radio-group coordination;
    /// - Press scale (default 1.05x OutBack bounce via <see cref="IUITweenDriver"/>, zero Update());
    /// - Anti-spam cooldown and decoupled audio via <see cref="IUIAudioPlayer"/>.
    /// </summary>
#if UNITY_2021_2_OR_NEWER
    [Icon("Packages/com.zm.uikit/Editor/Icons/ZMToggle.png")]
#endif
    [DisallowMultipleComponent]
    public class ZMToggle : Selectable,
        IPointerClickHandler,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerExitHandler,
        IZMWindowVisibilityObserver
    {
        [Serializable]
        public sealed class ToggleEvent : UnityEvent<bool> { }

        [SerializeField] private bool m_IsOn;
        [SerializeField] private ZMTabGroup m_Group;

        [SerializeField] private GameObject[] m_ActiveObjects;
        [SerializeField] private GameObject[] m_InactiveObjects;

        [SerializeField] private bool m_UseColorTransition;
        [SerializeField] private Graphic m_TargetColorGraphic;
        [SerializeField] private Color m_OnColor = new Color(0.145f, 0.388f, 0.922f, 1f);
        [SerializeField] private Color m_OffColor = new Color(0.200f, 0.255f, 0.333f, 1f);

        [SerializeField] private bool m_UseTextStyleTransition;
        [SerializeField] private ZMText m_TargetText;
        [SerializeField] private Color m_TextOnColor = Color.white;
        [SerializeField] private Color m_TextOffColor = new Color(0.58f, 0.64f, 0.72f, 1f);
        [SerializeField] private bool m_BoldWhenOn = true;
        [Range(0.8f, 1.4f)]
        [SerializeField] private float m_OnTextScale = 1f;

        [SerializeField] private bool m_EnablePressScale = true;
        [Range(0.5f, 1.5f)]
        [SerializeField] private float m_PressedScale = ZMButton.DefaultPressedScale;
        [SerializeField] private float m_ScaleDuration = 0.08f;
        [SerializeField] private float m_CooldownOverride = -1f;
        [SerializeField] private ZMButtonSoundMode m_SoundMode = ZMButtonSoundMode.Default;
        [SerializeField] private string m_SoundKey;

        [SerializeField] private ToggleEvent m_OnValueChanged = new ToggleEvent();

        /// <summary>
        /// Pre-toggle interception delegate. Return <c>false</c> to block state flip (e.g. show locked Toast).
        /// </summary>
        public Func<ZMToggle, bool> CanToggle;

        public ToggleEvent OnValueChanged => m_OnValueChanged;

        public bool IsOn
        {
            get => m_IsOn;
            set => SetIsOn(value, sendCallback: true);
        }

        public ZMTabGroup Group
        {
            get => m_Group;
            set
            {
                if (m_Group == value) return;
                if (m_Group != null)
                {
                    m_Group.UnregisterToggle(this);
                }
                m_Group = value;
                if (m_Group != null && isActiveAndEnabled)
                {
                    m_Group.RegisterToggle(this);
                }
            }
        }

        public GameObject[] ActiveObjects
        {
            get => m_ActiveObjects;
            set { m_ActiveObjects = value; RefreshVisuals(); }
        }

        public GameObject[] InactiveObjects
        {
            get => m_InactiveObjects;
            set { m_InactiveObjects = value; RefreshVisuals(); }
        }

        public Graphic TargetColorGraphic
        {
            get => m_TargetColorGraphic;
            set { m_TargetColorGraphic = value; RefreshVisuals(); }
        }

        public bool UseColorTransition
        {
            get => m_UseColorTransition;
            set { m_UseColorTransition = value; RefreshVisuals(); }
        }

        public Color OnColor
        {
            get => m_OnColor;
            set { m_OnColor = value; RefreshVisuals(); }
        }

        public Color OffColor
        {
            get => m_OffColor;
            set { m_OffColor = value; RefreshVisuals(); }
        }

        public ZMText TargetText
        {
            get => m_TargetText;
            set { m_TargetText = value; RefreshVisuals(); }
        }

        public bool UseTextStyleTransition
        {
            get => m_UseTextStyleTransition;
            set { m_UseTextStyleTransition = value; RefreshVisuals(); }
        }

        public Color TextOnColor
        {
            get => m_TextOnColor;
            set { m_TextOnColor = value; RefreshVisuals(); }
        }

        public Color TextOffColor
        {
            get => m_TextOffColor;
            set { m_TextOffColor = value; RefreshVisuals(); }
        }

        public bool BoldWhenOn
        {
            get => m_BoldWhenOn;
            set { m_BoldWhenOn = value; RefreshVisuals(); }
        }

        public float OnTextScale
        {
            get => m_OnTextScale;
            set { m_OnTextScale = Mathf.Clamp(value, 0.8f, 1.4f); RefreshVisuals(); }
        }

        public bool EnablePressScale
        {
            get => m_EnablePressScale;
            set => m_EnablePressScale = value;
        }

        public float PressedScale
        {
            get => m_PressedScale;
            set => m_PressedScale = Mathf.Clamp(value, 0.5f, 1.5f);
        }

        public float EffectiveCooldown => m_CooldownOverride < 0f ? ZMButton.GlobalDefaultCooldown : m_CooldownOverride;

        public float CooldownOverride
        {
            get => m_CooldownOverride;
            set => m_CooldownOverride = value;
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
        private bool m_IsPointerDown;
        private Vector3 m_OriginalScale = Vector3.one;
        private bool m_HasOriginalScale;
        private ZMTweenHandle m_ScaleTween;
        private ZMWindowVisibilityScope m_VisibilityScope;

        protected override void Awake()
        {
            base.Awake();
            CaptureOriginalScale();
            RefreshVisuals();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            CaptureOriginalScale();
            if (m_Group != null)
            {
                m_Group.RegisterToggle(this);
            }
            if (Application.isPlaying)
            {
                RegisterVisibilityScope();
            }
            RefreshVisuals();
        }

        protected override void OnDisable()
        {
            UnregisterVisibilityScope();
            ResetPressAnimationState();
            base.OnDisable();
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            if (Application.isPlaying && isActiveAndEnabled)
            {
                UnregisterVisibilityScope();
                RegisterVisibilityScope();
            }
        }

        public void OnWindowVisibilityChanged(bool isVisible, ZMVisibilityReason reason)
        {
            if (!isVisible)
            {
                ResetPressAnimationState();
            }
        }

        private void ResetPressAnimationState()
        {
            if (m_ScaleTween.IsValid)
            {
                ZMUIKitServices.TweenDriver.Kill(m_ScaleTween);
                m_ScaleTween = default;
            }
            if (m_HasOriginalScale)
            {
                transform.localScale = m_OriginalScale;
            }
            m_IsPointerDown = false;
        }

        private void RegisterVisibilityScope()
        {
            m_VisibilityScope = GetComponentInParent<ZMWindowVisibilityScope>();
            m_VisibilityScope?.RegisterObserver(this);
        }

        private void UnregisterVisibilityScope()
        {
            if (m_VisibilityScope != null)
            {
                m_VisibilityScope.UnregisterObserver(this);
                m_VisibilityScope = null;
            }
        }

        protected override void OnDestroy()
        {
            if (m_Group != null)
            {
                m_Group.UnregisterToggle(this);
            }
            base.OnDestroy();
        }

        public void SetIsOnWithoutNotify(bool value)
        {
            SetIsOn(value, sendCallback: false);
        }

        public void SetIsOn(bool value, bool sendCallback = true)
        {
            if (m_Group != null && sendCallback)
            {
                if (value)
                {
                    m_Group.TrySelectToggle(this, instant: false);
                    return;
                }
                if (!m_Group.AllowSwitchOff)
                {
                    return;
                }
            }

            ApplyStateInternal(value, sendCallback);
        }

        internal void ApplyStateInternal(bool value, bool sendCallback)
        {
            bool changed = m_IsOn != value;
            m_IsOn = value;
            RefreshVisuals();

            if (changed && sendCallback)
            {
                m_OnValueChanged?.Invoke(m_IsOn);
            }
        }

        public void RefreshVisuals()
        {
            if (m_ActiveObjects != null)
            {
                for (int i = 0; i < m_ActiveObjects.Length; i++)
                {
                    GameObject go = m_ActiveObjects[i];
                    if (go != null && go.activeSelf != m_IsOn)
                    {
                        go.SetActive(m_IsOn);
                    }
                }
            }

            if (m_InactiveObjects != null)
            {
                for (int i = 0; i < m_InactiveObjects.Length; i++)
                {
                    GameObject go = m_InactiveObjects[i];
                    bool desired = !m_IsOn;
                    if (go != null && go.activeSelf != desired)
                    {
                        go.SetActive(desired);
                    }
                }
            }

            if (m_UseColorTransition)
            {
                Graphic g = m_TargetColorGraphic != null ? m_TargetColorGraphic : targetGraphic;
                if (g != null)
                {
                    g.color = m_IsOn ? m_OnColor : m_OffColor;
                }
            }

            if (m_UseTextStyleTransition && m_TargetText != null)
            {
                m_TargetText.color = m_IsOn ? m_TextOnColor : m_TextOffColor;
                if (m_BoldWhenOn)
                {
                    FontStyles st = m_TargetText.fontStyle;
                    m_TargetText.fontStyle = m_IsOn ? (st | FontStyles.Bold) : (st & ~FontStyles.Bold);
                }

                float desiredScale = m_IsOn ? m_OnTextScale : 1f;
                Vector3 nextScale = new Vector3(desiredScale, desiredScale, 1f);
                if (m_TargetText.rectTransform.localScale != nextScale)
                {
                    m_TargetText.rectTransform.localScale = nextScale;
                }
            }
        }

        public override void OnPointerDown(PointerEventData eventData)
        {
            base.OnPointerDown(eventData);
            if (!IsActive() || !IsInteractable() || eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            m_IsPointerDown = true;
            if (m_EnablePressScale)
            {
                AnimateScaleTo(m_OriginalScale * m_PressedScale);
            }
        }

        public override void OnPointerUp(PointerEventData eventData)
        {
            base.OnPointerUp(eventData);
            if (m_EnablePressScale && m_IsPointerDown)
            {
                AnimateScaleTo(m_OriginalScale);
            }
            m_IsPointerDown = false;
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            base.OnPointerExit(eventData);
            if (m_EnablePressScale && m_IsPointerDown)
            {
                AnimateScaleTo(m_OriginalScale);
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (!IsActive() || !IsInteractable())
            {
                PlayDisabledSound();
                return;
            }

            float now = Time.unscaledTime;
            float cd = EffectiveCooldown;
            if (cd > 0f && (now - m_LastClickTime) < cd)
            {
                return;
            }
            m_LastClickTime = now;

            if (CanToggle != null && !CanToggle.Invoke(this))
            {
                PlayDisabledSound();
                return;
            }

            if (m_Group != null)
            {
                bool switched = m_Group.TrySelectToggle(this, instant: false);
                if (switched)
                {
                    PlayToggleSound(m_IsOn);
                }
                else
                {
                    PlayDisabledSound();
                }
                return;
            }

            ApplyStateInternal(!m_IsOn, sendCallback: true);
            PlayToggleSound(m_IsOn);
        }

        private void CaptureOriginalScale()
        {
            if (!m_HasOriginalScale)
            {
                m_OriginalScale = transform.localScale;
                m_HasOriginalScale = true;
            }
        }

        private void AnimateScaleTo(Vector3 targetScale)
        {
            if (m_ScaleTween.IsValid)
            {
                ZMUIKitServices.TweenDriver.Kill(m_ScaleTween);
            }

            m_ScaleTween = ZMUIKitServices.TweenDriver.AnimateScale(
                transform,
                targetScale,
                m_ScaleDuration,
                ZMEaseType.OutBack,
                ignoreTimeScale: true);
        }

        private void PlayToggleSound(bool isOn)
        {
            switch (m_SoundMode)
            {
                case ZMButtonSoundMode.Mute:
                    return;
                case ZMButtonSoundMode.Override:
                    ZMUIKitServices.AudioPlayer.PlayUISound(m_SoundKey);
                    break;
                default:
                    ZMUIKitServices.AudioPlayer.PlayDefaultSound(
                        m_Group != null
                            ? ZMUIControlSoundKind.TabSwitch
                            : (isOn ? ZMUIControlSoundKind.ToggleOn : ZMUIControlSoundKind.ToggleOff));
                    break;
            }
        }

        private void PlayDisabledSound()
        {
            if (m_SoundMode == ZMButtonSoundMode.Default)
            {
                ZMUIKitServices.AudioPlayer.PlayDefaultSound(ZMUIControlSoundKind.ButtonDisabledClick);
            }
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            m_PressedScale = ZMUIKitSettings.DefaultButtonPressedScale;
            Graphic g = targetGraphic != null ? targetGraphic : GetComponent<Graphic>();
            if (g != null && g.raycastPadding == Vector4.zero)
            {
                g.raycastPadding = ZMUIKitSettings.DefaultButtonRaycastPadding;
            }
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            m_PressedScale = Mathf.Clamp(m_PressedScale, 0.5f, 1.5f);
            m_ScaleDuration = Mathf.Max(0f, m_ScaleDuration);
            m_OnTextScale = Mathf.Clamp(m_OnTextScale, 0.8f, 1.4f);
            RefreshVisuals();
        }
#endif
    }
}
