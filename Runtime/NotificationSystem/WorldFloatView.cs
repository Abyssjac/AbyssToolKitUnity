using TMPro;
using UnityEngine;

/// <summary>World-space, pooled presentation view driven entirely by a resolved display info object.</summary>
[DisallowMultipleComponent]
public class WorldFloatView : MonoBehaviour
{
    [Header("Display")]
    [SerializeField] private TextMeshPro textLabel;
    [SerializeField] private SpriteRenderer iconRenderer;

    private WorldFloatDisplayInfo displayInfo;
    private Vector3 startPosition;
    private Vector3 travelDirection;
    private Vector3 baseScale;
    private Color baseTextColor;
    private Color baseIconColor;

    private void Awake()
    {
        CacheReferences();
        baseScale = transform.localScale;
        if (textLabel != null)
            baseTextColor = textLabel.color;
        if (iconRenderer != null)
            baseIconColor = iconRenderer.color;
    }

    private void OnValidate()
    {
        CacheReferences();
    }

    /// <summary>Called by NotificationManager when the view is obtained from its pool.</summary>
    public void Bind(WorldFloatDisplayInfo info)
    {
        displayInfo = info;
        WorldFloatProfileProperty profile = displayInfo.Profile;
        Camera camera = displayInfo.PresentationCamera;

        startPosition = displayInfo.WorldPosition + displayInfo.SurfaceNormal * profile.SurfaceNormalOffset;
        if (camera != null)
        {
            Vector2 randomOffset = profile.RandomLateralOffsetRange;
            startPosition += camera.transform.right * Random.Range(-randomOffset.x, randomOffset.x);
            startPosition += camera.transform.up * Random.Range(-randomOffset.y, randomOffset.y);
        }

        travelDirection = ResolveTravelDirection(profile, camera, displayInfo.SurfaceNormal);
        transform.position = startPosition;
        transform.localScale = baseScale;

        if (textLabel != null)
        {
            textLabel.text = displayInfo.Text ?? string.Empty;
            textLabel.color = baseTextColor;
        }

        if (iconRenderer != null)
        {
            iconRenderer.sprite = displayInfo.Icon;
            iconRenderer.enabled = displayInfo.Icon != null;
            iconRenderer.color = baseIconColor;
        }

        ApplyProgress(0f);
    }

    /// <summary>Called by NotificationManager with unscaled normalized lifetime progress.</summary>
    public void ApplyProgress(float normalizedTime)
    {
        WorldFloatProfileProperty profile = displayInfo.Profile;
        if (profile == null)
            return;

        float time = Mathf.Clamp01(normalizedTime);
        float positionT = profile.PositionProgress.Evaluate(time);
        float scale = profile.ScaleOverLifetime.Evaluate(time);
        float alpha = Mathf.Clamp01(profile.AlphaOverLifetime.Evaluate(time));

        transform.position = startPosition + travelDirection * (profile.TravelDistance * positionT);
        transform.localScale = baseScale * scale;
        ApplyBillboard(profile.BillboardMode, displayInfo.PresentationCamera);

        if (textLabel != null)
        {
            Color color = baseTextColor;
            color.a *= alpha;
            textLabel.color = color;
        }

        if (iconRenderer != null && iconRenderer.enabled)
        {
            Color color = baseIconColor;
            color.a *= alpha;
            iconRenderer.color = color;
        }
    }

    private static Vector3 ResolveTravelDirection(
        WorldFloatProfileProperty profile,
        Camera presentationCamera,
        Vector3 surfaceNormal)
    {
        Vector3 direction;
        switch (profile.DirectionMode)
        {
            case WorldFloatDirectionMode.CameraUp:
                direction = presentationCamera != null ? presentationCamera.transform.up : Vector3.up;
                break;
            case WorldFloatDirectionMode.SurfaceNormal:
                direction = surfaceNormal;
                break;
            case WorldFloatDirectionMode.Custom:
                direction = profile.CustomDirection;
                break;
            default:
                direction = Vector3.up;
                break;
        }

        return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.up;
    }

    private void ApplyBillboard(WorldFloatBillboardMode mode, Camera presentationCamera)
    {
        if (mode == WorldFloatBillboardMode.None || presentationCamera == null)
            return;

        bool yAxisOnly = mode == WorldFloatBillboardMode.ForwardToCameraYAxisOnly ||
                         mode == WorldFloatBillboardMode.BackToCameraYAxisOnly;
        bool backToCamera = mode == WorldFloatBillboardMode.BackToCamera ||
                            mode == WorldFloatBillboardMode.BackToCameraYAxisOnly;

        Vector3 directionToCamera = presentationCamera.transform.position - transform.position;
        if (yAxisOnly)
            directionToCamera.y = 0f;

        if (directionToCamera.sqrMagnitude <= 0.0001f)
            return;

        // TextMeshPro and SpriteRenderer views in this system are authored with their readable
        // side on local -Z. BackToCamera makes that side face the camera without mirroring.
        Vector3 forward = backToCamera ? -directionToCamera : directionToCamera;
        Vector3 up = yAxisOnly ? Vector3.up : presentationCamera.transform.up;
        transform.rotation = Quaternion.LookRotation(forward.normalized, up);
    }

    private void CacheReferences()
    {
        if (textLabel == null)
            textLabel = GetComponentInChildren<TextMeshPro>(true);
        if (iconRenderer == null)
            iconRenderer = GetComponentInChildren<SpriteRenderer>(true);
    }
}
