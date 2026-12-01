using UnityEngine;

// Mengatur efek visual debuff sampah B3 berupa kabut toksik dan cincin peringatan di bawah Kades.
public class B3DebuffVisualEffect : MonoBehaviour
{
    [Header("Referensi")]
    [SerializeField] private TrashInventory inventory = null;
    [SerializeField] private ParticleSystem toxicMist = null;
    [SerializeField] private Transform warningRing;
    [SerializeField] private Renderer warningRingRenderer;

    [Header("Cincin Peringatan")]
    [SerializeField] private Color warningRingColor = new Color(0.93f, 0.45f, 0.13f, 0.55f);
    [SerializeField] private float ringPulseSpeed = 2.2f;
    [SerializeField] private Vector2 ringScaleRange = new Vector2(0.95f, 1.12f);

    private bool wasActive;
    private bool ringColorApplied;
    private Vector3 ringBaseScale = Vector3.one;
    private MaterialPropertyBlock ringBlock;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    // Menyiapkan referensi visual serta memastikan asap toksik padam saat karakter diam di awal.
    private void Awake()
    {
        if (inventory == null)
        {
            inventory = GetComponentInParent<TrashInventory>();
        }

        if (warningRing == null)
        {
            Transform found = transform.Find("B3_WarningRing");
            if (found != null)
            {
                warningRing = found;
            }
        }

        if (warningRing != null)
        {
            ringBaseScale = warningRing.localScale;
            if (ringBaseScale.sqrMagnitude < 0.0001f)
            {
                ringBaseScale = Vector3.one;
            }

            if (warningRingRenderer == null)
            {
                warningRingRenderer = warningRing.GetComponent<Renderer>();
            }
        }

        ringBlock = new MaterialPropertyBlock();
        ApplyRingColor();

        if (toxicMist != null)
        {
            ParticleSystem.MainModule main = toxicMist.main;
            main.playOnAwake = false;

            ParticleSystem.EmissionModule emission = toxicMist.emission;
            emission.enabled = false;

            toxicMist.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    // Menyelaraskan status visual debuff B3 saat komponen pertama kali aktif.
    private void Start()
    {
        ApplyState(inventory != null && inventory.IsB3SlowActive);
    }

    // Memantau status debuff B3 dan menganimasikan denyut cincin peringatan.
    private void Update()
    {
        bool active = inventory != null && inventory.IsB3SlowActive;

        if (active != wasActive)
        {
            ApplyState(active);
        }

        if (active && warningRing != null)
        {
            float t = Mathf.Sin(Time.time * ringPulseSpeed) * 0.5f + 0.5f;
            float scale = Mathf.Lerp(ringScaleRange.x, ringScaleRange.y, t);
            warningRing.localScale = ringBaseScale * scale;
        }
    }

    // Mengaktifkan atau mematikan partikel kabut toksik serta cincin peringatan B3.
    private void ApplyState(bool active)
    {
        wasActive = active;

        if (toxicMist != null)
        {
            ParticleSystem.EmissionModule emission = toxicMist.emission;

            if (active)
            {
                emission.enabled = true;

                if (!toxicMist.isPlaying)
                {
                    toxicMist.Play(true);
                }
            }
            else
            {
                emission.enabled = false;
                toxicMist.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        if (warningRing != null)
        {
            warningRing.gameObject.SetActive(active);
        }
    }

    // Menerapkan warna cincin peringatan menggunakan MaterialPropertyBlock agar material asli aman.
    private void ApplyRingColor()
    {
        if (ringColorApplied || warningRingRenderer == null)
        {
            return;
        }

        warningRingRenderer.GetPropertyBlock(ringBlock);
        ringBlock.SetColor(BaseColorId, warningRingColor);
        ringBlock.SetColor(ColorId, warningRingColor);
        warningRingRenderer.SetPropertyBlock(ringBlock);
        ringColorApplied = true;
    }
}
