using UnityEngine;

/// <summary>Binds the active camera to movement without knowing any game-specific camera mode.</summary>
[DisallowMultipleComponent]
public sealed class PlayerMovementCameraBinding : MonoBehaviour
{
    private PlayerMovementCC movement;
    private AllCameraManager manager;
    private bool wasInputEnabled;

    private void Awake() => movement = GetComponent<PlayerMovementCC>();

    private void OnEnable() => TryBindManager();

    private void Update()
    {
        if (movement == null) movement = GetComponent<PlayerMovementCC>();
        TryBindManager();
        bool inputEnabled = movement != null && movement.InputEnabled && movement.LocalSimulationEnabled;
        if (inputEnabled && !wasInputEnabled) Refresh();
        wasInputEnabled = inputEnabled;
    }

    private void TryBindManager()
    {
        if (manager == AllCameraManager.Instance) return;
        if (manager != null) manager.OnCameraModeSwitched -= CameraChanged;
        manager = AllCameraManager.Instance;
        if (manager == null) return;
        manager.OnCameraModeSwitched += CameraChanged;
        if (movement != null && movement.InputEnabled) Refresh();
    }

    private void CameraChanged(CameraMode mode)
    {
        // A locked player retains its movement basis while any temporary camera is in use.
        if (movement != null && movement.InputEnabled) Refresh();
    }

    /// <summary>Call after restoring a camera and before releasing a gameplay movement lock.</summary>
    public void Refresh()
    {
        if (movement == null) movement = GetComponent<PlayerMovementCC>();
        if (movement == null || !movement.LocalSimulationEnabled || manager == null) return;
        foreach (var camera in manager.FindCamerasActivated())
            if (camera != null && camera.CameraMode == manager.CurrentCameraMode)
            {
                movement.SetMovementReference(camera.transform, camera.CameraMode == CameraMode.FirstPerson);
                return;
            }
    }

    private void OnDisable()
    {
        if (manager != null) manager.OnCameraModeSwitched -= CameraChanged;
        manager = null;
        wasInputEnabled = false;
    }
}
