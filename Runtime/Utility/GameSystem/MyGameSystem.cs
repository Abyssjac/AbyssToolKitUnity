using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-10000), DisallowMultipleComponent]
public class MyGameSystem : MonoBehaviour
{
    public static MyGameSystem Instance { get; private set; }

    [Tooltip("Services authored under this root. Keep this child inactive in the prefab; the owning root activates it after claiming the singleton.")]
    public GameObject managedServices;

    [Tooltip("Legacy standalone prefabs. New project variants can put their services under the managed child.")]
    public GameObject[] allSystemPrefabSingletons = Array.Empty<GameObject>();

    readonly List<GameObject> legacyServices = new List<GameObject>();

    public static bool Owns(Component service)
    {
        return Instance != null && service != null &&
            (service.transform == Instance.transform || service.transform.IsChildOf(Instance.transform));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetInstance() => Instance = null;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }

        if (transform.parent != null)
        {
            Debug.LogError("[MyGameSystem] Place the GameSystemSingleton Variant at the scene root.", this);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (allSystemPrefabSingletons != null)
        {
            foreach (var prefab in allSystemPrefabSingletons)
            {
                if (prefab != null) legacyServices.Add(Instantiate(prefab));
                else Debug.LogWarning("[MyGameSystem] A legacy service Prefab is unassigned.", this);
            }
        }

        if (managedServices == null) return;
        if (managedServices.transform.parent != transform)
        {
            Debug.LogError("[MyGameSystem] Managed Services must be a direct child of the system root.", this);
            return;
        }
        managedServices.SetActive(true);
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        Instance = null;
        foreach (var service in legacyServices)
            if (service != null) Destroy(service);
        legacyServices.Clear();
    }
}
