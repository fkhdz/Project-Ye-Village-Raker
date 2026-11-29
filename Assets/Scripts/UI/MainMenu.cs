using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menu utama (sesuai dokumen 09 & upgrade visual Modul 19C dengan TextMeshPro Alegreya-Bold SDF).
/// Dipasang pada Canvas scene MainMenu (build index 0).
/// </summary>
public class MainMenu : MonoBehaviour
{
    [Header("Panel Petunjuk")]
    public GameObject tutorialPanel;

    [Header("Scene Gameplay")]
    [Tooltip("Nama scene gameplay yang dimuat saat tombol MULAI BERMAIN ditekan.")]
    public string gameplaySceneName = "Level1_Zona1_Pinggiran";

    private void Start()
    {
        Time.timeScale = 1f;
        PauseMenu.isPaused = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (tutorialPanel == null)
        {
            BuildMenuUI();
        }

        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(false);
        }
    }

    public void PlayGame()
    {
        Time.timeScale = 1f;
        PauseMenu.isPaused = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        StoryProgress.Reset();
        StoryProgress.openingRequested = true;

        string targetScene = ResolveGameplaySceneName();

        if (string.IsNullOrEmpty(targetScene))
        {
            Debug.LogError("[MainMenu] Scene gameplay belum terdaftar di Build Settings.");
            return;
        }

        Debug.Log("[MainMenu] Memuat scene gameplay: " + targetScene);
        SceneManager.LoadScene(targetScene, LoadSceneMode.Single);
    }

    private string ResolveGameplaySceneName()
    {
        if (!string.IsNullOrEmpty(gameplaySceneName) &&
            Application.CanStreamedLevelBeLoaded(gameplaySceneName))
        {
            return gameplaySceneName;
        }

        int mainMenuIndex = -1;
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i);
            if (!string.IsNullOrEmpty(path) &&
                path.EndsWith("/MainMenu.unity", System.StringComparison.OrdinalIgnoreCase))
            {
                mainMenuIndex = i;
                break;
            }
        }

        if (mainMenuIndex >= 0)
        {
            int nextIndex = mainMenuIndex + 1;
            if (nextIndex < SceneManager.sceneCountInBuildSettings)
            {
                string path = SceneUtility.GetScenePathByBuildIndex(nextIndex);
                if (!string.IsNullOrEmpty(path))
                {
                    return System.IO.Path.GetFileNameWithoutExtension(path);
                }
            }
        }

        return null;
    }

    public void OpenTutorial()
    {
        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(true);
            tutorialPanel.transform.SetAsLastSibling();
        }
    }

    public void CloseTutorial()
    {
        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(false);
        }
    }

    public void ShowTutorial() => OpenTutorial();

    public void HideTutorial() => CloseTutorial();

    public void QuitGame()
    {
        Debug.Log("Game Keluar");

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void BuildMenuUI()
    {
        VillageMenuStyle.EnsureEventSystem();

        VillageMenuStyle.CreateFullScreenOverlay(transform, "MenuBackdrop", VillageMenuStyle.FullBackgroundColor);

        GameObject card = VillageMenuStyle.CreateFramedCard(transform, "MainCard", new Vector2(680f, 590f), useEmeraldTint: true);
        RectTransform cardRect = card.GetComponent<RectTransform>();
        cardRect.anchoredPosition = new Vector2(0f, 16f);

        VillageMenuStyle.CreateBadge(card.transform, "MissionBadge", "Misi Pemulihan 3 Zona Desa",
            new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(310f, 38f));

        VillageMenuStyle.CreateTMPText(card.transform, "Title", "YE VILLAGE RAKER", 54f,
            TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(620f, 70f),
            VillageMenuStyle.TitleGold, FontStyles.Bold, wrap: false);

        VillageMenuStyle.CreateGoldDivider(card.transform, "TitleDivider",
            new Vector2(0.5f, 1f), new Vector2(0f, -158f), 420f);

        VillageMenuStyle.CreateTMPText(card.transform, "Subtitle", "Kades Terbuang: Penebusan Desa", 23f,
            TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(580f, 40f),
            VillageMenuStyle.CreamText, FontStyles.Normal, wrap: false);

        Button playButton = VillageMenuStyle.CreateStyledButton(card.transform, "PlayButton", "MULAI BERMAIN", 26f,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(440f, 68f),
            VillageMenuStyle.ButtonVariant.Primary);
        playButton.onClick.AddListener(PlayGame);

        Button tutorialButton = VillageMenuStyle.CreateStyledButton(card.transform, "TutorialButton", "PETUNJUK", 23f,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -104f), new Vector2(440f, 60f),
            VillageMenuStyle.ButtonVariant.Secondary);
        tutorialButton.onClick.AddListener(ShowTutorial);

        Button quitButton = VillageMenuStyle.CreateStyledButton(card.transform, "QuitButton", "KELUAR", 23f,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -180f), new Vector2(440f, 60f),
            VillageMenuStyle.ButtonVariant.Danger);
        quitButton.onClick.AddListener(QuitGame);

        VillageMenuStyle.CreateTMPText(transform, "Footer",
            "Tugas Besar Komputer Grafis  •  Pemilahan Sampah & Keberlanjutan (SDGs 6, 11, 12)", 16f,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.05f), Vector2.zero, new Vector2(1000f, 34f),
            VillageMenuStyle.MutedCreamText, FontStyles.Normal, wrap: false);

        tutorialPanel = BuildTutorialPanel();
    }

    private GameObject BuildTutorialPanel()
    {
        GameObject panel = VillageMenuStyle.CreateFullScreenOverlay(transform, "TutorialPanel", VillageMenuStyle.BackdropColor);

        GameObject box = VillageMenuStyle.CreateFramedCard(panel.transform, "TutorialBox", new Vector2(960f, 680f), useEmeraldTint: false);

        VillageMenuStyle.CreateTMPText(box.transform, "TutorialTitle", "PETUNJUK BERMAIN (3 ZONA DESA)", 34f,
            TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(880f, 52f),
            VillageMenuStyle.TitleGold, FontStyles.Bold, wrap: false);

        VillageMenuStyle.CreateGoldDivider(box.transform, "TutorialDivider",
            new Vector2(0.5f, 1f), new Vector2(0f, -92f), 580f);

        TextMeshProUGUI body = VillageMenuStyle.CreateTMPText(box.transform, "TutorialBody",
            "<color=#F4D36A>Kontrol:</color>  <b>WASD</b> Bergerak  •  <b>Mouse</b> Putar Kamera  •  <b>[E]</b> Ambil / Buang Sampah, Buka Toko & Gerbang  •  <b>[Esc]</b> Jeda.\n\n" +
            "<color=#F4D36A>Tong Pemilahan:</color>  <b>HIJAU</b> = Organik  •  <b>KUNING</b> = Anorganik  •  <b>MERAH</b> = Sampah B3 (Salah tong = -5 Poin).\n\n" +
            "<color=#F4D36A>Zona 1 (Pinggiran):</color>  Pilah sampah Organik & Anorganik, bicara dengan Tetua Desa, lalu buka Gerbang Zona 2 (<b>150 Poin</b>).\n\n" +
            "<color=#F4D36A>Zona 2 (Bantaran Sungai):</color>  Waspada sampah <b>B3</b> (beli Sarung Tangan agar tidak melambat), bersihkan tepi sungai agar air kembali jernih, lalu buka Gerbang Zona 3 (<b>300 Poin</b>).\n\n" +
            "<color=#F4D36A>Zona 3 (Alun-Alun Balai Desa):</color>  Bersihkan alun-alun, kumpulkan <b>1500 Poin</b>, lalu beli <b>Renovasi Balai Desa</b> di Toko Tetua Desa untuk memenangkan permainan!\n\n" +
            "<color=#F4D36A>Tips Tas:</color>  Antrean tas memakai sistem <b>FIFO</b> (<i>First In First Out</i>) — perhatikan indikator slot di pojok kiri atas.",
            20f, TextAlignmentOptions.TopLeft, new Vector2(0.5f, 0.5f), new Vector2(0f, -8f), new Vector2(856f, 440f),
            VillageMenuStyle.CreamText, FontStyles.Normal, wrap: true);
        body.lineSpacing = 4f;

        Button closeButton = VillageMenuStyle.CreateStyledButton(box.transform, "CloseButton", "TUTUP", 22f,
            new Vector2(0.5f, 0f), new Vector2(0f, 54f), new Vector2(280f, 56f),
            VillageMenuStyle.ButtonVariant.Secondary);
        closeButton.onClick.AddListener(HideTutorial);

        return panel;
    }
}
