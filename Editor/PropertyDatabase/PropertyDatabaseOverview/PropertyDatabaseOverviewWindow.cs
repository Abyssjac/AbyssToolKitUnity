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

        [SerializeField] private DatabaseBase database;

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
        private readonly HashSet<string> developerSelection = new HashSet<string>();
        private bool developerMode;
        private bool? compactLayout;
        private bool refreshQueued;

        [MenuItem("AbyssTools/PropertyDatabase/Property Database Overview")]
        public static void OpenFromMenu()
        {
            PropertyDatabaseOverviewWindow window =
                GetWindow<PropertyDatabaseOverviewWindow>("Database Overview");
            window.Show();

            if (Selection.activeObject is DatabaseBase selected &&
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
            var toolbar = new VisualElement { name = "overview-toolbar" };
            toolbar.style.paddingLeft = 8; toolbar.style.paddingRight = 8;
            toolbar.style.paddingTop = 6; toolbar.style.paddingBottom = 6;
            toolbar.style.borderBottomWidth = 1;
            toolbar.style.borderBottomColor = new Color(.22f, .22f, .22f);
            rootVisualElement.Add(toolbar);

            var header = PropertyOverviewControls.Row("overview-database-row");
            toolbar.Add(header);
            databaseField = new ObjectField { objectType = typeof(DatabaseBase), allowSceneObjects = false, name = "overview-database" };
            databaseField.RegisterValueChangedCallback(evt => SetDatabase(evt.newValue as ScriptableObject));
            var databaseGroup = PropertyOverviewControls.Field("Database", databaseField, 300);
            databaseGroup.style.flexGrow = 1;
            header.Add(databaseGroup);
            header.Add(new Button(RefreshOverview) { text = "Refresh", name = "overview-refresh" });

            var advanced = new VisualElement { name = "overview-advanced-options" };
            advanced.style.display = DisplayStyle.None;
            var advancedButton = new ToolbarToggle { text = "Advanced", name = "overview-advanced-toggle" };
            advancedButton.RegisterValueChangedCallback(evt => advanced.style.display = evt.newValue ? DisplayStyle.Flex : DisplayStyle.None);
            header.Add(advancedButton);

            var searchRow = PropertyOverviewControls.Row("overview-search-row");
            toolbar.Add(searchRow);
            stringKeySearchField = new ToolbarSearchField { name = "overview-search", tooltip = "Search StringKey." };
            stringKeySearchField.style.flexGrow = 1;
            stringKeySearchField.RegisterValueChangedCallback(evt =>
            {
                if (viewSelection == null) return;
                viewSelection.SearchText = evt.newValue ?? "";
                RefreshPresentation();
            });
            var searchGroup = PropertyOverviewControls.Field("Search", stringKeySearchField, 260);
            searchGroup.style.flexGrow = 1;
            searchRow.Add(searchGroup);
            searchRow.Add(new Button(ResetSearchAndFilters) { text = "Reset", name = "overview-reset", tooltip = "Clear search and filters. Keep grouping and sorting." });

            var filtersRow = PropertyOverviewControls.Row("overview-filters-row");
            toolbar.Add(filtersRow);
            filtersRow.Add(PropertyOverviewControls.RowLabel("Filters"));
            providerFilterContainer = PropertyOverviewControls.Row("overview-provider-filters");
            providerFilterContainer.style.flexGrow = 1;
            filtersRow.Add(providerFilterContainer);

            var viewRow = PropertyOverviewControls.Row("overview-view-row");
            toolbar.Add(viewRow);
            viewRow.Add(PropertyOverviewControls.RowLabel("View"));
            var viewControls = PropertyOverviewControls.Row("overview-view-controls");
            viewControls.style.flexGrow = 1;
            viewRow.Add(viewControls);
            rootGroupingPopup = new PopupField<string>(new List<string> { "None" }, 0) { name = "overview-group" };
            rootGroupingPopup.RegisterValueChangedCallback(evt =>
            {
                var strategy = FindGroupingByDisplayName(provider?.GetRootGroupingStrategies(), evt.newValue);
                if (strategy == null || viewSelection == null) return;
                viewSelection.RootGroupingId = strategy.Id;
                UpdateSecondaryVisibility(); SaveLocalState(); RefreshPresentation();
            });
            viewControls.Add(PropertyOverviewControls.Field("Group", rootGroupingPopup, 160));
            secondaryGroupingPopup = new PopupField<string>(new List<string> { "None" }, 0) { name = "overview-then-by" };
            secondaryGroupingPopup.RegisterValueChangedCallback(evt =>
            {
                var strategy = FindGroupingByDisplayName(provider?.GetSecondaryGroupingStrategies(), evt.newValue);
                if (strategy == null || viewSelection == null) return;
                viewSelection.SecondaryGroupingId = strategy.Id;
                SaveLocalState(); RefreshPresentation();
            });
            secondaryGroupingContainer = PropertyOverviewControls.Field("Then By", secondaryGroupingPopup, 160);
            viewControls.Add(secondaryGroupingContainer);
            sortingPopup = new PopupField<string>(new List<string> { "Entry Order" }, 0) { name = "overview-sort" };
            sortingPopup.RegisterValueChangedCallback(evt =>
            {
                var strategy = FindSortingByDisplayName(provider?.GetSortingStrategies(), evt.newValue);
                if (strategy == null || viewSelection == null) return;
                viewSelection.SortingId = strategy.Id;
                SaveLocalState(); RefreshPresentation();
            });
            viewControls.Add(PropertyOverviewControls.Field("Sort", sortingPopup, 130));

            var optionsRow = PropertyOverviewControls.Row("overview-diagnostic-options");
            showMissingToggle = new Toggle { text = "Show Missing References", name = "overview-show-missing" };
            showMissingToggle.style.marginRight = 20;
            showMissingToggle.tooltip = "Include entries whose Property asset reference is missing. This does not hide other validation issues.";
            showMissingToggle.RegisterValueChangedCallback(evt =>
            {
                if (viewSelection == null) return;
                viewSelection.ShowMissing = evt.newValue;
                SaveLocalState(); RefreshPresentation();
            });
            optionsRow.Add(showMissingToggle);
            developerModeToggle = new Toggle { text = "Developer Mode", name = "overview-developer-mode", tooltip = "Enable asset purge controls." };
            developerModeToggle.RegisterValueChangedCallback(evt =>
            {
                developerMode = evt.newValue;
                if (!developerMode) developerSelection.Clear();
                UpdateDeveloperControls(); RefreshPresentation();
            });
            optionsRow.Add(developerModeToggle);
            advanced.Add(optionsRow);
            toolbar.Add(advanced);
            BuildDeveloperPanel();

            statusLabel = new Label();
            statusLabel.style.display = DisplayStyle.None;
            statusLabel.style.whiteSpace = WhiteSpace.Normal;
            statusLabel.style.paddingLeft = 8; statusLabel.style.paddingRight = 8;
            statusLabel.style.paddingTop = 5; statusLabel.style.paddingBottom = 5;
            statusLabel.style.backgroundColor = new Color(.48f, .12f, .10f, .75f);
            rootVisualElement.Add(statusLabel);
        }

        private void ResetSearchAndFilters()
        {
            if (viewSelection == null) return;
            viewSelection.SearchText = "";
            stringKeySearchField.SetValueWithoutNotify("");
            if (provider is IPropertyDatabaseOverviewResettableFilters resettable) resettable.ResetFilters();
            ConfigureProviderFilters();
            SaveLocalState();
            RefreshPresentation();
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
                "Destructive tools enabled: Purge removes Property registrations and moves matching SO assets to the Recycle Bin.");
            warning.style.unityFontStyleAndWeight = FontStyle.Bold;
            warning.style.whiteSpace = WhiteSpace.Normal;
            warning.style.flexGrow = 1f;
            warning.style.minWidth = 320f;
            warning.style.marginRight = 10f;
            developerPanel.Add(warning);

            var selectVisibleButton = new Button(SelectVisibleForPurge)
            {
                text = "Select Visible",
                tooltip = "Select every valid fixed ID currently visible after filtering.",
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
                tooltip = "Purge all selected fixed identities after reference validation.",
            };
            purgeSelectedButton.style.backgroundColor = new Color(0.55f, 0.12f, 0.10f, 0.92f);
            purgeSelectedButton.style.color = Color.white;
            developerPanel.Add(purgeSelectedButton);

            resumePendingPurgeButton = new Button(ResumePendingPurge)
            {
                text = "Resume Pending Purge",
                tooltip = "Retry an incomplete cleanup.",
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
            overviewView.DeveloperPurgeRequested += fixedId =>
                TryPurgeValues(new[] { fixedId });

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
            if (nextDatabase != null && nextDatabase is not DatabaseBase)
            {
                databaseField?.SetValueWithoutNotify(database);
                ShowStatus("Select a DatabaseBase asset. Ordinary Property assets are not databases.", true);
                return;
            }
            database = nextDatabase as DatabaseBase;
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
            if (providerFilterContainer != null) providerFilterContainer.parent.style.display = DisplayStyle.None;
            inspectorPanel?.Show(null, QueueRefresh);

            if (database == null)
            {
                viewSelection = new PropertyOverviewSelection();
                ConfigureStrategyControls();
                ShowStatus("Select an PropertyDatabase asset to begin.", false);
                overviewView?.ClearContent();
                return;
            }

            if (provider == null)
            {
                viewSelection = new PropertyOverviewSelection();
                ConfigureStrategyControls();
                ShowStatus(
                    $"{database.GetType().Name} is not a supported PropertyDatabase.",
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
                new IPropertySortingStrategy[] { new EntryOrderSortingStrategy() };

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
            string selectedFixedId = selectedEntry?.FixedId ?? "";
            bool selectedWasMissing = selectedEntry?.IsMissing ?? false;

            try
            {
                model = PropertyDatabaseOverviewModelBuilder.Build(database, provider);
                selectedEntry = FindRefreshedSelection(
                    model,
                    selectedAsset,
                    selectedFixedId,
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
            providerFilterContainer.parent.style.display = DisplayStyle.None;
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
            {
                providerFilterContainer.Add(controls);
                providerFilterContainer.parent.style.display = DisplayStyle.Flex;
            }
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

        private void OnDeveloperSelectionChanged(string fixedId, bool selected)
        {
            if (!developerMode || string.IsNullOrWhiteSpace(fixedId))
                return;

            if (selected)
                developerSelection.Add(fixedId);
            else
                developerSelection.Remove(fixedId);

            overviewView?.SetDeveloperSelection(developerSelection);
            UpdateDeveloperControls();
        }

        private void SelectVisibleForPurge()
        {
            if (!developerMode || overviewView == null)
                return;

            IReadOnlyCollection<string> visible = overviewView.GetVisiblePurgeableFixedIds();
            foreach (string fixedId in visible)
                developerSelection.Add(fixedId);

            overviewView.SetDeveloperSelection(developerSelection);
            UpdateDeveloperControls();
        }

        private void TryPurgeValues(IEnumerable<string> fixedIds)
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

            string[] requestedValues = fixedIds?
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct()
                .OrderBy(value => value)
                .ToArray() ?? Array.Empty<string>();
            if (requestedValues.Length == 0)
            {
                ShowStatus("Select at least one valid FixedId to purge.", true);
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
                    "Purge Property Assets",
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
            string selectedFixedId,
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
                    entry.FixedId == selectedFixedId)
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
                return new EntryOrderSortingStrategy();
            for (int i = 0; i < strategies.Count; i++)
                if (strategies[i].Id == requestedId) return strategies[i];
            for (int i = 0; i < strategies.Count; i++)
                if (strategies[i].Id == fallbackId) return strategies[i];
            return strategies[0];
        }
    }
}
