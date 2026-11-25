using System.Collections.Generic;
using UnityEngine;

namespace Abyss.Audio
{
    public sealed partial class AudioManager
    {
        private sealed class SfxVoice
        {
            internal long id;
            internal AudioSource source;
            internal SfxCue cue;
            internal Transform follow;
            internal bool following, started, paused, manualPause, stopping;
            internal int startFrame;
            internal double requestedAt;
            internal float fadeDuration, fadeElapsed, fadeGain;
        }
        private readonly List<SfxVoice> sfxPool = new List<SfxVoice>();
        private readonly Dictionary<long, SfxVoice> sfxById = new Dictionary<long, SfxVoice>();
        private readonly Dictionary<SfxCue, double> sfxLastPlayed = new Dictionary<SfxCue, double>();
        private void InitializeSfxPool(int count)
        {
            for (int i = 0; i < count; i++) sfxPool.Add(new SfxVoice { source = CreateSource("SFX Voice " + i) });
        }
        public SfxHandle PlaySfx(SfxCue cue) => PlaySfxInternal(cue, Vector3.zero, null, false, false);
        public SfxHandle PlaySfxAt(SfxCue cue, Vector3 position) => PlaySfxInternal(cue, position, null, true, false);
        public SfxHandle PlaySfxFollowing(SfxCue cue, Transform target)
        {
            if (target == null) return default;
            return PlaySfxInternal(cue, target.position, target, true, true);
        }
        private SfxHandle PlaySfxInternal(SfxCue cue, Vector3 position, Transform follow, bool spatial, bool following)
        {
            if (!isActiveAndEnabled || cue == null) return default;
            AudioBusUtility.Validate(cue.Bus);
            double now = Time.realtimeSinceStartupAsDouble;
            if (sfxLastPlayed.TryGetValue(cue, out double last) && now - last < cue.Cooldown) return default;
            int concurrent = 0;
            foreach (var active in sfxById.Values) if (active.cue == cue) concurrent++;
            if (concurrent >= cue.MaxConcurrent) return default;
            var clip = cue.PickClip();
            if (clip == null) { Fail("SFX cue has no AudioClip: " + cue.name); return default; }
            SfxVoice voice = null;
            foreach (var candidate in sfxPool) if (candidate.id == 0) { voice = candidate; break; }
            if (voice == null && (config == null || config.Overflow == VoiceOverflow.StealLowerPriority))
            {
                foreach (var candidate in sfxPool)
                    if (candidate.cue.Priority < cue.Priority && (voice == null || candidate.cue.Priority < voice.cue.Priority ||
                        (candidate.cue.Priority == voice.cue.Priority && candidate.requestedAt < voice.requestedAt))) voice = candidate;
            }
            if (voice == null) return default;
            if (voice.id != 0) RecycleSfx(voice);
            voice.id = ++nextId; voice.cue = cue; voice.follow = follow; voice.following = following;
            voice.requestedAt = now; voice.fadeGain = 1;
            var source = voice.source;
            source.transform.position = position; source.clip = clip; source.loop = cue.Loop; source.pitch = cue.RandomPitch;
            source.spatialBlend = spatial ? 1 : cue.SpatialBlend; source.minDistance = cue.MinDistance;
            source.maxDistance = cue.MaxDistance; source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.priority = Mathf.Clamp(128 - cue.Priority, 0, 256); Route(source, cue.Bus);
            source.volume = cue.Volume * DirectBusGain(cue.Bus);
            sfxById.Add(voice.id, voice); sfxLastPlayed[cue] = now;
            if (clip.loadState == AudioDataLoadState.Unloaded && !clip.LoadAudioData())
            { Fail("Could not load SFX: " + cue.name); RecycleSfx(voice); return default; }
            ApplySfxPause(voice);
            return new SfxHandle(this, voice.id);
        }
        internal bool HasSfx(long id) => sfxById.ContainsKey(id);
        internal void StopSfxInstance(long id, float fadeOut)
        {
            if (!sfxById.TryGetValue(id, out var voice)) return;
            if (fadeOut <= 0 || !voice.started) { RecycleSfx(voice); return; }
            if (voice.stopping) return;
            voice.stopping = true; voice.fadeDuration = fadeOut; voice.fadeElapsed = 0;
        }
        internal void PauseSfxInstance(long id, bool value)
        { if (sfxById.TryGetValue(id, out var voice)) { voice.manualPause = value; ApplySfxPause(voice); } }
        internal bool TryGetSfx(long id, out SfxStatus status)
        {
            if (!sfxById.TryGetValue(id, out var voice)) { status = default; return false; }
            status = new SfxStatus(voice.cue, !voice.started && voice.source.clip.loadState != AudioDataLoadState.Loaded ?
                PlaybackState.Loading : voice.paused ? PlaybackState.Paused : PlaybackState.Playing, voice.cue.Bus);
            return true;
        }
        public bool TryGetSfxStatus(SfxHandle handle, out SfxStatus status) => handle.TryGetStatus(out status);
        public void StopSfx(AudioBus bus, float fadeOut = 0)
        {
            AudioBusUtility.Validate(bus);
            foreach (var voice in sfxPool)
                if (voice.id != 0 && AudioBusUtility.Contains(bus, voice.cue.Bus)) StopSfxInstance(voice.id, fadeOut);
        }
        private void ApplySfxPauses()
        { foreach (var voice in sfxPool) if (voice.id != 0) ApplySfxPause(voice); }
        private void ApplySfxPause(SfxVoice voice)
        {
            bool paused = voice.manualPause || IsPaused(voice.cue.Bus);
            if (paused)
            {
                if (voice.started && !voice.paused) voice.source.Pause();
                voice.paused = true;
            }
            else if (voice.source.clip.loadState == AudioDataLoadState.Loaded)
            {
                if (!voice.started) { voice.source.Play(); voice.started = true; voice.startFrame = Time.frameCount; }
                else if (voice.paused) voice.source.UnPause();
                voice.paused = false;
            }
        }
        private void TickSfx(float delta)
        {
            foreach (var voice in sfxPool)
            {
                if (voice.id == 0) continue;
                if (voice.following)
                {
                    if (voice.follow == null) { RecycleSfx(voice); continue; }
                    voice.source.transform.position = voice.follow.position;
                }
                var clip = voice.source.clip;
                if (clip == null || clip.loadState == AudioDataLoadState.Failed || (!voice.started && clip.loadState != AudioDataLoadState.Loaded &&
                    Time.realtimeSinceStartupAsDouble - voice.requestedAt > (config != null ? config.LoadTimeout : 15)))
                { Fail("SFX load failed or timed out: " + voice.cue.name); RecycleSfx(voice); continue; }
                ApplySfxPause(voice);
                if (voice.stopping)
                {
                    // Stopping is cleanup, so its envelope completes even while the voice is paused.
                    voice.fadeElapsed += delta;
                    voice.fadeGain = Mathf.Min(voice.fadeGain, 1 - Mathf.Clamp01(voice.fadeElapsed / voice.fadeDuration));
                    if (voice.fadeGain == 0) { RecycleSfx(voice); continue; }
                }
                voice.source.volume = voice.cue.Volume * voice.fadeGain * DirectBusGain(voice.cue.Bus);
                if (voice.started && !voice.paused && Time.frameCount > voice.startFrame + 1 && !voice.source.isPlaying)
                    RecycleSfx(voice);
            }
        }
        private void RecycleSfx(SfxVoice voice)
        {
            sfxById.Remove(voice.id); voice.source.Stop(); voice.source.clip = null;
            voice.id = 0; voice.cue = null; voice.follow = null;
            voice.following = voice.started = voice.paused = voice.manualPause = voice.stopping = false;
        }
    }
}
