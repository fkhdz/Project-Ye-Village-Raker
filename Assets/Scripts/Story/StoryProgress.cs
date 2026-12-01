using UnityEngine;
using UnityEngine.SceneManagement;

// Menyimpan status progres cerita dan gerbang terbuka secara statis antar scene.
public static class StoryProgress
{
    public static bool openingRequested = false;
    public static bool openingDone = false;
    public static bool tutorialDone = false;
    public static bool tutorialPanelOpen = false;
    public static bool zone1FollowUpDone = false;
    public static bool zone2GateUnlocked = false;
    public static bool zone2IntroDone = false;
    public static bool zone3GateUnlocked = false;
    public static bool zone3IntroDone = false;

    // Bernilai true saat tutorial kontrol atau kotak dialog sedang memblokir kontrol gameplay.
    public static bool IsGameplayInputBlocked
    {
        get
        {
            if (tutorialPanelOpen) return true;
            DialogueManager dialogue = DialogueManager.Instance;
            return dialogue != null && dialogue.IsOpen;
        }
    }

    // Mereset progres cerita saat sesi Play dimulai ulang tanpa Domain Reload.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForNewPlaySession()
    {
        ResetAll();
    }

    // Mendaftarkan listener pemuatan scene untuk mereset progres saat kembali ke MainMenu.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single && scene.name == "MainMenu") Reset();
    }

    // Mengembalikan seluruh bendera progres cerita ke kondisi awal.
    public static void Reset()
    {
        openingRequested = false;
        openingDone = false;
        tutorialDone = false;
        tutorialPanelOpen = false;
        zone1FollowUpDone = false;
        zone2GateUnlocked = false;
        zone2IntroDone = false;
        zone3GateUnlocked = false;
        zone3IntroDone = false;
    }

    // Memanggil Reset untuk mengosongkan seluruh progres cerita aktif.
    public static void ResetAll()
    {
        Reset();
    }
}
