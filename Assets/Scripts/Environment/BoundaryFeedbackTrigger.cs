using UnityEngine;

// Menampilkan pesan peringatan saat pemain menyentuh batas wilayah desa atau tepi sungai.
[RequireComponent(typeof(Collider))]
public class BoundaryFeedbackTrigger : MonoBehaviour
{
    [SerializeField] private string warningMessage = "Batas Wilayah Desa Sukamaju";
    [SerializeField] private float cooldownSeconds = 2.5f;

    [Tooltip("Durasi banner peringatan tampil di layar.")]
    [SerializeField] private float displayDuration = 2.2f;

    private float nextAllowedTime = 0f;

    private static readonly Color WarningColor = new Color(0.85f, 0.62f, 0.12f, 1f);

    // Memastikan collider trigger aktif otomatis saat komponen dipasang.
    private void Reset()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    // Mengirim notifikasi batas wilayah ketika pemain memasuki area trigger.
    private void OnTriggerEnter(Collider other)
    {
        TryNotify(other);
    }

    // Mengirim ulang notifikasi batas wilayah secara berkala selama pemain berada di tepi batas.
    private void OnTriggerStay(Collider other)
    {
        TryNotify(other);
    }

    // Memvalidasi objek pemain dan cooldown sebelum menampilkan toast peringatan.
    private void TryNotify(Collider other)
    {
        if (other == null)
        {
            return;
        }

        if (!other.CompareTag("Player") && other.GetComponentInParent<PlayerController>() == null)
        {
            return;
        }

        if (Time.time < nextAllowedTime)
        {
            return;
        }

        nextAllowedTime = Time.time + Mathf.Max(0.1f, cooldownSeconds);

        if (UIManager.instance != null)
        {
            UIManager.instance.ShowFeedback(warningMessage, WarningColor, displayDuration);
        }
        else
        {
            Debug.Log("[Boundary] " + warningMessage);
        }
    }
}
