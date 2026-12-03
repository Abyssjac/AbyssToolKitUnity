using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace JackyUtility
{
    [CustomPropertyDrawer(typeof(PropertyDatabaseLinkAttribute))]
    public sealed class PropertyDatabaseLinkDrawer : PropertyDrawer
    {
        private static float RowHeight => EditorGUIUtility.singleLineHeight + 2;
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) =>
            IsCollection(property) && property.isExpanded ? RowHeight * (property.arraySize + 2) : RowHeight;
        private static bool IsCollection(SerializedProperty property) => property.isArray && property.propertyType != SerializedPropertyType.String;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            var link = (PropertyDatabaseLinkAttribute)attribute;
            if (!IsCollection(property)) DrawPicker(position, property, label, link, null, -1, false);
            else
            {
                var row = position; row.height = EditorGUIUtility.singleLineHeight;
                property.isExpanded = EditorGUI.Foldout(row, property.isExpanded, new GUIContent(label.text + " (" + property.arraySize + ")", label.tooltip), true);
                if (property.isExpanded)
                {
                    for (int i = 0; i < property.arraySize; i++)
                    {
                        row.y += RowHeight;
                        var picker = row; picker.width -= 27;
                        DrawPicker(picker, property.GetArrayElementAtIndex(i), GUIContent.none, link, property, i, false);
                        if (GUI.Button(new Rect(row.xMax - 24, row.y, 24, row.height), "−"))
                        { property.DeleteArrayElementAtIndex(i); break; }
                    }
                    row.y = position.y + RowHeight * (property.arraySize + 1);
                    DrawPicker(row, property, GUIContent.none, link, property, -1, true);
                }
            }
            EditorGUI.EndProperty();
        }

        private void DrawPicker(Rect position, SerializedProperty property, GUIContent label, PropertyDatabaseLinkAttribute link, SerializedProperty collection, int index, bool adding)
        {
            if (!adding && property.propertyType != SerializedPropertyType.String)
            { EditorGUI.LabelField(position, label.text, "Fixed-ID selector requires a string"); return; }
            string error = null;
            ScriptableObject database;
            if (!string.IsNullOrEmpty(link.DatabaseFieldName))
            {
                string path = (collection ?? property).propertyPath;
                int dot = path.LastIndexOf('.');
                var field = dot >= 0 ? property.serializedObject.FindProperty(path.Substring(0, dot + 1) + link.DatabaseFieldName) : null;
                field ??= property.serializedObject.FindProperty(link.DatabaseFieldName);
                database = field?.objectReferenceValue as DatabaseBase;
                if (database == null) error = "Database reference missing";
            }
            else database = PropertyDatabaseLinkResolver.ResolveDatabase(link.DatabaseType, out error);
            var entries = PropertyDatabaseLinkResolver.Entries(database);
            string id = adding ? "" : property.stringValue;
            var matches = entries.Where(e => e.FixedId == id).ToArray();
            var selected = !string.IsNullOrEmpty(id) && matches.Length == 1 ? matches[0] : null;
            var used = new HashSet<string>(StringComparer.Ordinal);
            if (!link.AllowDuplicates && collection != null)
                foreach (var target in property.serializedObject.targetObjects)
                {
                    var array = new SerializedObject(target).FindProperty(collection.propertyPath);
                    for (int i = 0; array != null && i < array.arraySize; i++)
                        if (i != index) used.Add(array.GetArrayElementAtIndex(i).stringValue);
                }
            string text = adding ? "+ Add" : property.hasMultipleDifferentValues ? "—" : string.IsNullOrEmpty(id) ? "None" :
                matches.Length > 1 ? "Duplicate ID: " + id : selected != null ? selected.DisplayLabel : "Missing: " + id;
            if (!adding && !string.IsNullOrEmpty(id) && used.Contains(id)) text = "Duplicate: " + text;
            Rect content = label == GUIContent.none ? position : EditorGUI.PrefixLabel(position, label);
            Rect button = content;
            if (link.ShowAssetLink && !adding) button.width = Mathf.Max(20, content.width - 28);
            string tooltip = error ?? (selected != null ? selected.StringKey + "\n" + id : id);
            if (EditorGUI.DropdownButton(button, new GUIContent(text, tooltip), FocusType.Keyboard))
            {
                if (error != null) { var menu = new GenericMenu(); menu.AddDisabledItem(new GUIContent(error)); menu.ShowAsContext(); }
                else
                {
                    var targets = property.serializedObject.targetObjects;
                    string fieldPath = adding ? collection.propertyPath : property.propertyPath;
                    string arrayPath = collection?.propertyPath;
                    new EntryDropdown(entries, used, link, adding, chosen => ApplySelection(targets, fieldPath, arrayPath, index, adding, link.AllowDuplicates, chosen)).Show(button);
                }
            }
            if (link.ShowAssetLink && !adding)
            {
                var ping = new Rect(content.xMax - 24, content.y, 24, content.height);
                using (new EditorGUI.DisabledScope(selected == null))
                    if (GUI.Button(ping, "↗")) { EditorGUIUtility.PingObject(selected); Selection.activeObject = selected; }
            }
        }

        internal static void ApplySelection(UnityEngine.Object[] targets, string fieldPath, string arrayPath, int index, bool adding, bool duplicatesAllowed, string chosen)
        {
            if (adding && string.IsNullOrEmpty(chosen)) return;
            foreach (var target in targets)
            {
                var so = new SerializedObject(target); so.Update();
                var array = arrayPath == null ? null : so.FindProperty(arrayPath);
                if (!duplicatesAllowed && array != null && !string.IsNullOrEmpty(chosen))
                {
                    bool conflict = false;
                    for (int i = 0; i < array.arraySize; i++)
                        if (i != index && array.GetArrayElementAtIndex(i).stringValue == chosen) { conflict = true; break; }
                    if (conflict) continue;
                }
                if (adding)
                {
                    if (array == null) continue;
                    array.arraySize++;
                    array.GetArrayElementAtIndex(array.arraySize - 1).stringValue = chosen;
                }
                else
                {
                    var field = so.FindProperty(fieldPath);
                    if (field == null || field.propertyType != SerializedPropertyType.String) continue;
                    field.stringValue = chosen;
                }
                so.ApplyModifiedProperties();
            }
        }

        private sealed class EntryDropdown : AdvancedDropdown
        {
            private readonly List<PropertyEntry> entries;
            private readonly HashSet<string> used;
            private readonly PropertyDatabaseLinkAttribute link;
            private readonly bool adding;
            private readonly Action<string> chosen;
            public EntryDropdown(List<PropertyEntry> entries, HashSet<string> used, PropertyDatabaseLinkAttribute link, bool adding, Action<string> chosen) : base(new AdvancedDropdownState())
            { this.entries = entries; this.used = used; this.link = link; this.adding = adding; this.chosen = chosen; minimumSize = new Vector2(330, 280); }
            protected override AdvancedDropdownItem BuildRoot()
            {
                var root = new AdvancedDropdownItem(link.PickerTitle);
                if (!adding) root.AddChild(new EntryItem("None", ""));
                var duplicates = new HashSet<string>(entries.GroupBy(e => e.FixedId).Where(g => g.Count() > 1).Select(g => g.Key));
                foreach (var entry in entries.OrderBy(e => e.DisplayLabel, StringComparer.OrdinalIgnoreCase))
                {
                    bool invalid = string.IsNullOrWhiteSpace(entry.FixedId) || duplicates.Contains(entry.FixedId);
                    string name = entry.DisplayLabel;
                    if (name != entry.StringKey) name += "  (" + entry.StringKey + ")";
                    else if (link.ShowAssetLink) name += "  (" + entry.name + ")";
                    if (used.Contains(entry.FixedId)) name += "  [selected]";
                    root.AddChild(new EntryItem(invalid ? "! " + name : name, entry.FixedId) { enabled = !invalid && !used.Contains(entry.FixedId) });
                }
                return root;
            }
            protected override void ItemSelected(AdvancedDropdownItem item)
            { if (item.enabled && item is EntryItem entry) chosen(entry.FixedId); }

            // Unity rebuilds numeric menu IDs during ReloadData. Carry identity with the item itself.
            private sealed class EntryItem : AdvancedDropdownItem
            {
                public string FixedId { get; }
                public EntryItem(string name, string fixedId) : base(name) { FixedId = fixedId; }
            }
        }
    }
}
