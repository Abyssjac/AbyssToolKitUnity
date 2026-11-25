using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace Abyss.Audio.Editor
{
    /// <summary>Creates project-owned assets. Installed toolkit content is never rewritten.</summary>
    public static class AudioAssetUtility
    {
        private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        private static void ValidateDestination(string path)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) || path.Contains(".."))
                throw new ArgumentException("Audio authoring output must be inside project Assets.");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.Refresh();
        }
        private static T Asset<T>(string path, out bool fresh) where T : ScriptableObject
        {
            var result = AssetDatabase.LoadAssetAtPath<T>(path); fresh = result == null;
            if (!fresh) return result;
            result = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(result, path); return result;
        }
        public static AudioManagerConfig CreateConfig(string path, AudioMixer mixer)
        {
            ValidateDestination(path);
            var config = Asset<AudioManagerConfig>(path, out bool fresh);
            if (!fresh) return config;
            var so = new SerializedObject(config); so.FindProperty("mixer").objectReferenceValue = mixer;
            var routes = so.FindProperty("routes"); routes.arraySize = 5;
            string[] groups = { "Master", "Music", "SFX", "WorldSFX", "UI" };
            for (int i = 0; i < groups.Length; i++)
            {
                var route = routes.GetArrayElementAtIndex(i); route.FindPropertyRelative("bus").enumValueIndex = i;
                route.FindPropertyRelative("group").objectReferenceValue = mixer.FindMatchingGroups(groups[i]).First(g => g.name == groups[i]);
                route.FindPropertyRelative("volumeParameter").stringValue = groups[i] + "VolumeDb";
                route.FindPropertyRelative("initialVolume").floatValue = 1;
            }
            so.ApplyModifiedPropertiesWithoutUndo(); return config;
        }
        public static AudioMixer CreateMixer(string path)
        {
            ValidateDestination(path);
            var existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(path); if (existing != null) return existing;
            // Unity has no public Editor factory for groups. Keep its version-specific reflection here only.
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UnityEditor.Audio.AudioMixerController")).First(t => t != null);
            var mixer = (AudioMixer)type.GetMethod("CreateMixerControllerAtPath", Flags).Invoke(null, new object[] { path });
            var master = type.GetProperty("masterGroup", Flags).GetValue(mixer);
            var groups = new Dictionary<string, object> { { "Master", master } };
            foreach (string name in new[] { "Music", "SFX", "WorldSFX", "UI" })
            {
                var group = type.GetMethod("CreateNewGroup", Flags).Invoke(mixer, new object[] { name, false });
                type.GetMethod("AddChildToParent", Flags).Invoke(mixer, new[] { group, groups[name == "UI" || name == "WorldSFX" ? "SFX" : "Master"] });
                groups.Add(name, group);
            }
            var pathType = type.Assembly.GetType("UnityEditor.Audio.AudioGroupParameterPath");
            foreach (var pair in groups)
            {
                var guid = pair.Value.GetType().GetMethod("GetGUIDForVolume", Flags).Invoke(pair.Value, null);
                object parameterPath = Activator.CreateInstance(pathType, Flags, null, new[] { pair.Value, guid }, null);
                type.GetMethod("AddExposedParameter", Flags).Invoke(mixer, new[] { parameterPath });
                var so = new SerializedObject(mixer);
                var parameters = so.FindProperty("m_ExposedParameters");
                for (int i = 0; i < parameters.arraySize; i++)
                {
                    var item = parameters.GetArrayElementAtIndex(i);
                    if (item.FindPropertyRelative("name").stringValue.StartsWith("MyExposedParam", StringComparison.Ordinal))
                        item.FindPropertyRelative("name").stringValue = pair.Key + "VolumeDb";
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(mixer); AssetDatabase.SaveAssets(); return mixer;
        }
    }
}
