using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Mendefinisikan status visual gerbang gapura sesuai progres cerita dan kecukupan poin.
public enum GateVisualState
{
    LockedNeedElder,
    LockedInsufficientPoints,
    ReadyToUnlock,
    Unlocked
}

// Mengatur animasi daun pintu gapura, pendaran lentera, serta pemasangan spanduk papan nama gerbang.
[DisallowMultipleComponent]
public sealed class ZoneGateVisuals : MonoBehaviour
{
    [SerializeField] private Transform leftDoorPivot = null;
    [SerializeField] private Transform rightDoorPivot = null;
    [SerializeField] private Renderer[] lanternGlassRenderers = System.Array.Empty<Renderer>();
    [SerializeField] private Light[] lanternLights = System.Array.Empty<Light>();
    [SerializeField] private Renderer signboardAccentRenderer = null;
    [SerializeField] private Transform bannerAnchor = null;
    [SerializeField, Range(0f, 90f)] private float openAngle = 88f;
    [SerializeField, Min(0f)] private float openDuration = 0.85f;

    [SerializeField, HideInInspector] private float originalGapWidth = 0f;
    public float OriginalGapWidth => originalGapWidth;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private readonly struct LanternStyle
    {
        public readonly Color glass, tint, emission;
        public readonly float intensity, range;
        public LanternStyle(int baseRgb, int glowRgb, float glow, float intensity, float range)
        {
            glass = Rgb(baseRgb);
            tint = Rgb(glowRgb);
            emission = tint * glow;
            this.intensity = intensity;
            this.range = range;
        }
        private static Color Rgb(int rgb) => new Color32((byte)(rgb >> 16), (byte)((rgb >> 8) & 255), (byte)(rgb & 255), 255);
    }

    private static readonly LanternStyle NeedElder = new LanternStyle(0xB83228, 0xD93829, 1.4f, 1.6f, 5.5f);
    private static readonly LanternStyle NeedPoints = new LanternStyle(0xD94A2B, 0xF05432, 1.8f, 2.0f, 5.8f);
    private static readonly LanternStyle Ready = new LanternStyle(0xFFD147, 0xFFCC33, 2.4f, 2.6f, 6.5f);
    private static readonly LanternStyle Open = new LanternStyle(0x36D972, 0x36E67A, 2.2f, 2.2f, 6.0f);

    private GateVisualState currentState;
    private LanternStyle style;
    private MaterialPropertyBlock block;
    private bool initialized, isAnimatingDoors;
    private float elapsed, pulseStarted;

    // Menerapkan warna lentera, papan, dan rotasi pintu sesuai state gerbang yang baru.
    public void ApplyState(GateVisualState newState, bool instant = false)
    {
        if (initialized && currentState == newState)
        {
            if (instant)
            {
                isAnimatingDoors = false;
                SetDoors(newState == GateVisualState.Unlocked ? openAngle : 0f);
            }
            return;
        }

        isAnimatingDoors = initialized && currentState != GateVisualState.Unlocked && newState == GateVisualState.Unlocked
            && !instant && openDuration > 0f;
        initialized = true;
        currentState = newState;
        elapsed = 0f;
        pulseStarted = Time.time;
        SetDoors(newState == GateVisualState.Unlocked && !isAnimatingDoors ? openAngle : 0f);
        switch (newState)
        {
            case GateVisualState.Unlocked: style = Open; break;
            case GateVisualState.ReadyToUnlock: style = Ready; break;
            case GateVisualState.LockedInsufficientPoints: style = NeedPoints; break;
            default: style = NeedElder; break;
        }

        if (block == null) block = new MaterialPropertyBlock();
        if (signboardAccentRenderer != null)
        {
            signboardAccentRenderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, style.glass);
            signboardAccentRenderer.SetPropertyBlock(block);
        }
        foreach (var lamp in lanternLights)
        {
            if (lamp == null) continue;
            lamp.color = style.tint;
            lamp.range = style.range;
        }
        SetBrightness(1f);
    }

    // Menganimasikan pembukaan pintu gerbang serta efek denyut lentera saat gerbang siap dibeli.
    private void Update()
    {
        if (isAnimatingDoors)
        {
            elapsed += Time.deltaTime;
            float t = openDuration > 0f ? Mathf.Clamp01(elapsed / openDuration) : 1f;
            SetDoors(Mathf.SmoothStep(0f, openAngle, t));
            if (t >= 1f) isAnimatingDoors = false;
        }
        if (currentState == GateVisualState.ReadyToUnlock && Time.deltaTime > 0f)
            SetBrightness(1f + 0.22f * Mathf.Sin((Time.time - pulseStarted) * 2.8f));
    }

    // Mengatur sudut bukaan daun pintu kiri dan kanan pada poros lokalnya.
    private void SetDoors(float degrees)
    {
        if (leftDoorPivot != null) leftDoorPivot.localRotation = Quaternion.Euler(0, -degrees, 0);
        if (rightDoorPivot != null) rightDoorPivot.localRotation = Quaternion.Euler(0, degrees, 0);
    }

    // Mengatur intensitas cahaya lampu dan pendaran kaca lentera gapura.
    private void SetBrightness(float factor)
    {
        foreach (var glass in lanternGlassRenderers)
        {
            if (glass == null) continue;
            glass.GetPropertyBlock(block);
            block.SetColor(BaseColorId, style.glass);
            block.SetColor(EmissionColorId, style.emission * factor);
            glass.SetPropertyBlock(block);
        }
        foreach (var lamp in lanternLights) if (lamp != null) lamp.intensity = style.intensity * factor;
    }

    // Memasang papan nama gerbang tepat ke jangkar gapura menggunakan latar papan kayu.
    public void MountBanner(GameObject sign)
    {
        if (bannerAnchor == null || sign == null || !(sign.transform is RectTransform face)) return;
        var canvas = sign.GetComponent<Canvas>();
        if (canvas == null || canvas.renderMode != RenderMode.WorldSpace) return;
        var billboard = sign.GetComponent<WorldLabelBillboard>();
        if (billboard != null) billboard.enabled = false;
        foreach (var fit in sign.GetComponentsInChildren<ContentSizeFitter>(true)) fit.enabled = false;
        foreach (var layout in sign.GetComponentsInChildren<LayoutGroup>(true)) layout.enabled = false;

        if (face.parent != bannerAnchor) face.SetParent(bannerAnchor, false);
        face.pivot = new Vector2(0.5f, 0.5f);
        face.sizeDelta = new Vector2(580f, 72f);
        face.localScale = Vector3.one * 0.01f;
        face.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        if (face.Find("BG") is RectTransform bg)
        {
            Stretch(bg, Vector2.zero);
            if (bg.TryGetComponent<Image>(out var image)) image.enabled = false;
        }
        foreach (var label in sign.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            Stretch(label.rectTransform, new Vector2(8f, 2f));
            label.enableAutoSizing = true;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
        }
    }

    private static void Stretch(RectTransform rect, Vector2 inset)
    {
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.anchoredPosition3D = Vector3.zero;
        rect.offsetMin = inset;
        rect.offsetMax = -inset;
    }
}
