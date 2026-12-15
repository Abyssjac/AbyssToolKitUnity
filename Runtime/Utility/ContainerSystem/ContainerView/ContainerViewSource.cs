using System;
using System.Collections.Generic;

/// <summary>
/// Wraps a legacy <see cref="Container{TKey}"/> as an observable container view source.
/// </summary>
public class ContainerViewSource<TKey> : IContainerEntrySource<TKey>
{
    private readonly Container<TKey> container;

    public event Action OnSourceChanged;

    public ContainerViewSource(Container<TKey> container)
    {
        this.container = container;
        this.container.OnContainerChanged += HandleContainerChanged;
    }

    public List<(TKey key, int count)> GetEntries()
    {
        var result = new List<(TKey key, int count)>();
        IReadOnlyList<ContainerSlot<TKey>> slots = container.Slots;

        for (int i = 0; i < slots.Count; i++)
        {
            ContainerSlot<TKey> slot = slots[i];
            if (!slot.IsEmpty)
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
