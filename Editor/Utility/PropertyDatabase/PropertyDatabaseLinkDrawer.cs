using System;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace JackyUtility
{
    /// <summary>
    /// Draws a PropertyDatabaseLinkAttribute field as its enum selector plus an editor-only,
    /// clickable link to the Property SO resolved from either a registered Database
    /// or a sibling direct Database field.
    /// </summary>
    [CustomPropertyDrawer(typeof(PropertyDatabaseLinkAttribute))]
    public sealed class PropertyDatabaseLinkDrawer : PropertyDrawer
    {
        private const float ColumnGap = 4f;
        private const float MinimumLinkWidth = 140f;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            if (IsCollection(property))
                return CreateList(property, label).GetHeight();

            return EditorGUIUtility.singleLineHeight;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            if (IsCollection(property))
            {
                CreateList(property, label).DoList(position);
            }
            else
            {
                DrawEnumRow(position, property, label);
            }

            EditorGUI.EndProperty();
        }

        private ReorderableList CreateList(SerializedProperty property, GUIContent label)
        {
            ReorderableList list = new(property.serializedObject, property, true, true, true, true)
            {
                elementHeight = EditorGUIUtility.singleLineHeight + 4f,
            };

            list.drawHeaderCallback = rect => EditorGUI.LabelField(rect, label);
            list.drawElementCallback = (rect, index, _, _) =>
            {
                rect.y += 2f;
                rect.height = EditorGUIUtility.singleLineHeight;
                DrawEnumRow(rect, property.GetArrayElementAtIndex(index), GUIContent.none);
            };

            return list;
        }

        private void DrawEnumRow(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.Enum)
            {
                EditorGUI.PropertyField(position, property, label, true);
                return;
            }

            Rect contentRect = string.IsNullOrEmpty(label.text)
                ? position
                : EditorGUI.PrefixLabel(position, label);
            Rect enumRect = contentRect;
            Rect linkRect = contentRect;

            float linkWidth = Mathf.Min(
                MinimumLinkWidth,
                Mathf.Max(60f, contentRect.width * 0.5f));
            linkWidth = Mathf.Min(linkWidth, contentRect.width);
            linkRect.width = linkWidth;
            linkRect.x = contentRect.xMax - linkWidth;
            enumRect.width = Mathf.Max(0f, linkRect.xMin - contentRect.xMin - ColumnGap);

            PropertyDatabaseLinkAttribute link = (PropertyDatabaseLinkAttribute)attribute;
            if (property.intValue == 0)
            {
                EditorGUI.PropertyField(enumRect, property, GUIContent.none);
                EditorGUI.LabelField(linkRect, "None", EditorStyles.miniLabel);
                return;
            }

            PropertyDatabaseLinkResolution resolution = ResolveLink(link, property);

            if (resolution.Status == PropertyDatabaseLinkStatus.DuplicateEntries
                && IsDoubleClick(enumRect))
            {
                ShowCandidateMenu(resolution.Candidates);
                Event.current.Use();
                return;
            }

            EditorGUI.PropertyField(enumRect, property, GUIContent.none);
            DrawLinkControl(linkRect, resolution, link.DatabaseType);
        }

        private static PropertyDatabaseLinkResolution ResolveLink(
            PropertyDatabaseLinkAttribute link,
            SerializedProperty property)
        {
            if (string.IsNullOrWhiteSpace(link.DatabaseFieldName))
                return PropertyDatabaseLinkResolver.Resolve(link.DatabaseType, property.intValue);

            SerializedProperty databaseField = property.serializedObject.FindProperty(link.DatabaseFieldName);
            ScriptableObject database = databaseField != null
                ? databaseField.objectReferenceValue as ScriptableObject
                : null;
            return PropertyDatabaseLinkResolver.Resolve(database, property.intValue);
        }

        private static void DrawLinkControl(
            Rect position,
            PropertyDatabaseLinkResolution resolution,
            Type databaseType)
        {
            switch (resolution.Status)
            {
                case PropertyDatabaseLinkStatus.Resolved:
                    DrawVirtualObjectLink(position, resolution.Candidates[0]);
                    return;

                case PropertyDatabaseLinkStatus.DuplicateEntries:
                    if (GUI.Button(position, $"! {resolution.Candidates.Count} matching SOs"))
                        ShowCandidateMenu(resolution.Candidates);
                    return;

                case PropertyDatabaseLinkStatus.EntryMissing:
                    DrawStatus(position, "Missing Property SO", MessageType.Warning);
                    return;

                case PropertyDatabaseLinkStatus.DatabaseNotRegistered:
                    DrawStatus(position, $"{databaseType.Name} not registered", MessageType.Error);
                    return;

                case PropertyDatabaseLinkStatus.DatabaseRegistrationAmbiguous:
                    DrawStatus(position, $"{resolution.Candidates.Count} registered databases", MessageType.Error);
                    return;

                case PropertyDatabaseLinkStatus.EntriesUnavailable:
                    DrawStatus(position, "Database entries unavailable", MessageType.Error);
                    return;

                case PropertyDatabaseLinkStatus.DatabaseReferenceMissing:
                    DrawStatus(position, "Database reference missing", MessageType.Error);
                    return;

                default:
                    DrawStatus(position, "Invalid Database type", MessageType.Error);
                    return;
            }
        }

        private static void DrawVirtualObjectLink(Rect position, ScriptableObject propertySO)
        {
            GUIContent content = new(propertySO.name, AssetDatabase.GetAssetPath(propertySO));
            if (!GUI.Button(position, content, EditorStyles.objectField))
                return;

            if (Event.current.clickCount >= 2)
            {
                Selection.activeObject = propertySO;
                AssetDatabase.OpenAsset(propertySO);
            }
            else
            {
                EditorGUIUtility.PingObject(propertySO);
            }
        }

        private static void ShowCandidateMenu(System.Collections.Generic.IReadOnlyList<ScriptableObject> candidates)
        {
            GenericMenu menu = new();
            for (int index = 0; index < candidates.Count; index++)
            {
                ScriptableObject candidate = candidates[index];
                if (candidate == null)
                    continue;

                string path = AssetDatabase.GetAssetPath(candidate);
                menu.AddItem(
                    new GUIContent($"{candidate.name} ({path})"),
                    false,
                    () =>
                    {
                        EditorGUIUtility.PingObject(candidate);
                    });
            }

            menu.ShowAsContext();
        }

        private static void DrawStatus(Rect position, string message, MessageType messageType)
        {
            string prefix = messageType == MessageType.Error ? "!" : "?";
            GUI.Label(position, $"{prefix} {message}", EditorStyles.miniLabel);
        }

        private static bool IsCollection(SerializedProperty property)
        {
            return property.isArray && property.propertyType != SerializedPropertyType.String;
        }

        private static bool IsDoubleClick(Rect rect)
        {
            Event current = Event.current;
            return current.type == EventType.MouseDown
                   && current.button == 0
                   && current.clickCount >= 2
                   && rect.Contains(current.mousePosition);
        }
    }
}
