using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Panel kontrol mesin dengan tampilan sendiri (bukan dialog TARS): Water Purifier (tombol PROSES, bar proses,
/// Energy, tangki Water), Oxygen Generator (tombol NYALAKAN/MATIKAN, status, oksigen habitat, Water, Energy) dan
/// Solar Panel (satu status normal/rusak untuk semua panel, output total, Energy, tombol PERBAIKI yang membuka minigame kabel).
/// Tutup dengan tombol Tutup atau Esc. Selama terbuka, gerakan Player dikunci (nilai sebelumnya dipulihkan saat
/// ditutup); waktu hari dan mesin TETAP berjalan (sama seperti StorageUI), jadi bar ikut bergerak.
/// Seluruh tampilan dibuat lewat kode saat Awake di bawah Canvas (UnityEngine.UI.Text legacy), jadi hanya perlu
/// dipasang pada objek Canvas (menu Mars > Setup Machine Panels).
/// Hanya tampilan dan input panel: aturan mesin tetap di WaterPurifier, OxygenGenerator, SolarPanel dan RepairPoint.
/// </summary>
public class MachinePanelUI : MonoBehaviour
{
    [SerializeField] private KeyCode closeKey = KeyCode.Escape;
    [Tooltip("Panel diperbarui sekian detik sekali (tombol Esc tetap dicek tiap frame).")]
    [SerializeField, Min(0.02f)] private float refreshInterval = 0.1f;
    [Tooltip("Lama pesan hasil tombol (misalnya alasan PROSES ditolak) ditampilkan.")]
    [SerializeField, Min(0.5f)] private float feedbackSeconds = 3f;

    [Header("Referensi (otomatis dicari jika kosong)")]
    [SerializeField] private Canvas canvas;
    [SerializeField] private PlayerMovement player;

    private enum Mode { None, Purifier, Generator, Solar }

    private sealed class Gauge
    {
        public Image icon;
        public Text label;
        public RectTransform fill;
        public Image fillImage;
        public Text value;
    }

    private static readonly Color GoodColor = MarsUITheme.Good;
    private static readonly Color WarnColor = MarsUITheme.Warn;
    private static readonly Color BadColor = MarsUITheme.Bad;

    // Isi bar tidak boleh menimpa tepi bingkai latar bar: border 3 px dikali skala seni.
    private const float GaugeInset = 3f * MarsUISkin.UiScale;

    private readonly Gauge[] gauges = new Gauge[3];
    private bool useSkin;
    private Image primaryIcon;
    private GameObject root;
    private Text titleText;
    private Text statusText;
    private Text infoText;
    private Text hintText;
    private Button primaryButton;
    private Text primaryLabel;
    private Font font;

    private Mode mode = Mode.None;
    private WaterPurifier purifier;
    private OxygenGenerator generator;
    private SolarPanel solarPanel;
    private SolarPanel[] allPanels = new SolarPanel[0];
    private Action onRepairRequested;
    private Action onClosed;

    private bool previousMovementEnabled;
    private int openedFrame = -1;
    private float refreshTimer;
    private string feedback;
    private float feedbackUntil;

    /// <summary>True selama panel mesin terbuka.</summary>
    public static bool IsOpen { get; private set; }

    private void Awake()
    {
        IsOpen = false;

        if (canvas == null) canvas = GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("MachinePanelUI: Canvas tidak ditemukan. Pasang komponen ini pada Canvas.", this);
            enabled = false;
            return;
        }

        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        BuildUI();
        root.SetActive(false);
    }

    private void Start()
    {
        if (player == null) player = FindFirstObjectByType<PlayerMovement>();
    }

    private void OnDestroy()
    {
        IsOpen = false;
    }

    // ---------- Membuka dan menutup ----------

    /// <summary>Membuka panel Water Purifier. Mengembalikan false bila sudah ada panel terbuka atau belum siap.</summary>
    public bool Open(WaterPurifier target, Action onClosedCallback)
    {
        if (target == null || !BeginOpen(Mode.Purifier, "Water Purifier", onClosedCallback)) return false;

        purifier = target;
        FinishOpen("Ubah es menjadi Water. Es diambil dari tas.");
        return true;
    }

    /// <summary>Membuka panel Oxygen Generator. Mengembalikan false bila sudah ada panel terbuka atau belum siap.</summary>
    public bool Open(OxygenGenerator target, Action onClosedCallback)
    {
        if (target == null || !BeginOpen(Mode.Generator, "Oxygen Generator", onClosedCallback)) return false;

        generator = target;
        FinishOpen(null);
        return true;
    }

    /// <summary>
    /// Membuka panel Solar Panel. repairCallback dipanggil (setelah panel menutup) saat tombol PERBAIKI ditekan;
    /// pemanggil yang membuka minigame. initialFeedback boleh null.
    /// </summary>
    public bool Open(SolarPanel target, Action repairCallback, Action onClosedCallback, string initialFeedback)
    {
        if (target == null || !BeginOpen(Mode.Solar, "Solar Panel", onClosedCallback)) return false;

        solarPanel = target;
        onRepairRequested = repairCallback;
        allPanels = FindObjectsByType<SolarPanel>(FindObjectsSortMode.None);
        FinishOpen(initialFeedback);
        return true;
    }

    private bool BeginOpen(Mode newMode, string title, Action onClosedCallback)
    {
        if (!enabled || IsOpen || root == null) return false;

        mode = newMode;
        onClosed = onClosedCallback;
        titleText.text = title;

        if (player != null)
        {
            previousMovementEnabled = player.MovementEnabled;
            player.MovementEnabled = false;
        }

        openedFrame = Time.frameCount;
        IsOpen = true;
        return true;
    }

    private void FinishOpen(string initialFeedback)
    {
        feedback = initialFeedback;
        feedbackUntil = Time.unscaledTime + feedbackSeconds;
        refreshTimer = 0f;
        root.SetActive(true);
        Refresh();

        AudioManager.Play(mode == Mode.Purifier ? SfxId.Purifier_Open
            : mode == Mode.Generator ? SfxId.Generator_Open
            : SfxId.Solar_Panel_Open);
    }

    public void Close()
    {
        if (!IsOpen) return;

        root.SetActive(false);
        IsOpen = false;
        mode = Mode.None;
        AudioManager.Play(SfxId.Ui_Panel_Close);
        purifier = null;
        generator = null;
        solarPanel = null;
        onRepairRequested = null;

        if (player != null) player.MovementEnabled = previousMovementEnabled;

        Action callback = onClosed;
        onClosed = null;
        callback?.Invoke();
    }

    private void Update()
    {
        if (!IsOpen || Time.frameCount == openedFrame) return;

        if (Input.GetKeyDown(closeKey))
        {
            Close();
            return;
        }

        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer > 0f) return;

        refreshTimer = refreshInterval;
        Refresh();
    }

    // ---------- Tombol utama ----------

    private void OnPrimaryClicked()
    {
        if (!IsOpen) return;

        switch (mode)
        {
            case Mode.Purifier:
                if (purifier == null) break;
                string message;
                purifier.TryStartProcess(out message);
                ShowFeedback(message);
                break;

            case Mode.Generator:
                if (generator == null) break;
                generator.SetOn(!generator.IsOn);
                ShowFeedback(generator.IsOn
                    ? "Oxygen Generator dinyalakan."
                    : "Oxygen Generator dimatikan. Water dan Energy tidak dipakai mesin ini.");
                break;

            case Mode.Solar:
                if (solarPanel == null || !solarPanel.IsDamaged) break;
                Action repair = onRepairRequested;
                Close();               // minigame memulihkan dan mengunci gerakan sendiri
                repair?.Invoke();
                return;
        }

        Refresh();
    }

    private void ShowFeedback(string message)
    {
        feedback = message;
        feedbackUntil = Time.unscaledTime + feedbackSeconds;
    }

    // ---------- Pembaruan tampilan ----------

    private void Refresh()
    {
        switch (mode)
        {
            case Mode.Purifier: RefreshPurifier(); break;
            case Mode.Generator: RefreshGenerator(); break;
            case Mode.Solar: RefreshSolar(); break;
        }

        bool showFeedback = !string.IsNullOrEmpty(feedback) && Time.unscaledTime < feedbackUntil;
        if (showFeedback) hintText.text = feedback;
    }

    private void RefreshPurifier()
    {
        if (purifier == null) { Close(); return; }

        ResourceManager resources = ResourceManager.Instance;
        InventorySystem inventory = InventorySystem.Instance;
        bool processing = purifier.IsProcessing;
        string blocker = purifier.GetStartBlocker();

        if (processing)
            SetStatus("MEMPROSES", WarnColor, "  sisa " + Mathf.CeilToInt(purifier.RemainingSeconds) + " dtk");
        else
            SetStatus("SIAP", GoodColor, string.Empty);

        SetGauge(0, "Proses", purifier.Progress01, processing ? Mathf.CeilToInt(purifier.RemainingSeconds) + " dtk" : "-", WarnColor, MarsUISkin.Play);

        if (resources != null)
        {
            float energy = resources.Get(ResourceType.Energy);
            SetGauge(1, "Energy", Fraction(energy, resources.GetMax(ResourceType.Energy)),
                Mathf.FloorToInt(energy) + " / " + Mathf.RoundToInt(resources.GetMax(ResourceType.Energy)) +
                "   (butuh " + purifier.EnergyCost.ToString("0.#") + ")", energy >= purifier.EnergyCost ? GoodColor : BadColor,
                MarsUISkin.Energy);

            float water = resources.Get(ResourceType.Water);
            SetGauge(2, "Water tangki", Fraction(water, resources.GetMax(ResourceType.Water)),
                Mathf.FloorToInt(water) + " / " + Mathf.RoundToInt(resources.GetMax(ResourceType.Water)) +
                "   (+" + Mathf.CeilToInt(purifier.WaterOutput) + "/proses)", GoodColor, MarsUISkin.Water);
        }

        int ice = inventory != null ? inventory.GetBag(ItemType.Ice) : 0;
        infoText.text = "Es di tas: " + ice + "   (butuh " + purifier.IceCost + " per proses)\n" +
            purifier.IceCost + " Es + " + purifier.EnergyCost.ToString("0.#") + " Energy  \u2192  " +
            Mathf.CeilToInt(purifier.WaterOutput) + " Water   |   Durasi " + Mathf.CeilToInt(purifier.ProcessSeconds) + " dtk";

        SetPrimary("PROSES", MarsUISkin.Play);
        primaryButton.interactable = blocker == null;
        hintText.text = blocker ?? string.Empty;
    }

    private void RefreshGenerator()
    {
        if (generator == null) { Close(); return; }

        ResourceManager resources = ResourceManager.Instance;
        string status = generator.StatusText;

        Color statusColor;
        if (!generator.IsOn) statusColor = BadColor;
        else if (generator.IsRunning) statusColor = GoodColor;
        else if (status.StartsWith("berhenti")) statusColor = BadColor;
        else statusColor = WarnColor;
        SetStatus(char.ToUpper(status[0]) + status.Substring(1), statusColor, string.Empty);

        if (resources != null)
        {
            float oxygen = resources.Get(ResourceType.HabitatOxygen);
            float oxygenMax = resources.GetMax(ResourceType.HabitatOxygen);
            SetGauge(0, "Oxygen habitat", Fraction(oxygen, oxygenMax),
                Mathf.FloorToInt(oxygen) + " / " + Mathf.RoundToInt(oxygenMax), GoodColor, MarsUISkin.Oxygen);

            float water = resources.Get(ResourceType.Water);
            SetGauge(1, "Water", Fraction(water, resources.GetMax(ResourceType.Water)),
                Mathf.FloorToInt(water) + " / " + Mathf.RoundToInt(resources.GetMax(ResourceType.Water)) +
                "   (-" + generator.WaterCostPerCycle.ToString("0.#") + "/siklus)",
                water >= generator.WaterCostPerCycle ? GoodColor : BadColor, MarsUISkin.Water);

            float energy = resources.Get(ResourceType.Energy);
            SetGauge(2, "Energy", Fraction(energy, resources.GetMax(ResourceType.Energy)),
                Mathf.FloorToInt(energy) + " / " + Mathf.RoundToInt(resources.GetMax(ResourceType.Energy)) +
                "   (-" + generator.EnergyCostPerCycle.ToString("0.#") + "/siklus)",
                energy >= generator.EnergyCostPerCycle ? GoodColor : BadColor, MarsUISkin.Energy);
        }

        infoText.text = "Tiap " + generator.CycleSeconds.ToString("0.#") + " dtk: " +
            generator.WaterCostPerCycle.ToString("0.#") + " Water + " + generator.EnergyCostPerCycle.ToString("0.#") +
            " Energy  \u2192  " + generator.OxygenPerCycle.ToString("0.#") + " Oxygen\n" +
            "Mulai mengisi di bawah " + Mathf.RoundToInt(generator.RestartBelowFraction * 100f) +
            " persen oksigen habitat, berhenti saat penuh.";

        if (!generator.AllowManualToggle) SetPrimary("OTOMATIS", MarsUISkin.Lock);
        else if (generator.IsOn) SetPrimary("MATIKAN", MarsUISkin.Pause);
        else SetPrimary("NYALAKAN", MarsUISkin.Play);
        primaryButton.interactable = generator.AllowManualToggle;
        hintText.text = generator.AllowManualToggle
            ? "Matikan mesin untuk menghemat Water bagi tanaman."
            : "Mesin selalu menyala (tombol manual dimatikan di Inspector).";
    }

    private void RefreshSolar()
    {
        if (solarPanel == null) { Close(); return; }

        ResourceManager resources = ResourceManager.Instance;
        // Semua panel berbagi satu status: rusak berarti seluruh panel berhenti menghasilkan Energy.
        bool damaged = SolarPanel.ArrayDamaged;

        if (damaged) SetStatus("RUSAK", BadColor, "  Energy tidak bertambah");
        else SetStatus("NORMAL", GoodColor, string.Empty);

        float totalNow = 0f;
        float totalMax = 0f;
        int panelCount = 0;
        for (int i = 0; i < allPanels.Length; i++)
        {
            if (allPanels[i] == null) continue;
            totalNow += allPanels[i].CurrentEnergyPerSecond;
            totalMax += allPanels[i].NormalEnergyPerSecond;
            panelCount++;
        }
        SetGauge(0, "Output total", Fraction(totalNow, totalMax),
            totalNow.ToString("0.0#") + " / " + totalMax.ToString("0.0#") + "/dtk", damaged ? BadColor : GoodColor,
            MarsUISkin.Energy);

        int activeCount = damaged ? 0 : panelCount;
        SetGauge(1, "Panel aktif", Fraction(activeCount, panelCount),
            activeCount + " / " + panelCount, damaged ? BadColor : GoodColor, MarsUISkin.Gear);

        if (resources != null)
        {
            float energy = resources.Get(ResourceType.Energy);
            SetGauge(2, "Energy habitat", Fraction(energy, resources.GetMax(ResourceType.Energy)),
                Mathf.FloorToInt(energy) + " / " + Mathf.RoundToInt(resources.GetMax(ResourceType.Energy)), GoodColor,
                MarsUISkin.Energy);
        }

        infoText.text = "Solar Panel rusak menghentikan seluruh produksi Energy.\n" +
            "Perbaiki lewat minigame kabel.";

        SetPrimary("PERBAIKI", MarsUISkin.Gear);
        primaryButton.interactable = damaged;
        hintText.text = damaged
            ? "Sambungkan kabel dengan warna yang sama untuk memperbaiki Solar Panel."
            : "Solar Panel berfungsi normal.";
    }

    private static float Fraction(float value, float max) => max > 0f ? Mathf.Clamp01(value / max) : 0f;

    private void SetStatus(string label, Color color, string suffix)
    {
        statusText.text = "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + label + "</color>" + suffix;
    }

    private void SetPrimary(string label, Sprite icon)
    {
        primaryLabel.text = label;
        if (primaryIcon != null)
        {
            primaryIcon.sprite = icon;
            primaryIcon.enabled = icon != null;
        }
    }

    private void SetGauge(int index, string label, float fraction, string value, Color color, Sprite icon = null)
    {
        Gauge g = gauges[index];
        g.label.text = label;
        g.value.text = value;
        g.fill.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);

        if (g.icon != null)
        {
            g.icon.sprite = icon;
            g.icon.enabled = icon != null;
        }

        // Mode skin: isi bar memakai sprite bar menurut tingkat (hijau baik, kuning waspada, merah bahaya), bukan warna polos.
        Sprite bar = useSkin ? MarsUISkin.BarSprite(color == BadColor ? 2 : (color == WarnColor ? 1 : 0)) : null;
        if (bar != null)
        {
            g.fillImage.sprite = bar;
            g.fillImage.color = Color.white;
        }
        else
        {
            g.fillImage.color = color;
        }
    }

    // ---------- Pembuatan tampilan ----------

    private void BuildUI()
    {
        useSkin = MarsUISkin.IsReady;

        root = new GameObject("MachinePanelRoot", typeof(RectTransform), typeof(Image));
        root.transform.SetParent(canvas.transform, false);
        Place((RectTransform)root.transform, Vector2.zero, new Vector2(820f, 560f));
        if (!MarsUISkin.TryStyleFrame(root.GetComponent<Image>()))
        {
            root.GetComponent<Image>().color = MarsUITheme.Panel;
            MarsUITheme.AddBorder(root, 4f);
        }

        titleText = MakeText(root.transform, "Title", string.Empty, 32, TextAnchor.MiddleCenter);
        titleText.color = MarsUITheme.Accent;
        titleText.fontStyle = FontStyle.Bold;
        Place(titleText.rectTransform, new Vector2(0f, 240f), new Vector2(760f, 50f));

        statusText = MakeText(root.transform, "Status", string.Empty, 26, TextAnchor.MiddleCenter);
        statusText.supportRichText = true;
        Place(statusText.rectTransform, new Vector2(0f, 190f), new Vector2(760f, 40f));

        for (int i = 0; i < gauges.Length; i++) gauges[i] = BuildGauge(110f - i * 70f);

        infoText = MakeText(root.transform, "Info", string.Empty, 20, TextAnchor.MiddleCenter);
        Place(infoText.rectTransform, new Vector2(0f, -105f), new Vector2(760f, 70f));

        hintText = MakeText(root.transform, "Hint", string.Empty, 20, TextAnchor.MiddleCenter);
        hintText.color = WarnColor;
        Place(hintText.rectTransform, new Vector2(0f, -165f), new Vector2(760f, 40f));

        GameObject primary = MakeButton("Primary", null, new Vector2(-120f, -228f), OnPrimaryClicked);
        primaryButton = primary.GetComponent<Button>();
        primaryLabel = primary.GetComponentInChildren<Text>();
        primaryLabel.fontSize = 24;
        Transform primaryIconTransform = primary.transform.Find("Icon"); // ada hanya di mode skin; diisi SetPrimary
        primaryIcon = primaryIconTransform != null ? primaryIconTransform.GetComponent<Image>() : null;

        MakeButton("Tutup", MarsUISkin.Close, new Vector2(120f, -228f), Close);
    }

    private Gauge BuildGauge(float y)
    {
        Gauge g = new Gauge();

        g.label = MakeText(root.transform, "GaugeLabel", string.Empty, 22, TextAnchor.MiddleLeft);
        Place(g.label.rectTransform, new Vector2(-290f, y), new Vector2(200f, 30f));
        if (useSkin)
        {
            // Ikon di kiri bar; label digeser ke kanan ikon. Sprite ikon diisi per tampilan lewat SetGauge.
            g.icon = MarsUISkin.AddIcon(root.transform, "GaugeIcon", null, new Vector2(-385f, y), 28f, MarsUITheme.TextPrimary);
            Place(g.label.rectTransform, new Vector2(-270f, y), new Vector2(170f, 30f));
        }

        GameObject back = new GameObject("GaugeBack", typeof(RectTransform), typeof(Image));
        back.transform.SetParent(root.transform, false);
        Place((RectTransform)back.transform, new Vector2(-30f, y), new Vector2(300f, useSkin ? 28f : 24f));
        Image backImage = back.GetComponent<Image>();
        if (!MarsUISkin.TryStyleFrame(backImage, true)) backImage.color = MarsUITheme.PanelDeep;

        // Mode skin: area isi dimasukkan sebesar border bingkai latar supaya isi bar tidak menimpa tepinya.
        Transform fillParent = back.transform;
        if (useSkin)
        {
            GameObject area = new GameObject("FillArea", typeof(RectTransform));
            area.transform.SetParent(back.transform, false);
            RectTransform areaRect = (RectTransform)area.transform;
            areaRect.anchorMin = Vector2.zero;
            areaRect.anchorMax = Vector2.one;
            areaRect.offsetMin = new Vector2(GaugeInset, GaugeInset);
            areaRect.offsetMax = new Vector2(-GaugeInset, -GaugeInset);
            fillParent = area.transform;
        }

        GameObject fill = new GameObject("GaugeFill", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(fillParent, false);
        g.fill = (RectTransform)fill.transform;
        g.fill.anchorMin = Vector2.zero;
        g.fill.anchorMax = new Vector2(0f, 1f);
        g.fill.offsetMin = Vector2.zero;
        g.fill.offsetMax = Vector2.zero;
        g.fillImage = fill.GetComponent<Image>();
        g.fillImage.color = GoodColor;
        g.fillImage.raycastTarget = false;
        if (useSkin)
        {
            // Sprite bar 10x8 diulang (tiled) seperti bar HUD, sehingga isi tampak bersegmen. Sprite dipilih di SetGauge.
            g.fillImage.type = Image.Type.Tiled;
            g.fillImage.pixelsPerUnitMultiplier = 1f / MarsUISkin.UiScale;
        }

        g.value = MakeText(root.transform, "GaugeValue", string.Empty, 18, TextAnchor.MiddleLeft);
        Place(g.value.rectTransform, new Vector2(265f, y), new Vector2(270f, 30f));
        return g;
    }

    // Mode skin: bingkai sprite, ikon di kiri (anak "Icon"), label di kanan ikon. Tanpa skin: tombol polos dengan label saja.
    private GameObject MakeButton(string label, Sprite icon, Vector2 position, UnityAction onClick)
    {
        GameObject go = new GameObject(label + "Button", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(root.transform, false);
        Place((RectTransform)go.transform, position, new Vector2(220f, 56f));

        Image image = go.GetComponent<Image>();
        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        MarsUISkin.StyleButton(button, image);
        button.onClick.AddListener(onClick);

        Text text = MakeText(go.transform, "Label", label, 22, TextAnchor.MiddleCenter);
        RectTransform r = text.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;

        if (useSkin)
        {
            r.offsetMin = new Vector2(56f, 0f);
            MarsUISkin.AddIcon(go.transform, "Icon", icon, new Vector2(-74f, 0f), 32f, MarsUITheme.TextPrimary);
        }
        return go;
    }

    private Text MakeText(Transform parent, string name, string content, int size, TextAnchor alignment)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        Text text = go.GetComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = size;
        text.color = MarsUITheme.TextPrimary;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
