using UnityEngine;

/// <summary>
/// Optional single-player bridge. Movement owns the transform; this component
/// maps accepted CharacterController speed to the controller's Idle/Walk/Run blend points.
/// Capsule players do not need this component or an Animator.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerMovementCC), typeof(PlayerAnimationController))]
public sealed class PlayerLocalAnimationDriver : MonoBehaviour
{
    [SerializeField] private PlayerMovementCC movement;
    [SerializeField] private PlayerAnimationController animationController;
    [SerializeField, Range(0.01f, 0.99f)] private float walkBlendPoint = 0.25f;
    [SerializeField, Min(0f)] private float stationaryThreshold = 0.02f;

    public float MoveBlend { get; private set; }

    private void Awake()
    {
        if (movement == null) movement = GetComponent<PlayerMovementCC>();
        if (animationController == null) animationController = GetComponent<PlayerAnimationController>();
    }

    private void LateUpdate()
    {
        float speed = movement != null && movement.isActiveAndEnabled && movement.InputEnabled && movement.LocalSimulationEnabled
            ? movement.CurrentPlanarSpeed : 0f;
        MoveBlend = SpeedToBlend(speed, movement != null ? movement.WalkSpeed : 0f,
            movement != null ? movement.RunSpeed : 0f, walkBlendPoint, stationaryThreshold);
        if (animationController != null) animationController.ApplyLocomotion(MoveBlend);
    }

    // Match AC_CharacterMain's 0 / .25 / 1 thresholds even when movement speeds change.
    public static float SpeedToBlend(float speed, float walkSpeed, float runSpeed, float walkPoint = 0.25f, float deadzone = 0.02f)
    {
        if (speed <= deadzone) return 0f;
        walkPoint = Mathf.Clamp(walkPoint, .01f, .99f);
        if (walkSpeed <= .0001f) return runSpeed <= .0001f ? 0f : Mathf.Clamp01(speed / runSpeed);
        if (speed <= walkSpeed || runSpeed <= walkSpeed) return Mathf.Clamp01(speed / walkSpeed) * walkPoint;
        return Mathf.Lerp(walkPoint, 1f, Mathf.InverseLerp(walkSpeed, runSpeed, speed));
    }

    private void OnDisable()
    {
        MoveBlend = 0f;
        if (animationController != null) animationController.ApplyLocomotion(0f);
    }
}
