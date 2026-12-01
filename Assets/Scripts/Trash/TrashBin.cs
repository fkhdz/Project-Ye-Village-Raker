using UnityEngine;
#if UNITY_EDITOR
using Input = VillageEditorInput;
#endif
using UnityEngine.SceneManagement;

// Mengatur validasi pembuangan sampah, penambahan poin, dan progres kebersihan sungai Zona 2.
public class TrashBin : MonoBehaviour
{
    [Header("Jenis Tong")]
    [Tooltip("Isi \"Organik\", \"Anorganik\", atau \"B3\" sesuai jenis tong.")]
    public string acceptedTrashTag;

    private bool isPlayerInRange = false;
    private TrashInventory playerInventory;

    // Memasang label 3D di atas tong sampah apabila belum terpasang pada hierarki tong.
    private void Start()
    {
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
            WorldLabelBillboard.CreateLabel(transform, labelText, labelColor, new Vector3(0f, 1.65f, 0f));
        }
    }

    // Menandai pemain berada di jangkauan tong dan menampilkan prompt tombol [E].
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

    // Menghapus referensi tas dan petunjuk interaksi saat pemain meninggalkan area tong.
    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInRange = false;
            playerInventory = null;

            UIManager.instance?.ClearInteractionPrompt("Bin_" + acceptedTrashTag);
        }
    }

    // Memproses pembuangan sampah paling depan dari tas ke tong saat tombol [E] ditekan.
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

            if (UIManager.instance != null && !riverMilestoneTriggered)
            {
                string msg = "+10 Poin! Pilah " + acceptedTrashTag + " Benar!";
                Color feedColor = new Color(0.4f, 0.73f, 0.42f);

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

            UIManager.instance?.ShowFeedback("-5 Poin! Salah Tong! (" + thrownTrash + " bukan " + acceptedTrashTag + ")", new Color(1f, 0.32f, 0.32f));

            Debug.Log("Buang sampah " + thrownTrash + " ke tong " + acceptedTrashTag + " (salah).");
        }
    }
}
