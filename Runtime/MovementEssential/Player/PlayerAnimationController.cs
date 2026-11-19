using UnityEngine;

/// <summary>
/// The single Animator-facing API for a PlayerRoot. Movement and networking never
/// write Animator parameters directly; they pass their final visual state here.
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerAnimationController : MonoBehaviour
{
    [Header("Animator")]
    [SerializeField] private Animator animator;
    [SerializeField] private string moveSpeedParameter = "moveSpd";

    private int moveSpeedHash;

    public Animator Animator => animator;
    public bool HasAnimator => animator != null;

    private void Awake()
    {
        if (animator == null)
            animator = FindPreferredVisualAnimator();

        CacheAnimatorData();
    }

    private void OnValidate()
    {
        CacheAnimatorData();
    }

    /// <summary>
    /// Called by the visual/skin system whenever a different character with its own
    /// skeleton becomes active. The new Animator must use AC_CharacterMain.
    /// </summary>
    public void BindAnimator(Animator targetAnimator)
    {
        animator = targetAnimator;
        CacheAnimatorData();
    }

    public void ApplyLocomotion(float normalizedMoveSpeed)
    {
        if (animator == null)
            return;

        animator.applyRootMotion = false;
        animator.SetFloat(moveSpeedHash, Mathf.Clamp01(normalizedMoveSpeed));
    }

    public int GetLayerIndex(string layerName)
    {
        return animator == null || string.IsNullOrWhiteSpace(layerName)
            ? -1
            : animator.GetLayerIndex(layerName);
    }

    public bool HasState(int layerIndex, int stateHash)
    {
        return animator != null && layerIndex >= 0 && animator.HasState(layerIndex, stateHash);
    }

    private void CacheAnimatorData()
    {
        moveSpeedHash = Animator.StringToHash(string.IsNullOrWhiteSpace(moveSpeedParameter)
            ? "moveSpd"
            : moveSpeedParameter);

        if (animator != null)
            animator.applyRootMotion = false;
    }

    private Animator FindPreferredVisualAnimator()
    {
        Animator rootAnimator = GetComponent<Animator>();
        Animator[] candidates = GetComponentsInChildren<Animator>(true);

        // Character skins own their own Avatar. Prefer an active child Animator to
        // the gameplay-root Animator, which is intentionally removed during setup.
        for (int index = 0; index < candidates.Length; index++)
        {
            Animator candidate = candidates[index];
            if (candidate != null && candidate != rootAnimator && candidate.gameObject.activeInHierarchy)
                return candidate;
        }

        return rootAnimator;
    }
}
