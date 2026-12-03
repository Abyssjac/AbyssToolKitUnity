# AbyssToolKit AudioSystem

AudioSystem is a module of `com.abyss.packages`. Runtime code compiles in Abyss.General.Runtime; editor tools compile in Abyss.General.Editor. The namespace remains Abyss.Audio. It uses the toolkit's PropertyEntry and PropertyDatabase<TEntry>.

## Layout and use

- `Runtime/AudioSystem`: manager, Cues, handles, buses, databases with fixed identities.
- `Editor/AudioSystem`: audition Inspector and AudioAssetUtility.
- `_Others/AudioSystem`: reusable manager Prefab, default Mixer and config.
- `Tests/AudioSystem`: playback and data regression tests (Abyss.Audio.Tests).

Install AbyssToolKit normally; no separate audio package is needed. Instantiate `Packages/com.abyss.packages/_Others/AudioSystem/Prefabs/AudioManager.prefab`, or nest it in a project host Prefab. Configure project-owned assets under Assets. AudioAssetUtility creates only Assets output and never modifies the installed package. The host project controls persistence, references, and its AudioListener.

For tests, add com.abyss.packages to the project's manifest testables array and use Unity Test Runner. Tests require the Unity Test Framework.

## Direct keyed Cue databases

MusicCue and SfxCue inherit PropertyEntry. A Cue owns an immutable FixedId, editable StringKey, and its playback defaults. MusicDatabase/SfxDatabase contain these Cues directly. Register project database SOs in PropertyDatabaseManager. There is no extra Property wrapper SO.

```csharp
var db = PropertyDatabaseManager.Instance.GetDatabase<MusicDatabase>();
MusicCue music = db.GetById(configuredMusicId) // string selected using [PropertyDatabaseLink(typeof(MusicDatabase))];
if (music != null) audio.PlayMusic(music);
```

FixedId is the only runtime identity. Changing StringKey does not change references. Create data in Property SO Manager; new entries receive System.Guid IDs without modifying source code. Existing project record IDs may be retained as fixed identities. No key enums are shipped. The generic assets contain no TheMe music, SFX or library bindings. Game-specific SO instances and event bridges stay in the game project.

## Authored assets versus runtime state

`MusicCue` references an AudioClip, gain, loop flag and default fade durations. `SfxCue` holds candidate clips, bus, gain, pitch range, loop/spatial parameters, logical priority, cooldown and per-cue concurrency limit. Larger logical priority means more important; this is translated to Unity AudioSource priority internally.

`AudioManagerConfig` binds each fixed `AudioBus` to an actual AudioMixerGroup and an exposed volume parameter. It also controls source/request caps and loading timeout. Cues/configs remain read-only while playing. Position, active requests, current envelopes and handles are in memory only; they are not written into SOs or any JSON library. AudioManager never writes PlayerPrefs.

## Music API

```csharp
audio.PlayMusic(exploration); // Uses cue default transition.
audio.PlayMusic(exploration, new MusicTransition(1.2f, 1f));

MusicOverrideHandle reading = audio.PushMusic(memoryMusic,
    new MusicRequestOptions(priority: 10, transition: memoryMusic.Transition));
reading.Dispose(); // Remove only this request; default release transition.
// Alternatively: reading.Release(new MusicTransition(0.5f, 0.5f));

audio.StopBaseMusic(fadeOut: 1f); // Does not revoke somebody else's overrides.
audio.PauseMusic();              // Convenience API owns one pause request.
audio.ResumeMusic();            // Releases only the convenience API's request.
```

Active overrides outrank the base music. Larger request priority wins; ties use the newer request. Removing an inactive request never pops somebody else's music. Repeated valid requests for the same Cue share its playback position. Changing the base while an override is active changes what will be restored when the override ends.

Crossfades use per-source gain envelopes and unscaled time. New transitions start from the actual current gains. The outgoing music pauses when its fade reaches zero, so the retained position is the end of its fade-out, not the instant Push was called. Covered playback normally retains its paused source. If the bounded music pool needs that source for a deeper override, its `timeSamples` is captured before recycling; it is restored when selected again. Compressed/streamed seek accuracy is codec/platform dependent.

A replacement is selected only when its audio data is ready. Failed/cancelled loading does not commit a replacement base. Failed/finished non-looping overrides are removed and lower requests can resume. The async preparation helper uses Unity loading and its main-thread synchronization context, not `Task.Run`:

```csharp
bool ready = await audio.PrepareMusicAsync(cue, cancellationToken);
```

Keep handles in fields across callbacks; do not put Push inside a short `using` statement if the music must last beyond that statement. Dispose in the lifecycle owner's exit/OnDisable/OnDestroy. Releasing twice is safe. Assigning null or garbage collection does not release an override.

## SFX API

```csharp
SfxHandle ui = audio.PlaySfx(click);
SfxHandle point = audio.PlaySfxAt(impact, hitPosition);
SfxHandle follow = audio.PlaySfxFollowing(engineLoop, vehicleTransform);
follow.Pause(); follow.Resume(); follow.Stop(fadeOut: 0.2f);
audio.StopSfx(AudioBus.WorldSFX, fadeOut: 0.2f);
```

At/Following force fully 3D playback; ordinary PlaySfx uses the Cue's spatial blend. Following playback stops if its target is destroyed. Every accepted playback gets a unique increasing ID. Completed, stopped or stolen voices invalidate old handles, even if their AudioSource is reused. Non-looping audio returns to the pool on completion; paused audio is never mistaken for completion. Empty cues, cooldown, per-cue caps or pool exhaustion return an invalid handle. Pool stealing only replaces a strictly lower logical priority; equal priority is rejected when full.

`AudioSfxPlayer` is a generic Inspector/UnityEvent entry point. Assign its manager/Cue, then bind its `Play`/`Stop` methods without any dependency on uGUI.

## Bus volumes, mute and pause

```text
Master
  Music
  SFX
    WorldSFX
    UI
```

```csharp
audio.SetVolume(AudioBus.Music, 0.4f);
audio.SetMuted(AudioBus.UI, true);
AudioPauseHandle pause = audio.AcquirePause(AudioBus.WorldSFX);
pause.Dispose();
```

Bus membership is an enum, not a Unity Tag. A route stores the actual Group reference; renaming a Group does not change that reference. Exposed parameter names are a separate Mixer API contract. Parent volumes/mutes accumulate through the hierarchy. Pause is implemented by tracking voice membership and independent pause owners, not by muting the Mixer or calling AudioListener.pause. New playback obeys existing pause requests. Pause freezes position; mute keeps position advancing. Music envelopes freeze during a music pause; explicit SFX Stop fades are allowed to complete as cleanup even while paused.

Runtime volume values are linear 0..1, converted to `20 * Log10(value)` dB with -80 dB at zero. Source gain handles per-Cue level/fades; Mixer group gain handles user volume/mute. Mixer parameters are applied from Start, not Awake/OnEnable. If no Mixer is configured, direct source gain provides the same logical bus controls. Do not let Snapshots also drive exposed user-volume parameters; use separate effects/state groups for environmental processing.

## Queries and events

- `GetMusicStatus()` / `TryGetMusicStatus(cue, out status)`: selected/retained playback, samples, seconds, gain, envelope direction/progress and request count.
- `TryGetSfxStatus(handle, out status)` or `handle.TryGetStatus`: state and Bus.
- `ActiveSfxCount`, `ActiveMusicOverrideCount`, `IsTransitioning`, `IsPaused(bus)`.
- `MusicChanged`, `TransitionCompleted`, `PlaybackFailed`, `VolumeChanged`.
- `StopAll()` clears playback and pause ownership; disabling the manager also performs this cleanup.

Select the manager in Play Mode to inspect state, change bus volumes, audition a Cue, push/release an override and pause/resume. The generic assets contain no project music or copyrighted samples.


## Optional semantic UI feedback

`Runtime/UITool/UiFeedback.cs` provides explicit interaction roles (None, Click, Select, Confirm, Cancel, PanelOpen, PanelClose, SaveComplete, Warning). It has no project profile or global AudioManager dependency. Subscribe to `UiFeedback.Requested` in your game's audio adapter and resolve a role to an SfxCue. The optional per-button OverrideCue travels with the request; the source button must be configured for the same role as the actual outcome.

Add `UiButtonClickRelay` to an authored Button prefab. Default role None is silent; no scene scan attaches or classifies buttons. OnClick is for simple button feedback. BusinessEvent is for outcomes reported explicitly after an operation succeeds or fails. AfterAction is supported by `InvokeAction` for ordinary actions needing a post-action fallback.

```csharp
UiButtonClickRelay.Configure(button, UiFeedbackKind.Select, UiFeedbackTrigger.BusinessEvent);
button.onClick.AddListener(() => UiButtonClickRelay.InvokeAction(button, () => {
    if (TrySelectDifferentItem()) UiFeedback.Emit(UiFeedbackKind.Select);
}));
```

Business methods shared with shortcuts should emit the same semantic outcome. Use `using (UiFeedback.BeginOperation())` around synchronous multi-step interactions. Nested scopes dispatch one highest-priority result at the outer boundary: Warning > SaveComplete > Confirm/Cancel > Select > PanelOpen/PanelClose > Click. This is not frame-based deduplication; independent actions in the same frame remain independent. Async callbacks require their own completion scope; do not keep the static synchronous scope across await.

`Emit Clicks` on a Relay disables feedback from that source button, including business events. Component pooling is supported without duplicate listeners. The legacy `UiButtonClickRelay.Clicked` event remains a raw diagnostic/compatibility signal; semantic audio subscribers should use UiFeedback.Requested instead. No project content IDs or project audio assets are stored in this layer.
