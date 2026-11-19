using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stable gameplay/network identifiers for non-looping full-body actions.
/// The enum member name intentionally matches the Animator State name after the
/// "OverrideLayer." prefix. Add a matching state before exposing a new id.
/// </summary>
public enum PlayerOneShotId : byte
{
    None = 0,
    Anim_WaveHand = 1,
    Anim_RaiseHand_Celebrate = 2,
    Anim_JoyDance = 3,
    Anim_FishStart = 10,
    Anim_FishEnd = 11
}

/// <summary>Long-lived actions are replicated as state, not as repeatedly sent one-shots.</summary>
public enum PlayerActivityState : byte
{
    None = 0,
    Fishing = 1
}

/// <summary>
/// Plays full-body one-shot states on OverrideLayer. A local player acquires a
/// stackable PlayerAgent movement lock for the duration; remote replicas only
/// display the pose because they have no local movement simulation.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerAnimationController))]
public sealed class PlayerOneTimeAnimation : MonoBehaviour
{
    private const string DefaultOverrideLayer = "OverrideLayer";
    private const string EmptyStateName = "Anim_Empty";
    private const string FishLoopStateName = "Anim_FishLoop";

    [Header("References")]
    [SerializeField] private PlayerAnimationController animationController;
    [SerializeField] private PlayerAgent playerAgent;

    [Header("Animation")]
    [SerializeField] private string overrideLayerName = DefaultOverrideLayer;
    [SerializeField, Range(0f, 0.5f)] private float crossFadeDuration = 0.1f;

    private int overrideLayerIndex = -1;
    private bool isPlayingOneShot;
    private bool oneShotStateEntered;
    private int activeOneShotHash;
    private PlayerOneShotId activeOneShot;
    private bool ownsMovementLock;
    private bool isFishLoopActive;
    private readonly Queue<PlayerOneShotId> queuedOneShots = new();

    public event Action<PlayerOneShotId> OneShotStarted;
    public event Action<PlayerOneShotId> OneShotCompleted;

    public bool IsPlayingOneShot => isPlayingOneShot;
    public bool IsFishingLoopActive => isFishLoopActive;
    public bool IsBusy => isPlayingOneShot || isFishLoopActive || queuedOneShots.Count > 0;
    public PlayerOneShotId ActiveOneShot => activeOneShot;

    private void Awake()
    {
        ResolveReferences();
        CacheOverrideLayer();
    }

    private void OnDisable()
    {
        queuedOneShots.Clear();
        isFishLoopActive = false;
        FinishOneShot(notify: false);
        ReleaseMovementLock();
    }

    private void Update()
    {
        if (!isPlayingOneShot || animationController == null || animationController.Animator == null || overrideLayerIndex < 0)
            return;

        Animator animator = animationController.Animator;
        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(overrideLayerIndex);

        if (current.fullPathHash == activeOneShotHash)
        {
            oneShotStateEntered = true;
            return;
        }

        // The action's controller transition has returned to Anim_Empty. It is
        // important to unlock only after the state was actually entered.
        if (oneShotStateEntered && !animator.IsInTransition(overrideLayerIndex))
            FinishOneShot(notify: true);
    }

    /// <summary>
    /// Starts a one-shot. Player initiated requests normally leave
    /// <paramref name="proceedAfter"/> false, while a Host-authorized sequence
    /// may append follow-up actions without opening a movement-lock gap.
    /// </summary>
    public bool TryPlay(PlayerOneShotId oneShotId, bool acquireLocalMovementLock, bool proceedAfter = false)
    {
        if (oneShotId == PlayerOneShotId.None)
            return false;

        bool endingFishingLoop = isFishLoopActive;
        if (endingFishingLoop && oneShotId != PlayerOneShotId.Anim_FishEnd)
            return false;

        if (!TryResolveOneShotHash(oneShotId, out int stateHash))
            return false;

        // FishEnd is the only one-shot permitted to consume the persistent
        // fishing loop. Do not release the current local lock: the following
        // one-shot (and any queued Celebrate) owns that same uninterrupted
        // movement lock until the complete sequence finishes.
        if (endingFishingLoop)
            isFishLoopActive = false;

        if (isPlayingOneShot)
        {
            if (!proceedAfter)
                return false;

            queuedOneShots.Enqueue(oneShotId);
            return true;
        }

        StartOneShot(oneShotId, stateHash, acquireLocalMovementLock);
        return true;
    }

    /// <summary>
    /// Queues a short, ordered system sequence. This is deliberately FIFO: a
    /// fishing result plays FishEnd before Celebrate, never the reverse.
    /// </summary>
    public bool TryPlaySequence(
        PlayerOneShotId firstOneShot,
        PlayerOneShotId secondOneShot,
        bool acquireLocalMovementLock)
    {
        if (firstOneShot == PlayerOneShotId.None ||
            !TryResolveOneShotHash(firstOneShot, out _))
            return false;

        if (secondOneShot != PlayerOneShotId.None && !TryResolveOneShotHash(secondOneShot, out _))
            return false;

        if (!TryPlay(firstOneShot, acquireLocalMovementLock, proceedAfter: true))
            return false;

        return secondOneShot == PlayerOneShotId.None ||
               TryPlay(secondOneShot, acquireLocalMovementLock: false, proceedAfter: true);
    }

    private void StartOneShot(PlayerOneShotId oneShotId, int stateHash, bool acquireLocalMovementLock)
    {
        if (acquireLocalMovementLock && playerAgent != null)
        {
            // AcquireMovementLock returns false when this component already
            // owns the lock. Preserve that ownership in that case.
            ownsMovementLock |= playerAgent.AcquireMovementLock(this);
        }

        activeOneShot = oneShotId;
        activeOneShotHash = stateHash;
        isPlayingOneShot = true;
        oneShotStateEntered = false;
        animationController.Animator.CrossFadeInFixedTime(stateHash, crossFadeDuration, overrideLayerIndex, 0f);
        OneShotStarted?.Invoke(oneShotId);
    }

    /// <summary>Starts or stops the long-lived fishing loop.</summary>
    public bool SetFishingLoop(bool active, bool acquireLocalMovementLock)
    {
        ResolveReferences();
        CacheOverrideLayer();

        if (active)
        {
            if (isPlayingOneShot || queuedOneShots.Count > 0 || isFishLoopActive)
                return false;

            if (animationController == null || animationController.Animator == null || overrideLayerIndex < 0)
                return false;

            int fishLoopHash = Animator.StringToHash($"{overrideLayerName}.{FishLoopStateName}");
            if (!animationController.HasState(overrideLayerIndex, fishLoopHash))
            {
                Debug.LogWarning($"[{nameof(PlayerOneTimeAnimation)}] State '{overrideLayerName}.{FishLoopStateName}' does not exist.", this);
                return false;
            }

            if (acquireLocalMovementLock && playerAgent != null)
                ownsMovementLock = playerAgent.AcquireMovementLock(this);

            isFishLoopActive = true;
            animationController.Animator.CrossFadeInFixedTime(fishLoopHash, crossFadeDuration, overrideLayerIndex, 0f);
            return true;
        }

        if (!isFishLoopActive)
            return true;

        isFishLoopActive = false;
        PlayEmptyState();
        ReleaseMovementLock();
        return true;
    }

    /// <summary>Emergency cleanup for despawn, disconnect, or gameplay cancellation.</summary>
    public void CancelAllActions()
    {
        queuedOneShots.Clear();
        isFishLoopActive = false;
        isPlayingOneShot = false;
        oneShotStateEntered = false;
        activeOneShot = PlayerOneShotId.None;
        PlayEmptyState();
        ReleaseMovementLock();
    }

    private void FinishOneShot(bool notify)
    {
        if (!isPlayingOneShot)
            return;

        PlayerOneShotId completed = activeOneShot;
        isPlayingOneShot = false;
        oneShotStateEntered = false;
        activeOneShot = PlayerOneShotId.None;
        activeOneShotHash = 0;

        if (!StartNextQueuedOneShot())
            ReleaseMovementLock();

        if (notify)
            OneShotCompleted?.Invoke(completed);
    }

    private bool StartNextQueuedOneShot()
    {
        while (queuedOneShots.Count > 0)
        {
            PlayerOneShotId nextOneShot = queuedOneShots.Dequeue();
            if (!TryResolveOneShotHash(nextOneShot, out int nextStateHash))
                continue;

            // The first step of the sequence already owns the local movement
            // lock. Keep it through every queued step and release only when the
            // complete sequence finishes.
            StartOneShot(nextOneShot, nextStateHash, acquireLocalMovementLock: false);
            return true;
        }

        return false;
    }

    private bool TryResolveOneShotHash(PlayerOneShotId oneShotId, out int stateHash)
    {
        stateHash = 0;
        ResolveReferences();
        CacheOverrideLayer();

        if (animationController == null || animationController.Animator == null || overrideLayerIndex < 0)
        {
            Debug.LogWarning($"[{nameof(PlayerOneTimeAnimation)}] Missing Animator or OverrideLayer on '{name}'.", this);
            return false;
        }

        string statePath = $"{overrideLayerName}.{oneShotId}";
        stateHash = Animator.StringToHash(statePath);
        if (animationController.HasState(overrideLayerIndex, stateHash))
            return true;

        Debug.LogWarning($"[{nameof(PlayerOneTimeAnimation)}] State '{statePath}' does not exist for {oneShotId}.", this);
        return false;
    }

    private void PlayEmptyState()
    {
        if (animationController == null || animationController.Animator == null || overrideLayerIndex < 0)
            return;

        int emptyHash = Animator.StringToHash($"{overrideLayerName}.{EmptyStateName}");
        if (animationController.HasState(overrideLayerIndex, emptyHash))
            animationController.Animator.CrossFadeInFixedTime(emptyHash, crossFadeDuration, overrideLayerIndex, 0f);
    }

    private void ReleaseMovementLock()
    {
        if (!ownsMovementLock)
            return;

        if (playerAgent != null)
            playerAgent.ReleaseMovementLock(this);

        ownsMovementLock = false;
    }

    private void CacheOverrideLayer()
    {
        overrideLayerIndex = animationController == null
            ? -1
            : animationController.GetLayerIndex(overrideLayerName);
    }

    private void ResolveReferences()
    {
        if (animationController == null)
            animationController = GetComponent<PlayerAnimationController>();
        if (playerAgent == null)
            playerAgent = GetComponent<PlayerAgent>();
    }
}
