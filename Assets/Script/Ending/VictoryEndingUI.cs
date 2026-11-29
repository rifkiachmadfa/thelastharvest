using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Ending Victory (GDD 6.2). Dimulai otomatis ketika timer HARI TERAKHIR habis (TimeManager.OnDayTimeEnded pada hari
/// TotalDays) dan pemain belum Game Over. Urutannya:
/// 1. Menunggu dialog / panel yang sedang terbuka selesai, lalu membekukan game (Time.timeScale = 0, gerak Player dikunci,
///    TimeManager.ExternalPause aktif).
/// 2. Layar memudar langsung ke latar Main Menu (gambar yang sama dan partikel bara MenuEmberEffect); HUD, hotbar
///    inventory, dan overlay UI lain ikut memudar bersamaan.
/// 3. Narasi penutup: nasib astronot dari keberangkatan dari Mars sampai tiba di Bumi, tampil paragraf demi paragraf
///    (muncul, tertahan sesuai panjang teks, lalu memudar). E / Spasi / Enter / klik = paragraf berikutnya, Esc = lewati.
/// 4. Teks hilang dan halaman Main Menu (judul, PLAY, SETTINGS, CREDITS) muncul memudar di latar yang sama.
///    PLAY memuat ulang scene game. Esc di Settings / Credits kembali ke halaman utama.
/// Dialog TARS dan potret astronot yang lama masih ada: aktifkan playTarsDialogue (default mati) untuk memutarnya
/// lebih dulu, sebelum latar Main Menu muncul.
/// Hanya cerita penutup, bukan quest (GDD 6.1). Komponen dibuat otomatis setiap scene game dimuat bila belum ada,
/// mirip GameOverManager; UI dibuat lewat kode (tanpa edit scene). Semua angka dan teks dialog adalah USULAN, ditulis AI,
/// dan perlu ditinjau developer. Memakai waktu unscaled karena Time.timeScale = 0 selama ending.
/// </summary>
public class VictoryEndingUI : MonoBehaviour
{
    private struct Line
    {
        public bool isTars;
        public string text;

        public Line(bool isTars, string text)
        {
            this.isTars = isTars;
            this.text = text;
        }
    }

    // Dialog sudah tertulis: pemain hanya membaca. USULAN, silakan edit.
    private static readonly Line[] Script =
    {
        new Line(true,  "Waktu hari terakhir telah habis. Seluruh sistem habitat masih berfungsi."),
        new Line(false, "{Days} hari... Kita benar-benar berhasil, TARS?"),
        new Line(true,  "Konfirmasi dari Bumi baru saja diterima. Roket penjemput telah mendarat di dekat habitat."),
        new Line(false, "Roket? Di sini? Aku hampir tidak percaya."),
        new Line(true,  "Sensor luar mendeteksi pendaratan stabil. Tim penjemputan sedang menuju airlock."),
        new Line(false, "Kentang-kentang itu... aku tidak ingin meninggalkannya begitu saja."),
        new Line(true,  "Tanaman Anda sudah memberi cukup. Habitat ini akan menjadi bukti bahwa kehidupan bisa bertahan di Mars."),
        new Line(false, "Kalau begitu, ayo pulang."),
        new Line(true,  "Dimengerti. Selamat telah bertahan hidup selama {days} hari. Mari kita pulang."),
    };

    // Narasi penutup: nasib astronot dari keberangkatan dari Mars sampai tiba di Bumi. USULAN, ditulis AI, perlu ditinjau
    // developer. {days} / {Days} = jumlah hari dalam kata (lihat ExpandTokens). Istilah resource memakai bahasa Inggris.
    private static readonly string[] Narration =
    {
        "Hari terakhir di Mars akhirnya usai. Di luar habitat, roket penjemput mendarat tepat seperti yang dijanjikan Bumi.",
        "TARS menyampaikan pesan terakhirnya: \"{Days} hari bertahan hidup. Konfirmasi dari Bumi diterima. Tim penjemputan telah tiba.\"",
        "Sang astronot menutup pintu airlock untuk terakhir kalinya, membawa segenggam bibit kentang dari kebun yang telah menyelamatkan hidupnya.",
        "Roket meninggalkan permukaan Mars. Habitat kecil itu mengecil di kejauhan, lalu hilang di balik debu merah.",
        "Berbulan-bulan ia melayang dalam sunyi, mengingat setiap hari di Mars: Ice yang digali, Water yang dijaga, Oxygen yang tidak boleh habis.",
        "Lalu di kejauhan, sebuah titik biru pucat tampak membesar. Bumi.",
        "Kapsul menembus atmosfer dan mendarat dengan selamat. Untuk pertama kalinya setelah sekian lama, ia menghirup udara yang segar.",
        "Habitat dan kebunnya tetap berdiri di Mars, bukti bahwa kehidupan bisa bertahan di sana. Dan bibit-bibit itu tumbuh kembali di tanah Bumi.",
        "Pulang dan Melestarikan.",
    };

    private enum Page { Main, Settings, Credits }

    [Header("Tampilan (USULAN, ubah lewat Inspector bila perlu)")]
    [SerializeField] private int sortingOrder = 950; // di atas menu jeda (900), di bawah Game Over (1000)
    [SerializeField, Min(0.1f)] private float hudFadeSeconds = 1.2f;
    [SerializeField, Min(0.1f)] private float panelFadeSeconds = 0.8f;
    [SerializeField, Range(0f, 1f)] private float dimAlpha = 0.72f;
    [SerializeField, Min(5f)] private float charsPerSecond = 45f;
    [SerializeField, Min(100f)] private float portraitHeight = 780f;
    [SerializeField, Min(100f)] private float playerPortraitHeight = 640f;
    [Tooltip("Detik per ganti sprite mulut astronot (terbuka / tertutup) saat teks diketik.")]
    [SerializeField, Min(0.04f)] private float mouthFlapSeconds = 0.12f;
    [SerializeField, Min(0f)] private float inputDelaySeconds = 0.35f;

    [Header("Ending naratif di latar Main Menu (USULAN)")]
    [Tooltip("Mati (default): ending langsung memudar ke latar Main Menu. Nyala: dialog TARS dan astronot diputar lebih dulu.")]
    [SerializeField] private bool playTarsDialogue = false;
    [Tooltip("Lama layar memudar ke latar Main Menu (detik).")]
    [SerializeField, Min(0.1f)] private float backgroundFadeSeconds = 1.6f;
    [Tooltip("Lama teks narasi muncul dan memudar (detik).")]
    [SerializeField, Min(0.1f)] private float narrationFadeSeconds = 1f;
    [Tooltip("Lama dasar teks tertahan (detik), ditambah waktu baca per huruf.")]
    [SerializeField, Min(0f)] private float narrationBaseHoldSeconds = 2.5f;
    [SerializeField, Min(0f)] private float narrationSecondsPerChar = 0.035f;
    [Tooltip("Keredupan latar di belakang teks narasi agar mudah dibaca (0 = tanpa peredup).")]
    [SerializeField, Range(0f, 1f)] private float narrationDimAlpha = 0.5f;
    [Tooltip("Lama halaman menu memudar muncul setelah narasi selesai (detik).")]
    [SerializeField, Min(0.1f)] private float menuFadeSeconds = 1f;

    private TimeManager time;
    private Canvas canvas;
    private CanvasGroup rootGroup;
    private CanvasGroup dialogueGroup;
    private CanvasGroup backgroundGroup;
    private CanvasGroup menuGroup;
    private Image narrationDim;
    private Text narrationText;
    private Text narrationHint;
    private GameObject mainPage;
    private GameObject creditsPage;
    private SettingsPanelUI settings;
    private Image dim;
    private Image portrait;
    private RectTransform portraitRect;
    private Vector2 portraitBasePosition;
    private Image playerPortrait;
    private RectTransform playerPortraitRect;
    private Vector2 playerPortraitBasePosition;
    private RectTransform plateRect;
    private RectTransform bodyRect;
    private RectTransform hintRect;
    private Sprite playerOpen;
    private Sprite playerClosed;
    private float tarsVisible = 1f;
    private float playerVisible;
    private Text speakerText;
    private Text bodyText;
    private Text hintText;
    private Image speakerPlate;
    private Font font;

    // Tata letak kotak dialog (referensi 1920x1080).
    private const float BoxWidth = 1320f;
    private const float BoxHeight = 280f;
    private const float BoxBottom = 70f;
    private const float TextPadPlain = 50f;
    private const float TextPadWithPortrait = 350f;        // ruang untuk sprite TARS yang menimpa tepi kiri kotak
    private const float PlayerTextPadWithPortrait = 410f;  // ruang untuk potret astronot yang menimpa tepi kanan kotak

    private bool running;
    private bool timeFrozen;
    private float lastLineShownAt;
    private bool menuReady;
    private bool skipNarration;
    private Page page = Page.Main;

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
        if (TimeManager.Instance == null) return; // bukan scene game (mis. Main Menu)
        if (FindFirstObjectByType<VictoryEndingUI>() != null) return;

        new GameObject("VictoryEnding").AddComponent<VictoryEndingUI>();
    }

    private void Awake()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        GameSettings.EnsureInitialized();
        Build();
        canvas.gameObject.SetActive(false);
    }

    private void Start()
    {
        time = TimeManager.Instance;
        if (time == null)
        {
            enabled = false;
            return;
        }

        time.OnDayTimeEnded += HandleDayTimeEnded;
    }

    private void OnDestroy()
    {
        if (time != null) time.OnDayTimeEnded -= HandleDayTimeEnded;
        if (timeFrozen) Time.timeScale = 1f; // jangan tinggalkan game membeku
        if (canvas != null) Destroy(canvas.gameObject);
    }

    private void Update()
    {
        if (!menuReady || page == Page.Main) return;

        if (Input.GetKeyDown(KeyCode.Escape)) GoBack();
    }

    private void HandleDayTimeEnded()
    {
        if (running || time == null) return;
        if (time.CurrentDay < time.TotalDays) return; // hanya akhir hari terakhir

        GameOverManager gameOver = GameOverManager.Instance;
        if (gameOver != null && gameOver.IsGameOver) return;

        StartCoroutine(EndingRoutine());
    }

    // ---------- Alur ending ----------

    private IEnumerator EndingRoutine()
    {
        running = true;

        // Tunggu dialog / panel yang sedang terbuka selesai, supaya tidak terpotong mendadak.
        DialogueUI dialogue = FindFirstObjectByType<DialogueUI>();
        while ((dialogue != null && dialogue.IsOpen) || StorageUI.IsOpen || MachinePanelUI.IsOpen || PauseMenuUI.IsOpen)
        {
            if (IsGameOver()) { running = false; yield break; }
            yield return null;
        }

        if (IsGameOver()) { running = false; yield break; }

        // Bekukan dunia: stok, hunger, dan oksigen tidak boleh berubah selama ending.
        time.ExternalPause = true;
        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player != null) player.MovementEnabled = false;
        Time.timeScale = 0f;
        timeFrozen = true;

        EnsureEventSystem();

        // 1. Layar memudar ke latar Main Menu; HUD dan overlay lain ikut memudar bersamaan. Bila playTarsDialogue nyala,
        //    dialog TARS dan astronot tampil lebih dulu di atas game yang diredupkan, baru latar Main Menu.
        List<Canvas> canvasesToDisable = new List<Canvas>();
        List<CanvasGroup> hudGroups = CollectHudGroups(canvasesToDisable);

        AudioManager.Victory();

        if (playTarsDialogue)
        {
            Sprite tarsSprite = FindTarsPortrait();
            portrait.sprite = tarsSprite;
            portrait.enabled = tarsSprite != null;

            ResolvePlayerSprites();
            playerPortrait.sprite = playerClosed != null ? playerClosed : playerOpen;
            playerPortrait.enabled = playerPortrait.sprite != null;
            tarsVisible = 1f;
            playerVisible = 0f;
        }

        rootGroup.alpha = 0f;
        backgroundGroup.alpha = playTarsDialogue ? 0f : 1f;
        dialogueGroup.alpha = 1f;
        dialogueGroup.gameObject.SetActive(playTarsDialogue);
        canvas.gameObject.SetActive(true);

        Coroutine hudFade = StartCoroutine(FadeGroups(hudGroups, 0f, hudFadeSeconds));
        yield return FadeSingle(rootGroup, 1f, playTarsDialogue ? panelFadeSeconds : backgroundFadeSeconds);
        yield return hudFade;
        foreach (CanvasGroup g in hudGroups)
        {
            if (g == null) continue;

            g.blocksRaycasts = false;
            g.interactable = false;
        }
        foreach (Canvas c in canvasesToDisable)
        {
            if (c != null) c.enabled = false; // mencegah skrip lain menampilkannya lagi
        }

        // 2. (Opsional) dialog TARS dan astronot, lalu dialog memudar sambil latar Main Menu muncul.
        if (playTarsDialogue)
        {
            yield return PlayDialogue();
            AudioManager.DialogueClosed();

            Coroutine backgroundIn = StartCoroutine(FadeSingle(backgroundGroup, 1f, backgroundFadeSeconds));
            yield return FadeSingle(dialogueGroup, 0f, backgroundFadeSeconds);
            yield return backgroundIn;
            dialogueGroup.gameObject.SetActive(false);
        }

        // 3. Narasi nasib astronot di atas latar Main Menu.
        yield return PlayNarration();

        // 4. Peredup memudar hilang sambil halaman Main Menu muncul. Tombol baru bisa diklik setelah selesai memudar.
        menuGroup.alpha = 0f;
        menuGroup.interactable = false;
        menuGroup.blocksRaycasts = false;
        ShowPage(Page.Main);

        Coroutine dimOut = StartCoroutine(FadeDim(narrationDimAlpha, 0f, menuFadeSeconds));
        yield return FadeSingle(menuGroup, 1f, menuFadeSeconds);
        yield return dimOut;

        menuGroup.interactable = true;
        menuGroup.blocksRaycasts = true;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); // cegah Spasi/Enter menekan tombol
        menuReady = true;
    }

    private bool IsGameOver()
    {
        GameOverManager gameOver = GameOverManager.Instance;
        return gameOver != null && gameOver.IsGameOver;
    }

    private IEnumerator PlayDialogue()
    {
        for (int i = 0; i < Script.Length; i++)
        {
            Line line = new Line(Script[i].isTars, ExpandTokens(Script[i].text));
            ApplySpeaker(line.isTars);
            AudioManager.DialogueLine(line.isTars ? "TARS" : "Astronot", line.text, i == 0);

            lastLineShownAt = Time.unscaledTime;
            float shown = 0f;
            int revealed = 0;
            bool complete = false;
            hintText.text = string.Empty;

            while (true)
            {
                if (!complete)
                {
                    shown += charsPerSecond * Time.unscaledDeltaTime;
                    revealed = Mathf.Min(line.text.Length, Mathf.FloorToInt(shown));
                    SetBody(line.text, revealed);
                    complete = revealed >= line.text.Length;
                }

                AnimatePortraits(line.isTars, IsMouthOpen(line, revealed, complete));

                if (complete)
                {
                    bool last = i == Script.Length - 1;
                    float blink = Mathf.PingPong(Time.unscaledTime * 1.6f, 1f);
                    hintText.color = new Color(MarsUITheme.TextMuted.r, MarsUITheme.TextMuted.g, MarsUITheme.TextMuted.b, 0.35f + 0.65f * blink);
                    hintText.text = last ? "[E] SELESAI" : "[E] LANJUT";
                }

                if (AdvancePressed())
                {
                    if (!complete)
                    {
                        SetBody(line.text, line.text.Length); // selesaikan ketikan dulu
                        revealed = line.text.Length;
                        complete = true;
                        shown = line.text.Length;
                        yield return null; // jangan hitung input yang sama dua kali
                        continue;
                    }

                    break;
                }

                yield return null;
            }

            yield return null;
        }
    }

    // Narasi: tiap paragraf muncul memudar, tertahan sesuai panjang teksnya, lalu memudar hilang. Pemain bisa mempercepat
    // (E / Spasi / Enter / klik) atau melewati seluruh narasi (Esc).
    private IEnumerator PlayNarration()
    {
        skipNarration = false;
        yield return FadeDim(0f, narrationDimAlpha, narrationFadeSeconds); // latar diredupkan sedikit agar teks terbaca

        for (int i = 0; i < Narration.Length && !skipNarration; i++)
        {
            string text = ExpandTokens(Narration[i]);
            narrationText.text = text;
            lastLineShownAt = Time.unscaledTime;

            yield return FadeNarrationText(0f, 1f, narrationFadeSeconds);

            float hold = narrationBaseHoldSeconds + text.Length * narrationSecondsPerChar;
            float held = 0f;
            while (held < hold)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) { skipNarration = true; break; }
                if (AdvancePressed()) break;

                held += Time.unscaledDeltaTime;
                yield return null;
            }

            yield return FadeNarrationText(1f, 0f, narrationFadeSeconds * 0.8f);
        }
    }

    private IEnumerator FadeNarrationText(float from, float to, float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += Time.unscaledDeltaTime;
            SetAlpha(narrationText, Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / seconds)));
            yield return null;
        }

        SetAlpha(narrationText, to);
    }

    // Peredup di belakang teks dan petunjuk tombol memudar bersama (petunjuk ikut peredup agar tidak tampil sendirian).
    private IEnumerator FadeDim(float from, float to, float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += Time.unscaledDeltaTime;
            ApplyDim(Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / seconds)));
            yield return null;
        }

        ApplyDim(to);
    }

    private void ApplyDim(float alpha)
    {
        narrationDim.color = new Color(0f, 0f, 0f, alpha);
        float visible = narrationDimAlpha > 0f ? Mathf.Clamp01(alpha / narrationDimAlpha) : 0f;
        SetAlpha(narrationHint, 0.6f * visible);
    }

    // {days} = jumlah hari dari TimeManager (GameConfig) dalam kata, {Days} = sama dengan huruf awal kapital.
    // Jadi teks ending ikut berubah bila jumlah hari di GameConfig diubah.
    private static string ExpandTokens(string text)
    {
        int total = TimeManager.Instance != null ? TimeManager.Instance.TotalDays : 7;
        string word = NumberWord(total);
        string capital = char.ToUpperInvariant(word[0]) + word.Substring(1);
        return text.Replace("{days}", word).Replace("{Days}", capital);
    }

    private static string NumberWord(int n)
    {
        string[] words = { "nol", "satu", "dua", "tiga", "empat", "lima", "enam", "tujuh", "delapan", "sembilan", "sepuluh" };
        return n >= 0 && n < words.Length ? words[n] : n.ToString();
    }

    private bool AdvancePressed()
    {
        if (Time.unscaledTime - lastLineShownAt < inputDelaySeconds) return false;

        return Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space) ||
               Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
               Input.GetMouseButtonDown(0);
    }

    // Huruf yang belum muncul dibuat transparan (bukan dihapus), supaya pemenggalan baris tidak berubah saat mengetik.
    private void SetBody(string full, int visibleCount)
    {
        if (visibleCount >= full.Length)
        {
            bodyText.text = full;
            return;
        }

        bodyText.text = full.Substring(0, visibleCount) + "<color=#00000000>" + full.Substring(visibleCount) + "</color>";
    }

    private void ApplySpeaker(bool isTars)
    {
        speakerText.text = isTars ? "TARS" : "ASTRONOT";
        speakerText.color = isTars ? MarsUITheme.Accent : MarsUITheme.Good;
        speakerPlate.color = MarsUITheme.PanelDeep;

        bool playerHasPortrait = playerPortrait != null && playerPortrait.enabled;

        // Ruang teks disesuaikan dengan sisi potret yang sedang menimpa kotak.
        float left = isTars ? TextPadWithPortrait : TextPadPlain;
        float right = (!isTars && playerHasPortrait) ? PlayerTextPadWithPortrait : TextPadPlain;
        bodyRect.offsetMin = new Vector2(left, 60f);
        bodyRect.offsetMax = new Vector2(-right, -50f);
        hintRect.offsetMin = new Vector2(left, 18f);
        hintRect.offsetMax = new Vector2(-right + 10f, 0f);

        // Plakat nama berada di sisi pembicara.
        bool onRight = !isTars && playerHasPortrait;
        plateRect.pivot = new Vector2(onRight ? 1f : 0f, 0f);
        float plateX = onRight ? BoxWidth / 2f - PlayerTextPadWithPortrait + 20f : -BoxWidth / 2f + TextPadWithPortrait - 20f;
        plateRect.anchoredPosition = new Vector2(plateX, BoxBottom + BoxHeight - 18f);
    }

    // Mulut astronot membuka dan menutup bergantian selama teks diketik; menutup pada spasi, tanda baca, dan saat teks selesai.
    private bool IsMouthOpen(Line line, int revealed, bool complete)
    {
        if (line.isTars || complete || revealed <= 0) return false;

        char last = line.text[Mathf.Clamp(revealed - 1, 0, line.text.Length - 1)];
        if (!char.IsLetterOrDigit(last)) return false;

        return (int)(Time.unscaledTime / mouthFlapSeconds) % 2 == 0;
    }

    // Potret yang sedang bicara muncul (geser masuk + naik turun tipis); yang lain memudar dan geser keluar.
    private void AnimatePortraits(bool tarsSpeaking, bool mouthOpen)
    {
        bool playerHasPortrait = playerPortrait != null && playerPortrait.enabled;
        float step = Mathf.Clamp01(Time.unscaledDeltaTime * 8f);
        tarsVisible = Mathf.Lerp(tarsVisible, tarsSpeaking ? 1f : 0f, step);
        playerVisible = Mathf.Lerp(playerVisible, (!tarsSpeaking && playerHasPortrait) ? 1f : 0f, step);

        portrait.color = new Color(1f, 1f, 1f, tarsVisible);
        float tarsBob = tarsSpeaking ? Mathf.Sin(Time.unscaledTime * 5f) * 5f : 0f;
        portraitRect.anchoredPosition = portraitBasePosition + new Vector2(-(1f - tarsVisible) * 160f, tarsBob);

        if (!playerHasPortrait) return;

        Sprite wanted = mouthOpen && playerOpen != null ? playerOpen : (playerClosed != null ? playerClosed : playerOpen);
        if (playerPortrait.sprite != wanted) playerPortrait.sprite = wanted;

        playerPortrait.color = new Color(1f, 1f, 1f, playerVisible);
        float playerBob = !tarsSpeaking ? Mathf.Sin(Time.unscaledTime * 3f) * 3f : 0f;
        playerPortraitRect.anchoredPosition = playerPortraitBasePosition + new Vector2((1f - playerVisible) * 160f, playerBob);
    }

    // Sumber utama: slot di MarsUISkin (ikut ke build). Di Editor, bila slot masih kosong (menu Setup belum dijalankan),
    // sprite dimuat langsung dari Assets/object supaya tetap tampil saat Play; di build slot itu wajib terisi.
    private void ResolvePlayerSprites()
    {
        playerOpen = MarsUISkin.PlayerPortraitOpen;
        playerClosed = MarsUISkin.PlayerPortraitClosed;

#if UNITY_EDITOR
        if (playerOpen == null) playerOpen = LoadEditorSprite("Assets/object/1.png");
        if (playerClosed == null) playerClosed = LoadEditorSprite("Assets/object/2.png");
#endif

        if (MarsUISkin.PlayerPortraitOpen == null || MarsUISkin.PlayerPortraitClosed == null)
        {
            Debug.LogError("VictoryEndingUI: slot potret astronot di MarsUISkin masih kosong. " +
                "Jalankan menu Mars > Setup UI Skin (Assets Sprites), lalu simpan project. " +
                "Tanpa ini potret tidak akan muncul di build.", this);
        }
    }

#if UNITY_EDITOR
    private static Sprite LoadEditorSprite(string path)
    {
        foreach (Object asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
        {
            Sprite sprite = asset as Sprite;
            if (sprite != null) return sprite;
        }

        return null;
    }
#endif

    private static Sprite FindTarsPortrait()
    {
        TarsWanderer tars = FindFirstObjectByType<TarsWanderer>();
        return tars != null ? tars.PortraitSprite : null;
    }

    // ---------- Menyembunyikan HUD ----------

    // Canvas utama (berisi FadeOverlay) dipudarkan anak demi anak, kecuali FadeOverlay. Canvas overlay lain
    // (ikon jeda, peringatan solar, efek kritis) dipudarkan utuh lalu dimatikan.
    private List<CanvasGroup> CollectHudGroups(List<Canvas> canvasesToDisable)
    {
        List<CanvasGroup> groups = new List<CanvasGroup>();
        FadeUI fade = FindFirstObjectByType<FadeUI>();

        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c == null || c == canvas) continue;
            if (!c.isRootCanvas || c.renderMode == RenderMode.WorldSpace) continue;

            if (fade != null && fade.transform.IsChildOf(c.transform))
            {
                foreach (Transform child in c.transform)
                {
                    if (child == fade.transform || fade.transform.IsChildOf(child)) continue;
                    groups.Add(GetOrAddGroup(child.gameObject));
                }
            }
            else
            {
                groups.Add(GetOrAddGroup(c.gameObject));
                canvasesToDisable.Add(c);
            }
        }

        return groups;
    }

    private static CanvasGroup GetOrAddGroup(GameObject target)
    {
        CanvasGroup group = target.GetComponent<CanvasGroup>();
        return group != null ? group : target.AddComponent<CanvasGroup>();
    }

    private static IEnumerator FadeGroups(List<CanvasGroup> groups, float target, float seconds)
    {
        float[] starts = new float[groups.Count];
        for (int i = 0; i < groups.Count; i++) starts[i] = groups[i] != null ? groups[i].alpha : 0f;

        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / seconds);
            for (int i = 0; i < groups.Count; i++)
            {
                if (groups[i] != null) groups[i].alpha = Mathf.Lerp(starts[i], target, t);
            }
            yield return null;
        }

        foreach (CanvasGroup g in groups)
        {
            if (g != null) g.alpha = target;
        }
    }

    private static IEnumerator FadeSingle(CanvasGroup group, float target, float seconds)
    {
        float start = group.alpha;
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(elapsed / seconds));
            yield return null;
        }

        group.alpha = target;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null) return;

        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    // ---------- Pembuatan UI ----------

    private void Build()
    {
        canvas = MarsUITheme.CreateOverlayCanvas("VictoryEndingCanvas", transform, sortingOrder, true);
        rootGroup = canvas.gameObject.AddComponent<CanvasGroup>();

        // Peredup layar penuh; dunia game tetap samar terlihat di belakang. Menahan klik ke UI lain.
        GameObject dimObject = CreateBlock("Dim", canvas.transform,
            new Color(MarsUITheme.PanelDeep.r, MarsUITheme.PanelDeep.g, MarsUITheme.PanelDeep.b, dimAlpha));
        Stretch(dimObject.GetComponent<RectTransform>());
        dim = dimObject.GetComponent<Image>();
        dim.raycastTarget = true;

        BuildDialogue();
        BuildBackground();
        BuildNarration();
        BuildMenuPages();
    }

    private void BuildDialogue()
    {
        GameObject root = new GameObject("Dialogue", typeof(RectTransform), typeof(CanvasGroup));
        root.transform.SetParent(canvas.transform, false);
        Stretch((RectTransform)root.transform);
        dialogueGroup = root.GetComponent<CanvasGroup>();
        dialogueGroup.blocksRaycasts = false;

        // Kotak teks (digambar lebih dulu, jadi potret menimpanya). Berada di tengah; TARS menimpa tepi kiri,
        // astronot menimpa tepi kanan.
        GameObject box = CreateBlock("Box", root.transform, MarsUITheme.Panel);
        RectTransform boxRect = box.GetComponent<RectTransform>();
        boxRect.anchorMin = boxRect.anchorMax = new Vector2(0.5f, 0f);
        boxRect.pivot = new Vector2(0.5f, 0f);
        boxRect.anchoredPosition = new Vector2(0f, BoxBottom);
        boxRect.sizeDelta = new Vector2(BoxWidth, BoxHeight);
        if (!MarsUISkin.TryStyleFrame(box.GetComponent<Image>())) MarsUITheme.AddBorder(box, 4f);

        // Plakat nama pembicara di tepi atas kotak; posisinya diatur ApplySpeaker sesuai sisi pembicara.
        GameObject plate = CreateBlock("NamePlate", root.transform, MarsUITheme.PanelDeep);
        plateRect = plate.GetComponent<RectTransform>();
        plateRect.anchorMin = plateRect.anchorMax = new Vector2(0.5f, 0f);
        plateRect.pivot = new Vector2(0f, 0f);
        plateRect.anchoredPosition = new Vector2(-BoxWidth / 2f + TextPadWithPortrait - 20f, BoxBottom + BoxHeight - 18f);
        plateRect.sizeDelta = new Vector2(320f, 62f);
        MarsUITheme.AddBorder(plate, 3f);
        speakerPlate = plate.GetComponent<Image>();

        speakerText = CreateText("Speaker", plate.transform, 34, FontStyle.Bold, MarsUITheme.Accent, TextAnchor.MiddleCenter);
        Stretch(speakerText.rectTransform);

        // Teks dialog; ruang kiri/kanan diatur ApplySpeaker.
        bodyText = CreateText("Body", box.transform, 36, FontStyle.Normal, MarsUITheme.TextPrimary, TextAnchor.UpperLeft);
        bodyText.supportRichText = true;
        bodyRect = bodyText.rectTransform;
        Stretch(bodyRect);
        bodyRect.offsetMin = new Vector2(TextPadWithPortrait, 60f);
        bodyRect.offsetMax = new Vector2(-TextPadPlain, -50f);

        hintText = CreateText("Hint", box.transform, 24, FontStyle.Bold, MarsUITheme.TextMuted, TextAnchor.LowerRight);
        hintRect = hintText.rectTransform;
        Stretch(hintRect);
        hintRect.offsetMin = new Vector2(TextPadWithPortrait, 18f);
        hintRect.offsetMax = new Vector2(-40f, 0f);

        // Sprite TARS: besar, di kiri, jauh lebih tinggi daripada kotak teks, digambar di atas kotak.
        GameObject portraitObject = new GameObject("TarsPortrait", typeof(RectTransform), typeof(Image));
        portraitObject.transform.SetParent(root.transform, false);
        portrait = portraitObject.GetComponent<Image>();
        portrait.preserveAspect = true;
        portrait.raycastTarget = false;
        portraitRect = (RectTransform)portraitObject.transform;
        portraitRect.anchorMin = portraitRect.anchorMax = new Vector2(0f, 0f);
        portraitRect.pivot = new Vector2(0f, 0f);
        portraitBasePosition = new Vector2(40f, 40f);
        portraitRect.anchoredPosition = portraitBasePosition;
        portraitRect.sizeDelta = new Vector2(portraitHeight * 0.75f, portraitHeight);

        // Potret astronot: di kanan, animasi mulut terbuka/tertutup. Sprite diisi saat ending mulai (dari MarsUISkin).
        GameObject playerObject = new GameObject("PlayerPortrait", typeof(RectTransform), typeof(Image));
        playerObject.transform.SetParent(root.transform, false);
        playerPortrait = playerObject.GetComponent<Image>();
        playerPortrait.preserveAspect = true;
        playerPortrait.raycastTarget = false;
        playerPortrait.color = new Color(1f, 1f, 1f, 0f);
        playerPortraitRect = (RectTransform)playerObject.transform;
        playerPortraitRect.anchorMin = playerPortraitRect.anchorMax = new Vector2(1f, 0f);
        playerPortraitRect.pivot = new Vector2(1f, 0f);
        playerPortraitBasePosition = new Vector2(-40f, 40f);
        playerPortraitRect.anchoredPosition = playerPortraitBasePosition;
        playerPortraitRect.sizeDelta = new Vector2(playerPortraitHeight, playerPortraitHeight);
    }

    // Latar Main Menu yang sama (gambar mainmenu1 + partikel bara), diawali transparan lalu dimunculkan alur ending.
    private void BuildBackground()
    {
        RectTransform root = MarsMenuUi.CreateRect("MenuBackgroundRoot", canvas.transform);
        MarsMenuUi.Stretch(root);

        backgroundGroup = root.gameObject.AddComponent<CanvasGroup>();
        backgroundGroup.alpha = 0f;
        backgroundGroup.blocksRaycasts = false; // klik ditahan oleh Dim

        MainMenuUI.BuildMenuBackground(root);
    }

    private void BuildNarration()
    {
        GameObject dimObject = CreateBlock("NarrationDim", canvas.transform, new Color(0f, 0f, 0f, 0f));
        Stretch(dimObject.GetComponent<RectTransform>());
        narrationDim = dimObject.GetComponent<Image>();

        narrationText = CreateText("NarrationText", canvas.transform, 46, FontStyle.Normal, MarsUITheme.TextPrimary, TextAnchor.MiddleCenter);
        narrationText.lineSpacing = 1.2f;
        narrationText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
        RectTransform textRect = narrationText.rectTransform;
        textRect.anchorMin = textRect.anchorMax = textRect.pivot = new Vector2(0.5f, 0.5f);
        textRect.anchoredPosition = Vector2.zero;
        textRect.sizeDelta = new Vector2(1400f, 420f);
        SetAlpha(narrationText, 0f);

        narrationHint = CreateText("NarrationHint", canvas.transform, 24, FontStyle.Bold, MarsUITheme.TextMuted, TextAnchor.LowerRight);
        narrationHint.text = "[E] LANJUT    [ESC] LEWATI";
        RectTransform hintBox = narrationHint.rectTransform;
        hintBox.anchorMin = hintBox.anchorMax = new Vector2(1f, 0f);
        hintBox.pivot = new Vector2(1f, 0f);
        hintBox.anchoredPosition = new Vector2(-40f, 30f);
        hintBox.sizeDelta = new Vector2(700f, 40f);
        SetAlpha(narrationHint, 0f);
    }

    // Halaman yang sama dengan Main Menu / menu jeda: judul, PLAY (memuat ulang game), SETTINGS, dan CREDITS.
    private void BuildMenuPages()
    {
        RectTransform canvasRect = canvas.GetComponent<RectTransform>();

        Button play;
        mainPage = MainMenuUI.BuildMainPage(canvasRect, MainMenuUI.TitleMain, MainMenuUI.TitleSub, MainMenuUI.Tagline,
            "PLAY", ReloadGame,
            () => { PlayClick(); ShowPage(Page.Settings); },
            () => { PlayClick(); ShowPage(Page.Credits); },
            out play);
        menuGroup = GetOrAddGroup(mainPage);
        settings = new SettingsPanelUI(canvasRect, GoBack, PlayClick);
        creditsPage = MainMenuUI.BuildCreditsPage(canvasRect, GoBack);

        mainPage.SetActive(false);
        settings.Root.SetActive(false);
        creditsPage.SetActive(false);
    }

    // ---------- Navigasi menu ----------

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

    private static void PlayClick()
    {
        AudioManager.Play(SfxId.Ui_Click);
    }

    private void ReloadGame()
    {
        Time.timeScale = 1f;
        timeFrozen = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ---------- Pembantu UI ----------

    private static GameObject CreateBlock(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return go;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private Text CreateText(string name, Transform parent, int size, FontStyle style, Color color, TextAnchor anchor)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        Text text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = anchor;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static void SetAlpha(Text text, float alpha)
    {
        Color color = text.color;
        color.a = alpha;
        text.color = color;
    }
}
