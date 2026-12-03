using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Abyss.Audio;
using JackyUtility;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Abyss.PropertyDatabase.Tests
{
    public sealed class SelectorFixture : ScriptableObject { public List<string> ids = new(); }
    public sealed class SelectorLabelFixture : PropertyEntry { public override string DisplayLabel => "Friendly tag"; }
    public sealed class PropertySelectorTests
    {
        private SelectorFixture fixture;
        [SetUp] public void Setup() => fixture = ScriptableObject.CreateInstance<SelectorFixture>();
        [TearDown] public void Cleanup() => UnityEngine.Object.DestroyImmediate(fixture);
        private void Select(string fieldPath, int index, bool adding, string id) => typeof(PropertyDatabaseLinkDrawer)
            .GetMethod("ApplySelection", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { new UnityEngine.Object[] { fixture }, fieldPath, "ids", index, adding, false, id });

        [Test] public void UniqueSelectionPreventsDuplicateAddsAndReplacements()
        {
            Select("ids", -1, true, "first"); Select("ids", -1, true, "second"); Select("ids", -1, true, "first");
            CollectionAssert.AreEqual(new[] { "first", "second" }, fixture.ids);
            Select("ids.Array.data[1]", 1, false, "first");
            CollectionAssert.AreEqual(new[] { "first", "second" }, fixture.ids);
        }
        [Test] public void EditingAnotherRowRetainsAnUnresolvedId()
        {
            fixture.ids.Add("missing.target"); Select("ids", -1, true, "valid.target");
            Select("ids.Array.data[1]", 1, false, "renamed.target");
            CollectionAssert.AreEqual(new[] { "missing.target", "renamed.target" }, fixture.ids);
        }
        [Test] public void PickerUsesFriendlyLabelsAndDisablesAlreadySelectedIds()
        {
            var entry = ScriptableObject.CreateInstance<SelectorLabelFixture>();
            try
            {
                entry.name = "InternalAssetFileName"; PropertyIdentityEditorService.Initialize(entry, "tag.key");
                var link = new PropertyDatabaseLinkAttribute(typeof(MusicDatabase)) { AllowDuplicates = false, ShowAssetLink = false, PickerTitle = "Tags" };
                Assert.IsTrue(link.applyToCollection);
                var dropdownType = typeof(PropertyDatabaseLinkDrawer).GetNestedType("EntryDropdown", BindingFlags.NonPublic);
                var dropdown = Activator.CreateInstance(dropdownType, new object[] { new List<PropertyEntry> { entry }, new HashSet<string> { entry.FixedId }, link, true, (Action<string>)(_ => { }) });
                var root = (AdvancedDropdownItem)dropdownType.GetMethod("BuildRoot", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(dropdown, null);
                var option = root.childList.Single();
                StringAssert.Contains("Friendly tag", option.name); StringAssert.Contains("tag.key", option.name);
                StringAssert.DoesNotContain("InternalAssetFileName", option.name); Assert.IsFalse(option.enabled);
            }
            finally { UnityEngine.Object.DestroyImmediate(entry); }
        }

        private static readonly BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static AdvancedDropdownItem[] Children(AdvancedDropdownItem item)
        {
            var property = typeof(AdvancedDropdownItem).GetProperty("childList") ?? typeof(AdvancedDropdownItem).GetProperty("children");
            return ((System.Collections.IEnumerable)property.GetValue(item)).Cast<AdvancedDropdownItem>().ToArray();
        }
        private static object Dropdown(PropertyEntry entry, bool adding, Action<string> chosen)
        {
            var type = typeof(PropertyDatabaseLinkDrawer).GetNestedType("EntryDropdown", BindingFlags.NonPublic);
            return Activator.CreateInstance(type, new object[] { new List<PropertyEntry> { entry }, new HashSet<string>(),
                new PropertyDatabaseLinkAttribute(typeof(MusicDatabase)) { AllowDuplicates = false }, adding, chosen });
        }
        private static object Reload(object dropdown, out AdvancedDropdownItem root)
        {
            var sourceType = typeof(AdvancedDropdown).Assembly.GetType("UnityEditor.IMGUI.Controls.CallbackDataSource");
            Func<AdvancedDropdownItem> build = () => (AdvancedDropdownItem)dropdown.GetType().GetMethod("BuildRoot", InstanceFlags).Invoke(dropdown, null);
            var source = Activator.CreateInstance(sourceType, InstanceFlags, null, new object[] { build }, null);
            sourceType.BaseType.GetMethod("ReloadData", InstanceFlags).Invoke(source, null);
            root = (AdvancedDropdownItem)sourceType.BaseType.GetProperty("mainTree", InstanceFlags).GetValue(source);
            return source;
        }
        private static void Pick(object dropdown, AdvancedDropdownItem item) =>
            dropdown.GetType().GetMethod("ItemSelected", InstanceFlags).Invoke(dropdown, new object[] { item });

        [Test] public void PickingAfterUnityReloadAddsTheFixedId()
        {
            var entry = ScriptableObject.CreateInstance<SelectorLabelFixture>();
            try
            {
                PropertyIdentityEditorService.Initialize(entry, "reload.tag");
                var dropdown = Dropdown(entry, true, id => Select("ids", -1, true, id));
                Reload(dropdown, out var root);
                var option = Children(root).Single();
                // A renumbered presentation ID must never affect the stored identity.
                option.id = 987654321;
                Pick(dropdown, option);
                CollectionAssert.AreEqual(new[] { entry.FixedId }, fixture.ids);
            }
            finally { UnityEngine.Object.DestroyImmediate(entry); }
        }
        [Test] public void PickingFromUnitySearchResultsAddsTheFixedId()
        {
            var entry = ScriptableObject.CreateInstance<SelectorLabelFixture>();
            try
            {
                PropertyIdentityEditorService.Initialize(entry, "search.tag");
                var dropdown = Dropdown(entry, true, id => Select("ids", -1, true, id));
                var source = Reload(dropdown, out var root);
                source.GetType().BaseType.GetMethod("RebuildSearch", InstanceFlags).Invoke(source, new object[] { "Friendly", root });
                var results = (AdvancedDropdownItem)source.GetType().BaseType.GetProperty("searchTree", InstanceFlags).GetValue(source);
                Pick(dropdown, Children(results).Single());
                CollectionAssert.AreEqual(new[] { entry.FixedId }, fixture.ids);
            }
            finally { UnityEngine.Object.DestroyImmediate(entry); }
        }
        [Test] public void NoneStillClearsSelectionAfterUnityReload()
        {
            var entry = ScriptableObject.CreateInstance<SelectorLabelFixture>();
            try
            {
                PropertyIdentityEditorService.Initialize(entry, "clear.tag"); fixture.ids.Add(entry.FixedId);
                var dropdown = Dropdown(entry, false, id => Select("ids.Array.data[0]", 0, false, id));
                Reload(dropdown, out var root);
                Pick(dropdown, Children(root).Single(item => item.name == "None"));
                Assert.AreEqual("", fixture.ids.Single());
            }
            finally { UnityEngine.Object.DestroyImmediate(entry); }
        }
    }
}
