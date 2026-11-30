using TMPro;
#if UNITY_EDITOR
using Input = VillageEditorInput;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menu jeda gameplay (Modul 19A reset sesi + upgrade visual Modul 19C dengan TextMeshPro Alegreya-Bold SDF).
/// Dipasang pada Canvas_HUD di scene gameplay.
/// </summary>
[DefaultExecutionOrder(-100)]
public class PauseMenu : MonoBehaviour
{
    public static bool isPaused = false;

    [Header("Panel Pause")]
    public GameObject pauseMenuPanel;

    private TextMeshProUGUI zoneSubtitleText;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        // Disable Domain Reload: pause dari sesi Play sebelumnya tidak boleh ikut terbawa.
        isPaused = false;
        Time.timeScale = 1f;
    }

    private void Start()
    {
        Time.timeScale = 1f;
        isPaused = false;

        if (pauseMenuPanel == null)
        {
            BuildPauseUI();
        }

        if (pauseMenuPanel != null)
        {
            pauseMenuPanel.SetActive(false);
        }
    }

    private void Update()
    {
        if (StoryProgress.IsGameplayInputBlocked) return;

        if (!Input.GetKeyDown(KeyCode.Escape))
        {
            return;
        }

        if (GameManager.instance != null && GameManager.instance.IsVictory)
        {
            return;
        }

        if (isPaused)
        {
            Resume();
            return;
        }

        ShopManager shop = Object.FindFirstObjectByType<ShopManager>(FindObjectsInactive.Include);
        if (shop != null && shop.IsShopOpen)
        {
            return;
        }

        Pause();
    }

    public void Pause()
    {
        if (pauseMenuPanel == null)
        {
            BuildPauseUI();
        }

        if (pauseMenuPanel == null)
        {
            Debug.LogError("[PauseMenu] Panel pause tidak ditemukan dan gagal dibuat.");
            return;
        }

        if (zoneSubtitleText != null)
        {
            zoneSubtitleText.text = GetFriendlyZoneTitle();
        }

        pauseMenuPanel.SetActive(true);
        pauseMenuPanel.transform.SetAsLastSibling();
        Time.timeScale = 0f;
        isPaused = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Resume()
    {
        if (pauseMenuPanel != null)
        {
            pauseMenuPanel.SetActive(false);
        }

        Time.timeScale = 1f;
        isPaused = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void RestartGame()
    {
        GameSession.StartNewGame();
    }

    public void LoadMainMenu()
    {
        Time.timeScale = 1f;
        isPaused = false;
        GameSession.ResetSession();
        StoryProgress.ResetAll();
        SceneManager.LoadScene(0);
    }

    private void BuildPauseUI()
    {
        VillageMenuStyle.EnsureEventSystem();

        GameObject panel = VillageMenuStyle.CreateFullScreenOverlay(transform, "PausePanel", VillageMenuStyle.BackdropColor);

        GameObject box = VillageMenuStyle.CreateFramedCard(panel.transform, "PauseBox", new Vector2(640f, 520f), useEmeraldTint: false);

        VillageMenuStyle.CreateTMPText(box.transform, "PauseTitle", "PERMAINAN DIJEDA", 42f,
            TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(580f, 56f),
            VillageMenuStyle.TitleGold, FontStyles.Bold, wrap: false);

        zoneSubtitleText = VillageMenuStyle.CreateTMPText(box.transform, "PauseZoneSubtitle", GetFriendlyZoneTitle(), 20f,
            TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(560f, 32f),
            VillageMenuStyle.CreamText, FontStyles.Normal, wrap: false);

        VillageMenuStyle.CreateGoldDivider(box.transform, "PauseDivider",
            new Vector2(0.5f, 1f), new Vector2(0f, -130f), 400f);

        Button resumeButton = VillageMenuStyle.CreateStyledButton(box.transform, "ResumeButton", "LANJUTKAN", 24f,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 24f), new Vector2(400f, 64f),
            VillageMenuStyle.ButtonVariant.Primary);
        resumeButton.onClick.AddListener(Resume);

        Button restartButton = VillageMenuStyle.CreateStyledButton(box.transform, "RestartButton", "ULANGI PERMAINAN", 22f,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -56f), new Vector2(400f, 58f),
            VillageMenuStyle.ButtonVariant.Secondary);
        restartButton.onClick.AddListener(RestartGame);

        Button menuButton = VillageMenuStyle.CreateStyledButton(box.transform, "MenuButton", "MENU UTAMA", 22f,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -130f), new Vector2(400f, 58f),
            VillageMenuStyle.ButtonVariant.Danger);
        menuButton.onClick.AddListener(LoadMainMenu);

        VillageMenuStyle.CreateTMPText(box.transform, "PauseHint",
            "Tekan [ESC] untuk melanjutkan  •  [WASD] Gerak  •  [E] Interaksi", 16f,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(580f, 30f),
            VillageMenuStyle.MutedCreamText, FontStyles.Normal, wrap: false);

        pauseMenuPanel = panel;
        panel.SetActive(false);
    }

    private static string GetFriendlyZoneTitle()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        switch (sceneName)
        {
            case "Level1_Zona1_Pinggiran":
                return "Zona 1 — Pinggiran Desa";
            case "Level2_Zona2_Pinggiran":
                return "Zona 2 — Bantaran Sungai";
            case "Level3_Zona3_BalaiDesa":
                return "Zona 3 — Alun-Alun Balai Desa";
            default:
                return sceneName;
        }
    }
}
