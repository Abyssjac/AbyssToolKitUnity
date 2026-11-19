using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;


// CharacterController-based player movement script. Supports top-down and first-person camera modes.
// Includes WASD movement, toggle sprint, acceleration/deceleration, gravity, and a fixed-height jump.
// Make sure to set groundMask so ground detection works correctly.
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerMovementCameraBinding))]
[DisallowMultipleComponent]
public class PlayerMovementCC : MonoBehaviour
{
    // ----------------------------
    // References
    // ----------------------------
    private CharacterController controller;
    private PlayerControl controls;

    // ---------------------------
    // Camera Settings (for camera-relative movement)
    // ---------------------------
    [SerializeField] private Camera playerCameraPrefab;   // Camera prefab to spawn; runtime direction uses moveReference
    [SerializeField] private Camera playerCameraInstance; // Optional pre-placed camera instance

    // ----------------------------
    // Movement Settings
    // ----------------------------
    [Header("Movement")]
    [FormerlySerializedAs("moveSpeed")]
    [SerializeField, Min(0f)] private float walkSpeed = 5f;
    [SerializeField, Min(0f)] private float runSpeed = 7.5f;
    [SerializeField, Min(0.01f)] private float acceleration = 18f;
    [SerializeField, Min(0.01f)] private float deceleration = 24f;
    [SerializeField, Range(0.01f, 0.99f)] private float movementInputDeadzone = 0.1f;

    [Tooltip("Rotation smoothing (higher = snappier)")]
    [SerializeField] private float rotateSpeed = 15f;

    [Tooltip("Use camera-relative movement (common for 2.5D). If off, WASD is world-space.")]
    [SerializeField] private bool useCameraRelativeMove = true;
    [SerializeField] private Transform moveReference;

    // ----------------------------
    // Ground / Gravity
    // ----------------------------
    [Header("Ground / Gravity")]
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private float gravity = 20f;             // Positive value; applied downward in code
    [SerializeField] private float fallSpeedMax = 25f;
    [SerializeField] private float groundStickVelocity = 0f;  // Small downward speed while grounded (prevents slope bounce)
    [SerializeField] private float groundRayExtra = 0.15f;    // Extra ray length for ground check

    // ----------------------------
    // Jump Settings
    // ----------------------------
    [Header("Jump")]
    [Tooltip("Maximum jump height in world units. The initial jump speed is calculated from gravity.")]
    [Min(0.01f)]
    [SerializeField] private float jumpHeight = 1.5f;

    // ----------------------------
    // Debug
    // ----------------------------
    [Header("Debug")]
    [SerializeField] private bool debugOverlay = true;
    [SerializeField] private bool debugDrawRays = true;
    [SerializeField] private bool debugLogStateChanges = false;

    // ----------------------------
    // Runtime State
    // ----------------------------
    private Vector3 moveDirWorld;        // Input direction (world-space, y=0)
    private Vector3 planarVelocity;      // Horizontal velocity (x,z)
    private float verticalVelocity;      // Vertical velocity (y)
    private bool isGrounded;
    private float inputMagnitude;
    private float currentPlanarSpeed;
    private float commandedPlanarSpeed;
    private bool isRunning;
    private bool localSimulationEnabled = true;

    // Debug cache (only log on change)
    private bool prevGrounded;
    private bool prevRunning;

    // Camera runtime
    private Camera spawnedCamera;
    public Camera LocalCamera => spawnedCamera;

    // Movement basis supplied by the camera adapter
    private bool isFirstPersonMode;
    private Transform explorationMoveReference;

    /// <summary>
    /// When false, player input is ignored (movement, rotation, and jump all stop).
    /// Set by camera mode switches or any external system that needs to freeze the player.
    /// </summary>
    public bool InputEnabled { get; set; } = true;

    /// <summary>True only for the locally owned player instance in a network session.</summary>
    public bool LocalSimulationEnabled => localSimulationEnabled;
    public bool IsGrounded => isGrounded;
    public bool IsRunning => isRunning;
    public float CurrentPlanarSpeed => currentPlanarSpeed;
    public float CommandedPlanarSpeed => commandedPlanarSpeed;
    public Transform MovementReference => explorationMoveReference != null ? explorationMoveReference : moveReference;
    public float WalkSpeed => walkSpeed;
    public float RunSpeed => runSpeed;
    public float NormalizedMoveSpeed => runSpeed <= 0.0001f
        ? 0f
        : Mathf.Clamp01(currentPlanarSpeed / runSpeed);

    // ----------------------------
    // Unity
    // ----------------------------

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        controls = GetComponent<PlayerControl>();
        spawnedCamera = playerCameraInstance != null ? playerCameraInstance : null;
    }

    private void Start()
    {
        if (localSimulationEnabled)
            EnsureLocalCamera();
        SceneManager.sceneLoaded += OnSceneLoadedEnsureCamera;

    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoadedEnsureCamera;

        if (spawnedCamera != null)
            Destroy(spawnedCamera.gameObject);

        spawnedCamera = null;
    }

    /// <summary>Supplied by a camera adapter; movement does not interpret gameplay camera modes.</summary>
    public void SetMovementReference(Transform reference, bool firstPerson = false)
    {
        explorationMoveReference = reference;
        isFirstPersonMode = firstPerson;
    }

    private void Update()
    {
        if (!localSimulationEnabled)
            return;

        if (!InputEnabled)
        {
            // One-shot actions intentionally stop horizontal movement immediately,
            // while gravity still keeps the CharacterController grounded.
            isGrounded = CheckGrounded();
            ApplyGravity(Time.deltaTime);
            controller.Move(Vector3.down * verticalVelocity * Time.deltaTime);
            ResetPlanarMotion();
            return;
        }

        ReadInput();
        isGrounded = CheckGrounded();
        UpdateSprintState();
        TryStartJump();

        // Ground/Gravity in Update: keep consistent within the same tick (recommended for CharacterController)
        ApplyGravity(Time.deltaTime);

        UpdatePlanarVelocity(Time.deltaTime);

        // Compose final velocity and move
        Vector3 velocity = planarVelocity + Vector3.down * verticalVelocity;
        controller.Move(velocity * Time.deltaTime);

        // CharacterController.velocity reflects the movement that was actually
        // accepted this frame, so walls do not make the character animate as if
        // it were still running forward.
        Vector3 actualVelocity = controller.velocity;
        currentPlanarSpeed = new Vector2(actualVelocity.x, actualVelocity.z).magnitude;

        HandleRotation();

        DebugStateChanges();
    }

    private void OnSceneLoadedEnsureCamera(Scene scene, LoadSceneMode mode)
    {
        if (localSimulationEnabled)
            EnsureLocalCamera();
    }

    private void EnsureLocalCamera()
    {
        if (!localSimulationEnabled)
            return;

        if (playerCameraPrefab == null)
        {
            Debug.LogError("[PlayerMovement] playerCameraPrefab is NULL.", this);
            return;
        }

        // If we already spawned one and it still exists, just re-bind target
        if (spawnedCamera != null)
        {
            var cameraBase = spawnedCamera.GetComponent<CameraBase>();
            if (cameraBase != null)
                cameraBase.SetTarget(transform);

            if (useCameraRelativeMove && moveReference == null)
                moveReference = spawnedCamera.transform;

            return;
        }

        // Spawn a new one
        spawnedCamera = Instantiate(playerCameraPrefab);
        var camBase = spawnedCamera.GetComponent<CameraBase>();
        if (camBase != null)
        {
            camBase.SetTarget(transform);
        }
        else
        {
            Debug.LogWarning("[PlayerMovement] Spawned camera prefab missing CameraBase.", spawnedCamera);
        }

        if (useCameraRelativeMove && moveReference == null)
        {
            Debug.LogWarning("[PlayerMovementCC] useCameraRelativeMove is true but moveReference is not set. Auto-setting to player camera.", this);
            moveReference = spawnedCamera.transform;
        }
    }

    private void OnGUI()
    {
        if (!debugOverlay) return;

        GUILayout.BeginArea(new Rect(10, 10, 460, 240), GUI.skin.box);
        GUILayout.Label($"[PlayerMovementCC] Movement reference: {(MovementReference != null ? MovementReference.name : "World")}");
        GUILayout.Label($"Grounded: {isGrounded} | Running: {isRunning} | Input Enabled: {InputEnabled}");
        GUILayout.Label($"MoveDir: {moveDirWorld} (mag={moveDirWorld.magnitude:0.00})");
        GUILayout.Label($"PlanarVel: {planarVelocity} (mag={planarVelocity.magnitude:0.00})");
        GUILayout.Label($"PlanarSpeed: {currentPlanarSpeed:0.00} | Normalized: {NormalizedMoveSpeed:0.00}");
        GUILayout.Label($"VerticalVel: {verticalVelocity:0.00}");
        GUILayout.Label($"FirstPersonMode: {isFirstPersonMode}");
        GUILayout.EndArea();
    }

    // ----------------------------
    // Input
    // ----------------------------
    private void ReadInput()
    {
        Vector2 input = controls != null ? controls.MoveInput() : Vector2.zero; // WASD / stick
        Vector3 raw = new Vector3(input.x, 0f, input.y);
        if (raw.sqrMagnitude > 1f) raw.Normalize();
        inputMagnitude = Mathf.Clamp01(raw.magnitude);

        if (isFirstPersonMode)
        {
            // First-person: input is relative to player body (yaw controlled by camera)
            Vector3 bodyF = transform.forward;
            Vector3 bodyR = transform.right;
            bodyF.y = 0f;
            bodyR.y = 0f;
            bodyF.Normalize();
            bodyR.Normalize();

            moveDirWorld = bodyR * raw.x + bodyF * raw.z;
        }
        else if (useCameraRelativeMove && MovementReference != null)
        {
            Vector3 camF = Vector3.ProjectOnPlane(MovementReference.forward, Vector3.up);
            if (camF.sqrMagnitude < .0001f)
                camF = Vector3.Cross(MovementReference.right, Vector3.up);
            camF.Normalize();
            Vector3 camR = Vector3.Cross(Vector3.up, camF).normalized;
            moveDirWorld = camR * raw.x + camF * raw.z;
        }
        else
        {
            moveDirWorld = raw;
        }
    }

    // ----------------------------
    // Movement
    // ----------------------------
    private void UpdateSprintState()
    {
        // Sprint is a toggle only while the player is already providing movement
        // input. Releasing movement always returns the next movement to walking.
        if (inputMagnitude < movementInputDeadzone)
        {
            isRunning = false;
            return;
        }

        if (controls != null && controls.SprintTriggered())
            isRunning = !isRunning;
    }

    private void UpdatePlanarVelocity(float deltaTime)
    {
        float targetSpeed = inputMagnitude < movementInputDeadzone
            ? 0f
            : inputMagnitude * (isRunning ? runSpeed : walkSpeed);

        // Integrate intended speed independently. A sub-minMoveDistance step or
        // collision may report zero actual speed; it must not restart acceleration every frame.
        float rate = targetSpeed > commandedPlanarSpeed ? acceleration : deceleration;
        commandedPlanarSpeed = Mathf.MoveTowards(commandedPlanarSpeed, targetSpeed, rate * deltaTime);

        if (moveDirWorld.sqrMagnitude < 0.0001f || commandedPlanarSpeed <= 0.0001f)
        {
            planarVelocity = Vector3.zero;
            if (moveDirWorld.sqrMagnitude < 0.0001f) commandedPlanarSpeed = 0f;
            return;
        }

        planarVelocity = moveDirWorld.normalized * commandedPlanarSpeed;
    }

    // ----------------------------
    // Rotation
    // ----------------------------
    private void HandleRotation()
    {
        // First-person: camera owns rotation, movement must not interfere
        if (isFirstPersonMode) return;

        if (moveDirWorld.sqrMagnitude < 0.01f) return;

        Quaternion target = Quaternion.LookRotation(moveDirWorld, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, target, Time.deltaTime * rotateSpeed);
    }

    // ----------------------------
    // Ground / Gravity
    // ----------------------------
    private bool CheckGrounded()
    {
        // The ground probe extends below the feet. During the first ascending
        // frames it can still see the floor; treating that as grounded cancels
        // a jump immediately, depending on frame rate.
        if (verticalVelocity < 0f) return false;
        // Use CharacterController geometry for stable ray origin
        // Calculate foot center
        Vector3 worldCenter = transform.TransformPoint(controller.center);
        float halfHeight = Mathf.Max(0f, controller.height * 0.5f - controller.radius);
        Vector3 foot = worldCenter + Vector3.down * halfHeight;

        float rayLen = controller.radius + groundRayExtra;

        // Center ray
        if (RaycastDown(foot, rayLen)) return true;

        // 4 edge points (can be extended to 8 if needed)
        float r = controller.radius * 0.9f;
        Vector3 right = transform.right * r;
        Vector3 forward = transform.forward * r;

        if (RaycastDown(foot + right, rayLen)) return true;
        if (RaycastDown(foot - right, rayLen)) return true;
        if (RaycastDown(foot + forward, rayLen)) return true;
        if (RaycastDown(foot - forward, rayLen)) return true;

        return false;
    }

    private bool RaycastDown(Vector3 origin, float length)
    {
        bool hit = Physics.Raycast(origin, Vector3.down, out RaycastHit _, length, groundMask, QueryTriggerInteraction.Ignore);

        if (debugDrawRays)
        {
            Debug.DrawRay(origin, Vector3.down * length, hit ? Color.green : Color.red);
        }

        return hit;
    }

    private void ApplyGravity(float dt)
    {
        if (isGrounded)
        {
            // Grounded: apply small downward speed to prevent isGrounded jitter
            verticalVelocity = groundStickVelocity;
            return;
        }

        // Airborne: accelerate downward (verticalVelocity positive = downward speed)
        verticalVelocity += gravity * dt;
        if (verticalVelocity > fallSpeedMax) verticalVelocity = fallSpeedMax;
    }

    // ----------------------------
    // Jump
    // ----------------------------
    private void TryStartJump()
    {
        // Ground-only jump: pressing Jump in the air is intentionally ignored.
        if (controls == null || !isGrounded || !controls.JumpTriggered())
            return;

        // verticalVelocity uses a downward-positive convention because movement applies Vector3.down.
        verticalVelocity = -Mathf.Sqrt(2f * gravity * jumpHeight);
        isGrounded = false;
    }

    // ----------------------------
    // Debug
    // ----------------------------
    private void DebugStateChanges()
    {
        if (!debugLogStateChanges) return;

        if (prevGrounded != isGrounded)
        {
            Debug.Log($"[PlayerMovementCC] Grounded changed: {prevGrounded} -> {isGrounded}", this);
            prevGrounded = isGrounded;
        }

        if (prevRunning != isRunning)
        {
            Debug.Log($"[PlayerMovementCC] Running changed: {prevRunning} -> {isRunning}", this);
            prevRunning = isRunning;
        }
    }

    // ----------------------------
    // Utility
    // ----------------------------

    public void TeleportToPosition(Vector3 position)
    {
        controller.enabled = false;
        transform.position = position;
        controller.enabled = true;
    }

    public void TeleportToPosition(Vector3 position, Quaternion rotation)
    {
        TeleportToPosition(position);
        transform.rotation = rotation;
    }

    /// <summary>
    /// Called by PlayerNetworkAuthority. Remote player instances never read local
    /// input or spawn a camera; their transform arrives through NetworkTransform.
    /// </summary>
    public void SetLocalSimulationEnabled(bool enabled)
    {
        if (localSimulationEnabled == enabled)
            return;

        localSimulationEnabled = enabled;
        InputEnabled = enabled;

        if (!enabled)
        {
            ResetPlanarMotion();
            DestroyLocalCamera();
            return;
        }

        EnsureLocalCamera();
    }

    private void ResetPlanarMotion()
    {
        moveDirWorld = Vector3.zero;
        planarVelocity = Vector3.zero;
        currentPlanarSpeed = 0f;
        commandedPlanarSpeed = 0f;
        inputMagnitude = 0f;
        isRunning = false;
    }

    private void DestroyLocalCamera()
    {
        if (spawnedCamera == null)
            return;

        Destroy(spawnedCamera.gameObject);
        spawnedCamera = null;
        moveReference = null;
        explorationMoveReference = null;
    }
}
