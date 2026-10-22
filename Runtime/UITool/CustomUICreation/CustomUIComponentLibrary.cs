using System;
using System.Collections.Generic;
using UnityEngine;

namespace AbyssToolKitUnity.Utility
{
    /// <summary>
    /// The fixed UI component kinds exposed by the Custom UI Hierarchy menu.
    /// </summary>
    public enum CustomUIComponentType
    {
        None = 0,
        Panel = 1,
        Button = 2,
        ScrollMenu = 3,
        Slot = 4,
        Tab = 5,
        Toggle = 6,
        ProgressBar = 7,
        Slider = 8,
    }

    /// <summary>
    /// One project-specific Prefab assignment for a fixed Custom UI menu item.
    /// The display name is informational only; created instances keep the
    /// assigned Prefab's name.
    /// </summary>
    [Serializable]
    public class CustomUIComponent
    {
        [SerializeField] private CustomUIComponentType _type = CustomUIComponentType.Panel;
        [SerializeField] private GameObject _prefab;
        [SerializeField] private string _name = "";

        public CustomUIComponentType Type => _type;
        public GameObject Prefab => _prefab;
        public string Name => string.IsNullOrWhiteSpace(_name)
            ? _prefab != null ? _prefab.name : _type.ToString()
            : _name;
    }

    /// <summary>
    /// Per-project configuration for the fixed Custom UI Hierarchy creation
    /// menu. Projects may create multiple libraries and choose the active one
    /// in the Custom UI editor tools.
    /// </summary>
    [CreateAssetMenu(
        fileName = "CustomUIComponentLibrary",
        menuName = "Abyss Tool Kit/Custom UI Component Library")]
    public class CustomUIComponentLibrary : ScriptableObject
    {
        [SerializeField] private List<CustomUIComponent> _components = new List<CustomUIComponent>();

        public IReadOnlyList<CustomUIComponent> Components => _components;

        /// <summary>
        /// Finds one and only one assignment for the requested fixed menu type.
        /// Duplicate entries are treated as invalid configuration.
        /// </summary>
        public bool TryGetComponent(CustomUIComponentType type, out CustomUIComponent component)
        {
            component = null;
            if (_components == null)
                return false;

            for (int i = 0; i < _components.Count; i++)
            {
                CustomUIComponent candidate = _components[i];
                if (candidate == null || candidate.Type != type)
                    continue;

                if (component != null)
                {
                    component = null;
                    return false;
                }

                component = candidate;
            }

            return component != null;
        }

        private void OnValidate()
        {
            if (_components == null)
                _components = new List<CustomUIComponent>();

            var seenTypes = new HashSet<CustomUIComponentType>();
            for (int i = 0; i < _components.Count; i++)
            {
                CustomUIComponent component = _components[i];
                if (component == null)
                    continue;

                if (!seenTypes.Add(component.Type))
                {
                    Debug.LogError(
                        $"[{nameof(CustomUIComponentLibrary)}] '{name}' contains more than one '{component.Type}' entry. " +
                        "Each fixed Custom UI menu type must have exactly one entry.",
                        this);
                }
            }
        }
    }
}
