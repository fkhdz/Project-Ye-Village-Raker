using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Mengelola rintangan genangan lumpur yang memperlambat Kades bila belum memakai Sepatu Boots.
[DisallowMultipleComponent, RequireComponent(typeof(SphereCollider))]
public sealed class MudPuddleHazard : MonoBehaviour
{
    private const float FeedbackCooldown = 5.5f;
    private static float nextFeedbackTime;
    private static readonly HashSet<int> protectedScenes = new HashSet<int>();

    // Gerobak dan tubuh pemain bisa masuk/keluar genangan secara terpisah lewat collider masing-masing.
    private readonly Dictionary<Collider, PlayerController> contacts = new Dictionary<Collider, PlayerController>();
    private readonly List<Collider> expired = new List<Collider>();

    // Mereset state statis notifikasi lumpur saat sesi Play dimulai ulang.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetFeedback()
    {
        nextFeedbackTime = 0f;
        protectedScenes.Clear();
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    // Membersihkan catatan proteksi Boots untuk scene yang sudah ditutup.
    private static void OnSceneUnloaded(Scene scene) => protectedScenes.Remove(scene.handle);

    private void Reset() => ConfigureTrigger();
    private void Awake() => ConfigureTrigger();

    // Mengatur layer dan collider lumpur sebagai trigger agar tidak menghentikan kamera.
    private void ConfigureTrigger()
    {
        gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
        GetComponent<SphereCollider>().isTrigger = true;
    }

    // Mencatat kontak pemain saat memasuki genangan lumpur dan menampilkan umpan balik.
    private void OnTriggerEnter(Collider other)
    {
        if (!isActiveAndEnabled || contacts.ContainsKey(other)) return;
        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (player == null || !player.isActiveAndEnabled) return;

        bool firstContact = !contacts.ContainsValue(player);
        contacts.Add(other, player);
        player.EnterMud(this);
        if (firstContact) TryFeedback(player.HasMudProtection());
    }

    // Mempertahankan status lumpur selama pemain berada di atas area genangan.
    private void OnTriggerStay(Collider other)
    {
        if (!isActiveAndEnabled) return;
        if (!contacts.TryGetValue(other, out PlayerController player)) { OnTriggerEnter(other); return; }
        if (player == null || !player.isActiveAndEnabled) return;
        player.EnterMud(this);
        if (player.HasMudProtection() && !protectedScenes.Contains(gameObject.scene.handle)) TryFeedback(true);
    }

    // Menampilkan pesan perlindungan Boots atau peringatan perlambatan lumpur sesuai cooldown.
    private void TryFeedback(bool boots)
    {
        UIManager ui = UIManager.instance;
        if (ui == null || Time.unscaledTime < nextFeedbackTime) return;
        if (boots && !protectedScenes.Add(gameObject.scene.handle)) return;
        nextFeedbackTime = Time.unscaledTime + FeedbackCooldown;
        if (boots) ui.ShowFeedback("Sepatu Boots melindungimu melintasi lumpur!", new Color(0.55f, 0.88f, 0.63f));
        else ui.ShowFeedback("Terjebak lumpur! Pakai Sepatu Boots agar tidak melambat.", new Color(0.85f, 0.58f, 0.25f));
    }

    private void OnTriggerExit(Collider other) => RemoveContact(other);

    // Menghapus kontak collider dan mencabut efek lumpur bila seluruh collider pemain sudah keluar.
    private void RemoveContact(Collider other)
    {
        if (!contacts.TryGetValue(other, out PlayerController player)) return;
        contacts.Remove(other);
        if (player != null && !contacts.ContainsValue(player)) player.ExitMud(this);
    }

    // Membersihkan kontak collider yang dinonaktifkan atau dihancurkan mendadak saat permainan berjalan.
    private void FixedUpdate()
    {
        foreach (var pair in contacts)
            if (pair.Key == null || !pair.Key.enabled || !pair.Key.gameObject.activeInHierarchy || pair.Value == null)
                expired.Add(pair.Key);
        foreach (var col in expired) RemoveContact(col);
        expired.Clear();
    }

    // Mencabut efek lumpur dari seluruh pemain aktif ketika komponen dinonaktifkan.
    private void OnDisable()
    {
        foreach (PlayerController player in contacts.Values)
            if (player != null) player.ExitMud(this);
        contacts.Clear();
        expired.Clear();
    }
}
