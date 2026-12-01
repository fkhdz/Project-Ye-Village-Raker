using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Menampilkan label dunia 3D berbasiskan TextMeshPro yang selalu menghadap arah kamera utama.
public class WorldLabelBillboard : MonoBehaviour
{
    // Mengonversi teks legacy di bawah label agar seragam memakai TextMeshPro.
    private void Awake()
    {
        NormalizeLegacyText(gameObject);
    }

    // Memutar papan label setiap LateUpdate agar selalu sejajar dengan arah hadap kamera.
    private void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        transform.forward = cam.transform.forward;
    }

    // Membuat papan label WorldSpace 3D di atas Transform target dengan warna latar tertentu.
    public static GameObject CreateLabel(Transform parent, string text, Color bgColor, Vector3 localOffset)
    {
        GameObject labelRoot = new GameObject("WorldLabel_" + text);
        labelRoot.transform.SetParent(parent, false);
        labelRoot.transform.localPosition = localOffset;
        labelRoot.transform.localScale = Vector3.one * 0.0055f;

        labelRoot.AddComponent<WorldLabelBillboard>();

        Canvas canvas = labelRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 10;

        RectTransform canvasRect = labelRoot.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(620f, 80f);

        GameObject bgObj = new GameObject("BG", typeof(RectTransform), typeof(Image),
            typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        bgObj.transform.SetParent(labelRoot.transform, false);
        RectTransform bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = new Vector2(0.5f, 0.5f);
        bgRect.anchorMax = new Vector2(0.5f, 0.5f);
        bgRect.pivot = new Vector2(0.5f, 0.5f);
        bgRect.anchoredPosition = Vector2.zero;
        bgRect.sizeDelta = new Vector2(600f, 64f);

        Image bgImage = bgObj.GetComponent<Image>();
        bgImage.color = new Color(bgColor.r, bgColor.g, bgColor.b, 0.92f);

        HorizontalLayoutGroup layout = bgObj.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(24, 24, 10, 10);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = bgObj.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(bgObj.transform, false);
        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0.5f, 0.5f);
        textRect.anchorMax = new Vector2(0.5f, 0.5f);
        textRect.pivot = new Vector2(0.5f, 0.5f);
        textRect.anchoredPosition = Vector2.zero;

        TextMeshProUGUI label = textObj.GetComponent<TextMeshProUGUI>();
        ConfigureLabelText(label, text, 36f, Color.white);

        LayoutRebuilder.ForceRebuildLayoutImmediate(bgRect);

        return labelRoot;
    }

    // Mengganti seluruh komponen UI.Text lama di bawah root menjadi TextMeshProUGUI tanpa duplikasi Graphic.
    public static void NormalizeLegacyText(GameObject root)
    {
        if (root == null) return;

        Text[] legacyTexts = root.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < legacyTexts.Length; i++)
        {
            Text legacy = legacyTexts[i];
            if (legacy == null) continue;

            GameObject owner = legacy.gameObject;
            Transform parent = owner.transform;
            string content = legacy.text;
            float fontSize = legacy.fontSize > 0f ? legacy.fontSize : 36f;
            Color color = legacy.color;
            TextAnchor alignment = legacy.alignment;
            FontStyle style = legacy.fontStyle;
            bool raycast = legacy.raycastTarget;

            RectTransform sourceRect = legacy.rectTransform;
            GameObject replacement = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            replacement.transform.SetParent(parent.parent, false);
            replacement.transform.SetSiblingIndex(parent.GetSiblingIndex());

            RectTransform targetRect = replacement.GetComponent<RectTransform>();
            targetRect.anchorMin = sourceRect.anchorMin;
            targetRect.anchorMax = sourceRect.anchorMax;
            targetRect.pivot = sourceRect.pivot;
            targetRect.anchoredPosition = sourceRect.anchoredPosition;
            targetRect.sizeDelta = sourceRect.sizeDelta;
            targetRect.offsetMin = sourceRect.offsetMin;
            targetRect.offsetMax = sourceRect.offsetMax;
            targetRect.localRotation = sourceRect.localRotation;
            targetRect.localScale = sourceRect.localScale;

            TextMeshProUGUI label = replacement.GetComponent<TextMeshProUGUI>();
            ConfigureLabelText(label, content, fontSize, color);
            label.alignment = ToTmpAlignment(alignment);
            label.fontStyle = style == FontStyle.Bold ? FontStyles.Bold : FontStyles.Normal;
            label.raycastTarget = raycast;

            // Menonaktifkan objek teks lama lebih dulu agar tidak ada dua Graphic aktif dalam satu frame.
            owner.SetActive(false);
            if (Application.isPlaying)
            {
                Object.Destroy(owner);
            }
            else
            {
                Object.DestroyImmediate(owner);
            }
        }
    }

    // Menyetel font, ukuran, warna, dan outline pada komponen TextMeshProUGUI label 3D.
    private static void ConfigureLabelText(TextMeshProUGUI label, string content, float fontSize, Color color)
    {
        if (label == null) return;

        TMP_FontAsset font = VillageMenuStyle.LoadMenuFont();
        if (font != null) label.font = font;

        label.text = content;
        label.fontSize = fontSize;
        label.enableAutoSizing = true;
        label.fontSizeMin = Mathf.Max(14f, fontSize * 0.55f);
        label.fontSizeMax = fontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;
        label.color = color;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        label.raycastTarget = false;
        label.outlineWidth = 0.1f;
        label.outlineColor = VillageMenuStyle.TextOutlineColor;
    }

    private static TextAlignmentOptions ToTmpAlignment(TextAnchor anchor)
    {
        switch (anchor)
        {
            case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
            case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
            case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
            case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
            case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
            case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
            case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
            case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
            default: return TextAlignmentOptions.Center;
        }
    }
}
