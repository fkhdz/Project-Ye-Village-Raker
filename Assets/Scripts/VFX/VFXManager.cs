using UnityEngine;

// Mengatur pemutaran efek partikel untuk pemilahan, pembelian upgrade, dan renovasi Balai Desa.
public class VFXManager : MonoBehaviour
{
    public static VFXManager instance;

    [Header("Prefab Efek")]
    [Tooltip("Konfeti hijau saat pemilahan benar.")]
    public GameObject vfxCorrect;

    [Tooltip("Asap merah saat pemilahan salah.")]
    public GameObject vfxWrong;

    [Tooltip("Kilauan bintang saat membeli upgrade.")]
    public GameObject vfxUpgrade;

    [Tooltip("Efek besar saat Balai Desa direnovasi.")]
    public GameObject vfxRenovation;

    // Mereset referensi singleton statis saat memulai sesi Play baru.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        instance = null;
    }

    // Menjaga hanya satu instance VFXManager yang aktif pada scene.
    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
    }

    // Memunculkan prefab VFX di posisi target dan menghancurkannya setelah durasi selesai.
    public void PlayVFX(GameObject vfxPrefab, Vector3 spawnPosition)
    {
        if (vfxPrefab == null)
        {
            return;
        }

        GameObject vfxInstance = Instantiate(vfxPrefab, spawnPosition, Quaternion.identity);
        ParticleSystem particle = vfxInstance.GetComponent<ParticleSystem>();

        if (particle != null)
        {
            particle.Play();
            Destroy(vfxInstance, particle.main.duration);
        }
        else
        {
            Destroy(vfxInstance, 2f);
        }
    }

    // Memainkan efek konfeti hijau untuk pemilahan benar.
    public void PlayCorrectVFX(Vector3 position)
    {
        PlayVFX(vfxCorrect, position);
    }

    // Memainkan efek asap peringatan untuk pemilahan salah.
    public void PlayWrongVFX(Vector3 position)
    {
        PlayVFX(vfxWrong, position);
    }

    // Memainkan efek kilauan bintang saat pembelian upgrade berhasil.
    public void PlayUpgradeVFX(Vector3 position)
    {
        PlayVFX(vfxUpgrade, position);
    }

    // Memainkan efek selebrasi saat renovasi Balai Desa selesai.
    public void PlayRenovationVFX(Vector3 position)
    {
        PlayVFX(vfxRenovation, position);
    }
}
