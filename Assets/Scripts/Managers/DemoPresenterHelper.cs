using System;
#if UNITY_EDITOR
using Input = VillageEditorInput;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Modul 14: Demo Presenter Mode untuk pengujian cepat dan presentasi kelas.
/// F7 = +3 langkah purifikasi air Zona 2 (Modul 17).
/// F8 = spawn 3 sampah uji, F9 = +500 poin, F10 = teleport ke Balai Desa.
/// Shift + F10 = langsung TriggerVictory().
/// </summary>
public class DemoPresenterHelper : MonoBehaviour
{
    public bool enableDemoShortcuts = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        // Pastikan helper tetap ada setelah scene di-reload (Main Lagi / Menu Utama).
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureInstanceExists();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureInstanceExists();
    }

    private static void EnsureInstanceExists()
    {
        if (UnityEngine.Object.FindFirstObjectByType<DemoPresenterHelper>() != null)
        {
            return;
        }

        GameObject helperObj = new GameObject("DemoPresenterHelper");
        helperObj.AddComponent<DemoPresenterHelper>();
    }

    private void Update()
    {
        if (!enableDemoShortcuts)
        {
            return;
        }

        // Dialog, tutorial, toko, pause, dan victory semuanya memblokir shortcut demo.
        if (StoryProgress.IsGameplayInputBlocked || Time.timeScale <= 0f)
        {
            return;
        }

        // Hanya aktif di scene gameplay, bukan saat pause atau setelah victory.
        if (ScoreManager.instance == null)
        {
            return;
        }

        if (PauseMenu.isPaused)
        {
            return;
        }

        if (GameManager.instance != null && GameManager.instance.IsVictory)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.F7))
        {
            AddDemoWaterCleanStep();
        }

        if (Input.GetKeyDown(KeyCode.F8))
        {
            SpawnDemoTrash();
        }

        if (Input.GetKeyDown(KeyCode.F9))
        {
            AddDemoPoints();
        }

        if (Input.GetKeyDown(KeyCode.F10))
        {
            HandleTeleportOrVictory();
        }
    }

    private void AddDemoWaterCleanStep()
    {
        Zona2WaterPurificationController water = UnityEngine.Object.FindFirstObjectByType<Zona2WaterPurificationController>();
        if (water == null)
        {
            Debug.Log("[DemoPresenter] Fitur purifikasi air tidak tersedia di zona ini.");
            ShowToast("[DEMO] Purifikasi air SDG 6 hanya tersedia di Zona 2.", HexColor("#FFB74D"));
            return;
        }

        int before = water.CleanedCount;
        water.AddDebugCleanStep(3);
        int after = water.CleanedCount;
        int half = water.HalfCleanTarget;
        int full = water.FullCleanTarget;
        bool crossedMilestone = (before < half && after >= half) || (before < full && after >= full);
        if (!crossedMilestone)
        {
            ShowToast("[DEMO] Sungai Zona 2 +3 Langkah (" + after + "/" + full + " sampah)", HexColor("#4DD0E1"));
        }
    }

    private void SpawnDemoTrash()
    {
        TrashSpawner spawner = UnityEngine.Object.FindFirstObjectByType<TrashSpawner>();
        if (spawner == null || !spawner.HasAnyPrefab())
        {
            ShowToast("[DEMO] TrashSpawner / prefab sampah belum siap.", HexColor("#FF5252"));
            return;
        }

        int spawned = spawner.SpawnRandomBatch(3);
        if (spawned > 0)
        {
            string msg = spawner.IsZona1Scene()
                ? "[DEMO] " + spawned + " Sampah Acak (Organik & Anorganik) Disebar di Zona 1"
                : "[DEMO] " + spawned + " Sampah Acak (Organik, Anorganik, B3) Disebar di Arena";
            ShowToast(msg, HexColor("#4DD0E1"));
        }
        else
        {
            ShowToast("[DEMO] Tidak ditemukan ruang kosong aman untuk spawn sampah acak.", HexColor("#FFB74D"));
        }
    }

    private void AddDemoPoints()
    {
        ScoreManager.instance.currentPoin += 500;

        if (AudioManager.Instance != null && AudioManager.Instance.sfxCorrect != null)
        {
            AudioManager.Instance.PlaySFX(AudioManager.Instance.sfxCorrect);
        }

        ShowToast("[DEMO] +500 Poin Ditambahkan (Total: " + ScoreManager.instance.currentPoin + ")",
            HexColor("#FFD54F"));
    }

    private void HandleTeleportOrVictory()
    {
        bool allowBalaiDesa = GameManager.instance != null && GameManager.instance.allowBalaiDesaVictory;
        bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        if (shiftHeld)
        {
            if (allowBalaiDesa)
            {
                GameManager.instance.TriggerVictory();
            }
            else
            {
                Debug.Log("[DemoPresenter] Shortcut Victory dinonaktifkan di luar Zona 3.");
                ShowToast("Shortcut Victory hanya aktif di Zona 3 (Balai Desa).", HexColor("#FFB74D"));
            }
            return;
        }

        if (!allowBalaiDesa)
        {
            Debug.Log("[DemoPresenter] Teleport Balai Desa dilewati karena berada di luar Zona 3.");
            ShowToast("Balai Desa berada di Zona 3 (Level3_Zona3_BalaiDesa).", HexColor("#FFB74D"));
            return;
        }

        TeleportToBalaiDesa();
    }

    private void TeleportToBalaiDesa()
    {
        Transform player = GetPlayerTransform();
        if (player == null)
        {
            ShowToast("[DEMO] Player Kades tidak ditemukan.", HexColor("#FF5252"));
            return;
        }

        Transform building = FindBalaiDesaTransform();
        if (building == null)
        {
            ShowToast("[DEMO] Balai Desa tidak ditemukan di scene.", HexColor("#FF5252"));
            return;
        }

        Vector3 forward = building.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f)
        {
            forward = Vector3.forward;
        }
        forward.Normalize();

        Vector3 targetPosition = building.position + forward * 6f;
        targetPosition.y = player.position.y;

        Rigidbody playerBody = player.GetComponent<Rigidbody>();
        if (playerBody != null)
        {
            playerBody.position = targetPosition;
        }
        else
        {
            player.position = targetPosition;
        }

        Vector3 lookDirection = building.position - targetPosition;
        lookDirection.y = 0f;
        if (lookDirection.sqrMagnitude > 0.001f)
        {
            player.rotation = Quaternion.LookRotation(lookDirection.normalized, Vector3.up);
        }

        ShowToast("[DEMO] Pindah ke Zona Balai Desa", Color.white);
    }

    private static Transform FindBalaiDesaTransform()
    {
        GameManager gm = GameManager.instance;
        if (gm != null)
        {
            if (gm.balaiDesaMegah != null && gm.balaiDesaMegah.activeInHierarchy)
            {
                return gm.balaiDesaMegah.transform;
            }

            if (gm.balaiDesaRusak != null)
            {
                return gm.balaiDesaRusak.transform;
            }

            if (gm.balaiDesaMegah != null)
            {
                return gm.balaiDesaMegah.transform;
            }
        }

        GameObject fallback = GameObject.Find("BalaiDesa_Rusak");
        return fallback != null ? fallback.transform : null;
    }

    private static Transform GetPlayerTransform()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            return player.transform;
        }

        PlayerController controller = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        return controller != null ? controller.transform : null;
    }

    private static void ShowToast(string message, Color color)
    {
        if (UIManager.instance != null)
        {
            UIManager.instance.ShowFeedback(message, color, 2.2f);
        }
    }

    private static Color HexColor(string hex)
    {
        Color color;
        if (ColorUtility.TryParseHtmlString(hex, out color))
        {
            return color;
        }

        return Color.white;
    }
}
