# Movement Essential

Reusable CharacterController / Rigidbody movement, camera modes, optional Humanoid animation, Timeline integration and editor inspection tools. Runtime code has no dependency on any consuming game's scripts or assets.

## Layout

- `Runtime/MovementEssential/Player`: input, CC/RB movement, PlayerAgent, PlayerManager and optional animation.
- `Runtime/MovementEssential/Camera`: camera manager, camera implementations, input and movement-reference adapter.
- `Runtime/MovementEssential/Timeline`: PlayableDirector integration.
- `Editor/MovementEssential`: player, animation, camera and Timeline windows.
- `_Others/MovementEssential`: Prefabs, Animations, Models and default Input actions.

Movement scripts use the existing `Abyss.General.Runtime` assembly, which references `Unity.InputSystem`. Movement editor windows use the existing `Abyss.General.Editor` assembly, restricted to the Editor platform. No separate Movement asmdefs are required. The package declares Input System, UGUI and URP dependencies. This revision was validated on Unity 6000.6.7f1 with URP 17.6.0.

## Using the player

Create a project-owned prefab variant of `Prefabs/PlayerRootCC.prefab`. Configure its groundMask for the receiving scene's ground layers, collision geometry and desired speeds. Default prefabs contain package-owned Move, Interact, Sprint and Jump action references; override these in the project variant when using a project input map. Startup action enable/disable lists remain available.

Configure an AllCameraManager with the desired default CameraMode and supply registered camera rigs. PlayerMovementCC can use a pre-placed camera instance or instantiate its camera prefab; scene camera references belong on the scene instance, not in the prefab asset.

PlayerMovementCameraBinding selects the active camera as the movement reference. While movement input is locked, it retains the existing basis; after unlocking it refreshes the binding. PlayerMovementCC itself does not interpret camera modes. Other adapters may directly call `SetMovementReference(reference, firstPerson)`.

Add PlayerAgent and PlayerManager when using ActivePlayer registration or owner-based movement locks. Release only the lock owned by the calling component. Capsule movement requires no Animator. Humanoid visuals can be children of the same gameplay root, with optional PlayerAnimationController, PlayerLocalAnimationDriver and PlayerOneTimeAnimation on the root.

CameraMode values, legacy Rigidbody support and the existing one-shot/action identifiers are retained. Fishing animation identifiers are definitions, not a complete fishing implementation; configure matching controller states before exposing them.

## Caller-owned camera state

```csharp
var state = orbit.CaptureState();
if (orbit.TryGetReturnPose(state, out var position, out var rotation, out var fov))
{
    // Use these values in the game's camera transition.
}
// After reactivating this exploration camera:
orbit.RestoreState(state);
```

The snapshot includes yaw, pitch, current and desired distance, position, rotation and FOV. Return poses compensate for target displacement. Snapshots belong to their caller and cannot overwrite another caller's state; they are rejected after the camera target changes. Releasing the caller's value discards the snapshot. Game-specific UI, cursor policy, temporary camera sessions and movement locks belong in a game adapter.

## Package distribution

Keep every `.meta` file with its asset. The default input and shared TMP font/shader assets are package-owned. The LiberationSans OFL license is included beside the font. Import the local package while developing it; publish a Git commit/tag before consuming it through a Git URL. This migration does not publish a release or change a consuming project's URL automatically.
