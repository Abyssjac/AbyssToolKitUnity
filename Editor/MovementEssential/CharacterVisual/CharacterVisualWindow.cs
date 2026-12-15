using System;
using System.IO;
using System.Linq;
using JackyUtility;
using JackyUtility.Editor.PropertyDatabaseOverview;
using UnityEditor;
using UnityEngine;
using UnityEngine.Serialization;

namespace Abyss.CharacterVisual.Editor
{
    public sealed class CharacterVisualWindow : EditorWindow
    {
        static readonly string[] Tabs = { "Import Character", "Tune Character" };
        static readonly string[] ProfileFields =
        {
            "visualPrefab", "avatar", "animatorController", "localPosition", "localEuler", "localScale",
            "applyControllerSize", "controllerRadius", "controllerHeight", "controllerCenter"
        };

        [SerializeField] CharacterVisualDatabase database;
        [SerializeField, PropertyDatabaseLink(nameof(database))] string profileId;
        [SerializeField, HideInInspector, FormerlySerializedAs("profile")] CharacterVisualProperty legacyProfile;
        [SerializeField] GameObject source, target;
        [SerializeField] Avatar avatar;
        [SerializeField] RuntimeAnimatorController controller;
        [SerializeField] DefaultAsset outputFolder;
        [SerializeField] string stringKey = "new.character";
        [SerializeField] int tab = 1;

        CharacterVisualProperty Profile => database != null ? database.GetById(profileId) : null;
        CharacterVisualProperty collisionProfile;
        bool collisionDefault, applyCollision, animate;
        Vector2 scroll;
        float orbit = 180f, time;
        int clipIndex;
        double previous;
        PreviewRenderUtility preview;
        GameObject previewRoot, shownAsset;
        Avatar shownAvatar;
        RuntimeAnimatorController shownController;
        Animator previewAnimator;
        AnimationClip[] clips = Array.Empty<AnimationClip>();

        [MenuItem("AbyssTools/CharacterVisual")]
        public static void Open() => GetWindow<CharacterVisualWindow>("Character Visual");

        void OnEnable()
        {
            minSize = new Vector2(420, 620);
            if (database == null)
            {
                var matches = AssetDatabase.FindAssets("t:CharacterVisualDatabase");
                if (matches.Length == 1)
                    database = AssetDatabase.LoadAssetAtPath<CharacterVisualDatabase>(AssetDatabase.GUIDToAssetPath(matches[0]));
            }
            if (string.IsNullOrEmpty(profileId) && legacyProfile != null)
                profileId = legacyProfile.FixedId;
            legacyProfile = null;
            if (Profile == null && database != null)
                profileId = database.Entries.FirstOrDefault(entry => entry != null)?.FixedId ?? "";
            if (Profile != null && outputFolder == null)
                outputFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(AssetFolder(Profile));
            if (Selection.activeGameObject != null && Selection.activeGameObject.GetComponent<CharacterController>() != null)
                target = Selection.activeGameObject;
        }

        void OnDisable() => ReleasePreview();
        void OnInspectorUpdate() { if (animate) Repaint(); }

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            database = (CharacterVisualDatabase)EditorGUILayout.ObjectField("Database", database, typeof(CharacterVisualDatabase), false);
            using (new EditorGUI.DisabledScope(database == null))
                if (GUILayout.Button("Open Database Overview"))
                    PropertyDatabaseOverviewWindow.Open(database);

            int selectedTab = GUILayout.Toolbar(tab, Tabs);
            if (selectedTab != tab)
            {
                tab = selectedTab;
                GUI.FocusControl(null);
            }

            if (tab == 0) DrawImport();
            else DrawTune();
            EditorGUILayout.EndScrollView();
        }

        void DrawImport()
        {
            var nextSource = (GameObject)EditorGUILayout.ObjectField("Source visual", source, typeof(GameObject), false);
            if (nextSource != source)
            {
                source = nextSource;
                avatar = null;
                controller = null;
            }

            avatar = (Avatar)EditorGUILayout.ObjectField("Avatar", avatar, typeof(Avatar), false);
            controller = (RuntimeAnimatorController)EditorGUILayout.ObjectField("Animator Controller", controller, typeof(RuntimeAnimatorController), false);
            using (new EditorGUI.DisabledScope(source == null))
                if (GUILayout.Button("Detect Avatar / Controller"))
                    DetectAnimation();

            outputFolder = (DefaultAsset)EditorGUILayout.ObjectField("Output folder", outputFolder, typeof(DefaultAsset), false);
            stringKey = EditorGUILayout.TextField("StringKey", stringKey);
            string error = CharacterVisualEditorUtility.ValidateVisual(source, avatar, controller);
            DrawVisual(source, avatar, controller, Vector3.zero, Vector3.zero, Vector3.one, error);
            using (new EditorGUI.DisabledScope(database == null || outputFolder == null || error != null))
                if (GUILayout.Button("Create database entry"))
                    Run(() =>
                    {
                        var profile = CharacterVisualEditorUtility.Create(database, stringKey, AssetDatabase.GetAssetPath(outputFolder), source, avatar, controller);
                        profileId = profile.FixedId;
                        Selection.activeObject = profile;
                        tab = 1;
                    });
        }

        void DetectAnimation()
        {
            var animator = source.GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                avatar = animator.avatar;
                controller = animator.runtimeAnimatorController;
            }
            if (avatar != null) return;
            foreach (string path in AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(source)))
            {
                avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault(item => item.isValid);
                if (avatar != null) break;
            }
        }

        void DrawTune()
        {
            var selection = new SerializedObject(this);
            EditorGUILayout.PropertyField(selection.FindProperty("profileId"), new GUIContent("Profile"));
            selection.ApplyModifiedProperties();
            var profile = Profile;
            if (profile == null)
            {
                ReleasePreview();
                EditorGUILayout.HelpBox("Select an existing Profile or create one in Import Character.", MessageType.Info);
                return;
            }

            var settings = new SerializedObject(profile);
            foreach (string field in ProfileFields)
                EditorGUILayout.PropertyField(settings.FindProperty(field));
            settings.ApplyModifiedProperties();

            if (collisionProfile != profile || collisionDefault != profile.applyControllerSize)
            {
                collisionProfile = profile;
                applyCollision = collisionDefault = profile.applyControllerSize;
            }

            string error = CharacterVisualEditorUtility.Validate(profile);
            DrawVisual(profile.visualPrefab, profile.avatar, profile.animatorController,
                profile.localPosition, profile.localEuler, profile.localScale,
                CharacterVisualEditorUtility.ValidateVisual(profile.visualPrefab, profile.avatar, profile.animatorController));
            if (error != null && previewRoot != null)
                EditorGUILayout.HelpBox(error, MessageType.Warning);

            using (new EditorGUI.DisabledScope(previewRoot == null))
                if (GUILayout.Button("Estimate collision from visual bounds"))
                    Estimate(profile);

            using (new EditorGUI.DisabledScope(error != null))
            {
                if (GUILayout.Button("Save independent Visual Prefab"))
                    Run(() => CharacterVisualEditorUtility.SaveVisualWrapper(profile,
                        outputFolder != null ? AssetDatabase.GetAssetPath(outputFolder) : AssetFolder(profile)));

                target = (GameObject)EditorGUILayout.ObjectField("Target player", target, typeof(GameObject), true);
                applyCollision = EditorGUILayout.Toggle("Apply collision dimensions", applyCollision);
                bool asset = target != null && EditorUtility.IsPersistent(target);
                using (new EditorGUI.DisabledScope(target == null || EditorApplication.isPlaying))
                    if (GUILayout.Button(asset ? "Apply to Prefab Asset" : "Apply to scene player (Undo)"))
                        Run(() => Apply(profile, asset));
            }
        }

        void Apply(CharacterVisualProperty profile, bool asset)
        {
            if (asset)
            {
                CharacterVisualEditorUtility.ApplyPrefab(AssetDatabase.GetAssetPath(target), profile, applyCollision);
                return;
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Apply character visual");
            CharacterVisualEditorUtility.Apply(target, profile, applyCollision);
            Undo.CollapseUndoOperations(group);
            Selection.activeGameObject = target;
        }

        void Estimate(CharacterVisualProperty profile)
        {
            var bounds = BoundsOf(previewRoot);
            Undo.RecordObject(profile, "Estimate controller");
            profile.controllerRadius = Mathf.Max(.05f, Mathf.Min(bounds.size.x, bounds.size.z) * .5f);
            profile.controllerHeight = Mathf.Max(.1f, bounds.size.y, profile.controllerRadius * 2f);
            profile.controllerCenter = Vector3.up * (profile.controllerHeight * .5f);
            EditorUtility.SetDirty(profile);
        }

        void DrawVisual(GameObject asset, Avatar selectedAvatar, RuntimeAnimatorController selectedController,
            Vector3 offset, Vector3 rotation, Vector3 scale, string error)
        {
            if (error != null)
            {
                ReleasePreview();
                EditorGUILayout.HelpBox(error, asset == null ? MessageType.Info : MessageType.Warning);
                return;
            }

            if (previewRoot == null || shownAsset != asset || shownAvatar != selectedAvatar || shownController != selectedController)
                CreatePreview(asset, selectedAvatar, selectedController);

            previewRoot.transform.SetLocalPositionAndRotation(offset, Quaternion.Euler(rotation));
            previewRoot.transform.localScale = scale;
            double now = EditorApplication.timeSinceStartup;
            if (clips.Length != 0)
            {
                int next = EditorGUILayout.Popup("Preview clip", clipIndex, clips.Select(clip => clip.name).ToArray());
                if (next != clipIndex) { clipIndex = next; time = 0f; }
                animate = EditorGUILayout.Toggle("Animate preview", animate);
                if (animate)
                {
                    time += (float)Math.Min(.1, now - previous);
                    var clip = clips[clipIndex];
                    clip.SampleAnimation(previewAnimator.gameObject, Mathf.Repeat(time, Mathf.Max(.01f, clip.length)));
                }
            }
            previous = now;

            var rect = GUILayoutUtility.GetRect(200, 260, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.MouseDrag && rect.Contains(Event.current.mousePosition))
            {
                orbit += Event.current.delta.x;
                Event.current.Use();
                Repaint();
            }
            if (Event.current.type != EventType.Repaint) return;
            var bounds = BoundsOf(previewRoot);
            float distance = Mathf.Max(2f, bounds.size.magnitude * 1.8f);
            var cameraRotation = Quaternion.Euler(8f, orbit, 0f);
            preview.camera.transform.SetPositionAndRotation(bounds.center + cameraRotation * (Vector3.back * distance), cameraRotation);
            preview.BeginPreview(rect, GUIStyle.none);
            preview.Render(true);
            GUI.DrawTexture(rect, preview.EndPreview(), ScaleMode.StretchToFill, false);
        }

        void CreatePreview(GameObject asset, Avatar selectedAvatar, RuntimeAnimatorController selectedController)
        {
            ReleasePreview();
            shownAsset = asset;
            shownAvatar = selectedAvatar;
            shownController = selectedController;
            preview = new PreviewRenderUtility();
            preview.camera.fieldOfView = 35;
            preview.camera.nearClipPlane = .01f;
            preview.camera.farClipPlane = 100;
            preview.lights[0].intensity = 1.1f;
            preview.lights[0].transform.rotation = Quaternion.Euler(35, -30, 0);
            preview.lights[1].intensity = .6f;
            preview.ambientColor = new Color(.35f, .35f, .35f);

            previewRoot = new GameObject("Character Visual Preview") { hideFlags = HideFlags.HideAndDontSave };
            preview.AddSingleGO(previewRoot);
            var model = Instantiate(asset, previewRoot.transform);
            previewAnimator = model.GetComponentInChildren<Animator>(true);
            if (previewAnimator == null && (selectedAvatar != null || selectedController != null))
                previewAnimator = model.AddComponent<Animator>();
            if (previewAnimator != null)
            {
                if (selectedAvatar != null) previewAnimator.avatar = selectedAvatar;
                if (selectedController != null) previewAnimator.runtimeAnimatorController = selectedController;
                previewAnimator.applyRootMotion = false;
                var animation = previewAnimator.runtimeAnimatorController;
                if (animation != null)
                    clips = animation.animationClips.Where(clip => clip != null).Distinct().ToArray();
            }
            clipIndex = 0;
            time = 0f;
            previous = EditorApplication.timeSinceStartup;
        }

        void ReleasePreview()
        {
            if (preview != null) preview.Cleanup();
            preview = null;
            previewRoot = null;
            previewAnimator = null;
            shownAsset = null;
            clips = Array.Empty<AnimationClip>();
        }

        static Bounds BoundsOf(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one);
            var bounds = renderers[0].bounds;
            for (int index = 1; index < renderers.Length; index++)
                bounds.Encapsulate(renderers[index].bounds);
            return bounds;
        }

        static string AssetFolder(UnityEngine.Object asset) => Path.GetDirectoryName(AssetDatabase.GetAssetPath(asset)).Replace('\\', '/');

        void Run(Action action)
        {
            try { action(); }
            catch (Exception error)
            {
                Debug.LogWarning("[Character Visual] " + error.Message);
                ShowNotification(new GUIContent(error.Message));
            }
        }
    }
    [CustomEditor(typeof(CharacterVisualHost))]
    public sealed class CharacterVisualHostEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI(){DrawDefaultInspector();if(GUILayout.Button("Open Character Visual Tool"))CharacterVisualWindow.Open();}
        void OnSceneGUI()
        {
            var host=(CharacterVisualHost)target;var c=host.GetComponent<CharacterController>();if(c==null)return;
            using(new Handles.DrawingScope(new Color(1,.7f,.15f),host.transform.localToWorldMatrix))
            {
                float half=Mathf.Max(0,c.height*.5f-c.radius);var top=c.center+Vector3.up*half;var bottom=c.center-Vector3.up*half;
                Handles.DrawWireDisc(top,Vector3.up,c.radius);Handles.DrawWireDisc(bottom,Vector3.up,c.radius);
                foreach(var dir in new[]{Vector3.right,Vector3.forward}){Handles.DrawLine(top+dir*c.radius,bottom+dir*c.radius);Handles.DrawLine(top-dir*c.radius,bottom-dir*c.radius);Handles.DrawWireArc(top,dir,Vector3.Cross(dir,Vector3.up),180,c.radius);Handles.DrawWireArc(bottom,dir,-Vector3.Cross(dir,Vector3.up),180,c.radius);}
            }
        }
    }
}
