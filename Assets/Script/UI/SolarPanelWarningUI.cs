using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Banner peringatan Solar Panel rusak (USULAN, permintaan developer): kotak kecil tanpa border di pojok kanan bawah
/// dengan ikon pixel (panel surya + segitiga peringatan), judul yang berkedip memudar (fade in-out halus), dan saran
/// singkat. Tampil selama SolarPanel.ArrayDamaged bernilai true dan hilang dengan fade begitu panel diperbaiki.
/// Gayanya sama dengan banner darurat di CriticalScreenEffectUI (ukuran, margin, latar PanelDeep, Canvas overlay),
/// dan warnanya dari MarsUITheme. Bila banner darurat (oksigen habis / kelaparan) sedang tampil, banner ini bergeser
/// naik di atasnya agar keduanya tidak saling menimpa.
/// Hanya tampilan: tidak mengubah resource maupun status panel; hanya membaca SolarPanel.ArrayDamaged (dibaca tiap
/// frame, murah, jadi tidak perlu berlangganan event).
/// UI dibuat lewat kode dan komponen dibuat otomatis (sama seperti GameOverManager), jadi tidak ada edit scene.
/// Disembunyikan saat Game Over dan saat minigame kabel terbuka. Memakai Time.unscaledDeltaTime agar tetap hidup
/// walau timer game berhenti (transisi tidur). Semua angka tampilan adalah USULAN.
/// </summary>
public class SolarPanelWarningUI : MonoBehaviour
{
    [Header("Urutan gambar (USULAN)")]
    [Tooltip("Sama dengan banner darurat (50). GameOverUI (1000) tetap di atas.")]
    [SerializeField] private int sortingOrder = 50;

    [Header("Kedip teks (USULAN)")]
    [Tooltip("Detik untuk satu siklus terang -> redup -> terang pada judul.")]
    [SerializeField, Min(0.2f)] private float blinkCycleSeconds = 1.4f;
    [Tooltip("Kecerahan judul saat paling redup (0 = hilang total, 1 = tidak berkedip).")]
    [SerializeField, Range(0f, 1f)] private float minTitleAlpha = 0.2f;
    [Tooltip("Lama banner memudar saat muncul dan saat hilang.")]
    [SerializeField, Min(0.01f)] private float fadeSeconds = 0.25f;

    [Header("Teks")]
    [SerializeField] private string title = "SOLAR PANEL RUSAK";
    [SerializeField] private string hint = "Produksi Energy terganggu. Perbaiki di Repair Point outdoor.";

    // Ukuran dan margin sama dengan banner darurat di CriticalScreenEffectUI (margin 20, tinggi 68, lebar 420).
    private const float Margin = 20f;
    private const float Height = 68f;
    private const float Width = 420f;
    private const float StackGap = 8f;       // jarak ke banner darurat bila keduanya tampil
    private const float SlideSpeed = 400f;   // piksel kanvas per detik saat bergeser naik/turun
    private const float IconSize = 48f;      // 16 px x 3, kelipatan bulat agar tetap tajam
    private const float IconPad = 10f;
    private const float TextLeft = IconPad * 2f + IconSize;
    private const float TextRightPad = 12f;

    // Ikon 16x16: '.' = transparan, 'o' = garis tepi gelap, 'f' = rangka panel, 'c' = sel panel mati,
    // 'w' = segitiga peringatan, 'k' = tanda seru. Placeholder sampai sprite final diimpor.
    private static readonly string[] IconBitmap =
    {
        "................",
        "oooooooooo......",
        "offffffffo......",
        "occfccfcco......",
        "occfccfcco......",
        "offffffffooo....",
        "occfccfcoowoo...",
        "occfccfcowwwo...",
        "offffffoowkwoo..",
        "oooooooowwkwwoo.",
        "......owwwkwwwo.",
        ".....oowwwwwwwoo",
        "....oowwwwkwwwwo",
        "....owwwwwwwwwww",
        "....oooooooooooo",
        "................",
    };

    private GameOverManager manager;
    private WiringMinigameUI minigame;

    private CanvasGroup group;
    private RectTransform rootRect;
    private Text titleText;
    private Texture2D iconTexture;
    private Sprite iconSprite;
    private Font font;

    private float presence;    // 0..1: banner muncul/menghilang halus
    private float blinkTime;   // detik sejak banner mulai tampil (kedip selalu mulai dari terang)
    private float currentY = Margin;
    private bool wasVisible;

    // ---------- Pembuatan otomatis (pola yang sama dengan GameOverManager) ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterAutoCreate()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        CreateIfMissing();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CreateIfMissing();
    }

    private static void CreateIfMissing()
    {
        if (ResourceManager.Instance == null) return;
        if (FindFirstObjectByType<SolarPanelWarningUI>() != null) return;

        new GameObject("SolarPanelWarningUI").AddComponent<SolarPanelWarningUI>();
    }

    // ---------- Lifecycle ----------

    private void Awake()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        BuildUI();
        rootRect.gameObject.SetActive(false);
    }

    private void Start()
    {
        manager = GameOverManager.Instance;
        minigame = FindFirstObjectByType<WiringMinigameUI>(FindObjectsInactive.Include);
    }

    private void OnDestroy()
    {
        if (iconSprite != null) Destroy(iconSprite);
        if (iconTexture != null) Destroy(iconTexture);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        // GameOverManager dibuat otomatis bersamaan; bila belum ada saat Start, cari lagi di sini.
        if (manager == null) manager = GameOverManager.Instance;

        bool gameOver = manager != null && manager.IsGameOver;
        bool minigameOpen = minigame != null && minigame.IsOpen;
        bool wanted = SolarPanel.ArrayDamaged && !gameOver && !minigameOpen;

        presence = Mathf.MoveTowards(presence, wanted ? 1f : 0f, dt / fadeSeconds);

        bool visible = presence > 0.001f;
        if (rootRect.gameObject.activeSelf != visible) rootRect.gameObject.SetActive(visible);
        if (!visible)
        {
            wasVisible = false;
            return;
        }

        // Posisi vertikal: di atas banner darurat bila ada, selain itu di margin bawah.
        bool emergencyShown = manager != null && !manager.IsGameOver && manager.HasEmergency;
        float targetY = Margin + (emergencyShown ? Height + StackGap : 0f);
        if (!wasVisible)
        {
            currentY = targetY; // muncul langsung di tempatnya, tanpa meluncur dari posisi lama
            blinkTime = 0f;
            wasVisible = true;
        }
        else
        {
            currentY = Mathf.MoveTowards(currentY, targetY, SlideSpeed * dt);
            blinkTime += dt;
        }
        rootRect.anchoredPosition = new Vector2(-Margin, currentY);

        // Fade in-out halus berbentuk gelombang kosinus: mulai dari terang penuh, redup ke minimum, kembali terang.
        float wave = 0.5f + 0.5f * Mathf.Cos(blinkTime / blinkCycleSeconds * Mathf.PI * 2f);
        Color c = MarsUITheme.Warn;
        titleText.color = new Color(c.r, c.g, c.b, Mathf.Lerp(minTitleAlpha, 1f, wave));

        group.alpha = presence;
    }

    // ---------- Pembuatan UI ----------

    private void BuildUI()
    {
        // Canvas sendiri (bukan Canvas utama) agar tidak bergantung pada scene dan selalu di atas HUD.
        Canvas canvas = MarsUITheme.CreateOverlayCanvas("SolarWarningCanvas", transform, sortingOrder, false);

        GameObject root = new GameObject("SolarPanelWarning", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        root.transform.SetParent(canvas.transform, false);

        // Pojok kanan bawah, ukuran dan margin sama dengan banner darurat. Tanpa border.
        rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(1f, 0f);
        rootRect.anchorMax = new Vector2(1f, 0f);
        rootRect.pivot = new Vector2(1f, 0f);
        rootRect.anchoredPosition = new Vector2(-Margin, Margin);
        rootRect.sizeDelta = new Vector2(Width, Height);

        Image background = root.GetComponent<Image>();
        Color bg = MarsUITheme.PanelDeep;
        background.color = new Color(bg.r, bg.g, bg.b, 0.6f);
        background.raycastTarget = false;

        group = root.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        // Ikon di kiri, vertikal di tengah.
        GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(root.transform, false);

        RectTransform iconRect = iconGo.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = new Vector2(IconPad, 0f);
        iconRect.sizeDelta = new Vector2(IconSize, IconSize);

        Image icon = iconGo.GetComponent<Image>();
        iconSprite = BuildIconSprite();
        icon.sprite = iconSprite;
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        // Judul (atas, berkedip) dan saran (bawah, tetap) di sebelah kanan ikon.
        titleText = CreateText("Title", root.transform, title, 22, FontStyle.Bold, MarsUITheme.Warn,
            new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(TextLeft, 0f), new Vector2(-TextRightPad, -4f));

        Text hintText = CreateText("Hint", root.transform, hint, 17, FontStyle.Normal, MarsUITheme.TextMuted,
            new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(TextLeft, 4f), new Vector2(-TextRightPad, 0f));
        hintText.resizeTextForBestFit = true;
        hintText.resizeTextMinSize = 11;
        hintText.resizeTextMaxSize = 17;
    }

    // offsetMin / offsetMax: jarak dari sudut bawah-kiri / atas-kanan area anchor.
    private Text CreateText(string objectName, Transform parent, string content, int size, FontStyle style, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;

        Text text = go.GetComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.raycastTarget = false;
        return text;
    }

    // Membangun sprite 16x16 dari IconBitmap dengan warna MarsUITheme (tanpa aset gambar).
    private Sprite BuildIconSprite()
    {
        const int size = 16;

        iconTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        for (int row = 0; row < size; row++)
        {
            string line = IconBitmap[row];
            for (int x = 0; x < size; x++)
            {
                Color pixel;
                switch (line[x])
                {
                    case 'o': pixel = MarsUITheme.TextOnAccent; break;
                    case 'f': pixel = MarsUITheme.TextMuted; break;
                    case 'c': pixel = MarsUITheme.Border; break;
                    case 'w': pixel = MarsUITheme.Warn; break;
                    case 'k': pixel = MarsUITheme.TextOnAccent; break;
                    default: pixel = Color.clear; break;
                }
                iconTexture.SetPixel(x, size - 1 - row, pixel); // baris 0 di bitmap = bagian atas
            }
        }

        iconTexture.Apply();
        Sprite sprite = Sprite.Create(iconTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        sprite.name = "SolarPanelWarningIcon";
        return sprite;
    }
}
