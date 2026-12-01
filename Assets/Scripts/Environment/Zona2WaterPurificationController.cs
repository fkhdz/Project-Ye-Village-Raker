using UnityEngine;

/// <summary>
/// Modul 17 &amp; Fase 22: Purifikasi air sungai Zona 2 secara real-time (SDG 6 - Clean Water).
/// Dipasang pada GameObject "Zona2_RiverWater" (bersama Zona2WaterVisual).
/// - Dipicu oleh pembuangan sampah benar di TrashBin Zona 2 (10 sampah = 50%, 20 sampah = 100%).
/// - Progres disimpan pada GameSession.Zona2DisposedCount agar tidak reset saat pindah zona.
/// - Menyediakan ForceFullClean() untuk ending dan AddDebugCleanStep() untuk demo (F7).
/// </summary>
[RequireComponent(typeof(Zona2WaterVisual))]
public class Zona2WaterPurificationController : MonoBehaviour
{
    public static Zona2WaterPurificationController Instance { get; private set; }

    [Header("Progres Purifikasi (SDG 6)")]
    [Tooltip("Jumlah sampah Zona 2 yang perlu dibuang ke tong agar air 100% jernih.")]
    [SerializeField] private int trashTargetForFullClean = 20;
    [Tooltip("Kecepatan transisi kebersihan per detik (0.65 = ~1,5 detik untuk transisi penuh).")]
    [SerializeField] private float transitionSpeed = 0.65f;
    [SerializeField] private Zona2WaterVisual waterVisual = null;
    [SerializeField] private ParticleSystem cleanWaterSparkles = null;

    [Header("Emisi Partikel Kilau Air Bersih")]
    [Tooltip("Kebersihan minimum sebelum kilau air mulai muncul.")]
    [SerializeField] private float sparkleStartCleanliness = 0.45f;
    [Tooltip("Emisi lembut maksimum (partikel/detik) saat air 100% jernih.")]
    [SerializeField] private float sparkleMaxRate = 18f;

    [Header("Feedback Milestone")]
    [SerializeField] private bool showMilestoneToast = true;

    private int cleanedCount;
    private float currentCleanliness;
    private float targetCleanliness;
    private bool milestone50Shown;
    private bool milestone100Shown;
    private bool forceFullClean;
    private bool sparkleEmissionCached;
    private ParticleSystem.EmissionModule sparkleEmission;

    public int FullCleanTarget => Mathf.Max(20, trashTargetForFullClean);
    public int HalfCleanTarget => Mathf.Max(1, FullCleanTarget / 2);

    /// <summary>Kebersihan air saat ini (0 = keruh, 1 = jernih).</summary>
    public float CurrentCleanliness => currentCleanliness;

    /// <summary>Jumlah sampah Zona 2 yang sudah tercatat dibuang dengan benar.</summary>
    public int CleanedCount => cleanedCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;
        CacheReferences();

        cleanedCount = Mathf.Max(cleanedCount, GameSession.Zona2DisposedCount);
        targetCleanliness = ComputeStageCleanliness(cleanedCount);
        currentCleanliness = targetCleanliness;
        milestone50Shown = targetCleanliness >= 0.5f;
        milestone100Shown = targetCleanliness >= 1f;

        if (waterVisual != null)
        {
            waterVisual.SetCleanliness(currentCleanliness);
        }

        UpdateSparkles();
    }

    private void OnEnable()
    {
        Instance = this;
        CacheReferences();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void CacheReferences()
    {
        if (waterVisual == null)
        {
            waterVisual = GetComponent<Zona2WaterVisual>();
        }

        if (!sparkleEmissionCached && cleanWaterSparkles != null)
        {
            sparkleEmission = cleanWaterSparkles.emission;
            sparkleEmission.enabled = true;
            sparkleEmissionCached = true;
        }
    }

    private float ComputeStageCleanliness(int count)
    {
        if (forceFullClean || count >= FullCleanTarget) return 1f;
        if (count >= HalfCleanTarget) return 0.5f;
        return 0f;
    }

    private void Update()
    {
        if (waterVisual == null)
        {
            return;
        }

        targetCleanliness = ComputeStageCleanliness(cleanedCount);
        currentCleanliness = Mathf.MoveTowards(currentCleanliness, targetCleanliness, transitionSpeed * Time.deltaTime);
        waterVisual.SetCleanliness(currentCleanliness);

        UpdateSparkles();
        CheckMilestones();
    }

    private void UpdateSparkles()
    {
        if (cleanWaterSparkles == null)
        {
            return;
        }

        if (!sparkleEmissionCached)
        {
            sparkleEmission = cleanWaterSparkles.emission;
            sparkleEmission.enabled = true;
            sparkleEmissionCached = true;
        }

        float t = Mathf.InverseLerp(sparkleStartCleanliness, 1f, currentCleanliness);
        float rate = Mathf.Lerp(0f, sparkleMaxRate, t * t);
        sparkleEmission.rateOverTime = rate;

        if (rate > 0.01f && !cleanWaterSparkles.isPlaying)
        {
            cleanWaterSparkles.Play();
        }
    }

    private bool CheckMilestones()
    {
        if (!showMilestoneToast)
        {
            return false;
        }

        bool triggered = false;

        if (!milestone50Shown && targetCleanliness >= 0.5f && targetCleanliness < 1f)
        {
            milestone50Shown = true;
            Notify("Air Sungai Mulai Jernih! (50%)", new Color(0.45f, 0.83f, 0.95f));
            triggered = true;
        }
        else if (!milestone50Shown && targetCleanliness >= 1f)
        {
            milestone50Shown = true;
        }

        if (!milestone100Shown && targetCleanliness >= 1f)
        {
            milestone100Shown = true;
            Notify("Sungai Desa Kembali Jernih! (SDG 6 Tercapai!)", new Color(0.35f, 0.9f, 0.75f));
            triggered = true;
        }

        return triggered;
    }

    private static void Notify(string message, Color color)
    {
        if (UIManager.instance != null)
        {
            UIManager.instance.ShowFeedback(message, color, 3.5f);
        }

        Debug.Log("[Zona2Water] " + message);
    }

    public static int RegisterTrashDisposed(int amount = 1)
    {
        return RegisterTrashDisposed(amount, out _);
    }

    public static int RegisterTrashDisposed(int amount, out bool milestoneTriggered)
    {
        int safeAmount = Mathf.Max(1, amount);
        GameSession.Zona2DisposedCount = Mathf.Max(0, GameSession.Zona2DisposedCount + safeAmount);
        milestoneTriggered = false;

        if (Instance != null)
        {
            milestoneTriggered = Instance.ApplyDisposedCount(GameSession.Zona2DisposedCount);
        }

        return GameSession.Zona2DisposedCount;
    }

    private bool ApplyDisposedCount(int totalDisposed)
    {
        cleanedCount = Mathf.Max(cleanedCount, totalDisposed);
        GameSession.Zona2DisposedCount = Mathf.Max(GameSession.Zona2DisposedCount, cleanedCount);
        targetCleanliness = ComputeStageCleanliness(cleanedCount);
        return CheckMilestones();
    }

    /// <summary>
    /// Sinkronisasi ending: paksa air jernih 100% saat Balai Desa selesai direnovasi.
    /// </summary>
    public void ForceFullClean()
    {
        forceFullClean = true;
        cleanedCount = Mathf.Max(cleanedCount, FullCleanTarget);
        GameSession.Zona2DisposedCount = Mathf.Max(GameSession.Zona2DisposedCount, cleanedCount);
        targetCleanliness = 1f;
    }

    /// <summary>
    /// Pintasan demo/QA (F7): tambah progres pembersihan sungai secara langsung.
    /// </summary>
    public void AddDebugCleanStep(int steps = 3)
    {
        int safeSteps = Mathf.Max(1, steps);
        int total = RegisterTrashDisposed(safeSteps, out _);
        Debug.Log("[Zona2Water] Debug step +" + safeSteps + " -> " + total + "/" + FullCleanTarget);
    }
}
