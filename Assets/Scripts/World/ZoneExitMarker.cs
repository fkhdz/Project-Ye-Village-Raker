using UnityEngine;
#if UNITY_EDITOR
using Input = VillageEditorInput;
#endif
using UnityEngine.Events;
using UnityEngine.SceneManagement;

// Mengatur portal perpindahan antar scene beserta validasi akses gerbang dan penyimpanan sesi.
[RequireComponent(typeof(BoxCollider))]
public class ZoneExitMarker : MonoBehaviour
{
    [Header("Tujuan Scene")]
    [Tooltip("Nama scene yang akan dimuat saat keluar dari zona ini.")]
    public string targetSceneName = "Level2_Zona2_Pinggiran";

    [Tooltip("Teks prompt saat pemain berada di portal.")]
    public string portalLabel = "Lanjut ke Zona Berikutnya";

    [Tooltip("Jika true, portal hanya bisa dipakai setelah akses zona berikutnya terbuka.")]
    public bool requireZoneAccess = true;

    [Tooltip("ID gate yang harus terbuka jika requireZoneAccess aktif.")]
    public string requiredGateId = "Zone2";

    [Header("Metode Transisi")]
    [Tooltip("Jika true, langsung pindah scene saat menyentuh trigger. Jika false, butuh menekan tombol [E].")]
    public bool loadOnEnter = false;

    [Header("Syarat Poin (Opsional)")]
    [Tooltip("Jika true, pemain harus memiliki minimal poin tertentu untuk dapat keluar.")]
    public bool requireTargetScore = false;

    [Tooltip("Jumlah poin minimal yang dibutuhkan jika requireTargetScore aktif.")]
    public int requiredScore = 250;

    [Header("Event")]
    public UnityEvent OnPlayerEnter;
    public UnityEvent OnZoneExitTriggered;

    [Header("Visual Gizmo")]
    public Color gizmoColor = new Color(0.2f, 0.5f, 1f, 0.4f);

    private bool isPlayerInside = false;

    // Memastikan collider portal selalu bertipe trigger.
    private void Awake()
    {
        BoxCollider col = GetComponent<BoxCollider>();
        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    // Menangani masuknya Kades ke area portal dan menampilkan petunjuk perpindahan zona.
    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        isPlayerInside = true;
        OnPlayerEnter?.Invoke();

        if (!HasZoneAccess())
        {
            UIManager.instance?.ClearInteractionPrompt("ZoneExit");
            return;
        }

        if (loadOnEnter)
        {
            TryExecuteExit();
        }
        else
        {
            string label = string.IsNullOrEmpty(portalLabel) ? "Lanjut ke Zona Berikutnya" : portalLabel;
            string promptMsg = "[E] " + label + (requireZoneAccess ? " (" + targetSceneName + ")" : "");
            if (requireTargetScore && ScoreManager.instance != null && ScoreManager.instance.currentPoin < requiredScore)
            {
                promptMsg = "Butuh " + requiredScore + " Poin untuk Lanjut (Saat ini: " + ScoreManager.instance.currentPoin + ")";
            }

            UIManager.instance?.SetInteractionPrompt("ZoneExit", promptMsg);
        }
    }

    // Menghapus petunjuk interaksi portal ketika pemain meninggalkan area trigger.
    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        isPlayerInside = false;
        UIManager.instance?.ClearInteractionPrompt("ZoneExit");
    }

    // Memproses tombol [E] untuk berpindah zona saat pemain berdiri di depan portal.
    private void Update()
    {
        if (loadOnEnter || !isPlayerInside) return;
        if (!HasZoneAccess()) return;
        if (Time.timeScale == 0f || StoryProgress.IsGameplayInputBlocked) return;

        if (Input.GetKeyDown(KeyCode.E))
        {
            TryExecuteExit();
        }
    }

    private bool HasZoneAccess()
    {
        if (!requireZoneAccess) return true;

        string gateKey = string.IsNullOrEmpty(requiredGateId) ? "Zone2" : requiredGateId;
        if (StoryFlow.Instance != null)
        {
            return StoryFlow.Instance.IsGateUnlocked(gateKey);
        }

        if (gateKey == "Zone2") return StoryProgress.zone2GateUnlocked && StoryProgress.zone1FollowUpDone;
        if (gateKey == "Zone3") return StoryProgress.zone3GateUnlocked;
        return false;
    }

    private string GetGateDisplayName()
    {
        string gateKey = string.IsNullOrEmpty(requiredGateId) ? "Zone2" : requiredGateId;
        if (gateKey == "Zone2") return "Zona 2";
        if (gateKey == "Zone3") return "Zona 3";
        return gateKey;
    }

    // Memvalidasi akses gerbang dan poin lalu menyimpan sesi sebelum memuat scene tujuan.
    public void TryExecuteExit()
    {
        if (!HasZoneAccess())
        {
            UIManager.instance?.ShowFeedback(
                "Buka Gerbang " + GetGateDisplayName() + " terlebih dahulu.",
                new Color(1f, 0.45f, 0.4f));
            return;
        }

        if (requireTargetScore && ScoreManager.instance != null)
        {
            if (ScoreManager.instance.currentPoin < requiredScore)
            {
                UIManager.instance?.ShowFeedback(
                    "Poin belum cukup! Kumpulkan minimal " + requiredScore + " poin untuk membuka jalan.",
                    new Color(1f, 0.4f, 0.4f));
                return;
            }
        }

        if (string.IsNullOrEmpty(targetSceneName) || !Application.CanStreamedLevelBeLoaded(targetSceneName))
        {
            Debug.LogError("[ZoneExitMarker] Scene target '" + targetSceneName + "' tidak ditemukan atau belum ditambahkan ke Build Settings!");
            UIManager.instance?.ShowFeedback(
                "Zona berikutnya (" + targetSceneName + ") belum tersedia.",
                new Color(1f, 0.8f, 0.2f));
            return;
        }

        UIManager.instance?.ClearInteractionPrompt("ZoneExit");

        GameSession.SaveFromCurrentScene();

        OnZoneExitTriggered?.Invoke();

        Debug.Log("[ZoneExitMarker] Berpindah ke scene: " + targetSceneName);
        SceneManager.LoadScene(targetSceneName, LoadSceneMode.Single);
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        BoxCollider col = GetComponent<BoxCollider>();
        if (col == null) return;

        Gizmos.matrix = transform.localToWorldMatrix;

        Color fill = gizmoColor;
        fill.a = 0.15f;
        Gizmos.color = fill;
        Gizmos.DrawCube(col.center, col.size);

        Color wire = gizmoColor;
        wire.a = 0.8f;
        Gizmos.color = wire;
        Gizmos.DrawWireCube(col.center, col.size);
    }
#endif
}
