using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZM.UIKit.SPI
{
    /// <summary>
    /// Zero-configuration default <see cref="IUIAudioPlayer"/> backed by a single lazy hidden <see cref="AudioSource"/>
    /// and key-based <see cref="AudioClip"/> caching through <see cref="ZMUIKitServices.AssetProvider"/>.
    /// </summary>
    public sealed class DefaultAudioPlayer : IUIAudioPlayer, IDisposable
    {
        private readonly Dictionary<ZMUIControlSoundKind, string> m_DefaultKeys =
            new Dictionary<ZMUIControlSoundKind, string>(8);

        private readonly Dictionary<string, UIAssetHandle<AudioClip>> m_ClipCache =
            new Dictionary<string, UIAssetHandle<AudioClip>>(16);

        private AudioSource m_AudioSource;

        public void SetDefaultSoundKey(ZMUIControlSoundKind kind, string soundKey)
        {
            if (string.IsNullOrEmpty(soundKey))
            {
                m_DefaultKeys.Remove(kind);
            }
            else
            {
                m_DefaultKeys[kind] = soundKey;
            }
        }

        public int PlayUISound(string soundKey, float volumeScale = 1f)
        {
            if (string.IsNullOrEmpty(soundKey) || !Application.isPlaying) return 0;

            if (!m_ClipCache.TryGetValue(soundKey, out UIAssetHandle<AudioClip> handle) || !handle.IsValid)
            {
                handle = ZMUIKitServices.AssetProvider.LoadSync<AudioClip>(soundKey);
                if (!handle.IsValid) return 0;
                m_ClipCache[soundKey] = handle;
            }

            AudioSource src = EnsureAudioSource();
            if (src == null) return 0;

            src.PlayOneShot(handle.Asset, Mathf.Clamp01(volumeScale));
            return handle.NativeId;
        }

        public int PlayDefaultSound(ZMUIControlSoundKind kind, float volumeScale = 1f)
        {
            return m_DefaultKeys.TryGetValue(kind, out string key)
                ? PlayUISound(key, volumeScale)
                : 0;
        }

        public void Stop(int playHandle)
        {
            if (m_AudioSource != null)
            {
                m_AudioSource.Stop();
            }
        }

        public void Dispose()
        {
            foreach (KeyValuePair<string, UIAssetHandle<AudioClip>> pair in m_ClipCache)
            {
                pair.Value.Release();
            }
            m_ClipCache.Clear();
            m_DefaultKeys.Clear();

            if (m_AudioSource != null)
            {
                GameObject go = m_AudioSource.gameObject;
                m_AudioSource = null;
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(go);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }

        private AudioSource EnsureAudioSource()
        {
            if (m_AudioSource != null) return m_AudioSource;

            var go = new GameObject("[ZMUIAudioPlayer]")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            UnityEngine.Object.DontDestroyOnLoad(go);
            m_AudioSource = go.AddComponent<AudioSource>();
            m_AudioSource.playOnAwake = false;
            m_AudioSource.spatialBlend = 0f;
            return m_AudioSource;
        }
    }
}
