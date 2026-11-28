using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Panel Settings (tab Audio dan Graphics) untuk Main Menu. Hanya tampilan: semua nilai dibaca dan ditulis lewat
/// GameSettings, yang menerapkan dan menyimpannya. Perubahan berlaku seketika (tanpa tombol Apply).
/// Baris yang tidak berlaku di platform saat ini (resolusi, VSync, batas FPS di WebGL) disembunyikan.
/// Dibuat lewat kode (tanpa edit scene) dan warnanya dari MarsUITheme.
/// </summary>
public sealed class SettingsPanelUI
{
    private readonly Action onBack;
    private readonly Action onSliderReleased;
    private readonly List<Action> refreshers = new List<Action>();

    private GameObject audioPage;
    private GameObject graphicsPage;
    private Button audioTab;
    private Button graphicsTab;

    /// <summary>Akar panel (layar penuh). Aktif/nonaktifkan untuk menampilkan atau menyembunyikan.</summary>
    public GameObject Root { get; private set; }

    /// <param name="onBack">Dipanggil saat tombol Back ditekan.</param>
    /// <param name="onSliderReleased">Dipanggil saat slider volume dilepas (untuk bunyi uji).</param>
    public SettingsPanelUI(Transform parent, Action onBack, Action onSliderReleased)
    {
        this.onBack = onBack;
        this.onSliderReleased = onSliderReleased;
        GameSettings.EnsureInitialized();
        Build(parent);
        ShowTab(true);
        RefreshAll();
    }

    /// <summary>Membaca ulang semua nilai dari GameSettings (dipanggil saat panel dibuka).</summary>
    public void RefreshAll()
    {
        for (int i = 0; i < refreshers.Count; i++) refreshers[i]();
    }

    // ---------- Pembuatan ----------

    private void Build(Transform parent)
    {
        RectTransform page = MarsMenuUi.CreateRect("SettingsPage", parent);
        Root = page.gameObject;
        MarsMenuUi.Stretch(page);

        // Peredup latar di belakang panel.
        Image dim = MarsMenuUi.CreateImage("Dim", page, MarsUITheme.Overlay);
        MarsMenuUi.Stretch(dim.rectTransform);
        dim.raycastTarget = true; // klik di luar panel tidak tembus ke tombol di belakang

        Image panel = MarsMenuUi.CreateImage("Panel", page, MarsUITheme.Panel);
        panel.raycastTarget = true;
        MarsUITheme.AddBorder(panel.gameObject, 3f);
        RectTransform panelRect = panel.rectTransform;
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(1000f, 780f);
        MarsMenuUi.AddVertical(panel.gameObject, 14f, 30, TextAnchor.UpperCenter);

        Text title = MarsMenuUi.CreateText("Title", panel.transform, "SETTINGS", 54, FontStyle.Bold, MarsUITheme.Accent, TextAnchor.MiddleCenter);
        MarsMenuUi.SetSize(title.gameObject, -1f, 72f);

        // Tab
        RectTransform tabs = MarsMenuUi.CreateRect("Tabs", panel.transform);
        MarsMenuUi.AddHorizontal(tabs.gameObject, 12f, TextAnchor.MiddleCenter);
        MarsMenuUi.SetSize(tabs.gameObject, -1f, 60f);
        audioTab = MarsMenuUi.CreateButton("AudioTab", tabs, "AUDIO", 28, () => ShowTab(true));
        MarsMenuUi.SetSize(audioTab.gameObject, 0f, -1f, 1f);
        graphicsTab = MarsMenuUi.CreateButton("GraphicsTab", tabs, "GRAPHICS", 28, () => ShowTab(false));
        MarsMenuUi.SetSize(graphicsTab.gameObject, 0f, -1f, 1f);

        // Isi tab (mengisi sisa tinggi panel)
        RectTransform content = MarsMenuUi.CreateRect("Content", panel.transform);
        MarsMenuUi.SetSize(content.gameObject, -1f, 0f, 0f, 1f);

        audioPage = BuildPage(content, "AudioPage");
        BuildAudioRows(audioPage.transform);
        graphicsPage = BuildPage(content, "GraphicsPage");
        BuildGraphicsRows(graphicsPage.transform);

        // Footer
        RectTransform footer = MarsMenuUi.CreateRect("Footer", panel.transform);
        MarsMenuUi.AddHorizontal(footer.gameObject, 16f, TextAnchor.MiddleCenter);
        MarsMenuUi.SetSize(footer.gameObject, -1f, 64f);
        Button reset = MarsMenuUi.CreateButton("ResetButton", footer, "RESET DEFAULT", 26, ResetCurrentTab);
        MarsMenuUi.SetSize(reset.gameObject, 0f, -1f, 1f);
        Button back = MarsMenuUi.CreateButton("BackButton", footer, "BACK", 26, () => onBack());
        MarsMenuUi.SetSize(back.gameObject, 0f, -1f, 1f);
    }

    private static GameObject BuildPage(Transform parent, string name)
    {
        RectTransform page = MarsMenuUi.CreateRect(name, parent);
        MarsMenuUi.Stretch(page);
        MarsMenuUi.AddVertical(page.gameObject, 12f, 0, TextAnchor.UpperCenter);
        return page.gameObject;
    }

    private void BuildAudioRows(Transform page)
    {
        AddSliderRow(page, "Master Volume", () => GameSettings.MasterVolume, GameSettings.SetMasterVolume);
        AddSliderRow(page, "Music Volume", () => GameSettings.MusicVolume, GameSettings.SetMusicVolume);
        AddSliderRow(page, "SFX Volume", () => GameSettings.SfxVolume, GameSettings.SetSfxVolume);
        AddSelectorRow(page, "Mute All", () => 2, () => GameSettings.Muted ? 1 : 0,
            i => GameSettings.SetMuted(i == 1), i => i == 1 ? "ON" : "OFF");
    }

    private void BuildGraphicsRows(Transform page)
    {
        bool desktop = GameSettings.SupportsDesktopGraphics;

        GameObject resolution = AddSelectorRow(page, "Resolution",
            () => GameSettings.Resolutions.Count, () => GameSettings.ResolutionIndex,
            GameSettings.SetResolutionIndex, GameSettings.ResolutionLabel);
        resolution.SetActive(desktop);

        AddSelectorRow(page, "Display Mode",
            () => GameSettings.DisplayModes.Count, () => GameSettings.DisplayModeIndex,
            GameSettings.SetDisplayModeIndex, GameSettings.DisplayModeLabel);

        AddSelectorRow(page, "Quality",
            () => GameSettings.QualityNames.Length, () => GameSettings.QualityIndex,
            GameSettings.SetQualityIndex, i => GameSettings.QualityNames[i]);

        GameObject vsync = AddSelectorRow(page, "VSync", () => 2, () => GameSettings.VSync ? 1 : 0,
            i => GameSettings.SetVSync(i == 1), i => i == 1 ? "ON" : "OFF");
        vsync.SetActive(desktop);

        GameObject fps = AddSelectorRow(page, "Frame Rate Limit",
            () => GameSettings.FrameRateOptions.Length, () => GameSettings.FrameRateIndex,
            GameSettings.SetFrameRateIndex, GameSettings.FrameRateLabel);
        fps.SetActive(desktop);

        Text hint = MarsMenuUi.CreateHint(page, "Frame Rate Limit tidak berlaku saat VSync aktif.");
        hint.gameObject.SetActive(desktop);
    }

    // ---------- Baris ----------

    private void AddSliderRow(Transform parent, string label, Func<float> get, Action<float> set)
    {
        RectTransform row = MarsMenuUi.CreateRow(parent, label);

        Slider slider = MarsMenuUi.CreateSlider("Slider", row);
        MarsMenuUi.SetSize(slider.gameObject, 0f, -1f, 1f);

        Text value = MarsMenuUi.CreateText("Value", row, "100%", 26, FontStyle.Normal, MarsUITheme.TextMuted, TextAnchor.MiddleRight);
        MarsMenuUi.SetSize(value.gameObject, 90f, -1f);

        slider.onValueChanged.AddListener(v =>
        {
            set(v);
            value.text = Mathf.RoundToInt(v * 100f) + "%";
        });

        // Bunyi uji saat slider dilepas, agar perubahan Master/SFX bisa langsung didengar.
        EventTrigger trigger = slider.gameObject.AddComponent<EventTrigger>();
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        entry.callback.AddListener(data => { if (onSliderReleased != null) onSliderReleased(); });
        trigger.triggers.Add(entry);

        refreshers.Add(() =>
        {
            float v = get();
            slider.SetValueWithoutNotify(v);
            value.text = Mathf.RoundToInt(v * 100f) + "%";
        });
    }

    // Mengembalikan baris agar pemanggil bisa menyembunyikannya (mis. di WebGL).
    private GameObject AddSelectorRow(Transform parent, string label, Func<int> count, Func<int> get,
        Action<int> set, Func<int, string> labelOf)
    {
        RectTransform row = MarsMenuUi.CreateRow(parent, label);

        MarsMenuUi.Selector selector = MarsMenuUi.CreateSelector(row,
            () => Step(count, get, set, -1),
            () => Step(count, get, set, 1));

        refreshers.Add(() =>
        {
            int n = count();
            int i = Mathf.Clamp(get(), 0, Mathf.Max(0, n - 1));
            selector.Value.text = n > 0 ? labelOf(i) : "-";
        });
        return row.gameObject;
    }

    // Pilihan berputar: dari yang terakhir kembali ke yang pertama dan sebaliknya.
    private void Step(Func<int> count, Func<int> get, Action<int> set, int direction)
    {
        int n = count();
        if (n <= 0) return;

        set((get() + direction + n) % n);
        RefreshAll(); // nilai lain bisa ikut berubah (mis. resolusi disesuaikan)
    }

    // ---------- Tab dan reset ----------

    private void ShowTab(bool audio)
    {
        audioPage.SetActive(audio);
        graphicsPage.SetActive(!audio);
        MarsMenuUi.SetTabSelected(audioTab, audio);
        MarsMenuUi.SetTabSelected(graphicsTab, !audio);
    }

    private void ResetCurrentTab()
    {
        if (audioPage.activeSelf) GameSettings.ResetAudio();
        else GameSettings.ResetGraphics();
        RefreshAll();
    }
}
