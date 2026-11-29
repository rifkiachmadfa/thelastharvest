using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Palet dan gaya UI standar MARS: LAST HARVEST (USULAN, bukan nilai final; ubah di satu tempat ini bila perlu).
/// Arah visual: tanah Mars yang hangat dan berdebu (cokelat tanah, karat, oranye debu, krem pasir) dengan hijau
/// kentang hanya untuk hal yang "baik/tumbuh". Sengaja tanpa biru/cyan neon dan tanpa efek glow agar terasa seperti
/// papan instruksi lapangan, bukan antarmuka futuristik.
/// Semua UI (kartu tutorial, HUD, panel mesin, storage, minigame, hotbar, popup) membaca warna dari kelas ini.
/// Hanya data tampilan: tidak berisi logika game.
/// </summary>
public static class MarsUITheme
{
    // ---------- Permukaan ----------
    public static readonly Color Panel = Hex(0x2B1D17, 0.94f);       // latar panel utama (cokelat tanah gelap)
    public static readonly Color PanelDeep = Hex(0x1E140F);          // blok cekung: latar bar, kotak portrait
    public static readonly Color PanelRaised = Hex(0x3A271E);        // blok sedikit menonjol
    public static readonly Color Overlay = Hex(0x140C08, 0.65f);     // peredup layar di belakang panel modal
    public static readonly Color Border = Hex(0x8C4A2F);             // garis tepi (karat Mars)

    // ---------- Teks ----------
    public static readonly Color TextPrimary = Hex(0xF0E2C8);        // krem pasir
    public static readonly Color TextMuted = Hex(0xB8A58C);          // abu-cokelat
    public static readonly Color TextOnAccent = Hex(0x2B1D17);       // teks gelap di atas warna terang
    public static readonly Color Accent = Hex(0xD9822B);             // oranye debu: judul, penanda, slot terpilih

    // ---------- Tombol ----------
    public static readonly Color ButtonNormal = Hex(0xA9502F);       // merah bata
    public static readonly Color ButtonHover = Hex(0xC96A3A);
    public static readonly Color ButtonPressed = Hex(0x6E3A26);
    public const float IconBorderThickness = 2f;                     // tebal garis tepi tombol ikon Setting

    // ---------- Status (di atas panel gelap) ----------
    public static readonly Color Good = Hex(0x7FA650);               // hijau kentang
    public static readonly Color Warn = Hex(0xE0B341);               // kuning mustard
    public static readonly Color Bad = Hex(0xE0533C);                // merah bata terang
    public static readonly Color Danger = Hex(0xB3261A);             // merah darah: gradasi layar kritis dan layar Game Over

    // ---------- Teks melayang di dunia (di atas tanah Mars merah-oranye, jadi lebih terang) ----------
    public static readonly Color Gain = Hex(0xA6D17A);
    public static readonly Color Loss = Hex(0xFF8F78);
    public static readonly Color Shadow = new Color(0.08f, 0.04f, 0.02f, 0.85f);

    // ---------- Garis panduan tutorial (harus terlihat di atas tanah merah-oranye) ----------
    public static readonly Color GuideLine = Hex(0xF6D98A, 0.9f);

    // ---------- Kabel minigame: empat warna tetap mudah dibedakan (merah, hijau, biru, kuning) ----------
    public static readonly Color[] Wires =
    {
        Hex(0xC8452F), // merah
        Hex(0x7FA650), // hijau
        Hex(0x4F8FB0), // biru
        Hex(0xE0B341), // kuning
    };

    /// <summary>Ubah 0xRRGGBB menjadi Color.</summary>
    public static Color Hex(int rgb, float alpha = 1f)
    {
        return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);
    }

    /// <summary>
    /// Membuat Canvas overlay layar penuh (skala 1920x1080 seperti Canvas utama) sebagai anak parent.
    /// sortingOrder lebih kecil digambar lebih dulu (di bawah). Dipakai efek layar kritis dan layar Game Over.
    /// </summary>
    public static Canvas CreateOverlayCanvas(string name, Transform parent, int sortingOrder, bool interactive)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(parent, false);

        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        if (interactive) go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    /// <summary>Menambah garis tepi gaya standar pada objek yang punya Graphic (mis. Image).</summary>
    public static void AddBorder(GameObject target, float thickness)
    {
        Outline outline = target.GetComponent<Outline>();
        if (outline == null) outline = target.AddComponent<Outline>();
        outline.effectColor = Border;
        outline.effectDistance = new Vector2(thickness, -thickness);
        outline.useGraphicAlpha = false;
    }

    /// <summary>
    /// Stroke (garis tepi huruf) gelap untuk teks yang berdiri sendiri tanpa latar, supaya tetap terbaca di atas dunia game.
    /// Memakai komponen Outline pada Text. Aman dipanggil berulang.
    /// </summary>
    public static void AddTextStroke(Text text, float thickness)
    {
        if (text == null) return;

        Outline outline = text.GetComponent<Outline>();
        if (outline == null) outline = text.gameObject.AddComponent<Outline>();
        outline.effectColor = PanelDeep;
        outline.effectDistance = new Vector2(thickness, -thickness);
        outline.useGraphicAlpha = false;
        outline.enabled = true;
    }

    /// <summary>
    /// Gaya latar tombol ikon Setting (PauseMenuUI) untuk dipakai ulang di HUD dan hotbar: isi polos ButtonNormal
    /// (tanpa sprite) dengan garis tepi Border setebal IconBorderThickness. Menggantikan sprite 9-slice pada Image bila ada.
    /// Aman dipanggil berulang. Tidak mengubah raycastTarget. Bila image null, tidak melakukan apa pun.
    /// </summary>
    public static void StyleIconBackground(Image image)
    {
        if (image == null) return;

        image.sprite = null;
        image.type = Image.Type.Simple;
        image.color = ButtonNormal;

        AddBorder(image.gameObject, IconBorderThickness);
        Outline outline = image.GetComponent<Outline>();
        if (outline != null) outline.enabled = true;
    }

    /// <summary>
    /// Memberi tombol gaya standar. Warna tombol dipegang ColorBlock (bukan Image.color) supaya hover dan klik
    /// terlihat: Image dibuat putih, lalu Selectable mewarnainya sesuai keadaan.
    /// </summary>
    public static void StyleButton(Button button, Image image)
    {
        image.color = Color.white;

        ColorBlock block = button.colors;
        block.normalColor = ButtonNormal;
        block.highlightedColor = ButtonHover;
        block.pressedColor = ButtonPressed;
        block.selectedColor = ButtonNormal;
        block.disabledColor = new Color(ButtonNormal.r, ButtonNormal.g, ButtonNormal.b, 0.45f);
        block.colorMultiplier = 1f;
        block.fadeDuration = 0.08f;
        button.colors = block;
    }
}
