using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Mengendalikan kondisi kemenangan permainan, transisi renovasi Balai Desa, dan panel Victory.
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

    public bool IsVictory => victoryTriggered;

    // Bernilai true setelah kartu Victory tampil penuh agar toast selebrasi tidak langsung tertutup.
    public bool IsVictoryPanelVisible { get; private set; }

    // Mereset referensi singleton statis saat memulai sesi Play baru.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        instance = null;
    }

    // Menyiapkan singleton GameManager, referensi scene, dan komponen helper demo.
    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Debug.LogWarning("[GameManager] Instance duplikat terdeteksi. Menghancurkan komponen duplikat.");
            Destroy(this);
            return;
        }

        instance = this;
        ResolveSceneReferences();

        if (Object.FindFirstObjectByType<DemoPresenterHelper>() == null)
        {
            gameObject.AddComponent<DemoPresenterHelper>();
        }
    }

    // Mengatur visibilitas awal bangunan Balai Desa serta menyembunyikan panel Victory.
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

    // Mengizinkan tombol Escape menutup permainan saat status Victory sudah tercapai.
    private void Update()
    {
        if (victoryTriggered && Input.GetKeyDown(KeyCode.Escape))
        {
            QuitGame();
        }
    }

    // Menghentikan permainan di Editor maupun pada aplikasi standalone.
    public void QuitGame()
    {
        Debug.Log("[GameManager] Keluar dari game.");

        Time.timeScale = 1f;

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // Mencari referensi bangunan Balai Desa (termasuk yang nonaktif) dan TrashSpawner secara otomatis.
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

    // Mencari GameObject berdasarkan nama di seluruh hierarki scene aktif termasuk yang nonaktif.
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

    // Menelusuri child Transform secara rekursif untuk menemukan objek dengan nama target.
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

    // Memicu urutan kemenangan: menukar model Balai Desa, menghentikan spawner, memutar musik/VFX, dan membuka panel Victory.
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

        Time.timeScale = 1f;
        PauseMenu.isPaused = false;

        ShopManager shop = Object.FindFirstObjectByType<ShopManager>();
        if (shop != null && shop.IsShopOpen)
        {
            shop.CloseShop();
        }

        if (balaiDesaRusak != null)
        {
            balaiDesaRusak.SetActive(false);
            Debug.Log("[GameManager] Balai Desa rusak disembunyikan.");
        }

        if (balaiDesaMegah != null)
        {
            balaiDesaMegah.SetActive(true);
            Debug.Log("[GameManager] Balai Desa megah dimunculkan.");
        }

        if (trashSpawner != null)
        {
            trashSpawner.StopSpawning();
            trashSpawner.ClearAllTrash();
            Debug.Log("[GameManager] Trash spawner dihentikan dan sampah sisa dibersihkan.");
        }

        Zona2WaterPurificationController waterPurification = Object.FindFirstObjectByType<Zona2WaterPurificationController>();
        if (waterPurification != null)
        {
            waterPurification.ForceFullClean();
            Debug.Log("[GameManager] Air sungai Zona 2 dipaksa jernih (SDG 6).");
        }

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayVictoryMusic();
        }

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

        if (UIManager.instance != null)
        {
            UIManager.instance.ShowFeedback(
                "BALAI DESA BERHASIL DIRENOVASI!",
                new Color(1f, 0.84f, 0.25f),
                2.5f);
        }

        StartCoroutine(VictorySequenceRoutine(vfxPos));

        Debug.Log("[GameManager] VICTORY! Permainan berakhir.");
    }

    // Memainkan efek visual renovasi lalu menampilkan panel Victory setelah jeda sinematik.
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

    // Menampilkan panel Victory dan memperbarui ringkasan poin akhir pemain.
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

    // Memperbarui teks sisa poin pada panel Victory.
    private void UpdateVictoryStats()
    {
        if (victoryStatsText != null)
            victoryStatsText.text = "Sisa poin: " + (ScoreManager.instance != null ? ScoreManager.instance.currentPoin : 0);
    }

    // Membangun panel UI Victory secara runtime dengan gaya visual seragam desa.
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

    // Mengulang permainan baru dari Zona 1 beserta reset sesi dan progres cerita.
    private void RestartGame()
    {
        IsVictoryPanelVisible = false;
        GameSession.StartNewGame();
    }

    // Mengembalikan pemain ke scene Menu Utama setelah mengakhiri permainan.
    private void ReturnToMainMenu()
    {
        IsVictoryPanelVisible = false;
        Time.timeScale = 1f;
        PauseMenu.isPaused = false;
        SceneManager.LoadScene("MainMenu");
    }
}
