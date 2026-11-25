using System;
using UnityEngine;

namespace Abyss.Audio
{
    public enum AudioBus { Master = 0, Music = 1, SFX = 2, WorldSFX = 3, UI = 4 }
    public enum PlaybackState { Loading, Playing, Paused, Stopped }
    public enum FadeState { None, FadingIn, FadingOut }
    public enum VoiceOverflow { RejectNewest, StealLowerPriority }

    [Serializable]
    public struct MusicTransition
    {
        [Min(0)] public float fadeIn;
        [Min(0)] public float fadeOut;
        public MusicTransition(float fadeIn, float fadeOut)
        {
            this.fadeIn = Mathf.Max(0, fadeIn);
            this.fadeOut = Mathf.Max(0, fadeOut);
        }
        public static MusicTransition Immediate => new MusicTransition(0, 0);
    }

    [Serializable]
    public struct MusicRequestOptions
    {
        public int priority;
        public MusicTransition transition;
        public MusicRequestOptions(int priority, MusicTransition transition)
        { this.priority = priority; this.transition = transition; }
    }

    public readonly struct MusicStatus
    {
        public readonly MusicCue Cue;
        public readonly MusicCue TargetCue;
        public readonly PlaybackState State;
        public readonly FadeState Fade;
        public readonly int SamplePosition;
        public readonly float Seconds;
        public readonly float FadeGain;
        public readonly float TransitionProgress;
        public readonly int OverrideCount;
        internal MusicStatus(MusicCue cue, MusicCue target, PlaybackState state, FadeState fade,
            int sample, float seconds, float gain, float progress, int count)
        {
            Cue = cue; TargetCue = target; State = state; Fade = fade; SamplePosition = sample;
            Seconds = seconds; FadeGain = gain; TransitionProgress = progress; OverrideCount = count;
        }
    }

    public readonly struct SfxStatus
    {
        public readonly SfxCue Cue;
        public readonly PlaybackState State;
        public readonly AudioBus Bus;
        internal SfxStatus(SfxCue cue, PlaybackState state, AudioBus bus)
        { Cue = cue; State = state; Bus = bus; }
    }

    internal static class AudioBusUtility
    {
        public const int Count = 5;
        public static bool Contains(AudioBus parent, AudioBus child) => parent == AudioBus.Master || parent == child ||
            (parent == AudioBus.SFX && (child == AudioBus.WorldSFX || child == AudioBus.UI));
        public static void Validate(AudioBus bus)
        {
            if ((int)bus < 0 || (int)bus >= Count) throw new ArgumentOutOfRangeException(nameof(bus));
        }
    }
}
