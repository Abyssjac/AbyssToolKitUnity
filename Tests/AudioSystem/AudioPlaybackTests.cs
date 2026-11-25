using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Abyss.Audio.Tests
{
    public sealed class AudioPlaybackTests
    {
        private GameObject root;
        private AudioManager audio;
        private readonly List<Object> assets = new List<Object>();
        private static void Set(object target, string field, object value) => target.GetType()
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        private T Asset<T>() where T : ScriptableObject
        { var item = ScriptableObject.CreateInstance<T>(); assets.Add(item); return item; }
        private AudioClip Clip(float seconds = 4)
        { var clip = AudioClip.Create("test", Mathf.RoundToInt(48000 * seconds), 1, 48000, false); assets.Add(clip); return clip; }
        private MusicCue Music()
        { var cue = Asset<MusicCue>(); Set(cue, "clip", Clip()); return cue; }
        private SfxCue Sfx(AudioBus bus = AudioBus.UI, int priority = 0, bool loop = true, float seconds = 4)
        {
            var cue = Asset<SfxCue>(); Set(cue, "clips", new[] { Clip(seconds) }); Set(cue, "cooldown", 0f);
            Set(cue, "bus", bus); Set(cue, "priority", priority); Set(cue, "loop", loop); return cue;
        }
        [SetUp]
        public void Setup()
        {
            root = new GameObject("Audio test"); root.SetActive(false);
            root.AddComponent<AudioListener>();
            audio = root.AddComponent<AudioManager>();
            var config = Asset<AudioManagerConfig>(); Set(config, "musicVoices", 2); Set(config, "sfxVoices", 2);
            audio.Configure(config); root.SetActive(true);
        }
        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1;
            Object.Destroy(root);
            foreach (var asset in assets) Object.Destroy(asset);
            assets.Clear(); yield return null;
        }
        [UnityTest]
        public IEnumerator OverridePausesAndResumesBasePosition()
        {
            var a = Music(); var b = Music(); audio.PlayMusic(a, MusicTransition.Immediate);
            yield return new WaitForSecondsRealtime(0.18f);
            Assert.Greater(audio.GetMusicStatus().SamplePosition, 0);
            var handle = audio.PushMusic(b, new MusicRequestOptions(10, MusicTransition.Immediate));
            Assert.IsTrue(audio.TryGetMusicStatus(a, out var paused));
            Assert.AreEqual(PlaybackState.Paused, paused.State);
            yield return new WaitForSecondsRealtime(0.12f);
            audio.TryGetMusicStatus(a, out var still); Assert.AreEqual(paused.SamplePosition, still.SamplePosition);
            handle.Dispose();
            Assert.AreSame(a, audio.GetMusicStatus().Cue);
            Assert.GreaterOrEqual(audio.GetMusicStatus().SamplePosition, paused.SamplePosition);
            handle.Dispose(); Assert.AreEqual(0, audio.ActiveMusicOverrideCount);
            yield return new WaitForSecondsRealtime(0.08f);
            Assert.Greater(audio.GetMusicStatus().SamplePosition, paused.SamplePosition);
        }
        [UnityTest]
        public IEnumerator ReleasingNonTopRequestDoesNotInterruptWinner()
        {
            var a = Music(); var b = Music(); var c = Music(); audio.PlayMusic(a, MusicTransition.Immediate);
            var hb = audio.PushMusic(b, new MusicRequestOptions(1, MusicTransition.Immediate));
            var hc = audio.PushMusic(c, new MusicRequestOptions(2, MusicTransition.Immediate));
            hb.Dispose(); Assert.AreSame(c, audio.GetMusicStatus().Cue);
            hc.Dispose(); Assert.AreSame(a, audio.GetMusicStatus().Cue);
            yield return null;
        }
        [UnityTest]
        public IEnumerator PriorityAndLatestEqualPriorityChooseWinner()
        {
            var a = Music(); var b = Music(); var c = Music();
            var hb = audio.PushMusic(b, new MusicRequestOptions(10, MusicTransition.Immediate));
            var ha = audio.PushMusic(a, new MusicRequestOptions(0, MusicTransition.Immediate));
            Assert.AreSame(b, audio.GetMusicStatus().Cue);
            var hc = audio.PushMusic(c, new MusicRequestOptions(10, MusicTransition.Immediate));
            Assert.AreSame(c, audio.GetMusicStatus().Cue);
            hc.Dispose(); Assert.AreSame(b, audio.GetMusicStatus().Cue);
            hb.Dispose(); Assert.AreSame(a, audio.GetMusicStatus().Cue); ha.Dispose(); yield return null;
        }
        [UnityTest]
        public IEnumerator BaseChangesUnderOverrideAndOldBaseDoesNotReturn()
        {
            var a = Music(); var b = Music(); var c = Music(); audio.PlayMusic(a, MusicTransition.Immediate);
            var handle = audio.PushMusic(b, new MusicRequestOptions(1, MusicTransition.Immediate));
            audio.PlayMusic(c, MusicTransition.Immediate); Assert.AreSame(b, audio.GetMusicStatus().Cue);
            handle.Dispose(); Assert.AreSame(c, audio.GetMusicStatus().Cue); yield return null;
        }
        [UnityTest]
        public IEnumerator SameCueRequestsDoNotRestartPlayback()
        {
            var a = Music(); audio.PlayMusic(a, MusicTransition.Immediate);
            yield return new WaitForSecondsRealtime(0.14f);
            int before = audio.GetMusicStatus().SamplePosition;
            audio.PlayMusic(a, MusicTransition.Immediate);
            var h1 = audio.PushMusic(a); var h2 = audio.PushMusic(a);
            Assert.GreaterOrEqual(audio.GetMusicStatus().SamplePosition, before);
            h1.Dispose(); h2.Dispose(); Assert.AreSame(a, audio.GetMusicStatus().Cue);
        }
        [UnityTest]
        public IEnumerator PauseOwnersAreIndependentAndCoverNewRequests()
        {
            var a = Music(); audio.PlayMusic(a, MusicTransition.Immediate);
            var first = audio.AcquirePause(AudioBus.Music); var second = audio.AcquirePause(AudioBus.Music);
            audio.PauseMusic(); audio.ResumeMusic(); first.Dispose();
            Assert.IsTrue(audio.IsPaused(AudioBus.Music));
            var b = Music(); var music = audio.PushMusic(b, new MusicRequestOptions(1, MusicTransition.Immediate));
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.AreEqual(PlaybackState.Paused, audio.GetMusicStatus().State);
            Assert.AreEqual(0, audio.GetMusicStatus().SamplePosition);
            second.Dispose(); yield return new WaitForSecondsRealtime(0.1f);
            Assert.AreEqual(PlaybackState.Playing, audio.GetMusicStatus().State);
            Assert.Greater(audio.GetMusicStatus().SamplePosition, 0); music.Dispose();
        }
        [UnityTest]
        public IEnumerator SfxOverlapAndOldHandleCannotStopRecycledVoice()
        {
            var cue = Sfx(); var first = audio.PlaySfx(cue); var second = audio.PlaySfx(cue);
            Assert.IsTrue(first.IsValid && second.IsValid); Assert.AreEqual(2, audio.ActiveSfxCount);
            first.Stop(); var replacement = audio.PlaySfx(cue); first.Stop();
            Assert.IsTrue(replacement.IsValid); Assert.IsTrue(second.IsValid); yield return null;
        }
        [UnityTest]
        public IEnumerator WorldPauseKeepsUiAndParentSfxPauseCoversBoth()
        {
            var world = audio.PlaySfx(Sfx(AudioBus.WorldSFX)); var ui = audio.PlaySfx(Sfx());
            var pause = audio.AcquirePause(AudioBus.WorldSFX);
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.IsTrue(world.TryGetStatus(out var ws)); Assert.AreEqual(PlaybackState.Paused, ws.State);
            Assert.IsTrue(ui.TryGetStatus(out var us)); Assert.AreEqual(PlaybackState.Playing, us.State);
            var all = audio.AcquirePause(AudioBus.SFX); pause.Dispose();
            ui.TryGetStatus(out us); Assert.AreEqual(PlaybackState.Paused, us.State);
            all.Dispose(); world.TryGetStatus(out ws); Assert.AreEqual(PlaybackState.Playing, ws.State);
        }
        [UnityTest]
        public IEnumerator PausedSfxIsNotRecycledAsCompleted()
        {
            var handle = audio.PlaySfx(Sfx(loop: false, seconds: 0.08f)); handle.Pause();
            yield return new WaitForSecondsRealtime(0.15f); Assert.IsTrue(handle.IsValid);
            handle.Resume(); yield return new WaitForSecondsRealtime(0.2f); Assert.IsFalse(handle.IsValid);
        }
        [UnityTest]
        public IEnumerator VoiceLimitStealsOnlyLowerPriority()
        {
            var low = Sfx(); var first = audio.PlaySfx(low); var second = audio.PlaySfx(low);
            Assert.IsFalse(audio.PlaySfx(low).IsValid);
            var high = audio.PlaySfx(Sfx(priority: 5)); Assert.IsTrue(high.IsValid);
            Assert.AreEqual(2, audio.ActiveSfxCount); Assert.IsFalse(first.IsValid && second.IsValid);
            yield return null;
        }
        [UnityTest]
        public IEnumerator FadesWorkAtTimeScaleZeroAndReverseFromCurrentGain()
        {
            Time.timeScale = 0;
            var a = Music(); var b = Music(); audio.PlayMusic(a, new MusicTransition(0.08f, 0.08f));
            yield return new WaitForSecondsRealtime(0.15f); Assert.AreEqual(1, audio.GetMusicStatus().FadeGain);
            var handle = audio.PushMusic(b, new MusicRequestOptions(1, new MusicTransition(0.4f, 0.4f)));
            yield return new WaitForSecondsRealtime(0.12f);
            audio.TryGetMusicStatus(a, out var fading); Assert.That(fading.FadeGain, Is.InRange(0.01f, 0.99f));
            handle.Dispose(); audio.TryGetMusicStatus(a, out var reversed);
            Assert.AreEqual(fading.FadeGain, reversed.FadeGain, 0.001f);
            yield return new WaitForSecondsRealtime(0.5f); Assert.AreSame(a, audio.GetMusicStatus().Cue);
            Assert.AreEqual(1, audio.GetMusicStatus().FadeGain); Assert.IsFalse(audio.IsTransitioning);
        }
        [UnityTest]
        public IEnumerator StopAllInvalidatesHandlesAndReleasesPauses()
        {
            var music = audio.PushMusic(Music()); var sfx = audio.PlaySfx(Sfx()); var pause = audio.AcquirePause(AudioBus.Master);
            audio.StopAll(); music.Dispose(); sfx.Stop(); pause.Dispose();
            Assert.IsFalse(music.IsValid); Assert.IsFalse(sfx.IsValid); Assert.IsFalse(audio.IsPaused(AudioBus.Music));
            Assert.AreEqual(PlaybackState.Stopped, audio.GetMusicStatus().State); yield return null;
        }
        [UnityTest]
        public IEnumerator PreparationSupportsCancellationWithoutMutatingOtherPlayback()
        {
            var a = Music(); audio.PlayMusic(a, MusicTransition.Immediate);
            var cancellation = new CancellationTokenSource(); cancellation.Cancel();
            var pending = audio.PrepareMusicAsync(Music(), cancellation.Token);
            yield return null;
            Assert.IsTrue(pending.IsCanceled); Assert.AreSame(a, audio.GetMusicStatus().Cue); cancellation.Dispose();
        }
        [UnityTest]
        public IEnumerator NestedMusicVoiceRecyclingRetainsBaseSample()
        {
            var a = Music(); var b = Music(); var c = Music(); audio.PlayMusic(a, MusicTransition.Immediate);
            yield return new WaitForSecondsRealtime(0.12f);
            var hb = audio.PushMusic(b, new MusicRequestOptions(1, MusicTransition.Immediate));
            audio.TryGetMusicStatus(a, out var before);
            var hc = audio.PushMusic(c, new MusicRequestOptions(2, MusicTransition.Immediate));
            hb.Dispose(); hc.Dispose();
            Assert.AreSame(a, audio.GetMusicStatus().Cue);
            Assert.GreaterOrEqual(audio.GetMusicStatus().SamplePosition, before.SamplePosition);
            yield return new WaitForSecondsRealtime(0.08f);
            Assert.Greater(audio.GetMusicStatus().SamplePosition, before.SamplePosition);
        }
        [UnityTest]
        public IEnumerator FollowingSfxStopsWhenTargetIsDestroyed()
        {
            var target = new GameObject("SFX target");
            var handle = audio.PlaySfxFollowing(Sfx(AudioBus.WorldSFX), target.transform);
            Assert.IsTrue(handle.IsValid); Object.Destroy(target);
            yield return null; yield return null; Assert.IsFalse(handle.IsValid);
        }
        [UnityTest]
        public IEnumerator CooldownAndCueConcurrencyRejectWithoutStealingOtherSounds()
        {
            var cue = Sfx(); Set(cue, "cooldown", 0.1f); Set(cue, "maxConcurrent", 1);
            var first = audio.PlaySfx(cue); Assert.IsFalse(audio.PlaySfx(cue).IsValid);
            yield return new WaitForSecondsRealtime(0.12f);
            Assert.IsFalse(audio.PlaySfx(cue).IsValid); first.Stop(); Assert.IsTrue(audio.PlaySfx(cue).IsValid);
        }
        [UnityTest]
        public IEnumerator NonLoopingOverrideFinishesAndRestoresBase()
        {
            var a = Music(); var b = Music(); Set(b, "clip", Clip(0.06f)); Set(b, "loop", false);
            audio.PlayMusic(a, MusicTransition.Immediate);
            var handle = audio.PushMusic(b, new MusicRequestOptions(1, MusicTransition.Immediate));
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.IsFalse(handle.IsValid); Assert.AreSame(a, audio.GetMusicStatus().Cue);
        }
        [UnityTest]
        public IEnumerator MuteKeepsPositionAdvancingAndPauseFreezesIt()
        {
            var cue = Music(); audio.PlayMusic(cue, MusicTransition.Immediate);
            audio.SetMuted(AudioBus.Music, true);
            yield return new WaitForSecondsRealtime(0.1f);
            int before = audio.GetMusicStatus().SamplePosition; Assert.Greater(before, 0);
            audio.PauseMusic();
            int pausedAt = audio.GetMusicStatus().SamplePosition;
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.AreEqual(pausedAt, audio.GetMusicStatus().SamplePosition);
        }
        [UnityTest]
        public IEnumerator LoadedSfxWaitingForPauseDoesNotHitLoadingTimeout()
        {
            Set(audio.Config, "loadTimeout", 0.1f);
            var pause = audio.AcquirePause(AudioBus.UI);
            var sound = audio.PlaySfx(Sfx());
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.IsTrue(sound.IsValid); pause.Dispose();
            Assert.IsTrue(sound.TryGetStatus(out var status)); Assert.AreEqual(PlaybackState.Playing, status.State);
        }
        [UnityTest]
        public IEnumerator StoppingBaseReportsFadeOutUntilItBecomesSilent()
        {
            audio.PlayMusic(Music(), MusicTransition.Immediate);
            audio.StopBaseMusic(0.1f);
            Assert.AreEqual(FadeState.FadingOut, audio.GetMusicStatus().Fade);
            Assert.AreEqual(PlaybackState.Playing, audio.GetMusicStatus().State);
            yield return new WaitForSecondsRealtime(0.18f);
            Assert.AreEqual(PlaybackState.Stopped, audio.GetMusicStatus().State);
        }
        [UnityTest]
        public IEnumerator DisabledManagerInvalidatesHandlesAndRejectsNewPlayback()
        {
            var cue = Music(); var old = audio.PushMusic(cue); var sound = audio.PlaySfx(Sfx());
            audio.enabled = false;
            Assert.IsFalse(old.IsValid); Assert.IsFalse(sound.IsValid);
            Assert.IsFalse(audio.PushMusic(cue).IsValid); Assert.IsFalse(audio.PlaySfx(Sfx()).IsValid);
            audio.PlayMusic(cue); Assert.AreEqual(PlaybackState.Stopped, audio.GetMusicStatus().State);
            yield return null;
        }
    }
}
