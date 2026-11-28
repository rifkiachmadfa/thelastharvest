using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Layar Game Over (GDD 13.2) bergaya UI standar MARS: LAST HARVEST (MarsUITheme): latar gelap hangat, panel cokelat
/// tanah berbingkai karat dengan garis merah di atas, judul merah bata, alasan dalam oranye debu, dan tombol merah bata.
/// Isi: judul, penyebab, penjelasan singkat, "Bertahan sampai Hari X dari Y", saran, dan tombol COBA LAGI (tombol R
/// atau Enter) serta KELUAR (tidak ditampilkan di WebGL). Belum ada Main Menu, jadi COBA LAGI memuat ulang scene.
/// Hanya tampilan dan input: keputusan Game Over ada di GameOverManager. UI dibuat lewat kode (tanpa edit scene) di
/// Canvas overlay sendiri (sortingOrder 1000, di atas semua UI lain). Memakai Time.unscaledDeltaTime karena
/// Time.timeScale = 0 saat Game Over. Teks adalah USULAN, ditulis AI; perlu ditinjau developer.
/// </summary>
public class GameOverUI : MonoBehaviour
{
    [SerializeField] private int sortingOrder = 1000;
    [SerializeField, Min(0.1f)] private float fadeSeconds = 0.9f;
    [Tooltip("Tombol dan R/Enter diabaikan selama detik ini agar tombol yang sedang ditekan saat mati tidak langsung mengulang.")]
    [SerializeField, Min(0f)] private float inputDelaySeconds = 1.2f;

    private GameOverManager manager;
    private Canvas canvas;
    private CanvasGroup group;
    private Text reasonText;
    private Text detailText;
    private Text statsText;
    private Text hintText;
    private Button retryButton;
    private Button quitButton;
    private Font font;

    private bool showing;
    private float shownAt;

    private void Awake()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Build();
        canvas.gameObject.SetActive(false);
    }

    private void Start()
    {
        manager = GameOverManager.Instance;
        if (manager == null)
        {
            Debug.LogWarning("GameOverUI: GameOverManager tidak ditemukan; layar Game Over tidak aktif.", this);
            enabled = false;
            return;
        }

        manager.OnGameOver += Show;
    }

    private void OnDestroy()
    {
        if (manager != null) manager.OnGameOver -= Show;
        if (canvas != null) Destroy(canvas.gameObject);
    }

    private void Update()
    {
        if (!showing) return;

        float elapsed = Time.unscaledTime - shownAt;
        group.alpha = Mathf.Clamp01(elapsed / fadeSeconds);

        bool inputReady = elapsed >= inputDelaySeconds;
        retryButton.interactable = inputReady;
        if (quitButton != null) quitButton.interactable = inputReady;

        if (inputReady && (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            manager.Retry();
    }

    private void Show(GameOverReason reason)
    {
        EnsureEventSystem();

        TimeManager time = TimeManager.Instance;
        int day = time != null ? time.CurrentDay : 1;
        int total = time != null ? time.TotalDays : 7;

        switch (reason)
        {
            case GameOverReason.Starvation:
                reasonText.text = "KELAPARAN";
                detailText.text = "Persediaan makanan tidak cukup. Tubuh Anda tidak sanggup bertahan lebih lama.";
                hintText.text = "Saran: panen kentang lebih awal dan makan sebelum kenyang habis.";
                break;
            case GameOverReason.SuitOxygen:
                reasonText.text = "OKSIGEN SUIT HABIS";
                detailText.text = "Tabung suit kosong di permukaan Mars dan Anda tidak sempat kembali ke habitat.";
                float warn = GameConfig.Active != null ? GameConfig.Active.warnings.warnFraction : 0.3f;
                hintText.text = "Saran: kembali ke habitat saat TARS memperingatkan sisa oksigen suit " +
                    Mathf.RoundToInt(warn * 100f) + " persen.";
                break;
            default:
                reasonText.text = "OKSIGEN HABITAT HABIS";
                detailText.text = "Stok oksigen habitat terkuras sebelum Oxygen Generator sempat memulihkannya.";
                hintText.text = "Saran: jaga Water dan Energy agar Oxygen Generator tetap bekerja.";
                break;
        }

        statsText.text = "Anda bertahan sampai Hari " + day + " dari " + total + ".";

        group.alpha = 0f;
        canvas.gameObject.SetActive(true);
        shownAt = Time.unscaledTime;
        showing = true;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null) return;

        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    // ---------- Pembuatan UI ----------

    private void Build()
    {
        canvas = MarsUITheme.CreateOverlayCanvas("GameOverCanvas", transform, sortingOrder, true);
        group = canvas.gameObject.AddComponent<CanvasGroup>();

        // Peredup layar penuh; menahan klik ke UI di belakangnya.
        GameObject dim = CreateBlock("Dim", canvas.transform, new Color(MarsUITheme.PanelDeep.r, MarsUITheme.PanelDeep.g, MarsUITheme.PanelDeep.b, 0.92f));
        Stretch(dim.GetComponent<RectTransform>());
        dim.GetComponent<Image>().raycastTarget = true;

        GameObject panel = CreateBlock("Panel", canvas.transform, new Color(MarsUITheme.Panel.r, MarsUITheme.Panel.g, MarsUITheme.Panel.b, 1f));
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = panelRect.anchorMax = panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(900f, 680f);
        bool skinned = MarsUISkin.TryStyleFrame(panel.GetComponent<Image>());
        if (!skinned) MarsUITheme.AddBorder(panel, 4f);

        GameObject stripe = CreateBlock("Stripe", panel.transform, MarsUITheme.Danger);
        RectTransform stripeRect = stripe.GetComponent<RectTransform>();
        stripeRect.anchorMin = new Vector2(0f, 1f);
        stripeRect.anchorMax = new Vector2(1f, 1f);
        stripeRect.pivot = new Vector2(0.5f, 1f);
        // Mode skin: garis merah dimasukkan sebesar border bingkai (4 px x skala seni) supaya tidak menimpa bingkai.
        float stripeInset = skinned ? 4f * MarsUISkin.UiScale : 0f;
        stripeRect.anchoredPosition = new Vector2(0f, -stripeInset);
        stripeRect.sizeDelta = new Vector2(-stripeInset * 2f, 16f);

        CreateText("Title", panel.transform, "GAME OVER", 100, FontStyle.Bold, MarsUITheme.Bad, -50f, 120f);
        reasonText = CreateText("Reason", panel.transform, "", 46, FontStyle.Bold, MarsUITheme.Accent, -180f, 60f);
        detailText = CreateText("Detail", panel.transform, "", 32, FontStyle.Normal, MarsUITheme.TextPrimary, -260f, 120f);

        GameObject divider = CreateBlock("Divider", panel.transform, MarsUITheme.Border);
        RectTransform dividerRect = divider.GetComponent<RectTransform>();
        dividerRect.anchorMin = dividerRect.anchorMax = dividerRect.pivot = new Vector2(0.5f, 1f);
        dividerRect.anchoredPosition = new Vector2(0f, -405f);
        dividerRect.sizeDelta = new Vector2(780f, 3f);

        statsText = CreateText("Stats", panel.transform, "", 30, FontStyle.Normal, MarsUITheme.TextMuted, -425f, 46f);
        hintText = CreateText("Hint", panel.transform, "", 28, FontStyle.Normal, MarsUITheme.Warn, -480f, 90f);

        bool showQuit = true;
#if UNITY_WEBGL && !UNITY_EDITOR
        showQuit = false; // WebGL tidak bisa menutup tab dari game
#endif
        retryButton = CreateButton("RetryButton", panel.transform, "COBA LAGI  [R]", MarsUISkin.Play, showQuit ? -170f : 0f, 360f);
        retryButton.onClick.AddListener(() => { if (manager != null) manager.Retry(); });

        if (showQuit)
        {
            quitButton = CreateButton("QuitButton", panel.transform, "KELUAR", MarsUISkin.Close, 220f, 260f);
            quitButton.onClick.AddListener(QuitGame);
        }
    }

    private static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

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

    private Text CreateText(string name, Transform parent, string content, int size, FontStyle style, Color color, float topY, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, topY);
        rect.sizeDelta = new Vector2(-100f, height);

        Text text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.text = content;
        text.alignment = TextAnchor.UpperCenter;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    // Mode skin: bingkai sprite, ikon pixel di kiri (COBA LAGI = play, KELUAR = cross), label di kanan ikon.
    private Button CreateButton(string name, Transform parent, string label, Sprite icon, float centerX, float width)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(centerX, 50f);
        rect.sizeDelta = new Vector2(width, 90f);

        Image image = go.GetComponent<Image>();
        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        bool skinned = MarsUISkin.StyleButton(button, image); // tanpa skin: gaya polos lama
        if (!skinned) MarsUITheme.AddBorder(go, 3f);

        GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
        labelObject.transform.SetParent(go.transform, false);
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        Stretch(labelRect);

        bool withIcon = skinned && icon != null;
        if (withIcon)
        {
            labelRect.offsetMin = new Vector2(72f, 0f);
            MarsUISkin.AddIcon(go.transform, "Icon", icon, new Vector2(-width / 2f + 52f, 0f), 44f, MarsUITheme.TextPrimary);
        }

        Text text = labelObject.GetComponent<Text>();
        text.font = font;
        text.fontSize = withIcon ? 32 : 36;
        text.fontStyle = FontStyle.Bold;
        text.color = MarsUITheme.TextPrimary;
        text.text = label;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        return button;
    }
}
