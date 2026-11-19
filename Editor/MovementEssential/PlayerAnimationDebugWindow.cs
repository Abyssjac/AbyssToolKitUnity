using UnityEditor;
using UnityEngine;

/// <summary>Local animation inspection without a networking package or network player prefab.</summary>
public sealed class PlayerAnimationDebugWindow : EditorWindow
{
    [MenuItem("Jacky Tools/Player Animation")]
    public static void ShowWindow() => GetWindow<PlayerAnimationDebugWindow>("Player Animation");

    private void OnInspectorUpdate() { if (Application.isPlaying) Repaint(); }
    private void OnGUI()
    {
        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Enter Play Mode and select a Humanoid player, or use PlayerManager.ActivePlayer.", MessageType.Info);
            return;
        }
        PlayerAgent player = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<PlayerAgent>() : null;
        if (player == null && PlayerManager.Instance != null) player = PlayerManager.Instance.ActivePlayer;
        if (player == null) { EditorGUILayout.HelpBox("No player selected or registered.", MessageType.Info); return; }
        EditorGUILayout.ObjectField("Player", player, typeof(PlayerAgent), true);
        var controller = player.GetComponent<PlayerAnimationController>();
        var driver = player.GetComponent<PlayerLocalAnimationDriver>();
        if (controller == null || !controller.HasAnimator)
        {
            EditorGUILayout.HelpBox("This player has no animation components. Capsule players can move without them.", MessageType.Info);
            return;
        }
        EditorGUILayout.ObjectField("Animator", controller.Animator, typeof(Animator), true);
        EditorGUILayout.LabelField("Move blend", driver != null ? driver.MoveBlend.ToString("0.000") : "No local driver");
        var actions = player.GetComponent<PlayerOneTimeAnimation>();
        if (actions == null) return;
        EditorGUILayout.LabelField("Action", actions.ActiveOneShot.ToString());
        using (new EditorGUI.DisabledScope(actions.IsBusy || player.IsMovementLocked))
        {
            foreach (var id in new[] { PlayerOneShotId.Anim_WaveHand, PlayerOneShotId.Anim_RaiseHand_Celebrate, PlayerOneShotId.Anim_JoyDance })
                if (GUILayout.Button(id.ToString())) actions.TryPlay(id, acquireLocalMovementLock: true);
        }
        if (actions.IsBusy && GUILayout.Button("Cancel action")) actions.CancelAllActions();
    }
}
