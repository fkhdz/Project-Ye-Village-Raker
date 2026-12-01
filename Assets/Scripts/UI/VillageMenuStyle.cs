using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Menyediakan palet warna, bingkai crisp border, font SDF, dan pembuat komponen UI bersama.
public static class VillageMenuStyle
{
    public const string FontResourcePath = "Dialogue/Alegreya-Bold SDF";

    public static readonly Color BackdropColor = HexColor("#08131A", 0.84f);
    public static readonly Color FullBackgroundColor = HexColor("#0A1612", 1f);
    public static readonly Color PanelDark = new Color(0.08f, 0.11f, 0.09f, 0.92f);
    public static readonly Color CardColor = HexColor("#0F2027", 0.96f);
    public static readonly Color InnerCardColor = HexColor("#10241D", 0.96f);
    public static readonly Color BadgeBgColor = HexColor("#153028", 0.95f);
    public static readonly Color GoldAccent = HexColor("#D4AF37", 1f);
    public static readonly Color TitleGold = HexColor("#F4D36A", 1f);
    public static readonly Color CreamText = HexColor("#D8E6DF", 1f);
    public static readonly Color MutedCreamText = HexColor("#B2C8BD", 1f);
    public static readonly Color TextOutlineColor = new Color(0.03f, 0.06f, 0.08f, 1f);

    public static readonly Color PrimaryBtnBase = HexColor("#1F6B43", 1f);
    public static readonly Color PrimaryBtnHover = HexColor("#2A8A58", 1f);
    public static readonly Color PrimaryBtnPress = HexColor("#154C30", 1f);

    public static readonly Color SecondaryBtnBase = HexColor("#18353B", 1f);
    public static readonly Color SecondaryBtnHover = HexColor("#234C54", 1f);
    public static readonly Color SecondaryBtnPress = HexColor("#11262B", 1f);

    public static readonly Color DangerBtnBase = HexColor("#5C2424", 1f);
    public static readonly Color DangerBtnHover = HexColor("#7A3232", 1f);
    public static readonly Color DangerBtnPress = HexColor("#431919", 1f);

    // Varian warna tombol yang dipakai pada kartu menu dan panel toko.
    public enum ButtonVariant
    {
        Primary,
        Secondary,
        Danger
    }

    // Memastikan scene memiliki EventSystem aktif agar tombol UI dapat diklik.
    public static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }
    }

    // Memuat aset font Alegreya-Bold SDF dari folder Resources dengan fallback ke default TMP.
    public static TMP_FontAsset LoadMenuFont()
    {
        TMP_FontAsset font = Resources.Load<TMP_FontAsset>(FontResourcePath);
        return font != null ? font : TMP_Settings.defaultFontAsset;
    }

    // Membuat kanvas overlay layar penuh beresolusi referensi 1920x1080 untuk panel menu.
    public static Canvas CreateOverlayCanvas(Transform owner, string name, int order)
    {
        EnsureEventSystem();
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(owner, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        return canvas;
    }

    // Membuat panel latar gelap berlayar penuh yang memblokir klik di belakang dialog/menu.
    public static GameObject CreateFullScreenOverlay(Transform parent, string name, Color color)
    {
        GameObject panel = new GameObject(name, typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(parent, false);

        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image img = panel.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = true;
        return panel;
    }

    // Memasang bingkai garis tajam dari empat strip Image agar bebas artefak sudut komponen Outline.
    public static void ApplyCrispBorder(RectTransform target, Color borderColor, float thickness = 3f,
        float inset = 0f, string containerName = "CrispBorder")
    {
        if (target == null) return;
        RemoveLegacyOutlines(target);

        RectTransform border = BorderChild(target, containerName);
        if (!border.TryGetComponent<LayoutElement>(out var layout)) layout = border.gameObject.AddComponent<LayoutElement>();
        layout.ignoreLayout = true;
        if (border.TryGetComponent<Graphic>(out var oldFill)) { oldFill.raycastTarget = false; oldFill.enabled = false; }
        border.anchorMin = Vector2.zero;
        border.anchorMax = Vector2.one;
        border.anchoredPosition3D = Vector3.zero;
        border.offsetMin = new Vector2(inset, inset);
        border.offsetMax = new Vector2(-inset, -inset);

        float safeThickness = Mathf.Max(thickness, 2.2f);
        Strip("Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -safeThickness), Vector2.zero);
        Strip("Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            Vector2.zero, new Vector2(0f, safeThickness));
        // Strip kiri dan kanan berhenti di tepi atas/bawah agar sudut semi-transparan tidak bertumpuk.
        Strip("Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            new Vector2(0f, safeThickness), new Vector2(safeThickness, -safeThickness));
        Strip("Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
            new Vector2(-safeThickness, safeThickness), new Vector2(0f, -safeThickness));

        void Strip(string name, Vector2 min, Vector2 max, Vector2 pivot, Vector2 offsetMin, Vector2 offsetMax)
        {
            RectTransform edge = BorderChild(border, name);
            edge.anchorMin = min;
            edge.anchorMax = max;
            edge.pivot = pivot;
            edge.offsetMin = offsetMin;
            edge.offsetMax = offsetMax;
            Vector3 localPos = edge.localPosition;
            if (localPos.z != 0f) edge.localPosition = new Vector3(localPos.x, localPos.y, 0f);
            if (!edge.TryGetComponent<Image>(out var image)) image = edge.gameObject.AddComponent<Image>();
            image.enabled = true;
            image.color = borderColor;
            image.raycastTarget = false;
        }
    }

    private static RectTransform BorderChild(RectTransform parent, string name)
    {
        Transform existing = parent.Find(name);
        RectTransform child;
        if (existing != null) child = existing is RectTransform rect ? rect : existing.gameObject.AddComponent<RectTransform>();
        else
        {
            child = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            child.SetParent(parent, false);
        }
        child.localRotation = Quaternion.identity;
        child.localScale = Vector3.one;
        if (!child.gameObject.activeSelf) child.gameObject.SetActive(true);
        return child;
    }

    // Menghapus komponen Outline dan Shadow bawaan Unity UI sebelum memasang CrispBorder.
    private static void RemoveLegacyOutlines(RectTransform target)
    {
        Shadow[] effects = target.GetComponents<Shadow>();
        if (effects.Length == 0) return;
        for (int i = 0; i < effects.Length; i++)
        {
            Shadow effect = effects[i];
            if (effect == null) continue;
            if (Application.isPlaying)
            {
                if (!effect.enabled) continue;
                effect.enabled = false;
                Object.Destroy(effect);
            }
            else Object.DestroyImmediate(effect);
        }
    }

    // Mengubah warna keempat strip CrispBorder pada toast dan slot antrean tanpa membangun ulang hierarki.
    internal static void TintCrispBorder(RectTransform target, Color color)
    {
        Transform border = target.Find("CrispBorder");
        if (border == null) return;
        for (int i = 0; i < border.childCount; i++)
            if (border.GetChild(i).TryGetComponent<Image>(out var image)) image.color = color;
    }

    // Memasang bingkai emas tunggal atau ganda di sekeliling panel kartu UI desa.
    public static void ApplyVillageFrame(RectTransform target, bool doubleLine = true)
    {
        if (target == null) return;
        if (target.Find("InnerTrim") is RectTransform oldTrim) RemoveLegacyOutlines(oldTrim);
        ApplyCrispBorder(target, GoldAccent, 3f, 0f, "CrispBorder_Outer");
        if (doubleLine)
            ApplyCrispBorder(target, new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, .45f), 1.5f, 7f, "CrispBorder_Inner");
        else if (target.Find("CrispBorder_Inner") is Transform inner)
            inner.gameObject.SetActive(false);
    }

    // Membuat kartu panel berbingkai emas ganda untuk jendela Menu, Toko, Tutorial, Pause, atau Victory.
    public static GameObject CreateFramedCard(Transform parent, string name, Vector2 sizeDelta, bool useEmeraldTint = false)
    {
        GameObject outer = new GameObject(name + "_OuterFrame", typeof(RectTransform), typeof(Image));
        outer.transform.SetParent(parent, false);

        RectTransform outerRect = outer.GetComponent<RectTransform>();
        outerRect.anchorMin = new Vector2(0.5f, 0.5f);
        outerRect.anchorMax = new Vector2(0.5f, 0.5f);
        outerRect.pivot = new Vector2(0.5f, 0.5f);
        outerRect.anchoredPosition = Vector2.zero;
        outerRect.sizeDelta = sizeDelta;

        Image outerImg = outer.GetComponent<Image>();
        outerImg.color = useEmeraldTint ? InnerCardColor : CardColor;
        outerImg.raycastTarget = true;

        GameObject innerBorder = new GameObject("InnerTrim", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        innerBorder.transform.SetParent(outer.transform, false);
        innerBorder.GetComponent<LayoutElement>().ignoreLayout = true;
        RectTransform innerRect = innerBorder.GetComponent<RectTransform>();
        innerRect.anchorMin = Vector2.zero;
        innerRect.anchorMax = Vector2.one;
        innerRect.offsetMin = new Vector2(8f, 8f);
        innerRect.offsetMax = new Vector2(-8f, -8f);

        Image innerImg = innerBorder.GetComponent<Image>();
        innerImg.color = useEmeraldTint ? CardColor : InnerCardColor;
        innerImg.raycastTarget = false;

        ApplyVillageFrame(outerRect);
        return outer;
    }

    // Membuat garis pemisah horizontal berwarna emas pada panel kartu UI.
    public static void CreateGoldDivider(Transform parent, string name, Vector2 anchor, Vector2 anchoredPosition, float width)
    {
        GameObject div = new GameObject(name, typeof(RectTransform), typeof(Image));
        div.transform.SetParent(parent, false);

        RectTransform rect = div.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = new Vector2(width, 2f);

        Image img = div.GetComponent<Image>();
        img.color = new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.72f);
        img.raycastTarget = false;
    }

    // Membuat lencana teks kecil berbingkai tipis untuk badge saldo, harga, atau subjudul.
    public static GameObject CreateBadge(Transform parent, string name, string text, Vector2 anchor, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        GameObject badge = new GameObject(name, typeof(RectTransform), typeof(Image));
        badge.transform.SetParent(parent, false);

        RectTransform rect = badge.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;

        Image img = badge.GetComponent<Image>();
        img.color = BadgeBgColor;
        img.raycastTarget = false;

        ApplyCrispBorder(rect, new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.55f), 2f, 0f, "CrispBorder_Outer");

        TextMeshProUGUI label = CreateTMPText(badge.transform, "BadgeLabel", text, 17f,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, sizeDelta,
            TitleGold, FontStyles.Bold, wrap: false);
        label.margin = new Vector4(12f, 2f, 12f, 2f);

        return badge;
    }

    // Membuat objek TextMeshProUGUI dengan font menu dan auto-sizing yang rapi.
    public static TextMeshProUGUI CreateTMPText(
        Transform parent,
        string name,
        string content,
        float fontSize,
        TextAlignmentOptions alignment,
        Vector2 anchor,
        Vector2 anchoredPosition,
        Vector2 sizeDelta,
        Color color,
        FontStyles fontStyle = FontStyles.Normal,
        bool wrap = false)
    {
        GameObject textObj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(parent, false);

        RectTransform rect = textObj.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;

        TextMeshProUGUI tmp = textObj.GetComponent<TextMeshProUGUI>();
        TMP_FontAsset font = LoadMenuFont();
        if (font != null)
        {
            tmp.font = font;
        }

        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMax = fontSize;
        tmp.fontSizeMin = fontSize * 0.72f;
        tmp.fontStyle = fontStyle;
        tmp.alignment = alignment;
        tmp.color = color;
        tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        tmp.overflowMode = wrap ? TextOverflowModes.Overflow : TextOverflowModes.Truncate;
        tmp.outlineWidth = 0.08f;
        tmp.outlineColor = TextOutlineColor;
        tmp.raycastTarget = false;

        return tmp;
    }

    // Membuat tombol bergaya desa beserta efek hover, tekan, bingkai emas, dan label teks.
    public static Button CreateStyledButton(
        Transform parent,
        string name,
        string label,
        float fontSize,
        Vector2 anchor,
        Vector2 anchoredPosition,
        Vector2 sizeDelta,
        ButtonVariant variant)
    {
        GameObject buttonObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObj.transform.SetParent(parent, false);

        RectTransform rect = buttonObj.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;

        GetVariantColors(variant, out Color normal, out Color hover, out Color pressed);

        Image image = buttonObj.GetComponent<Image>();
        image.color = Color.white;
        image.raycastTarget = true;

        Color borderColor = variant == ButtonVariant.Primary
            ? TitleGold
            : new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.65f);
        ApplyCrispBorder(rect, borderColor, 2f, 0f, "CrispBorder_Outer");

        Button button = buttonObj.GetComponent<Button>();
        button.targetGraphic = image;
        ColorBlock cb = button.colors;
        cb.normalColor = normal;
        cb.highlightedColor = hover;
        cb.pressedColor = pressed;
        cb.selectedColor = hover;
        cb.disabledColor = new Color(normal.r * 0.5f, normal.g * 0.5f, normal.b * 0.5f, 0.6f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        button.colors = cb;

        TextMeshProUGUI text = CreateTMPText(buttonObj.transform, "Label", label, fontSize,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, sizeDelta,
            CreamText, FontStyles.Bold, wrap: false);
        RectTransform textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(14f, 4f);
        textRect.offsetMax = new Vector2(-14f, -4f);

        return button;
    }

    private static void GetVariantColors(ButtonVariant variant, out Color normal, out Color hover, out Color pressed)
    {
        switch (variant)
        {
            case ButtonVariant.Primary:
                normal = PrimaryBtnBase;
                hover = PrimaryBtnHover;
                pressed = PrimaryBtnPress;
                break;
            case ButtonVariant.Danger:
                normal = DangerBtnBase;
                hover = DangerBtnHover;
                pressed = DangerBtnPress;
                break;
            default:
                normal = SecondaryBtnBase;
                hover = SecondaryBtnHover;
                pressed = SecondaryBtnPress;
                break;
        }
    }

    private static Color HexColor(string hex, float alpha)
    {
        if (ColorUtility.TryParseHtmlString(hex, out Color color))
        {
            color.a = alpha;
            return color;
        }
        return new Color(0.1f, 0.16f, 0.14f, alpha);
    }
}
