using JackyUtility;
using UnityEngine;

public enum WorldFloatDirectionMode
{
    WorldUp = 0,
    CameraUp = 1,
    SurfaceNormal = 2,
    Custom = 3,
}

public enum WorldFloatBillboardMode
{
    None = 0,
    ForwardToCamera = 1,
    ForwardToCameraYAxisOnly = 2,
    BackToCamera = 3,
    BackToCameraYAxisOnly = 4,
}

/// <summary>Reusable data-driven presentation rules for one family of world floats.</summary>
[CreateAssetMenu(
    fileName = "WorldFloatProfilePP_",
    menuName = "AllProperties/WorldFloatProfileProperty")]
public class WorldFloatProfileProperty : EnumStringKeyedProperty<Key_WorldFloatProfilePP>
{
    [Header("View")]
    [SerializeField] private WorldFloatView worldFloatPrefab;
    [SerializeField, Min(0.01f)] private float duration = 0.55f;
    [SerializeField, Min(0f)] private float surfaceNormalOffset = 0.04f;
    [Tooltip("Maximum random offset on the presentation camera's right and up axes.")]
    [SerializeField] private Vector2 randomLateralOffsetRange = new Vector2(0.04f, 0.02f);

    [Header("Movement")]
    [SerializeField] private WorldFloatDirectionMode directionMode = WorldFloatDirectionMode.CameraUp;
    [SerializeField] private Vector3 customDirection = Vector3.up;
    [SerializeField, Min(0f)] private float travelDistance = 0.4f;
    [SerializeField] private AnimationCurve positionProgress = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    [Header("Appearance")]
    [SerializeField] private AnimationCurve scaleOverLifetime = new AnimationCurve(
        new Keyframe(0f, 1.15f),
        new Keyframe(0.18f, 1f),
        new Keyframe(1f, 1f));
    [SerializeField] private AnimationCurve alphaOverLifetime = new AnimationCurve(
        new Keyframe(0f, 1f),
        new Keyframe(0.25f, 1f),
        new Keyframe(1f, 0f));
    [SerializeField] private WorldFloatBillboardMode billboardMode = WorldFloatBillboardMode.BackToCamera;

    public WorldFloatView WorldFloatPrefab => worldFloatPrefab;
    public float Duration => duration;
    public float SurfaceNormalOffset => surfaceNormalOffset;
    public Vector2 RandomLateralOffsetRange => randomLateralOffsetRange;
    public WorldFloatDirectionMode DirectionMode => directionMode;
    public Vector3 CustomDirection => customDirection;
    public float TravelDistance => travelDistance;
    public AnimationCurve PositionProgress => positionProgress;
    public AnimationCurve ScaleOverLifetime => scaleOverLifetime;
    public AnimationCurve AlphaOverLifetime => alphaOverLifetime;
    public WorldFloatBillboardMode BillboardMode => billboardMode;

    private void OnValidate()
    {
        duration = Mathf.Max(0.01f, duration);
        surfaceNormalOffset = Mathf.Max(0f, surfaceNormalOffset);
        randomLateralOffsetRange.x = Mathf.Max(0f, randomLateralOffsetRange.x);
        randomLateralOffsetRange.y = Mathf.Max(0f, randomLateralOffsetRange.y);
        travelDistance = Mathf.Max(0f, travelDistance);

        if (positionProgress == null || positionProgress.length == 0)
            positionProgress = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        if (scaleOverLifetime == null || scaleOverLifetime.length == 0)
            scaleOverLifetime = AnimationCurve.Linear(0f, 1f, 1f, 1f);
        if (alphaOverLifetime == null || alphaOverLifetime.length == 0)
            alphaOverLifetime = AnimationCurve.Linear(0f, 1f, 1f, 0f);
    }
}
