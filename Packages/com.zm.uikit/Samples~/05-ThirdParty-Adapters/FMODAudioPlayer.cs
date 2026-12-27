#if ZM_UIKIT_FMOD
using System.Collections.Generic;
using FMOD.Studio;
using FMODUnity;
using ZM.UIKit.SPI;

namespace ZM.UIKit.Samples.Adapters
{
    /// <summary>
    /// FMOD Studio adapter implementing <see cref="IUIAudioPlayer"/> via zero-AudioClip event paths.
    /// Define <c>ZM_UIKIT_FMOD</c> after installing FMOD for Unity.
    /// </summary>
    public sealed class FMODAudioPlayer : IUIAudioPlayer
    {
        private readonly Dictionary<ZMUIControlSoundKind, string> m_DefaultEventPaths =
            new Dictionary<ZMUIControlSoundKind, string>(8)
            {
                { ZMUIControlSoundKind.ButtonClick, "event:/UI/ButtonClick" },
                { ZMUIControlSoundKind.ButtonDisabledClick, "event:/UI/ButtonDisabled" },
                { ZMUIControlSoundKind.ToggleOn, "event:/UI/ToggleOn" },
                { ZMUIControlSoundKind.ToggleOff, "event:/UI/ToggleOff" },
                { ZMUIControlSoundKind.TabSwitch, "event:/UI/TabSwitch" },
                { ZMUIControlSoundKind.SliderTick, "event:/UI/SliderTick" },
                { ZMUIControlSoundKind.InputError, "event:/UI/InputError" }
            };

        private readonly Dictionary<int, EventInstance> m_ActiveInstances = new Dictionary<int, EventInstance>(16);
        private int m_NextHandle = 1;

        public void MapDefaultEventPath(ZMUIControlSoundKind kind, string fmodEventPath)
        {
            m_DefaultEventPaths[kind] = fmodEventPath;
        }

        public int PlayUISound(string soundKey, float volumeScale = 1f)
        {
            if (string.IsNullOrEmpty(soundKey)) return 0;

            EventInstance instance = RuntimeManager.CreateInstance(soundKey);
            instance.setVolume(volumeScale);
            instance.start();
            instance.release();

            int id = m_NextHandle++;
            m_ActiveInstances[id] = instance;
            return id;
        }

        public int PlayDefaultSound(ZMUIControlSoundKind kind, float volumeScale = 1f)
        {
            return m_DefaultEventPaths.TryGetValue(kind, out string path)
                ? PlayUISound(path, volumeScale)
                : 0;
        }

        public void Stop(int playHandle)
        {
            if (playHandle != 0 && m_ActiveInstances.TryGetValue(playHandle, out EventInstance instance))
            {
                m_ActiveInstances.Remove(playHandle);
                instance.stop(STOP_MODE.ALLOWFADEOUT);
            }
        }
    }
}
#endif
