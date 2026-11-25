using UnityEditor;
using UnityEngine;

namespace Abyss.Audio.Editor
{
    [CustomEditor(typeof(AudioManager))]
    public sealed class AudioManagerInspector : UnityEditor.Editor
    {
        private MusicCue music;
        private SfxCue sfx;
        private MusicOverrideHandle previewOverride;
        public override bool RequiresConstantRepaint() => Application.isPlaying;
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var manager = (AudioManager)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Runtime status / audition", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                var status = manager.GetMusicStatus();
                EditorGUILayout.LabelField("Current", status.Cue != null ? status.Cue.name : "None");
                EditorGUILayout.LabelField("State", status.State + " / " + status.Fade);
                EditorGUILayout.LabelField("Time", status.Seconds.ToString("F2") + " s");
                EditorGUILayout.Slider("Fade gain", status.FadeGain, 0, 1);
                EditorGUILayout.LabelField("Overrides / active SFX", manager.ActiveMusicOverrideCount + " / " + manager.ActiveSfxCount);
                foreach (AudioBus bus in System.Enum.GetValues(typeof(AudioBus)))
                {
                    EditorGUILayout.BeginHorizontal();
                    EditorGUI.BeginChangeCheck();
                    float value = EditorGUILayout.Slider(bus.ToString(), manager.GetVolume(bus), 0, 1);
                    if (EditorGUI.EndChangeCheck()) manager.SetVolume(bus, value);
                    bool muted = GUILayout.Toggle(manager.IsMuted(bus), "Mute", GUILayout.Width(50));
                    if (muted != manager.IsMuted(bus)) manager.SetMuted(bus, muted);
                    EditorGUILayout.EndHorizontal();
                }
                music = (MusicCue)EditorGUILayout.ObjectField("Test music", music, typeof(MusicCue), false);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Set base") && music != null) manager.PlayMusic(music);
                if (GUILayout.Button("Push") && music != null) { previewOverride?.Dispose(); previewOverride = manager.PushMusic(music); }
                if (GUILayout.Button("Release")) { previewOverride?.Dispose(); previewOverride = null; }
                EditorGUILayout.EndHorizontal();
                sfx = (SfxCue)EditorGUILayout.ObjectField("Test SFX", sfx, typeof(SfxCue), false);
                if (GUILayout.Button("Play SFX") && sfx != null) manager.PlaySfx(sfx);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Pause music")) manager.PauseMusic();
                if (GUILayout.Button("Resume music")) manager.ResumeMusic();
                if (GUILayout.Button("Stop all")) manager.StopAll();
                EditorGUILayout.EndHorizontal();
            }
        }
        private void OnDisable() { previewOverride?.Dispose(); previewOverride = null; }
    }
}
