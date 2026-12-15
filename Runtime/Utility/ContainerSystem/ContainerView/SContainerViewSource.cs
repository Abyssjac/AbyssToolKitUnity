using System;
using System.Collections.Generic;

/// <summary>
/// Adapts an <see cref="SContainer{TSlot,TKey}"/> for container views.
/// </summary>
public class SContainerViewSource<TSlot, TKey> : IContainerEntrySource<TKey>
    where TSlot : Slot<TKey>, new()

{
    private readonly SContainer<TSlot, TKey> container;

    public event Action OnSourceChanged;

    public SContainerViewSource(SContainer<TSlot, TKey> container)
    {
        this.container = container;
        this.container.OnContainerChanged += HandleContainerChanged;
    }

    public List<(TKey key, int count)> GetEntries()
    {
        var result = new List<(TKey key, int count)>();
        IReadOnlyList<TSlot> slots = container.Slots;

        for (int i = 0; i < slots.Count; i++)
        {
            TSlot slot = slots[i];
            if (slot != null && !slot.IsEmpty)
                result.Add((slot.ItemId, slot.ItemCount));
        }

        return result;
    }

    public void Dispose()
    {
        container.OnContainerChanged -= HandleContainerChanged;
    }

    private void HandleContainerChanged()
    {
        OnSourceChanged?.Invoke();
    }
}
