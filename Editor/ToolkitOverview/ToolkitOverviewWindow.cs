using System;
using System.Collections.Generic;
using System.Linq;
using JackyUtility;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Module = Abyss.Toolkit.Editor.ToolkitModuleProperty;
using Catalog = Abyss.Toolkit.Editor.ToolkitModuleDatabase;

namespace Abyss.Toolkit.Editor
{
    public sealed class ToolkitOverviewWindow : EditorWindow
    {
        [SerializeField] string selectedId, query = "", category = "All";
        [SerializeField] bool graphMode, relatedOnly, reading;
        DocumentationView reader;
        [SerializeField] TextAsset readingPage;
        ToolbarToggle docsTab;
        string health;
        readonly List<string> issues = new();
        Catalog db;
        List<Module> modules;
        ScrollView list, info;
        ModuleGraph graph;
        ToolbarToggle modulesTab, graphTab, related;
        ToolbarButton reset, fit;
        VisualElement body;
        readonly Dictionary<string, string[]> missing = new();
        Module Selected => db.GetById(selectedId);

        [MenuItem("AbyssTools/Overview", priority = 1)]
        public static void Open() => GetWindow<ToolkitOverviewWindow>("Toolkit Overview");

        public void CreateGUI()
        {
            minSize = new Vector2(900, 460);
            var root = rootVisualElement;
            root.Clear();
            db = AssetDatabase.LoadAssetAtPath<Catalog>(Catalog.Path);
            if (!db)
            {
                root.Add(new HelpBox("Missing " + Catalog.Path, HelpBoxMessageType.Error));
                return;
            }
            modules = db.Entries.Where(m => m).OrderBy(m => m.category).ThenBy(m => m.StringKey).ToList();
            if (!Selected) selectedId = modules.FirstOrDefault()?.FixedId;
            Discover();
            issues.Clear();
            health = ToolkitDocumentation.Validate(db, issues);
            var bar = new Toolbar();
            root.Add(bar);
            modulesTab = new ToolbarToggle { text = "Modules" };
            graphTab = new ToolbarToggle { text = "Dependency Graph" };
            modulesTab.RegisterValueChangedCallback(_ => SetMode(false));
            graphTab.RegisterValueChangedCallback(_ => SetMode(true));
            bar.Add(modulesTab);
            bar.Add(graphTab);
            docsTab = new ToolbarToggle { text = "Documentation" };
            docsTab.RegisterValueChangedCallback(_ => OpenPage(Selected ? ToolkitDocumentation.Page(Selected) : null));
            bar.Add(docsTab);
            bar.Add(new ToolbarSpacer { flex = true });
            related = new ToolbarToggle { text = "Related only", value = relatedOnly };
            related.RegisterValueChangedCallback(e => { relatedOnly = e.newValue; Render(); graph.Fit(); });
            bar.Add(related);
            bar.Add(fit = new ToolbarButton(() => graph.Fit()) { text = "Fit" });
            bar.Add(reset = new ToolbarButton(() => graph.ResetLayout()) { text = "Reset layout" });
            bar.Add(new ToolbarButton(CreateGUI) { text = "Refresh" });
            bar.Add(new ToolbarButton(() =>
            {
                CreateGUI();
                EditorUtility.DisplayDialog("Documentation", health + "\n\n" + string.Join("\n", issues), "OK");
            }) { text = "Validate", tooltip = "Validate Documentation" });
            var edit = new ToolbarButton(() => PropertySOManagerWindow.SelectGeneratedDatabase(db, false))
                { text = "Manage Data", tooltip = "Edit the catalog in a local or embedded package" };
            edit.SetEnabled(Catalog.CanEdit);
            bar.Add(edit);
            body = new VisualElement { style = { flexGrow = 1, flexDirection = FlexDirection.Row } };
            root.Add(body);
            var side = new VisualElement { style = { width = 196, flexShrink = 0, paddingTop = 6, paddingLeft = 5, paddingRight = 5 } };
            var search = new ToolbarSearchField { value = query, style = { width = 180 } };
            search.RegisterValueChangedCallback(e => { query = e.newValue; Render(); if (graphMode) graph.Fit(); });
            side.Add(search);
            var choices = new List<string> { "All" };
            choices.AddRange(modules.Select(m => m.category).Where(c => !string.IsNullOrEmpty(c)).Distinct());
            if (!choices.Contains(category)) category = "All";
            var filter = new DropdownField(choices, choices.IndexOf(category));
            filter.RegisterValueChangedCallback(e => { category = e.newValue; Render(); if (graphMode) graph.Fit(); });
            side.Add(filter);
            list = new ScrollView();
            side.Add(list);
            body.Add(side);
            graph = new ModuleGraph(m => { selectedId = m.FixedId; Render(); }, m => { selectedId = m.FixedId; SetMode(false); });
            body.Add(graph);
            info = new ScrollView { style = { paddingTop = 10, paddingLeft = 12, paddingRight = 10, flexShrink = 0 } };
            body.Add(info);
            reader = new DocumentationView(OpenPage);
            body.Add(reader);
            root.Add(new Label(health) { tooltip = string.Join("\n", issues), style = { marginLeft = 8, marginBottom = 3 } });
            SetMode(graphMode, reading);
        }

        void OpenPage(TextAsset page, string anchor = "")
        {
            var match = modules.FirstOrDefault(m => m.documentation == page && page);
            if (match) selectedId = match.FixedId;
            readingPage = page;
            SetMode(false, true, anchor);
        }

        void Discover()
        {
            missing.Clear();
            var folders = modules.SelectMany(m => m.folders).Where(f => f).Select(f => AssetDatabase.GetAssetPath(f)).ToHashSet();
            var paths = new List<string>();
            foreach (var root in new[] { "Runtime", "Editor", "Others" })
            foreach (var dir in AssetDatabase.GetSubFolders(Catalog.Root + root))
            {
                var name = System.IO.Path.GetFileName(dir);
                if (name == "Shared") continue;
                if (name == "Utility" || name == "MovementEssential") paths.AddRange(AssetDatabase.GetSubFolders(dir));
                else paths.Add(dir);
            }
            foreach (var group in paths.Where(p => !folders.Contains(p)).GroupBy(p => System.IO.Path.GetFileName(p)))
                missing.Add(group.Key, group.ToArray());
        }

        void SetMode(bool value, bool docs = false, string anchor = "")
        {
            reading = docs;
            reader.style.display = docs ? DisplayStyle.Flex : DisplayStyle.None;
            info.style.display = docs ? DisplayStyle.None : DisplayStyle.Flex;
            docsTab.SetValueWithoutNotify(docs);
            graphMode = value;
            modulesTab.SetValueWithoutNotify(!value && !docs);
            graphTab.SetValueWithoutNotify(value);
            graph.style.display = related.style.display = fit.style.display = reset.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
            info.style.width = value ? 240 : StyleKeyword.Auto;
            info.style.flexGrow = value ? 0 : 1;
            Render(anchor);
        }

        void SelectModule(Module m)
        {
            selectedId = m.FixedId;
            if (reading) readingPage = ToolkitDocumentation.Page(m);
            Render();
            info.scrollOffset = Vector2.zero;
            if (graphMode)
            {
                if (relatedOnly) graph.Fit();
                else graph.FocusNode(m);
            }
        }

        static Label Heading(string text) => new Label(text)
        {
            style = { marginTop = 12, marginBottom = 5, unityFontStyleAndWeight = FontStyle.Bold,
                color = new Color(.38f, .72f, .8f), whiteSpace = WhiteSpace.Normal }
        };

        static Button Link(string text, Action action) => new Button(action)
        {
            text = text, style = { unityTextAlign = TextAnchor.MiddleLeft, paddingLeft = 8, minHeight = 23, whiteSpace = WhiteSpace.Normal }
        };

        static void Locate(UnityEngine.Object asset)
        {
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        void Render(string anchor = "")
        {
            list.Clear();
            info.Clear();
            if (reading)
            {
                list.Add(Heading("Guides"));
                foreach (var name in new[] { "GettingStarted", "Architecture" })
                    list.Add(Link(name, () => OpenPage(ToolkitDocumentation.Find(ToolkitDocumentation.Human + name + ".md"))));
            }
            var visible = modules.Where(m => (category == "All" || category == m.category)
                && (string.IsNullOrWhiteSpace(query) || (m.StringKey + " " + m.description).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            foreach (var group in visible.GroupBy(m => m.category))
            {
                list.Add(Heading(group.Key));
                foreach (var m in group)
                {
                    var item = Link(m.StringKey, () => SelectModule(m));
                    if (m == Selected && (!reading || readingPage == m.documentation))
                        item.style.backgroundColor = new Color(.13f,.39f,.45f);
                    list.Add(item);
                }
            }
            if (missing.Count > 0) list.Add(Heading("Unregistered folders"));
            foreach (var pair in missing)
            {
                var button = Link("+ " + pair.Key, () =>
                {
                    var created = db.CreateModule(pair.Key, pair.Value);
                    selectedId = created.FixedId;
                    Locate(created);
                    CreateGUI();
                });
                button.tooltip = string.Join("\n", pair.Value);
                button.SetEnabled(Catalog.CanEdit && modules.All(m => m.StringKey != pair.Key));
                list.Add(button);
            }
            var current = Selected;
            if (!current) return;
            if (reading) { reader.Show(readingPage ? readingPage : ToolkitDocumentation.Page(current), anchor); return; }
            var reverse = modules.Where(m => m.dependencies.Contains(selectedId) || m.optionalDependencies.Contains(selectedId)).ToList();
            if (graphMode)
            {
                if (relatedOnly)
                    visible = modules.Where(m => m == current || reverse.Contains(m) || current.dependencies.Contains(m.FixedId)
                        || current.optionalDependencies.Contains(m.FixedId)).ToList();
                graph.Show(visible, current);
            }
            info.Add(new Label(current.StringKey) { style = { fontSize = 19, unityFontStyleAndWeight = FontStyle.Bold, whiteSpace = WhiteSpace.Normal } });
            info.Add(new Label(current.description) { style = { whiteSpace = WhiteSpace.Normal, marginTop = 6 } });
            info.Add(Link("View Documentation →", () => OpenPage(ToolkitDocumentation.Page(current))));
            if (ToolkitDocumentation.CanCreate(current))
                info.Add(Link("Create / link missing guides", () =>
                {
                    ToolkitDocumentation.CreateMissing(current);
                    CreateGUI();
                }));
            info.Add(Heading("Getting started"));
            info.Add(new Label(current.usage) { style = { whiteSpace = WhiteSpace.Normal } });
            foreach (var path in current.menuPaths)
                info.Add(Link("Open   " + path.Split('/').Last(), () => EditorApplication.ExecuteMenuItem(path)));
            ShowLinks("Dependencies", current.dependencies);
            ShowLinks("Optional", current.optionalDependencies);
            ShowLinks("Used by", reverse.Select(m => m.FixedId));
            info.Add(Heading("Folders & assets"));
            foreach (var asset in current.folders.Cast<UnityEngine.Object>().Concat(current.mainAssets))
            {
                if (!asset) { info.Add(new HelpBox("Missing folder or asset", HelpBoxMessageType.Warning)); continue; }
                string path = AssetDatabase.GetAssetPath(asset).Replace(Catalog.Root, "");
                info.Add(Link(path, () => Locate(asset)));
            }
            info.Add(Link("Locate module property", () => Locate(current)));
        }

        void ShowLinks(string title, IEnumerable<string> ids)
        {
            info.Add(Heading(title));
            if (!ids.Any()) info.Add(new Label("—"));
            foreach (var id in ids)
            {
                var module = db.GetById(id);
                if (module) info.Add(Link(module.StringKey, () => SelectModule(module)));
                else info.Add(new HelpBox("Missing module " + id, HelpBoxMessageType.Warning));
            }
        }
    }
}
