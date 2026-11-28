using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Langkah kaki pemain yang berbeda untuk tiap jenis tanah. Dipasang otomatis oleh PlayerMovement.
/// Setiap frame, jarak yang benar-benar ditempuh dihitung dari perubahan posisi (jadi tidak berbunyi saat menabrak
/// tembok, saat gerakan dikunci, atau saat tidur), dan satu langkah berbunyi tiap Stride Distance.
///
/// Jenis tanah dibaca dari Tilemap di bawah titik kaki pemain: daftar nama Tilemap dan suaranya ada di
/// AudioConfig > Footsteps > Surfaces. Bila beberapa Tilemap terdaftar menutupi titik yang sama, yang Sorting Order
/// TilemapRenderer-nya paling tinggi menang (sama seperti yang terlihat di layar). Di luar semua Tilemap terdaftar
/// dipakai suara Fallback. Hanya mengeluarkan suara; tidak mengubah gameplay.
/// </summary>
[DisallowMultipleComponent]
public class FootstepSystem : MonoBehaviour
{
    private struct SurfaceMap
    {
        public Tilemap tilemap;
        public int sortingOrder;
        public int surfaceIndex;
    }

    // Perpindahan sebesar ini dalam satu frame dianggap teleport (misalnya pindah ke tempat tidur), bukan berjalan.
    private const float TeleportDistance = 2f;
    // Berhenti selama ini membuat langkah berikutnya dimulai dari awal.
    private const float StopSeconds = 0.12f;

    private readonly List<SurfaceMap> maps = new List<SurfaceMap>();
    private AudioConfig config;
    private Vector2 lastPosition;
    private float walked;
    private float stillTime;
    private bool rebuilt;

    private void Start()
    {
        config = AudioConfig.Active;
        lastPosition = transform.position;
        RebuildSurfaceMap();
    }

    // Mencari Tilemap di scene yang namanya ada di config. Dipanggil sekali saat mulai.
    private void RebuildSurfaceMap()
    {
        maps.Clear();
        rebuilt = true;
        if (config == null) return;

        List<AudioConfig.SurfaceSound> surfaces = config.footsteps.surfaces;
        if (surfaces == null) return;

        foreach (Tilemap tilemap in FindObjectsByType<Tilemap>(FindObjectsSortMode.None))
        {
            for (int i = 0; i < surfaces.Count; i++)
            {
                AudioConfig.SurfaceSound surface = surfaces[i];
                if (surface == null || string.IsNullOrWhiteSpace(surface.tilemapName)) continue;
                if (!string.Equals(tilemap.gameObject.name.Trim(), surface.tilemapName.Trim(), System.StringComparison.OrdinalIgnoreCase)) continue;

                TilemapRenderer tilemapRenderer = tilemap.GetComponent<TilemapRenderer>();
                maps.Add(new SurfaceMap
                {
                    tilemap = tilemap,
                    sortingOrder = tilemapRenderer != null ? tilemapRenderer.sortingOrder : 0,
                    surfaceIndex = i
                });
                break;
            }
        }

        if (maps.Count == 0)
            Debug.LogWarning("FootstepSystem: tidak ada Tilemap di scene ini yang namanya cocok dengan AudioConfig > Footsteps > Surfaces. Memakai suara Fallback.", this);
    }

    private void Update()
    {
        if (config == null || !rebuilt || !config.footsteps.enabled) return;

        AudioConfig.FootstepSettings settings = config.footsteps;

        Vector2 position = transform.position;
        float moved = Vector2.Distance(position, lastPosition);
        lastPosition = position;

        if (moved > TeleportDistance)
        {
            walked = 0f;
            return;
        }

        if (moved < 0.0001f)
        {
            stillTime += Time.deltaTime;
            if (stillTime >= StopSeconds) walked = settings.strideDistance * settings.firstStepFraction;
            return;
        }

        stillTime = 0f;
        walked += moved;
        if (walked < settings.strideDistance) return;

        walked -= settings.strideDistance;
        PlayStep(settings);
    }

    private void PlayStep(AudioConfig.FootstepSettings settings)
    {
        Vector2 feet = (Vector2)transform.position + settings.feetOffset;
        int surfaceIndex = FindSurface(feet);

        SoundCue cue = surfaceIndex >= 0 ? settings.surfaces[surfaceIndex].steps : settings.fallback;
        if (cue == null || !cue.HasClips) cue = settings.fallback;

        AudioManager.PlayCue(cue, settings.volumeMultiplier);

        SuitSystem suit = SuitSystem.Instance;
        if (suit != null && suit.IsEquipped) AudioManager.PlayCue(settings.suitLayer, settings.volumeMultiplier);
    }

    // Indeks permukaan dari Tilemap terdaftar yang punya tile di titik ini dan tampil paling atas, atau -1.
    private int FindSurface(Vector2 feet)
    {
        int best = -1;
        int bestOrder = int.MinValue;

        for (int i = 0; i < maps.Count; i++)
        {
            SurfaceMap map = maps[i];
            if (map.tilemap == null) continue;

            Vector3Int cell = map.tilemap.WorldToCell(feet);
            if (!map.tilemap.HasTile(cell)) continue;

            if (map.sortingOrder > bestOrder)
            {
                bestOrder = map.sortingOrder;
                best = map.surfaceIndex;
            }
        }

        return best;
    }

    private void OnDrawGizmosSelected()
    {
        AudioConfig cfg = Application.isPlaying ? config : null;
        Vector2 offset = cfg != null ? cfg.footsteps.feetOffset : new Vector2(0f, -0.3f);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere((Vector2)transform.position + offset, 0.1f);
    }

    /// <summary>Klik kanan komponen > Cek Permukaan (saat Play) untuk melihat jenis tanah di bawah kaki pemain.</summary>
    [ContextMenu("Cek Permukaan")]
    private void LogSurface()
    {
        if (config == null)
        {
            Debug.Log("FootstepSystem: AudioConfig tidak ada.", this);
            return;
        }

        Vector2 feet = (Vector2)transform.position + config.footsteps.feetOffset;
        int index = FindSurface(feet);
        Debug.Log("FootstepSystem: titik kaki " + feet + " -> " +
                  (index >= 0 ? config.footsteps.surfaces[index].label : "Fallback (tidak ada Tilemap terdaftar)") +
                  ", Tilemap terdaftar ditemukan: " + maps.Count, this);
    }
}
