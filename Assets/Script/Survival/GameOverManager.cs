using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Penyebab Game Over (GDD 6.3).</summary>
public enum GameOverReason
{
    /// <summary>HP pemain habis (HealthSystem.OnDied), akibat kelaparan.</summary>
    Starvation,

    /// <summary>Oksigen suit habis saat di Outdoor dan pemain gagal kembali sebelum hitung mundur darurat selesai.</summary>
    SuitOxygen,

    /// <summary>Oksigen habitat 0 terlalu lama (hitung mundur darurat habis).</summary>
    HabitatOxygen
}

/// <summary>
/// Logika Game Over dan status kritis (GDD 6.3, 8, 9). Hanya logika; tampilan ada di CriticalScreenEffectUI
/// (layar berdetak + gradasi merah + banner hitung mundur) dan GameOverUI (layar Game Over).
///
/// Penyebab Game Over:
/// 1. HP habis (HealthSystem.OnDied). HungerSystem.OnStarvationFailure TIDAK dipakai: HP 0 sudah mewakili kelaparan
///    (batas 60 detik kenyang 0 tercapai sedikit sebelum HP penuh habis, sekitar 67 detik).
/// 2. Oksigen suit 0 saat suit dikenakan DAN pemain di Outdoor: hitung mundur darurat (suitEmergencySeconds).
///    Kembali ke dalam habitat, mengisi tabung, atau (di dalam) melepas suit membatalkan hitungan.
/// 3. Oksigen habitat 0: hitung mundur darurat (habitatOxygenEmergencySeconds). Stok di atas 0 membatalkan hitungan.
/// Hitung mundur ikut jeda TimeManager.IsPaused (minigame, transisi tidur). Saat hitung mundur mulai, TARS memperingatkan
/// (prioritas Critical) bila TARSSystem ada. Semua angka adalah USULAN, ubah lewat Inspector setelah playtest.
///
/// Status kritis (Severity) dipakai efek layar: ada resource di bawah criticalFraction (Water, Energy, oksigen habitat,
/// oksigen suit saat dikenakan, kenyang di bawah ambang bahaya HungerSystem; stok Food hanya bila
/// flashOnLowFoodStorage aktif) = ringan;
/// HP rendah atau kelaparan = berat; hitung mundur darurat = paling berat dan makin cepat mendekati nol.
///
/// Saat Game Over: TimeManager.ExternalPause aktif, gerak Player dikunci, Time.timeScale = 0. Retry() memuat ulang scene
/// (semua stok kembali ke nilai awal Inspector; belum ada SaveSystem).
/// Komponen ini dibuat otomatis (bersama dua komponen UI-nya) setiap scene dimuat bila belum ada, mirip HabitatOxygenDrain.
/// </summary>
public class GameOverManager : MonoBehaviour
{
    public static GameOverManager Instance { get; private set; }

    [Header("Hitung mundur darurat (USULAN, ubah lewat Inspector setelah playtest)")]
    [Tooltip("Detik untuk kembali ke habitat setelah oksigen suit habis di Outdoor.")]
    [SerializeField, Min(1f)] private float suitEmergencySeconds = 15f;
    [Tooltip("Detik untuk memulihkan oksigen habitat setelah stoknya 0 (Oxygen Generator butuh Water dan Energy).")]
    [SerializeField, Min(1f)] private float habitatOxygenEmergencySeconds = 30f;

    [Header("Ambang kritis untuk layar berdetak (USULAN)")]
    [Tooltip("Resource di bawah proporsi ini dari kapasitas dianggap kritis (0,1 = 10 persen, sama dengan peringatan merah TARS).")]
    [SerializeField, Range(0f, 1f)] private float criticalFraction = 0.1f;
    [Tooltip("HP di bawah proporsi ini membuat layar berdetak lebih berat.")]
    [SerializeField, Range(0f, 1f)] private float healthCriticalFraction = 0.3f;
    [Tooltip("Layar ikut berdetak merah saat stok Food di storage kritis. Tidak mengurangi HP.")]
    [SerializeField] private bool flashOnLowFoodStorage = false;

    [Header("TARS")]
    [Tooltip("TARS memperingatkan saat hitung mundur darurat mulai (bila TARSSystem ada di scene).")]
    [SerializeField] private bool announceByTars = true;

    private ResourceManager resources;
    private SuitSystem suit;
    private HungerSystem hunger;
    private HealthSystem health;

    private float suitTimer;
    private float habitatTimer;
    private bool suitEmergencyActive;
    private bool habitatEmergencyActive;
    private float emergencyGrace; // total detik hitung mundur yang sedang ditampilkan (untuk menghitung urgensi)

    // ---------- Status untuk tampilan ----------

    public bool IsGameOver { get; private set; }
    public GameOverReason Reason { get; private set; }

    /// <summary>0 = aman; sekitar 0,45 = ada resource kritis; 0,75 sampai 1 = darurat. Dipakai efek layar.</summary>
    public float Severity { get; private set; }

    /// <summary>True bila ada kondisi darurat yang perlu banner (suit habis di luar, oksigen habitat 0, kelaparan).</summary>
    public bool HasEmergency { get; private set; }

    public string EmergencyTitle { get; private set; } = "";
    public string EmergencyHint { get; private set; } = "";

    /// <summary>Sisa detik hitung mundur darurat; -1 bila darurat tanpa hitung mundur (kelaparan).</summary>
    public float EmergencySecondsLeft { get; private set; } = -1f;

    /// <summary>Dipanggil sekali saat Game Over.</summary>
    public event Action<GameOverReason> OnGameOver;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterAutoCreate()
    {
        // AfterSceneLoad hanya berjalan sekali per sesi Play; pendengar ini membuat komponen lagi setelah Coba Lagi.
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
        if (ResourceManager.Instance == null) return;
        if (FindFirstObjectByType<GameOverManager>() != null) return;

        GameObject go = new GameObject("GameOverManager");
        go.AddComponent<GameOverManager>();
        go.AddComponent<CriticalScreenEffectUI>();
        go.AddComponent<GameOverUI>();
    }

    // Menimpa nilai Inspector dengan GameConfig. Tanpa asset config, nilai Inspector tetap dipakai.
    private void ApplyConfig()
    {
        GameConfig config = GameConfig.Active;
        if (config == null) return;

        suitEmergencySeconds = config.gameOver.suitEmergencySeconds;
        habitatOxygenEmergencySeconds = config.gameOver.habitatOxygenEmergencySeconds;
        healthCriticalFraction = config.gameOver.healthCriticalFraction;
        announceByTars = config.gameOver.announceByTars;
        flashOnLowFoodStorage = config.gameOver.flashOnLowFoodStorage;
        criticalFraction = config.warnings.dangerFraction;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("GameOverManager: sudah ada instance lain, objek ini dihapus.", this);
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ApplyConfig();
    }

    private void Start()
    {
        resources = ResourceManager.Instance;
        suit = SuitSystem.Instance;
        hunger = HungerSystem.Instance;
        health = HealthSystem.Instance;

        if (resources == null)
            Debug.LogError("GameOverManager: ResourceManager tidak ada di scene.", this);
        if (health != null) health.OnDied += HandleHealthDied;
        else Debug.LogWarning("GameOverManager: HealthSystem tidak ada; Game Over kelaparan tidak aktif. Jalankan menu Mars > Setup Health and HP HUD.", this);
    }

    private void OnDestroy()
    {
        if (health != null) health.OnDied -= HandleHealthDied;
        if (IsGameOver) Time.timeScale = 1f; // jangan tinggalkan game membeku bila objek ini hilang
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (IsGameOver || resources == null) return;

        TimeManager time = TimeManager.Instance;
        bool paused = time != null && time.IsPaused;
        float dt = Time.deltaTime;

        bool suitEmpty = suit != null && suit.IsEquipped && suit.IsOutdoors &&
                         resources.Get(ResourceType.SuitOxygen) <= 0f;
        bool habitatEmpty = resources.Get(ResourceType.HabitatOxygen) <= 0f;
        bool starving = hunger != null && hunger.IsStarving && health != null && !health.IsDead;

        // Hitungan berhenti saat jeda, dan mulai dari awal bila kondisinya pulih (fair: pemain tidak dihukum dua kali).
        suitTimer = suitEmpty ? (paused ? suitTimer : suitTimer + dt) : 0f;
        habitatTimer = habitatEmpty ? (paused ? habitatTimer : habitatTimer + dt) : 0f;

        if (suitEmpty && !suitEmergencyActive) AnnounceSuitEmergency();
        if (habitatEmpty && !habitatEmergencyActive) AnnounceHabitatEmergency();
        suitEmergencyActive = suitEmpty;
        habitatEmergencyActive = habitatEmpty;

        if (suitEmpty && suitTimer >= suitEmergencySeconds)
        {
            TriggerGameOver(GameOverReason.SuitOxygen);
            return;
        }

        if (habitatEmpty && habitatTimer >= habitatOxygenEmergencySeconds)
        {
            TriggerGameOver(GameOverReason.HabitatOxygen);
            return;
        }

        UpdateEmergencyState(suitEmpty, habitatEmpty, starving);
        UpdateSeverity(starving);
    }

    private void UpdateEmergencyState(bool suitEmpty, bool habitatEmpty, bool starving)
    {
        float suitLeft = suitEmpty ? Mathf.Max(0f, suitEmergencySeconds - suitTimer) : float.MaxValue;
        float habitatLeft = habitatEmpty ? Mathf.Max(0f, habitatOxygenEmergencySeconds - habitatTimer) : float.MaxValue;

        HasEmergency = suitEmpty || habitatEmpty || starving;
        EmergencySecondsLeft = -1f;
        emergencyGrace = 0f;

        if (suitEmpty && suitLeft <= habitatLeft)
        {
            EmergencyTitle = "OKSIGEN SUIT HABIS";
            EmergencyHint = "Kembali ke habitat sekarang!";
            EmergencySecondsLeft = suitLeft;
            emergencyGrace = suitEmergencySeconds;
        }
        else if (habitatEmpty)
        {
            EmergencyTitle = "OKSIGEN HABITAT HABIS";
            EmergencyHint = "Pulihkan Oxygen Generator: butuh Water dan Energy.";
            EmergencySecondsLeft = habitatLeft;
            emergencyGrace = habitatOxygenEmergencySeconds;
        }
        else if (starving)
        {
            EmergencyTitle = "KELAPARAN";
            EmergencyHint = "HP terus berkurang. Makan kentang sekarang!";
        }
        else
        {
            EmergencyTitle = "";
            EmergencyHint = "";
        }
    }

    private void UpdateSeverity(bool starving)
    {
        float severity = 0f;

        if (AnyResourceCritical()) severity = 0.45f;
        if (health != null && !health.IsDead && health.Fraction <= healthCriticalFraction) severity = Mathf.Max(severity, 0.75f);
        if (starving) severity = Mathf.Max(severity, 0.85f);

        // Hitung mundur: makin dekat nol, makin berat dan cepat debarannya.
        if (EmergencySecondsLeft >= 0f && emergencyGrace > 0f)
        {
            float urgency = 1f - Mathf.Clamp01(EmergencySecondsLeft / emergencyGrace);
            severity = Mathf.Max(severity, 0.75f + 0.25f * urgency);
        }

        Severity = severity;
    }

    private bool AnyResourceCritical()
    {
        if (IsLow(ResourceType.Water) || IsLow(ResourceType.Energy) || IsLow(ResourceType.HabitatOxygen)) return true;

        // Food hanya stok kentang di storage, bukan kondisi pemain (kenyang dicek di bawah).
        if (flashOnLowFoodStorage && IsLow(ResourceType.Food)) return true;

        if (suit != null && suit.IsEquipped && IsLow(ResourceType.SuitOxygen)) return true;

        return hunger != null && hunger.Fraction <= hunger.DangerFraction;
    }

    private bool IsLow(ResourceType type)
    {
        float max = resources.GetMax(type);
        return max > 0f && resources.Get(type) / max <= criticalFraction;
    }

    private void HandleHealthDied()
    {
        TriggerGameOver(GameOverReason.Starvation);
    }

    // ---------- Peringatan TARS ----------

    private void AnnounceSuitEmergency()
    {
        TARSSystem tars = TARSSystem.Instance;
        if (!announceByTars || tars == null) return;

        tars.Announce("gameover:suit", TARSSystem.Priority.Critical,
            () => new[]
            {
                "Oksigen suit habis. Kembali ke habitat dalam " +
                Mathf.CeilToInt(Mathf.Max(0f, suitEmergencySeconds - suitTimer)) + " detik."
            },
            () => !IsGameOver && suitEmergencyActive);
    }

    private void AnnounceHabitatEmergency()
    {
        TARSSystem tars = TARSSystem.Instance;
        if (!announceByTars || tars == null) return;

        tars.Announce("gameover:habitat", TARSSystem.Priority.Critical,
            () => new[]
            {
                "Oksigen habitat habis. Pulihkan Oxygen Generator dalam " +
                Mathf.CeilToInt(Mathf.Max(0f, habitatOxygenEmergencySeconds - habitatTimer)) +
                " detik. Mesin butuh Water dan Energy."
            },
            () => !IsGameOver && habitatEmergencyActive);
    }

    // ---------- Game Over ----------

    /// <summary>Memicu Game Over. Tidak melakukan apa pun bila sudah Game Over.</summary>
    public void TriggerGameOver(GameOverReason reason)
    {
        if (IsGameOver) return;

        IsGameOver = true;
        Reason = reason;
        Severity = 0f;
        HasEmergency = false;

        TimeManager time = TimeManager.Instance;
        if (time != null) time.ExternalPause = true;

        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player != null) player.MovementEnabled = false;

        Time.timeScale = 0f;

        Debug.LogWarning("GameOverManager: Game Over (" + reason + ").");
        OnGameOver?.Invoke(reason);
    }

    /// <summary>Memuat ulang scene aktif. Semua stok dan status kembali ke nilai awal (SaveSystem belum ada).</summary>
    public void Retry()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    [ContextMenu("Debug: Game Over kelaparan")]
    private void DebugStarvation() => TriggerGameOver(GameOverReason.Starvation);

    [ContextMenu("Debug: Game Over oksigen suit")]
    private void DebugSuit() => TriggerGameOver(GameOverReason.SuitOxygen);

    [ContextMenu("Debug: Game Over oksigen habitat")]
    private void DebugHabitat() => TriggerGameOver(GameOverReason.HabitatOxygen);
}
