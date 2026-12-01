using UnityEngine;
#if UNITY_EDITOR
using Input = VillageEditorInput;
#endif
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;

/// <summary>
/// Toko Tetua Desa (sesuai dokumen 06).
/// Dipasang pada GameObject NPC "TetuaDesa".
/// Membuka panel toko saat Kades di area trigger dan menekan [E].
/// Panel UI dibuat otomatis saat runtime agar tidak perlu setup Canvas manual.
/// Modul 13: Interaction Prompt, Toast Feedback, dan World Label 3D.
/// </summary>
public class ShopManager : MonoBehaviour
{
    [Header("Referensi UI & Player")]
    public GameObject shopUIPanel;
    public PlayerController playerController;
    public TrashInventory playerInventory;

    [Header("Visual Upgrade")]
    public GameObject gerobakVisual;
    public GameObject mesinKomposVisual;
    public GameObject mesinPressVisual;

    [Header("Filter Penjualan Item (Per Zona)")]
    [Tooltip("Jika false, tombol item ini tidak akan muncul di toko.")]
    public bool sellKantong = true;
    public bool sellBoots = true;
    public bool sellSarungTangan = true;
    public bool sellGerobak = true;
    public bool sellMesinKompos = true;
    public bool sellMesinPress = true;
    public bool sellRenovasi = true;

    private bool isPlayerNear;
    private bool isShopOpen;
    private bool renovasiBought;

    private static bool IsLevel1Scene()
    {
        return string.Equals(SceneManager.GetActiveScene().name, "Level1_Zona1_Pinggiran", System.StringComparison.OrdinalIgnoreCase);
    }

    public bool IsItemAllowed(int index)
    {
        switch (index)
        {
            case 0: return sellKantong;
            case 1: return sellBoots;
            case 2: return sellSarungTangan && !IsLevel1Scene();
            case 3: return sellGerobak;
            case 4: return sellMesinKompos;
            case 5: return sellMesinPress;
            case 6: return sellRenovasi;
            default: return true;
        }
    }

    /// <summary>
    /// True saat panel toko sedang terbuka.
    /// Dipakai PauseMenu agar tombol ESC tidak bentrok menutup toko.
    /// </summary>
    public bool IsShopOpen => isShopOpen;

    private TextMeshProUGUI pointsText;
    private readonly Button[] itemButtons = new Button[7];
    private readonly TextMeshProUGUI[] itemLabels = new TextMeshProUGUI[7];

    private static readonly string[] ItemNames =
    {
        "Kantong (Kapasitas 3)",
        "Sepatu Boots (Cepat + Kebal Lumpur)",
        "Sarung Tangan (Kebal Slow B3)",
        "Gerobak (Kapasitas 7)",
        "Mesin Kompos (+10 Organik)",
        "Mesin Press (+10 Anorganik)",
        "Renovasi Balai Desa"
    };

    private static readonly int[] ItemPrices = { 200, 250, 300, 400, 500, 500, 1500 };

    private void Start()
    {
        if (ResolveGerobakVisual() != null && GameSession.HasGerobak) gerobakVisual.SetActive(true);

        if (shopUIPanel == null)
        {
            BuildShopUI();
        }

        if (shopUIPanel != null)
        {
            shopUIPanel.SetActive(false);
        }

        // Fitur 4: World Label 3D di atas Tetua Desa
        Color labelColor;
        ColorUtility.TryParseHtmlString("#1565C0", out labelColor);
        // Modul 14: teks ringkas + tinggi 2.35 agar tidak tersenggol daun palem.
        WorldLabelBillboard.CreateLabel(transform, "TOKO TETUA [E]", labelColor, new Vector3(0f, 2.35f, 0f));
    }

    private GameObject ResolveGerobakVisual()
    {
        if (gerobakVisual != null)
        {
            return gerobakVisual;
        }

        Transform playerRoot = null;
        if (playerController != null)
        {
            playerRoot = playerController.transform;
        }
        else if (playerInventory != null)
        {
            playerRoot = playerInventory.transform;
        }
        else
        {
            GameObject taggedPlayer = GameObject.FindWithTag("Player");
            if (taggedPlayer != null)
            {
                playerRoot = taggedPlayer.transform;
            }
        }

        if (playerRoot == null)
        {
            return null;
        }

        Transform[] children = playerRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name == "GerobakVisual")
            {
                gerobakVisual = children[i].gameObject;
                return gerobakVisual;
            }
        }

        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name.IndexOf("Gerobak", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                gerobakVisual = children[i].gameObject;
                return gerobakVisual;
            }
        }

        return null;
    }

    private void Update()
    {
        if (StoryProgress.IsGameplayInputBlocked || PauseMenu.isPaused) return;

        if (isShopOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CloseShop();
            }
            return;
        }

        if (isPlayerNear && Input.GetKeyDown(KeyCode.E))
        {
            if (StoryFlow.Instance != null && StoryFlow.Instance.TryElderInteraction()) return;
            OpenShop();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerNear = true;
            UIManager.instance?.SetInteractionPrompt("TetuaShop", "[E] Buka Toko Tetua Desa");
            Debug.Log("[Shop] Tekan [E] untuk membuka Toko Tetua.");
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerNear = false;
            UIManager.instance?.ClearInteractionPrompt("TetuaShop");
        }
    }

    public void OpenShop()
    {
        if (isShopOpen)
        {
            return;
        }

        // Modul 14: jangan buka toko setelah Victory.
        if (GameManager.instance != null && GameManager.instance.IsVictory)
        {
            return;
        }

        if (shopUIPanel == null)
        {
            BuildShopUI();
        }

        if (shopUIPanel == null)
        {
            Debug.LogError("[Shop] Panel toko tidak ditemukan dan gagal dibuat.");
            return;
        }

        shopUIPanel.SetActive(true);
        isShopOpen = true;
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(AudioManager.Instance.sfxCorrect, 0.45f);
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        UIManager.instance?.ClearInteractionPrompt("TetuaShop");
        RefreshShopUI();
    }

    /// <summary>
    /// Wajib dipanggil tombol Tutup/X agar permainan tidak freeze selamanya.
    /// </summary>
    public void CloseShop()
    {
        if (!isShopOpen)
        {
            return;
        }

        isShopOpen = false;

        if (shopUIPanel != null)
        {
            shopUIPanel.SetActive(false);
        }

        // Modul 14: saat Victory, biarkan GameManager yang mengatur timeScale & kursor
        // agar animasi sinematik tidak langsung dibekukan / kursor terkunci.
        if (GameManager.instance != null && GameManager.instance.IsVictory)
        {
            return;
        }

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void BuyKantong()
    {
        if (playerInventory == null)
        {
            return;
        }

        if (playerInventory.maxCapacity >= 3)
        {
            UIManager.instance?.ShowFeedback("Upgrade ini sudah dimiliki.", new Color(1f, 0.95f, 0.46f));
            Debug.Log("[Shop] Kantong sudah dimiliki.");
            return;
        }

        if (!TryPay(200))
        {
            return;
        }

        playerInventory.maxCapacity = 3;
        PlayUpgradeVFX(playerController != null ? playerController.transform : null);
        UIManager.instance?.ShowFeedback("Upgrade Berhasil: Kantong (Kapasitas 3)!", new Color(0.4f, 0.85f, 0.4f));
        Debug.Log("[Shop] Kapasitas tas menjadi 3.");
        RefreshShopUI();
    }

    public void BuyBoots()
    {
        if (playerController == null)
        {
            return;
        }

        if (playerController.moveSpeed >= 7.5f)
        {
            UIManager.instance?.ShowFeedback("Upgrade ini sudah dimiliki.", new Color(1f, 0.95f, 0.46f));
            Debug.Log("[Shop] Sepatu Boots sudah dimiliki.");
            return;
        }

        if (!TryPay(250))
        {
            return;
        }

        playerController.moveSpeed = 7.5f;
        PlayUpgradeVFX(playerController.transform);
        UIManager.instance?.ShowFeedback("Upgrade Berhasil: Sepatu Boots!", new Color(0.4f, 0.85f, 0.4f));
        Debug.Log("[Shop] Kecepatan jalan menjadi 7.5.");
        RefreshShopUI();
    }

    public void BuySarungTangan()
    {
        if (!IsItemAllowed(2))
        {
            UIManager.instance?.ShowFeedback("Sarung Tangan baru tersedia mulai Zona 2.", new Color(1f, 0.5f, 0.5f));
            return;
        }

        if (playerInventory == null)
        {
            return;
        }

        if (playerInventory.hasThickGloves)
        {
            UIManager.instance?.ShowFeedback("Upgrade ini sudah dimiliki.", new Color(1f, 0.95f, 0.46f));
            Debug.Log("[Shop] Sarung Tangan sudah dimiliki.");
            return;
        }

        if (!TryPay(300))
        {
            return;
        }

        playerInventory.hasThickGloves = true;
        playerInventory.EvaluateB3Debuff();
        PlayUpgradeVFX(playerController != null ? playerController.transform : null);
        UIManager.instance?.ShowFeedback("Upgrade Berhasil: Sarung Tangan!", new Color(0.4f, 0.85f, 0.4f));
        Debug.Log("[Shop] Sarung Tangan dibeli. Debuff B3 hilang.");
        RefreshShopUI();
    }

    public void BuyGerobak()
    {
        if (playerInventory == null)
        {
            return;
        }

        if (playerInventory.maxCapacity >= 7)
        {
            UIManager.instance?.ShowFeedback("Upgrade ini sudah dimiliki.", new Color(1f, 0.95f, 0.46f));
            Debug.Log("[Shop] Gerobak sudah dimiliki.");
            return;
        }

        if (!TryPay(400))
        {
            return;
        }

        playerInventory.maxCapacity = 7;

        GameObject visual = ResolveGerobakVisual();
        if (visual != null)
        {
            visual.SetActive(true);
        }

        PlayUpgradeVFX(visual != null ? visual.transform : (playerController != null ? playerController.transform : null));
        UIManager.instance?.ShowFeedback("Upgrade Berhasil: Gerobak (Kapasitas 7)!", new Color(0.4f, 0.85f, 0.4f));
        Debug.Log("[Shop] Gerobak dibeli. Kapasitas tas menjadi 7.");
        RefreshShopUI();
    }

    public void BuyMesinKompos()
    {
        if (!sellMesinKompos)
        {
            UIManager.instance?.ShowFeedback("Mesin Kompos belum tersedia di zona ini.", new Color(1f, 0.5f, 0.5f));
            return;
        }

        if (ScoreManager.instance == null)
        {
            Debug.LogError("[Shop] ScoreManager tidak ditemukan.");
            return;
        }

        if (ScoreManager.instance.hasCompostMachine)
        {
            UIManager.instance?.ShowFeedback("Upgrade ini sudah dimiliki.", new Color(1f, 0.95f, 0.46f));
            Debug.Log("[Shop] Mesin Kompos sudah dimiliki.");
            return;
        }

        if (!TryPay(500))
        {
            return;
        }

        ScoreManager.instance.hasCompostMachine = true;

        if (mesinKomposVisual != null)
        {
            mesinKomposVisual.SetActive(true);
        }

        PlayUpgradeVFX(mesinKomposVisual != null ? mesinKomposVisual.transform : null);
        UIManager.instance?.ShowFeedback("Upgrade Berhasil: Mesin Kompos!", new Color(1f, 0.84f, 0.31f));
        Debug.Log("[Shop] Mesin Kompos dibeli. Organik bernilai 20 poin.");
        RefreshShopUI();
    }

    public void BuyMesinPress()
    {
        if (!sellMesinPress)
        {
            UIManager.instance?.ShowFeedback("Mesin Press belum tersedia di zona ini.", new Color(1f, 0.5f, 0.5f));
            return;
        }

        if (ScoreManager.instance == null)
        {
            Debug.LogError("[Shop] ScoreManager tidak ditemukan.");
            return;
        }

        if (ScoreManager.instance.hasPressMachine)
        {
            UIManager.instance?.ShowFeedback("Upgrade ini sudah dimiliki.", new Color(1f, 0.95f, 0.46f));
            Debug.Log("[Shop] Mesin Press sudah dimiliki.");
            return;
        }

        if (!TryPay(500))
        {
            return;
        }

        ScoreManager.instance.hasPressMachine = true;

        if (mesinPressVisual != null)
        {
            mesinPressVisual.SetActive(true);
        }

        PlayUpgradeVFX(mesinPressVisual != null ? mesinPressVisual.transform : null);
        UIManager.instance?.ShowFeedback("Upgrade Berhasil: Mesin Press!", new Color(1f, 0.84f, 0.31f));
        Debug.Log("[Shop] Mesin Press dibeli. Anorganik bernilai 20 poin.");
        RefreshShopUI();
    }

    public void BuyRenovasiBalaiDesa()
    {
        if (!sellRenovasi)
        {
            UIManager.instance?.ShowFeedback("Renovasi Balai Desa belum tersedia di zona ini.", new Color(1f, 0.5f, 0.5f));
            return;
        }

        if (renovasiBought)
        {
            UIManager.instance?.ShowFeedback("Upgrade ini sudah dimiliki.", new Color(1f, 0.95f, 0.46f));
            Debug.Log("[Shop] Renovasi Balai Desa sudah dibeli.");
            return;
        }

        if (!TryPay(1500))
        {
            return;
        }

        renovasiBought = true;

        UIManager.instance?.ShowFeedback("Upgrade Berhasil: Renovasi Balai Desa!", new Color(1f, 0.84f, 0.31f));

        if (GameManager.instance != null)
        {
            GameManager.instance.TriggerVictory();
        }
        else
        {
            Debug.LogError("[Shop] GameManager.instance tidak ditemukan. Victory tidak bisa dipicu.");
        }

        RefreshShopUI();
    }

    /// <summary>
    /// Efek kilauan saat upgrade berhasil (Fase 10).
    /// Jika anchor kosong, efek muncul di posisi Tetua.
    /// </summary>
    private void PlayUpgradeVFX(Transform anchor)
    {
        if (VFXManager.instance == null)
        {
            return;
        }

        Vector3 position = anchor != null ? anchor.position : transform.position;
        VFXManager.instance.PlayUpgradeVFX(position + Vector3.up * 1.2f);
    }

    private bool TryPay(int price)
    {
        if (ScoreManager.instance == null)
        {
            Debug.LogError("[Shop] ScoreManager tidak ditemukan.");
            return false;
        }

        if (ScoreManager.instance.currentPoin < price)
        {
            UIManager.instance?.ShowFeedback("Poin kurang! Butuh " + price + " Poin.", new Color(1f, 0.32f, 0.32f));
            Debug.Log("Uang Tidak Cukup!");
            return false;
        }

        ScoreManager.instance.currentPoin -= price;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySFX(AudioManager.Instance.sfxBuy);
        }

        Debug.Log("[Shop] Pembelian berhasil. Sisa poin: " + ScoreManager.instance.currentPoin);
        return true;
    }

    private void RefreshShopUI()
    {
        if (pointsText != null && ScoreManager.instance != null)
        {
            pointsText.text = "Saldo: " + ScoreManager.instance.currentPoin + " poin";
        }

        bool compostBought = ScoreManager.instance != null && ScoreManager.instance.hasCompostMachine;
        bool pressBought = ScoreManager.instance != null && ScoreManager.instance.hasPressMachine;

        SetItemState(0, playerInventory != null && playerInventory.maxCapacity >= 3);
        SetItemState(1, playerController != null && playerController.moveSpeed >= 7.5f);
        SetItemState(2, playerInventory != null && playerInventory.hasThickGloves);
        SetItemState(3, playerInventory != null && playerInventory.maxCapacity >= 7);
        SetItemState(4, compostBought);
        SetItemState(5, pressBought);
        SetItemState(6, renovasiBought);
    }

    private void SetItemState(int index, bool soldOut)
    {
        if (index < 0 || index >= itemButtons.Length)
        {
            return;
        }

        bool affordable = ScoreManager.instance != null && ScoreManager.instance.currentPoin >= ItemPrices[index];
        if (itemButtons[index] != null)
        {
            itemButtons[index].interactable = !soldOut && affordable;
        }

        if (itemLabels[index] != null)
        {
            itemLabels[index].text = soldOut
                ? "TERBELI"
                : (affordable ? "BELI  ·  " : "Butuh ") + ItemPrices[index] + " poin";
        }
    }

    private void BuildShopUI()
    {
        Canvas canvas = VillageMenuStyle.CreateOverlayCanvas(transform, "Shop_Canvas", 70);
        shopUIPanel = VillageMenuStyle.CreateFullScreenOverlay(canvas.transform, "ShopPanel", VillageMenuStyle.BackdropColor);
        UnityAction[] actions = { BuyKantong, BuyBoots, BuySarungTangan, BuyGerobak, BuyMesinKompos, BuyMesinPress, BuyRenovasiBalaiDesa };
        int count = 0;
        for (int i = 0; i < actions.Length; i++) if (IsItemAllowed(i)) count++;
        // Canvas reference: 1920×1080. At 720p the footer still has 16 screen pixels above it
        // and over 18 between its bottom edge and the inner frame.
        const float cardWidth = 760f, padding = 38f, titleHeight = 48f, titleGap = 6f;
        const float saldoHeight = 34f, listGap = 14f, rowHeight = 46f, rowGap = 8f;
        const float footerGap = 24f, closeHeight = 44f, offerWidth = 184f, offerInset = 14f;
        const float contentWidth = cardWidth - 2f * padding;
        const float saldoTop = padding + titleHeight + titleGap;
        const float listTop = saldoTop + saldoHeight + listGap;
        float effectiveRowHeight = count <= 3 ? 50f : rowHeight;
        float effectiveRowGap = count <= 3 ? 10f : rowGap;
        float listHeight = count * effectiveRowHeight + Mathf.Max(0, count - 1) * effectiveRowGap;
        float cardHeight = listTop + listHeight + footerGap + closeHeight + padding;
        Transform card = VillageMenuStyle.CreateFramedCard(shopUIPanel.transform, "ShopCard", new Vector2(cardWidth, cardHeight), true).transform;
        Vector2 top = new Vector2(.5f, 1f);
        VillageMenuStyle.CreateTMPText(card, "Title", "TOKO TETUA DESA", 38f, TextAlignmentOptions.Center, top,
            Vector2.down * (padding + titleHeight / 2f), new Vector2(contentWidth, titleHeight), VillageMenuStyle.TitleGold, FontStyles.Bold);
        pointsText = VillageMenuStyle.CreateBadge(card, "Saldo", "Saldo: 0 poin", top, Vector2.down * (saldoTop + saldoHeight / 2f),
            new Vector2(250f, saldoHeight)).GetComponentInChildren<TextMeshProUGUI>();
        int row = 0;
        for (int i = 0; i < actions.Length; i++)
        {
            if (!IsItemAllowed(i)) continue;
            float rowCenter = listTop + effectiveRowHeight / 2f + row++ * (effectiveRowHeight + effectiveRowGap);
            Button button = VillageMenuStyle.CreateStyledButton(card, "Item_" + i, ItemNames[i], 19f, top,
                Vector2.down * rowCenter, new Vector2(contentWidth, effectiveRowHeight), VillageMenuStyle.ButtonVariant.Secondary);
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.enableAutoSizing = true;
            label.fontSizeMin = 15f;
            label.fontSizeMax = 19f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.offsetMin = new Vector2(16f, 4f);
            label.rectTransform.offsetMax = new Vector2(-(offerInset + offerWidth + 16f), -4f);
            itemLabels[i] = VillageMenuStyle.CreateBadge(button.transform, "Offer", "BELI", new Vector2(1, .5f),
                Vector2.left * (offerInset + offerWidth / 2f), new Vector2(offerWidth, 30f)).GetComponentInChildren<TextMeshProUGUI>();
            itemButtons[i] = button;
            button.onClick.AddListener(actions[i]);
        }
        VillageMenuStyle.CreateStyledButton(card, "CloseButton", "TUTUP [Esc]", 22f, new Vector2(.5f, 0),
            Vector2.up * (padding + closeHeight / 2f), new Vector2(250f, closeHeight), VillageMenuStyle.ButtonVariant.Primary).onClick.AddListener(CloseShop);
        shopUIPanel.SetActive(false);
    }
}
