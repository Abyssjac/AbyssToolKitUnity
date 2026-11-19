using System.Collections.Generic;
using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class CameraBase : MonoBehaviour
{
    [SerializeField] private CameraMode cameraMode = CameraMode.BaseTest;
    [SerializeField] private MonoBehaviour[] reliedCameraComponents;
    [SerializeField] private bool deactivateSelfComponent = true;
    [SerializeField] protected Transform target;

    public CameraMode CameraMode => cameraMode;
    public Transform Target => target;
    public bool HasTarget => target != null;
    /// <summary>
    /// True when a local UI or gameplay system has asked this camera to stop
    /// reading player input. The camera keeps following its target while locked.
    /// </summary>
    public bool IsInputLocked
    {
        get
        {
            PruneDestroyedInputLockOwners();
            return inputLockOwners.Count > 0;
        }
    }

    public int InputLockOwnerCount
    {
        get
        {
            PruneDestroyedInputLockOwners();
            return inputLockOwners.Count;
        }
    }

    public Camera CachedCamera { get; private set; }
    private AllCameraManager registeredManager;
    private int resumeInputFrame = -1;
    protected bool CanReadPlayerInput => !IsInputLocked && Time.frameCount != resumeInputFrame;
    private readonly HashSet<MonoBehaviour> inputLockOwners = new HashSet<MonoBehaviour>();

    protected virtual void Awake()
    {
        CachedCamera = GetComponent<Camera>();
        DeactivateCamera(); // Start with the camera disabled by default. It will be activated by the AllCameraManager when needed.

        if (!TryRegister()) StartCoroutine(RegisterWhenManagerReady());
    }

    private IEnumerator RegisterWhenManagerReady()
    {
        while (!TryRegister()) yield return null;
    }

    private bool TryRegister()
    {
        if (registeredManager != null) return true;
        if (AllCameraManager.Instance == null) return false;
        registeredManager = AllCameraManager.Instance;
        registeredManager.RegisterCamera(this);
        return true;
    }

    protected virtual void OnDestroy()
    {
        if (registeredManager != null) registeredManager.UnRegisterCamera(this);
    }

    public virtual void LateUpdate()
    {
        // BaseCamera doesn't do anything in LateUpdate, but derived classes can override this method to implement their own camera behavior.
    }

    public virtual void Update()
    {
        // BaseCamera doesn't do anything in Update, but derived classes can override this method to implement their own camera behavior.
    }

    public virtual void ActivateCamera()
    {
        CachedCamera.enabled = true;
        if (TryGetComponent(out AudioListener listener)) listener.enabled = true;
        foreach (var component in reliedCameraComponents ?? System.Array.Empty<MonoBehaviour>())
        {
            if (component is IReliedCameraComponent cameraComponent) { 
                component.enabled = true;
            }
            else{ 
                Debug.LogError($"CameraBase {name} has a component in reliedCameraComponents that does not implement IReliedCameraComponent, Please Check. Component: {component}", this);
            }
        }
        if (deactivateSelfComponent)
        {
            this.enabled = true;
        }
    }

    public virtual void DeactivateCamera()
    {
        CachedCamera.enabled = false;
        if (TryGetComponent(out AudioListener listener)) listener.enabled = false;
        foreach (var component in reliedCameraComponents ?? System.Array.Empty<MonoBehaviour>())
        {
            if (component is IReliedCameraComponent cameraCopmonent)
            {
                component.enabled = false;
            }
            else { 
                Debug.LogError($"CameraBase {name} has a component in reliedCameraComponents that does not implement IReliedCameraComponent, Please Check. Component: {component}", this);
            }
        }
        if (deactivateSelfComponent)
        {
            this.enabled = false;
        }
    }

    public virtual void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }

    public virtual void ClearTarget()
    {
        SetTarget(null);
    }

    /// <summary>
    /// Adds a named local input lock. Locks are owner-based instead of boolean so
    /// overlapping UI (wheel, pause menu, dialogue, etc.) cannot release one
    /// another's lock accidentally.
    /// </summary>
    public bool AcquireInputLock(MonoBehaviour owner)
    {
        if (owner == null)
        {
            Debug.LogWarning($"[{nameof(CameraBase)}] Cannot acquire an input lock with a null owner.", this);
            return false;
        }

        PruneDestroyedInputLockOwners();
        bool wasLocked = inputLockOwners.Count > 0;
        bool added = inputLockOwners.Add(owner);
        if (added && !wasLocked)
            OnInputLockChanged(true);

        return added;
    }

    /// <summary>Releases only the lock owned by <paramref name="owner"/>.</summary>
    public bool ReleaseInputLock(MonoBehaviour owner)
    {
        PruneDestroyedInputLockOwners();
        if (owner == null)
            return false;

        bool removed = inputLockOwners.Remove(owner);
        if (removed && inputLockOwners.Count == 0)
        {
            resumeInputFrame = Time.frameCount;
            OnInputLockChanged(false);
        }

        return removed;
    }

    /// <summary>Called when this camera transitions between unlocked and locked.</summary>
    protected virtual void OnInputLockChanged(bool isLocked)
    {
    }

    private void PruneDestroyedInputLockOwners()
    {
        bool wasLocked = inputLockOwners.Count > 0;
        if (inputLockOwners.RemoveWhere(owner => owner == null) > 0 && wasLocked && inputLockOwners.Count == 0)
        {
            resumeInputFrame = Time.frameCount;
            OnInputLockChanged(false);
        }
    }
}

public interface IReliedCameraComponent
{
    CameraBase ReliedCamera { get; }
}
