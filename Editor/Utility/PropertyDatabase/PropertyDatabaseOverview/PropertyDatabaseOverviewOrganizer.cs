using System;
using System.Collections.Generic;

namespace JackyUtility.Editor.PropertyDatabaseOverview
{
    internal static class PropertyDatabaseOverviewOrganizer
    {
        public static PropertyGroupTree Build(
            PropertyDatabaseViewModel model,
            IPropertyDatabaseOverviewProvider provider,
            PropertyOverviewSelection selection)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));
            if (provider == null)
                throw new ArgumentNullException(nameof(provider));
            if (selection == null)
                throw new ArgumentNullException(nameof(selection));

            var tree = new PropertyGroupTree();
            var visibleEntries = new List<PropertyEntryViewModel>();
            for (int i = 0; i < model.Entries.Count; i++)
            {
                PropertyEntryViewModel entry = model.Entries[i];
                if (!MatchesSearch(entry, selection.SearchText, provider))
                    continue;

                if (provider is IPropertyDatabaseOverviewFilterProvider filterProvider &&
                    !filterProvider.MatchesActiveFilters(entry))
                    continue;

                if (entry.IsMissing)
                {
                    if (selection.ShowMissing)
                        tree.MissingEntries.Add(entry);
                }
                else
                {
                    visibleEntries.Add(entry);
                }
            }

            IPropertyGroupingStrategy rootStrategy = FindGrouping(
                provider.GetRootGroupingStrategies(),
                selection.RootGroupingId,
                provider.DefaultRootGroupingId);
            IPropertyGroupingStrategy secondaryStrategy = FindGrouping(
                provider.GetSecondaryGroupingStrategies(),
                selection.SecondaryGroupingId,
                provider.DefaultSecondaryGroupingId);
            IPropertySortingStrategy sorting = FindSorting(
                provider.GetSortingStrategies(),
                selection.SortingId,
                provider.DefaultSortingId);

            var rootContext = new PropertyGroupingContext { Depth = 0 };
            List<PropertyGroupNode> roots = BuildGroups(
                visibleEntries,
                rootStrategy,
                rootContext,
                string.Empty);

            for (int i = 0; i < roots.Count; i++)
            {
                PropertyGroupNode root = roots[i];
                var secondaryContext = new PropertyGroupingContext
                {
                    Depth = 1,
                    ParentStrategy = rootStrategy,
                    ParentGroup = root.Key,
                };

                if (secondaryStrategy != null &&
                    secondaryStrategy.Id != PropertyOverviewIds.NoGrouping &&
                    secondaryStrategy.CanApply(secondaryContext))
                {
                    List<PropertyGroupNode> children = BuildGroups(
                        root.Entries,
                        secondaryStrategy,
                        secondaryContext,
                        root.PathId);
                    root.Entries.Clear();
                    root.Children.AddRange(children);
                }

                SortLeafEntries(root, sorting);
            }

            tree.Groups.AddRange(roots);
            tree.MissingEntries.Sort(new EntryComparer(new EntryOrderSortingStrategy()));
            return tree;
        }

        private static bool MatchesSearch(
            PropertyEntryViewModel entry,
            string searchText,
            IPropertyDatabaseOverviewProvider provider)
        {
            if (string.IsNullOrWhiteSpace(searchText))
                return true;

            if (provider is IPropertyDatabaseOverviewFilterProvider filterProvider)
                return filterProvider.MatchesSearch(entry, searchText);

            if (entry == null || string.IsNullOrEmpty(entry.StringKey))
                return false;

            return entry.StringKey.IndexOf(
                searchText.Trim(),
                StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static List<PropertyGroupNode> BuildGroups(
            IReadOnlyList<PropertyEntryViewModel> entries,
            IPropertyGroupingStrategy strategy,
            PropertyGroupingContext context,
            string parentPath)
        {
            var nodesById = new Dictionary<string, PropertyGroupNode>(StringComparer.Ordinal);
            var result = new List<PropertyGroupNode>();

            for (int i = 0; i < entries.Count; i++)
            {
                PropertyEntryViewModel entry = entries[i];
                IReadOnlyList<PropertyGroupKey> keys =
                    strategy is IPropertyMultiGroupingStrategy multiGrouping
                        ? multiGrouping.GetGroupKeys(entry, context)
                        : null;

                if (keys == null || keys.Count == 0)
                    keys = new[] { strategy.GetGroupKey(entry, context) };

                var entryGroupIds = new HashSet<string>(StringComparer.Ordinal);
                for (int keyIndex = 0; keyIndex < keys.Count; keyIndex++)
                {
                    PropertyGroupKey key = keys[keyIndex] ?? CreateUnassignedGroup();
                    string stableId = string.IsNullOrWhiteSpace(key.StableId)
                        ? "unassigned"
                        : key.StableId;
                    if (!entryGroupIds.Add(stableId))
                        continue;

                    if (!nodesById.TryGetValue(stableId, out PropertyGroupNode node))
                    {
                        node = new PropertyGroupNode
                        {
                            Key = key,
                            PathId = string.IsNullOrEmpty(parentPath)
                                ? stableId
                                : parentPath + "/" + stableId,
                        };
                        nodesById.Add(stableId, node);
                        result.Add(node);
                    }

                    node.Entries.Add(entry);
                }
            }

            result.Sort(CompareGroups);
            return result;
        }

        private static PropertyGroupKey CreateUnassignedGroup()
        {
            return new PropertyGroupKey
            {
                StableId = "unassigned",
                DisplayName = "Unassigned",
                Order = int.MaxValue,
            };
        }

        private static int CompareGroups(PropertyGroupNode left, PropertyGroupNode right)
        {
            int result = left.Key.Order.CompareTo(right.Key.Order);
            if (result != 0)
                return result;
            return string.CompareOrdinal(left.Key.DisplayName, right.Key.DisplayName);
        }

        private static void SortLeafEntries(
            PropertyGroupNode node,
            IPropertySortingStrategy sorting)
        {
            if (node.Children.Count == 0)
            {
                node.Entries.Sort(new EntryComparer(sorting));
                return;
            }

            for (int i = 0; i < node.Children.Count; i++)
                SortLeafEntries(node.Children[i], sorting);
        }

        private static IPropertyGroupingStrategy FindGrouping(
            IReadOnlyList<IPropertyGroupingStrategy> strategies,
            string requestedId,
            string fallbackId)
        {
            if (strategies == null || strategies.Count == 0)
                return new NoGroupingStrategy();

            for (int i = 0; i < strategies.Count; i++)
                if (strategies[i].Id == requestedId) return strategies[i];
            for (int i = 0; i < strategies.Count; i++)
                if (strategies[i].Id == fallbackId) return strategies[i];
            return strategies[0];
        }

        private static IPropertySortingStrategy FindSorting(
            IReadOnlyList<IPropertySortingStrategy> strategies,
            string requestedId,
            string fallbackId)
        {
            if (strategies == null || strategies.Count == 0)
                return new EntryOrderSortingStrategy();

            for (int i = 0; i < strategies.Count; i++)
                if (strategies[i].Id == requestedId) return strategies[i];
            for (int i = 0; i < strategies.Count; i++)
                if (strategies[i].Id == fallbackId) return strategies[i];
            return strategies[0];
        }

        private sealed class EntryComparer : IComparer<PropertyEntryViewModel>
        {
            private readonly IPropertySortingStrategy sorting;

            public EntryComparer(IPropertySortingStrategy sortingStrategy)
            {
                sorting = sortingStrategy ?? new EntryOrderSortingStrategy();
            }

            public int Compare(PropertyEntryViewModel x, PropertyEntryViewModel y)
            {
                if (ReferenceEquals(x, y)) return 0;
                if (x == null) return 1;
                if (y == null) return -1;
                return sorting.Compare(x, y);
            }
        }
    }
}
