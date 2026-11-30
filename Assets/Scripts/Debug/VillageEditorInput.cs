#if UNITY_EDITOR
using System;
using UnityEngine;

// The legacy Input Manager cannot consume IMGUI's QueueGameViewInputEvent reliably.
// Only the Editor acceptance run supplies readers; normal play uses Unity input directly.
public static class VillageEditorInput
{
    public static Func<KeyCode, bool> Pressed, Held;
    public static Func<string, float> Movement;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForNewPlaySession()
    {
        // Disable Domain Reload: jangan biarkan delegate playtest lama menahan input.
        Pressed = null;
        Held = null;
        Movement = null;
    }
    public static bool GetKeyDown(KeyCode key) => Pressed?.Invoke(key) ?? Input.GetKeyDown(key);
    public static bool GetKey(KeyCode key) => Held?.Invoke(key) ?? Input.GetKey(key);
    public static float GetAxisRaw(string axis) => Movement?.Invoke(axis) ?? Input.GetAxisRaw(axis);
    public static bool GetMouseButtonDown(int button) => Pressed == null && Input.GetMouseButtonDown(button);
}
#endif
