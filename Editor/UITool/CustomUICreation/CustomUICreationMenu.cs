using AbyssToolKitUnity.Utility;
using UnityEditor;
using UnityEngine;

namespace AbyssToolKitUnity.Editor.Utility
{
    /// <summary>
    /// Creates configured UGUI Prefabs from the Hierarchy's fixed
    /// Create/Custom UI menu. Prefab references are read from the active
    /// <see cref="CustomUIComponentLibrary"/> selected in the editor tools.
    /// </summary>
    public static class CustomUICreationMenu
    {
        private const string _activeLibraryEditorPrefsKey = "AbyssToolKitUnity.CustomUI.ActiveComponentLibraryGuid";
        private const string _panelMenuPath = "GameObject/UI (Canvas)/Custom/Panel";
        private const string _buttonMenuPath = "GameObject/UI (Canvas)/Custom/Button";
        private const string _slotMenuPath = "GameObject/UI (Canvas)/Custom/Slot";
        private const string _scrollMenuMenuPath = "GameObject/UI (Canvas)/Custom/Scroll Menu";
        private const string _tabMenuPath = "GameObject/UI (Canvas)/Custom/Tab";
        private const string _toggleMenuPath = "GameObject/UI (Canvas)/Custom/Toggle";
        private const string _progressBarMenuPath = "GameObject/UI (Canvas)/Custom/Progress Bar";
        private const string _sliderMenuPath = "GameObject/UI (Canvas)/Custom/Slider";
        private const int _menuPriority = 10;

        /// <summary>
        /// Gets the Component Library explicitly selected for this Unity editor.
        /// The selection is stored by asset GUID, so moving the asset does not
        /// invalidate it.
        /// </summary>
        public static bool TryGetActiveComponentLibrary(out CustomUIComponentLibrary library, out string message)
        {
            string guid = EditorPrefs.GetString(_activeLibraryEditorPrefsKey, string.Empty);
            if (string.IsNullOrWhiteSpace(guid))
            {
                library = null;
                message = "No active Custom UI Component Library is selected.";
                return false;
            }

            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrWhiteSpace(assetPath))
            {
                library = null;
                message = "The active Custom UI Component Library could not be found. Select another library.";
                return false;
            }

            library = AssetDatabase.LoadAssetAtPath<CustomUIComponentLibrary>(assetPath);
            if (library == null)
            {
                message = "The active Custom UI Component Library could not be loaded. Select another library.";
                return false;
            }

            message = string.Empty;
            return true;
        }

        /// <summary>
        /// Selects the Component Library used by the fixed Custom UI creation
        /// menu. Passing null clears the current selection.
        /// </summary>
        public static void SetActiveComponentLibrary(CustomUIComponentLibrary library)
        {
            if (library == null)
            {
                EditorPrefs.DeleteKey(_activeLibraryEditorPrefsKey);
                return;
            }

            string assetPath = AssetDatabase.GetAssetPath(library);
            string guid = AssetDatabase.AssetPathToGUID(assetPath);
            if (string.IsNullOrWhiteSpace(guid))
            {
                Debug.LogWarning($"[{nameof(CustomUICreationMenu)}] '{library.name}' is not a persistent asset and cannot be selected as the active Component Library.", library);
                return;
            }

            EditorPrefs.SetString(_activeLibraryEditorPrefsKey, guid);
        }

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

        [MenuItem(_slotMenuPath, false, _menuPriority)]
        private static void CreateSlot(MenuCommand command)
        {
            CreateComponent(command, CustomUIComponentType.Slot);
        }

        [MenuItem(_slotMenuPath, true)]
        private static bool ValidateCreateSlot()
        {
            return CanCreate(CustomUIComponentType.Slot);
        }

        [MenuItem(_scrollMenuMenuPath, false, _menuPriority)]
        private static void CreateScrollMenu(MenuCommand command)
        {
            CreateComponent(command, CustomUIComponentType.ScrollMenu);
        }

        [MenuItem(_scrollMenuMenuPath, true)]
        private static bool ValidateCreateScrollMenu()
        {
            return CanCreate(CustomUIComponentType.ScrollMenu);
        }

        [MenuItem(_tabMenuPath, false, _menuPriority)]
        private static void CreateTab(MenuCommand command)
        {
            CreateComponent(command, CustomUIComponentType.Tab);
        }

        [MenuItem(_tabMenuPath, true)]
        private static bool ValidateCreateTab()
        {
            return CanCreate(CustomUIComponentType.Tab);
        }

        [MenuItem(_toggleMenuPath, false, _menuPriority)]
        private static void CreateToggle(MenuCommand command)
        {
            CreateComponent(command, CustomUIComponentType.Toggle);
        }

        [MenuItem(_toggleMenuPath, true)]
        private static bool ValidateCreateToggle()
        {
            return CanCreate(CustomUIComponentType.Toggle);
        }

        [MenuItem(_progressBarMenuPath, false, _menuPriority)]
        private static void CreateProgressBar(MenuCommand command)
        {
            CreateComponent(command, CustomUIComponentType.ProgressBar);
        }

        [MenuItem(_progressBarMenuPath, true)]
        private static bool ValidateCreateProgressBar()
        {
            return CanCreate(CustomUIComponentType.ProgressBar);
        }

        [MenuItem(_sliderMenuPath, false, _menuPriority)]
        private static void CreateSlider(MenuCommand command)
        {
            CreateComponent(command, CustomUIComponentType.Slider);
        }

        [MenuItem(_sliderMenuPath, true)]
        private static bool ValidateCreateSlider()
        {
            return CanCreate(CustomUIComponentType.Slider);
        }

        private static bool CanCreate(CustomUIComponentType type)
        {
            return TryResolveParent(null, out _)
                   && TryGetActiveComponentLibrary(out CustomUIComponentLibrary library, out _)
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

            if (!TryGetActiveComponentLibrary(out CustomUIComponentLibrary library, out string libraryMessage))
            {
                Debug.LogWarning($"[{nameof(CustomUICreationMenu)}] {libraryMessage} " +
                                 "Select one in AbyssTools/UIEssential/UI Track Manager.");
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

        private static bool IsValidPrefab(GameObject prefab)
        {
            return prefab != null
                   && PrefabUtility.IsPartOfPrefabAsset(prefab)
                   && prefab.GetComponent<RectTransform>() != null;
        }
    }
}
