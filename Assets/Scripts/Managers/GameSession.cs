using UnityEngine;
using UnityEngine.SceneManagement;

// Menyimpan data sesi (poin, kapasitas tas, upgrade, dan progres sungai) agar persisten antar zona.
public static class GameSession
{
    public static bool HasActiveSession { get; private set; } = false;

    public static int CurrentPoin { get; set; } = 0;
    public static int MaxCapacity { get; set; } = 1;
    public static float MoveSpeed { get; set; } = 5f;
    public static bool HasThickGloves { get; set; } = false;
    public static bool HasGerobak { get; set; } = false;
    public static int Zona2DisposedCount { get; set; } = 0;

    // Mereset data sesi saat Play Mode dimulai ulang tanpa Domain Reload.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForNewPlaySession()
    {
        ResetSession();
    }

    // Mendaftarkan callback pemuatan scene untuk menerapkan atau mereset sesi otomatis.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // Mereset sesi ketika kembali ke MainMenu dan menerapkan state sesi pada scene gameplay.
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;

        if (scene.name.Equals("MainMenu", System.StringComparison.OrdinalIgnoreCase))
        {
            ResetSession();
            return;
        }

        if (HasActiveSession)
        {
            ApplyToCurrentScene();
        }
    }

    // Menyimpan status poin, upgrade pemain, dan progres sungai dari scene aktif ke sesi statis.
    public static void SaveFromCurrentScene()
    {
        if (ScoreManager.instance != null)
        {
            CurrentPoin = ScoreManager.instance.currentPoin;
        }

        if (Zona2WaterPurificationController.Instance != null)
        {
            Zona2DisposedCount = Mathf.Max(Zona2DisposedCount, Zona2WaterPurificationController.Instance.CleanedCount);
        }

        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            TrashInventory inv = player.GetComponent<TrashInventory>();
            if (inv != null)
            {
                MaxCapacity = inv.maxCapacity;
                HasThickGloves = inv.hasThickGloves;
                HasGerobak = inv.maxCapacity >= 7;
            }

            PlayerController pc = player.GetComponent<PlayerController>();
            if (pc != null)
            {
                MoveSpeed = pc.moveSpeed;
            }
        }

        HasActiveSession = true;
        Debug.Log("[GameSession] Sesi disimpan. Poin: " + CurrentPoin +
                  " | Tas: " + MaxCapacity + " | Speed: " + MoveSpeed +
                  " | SarungTangan: " + HasThickGloves);
    }

    // Menerapkan data sesi tersimpan ke ScoreManager, Player, dan visual upgrade ShopManager di scene aktif.
    public static void ApplyToCurrentScene()
    {
        if (!HasActiveSession) return;

        if (ScoreManager.instance != null)
        {
            ScoreManager.instance.currentPoin = CurrentPoin;
        }

        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            TrashInventory inv = player.GetComponent<TrashInventory>();
            if (inv != null)
            {
                inv.maxCapacity = MaxCapacity;
                inv.hasThickGloves = HasThickGloves;
            }

            PlayerController pc = player.GetComponent<PlayerController>();
            if (pc != null)
            {
                pc.moveSpeed = MoveSpeed;
            }
        }

        ShopManager shop = Object.FindFirstObjectByType<ShopManager>();
        if (shop != null)
        {
            if (HasGerobak && shop.gerobakVisual != null)
                shop.gerobakVisual.SetActive(true);
        }

        Debug.Log("[GameSession] Sesi diterapkan ke scene aktif. Poin: " + CurrentPoin +
                  " | Tas: " + MaxCapacity + " | Speed: " + MoveSpeed);
    }

    // Mengembalikan seluruh data sesi ke nilai awal permainan baru.
    public static void ResetSession()
    {
        HasActiveSession = false;
        CurrentPoin = 0;
        MaxCapacity = 1;
        MoveSpeed = 5f;
        HasThickGloves = false;
        HasGerobak = false;
        Zona2DisposedCount = 0;

        Debug.Log("[GameSession] Sesi di-reset ke nilai default.");
    }

    // Memulai permainan baru dari Zona 1 setelah mereset sesi dan alur cerita.
    public static void StartNewGame(string firstScene = "Level1_Zona1_Pinggiran")
    {
        ResetSession();
        StoryProgress.ResetAll();
        StoryProgress.openingRequested = true;
        Time.timeScale = 1f;
        PauseMenu.isPaused = false;
        SceneManager.LoadScene(firstScene, LoadSceneMode.Single);
    }
}
