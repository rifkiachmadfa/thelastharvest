using System;
using UnityEngine;

/// <summary>
/// Satu "slot" suara: beberapa klip (dipilih acak, tidak sama dua kali berturut-turut), volume, variasi pitch,
/// jeda minimum antar pemutaran, dan jarak dengar. Dipakai oleh semua bagian AudioConfig.
/// </summary>
[Serializable]
public class SoundCue
{
    [Tooltip("Satu atau lebih klip. Bila lebih dari satu, dipilih acak setiap diputar. Kosong = tidak ada suara.")]
    public AudioClip[] clips;

    [Range(0f, 1f)] public float volume = 1f;

    [Tooltip("Pitch acak antara Min dan Max setiap diputar agar suara berulang tidak terdengar monoton. Sama = tanpa variasi.")]
    [Range(0.5f, 2f)] public float pitchMin = 1f;
    [Range(0.5f, 2f)] public float pitchMax = 1f;

    [Tooltip("Jeda minimum antar pemutaran suara yang sama (detik). Mencegah suara menumpuk.")]
    [Min(0f)] public float cooldown = 0f;

    [Tooltip("Hanya berlaku untuk suara berlanjut (loop) seperti mesin.")]
    public bool loop = false;

    [Tooltip("0 = terdengar sama keras di mana pun (suara pemain/UI). Lebih dari 0 = makin jauh dari pemain makin pelan, " +
             "dan tidak terdengar di luar jarak ini (satuan unit dunia). Hanya berlaku bila game memutarnya dari posisi objek.")]
    [Min(0f)] public float maxDistance = 0f;

    [NonSerialized] private int lastIndex = -1;

    public bool HasClips
    {
        get
        {
            if (clips == null) return false;
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null) return true;
            return false;
        }
    }

    /// <summary>Memilih satu klip secara acak; menghindari klip yang sama dua kali berturut-turut.</summary>
    public AudioClip Pick()
    {
        if (!HasClips) return null;
        if (clips.Length == 1) return clips[0];

        for (int attempt = 0; attempt < 8; attempt++)
        {
            int index = UnityEngine.Random.Range(0, clips.Length);
            if (index == lastIndex || clips[index] == null) continue;
            lastIndex = index;
            return clips[index];
        }

        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] == null) continue;
            lastIndex = i;
            return clips[i];
        }
        return null;
    }

    public float RandomPitch()
    {
        float low = Mathf.Min(pitchMin, pitchMax);
        float high = Mathf.Max(pitchMin, pitchMax);
        return Mathf.Approximately(low, high) ? low : UnityEngine.Random.Range(low, high);
    }
}
