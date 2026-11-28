using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pengaturan audio dan grafik game (USULAN, permintaan developer). Hanya logika dan penyimpanan (PlayerPrefs);
/// tampilannya ada di SettingsPanelUI. Pengaturan dimuat dan diterapkan otomatis sebelum scene pertama dimuat,
/// jadi nilai yang tersimpan berlaku juga di scene game, bukan hanya di Main Menu.
///
/// Audio: Master (diterapkan lewat AudioListener.volume, sudah termasuk Mute), Music dan SFX.
/// Repo belum punya AudioSource/AudioMixer, jadi Music dan SFX hanya disimpan di sini. Saat audio ditambahkan,
/// kalikan volume AudioSource musik dengan GameSettings.MusicVolume dan efek suara dengan GameSettings.SfxVolume
/// (jangan kalikan Master lagi, itu sudah dikerjakan AudioListener).
///
/// Grafik: Resolution, Display Mode, Quality, VSync, dan Frame Rate Limit. Di WebGL hanya Display Mode
/// (fullscreen atau jendela) dan Quality yang berlaku; resolusi, VSync, dan batas FPS tidak dapat diatur dari game.
/// Pada peluncuran pertama (belum ada nilai tersimpan) pengaturan grafik TIDAK diubah: game memakai bawaan
/// Unity/Player Settings sampai pemain mengubahnya.
/// Semua angka bawaan di bawah adalah USULAN.
/// </summary>
public static class GameSettings
{
    // ---------- Bawaan audio (USULAN) ----------
    public const float DefaultMasterVolume = 1f;
    public const float DefaultMusicVolume = 0.8f;
    public const float DefaultSfxVolume = 0.8f;

    // Pilihan batas FPS; -1 = tanpa batas.
    public static readonly int[] FrameRateOptions = { 30, 60, 90, 120, 144, 240, -1 };

    private const string KeyMaster = "mars.audio.master";
    private const string KeyMusic = "mars.audio.music";
    private const string KeySfx = "mars.audio.sfx";
    private const string KeyMute = "mars.audio.mute";
    private const string KeyWidth = "mars.gfx.width";
    private const string KeyHeight = "mars.gfx.height";
    private const string KeyMode = "mars.gfx.mode";
    private const string KeyQuality = "mars.gfx.quality";
    private const string KeyVSync = "mars.gfx.vsync";
    private const string KeyFps = "mars.gfx.fps";

    private static bool initialized;
    private static List<Vector2Int> resolutions = new List<Vector2Int>();
    private static List<FullScreenMode> displayModes = new List<FullScreenMode>();

    // Nilai awal proyek (diambil sebelum pengaturan tersimpan diterapkan), dipakai tombol Reset.
    private static int defaultQuality;
    private static bool defaultVSync;
    private static int defaultFrameRateIndex;

    /// <summary>Dipanggil setiap ada pengaturan yang berubah.</summary>
    public static event Action Changed;

    // ---------- Audio ----------
    public static float MasterVolume { get; private set; } = DefaultMasterVolume;
    public static float MusicVolume { get; private set; } = DefaultMusicVolume;
    public static float SfxVolume { get; private set; } = DefaultSfxVolume;
    public static bool Muted { get; private set; }

    // ---------- Grafik ----------
    public static IReadOnlyList<Vector2Int> Resolutions { get { EnsureInitialized(); return resolutions; } }
    public static IReadOnlyList<FullScreenMode> DisplayModes { get { EnsureInitialized(); return displayModes; } }
    public static int ResolutionIndex { get; private set; }
    public static int DisplayModeIndex { get; private set; }
    public static int QualityIndex { get; private set; }
    public static bool VSync { get; private set; }
    public static int FrameRateIndex { get; private set; }

    /// <summary>Nama level kualitas dari Project Settings > Quality.</summary>
    public static string[] QualityNames { get { return QualitySettings.names; } }

    /// <summary>False di WebGL: resolusi, VSync, dan batas FPS tidak dapat diatur dari game.</summary>
    public static bool SupportsDesktopGraphics { get { return Application.platform != RuntimePlatform.WebGLPlayer; } }

    // ---------- Inisialisasi ----------

    // Mengatur ulang status statis saat Play Mode dimulai (aman bila Enter Play Mode tanpa domain reload).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        initialized = false;
        Changed = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInitialize()
    {
        EnsureInitialized();
    }

    /// <summary>Memuat dan menerapkan pengaturan tersimpan. Aman dipanggil berulang kali.</summary>
    public static void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        defaultQuality = QualitySettings.GetQualityLevel();
        defaultVSync = QualitySettings.vSyncCount > 0;
        defaultFrameRateIndex = FindFrameRateIndex(Application.targetFrameRate);

        BuildResolutionList();
        BuildDisplayModeList();

        MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMaster, DefaultMasterVolume));
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusic, DefaultMusicVolume));
        SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfx, DefaultSfxVolume));
        Muted = PlayerPrefs.GetInt(KeyMute, 0) == 1;
        ApplyAudio();

        // Nilai awal grafik = keadaan saat ini; bila ada nilai tersimpan, timpa lalu terapkan.
        QualityIndex = Mathf.Clamp(defaultQuality, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
        VSync = defaultVSync;
        FrameRateIndex = defaultFrameRateIndex;
        ResolutionIndex = FindResolutionIndex(new Vector2Int(Screen.width, Screen.height));
        DisplayModeIndex = FindDisplayModeIndex(Screen.fullScreenMode);

        if (PlayerPrefs.HasKey(KeyMode))
        {
            Vector2Int saved = new Vector2Int(
                PlayerPrefs.GetInt(KeyWidth, Screen.width),
                PlayerPrefs.GetInt(KeyHeight, Screen.height));
            ResolutionIndex = FindResolutionIndex(saved);
            DisplayModeIndex = FindDisplayModeIndex((FullScreenMode)PlayerPrefs.GetInt(KeyMode, (int)Screen.fullScreenMode));
            QualityIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyQuality, QualityIndex), 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            VSync = PlayerPrefs.GetInt(KeyVSync, VSync ? 1 : 0) == 1;
            FrameRateIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyFps, FrameRateIndex), 0, FrameRateOptions.Length - 1);
            ApplyGraphics();
        }
    }

    // ---------- Setter audio ----------

    public static void SetMasterVolume(float value) { EnsureInitialized(); MasterVolume = Mathf.Clamp01(value); ApplyAudio(); PersistAudio(); }
    public static void SetMusicVolume(float value) { EnsureInitialized(); MusicVolume = Mathf.Clamp01(value); PersistAudio(); }
    public static void SetSfxVolume(float value) { EnsureInitialized(); SfxVolume = Mathf.Clamp01(value); PersistAudio(); }
    public static void SetMuted(bool muted) { EnsureInitialized(); Muted = muted; ApplyAudio(); PersistAudio(); }

    public static void ResetAudio()
    {
        EnsureInitialized();
        MasterVolume = DefaultMasterVolume;
        MusicVolume = DefaultMusicVolume;
        SfxVolume = DefaultSfxVolume;
        Muted = false;
        ApplyAudio();
        PersistAudio();
    }

    // ---------- Setter grafik ----------

    public static void SetResolutionIndex(int index)
    {
        EnsureInitialized();
        ResolutionIndex = Mathf.Clamp(index, 0, resolutions.Count - 1);
        ApplyDisplay();
        PersistGraphics();
    }

    public static void SetDisplayModeIndex(int index)
    {
        EnsureInitialized();
        DisplayModeIndex = Mathf.Clamp(index, 0, displayModes.Count - 1);
        ApplyDisplay();
        PersistGraphics();
    }

    public static void SetQualityIndex(int index)
    {
        EnsureInitialized();
        QualityIndex = Mathf.Clamp(index, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
        ApplyQuality();
        PersistGraphics();
    }

    public static void SetVSync(bool on)
    {
        EnsureInitialized();
        VSync = on;
        ApplyVSync();
        PersistGraphics();
    }

    public static void SetFrameRateIndex(int index)
    {
        EnsureInitialized();
        FrameRateIndex = Mathf.Clamp(index, 0, FrameRateOptions.Length - 1);
        ApplyFrameRate();
        PersistGraphics();
    }

    public static void ResetGraphics()
    {
        EnsureInitialized();
        QualityIndex = defaultQuality;
        VSync = defaultVSync;
        FrameRateIndex = defaultFrameRateIndex;
        ResolutionIndex = resolutions.Count - 1;                     // resolusi terbesar yang tersedia
        DisplayModeIndex = FindDisplayModeIndex(FullScreenMode.FullScreenWindow);
        ApplyGraphics();
        PersistGraphics();
    }

    /// <summary>Menulis semua pengaturan ke disk. Dipanggil saat pemain menutup menu pengaturan.</summary>
    public static void Save()
    {
        PlayerPrefs.Save();
    }

    // ---------- Label untuk tampilan ----------

    public static string ResolutionLabel(int index)
    {
        Vector2Int r = Resolutions[Mathf.Clamp(index, 0, resolutions.Count - 1)];
        return r.x + " x " + r.y;
    }

    public static string DisplayModeLabel(int index)
    {
        switch (DisplayModes[Mathf.Clamp(index, 0, displayModes.Count - 1)])
        {
            case FullScreenMode.ExclusiveFullScreen: return "Exclusive Fullscreen";
            case FullScreenMode.Windowed: return "Windowed";
            default: return SupportsDesktopGraphics ? "Borderless Fullscreen" : "Fullscreen";
        }
    }

    public static string FrameRateLabel(int index)
    {
        int fps = FrameRateOptions[Mathf.Clamp(index, 0, FrameRateOptions.Length - 1)];
        return fps < 0 ? "Unlimited" : fps + " FPS";
    }

    // ---------- Penerapan ----------

    private static void ApplyAudio()
    {
        AudioListener.volume = Muted ? 0f : MasterVolume;
    }

    private static void ApplyGraphics()
    {
        ApplyQuality();
        ApplyDisplay();
        ApplyFrameRate();
    }

    // SetQualityLevel mengembalikan VSync ke nilai level itu, jadi VSync pilihan pemain diterapkan ulang sesudahnya.
    private static void ApplyQuality()
    {
        QualitySettings.SetQualityLevel(QualityIndex, true);
        if (SupportsDesktopGraphics) ApplyVSync();
    }

    private static void ApplyVSync()
    {
        if (!SupportsDesktopGraphics) return;
        QualitySettings.vSyncCount = VSync ? 1 : 0;
    }

    private static void ApplyFrameRate()
    {
        if (!SupportsDesktopGraphics) return;
        Application.targetFrameRate = FrameRateOptions[FrameRateIndex];
    }

    private static void ApplyDisplay()
    {
        FullScreenMode mode = displayModes[DisplayModeIndex];

        if (!SupportsDesktopGraphics)
        {
            Screen.fullScreen = mode != FullScreenMode.Windowed;
            return;
        }

        Vector2Int r = resolutions[ResolutionIndex];
        Screen.SetResolution(r.x, r.y, mode);
    }

    // ---------- Penyimpanan ----------

    private static void PersistAudio()
    {
        PlayerPrefs.SetFloat(KeyMaster, MasterVolume);
        PlayerPrefs.SetFloat(KeyMusic, MusicVolume);
        PlayerPrefs.SetFloat(KeySfx, SfxVolume);
        PlayerPrefs.SetInt(KeyMute, Muted ? 1 : 0);
        Changed?.Invoke();
    }

    private static void PersistGraphics()
    {
        Vector2Int r = resolutions[ResolutionIndex];
        PlayerPrefs.SetInt(KeyWidth, r.x);
        PlayerPrefs.SetInt(KeyHeight, r.y);
        PlayerPrefs.SetInt(KeyMode, (int)displayModes[DisplayModeIndex]);
        PlayerPrefs.SetInt(KeyQuality, QualityIndex);
        PlayerPrefs.SetInt(KeyVSync, VSync ? 1 : 0);
        PlayerPrefs.SetInt(KeyFps, FrameRateIndex);
        Changed?.Invoke();
    }

    // ---------- Daftar pilihan ----------

    private static void BuildResolutionList()
    {
        resolutions = new List<Vector2Int>();

        foreach (Resolution r in Screen.resolutions)
        {
            Vector2Int v = new Vector2Int(r.width, r.height);
            if (!resolutions.Contains(v)) resolutions.Add(v);
        }

        // Ukuran jendela saat ini selalu menjadi pilihan agar tidak ada nilai yang "hilang".
        Vector2Int current = new Vector2Int(Screen.width, Screen.height);
        if (!resolutions.Contains(current)) resolutions.Add(current);

        resolutions.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
    }

    private static void BuildDisplayModeList()
    {
        displayModes = new List<FullScreenMode> { FullScreenMode.FullScreenWindow };

        bool windows = Application.platform == RuntimePlatform.WindowsPlayer
                       || Application.platform == RuntimePlatform.WindowsEditor;
        if (windows) displayModes.Add(FullScreenMode.ExclusiveFullScreen);

        displayModes.Add(FullScreenMode.Windowed);
    }

    private static int FindResolutionIndex(Vector2Int target)
    {
        int best = 0;
        long bestDistance = long.MaxValue;
        for (int i = 0; i < resolutions.Count; i++)
        {
            long dx = resolutions[i].x - target.x;
            long dy = resolutions[i].y - target.y;
            long distance = dx * dx + dy * dy;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }
        return best;
    }

    private static int FindDisplayModeIndex(FullScreenMode mode)
    {
        int index = displayModes.IndexOf(mode);
        return index >= 0 ? index : 0;
    }

    private static int FindFrameRateIndex(int fps)
    {
        for (int i = 0; i < FrameRateOptions.Length; i++)
            if (FrameRateOptions[i] == fps) return i;
        return FrameRateOptions.Length - 1; // tidak cocok: anggap tanpa batas
    }
}
