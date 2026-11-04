using System;
using System.Collections.Generic;
using UnityEngine;

namespace JackyUtility.Editor.PropertyDatabaseOverview
{
    [Flags]
    public enum PropertyEntryState
    {
        Normal = 0,
        MissingAsset = 1 << 0,
        NotRegistered = 1 << 1,
        DuplicateEnumKey = 1 << 2,
        DuplicateStringKey = 1 << 3,
        UndefinedEnumValue = 1 << 4,
    }

    internal enum PropertyDatabaseEntryAction
    {
        Add,
        Remove,
    }

    public enum PropertyIssueSeverity
    {
        Info,
        Warning,
        Error,
    }

    public sealed class PropertyValidationIssue
    {
        public PropertyValidationIssue(string code, string message, PropertyIssueSeverity severity)
        {
            Code = code ?? string.Empty;
            Message = message ?? string.Empty;
            Severity = severity;
        }

        public string Code { get; }
        public string Message { get; }
        public PropertyIssueSeverity Severity { get; }
    }

    public sealed class PropertyEntryViewModel
    {
        private readonly Dictionary<string, object> metadata =
            new Dictionary<string, object>(StringComparer.Ordinal);
        private readonly List<PropertyValidationIssue> issues =
            new List<PropertyValidationIssue>();

        public int EnumValue { get; set; }
        public string EnumKey { get; set; } = string.Empty;
        public string StringKey { get; set; } = string.Empty;
        public string AssetFilename { get; set; } = string.Empty;
        public ScriptableObject Asset { get; set; }
        public PropertyEntryState State { get; set; }

        public IReadOnlyDictionary<string, object> Metadata => metadata;
        public IReadOnlyList<PropertyValidationIssue> Issues => issues;
        public bool IsMissing => (State & PropertyEntryState.MissingAsset) != 0;
        public bool IsNotRegistered => (State & PropertyEntryState.NotRegistered) != 0;

        public void SetMetadata<T>(string key, T value)
        {
            if (string.IsNullOrEmpty(key))
                return;
            metadata[key] = value;
        }

        public bool TryGetMetadata<T>(string key, out T value)
        {
            if (metadata.TryGetValue(key, out object raw) && raw is T typed)
            {
                value = typed;
                return true;
            }

            value = default;
            return false;
        }

        public T GetMetadataOrDefault<T>(string key, T fallback = default)
        {
            return TryGetMetadata(key, out T value) ? value : fallback;
        }

        public void AddIssue(string code, string message, PropertyIssueSeverity severity)
        {
            for (int i = 0; i < issues.Count; i++)
            {
                if (string.Equals(issues[i].Code, code, StringComparison.Ordinal))
                    return;
            }

            issues.Add(new PropertyValidationIssue(code, message, severity));
        }
    }

    public sealed class PropertyDatabaseViewModel
    {
        private readonly List<PropertyEntryViewModel> entries =
            new List<PropertyEntryViewModel>();
        private readonly List<PropertyValidationIssue> issues =
            new List<PropertyValidationIssue>();

        public ScriptableObject Database { get; set; }
        public Type EntryType { get; set; }
        public Type EnumType { get; set; }
        public IReadOnlyList<PropertyEntryViewModel> Entries => entries;
        public IReadOnlyList<PropertyValidationIssue> Issues => issues;

        public void AddEntry(PropertyEntryViewModel entry)
        {
            if (entry != null)
                entries.Add(entry);
        }

        public void AddIssue(string code, string message, PropertyIssueSeverity severity)
        {
            issues.Add(new PropertyValidationIssue(code, message, severity));
        }
    }

    public sealed class PropertyGroupKey
    {
        public string StableId { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public object RawValue { get; set; }
        public int Order { get; set; }
    }

    public sealed class PropertyGroupingContext
    {
        public int Depth { get; set; }
        public IPropertyGroupingStrategy ParentStrategy { get; set; }
        public PropertyGroupKey ParentGroup { get; set; }
    }

    internal sealed class PropertyGroupNode
    {
        public PropertyGroupKey Key { get; set; }
        public string PathId { get; set; } = string.Empty;
        public List<PropertyGroupNode> Children { get; } = new List<PropertyGroupNode>();
        public List<PropertyEntryViewModel> Entries { get; } = new List<PropertyEntryViewModel>();

        public int TotalEntryCount
        {
            get
            {
                int count = Entries.Count;
                for (int i = 0; i < Children.Count; i++)
                    count += Children[i].TotalEntryCount;
                return count;
            }
        }
    }

    internal sealed class PropertyGroupTree
    {
        public List<PropertyGroupNode> Groups { get; } = new List<PropertyGroupNode>();
        public List<PropertyEntryViewModel> MissingEntries { get; } =
            new List<PropertyEntryViewModel>();
    }

    public readonly struct PropertyCardField
    {
        public PropertyCardField(
            string label,
            string value,
            string tooltip = null,
            bool truncate = false)
        {
            Label = label ?? string.Empty;
            Value = value ?? string.Empty;
            Tooltip = tooltip ?? string.Empty;
            Truncate = truncate;
        }

        public string Label { get; }
        public string Value { get; }
        public string Tooltip { get; }
        public bool Truncate { get; }
    }

    internal sealed class PropertyOverviewSelection
    {
        public string RootGroupingId { get; set; } = PropertyOverviewIds.NoGrouping;
        public string SecondaryGroupingId { get; set; } = PropertyOverviewIds.NoGrouping;
        public string SortingId { get; set; } = PropertyOverviewIds.EnumSort;
        public bool ShowMissing { get; set; } = true;
        public string SearchText { get; set; } = string.Empty;
    }
}
