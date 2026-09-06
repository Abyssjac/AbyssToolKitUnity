using AbyssToolKitUnity.Utility;
using UnityEditor;
using UnityEngine;

namespace AbyssToolKitUnity.Editor.Utility
{
    /// <summary>
    /// Creates configured UGUI Prefabs from the Hierarchy's fixed
    /// Create/Custom UI menu. All project-specific Prefab references live in
    /// the one <see cref="CustomUIComponentLibrary"/> asset under Assets.
    /// </summary>
    public static class CustomUICreationMenu
    {
        private const string _panelMenuPath = "GameObject/UI (Canvas)/Custom/Panel";
        private const string _buttonMenuPath = "GameObject/UI (Canvas)/Custom/Button";
        private const string _scrollPanelMenuPath = "GameObject/UI (Canvas)/Custom/Scroll Panel";
        private const string _settingsMenuPath = "Tools/Abyss Tool Kit/Custom UI/Select Component Library";
        private const int _menuPriority = 10;

        [MenuItem(_panelMenuPath, false, _menuPriority)]
        private static void CreatePanel(MenuCommand command)
        {
            CreateComponent(command, CustomUIComponentType.Panel);
        }

        [MenuItem(_panelMenuPath, true)]
        private static bool ValidateCreatePanel()
        {
            return CanCreate(CustomUIComponentType.Panel);
        }

        [MenuItem(_buttonMenuPath, false, _menuPriority)]
        private static void CreateButton(MenuCommand command)
        {
            CreateComponent(command, CustomUIComponentType.Button);
        }

        [MenuItem(_buttonMenuPath, true)]
        private static bool ValidateCreateButton()
        {
            return CanCreate(CustomUIComponentType.Button);
        }

        [MenuItem(_scrollPanelMenuPath, false, _menuPriority)]
        private static void CreateScrollPanel(MenuCommand command)
        {
            CreateComponent(command, CustomUIComponentType.ScrollPanel);
        }

        [MenuItem(_scrollPanelMenuPath, true)]
        private static bool ValidateCreateScrollPanel()
        {
            return CanCreate(CustomUIComponentType.ScrollPanel);
        }

        [MenuItem(_settingsMenuPath)]
        private static void SelectComponentLibrary()
        {
            if (TryGetComponentLibrary(out CustomUIComponentLibrary library, out string message))
            {
                Selection.activeObject = library;
                EditorGUIUtility.PingObject(library);
                return;
            }

            Debug.LogWarning($"[{nameof(CustomUICreationMenu)}] {message} " +
                             "Create one via Assets/Create/Abyss Tool Kit/Custom UI Component Library.");
        }

        private static bool CanCreate(CustomUIComponentType type)
        {
            return TryResolveParent(null, out _)
                   && TryGetComponentLibrary(out CustomUIComponentLibrary library, out _)
                   && library.TryGetComponent(type, out CustomUIComponent component)
                   && IsValidPrefab(component != null ? component.Prefab : null);
        }

        private static void CreateComponent(MenuCommand command, CustomUIComponentType type)
        {
            if (!TryResolveParent(command, out Transform parent))
            {
                Debug.LogWarning($"[{nameof(CustomUICreationMenu)}] Select or right-click a Canvas or one of its child UI objects before creating Custom UI.");
                return;
            }

            if (!TryGetComponentLibrary(out CustomUIComponentLibrary library, out string libraryMessage))
            {
                Debug.LogWarning($"[{nameof(CustomUICreationMenu)}] {libraryMessage} " +
                                 "Create one via Assets/Create/Abyss Tool Kit/Custom UI Component Library.");
                return;
            }

            if (!library.TryGetComponent(type, out CustomUIComponent component) || component == null)
            {
                Debug.LogWarning($"[{nameof(CustomUICreationMenu)}] Library '{library.name}' must contain exactly one '{type}' entry.", library);
                return;
            }

            GameObject prefab = component.Prefab;
            if (!IsValidPrefab(prefab))
            {
                Debug.LogWarning($"[{nameof(CustomUICreationMenu)}] The '{type}' entry in '{library.name}' needs a Prefab whose root has a RectTransform.", library);
                return;
            }

            int undoGroup = Undo.GetCurrentGroup();
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Create Custom UI " + prefab.name);

            GameObject instance = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (instance == null)
            {
                Undo.CollapseUndoOperations(undoGroup);
                Debug.LogError($"[{nameof(CustomUICreationMenu)}] Could not instantiate '{prefab.name}'.", prefab);
                return;
            }

            Undo.RegisterCreatedObjectUndo(instance, "Create Custom UI " + prefab.name);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.UserAction);
            instance.name = prefab.name;
            instance.transform.SetAsLastSibling();

            Selection.activeGameObject = instance;
            EditorGUIUtility.PingObject(instance);
            Undo.CollapseUndoOperations(undoGroup);
        }

        private static bool TryResolveParent(MenuCommand command, out Transform parent)
        {
            GameObject contextObject = command != null ? command.context as GameObject : null;
            Transform candidate = contextObject != null ? contextObject.transform : Selection.activeTransform;

            if (candidate == null || candidate.GetComponentInParent<Canvas>(true) == null)
            {
                parent = null;
                return false;
            }

            parent = candidate;
            return true;
        }

        private static bool TryGetComponentLibrary(out CustomUIComponentLibrary library, out string message)
        {
            string[] guids = AssetDatabase.FindAssets("t:CustomUIComponentLibrary", new[] { "Assets" });
            if (guids.Length == 0)
            {
                library = null;
                message = "No Custom UI Component Library was found under Assets.";
                return false;
            }

            if (guids.Length > 1)
            {
                library = null;
                message = "More than one Custom UI Component Library was found under Assets. Keep exactly one.";
                return false;
            }

            string assetPath = AssetDatabase.GUIDToAssetPath(guids[0]);
            library = AssetDatabase.LoadAssetAtPath<CustomUIComponentLibrary>(assetPath);
            if (library == null)
            {
                message = "The Custom UI Component Library asset could not be loaded.";
                return false;
            }

            message = string.Empty;
            return true;
        }

        private static bool IsValidPrefab(GameObject prefab)
        {
            return prefab != null
                   && PrefabUtility.IsPartOfPrefabAsset(prefab)
                   && prefab.GetComponent<RectTransform>() != null;
        }
    }
}
