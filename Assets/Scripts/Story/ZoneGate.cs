using System.Collections;
#if UNITY_EDITOR
using Input = VillageEditorInput;
#endif
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[RequireComponent(typeof(BoxCollider))]
public class ZoneGate : MonoBehaviour
{
    public string gateId = "Zone2";
    public string zoneLabel = "Zona 2";
    public int price = 150;
    public string targetSceneName = "";
    public GameObject barrier;
    public GameObject lockedSign;
    public GameObject unlockedSign;
    public float transitionDelay = 0.9f;
    [SerializeField] private ZoneGateVisuals gateVisuals;

    private static readonly Color UnlockedBgColor = new Color(0.12f, 0.45f, 0.2f, 0.92f);
    private static readonly Color NeedElderBgColor = new Color(0.72f, 0.24f, 0.08f, 0.92f);
    private static readonly Color NeedPointsBgColor = new Color(0.55f, 0.16f, 0.12f, 0.92f);
    private static readonly Color ReadyBuyBgColor = new Color(0.78f, 0.56f, 0.08f, 0.92f);

    private bool playerInside;
    private bool isTransitioning;
    private int lastPurchaseFrame = -1;
    private float nextRefreshTime;

    private TextMeshProUGUI lockedSignText;
    private Image lockedSignBg;
    private RectTransform lockedSignBgRect;
    private TextMeshProUGUI unlockedSignText;
    private Image unlockedSignBg;
    private RectTransform unlockedSignBgRect;
    private bool signsCached;

    private GateVisualState? lastVisualState;
    private string lastVisualBannerText = "";

    private void Awake()
    {
        if (string.Equals(gateId, "Zone3", System.StringComparison.OrdinalIgnoreCase) && price == 300)
        {
            price = 750;
        }

        BoxCollider col = GetComponent<BoxCollider>();
        if (col != null) col.isTrigger = true;
        if (gateVisuals == null) gateVisuals = GetComponent<ZoneGateVisuals>();
        CacheSigns();
        RefreshVisuals(true, instant: true);
    }

    private void Start()
    {
        CacheSigns();
        RefreshVisuals(true, instant: true);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerInside = true;
        RefreshVisuals(false);
        UpdatePrompt();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerInside = false;
        UIManager.instance?.ClearInteractionPrompt("ZoneGate_" + gateId);
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextRefreshTime)
        {
            nextRefreshTime = Time.unscaledTime + 0.25f;
            RefreshVisuals(false);
        }

        if (!playerInside || IsUnlocked() || isTransitioning) return;
        UpdatePrompt();

        if (Time.timeScale == 0f || StoryProgress.IsGameplayInputBlocked) return;
        if (Input.GetKeyDown(KeyCode.E)) TryBuy();
    }

    private bool IsUnlocked()
    {
        if (gateId == "Zone2") return StoryProgress.zone2GateUnlocked;
        if (gateId == "Zone3") return StoryProgress.zone3GateUnlocked;
        return false;
    }

    private bool HasPrerequisite()
    {
        if (gateId == "Zone2") return StoryProgress.tutorialDone && StoryProgress.zone1FollowUpDone;
        if (gateId == "Zone3") return StoryProgress.zone2IntroDone;
        return false;
    }

    private void UpdatePrompt()
    {
        if (IsUnlocked())
        {
            UIManager.instance?.ClearInteractionPrompt("ZoneGate_" + gateId);
            return;
        }

        ScoreManager score = ScoreManager.instance;
        int balance = score != null ? score.currentPoin : 0;
        string message;

        if (!HasPrerequisite())
            message = "Bicara ke Tetua Desa dahulu untuk membuka " + zoneLabel;
        else if (balance < price)
            message = "Kurang " + (price - balance) + " poin untuk buka " + zoneLabel + " (Butuh " + price + " Poin)";
        else
            message = "[E] Buka Gerbang " + zoneLabel + " (" + price + " Poin)";

        UIManager.instance?.SetInteractionPrompt("ZoneGate_" + gateId, message);
    }

    public void TryBuy()
    {
        if (IsUnlocked() || isTransitioning || Time.frameCount == lastPurchaseFrame) return;
        lastPurchaseFrame = Time.frameCount;

        if (!HasPrerequisite())
        {
            UIManager.instance?.ShowFeedback(
                "Bicara ke Tetua Desa dahulu sebelum membuka " + zoneLabel + ".",
                new Color(1f, 0.58f, 0.3f), 2.5f);
            return;
        }

        ScoreManager score = ScoreManager.instance;
        if (score == null || score.currentPoin < price)
        {
            int balance = score != null ? score.currentPoin : 0;
            UIManager.instance?.ShowFeedback(
                "Poin belum cukup! Kurang " + (price - balance) + " poin (butuh " + price + ").",
                new Color(1f, 0.4f, 0.4f), 2.5f);
            return;
        }

        if (!score.TrySpend(price)) return;

        if (StoryFlow.Instance != null)
        {
            StoryFlow.Instance.UnlockGate(gateId);
        }
        else
        {
            if (gateId == "Zone2") StoryProgress.zone2GateUnlocked = true;
            if (gateId == "Zone3") StoryProgress.zone3GateUnlocked = true;
        }

        if (AudioManager.Instance != null && AudioManager.Instance.sfxBuy != null)
        {
            AudioManager.Instance.PlaySFX(AudioManager.Instance.sfxBuy);
        }

        RefreshVisuals(true, instant: false);
        UIManager.instance?.ClearInteractionPrompt("ZoneGate_" + gateId);
        UIManager.instance?.ShowFeedback(
            "Gerbang " + zoneLabel + " terbuka! (-" + price + " Poin)",
            new Color(0.55f, 1f, 0.62f), 3f);
        Debug.Log("[ZoneGate] " + gateId + " unlocked. Poin tersisa: " + score.currentPoin);

        if (!string.IsNullOrEmpty(targetSceneName))
        {
            isTransitioning = true;
            StartCoroutine(TransitionAfterDelay());
        }
    }

    private void CacheSigns()
    {
        if (signsCached) return;
        signsCached = true;

        if (lockedSign != null)
        {
            lockedSignText = ResolveSignLabel(lockedSign);
            Transform bg = lockedSign.transform.Find("BG");
            if (bg != null)
            {
                lockedSignBg = bg.GetComponent<Image>();
                lockedSignBgRect = bg.GetComponent<RectTransform>();
            }
        }

        if (unlockedSign != null)
        {
            unlockedSignText = ResolveSignLabel(unlockedSign);
            Transform bg = unlockedSign.transform.Find("BG");
            if (bg != null)
            {
                unlockedSignBg = bg.GetComponent<Image>();
                unlockedSignBgRect = bg.GetComponent<RectTransform>();
            }
        }
        if (gateVisuals != null)
        {
            gateVisuals.MountBanner(lockedSign);
            gateVisuals.MountBanner(unlockedSign);
        }
    }

    private static TextMeshProUGUI ResolveSignLabel(GameObject sign)
    {
        TextMeshProUGUI label = sign.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null)
        {
            return label;
        }

        // Scene lama: ganti Text legacy tanpa menyisakan dua Graphic pada objek yang sama.
        WorldLabelBillboard.NormalizeLegacyText(sign);
        label = sign.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null)
        {
            return label;
        }

        Transform bg = sign.transform.Find("BG");
        Transform parent = bg != null ? bg : sign.transform;
        GameObject textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(parent, false);

        RectTransform rect = textObj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(12f, 4f);
        rect.offsetMax = new Vector2(-12f, -4f);

        TextMeshProUGUI tmp = textObj.GetComponent<TextMeshProUGUI>();
        TMP_FontAsset font = VillageMenuStyle.LoadMenuFont();
        if (font != null) tmp.font = font;
        tmp.fontSize = 36f;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 18f;
        tmp.fontSizeMax = 36f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Color.white;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        tmp.outlineWidth = 0.1f;
        tmp.outlineColor = VillageMenuStyle.TextOutlineColor;
        return tmp;
    }

    private void RefreshVisuals(bool force, bool instant = false)
    {
        bool unlocked = IsUnlocked();
        bool hasPrereq = HasPrerequisite();
        int balance = ScoreManager.instance != null ? ScoreManager.instance.currentPoin : 0;

        GateVisualState state;
        if (unlocked) state = GateVisualState.Unlocked;
        else if (!hasPrereq) state = GateVisualState.LockedNeedElder;
        else if (balance < price) state = GateVisualState.LockedInsufficientPoints;
        else state = GateVisualState.ReadyToUnlock;

        if (!force && state == lastVisualState) return;
        lastVisualState = state;

        if (barrier != null) barrier.SetActive(!unlocked);
        // Gapura_Visual_P21B is a sibling: collision stops immediately, the frame and leaves stay visible.
        if (gateVisuals != null) gateVisuals.ApplyState(state, instant);
        if (lockedSign != null) lockedSign.SetActive(!unlocked);
        if (unlockedSign != null) unlockedSign.SetActive(unlocked);

        string prefix = "GERBANG " + (string.IsNullOrEmpty(zoneLabel) ? gateId : zoneLabel).ToUpperInvariant();
        string bannerText;
        Color bannerColor;

        switch (state)
        {
            case GateVisualState.Unlocked:
                bannerText = prefix + " — TERBUKA";
                bannerColor = UnlockedBgColor;
                ApplySignStyle(unlockedSignText, unlockedSignBg, unlockedSignBgRect, bannerText, bannerColor);
                break;
            case GateVisualState.LockedNeedElder:
                bannerText = prefix + " — BICARA KE TETUA DULU";
                bannerColor = NeedElderBgColor;
                ApplySignStyle(lockedSignText, lockedSignBg, lockedSignBgRect, bannerText, bannerColor);
                break;
            case GateVisualState.LockedInsufficientPoints:
                bannerText = prefix + " — BUTUH " + price + " POIN";
                bannerColor = NeedPointsBgColor;
                ApplySignStyle(lockedSignText, lockedSignBg, lockedSignBgRect, bannerText, bannerColor);
                break;
            default:
                bannerText = prefix + " — TEKAN [E] (" + price + " POIN)";
                bannerColor = ReadyBuyBgColor;
                ApplySignStyle(lockedSignText, lockedSignBg, lockedSignBgRect, bannerText, bannerColor);
                break;
        }
    }

    private void ApplySignStyle(TextMeshProUGUI label, Image bg, RectTransform bgRect, string text, Color color)
    {
        if (bg != null) bg.color = color;
        if (label != null && text != lastVisualBannerText)
        {
            lastVisualBannerText = text;
            label.text = text;
            if (bgRect != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(bgRect);
            }
        }
    }

    private IEnumerator TransitionAfterDelay()
    {
        yield return new WaitForSeconds(transitionDelay);
        UIManager.instance?.ClearInteractionPrompt("ZoneGate_" + gateId);
        GameSession.SaveFromCurrentScene();
        SceneManager.LoadScene(targetSceneName, LoadSceneMode.Single);
    }
}
