using UnityEngine;

namespace ZM.UIKit.SPI
{
    public enum ZMUIControlSoundKind : byte
    {
        ButtonClick = 0,
        ButtonDisabledClick = 1,
        ToggleOn = 2,
        ToggleOff = 3,
        TabSwitch = 4,
        SliderTick = 5,
        InputError = 6
    }

    public enum ZMButtonSoundMode : byte
    {
        [InspectorName("默认音效")]
        Default = 0,
        [InspectorName("自定义音效 Key")]
        Override = 1,
        [InspectorName("静音")]
        Mute = 2
    }

    /// <summary>
    /// Audio SPI decoupled strictly via string keys so UI Prefabs never hold hard references to AudioClips.
    /// </summary>
    public interface IUIAudioPlayer
    {
        /// <summary>Plays a UI sound identified by key and returns an optional playback handle (0 if unsupported).</summary>
        int PlayUISound(string soundKey, float volumeScale = 1f);

        /// <summary>Plays the global default sound for a given control interaction kind.</summary>
        int PlayDefaultSound(ZMUIControlSoundKind kind, float volumeScale = 1f);

        /// <summary>Stops an active playback handle if supported by the audio backend.</summary>
        void Stop(int playHandle);
    }
}
