using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Shared presentation and stacking data for an item definition.
/// Project-specific item identities and gameplay links belong on a concrete
/// project-side subclass.
/// </summary>
public abstract class ItemDefinitionSOBase : ScriptableObject, ISlotDisplayableProperty
{
    [FormerlySerializedAs("maxStackCount")]
    [Min(1)]
    [SerializeField] private int stackCount = 99;

    [Header("Display")]
    [SerializeField] private string displayName;
    [SerializeField] private Sprite icon;

    public int StackCount => Mathf.Max(1, stackCount);
    public string DisplayName => displayName ?? string.Empty;
    public Sprite Icon => icon;

    public SlotDisplayData ToSlotDisplayData(int itemCount)
    {
        return new SlotDisplayData(icon, Color.white, itemCount, DisplayName);
    }
}
