using System;
using System.Collections.Generic;
using UnityEngine;
using JackyUtility;
public class AllCameraManager : MonoBehaviour
{
    public static AllCameraManager Instance { get; private set; }

    [SerializeField] private CameraMode defaultCameraMode = CameraMode.Empty;
    private List<CameraBase> currentCameras = new List<CameraBase>();
    private CameraMode currentCameraMode;
    private CameraMode cameraModeBeforeOverride = CameraMode.Empty;
    private bool hasCameraOverride;

    private List<CameraBase> allRegisteredCameras = new List<CameraBase>();
    private readonly HashSet<MonoBehaviour> cameraInputLockOwners = new HashSet<MonoBehaviour>();

    public Action<CameraMode> OnCameraModeSwitched;
    public CameraMode CurrentCameraMode => currentCameraMode;
    public bool HasCameraOverride => hasCameraOverride;
    public bool IsCameraInputLocked
    {
        get
        {
            PruneDestroyedCameraInputLockOwners();
            return cameraInputLockOwners.Count > 0;
        }
    }

    private void RegisterDebugCommands()
    {
        if (DebugConsoleManager.Instance == null) return;

        // Usage: cam <mode>   e.g. "cam FollowTarget"
        DebugConsoleManager.Instance.RegisterCommand(new DebugCommand(
            "cam",
            "Switch camera mode. Usage: cam <CameraMode>. Requests are blocked while a camera override is active.",
            args =>
            {
                if (args.Length == 0)
                {
                    Debug.LogWarning("cam command requires a mode argument. Current mode: " + currentCameraMode);
                    return;
                }

                if (Enum.TryParse(args[0], true, out CameraMode mode))
                {
                    if (SwitchCameraMode(mode))
                        Debug.Log($"Camera switched to {mode}");
                }
                else
                {
                    Debug.LogWarning($"Unknown CameraMode: {args[0]}. Available: {string.Join(", ", Enum.GetNames(typeof(CameraMode)))}");
                }
            }
        ));
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (defaultCameraMode == CameraMode.Empty) { Debug.LogError("Remember To Set the DefaultCameraMode, Current is Empty"); }

        RegisterDebugCommands();
    }

    public void RegisterCamera(CameraBase tarCameraBase)
    {
        if (tarCameraBase == null) { Debug.LogError($"[{nameof(AllCameraManager)}] Trying to register a NULL camera.", this); return; }
        if (allRegisteredCameras.Contains(tarCameraBase)) { Debug.LogError("Trying to Register a CameraBase that has already been registered, Please Check"); return; }
        allRegisteredCameras.Add(tarCameraBase);
        ApplyInputLocksTo(tarCameraBase);

        if (currentCameras.Count == 0 && tarCameraBase.CameraMode == defaultCameraMode) { 
            SwitchCameraMode(defaultCameraMode);
        }

        Debug.Log($"Camera '{tarCameraBase.name}' registered to AllCameraManager. Total registered cameras: {allRegisteredCameras.Count}");
    }

    public void UnRegisterCamera(CameraBase tarCameraBase)
    {
        if (tarCameraBase == null) { Debug.LogError("Trying to UnRegister a Null CameraBase, Please Check"); return; }
        if (!allRegisteredCameras.Contains(tarCameraBase)) { Debug.LogError("Trying to UnRegister a CameraBase that has not been registered, Please Check"); return; }
        allRegisteredCameras.Remove(tarCameraBase);

        if (currentCameras.Contains(tarCameraBase))
        {
            tarCameraBase.DeactivateCamera();
            currentCameras.Remove(tarCameraBase);
            if (currentCameras.Count == 0 && FindCamerasByMode(defaultCameraMode).Count > 0)
            {
                SwitchCameraMode(defaultCameraMode);
            }
        }

        Debug.Log($"Camera '{tarCameraBase.name}' unregistered from AllCameraManager. Total registered cameras: {allRegisteredCameras.Count}");
    }

    public bool SwitchCameraMode(CameraMode tarMode)
    {
        if (hasCameraOverride)
        {
            Debug.LogWarning(
                $"[{nameof(AllCameraManager)}] Cannot switch to '{tarMode}' while a camera override is active. Current override mode: {currentCameraMode}.",
                this);
            return false;
        }

        return ApplyCameraMode(tarMode);
    }

    private bool ApplyCameraMode(CameraMode tarMode)
    {
        CleanupNullCameras();

        if (tarMode == CameraMode.Empty)
        {
            Debug.LogError($"[{nameof(AllCameraManager)}] Cannot switch to CameraMode.Empty.", this);
            return false;
        }
        List<CameraBase> targetCameras = FindCamerasByMode(tarMode);
        if (targetCameras == null || targetCameras.Count == 0)
        {
            Debug.LogError($"[{nameof(AllCameraManager)}] No registered camera found for mode '{tarMode}'.", this);
            return false;
        }
        for (int i = 0; i < allRegisteredCameras.Count; i++)
        {
            CameraBase curCam = allRegisteredCameras[i];

            if (targetCameras.Contains(curCam))
            {
                ApplyInputLocksTo(curCam);
                curCam.ActivateCamera();
            }
            else { 
                curCam.DeactivateCamera();  
            }
        }
        currentCameras = targetCameras;
        currentCameraMode = tarMode;

        OnCameraModeSwitched?.Invoke(currentCameraMode);
        return true;
    }

    public bool BeginCameraOverride(CameraMode overrideMode)
    {
        if (hasCameraOverride)
        {
            Debug.LogWarning($"[{nameof(AllCameraManager)}] Camera override is already active. Current mode: {currentCameraMode}.", this);
            return false;
        }

        if (overrideMode == CameraMode.Empty)
        {
            Debug.LogError($"[{nameof(AllCameraManager)}] Cannot begin camera override with CameraMode.Empty.", this);
            return false;
        }

        CameraMode previousMode = currentCameraMode != CameraMode.Empty ? currentCameraMode : defaultCameraMode;
        CameraMode modeToRestore = previousMode != overrideMode ? previousMode : defaultCameraMode;

        cameraModeBeforeOverride = modeToRestore;
        hasCameraOverride = true;

        if (!ApplyCameraMode(overrideMode))
        {
            hasCameraOverride = false;
            cameraModeBeforeOverride = CameraMode.Empty;
            return false;
        }

        return true;
    }

    public bool EndCameraOverride()
    {
        if (!hasCameraOverride)
        {
            Debug.LogWarning($"[{nameof(AllCameraManager)}] Tried to end camera override, but no override is active.", this);
            return false;
        }

        CameraMode restoreMode = cameraModeBeforeOverride != CameraMode.Empty ? cameraModeBeforeOverride : defaultCameraMode;
        hasCameraOverride = false;
        cameraModeBeforeOverride = CameraMode.Empty;

        return ApplyCameraMode(restoreMode);
    }

    public List<CameraBase> FindCamerasActivated()
    {
        return new List<CameraBase>(currentCameras);
    }

    /// <summary>
    /// Locks input on every registered camera. This is deliberately manager-wide:
    /// a camera switched in while a UI is open must inherit the same lock.
    /// </summary>
    public bool AcquireCameraInputLock(MonoBehaviour owner)
    {
        if (owner == null)
        {
            Debug.LogWarning($"[{nameof(AllCameraManager)}] Cannot acquire a camera input lock with a null owner.", this);
            return false;
        }

        PruneDestroyedCameraInputLockOwners();
        bool added = cameraInputLockOwners.Add(owner);
        if (!added)
            return false;

        for (int i = 0; i < allRegisteredCameras.Count; i++)
            allRegisteredCameras[i]?.AcquireInputLock(owner);

        return true;
    }

    /// <summary>Releases only this owner's lock from every registered camera.</summary>
    public bool ReleaseCameraInputLock(MonoBehaviour owner)
    {
        PruneDestroyedCameraInputLockOwners();
        if (owner == null || !cameraInputLockOwners.Remove(owner))
            return false;

        for (int i = 0; i < allRegisteredCameras.Count; i++)
            allRegisteredCameras[i]?.ReleaseInputLock(owner);

        return true;
    }

    public List<CameraBase> FindCamerasByMode(CameraMode mode)
    {
        List<CameraBase> camerasWithMode = new List<CameraBase>();
        for (int i = 0; i < allRegisteredCameras.Count; i++)
        {
            CameraBase cam = allRegisteredCameras[i];
            if (cam == null)
                continue;
            if (cam.CameraMode == mode)
                camerasWithMode.Add(cam);
        }

        return camerasWithMode;
    }

    private void DeactivateAllRegisteredCameras()
    {
        for (int i = 0; i < allRegisteredCameras.Count; i++)
        {
            CameraBase cam = allRegisteredCameras[i];
            if (cam == null)
                continue;

            cam.DeactivateCamera();
        }
    }

    private void CleanupNullCameras()
    {
        for (int i = allRegisteredCameras.Count - 1; i >= 0; i--)
        {
            if (allRegisteredCameras[i] == null)
                allRegisteredCameras.RemoveAt(i);
        }
    }

    private void ApplyInputLocksTo(CameraBase camera)
    {
        if (camera == null)
            return;

        PruneDestroyedCameraInputLockOwners();
        foreach (MonoBehaviour owner in cameraInputLockOwners)
            camera.AcquireInputLock(owner);
    }

    private void PruneDestroyedCameraInputLockOwners()
    {
        if (cameraInputLockOwners.RemoveWhere(owner => owner == null) == 0)
            return;

        // A destroyed lock owner no longer has a matching Release call. Let every
        // registered camera prune its own mirrored owner set as well.
        for (int i = 0; i < allRegisteredCameras.Count; i++)
        {
            CameraBase camera = allRegisteredCameras[i];
            _ = camera != null && camera.IsInputLocked;
        }
    }
}

public enum CameraMode
{ 
    Empty = 0,
    BaseTest = 1,
    FollowTarget = 2,
    FreePerspective = 3,
    FirstPerson = 4,
    ThirdPerson = 5,
    Cutscene = 6,
    MemoryReading = 7,
    Game_PlayerView = 20,
    Game_VoyageView = 21,
}
