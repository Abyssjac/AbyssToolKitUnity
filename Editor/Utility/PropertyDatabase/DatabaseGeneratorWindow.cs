using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace JackyUtility
{
    /// <summary>
    /// Generates a stable enum key, matching Property, and Database script set
    /// for the EnumStringKeyed database system.
    /// </summary>
    public class DatabaseGeneratorWindow : EditorWindow
    {
        private static readonly string[] EnumStorageNames = { "int", "byte" };

        private string _enumName = "Key_NewPP";
        private string _propertyClassName = "NewProperty";
        private string _databaseClassName = "NewDatabase";
        private string _outputFolder = "Assets/NewToolKit";
        private int _enumStorageIndex;
        private Vector2 _scroll;
        private GUIStyle _previewStyle;

        [MenuItem("AbyssTools/DBManagement/Database Generator")]
        public static void ShowWindow() =>
            GetWindow<DatabaseGeneratorWindow>("Database Generator").Show();

        private void OnGUI()
        {
            _previewStyle = _previewStyle ?? new GUIStyle(EditorStyles.helpBox)
            {
                fontSize = 11,
                wordWrap = false,
                richText = false,
                fontStyle = FontStyle.Normal,
            };

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Database Generator", EditorStyles.boldLabel);
            DrawSeparator();

            _enumName = EditorGUILayout.TextField("Enum Name", _enumName);
            _propertyClassName = EditorGUILayout.TextField("Property Class", _propertyClassName);
            _databaseClassName = EditorGUILayout.TextField("Database Class", _databaseClassName);
            _enumStorageIndex = EditorGUILayout.Popup("Enum Storage", _enumStorageIndex, EnumStorageNames);
            _outputFolder = EditorGUILayout.TextField("Output Folder", _outputFolder);

            EditorGUILayout.HelpBox(
                "int is the recommended default. Use byte only when a compact network/storage key is required (maximum 255 IDs).",
                MessageType.Info);

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Files that will be created:", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"  {_outputFolder}/{_enumName}.cs", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"  {_outputFolder}/{_propertyClassName}.cs", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"  {_outputFolder}/{_databaseClassName}.cs", EditorStyles.miniLabel);

            DrawSeparator();
            DrawPreview(_enumName + ".cs", BuildEnumSource());
            DrawPreview(_propertyClassName + ".cs", BuildPropertySource());
            DrawPreview(_databaseClassName + ".cs", BuildDatabaseSource());
            DrawSeparator();

            string warning;
            bool valid = IsInputValid(out warning);
            if (!valid)
                EditorGUILayout.HelpBox(warning, MessageType.Warning);

            using (new EditorGUI.DisabledScope(!valid))
            {
                if (GUILayout.Button("Generate Files", GUILayout.Height(30)))
                    GenerateFiles();
            }

            EditorGUILayout.Space(6);
            EditorGUILayout.EndScrollView();
        }

        private void DrawPreview(string fileName, string source)
        {
            EditorGUILayout.LabelField("Preview  --  " + fileName, EditorStyles.boldLabel);
            EditorGUILayout.TextArea(source, _previewStyle, GUILayout.ExpandHeight(false));
            EditorGUILayout.Space(4);
        }

        private bool IsInputValid(out string warning)
        {
            if (string.IsNullOrWhiteSpace(_enumName))
            { warning = "Enum Name cannot be empty."; return false; }

            if (string.IsNullOrWhiteSpace(_propertyClassName))
            { warning = "Property Class cannot be empty."; return false; }

            if (string.IsNullOrWhiteSpace(_databaseClassName))
            { warning = "Database Class cannot be empty."; return false; }

            if (string.IsNullOrWhiteSpace(_outputFolder))
            { warning = "Output Folder cannot be empty."; return false; }

            if (!IsValidIdentifier(_enumName))
            { warning = $"'{_enumName}' is not a valid C# identifier."; return false; }

            if (!IsValidIdentifier(_propertyClassName))
            { warning = $"'{_propertyClassName}' is not a valid C# identifier."; return false; }

            if (!IsValidIdentifier(_databaseClassName))
            { warning = $"'{_databaseClassName}' is not a valid C# identifier."; return false; }

            string propertyFamily;
            if (!TryGetFamilyName(_propertyClassName, "Property", out propertyFamily))
            { warning = "Property Class must use the '<Family>Property' form."; return false; }

            string databaseFamily;
            if (!TryGetFamilyName(_databaseClassName, "Database", out databaseFamily))
            { warning = "Database Class must use the '<Family>Database' form."; return false; }

            if (!string.Equals(propertyFamily, databaseFamily, StringComparison.Ordinal))
            { warning = "Property Class and Database Class must share the same <Family> stem."; return false; }

            string expectedEnumName = "Key_" + propertyFamily + "PP";
            if (!string.Equals(_enumName, expectedEnumName, StringComparison.Ordinal))
            { warning = $"Enum Name must be '{expectedEnumName}' for the '{propertyFamily}' family."; return false; }

            warning = null;
            return true;
        }

        private static bool IsValidIdentifier(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            if (!char.IsLetter(value[0]) && value[0] != '_') return false;
            for (int index = 1; index < value.Length; index++)
                if (!char.IsLetterOrDigit(value[index]) && value[index] != '_') return false;
            return true;
        }

        private static bool TryGetFamilyName(string className, string suffix, out string familyName)
        {
            familyName = null;
            if (string.IsNullOrWhiteSpace(className) ||
                !className.EndsWith(suffix, StringComparison.Ordinal))
                return false;

            familyName = className.Substring(0, className.Length - suffix.Length);
            return IsValidIdentifier(familyName);
        }

        private string BuildEnumSource()
        {
            string storageSuffix = _enumStorageIndex == 1 ? " : byte" : string.Empty;
            return string.Join("\n", new[]
            {
                "// PropertySOManager Enum Source",
                "// Stable IDs: never renumber existing values or reuse reserved values.",
                $"public enum {_enumName}{storageSuffix}",
                "{",
                "    None = 0,",
                "}",
            });
        }

        private string BuildPropertySource()
        {
            string familyName;
            TryGetFamilyName(_propertyClassName, "Property", out familyName);
            string propertyFileName = familyName + "PP_";
            return string.Join("\n", new[]
            {
                "using JackyUtility;",
                "using UnityEngine;",
                "",
                $"[CreateAssetMenu(fileName = \"{propertyFileName}\", menuName = \"AllProperties/{_propertyClassName}\")]",
                $"public class {_propertyClassName} : EnumStringKeyedProperty<{_enumName}>",
                "{",
                "}",
            });
        }

        private string BuildDatabaseSource()
        {
            string familyName;
            TryGetFamilyName(_databaseClassName, "Database", out familyName);
            string databaseFileName = familyName + "DB_";
            return string.Join("\n", new[]
            {
                "using JackyUtility;",
                "using UnityEngine;",
                "",
                $"[CreateAssetMenu(fileName = \"{databaseFileName}\", menuName = \"AllPropertyDatabases/{_databaseClassName}\")]",
                $"public class {_databaseClassName} : EnumStringKeyedDatabase<{_propertyClassName}, {_enumName}>",
                "{",
                "#if UNITY_EDITOR",
                "    [ContextMenu(\"Collect Entries From Folder\")]",
                "    private void CollectEntriesFromFolder()",
                "    {",
                "        base.EditorCollectFromFolder();",
                "    }",
                "#endif",
                "}",
            });
        }

        private void GenerateFiles()
        {
            string folder = _outputFolder.TrimEnd('/');
            string enumPath = folder + "/" + _enumName + ".cs";
            string propertyPath = folder + "/" + _propertyClassName + ".cs";
            string databasePath = folder + "/" + _databaseClassName + ".cs";
            string[] paths = { enumPath, propertyPath, databasePath };

            string existing = string.Join("\n", Array.FindAll(paths, File.Exists));
            if (!string.IsNullOrEmpty(existing))
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "File Already Exists",
                    $"The following file(s) already exist:\n\n{existing}\n\nOverwrite?",
                    "Overwrite", "Cancel");
                if (!overwrite) return;
            }

            if (!Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            File.WriteAllText(enumPath, BuildEnumSource());
            File.WriteAllText(propertyPath, BuildPropertySource());
            File.WriteAllText(databasePath, BuildDatabaseSource());
            AssetDatabase.Refresh();

            Debug.Log($"[DatabaseGenerator] Created:\n  {enumPath}\n  {propertyPath}\n  {databasePath}");
            EditorUtility.DisplayDialog(
                "Done",
                $"Generated:\n  {enumPath}\n  {propertyPath}\n  {databasePath}\n\nWaiting for Unity to compile...",
                "OK");
        }

        private static void DrawSeparator()
        {
            EditorGUILayout.Space(4);
            Rect rect = EditorGUILayout.GetControlRect(false, 1f);
            EditorGUI.DrawRect(rect, new Color(0.5f, 0.5f, 0.5f, 1f));
            EditorGUILayout.Space(4);
        }
    }
}
