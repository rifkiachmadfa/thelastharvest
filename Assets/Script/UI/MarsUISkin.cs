using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kumpulan sprite UI yang dipakai semua UI buatan kode (hotbar, storage, panel mesin, minigame kabel, kartu tutorial,
/// kotak dialog, prompt): bingkai 9-slice, bar isi, ikon item, ikon resource, dan ikon tombol. Semuanya diambil dari Assets
/// (Assets/UI/MarsUI, Assets/UI/PixelUISciFi, Assets/object), bukan digambar lewat kode.
/// Aset dibuat dan diisi sekali oleh menu Mars > Setup UI Skin (Assets Sprites) di Assets/Resources/MarsUISkin.asset,
/// lalu dibaca saat game jalan lewat Resources.Load (jadi ikut ke build Windows dan WebGL, dan tidak perlu mengedit scene).
/// Bila asetnya belum ada, setiap UI memakai tampilan polos lama (warna MarsUITheme) dan satu peringatan dicatat di Console.
/// Hanya data dan fungsi tampilan: tidak berisi logika game. Semua ukuran di sini adalah USULAN.
/// </summary>
public class MarsUISkin : ScriptableObject
{
    public const string ResourceName = "MarsUISkin";

    /// <summary>Seni 16 px digambar UiScale kali di Canvas 1920x1080 (sama dengan MarsHudSkinSetup.UiScale).</summary>
    public const float UiScale = 2f;

    [Header("Bingkai 9-slice (Assets/UI/MarsUI/frame)")]
    [SerializeField] private Sprite panelFrame;
    [SerializeField] private Sprite insetFrame;

    [Header("Bar isi (Assets/UI/MarsUI/bars): hijau = baik, kuning = waspada, merah = bahaya")]
    [SerializeField] private Sprite barGood;
    [SerializeField] private Sprite barWarn;
    [SerializeField] private Sprite barBad;

    [Header("Ikon item (kentang dan bibit dari Assets/object; es belum punya aset)")]
    [SerializeField] private Sprite potatoIcon;
    [SerializeField] private Sprite iceIcon;
    [SerializeField] private Sprite seedIcon;

    [Header("Ikon resource (Assets/UI/PixelUISciFi/icons)")]
    [SerializeField] private Sprite waterIcon;
    [SerializeField] private Sprite oxygenIcon;
    [SerializeField] private Sprite energyIcon;

    [Header("Ikon tombol (Assets/UI/PixelUISciFi/icons)")]
    [SerializeField] private Sprite playIcon;
    [SerializeField] private Sprite pauseIcon;
    [SerializeField] private Sprite gearIcon;
    [SerializeField] private Sprite lockIcon;
    [SerializeField] private Sprite closeIcon;
    [SerializeField] private Sprite arrowIcon;

    [Header("Potret astronot untuk dialog ending (Assets/object/1.png = mulut terbuka, 2.png = mulut tertutup)")]
    [SerializeField] private Sprite playerPortraitOpen;
    [SerializeField] private Sprite playerPortraitClosed;

    [Header("Ikon HUD (opsional)")]
    [Tooltip("Ikon di samping timer. Kosong = ikon jam pixel 16x16 yang digambar lewat kode.")]
    [SerializeField] private Sprite timerIcon;

    [Header("Latar Main Menu (Assets/object/mainmenu1.png)")]
    [Tooltip("Gambar dasar (gradasi gelap). Kosong = latar lama buatan kode (langit, bintang, tanah).")]
    [SerializeField] private Sprite menuBackground1;

    private static MarsUISkin cached;
    private static Sprite clockFallback;
    private static bool resolved;
    private static bool warned;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cached = null;
        resolved = false;
        warned = false;
        clockFallback = null;
    }

    /// <summary>Skin yang aktif, atau null bila Assets/Resources/MarsUISkin.asset belum dibuat.</summary>
    public static MarsUISkin Current
    {
        get
        {
            if (!resolved)
            {
                resolved = true;
                cached = Resources.Load<MarsUISkin>(ResourceName);
                if (cached == null && !warned)
                {
                    warned = true;
                    Debug.LogWarning("MarsUISkin tidak ditemukan di Assets/Resources. UI memakai tampilan polos. " +
                        "Jalankan menu Mars > Setup UI Skin (Assets Sprites).");
                }
            }
            return cached;
        }
    }

    /// <summary>True bila skin ada dan bingkai panelnya terisi (syarat untuk gaya sprite).</summary>
    public static bool IsReady
    {
        get
        {
            MarsUISkin skin = Current;
            return skin != null && skin.panelFrame != null;
        }
    }

    // ---------- Ikon (null bila skin atau slotnya kosong) ----------

    public static Sprite Water => Current != null ? Current.waterIcon : null;
    public static Sprite Oxygen => Current != null ? Current.oxygenIcon : null;
    public static Sprite Energy => Current != null ? Current.energyIcon : null;
    public static Sprite Play => Current != null ? Current.playIcon : null;
    public static Sprite Pause => Current != null ? Current.pauseIcon : null;
    public static Sprite Gear => Current != null ? Current.gearIcon : null;
    public static Sprite Lock => Current != null ? Current.lockIcon : null;
    public static Sprite Close => Current != null ? Current.closeIcon : null;
    public static Sprite Arrow => Current != null ? Current.arrowIcon : null;

    public static Sprite PlayerPortraitOpen => Current != null ? Current.playerPortraitOpen : null;
    public static Sprite PlayerPortraitClosed => Current != null ? Current.playerPortraitClosed : null;

    public static Sprite MenuBackground1 => Current != null ? Current.menuBackground1 : null;

    /// <summary>Ikon timer: sprite dari skin bila slot timerIcon terisi, selain itu ikon jam pixel bawaan (tidak pernah null).</summary>
    public static Sprite Timer
    {
        get
        {
            MarsUISkin skin = Current;
            if (skin != null && skin.timerIcon != null) return skin.timerIcon;
            if (clockFallback == null) clockFallback = CreateClockSprite();
            return clockFallback;
        }
    }

    // Jam pixel 16x16 putih (cincin, jarum menit ke atas, jarum jam ke kanan); diwarnai lewat Image.color.
    private static Sprite CreateClockSprite()
    {
        const int size = 16;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;

        Color32 clear = new Color32(0, 0, 0, 0);
        Color32 white = new Color32(255, 255, 255, 255);
        Color32[] pixels = new Color32[size * size];
        float center = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);

                bool ring = distance >= 5.9f && distance <= 7.5f;
                bool minuteHand = (x == 7 || x == 8) && y >= 7 && y <= 12;
                bool hourHand = (y == 7 || y == 8) && x >= 7 && x <= 11;
                pixels[y * size + x] = ring || minuteHand || hourHand ? white : clear;
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
    }

    /// <summary>
    /// Ikon satu item tas. Slot kosong di skin (saat ini Es, belum ada PNG-nya di Assets) memakai ikon pixel 8x8 bawaan
    /// popup (FloatingPopupManager) sebagai pengganti sementara; isi slot iceIcon di skin untuk menggantinya.
    /// </summary>
    public static Sprite ItemIcon(ItemType item)
    {
        MarsUISkin skin = Current;
        Sprite sprite = null;
        PopupIcon fallback = PopupIcon.None;

        switch (item)
        {
            case ItemType.Potato: sprite = skin != null ? skin.potatoIcon : null; fallback = PopupIcon.Potato; break;
            case ItemType.Ice: sprite = skin != null ? skin.iceIcon : null; fallback = PopupIcon.Ice; break;
            case ItemType.Seed: sprite = skin != null ? skin.seedIcon : null; fallback = PopupIcon.Seed; break;
        }

        return sprite != null ? sprite : FloatingPopupManager.GetFallbackIcon(fallback);
    }

    /// <summary>Sprite isi bar menurut tingkat: 0 = baik (hijau), 1 = waspada (kuning), 2 = bahaya (merah). Null bila kosong.</summary>
    public static Sprite BarSprite(int level)
    {
        MarsUISkin skin = Current;
        if (skin == null) return null;

        switch (level)
        {
            case 2: return skin.barBad;
            case 1: return skin.barWarn;
            default: return skin.barGood;
        }
    }

    // ---------- Fungsi bantu tampilan ----------

    /// <summary>
    /// Memberi Image gaya bingkai 9-slice dari sprite (panelFrame, atau insetFrame bila inset = true) dan mematikan garis tepi
    /// buatan (Outline) bila ada. Mengembalikan false tanpa mengubah apa pun bila skin atau sprite-nya belum ada,
    /// sehingga pemanggil bisa memakai gaya polos lama.
    /// </summary>
    public static bool TryStyleFrame(Image image, bool inset = false, float scale = UiScale)
    {
        MarsUISkin skin = Current;
        if (skin == null || image == null) return false;

        Sprite sprite = inset ? skin.insetFrame : skin.panelFrame;
        if (sprite == null) return false;

        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.fillCenter = true;
        image.pixelsPerUnitMultiplier = 1f / scale;
        image.color = Color.white;

        Outline outline = image.GetComponent<Outline>();
        if (outline != null) outline.enabled = false;
        return true;
    }

    /// <summary>
    /// Gaya tombol: bingkai sprite, dan keadaan normal/sorot/tekan/nonaktif lewat warna pengali ColorBlock (sprite tidak
    /// boleh lebih terang dari putih, jadi keadaan normal sedikit lebih redup daripada saat disorot).
    /// Tanpa skin: gaya polos lama (MarsUITheme.StyleButton). Mengembalikan true bila gaya sprite dipakai.
    /// </summary>
    public static bool StyleButton(Button button, Image image)
    {
        if (!TryStyleFrame(image))
        {
            MarsUITheme.StyleButton(button, image);
            return false;
        }

        ColorBlock block = button.colors;
        block.normalColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        block.highlightedColor = Color.white;
        block.pressedColor = new Color(0.55f, 0.45f, 0.4f, 1f);
        block.selectedColor = block.normalColor;
        block.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.55f);
        block.colorMultiplier = 1f;
        block.fadeDuration = 0.08f;
        button.colors = block;
        return true;
    }

    /// <summary>
    /// Menambah Image ikon sebagai anak parent (anchor dan pivot di tengah, posisi relatif ke tengah parent).
    /// Ikon dibuat tidak menangkap klik. Bila sprite null, Image dimatikan (tidak tampil).
    /// tint: putih untuk sprite berwarna (kentang, bibit); krem (MarsUITheme.TextPrimary) untuk ikon putih PixelUISciFi.
    /// </summary>
    public static Image AddIcon(Transform parent, string objectName, Sprite sprite, Vector2 position, float size, Color tint)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(size, size);

        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.color = tint;
        image.raycastTarget = false;
        image.enabled = sprite != null;
        return image;
    }
}
