using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using Input = VillageEditorInput;
#endif

// Mengelola tas sampah Kades (FIFO), pengambilan dengan [E], kapasitas tas, dan debuff limbah B3.
public class TrashInventory : MonoBehaviour
{
    // Menyimpan metadata satu slot antrean sampah (indeks 0 keluar lebih dulu).
    public struct TrashQueueSlotInfo
    {
        public string category;
        public string displayName;
    }

    [Header("Kapasitas Tas")]
    public int maxCapacity = 1;
    public List<string> carriedTrash = new List<string>();

    [Header("Upgrade")]
    public bool hasThickGloves = false;

    public event System.Action OnInventoryChanged;

    private readonly List<TrashQueueSlotInfo> queueSlots = new List<TrashQueueSlotInfo>();

    private PlayerController playerController;
    private TrashSpawner trashSpawner;
    private GameObject currentTargetTrash = null;

    public bool IsB3SlowActive => carriedTrash.Contains("B3") && !hasThickGloves;
    public int QueueCount => carriedTrash.Count;

    // Mengambil referensi pengontrol pemain dan spawner di scene.
    private void Start()
    {
        playerController = GetComponent<PlayerController>();
        trashSpawner = FindFirstObjectByType<TrashSpawner>();
    }

    // Menyalin snapshot isi antrean tas ke buffer HUD agar bebas alokasi berulang.
    public void GetQueueSnapshot(List<TrashQueueSlotInfo> buffer)
    {
        if (buffer == null)
        {
            return;
        }

        buffer.Clear();
        SyncQueueSlots();

        for (int i = 0; i < queueSlots.Count; i++)
        {
            buffer.Add(queueSlots[i]);
        }
    }

    // Mengambil data slot terdepan tas yang siap dibuang saat menekan [E] di tong.
    public bool TryGetTopSlot(out TrashQueueSlotInfo slot)
    {
        SyncQueueSlots();

        if (queueSlots.Count > 0)
        {
            slot = queueSlots[0];
            return true;
        }

        slot = default(TrashQueueSlotInfo);
        return false;
    }

    // Memicu event pembaruan UI saat kapasitas tas berubah setelah membeli upgrade.
    public void NotifyCapacityChanged()
    {
        OnInventoryChanged?.Invoke();
    }

    // Menyelaraskan daftar metadata queueSlots dengan daftar kategori carriedTrash.
    private void SyncQueueSlots()
    {
        if (queueSlots.Count == carriedTrash.Count)
        {
            return;
        }

        List<TrashQueueSlotInfo> rebuilt = new List<TrashQueueSlotInfo>(carriedTrash.Count);
        for (int i = 0; i < carriedTrash.Count; i++)
        {
            TrashQueueSlotInfo info;
            if (i < queueSlots.Count && queueSlots[i].category == carriedTrash[i])
            {
                info = queueSlots[i];
            }
            else
            {
                info.category = carriedTrash[i];
                info.displayName = "Sampah " + carriedTrash[i];
            }

            rebuilt.Add(info);
        }

        queueSlots.Clear();
        queueSlots.AddRange(rebuilt);
    }

    // Mendeteksi objek sampah terdekat yang masuk trigger pemain dan menampilkan prompt pungut.
    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Organik") || other.CompareTag("Anorganik") || other.CompareTag("B3"))
        {
            currentTargetTrash = other.gameObject;
            Debug.Log("Tekan [E] untuk mengambil sampah " + currentTargetTrash.tag + ".");

            if (UIManager.instance != null)
            {
                if (carriedTrash.Count < maxCapacity)
                    UIManager.instance.SetInteractionPrompt("TrashPickup", BuildPickupPrompt(currentTargetTrash));
                else
                    UIManager.instance.SetInteractionPrompt("TrashPickup", "Tas Penuh! Buang ke Tong atau Upgrade di Toko");
            }
        }
    }

    // Menyusun teks petunjuk pungut yang menampilkan nama objek beserta kategori sampahnya.
    private static string BuildPickupPrompt(GameObject trash)
    {
        TrashItem item = trash.GetComponent<TrashItem>();
        if (item != null && !string.IsNullOrWhiteSpace(item.displayName))
        {
            return "[E] Pungut " + item.displayName + " (" + item.GetCategoryLabel() + ")";
        }

        return "[E] Pungut Sampah " + trash.tag;
    }

    // Membersihkan target sampah dan prompt ketika pemain menjauh dari sampah tersebut.
    private void OnTriggerExit(Collider other)
    {
        if (other.gameObject == currentTargetTrash)
        {
            currentTargetTrash = null;
            UIManager.instance?.ClearInteractionPrompt("TrashPickup");
        }
    }

    // Memproses tombol [E] untuk memungut sampah ke dalam tas selama kapasitas mencukupi.
    private void Update()
    {
        if (Time.timeScale == 0f || StoryProgress.IsGameplayInputBlocked) return;

        if (currentTargetTrash != null && Input.GetKeyDown(KeyCode.E))
        {
            if (carriedTrash.Count < maxCapacity)
            {
                string trashTag = currentTargetTrash.tag;
                TrashItem pickedItem = currentTargetTrash.GetComponent<TrashItem>();
                string pickedLabel = pickedItem != null && !string.IsNullOrWhiteSpace(pickedItem.displayName)
                    ? pickedItem.displayName
                    : "Sampah " + trashTag;

                SyncQueueSlots();
                carriedTrash.Add(trashTag);
                queueSlots.Add(new TrashQueueSlotInfo
                {
                    category = trashTag,
                    displayName = pickedLabel
                });

                if (trashSpawner == null)
                {
                    trashSpawner = FindFirstObjectByType<TrashSpawner>();
                }

                if (trashSpawner != null)
                {
                    trashSpawner.NotifyTrashPickedUp(pickedItem);
                }

                Destroy(currentTargetTrash);
                currentTargetTrash = null;

                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlaySFX(AudioManager.Instance.sfxPickup);
                }

                EvaluateB3Debuff();

                if (UIManager.instance != null)
                {
                    string msg = "Memungut " + pickedLabel + " (" + carriedTrash.Count + "/" + maxCapacity + ")";
                    if (trashTag == "B3" && !hasThickGloves)
                        msg += " - Gerak Melambat!";
                    UIManager.instance.ShowFeedback(msg, UIManager.GetTrashColor(trashTag));
                }

                UIManager.instance?.ClearInteractionPrompt("TrashPickup");

                OnInventoryChanged?.Invoke();

                Debug.Log("[Inventory] Mengambil sampah " + trashTag + ". Tas: " + carriedTrash.Count + " / " + maxCapacity);
            }
            else
            {
                UIManager.instance?.ShowFeedback("Tas Penuh! Pilah sampah ke tong dulu.", new Color(1f, 0.65f, 0f));

                Debug.Log("Tas Penuh!");
            }
        }
    }

    // Mengevaluasi dan menerapkan status perlambatan B3 pada PlayerController.
    public void EvaluateB3Debuff()
    {
        if (playerController == null)
        {
            playerController = GetComponent<PlayerController>();
        }

        if (playerController != null)
        {
            playerController.isSlowed = IsB3SlowActive;
        }
    }

    // Mengeluarkan sampah paling depan dari antrean FIFO tas saat dibuang ke tong.
    public string RemoveTopTrash()
    {
        if (carriedTrash.Count > 0)
        {
            string topTrash = carriedTrash[0];
            carriedTrash.RemoveAt(0);

            if (queueSlots.Count > 0)
            {
                queueSlots.RemoveAt(0);
            }

            SyncQueueSlots();

            EvaluateB3Debuff();

            OnInventoryChanged?.Invoke();

            return topTrash;
        }

        return "";
    }
}
