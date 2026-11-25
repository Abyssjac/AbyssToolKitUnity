using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Abyss.Audio
{
    /// <summary>Standalone facade. Does not own an AudioListener or depend on a game singleton.</summary>
    [DisallowMultipleComponent]
    public sealed partial class AudioManager : MonoBehaviour
    {
        [SerializeField] private AudioManagerConfig config;
        public AudioManagerConfig Config => config;
        public event Action<MusicCue> MusicChanged;
        public event Action TransitionCompleted;
        public event Action<string> PlaybackFailed;
        public event Action<AudioBus> VolumeChanged;
        private readonly float[] busVolumes = new float[AudioBusUtility.Count];
        private readonly bool[] busMuted = new bool[AudioBusUtility.Count];
        private readonly Dictionary<long, AudioBus> pauses = new Dictionary<long, AudioBus>();
        private readonly AudioBusRoute[] routeMap = new AudioBusRoute[AudioBusUtility.Count];
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private AudioPauseHandle manualMusicPause;
        private long nextId;
        private bool initialized, mixerReady, wasTransitioning;
        private int mainThread;
        public int ActiveSfxCount => sfxById.Count;
        public int ActiveMusicOverrideCount => musicRequests.Count;
        public bool IsTransitioning => MusicIsTransitioning;

        private void Awake() { mainThread = Thread.CurrentThread.ManagedThreadId; EnsureInitialized(); }
        private void Start() { mixerReady = true; ApplyAllBusVolumes(); }
        private void Update()
        {
            TickMusic(Time.unscaledDeltaTime);
            TickSfx(Time.unscaledDeltaTime);
            bool changing = IsTransitioning;
            if (wasTransitioning && !changing) TransitionCompleted?.Invoke();
            wasTransitioning = changing;
        }

        /// <summary>Call on an inactive GameObject, before the manager is initialized.</summary>
        public void Configure(AudioManagerConfig value)
        {
            if (initialized) throw new InvalidOperationException("Configure the manager before Awake, on an inactive GameObject.");
            config = value;
        }

        private void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;
            for (int i = 0; i < busVolumes.Length; i++) busVolumes[i] = 1;
            if (config != null)
                foreach (var route in config.Routes ?? Array.Empty<AudioBusRoute>())
                {
                    if (route == null || (int)route.bus < 0 || (int)route.bus >= routeMap.Length) continue;
                    if (routeMap[(int)route.bus] != null) { Fail("Duplicate audio bus route: " + route.bus); continue; }
                    routeMap[(int)route.bus] = route;
                    busVolumes[(int)route.bus] = Mathf.Clamp01(route.initialVolume);
                }
            InitializeMusicPool(config != null ? config.MusicVoices : 4);
            InitializeSfxPool(config != null ? config.SfxVoices : 24);
        }

        private AudioSource CreateSource(string label)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false; source.loop = false; source.dopplerLevel = 0;
            return source;
        }

        private void Route(AudioSource source, AudioBus bus)
        {
            var route = routeMap[(int)bus];
            source.outputAudioMixerGroup = route != null ? route.group : null;
        }

        public float GetVolume(AudioBus bus) { AudioBusUtility.Validate(bus); return busVolumes[(int)bus]; }
        public bool IsMuted(AudioBus bus) { AudioBusUtility.Validate(bus); return busMuted[(int)bus]; }
        public void SetVolume(AudioBus bus, float volume01)
        {
            AudioBusUtility.Validate(bus);
            if (float.IsNaN(volume01) || float.IsInfinity(volume01)) throw new ArgumentOutOfRangeException(nameof(volume01));
            float value = Mathf.Clamp01(volume01);
            if (busVolumes[(int)bus] == value) return;
            busVolumes[(int)bus] = value; ApplyBusVolume(bus); VolumeChanged?.Invoke(bus);
        }
        public void SetMuted(AudioBus bus, bool muted)
        {
            AudioBusUtility.Validate(bus);
            if (busMuted[(int)bus] == muted) return;
            busMuted[(int)bus] = muted; ApplyBusVolume(bus); VolumeChanged?.Invoke(bus);
        }
        private void ApplyAllBusVolumes() { for (int i = 0; i < routeMap.Length; i++) ApplyBusVolume((AudioBus)i); }
        private void ApplyBusVolume(AudioBus bus)
        {
            if (!mixerReady || config == null || config.Mixer == null) return;
            var route = routeMap[(int)bus];
            if (route == null || string.IsNullOrEmpty(route.volumeParameter)) return;
            float v = busMuted[(int)bus] ? 0 : busVolumes[(int)bus];
            if (!config.Mixer.SetFloat(route.volumeParameter, v <= 0 ? -80 : 20 * Mathf.Log10(v)))
                Fail("AudioMixer parameter was not found: " + route.volumeParameter);
        }
        // When no mixer routing is supplied, direct source gains keep this package usable in isolation.
        private float DirectBusGain(AudioBus bus)
        {
            float result = 1;
            for (int i = 0; i < busVolumes.Length; i++)
            {
                if (!AudioBusUtility.Contains((AudioBus)i, bus)) continue;
                var route = routeMap[i];
                bool handledByMixer = config != null && config.Mixer != null && route != null && route.group != null &&
                    !string.IsNullOrEmpty(route.volumeParameter) && routeMap[(int)bus]?.group != null;
                if (!handledByMixer) result *= busMuted[i] ? 0 : busVolumes[i];
            }
            return result;
        }

        public AudioPauseHandle AcquirePause(AudioBus bus)
        {
            AudioBusUtility.Validate(bus);
            long id = ++nextId; pauses.Add(id, bus); ApplyPauses();
            return new AudioPauseHandle(this, id);
        }
        internal void ReleasePause(long id) { if (pauses.Remove(id)) ApplyPauses(); }
        public void PauseMusic() { if (manualMusicPause == null) manualMusicPause = AcquirePause(AudioBus.Music); }
        public void ResumeMusic() { manualMusicPause?.Dispose(); manualMusicPause = null; }
        public bool IsPaused(AudioBus bus)
        {
            AudioBusUtility.Validate(bus);
            foreach (var parent in pauses.Values) if (AudioBusUtility.Contains(parent, bus)) return true;
            return false;
        }
        private void ApplyPauses() { ApplyMusicPauses(); ApplySfxPauses(); }

        /// <summary>Must be called from Unity's main thread. Unity performs audio loading, not Task.Run.</summary>
        public async Task<bool> PrepareMusicAsync(MusicCue cue, CancellationToken cancellationToken = default)
        {
            if (Thread.CurrentThread.ManagedThreadId != mainThread)
                throw new InvalidOperationException("Audio preparation must start on Unity's main thread.");
            CancellationToken lifetimeToken = lifetime.Token;
            cancellationToken.ThrowIfCancellationRequested(); lifetimeToken.ThrowIfCancellationRequested();
            if (cue == null || cue.Clip == null) { Fail("Music cue has no AudioClip."); return false; }
            var clip = cue.Clip;
            if (clip.loadState == AudioDataLoadState.Unloaded && !clip.LoadAudioData())
            { Fail("Could not start loading " + cue.name); return false; }
            double deadline = Time.realtimeSinceStartupAsDouble + (config != null ? config.LoadTimeout : 15);
            while (clip != null && clip.loadState == AudioDataLoadState.Loading)
            {
                cancellationToken.ThrowIfCancellationRequested(); lifetimeToken.ThrowIfCancellationRequested();
                if (Time.realtimeSinceStartupAsDouble > deadline) { Fail("Music preparation timed out: " + cue.name); return false; }
                await Task.Yield();
            }
            cancellationToken.ThrowIfCancellationRequested(); lifetimeToken.ThrowIfCancellationRequested();
            bool loaded = clip != null && clip.loadState == AudioDataLoadState.Loaded;
            if (!loaded) Fail("Music preparation failed: " + cue.name);
            return loaded;
        }

        public void StopAll()
        {
            StopAllMusic(); StopSfx(AudioBus.Master);
            pauses.Clear(); manualMusicPause = null; wasTransitioning = false;
        }
        private void Fail(string message) { Debug.LogWarning("[Abyss Audio] " + message, this); PlaybackFailed?.Invoke(message); }
        private void OnDisable() { StopAll(); }
        private void OnDestroy() { lifetime.Cancel(); lifetime.Dispose(); }
    }
}
