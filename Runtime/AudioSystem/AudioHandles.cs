using System;

namespace Abyss.Audio
{
    /// <summary>Owns one override request, not its AudioClip. Release is idempotent.</summary>
    public sealed class MusicOverrideHandle : IDisposable
    {
        private AudioManager owner;
        private readonly long id;
        internal MusicOverrideHandle(AudioManager owner, long id) { this.owner = owner; this.id = id; }
        public bool IsValid => owner != null && owner.HasMusicRequest(id);
        public void Release(MusicTransition transition)
        { if (owner != null) owner.ReleaseMusic(id, transition); owner = null; }
        public void Dispose()
        { if (owner != null) owner.ReleaseMusic(id); owner = null; }
    }

    public sealed class AudioPauseHandle : IDisposable
    {
        private AudioManager owner;
        private readonly long id;
        internal AudioPauseHandle(AudioManager owner, long id) { this.owner = owner; this.id = id; }
        public void Dispose() { if (owner != null) owner.ReleasePause(id); owner = null; }
    }

    /// <summary>The monotonically increasing playback ID prevents stale handles controlling recycled voices.</summary>
    public readonly struct SfxHandle
    {
        private readonly AudioManager owner;
        private readonly long id;
        internal SfxHandle(AudioManager owner, long id) { this.owner = owner; this.id = id; }
        public bool IsValid => owner != null && owner.HasSfx(id);
        public void Stop(float fadeOut = 0) { if (owner != null) owner.StopSfxInstance(id, fadeOut); }
        public void Pause() { if (owner != null) owner.PauseSfxInstance(id, true); }
        public void Resume() { if (owner != null) owner.PauseSfxInstance(id, false); }
        public bool TryGetStatus(out SfxStatus status)
        {
            if (owner != null) return owner.TryGetSfx(id, out status);
            status = default; return false;
        }
    }
}
