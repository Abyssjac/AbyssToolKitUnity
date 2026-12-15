using System;
using UnityEngine;

/// <summary>Keyboard backend supplied by the host project; retains legacy support.</summary>
public static class AbyssKeyboardInput
{
    public static Func<KeyCode, bool> KeyDownProvider;
    public static Func<KeyCode, bool> KeyHeldProvider;

    public static bool GetKeyDown(KeyCode key)
    {
        if (KeyDownProvider != null) return KeyDownProvider(key);
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(key);
#else
        return false;
#endif
    }

    public static bool GetKey(KeyCode key)
    {
        if (KeyHeldProvider != null) return KeyHeldProvider(key);
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKey(key);
#else
        return false;
#endif
    }
}
