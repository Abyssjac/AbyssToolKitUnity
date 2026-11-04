using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using JackyUtility;

namespace JackyUtility.Editor.PropertyDatabaseOverview
{
    public sealed class PropertyDatabaseOverviewWindow : EditorWindow
    {
        private const string PreferenceRoot = "JackyUtility.PropertyDatabaseOverview";
        private const float CompactLayoutWidth = 760f;
        private const float DefaultInspectorWidth = 390f;
        private const float DefaultInspectorHeight = 310f;

        [SerializeField] private ScriptableObject database;

        private IPropertyDatabaseOverviewProvider provider;
        private PropertyDatabaseViewModel model;
        private PropertyOverviewSelection viewSelection;
        private PropertyEntryViewModel selectedEntry;

        private ObjectField databaseField;
        private ToolbarSearchField stringKeySearchField;
        private PopupField<string> rootGroupingPopup;
        private PopupField<string> secondaryGroupingPopup;
        private PopupField<string> sortingPopup;
        private Toggle showMissingToggle;
        private Toggle developerModeToggle;
        private VisualElement providerFilterContainer;
        private VisualElement secondaryGroupingContainer;
        private VisualElement developerPanel;
        private Label developerSelectionLabel;
        private Button purgeSelectedButton;
        private Button resumePendingPurgeButton;
        private Label statusLabel;
        private VisualElement bodyContainer;
        private TwoPaneSplitView bodySplitView;
        private PropertyDatabaseOverviewView overviewView;
        private PropertyEntryInspectorPanel inspectorPanel;
        private readonly HashSet<int> developerSelection = new HashSet<int>();
        private bool developerMode;
        private bool? compactLayout;
        private bool refreshQueued;

        [MenuItem("AbyssTools/DBManagement/Property Database Overview")]
        public static void OpenFromMenu()
        {
            PropertyDatabaseOverviewWindow window =
                GetWindow<PropertyDatabaseOverviewWindow>("Database Overview");
            window.Show();

            if (Selection.activeObject is ScriptableObject selected &&
                PropertyDatabaseOverviewProviderRegistry.Resolve(selected) != null)
                window.SetDatabase(selected);
        }

        public static void Open(ScriptableObject targetDatabase)
        {
            PropertyDatabaseOverviewWindow window =
                GetWindow<PropertyDatabaseOverviewWindow>("Database Overview");
            window.Show();
            window.SetDatabase(targetDatabase);
        }

        private void OnEnable()
        {
            Undo.undoRedoPerformed -= QueueRefresh;
            Undo.undoRedoPerformed += QueueRefresh;
            EditorApplication.projectChanged -= QueueRefresh;
            EditorApplication.projectChanged += QueueRefresh;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= QueueRefresh;
            EditorApplication.projectChanged -= QueueRefresh;
            inspectorPanel?.DisposeEditor();
        }

        private void CreateGUI()
        {
            minSize = new Vector2(620f, 480f);
            rootVisualElement.Clear();
            rootVisualElement.style.flexDirection = FlexDirection.Column;

            BuildToolbar();
            BuildBody();
            SetDatabase(database);
        }

        private void BuildToolbar()
        {
            var toolbar = new VisualElement();
            toolbar.style.flexDirection = FlexDirection.Row;
            toolbar.style.flexWrap = Wrap.Wrap;
            toolbar.style.alignItems = Align.Center;
            toolbar.style.paddingLeft = 6f;
            toolbar.style.paddingRight = 6f;
            toolbar.style.paddingTop = 5f;
            toolbar.style.paddingBottom = 5f;
            toolbar.style.borderBottomWidth = 1f;
            toolbar.style.borderBottomColor = new Color(0.22f, 0.22f, 0.22f, 1f);
            rootVisualElement.Add(toolbar);

            databaseField = new ObjectField("Database")
            {
                objectType = typeof(ScriptableObject),
                allowSceneObjects = false,
            };
            databaseField.style.width = 340f;
            databaseField.RegisterValueChangedCallback(evt =>
                SetDatabase(evt.newValue as ScriptableObject));
            toolbar.Add(databaseField);

            stringKeySearchField = new ToolbarSearchField
            {
                tooltip = "Filter cards by StringKey (case-insensitive contains match).",
            };
            stringKeySearchField.style.width = 260f;
            stringKeySearchField.RegisterValueChangedCallback(evt =>
            {
                if (viewSelection == null)
                    return;
                viewSelection.SearchText = evt.newValue ?? string.Empty;
                RefreshPresentation();
            });
            toolbar.Add(stringKeySearchField);

            providerFilterContainer = new VisualElement();
            providerFilterContainer.style.flexDirection = FlexDirection.Row;
            providerFilterContainer.style.flexWrap = Wrap.Wrap;
            providerFilterContainer.style.alignItems = Align.Center;
            toolbar.Add(providerFilterContainer);

            rootGroupingPopup = new PopupField<string>(
                "Group By",
                new List<string> { "None" },
                0);
            rootGroupingPopup.style.width = 235f;
            rootGroupingPopup.RegisterValueChangedCallback(evt =>
            {
                IPropertyGroupingStrategy strategy = FindGroupingByDisplayName(
                    provider?.GetRootGroupingStrategies(), evt.newValue);
                if (strategy == null || viewSelection == null)
                    return;
                viewSelection.RootGroupingId = strategy.Id;
                UpdateSecondaryVisibility();
                SaveLocalState();
                RefreshPresentation();
            });
            toolbar.Add(rootGroupingPopup);

            secondaryGroupingContainer = new VisualElement();
            secondaryGroupingContainer.style.flexDirection = FlexDirection.Row;
            secondaryGroupingPopup = new PopupField<string>(
                "Secondary",
                new List<string> { "None" },
                0);
            secondaryGroupingPopup.style.width = 235f;
            secondaryGroupingPopup.RegisterValueChangedCallback(evt =>
            {
                IPropertyGroupingStrategy strategy = FindGroupingByDisplayName(
                    provider?.GetSecondaryGroupingStrategies(), evt.newValue);
                if (strategy == null || viewSelection == null)
                    return;
                viewSelection.SecondaryGroupingId = strategy.Id;
                SaveLocalState();
                RefreshPresentation();
            });
            secondaryGroupingContainer.Add(secondaryGroupingPopup);
            toolbar.Add(secondaryGroupingContainer);

            sortingPopup = new PopupField<string>(
                "Sort By",
                new List<string> { "Enum Key" },
                0);
            sortingPopup.style.width = 220f;
            sortingPopup.RegisterValueChangedCallback(evt =>
            {
                IPropertySortingStrategy strategy = FindSortingByDisplayName(
                    provider?.GetSortingStrategies(), evt.newValue);
                if (strategy == null || viewSelection == null)
                    return;
                viewSelection.SortingId = strategy.Id;
                SaveLocalState();
                RefreshPresentation();
            });
            toolbar.Add(sortingPopup);

            showMissingToggle = new Toggle("Show Missing");
            showMissingToggle.style.marginLeft = 8f;
            showMissingToggle.RegisterValueChangedCallback(evt =>
            {
                if (viewSelection == null)
                    return;
                viewSelection.ShowMissing = evt.newValue;
                SaveLocalState();
                RefreshPresentation();
            });
            toolbar.Add(showMissingToggle);

            developerModeToggle = new Toggle("Developer Mode");
            developerModeToggle.style.marginLeft = 8f;
            developerModeToggle.tooltip =
                "Show destructive enum-key and ScriptableObject purge tools.";
            developerModeToggle.RegisterValueChangedCallback(evt =>
            {
                developerMode = evt.newValue;
                if (!developerMode)
                    developerSelection.Clear();
                UpdateDeveloperControls();
                RefreshPresentation();
            });
            toolbar.Add(developerModeToggle);

            var refreshButton = new Button(RefreshOverview) { text = "Refresh" };
            refreshButton.style.marginLeft = 8f;
            toolbar.Add(refreshButton);

            BuildDeveloperPanel();

            statusLabel = new Label();
            statusLabel.style.display = DisplayStyle.None;
            statusLabel.style.whiteSpace = WhiteSpace.Normal;
            statusLabel.style.paddingLeft = 8f;
            statusLabel.style.paddingRight = 8f;
            statusLabel.style.paddingTop = 5f;
            statusLabel.style.paddingBottom = 5f;
            statusLabel.style.backgroundColor = new Color(0.48f, 0.12f, 0.10f, 0.75f);
            rootVisualElement.Add(statusLabel);
        }

        private void BuildDeveloperPanel()
        {
            developerPanel = new VisualElement();
            developerPanel.style.display = DisplayStyle.None;
            developerPanel.style.flexDirection = FlexDirection.Row;
            developerPanel.style.flexWrap = Wrap.Wrap;
            developerPanel.style.alignItems = Align.Center;
            developerPanel.style.paddingLeft = 8f;
            developerPanel.style.paddingRight = 8f;
            developerPanel.style.paddingTop = 5f;
            developerPanel.style.paddingBottom = 5f;
            developerPanel.style.backgroundColor = new Color(0.40f, 0.16f, 0.06f, 0.92f);
            developerPanel.style.borderBottomWidth = 1f;
            developerPanel.style.borderBottomColor = new Color(0.65f, 0.24f, 0.08f, 1f);
            rootVisualElement.Add(developerPanel);

            var warning = new Label(
                "Destructive tools enabled: Purge removes enum members and moves matching SO assets to the Recycle Bin.");
            warning.style.unityFontStyleAndWeight = FontStyle.Bold;
            warning.style.whiteSpace = WhiteSpace.Normal;
            warning.style.flexGrow = 1f;
            warning.style.minWidth = 320f;
            warning.style.marginRight = 10f;
            developerPanel.Add(warning);

            var selectVisibleButton = new Button(SelectVisibleForPurge)
            {
                text = "Select Visible",
                tooltip = "Select every non-zero enum value currently visible after filtering.",
            };
            developerPanel.Add(selectVisibleButton);

            var clearSelectionButton = new Button(() =>
            {
                developerSelection.Clear();
                overviewView?.SetDeveloperSelection(developerSelection);
                UpdateDeveloperControls();
            })
            {
                text = "Clear",
            };
            developerPanel.Add(clearSelectionButton);

            developerSelectionLabel = new Label("Selected: 0");
            developerSelectionLabel.style.marginLeft = 8f;
            developerSelectionLabel.style.marginRight = 5f;
            developerPanel.Add(developerSelectionLabel);

            purgeSelectedButton = new Button(() => TryPurgeValues(developerSelection))
            {
                text = "Purge Selected (0)",
                tooltip = "Purge all selected enum keys after reference validation.",
            };
            purgeSelectedButton.style.backgroundColor = new Color(0.55f, 0.12f, 0.10f, 0.92f);
            purgeSelectedButton.style.color = Color.white;
            developerPanel.Add(purgeSelectedButton);

            resumePendingPurgeButton = new Button(ResumePendingPurge)
            {
                text = "Resume Pending Purge",
                tooltip = "Retry cleanup after enum compilation or an earlier asset error.",
            };
            resumePendingPurgeButton.style.marginLeft = 6f;
            developerPanel.Add(resumePendingPurgeButton);

            UpdateDeveloperControls();
        }

        private void BuildBody()
        {
            bodyContainer = new VisualElement();
            bodyContainer.style.flexGrow = 1f;
            bodyContainer.RegisterCallback<GeometryChangedEvent>(evt =>
                UpdateResponsiveLayout(evt.newRect.width));
            rootVisualElement.Add(bodyContainer);

            overviewView = new PropertyDatabaseOverviewView();
            overviewView.EntrySelected += OnEntrySelected;
            overviewView.DatabaseActionRequested += OnDatabaseActionRequested;
            overviewView.DeveloperSelectionChanged += OnDeveloperSelectionChanged;
            overviewView.DeveloperPurgeRequested += enumValue =>
                TryPurgeValues(new[] { enumValue });

            inspectorPanel = new PropertyEntryInspectorPanel();
            RebuildBodyLayout(position.width > 0f && position.width < CompactLayoutWidth);
        }

        private void UpdateResponsiveLayout(float width)
        {
            if (bodyContainer == null || inspectorPanel == null)
                return;

            bool compact = width > 0f && width < CompactLayoutWidth;
            RebuildBodyLayout(compact);
        }

        private void RebuildBodyLayout(bool compact)
        {
            if (compactLayout == compact && bodySplitView != null)
                return;

            overviewView?.RemoveFromHierarchy();
            inspectorPanel?.RemoveFromHierarchy();
            bodyContainer.Clear();

            inspectorPanel.SetCompact(compact);
            bodySplitView = new TwoPaneSplitView(
                1,
                compact ? DefaultInspectorHeight : DefaultInspectorWidth,
                compact
                    ? TwoPaneSplitViewOrientation.Vertical
                    : TwoPaneSplitViewOrientation.Horizontal)
            {
                name = compact ? "CompactDatabaseSplit" : "WideDatabaseSplit",
                viewDataKey = compact
                    ? PreferenceRoot + ".VerticalSplit"
                    : PreferenceRoot + ".HorizontalSplit",
            };
            bodySplitView.style.flexGrow = 1f;
            bodySplitView.Add(overviewView);
            bodySplitView.Add(inspectorPanel);
            bodyContainer.Add(bodySplitView);
            compactLayout = compact;
        }

        private void SetDatabase(ScriptableObject nextDatabase)
        {
            database = nextDatabase;
            if (databaseField == null)
                return;

            databaseField.SetValueWithoutNotify(database);
            provider = PropertyDatabaseOverviewProviderRegistry.Resolve(database);
            model = null;
            selectedEntry = null;
            developerMode = false;
            developerSelection.Clear();
            developerModeToggle?.SetValueWithoutNotify(false);
            UpdateDeveloperControls();
            stringKeySearchField?.SetValueWithoutNotify(string.Empty);
            providerFilterContainer?.Clear();
            inspectorPanel?.Show(null, QueueRefresh);

            if (database == null)
            {
                viewSelection = new PropertyOverviewSelection();
                ConfigureStrategyControls();
                ShowStatus("Select an EnumStringKeyedDatabase asset to begin.", false);
                overviewView?.ClearContent();
                return;
            }

            if (provider == null)
            {
                viewSelection = new PropertyOverviewSelection();
                ConfigureStrategyControls();
                ShowStatus(
                    $"{database.GetType().Name} is not a supported EnumStringKeyedDatabase.",
                    true);
                overviewView?.ClearContent();
                return;
            }

            viewSelection = LoadLocalState();
            stringKeySearchField?.SetValueWithoutNotify(viewSelection.SearchText);
            ConfigureStrategyControls();
            RefreshOverview();
        }

        private void ConfigureStrategyControls()
        {
            IReadOnlyList<IPropertyGroupingStrategy> rootStrategies =
                provider?.GetRootGroupingStrategies() ??
                new IPropertyGroupingStrategy[] { new NoGroupingStrategy() };
            IReadOnlyList<IPropertyGroupingStrategy> secondaryStrategies =
                provider?.GetSecondaryGroupingStrategies() ??
                Array.Empty<IPropertyGroupingStrategy>();
            IReadOnlyList<IPropertySortingStrategy> sortingStrategies =
                provider?.GetSortingStrategies() ??
                new IPropertySortingStrategy[] { new EnumKeySortingStrategy() };

            IPropertyGroupingStrategy root = FindGroupingById(
                rootStrategies,
                viewSelection?.RootGroupingId,
                provider?.DefaultRootGroupingId);
            IPropertyGroupingStrategy secondary = FindGroupingById(
                secondaryStrategies,
                viewSelection?.SecondaryGroupingId,
                provider?.DefaultSecondaryGroupingId);
            IPropertySortingStrategy sorting = FindSortingById(
                sortingStrategies,
                viewSelection?.SortingId,
                provider?.DefaultSortingId);

            if (viewSelection != null)
            {
                viewSelection.RootGroupingId = root.Id;
                viewSelection.SecondaryGroupingId = secondary?.Id ?? PropertyOverviewIds.NoGrouping;
                viewSelection.SortingId = sorting.Id;
            }

            SetPopupChoices(rootGroupingPopup, rootStrategies, root.DisplayName);
            SetPopupChoices(
                secondaryGroupingPopup,
                secondaryStrategies.Count > 0
                    ? secondaryStrategies
                    : new IPropertyGroupingStrategy[] { new NoGroupingStrategy() },
                secondary?.DisplayName ?? "None");
            SetPopupChoices(sortingPopup, sortingStrategies, sorting.DisplayName);
            showMissingToggle?.SetValueWithoutNotify(viewSelection?.ShowMissing ?? true);
            UpdateSecondaryVisibility();
        }

        private void RefreshOverview()
        {
            refreshQueued = false;
            if (database == null || provider == null || overviewView == null)
                return;

            ScriptableObject selectedAsset = selectedEntry?.Asset;
            int selectedEnumValue = selectedEntry?.EnumValue ?? 0;
            bool selectedWasMissing = selectedEntry?.IsMissing ?? false;

            try
            {
                model = PropertyDatabaseOverviewModelBuilder.Build(database, provider);
                selectedEntry = FindRefreshedSelection(
                    model,
                    selectedAsset,
                    selectedEnumValue,
                    selectedWasMissing);
                ConfigureProviderFilters();
                RefreshPresentation();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                ShowStatus(exception.Message, true);
            }
        }

        private void ConfigureProviderFilters()
        {
            if (providerFilterContainer == null)
                return;

            providerFilterContainer.Clear();
            stringKeySearchField.tooltip =
                "Filter cards by StringKey (case-insensitive contains match).";

            if (!(provider is IPropertyDatabaseOverviewFilterProvider filterProvider) ||
                model == null)
                return;

            if (!string.IsNullOrWhiteSpace(filterProvider.SearchTooltip))
                stringKeySearchField.tooltip = filterProvider.SearchTooltip;

            VisualElement controls = filterProvider.CreateFilterControls(
                model,
                GetPreferencePrefix(),
                RefreshPresentation);
            if (controls != null)
                providerFilterContainer.Add(controls);
        }

        private void RefreshPresentation()
        {
            if (model == null || provider == null || viewSelection == null ||
                overviewView == null)
                return;

            try
            {
                PropertyGroupTree tree = PropertyDatabaseOverviewOrganizer.Build(
                    model,
                    provider,
                    viewSelection);
                overviewView.Render(
                    model,
                    tree,
                    provider,
                    GetPreferencePrefix(),
                    developerMode,
                    developerSelection);
                overviewView.SetSelected(selectedEntry);
                inspectorPanel.Show(selectedEntry, QueueRefresh);
                UpdateDeveloperControls();
                HideStatus();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                ShowStatus(exception.Message, true);
            }
        }

        private void OnEntrySelected(PropertyEntryViewModel entry)
        {
            selectedEntry = entry;
            overviewView.SetSelected(entry);
            inspectorPanel.Show(entry, QueueRefresh);

            if (entry?.Asset != null)
            {
                Selection.activeObject = entry.Asset;
                EditorGUIUtility.PingObject(entry.Asset);
            }
        }

        private void OnDatabaseActionRequested(
            PropertyEntryViewModel entry,
            PropertyDatabaseEntryAction action)
        {
            if (database == null || entry?.Asset == null)
                return;

            string message;
            bool changed = action == PropertyDatabaseEntryAction.Add
                ? PropertyDatabaseEntryEditorService.TryAdd(database, entry.Asset, out message)
                : PropertyDatabaseEntryEditorService.TryRemove(database, entry.Asset, out message);

            if (!changed)
            {
                ShowStatus(message, true);
                return;
            }

            Debug.Log($"[PropertyDatabaseOverview] {message}");
            RefreshOverview();
        }

        private void OnDeveloperSelectionChanged(int enumValue, bool selected)
        {
            if (!developerMode || enumValue == 0)
                return;

            if (selected)
                developerSelection.Add(enumValue);
            else
                developerSelection.Remove(enumValue);

            overviewView?.SetDeveloperSelection(developerSelection);
            UpdateDeveloperControls();
        }

        private void SelectVisibleForPurge()
        {
            if (!developerMode || overviewView == null)
                return;

            IReadOnlyCollection<int> visible = overviewView.GetVisiblePurgeableEnumValues();
            foreach (int enumValue in visible)
                developerSelection.Add(enumValue);

            overviewView.SetDeveloperSelection(developerSelection);
            UpdateDeveloperControls();
        }

        private void TryPurgeValues(IEnumerable<int> enumValues)
        {
            if (!developerMode || model == null)
                return;

            if (PropertyDatabaseDeletionCoordinator.HasPendingDeletion)
            {
                ShowStatus(
                    "A Property purge is already pending. Resume it before starting another purge.",
                    true);
                UpdateDeveloperControls();
                return;
            }

            int[] requestedValues = enumValues?
                .Where(value => value != 0)
                .Distinct()
                .OrderBy(value => value)
                .ToArray() ?? Array.Empty<int>();
            if (requestedValues.Length == 0)
            {
                ShowStatus("Select at least one non-zero enum key to purge.", true);
                return;
            }

            if (!PropertyDatabaseDeletionCoordinator.TryBuildPlan(
                    model,
                    requestedValues,
                    out PropertyDeletionPlan plan,
                    out string error))
            {
                ShowStatus(error, true);
                EditorUtility.DisplayDialog("Cannot Build Purge Plan", error, "OK");
                return;
            }

            if (plan.IsBlocked)
            {
                string shortMessage = plan.BuildBlockingMessage();
                string fullMessage = plan.BuildBlockingMessage(plan.BlockingReferences.Count);
                Debug.LogWarning("[PropertyDatabaseOverview]\n" + fullMessage);
                ShowStatus(
                    $"Purge blocked by {plan.BlockingReferences.Count} reference or scan issue(s).",
                    true);
                EditorUtility.DisplayDialog("Purge Blocked", shortMessage, "OK");
                return;
            }

            if (!EditorUtility.DisplayDialog(
                    "Purge SO + EnumKey",
                    plan.BuildConfirmationMessage(),
                    "Purge",
                    "Cancel"))
                return;

            if (!PropertyDatabaseDeletionCoordinator.TryStart(plan, out string message))
            {
                ShowStatus(message, true);
                Debug.LogWarning("[PropertyDatabaseOverview] " + message);
                UpdateDeveloperControls();
                return;
            }

            for (int i = 0; i < requestedValues.Length; i++)
                developerSelection.Remove(requestedValues[i]);
            UpdateDeveloperControls();
            ShowStatus(message, false);
            Debug.Log("[PropertyDatabaseOverview] " + message);

            if (!plan.RequiresCompilation)
                RefreshOverview();
        }

        private void ResumePendingPurge()
        {
            if (!PropertyDatabaseDeletionCoordinator.HasPendingDeletion)
            {
                UpdateDeveloperControls();
                return;
            }

            bool completed =
                PropertyDatabaseDeletionCoordinator.TryResumePendingDeletion(out string message);
            ShowStatus(message, !completed);
            if (completed)
            {
                Debug.Log("[PropertyDatabaseOverview] " + message);
                developerSelection.Clear();
                RefreshOverview();
            }
            else
            {
                Debug.LogWarning("[PropertyDatabaseOverview] " + message);
            }

            UpdateDeveloperControls();
        }

        private void UpdateDeveloperControls()
        {
            if (developerPanel == null)
                return;

            bool hasPending = PropertyDatabaseDeletionCoordinator.HasPendingDeletion;
            developerPanel.style.display = developerMode
                ? DisplayStyle.Flex
                : DisplayStyle.None;

            if (developerSelectionLabel != null)
                developerSelectionLabel.text = $"Selected: {developerSelection.Count}";
            if (purgeSelectedButton != null)
            {
                purgeSelectedButton.text = $"Purge Selected ({developerSelection.Count})";
                purgeSelectedButton.SetEnabled(
                    developerMode && model != null &&
                    developerSelection.Count > 0 && !hasPending);
            }

            if (resumePendingPurgeButton != null)
            {
                resumePendingPurgeButton.style.display = developerMode && hasPending
                    ? DisplayStyle.Flex
                    : DisplayStyle.None;
            }
        }

        private void QueueRefresh()
        {
            if (refreshQueued || rootVisualElement == null)
                return;

            refreshQueued = true;
            rootVisualElement.schedule.Execute(() =>
            {
                refreshQueued = false;
                if (this != null)
                    RefreshOverview();
            });
        }

        private PropertyOverviewSelection LoadLocalState()
        {
            string prefix = GetPreferencePrefix();
            return new PropertyOverviewSelection
            {
                RootGroupingId = EditorPrefs.GetString(
                    prefix + ".RootGrouping",
                    provider.DefaultRootGroupingId),
                SecondaryGroupingId = EditorPrefs.GetString(
                    prefix + ".SecondaryGrouping",
                    provider.DefaultSecondaryGroupingId),
                SortingId = EditorPrefs.GetString(
                    prefix + ".Sorting",
                    provider.DefaultSortingId),
                ShowMissing = EditorPrefs.GetBool(prefix + ".ShowMissing", true),
                SearchText = string.Empty,
            };
        }

        private void SaveLocalState()
        {
            if (database == null || viewSelection == null)
                return;

            string prefix = GetPreferencePrefix();
            EditorPrefs.SetString(prefix + ".RootGrouping", viewSelection.RootGroupingId);
            EditorPrefs.SetString(prefix + ".SecondaryGrouping", viewSelection.SecondaryGroupingId);
            EditorPrefs.SetString(prefix + ".Sorting", viewSelection.SortingId);
            EditorPrefs.SetBool(prefix + ".ShowMissing", viewSelection.ShowMissing);
        }

        private string GetPreferencePrefix()
        {
            if (database == null)
                return PreferenceRoot + ".None";

            string path = AssetDatabase.GetAssetPath(database);
            string guid = string.IsNullOrEmpty(path)
                ? System.Runtime.CompilerServices.RuntimeHelpers
                    .GetHashCode(database).ToString()
                : AssetDatabase.AssetPathToGUID(path);
            return $"{PreferenceRoot}.{guid}";
        }

        private void UpdateSecondaryVisibility()
        {
            if (secondaryGroupingContainer == null)
                return;

            bool hasSecondary = provider != null &&
                                provider.GetSecondaryGroupingStrategies().Count > 1 &&
                                viewSelection != null &&
                                viewSelection.RootGroupingId != PropertyOverviewIds.NoGrouping;
            secondaryGroupingContainer.style.display =
                hasSecondary ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void ShowStatus(string message, bool isError)
        {
            if (statusLabel == null)
                return;
            statusLabel.text = message ?? string.Empty;
            statusLabel.style.backgroundColor = isError
                ? new Color(0.48f, 0.12f, 0.10f, 0.75f)
                : new Color(0.12f, 0.28f, 0.46f, 0.75f);
            statusLabel.style.display = DisplayStyle.Flex;
        }

        private void HideStatus()
        {
            if (statusLabel != null)
                statusLabel.style.display = DisplayStyle.None;
        }

        private static PropertyEntryViewModel FindRefreshedSelection(
            PropertyDatabaseViewModel refreshedModel,
            ScriptableObject selectedAsset,
            int selectedEnumValue,
            bool selectedWasMissing)
        {
            if (refreshedModel == null)
                return null;

            for (int i = 0; i < refreshedModel.Entries.Count; i++)
            {
                PropertyEntryViewModel entry = refreshedModel.Entries[i];
                if (selectedAsset != null && entry.Asset == selectedAsset)
                    return entry;
                if (selectedAsset == null && selectedWasMissing && entry.IsMissing &&
                    entry.EnumValue == selectedEnumValue)
                    return entry;
            }
            return null;
        }

        private static void SetPopupChoices(
            PopupField<string> popup,
            IReadOnlyList<IPropertyGroupingStrategy> strategies,
            string selectedDisplayName)
        {
            if (popup == null)
                return;
            var names = new List<string>();
            for (int i = 0; i < strategies.Count; i++)
                names.Add(strategies[i].DisplayName);
            if (names.Count == 0)
                names.Add("None");
            popup.choices = names;
            popup.SetValueWithoutNotify(
                names.Contains(selectedDisplayName) ? selectedDisplayName : names[0]);
        }

        private static void SetPopupChoices(
            PopupField<string> popup,
            IReadOnlyList<IPropertySortingStrategy> strategies,
            string selectedDisplayName)
        {
            if (popup == null)
                return;
            var names = new List<string>();
            for (int i = 0; i < strategies.Count; i++)
                names.Add(strategies[i].DisplayName);
            if (names.Count == 0)
                names.Add("Enum Key");
            popup.choices = names;
            popup.SetValueWithoutNotify(
                names.Contains(selectedDisplayName) ? selectedDisplayName : names[0]);
        }

        private static IPropertyGroupingStrategy FindGroupingByDisplayName(
            IReadOnlyList<IPropertyGroupingStrategy> strategies,
            string displayName)
        {
            if (strategies == null) return null;
            for (int i = 0; i < strategies.Count; i++)
                if (strategies[i].DisplayName == displayName) return strategies[i];
            return null;
        }

        private static IPropertySortingStrategy FindSortingByDisplayName(
            IReadOnlyList<IPropertySortingStrategy> strategies,
            string displayName)
        {
            if (strategies == null) return null;
            for (int i = 0; i < strategies.Count; i++)
                if (strategies[i].DisplayName == displayName) return strategies[i];
            return null;
        }

        private static IPropertyGroupingStrategy FindGroupingById(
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

        private static IPropertySortingStrategy FindSortingById(
            IReadOnlyList<IPropertySortingStrategy> strategies,
            string requestedId,
            string fallbackId)
        {
            if (strategies == null || strategies.Count == 0)
                return new EnumKeySortingStrategy();
            for (int i = 0; i < strategies.Count; i++)
                if (strategies[i].Id == requestedId) return strategies[i];
            for (int i = 0; i < strategies.Count; i++)
                if (strategies[i].Id == fallbackId) return strategies[i];
            return strategies[0];
        }
    }
}
