using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Efek layar saat kondisi kritis (USULAN, permintaan developer): tepi layar (terutama kiri dan kanan) berubah menjadi
/// gradasi merah dan berdetak seperti jantung ("lub-dub") layaknya terkena damage. Makin parah kondisinya
/// (GameOverManager.Severity), makin pekat dan makin cepat debarannya. Selain itu, saat ada kondisi darurat
/// (oksigen suit habis di luar, oksigen habitat 0, kelaparan) muncul banner kecil tanpa border di pojok kanan bawah (sejajar panel Suit O2) berisi judul, saran
/// singkat, dan angka hitung mundur sebelum Game Over.
/// Hanya tampilan: semua keputusan ada di GameOverManager. UI dibuat lewat kode (tanpa edit scene) di dua Canvas overlay:
/// gradasi merah di BAWAH HUD (sortingOrder negatif, agar HUD tetap terbaca) dan banner di ATAS HUD.
/// Warna dari MarsUITheme. Gradasi adalah tekstur kecil yang dibuat saat Awake (tanpa aset gambar).
/// Memakai Time.unscaledDeltaTime agar tetap hidup walau Time.timeScale berubah.
/// </summary>
public class CriticalScreenEffectUI : MonoBehaviour
{
    [Header("Urutan gambar (USULAN)")]
    [Tooltip("Negatif = digambar di bawah HUD (Canvas utama berurutan 0).")]
    [SerializeField] private int vignetteSortingOrder = -10;
    [SerializeField] private int bannerSortingOrder = 50;

    [Header("Debaran (USULAN)")]
    [Tooltip("Detik per detak pada kondisi paling ringan dan paling berat.")]
    [SerializeField, Min(0.2f)] private float slowestCycleSeconds = 1.3f;
    [SerializeField, Min(0.2f)] private float fastestCycleSeconds = 0.65f;
    [Tooltip("Kecerahan merah di antara detak (ringan, berat).")]
    [SerializeField] private Vector2 restAlpha = new Vector2(0.18f, 0.45f);
    [Tooltip("Tambahan kecerahan saat detak puncak (ringan, berat).")]
    [SerializeField] private Vector2 beatAlpha = new Vector2(0.30f, 0.50f);

    private const int TextureSize = 256;
    private const float RestScale = 1.06f; // gradasi sedikit lebih lebar saat diam, menyempit saat berdetak
    // Banner kecil di kanan bawah, sejajar panel Suit O2 di HudUI (margin 20, tinggi 68; lihat MarsHudSkinSetup).
    private const float BannerMargin = 20f;
    private const float BannerHeight = 68f;
    private const float BannerWidth = 420f;
    private const float BannerCountWidth = 60f;

    private GameOverManager manager;
    private Texture2D vignetteTexture;
    private Sprite vignetteSprite;
    private Canvas vignetteCanvas;
    private RectTransform vignetteRect;
    private Image vignetteImage;

    private GameObject bannerRoot;
    private Text bannerTitle;
    private Text bannerCount;
    private Text bannerHint;
    private Font font;

    private float presence;   // 0..1: efek muncul/menghilang halus
    private float severity;   // 0..1: dihaluskan agar kecepatan debar tidak melompat
    private float phase;      // 0..1: posisi dalam satu siklus detak

    private void Awake()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        BuildVignette();
        BuildBanner();
        vignetteCanvas.gameObject.SetActive(false);
        bannerRoot.SetActive(false);
    }

    private void Start()
    {
        manager = GameOverManager.Instance;
        if (manager == null)
        {
            Debug.LogWarning("CriticalScreenEffectUI: GameOverManager tidak ditemukan; efek tidak aktif.", this);
            enabled = false;
        }
    }

    private void OnDestroy()
    {
        if (vignetteSprite != null) Destroy(vignetteSprite);
        if (vignetteTexture != null) Destroy(vignetteTexture);
        if (vignetteCanvas != null) Destroy(vignetteCanvas.gameObject);
        if (bannerRoot != null && bannerRoot.transform.parent != null) Destroy(bannerRoot.transform.parent.gameObject);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float targetSeverity = manager.IsGameOver ? 0f : manager.Severity;

        presence = Mathf.MoveTowards(presence, targetSeverity > 0f ? 1f : 0f, dt * (targetSeverity > 0f ? 3f : 1.5f));
        if (targetSeverity > 0f) severity = Mathf.MoveTowards(severity, targetSeverity, dt);

        bool vignetteVisible = presence > 0.001f;
        if (vignetteCanvas.gameObject.activeSelf != vignetteVisible) vignetteCanvas.gameObject.SetActive(vignetteVisible);

        float heart = 0f;
        if (vignetteVisible)
        {
            float cycle = Mathf.Lerp(slowestCycleSeconds, fastestCycleSeconds, severity);
            float previousPhase = phase;
            phase = (phase + dt / cycle) % 1f;
            if (phase < previousPhase) AudioManager.Play(SfxId.Survival_Heartbeat);
            heart = HeartBeat(phase);

            float alpha = Mathf.Lerp(restAlpha.x, restAlpha.y, severity) + Mathf.Lerp(beatAlpha.x, beatAlpha.y, severity) * heart;
            Color c = MarsUITheme.Danger;
            vignetteImage.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha * presence));
            vignetteRect.localScale = Vector3.one * Mathf.Lerp(RestScale, 1f, heart);
        }

        UpdateBanner(heart);
    }

    private void UpdateBanner(float heart)
    {
        bool show = !manager.IsGameOver && manager.HasEmergency;
        if (bannerRoot.activeSelf != show) bannerRoot.SetActive(show);
        if (!show) return;

        bannerTitle.text = manager.EmergencyTitle;
        bannerHint.text = manager.EmergencyHint;

        float left = manager.EmergencySecondsLeft;
        bannerCount.text = left >= 0f ? Mathf.CeilToInt(left).ToString() : "";
        bannerCount.transform.localScale = Vector3.one * (1f + 0.15f * heart);
        bannerTitle.color = Color.Lerp(MarsUITheme.Bad, MarsUITheme.TextPrimary, heart * 0.6f);
    }

    /// <summary>Bentuk detak "lub-dub": dua gundukan per siklus, yang kedua lebih kecil.</summary>
    private static float HeartBeat(float p)
    {
        float lub = Bump(p, 0.15f, 0.06f);
        float dub = 0.7f * Bump(p, 0.38f, 0.06f);
        return Mathf.Max(lub, dub);
    }

    private static float Bump(float p, float center, float width)
    {
        float d = (p - center) / width;
        return Mathf.Exp(-d * d);
    }

    // ---------- Pembuatan UI ----------

    private void BuildVignette()
    {
        vignetteTexture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Color32[] pixels = new Color32[TextureSize * TextureSize];
        for (int y = 0; y < TextureSize; y++)
        {
            float ny = (y + 0.5f) / TextureSize * 2f - 1f;
            for (int x = 0; x < TextureSize; x++)
            {
                float nx = (x + 0.5f) / TextureSize * 2f - 1f;

                // Jarak dari tengah; sumbu vertikal dilemahkan sehingga sisi kiri dan kanan paling merah.
                float d = Mathf.Sqrt(nx * nx + 0.6f * ny * ny);
                float t = Mathf.Clamp01(Mathf.InverseLerp(0.45f, 1.15f, d));
                float a = t * t * (3f - 2f * t);

                pixels[y * TextureSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }

        vignetteTexture.SetPixels32(pixels);
        vignetteTexture.Apply(false, true);
        vignetteSprite = Sprite.Create(vignetteTexture, new Rect(0f, 0f, TextureSize, TextureSize), new Vector2(0.5f, 0.5f), 100f);

        vignetteCanvas = MarsUITheme.CreateOverlayCanvas("CriticalVignetteCanvas", transform, vignetteSortingOrder, false);

        GameObject go = new GameObject("Vignette", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(vignetteCanvas.transform, false);

        vignetteRect = go.GetComponent<RectTransform>();
        vignetteRect.anchorMin = Vector2.zero;
        vignetteRect.anchorMax = Vector2.one;
        vignetteRect.offsetMin = Vector2.zero;
        vignetteRect.offsetMax = Vector2.zero;

        vignetteImage = go.GetComponent<Image>();
        vignetteImage.sprite = vignetteSprite;
        vignetteImage.color = new Color(1f, 1f, 1f, 0f);
        vignetteImage.raycastTarget = false;
    }

    private void BuildBanner()
    {
        Canvas canvas = MarsUITheme.CreateOverlayCanvas("CriticalBannerCanvas", transform, bannerSortingOrder, false);

        bannerRoot = new GameObject("EmergencyBanner", typeof(RectTransform), typeof(Image));
        bannerRoot.transform.SetParent(canvas.transform, false);

        // Pojok kanan bawah, tinggi sama dengan panel Suit O2 agar sejajar. Tanpa border.
        RectTransform rect = bannerRoot.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-BannerMargin, BannerMargin);
        rect.sizeDelta = new Vector2(BannerWidth, BannerHeight);

        Image background = bannerRoot.GetComponent<Image>();
        Color bg = MarsUITheme.PanelDeep;
        background.color = new Color(bg.r, bg.g, bg.b, 0.6f);
        background.raycastTarget = false;

        // Judul (atas) dan saran (bawah) di kiri; angka hitung mundur di kanan.
        bannerTitle = CreateText("Title", bannerRoot.transform, 22, FontStyle.Bold, MarsUITheme.Bad,
            TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(12f, 0f), new Vector2(-(BannerCountWidth + 8f), -4f));
        bannerHint = CreateText("Hint", bannerRoot.transform, 17, FontStyle.Normal, MarsUITheme.TextMuted,
            TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(12f, 4f), new Vector2(-(BannerCountWidth + 8f), 0f));
        bannerHint.resizeTextForBestFit = true;
        bannerHint.resizeTextMinSize = 11;
        bannerHint.resizeTextMaxSize = 17;
        bannerCount = CreateText("Count", bannerRoot.transform, 40, FontStyle.Bold, MarsUITheme.TextPrimary,
            TextAnchor.MiddleCenter, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-BannerCountWidth, 0f), new Vector2(-4f, 0f));
    }

    // offsetMin / offsetMax: jarak dari sudut bawah-kiri / atas-kanan area anchor.
    private Text CreateText(string name, Transform parent, int size, FontStyle style, Color color, TextAnchor alignment,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;

        Text text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.raycastTarget = false;
        return text;
    }
}
