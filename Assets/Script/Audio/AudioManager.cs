using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Pemutar audio pusat. Dibuat otomatis sebelum scene pertama dimuat (selama Assets/Resources/AudioConfig.asset ada)
/// dan tetap hidup antar scene, jadi tidak perlu dipasang di scene mana pun. Semua nilai audio dibaca dari AudioConfig.
///
/// Pemakaian dari skrip lain (aman dipanggil walau manager atau klipnya tidak ada; tidak terjadi apa-apa):
///   AudioManager.Play(SfxId.Ui_Click);                         // suara biasa, sama keras di mana pun
///   AudioManager.PlayAt(SfxId.Farm_Water, transform.position); // makin jauh dari pemain makin pelan
///   AudioManager.StartLoop(SfxId.Purifier_Loop, this, pos);    // suara berlanjut milik sebuah objek
///   AudioManager.StopLoop(SfxId.Purifier_Loop, this);
/// Volume mengikuti GameSettings (Music dan SFX); Master dan Mute sudah ditangani AudioListener.
/// Jarak dihitung dua dimensi (sumbu Z diabaikan), jadi kamera top-down tidak membuat suara jadi pelan.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    private const float LoopFadeSeconds = 0.25f;

    private AudioConfig config;
    private AudioSource[] voices;
    private int nextVoice;
    private readonly Dictionary<int, float> lastPlayed = new Dictionary<int, float>();

    private CrossfadeChannel musicChannel;
    private CrossfadeChannel ambienceChannel;
    private MusicId currentMusic = MusicId.None;
    private AmbienceId currentAmbience = AmbienceId.None;

    private float duckLevel = 1f;
    private bool duckTarget;

    private sealed class LoopVoice
    {
        public AudioSource source;
        public Object owner;
        public SfxId id;
        public SoundCue cue;
        public bool hasPosition;
        public Vector3 position;
        public float level;
        public bool stopping;
    }

    private readonly List<LoopVoice> loops = new List<LoopVoice>();
    private readonly Stack<AudioSource> loopPool = new Stack<AudioSource>();

    private string dialogueSpeaker;
    private bool dialogueIsTars;
    private Coroutine blipRoutine;

    private PlayerMovement player;
    private readonly AudioEventBinder binder = new AudioEventBinder();

    // ---------- Pembuatan otomatis ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoCreate()
    {
        if (Instance != null) return;
        if (AudioConfig.Active == null) return;

        GameObject go = new GameObject("AudioManager");
        DontDestroyOnLoad(go);
        go.AddComponent<AudioManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        config = AudioConfig.Active;
        if (config == null)
        {
            Destroy(gameObject);
            return;
        }

        voices = new AudioSource[Mathf.Max(4, config.general.sfxVoices)];
        for (int i = 0; i < voices.Length; i++) voices[i] = CreateSource("Sfx" + i, false);

        musicChannel = new CrossfadeChannel(CreateSource("MusicA", true), CreateSource("MusicB", true));
        ambienceChannel = new CrossfadeChannel(CreateSource("AmbienceA", true), CreateSource("AmbienceB", true));

        SceneManager.sceneLoaded += OnSceneLoaded;

        // Bila dibuat setelah scene sudah dimuat, terapkan audio scene itu sekarang. Pada pembuatan otomatis
        // (sebelum scene pertama), event sceneLoaded yang menanganinya.
        Scene current = SceneManager.GetActiveScene();
        if (current.IsValid() && current.isLoaded) OnSceneLoaded(current, LoadSceneMode.Single);
    }

    private void OnDestroy()
    {
        if (Instance != this) return;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        binder.Unbind();
        Instance = null;
    }

    private AudioSource CreateSource(string sourceName, bool loop)
    {
        GameObject go = new GameObject(sourceName);
        go.transform.SetParent(transform, false);

        AudioSource source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f; // semua suara 2D; jarak dihitung sendiri (lihat Attenuation)
        return source;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        player = null;
        ApplySceneAudio(scene.name);
        StartCoroutine(RebindNextFrame());
    }

    // Objek scene baru siap pada frame berikutnya (Awake sudah jalan, status awal sudah terbentuk).
    private IEnumerator RebindNextFrame()
    {
        yield return null;
        binder.Bind(this);
    }

    private void ApplySceneAudio(string sceneName)
    {
        AudioConfig.SceneAudio entry = config.GetScene(sceneName);
        if (entry == null) return;

        SetMusicInternal(entry.music);
        SetAmbienceInternal(entry.ambience);
    }

    // ---------- API statis ----------

    /// <summary>Memutar SFX biasa (sama keras di mana pun). True bila ada klip yang diputar.</summary>
    public static bool Play(SfxId id)
    {
        return Instance != null && Instance.EmitSfx(id, false, Vector3.zero);
    }

    /// <summary>Memutar SFX dari sebuah posisi dunia; volume mengikuti jarak ke pemain bila slotnya punya Max Distance.</summary>
    public static bool PlayAt(SfxId id, Vector3 position)
    {
        return Instance != null && Instance.EmitSfx(id, true, position);
    }

    /// <summary>Memutar slot suara lepas (misalnya langkah kaki dari FootstepSystem).</summary>
    public static bool PlayCue(SoundCue cue, float volumeMultiplier = 1f)
    {
        return Instance != null && Instance.Emit(cue, -1, false, Vector3.zero, volumeMultiplier);
    }

    /// <summary>Memulai suara berlanjut milik owner. Memanggil lagi untuk owner dan ID yang sama hanya memperbarui posisi.</summary>
    public static void StartLoop(SfxId id, Object owner)
    {
        if (Instance != null) Instance.BeginLoop(id, owner, false, Vector3.zero);
    }

    public static void StartLoop(SfxId id, Object owner, Vector3 position)
    {
        if (Instance != null) Instance.BeginLoop(id, owner, true, position);
    }

    public static void StopLoop(SfxId id, Object owner)
    {
        if (Instance != null) Instance.EndLoop(id, owner);
    }

    public static void PlayMusic(MusicId id)
    {
        if (Instance != null) Instance.SetMusicInternal(id);
    }

    public static void SetAmbience(AmbienceId id)
    {
        if (Instance != null) Instance.SetAmbienceInternal(id);
    }

    /// <summary>Dipanggil DialogueUI: first = baris pertama (dialog baru dibuka). speaker boleh null untuk baris berikutnya.</summary>
    public static void DialogueLine(string speaker, string line, bool first)
    {
        if (Instance != null) Instance.HandleDialogueLine(speaker, line, first);
    }

    public static void DialogueClosed()
    {
        if (Instance != null) Instance.HandleDialogueClosed();
    }

    /// <summary>Dipanggil saat Game Over: musik Game Over, ambience dan suara berlanjut berhenti.</summary>
    public static void GameOver()
    {
        if (Instance == null) return;
        Instance.StopAllLoopsNow();
        Instance.SetAmbienceInternal(AmbienceId.None);
        Instance.SetMusicInternal(MusicId.Game_Over);
        Instance.EmitSfx(SfxId.Survival_Game_Over, false, Vector3.zero);
    }

    /// <summary>Untuk ending Victory (belum ada di repo): memutar musik dan stinger Victory.</summary>
    public static void Victory()
    {
        if (Instance == null) return;
        Instance.StopAllLoopsNow();
        Instance.SetAmbienceInternal(AmbienceId.None);
        Instance.SetMusicInternal(MusicId.Victory);
        Instance.EmitSfx(SfxId.Ending_Victory, false, Vector3.zero);
    }

    // ---------- Volume dan jarak ----------

    private float SfxScale => config.general.sfxVolume * GameSettings.SfxVolume;
    private float MusicScale => config.general.musicVolume * GameSettings.MusicVolume * duckLevel;
    private float AmbienceScale => config.general.ambienceVolume * GameSettings.SfxVolume;

    private Vector3 ListenerPosition()
    {
        if (player == null) player = FindFirstObjectByType<PlayerMovement>();
        if (player != null) return player.transform.position;

        Camera cam = Camera.main;
        return cam != null ? cam.transform.position : Vector3.zero;
    }

    // 1 dalam Min Distance, turun halus ke 0 di Max Distance. Jarak 2D saja.
    private float Attenuation(Vector3 position, float maxDistance)
    {
        float distance = Vector2.Distance(ListenerPosition(), position);
        float min = config.general.minDistance;
        if (distance <= min) return 1f;
        if (distance >= maxDistance || maxDistance <= min) return 0f;

        float t = 1f - (distance - min) / (maxDistance - min);
        return t * t;
    }

    // ---------- SFX satu kali ----------

    private bool EmitSfx(SfxId id, bool hasPosition, Vector3 position)
    {
        SoundCue cue = config.GetSfx(id);
        if (cue == null || !cue.HasClips)
        {
            if (config.general.logMissingClips) Debug.Log("AudioManager: slot " + id + " belum berisi klip.");
            return false;
        }

        return Emit(cue, (int)id, hasPosition, position, 1f);
    }

    private bool Emit(SoundCue cue, int cooldownKey, bool hasPosition, Vector3 position, float volumeMultiplier)
    {
        if (cue == null || !cue.HasClips) return false;

        float now = Time.unscaledTime;
        if (cooldownKey >= 0 && cue.cooldown > 0f)
        {
            float last;
            if (lastPlayed.TryGetValue(cooldownKey, out last) && now - last < cue.cooldown) return false;
            lastPlayed[cooldownKey] = now;
        }

        float attenuation = 1f;
        if (hasPosition && cue.maxDistance > 0f)
        {
            attenuation = Attenuation(position, cue.maxDistance);
            if (attenuation <= 0.01f) return false;
        }

        AudioClip clip = cue.Pick();
        if (clip == null) return false;

        AudioSource voice = AcquireVoice();
        voice.clip = clip;
        voice.pitch = cue.RandomPitch();
        voice.volume = Mathf.Clamp01(cue.volume * volumeMultiplier * attenuation * SfxScale);
        voice.Play();
        return true;
    }

    // Suara bebas dipakai dulu; bila semua sibuk, suara paling lama diganti.
    private AudioSource AcquireVoice()
    {
        for (int i = 0; i < voices.Length; i++)
        {
            int index = (nextVoice + i) % voices.Length;
            if (voices[index].isPlaying) continue;

            nextVoice = (index + 1) % voices.Length;
            return voices[index];
        }

        AudioSource stolen = voices[nextVoice];
        nextVoice = (nextVoice + 1) % voices.Length;
        return stolen;
    }

    // ---------- Suara berlanjut ----------

    private void BeginLoop(SfxId id, Object owner, bool hasPosition, Vector3 position)
    {
        if (owner == null) return;

        foreach (LoopVoice existing in loops)
        {
            if (existing.owner != owner || existing.id != id) continue;

            existing.stopping = false;
            existing.hasPosition = hasPosition;
            existing.position = position;
            return;
        }

        SoundCue cue = config.GetSfx(id);
        if (cue == null || !cue.HasClips)
        {
            if (config.general.logMissingClips) Debug.Log("AudioManager: slot " + id + " belum berisi klip.");
            return;
        }

        AudioClip clip = cue.Pick();
        if (clip == null) return;

        AudioSource source = loopPool.Count > 0 ? loopPool.Pop() : CreateSource("Loop", true);
        source.clip = clip;
        source.loop = true;
        source.pitch = cue.RandomPitch();
        source.volume = 0f;
        source.Play();

        loops.Add(new LoopVoice
        {
            source = source,
            owner = owner,
            id = id,
            cue = cue,
            hasPosition = hasPosition,
            position = position,
            level = 0f,
            stopping = false
        });
    }

    private void EndLoop(SfxId id, Object owner)
    {
        foreach (LoopVoice voice in loops)
            if (voice.owner == owner && voice.id == id) voice.stopping = true;
    }

    private void StopAllLoopsNow()
    {
        foreach (LoopVoice voice in loops) voice.stopping = true;
    }

    private void UpdateLoops(float dt)
    {
        for (int i = loops.Count - 1; i >= 0; i--)
        {
            LoopVoice voice = loops[i];

            // Pemilik dihancurkan (pindah scene, objek dihapus): hentikan tanpa menunggu.
            if (voice.owner == null) voice.stopping = true;

            voice.level = Mathf.MoveTowards(voice.level, voice.stopping ? 0f : 1f, dt / LoopFadeSeconds);

            float attenuation = 1f;
            if (voice.hasPosition && voice.cue.maxDistance > 0f)
                attenuation = Attenuation(voice.position, voice.cue.maxDistance);

            voice.source.volume = Mathf.Clamp01(voice.cue.volume * voice.level * attenuation * SfxScale);

            if (voice.stopping && voice.level <= 0f)
            {
                voice.source.Stop();
                voice.source.clip = null;
                loopPool.Push(voice.source);
                loops.RemoveAt(i);
            }
        }
    }

    // ---------- Musik dan ambience ----------

    private void SetMusicInternal(MusicId id)
    {
        if (id == currentMusic) return;
        currentMusic = id;

        AudioConfig.MusicEntry entry = id == MusicId.None ? null : config.GetMusic(id);
        if (entry == null || entry.track.clip == null)
        {
            musicChannel.Play(null, 0f, 0.5f, true);
            return;
        }

        musicChannel.Play(entry.track.clip, entry.track.volume, entry.track.fadeSeconds, entry.track.loop);
    }

    private void SetAmbienceInternal(AmbienceId id)
    {
        if (id == currentAmbience) return;
        currentAmbience = id;

        AudioConfig.AmbienceEntry entry = id == AmbienceId.None ? null : config.GetAmbience(id);
        if (entry == null || entry.track.clip == null)
        {
            ambienceChannel.Play(null, 0f, 0.5f, true);
            return;
        }

        ambienceChannel.Play(entry.track.clip, entry.track.volume, entry.track.fadeSeconds, entry.track.loop);
    }

    // ---------- Dialog ----------

    private bool IsTarsSpeaker(string speaker)
    {
        if (string.IsNullOrEmpty(speaker)) return false;

        string[] names = config.dialogue.tarsSpeakerNames;
        if (names == null) return false;

        foreach (string name in names)
            if (!string.IsNullOrEmpty(name) && string.Equals(name.Trim(), speaker.Trim(), System.StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    private void HandleDialogueLine(string speaker, string line, bool first)
    {
        if (first)
        {
            dialogueSpeaker = speaker;
            dialogueIsTars = IsTarsSpeaker(speaker);
            EmitSfx(dialogueIsTars ? SfxId.Dialogue_Tars_Open : SfxId.Dialogue_Open, false, Vector3.zero);
            duckTarget = config.general.duckMusicDuringDialogue;
        }
        else
        {
            EmitSfx(SfxId.Dialogue_Next, false, Vector3.zero);
        }

        StartBlips(line);
    }

    private void HandleDialogueClosed()
    {
        StopBlips();
        duckTarget = false;
        EmitSfx(SfxId.Dialogue_Close, false, Vector3.zero);
    }

    private void StartBlips(string line)
    {
        StopBlips();

        AudioConfig.DialogueSettings settings = config.dialogue;
        if (!settings.blipEnabled) return;

        SfxId blipId = dialogueIsTars ? SfxId.Dialogue_Tars_Blip : SfxId.Dialogue_Blip;
        SoundCue cue = config.GetSfx(blipId);
        if (cue == null || !cue.HasClips) return;

        blipRoutine = StartCoroutine(BlipRoutine(line, blipId, settings));
    }

    private void StopBlips()
    {
        if (blipRoutine == null) return;

        StopCoroutine(blipRoutine);
        blipRoutine = null;
    }

    private IEnumerator BlipRoutine(string line, SfxId blipId, AudioConfig.DialogueSettings settings)
    {
        int length = string.IsNullOrEmpty(line) ? 0 : line.Length;
        float seconds = Mathf.Clamp(length * settings.blipSecondsPerChar, settings.blipMinSeconds, settings.blipMaxSeconds);

        float elapsed = 0f;
        while (elapsed < seconds)
        {
            EmitSfx(blipId, false, Vector3.zero);
            yield return new WaitForSecondsRealtime(settings.blipIntervalSeconds);
            elapsed += settings.blipIntervalSeconds;
        }

        blipRoutine = null;
    }

    // ---------- Pembaruan per frame ----------

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        float duckGoal = duckTarget ? config.general.duckMusicTo : 1f;
        duckLevel = Mathf.MoveTowards(duckLevel, duckGoal, dt / Mathf.Max(0.01f, config.general.duckFadeSeconds));

        musicChannel.Tick(dt, MusicScale);
        ambienceChannel.Tick(dt, AmbienceScale);
        UpdateLoops(dt);
    }

    // ---------- Dua AudioSource bergantian untuk crossfade ----------

    private sealed class CrossfadeChannel
    {
        private readonly AudioSource[] sources;
        private readonly float[] levels = new float[2];
        private readonly float[] volumes = new float[2];
        private int active;
        private bool hasClip;
        private float fadeSeconds = 1f;

        public CrossfadeChannel(AudioSource a, AudioSource b)
        {
            sources = new[] { a, b };
        }

        /// <summary>clip null = memudarkan semuanya sampai senyap.</summary>
        public void Play(AudioClip clip, float volume, float fade, bool loop)
        {
            fadeSeconds = Mathf.Max(0.01f, fade);

            if (clip == null)
            {
                hasClip = false;
                return;
            }

            active = 1 - active;
            AudioSource next = sources[active];
            next.clip = clip;
            next.loop = loop;
            next.volume = 0f;
            levels[active] = 0f;
            next.Play();

            volumes[active] = volume;
            hasClip = true;
        }

        public void Tick(float dt, float userScale)
        {
            for (int i = 0; i < 2; i++)
            {
                float target = (i == active && hasClip) ? 1f : 0f;
                levels[i] = Mathf.MoveTowards(levels[i], target, dt / fadeSeconds);
                sources[i].volume = Mathf.Clamp01(levels[i] * volumes[i] * userScale);

                if (target == 0f && levels[i] <= 0f && sources[i].isPlaying) sources[i].Stop();
            }
        }
    }
}
