using UnityEngine;
#if UNITY_EDITOR
using Input = VillageEditorInput;
#endif
using UnityEngine.SceneManagement;

/// <summary>
/// Interaksi tong sampah (sesuai dokumen 04).
/// Dipasang pada ketiga tong: Hijau (Organik), Kuning (Anorganik), Merah (B3).
/// Pemain membuang sampah paling atas dari tas saat menekan [E] di dekat tong.
/// Modul 13: Interaction Prompt, Toast Feedback, dan World Label 3D.
/// </summary>
public class TrashBin : MonoBehaviour
{
    [Header("Jenis Tong")]
    [Tooltip("Isi \"Organik\", \"Anorganik\", atau \"B3\" sesuai jenis tong.")]
    public string acceptedTrashTag;

    private bool isPlayerInRange = false;
    private TrashInventory playerInventory;

    private void Start()
    {
        // Fitur 4: World-Space 3D Billboard Label
        string labelText = "";
        Color labelColor = Color.gray;

        switch (acceptedTrashTag)
        {
            case "Organik":
                labelText = "TONG ORGANIK";
                ColorUtility.TryParseHtmlString("#2E7D32", out labelColor);
                break;
            case "Anorganik":
                labelText = "TONG ANORGANIK";
                ColorUtility.TryParseHtmlString("#F9A825", out labelColor);
                break;
            case "B3":
                labelText = "TONG B3";
                ColorUtility.TryParseHtmlString("#C62828", out labelColor);
                break;
        }

        if (!string.IsNullOrEmpty(labelText) && GetComponentInChildren<WorldLabelBillboard>(true) == null)
        {
            // Modul 14 & Fase 22: tinggi label di atas tutup kubah (~1.10m) dan di bawah atap kanopi TPS.
            WorldLabelBillboard.CreateLabel(transform, labelText, labelColor, new Vector3(0f, 1.65f, 0f));
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInRange = true;
            playerInventory = other.GetComponent<TrashInventory>();

            UIManager.instance?.SetInteractionPrompt("Bin_" + acceptedTrashTag, "[E] Buang ke Tong " + acceptedTrashTag);

            Debug.Log("Tekan [E] untuk membuang sampah ke tong " + acceptedTrashTag + ".");
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInRange = false;
            playerInventory = null;

            UIManager.instance?.ClearInteractionPrompt("Bin_" + acceptedTrashTag);
        }
    }

    private void Update()
    {
        if (Time.timeScale == 0f || StoryProgress.IsGameplayInputBlocked) return;

        if (!isPlayerInRange || !Input.GetKeyDown(KeyCode.E))
        {
            return;
        }

        if (playerInventory == null)
        {
            return;
        }

        // Cek tas kosong sebelum RemoveTopTrash
        if (playerInventory.carriedTrash.Count == 0)
        {
            UIManager.instance?.ShowFeedback("Tas masih kosong! Pungut sampah dulu.", new Color(0.9f, 0.9f, 0.4f));
            Debug.Log("Tas kosong, tidak ada sampah untuk dibuang.");
            return;
        }

        string thrownTrash = playerInventory.RemoveTopTrash();

        if (string.IsNullOrEmpty(thrownTrash))
        {
            return;
        }

        if (ScoreManager.instance == null)
        {
            Debug.LogError("[TrashBin] ScoreManager tidak ditemukan. Pastikan GameObject GameManager memiliki komponen ScoreManager.");
            return;
        }

        if (thrownTrash == acceptedTrashTag)
        {
            bool bonusMesin = (thrownTrash == "Organik" && ScoreManager.instance.hasCompostMachine)
                || (thrownTrash == "Anorganik" && ScoreManager.instance.hasPressMachine);
            int earnedPoints = bonusMesin ? 20 : 10;

            ScoreManager.instance.AddScore(thrownTrash);

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX(AudioManager.Instance.sfxCorrect);
            }

            if (VFXManager.instance != null)
            {
                VFXManager.instance.PlayCorrectVFX(transform.position + Vector3.up * 2f);
            }

            bool isZona2 = Zona2WaterPurificationController.Instance != null
                || string.Equals(SceneManager.GetActiveScene().name, "Level2_Zona2_Pinggiran", System.StringComparison.OrdinalIgnoreCase);
            bool riverMilestoneTriggered = false;
            int zona2Total = 0;
            int zona2Target = Zona2WaterPurificationController.Instance != null
                ? Zona2WaterPurificationController.Instance.FullCleanTarget
                : 20;

            if (isZona2)
            {
                zona2Total = Zona2WaterPurificationController.RegisterTrashDisposed(1, out riverMilestoneTriggered);
            }

            // Toast feedback: pilah benar (jangan timpa toast milestone sungai 50%/100%)
            if (UIManager.instance != null && !riverMilestoneTriggered)
            {
                string msg = "+" + earnedPoints + " Poin! Pilah " + acceptedTrashTag + " Benar!";
                Color feedColor = new Color(0.4f, 0.73f, 0.42f);
                if (bonusMesin)
                {
                    msg += " (Bonus Mesin)";
                    feedColor = new Color(1f, 0.84f, 0.31f);
                }

                if (isZona2 && zona2Total < zona2Target)
                {
                    msg += " | Sungai Jernih: " + zona2Total + "/" + zona2Target + " sampah";
                }

                UIManager.instance.ShowFeedback(msg, feedColor);
            }

            Debug.Log("Buang sampah " + thrownTrash + " ke tong " + acceptedTrashTag + " (benar).");
        }
        else
        {
            ScoreManager.instance.DeductScore(5);

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX(AudioManager.Instance.sfxWrong);
            }

            if (VFXManager.instance != null)
            {
                VFXManager.instance.PlayWrongVFX(transform.position + Vector3.up * 2f);
            }

            // Toast feedback: pilah salah
            UIManager.instance?.ShowFeedback("-5 Poin! Salah Tong! (" + thrownTrash + " bukan " + acceptedTrashTag + ")", new Color(1f, 0.32f, 0.32f));

            Debug.Log("Buang sampah " + thrownTrash + " ke tong " + acceptedTrashTag + " (salah).");
        }
    }
}
