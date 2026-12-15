using System.Collections.Generic;
using UnityEngine;

namespace JackyUtility
{
    public class PropertyDatabaseManager : MonoBehaviour
    {
        public static PropertyDatabaseManager Instance { get; private set; }
        [SerializeField] private DatabaseBase[] allDatabases = System.Array.Empty<DatabaseBase>();
        private Dictionary<System.Type, DatabaseBase> databaseMap = new Dictionary<System.Type, DatabaseBase>();
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(MyGameSystem.Owns(this) ? (UnityEngine.Object)this : gameObject);
                return;
            }
            Instance = this;
            if (!MyGameSystem.Owns(this)) DontDestroyOnLoad(gameObject);

            InitDatabaseMap();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void InitDatabaseMap()
        {
            databaseMap.Clear();
            if (allDatabases == null) return;
            for (int i = 0; i < allDatabases.Length; i++)
            {
                var db = allDatabases[i];
                if (db == null) continue;
                var type = db.GetType();
                if (!databaseMap.ContainsKey(type))
                    databaseMap.Add(type, db);
            }
        }

        public T GetDatabase<T>() where T : DatabaseBase
        {
            if (databaseMap != null && databaseMap.TryGetValue(typeof(T), out var so))
                return so as T;

            Debug.LogError($"[PropertyDatabaseManager] No database found for type {typeof(T).Name}");
            return null;
        }
    }
}
