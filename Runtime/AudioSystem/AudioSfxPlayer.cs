using UnityEngine;

namespace Abyss.Audio
{
    /// <summary>Inspector/UnityEvent-friendly entry point. No UI package dependency.</summary>
    public sealed class AudioSfxPlayer : MonoBehaviour
    {
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private SfxCue cue;
        [SerializeField] private bool useWorldPosition;
        [SerializeField] private bool followTransform;
        private SfxHandle handle;
        public void Play()
        {
            if (audioManager == null || cue == null) return;
            if (cue.Loop && handle.IsValid) return;
            handle = followTransform ? audioManager.PlaySfxFollowing(cue, transform) :
                useWorldPosition ? audioManager.PlaySfxAt(cue, transform.position) : audioManager.PlaySfx(cue);
        }
        public void Stop() => handle.Stop();
        private void OnDisable() { if (cue != null && cue.Loop) handle.Stop(); }
    }
}
