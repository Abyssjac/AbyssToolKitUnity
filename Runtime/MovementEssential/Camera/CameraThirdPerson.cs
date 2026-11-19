using UnityEngine;

[DisallowMultipleComponent]
public class CameraThirdPerson : CameraBase
{
    [Header("Target")]
    [Tooltip("Offset from target pivot to the point this camera looks at.")]
    [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.4f, 0f);

    [Header("Orbit")]
    [SerializeField] private bool enableInputRotation = true;
    [SerializeField] private bool rotateOnlyWhenRightMouseHeld = false;
    [SerializeField] private float yaw = 0f;
    [SerializeField] private float pitch = 20f;
    [SerializeField] private float minPitch = -30f;
    [SerializeField] private float maxPitch = 70f;

    [Header("Sensitivity")]
    [SerializeField] private float sensitivityX = 3f;
    [SerializeField] private float sensitivityY = 2f;
    [SerializeField] private bool invertX = false;
    [SerializeField] private bool invertY = false;

    [Header("Distance / Zoom")]
    [SerializeField] private float distance = 5f;
    [SerializeField] private float minDistance = 2f;
    [SerializeField] private float maxDistance = 8f;
    [SerializeField] private bool enableZoom = true;
    [SerializeField] private float zoomSpeed = 2f;

    [Header("Smoothing")]
    [SerializeField] private float positionSmoothTime = 0.06f;
    [SerializeField] private float rotationLerp = 60f;
    [SerializeField] private float collisionDistanceLerp = 20f;

    [Header("Target Rotation")]
    [SerializeField] private bool rotateTargetWithYaw = false;
    [SerializeField] private bool alignYawToTargetOnActivate = true;

    [Header("Collision")]
    [SerializeField] private bool enableCollision = true;
    [SerializeField] private LayerMask collisionMask = ~0;
    [SerializeField] private float collisionRadius = 0.25f;
    [SerializeField] private float collisionBuffer = 0.15f;

    [Header("Cursor")]
    [SerializeField] private bool lockCursorOnActive = false;

    [Header("Debug")]
    [SerializeField] private bool drawDebug = true;

    private float currentYaw;
    private float currentPitch;
    private float currentDistance;
    private Vector3 positionVelocity;
    private int resumeFrame = -1;

    /// <summary>A caller-owned snapshot; separate interactions cannot overwrite each other's state.</summary>
    public struct StateSnapshot
    {
        internal CameraThirdPerson source;
        internal Transform target;
        internal float yaw, pitch, distance, desiredDistance, fov;
        internal Vector3 position, targetPosition;
        internal Quaternion rotation;
    }

    public StateSnapshot CaptureState()
    {
        return new StateSnapshot
        {
            source = this, target = target,
            yaw = currentYaw, pitch = currentPitch, distance = currentDistance,
            desiredDistance = distance, fov = CachedCamera.fieldOfView,
            position = transform.position, rotation = transform.rotation,
            targetPosition = target != null ? target.position : Vector3.zero
        };
    }

    public bool TryGetReturnPose(StateSnapshot snapshot, out Vector3 position, out Quaternion rotation, out float fov)
    {
        position = snapshot.position; rotation = snapshot.rotation; fov = snapshot.fov;
        if (snapshot.source != this || snapshot.target != target) return false;
        if (target != null) position += target.position - snapshot.targetPosition;
        return true;
    }

    protected override void Awake()
    {
        currentYaw = yaw;
        currentPitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        currentDistance = Mathf.Clamp(distance, minDistance, maxDistance);

        base.Awake();
    }

    public override void ActivateCamera()
    {
        base.ActivateCamera();

        if (lockCursorOnActive && !IsInputLocked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (alignYawToTargetOnActivate && target != null)
            currentYaw = target.eulerAngles.y;

        currentPitch = Mathf.Clamp(currentPitch, minPitch, maxPitch);
        currentDistance = Mathf.Clamp(distance, minDistance, maxDistance);
        SnapToTargetImmediate();
    }

    public override void DeactivateCamera()
    {
        base.DeactivateCamera();

        if (lockCursorOnActive && !IsInputLocked)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        positionVelocity = Vector3.zero;
    }

    public override void SetTarget(Transform newTarget)
    {
        if (target == newTarget) return;
        base.SetTarget(newTarget);

        positionVelocity = Vector3.zero;

        if (alignYawToTargetOnActivate && target != null)
            currentYaw = target.eulerAngles.y;

        if (CachedCamera != null && CachedCamera.enabled)
            SnapToTargetImmediate();
    }

    public override void Update()
    {
        if (target == null) return;

        float dt = Time.deltaTime;
        ReadInput();

        Vector3 focus = target.position + targetOffset;
        Quaternion orbitRotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
        float correctedDistance = ResolveCollisionDistance(focus, orbitRotation);
        currentDistance = Mathf.Lerp(currentDistance, correctedDistance, 1f - Mathf.Exp(-collisionDistanceLerp * dt));

        Vector3 desiredPosition = focus - (orbitRotation * Vector3.forward) * currentDistance;
        transform.position = Vector3.SmoothDamp(transform.position, desiredPosition, ref positionVelocity, positionSmoothTime);

        Quaternion desiredRotation = Quaternion.LookRotation(focus - transform.position, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, 1f - Mathf.Exp(-rotationLerp * dt));

        if (rotateTargetWithYaw)
            target.rotation = Quaternion.Euler(0f, currentYaw, 0f);

        if (drawDebug)
        {
            Debug.DrawLine(focus, transform.position, Color.cyan);
            Debug.DrawRay(focus, Vector3.up * 0.5f, Color.yellow);
        }
    }

    private void ReadInput()
    {
        if (!CanReadPlayerInput || Time.frameCount == resumeFrame)
            return;

        if (enableInputRotation && (!rotateOnlyWhenRightMouseHeld || PlayerCameraInput.RightMouseHeld))
        {
            Vector2 look = PlayerCameraInput.Look;
            float mouseX = look.x * sensitivityX * (invertX ? -1f : 1f);
            float mouseY = look.y * sensitivityY * (invertY ? -1f : 1f);

            currentYaw += mouseX;
            currentPitch -= mouseY;
            currentPitch = Mathf.Clamp(currentPitch, minPitch, maxPitch);
        }

        if (enableZoom)
        {
            float scroll = PlayerCameraInput.Scroll;
            if (Mathf.Abs(scroll) > 0.001f)
            {
                distance -= scroll * zoomSpeed;
                distance = Mathf.Clamp(distance, minDistance, maxDistance);
            }
        }
    }

    private float ResolveCollisionDistance(Vector3 focus, Quaternion orbitRotation)
    {
        float desiredDistance = Mathf.Clamp(distance, minDistance, maxDistance);
        if (!enableCollision)
            return desiredDistance;

        Vector3 cameraDir = -(orbitRotation * Vector3.forward);
        if (Physics.SphereCast(
                focus,
                collisionRadius,
                cameraDir,
                out RaycastHit hit,
                desiredDistance,
                collisionMask,
                QueryTriggerInteraction.Ignore))
        {
            return Mathf.Clamp(hit.distance - collisionBuffer, minDistance, desiredDistance);
        }

        return desiredDistance;
    }

    private void SnapToTargetImmediate()
    {
        if (target == null)
            return;

        Vector3 focus = target.position + targetOffset;
        Quaternion orbitRotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
        currentDistance = ResolveCollisionDistance(focus, orbitRotation);

        transform.position = focus - (orbitRotation * Vector3.forward) * currentDistance;
        transform.rotation = Quaternion.LookRotation(focus - transform.position, Vector3.up);
        positionVelocity = Vector3.zero;
    }

    protected override void OnInputLockChanged(bool isLocked)
    {
        if (isLocked)
            positionVelocity = Vector3.zero;
    }

    public bool RestoreState(StateSnapshot snapshot)
    {
        if (!TryGetReturnPose(snapshot, out var position, out var rotation, out var fov)) return false;
        currentYaw = snapshot.yaw; currentPitch = snapshot.pitch;
        currentDistance = snapshot.distance; distance = snapshot.desiredDistance;
        transform.SetPositionAndRotation(position, rotation); CachedCamera.fieldOfView = fov;
        positionVelocity = Vector3.zero; resumeFrame = Time.frameCount;
        return true;
    }

    private void OnDrawGizmosSelected()
    {
        if (!drawDebug || target == null) return;

        Vector3 focus = target.position + targetOffset;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(focus, 0.25f);

        Gizmos.color = Color.white;
        Gizmos.DrawLine(focus, transform.position);
    }
}
