using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Konsumsi oksigen habitat (pemain "bernapas"). Stok HabitatOxygen berkurang pelan selama waktu gameplay
/// berjalan, sehingga Oxygen Generator benar-benar dibutuhkan untuk menjaganya. Berhenti saat
/// TimeManager.IsPaused (misalnya transisi tidur), sama seperti HungerSystem dan SuitSystem.
/// REVISI GDD (disetujui developer 2026-11-16): GDD v1.2 hanya melarang pengurangan pasif untuk Water dan Energy,
/// dan tidak mendefinisikan penyebab oksigen habitat berkurang. Angka laju di bawah adalah USULAN.
/// Berkurang per tick (bukan tiap frame) agar HUD tidak menulis ulang teks tiap frame.
/// Bila stok mencapai 0, event OnHabitatOxygenDepleted dipicu sekali. Game Over (13.2.3) dikerjakan GameOverManager (hitung mundur saat stok 0).
/// Hanya logika; tampilan lewat HudUI yang membaca ResourceManager.
/// Komponen ini dibuat otomatis saat game mulai bila belum ada di scene; boleh juga dipasang manual pada satu GameObject.
/// </summary>
public class HabitatOxygenDrain : MonoBehaviour
{
    public static HabitatOxygenDrain Instance { get; private set; }

    [Header("Konsumsi (USULAN, ubah lewat Inspector setelah playtest)")]
    [Tooltip("Oksigen habitat yang berkurang per detik gameplay. 0,05 = 30 unit per hari (600 detik); stok penuh (100) habis sekitar 33 menit tanpa generator.")]
    [SerializeField, Min(0f)] private float drainPerSecond = 0.05f;
    [Tooltip("Selang detik antar pengurangan. Pengurangan tiap tick = drainPerSecond x tickSeconds.")]
    [SerializeField, Min(0.1f)] private float tickSeconds = 1f;

    private ResourceManager resources;
    private float tickTimer;
    private bool depletedReported;

    /// <summary>Laju konsumsi saat ini (unit per detik), termasuk kenaikan harian.</summary>
    public float DrainPerSecond => drainPerSecond * DailyDifficulty.HabitatOxygen;

    /// <summary>Dipanggil sekali ketika stok oksigen habitat mencapai 0.</summary>
    public event Action OnHabitatOxygenDepleted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterAutoCreate()
    {
        // AfterSceneLoad hanya berjalan sekali per sesi Play. Tanpa pendengar ini, komponen tidak dibuat lagi
        // setelah scene dimuat ulang (tombol Coba Lagi di layar Game Over).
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
        if (FindFirstObjectByType<HabitatOxygenDrain>() != null) return;

        new GameObject("HabitatOxygenDrain").AddComponent<HabitatOxygenDrain>();
    }

    // Menimpa nilai Inspector dengan GameConfig. Tanpa asset config, nilai Inspector tetap dipakai.
    private void ApplyConfig()
    {
        GameConfig config = GameConfig.Active;
        if (config == null) return;

        drainPerSecond = config.habitatOxygen.drainPerSecond;
        tickSeconds = config.habitatOxygen.tickSeconds;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("HabitatOxygenDrain: sudah ada instance lain, objek ini dihapus.", this);
            Destroy(this);
            return;
        }

        Instance = this;
        ApplyConfig();
    }

    private void Start()
    {
        resources = ResourceManager.Instance;
        if (resources == null)
            Debug.LogError("HabitatOxygenDrain: ResourceManager tidak ada di scene.", this);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (resources == null) return;

        TimeManager time = TimeManager.Instance;
        if (time != null && time.IsPaused) return;

        tickTimer += Time.deltaTime;
        if (tickTimer < tickSeconds) return;

        tickTimer -= tickSeconds;

        float current = resources.Get(ResourceType.HabitatOxygen);
        if (current > 0f)
        {
            float amount = Mathf.Min(DrainPerSecond * tickSeconds, current);
            if (amount > 0f) resources.TryConsume(ResourceType.HabitatOxygen, amount);
        }

        if (resources.Get(ResourceType.HabitatOxygen) > 0f)
        {
            depletedReported = false;
            return;
        }

        if (depletedReported) return;

        depletedReported = true;
        Debug.LogWarning("HabitatOxygenDrain: oksigen habitat habis. GameOverManager memulai hitung mundur.");
        OnHabitatOxygenDepleted?.Invoke();
    }
}
