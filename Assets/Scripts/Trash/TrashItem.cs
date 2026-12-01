using System;
using UnityEngine;

// Menyimpan metadata kategori sampah, menganimasikan bobbing/rotasi, dan memicu event aktif TrashSpawner.
public class TrashItem : MonoBehaviour
{
    [Header("Data Sampah")]
    public TrashData data;

    [Header("Animasi Bobbing & Rotasi")]
    [Tooltip("Aktifkan animasi melayang dan berputar halus sebagai penanda dapat dipungut.")]
    public bool enableAnimation = true;
    public float rotationSpeed = 45f;
    public float bobbingSpeed = 2f;
    public float bobbingHeight = 0.08f;

    [Header("Display & Zone Metadata")]
    [Tooltip("Nama spesifik yang tampil di HUD, mis. 'Kaleng Soda'.")]
    public string displayName = "";

    [HideInInspector] public int originZone = 0;

    [Header("Kategori")]
    [Tooltip("Organik / Anorganik / B3. Jika kosong, memakai Tag GameObject.")]
    public string category = "";

    public static event Action<TrashItem> OnTrashDestroyed;
    public static event Action<TrashItem> OnTrashSpawned;

    private Vector3 initialPosition;
    private float randomPhase;

    // Menyelaraskan tag dan kategori sampah berdasarkan TrashData atau tag bawaan objek.
    private void Awake()
    {
        if (data != null && !string.IsNullOrEmpty(data.TagName))
        {
            if (!gameObject.CompareTag(data.TagName))
            {
                gameObject.tag = data.TagName;
            }
        }

        if (string.IsNullOrWhiteSpace(category))
        {
            if (gameObject.CompareTag("B3")) category = "B3";
            else if (gameObject.CompareTag("Anorganik")) category = "Anorganik";
            else if (gameObject.CompareTag("Organik")) category = "Organik";
        }
    }

    // Menyimpan posisi dasar bobbing dan melaporkan kemunculan sampah ke TrashSpawner.
    private void Start()
    {
        initialPosition = transform.position;
        randomPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);

        OnTrashSpawned?.Invoke(this);
    }

    // Memutar objek dan menggerakkan naik-turun halus sebagai penanda item yang bisa dipungut.
    private void Update()
    {
        if (!enableAnimation) return;

        transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.World);

        float newY = initialPosition.y + Mathf.Sin((Time.time * bobbingSpeed) + randomPhase) * bobbingHeight;
        transform.position = new Vector3(transform.position.x, newY, transform.position.z);
    }

    // Memberi tahu TrashSpawner saat sampah dipungut atau dihapus dari scene.
    private void OnDestroy()
    {
        OnTrashDestroyed?.Invoke(this);
    }

    // Mengembalikan nama tampilan item sampah atau fallback ke nama kategori.
    public string GetDisplayLabel()
    {
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            return displayName;
        }

        return "Sampah " + GetCategoryLabel();
    }

    // Mengembalikan label kategori sampah ("Organik", "Anorganik", atau "B3").
    public string GetCategoryLabel()
    {
        if (!string.IsNullOrWhiteSpace(category))
        {
            return category;
        }

        if (gameObject.CompareTag("B3")) return "B3";
        if (gameObject.CompareTag("Anorganik")) return "Anorganik";
        if (gameObject.CompareTag("Organik")) return "Organik";

        return "Sampah";
    }
}
