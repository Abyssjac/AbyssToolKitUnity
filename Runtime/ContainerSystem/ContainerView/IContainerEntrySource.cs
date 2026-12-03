using System;
using System.Collections.Generic;

public interface IContainerEntrySource<TKey>
{
    event Action OnSourceChanged;

    List<(TKey key, int count)> GetEntries();
}
