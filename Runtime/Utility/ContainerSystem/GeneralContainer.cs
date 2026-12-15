using UnityEngine;
using System;
using System.Collections.Generic;
using JackyUtility;

[Serializable]
public struct ContainerSlot<TKey>
{
    [SerializeField] private TKey itemId;
    [SerializeField] private int itemCount;

    public TKey ItemId => itemId;
    public int ItemCount => itemCount;
    public bool IsEmpty => itemCount <= 0;

    public ContainerSlot(TKey itemId, int itemCount)
    {
        this.itemId = itemId;
        this.itemCount = itemCount;
    }

    public ContainerSlot<TKey> WithCount(int newCount)
    {
        return new ContainerSlot<TKey>(itemId, newCount);
    }

    public static ContainerSlot<TKey> Empty => new ContainerSlot<TKey>(default, 0);
}

[Serializable]
public class Container<TKey>
{
    [SerializeField] private int maxSlots;
    [SerializeField] private List<ContainerSlot<TKey>> slots = new List<ContainerSlot<TKey>>();

    private Dictionary<TKey, int> idCountMap;

    /// <summary>
    /// Optional callback that returns the max stack size for a given item enum.
    /// If null, stacking is unlimited (all items pile into one slot).
    /// </summary>
    private Func<TKey, int> getMaxStack;

    public event Action OnContainerChanged;

    public int MaxSlots => maxSlots;
    public int UsedSlots
    {
        get
        {
            int count = 0;
            for (int i = 0; i < slots.Count; i++)
            {
                if (!slots[i].IsEmpty) count++;
            }
            return count;
        }
    }
    public int FreeSlots => maxSlots - UsedSlots;
    public IReadOnlyList<ContainerSlot<TKey>> Slots => slots;

    // ─── Construction ────────────────────────────────────────────

    public Container(int maxSlots, Func<TKey, int> getMaxStack = null)
    {
        this.maxSlots = maxSlots;
        this.getMaxStack = getMaxStack;
        slots = new List<ContainerSlot<TKey>>(maxSlots);
        for (int i = 0; i < maxSlots; i++)
            slots.Add(ContainerSlot<TKey>.Empty);
        RebuildIdCountMap();
    }

    /// <summary>
    /// Set or replace the max-stack callback at runtime.
    /// </summary>
    public void SetMaxStackProvider(Func<TKey, int> provider)
    {
        getMaxStack = provider;
    }

    private int GetMaxStackFor(TKey itemId)
    {
        if (getMaxStack != null) return getMaxStack(itemId);
        return int.MaxValue;
    }

    // ─── Dictionary Tracking ─────────────────────────────────────

    private void EnsureMapInitialized()
    {
        if (idCountMap == null)
            RebuildIdCountMap();
    }

    private void RebuildIdCountMap()
    {
        idCountMap = new Dictionary<TKey, int>();
        for (int i = 0; i < slots.Count; i++)
        {
            var slot = slots[i];
            if (slot.IsEmpty) continue;

            if (idCountMap.ContainsKey(slot.ItemId))
                idCountMap[slot.ItemId] += slot.ItemCount;
            else
                idCountMap[slot.ItemId] = slot.ItemCount;
        }
    }

    // ─── Basic Add / Remove (All-or-Nothing) ─────────────────────

    /// <summary>
    /// Try to add <paramref name="count"/> items of <paramref name="itemId"/>.
    /// Respects per-item max stack size. May spread across multiple slots.
    /// Succeeds only if ALL items can be placed; otherwise nothing is changed.
    /// Returns false with a reason string when it cannot be done.
    /// </summary>
    public bool TryAddItem(TKey itemId, int count, out string failReason)
    {
        if (itemId is null || (itemId is string text && string.IsNullOrWhiteSpace(text))) { failReason = "Item ID is required."; return false; }
        failReason = null;
        EnsureMapInitialized();

        if (count <= 0)
        {
            failReason = "Add count must be greater than zero.";
            return false;
        }

        int maxStack = GetMaxStackFor(itemId);
        int remaining = count;

        // Phase 1 — dry run: check if there is enough total capacity
        int capacity = 0;
        for (int i = 0; i < slots.Count && capacity < count; i++)
        {
            if (!slots[i].IsEmpty && EqualityComparer<TKey>.Default.Equals(slots[i].ItemId, itemId))
                capacity += maxStack - slots[i].ItemCount;
            else if (slots[i].IsEmpty)
                capacity += maxStack;
        }

        if (capacity < count)
        {
            failReason = $"Not enough space for {count}× {itemId} (capacity for {capacity} more).";
            return false;
        }

        // Phase 2 — commit: fill existing slots of the same ID first
        for (int i = 0; i < slots.Count && remaining > 0; i++)
        {
            if (slots[i].IsEmpty) continue;
            if (!EqualityComparer<TKey>.Default.Equals(slots[i].ItemId, itemId)) continue;

            int space = maxStack - slots[i].ItemCount;
            if (space <= 0) continue;

            int toAdd = Mathf.Min(remaining, space);
            slots[i] = slots[i].WithCount(slots[i].ItemCount + toAdd);
            remaining -= toAdd;
        }

        // Phase 3 — commit: spill into empty slots
        for (int i = 0; i < slots.Count && remaining > 0; i++)
        {
            if (!slots[i].IsEmpty) continue;

            int toAdd = Mathf.Min(remaining, maxStack);
            slots[i] = new ContainerSlot<TKey>(itemId, toAdd);
            remaining -= toAdd;
        }

        RebuildIdCountMap();
        OnContainerChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Try to remove <paramref name="count"/> items of <paramref name="itemId"/>.
    /// Succeeds only if the container holds at least that many across all slots.
    /// Returns false with a reason string when it cannot be done.
    /// </summary>
    public bool TryRemoveItem(TKey itemId, int count, out string failReason)
    {
        if (itemId is null || (itemId is string text && string.IsNullOrWhiteSpace(text))) { failReason = "Item ID is required."; return false; }
        failReason = null;
        EnsureMapInitialized();

        if (count <= 0)
        {
            failReason = "Remove count must be greater than zero.";
            return false;
        }

        // Dry run — count total available
        int totalAvailable = GetItemCountById(itemId);
        if (totalAvailable <= 0)
        {
            failReason = $"Item {itemId} not found in container.";
            return false;
        }
        if (totalAvailable < count)
        {
            failReason = $"Not enough {itemId}: need {count}, have {totalAvailable}.";
            return false;
        }

        // Commit — remove across slots
        int remaining = count;
        for (int i = 0; i < slots.Count && remaining > 0; i++)
        {
            if (slots[i].IsEmpty) continue;
            if (!EqualityComparer<TKey>.Default.Equals(slots[i].ItemId, itemId)) continue;

            int current = slots[i].ItemCount;
            int toRemove = Mathf.Min(current, remaining);
            int left = current - toRemove;
            remaining -= toRemove;

            if (left > 0)
                slots[i] = slots[i].WithCount(left);
            else
                slots[i] = ContainerSlot<TKey>.Empty;
        }

        RebuildIdCountMap();
        OnContainerChanged?.Invoke();
        return true;
    }

    // ─── Partial Add / Remove ────────────────────────────────────

    /// <summary>
    /// Adds as many items as possible, respecting max stack size.
    /// Returns true if any were added.
    /// <paramref name="excess"/> is the quantity that could NOT be added (0 if all fit).
    /// </summary>
    public bool AddItemReturnExcess(TKey itemId, int count, out int excess)
    {
        if (itemId is null || (itemId is string text && string.IsNullOrWhiteSpace(text))) { excess = count; return false; }
        EnsureMapInitialized();
        excess = 0;

        if (count <= 0)
        {
            excess = 0;
            return false;
        }

        int maxStack = GetMaxStackFor(itemId);
        int remaining = count;

        // Fill existing slots of the same ID first
        for (int i = 0; i < slots.Count && remaining > 0; i++)
        {
            if (slots[i].IsEmpty) continue;
            if (!EqualityComparer<TKey>.Default.Equals(slots[i].ItemId, itemId)) continue;

            int space = maxStack - slots[i].ItemCount;
            if (space <= 0) continue;

            int toAdd = Mathf.Min(remaining, space);
            slots[i] = slots[i].WithCount(slots[i].ItemCount + toAdd);
            remaining -= toAdd;
        }

        // Spill into empty slots
        for (int i = 0; i < slots.Count && remaining > 0; i++)
        {
            if (!slots[i].IsEmpty) continue;

            int toAdd = Mathf.Min(remaining, maxStack);
            slots[i] = new ContainerSlot<TKey>(itemId, toAdd);
            remaining -= toAdd;
        }

        excess = remaining;
        bool anyAdded = remaining < count;
        if (anyAdded) {
            RebuildIdCountMap();
            OnContainerChanged?.Invoke();
        }

        return anyAdded;
    }

    /// <summary>
    /// Removes as many items as possible across all matching slots.
    /// Returns true if any were removed.
    /// <paramref name="lack"/> is the quantity that could NOT be removed (0 if all were present).
    /// </summary>
    public bool RemoveItemReturnLack(TKey itemId, int count, out int lack)
    {
        EnsureMapInitialized();
        lack = 0;

        if (count <= 0)
        {
            lack = 0;
            return false;
        }

        int remaining = count;
        for (int i = 0; i < slots.Count && remaining > 0; i++)
        {
            if (slots[i].IsEmpty) continue;
            if (!EqualityComparer<TKey>.Default.Equals(slots[i].ItemId, itemId)) continue;

            int current = slots[i].ItemCount;
            int toRemove = Mathf.Min(current, remaining);
            int left = current - toRemove;
            remaining -= toRemove;

            if (left > 0)
                slots[i] = slots[i].WithCount(left);
            else
                slots[i] = ContainerSlot<TKey>.Empty;
        }

        lack = remaining;
        bool anyRemoved = remaining < count;
        if (anyRemoved) {
            RebuildIdCountMap();
            OnContainerChanged?.Invoke();
        }
        return anyRemoved;
    }

    // ─── Query ───────────────────────────────────────────────────

    /// <summary>
    /// True when every slot in the container is empty.
    /// </summary>
    public bool IsEmpty
    {
        get
        {
            for (int i = 0; i < slots.Count; i++)
            {
                if (!slots[i].IsEmpty) return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Returns whether the slot at <paramref name="index"/> is empty.
    /// Out-of-range indices return true (treated as empty).
    /// </summary>
    public bool IsSlotEmptyAtIndex(int index)
    {
        if (index < 0 || index >= slots.Count) return true;
        return slots[index].IsEmpty;
    }

    /// <summary>
    /// Returns the total count of items with the given ID across all slots.
    /// </summary>
    public int GetItemCountById(TKey itemId)
    {
        EnsureMapInitialized();
        int total = 0;
        for (int i = 0; i < slots.Count; i++)
        {
            if (!slots[i].IsEmpty && EqualityComparer<TKey>.Default.Equals(slots[i].ItemId, itemId))
                total += slots[i].ItemCount;
        }
        return total;
    }

    /// <summary>
    /// Returns the slot info at the given index. Returns an empty slot if index is out of range.
    /// </summary>
    public ContainerSlot<TKey> GetItemInfoByIndex(int index)
    {
        if (index < 0 || index >= slots.Count)
            return ContainerSlot<TKey>.Empty;
        return slots[index];
    }

    // ─── Clear / Empty ───────────────────────────────────────────

    /// <summary>
    /// Clears the slot at the given index, making it empty.
    /// </summary>
    public bool EmptySlotAtIndex(int index)
    {
        EnsureMapInitialized();

        if (index < 0 || index >= slots.Count)
            return false;

        var slot = slots[index];
        if (slot.IsEmpty)
            return false;

        TKey itemId = slot.ItemId;
        slots[index] = ContainerSlot<TKey>.Empty;

        // Update map: subtract this slot's count, remove key if zero
        if (idCountMap.ContainsKey(itemId))
        {
            idCountMap[itemId] -= slot.ItemCount;
            if (idCountMap[itemId] <= 0)
                idCountMap.Remove(itemId);
        }

        OnContainerChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Removes ALL items matching <paramref name="itemId"/> from every slot.
    /// </summary>
    public bool EmptyItemById(TKey itemId)
    {
        EnsureMapInitialized();

        bool removed = false;
        for (int i = 0; i < slots.Count; i++)
        {
            if (!slots[i].IsEmpty && EqualityComparer<TKey>.Default.Equals(slots[i].ItemId, itemId))
            {
                slots[i] = ContainerSlot<TKey>.Empty;
                removed = true;
            }
        }
        if (removed) {
            idCountMap.Remove(itemId);
            OnContainerChanged?.Invoke();
        }
        return removed;
    }

    // ─── Internal Helpers ────────────────────────────────────────

    private int FindSlotIndexById(TKey itemId)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (!slots[i].IsEmpty && EqualityComparer<TKey>.Default.Equals(slots[i].ItemId, itemId))
                return i;
        }
        return -1;
    }

    private int FindFirstEmptySlotIndex()
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].IsEmpty)
                return i;
        }
        return -1;
    }
}

/// <summary>
/// Bridges a <see cref="Container{TKey}"/> with an
/// <see cref="PropertyDatabase{TEntry}"/> so that every slot
/// can resolve its ID to the full property ScriptableObject.
/// <para>
/// Container stays pure serializable data; this class is the runtime query layer.
/// </para>
/// </summary>
public class ContainerPropertyLookup<TEntry>
    where TEntry : ScriptableObject, IPropertyEntry
{
    private readonly Container<string> container;
    private readonly PropertyDatabase<TEntry> database;
    private UI_Container boundUIContainer;
    public Container<string> Container => container;
    public PropertyDatabase<TEntry> Database => database;
    public ContainerPropertyLookup(Container<string> container, PropertyDatabase<TEntry> database)
    { this.container = container; this.database = database; }
    public TEntry GetPropertyById(string id) => database.GetById(id);
    public bool TryGetPropertyById(string id, out TEntry entry) => database.TryGetById(id,out entry);
    public TEntry GetPropertyByIndex(int index)
    { var slot=container.GetItemInfoByIndex(index);return slot.IsEmpty?null:database.GetById(slot.ItemId); }
    public List<(ContainerSlot<string> slot,TEntry property)> GetAllSlotProperties()
    {
        var result=new List<(ContainerSlot<string>,TEntry)>();
        foreach(var slot in container.Slots)if(!slot.IsEmpty)result.Add((slot,database.GetById(slot.ItemId)));
        return result;
    }
    public void BindUIContainer(UI_Container uiContainer)
    { UnBindUIContainer();boundUIContainer=uiContainer;boundUIContainer.InitSlots(container.MaxSlots);container.OnContainerChanged+=RefreshUIContainer; }
    public void UnBindUIContainer()
    { if(boundUIContainer!=null)container.OnContainerChanged-=RefreshUIContainer;boundUIContainer=null; }
    public void RefreshUIContainer()
    { var data=BuildDisplayData();if(data!=null&&boundUIContainer!=null)boundUIContainer.Refresh(data); }
    public SlotDisplayData[] BuildDisplayData()
    {
        if(!typeof(ISlotDisplayableProperty).IsAssignableFrom(typeof(TEntry)))return null;
        var result=new SlotDisplayData[container.Slots.Count];
        for(int i=0;i<result.Length;i++)
        {
            var slot=container.Slots[i];
            result[i]=!slot.IsEmpty&&database.TryGetById(slot.ItemId,out var entry)&&entry is ISlotDisplayableProperty display
                ?display.ToSlotDisplayData(slot.ItemCount):SlotDisplayData.Empty;
        }
        return result;
    }
}

public enum E_ContainerType
{
    None = 0,
    Backpack = 1,
}
