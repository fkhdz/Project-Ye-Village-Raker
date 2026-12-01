#if UNITY_EDITOR
using System;
using UnityEngine;

// Pembungkus input Editor untuk pengujian otomatis dengan fallback ke input Unity standar.
public static class VillageEditorInput
{
    public static Func<KeyCode, bool> Pressed, Held;
    public static Func<string, float> Movement;

    // Mengosongkan delegate input saat memulai sesi Play tanpa Domain Reload.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForNewPlaySession()
    {
        Pressed = null;
        Held = null;
        Movement = null;
    }

    // Mengembalikan status tombol baru ditekan dari simulator Editor atau Unity Input.
    public static bool GetKeyDown(KeyCode key) => Pressed?.Invoke(key) ?? Input.GetKeyDown(key);

    // Mengembalikan status tombol ditahan dari simulator Editor atau Unity Input.
    public static bool GetKey(KeyCode key) => Held?.Invoke(key) ?? Input.GetKey(key);

    // Mengembalikan sumbu gerak mentah dari simulator Editor atau Unity Input.
    public static float GetAxisRaw(string axis) => Movement?.Invoke(axis) ?? Input.GetAxisRaw(axis);

    // Mengembalikan klik mouse bila tidak sedang disimulasikan lewat delegate Editor.
    public static bool GetMouseButtonDown(int button) => Pressed == null && Input.GetMouseButtonDown(button);
}
#endif
