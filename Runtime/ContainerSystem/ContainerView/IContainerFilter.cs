/// <summary>
/// Predicate that decides whether an item key should be included in a
/// <see cref="FilteredContainerView{TKey}"/>.
/// Implement this for every filtering scenario (e.g. tag-based, category-based).
/// </summary>
public interface IContainerFilter<TKey>
{
    bool Matches(TKey key);
}

/// <summary>
/// A no-op filter that always returns true.
/// Use this to show all items with no filtering applied.
/// </summary>
public class PassthroughFilter<TKey> : IContainerFilter<TKey>
{
    public bool Matches(TKey key) => true;
}
