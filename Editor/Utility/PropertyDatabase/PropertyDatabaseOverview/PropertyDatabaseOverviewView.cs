using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace JackyUtility.Editor.PropertyDatabaseOverview
{
    internal sealed class PropertyDatabaseOverviewView : VisualElement
    {
        private readonly ScrollView scrollView;
        private readonly List<PropertyEntryCard> cards = new List<PropertyEntryCard>();

        public PropertyDatabaseOverviewView()
        {
            style.flexGrow = 1f;
            style.minWidth = 280f;

            scrollView = new ScrollView(ScrollViewMode.Vertical);
            scrollView.style.flexGrow = 1f;
            Add(scrollView);
        }

        public event Action<PropertyEntryViewModel> EntrySelected;
        public event Action<PropertyEntryViewModel, PropertyDatabaseEntryAction>
            DatabaseActionRequested;
        public event Action<int, bool> DeveloperSelectionChanged;
        public event Action<int> DeveloperPurgeRequested;

        public void ClearContent()
        {
            scrollView.Clear();
            cards.Clear();
        }

        public void Render(
            PropertyDatabaseViewModel model,
            PropertyGroupTree tree,
            IPropertyDatabaseOverviewProvider provider,
            string viewKeyPrefix,
            bool developerMode,
            ISet<int> developerSelection)
        {
            ClearContent();

            DrawDatabaseIssues(model);

            for (int i = 0; i < tree.Groups.Count; i++)
                DrawGroup(
                    tree.Groups[i],
                    scrollView,
                    provider,
                    viewKeyPrefix,
                    0,
                    developerMode,
                    developerSelection);

            if (tree.MissingEntries.Count > 0)
                DrawMissingSection(
                    tree.MissingEntries,
                    provider,
                    viewKeyPrefix,
                    developerMode,
                    developerSelection);

            if (tree.Groups.Count == 0 && tree.MissingEntries.Count == 0)
            {
                var empty = new Label("No entries matched the current view.");
                empty.style.unityTextAlign = TextAnchor.MiddleCenter;
                empty.style.marginTop = 24f;
                scrollView.Add(empty);
            }
        }

        public void SetSelected(PropertyEntryViewModel selected)
        {
            for (int i = 0; i < cards.Count; i++)
                cards[i].SetSelected(ReferenceEquals(cards[i].Entry, selected));
        }

        public void SetDeveloperSelection(ISet<int> selectedEnumValues)
        {
            for (int i = 0; i < cards.Count; i++)
                cards[i].SetDeveloperSelected(
                    selectedEnumValues != null &&
                    selectedEnumValues.Contains(cards[i].Entry.EnumValue));
        }

        public IReadOnlyCollection<int> GetVisiblePurgeableEnumValues()
        {
            var values = new HashSet<int>();
            for (int i = 0; i < cards.Count; i++)
            {
                int value = cards[i].Entry.EnumValue;
                if (value != 0)
                    values.Add(value);
            }

            return values;
        }

        private void DrawDatabaseIssues(PropertyDatabaseViewModel model)
        {
            if (model == null || model.Issues.Count == 0)
                return;

            var box = new VisualElement();
            box.style.marginLeft = 6f;
            box.style.marginRight = 6f;
            box.style.marginTop = 6f;
            box.style.paddingLeft = 8f;
            box.style.paddingRight = 8f;
            box.style.paddingTop = 6f;
            box.style.paddingBottom = 6f;
            box.style.backgroundColor = new Color(0.35f, 0.16f, 0.12f, 0.75f);
            box.style.borderTopLeftRadius = 4f;
            box.style.borderTopRightRadius = 4f;
            box.style.borderBottomLeftRadius = 4f;
            box.style.borderBottomRightRadius = 4f;

            for (int i = 0; i < model.Issues.Count; i++)
            {
                var label = new Label(model.Issues[i].Message);
                label.style.whiteSpace = WhiteSpace.Normal;
                box.Add(label);
            }

            scrollView.Add(box);
        }

        private void DrawGroup(
            PropertyGroupNode group,
            VisualElement parent,
            IPropertyDatabaseOverviewProvider provider,
            string viewKeyPrefix,
            int depth,
            bool developerMode,
            ISet<int> developerSelection)
        {
            var foldout = new Foldout
            {
                text = $"{group.Key.DisplayName} ({group.TotalEntryCount})",
                value = true,
                viewDataKey = $"{viewKeyPrefix}.group.{group.PathId}",
            };
            foldout.style.marginLeft = depth * 12f;
            foldout.style.marginRight = 5f;
            foldout.style.marginTop = 4f;
            parent.Add(foldout);

            if (group.Children.Count > 0)
            {
                for (int i = 0; i < group.Children.Count; i++)
                    DrawGroup(
                        group.Children[i],
                        foldout,
                        provider,
                        viewKeyPrefix,
                        depth + 1,
                        developerMode,
                        developerSelection);
                return;
            }

            VisualElement cardGrid = CreateCardGrid();
            foldout.Add(cardGrid);
            for (int i = 0; i < group.Entries.Count; i++)
                AddCard(
                    group.Entries[i],
                    cardGrid,
                    provider,
                    developerMode,
                    developerSelection);
        }

        private void DrawMissingSection(
            IReadOnlyList<PropertyEntryViewModel> missingEntries,
            IPropertyDatabaseOverviewProvider provider,
            string viewKeyPrefix,
            bool developerMode,
            ISet<int> developerSelection)
        {
            var foldout = new Foldout
            {
                text = $"Missing Definitions ({missingEntries.Count})",
                value = true,
                viewDataKey = $"{viewKeyPrefix}.group.missing-definitions",
            };
            foldout.style.marginLeft = 5f;
            foldout.style.marginRight = 5f;
            foldout.style.marginTop = 10f;
            foldout.style.backgroundColor = new Color(0.35f, 0.25f, 0.08f, 0.22f);
            scrollView.Add(foldout);

            VisualElement cardGrid = CreateCardGrid();
            foldout.Add(cardGrid);
            for (int i = 0; i < missingEntries.Count; i++)
                AddCard(
                    missingEntries[i],
                    cardGrid,
                    provider,
                    developerMode,
                    developerSelection);
        }

        private static VisualElement CreateCardGrid()
        {
            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.alignItems = Align.FlexStart;
            grid.style.paddingLeft = 3f;
            grid.style.paddingRight = 3f;
            grid.style.paddingTop = 3f;
            grid.style.paddingBottom = 5f;
            return grid;
        }

        private void AddCard(
            PropertyEntryViewModel entry,
            VisualElement parent,
            IPropertyDatabaseOverviewProvider provider,
            bool developerMode,
            ISet<int> developerSelection)
        {
            IReadOnlyList<PropertyCardField> cardFields = BuildCardFields(entry, provider);

            var card = new PropertyEntryCard(
                entry,
                cardFields,
                developerMode,
                developerSelection != null && developerSelection.Contains(entry.EnumValue));
            card.RegisterCallback<ClickEvent>(_ => EntrySelected?.Invoke(entry));
            card.DatabaseActionRequested += (selectedEntry, action) =>
                DatabaseActionRequested?.Invoke(selectedEntry, action);
            card.DeveloperSelectionChanged += (enumValue, selected) =>
                DeveloperSelectionChanged?.Invoke(enumValue, selected);
            card.DeveloperPurgeRequested += enumValue =>
                DeveloperPurgeRequested?.Invoke(enumValue);
            cards.Add(card);
            parent.Add(card);
        }

        private static IReadOnlyList<PropertyCardField> BuildCardFields(
            PropertyEntryViewModel entry,
            IPropertyDatabaseOverviewProvider provider)
        {
            if (provider is IPropertyCardLayoutProvider layoutProvider)
                return layoutProvider.GetCardFields(entry) ?? Array.Empty<PropertyCardField>();

            var fields = new List<PropertyCardField>
            {
                new PropertyCardField("EnumKey", entry.EnumKey),
                new PropertyCardField(
                    "StringKey",
                    string.IsNullOrWhiteSpace(entry.StringKey) ? "—" : entry.StringKey,
                    entry.StringKey,
                    true),
                new PropertyCardField(
                    "SO Filename",
                    string.IsNullOrWhiteSpace(entry.AssetFilename)
                        ? "Missing"
                        : entry.AssetFilename),
            };

            if (provider is IPropertyCardContentProvider extraProvider)
            {
                IReadOnlyList<PropertyCardField> extraFields =
                    extraProvider.GetExtraCardFields(entry);
                if (extraFields != null)
                    fields.AddRange(extraFields);
            }

            return fields;
        }
    }

    internal sealed class PropertyEntryCard : VisualElement
    {
        private static readonly Color NormalBorder = new Color(0.34f, 0.34f, 0.34f, 1f);
        private static readonly Color SelectedBorder = new Color(0.2f, 0.58f, 1f, 1f);
        private readonly Toggle developerSelectionToggle;

        public PropertyEntryCard(
            PropertyEntryViewModel entry,
            IReadOnlyList<PropertyCardField> cardFields,
            bool developerMode,
            bool developerSelected)
        {
            Entry = entry;
            style.width = 340f;
            style.flexShrink = 0f;
            style.minHeight = 88f;
            style.marginLeft = 4f;
            style.marginRight = 4f;
            style.marginTop = 4f;
            style.marginBottom = 4f;
            style.paddingLeft = 8f;
            style.paddingRight = 8f;
            style.paddingTop = 7f;
            style.paddingBottom = 7f;
            style.borderLeftWidth = 2f;
            style.borderRightWidth = 2f;
            style.borderTopWidth = 2f;
            style.borderBottomWidth = 2f;
            style.borderTopLeftRadius = 5f;
            style.borderTopRightRadius = 5f;
            style.borderBottomLeftRadius = 5f;
            style.borderBottomRightRadius = 5f;
            style.backgroundColor = entry.IsMissing
                ? new Color(0.36f, 0.20f, 0.08f, 0.65f)
                : new Color(0.20f, 0.20f, 0.20f, 0.85f);
            SetSelected(false);

            if (developerMode)
            {
                developerSelectionToggle = new Toggle("Select for purge")
                {
                    value = developerSelected,
                    tooltip = entry.EnumValue == 0
                        ? "Enum value 0 is protected and cannot be purged."
                        : "Select this enum key for a batch purge.",
                };
                developerSelectionToggle.style.marginBottom = 5f;
                developerSelectionToggle.SetEnabled(entry.EnumValue != 0);
                developerSelectionToggle.RegisterCallback<ClickEvent>(evt =>
                    evt.StopPropagation());
                developerSelectionToggle.RegisterValueChangedCallback(evt =>
                    DeveloperSelectionChanged?.Invoke(entry.EnumValue, evt.newValue));
                Add(developerSelectionToggle);
            }

            if (cardFields != null)
            {
                for (int i = 0; i < cardFields.Count; i++)
                    AddField(
                        cardFields[i].Label,
                        cardFields[i].Value,
                        cardFields[i].Tooltip,
                        cardFields[i].Truncate);
            }

            for (int i = 0; i < entry.Issues.Count; i++)
                AddIssue(entry.Issues[i]);

            AddDatabaseAction(entry);
            if (developerMode)
                AddDeveloperAction(entry);
        }

        public PropertyEntryViewModel Entry { get; }
        public event Action<PropertyEntryViewModel, PropertyDatabaseEntryAction>
            DatabaseActionRequested;
        public event Action<int, bool> DeveloperSelectionChanged;
        public event Action<int> DeveloperPurgeRequested;

        public void SetSelected(bool selected)
        {
            Color border = selected ? SelectedBorder : NormalBorder;
            style.borderLeftColor = border;
            style.borderRightColor = border;
            style.borderTopColor = border;
            style.borderBottomColor = border;
        }

        public void SetDeveloperSelected(bool selected)
        {
            developerSelectionToggle?.SetValueWithoutNotify(selected);
        }

        private void AddField(
            string label,
            string value,
            string tooltip = null,
            bool truncate = false)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginBottom = 2f;

            var nameLabel = new Label(label);
            nameLabel.style.width = 78f;
            nameLabel.style.flexShrink = 0f;
            nameLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            row.Add(nameLabel);

            var valueLabel = new Label(value ?? string.Empty)
            {
                tooltip = tooltip ?? (truncate ? value ?? string.Empty : string.Empty),
            };
            valueLabel.style.flexGrow = 1f;
            valueLabel.style.flexShrink = 1f;
            valueLabel.style.minWidth = 0f;
            if (truncate)
            {
                valueLabel.style.whiteSpace = WhiteSpace.NoWrap;
                valueLabel.style.overflow = Overflow.Hidden;
                valueLabel.style.textOverflow = TextOverflow.Ellipsis;
            }
            else
            {
                valueLabel.style.whiteSpace = WhiteSpace.Normal;
            }
            row.Add(valueLabel);

            Add(row);
        }

        private void AddDatabaseAction(PropertyEntryViewModel entry)
        {
            bool hasAsset = entry.Asset != null && !entry.IsMissing;
            PropertyDatabaseEntryAction action = entry.IsNotRegistered
                ? PropertyDatabaseEntryAction.Add
                : PropertyDatabaseEntryAction.Remove;

            var button = new Button
            {
                text = !hasAsset ? "No SO" : action.ToString(),
                tooltip = !hasAsset
                    ? "This enum key has no ScriptableObject to register."
                    : action == PropertyDatabaseEntryAction.Add
                        ? "Add this ScriptableObject to the selected database."
                        : "Remove this ScriptableObject reference from the selected database.",
            };
            button.style.alignSelf = Align.FlexEnd;
            button.style.minWidth = 72f;
            button.style.marginTop = 6f;
            button.SetEnabled(hasAsset);
            button.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                if (hasAsset)
                    DatabaseActionRequested?.Invoke(entry, action);
            });
            Add(button);
        }

        private void AddDeveloperAction(PropertyEntryViewModel entry)
        {
            bool canPurge = entry.EnumValue != 0;
            bool enumIsUndefined =
                (entry.State & PropertyEntryState.UndefinedEnumValue) != 0;
            var button = new Button
            {
                text = enumIsUndefined ? "Purge SO Only" : "Purge SO + EnumKey",
                tooltip = canPurge
                    ? enumIsUndefined
                        ? "Move every matching SO asset to the Recycle Bin. The enum value is already undefined."
                        : "Remove this enum key and move every matching SO asset to the Recycle Bin."
                    : "Enum value 0 is protected and cannot be purged.",
            };
            button.style.alignSelf = Align.FlexEnd;
            button.style.minWidth = 132f;
            button.style.marginTop = 4f;
            button.style.backgroundColor = new Color(0.55f, 0.12f, 0.10f, 0.92f);
            button.style.color = Color.white;
            button.SetEnabled(canPurge);
            button.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                if (canPurge)
                    DeveloperPurgeRequested?.Invoke(entry.EnumValue);
            });
            Add(button);
        }

        private void AddIssue(PropertyValidationIssue issue)
        {
            var label = new Label(issue.Message)
            {
                tooltip = issue.Message,
            };
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginTop = 4f;
            label.style.paddingLeft = 5f;
            label.style.paddingRight = 5f;
            label.style.paddingTop = 2f;
            label.style.paddingBottom = 2f;
            label.style.borderTopLeftRadius = 3f;
            label.style.borderTopRightRadius = 3f;
            label.style.borderBottomLeftRadius = 3f;
            label.style.borderBottomRightRadius = 3f;
            label.style.backgroundColor = issue.Severity == PropertyIssueSeverity.Error
                ? new Color(0.55f, 0.12f, 0.10f, 0.78f)
                : issue.Severity == PropertyIssueSeverity.Warning
                    ? new Color(0.55f, 0.36f, 0.05f, 0.78f)
                    : new Color(0.10f, 0.30f, 0.50f, 0.78f);
            Add(label);
        }
    }

    internal sealed class PropertyEntryInspectorPanel : VisualElement
    {
        private readonly Label title;
        private UnityEditor.Editor embeddedEditor;
        private PropertyEntryViewModel currentEntry;
        private Action changedCallback;

        public PropertyEntryInspectorPanel()
        {
            style.minWidth = 300f;
            style.flexShrink = 0f;
            style.borderLeftWidth = 1f;
            style.borderLeftColor = new Color(0.25f, 0.25f, 0.25f, 1f);
            style.paddingLeft = 8f;
            style.paddingRight = 8f;
            style.paddingTop = 7f;

            title = new Label("Select an entry")
            {
                style =
                {
                    unityFontStyleAndWeight = FontStyle.Bold,
                    fontSize = 13f,
                    marginBottom = 8f,
                }
            };
            Add(title);
        }

        public void SetCompact(bool compact)
        {
            if (compact)
            {
                style.width = new StyleLength(StyleKeyword.Auto);
                style.minWidth = 0f;
                style.minHeight = 180f;
                style.height = new StyleLength(StyleKeyword.Auto);
                style.borderLeftWidth = 0f;
                style.borderTopWidth = 1f;
                style.borderTopColor = new Color(0.25f, 0.25f, 0.25f, 1f);
            }
            else
            {
                style.width = new StyleLength(StyleKeyword.Auto);
                style.minWidth = 300f;
                style.minHeight = 0f;
                style.height = new StyleLength(StyleKeyword.Auto);
                style.borderTopWidth = 0f;
                style.borderLeftWidth = 1f;
                style.borderLeftColor = new Color(0.25f, 0.25f, 0.25f, 1f);
            }
        }

        public void Show(PropertyEntryViewModel entry, Action onChanged)
        {
            if (entry != null && currentEntry != null &&
                entry.Asset != null && entry.Asset == currentEntry.Asset &&
                embeddedEditor != null)
            {
                currentEntry = entry;
                changedCallback = onChanged;
                title.text = entry.AssetFilename;
                return;
            }

            DisposeEditor();
            Clear();
            Add(title);
            currentEntry = entry;
            changedCallback = onChanged;

            if (entry == null)
            {
                title.text = "Select an entry";
                return;
            }

            if (entry.Asset == null)
            {
                title.text = entry.EnumKey;
                var missing = new Label(
                    "This enum key has no matching ScriptableObject, so there is nothing to edit.");
                missing.style.whiteSpace = WhiteSpace.Normal;
                missing.style.marginTop = 4f;
                Add(missing);
                return;
            }

            title.text = entry.AssetFilename;
            embeddedEditor = UnityEditor.Editor.CreateEditor(entry.Asset);
            var inspector = new IMGUIContainer(DrawInspector);
            inspector.style.flexGrow = 1f;
            Add(inspector);
        }

        public void DisposeEditor()
        {
            if (embeddedEditor != null)
                UnityEngine.Object.DestroyImmediate(embeddedEditor);
            embeddedEditor = null;
            currentEntry = null;
        }

        private void DrawInspector()
        {
            if (embeddedEditor == null)
                return;

            EditorGUI.BeginChangeCheck();
            embeddedEditor.OnInspectorGUI();
            if (EditorGUI.EndChangeCheck())
                changedCallback?.Invoke();
        }
    }
}
