using System.Collections.Generic;
using UnityEngine;

namespace Abyss.Audio
{
    public sealed partial class AudioManager
    {
        private sealed class MusicRequest
        {
            internal long id;
            internal int priority;
            internal MusicPlayback playback;
            internal MusicTransition transition;
        }
        private sealed class MusicPlayback
        {
            internal MusicCue cue;
            internal AudioSource source;
            internal int sample, startFrame;
            internal float gain, from, target, duration, elapsed;
            internal double loadStarted;
            internal bool started, paused, failed, completed;
            internal bool Fading => gain != target;
        }
        private readonly Dictionary<long, MusicRequest> musicRequests = new Dictionary<long, MusicRequest>();
        private readonly List<MusicPlayback> musicPlaybacks = new List<MusicPlayback>();
        private readonly List<AudioSource> musicPool = new List<AudioSource>();
        private MusicRequest baseMusic, pendingBase, selectedRequest;
        private MusicPlayback selectedPlayback;
        private bool MusicIsTransitioning
        {
            get { foreach (var p in musicPlaybacks) if (p.Fading) return true; return false; }
        }
        private void InitializeMusicPool(int count)
        { for (int i = 0; i < count; i++) musicPool.Add(CreateSource("Music Voice " + i)); }

        public void PlayMusic(MusicCue cue) { if (cue != null) PlayMusic(cue, cue.Transition); }
        public void PlayMusic(MusicCue cue, MusicTransition transition)
        {
            if (!isActiveAndEnabled) return;
            if (cue == null || cue.Clip == null) { Fail("Music cue has no AudioClip."); return; }
            if (baseMusic != null && baseMusic.playback.cue == cue && !baseMusic.playback.completed && !baseMusic.playback.failed)
            { pendingBase = null; return; }
            var request = new MusicRequest { playback = GetPlayback(cue), transition = transition, priority = int.MinValue };
            if (Ready(request)) { baseMusic = request; pendingBase = null; }
            else pendingBase = request;
            ReconcileMusic(transition);
        }
        public void StopBaseMusic(float fadeOut = 1)
        { baseMusic = pendingBase = null; ReconcileMusic(new MusicTransition(fadeOut, fadeOut)); }
        public MusicOverrideHandle PushMusic(MusicCue cue)
        { return PushMusic(cue, new MusicRequestOptions(0, cue != null ? cue.Transition : default)); }
        public MusicOverrideHandle PushMusic(MusicCue cue, MusicRequestOptions options)
        {
            if (!isActiveAndEnabled) return new MusicOverrideHandle(null, 0);
            if (cue == null || cue.Clip == null) { Fail("Music cue has no AudioClip."); return new MusicOverrideHandle(null, 0); }
            if (musicRequests.Count >= (config != null ? config.MaximumMusicRequests : 16))
            { Fail("Music override request limit reached."); return new MusicOverrideHandle(null, 0); }
            long id = ++nextId;
            musicRequests.Add(id, new MusicRequest { id = id, priority = options.priority,
                playback = GetPlayback(cue), transition = options.transition });
            ReconcileMusic(options.transition);
            return new MusicOverrideHandle(this, id);
        }
        internal bool HasMusicRequest(long id) => musicRequests.ContainsKey(id);
        internal void ReleaseMusic(long id)
        {
            if (musicRequests.TryGetValue(id, out var request)) ReleaseMusic(id, request.transition);
        }
        internal void ReleaseMusic(long id, MusicTransition transition)
        { if (musicRequests.Remove(id)) ReconcileMusic(transition); }

        private MusicPlayback GetPlayback(MusicCue cue)
        {
            foreach (var p in musicPlaybacks)
                if (p.cue == cue && !p.failed && !p.completed) return p;
            var playback = new MusicPlayback { cue = cue, loadStarted = Time.realtimeSinceStartupAsDouble };
            musicPlaybacks.Add(playback);
            if (cue.Clip.loadState == AudioDataLoadState.Unloaded && !cue.Clip.LoadAudioData())
            { playback.failed = true; Fail("Could not start loading " + cue.name); }
            return playback;
        }
        private bool Referenced(MusicPlayback p)
        {
            if (baseMusic != null && baseMusic.playback == p || pendingBase != null && pendingBase.playback == p) return true;
            foreach (var request in musicRequests.Values) if (request.playback == p) return true;
            return false;
        }
        private bool Ready(MusicRequest request) => request != null && !request.playback.failed &&
            !request.playback.completed && request.playback.cue != null && request.playback.cue.Clip != null &&
            request.playback.cue.Clip.loadState == AudioDataLoadState.Loaded;

        private void ReconcileMusic(MusicTransition transition)
        {
            MusicRequest winner = Ready(baseMusic) ? baseMusic : null;
            foreach (var request in musicRequests.Values)
                if (Ready(request) && (winner == null || winner == baseMusic || request.priority > winner.priority ||
                    (request.priority == winner.priority && request.id > winner.id))) winner = request;
            // Keep the audible previous track while its replacement is still loading.
            if (winner == null && selectedPlayback != null && !selectedPlayback.failed && !selectedPlayback.completed)
            {
                bool pending = pendingBase != null || baseMusic != null && !baseMusic.playback.failed && !baseMusic.playback.completed;
                foreach (var request in musicRequests.Values) pending |= !request.playback.failed && !request.playback.completed;
                if (pending) return;
            }
            var next = winner?.playback;
            selectedRequest = winner;
            if (selectedPlayback == next) return;
            if (next != null && !AttachMusicVoice(next)) return;
            selectedPlayback = next;
            foreach (var p in musicPlaybacks) SetMusicFade(p, p == next ? 1 : 0, p == next ? transition.fadeIn : transition.fadeOut);
            ApplyMusicPauses();
            MusicChanged?.Invoke(next != null ? next.cue : null);
        }
        private bool AttachMusicVoice(MusicPlayback playback)
        {
            if (playback.source != null) return true;
            AudioSource available = null;
            foreach (var candidate in musicPool)
            {
                bool occupied = false;
                foreach (var p in musicPlaybacks) if (p.source == candidate) { occupied = true; break; }
                if (!occupied) { available = candidate; break; }
            }
            if (available == null)
            {
                MusicPlayback victim = null;
                foreach (var p in musicPlaybacks)
                    if (p.source != null && p != selectedPlayback && p != playback && (victim == null || p.gain < victim.gain)) victim = p;
                if (victim == null) { Fail("No music voice available."); return false; }
                available = victim.source; DetachMusicVoice(victim); victim.gain = victim.target = 0;
            }
            playback.source = available; available.clip = playback.cue.Clip; available.loop = playback.cue.Loop;
            playback.started = false; playback.paused = false;
            available.pitch = 1; available.spatialBlend = 0; available.volume = 0; Route(available, AudioBus.Music);
            return true;
        }
        private void DetachMusicVoice(MusicPlayback p)
        {
            if (p.source == null) return;
            if (p.started) p.sample = p.source.timeSamples;
            p.source.Stop(); p.source.clip = null; p.source = null; p.paused = false;
        }
        private void SetMusicFade(MusicPlayback p, float target, float duration)
        {
            p.from = p.gain; p.target = target; p.duration = Mathf.Max(0, duration); p.elapsed = 0;
            if (p.duration == 0) p.gain = target;
        }
        private void ApplyMusicPauses()
        {
            bool busPaused = IsPaused(AudioBus.Music);
            foreach (var p in musicPlaybacks)
            {
                if (p.source == null || p.failed || p.completed) continue;
                bool shouldPause = busPaused || (p != selectedPlayback && p.gain == 0);
                if (shouldPause)
                {
                    if (p.started && !p.paused) { p.sample = p.source.timeSamples; p.source.Pause(); }
                    p.paused = true;
                }
                else if (!p.started)
                {
                    p.source.timeSamples = Mathf.Clamp(p.sample, 0, p.cue.Clip.samples - 1);
                    p.source.Play(); p.started = true; p.paused = false; p.startFrame = Time.frameCount;
                }
                else if (p.paused)
                {
                    // A retained source resumes directly; a recycled source needs Play at its stored position.
                    p.source.UnPause();
                    p.paused = false; p.startFrame = Time.frameCount;
                }
                p.source.volume = p.gain * p.cue.Volume * DirectBusGain(AudioBus.Music);
            }
        }
        private void TickMusic(float delta)
        {
            bool loaded = false;
            foreach (var p in musicPlaybacks)
            {
                if (p.failed || p.completed || p.cue == null) continue;
                var clip = p.cue.Clip;
                if (clip == null || clip.loadState == AudioDataLoadState.Failed ||
                    (clip.loadState != AudioDataLoadState.Loaded && Time.realtimeSinceStartupAsDouble - p.loadStarted > (config != null ? config.LoadTimeout : 15)))
                { p.failed = true; Fail("Music load failed or timed out: " + p.cue.name); loaded = true; continue; }
                if (p.source == null && clip.loadState == AudioDataLoadState.Loaded && Referenced(p)) loaded = true;
                if (p.source != null && p.started && !p.paused && !p.cue.Loop &&
                    Time.frameCount > p.startFrame + 1 && !p.source.isPlaying)
                { p.completed = true; loaded = true; }
            }
            if (pendingBase != null)
            {
                if (Ready(pendingBase)) { baseMusic = pendingBase; pendingBase = null; loaded = true; }
                else if (pendingBase.playback.failed) pendingBase = null;
            }
            if (loaded)
            {
                // Deferred loading uses the winning request's configured transition.
                MusicRequest desired = baseMusic;
                foreach (var r in musicRequests.Values)
                    if (Ready(r) && (desired == null || desired == baseMusic || r.priority > desired.priority ||
                        (r.priority == desired.priority && r.id > desired.id))) desired = r;
                ReconcileMusic(desired != null ? desired.transition : new MusicTransition(1, 1));
            }
            bool frozen = IsPaused(AudioBus.Music);
            for (int i = musicPlaybacks.Count - 1; i >= 0; i--)
            {
                var p = musicPlaybacks[i];
                if (!frozen && p.Fading)
                {
                    p.elapsed += delta;
                    float t = p.duration <= 0 ? 1 : Mathf.Clamp01(p.elapsed / p.duration);
                    p.gain = Mathf.Lerp(p.from, p.target, Mathf.SmoothStep(0, 1, t));
                    if (t >= 1) p.gain = p.target;
                }
                if (p.source != null) p.source.volume = p.gain * p.cue.Volume * DirectBusGain(AudioBus.Music);
                if (p.gain == 0 && p.target == 0 && (!Referenced(p) || p.failed || p.completed))
                { DetachMusicVoice(p); musicPlaybacks.RemoveAt(i); }
            }
            ApplyMusicPauses();
            // Finished/failed requests no longer own handles or block lower priority music.
            completedRequestIds.Clear();
            foreach (var item in musicRequests) if (item.Value.playback.failed || item.Value.playback.completed) completedRequestIds.Add(item.Key);
            foreach (long id in completedRequestIds) musicRequests.Remove(id);
            if (baseMusic != null && (baseMusic.playback.failed || baseMusic.playback.completed)) baseMusic = null;
        }
        private readonly List<long> completedRequestIds = new List<long>();
        private MusicRequest DesiredRequest()
        {
            MusicRequest desired = pendingBase ?? baseMusic;
            foreach (var request in musicRequests.Values)
                if (!request.playback.failed && !request.playback.completed &&
                    (desired == null || desired == pendingBase || desired == baseMusic || request.priority > desired.priority ||
                        request.priority == desired.priority && request.id > desired.id)) desired = request;
            return desired;
        }
        public MusicStatus GetMusicStatus()
        {
            var current = selectedPlayback;
            if (current == null)
                foreach (var p in musicPlaybacks)
                    if (p.source != null && p.gain > 0 && (current == null || p.gain > current.gain)) current = p;
            return Status(current ?? DesiredRequest()?.playback);
        }
        public bool TryGetMusicStatus(MusicCue cue, out MusicStatus status)
        {
            foreach (var p in musicPlaybacks) if (p.cue == cue) { status = Status(p); return true; }
            status = default; return false;
        }
        private MusicStatus Status(MusicPlayback p)
        {
            MusicCue target = DesiredRequest()?.playback.cue;
            if (p == null) return new MusicStatus(null, target, PlaybackState.Stopped, FadeState.None, 0, 0, 0, 1, musicRequests.Count);
            int sample = p.source != null && p.started ? p.source.timeSamples : p.sample;
            var state = p.failed || p.completed ? PlaybackState.Stopped : p.cue.Clip.loadState != AudioDataLoadState.Loaded ?
                PlaybackState.Loading : p.paused || p.source == null ? PlaybackState.Paused : PlaybackState.Playing;
            return new MusicStatus(p.cue, target, state,
                !p.Fading ? FadeState.None : p.target > p.gain ? FadeState.FadingIn : FadeState.FadingOut,
                sample, p.cue.Clip != null ? sample / (float)p.cue.Clip.frequency : 0, p.gain,
                p.duration <= 0 ? 1 : Mathf.Clamp01(p.elapsed / p.duration), musicRequests.Count);
        }
        private void StopAllMusic()
        {
            bool changed = selectedPlayback != null;
            foreach (var p in musicPlaybacks) DetachMusicVoice(p);
            musicPlaybacks.Clear(); musicRequests.Clear(); baseMusic = pendingBase = selectedRequest = null; selectedPlayback = null;
            if (changed) MusicChanged?.Invoke(null);
        }
    }
}
