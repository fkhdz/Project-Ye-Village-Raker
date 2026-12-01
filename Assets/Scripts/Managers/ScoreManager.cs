using UnityEngine;

// Menyimpan saldo poin global dan perhitungan transaksi poin pemain.
public class ScoreManager : MonoBehaviour
{
    public static ScoreManager instance;

    [Header("Poin")]
    public int currentPoin = 0;

    // Mereset referensi singleton statis saat memulai sesi Play baru.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        instance = null;
    }

    // Menjaga hanya satu instance ScoreManager yang aktif di scene.
    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
    }

    // Memasang HUD poin fallback bila UIManager tidak tersedia pada scene.
    private void Start()
    {
        if (Object.FindFirstObjectByType<UIManager>() == null && GetComponent<ScoreHUD>() == null)
        {
            gameObject.AddComponent<ScoreHUD>();
        }
    }

    // Menambah poin standar untuk setiap sampah yang dipilah ke tong yang tepat.
    public void AddScore(string trashType)
    {
        if (trashType == "Organik" || trashType == "Anorganik" || trashType == "B3")
        {
            currentPoin += 10;
        }

        Debug.Log("Poin Bertambah! Total: " + currentPoin);
    }

    // Mengurangi poin saat pemain membuang sampah ke tong yang salah tanpa menjadi negatif.
    public void DeductScore(int penaltyAmount = 5)
    {
        currentPoin = Mathf.Max(0, currentPoin - penaltyAmount);

        Debug.Log("Salah Tong! Poin Dikurangi. Total: " + currentPoin);
    }

    // Memotong saldo poin bila mencukupi untuk membeli upgrade atau membuka gerbang.
    public bool TrySpend(int amount)
    {
        if (amount <= 0 || currentPoin < amount) return false;
        currentPoin -= amount;
        return true;
    }
}
