using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Pembantu pembuat widget uGUI lewat kode (teks, tombol, slider, pemilih "&lt; nilai &gt;", baris pengaturan) untuk
/// Main Menu dan Settings. Semua warna dari MarsUITheme, font bawaan Unity (sama dengan UI lain di repo).
/// Tata letak memakai LayoutGroup + LayoutElement agar tidak perlu menghitung posisi manual.
/// Hanya tampilan: tidak berisi logika game.
/// </summary>
public static class MarsMenuUi
{
    public const float RowHeight = 64f;

    private static Font font;

    public static Font Font
    {
        get
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font;
        }
    }

    // ---------- Dasar ----------

    public static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    public static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    public static Image CreateImage(string name, Transform parent, Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public static Text CreateText(string name, Transform parent, string content, int size, FontStyle style, Color color, TextAnchor alignment)
    {
        RectTransform rect = CreateRect(name, parent);
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = Font;
        text.text = content;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    // ---------- Tata letak ----------

    /// <summary>Ukuran pilihan untuk LayoutGroup induk. Nilai negatif = tidak diatur.</summary>
    public static void SetSize(GameObject go, float width, float height, float flexibleWidth = 0f, float flexibleHeight = 0f)
    {
        LayoutElement element = go.GetComponent<LayoutElement>();
        if (element == null) element = go.AddComponent<LayoutElement>();

        if (width >= 0f) element.preferredWidth = width;
        if (height >= 0f) element.preferredHeight = height;
        element.flexibleWidth = flexibleWidth;
        element.flexibleHeight = flexibleHeight;
    }

    /// <summary>Susunan vertikal. Anak melebar penuh; tinggi anak diatur LayoutElement.</summary>
    public static VerticalLayoutGroup AddVertical(GameObject go, float spacing, int padding, TextAnchor alignment)
    {
        VerticalLayoutGroup group = go.AddComponent<VerticalLayoutGroup>();
        group.spacing = spacing;
        group.padding = new RectOffset(padding, padding, padding, padding);
        group.childAlignment = alignment;
        group.childControlWidth = true;
        group.childControlHeight = true;
        group.childForceExpandWidth = true;
        group.childForceExpandHeight = false;
        return group;
    }

    /// <summary>Susunan horizontal. Anak setinggi baris; lebar anak diatur LayoutElement.</summary>
    public static HorizontalLayoutGroup AddHorizontal(GameObject go, float spacing, TextAnchor alignment)
    {
        HorizontalLayoutGroup group = go.AddComponent<HorizontalLayoutGroup>();
        group.spacing = spacing;
        group.childAlignment = alignment;
        group.childControlWidth = true;
        group.childControlHeight = true;
        group.childForceExpandWidth = false;
        group.childForceExpandHeight = true;
        return group;
    }

    // ---------- Tombol ----------

    public static Button CreateButton(string name, Transform parent, string label, int fontSize, UnityAction onClick)
    {
        RectTransform rect = CreateRect(name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        MarsUITheme.StyleButton(button, image);
        MarsUITheme.AddBorder(rect.gameObject, 2f);

        Text text = CreateText("Label", rect, label, fontSize, FontStyle.Bold, MarsUITheme.TextPrimary, TextAnchor.MiddleCenter);
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        Stretch(text.rectTransform);

        if (onClick != null) button.onClick.AddListener(onClick);
        return button;
    }

    /// <summary>Menandai tombol tab sebagai terpilih (warna aksen) atau biasa.</summary>
    public static void SetTabSelected(Button button, bool selected)
    {
        ColorBlock colors = button.colors;
        colors.normalColor = selected ? MarsUITheme.Accent : MarsUITheme.ButtonNormal;
        colors.selectedColor = colors.normalColor;
        colors.highlightedColor = selected ? MarsUITheme.Accent : MarsUITheme.ButtonHover;
        button.colors = colors;

        Text label = button.GetComponentInChildren<Text>();
        if (label != null) label.color = selected ? MarsUITheme.TextOnAccent : MarsUITheme.TextPrimary;
    }

    // ---------- Baris pengaturan ----------

    /// <summary>Baris setinggi RowHeight: label di kiri (lebar tetap), kontrol ditaruh pemanggil di kanan.</summary>
    public static RectTransform CreateRow(Transform parent, string label)
    {
        RectTransform row = CreateRect(label + " Row", parent);
        AddHorizontal(row.gameObject, 16f, TextAnchor.MiddleLeft);
        SetSize(row.gameObject, -1f, RowHeight);

        Text text = CreateText("Label", row, label, 28, FontStyle.Normal, MarsUITheme.TextPrimary, TextAnchor.MiddleLeft);
        SetSize(text.gameObject, 330f, -1f);
        return row;
    }

    public static Text CreateHint(Transform parent, string content)
    {
        Text hint = CreateText("Hint", parent, content, 20, FontStyle.Normal, MarsUITheme.TextMuted, TextAnchor.MiddleLeft);
        SetSize(hint.gameObject, -1f, 30f);
        return hint;
    }

    /// <summary>Slider 0..1 bergaya Mars (latar gelap, isi oranye, gagang krem). Dapat diklik di sepanjang jalurnya.</summary>
    public static Slider CreateSlider(string name, Transform parent)
    {
        RectTransform root = CreateRect(name, parent);
        Slider slider = root.gameObject.AddComponent<Slider>();

        Image background = CreateImage("Background", root, MarsUITheme.PanelDeep);
        background.raycastTarget = true; // jalur slider menerima klik
        RectTransform bgRect = background.rectTransform;
        bgRect.anchorMin = new Vector2(0f, 0.3f);
        bgRect.anchorMax = new Vector2(1f, 0.7f);
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        MarsUITheme.AddBorder(background.gameObject, 2f);

        RectTransform fillArea = CreateRect("Fill Area", root);
        fillArea.anchorMin = new Vector2(0f, 0.3f);
        fillArea.anchorMax = new Vector2(1f, 0.7f);
        fillArea.offsetMin = new Vector2(4f, 4f);
        fillArea.offsetMax = new Vector2(-4f, -4f);

        Image fill = CreateImage("Fill", fillArea, MarsUITheme.Accent);
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = new Vector2(0f, 1f);
        fill.rectTransform.offsetMin = Vector2.zero;
        fill.rectTransform.offsetMax = Vector2.zero;

        RectTransform handleArea = CreateRect("Handle Slide Area", root);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(10f, 0f);
        handleArea.offsetMax = new Vector2(-10f, 0f);

        Image handle = CreateImage("Handle", handleArea, MarsUITheme.TextPrimary);
        handle.raycastTarget = true;
        handle.rectTransform.anchorMin = Vector2.zero;
        handle.rectTransform.anchorMax = new Vector2(0f, 1f);
        handle.rectTransform.sizeDelta = new Vector2(20f, 0f);
        MarsUITheme.AddBorder(handle.gameObject, 2f);

        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.transition = Selectable.Transition.None;
        return slider;
    }

    /// <summary>Pemilih "&lt;  nilai  &gt;" untuk daftar pilihan. Pemanggil mengisi teks nilai lewat Value.</summary>
    public sealed class Selector
    {
        public Text Value;
        public Button Previous;
        public Button Next;
    }

    public static Selector CreateSelector(Transform parent, UnityAction onPrevious, UnityAction onNext)
    {
        RectTransform root = CreateRect("Selector", parent);
        AddHorizontal(root.gameObject, 8f, TextAnchor.MiddleCenter);
        SetSize(root.gameObject, -1f, -1f, 1f);

        Selector selector = new Selector();
        selector.Previous = CreateButton("Previous", root, "<", 30, onPrevious);
        SetSize(selector.Previous.gameObject, 56f, -1f);

        selector.Value = CreateText("Value", root, "", 28, FontStyle.Normal, MarsUITheme.TextPrimary, TextAnchor.MiddleCenter);
        SetSize(selector.Value.gameObject, 0f, -1f, 1f);

        selector.Next = CreateButton("Next", root, ">", 30, onNext);
        SetSize(selector.Next.gameObject, 56f, -1f);
        return selector;
    }
}
