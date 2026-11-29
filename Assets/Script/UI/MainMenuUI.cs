using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Main Menu sederhana (USULAN, permintaan developer): tombol Play, Settings, dan Credits. Play memuat scene game;
/// Settings membuka SettingsPanelUI (audio dan grafik, tersimpan di PlayerPrefs lewat GameSettings); Credits menampilkan
/// daftar kredit. Esc kembali dari Settings atau Credits ke menu utama.
/// Latar, halaman utama, dan halaman Credits juga dipakai menu jeda di scene game (PauseMenuUI).
/// Seluruh UI dibuat lewat kode (tanpa edit scene) dengan warna MarsUITheme, di satu Canvas overlay.
/// Letakkan komponen ini pada satu GameObject di scene MainMenu (menu Mars > Setup Main Menu membuatnya).
/// Kamera dan EventSystem dibuat otomatis bila belum ada. Scene game harus ada di Build Settings.
/// Catatan: GDD v1.2 menyebut tombol Quit di Main Menu; sesuai permintaan developer menu ini hanya
/// Play, Settings, dan Credits.
/// </summary>
public class MainMenuUI : MonoBehaviour
{
    [Header("Scene")]
    [Tooltip("Nama scene game. Harus ada di File > Build Profiles (Build Settings).")]
    [SerializeField] private string gameSceneName = "SampleScene";

    [Header("Judul")]
    [SerializeField] private string titleMain = "MARS";
    [SerializeField] private string titleSub = "LAST HARVEST";
    [SerializeField] private string tagline = "Pulang dan Melestarikan";

    // Isi layar Credits. Daftar lengkap sumber aset ada di CREDITS.md (root repository).
    // Kredit aset CC BY 4.0 wajib tetap ada (lihat Assets/UI/PixelUISciFi/CREDITS.txt).
    // Format tiap bagian: { judul, baris1, baris2, ... }.
    private static readonly string[][] CreditSections =
    {
        new[] { "GAME DEVELOPMENT", "YACIHUY TEAM - SMK YADIKA SUMEDANG - TEAM ID 274",
                "Rahmalia Pramudiyanti",
                "Kyla Syifa Lakeisha",
                "Rizki Ananda Saputra",
                "Taufik Alamsyah",
                "Vhilby Zaylanadiva Susnandi" },
        new[] { "UI ASSETS", "Pixel UI Sci-Fi Free by heyheythere",
                "CC BY 4.0 - heyheythere.itch.io/pixel-ui-scifi-free",
                "HUD icons, panels and bars (colors adapted)" },
        new[] { "TILEMAP SPRITES", "2D Character - Astronaut by Lootzifr",
                "Unity Asset Store (Standard Unity Asset Store EULA)" },
        new[] { "CHARACTER AND OBJECT ART", "YACIHUY TEAM" },
        // TODO sebelum rilis/submit: audio saat ini masih placeholder buatan skrip (Tools/AudioGen). Ganti dengan aset
        // berlisensi, lalu tambahkan bagian kredit audio dengan nama sumber dan lisensinya di sini dan di CREDITS.md.
        new[] { "ENGINE", "Unity" },
    };

    // Judul yang terakhir dipakai Main Menu, agar menu jeda menampilkan judul yang sama. Nilai awal (sama dengan
    // scene MainMenu) dipakai bila game dijalankan langsung dari scene game.
    internal static string TitleMain { get; private set; } = "THE LAST HARVEST";
    internal static string TitleSub { get; private set; } = "";
    internal static string Tagline { get; private set; } = "Beyond the Red Horizon";

    /// <summary>True selama Main Menu ada di scene. Menu jeda dan ikon gear tidak boleh tampil saat ini true.</summary>
    internal static bool IsShown { get; private set; }

    private enum Page { Main, Settings, Credits }

    private const float MenuButtonWidth = 440f;
    private const float MenuButtonHeight = 84f;

    private Page page = Page.Main;
    private bool loading;

    private GameObject mainPage;
    private GameObject creditsPage;
    private SettingsPanelUI settings;
    private Button playButton;

    private AudioSource audioSource;
    private AudioClip blip;

    private void Awake()
    {
        IsShown = true;
        Time.timeScale = 1f; // jaga-jaga bila menu dibuka setelah Game Over
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        TitleMain = titleMain;
        TitleSub = titleSub;
        Tagline = tagline;

        GameSettings.EnsureInitialized();
        EnsureCamera();
        EnsureEventSystem();

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        blip = BuildBlip();

        BuildUI();
        ShowPage(Page.Main);
    }

    private void OnDestroy()
    {
        IsShown = false;
        if (blip != null) Destroy(blip);
    }

    private void Update()
    {
        if (page != Page.Main && Input.GetKeyDown(KeyCode.Escape)) GoBack();
    }

    // ---------- Navigasi ----------

    private void ShowPage(Page target)
    {
        page = target;
        mainPage.SetActive(target == Page.Main);
        settings.Root.SetActive(target == Page.Settings);
        creditsPage.SetActive(target == Page.Credits);

        if (target == Page.Settings) settings.RefreshAll();
    }

    private void GoBack()
    {
        if (page == Page.Settings) GameSettings.Save();
        ShowPage(Page.Main);
    }

    private void Play()
    {
        if (loading) return;

        if (!Application.CanStreamedLevelBeLoaded(gameSceneName))
        {
            Debug.LogError("MainMenuUI: scene '" + gameSceneName + "' tidak ada di Build Settings. Jalankan menu Mars > Setup Main Menu.", this);
            return;
        }

        loading = true;
        playButton.interactable = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(gameSceneName);
    }

    private void PlayBlip()
    {
        // Klip Ui_Click dari AudioConfig dipakai bila ada; bila belum diisi, bunyi bawaan di bawah tetap berbunyi.
        if (AudioManager.Play(SfxId.Ui_Click)) return;

        if (audioSource != null && blip != null) audioSource.PlayOneShot(blip, GameSettings.SfxVolume);
    }

    // ---------- Pembuatan UI ----------

    private void BuildUI()
    {
        Canvas canvas = MarsUITheme.CreateOverlayCanvas("MainMenuCanvas", transform, 0, true);
        RectTransform canvasRect = canvas.GetComponent<RectTransform>();

        BuildMenuBackground(canvasRect);

        mainPage = BuildMainPage(canvasRect, titleMain, titleSub, tagline, "PLAY", Play,
            () => ShowPage(Page.Settings), () => ShowPage(Page.Credits), out playButton);
        settings = new SettingsPanelUI(canvasRect, GoBack, PlayBlip);
        creditsPage = BuildCreditsPage(canvasRect, GoBack);
    }

    // Latar Main Menu: mainmenu1 dari MarsUISkin sebagai dasar, dengan percikan api yang digambar lewat kode di atasnya
    // (MenuEmberEffect, tanpa gambar tambahan). Gambar 16:9 diisikan penuh (aspect fill, dipotong bila rasio layar
    // berbeda). Tanpa sprite di skin: latar lama. Dipakai Main Menu dan Pause Menu.
    internal static void BuildMenuBackground(RectTransform parent)
    {
        Sprite frame1 = MarsUISkin.MenuBackground1;
        if (frame1 == null)
        {
            BuildBackground(parent);
            return;
        }

        RectTransform root = MarsMenuUi.CreateRect("MenuBackground", parent);
        MarsMenuUi.Stretch(root);

        CreateFillImage("Frame1", root, frame1, Color.white);

        RectTransform embers = MarsMenuUi.CreateRect("Embers", root);
        MarsMenuUi.Stretch(embers);
        embers.gameObject.AddComponent<MenuEmberEffect>().Initialize(embers);
    }

    private static Image CreateFillImage(string name, Transform parent, Sprite sprite, Color color)
    {
        Image image = MarsMenuUi.CreateImage(name, parent, color);
        image.sprite = sprite;

        AspectRatioFitter fitter = image.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
        return image;
    }

    // Latar: langit gelap, bintang kecil (acak tetap), dan tanah Mars di bawah.
    internal static void BuildBackground(RectTransform parent)
    {
        Image sky = MarsMenuUi.CreateImage("Sky", parent, MarsUITheme.PanelDeep);
        MarsMenuUi.Stretch(sky.rectTransform);

        System.Random random = new System.Random(7);
        Color starColor = MarsUITheme.TextMuted;
        for (int i = 0; i < 70; i++)
        {
            float x = (float)random.NextDouble();
            float y = 0.3f + 0.7f * (float)random.NextDouble();
            float size = 3f + random.Next(0, 3) * 2f;
            float alpha = 0.25f + 0.5f * (float)random.NextDouble();

            Image star = MarsMenuUi.CreateImage("Star", sky.transform, new Color(starColor.r, starColor.g, starColor.b, alpha));
            RectTransform r = star.rectTransform;
            r.anchorMin = new Vector2(x, y);
            r.anchorMax = new Vector2(x, y);
            r.sizeDelta = new Vector2(size, size);
        }

        Image ground = MarsMenuUi.CreateImage("Ground", parent, Color.Lerp(MarsUITheme.PanelDeep, MarsUITheme.Border, 0.5f));
        RectTransform g = ground.rectTransform;
        g.anchorMin = Vector2.zero;
        g.anchorMax = new Vector2(1f, 0.26f);
        g.offsetMin = Vector2.zero;
        g.offsetMax = Vector2.zero;

        Image horizon = MarsMenuUi.CreateImage("Horizon", ground.transform, MarsUITheme.Border);
        RectTransform h = horizon.rectTransform;
        h.anchorMin = new Vector2(0f, 1f);
        h.anchorMax = new Vector2(1f, 1f);
        h.pivot = new Vector2(0.5f, 1f);
        h.sizeDelta = new Vector2(0f, 6f);
    }

    /// <summary>Judul dan tiga tombol: tombol utama (PLAY atau RESUME), SETTINGS, dan CREDITS.</summary>
    internal static GameObject BuildMainPage(RectTransform parent, string titleMain, string titleSub, string tagline,
        string primaryLabel, UnityAction onPrimary, UnityAction onSettings, UnityAction onCredits, out Button primaryButton)
    {
        RectTransform root = MarsMenuUi.CreateRect("MainPage", parent);
        MarsMenuUi.Stretch(root);

        // Judul di atas tengah
        RectTransform titleBlock = MarsMenuUi.CreateRect("TitleBlock", root);
        titleBlock.anchorMin = new Vector2(0.5f, 0.5f);
        titleBlock.anchorMax = new Vector2(0.5f, 0.5f);
        titleBlock.pivot = new Vector2(0.5f, 0f);
        titleBlock.anchoredPosition = new Vector2(0f, 90f);
        titleBlock.sizeDelta = new Vector2(1200f, 330f);
        MarsMenuUi.AddVertical(titleBlock.gameObject, 0f, 0, TextAnchor.LowerCenter);

        Text main = MarsMenuUi.CreateText("TitleMain", titleBlock, titleMain, 170, FontStyle.Bold, MarsUITheme.TextPrimary, TextAnchor.MiddleCenter);
        MarsMenuUi.SetSize(main.gameObject, -1f, 190f);
        Text sub = MarsMenuUi.CreateText("TitleSub", titleBlock, titleSub, 76, FontStyle.Bold, MarsUITheme.Accent, TextAnchor.MiddleCenter);
        MarsMenuUi.SetSize(sub.gameObject, -1f, 90f);
        Text tagText = MarsMenuUi.CreateText("Tagline", titleBlock, tagline, 28, FontStyle.Italic, MarsUITheme.TextMuted, TextAnchor.MiddleCenter);
        MarsMenuUi.SetSize(tagText.gameObject, -1f, 44f);

        // Tombol di bawah judul
        RectTransform buttons = MarsMenuUi.CreateRect("Buttons", root);
        buttons.anchorMin = new Vector2(0.5f, 0.5f);
        buttons.anchorMax = new Vector2(0.5f, 0.5f);
        buttons.pivot = new Vector2(0.5f, 1f);
        buttons.anchoredPosition = new Vector2(0f, 60f);
        buttons.sizeDelta = new Vector2(MenuButtonWidth, 3f * MenuButtonHeight + 2f * 18f);
        MarsMenuUi.AddVertical(buttons.gameObject, 18f, 0, TextAnchor.UpperCenter);

        primaryButton = AddMenuButton(buttons, primaryLabel, onPrimary);
        AddMenuButton(buttons, "SETTINGS", onSettings);
        AddMenuButton(buttons, "CREDITS", onCredits);

        // Versi di pojok kanan bawah
        Text version = MarsMenuUi.CreateText("Version", root, "v" + Application.version, 22, FontStyle.Normal, MarsUITheme.TextMuted, TextAnchor.LowerRight);
        RectTransform v = version.rectTransform;
        v.anchorMin = new Vector2(1f, 0f);
        v.anchorMax = new Vector2(1f, 0f);
        v.pivot = new Vector2(1f, 0f);
        v.anchoredPosition = new Vector2(-20f, 16f);
        v.sizeDelta = new Vector2(300f, 32f);

        return root.gameObject;
    }

    // Tombol minimalis: hanya teks, tanpa latar dan tanpa garis tepi. Teks itu sendiri menjadi area klik dan
    // warnanya berubah saat disorot (hover). Ukuran slot (MenuButtonWidth x MenuButtonHeight) tetap sama
    // supaya jarak antar tombol tidak berubah.
    private static Button AddMenuButton(Transform parent, string label, UnityAction onClick)
    {
        Text text = MarsMenuUi.CreateText(label + "Button", parent, label, 40, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.raycastTarget = true;

        Button button = text.gameObject.AddComponent<Button>();
        button.targetGraphic = text;

        // Warna dipegang ColorBlock (Text.color dibuat putih), sama seperti MarsUITheme.StyleButton.
        ColorBlock colors = button.colors;
        colors.normalColor = MarsUITheme.TextPrimary;
        colors.highlightedColor = MarsUITheme.Accent;
        colors.pressedColor = MarsUITheme.TextMuted;
        colors.selectedColor = MarsUITheme.TextPrimary;
        Color primary = MarsUITheme.TextPrimary;
        colors.disabledColor = new Color(primary.r, primary.g, primary.b, 0.45f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;

        if (onClick != null) button.onClick.AddListener(onClick);
        MarsMenuUi.SetSize(button.gameObject, MenuButtonWidth, MenuButtonHeight);
        return button;
    }

    internal static GameObject BuildCreditsPage(RectTransform parent, UnityAction onBack)
    {
        RectTransform root = MarsMenuUi.CreateRect("CreditsPage", parent);
        MarsMenuUi.Stretch(root);

        Image dim = MarsMenuUi.CreateImage("Dim", root, MarsUITheme.Overlay);
        MarsMenuUi.Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        Image panel = MarsMenuUi.CreateImage("Panel", root, MarsUITheme.Panel);
        panel.raycastTarget = true;
        MarsUITheme.AddBorder(panel.gameObject, 3f);
        RectTransform p = panel.rectTransform;
        p.anchorMin = new Vector2(0.5f, 0.5f);
        p.anchorMax = new Vector2(0.5f, 0.5f);
        p.pivot = new Vector2(0.5f, 0.5f);
        p.sizeDelta = new Vector2(1000f, 760f);
        MarsMenuUi.AddVertical(panel.gameObject, 10f, 30, TextAnchor.UpperCenter);

        Text title = MarsMenuUi.CreateText("Title", panel.transform, "CREDITS", 54, FontStyle.Bold, MarsUITheme.Accent, TextAnchor.MiddleCenter);
        MarsMenuUi.SetSize(title.gameObject, -1f, 72f);

        // Daftar kredit di area gulir (mengisi sisa tinggi panel); roda mouse / drag untuk menggulir bila daftar panjang.
        RectTransform viewport = MarsMenuUi.CreateRect("Viewport", panel.transform);
        viewport.gameObject.AddComponent<RectMask2D>();
        Image viewportHit = viewport.gameObject.AddComponent<Image>();
        viewportHit.color = Color.clear; // agar area gulir menerima drag/roda mouse
        MarsMenuUi.SetSize(viewport.gameObject, -1f, 0f, 0f, 1f);

        RectTransform list = MarsMenuUi.CreateRect("List", viewport);
        list.anchorMin = new Vector2(0f, 1f);
        list.anchorMax = new Vector2(1f, 1f);
        list.pivot = new Vector2(0.5f, 1f);
        list.anchoredPosition = Vector2.zero;
        list.sizeDelta = Vector2.zero;
        MarsMenuUi.AddVertical(list.gameObject, 4f, 0, TextAnchor.UpperCenter);
        list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = list;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        for (int s = 0; s < CreditSections.Length; s++)
        {
            string[] section = CreditSections[s];

            Text heading = MarsMenuUi.CreateText("Heading", list, section[0], 26, FontStyle.Bold, MarsUITheme.Accent, TextAnchor.MiddleCenter);
            MarsMenuUi.SetSize(heading.gameObject, -1f, s == 0 ? 36f : 54f); // jarak lebih longgar antar bagian

            for (int i = 1; i < section.Length; i++)
            {
                Text line = MarsMenuUi.CreateText("Line", list, section[i], 28, FontStyle.Normal, MarsUITheme.TextPrimary, TextAnchor.MiddleCenter);
                MarsMenuUi.SetSize(line.gameObject, -1f, 38f);
            }
        }

        // Dibungkus baris horizontal agar lebar tombol (300) dihormati; grup vertikal induk melebarkan anaknya penuh.
        RectTransform backRow = MarsMenuUi.CreateRect("BackRow", panel.transform);
        MarsMenuUi.AddHorizontal(backRow.gameObject, 0f, TextAnchor.MiddleCenter);
        MarsMenuUi.SetSize(backRow.gameObject, -1f, 64f);
        Button back = MarsMenuUi.CreateButton("BackButton", backRow, "BACK", 28, onBack);
        MarsMenuUi.SetSize(back.gameObject, 300f, -1f);

        return root.gameObject;
    }

    // ---------- Perlengkapan scene ----------

    private static void EnsureCamera()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            GameObject go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            go.tag = "MainCamera";
            cam = go.GetComponent<Camera>();
        }

        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = MarsUITheme.PanelDeep;
        if (FindFirstObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null) return;

        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    // Bunyi uji singkat (nada sinus 0,12 detik dengan pelemahan), dibuat lewat kode tanpa aset audio.
    private static AudioClip BuildBlip()
    {
        const int sampleRate = 44100;
        int count = (int)(sampleRate * 0.12f);
        float[] data = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sampleRate;
            float envelope = 1f - i / (float)count;
            data[i] = Mathf.Sin(2f * Mathf.PI * 660f * t) * envelope * 0.5f;
        }

        AudioClip clip = AudioClip.Create("MenuBlip", count, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
