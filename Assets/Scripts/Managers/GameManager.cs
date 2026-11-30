using System.Collections;
using UnityEngine;
using TMPro;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Pengendali kondisi menang (Victory) sesuai dokumen 07.
/// Dipasang pada GameObject "GameManager" yang sama dengan ScoreManager.
/// Dipanggil oleh ShopManager saat pemain membeli "Renovasi Balai Desa" (1500 poin).
/// Modul 14: Auto-discovery referensi, runtime Victory Panel, dan urutan sinematik.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager instance;

    [Header("Bangunan Balai Desa")]
    [Tooltip("Model 3D lama (kusam/rusak). Akan disembunyikan saat victory.")]
    public GameObject balaiDesaRusak;

    [Tooltip("Model 3D baru (megah/bagus). Akan dimunculkan saat victory.")]
    public GameObject balaiDesaMegah;

    [Header("UI Victory")]
    [Tooltip("Panel layar kemenangan. Jika kosong, dibuat otomatis saat runtime.")]
    public GameObject victoryPanelUI;

    [Header("Trash Spawner")]
    [Tooltip("Referensi ke TrashSpawner untuk menghentikan pemunculan sampah.")]
    public TrashSpawner trashSpawner;

    [Header("Zone Rules")]
    [Tooltip("Aktifkan hanya di scene Balai Desa (Zona 3). Level 1 dan Level 2 wajib false.")]
    public bool allowBalaiDesaVictory = true;

    private bool victoryTriggered;
    private TextMeshProUGUI victoryStatsText;

    /// <summary>
    /// True jika victory sudah dipicu. Dipakai PauseMenu (Fase 9) agar tidak ikut memproses ESC.
    /// </summary>
    public bool IsVictory => victoryTriggered;

    /// <summary>
    /// True hanya setelah kartu Victory benar-benar tampil. Dipakai UIManager agar toast
    /// selebrasi 1.8 detik tetap terbaca sebelum seluruh HUD ditutup.
    /// </summary>
    public bool IsVictoryPanelVisible { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        // Disable Domain Reload: buang referensi singleton dari sesi Play sebelumnya.
        instance = null;
    }

    private void Awake()
    {
        // Pola singleton dasar: hanya satu GameManager yang aktif.
        if (instance != null && instance != this)
        {
            Debug.LogWarning("[GameManager] Instance duplikat terdeteksi. Menghancurkan komponen duplikat.");
            Destroy(this);
            return;
        }

        instance = this;
        ResolveSceneReferences();

        // Modul 14: pastikan Demo Presenter Helper selalu tersedia di scene gameplay.
        if (Object.FindFirstObjectByType<DemoPresenterHelper>() == null)
        {
            gameObject.AddComponent<DemoPresenterHelper>();
        }
    }

    private void Start()
    {
        IsVictoryPanelVisible = false;
        ResolveSceneReferences();

        if (!victoryTriggered)
        {
            if (balaiDesaRusak != null)
            {
                balaiDesaRusak.SetActive(true);
            }

            if (balaiDesaMegah != null)
            {
                balaiDesaMegah.SetActive(false);
            }
        }

        if (victoryPanelUI != null)
        {
            victoryPanelUI.SetActive(false);
        }
    }

    private void Update()
    {
        // Saat victory, ESC berfungsi keluar dari game (sesuai teks panel).
        if (victoryTriggered && Input.GetKeyDown(KeyCode.Escape))
        {
            QuitGame();
        }
    }

    /// <summary>
    /// Keluar dari game. Di Unity Editor, menghentikan Play mode.
    /// Di build, memanggil Application.Quit().
    /// </summary>
    public void QuitGame()
    {
        Debug.Log("[GameManager] Keluar dari game.");

        // Pastikan waktu normal sebelum keluar.
        Time.timeScale = 1f;

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// <summary>
    /// Mencari referensi scene secara otomatis, termasuk GameObject yang sedang inactive
    /// (BalaiDesa_Megah awal-awal nonaktif sehingga GameObject.Find biasa tidak menemukannya).
    /// </summary>
    private void ResolveSceneReferences()
    {
        if (balaiDesaRusak == null)
        {
            balaiDesaRusak = FindSceneObjectByName("BalaiDesa_Rusak");
        }

        if (balaiDesaMegah == null)
        {
            balaiDesaMegah = FindSceneObjectByName("BalaiDesa_Megah");
        }

        if (trashSpawner == null)
        {
            trashSpawner = Object.FindFirstObjectByType<TrashSpawner>();
        }
    }

    private GameObject FindSceneObjectByName(string objectName)
    {
        Scene scene = gameObject.scene;
        if (!scene.IsValid() || !scene.isLoaded)
        {
            scene = SceneManager.GetActiveScene();
        }

        if (!scene.IsValid() || !scene.isLoaded)
        {
            return null;
        }

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            Transform found = FindChildRecursive(roots[i].transform, objectName);
            if (found != null)
            {
                return found.gameObject;
            }
        }

        return null;
    }

    private static Transform FindChildRecursive(Transform parent, string objectName)
    {
        if (parent.name == objectName)
        {
            return parent;
        }

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindChildRecursive(parent.GetChild(i), objectName);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>
    /// Memicu transisi menang: tukar bangunan, hentikan spawner, mainkan VFX/audio,
    /// lalu tampilkan panel victory setelah jeda sinematik.
    /// Dipanggil oleh ShopManager.BuyRenovasiBalaiDesa() saat pembelian berhasil.
    /// </summary>
    public void TriggerVictory()
    {
        if (!allowBalaiDesaVictory)
        {
            Debug.LogWarning("[GameManager] Victory Balai Desa dinonaktifkan di zona ini.");
            UIManager.instance?.ShowFeedback(
                "Renovasi Balai Desa hanya tersedia di Zona 3 (Balai Desa).",
                new Color(1f, 0.72f, 0.35f),
                2.5f);
            return;
        }

        if (victoryTriggered)
        {
            Debug.Log("[GameManager] Victory sudah dipicu sebelumnya.");
            return;
        }

        victoryTriggered = true;
        ResolveSceneReferences();

        // Modul 14: pastikan waktu berjalan agar partikel renovasi bisa bergerak.
        Time.timeScale = 1f;
        PauseMenu.isPaused = false;

        // Tutup toko jika sedang terbuka agar panel victory tidak tertutup panel toko.
        ShopManager shop = Object.FindFirstObjectByType<ShopManager>();
        if (shop != null && shop.IsShopOpen)
        {
            shop.CloseShop();
        }

        // 1. Sembunyikan bangunan lama.
        if (balaiDesaRusak != null)
        {
            balaiDesaRusak.SetActive(false);
            Debug.Log("[GameManager] Balai Desa rusak disembunyikan.");
        }

        // 2. Munculkan bangunan baru.
        if (balaiDesaMegah != null)
        {
            balaiDesaMegah.SetActive(true);
            Debug.Log("[GameManager] Balai Desa megah dimunculkan.");
        }

        // 3. Hentikan pemunculan sampah baru.
        if (trashSpawner != null)
        {
            trashSpawner.StopSpawning();
            trashSpawner.ClearAllTrash();
            Debug.Log("[GameManager] Trash spawner dihentikan dan sampah sisa dibersihkan.");
        }

        // 3b. Modul 17: sinkronisasi ending — air sungai Zona 2 ikut jernih 100%.
        Zona2WaterPurificationController waterPurification = Object.FindFirstObjectByType<Zona2WaterPurificationController>();
        if (waterPurification != null)
        {
            waterPurification.ForceFullClean();
            Debug.Log("[GameManager] Air sungai Zona 2 dipaksa jernih (SDG 6).");
        }

        // 4. Musik kemenangan (Fase 8).
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayVictoryMusic();
        }

        // 5. Titik VFX renovasi: prioritaskan BalaiDesa_Megah, fallback ke Player.
        Vector3 vfxPos = transform.position + Vector3.up * 2f;
        if (balaiDesaMegah != null)
        {
            vfxPos = balaiDesaMegah.transform.position + Vector3.up * 2.5f;
        }
        else
        {
            PlayerController player = Object.FindFirstObjectByType<PlayerController>();
            if (player != null)
            {
                vfxPos = player.transform.position + Vector3.up * 2f;
            }
        }

        // 6. Toast konfirmasi renovasi.
        if (UIManager.instance != null)
        {
            UIManager.instance.ShowFeedback(
                "BALAI DESA BERHASIL DIRENOVASI!",
                new Color(1f, 0.84f, 0.25f),
                2.5f);
        }

        // 7. Jeda sinematik 1.8 detik sebelum panel menutup layar.
        StartCoroutine(VictorySequenceRoutine(vfxPos));

        Debug.Log("[GameManager] VICTORY! Permainan berakhir.");
    }

    private IEnumerator VictorySequenceRoutine(Vector3 vfxPos)
    {
        VFXManager.instance?.PlayRenovationVFX(vfxPos);
        yield return new WaitForSecondsRealtime(0.4f);
        VFXManager.instance?.PlayRenovationVFX(vfxPos + Vector3.up * 1.2f);
        yield return new WaitForSecondsRealtime(1.4f);

        ShowVictoryPanel();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 0f;
    }

    private void ShowVictoryPanel()
    {
        if (victoryPanelUI == null)
        {
            victoryPanelUI = BuildDefaultVictoryPanel();
        }

        UpdateVictoryStats();

        if (victoryPanelUI != null)
        {
            victoryPanelUI.SetActive(true);
            IsVictoryPanelVisible = true;
            Debug.Log("[GameManager] Victory panel ditampilkan.");
        }
    }

    private void UpdateVictoryStats()
    {
        if (victoryStatsText != null)
            victoryStatsText.text = "Sisa poin: " + (ScoreManager.instance != null ? ScoreManager.instance.currentPoin : 0);
    }

    private GameObject BuildDefaultVictoryPanel()
    {
        Canvas canvas = VillageMenuStyle.CreateOverlayCanvas(transform, "Victory_Canvas", 200);
        var overlay = VillageMenuStyle.CreateFullScreenOverlay(canvas.transform, "VictoryPanel", VillageMenuStyle.BackdropColor);
        Transform card = VillageMenuStyle.CreateFramedCard(overlay.transform, "VictoryCard", new Vector2(780, 430), true).transform;
        Vector2 top = new Vector2(.5f, 1f);
        VillageMenuStyle.CreateBadge(card, "Milestone", "ZONA 3  ·  BALAI DESA", top, new Vector2(0, -46), new Vector2(264, 36));
        VillageMenuStyle.CreateTMPText(card, "VictoryHeader", "RENOVASI BERHASIL!", 42, TextAlignmentOptions.Center,
            top, new Vector2(0, -108), new Vector2(700, 64), VillageMenuStyle.TitleGold, FontStyles.Bold);
        VillageMenuStyle.CreateGoldDivider(card, "Divider", top, new Vector2(0, -156), 450);
        VillageMenuStyle.CreateTMPText(card, "Achievement", "Tiga zona terhubung kembali. Hasil pemilahan sampah membiayai renovasi Balai Desa.",
            26, TextAlignmentOptions.Center, top, new Vector2(0, -215), new Vector2(640, 96), VillageMenuStyle.CreamText, wrap: true);
        victoryStatsText = VillageMenuStyle.CreateTMPText(card, "VictoryStats", "", 23, TextAlignmentOptions.Center,
            top, new Vector2(0, -294), new Vector2(630, 40), VillageMenuStyle.TitleGold);
        Vector2 bottom = new Vector2(.5f, 0);
        VillageMenuStyle.CreateStyledButton(card, "RestartButton", "MAIN LAGI", 23, bottom, new Vector2(-142, 60),
            new Vector2(252, 58), VillageMenuStyle.ButtonVariant.Primary).onClick.AddListener(RestartGame);
        VillageMenuStyle.CreateStyledButton(card, "MainMenuButton", "MENU UTAMA", 23, bottom, new Vector2(142, 60),
            new Vector2(252, 58), VillageMenuStyle.ButtonVariant.Secondary).onClick.AddListener(ReturnToMainMenu);
        return overlay;
    }

    private void RestartGame()
    {
        IsVictoryPanelVisible = false;
        GameSession.StartNewGame();
    }

    private void ReturnToMainMenu()
    {
        IsVictoryPanelVisible = false;
        Time.timeScale = 1f;
        PauseMenu.isPaused = false;
        SceneManager.LoadScene("MainMenu");
    }
}
