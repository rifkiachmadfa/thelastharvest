using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Percikan api realistis untuk latar Main Menu dan Pause Menu, digambar lewat kode (tanpa gambar): bara yang menyala
/// putih-kuning lalu mendingin menjadi oranye dan merah tua sambil memudar, dengan halo cahaya lembut, gerak turbulen
/// (noise Perlin) di atas angin yang berhembus bergelombang, dan percikan cepat yang sesekali melesat. Tiga lapis
/// kedalaman (jauh = kecil, redup, lambat) memberi kesan ruang. Bara muncul dari sumber api di kanan bawah (sesuai cahaya
/// merah pada gambar latar) dan hanyut ke kiri atas. Cahaya sekitar di sumber api berkedip pelan.
/// Memakai Image uGUI yang didaur ulang (jumlah tetap, tanpa alokasi saat berjalan) dan waktu tanpa skala agar tetap
/// hidup saat Time.timeScale = 0. Hanya tampilan: tidak berisi logika game.
/// Semua angka adalah USULAN; ubah di Inspector bila terlalu ramai, terlalu terang, atau terlalu cepat.
/// </summary>
public sealed class MenuEmberEffect : MonoBehaviour
{
    [Header("Jumlah (tiap bara memakai dua Image: halo dan inti)")]
    [SerializeField, Min(1)] private int count = 40;

    [Header("Sumber api (fraksi layar; gambar latar bercahaya di kanan bawah)")]
    [SerializeField, Range(0f, 1f)] private float sourceX = 0.85f;
    [SerializeField, Range(0f, 1f)] private float sourceSpread = 0.3f;

    [Header("Ukuran (satuan Canvas 1920x1080, sebelum skala kedalaman)")]
    [SerializeField] private Vector2 coreSizeRange = new Vector2(5f, 10f);
    [SerializeField, Min(1f)] private float haloScale = 5f;

    [Header("Gerak (satuan Canvas per detik)")]
    [SerializeField] private Vector2 riseSpeedRange = new Vector2(45f, 130f);
    [Tooltip("Angin dasar; negatif = ke kiri.")]
    [SerializeField] private float wind = -25f;
    [Tooltip("Kekuatan hembusan angin yang bergelombang pelan dan dirasakan semua bara.")]
    [SerializeField, Min(0f)] private float gustAmount = 40f;
    [Tooltip("Kekuatan belokan acak tiap bara.")]
    [SerializeField, Min(0f)] private float turbulence = 70f;

    [Header("Hidup")]
    [SerializeField] private Vector2 lifeRange = new Vector2(5f, 11f);
    [Tooltip("Peluang sebuah bara menjadi percikan cepat (lebih kencang, lebih singkat, memanjang).")]
    [SerializeField, Range(0f, 1f)] private float sparkChance = 0.15f;

    [Header("Kilau")]
    [SerializeField, Range(0f, 1f)] private float maxAlpha = 0.95f;
    [Tooltip("Seberapa dalam bara berkedip (0 = tetap, 1 = hampir padam di sela kedipan).")]
    [SerializeField, Range(0f, 1f)] private float flickerDepth = 0.45f;
    [Tooltip("Alpha cahaya sekitar di sumber api (0 = mati).")]
    [SerializeField, Range(0f, 0.5f)] private float ambientGlowAlpha = 0.14f;

    private static readonly Color HotWhite = MarsUITheme.Hex(0xFFEE9E);
    private static readonly Color HotOrange = MarsUITheme.Hex(0xFF8C1F);
    private static readonly Color CoolRed = MarsUITheme.Hex(0x9E1F0A);

    private static Sprite haloSprite;
    private static Sprite coreSprite;

    private sealed class Ember
    {
        public RectTransform haloRect;
        public Image halo;
        public RectTransform coreRect;
        public Image core;
        public float depth;            // 0 = jauh, 1 = dekat (tetap per bara, juga menentukan urutan gambar)
        public float x, y;
        public float speed;
        public float age, life;
        public float seed;
        public float angle;
        public bool spark;
    }

    private RectTransform container;
    private Image ambient;
    private RectTransform ambientRect;
    private Ember[] embers;
    private float time;
    private bool placed; // posisi awal baru diacak saat ukuran layar sudah diketahui (frame pertama Update)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        haloSprite = null;
        coreSprite = null;
    }

    public void Initialize(RectTransform area)
    {
        container = area;
        if (haloSprite == null) haloSprite = CreateRadialSprite(64, 2.4f);
        if (coreSprite == null) coreSprite = CreateRadialSprite(32, 1.5f);

        ambient = MarsMenuUi.CreateImage("AmbientGlow", container, Color.clear);
        ambient.sprite = haloSprite;
        ambientRect = ambient.rectTransform;
        SetBottomLeftAnchor(ambientRect);
        ambientRect.sizeDelta = new Vector2(1600f, 1200f);

        embers = new Ember[count];
        for (int i = 0; i < count; i++)
        {
            // Urutan dibuat dari jauh ke dekat supaya bara dekat tergambar di atas bara jauh.
            Ember e = new Ember { depth = count > 1 ? (float)i / (count - 1) : 1f };

            e.halo = MarsMenuUi.CreateImage("EmberHalo", container, Color.clear);
            e.halo.sprite = haloSprite;
            e.haloRect = e.halo.rectTransform;
            SetBottomLeftAnchor(e.haloRect);

            e.core = MarsMenuUi.CreateImage("EmberCore", container, Color.clear);
            e.core.sprite = coreSprite;
            e.coreRect = e.core.rectTransform;
            SetBottomLeftAnchor(e.coreRect);

            embers[i] = e;
        }
    }

    private static void SetBottomLeftAnchor(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
    }

    private void Update()
    {
        if (embers == null) return;

        Rect area = container.rect;
        float w = area.width;
        float h = area.height;
        if (w <= 0f || h <= 0f) return;

        if (!placed)
        {
            placed = true;
            for (int i = 0; i < embers.Length; i++) Respawn(embers[i], w, h, true);
        }

        float dt = Time.unscaledDeltaTime;
        time += dt;

        // Hembusan angin bersama (gelombang pelan) dan cahaya sekitar yang berkedip pelan.
        float gust = (Mathf.PerlinNoise(time * 0.15f, 3.7f) - 0.5f) * 2f * gustAmount;
        float glowFlicker = Mathf.Lerp(0.7f, 1f, Mathf.PerlinNoise(time * 0.8f, 9.1f));
        ambientRect.anchoredPosition = new Vector2(sourceX * w, 0f);
        ambient.color = new Color(CoolRed.r * 1.4f, CoolRed.g * 1.2f, CoolRed.b, ambientGlowAlpha * glowFlicker);

        for (int i = 0; i < embers.Length; i++)
        {
            Ember e = embers[i];
            e.age += dt;
            float t = e.age / e.life; // 0 = baru menyala, 1 = padam

            if (t >= 1f || e.y > h + 60f || e.x < -80f || e.x > w + 80f)
            {
                Respawn(e, w, h, false);
                continue;
            }

            // Kecepatan: angin + hembusan (lebih terasa pada bara dekat), belokan acak, dan naik yang melambat saat mendingin.
            float depthWind = Mathf.Lerp(0.6f, 1.2f, e.depth);
            float turbX = (Mathf.PerlinNoise(e.seed, e.age * 0.6f) - 0.5f) * 2f * turbulence * Mathf.Lerp(0.5f, 1f, e.depth);
            float turbY = (Mathf.PerlinNoise(e.seed + 19f, e.age * 0.8f) - 0.5f) * 2f * turbulence * 0.35f;
            float vx = (wind + gust) * depthWind + turbX;
            float vy = e.speed * (1f - 0.35f * t) + turbY;
            e.x += vx * dt;
            e.y += vy * dt;

            // Panas: 1 saat menyala, 0 saat padam. Warna inti putih-kuning > oranye > merah tua.
            float heat = 1f - t;
            float ignite = Mathf.SmoothStep(0f, 1f, t / 0.06f);               // menyala cepat
            float fade = ignite * Mathf.Pow(heat, 0.8f);                       // memudar perlahan
            float flicker = Mathf.Lerp(1f - flickerDepth, 1f, Mathf.PerlinNoise(e.seed + 31f, e.age * 10f));
            float alpha = maxAlpha * fade * flicker * Mathf.Lerp(0.4f, 1f, e.depth);

            Color coreColor = HeatColor(heat);
            coreColor.a = alpha;
            e.core.color = coreColor;

            Color haloColor = HeatColor(heat * 0.6f); // halo lebih merah daripada inti
            haloColor.a = alpha * 0.4f;
            e.halo.color = haloColor;

            Vector2 position = new Vector2(e.x, e.y);
            e.coreRect.anchoredPosition = position;
            e.haloRect.anchoredPosition = position;

            // Inti memanjang searah gerak (jelas pada percikan cepat); sudut mengikuti arah dengan halus.
            float targetAngle = Mathf.Atan2(vy, vx) * Mathf.Rad2Deg;
            e.angle = Mathf.LerpAngle(e.angle, targetAngle, 6f * dt);
            e.coreRect.localRotation = Quaternion.Euler(0f, 0f, e.angle);
        }
    }

    // Mengacak ulang satu bara. initial = true: tersebar di layar dengan umur acak (agar tidak mulai kosong).
    private void Respawn(Ember e, float w, float h, bool initial)
    {
        e.spark = Random.value < sparkChance;
        e.life = Random.Range(lifeRange.x, lifeRange.y) * (e.spark ? 0.5f : 1f);
        e.age = initial ? Random.Range(0f, e.life) : 0f;
        e.seed = Random.Range(0f, 100f);

        float depthSpeed = Mathf.Lerp(0.6f, 1.2f, e.depth);
        e.speed = Random.Range(riseSpeedRange.x, riseSpeedRange.y) * depthSpeed * (e.spark ? 2.2f : 1f);

        // Muncul di sekitar sumber api (sebaran segitiga), tepat di bawah tepi layar.
        float triangle = Random.value + Random.value - 1f;
        e.x = Mathf.Clamp(sourceX + triangle * sourceSpread, -0.1f, 1.1f) * w;
        e.y = -30f;
        if (initial)
        {
            e.x += wind * e.age;
            e.y += e.speed * e.age * 0.85f;
        }

        float size = Random.Range(coreSizeRange.x, coreSizeRange.y) * Mathf.Lerp(0.5f, 1.4f, e.depth);
        float stretch = e.spark ? Random.Range(2f, 3.2f) : 1f;
        e.coreRect.sizeDelta = new Vector2(size * stretch, size);
        e.haloRect.sizeDelta = Vector2.one * (size * haloScale * (e.spark ? 0.6f : 1f));
        e.angle = 90f; // mulai menghadap ke atas

        e.core.color = Color.clear;
        e.halo.color = Color.clear;
    }

    // 1 = putih kekuningan, 0.5 = oranye, 0 = merah tua.
    private static Color HeatColor(float heat)
    {
        heat = Mathf.Clamp01(heat);
        return heat > 0.5f
            ? Color.Lerp(HotOrange, HotWhite, (heat - 0.5f) * 2f)
            : Color.Lerp(CoolRed, HotOrange, heat * 2f);
    }

    // Sprite putih bulat dengan alpha menurun halus dari tengah ke tepi (power besar = lebih lembut). Diwarnai lewat Image.color.
    private static Sprite CreateRadialSprite(int size, float power)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;

        Color32[] pixels = new Color32[size * size];
        float center = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float r = Mathf.Sqrt(dx * dx + dy * dy) / center;
                float a = r >= 1f ? 0f : Mathf.Pow(1f - r, power);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
