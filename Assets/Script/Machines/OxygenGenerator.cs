using System;
using UnityEngine;

/// <summary>
/// Oxygen Generator di Farming Area: Water + Energy -> Oxygen habitat (stok HabitatOxygen, terpisah dari
/// oksigen suit). Bekerja OTOMATIS selama menyala dan resource cukup (GDD 11.2): tiap siklus mengurangi
/// Water dan Energy lalu menambah HabitatOxygen. Berhenti sendiri bila Water/Energy kurang atau oksigen penuh.
/// Hemat Water (2026-11-17): mesin siaga sampai oksigen habitat turun di bawah batas restartBelowFraction, lalu
/// mengisi sampai penuh dan siaga lagi (histeresis), bukan menambal penurunan kecil di bawah 100 terus-menerus.
/// Siklus terakhir hanya memakai Water/Energy sebanding dengan oksigen yang benar-benar masuk.
/// Tombol E membuka MachinePanelUI (status, oksigen habitat, Water, Energy, tombol NYALAKAN/MATIKAN), supaya
/// pemain bisa menghemat Water untuk tanaman (GDD 7.1 membahas pembagian Water). Saklar ini USULAN, belum ada
/// di GDD; matikan dengan Allow Manual Toggle di Inspector. Tanpa MachinePanelUI di scene, E tetap menyalakan/
/// mematikan mesin dan menampilkan dialog seperti sebelumnya.
/// Siklus ikut jeda TimeManager.IsPaused. Hanya logika: tampilan lewat OnRunningChanged / indikator opsional.
/// Semua angka adalah USULAN. Pasang pada objek ber-layer Interactable dengan Collider2D.
/// </summary>
public class OxygenGenerator : MonoBehaviour, IInteractable
{
    [Header("Referensi (otomatis dicari jika kosong)")]
    [SerializeField] private DialogueUI dialogueUI;
    [SerializeField] private MachinePanelUI panelUI;

    [Header("Aturan mesin (USULAN, ubah lewat Inspector setelah playtest)")]
    [SerializeField, Min(0f)] private float waterCostPerCycle = 1f;
    [SerializeField, Min(0f)] private float energyCostPerCycle = 2f;
    [SerializeField, Min(0f)] private float oxygenPerCycle = 10f;
    [SerializeField, Min(0.1f)] private float cycleSeconds = 5f;
    [Tooltip("Mesin siaga (tidak memakai Water/Energy) sampai oksigen habitat turun ke batas ini atau lebih rendah, " +
             "lalu mengisi sampai penuh. 0,4 = mulai bekerja di 40 persen kapasitas. 1 = perilaku lama (mengisi tiap turun sedikit dari penuh).")]
    [SerializeField, Range(0.05f, 1f)] private float restartBelowFraction = 0.4f;
    [SerializeField] private bool startOn = true;
    [Tooltip("Jika dimatikan, mesin selalu menyala dan tombol E hanya menampilkan status.")]
    [SerializeField] private bool allowManualToggle = true;

    [Header("Tampilan opsional")]
    [Tooltip("Objek yang dinyalakan selama mesin benar-benar menghasilkan oksigen.")]
    [SerializeField] private GameObject activeIndicator;
    [SerializeField, Min(0f)] private float reinteractCooldown = 0.3f;
    [Tooltip("Jika dicentang, popup \"Water -N\" dan \"Energy -N\" juga tampil tiap siklus (bawaan mati agar layar tidak ramai).")]
    [SerializeField] private bool showCostPopups;

    private float cycleTimer;
    private float nextInteractTime;
    private bool refilling;

    /// <summary>Saklar mesin (menyala/mati oleh pemain).</summary>
    public bool IsOn { get; private set; }

    /// <summary>True bila mesin sedang benar-benar bekerja (menyala dan semua syarat terpenuhi).</summary>
    public bool IsRunning { get; private set; }

    /// <summary>True bila pemain boleh menyalakan/mematikan mesin (Allow Manual Toggle).</summary>
    public bool AllowManualToggle => allowManualToggle;

    public float WaterCostPerCycle => waterCostPerCycle * DailyDifficulty.WaterUse;
    public float EnergyCostPerCycle => energyCostPerCycle * DailyDifficulty.EnergyUse;
    public float OxygenPerCycle => oxygenPerCycle;
    public float CycleSeconds => cycleSeconds;
    public float RestartBelowFraction => restartBelowFraction;

    /// <summary>Menyalakan/mematikan mesin. Tidak berefek bila Allow Manual Toggle dimatikan.</summary>
    public void SetOn(bool on)
    {
        if (allowManualToggle) IsOn = on;
    }

    /// <summary>Dipanggil saat IsRunning berubah.</summary>
    public event Action<bool> OnRunningChanged;

    /// <summary>Ringkasan status untuk dialog (disiapkan juga untuk TARSSystem).</summary>
    public string StatusText
    {
        get
        {
            if (!IsOn) return "dimatikan";
            string blocker = GetBlocker(ResourceManager.Instance);
            return blocker ?? "bekerja";
        }
    }

    public string InteractionPrompt
    {
        get
        {
            if (panelUI != null) return "Buka panel Oxygen Generator";
            if (!allowManualToggle) return "Periksa Oxygen Generator";
            return IsOn ? "Matikan Oxygen Generator" : "Nyalakan Oxygen Generator";
        }
    }

    // Menimpa nilai Inspector dengan GameConfig. Tanpa asset config, nilai Inspector tetap dipakai.
    private void ApplyConfig()
    {
        GameConfig config = GameConfig.Active;
        if (config == null) return;

        waterCostPerCycle = config.oxygenGenerator.waterCostPerCycle;
        energyCostPerCycle = config.oxygenGenerator.energyCostPerCycle;
        oxygenPerCycle = config.oxygenGenerator.oxygenPerCycle;
        cycleSeconds = config.oxygenGenerator.cycleSeconds;
        restartBelowFraction = config.oxygenGenerator.restartBelowFraction;
        startOn = config.oxygenGenerator.startOn;
        allowManualToggle = config.oxygenGenerator.allowManualToggle;
        reinteractCooldown = config.player.reinteractCooldown;
    }

    private void Awake()
    {
        ApplyConfig();
        IsOn = startOn || !allowManualToggle;
    }

    private void Start()
    {
        if (dialogueUI == null) dialogueUI = FindFirstObjectByType<DialogueUI>();
        if (panelUI == null) panelUI = FindFirstObjectByType<MachinePanelUI>();
        if (activeIndicator != null) activeIndicator.SetActive(false);
    }

    private void Update()
    {
        ResourceManager resources = ResourceManager.Instance;
        if (resources == null) return;

        TimeManager time = TimeManager.Instance;
        if (time != null && time.IsPaused) return;

        UpdateRefillState(resources);

        bool canRun = IsOn && GetBlocker(resources) == null;
        SetRunning(canRun);

        if (!canRun)
        {
            cycleTimer = 0f;
            return;
        }

        cycleTimer += Time.deltaTime;
        if (cycleTimer < cycleSeconds) return;

        cycleTimer -= cycleSeconds;

        // Siklus terakhir (ruang kosong < oxygenPerCycle) hanya memakai Water/Energy sebanding dengan oksigen yang masuk.
        float freeOxygen = resources.GetMax(ResourceType.HabitatOxygen) - resources.Get(ResourceType.HabitatOxygen);
        float fraction = oxygenPerCycle > 0f ? Mathf.Clamp01(freeOxygen / oxygenPerCycle) : 1f;

        // Syarat sudah dicek lewat GetBlocker di frame yang sama (biaya penuh >= biaya sebanding), jadi kedua TryConsume pasti berhasil.
        resources.TryConsume(ResourceType.Water, WaterCostPerCycle * fraction);
        resources.TryConsume(ResourceType.Energy, EnergyCostPerCycle * fraction);
        float produced = resources.Add(ResourceType.HabitatOxygen, oxygenPerCycle);

        Vector3 popupAnchor = FloatingPopupManager.AnchorAbove(this);
        if (showCostPopups)
        {
            FloatingPopupManager.ShowAmount(popupAnchor, PopupIcon.Water, "Water", -WaterCostPerCycle * fraction);
            FloatingPopupManager.ShowAmount(popupAnchor, PopupIcon.Energy, "Energy", -EnergyCostPerCycle * fraction);
        }
        FloatingPopupManager.ShowAmount(popupAnchor, PopupIcon.Oxygen, "Oxygen", produced);
    }

    public bool CanInteract(GameObject interactor)
    {
        if (Time.time < nextInteractTime || MachinePanelUI.IsOpen) return false;
        return dialogueUI == null || !dialogueUI.IsOpen;
    }

    public void Interact(GameObject interactor)
    {
        if (panelUI != null && panelUI.Open(this, () => nextInteractTime = Time.time + reinteractCooldown)) return;

        if (allowManualToggle) IsOn = !IsOn;

        string message = allowManualToggle
            ? (IsOn ? "Oxygen Generator dinyalakan. " : "Oxygen Generator dimatikan. Water dan Energy tidak dipakai mesin ini. ")
            : "";

        message += "Status: " + StatusText + ". Mesin mulai bekerja bila oksigen habitat di bawah " +
            Mathf.RoundToInt(restartBelowFraction * 100f) + " persen, lalu mengisi sampai penuh. Setiap " +
            Mathf.CeilToInt(cycleSeconds) + " detik mesin memakai " + WaterCostPerCycle.ToString("0.#") +
            " Water dan " + EnergyCostPerCycle.ToString("0.#") + " Energy untuk menghasilkan " +
            Mathf.CeilToInt(oxygenPerCycle) + " Oxygen habitat.";

        ShowMessage(message);
    }

    // Mengembalikan alasan mesin tidak bisa bekerja, atau null bila semua syarat terpenuhi.
    private string GetBlocker(ResourceManager resources)
    {
        if (resources == null) return "ResourceManager tidak ada";
        if (!resources.Has(ResourceType.Water, WaterCostPerCycle)) return "berhenti, Water tidak cukup";
        if (!resources.Has(ResourceType.Energy, EnergyCostPerCycle)) return "berhenti, Energy tidak cukup";
        if (resources.Get(ResourceType.HabitatOxygen) >= resources.GetMax(ResourceType.HabitatOxygen) - 0.001f)
            return "siaga, oksigen habitat sudah penuh";
        if (!refilling) return "siaga, oksigen habitat masih cukup";
        return null;
    }

    // Histeresis: mulai mengisi saat oksigen habitat turun sampai batas, berhenti mengisi saat penuh.
    private void UpdateRefillState(ResourceManager resources)
    {
        float current = resources.Get(ResourceType.HabitatOxygen);
        float max = resources.GetMax(ResourceType.HabitatOxygen);

        if (current >= max - 0.001f) refilling = false;
        else if (current <= max * restartBelowFraction) refilling = true;
    }

    private void SetRunning(bool running)
    {
        if (IsRunning == running) return;

        IsRunning = running;
        if (activeIndicator != null) activeIndicator.SetActive(running);

        if (running)
        {
            AudioManager.PlayAt(SfxId.Generator_On, transform.position);
            AudioManager.StartLoop(SfxId.Generator_Loop, this, transform.position);
        }
        else
        {
            AudioManager.PlayAt(SfxId.Generator_Off, transform.position);
            AudioManager.StopLoop(SfxId.Generator_Loop, this);
        }

        OnRunningChanged?.Invoke(running);
    }

    private void ShowMessage(string message)
    {
        if (dialogueUI == null)
        {
            Debug.Log("OxygenGenerator: " + message);
            nextInteractTime = Time.time + reinteractCooldown;
            return;
        }

        dialogueUI.Show("Oxygen Generator", new[] { message }, () => nextInteractTime = Time.time + reinteractCooldown);
    }
}
