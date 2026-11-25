using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Abyss.Audio
{
    [Serializable]
    public sealed class AudioBusRoute
    {
        public AudioBus bus;
        public AudioMixerGroup group;
        public string volumeParameter;
        [Range(0, 1)] public float initialVolume = 1;
    }

    [CreateAssetMenu(menuName = "Abyss/Audio/Manager Config", fileName = "AudioManagerConfig")]
    public sealed class AudioManagerConfig : ScriptableObject
    {
        [SerializeField] private AudioMixer mixer;
        [SerializeField] private AudioBusRoute[] routes = new AudioBusRoute[0];
        [SerializeField, Min(2)] private int musicVoices = 4;
        [SerializeField, Min(1)] private int sfxVoices = 24;
        [SerializeField, Min(1)] private int maximumMusicRequests = 16;
        [SerializeField] private VoiceOverflow overflow = VoiceOverflow.StealLowerPriority;
        [SerializeField, Min(0.1f)] private float loadTimeout = 15;
        public AudioMixer Mixer => mixer;
        public AudioBusRoute[] Routes => routes;
        public int MusicVoices => Mathf.Clamp(musicVoices, 2, 16);
        public int SfxVoices => Mathf.Clamp(sfxVoices, 1, 256);
        public int MaximumMusicRequests => Mathf.Clamp(maximumMusicRequests, 1, 128);
        public VoiceOverflow Overflow => overflow;
        public float LoadTimeout => Mathf.Max(0.1f, loadTimeout);
    }
}
