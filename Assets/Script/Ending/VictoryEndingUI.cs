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
/// 2. Seluruh HUD, hotbar inventory, dan overlay UI lain memudar sampai hilang.
/// 3. Panel dialog ending muncul: sprite TARS besar di kiri dan potret astronot di kanan (keduanya lebih tinggi dan menimpa
///    tepi kotak teks; hanya yang sedang bicara yang tampil), kotak teks bingkai MarsUISkin / MarsUITheme, nama pembicara,
///    efek mengetik. Mulut astronot membuka dan menutup (1.png / 2.png) selama teks diketik. Pemain hanya membaca
///    (E / Spasi / Enter / klik).
/// 4. Layar Victory dengan tombol MAIN LAGI dan MAIN MENU (KELUAR tidak ditampilkan di WebGL).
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

    private TimeManager time;
    private Canvas canvas;
    private CanvasGroup rootGroup;
    private CanvasGroup dialogueGroup;
    private CanvasGroup victoryGroup;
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

        // 1. HUD, inventory, dan overlay lain memudar.
        List<Canvas> canvasesToDisable = new List<Canvas>();
        List<CanvasGroup> hudGroups = CollectHudGroups(canvasesToDisable);
        yield return FadeGroups(hudGroups, 0f, hudFadeSeconds);
        foreach (CanvasGroup g in hudGroups)
        {
            g.blocksRaycasts = false;
            g.interactable = false;
        }
        foreach (Canvas c in canvasesToDisable)
        {
            if (c != null) c.enabled = false; // mencegah skrip lain menampilkannya lagi
        }

        // 2. Panel dialog ending.
        AudioManager.Victory();

        Sprite tarsSprite = FindTarsPortrait();
        portrait.sprite = tarsSprite;
        portrait.enabled = tarsSprite != null;

        ResolvePlayerSprites();
        playerPortrait.sprite = playerClosed != null ? playerClosed : playerOpen;
        playerPortrait.enabled = playerPortrait.sprite != null;
        tarsVisible = 1f;
        playerVisible = 0f;

        rootGroup.alpha = 0f;
        dialogueGroup.alpha = 1f;
        victoryGroup.alpha = 0f;
        victoryGroup.gameObject.SetActive(false);
        dialogueGroup.gameObject.SetActive(true);
        canvas.gameObject.SetActive(true);
        yield return FadeSingle(rootGroup, 1f, panelFadeSeconds);

        yield return PlayDialogue();
        AudioManager.DialogueClosed();

        // 3. Layar Victory.
        yield return FadeSingle(dialogueGroup, 0f, panelFadeSeconds);
        dialogueGroup.gameObject.SetActive(false);
        victoryGroup.alpha = 0f;
        victoryGroup.gameObject.SetActive(true);
        yield return FadeSingle(victoryGroup, 1f, panelFadeSeconds);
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
        BuildVictory();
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

    private void BuildVictory()
    {
        GameObject root = new GameObject("Victory", typeof(RectTransform), typeof(CanvasGroup));
        root.transform.SetParent(canvas.transform, false);
        Stretch((RectTransform)root.transform);
        victoryGroup = root.GetComponent<CanvasGroup>();

        GameObject panel = CreateBlock("Panel", root.transform, MarsUITheme.Panel);
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = panelRect.anchorMax = panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(900f, 620f);
        bool skinned = MarsUISkin.TryStyleFrame(panel.GetComponent<Image>());
        if (!skinned) MarsUITheme.AddBorder(panel, 4f);

        GameObject stripe = CreateBlock("Stripe", panel.transform, MarsUITheme.Good);
        RectTransform stripeRect = stripe.GetComponent<RectTransform>();
        stripeRect.anchorMin = new Vector2(0f, 1f);
        stripeRect.anchorMax = new Vector2(1f, 1f);
        stripeRect.pivot = new Vector2(0.5f, 1f);
        float inset = skinned ? 4f * MarsUISkin.UiScale : 0f;
        stripeRect.anchoredPosition = new Vector2(0f, -inset);
        stripeRect.sizeDelta = new Vector2(-inset * 2f, 16f);

        AddTopText(panel.transform, "Title", "VICTORY", 100, FontStyle.Bold, MarsUITheme.Good, -50f, 120f);
        AddTopText(panel.transform, "Subtitle", "TIM PENJEMPUT TELAH TIBA", 42, FontStyle.Bold, MarsUITheme.Accent, -180f, 60f);

        int total = TimeManager.Instance != null ? TimeManager.Instance.TotalDays : 7;
        AddTopText(panel.transform, "Detail",
            "Anda bertahan selama " + total + " hari di Mars dan menjaga habitat tetap hidup. Saatnya pulang.",
            32, FontStyle.Normal, MarsUITheme.TextPrimary, -260f, 130f);

        GameObject divider = CreateBlock("Divider", panel.transform, MarsUITheme.Border);
        RectTransform dividerRect = divider.GetComponent<RectTransform>();
        dividerRect.anchorMin = dividerRect.anchorMax = dividerRect.pivot = new Vector2(0.5f, 1f);
        dividerRect.anchoredPosition = new Vector2(0f, -420f);
        dividerRect.sizeDelta = new Vector2(780f, 3f);

        bool showQuit = true;
#if UNITY_WEBGL && !UNITY_EDITOR
        showQuit = false; // WebGL tidak bisa menutup tab dari game
#endif
        float buttonWidth = showQuit ? 270f : 320f;
        float spacing = showQuit ? 290f : 170f;
        CreateButton(panel.transform, "Again", "MAIN LAGI", MarsUISkin.Play, -spacing, buttonWidth, ReloadGame);
        CreateButton(panel.transform, "Menu", "MAIN MENU", MarsUISkin.Arrow, showQuit ? 0f : spacing, buttonWidth, GoToMainMenu);
        if (showQuit) CreateButton(panel.transform, "Quit", "KELUAR", MarsUISkin.Close, spacing, buttonWidth, QuitGame);
    }

    // ---------- Tombol Victory ----------

    private void ReloadGame()
    {
        Time.timeScale = 1f;
        timeFrozen = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void GoToMainMenu()
    {
        Time.timeScale = 1f;
        timeFrozen = false;
        SceneManager.LoadScene(0); // Build Settings: MainMenu = indeks 0, SampleScene = indeks 1
    }

    private static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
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

    private void AddTopText(Transform parent, string name, string content, int size, FontStyle style, Color color, float topY, float height)
    {
        Text text = CreateText(name, parent, size, style, color, TextAnchor.UpperCenter);
        text.text = content;

        RectTransform rect = text.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, topY);
        rect.sizeDelta = new Vector2(-100f, height);
    }

    private void CreateButton(Transform parent, string name, string label, Sprite icon, float centerX, float w, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject(name + "Button", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(centerX, 50f);
        rect.sizeDelta = new Vector2(w, 90f);

        Image image = go.GetComponent<Image>();
        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        bool skinned = MarsUISkin.StyleButton(button, image);
        if (!skinned) MarsUITheme.AddBorder(go, 3f);
        button.onClick.AddListener(onClick);

        GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
        labelObject.transform.SetParent(go.transform, false);
        RectTransform labelRect = (RectTransform)labelObject.transform;
        Stretch(labelRect);

        bool withIcon = skinned && icon != null;
        if (withIcon)
        {
            labelRect.offsetMin = new Vector2(72f, 0f);
            MarsUISkin.AddIcon(go.transform, "Icon", icon, new Vector2(-w / 2f + 52f, 0f), 44f, MarsUITheme.TextPrimary);
        }

        Text text = labelObject.GetComponent<Text>();
        text.font = font;
        text.fontSize = withIcon ? 32 : 36;
        text.fontStyle = FontStyle.Bold;
        text.color = MarsUITheme.TextPrimary;
        text.text = label;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
    }
}
