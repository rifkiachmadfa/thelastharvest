using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pusat konfigurasi gameplay: satu asset berisi semua angka dan saklar yang mempengaruhi permainan.
/// Asset-nya ada di Assets/Resources/GameConfig.asset; ubah nilainya lewat Inspector.
///
/// Cara kerja: setiap sistem gameplay menyalin nilai dari asset ini saat Awake, MENIMPA nilai di Inspector
/// komponennya. Selama asset ini ada, mengubah angka di Inspector komponen tidak berpengaruh.
/// Bila asset tidak ditemukan, komponen memakai nilai Inspector-nya sendiri (perilaku lama).
/// Perubahan saat Play Mode berlaku setelah Play dihentikan lalu dimulai lagi.
///
/// Yang TIDAK diatur di sini: referensi objek, sprite, warna, ukuran UI, animasi, tombol kontrol, dan teks cerita.
/// Nilai bawaan di file ini sama dengan nilai yang berlaku di SampleScene sebelum config ini dibuat.
/// Semua angka adalah USULAN sampai diputuskan lewat playtest.
/// </summary>
[CreateAssetMenu(fileName = "GameConfig", menuName = "Mars/Game Config")]
public class GameConfig : ScriptableObject
{
    /// <summary>Nama asset di dalam folder Resources.</summary>
    public const string ResourceName = "GameConfig";

    private static GameConfig active;
    private static bool searched;

    /// <summary>Config yang dipakai game, atau null bila asset tidak ada.</summary>
    public static GameConfig Active
    {
        get
        {
            if (active != null || searched) return active;

            searched = true;
            active = Resources.Load<GameConfig>(ResourceName);

            if (active == null)
                Debug.LogWarning("GameConfig: Assets/Resources/GameConfig.asset tidak ditemukan. Memakai nilai Inspector tiap komponen.");
            else
                active.LogProblems();

            return active;
        }
    }

    // Mencari ulang setiap Play Mode dimulai (aman bila Enter Play Mode tanpa domain reload).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        active = null;
        searched = false;
    }

    // ================= Definisi bagian =================

    [Serializable]
    public class TimeSettings
    {
        [Tooltip("Lama satu hari dalam detik gameplay aktif (GDD: 600 = 10 menit).")]
        [Min(1f)] public float dayDurationSeconds = 600f;
        [Tooltip("Jumlah hari (GDD: 7). Teks cerita tutorial dan Pesan dari Bumi tidak ikut berubah otomatis.")]
        [Min(1)] public int totalDays = 7;
        [Tooltip("Timer dan konsumsi resource berhenti selama dialog terbuka.")]
        public bool pauseDuringDialogue = false;
    }

    [Serializable]
    public class SleepSettings
    {
        [Tooltip("Boleh tidur bila sisa waktu sama dengan atau kurang dari ini (detik). Isi durasi hari agar boleh kapan saja.")]
        [Min(0f)] public float earliestSleepRemainingSeconds = 120f;
        [Tooltip("Lama layar tetap hitam saat tidur (detik).")]
        [Min(0f)] public float blackHoldSeconds = 0.5f;
        [Tooltip("Lama fade ke hitam, dan fade kembali (detik).")]
        [Min(0.05f)] public float fadeDuration = 1f;
    }

    [Serializable]
    public class Stock
    {
        [Min(0f)] public float startAmount;
        [Min(0f)] public float maxAmount;

        public Stock(float startAmount, float maxAmount)
        {
            this.startAmount = startAmount;
            this.maxAmount = maxAmount;
        }
    }

    [Serializable]
    public class ResourceStocks
    {
        public Stock water = new Stock(20f, 30f);
        public Stock habitatOxygen = new Stock(100f, 100f);
        [Tooltip("Tabung oksigen suit, terpisah dari oksigen habitat.")]
        public Stock suitOxygen = new Stock(100f, 100f);
        public Stock energy = new Stock(50f, 100f);
        [Tooltip("Food = jumlah kentang di storage.")]
        public Stock food = new Stock(50f, 100f);
    }

    [Serializable]
    public class InventorySettings
    {
        [Header("Kapasitas tas")]
        [Min(1)] public int potatoBagMax = 10;
        [Min(1)] public int iceBagMax = 10;
        [Min(1)] public int seedBagMax = 5;

        [Header("Storage (kentang di storage diatur pada Resources > Food)")]
        [Min(1)] public int iceStorageMax = 30;
        [Min(0)] public int iceStorageStart = 0;
        [Min(1)] public int seedStorageMax = 20;
        [Min(0)] public int seedStorageStart = 5;
    }

    [Serializable]
    public class WarningSettings
    {
        [Tooltip("Batas 'menipis' untuk resource (TARS), kenyang, dan oksigen suit di HUD. 0,3 = 30 persen.")]
        [Range(0f, 1f)] public float warnFraction = 0.3f;
        [Tooltip("Batas 'kritis' untuk resource (TARS), kenyang, oksigen suit di HUD, dan layar berdetak. 0,1 = 10 persen.")]
        [Range(0f, 1f)] public float dangerFraction = 0.1f;
        [Tooltip("Teks HP di HUD berubah kuning di bawah proporsi ini.")]
        [Range(0f, 1f)] public float hpWarnFraction = 0.5f;
        [Tooltip("Teks HP di HUD berubah merah di bawah proporsi ini.")]
        [Range(0f, 1f)] public float hpDangerFraction = 0.25f;
    }

    [Serializable]
    public class HungerSettings
    {
        [Min(1f)] public float maxSatiety = 100f;
        [Min(0f)] public float startSatiety = 100f;
        [Tooltip("Kenyang yang berkurang per detik gameplay.")]
        [Min(0f)] public float drainPerSecond = 0.08f;
        [Tooltip("Kenyang yang didapat dari satu kentang.")]
        [Min(0.1f)] public float satietyPerPotato = 12.5f;
        [Tooltip("Detik untuk makan sejak kenyang 0 sebelum kondisi gagal.")]
        [Min(1f)] public float starvationGraceSeconds = 60f;
    }

    [Serializable]
    public class HealthSettings
    {
        [Min(1f)] public float maxHealth = 100f;
        [Min(0f)] public float startHealth = 100f;

        [Header("Saat kelaparan")]
        [Min(0.1f)] public float damageInterval = 2f;
        [Min(0.1f)] public float damageAmount = 3f;

        [Header("Pemulihan")]
        [Tooltip("HP pulih hanya bila kenyang di atas proporsi ini.")]
        [Range(0f, 1f)] public float regenAboveFraction = 0.8f;
        [Min(0.1f)] public float regenInterval = 2f;
        [Min(0.1f)] public float regenAmount = 2f;
    }

    [Serializable]
    public class HabitatOxygenSettings
    {
        [Tooltip("Oksigen habitat yang berkurang per detik gameplay.")]
        [Min(0f)] public float drainPerSecond = 0.05f;
        [Tooltip("Selang detik antar pengurangan.")]
        [Min(0.1f)] public float tickSeconds = 1f;
    }

    [Serializable]
    public class GameOverSettings
    {
        [Tooltip("Detik untuk kembali setelah oksigen suit habis di Outdoor.")]
        [Min(1f)] public float suitEmergencySeconds = 15f;
        [Tooltip("Detik untuk memulihkan oksigen habitat setelah stoknya 0.")]
        [Min(1f)] public float habitatOxygenEmergencySeconds = 30f;
        [Tooltip("HP di bawah proporsi ini membuat layar berdetak lebih berat.")]
        [Range(0f, 1f)] public float healthCriticalFraction = 0.3f;
        [Tooltip("TARS memperingatkan saat hitung mundur darurat mulai.")]
        public bool announceByTars = true;
        [Tooltip("Layar ikut berdetak merah saat stok Food di storage kritis. Tidak mengurangi HP; efek kelaparan diatur oleh kenyang.")]
        public bool flashOnLowFoodStorage = false;
    }

    [Serializable]
    public class SuitSettings
    {
        [Tooltip("Oksigen suit minimum untuk melewati gerbang keluar.")]
        [Min(0f)] public float minimumOxygenToExit = 20f;
        [Tooltip("Oksigen suit yang berkurang per detik selama suit dikenakan.")]
        [Min(0f)] public float drainPerSecond = 0.2f;
        [Tooltip("Jeda antar pesan saat pemain terus menabrak gerbang (detik).")]
        [Min(0f)] public float gateMessageCooldown = 8f;
    }

    [Serializable]
    public class IceSettings
    {
        [Tooltip("Lama satu kali pengumpulan (detik).")]
        [Min(0.1f)] public float gatherSeconds = 3f;
        [Min(1)] public int icePerGather = 1;
        public bool requireSuit = true;
    }

    [Serializable]
    public class SolarPanelSettings
    {
        [Header("Produksi")]
        [Tooltip("Energy per detik untuk SATU panel. Total = angka ini x jumlah panel di scene.")]
        [Min(0f)] public float energyPerSecondPerPanel = 0.5f;
        [Min(0.1f)] public float tickSeconds = 1f;
        [Tooltip("Seluruh panel mulai dalam keadaan rusak.")]
        public bool startDamaged = false;

        [Header("Kerusakan (satu kejadian per hari)")]
        [Tooltip("Kerusakan aktif mulai hari ini. 1 = Day 1 juga terkena, 2 = Day 1 bebas kerusakan.")]
        [Min(1)] public int firstDamageDay = 1;
        [Tooltip("Waktu kejadian paling awal sebagai bagian durasi hari.")]
        [Range(0f, 1f)] public float earliestFraction = 0.15f;
        [Tooltip("Waktu kejadian paling akhir sebagai bagian durasi hari.")]
        [Range(0f, 1f)] public float latestFraction = 0.7f;
        [Tooltip("Dialog TARS cadangan bila TARSSystem tidak ada.")]
        public bool announceWithDialogue = true;
    }

    [Serializable]
    public class WiringSettings
    {
        [Range(3, 4)] public int wireCount = 4;
        [Tooltip("Jeda setelah semua kabel tersambung sebelum minigame menutup.")]
        [Min(0f)] public float successHoldSeconds = 0.8f;
    }

    [Serializable]
    public class FarmingSettings
    {
        [Tooltip("Jumlah tahap visual; tahap terakhir = matang.")]
        [Range(2, 3)] public int stageCount = 3;
        [Tooltip("Water untuk satu kali siram.")]
        [Min(0f)] public float waterPerWatering = 2f;

        [Header("Lama tumbuh setelah disiram (detik, acak min..max)")]
        [Min(1f)] public float growSecondsMin = 60f;
        [Min(1f)] public float growSecondsMax = 120f;

        [Header("Hasil panen (acak min..max)")]
        [Min(1)] public int potatoMin = 2;
        [Min(1)] public int potatoMax = 4;
        [Min(0)] public int seedMin = 1;
        [Min(0)] public int seedMax = 2;
    }

    [Serializable]
    public class WaterPurifierSettings
    {
        [Min(1)] public int iceCost = 1;
        [Min(0f)] public float energyCost = 5f;
        [Min(0f)] public float waterOutput = 4f;
        [Min(0.1f)] public float processSeconds = 4f;
    }

    [Serializable]
    public class OxygenGeneratorSettings
    {
        [Min(0f)] public float waterCostPerCycle = 1f;
        [Min(0f)] public float energyCostPerCycle = 2f;
        [Min(0f)] public float oxygenPerCycle = 10f;
        [Min(0.1f)] public float cycleSeconds = 5f;
        [Tooltip("Mesin mulai bekerja bila oksigen habitat turun sampai proporsi ini.")]
        [Range(0.05f, 1f)] public float restartBelowFraction = 0.4f;
        public bool startOn = true;
        public bool allowManualToggle = true;
    }

    [Serializable]
    public class TarsSettings
    {
        [Header("Antrean pesan (detik)")]
        [Min(0f)] public float globalCooldownSeconds = 4f;
        [Min(0f)] public float repeatCooldownSeconds = 45f;
        [Min(1f)] public float expirySeconds = 90f;

        [Header("Pengingat")]
        [Tooltip("Pengingat akhir hari saat sisa waktu mencapai angka ini (detik).")]
        [Min(1f)] public float endOfDayWarnSeconds = 60f;
        [Tooltip("Pengingat pertama 'lepas suit' di dalam habitat (detik).")]
        [Min(1f)] public float suitIndoorFirstSeconds = 30f;
        [Min(1f)] public float suitIndoorRepeatSeconds = 90f;
        public bool announceDayAtStart = true;

        [Header("Stok Food di storage (jumlah kentang, tidak memakai Warnings)")]
        [Tooltip("TARS mengingatkan 'menipis' bila kentang di storage sebanyak ini atau kurang. 0 = hanya diingatkan saat habis.")]
        [Min(0)] public int foodLowPotatoes = 30;
        [Tooltip("TARS memperingatkan 'sangat rendah' bila kentang di storage sebanyak ini atau kurang. 0 = hanya diingatkan saat habis.")]
        [Min(0)] public int foodCriticalPotatoes = 10;
    }

    [Serializable]
    public class TutorialSettings
    {
        [Min(1)] public int tutorialDay = 1;
        [Tooltip("Lewati tutorial saat uji.")]
        public bool skipTutorial = false;
        [Tooltip("Arahan diulang setelah jeda ini (detik). 0 = tidak diulang.")]
        [Min(0f)] public float reminderSeconds = 120f;
        [Min(1)] public int iceToCollect = 5;
        [Tooltip("Simpan status tutorial selesai agar bisa dilewati di permainan berikutnya.")]
        public bool rememberCompletion = true;
        [Tooltip("Adegan lapar Day 1: kenyang diturunkan ke proporsi ini. Jaga di atas Warnings > Warn Fraction.")]
        [Range(0.05f, 0.9f)] public float hungerBeatFraction = 0.32f;
    }

    [Serializable]
    public class PlayerSettings
    {
        [Min(0f)] public float moveSpeed = 5f;
        [Tooltip("Jarak jangkau tombol interaksi.")]
        [Min(0f)] public float interactionRadius = 1f;
        [Tooltip("Jeda sebelum objek yang sama bisa dipakai lagi (detik).")]
        [Min(0f)] public float reinteractCooldown = 0.3f;

        [Header("Pintu")]
        [Min(0.1f)] public float doorOpenDistance = 2f;
        [Min(0f)] public float doorCloseMargin = 0.3f;
    }

    [Serializable]
    public class DifficultySettings
    {
        [Tooltip("Matikan agar konsumsi sama setiap hari.")]
        public bool enabled = true;
        [Tooltip("TARS menyebutkan kenaikan konsumsi di awal hari, agar pemain tahu penyebab resource lebih cepat habis.")]
        public bool announceByTars = true;

        [Header("Tambahan per hari (0,1 = +10 persen dari Day 1; Day 7 = 1,6 kali)")]
        [Tooltip("Kenyang berkurang lebih cepat.")]
        [Min(0f)] public float hungerIncreasePerDay = 0.1f;
        [Tooltip("Oksigen habitat berkurang lebih cepat.")]
        [Min(0f)] public float habitatOxygenIncreasePerDay = 0.1f;
        [Tooltip("Oksigen suit berkurang lebih cepat.")]
        [Min(0f)] public float suitOxygenIncreasePerDay = 0.1f;
        [Tooltip("Water untuk menyiram dan Oxygen Generator makin banyak.")]
        [Min(0f)] public float waterUseIncreasePerDay = 0.1f;
        [Tooltip("Energy untuk Water Purifier dan Oxygen Generator makin banyak.")]
        [Min(0f)] public float energyUseIncreasePerDay = 0.1f;
    }

    // ================= Isi config =================

    [Header("Waktu dan tidur")]
    public TimeSettings time = new TimeSettings();
    public SleepSettings sleep = new SleepSettings();

    [Header("Resource dan inventory")]
    public ResourceStocks resources = new ResourceStocks();
    public InventorySettings inventory = new InventorySettings();

    [Header("Survival")]
    public WarningSettings warnings = new WarningSettings();
    public HungerSettings hunger = new HungerSettings();
    public HealthSettings health = new HealthSettings();
    public HabitatOxygenSettings habitatOxygen = new HabitatOxygenSettings();
    public GameOverSettings gameOver = new GameOverSettings();

    [Header("Suit dan Outdoor")]
    public SuitSettings suit = new SuitSettings();
    public IceSettings ice = new IceSettings();
    public SolarPanelSettings solarPanel = new SolarPanelSettings();
    public WiringSettings wiring = new WiringSettings();

    [Header("Farming dan mesin")]
    public FarmingSettings farming = new FarmingSettings();
    public WaterPurifierSettings waterPurifier = new WaterPurifierSettings();
    public OxygenGeneratorSettings oxygenGenerator = new OxygenGeneratorSettings();

    [Header("Kesulitan per hari")]
    public DifficultySettings difficulty = new DifficultySettings();

    [Header("TARS, tutorial, dan pemain")]
    public TarsSettings tars = new TarsSettings();
    public TutorialSettings tutorial = new TutorialSettings();
    public PlayerSettings player = new PlayerSettings();

    /// <summary>Stok config untuk satu jenis resource, atau null bila tidak diatur di sini (Ice memakai Inventory).</summary>
    public Stock GetStock(ResourceType type)
    {
        switch (type)
        {
            case ResourceType.Water: return resources.water;
            case ResourceType.HabitatOxygen: return resources.habitatOxygen;
            case ResourceType.SuitOxygen: return resources.suitOxygen;
            case ResourceType.Energy: return resources.energy;
            case ResourceType.Food: return resources.food;
            default: return null;
        }
    }

    // ================= Pemeriksaan kombinasi nilai =================

    /// <summary>
    /// Daftar kombinasi nilai yang membuat gameplay macet atau tidak masuk akal. Kosong bila aman.
    /// Hanya memeriksa; tidak mengubah nilai apa pun.
    /// </summary>
    public List<string> FindProblems()
    {
        var problems = new List<string>();

        CheckStock(problems, "Water", resources.water);
        CheckStock(problems, "Habitat Oxygen", resources.habitatOxygen);
        CheckStock(problems, "Suit Oxygen", resources.suitOxygen);
        CheckStock(problems, "Energy", resources.energy);
        CheckStock(problems, "Food", resources.food);

        if (inventory.iceStorageStart > inventory.iceStorageMax)
            problems.Add("Inventory: Ice Storage Start melebihi Ice Storage Max.");
        if (inventory.seedStorageStart > inventory.seedStorageMax)
            problems.Add("Inventory: Seed Storage Start melebihi Seed Storage Max.");

        if (warnings.dangerFraction > warnings.warnFraction)
            problems.Add("Warnings: Danger Fraction lebih besar dari Warn Fraction.");
        if (warnings.hpDangerFraction > warnings.hpWarnFraction)
            problems.Add("Warnings: Hp Danger Fraction lebih besar dari Hp Warn Fraction.");

        if (hunger.startSatiety > hunger.maxSatiety)
            problems.Add("Hunger: Start Satiety melebihi Max Satiety.");
        if (health.startHealth > health.maxHealth)
            problems.Add("Health: Start Health melebihi Max Health.");

        if (suit.minimumOxygenToExit > resources.suitOxygen.maxAmount)
            problems.Add("Suit: Minimum Oxygen To Exit melebihi kapasitas tabung, pemain tidak akan bisa keluar.");

        if (solarPanel.earliestFraction > solarPanel.latestFraction)
            problems.Add("Solar Panel: Earliest Fraction lebih besar dari Latest Fraction.");

        if (farming.growSecondsMin > farming.growSecondsMax)
            problems.Add("Farming: Grow Seconds Min lebih besar dari Max.");
        if (farming.potatoMin > farming.potatoMax)
            problems.Add("Farming: Potato Min lebih besar dari Max.");
        if (farming.seedMin > farming.seedMax)
            problems.Add("Farming: Seed Min lebih besar dari Max.");
        if (farming.potatoMax > inventory.potatoBagMax)
            problems.Add("Farming: Potato Max melebihi kapasitas tas kentang, panen bisa tidak pernah muat.");
        float waterScale = difficulty.enabled ? DailyDifficulty.Multiplier(difficulty.waterUseIncreasePerDay, time.totalDays) : 1f;
        float energyScale = difficulty.enabled ? DailyDifficulty.Multiplier(difficulty.energyUseIncreasePerDay, time.totalDays) : 1f;

        if (farming.waterPerWatering * waterScale > resources.water.maxAmount)
            problems.Add("Farming: Water Per Watering melebihi kapasitas Water, tanaman tidak bisa disiram.");

        if (waterPurifier.iceCost > inventory.iceBagMax)
            problems.Add("Water Purifier: Ice Cost melebihi kapasitas tas es.");
        if (waterPurifier.energyCost * energyScale > resources.energy.maxAmount)
            problems.Add("Water Purifier: Energy Cost melebihi kapasitas Energy.");
        if (waterPurifier.waterOutput > resources.water.maxAmount)
            problems.Add("Water Purifier: Water Output melebihi kapasitas Water, mesin tidak akan berjalan.");

        if (oxygenGenerator.waterCostPerCycle * waterScale > resources.water.maxAmount)
            problems.Add("Oxygen Generator: Water Cost melebihi kapasitas Water.");
        if (oxygenGenerator.energyCostPerCycle * energyScale > resources.energy.maxAmount)
            problems.Add("Oxygen Generator: Energy Cost melebihi kapasitas Energy.");

        if (tars.foodCriticalPotatoes > tars.foodLowPotatoes)
            problems.Add("Tars: Food Critical Potatoes lebih besar dari Food Low Potatoes.");

        if (tutorial.hungerBeatFraction <= warnings.warnFraction)
            problems.Add("Tutorial: Hunger Beat Fraction tidak di atas Warn Fraction, pengingat lapar bisa menimpa cerita.");

        return problems;
    }

    private static void CheckStock(List<string> problems, string label, Stock stock)
    {
        if (stock.startAmount > stock.maxAmount)
            problems.Add("Resources: " + label + " Start Amount melebihi Max Amount.");
    }

    private void LogProblems()
    {
        foreach (string problem in FindProblems())
            Debug.LogWarning("GameConfig: " + problem, this);
    }

    private void OnValidate() => LogProblems();

    [ContextMenu("Periksa config")]
    private void CheckNow()
    {
        if (FindProblems().Count == 0) Debug.Log("GameConfig: tidak ada masalah.", this);
        else LogProblems();
    }
}

/// <summary>
/// Kenaikan konsumsi per hari (GameConfig > Difficulty). Pengali = 1 + tambahan x (hari - 1), jadi Day 1 tidak berubah.
/// Dihitung langsung dari hari berjalan di TimeManager. Tanpa asset config atau bila dimatikan, pengali selalu 1.
/// Water dan Energy tidak berkurang sendiri (GDD); yang naik adalah biaya pemakaiannya.
/// </summary>
public static class DailyDifficulty
{
    public static float Hunger => Today(s => s.hungerIncreasePerDay);
    public static float HabitatOxygen => Today(s => s.habitatOxygenIncreasePerDay);
    public static float SuitOxygen => Today(s => s.suitOxygenIncreasePerDay);
    public static float WaterUse => Today(s => s.waterUseIncreasePerDay);
    public static float EnergyUse => Today(s => s.energyUseIncreasePerDay);

    public static float Multiplier(float increasePerDay, int day) =>
        1f + Mathf.Max(0f, increasePerDay) * Mathf.Max(0, day - 1);

    /// <summary>Kalimat TARS tentang kenaikan pada hari tertentu, atau null bila tidak ada yang naik atau pesan dimatikan.</summary>
    public static string Describe(int day)
    {
        GameConfig.DifficultySettings s = Settings;
        if (s == null || !s.announceByTars) return null;

        var parts = new List<string>();
        AddPart(parts, "rasa lapar", s.hungerIncreasePerDay, day);
        AddPart(parts, "oksigen habitat", s.habitatOxygenIncreasePerDay, day);
        AddPart(parts, "oksigen suit", s.suitOxygenIncreasePerDay, day);
        AddPart(parts, "pemakaian Water", s.waterUseIncreasePerDay, day);
        AddPart(parts, "pemakaian Energy", s.energyUseIncreasePerDay, day);

        return parts.Count == 0 ? null
            : "Konsumsi meningkat dibanding hari pertama: " + string.Join(", ", parts) + ".";
    }

    private static void AddPart(List<string> parts, string label, float increasePerDay, int day)
    {
        int percent = Mathf.RoundToInt((Multiplier(increasePerDay, day) - 1f) * 100f);
        if (percent > 0) parts.Add(label + " +" + percent + " persen");
    }

    private static GameConfig.DifficultySettings Settings
    {
        get
        {
            GameConfig config = GameConfig.Active;
            return config != null && config.difficulty.enabled ? config.difficulty : null;
        }
    }

    private static float Today(Func<GameConfig.DifficultySettings, float> increasePerDay)
    {
        GameConfig.DifficultySettings s = Settings;
        if (s == null) return 1f;

        TimeManager time = TimeManager.Instance;
        return Multiplier(increasePerDay(s), time != null ? time.CurrentDay : 1);
    }
}
