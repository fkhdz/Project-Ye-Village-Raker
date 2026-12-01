using System.Collections;
#if UNITY_EDITOR
using Input = VillageEditorInput;
#endif
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Mengatur alur cerita permainan mulai dari dialog pembuka, tutorial kontrol, hingga dialog tiap zona.
public class StoryFlow : MonoBehaviour
{
    public static StoryFlow Instance { get; private set; }

    public DialogueManager dialogueManager;
    public string levelSceneName = "Level1_Zona1_Pinggiran";

    private const string Level2SceneName = "Level2_Zona2_Pinggiran";
    private const string Level3SceneName = "Level3_Zona3_BalaiDesa";

    private GameObject tutorialRoot;
    private float tutorialOpenTime;

    // Mereset referensi singleton statis saat memulai sesi Play baru.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    public bool IsLevelExitAllowed => IsGateUnlocked("Zone2");

    // Memeriksa apakah akses gerbang zona tertentu telah terbuka sesuai alur cerita.
    public bool IsGateUnlocked(string gateId)
    {
        if (gateId == "Zone2") return StoryProgress.zone2GateUnlocked && StoryProgress.zone1FollowUpDone;
        if (gateId == "Zone3") return StoryProgress.zone3GateUnlocked;
        return false;
    }

    // Menjaga hanya satu instance StoryFlow yang aktif di scene.
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    // Memicu dialog pembuka, panel tutorial, atau pengenalan zona sesuai scene yang dimuat.
    private void Start()
    {
        if (dialogueManager == null) dialogueManager = DialogueManager.Instance;

        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName == levelSceneName)
        {
            if (StoryProgress.openingRequested && !StoryProgress.openingDone)
            {
                StoryProgress.openingRequested = false;
                if (dialogueManager != null)
                {
                    dialogueManager.Play("Opening", OnOpeningComplete);
                }
                else
                {
                    OnOpeningComplete();
                }
            }
            else if (!StoryProgress.openingRequested && !StoryProgress.openingDone)
            {
                // Pengaman bila scene diuji langsung dari Editor tanpa melewati MainMenu.
                StoryProgress.openingDone = true;
                StoryProgress.tutorialDone = true;
            }
            else if (StoryProgress.openingDone && !StoryProgress.tutorialDone)
            {
                StartTutorial();
            }
        }
        else if (sceneName == Level2SceneName && !StoryProgress.zone2IntroDone)
        {
            StartCoroutine(PlayZoneIntroDelayed("Zona2", 0.35f));
        }
        else if (sceneName == Level3SceneName && !StoryProgress.zone3IntroDone)
        {
            StartCoroutine(PlayZoneIntroDelayed("Zona3", 0.35f));
        }
    }

    // Menunggu jeda singkat sebelum memutar dialog pengenalan zona baru.
    private IEnumerator PlayZoneIntroDelayed(string sequenceId, float delaySeconds)
    {
        yield return new WaitForSeconds(delaySeconds);
        TryZoneIntro(sequenceId);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // Menutup panel tutorial kontrol ketika pemain menekan Spasi atau klik mouse.
    private void Update()
    {
        if (!StoryProgress.tutorialPanelOpen) return;
        if (Time.unscaledTime - tutorialOpenTime < 0.35f) return;
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0)) FinishTutorial();
    }

    private void OnOpeningComplete()
    {
        StoryProgress.openingDone = true;
        StartTutorial();
    }

    // Menampilkan panel petunjuk kontrol Zona 1 setelah dialog pembuka selesai.
    private void StartTutorial()
    {
        if (StoryProgress.tutorialDone || StoryProgress.tutorialPanelOpen) return;
        if (dialogueManager != null && dialogueManager.IsOpen) return;

        EnsureTutorialUI();
        StoryProgress.tutorialPanelOpen = true;
        tutorialOpenTime = Time.unscaledTime;
        tutorialRoot.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // Menutup panel tutorial kontrol dan mengarahkan pemain menemui Tetua Desa.
    private void FinishTutorial()
    {
        if (!StoryProgress.tutorialPanelOpen) return;

        StoryProgress.tutorialPanelOpen = false;
        tutorialRoot.SetActive(false);
        StoryProgress.tutorialDone = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        ShowFeedback("Kembali ke Tetua Desa di Pos TPS untuk menerima tugas.", new Color(1f, 0.86f, 0.46f), 5f);
    }

    // Memutar dialog arahan pertama dengan Tetua Desa sebelum Toko dan Gerbang Zona 2 terbuka.
    public bool TryElderInteraction()
    {
        if (!StoryProgress.tutorialDone || StoryProgress.zone1FollowUpDone) return false;
        if (dialogueManager == null || dialogueManager.IsOpen) return false;

        StoryProgress.zone1FollowUpDone = true;
        UIManager.instance?.ClearInteractionPrompt("TetuaShop");
        dialogueManager.Play("Zona1", () => ShowFeedback("Kerjakan pemilahan sampah, lalu buka Gate Zona 2.",
            new Color(0.65f, 1f, 0.72f), 4f));
        return true;
    }

    // Memutar dialog pengenalan saat pertama kali memasuki Zona 2 atau Zona 3.
    public void TryZoneIntro(string sequenceId)
    {
        if (dialogueManager == null || dialogueManager.IsOpen) return;

        if (sequenceId == "Zona2")
        {
            if (StoryProgress.zone2IntroDone) return;
            StoryProgress.zone2IntroDone = true;
            dialogueManager.Play("Zona2", () => ShowFeedback("Zona 2: waspadai sampah B3 tanpa sarung tangan.",
                new Color(1f, 0.78f, 0.52f), 4f));
            return;
        }

        if (sequenceId == "Zona3")
        {
            if (StoryProgress.zone3IntroDone) return;
            StoryProgress.zone3IntroDone = true;
            dialogueManager.Play("Zona3", () => ShowFeedback("Zona 3: area Balai Desa. Bersihkan sampah yang menumpuk.",
                new Color(0.65f, 1f, 0.72f), 4f));
        }
    }

    // Mencatat status terbukanya gerbang zona pada progres cerita statis.
    public void UnlockGate(string gateId)
    {
        if (gateId == "Zone2") StoryProgress.zone2GateUnlocked = true;
        if (gateId == "Zone3") StoryProgress.zone3GateUnlocked = true;
    }

    private static void ShowFeedback(string message, Color color, float duration)
    {
        UIManager.instance?.ShowFeedback(message, color, duration);
    }

    // Membangun panel UI petunjuk kontrol Zona 1 secara runtime.
    private void EnsureTutorialUI()
    {
        if (tutorialRoot != null) return;
        Canvas canvas = VillageMenuStyle.CreateOverlayCanvas(transform, "Tutorial_Canvas", 280);
        tutorialRoot = VillageMenuStyle.CreateFullScreenOverlay(canvas.transform, "TutorialOverlay", VillageMenuStyle.BackdropColor);
        Transform card = VillageMenuStyle.CreateFramedCard(tutorialRoot.transform, "TutorialBox", new Vector2(860, 440), true).transform;
        Vector2 top = new Vector2(.5f, 1);
        VillageMenuStyle.CreateTMPText(card, "Title", "PETUNJUK ZONA 1", 40, TextAlignmentOptions.Center, top,
            new Vector2(0, -60), new Vector2(770, 62), VillageMenuStyle.TitleGold, FontStyles.Bold);
        VillageMenuStyle.CreateGoldDivider(card, "Divider", top, new Vector2(0, -111), 490);
        VillageMenuStyle.CreateTMPText(card, "Body", "W A S D  = bergerak\nE  = ambil / buang sampah\nGerakkan mouse = mengatur kamera\n\nSelesaikan tutorial, lalu temui Tetua Desa.",
            27, TextAlignmentOptions.Center, top, new Vector2(0, -224), new Vector2(780, 210), VillageMenuStyle.CreamText, wrap: true);
        VillageMenuStyle.CreateBadge(card, "Continue", "[Spasi / Klik] Mengerti", new Vector2(.5f, 0),
            new Vector2(0, 52), new Vector2(280, 44));
        tutorialRoot.SetActive(false);
    }
}
