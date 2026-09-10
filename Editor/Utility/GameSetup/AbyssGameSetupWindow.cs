using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Creates the minimal, project-owned entry assets required by Abyss Package.
/// This tool is intended for a new project and deliberately does not alter
/// Build Settings or overwrite existing assets.
/// </summary>
public class AbyssGameSetupWindow : EditorWindow
{
    private const string PackageRoot = "Packages/com.abyss.packages";

    private const string InitGameObjectPrefabPath =
        PackageRoot + "/_Others/_Utility/GameSystem/InitGameObject.prefab";
    private const string GameSystemSingletonPrefabPath =
        PackageRoot + "/_Others/_Utility/GameSystem/GameSystemSingleton.prefab";
    private const string MainMenuTemplateScenePath =
        PackageRoot + "/_Others/_Utility/Scene/S_MainMenu_Base.unity";

    private const string SystemsFolderPath = "Assets/A_Systems";
    private const string ScenesFolderPath = "Assets/Scenes";
    private const string InitGameObjectVariantPath =
        SystemsFolderPath + "/AInitGameObject Variant.prefab";
    private const string GameSystemSingletonVariantPath =
        SystemsFolderPath + "/AGameSystemSingleton Variant.prefab";
    private const string MainMenuScenePath = ScenesFolderPath + "/S_MainMenu.unity";
    private const string MainGameScenePath = ScenesFolderPath + "/S_MainGame.unity";

    [MenuItem("Jacky Tools/Game Setup")]
    public static void ShowWindow()
    {
        AbyssGameSetupWindow window = GetWindow<AbyssGameSetupWindow>("Game Setup");
        window.minSize = new Vector2(440f, 320f);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Abyss Project Game Setup", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Creates the initial project assets for a new project. Existing target assets are never overwritten.",
            MessageType.Info);

        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Created folders", EditorStyles.boldLabel);
        DrawReadOnlyPath(SystemsFolderPath);
        DrawReadOnlyPath(ScenesFolderPath);

        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Created assets", EditorStyles.boldLabel);
        DrawReadOnlyPath(InitGameObjectVariantPath);
        DrawReadOnlyPath(GameSystemSingletonVariantPath);
        DrawReadOnlyPath(MainMenuScenePath + "  (copied from S_MainMenu_Base)");
        DrawReadOnlyPath(MainGameScenePath + "  (Unity default scene)");

        EditorGUILayout.Space(8f);
        EditorGUILayout.HelpBox(
            "The GameSystemSingleton Variant is placed in both S_MainMenu and S_MainGame so either scene can be run directly.",
            MessageType.None);

        bool canCreate = CanCreateSetup();
        using (new EditorGUI.DisabledScope(!canCreate))
        {
            if (GUILayout.Button("Create Game Setup", GUILayout.Height(32f)))
                CreateGameSetup();
        }

        if (!canCreate)
        {
            EditorGUILayout.HelpBox(
                "A required Package template is missing, or one or more target assets already exist. This tool only creates a new setup and does not overwrite existing assets.",
                MessageType.Warning);
        }
    }

    private static void DrawReadOnlyPath(string path)
    {
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.TextField(path);
    }

    private static bool CanCreateSetup()
    {
        return LoadPrefab(InitGameObjectPrefabPath) != null
            && LoadPrefab(GameSystemSingletonPrefabPath) != null
            && AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuTemplateScenePath) != null
            && !TargetPathExists(InitGameObjectVariantPath)
            && !TargetPathExists(GameSystemSingletonVariantPath)
            && !TargetPathExists(MainMenuScenePath)
            && !TargetPathExists(MainGameScenePath);
    }

    private static void CreateGameSetup()
    {
        if (!CanCreateSetup())
        {
            EditorUtility.DisplayDialog(
                "Game Setup",
                "Setup could not start because a required template is missing or a target asset already exists.",
                "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        try
        {
            EnsureFolder(SystemsFolderPath);
            EnsureFolder(ScenesFolderPath);

            if (!AssetDatabase.CopyAsset(MainMenuTemplateScenePath, MainMenuScenePath))
                throw new InvalidOperationException("Failed to copy the Main Menu template scene.");

            AssetDatabase.ImportAsset(MainMenuScenePath);

            GameObject initGameObjectVariant = CreateInitGameObjectVariant();
            GameObject gameSystemVariant = CreateGameSystemSingletonVariant(initGameObjectVariant);

            AddGameSystemToMainMenu(gameSystemVariant);
            CreateMainGameScene(gameSystemVariant);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            EditorGUIUtility.PingObject(gameSystemVariant);

            EditorUtility.DisplayDialog(
                "Game Setup Complete",
                "Created A_Systems variants plus S_MainMenu and S_MainGame. Add both scenes to Build Settings manually before making a build.",
                "OK");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog(
                "Game Setup Failed",
                "Setup stopped before completion. Check the Console for details. Existing created assets were left untouched.",
                "OK");
        }
    }

    private static GameObject CreateInitGameObjectVariant()
    {
        GameObject sourcePrefab = LoadPrefab(InitGameObjectPrefabPath);
        GameObject instance = InstantiatePrefab(sourcePrefab, "InitGameObject template");

        try
        {
            GameObject variant = PrefabUtility.SaveAsPrefabAsset(instance, InitGameObjectVariantPath);
            if (variant == null)
                throw new InvalidOperationException("Failed to create AInitGameObject Variant.");

            return variant;
        }
        finally
        {
            DestroyImmediate(instance);
        }
    }

    private static GameObject CreateGameSystemSingletonVariant(GameObject initGameObjectVariant)
    {
        GameObject sourcePrefab = LoadPrefab(GameSystemSingletonPrefabPath);
        GameObject instance = InstantiatePrefab(sourcePrefab, "GameSystemSingleton template");

        try
        {
            MyGameSystem gameSystem = instance.GetComponent<MyGameSystem>();
            if (gameSystem == null)
                throw new InvalidOperationException("GameSystemSingleton template is missing MyGameSystem.");

            gameSystem.allSystemPrefabSingletons = new[] { initGameObjectVariant };
            EditorUtility.SetDirty(gameSystem);

            GameObject variant = PrefabUtility.SaveAsPrefabAsset(instance, GameSystemSingletonVariantPath);
            if (variant == null)
                throw new InvalidOperationException("Failed to create AGameSystemSingleton Variant.");

            return variant;
        }
        finally
        {
            DestroyImmediate(instance);
        }
    }

    private static void AddGameSystemToMainMenu(GameObject gameSystemVariant)
    {
        Scene mainMenuScene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
        InstantiatePrefab(gameSystemVariant, "AGameSystemSingleton Variant");

        if (!EditorSceneManager.SaveScene(mainMenuScene))
            throw new InvalidOperationException("Failed to save S_MainMenu.");
    }

    private static void CreateMainGameScene(GameObject gameSystemVariant)
    {
        Scene mainGameScene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        InstantiatePrefab(gameSystemVariant, "AGameSystemSingleton Variant");

        if (!EditorSceneManager.SaveScene(mainGameScene, MainGameScenePath))
            throw new InvalidOperationException("Failed to save S_MainGame.");
    }

    private static GameObject InstantiatePrefab(GameObject prefab, string description)
    {
        GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (instance == null)
            throw new InvalidOperationException($"Failed to instantiate {description}.");

        return instance;
    }

    private static GameObject LoadPrefab(string assetPath)
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
    }

    private static void EnsureFolder(string assetPath)
    {
        if (AssetDatabase.IsValidFolder(assetPath))
            return;

        string parentPath = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
        string folderName = Path.GetFileName(assetPath);

        if (string.IsNullOrEmpty(parentPath) || string.IsNullOrEmpty(folderName) || !AssetDatabase.IsValidFolder(parentPath))
            throw new InvalidOperationException($"Cannot create folder '{assetPath}'.");

        AssetDatabase.CreateFolder(parentPath, folderName);
    }

    private static bool TargetPathExists(string assetPath)
    {
        if (AssetDatabase.LoadMainAssetAtPath(assetPath) != null)
            return true;

        string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
        if (string.IsNullOrEmpty(projectRoot))
            return false;

        string absolutePath = Path.Combine(projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(absolutePath) || Directory.Exists(absolutePath);
    }
}
