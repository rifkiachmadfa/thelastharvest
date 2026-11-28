using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pusat konfigurasi audio: SATU asset berisi semua musik, ambience, footstep per permukaan tile, efek suara
/// interaksi, dialog, dan peringatan. Asset-nya ada di Assets/Resources/AudioConfig.asset
/// (buat lewat menu Mars > Audio > Create Audio Config). Mengatur ulang volume, klip, pitch, dan jarak dengar
/// cukup dari Inspector asset ini; tidak ada angka audio yang tersebar di skrip lain.
///
/// Volume akhir = volume slot x pengali di sini x pengaturan pemain (GameSettings.MusicVolume / SfxVolume).
/// Master dan Mute sudah ditangani GameSettings lewat AudioListener, jadi tidak dikalikan lagi.
/// Tanpa asset ini game tetap berjalan, hanya tanpa suara dari sistem baru ini.
/// Semua angka bawaan adalah USULAN sampai diputuskan lewat playtest.
/// </summary>
[CreateAssetMenu(fileName = "AudioConfig", menuName = "Mars/Audio Config")]
public class AudioConfig : ScriptableObject
{
    public const string ResourceName = "AudioConfig";

    private static AudioConfig active;
    private static bool searched;

    /// <summary>Config yang dipakai game, atau null bila asset tidak ada.</summary>
    public static AudioConfig Active
    {
        get
        {
            if (active != null || searched) return active;

            searched = true;
            active = Resources.Load<AudioConfig>(ResourceName);

            if (active == null)
                Debug.LogWarning("AudioConfig: Assets/Resources/AudioConfig.asset tidak ditemukan. Jalankan menu Mars > Audio > Create Audio Config. Game berjalan tanpa audio baru.");

            return active;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        active = null;
        searched = false;
    }

    // ================= Definisi bagian =================

    [Serializable]
    public class GeneralSettings
    {
        [Tooltip("Jumlah suara efek yang boleh berbunyi bersamaan. Bila penuh, suara tertua diganti.")]
        [Min(4)] public int sfxVoices = 16;

        [Header("Pengali volume (di atas pengaturan pemain)")]
        [Range(0f, 2f)] public float sfxVolume = 1f;
        [Range(0f, 2f)] public float musicVolume = 1f;
        [Range(0f, 2f)] public float ambienceVolume = 1f;

        [Header("Suara dari posisi objek")]
        [Tooltip("Dalam jarak ini dari pemain suara selalu penuh. Di luarnya makin pelan sampai Max Distance slot.")]
        [Min(0f)] public float minDistance = 2f;

        [Header("Musik turun saat dialog")]
        public bool duckMusicDuringDialogue = true;
        [Tooltip("Volume musik selama dialog terbuka sebagai proporsi volume normal.")]
        [Range(0f, 1f)] public float duckMusicTo = 0.45f;
        [Min(0.01f)] public float duckFadeSeconds = 0.25f;

        [Header("Peringatan resource")]
        [Tooltip("Bunyi saat Food, Water, Oxygen, atau Energy turun melewati batas menipis dan kritis (batasnya dari GameConfig > Warnings).")]
        public bool resourceAlerts = true;

        [Header("Debug")]
        [Tooltip("Catat di Console setiap kali suara diminta tetapi slotnya belum diisi klip.")]
        public bool logMissingClips = false;
    }

    [Serializable]
    public class LoopTrack
    {
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.6f;
        [Tooltip("Lama pergantian halus (crossfade) saat masuk dan keluar (detik).")]
        [Min(0f)] public float fadeSeconds = 1.5f;
        [Tooltip("Matikan untuk stinger sekali main (Game Over, Victory).")]
        public bool loop = true;
    }

    [Serializable]
    public class MusicEntry
    {
        public string label;
        public MusicId id;
        public LoopTrack track = new LoopTrack();
    }

    [Serializable]
    public class AmbienceEntry
    {
        public string label;
        public AmbienceId id;
        public LoopTrack track = new LoopTrack();
    }

    [Serializable]
    public class SceneAudio
    {
        [Tooltip("Nama scene persis seperti di Build Settings.")]
        public string sceneName;
        public MusicId music;
        [Tooltip("Ambience awal. Di scene game, ambience otomatis berganti Habitat/Outdoor mengikuti posisi pemain.")]
        public AmbienceId ambience;

        public SceneAudio() { }

        public SceneAudio(string sceneName, MusicId music, AmbienceId ambience)
        {
            this.sceneName = sceneName;
            this.music = music;
            this.ambience = ambience;
        }
    }

    [Serializable]
    public class SurfaceSound
    {
        public string label;

        [Tooltip("Nama GameObject Tilemap persis seperti di Hierarchy (huruf besar/kecil diabaikan). " +
                 "Bila beberapa Tilemap menutupi titik yang sama, yang Sorting Order TilemapRenderer-nya paling tinggi yang dipakai.")]
        public string tilemapName;

        [Tooltip("Awalan nama file untuk Auto-Assign: footstep_<awalan>_01.wav, footstep_<awalan>_02.wav, ...")]
        public string clipPrefix;

        public SoundCue steps = new SoundCue();

        public SurfaceSound() { }

        public SurfaceSound(string label, string tilemapName, string clipPrefix, float volume)
        {
            this.label = label;
            this.tilemapName = tilemapName;
            this.clipPrefix = clipPrefix;
            steps.volume = volume;
            steps.pitchMin = 0.92f;
            steps.pitchMax = 1.08f;
        }
    }

    [Serializable]
    public class FootstepSettings
    {
        public bool enabled = true;

        [Tooltip("Satu daftar per jenis tanah. Tambah baris baru untuk Tilemap lain.")]
        public List<SurfaceSound> surfaces = new List<SurfaceSound>
        {
            new SurfaceSound("Lantai habitat (Tilemap Ground)", "Ground", "ground", 0.7f),
            new SurfaceSound("Tanah Mars (Tilemap tanwah MARSH)", "tanwah MARSH", "marsh", 0.7f)
        };

        [Tooltip("Dipakai bila pemain tidak berdiri di atas Tilemap mana pun dalam daftar. Awalan file: footstep_default.")]
        public SoundCue fallback = new SoundCue { volume = 0.6f, pitchMin = 0.92f, pitchMax = 1.08f };

        [Tooltip("Lapisan tambahan saat suit dikenakan (bunyi sepatu astronaut). Awalan file: footstep_suit.")]
        public SoundCue suitLayer = new SoundCue { volume = 0.4f, pitchMin = 0.95f, pitchMax = 1.05f };

        [Tooltip("Jarak tempuh pemain (unit dunia) per satu langkah. Makin kecil makin cepat bunyinya.")]
        [Min(0.1f)] public float strideDistance = 1.6f;

        [Tooltip("Titik 'kaki' relatif terhadap pusat pemain, dipakai untuk membaca tile. Pilih objek Player di Scene untuk melihat titiknya (gizmo kuning).")]
        public Vector2 feetOffset = new Vector2(0f, -0.3f);

        [Tooltip("Langkah pertama berbunyi setelah menempuh proporsi stride ini (0 = langsung, 1 = satu stride penuh).")]
        [Range(0f, 1f)] public float firstStepFraction = 0.6f;

        [Range(0f, 1f)] public float volumeMultiplier = 1f;
    }

    [Serializable]
    public class DialogueSettings
    {
        [Tooltip("Pembicara yang memakai suara Dialogue_Tars_*. Pembicara lain memakai Dialogue_*.")]
        public string[] tarsSpeakerNames = { "TARS" };

        [Tooltip("Bunyi 'blip' singkat berulang selama baris dialog tampil, seperti suara bicara.")]
        public bool blipEnabled = true;
        [Min(0.02f)] public float blipIntervalSeconds = 0.07f;
        [Tooltip("Lama blip per huruf pada baris dialog.")]
        [Min(0f)] public float blipSecondsPerChar = 0.025f;
        [Min(0f)] public float blipMinSeconds = 0.25f;
        [Min(0.1f)] public float blipMaxSeconds = 1.2f;
    }

    [Serializable]
    public class SfxEntry
    {
        // Field pertama (string) dipakai Unity sebagai nama baris di Inspector.
        public string label;
        public SfxId id;
        public SoundCue cue = new SoundCue();
    }

    // ================= Isi config =================

    [Header("Umum")]
    public GeneralSettings general = new GeneralSettings();

    [Header("Musik dan ambience")]
    public List<MusicEntry> music = new List<MusicEntry>
    {
        new MusicEntry { label = "Main Menu", id = MusicId.MainMenu, track = new LoopTrack { volume = 0.6f } },
        new MusicEntry { label = "Gameplay", id = MusicId.Gameplay, track = new LoopTrack { volume = 0.5f } },
        new MusicEntry { label = "Game Over", id = MusicId.Game_Over, track = new LoopTrack { volume = 0.7f, fadeSeconds = 0.5f, loop = false } },
        new MusicEntry { label = "Victory", id = MusicId.Victory, track = new LoopTrack { volume = 0.7f, fadeSeconds = 0.5f, loop = false } }
    };

    public List<AmbienceEntry> ambience = new List<AmbienceEntry>
    {
        new AmbienceEntry { label = "Habitat (dengung mesin)", id = AmbienceId.Habitat, track = new LoopTrack { volume = 0.35f } },
        new AmbienceEntry { label = "Outdoor (angin Mars)", id = AmbienceId.Outdoor, track = new LoopTrack { volume = 0.5f } }
    };

    [Tooltip("Musik dan ambience yang dimulai saat sebuah scene dimuat. Scene yang tidak terdaftar tidak mengubah audio.")]
    public List<SceneAudio> scenes = new List<SceneAudio>
    {
        new SceneAudio("MainMenu", MusicId.MainMenu, AmbienceId.None),
        new SceneAudio("SampleScene", MusicId.Gameplay, AmbienceId.Habitat)
    };

    [Header("Langkah kaki")]
    public FootstepSettings footsteps = new FootstepSettings();

    [Header("Dialog")]
    public DialogueSettings dialogue = new DialogueSettings();

    [Header("Efek suara (semua interaksi)")]
    public List<SfxEntry> sfx = new List<SfxEntry>();

    // ================= Pencarian =================

    private Dictionary<SfxId, SfxEntry> sfxLookup;

    private void OnEnable() => sfxLookup = null;

    /// <summary>Slot SFX untuk satu ID, atau null bila belum ada.</summary>
    public SoundCue GetSfx(SfxId id)
    {
        if (sfxLookup == null)
        {
            sfxLookup = new Dictionary<SfxId, SfxEntry>();
            foreach (SfxEntry entry in sfx)
                if (entry != null && !sfxLookup.ContainsKey(entry.id)) sfxLookup.Add(entry.id, entry);
        }

        SfxEntry found;
        return sfxLookup.TryGetValue(id, out found) ? found.cue : null;
    }

    public MusicEntry GetMusic(MusicId id)
    {
        foreach (MusicEntry entry in music)
            if (entry != null && entry.id == id) return entry;
        return null;
    }

    public AmbienceEntry GetAmbience(AmbienceId id)
    {
        foreach (AmbienceEntry entry in ambience)
            if (entry != null && entry.id == id) return entry;
        return null;
    }

    public SceneAudio GetScene(string sceneName)
    {
        foreach (SceneAudio entry in scenes)
            if (entry != null && string.Equals(entry.sceneName, sceneName, StringComparison.OrdinalIgnoreCase)) return entry;
        return null;
    }

    // ================= Slot bawaan =================

    /// <summary>
    /// Menambahkan slot untuk setiap SfxId yang belum ada (dengan volume, pitch, jeda, dan jarak bawaan),
    /// dan mengurutkan sesuai urutan enum. Klip yang sudah diisi tidak disentuh. Mengembalikan jumlah slot baru.
    /// </summary>
    public int EnsureAllSlots()
    {
        var existing = new Dictionary<SfxId, SfxEntry>();
        foreach (SfxEntry entry in sfx)
            if (entry != null && !existing.ContainsKey(entry.id)) existing.Add(entry.id, entry);

        int added = 0;
        var ordered = new List<SfxEntry>();
        foreach (SfxId id in Enum.GetValues(typeof(SfxId)))
        {
            SfxEntry entry;
            if (!existing.TryGetValue(id, out entry))
            {
                entry = new SfxEntry { id = id, cue = DefaultCue(id) };
                added++;
            }

            entry.label = id.ToString();
            ordered.Add(entry);
        }

        sfx = ordered;
        sfxLookup = null;
        return added;
    }

    private static SoundCue Cue(float volume = 1f, float pitchMin = 1f, float pitchMax = 1f,
        float cooldown = 0f, bool loop = false, float maxDistance = 0f)
    {
        return new SoundCue
        {
            volume = volume,
            pitchMin = pitchMin,
            pitchMax = pitchMax,
            cooldown = cooldown,
            loop = loop,
            maxDistance = maxDistance
        };
    }

    private static SoundCue DefaultCue(SfxId id)
    {
        switch (id)
        {
            case SfxId.Ui_Hover: return Cue(0.4f, cooldown: 0.05f);
            case SfxId.Ui_Select: return Cue(0.7f, cooldown: 0.05f);
            case SfxId.Ui_Denied: return Cue(0.8f, cooldown: 0.3f);

            case SfxId.Door_Open:
            case SfxId.Door_Close: return Cue(0.9f, 0.97f, 1.03f, 0.3f, maxDistance: 10f);
            case SfxId.Door_Denied: return Cue(0.8f, cooldown: 0.5f, maxDistance: 10f);

            case SfxId.Suit_Refill: return Cue(0.8f, cooldown: 0.5f);
            case SfxId.Suit_Breath_Loop: return Cue(0.25f, loop: true);
            case SfxId.Suit_Oxygen_Low:
            case SfxId.Suit_Oxygen_Critical:
            case SfxId.Suit_Oxygen_Empty: return Cue(0.9f, cooldown: 2f);

            case SfxId.Purifier_Open:
            case SfxId.Purifier_Start:
            case SfxId.Purifier_Done: return Cue(0.9f, cooldown: 0.2f, maxDistance: 10f);
            case SfxId.Purifier_Loop: return Cue(0.5f, loop: true, maxDistance: 8f);

            case SfxId.Generator_Open:
            case SfxId.Generator_On:
            case SfxId.Generator_Off: return Cue(0.9f, cooldown: 0.5f, maxDistance: 10f);
            case SfxId.Generator_Loop: return Cue(0.4f, loop: true, maxDistance: 8f);

            case SfxId.Solar_Damaged: return Cue(0.9f, cooldown: 1f);

            case SfxId.Storage_Store:
            case SfxId.Storage_Take: return Cue(0.8f, 0.95f, 1.05f, 0.05f);

            case SfxId.Farm_Plant:
            case SfxId.Farm_Water:
            case SfxId.Farm_Harvest: return Cue(0.9f, 0.95f, 1.05f, 0.1f, maxDistance: 10f);
            case SfxId.Farm_Grow: return Cue(0.6f, cooldown: 0.5f, maxDistance: 10f);
            case SfxId.Farm_Ready: return Cue(0.7f, cooldown: 0.5f, maxDistance: 10f);
            case SfxId.Farm_Denied: return Cue(0.8f, cooldown: 0.3f, maxDistance: 10f);

            case SfxId.Ice_Gather_Loop: return Cue(0.7f, loop: true, maxDistance: 12f);
            case SfxId.Ice_Gather_Done: return Cue(0.9f, maxDistance: 12f);
            case SfxId.Item_Eat: return Cue(0.9f, 0.95f, 1.05f);

            case SfxId.Wiring_Grab:
            case SfxId.Wiring_Connect: return Cue(0.8f, 0.97f, 1.03f, 0.05f);
            case SfxId.Wiring_Wrong: return Cue(0.8f, cooldown: 0.2f);

            case SfxId.Dialogue_Blip: return Cue(0.35f, 0.9f, 1.15f, 0.04f);
            case SfxId.Dialogue_Tars_Blip: return Cue(0.35f, 1.1f, 1.4f, 0.04f);

            case SfxId.Tars_Notify:
            case SfxId.Tars_Warning:
            case SfxId.Tars_Critical: return Cue(0.8f, cooldown: 1f);

            case SfxId.Alert_Warning:
            case SfxId.Alert_Critical: return Cue(0.9f, cooldown: 3f);
            case SfxId.Survival_Heartbeat: return Cue(0.8f);
            case SfxId.Survival_Hurt: return Cue(0.9f, 0.95f, 1.05f, 0.5f);

            default: return Cue();
        }
    }

    // ================= Pemeriksaan =================

    /// <summary>Daftar slot yang belum berisi klip (untuk membantu melengkapi audio). Hanya memeriksa.</summary>
    public List<string> FindMissingClips()
    {
        var missing = new List<string>();

        foreach (SfxEntry entry in sfx)
            if (entry != null && (entry.cue == null || !entry.cue.HasClips)) missing.Add("SFX " + entry.id);

        foreach (MusicEntry entry in music)
            if (entry != null && entry.track.clip == null) missing.Add("Musik " + entry.id);

        foreach (AmbienceEntry entry in ambience)
            if (entry != null && entry.track.clip == null) missing.Add("Ambience " + entry.id);

        foreach (SurfaceSound surface in footsteps.surfaces)
            if (surface != null && !surface.steps.HasClips) missing.Add("Footstep " + surface.label);

        if (!footsteps.fallback.HasClips) missing.Add("Footstep fallback");
        if (!footsteps.suitLayer.HasClips) missing.Add("Footstep suit layer");

        return missing;
    }

    private void OnValidate()
    {
        sfxLookup = null;

        if (footsteps.surfaces != null)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (SurfaceSound surface in footsteps.surfaces)
            {
                if (surface == null || string.IsNullOrWhiteSpace(surface.tilemapName)) continue;
                if (!names.Add(surface.tilemapName.Trim()))
                    Debug.LogWarning("AudioConfig: nama Tilemap '" + surface.tilemapName + "' muncul lebih dari sekali di Footsteps > Surfaces.", this);
            }
        }
    }

    [ContextMenu("Isi semua slot SFX yang belum ada")]
    private void ContextEnsureSlots()
    {
        int added = EnsureAllSlots();
        Debug.Log("AudioConfig: " + added + " slot SFX baru ditambahkan.", this);
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    [ContextMenu("Laporkan slot yang belum berisi klip")]
    private void ContextReportMissing()
    {
        List<string> missing = FindMissingClips();
        Debug.Log(missing.Count == 0
            ? "AudioConfig: semua slot sudah berisi klip."
            : "AudioConfig: " + missing.Count + " slot belum berisi klip:\n" + string.Join("\n", missing), this);
    }
}
