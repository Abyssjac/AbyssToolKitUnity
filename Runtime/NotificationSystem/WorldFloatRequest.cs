using UnityEngine;

/// <summary>
/// Runtime content submitted by a producer for one world-space floating notification.
/// The presentation Profile is selected separately by enum key and resolved by NotificationManager.
/// </summary>
public readonly struct WorldFloatRequest
{
    public WorldFloatRequest(
        Vector3 worldPosition,
        string text,
        Sprite icon,
        Camera presentationCamera,
        Vector3 surfaceNormal)
    {
        WorldPosition = worldPosition;
        Text = text;
        Icon = icon;
        PresentationCamera = presentationCamera;
        SurfaceNormal = surfaceNormal.sqrMagnitude > 0.0001f ? surfaceNormal.normalized : Vector3.up;
    }

    public Vector3 WorldPosition { get; }
    public string Text { get; }
    public Sprite Icon { get; }
    public Camera PresentationCamera { get; }
    public Vector3 SurfaceNormal { get; }
}

/// <summary>Fully resolved data consumed by a WorldFloatView.</summary>
public readonly struct WorldFloatDisplayInfo
{
    public WorldFloatDisplayInfo(WorldFloatProfileProperty profile, WorldFloatRequest request)
    {
        Profile = profile;
        WorldPosition = request.WorldPosition;
        Text = request.Text;
        Icon = request.Icon;
        PresentationCamera = request.PresentationCamera;
        SurfaceNormal = request.SurfaceNormal;
    }

    public WorldFloatProfileProperty Profile { get; }
    public Vector3 WorldPosition { get; }
    public string Text { get; }
    public Sprite Icon { get; }
    public Camera PresentationCamera { get; }
    public Vector3 SurfaceNormal { get; }
}
