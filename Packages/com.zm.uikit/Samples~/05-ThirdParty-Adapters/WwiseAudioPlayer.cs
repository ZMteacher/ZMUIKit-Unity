#if ZM_UIKIT_WWISE
using System.Collections.Generic;
using UnityEngine;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Samples.Adapters
{
    /// <summary>
    /// Audiokinetic Wwise adapter implementing <see cref="IUIAudioPlayer"/> via zero-AudioClip string event keys.
    /// Define <c>ZM_UIKIT_WWISE</c> after installing the Wwise Unity Integration.
    /// </summary>
    public sealed class WwiseAudioPlayer : IUIAudioPlayer
    {
        private readonly GameObject m_EmitterObject;
        private readonly Dictionary<ZMUIControlSoundKind, string> m_DefaultEventMap =
            new Dictionary<ZMUIControlSoundKind, string>(8)
            {
                { ZMUIControlSoundKind.ButtonClick, "Play_UI_Button_Click" },
                { ZMUIControlSoundKind.ButtonDisabledClick, "Play_UI_Button_Disabled" },
                { ZMUIControlSoundKind.ToggleOn, "Play_UI_Toggle_On" },
                { ZMUIControlSoundKind.ToggleOff, "Play_UI_Toggle_Off" },
                { ZMUIControlSoundKind.TabSwitch, "Play_UI_Tab_Switch" },
                { ZMUIControlSoundKind.SliderTick, "Play_UI_Slider_Tick" },
                { ZMUIControlSoundKind.InputError, "Play_UI_Input_Error" }
            };

        public WwiseAudioPlayer(GameObject uiEmitterGameObject)
        {
            m_EmitterObject = uiEmitterGameObject;
        }

        public void MapDefaultEvent(ZMUIControlSoundKind kind, string wwiseEventName)
        {
            m_DefaultEventMap[kind] = wwiseEventName;
        }

        public int PlayUISound(string soundKey, float volumeScale = 1f)
        {
            if (string.IsNullOrEmpty(soundKey) || m_EmitterObject == null) return 0;
            uint playingId = AkSoundEngine.PostEvent(soundKey, m_EmitterObject);
            return unchecked((int)playingId);
        }

        public int PlayDefaultSound(ZMUIControlSoundKind kind, float volumeScale = 1f)
        {
            return m_DefaultEventMap.TryGetValue(kind, out string evt)
                ? PlayUISound(evt, volumeScale)
                : 0;
        }

        public void Stop(int playHandle)
        {
            if (playHandle != 0)
            {
                AkSoundEngine.StopPlayingID(unchecked((uint)playHandle));
            }
        }
    }
}
#endif
