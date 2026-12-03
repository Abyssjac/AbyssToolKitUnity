using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace JackyUtility.Editor.PropertyDatabaseOverview
{
    public interface IPropertyDatabaseOverviewResettableFilters
    {
        void ResetFilters();
    }

    /// <summary>Keep each external label and input together when rows wrap.</summary>
    public static class PropertyOverviewControls
    {
        public static VisualElement Row(string name)
        {
            var row = new VisualElement { name = name };
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 3;
            return row;
        }
        public static Label RowLabel(string text)
        {
            var label = new Label(text);
            label.style.width = 66;
            label.style.flexShrink = 0;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            return label;
        }
        public static VisualElement Field(string label, VisualElement input, float width)
        {
            var group = Row("field-" + label.ToLowerInvariant().Replace(' ', '-'));
            group.style.flexWrap = Wrap.NoWrap;
            group.style.flexShrink = 0;
            group.style.marginRight = 12;
            var caption = new Label(label);
            caption.style.flexShrink = 0;
            caption.style.marginRight = 6;
            group.Add(caption);
            input.style.width = width;
            input.style.minWidth = width;
            group.Add(input);
            return group;
        }
    }

    public static class PropertyOverviewIds
    {
        public const string NoGrouping = "none";
        public const string EntryOrderSort = "entry-order";
        public const string StringSort = "string-key";
        public const string FilenameSort = "asset-filename";
    }

    public interface IPropertyDatabaseOverviewProvider
    {
        bool CanHandle(ScriptableObject database);
        void PopulateEntryModel(PropertyEntryViewModel entry);
        IReadOnlyList<IPropertyGroupingStrategy> GetRootGroupingStrategies();
        IReadOnlyList<IPropertyGroupingStrategy> GetSecondaryGroupingStrategies();
        IReadOnlyList<IPropertySortingStrategy> GetSortingStrategies();
        string DefaultRootGroupingId { get; }
        string DefaultSecondaryGroupingId { get; }
        string DefaultSortingId { get; }
        void Validate(PropertyDatabaseViewModel model);
    }

    public interface IPropertyGroupingStrategy
    {
        string Id { get; }
        string DisplayName { get; }
        bool CanApply(PropertyGroupingContext context);
        PropertyGroupKey GetGroupKey(
            PropertyEntryViewModel entry,
            PropertyGroupingContext context);
    }

    /// <summary>
    /// Optional grouping extension for data such as tags, where one entry may
    /// legitimately belong to several groups at the same level.
    /// </summary>
    public interface IPropertyMultiGroupingStrategy
    {
        IReadOnlyList<PropertyGroupKey> GetGroupKeys(
            PropertyEntryViewModel entry,
            PropertyGroupingContext context);
    }

    public interface IPropertySortingStrategy
    {
        string Id { get; }
        string DisplayName { get; }
        int Compare(PropertyEntryViewModel left, PropertyEntryViewModel right);
    }

    public interface IPropertyCardContentProvider
    {
        IReadOnlyList<PropertyCardField> GetExtraCardFields(PropertyEntryViewModel entry);
    }

    /// <summary>
    /// Replaces the standard FixedId/StringKey/SO filename card fields for a
    /// specialized database while preserving the common validation and actions.
    /// </summary>
    public interface IPropertyCardLayoutProvider
    {
        IReadOnlyList<PropertyCardField> GetCardFields(PropertyEntryViewModel entry);
    }

    /// <summary>
    /// Optional provider-owned search and filter UI. The provider owns its
    /// filter state; the overview only asks whether each entry is visible.
    /// </summary>
    public interface IPropertyDatabaseOverviewFilterProvider
    {
        string SearchTooltip { get; }
        bool MatchesSearch(PropertyEntryViewModel entry, string searchText);
        bool MatchesActiveFilters(PropertyEntryViewModel entry);
        VisualElement CreateFilterControls(
            PropertyDatabaseViewModel model,
            string persistenceKey,
            Action onFilterChanged);
    }

    public sealed class NoGroupingStrategy : IPropertyGroupingStrategy
    {
        public string Id => PropertyOverviewIds.NoGrouping;
        public string DisplayName => "None";

        public bool CanApply(PropertyGroupingContext context) => true;

        public PropertyGroupKey GetGroupKey(
            PropertyEntryViewModel entry,
            PropertyGroupingContext context)
        {
            return new PropertyGroupKey
            {
                StableId = "all",
                DisplayName = "All Entries",
                RawValue = null,
                Order = 0,
            };
        }
    }

    public sealed class EntryOrderSortingStrategy : IPropertySortingStrategy
    {
        public string Id => PropertyOverviewIds.EntryOrderSort;
        public string DisplayName => "Authored Order";

        public int Compare(PropertyEntryViewModel left, PropertyEntryViewModel right)
        {
            int result = left.SourceOrder.CompareTo(right.SourceOrder);
            if (result != 0)
                return result;
            return string.CompareOrdinal(left.AssetFilename, right.AssetFilename);
        }
    }

    public sealed class StringKeySortingStrategy : IPropertySortingStrategy
    {
        public string Id => PropertyOverviewIds.StringSort;
        public string DisplayName => "String Key";

        public int Compare(PropertyEntryViewModel left, PropertyEntryViewModel right)
        {
            int result = string.CompareOrdinal(left.StringKey, right.StringKey);
            if (result != 0)
                return result;
            return left.SourceOrder.CompareTo(right.SourceOrder);
        }
    }

    public sealed class AssetFilenameSortingStrategy : IPropertySortingStrategy
    {
        public string Id => PropertyOverviewIds.FilenameSort;
        public string DisplayName => "SO Filename";

        public int Compare(PropertyEntryViewModel left, PropertyEntryViewModel right)
        {
            int result = string.CompareOrdinal(left.AssetFilename, right.AssetFilename);
            if (result != 0)
                return result;
            return left.SourceOrder.CompareTo(right.SourceOrder);
        }
    }

    internal sealed class DefaultPropertyDatabaseProvider
        : IPropertyDatabaseOverviewProvider
    {
        private static readonly IReadOnlyList<IPropertyGroupingStrategy> RootGroupings =
            new IPropertyGroupingStrategy[] { new NoGroupingStrategy() };
        private static readonly IReadOnlyList<IPropertyGroupingStrategy> SecondaryGroupings =
            Array.Empty<IPropertyGroupingStrategy>();
        private static readonly IReadOnlyList<IPropertySortingStrategy> Sortings =
            new IPropertySortingStrategy[]
            {
                new EntryOrderSortingStrategy(),
                new StringKeySortingStrategy(),
                new AssetFilenameSortingStrategy(),
            };

        public bool CanHandle(ScriptableObject database)
        {
            return database != null &&
                   PropertyDatabaseOverviewModelBuilder.TryResolveDatabaseTypes(
                       database.GetType(), out _);
        }

        public void PopulateEntryModel(PropertyEntryViewModel entry) { }
        public IReadOnlyList<IPropertyGroupingStrategy> GetRootGroupingStrategies() => RootGroupings;
        public IReadOnlyList<IPropertyGroupingStrategy> GetSecondaryGroupingStrategies() => SecondaryGroupings;
        public IReadOnlyList<IPropertySortingStrategy> GetSortingStrategies() => Sortings;
        public string DefaultRootGroupingId => PropertyOverviewIds.NoGrouping;
        public string DefaultSecondaryGroupingId => PropertyOverviewIds.NoGrouping;
        public string DefaultSortingId => PropertyOverviewIds.EntryOrderSort;
        public void Validate(PropertyDatabaseViewModel model) { }
    }

    internal static class PropertyDatabaseOverviewProviderRegistry
    {
        private static List<IPropertyDatabaseOverviewProvider> specializedProviders;
        private static readonly IPropertyDatabaseOverviewProvider DefaultProvider =
            new DefaultPropertyDatabaseProvider();

        public static IPropertyDatabaseOverviewProvider Resolve(ScriptableObject database)
        {
            if (database == null)
                return null;

            EnsureProviders();
            for (int i = 0; i < specializedProviders.Count; i++)
            {
                IPropertyDatabaseOverviewProvider provider = specializedProviders[i];
                try
                {
                    if (provider.CanHandle(database))
                        return provider;
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }

            return DefaultProvider.CanHandle(database) ? DefaultProvider : null;
        }

        private static void EnsureProviders()
        {
            if (specializedProviders != null)
                return;

            specializedProviders = new List<IPropertyDatabaseOverviewProvider>();
            TypeCache.TypeCollection types =
                TypeCache.GetTypesDerivedFrom<IPropertyDatabaseOverviewProvider>();

            foreach (Type type in types)
            {
                if (type == null || type.IsAbstract || type.IsInterface ||
                    type == typeof(DefaultPropertyDatabaseProvider))
                    continue;

                ConstructorInfo constructor = type.GetConstructor(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    Type.EmptyTypes,
                    null);
                if (constructor == null)
                    continue;

                try
                {
                    specializedProviders.Add(
                        (IPropertyDatabaseOverviewProvider)constructor.Invoke(null));
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }

            specializedProviders.Sort((left, right) => string.CompareOrdinal(
                left.GetType().FullName,
                right.GetType().FullName));
        }
    }
}
