using System.Collections.Generic;
using JackyUtility;
using UnityEngine;

/// <summary>
/// Persistent authority for side-toast notifications. It owns active lifetime, priority ordering,
/// maximum visible count, and toast prefab creation.
/// </summary>
[DisallowMultipleComponent]
public class NotificationManager : MonoBehaviour
{
    private sealed class ActiveSideToast
    {
        public NotificationRequest request;
        public NotificationToastUI toastUI;
        public float remainingTime;
    }

    private sealed class ActiveWorldFloat
    {
        public WorldFloatView prefab;
        public WorldFloatView view;
        public float elapsedTime;
        public float duration;
    }

    public static NotificationManager Instance { get; private set; }

    [Header("Side Toast")]
    [SerializeField] private RectTransform sideToastRoot;
    [SerializeField, Min(1)] private int maxVisibleCount = 3;

    [Header("Toast Prefabs")]
    [SerializeField] private ItemDeltaToastUI itemDeltaToastPrefab;
    [SerializeField] private QuestPaperToastUI questPaperToastPrefab;

    [Header("World Float")]
    [SerializeField] private Transform worldFloatRoot;
    [SerializeField, Min(1)] private int maxWorldFloatVisible = 10;

    private WorldFloatProfileDatabase worldFloatProfileDatabase;
    private readonly List<ActiveSideToast> activeSideToasts = new List<ActiveSideToast>();
    private readonly List<ActiveWorldFloat> activeWorldFloats = new List<ActiveWorldFloat>();
    private readonly Dictionary<WorldFloatView, Stack<WorldFloatView>> worldFloatPools =
        new Dictionary<WorldFloatView, Stack<WorldFloatView>>();

    public RectTransform SideToastRoot => sideToastRoot;
    public int MaxVisibleCount => maxVisibleCount;
    public int ActiveNotificationCount => activeSideToasts.Count;
    public int MaxWorldFloatVisible => maxWorldFloatVisible;
    public int ActiveWorldFloatCount => activeWorldFloats.Count;
    public bool HasItemDeltaToastPrefab => itemDeltaToastPrefab != null;
    public bool HasQuestPaperToastPrefab => questPaperToastPrefab != null;
    public bool HasWorldFloatProfileDatabase => ResolveWorldFloatProfileDatabase();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(MyGameSystem.Owns(this) ? (UnityEngine.Object)this : gameObject);
            return;
        }

        Instance = this;
        if (!MyGameSystem.Owns(this)) DontDestroyOnLoad(gameObject);
    }

    private void Update()
    {
        float deltaTime = Time.unscaledDeltaTime;
        for (int i = activeSideToasts.Count - 1; i >= 0; i--)
        {
            ActiveSideToast active = activeSideToasts[i];
            active.remainingTime -= deltaTime;
            if (active.remainingTime <= 0f)
                RemoveSideToastAt(i);
        }

        for (int i = activeWorldFloats.Count - 1; i >= 0; i--)
        {
            ActiveWorldFloat active = activeWorldFloats[i];
            active.elapsedTime += deltaTime;
            active.view.ApplyProgress(active.elapsedTime / active.duration);

            if (active.elapsedTime >= active.duration)
                ReleaseWorldFloatAt(i);
        }

        EnforceSideToastVisibleLimit();
        EnforceWorldFloatVisibleLimit();
    }

    private void OnValidate()
    {
        maxVisibleCount = Mathf.Max(1, maxVisibleCount);
        maxWorldFloatVisible = Mathf.Max(1, maxWorldFloatVisible);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>
    /// Displays a request immediately. Newer notifications are inserted above older notifications
    /// with the same priority; lower-priority notifications appear below higher-priority ones.
    /// </summary>
    public bool Show(NotificationRequest request)
    {
        if (request == null)
        {
            Debug.LogWarning($"[{nameof(NotificationManager)}] Ignored a null notification request.", this);
            return false;
        }

        if (request.channel != NotificationChannel.SideToast)
        {
            Debug.LogWarning($"[{nameof(NotificationManager)}] Unsupported notification channel '{request.channel}'.", this);
            return false;
        }

        if (request.style == SideToastStyle.ItemDelta && request.amount == 0)
        {
            Debug.LogWarning($"[{nameof(NotificationManager)}] Ignored an ItemDelta notification with amount 0.", this);
            return false;
        }

        if (sideToastRoot == null)
        {
            Debug.LogError($"[{nameof(NotificationManager)}] {nameof(sideToastRoot)} is not assigned.", this);
            return false;
        }

        NotificationToastUI prefab = GetToastPrefab(request.style);
        if (prefab == null)
        {
            Debug.LogError($"[{nameof(NotificationManager)}] No toast prefab is assigned for style '{request.style}'.", this);
            return false;
        }

        request.duration = request.duration > 0f
            ? request.duration
            : NotificationRequest.DefaultDuration;

        int insertionIndex = FindInsertionIndex(request.priority);
        NotificationToastUI toastUI = Instantiate(prefab, sideToastRoot);
        toastUI.Bind(request);

        var active = new ActiveSideToast
        {
            request = request,
            toastUI = toastUI,
            remainingTime = request.duration,
        };

        activeSideToasts.Insert(insertionIndex, active);
        toastUI.transform.SetSiblingIndex(insertionIndex);
        EnforceSideToastVisibleLimit();
        return true;
    }

    /// <summary>
    /// Resolves a World Float Profile by fixed ID and displays its presentation at a world-space position.
    /// Producers never serialize direct Profile references.
    /// </summary>
    public bool ShowWorldFloat(string profileId, WorldFloatRequest request)
    {
        if (string.IsNullOrWhiteSpace(profileId))
        {
            Debug.LogWarning($"[{nameof(NotificationManager)}] Ignored a World Float request with the empty profile ID.", this);
            return false;
        }

        if (!ResolveWorldFloatProfileDatabase() ||
            !worldFloatProfileDatabase.TryGetById(profileId, out WorldFloatProfileProperty profile) ||
            profile == null)
        {
            Debug.LogError($"[{nameof(NotificationManager)}] No {nameof(WorldFloatProfileProperty)} found for key '{profileId}'.", this);
            return false;
        }

        if (profile.WorldFloatPrefab == null)
        {
            Debug.LogError($"[{nameof(NotificationManager)}] Profile '{profile.name}' has no {nameof(WorldFloatView)} Prefab.", profile);
            return false;
        }

        if (worldFloatRoot == null)
        {
            Debug.LogError($"[{nameof(NotificationManager)}] {nameof(worldFloatRoot)} is not assigned.", this);
            return false;
        }

        WorldFloatView view = GetWorldFloat(profile.WorldFloatPrefab);
        view.transform.SetParent(worldFloatRoot, true);
        view.gameObject.SetActive(true);
        view.Bind(new WorldFloatDisplayInfo(profile, request));

        activeWorldFloats.Add(new ActiveWorldFloat
        {
            prefab = profile.WorldFloatPrefab,
            view = view,
            elapsedTime = 0f,
            duration = profile.Duration,
        });

        EnforceWorldFloatVisibleLimit();
        return true;
    }

    /// <summary>Returns a display-order snapshot: index 0 is the top-most notification.</summary>
    public List<NotificationActiveInfo> GetActiveNotifications()
    {
        var result = new List<NotificationActiveInfo>(activeSideToasts.Count);
        for (int i = 0; i < activeSideToasts.Count; i++)
        {
            ActiveSideToast active = activeSideToasts[i];
            result.Add(new NotificationActiveInfo
            {
                request = active.request,
                remainingTime = Mathf.Max(0f, active.remainingTime),
            });
        }

        return result;
    }

    /// <summary>Debug-only convenience operation that removes all currently visible notifications.</summary>
    public void ClearAllNotificationsForDebug()
    {
        for (int i = activeSideToasts.Count - 1; i >= 0; i--)
            RemoveSideToastAt(i);

        for (int i = activeWorldFloats.Count - 1; i >= 0; i--)
            ReleaseWorldFloatAt(i);
    }

    private NotificationToastUI GetToastPrefab(SideToastStyle style)
    {
        switch (style)
        {
            case SideToastStyle.ItemDelta:
                return itemDeltaToastPrefab;

            case SideToastStyle.QuestPaper:
                return questPaperToastPrefab;

            default:
                return null;
        }
    }

    private int FindInsertionIndex(NotificationPriority priority)
    {
        for (int i = 0; i < activeSideToasts.Count; i++)
        {
            if (priority >= activeSideToasts[i].request.priority)
                return i;
        }

        return activeSideToasts.Count;
    }

    private void EnforceSideToastVisibleLimit()
    {
        int limit = Mathf.Max(1, maxVisibleCount);
        while (activeSideToasts.Count > limit)
            RemoveSideToastAt(activeSideToasts.Count - 1);
    }

    private void EnforceWorldFloatVisibleLimit()
    {
        int limit = Mathf.Max(1, maxWorldFloatVisible);
        while (activeWorldFloats.Count > limit)
            ReleaseWorldFloatAt(0);
    }

    private void RemoveSideToastAt(int index)
    {
        if (index < 0 || index >= activeSideToasts.Count)
            return;

        ActiveSideToast active = activeSideToasts[index];
        activeSideToasts.RemoveAt(index);

        if (active.toastUI == null)
            return;

        active.toastUI.gameObject.SetActive(false);
        Destroy(active.toastUI.gameObject);
    }

    private WorldFloatView GetWorldFloat(WorldFloatView prefab)
    {
        if (worldFloatPools.TryGetValue(prefab, out Stack<WorldFloatView> pool))
        {
            while (pool.Count > 0)
            {
                WorldFloatView pooled = pool.Pop();
                if (pooled != null)
                    return pooled;
            }
        }

        return Instantiate(prefab, worldFloatRoot);
    }

    private void ReleaseWorldFloatAt(int index)
    {
        if (index < 0 || index >= activeWorldFloats.Count)
            return;

        ActiveWorldFloat active = activeWorldFloats[index];
        activeWorldFloats.RemoveAt(index);

        if (active.view == null || active.prefab == null)
            return;

        active.view.gameObject.SetActive(false);
        active.view.transform.SetParent(worldFloatRoot, false);

        if (!worldFloatPools.TryGetValue(active.prefab, out Stack<WorldFloatView> pool))
        {
            pool = new Stack<WorldFloatView>();
            worldFloatPools.Add(active.prefab, pool);
        }

        pool.Push(active.view);
    }

    private bool ResolveWorldFloatProfileDatabase()
    {
        if (worldFloatProfileDatabase != null)
            return true;

        PropertyDatabaseManager databaseManager = PropertyDatabaseManager.Instance;
        if (databaseManager == null)
            return false;

        worldFloatProfileDatabase = databaseManager.GetDatabase<WorldFloatProfileDatabase>();
        return worldFloatProfileDatabase != null;
    }
}
