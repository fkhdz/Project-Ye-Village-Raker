using UnityEngine;

// Mendefinisikan tiga kategori sampah utama di dalam permainan.
public enum TrashType
{
    Organic,
    Inorganic,
    B3
}

// Menyimpan konfigurasi satu jenis variasi sampah sebagai ScriptableObject.
[CreateAssetMenu(fileName = "TrashData", menuName = "YeVillageRaker/Trash Data")]
public class TrashData : ScriptableObject
{
    [Tooltip("Nama tampilan sampah (contoh: Apel, Kulit Pisang, Botol Plastik).")]
    public string displayName;

    [Tooltip("Kategori sampah: Organic, Inorganic, atau B3.")]
    public TrashType type;

    [Tooltip("Prefab visual 3D untuk sampah ini.")]
    public GameObject prefab;

    [Tooltip("Poin dasar saat dipilah ke tong yang benar (default 10).")]
    public int pointValue = 10;

    // Mengembalikan tag GameObject Unity sesuai kategori sampah.
    public string TagName
    {
        get
        {
            switch (type)
            {
                case TrashType.Organic: return "Organik";
                case TrashType.Inorganic: return "Anorganik";
                case TrashType.B3: return "B3";
                default: return "Organik";
            }
        }
    }
}
