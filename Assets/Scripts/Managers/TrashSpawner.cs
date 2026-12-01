using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Mengatur pemunculan sampah acak di semua zona dengan validasi anti-tumpuk dan anti-bangunan.
public class TrashSpawner : MonoBehaviour
{
    public enum SpawnerMode
    {
        AreaVolume,
        LegacyPoints,
        ZonaQuota
    }

    [Header("Mode Spawner")]
    public SpawnerMode mode = SpawnerMode.AreaVolume;

    [Header("Area Spawn (Volume)")]
    public TrashSpawnArea[] spawnAreas;

    [Header("Pool Data Sampah")]
    public List<TrashData> organicPool = new List<TrashData>();
    public List<TrashData> inorganicPool = new List<TrashData>();
    public List<TrashData> b3Pool = new List<TrashData>();

    [Header("Jumlah & Interval Spawn")]
    [Tooltip("Jika sampah aktif di bawah batas ini, lakukan burst spawn cepat.")]
    [Range(1, 30)] public int minActiveTrash = 10;

    [Tooltip("Jeda waktu antar pemunculan normal dalam detik (default 6).")]
    public float spawnInterval = 6f;

    [Tooltip("Status apakah pemunculan sedang aktif.")]
    public bool isSpawning = true;

    [Header("Peluang Bobot Sampah")]
    [Tooltip("Peluang muncul sampah Organik (default 50).")]
    [Range(0, 100)] public int organicWeight = 50;

    [Tooltip("Peluang muncul sampah Anorganik (default 50).")]
    [Range(0, 100)] public int inorganicWeight = 50;

    [Tooltip("Peluang muncul sampah B3. Tetap 0 di Level 1 dan aktif mulai Level 2.")]
    [Range(0, 100)] public int b3Weight = 0;

    [Header("Jarak & Physics")]
    [Tooltip("Jarak minimal antar sampah agar tidak bertumpuk (meter).")]
    public float minDistanceBetweenTrash = 2.4f;

    [Tooltip("Layer tanah untuk raycast.")]
    public LayerMask groundLayer;

    [Tooltip("Layer pagar, rumah, dan rintangan untuk deteksi tabrakan.")]
    public LayerMask blockingLayers;

    [Tooltip("Maksimal percobaan mencari posisi valid sebelum menyerah tanpa error.")]
    public int maxPlacementAttempts = 28;

    [Header("Zona Larangan (Exclusion Zones)")]
    public Vector3 tpsCenter = new Vector3(0f, 0f, 4f);
    public float tpsExclusionRadius = 4f;

    public Vector3 tetuaCenter = new Vector3(-9f, 0f, 3f);
    public float tetuaExclusionRadius = 3f;

    public Vector3 playerSpawnCenter = new Vector3(10f, 0f, -12f);
    public float playerSpawnExclusionRadius = 3f;

    [Header("Tutorial Starter Trash")]
    [Tooltip("Menjamin minimal 1 Organik dan 1 Anorganik saat populasi acak awal dibuat.")]
    public bool spawnStarterTrash = true;

    [Header("Debug & Seed")]
    public bool useFixedSeed = false;
    public int seed = 0;

    [Header("Hierarchy Container")]
    [Tooltip("Parent transform untuk menampung sampah hasil spawn.")]
    public Transform trashContainer;

    [Header("Pool Tambahan (Legacy)")]
    public GameObject[] trashPrefabs;
    public Transform[] spawnPoints;

    [Header("Variasi Prefab per Kategori")]
    public GameObject[] organicPrefabs;
    public GameObject[] anorganicPrefabs;
    public GameObject[] b3Prefabs;

    [Header("Prefab Tunggal (Fallback)")]
    public GameObject organicPrefab;
    public GameObject anorganicPrefab;
    public GameObject b3Prefab;

    [Header("Titik Spawn 3 Zona")]
    public Transform[] zona1SpawnPoints;
    public Transform[] zona2SpawnPoints;
    public Transform[] zona3SpawnPoints;
    public int maxTrashOnMap = 15;

    private readonly List<GameObject> activeTrashList = new List<GameObject>();
    private readonly List<Transform> protectedLandmarks = new List<Transform>();
    private Transform cachedPlayer;
    private Coroutine spawnCoroutine;

    // Mengembalikan jumlah sampah aktif yang masih berada di scene.
    public int ActiveTrashCount
    {
        get
        {
            CleanActiveTrashList();
            return activeTrashList.Count;
        }
    }

    // Mendaftarkan listener spawn/hapus sampah agar daftar aktif selalu akurat.
    private void OnEnable()
    {
        TrashItem.OnTrashSpawned += HandleTrashSpawned;
        TrashItem.OnTrashDestroyed += HandleTrashDestroyed;
    }

    // Melepas listener spawn/hapus sampah saat komponen nonaktif.
    private void OnDisable()
    {
        TrashItem.OnTrashSpawned -= HandleTrashSpawned;
        TrashItem.OnTrashDestroyed -= HandleTrashDestroyed;
    }

    [Header("Kepadatan Map Luas")]
    [Tooltip("Jumlah objek sampah awal saat Start.")]
    public int initialSpawnCount = 28;
    [Tooltip("Batas maksimum sampah aktif di map. Jika 0, memakai maxTrashOnMap.")]
    public int maxActiveTrash = 34;
    [Tooltip("Radius minimum antar sampah agar tidak menumpuk.")]
    public float occupiedRadius = 2.4f;
    [Tooltip("Offset XZ acak saat spawn agar penempatan terlihat natural.")]
    public float spawnOffsetJitter = 1.35f;

    [Header("Kuota Per Zona")]
    [Min(0)] public int zona1Target = 7;
    [Min(0)] public int zona2Target = 14;
    [Min(0)] public int zona3Target = 7;

    public static event System.Action<int> OnZona2TrashCleaned;
    public int Zona2CleanedCount { get; private set; }

    private static readonly float[] Zona2Weights = { 0.20f, 0.45f, 0.35f };
    private static readonly float[] Zona3Weights = { 0.33f, 0.34f, 0.33f };

    private const string CatOrganik = "Organik";
    private const string CatAnorganik = "Anorganik";
    private const string CatB3 = "B3";

    private const float GroundSnapStartHeight = 12f;
    private const float GroundSnapDistance = 24f;
    private const float MinPlayerClearance = 3.0f;
    private const float MinLandmarkClearance = 2.5f;
    private const float SolidCheckHeight = 0.75f;
    private const float SolidCheckRadius = 0.95f;
    private const float MudCheckRadius = 0.85f;

    private bool hasInitialSpawned;

    private int EffectiveMax => maxActiveTrash > 0 ? maxActiveTrash : maxTrashOnMap;

    // Memeriksa apakah scene yang sedang berjalan adalah Zona 1.
    public bool IsZona1Scene()
    {
        return string.Equals(SceneManager.GetActiveScene().name, "Level1_Zona1_Pinggiran", System.StringComparison.OrdinalIgnoreCase);
    }

    // Menentukan nomor zona aktif (1, 2, atau 3) berdasarkan scene atau konfigurasi titik spawn.
    public int ResolveActiveZoneNumber()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if (string.Equals(sceneName, "Level1_Zona1_Pinggiran", System.StringComparison.OrdinalIgnoreCase)) return 1;
        if (string.Equals(sceneName, "Level2_Zona2_Pinggiran", System.StringComparison.OrdinalIgnoreCase)) return 2;
        if (string.Equals(sceneName, "Level3_Zona3_BalaiDesa", System.StringComparison.OrdinalIgnoreCase)) return 3;

        if (zona3Target > 0 && zona3SpawnPoints != null && zona3SpawnPoints.Length > 0) return 3;
        if (zona2Target > 0 && zona2SpawnPoints != null && zona2SpawnPoints.Length > 0) return 2;
        return 1;
    }

    // Menginisialisasi layer, container, landmark aman, lalu menyebar populasi sampah awal.
    private void Start()
    {
        if (useFixedSeed)
        {
            Random.InitState(seed);
        }

        if (IsZona1Scene())
        {
            b3Weight = 0;
        }

        if (trashContainer == null)
        {
            GameObject containerObj = GameObject.Find("TrashContainer");
            if (containerObj == null) containerObj = new GameObject("TrashContainer");
            trashContainer = containerObj.transform;
        }

        if (groundLayer.value == 0)
        {
            int gLayer = LayerMask.NameToLayer("Ground");
            groundLayer = gLayer >= 0 ? (1 << gLayer) : (1 << 0);
        }

        if (blockingLayers.value == 0)
        {
            int oLayer = LayerMask.NameToLayer("Obstacle");
            blockingLayers = oLayer >= 0 ? (1 << oLayer) : 0;
        }

        CacheSceneLandmarks();

        if (hasInitialSpawned) return;
        hasInitialSpawned = true;

        bool hasZonePoints =
            (zona1SpawnPoints != null && zona1SpawnPoints.Length > 0) ||
            (zona2SpawnPoints != null && zona2SpawnPoints.Length > 0) ||
            (zona3SpawnPoints != null && zona3SpawnPoints.Length > 0);
        bool hasArea = spawnAreas != null && spawnAreas.Length > 0;

        if (mode == SpawnerMode.ZonaQuota || (!hasArea && hasZonePoints))
        {
            StartZonaMode();
            return;
        }

        if (mode == SpawnerMode.LegacyPoints || !hasArea)
        {
            StartLegacyMode();
            return;
        }

        StartAreaMode();
    }

    // Menyimpan daftar posisi tong, toko, gerbang, dan portal sebagai zona larangan spawn.
    private void CacheSceneLandmarks()
    {
        ResolvePlayerTransform();
        protectedLandmarks.Clear();

        TrashBin[] bins = FindObjectsByType<TrashBin>(FindObjectsSortMode.None);
        for (int i = 0; i < bins.Length; i++)
        {
            if (bins[i] != null && bins[i].gameObject.activeInHierarchy)
                protectedLandmarks.Add(bins[i].transform);
        }

        ShopManager[] shops = FindObjectsByType<ShopManager>(FindObjectsSortMode.None);
        for (int i = 0; i < shops.Length; i++)
        {
            if (shops[i] != null && shops[i].gameObject.activeInHierarchy)
                protectedLandmarks.Add(shops[i].transform);
        }

        ZoneGate[] gates = FindObjectsByType<ZoneGate>(FindObjectsSortMode.None);
        for (int i = 0; i < gates.Length; i++)
        {
            if (gates[i] != null && gates[i].gameObject.activeInHierarchy)
                protectedLandmarks.Add(gates[i].transform);
        }

        ZoneExitMarker[] exits = FindObjectsByType<ZoneExitMarker>(FindObjectsSortMode.None);
        for (int i = 0; i < exits.Length; i++)
        {
            if (exits[i] != null && exits[i].gameObject.activeInHierarchy)
                protectedLandmarks.Add(exits[i].transform);
        }
    }

    // Mencari Transform pemain aktif pada scene.
    private Transform ResolvePlayerTransform()
    {
        if (cachedPlayer != null) return cachedPlayer;
        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            cachedPlayer = player.transform;
            return cachedPlayer;
        }

        PlayerController controller = FindFirstObjectByType<PlayerController>();
        if (controller != null) cachedPlayer = controller.transform;
        return cachedPlayer;
    }

    // Menjalankan spawn populasi awal dan coroutine respawn untuk mode ZonaQuota.
    private void StartZonaMode()
    {
        if (!HasAnyPrefab())
        {
            Debug.LogError("[TrashSpawner] Tidak ada prefab sampah. Isi array prefab di Inspector.");
            return;
        }

        if ((zona1SpawnPoints == null || zona1SpawnPoints.Length == 0) &&
            (zona2SpawnPoints == null || zona2SpawnPoints.Length == 0) &&
            (zona3SpawnPoints == null || zona3SpawnPoints.Length == 0))
        {
            Debug.LogError("[TrashSpawner] Tidak ada titik spawn zona. Isi zona1/2/3SpawnPoints di Inspector.");
            return;
        }

        SpawnInitialPopulation();
        spawnCoroutine = StartCoroutine(LegacySpawnRoutine());
    }

    // Menjalankan spawn acak awal beserta coroutine respawn berkala untuk mode AreaVolume.
    private void StartAreaMode()
    {
        int targetInitial = Mathf.Min(Mathf.Max(initialSpawnCount, minActiveTrash), EffectiveMax);
        int spawned = 0;

        // Menjamin minimal satu Organik dan satu Anorganik pada sebaran acak awal.
        if (spawnStarterTrash && targetInitial >= 2)
        {
            if (SpawnSpecificCategoryInArea(CatOrganik)) spawned++;
            if (spawned < targetInitial && SpawnSpecificCategoryInArea(CatAnorganik)) spawned++;
        }

        int maxTries = Mathf.Max(targetInitial * 2, 16);
        for (int i = 0; i < maxTries && spawned < targetInitial; i++)
        {
            if (ActiveTrashCount >= EffectiveMax) break;
            if (SpawnOneTrash()) spawned++;
        }

        Debug.Log("[TrashSpawner] Initial random spawn selesai. Total aktif: " + ActiveTrashCount + " sampah.");
        spawnCoroutine = StartCoroutine(AreaSpawnRoutine());
    }

    // Menjaga jumlah sampah tetap terisi di mode AreaVolume melalui respawn berkala dan burst.
    private IEnumerator AreaSpawnRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(spawnInterval);

            if (!isSpawning)
            {
                continue;
            }

            if (ActiveTrashCount < minActiveTrash)
            {
                int needed = Mathf.Min(minActiveTrash, EffectiveMax) - ActiveTrashCount;
                for (int b = 0; b < needed; b++)
                {
                    if (ActiveTrashCount >= EffectiveMax) break;
                    SpawnOneTrash();
                    yield return new WaitForSeconds(0.15f);
                }
                continue;
            }

            if (ActiveTrashCount < EffectiveMax)
            {
                SpawnOneTrash();
            }
        }
    }

    // Memunculkan satu sampah kategori tertentu di posisi acak yang tervalidasi pada AreaVolume.
    private bool SpawnSpecificCategoryInArea(string category)
    {
        GameObject prefab = GetRandomPrefabForCategory(category);
        if (prefab == null) return false;
        if (!TryFindValidSpawnPosition(1, out Vector3 spawnPos)) return false;
        return SpawnTrashInstance(prefab, spawnPos, 1) != null;
    }

    // Memunculkan satu sampah acak pada mode AreaVolume sesuai bobot kategori zona.
    private bool SpawnOneTrash()
    {
        if (spawnAreas == null || spawnAreas.Length == 0) return false;

        GameObject prefab = PickPrefabForAreaMode();
        if (prefab == null) return false;

        int zone = IsZona1Scene() ? 1 : ResolveActiveZoneNumber();
        if (!TryFindValidSpawnPosition(zone, out Vector3 spawnPosition))
        {
            return false;
        }

        return SpawnTrashInstance(prefab, spawnPosition, zone) != null;
    }

    // Memunculkan sejumlah sampah secara acak di zona aktif dengan validasi anti-numpuk dan anti-bangunan.
    public int SpawnRandomBatch(int count = 3)
    {
        if (count <= 0 || !HasAnyPrefab()) return 0;

        int zone = ResolveActiveZoneNumber();
        bool sterilB3 = zone == 1 || IsZona1Scene();
        string[] cycle = sterilB3
            ? new[] { CatOrganik, CatAnorganik }
            : new[] { CatOrganik, CatAnorganik, CatB3 };

        int spawned = 0;
        for (int i = 0; i < count; i++)
        {
            string category = cycle[i % cycle.Length];
            GameObject prefab = GetRandomPrefabForCategory(category);
            if (prefab == null) prefab = GetRandomPrefabForCategory(CatOrganik);
            if (prefab == null) continue;

            if (TryFindValidSpawnPosition(zone, out Vector3 spawnPos))
            {
                GameObject instance = SpawnTrashInstance(prefab, spawnPos, zone);
                if (instance != null) spawned++;
            }
        }

        return spawned;
    }

    // Memilih prefab secara acak untuk mode AreaVolume dengan mengunci 0 B3 di Zona 1.
    private GameObject PickPrefabForAreaMode()
    {
        GameObject orgPrefab = GetRandomPrefabForCategory(CatOrganik);
        GameObject anorgPrefab = GetRandomPrefabForCategory(CatAnorganik);
        GameObject b3Candidate = IsZona1Scene() ? null : GetRandomPrefabForCategory(CatB3);

        int activeOrg = orgPrefab != null ? Mathf.Max(0, organicWeight) : 0;
        int activeAnorg = anorgPrefab != null ? Mathf.Max(0, inorganicWeight) : 0;
        int activeB3 = (!IsZona1Scene() && b3Candidate != null) ? Mathf.Max(0, b3Weight) : 0;

        int total = activeOrg + activeAnorg + activeB3;
        if (total <= 0)
        {
            return orgPrefab != null ? orgPrefab : anorgPrefab;
        }

        int roll = Random.Range(0, total);
        if (roll < activeOrg) return orgPrefab;
        if (roll < activeOrg + activeAnorg) return anorgPrefab;
        return b3Candidate;
    }

    // Membuat instance sampah di permukaan tanah beserta penetapan zona asalnya.
    private GameObject SpawnTrashInstance(GameObject prefab, Vector3 groundPos, int zone)
    {
        if (prefab == null) return null;

        Quaternion rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        Transform parent = trashContainer != null ? trashContainer : null;
        GameObject instance = Instantiate(prefab, groundPos, rot, parent);
        if (mode == SpawnerMode.ZonaQuota)
        {
            instance.name = prefab.name + "_Z" + zone;
        }

        SnapInstanceToGround(instance, groundPos.y);

        TrashItem item = instance.GetComponent<TrashItem>();
        if (item != null)
        {
            item.originZone = zone;
        }

        if (!activeTrashList.Contains(instance))
        {
            activeTrashList.Add(instance);
        }

        return instance;
    }

    // Menyesuaikan tinggi objek sampah baru agar menapak tepat di atas permukaan tanah.
    private static void SnapInstanceToGround(GameObject instance, float groundY)
    {
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
        bool hasBounds = false;
        Bounds visualBounds = new Bounds(instance.transform.position, Vector3.zero);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || r is ParticleSystemRenderer) continue;
            if (string.Equals(r.gameObject.name, "HighlightRing", System.StringComparison.Ordinal)) continue;

            if (!hasBounds)
            {
                visualBounds = r.bounds;
                hasBounds = true;
            }
            else
            {
                visualBounds.Encapsulate(r.bounds);
            }
        }

        Vector3 pos = instance.transform.position;
        if (hasBounds && visualBounds.min.y < groundY - 0.03f)
        {
            pos.y += (groundY - visualBounds.min.y) + 0.01f;
        }
        else
        {
            pos.y = groundY;
        }
        instance.transform.position = pos;
    }

    // Mencari koordinat spawn acak yang bebas dari bangunan, lumpur, landmark, dan sampah lain.
    public bool TryFindValidSpawnPosition(int zone, out Vector3 validPos)
    {
        validPos = Vector3.zero;
        float minSpacing = Mathf.Max(2.4f, minDistanceBetweenTrash, occupiedRadius);
        int attempts = Mathf.Clamp(maxPlacementAttempts, 24, 32);

        if (mode == SpawnerMode.AreaVolume && spawnAreas != null && spawnAreas.Length > 0)
        {
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                TrashSpawnArea area = SelectRandomArea();
                if (area == null) continue;

                Vector3 candidate = area.GetRandomPointInside();
                if (ValidateSpawnCandidate(candidate, area.transform.position.y, zone, minSpacing, true, out validPos))
                {
                    return true;
                }
            }

            return false;
        }

        Transform[] points = GetZonePoints(zone);
        if (points != null && points.Length > 0)
        {
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                Transform pt = points[Random.Range(0, points.Length)];
                if (pt == null) continue;

                float radius = attempt < attempts / 2
                    ? Mathf.Max(spawnOffsetJitter, 1.8f)
                    : Mathf.Max(0.45f, spawnOffsetJitter * 0.45f);
                Vector2 jitter = Random.insideUnitCircle * radius;
                Vector3 candidate = pt.position + new Vector3(jitter.x, 0f, jitter.y);

                if (ValidateSpawnCandidate(candidate, pt.position.y, zone, minSpacing, false, out validPos))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // Memvalidasi satu kandidat titik spawn terhadap permukaan tanah, collider solid, lumpur, pemain, dan sampah lain.
    private bool ValidateSpawnCandidate(
        Vector3 candidateXZ,
        float groundBaseY,
        int zone,
        float minTrashSpacing,
        bool checkAreaExclusions,
        out Vector3 resolvedPos)
    {
        resolvedPos = candidateXZ;

        if ((zone == 2 || string.Equals(SceneManager.GetActiveScene().name, "Level2_Zona2_Pinggiran", System.StringComparison.OrdinalIgnoreCase))
            && !IsSafeZona2Position(candidateXZ))
        {
            return false;
        }

        if (!TryGetValidGroundY(candidateXZ, groundBaseY, out float groundY))
        {
            return false;
        }

        resolvedPos = new Vector3(candidateXZ.x, groundY, candidateXZ.z);

        Transform player = ResolvePlayerTransform();
        if (player != null && HorizontalDistanceSq(resolvedPos, player.position) < MinPlayerClearance * MinPlayerClearance)
        {
            return false;
        }

        if (checkAreaExclusions && IsInExclusionZone(resolvedPos))
        {
            return false;
        }

        if (protectedLandmarks.Count == 0)
        {
            CacheSceneLandmarks();
        }

        float landmarkMinSq = MinLandmarkClearance * MinLandmarkClearance;
        for (int i = 0; i < protectedLandmarks.Count; i++)
        {
            Transform lm = protectedLandmarks[i];
            if (lm == null || !lm.gameObject.activeInHierarchy) continue;
            if (HorizontalDistanceSq(resolvedPos, lm.position) < landmarkMinSq)
            {
                return false;
            }
        }

        int ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
        int groundMaskValue = groundLayer.value;
        int solidMask = ~0;
        if (groundMaskValue != 0) solidMask &= ~groundMaskValue;
        if (ignoreRaycastLayer >= 0) solidMask &= ~(1 << ignoreRaycastLayer);

        Collider[] solidHits = Physics.OverlapSphere(
            resolvedPos + Vector3.up * SolidCheckHeight,
            SolidCheckRadius,
            solidMask,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < solidHits.Length; i++)
        {
            Collider col = solidHits[i];
            if (col == null) continue;
            if (col is TerrainCollider) continue;
            if (col.GetComponentInParent<TrashItem>() != null) continue;
            if (col.GetComponentInParent<PlayerController>() != null) continue;
            if (col.bounds.max.y <= resolvedPos.y + 0.08f) continue;
            return false;
        }

        Collider[] triggerHits = Physics.OverlapSphere(
            resolvedPos + Vector3.up * 0.4f,
            MudCheckRadius,
            ~0,
            QueryTriggerInteraction.Collide);
        for (int i = 0; i < triggerHits.Length; i++)
        {
            Collider col = triggerHits[i];
            if (col == null) continue;
            if (col.GetComponentInParent<MudPuddleHazard>() != null) return false;
            if (col.GetComponentInParent<TrashItem>() != null) return false;
        }

        if (IsTooCloseToAnyTrash(resolvedPos, minTrashSpacing))
        {
            return false;
        }

        return true;
    }

    // Melakukan raycast vertikal untuk mendapatkan ketinggian tanah valid serta menolak atap, air, atau jembatan.
    private bool TryGetValidGroundY(Vector3 candidate, float groundBaseY, out float groundY)
    {
        groundY = groundBaseY;

        RaycastHit[] hits = Physics.RaycastAll(
            new Vector3(candidate.x, groundBaseY + GroundSnapStartHeight, candidate.z),
            Vector3.down,
            GroundSnapDistance,
            ~0,
            QueryTriggerInteraction.Ignore);

        if (hits == null || hits.Length == 0)
        {
            return false;
        }

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        int ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
        int obstacleLayer = LayerMask.NameToLayer("Obstacle");

        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;
            if (ignoreRaycastLayer >= 0 && col.gameObject.layer == ignoreRaycastLayer) continue;
            if (col.GetComponentInParent<TrashItem>() != null) continue;
            if (col.GetComponentInParent<PlayerController>() != null) continue;

            if (obstacleLayer >= 0 && col.gameObject.layer == obstacleLayer) return false;
            if (blockingLayers.value != 0 && (blockingLayers.value & (1 << col.gameObject.layer)) != 0) return false;

            float hitY = hits[i].point.y;
            if (hitY > groundBaseY + 1.2f || hitY < groundBaseY - 0.75f) return false;

            string colName = col.gameObject.name;
            if (ContainsIgnoreCase(colName, "Water") ||
                ContainsIgnoreCase(colName, "River") ||
                ContainsIgnoreCase(colName, "Bridge") ||
                ContainsIgnoreCase(colName, "Roof"))
            {
                return false;
            }

            groundY = hitY;
            return true;
        }

        return false;
    }

    private static bool ContainsIgnoreCase(string source, string value)
    {
        return !string.IsNullOrEmpty(source) &&
               source.IndexOf(value, System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static float HorizontalDistanceSq(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    // Mengecek apakah kandidat posisi berada terlalu dekat dengan area TPS, Tetua, atau spawn awal pemain.
    private bool IsInExclusionZone(Vector3 pos)
    {
        if (HorizontalDistanceSq(pos, tpsCenter) < tpsExclusionRadius * tpsExclusionRadius)
        {
            return true;
        }

        if (HorizontalDistanceSq(pos, tetuaCenter) < tetuaExclusionRadius * tetuaExclusionRadius)
        {
            return true;
        }

        float playerRad = Mathf.Max(MinPlayerClearance, playerSpawnExclusionRadius);
        if (HorizontalDistanceSq(pos, playerSpawnCenter) < playerRad * playerRad)
        {
            return true;
        }

        return false;
    }

    // Mengecek jarak horizontal kandidat spawn terhadap seluruh sampah yang masih aktif di map.
    private bool IsTooCloseToAnyTrash(Vector3 pos, float minSpacing)
    {
        CleanActiveTrashList();
        float minDstSq = minSpacing * minSpacing;

        for (int i = 0; i < activeTrashList.Count; i++)
        {
            if (activeTrashList[i] == null) continue;
            if (HorizontalDistanceSq(activeTrashList[i].transform.position, pos) < minDstSq)
            {
                return true;
            }
        }

        TrashItem[] activeItems = FindObjectsByType<TrashItem>(FindObjectsSortMode.None);
        for (int i = 0; i < activeItems.Length; i++)
        {
            if (activeItems[i] == null) continue;
            if (HorizontalDistanceSq(activeItems[i].transform.position, pos) < minDstSq)
            {
                return true;
            }
        }

        string[] tags = { CatOrganik, CatAnorganik, CatB3 };
        for (int t = 0; t < tags.Length; t++)
        {
            GameObject[] tagged = GameObject.FindGameObjectsWithTag(tags[t]);
            for (int i = 0; i < tagged.Length; i++)
            {
                if (tagged[i] == null) continue;
                if (HorizontalDistanceSq(tagged[i].transform.position, pos) < minDstSq)
                {
                    return true;
                }
            }
        }

        return false;
    }

    // Memilih area spawn secara acak berbobot pada mode AreaVolume.
    private TrashSpawnArea SelectRandomArea()
    {
        int totalWeight = 0;
        for (int i = 0; i < spawnAreas.Length; i++)
        {
            if (spawnAreas[i] != null) totalWeight += Mathf.Max(1, spawnAreas[i].weight);
        }

        if (totalWeight <= 0) return spawnAreas[0];

        int roll = Random.Range(0, totalWeight);
        int current = 0;
        for (int i = 0; i < spawnAreas.Length; i++)
        {
            if (spawnAreas[i] == null) continue;
            current += Mathf.Max(1, spawnAreas[i].weight);
            if (roll < current)
            {
                return spawnAreas[i];
            }
        }

        return spawnAreas[0];
    }

    private void CleanActiveTrashList()
    {
        activeTrashList.RemoveAll(item => item == null);
    }

    private void HandleTrashSpawned(TrashItem item)
    {
        if (item != null && !activeTrashList.Contains(item.gameObject))
        {
            activeTrashList.Add(item.gameObject);
        }
    }

    private void HandleTrashDestroyed(TrashItem item)
    {
        if (item != null)
        {
            activeTrashList.Remove(item.gameObject);
        }
    }

    // Menjalankan spawn awal dan loop pemunculan untuk mode titik legacy.
    private void StartLegacyMode()
    {
        if (trashPrefabs == null || trashPrefabs.Length == 0)
        {
            Debug.LogError("[TrashSpawner] Mode Legacy: trashPrefabs kosong di Inspector.");
            return;
        }

        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogError("[TrashSpawner] Mode Legacy: spawnPoints kosong di Inspector.");
            return;
        }

        SpawnRandomBatch(Mathf.Min(Mathf.Max(initialSpawnCount, minActiveTrash), EffectiveMax));
        spawnCoroutine = StartCoroutine(LegacySpawnRoutine());
    }

    // Menangani respawn berkala serta burst respawn untuk mode ZonaQuota dan LegacyPoints.
    private IEnumerator LegacySpawnRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(spawnInterval);

            if (!isSpawning)
            {
                continue;
            }

            int currentCount = CountActiveTrash();
            if (currentCount >= EffectiveMax)
            {
                continue;
            }

            if (mode == SpawnerMode.ZonaQuota)
            {
                if (currentCount < minActiveTrash)
                {
                    int burst = Mathf.Min(3, Mathf.Min(minActiveTrash, EffectiveMax) - currentCount);
                    for (int b = 0; b < burst; b++)
                    {
                        int burstZone = PickRespawnZone();
                        TrySpawnInZone(burstZone);
                        if (b + 1 < burst) yield return new WaitForSeconds(0.15f);
                    }
                    continue;
                }

                int zone = PickRespawnZone();
                TrySpawnInZone(zone);
            }
            else
            {
                if (spawnPoints == null || spawnPoints.Length == 0 ||
                    trashPrefabs == null || trashPrefabs.Length == 0)
                {
                    continue;
                }

                int zone = ResolveActiveZoneNumber();
                int randomPoint = Random.Range(0, spawnPoints.Length);
                if (spawnPoints[randomPoint] == null) continue;

                string category = PickCategoryForZone(zone);
                GameObject prefab = GetRandomPrefabForCategory(category);
                if (prefab == null) continue;

                float minSpacing = Mathf.Max(2.4f, minDistanceBetweenTrash, occupiedRadius);
                if (ValidateSpawnCandidate(spawnPoints[randomPoint].position, spawnPoints[randomPoint].position.y, zone, minSpacing, false, out Vector3 pos))
                {
                    SpawnTrashInstance(prefab, pos, zone);
                }
            }
        }
    }

    // Memunculkan kuota sampah awal pada setiap zona aktif.
    private void SpawnInitialPopulation()
    {
        int z1 = SpawnQuota(1, zona1Target);
        int z2 = SpawnQuota(2, zona2Target);
        int z3 = SpawnQuota(3, zona3Target);

        Debug.Log("[TrashSpawner] Populasi awal: Zona1=" + z1 + ", Zona2=" + z2 + ", Zona3=" + z3 +
                  " | total aktif=" + CountActiveTrash() + " / " + EffectiveMax);
        LogPopulationReport();
    }

    // Mencatat distribusi kategori sampah per zona dan mendeteksi sampah nyasar di sungai atau jembatan.
    private void LogPopulationReport()
    {
        string[] tags = { CatOrganik, CatAnorganik, CatB3 };
        int[,] counts = new int[4, 3];
        int unsafeZona2 = 0;

        for (int t = 0; t < tags.Length; t++)
        {
            GameObject[] all = GameObject.FindGameObjectsWithTag(tags[t]);
            for (int i = 0; i < all.Length; i++)
            {
                TrashItem item = all[i].GetComponent<TrashItem>();
                int zone = item != null ? item.originZone : 0;
                if (zone >= 1 && zone <= 3)
                {
                    counts[zone, t]++;
                }

                if (zone == 2 && !IsSafeZona2Position(all[i].transform.position))
                {
                    unsafeZona2++;
                }
            }
        }

        for (int zone = 1; zone <= 3; zone++)
        {
            int target = zone == 1 ? zona1Target : zone == 2 ? zona2Target : zona3Target;
            int total = counts[zone, 0] + counts[zone, 1] + counts[zone, 2];
            if (target <= 0 && total == 0) continue;

            Debug.Log("[TrashSpawner] Zona " + zone + " -> Organik=" + counts[zone, 0] +
                      ", Anorganik=" + counts[zone, 1] + ", B3=" + counts[zone, 2]);
        }

        if (unsafeZona2 > 0)
        {
            Debug.LogWarning("[TrashSpawner] " + unsafeZona2 + " sampah Zona 2 berada di area jembatan/air!");
        }
    }

    // Memunculkan sejumlah target sampah pada daftar titik acak untuk satu zona.
    private int SpawnQuota(int zone, int count)
    {
        if (count <= 0) return 0;

        Transform[] points = GetZonePoints(zone);
        if (points == null || points.Length == 0)
        {
            return 0;
        }

        List<Transform> pool = new List<Transform>(points);
        Shuffle(pool);

        int spawned = 0;
        for (int i = 0; i < pool.Count && spawned < count; i++)
        {
            if (CountActiveTrash() >= EffectiveMax)
            {
                break;
            }

            if (TrySpawnAt(pool[i], zone))
            {
                spawned++;
            }
        }

        int fallbackBudget = count * 2;
        for (int i = 0; i < fallbackBudget && spawned < count; i++)
        {
            if (CountActiveTrash() >= EffectiveMax) break;
            if (TrySpawnInZone(zone)) spawned++;
        }

        return spawned;
    }

    // Mencoba memunculkan satu sampah di zona tertentu berdasarkan daftar titik zona atau fallback acak.
    private bool TrySpawnInZone(int zone)
    {
        Transform[] points = GetZonePoints(zone);
        if (points == null || points.Length == 0)
        {
            return false;
        }

        int start = Random.Range(0, points.Length);
        for (int i = 0; i < points.Length; i++)
        {
            Transform point = points[(start + i) % points.Length];
            if (TrySpawnAt(point, zone))
            {
                return true;
            }
        }

        if (TryFindValidSpawnPosition(zone, out Vector3 fallbackPos))
        {
            string category = PickCategoryForZone(zone);
            GameObject prefab = GetRandomPrefabForCategory(category);
            return SpawnTrashInstance(prefab, fallbackPos, zone) != null;
        }

        return false;
    }

    // Mencoba menempatkan satu sampah di sekitar satu titik spawn dengan jitter dan validasi posisi.
    private bool TrySpawnAt(Transform point, int zone)
    {
        if (point == null)
        {
            return false;
        }

        string category = PickCategoryForZone(zone);
        GameObject prefab = GetRandomPrefabForCategory(category);
        if (prefab == null)
        {
            return false;
        }

        float minSpacing = Mathf.Max(2.4f, minDistanceBetweenTrash, occupiedRadius);
        float jitterRange = Mathf.Max(spawnOffsetJitter, 1.35f);

        for (int attempt = 0; attempt < 6; attempt++)
        {
            Vector2 jitter = attempt == 5 ? Vector2.zero : Random.insideUnitCircle * jitterRange;
            Vector3 candidate = point.position + new Vector3(jitter.x, 0f, jitter.y);
            if (ValidateSpawnCandidate(candidate, point.position.y, zone, minSpacing, false, out Vector3 resolvedPos))
            {
                return SpawnTrashInstance(prefab, resolvedPos, zone) != null;
            }
        }

        return false;
    }

    // Memilih nomor zona target untuk siklus respawn berdasarkan kuota zona aktif.
    private int PickRespawnZone()
    {
        int w1 = (zona1Target > 0 && zona1SpawnPoints != null && zona1SpawnPoints.Length > 0) ? zona1Target : 0;
        int w2 = (zona2Target > 0 && zona2SpawnPoints != null && zona2SpawnPoints.Length > 0) ? zona2Target : 0;
        int w3 = (zona3Target > 0 && zona3SpawnPoints != null && zona3SpawnPoints.Length > 0) ? zona3Target : 0;
        int total = w1 + w2 + w3;

        if (total <= 0)
        {
            if (zona2SpawnPoints != null && zona2SpawnPoints.Length > 0) return 2;
            if (zona1SpawnPoints != null && zona1SpawnPoints.Length > 0) return 1;
            if (zona3SpawnPoints != null && zona3SpawnPoints.Length > 0) return 3;
            return 2;
        }

        int roll = Random.Range(0, total);
        if (roll < w1) return 1;
        if (roll < w1 + w2) return 2;
        return 3;
    }

    // Menentukan kategori sampah berdasarkan zona sambil mengunci 0 B3 pada Zona 1.
    private string PickCategoryForZone(int zone)
    {
        if (zone == 1 || IsZona1Scene())
        {
            return Random.value < 0.55f ? CatOrganik : CatAnorganik;
        }

        float[] weights = zone == 2 ? Zona2Weights : Zona3Weights;
        float roll = Random.value;
        float cumulative = 0f;

        if (roll < (cumulative += weights[0])) return CatOrganik;
        if (roll < (cumulative += weights[1])) return CatAnorganik;
        return CatB3;
    }

    // Memilih prefab low-poly acak sesuai kategori dengan proteksi bebas B3 di Zona 1.
    public GameObject GetRandomPrefabForCategory(string category)
    {
        string key = string.IsNullOrEmpty(category) ? "" : category.Trim().ToLowerInvariant();
        if (key.Contains("b3") && IsZona1Scene())
        {
            key = Random.value > 0.5f ? "organik" : "anorganik";
        }

        GameObject[] pool = null;
        GameObject legacy = null;
        List<TrashData> dataList = null;

        // Mengecek "anorganik" sebelum "organik" agar substring tidak salah cocok.
        if (key.Contains("anorganik"))
        {
            pool = anorganicPrefabs;
            legacy = anorganicPrefab;
            dataList = inorganicPool;
        }
        else if (key.Contains("organik"))
        {
            pool = organicPrefabs;
            legacy = organicPrefab;
            dataList = organicPool;
        }
        else if (key.Contains("b3"))
        {
            pool = b3Prefabs;
            legacy = b3Prefab;
            dataList = b3Pool;
        }

        GameObject fromPool = PickRandomNonNull(pool);
        if (fromPool != null)
        {
            return fromPool;
        }

        if (legacy != null)
        {
            return legacy;
        }

        if (dataList != null && dataList.Count > 0)
        {
            int start = Random.Range(0, dataList.Count);
            for (int i = 0; i < dataList.Count; i++)
            {
                TrashData entry = dataList[(start + i) % dataList.Count];
                if (entry != null && entry.prefab != null) return entry.prefab;
            }
        }

        if (trashPrefabs != null)
        {
            List<GameObject> matches = new List<GameObject>();
            for (int i = 0; i < trashPrefabs.Length; i++)
            {
                GameObject candidate = trashPrefabs[i];
                if (candidate == null) continue;
                if (IsZona1Scene() && candidate.CompareTag(CatB3)) continue;
                if (candidate.tag.ToLowerInvariant() == key)
                {
                    matches.Add(candidate);
                }
            }

            GameObject fromLegacyList = PickRandomNonNull(matches.ToArray());
            if (fromLegacyList != null)
            {
                return fromLegacyList;
            }
        }

        return null;
    }

    // Memeriksa apakah spawner memiliki minimal satu prefab sampah yang siap digunakan.
    public bool HasAnyPrefab()
    {
        return PickRandomNonNull(organicPrefabs) != null ||
               PickRandomNonNull(anorganicPrefabs) != null ||
               (!IsZona1Scene() && PickRandomNonNull(b3Prefabs) != null) ||
               organicPrefab != null ||
               anorganicPrefab != null ||
               (!IsZona1Scene() && b3Prefab != null) ||
               HasData(organicPool) ||
               HasData(inorganicPool) ||
               (!IsZona1Scene() && HasData(b3Pool)) ||
               PickRandomNonNull(trashPrefabs) != null;
    }

    private static bool HasData(List<TrashData> pool) => pool != null && pool.Exists(d => d != null && d.prefab != null);

    private static GameObject PickRandomNonNull(GameObject[] pool)
    {
        if (pool == null || pool.Length == 0)
        {
            return null;
        }

        int start = Random.Range(0, pool.Length);
        for (int i = 0; i < pool.Length; i++)
        {
            GameObject candidate = pool[(start + i) % pool.Length];
            if (candidate != null)
            {
                return candidate;
            }
        }

        return null;
    }

    private Transform[] GetZonePoints(int zone)
    {
        Transform[] points = zone == 1 ? zona1SpawnPoints : (zone == 2 ? zona2SpawnPoints : zona3SpawnPoints);

        if (points != null && points.Length > 0)
        {
            return points;
        }

        bool anyZoneWired =
            (zona1SpawnPoints != null && zona1SpawnPoints.Length > 0) ||
            (zona2SpawnPoints != null && zona2SpawnPoints.Length > 0) ||
            (zona3SpawnPoints != null && zona3SpawnPoints.Length > 0);

        return anyZoneWired ? null : spawnPoints;
    }

    // Menghitung seluruh sampah aktif pada scene berdasarkan tag kategori.
    private static int CountActiveTrash()
    {
        return GameObject.FindGameObjectsWithTag(CatOrganik).Length
             + GameObject.FindGameObjectsWithTag(CatAnorganik).Length
             + GameObject.FindGameObjectsWithTag(CatB3).Length;
    }

    // Menolak titik koordinat yang berada di atas jembatan kayu atau palung sungai Zona 2.
    private static bool IsSafeZona2Position(Vector3 position)
    {
        if (Mathf.Abs(position.x) < 3.5f && position.z > -4.0f && position.z < 11.0f)
        {
            return false;
        }

        if (position.z > -2.6f && position.z < 9.6f)
        {
            return false;
        }

        return true;
    }

    // Mengacak urutan elemen daftar Transform memakai algoritma Fisher-Yates.
    private static void Shuffle(List<Transform> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            Transform temp = list[i];
            list[i] = list[j];
            list[j] = temp;
        }
    }

    // Mencatat pengambilan sampah Zona 2 dan memicu event untuk kompatibilitas listener eksternal.
    public void NotifyTrashPickedUp(TrashItem item)
    {
        if (item == null || item.originZone != 2)
        {
            return;
        }

        RegisterZona2TrashCleaned();
    }

    // Menambah penghitung pungut Zona 2 serta memicu event OnZona2TrashCleaned.
    public void RegisterZona2TrashCleaned()
    {
        Zona2CleanedCount++;
        OnZona2TrashCleaned?.Invoke(Zona2CleanedCount);
    }

    // Menghentikan seluruh coroutine pemunculan sampah saat permainan berakhir.
    public void StopSpawning()
    {
        isSpawning = false;
        if (spawnCoroutine != null)
        {
            StopCoroutine(spawnCoroutine);
            spawnCoroutine = null;
        }
        Debug.Log("[TrashSpawner] Spawning dihentikan.");
    }

    // Menghapus seluruh objek sampah yang tersisa di scene setelah Balai Desa direnovasi.
    public void ClearAllTrash()
    {
        string[] trashTags = { "Organik", "Anorganik", "B3" };
        foreach (string tag in trashTags)
        {
            GameObject[] trashObjects = GameObject.FindGameObjectsWithTag(tag);
            foreach (GameObject trash in trashObjects)
            {
                Destroy(trash);
            }
        }
    }
}
