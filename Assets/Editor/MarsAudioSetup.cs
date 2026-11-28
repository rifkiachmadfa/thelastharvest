#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menu Editor untuk audio terpusat:
///   Mars > Audio > Create Audio Config        membuat Assets/Resources/AudioConfig.asset (semua slot sudah terisi nama) dan folder Assets/Audio.
///   Mars > Audio > Auto-Assign Clips          mengisi slot KOSONG dari klip di Assets/Audio berdasarkan nama file. Slot yang sudah berisi tidak ditimpa.
///   Mars > Audio > Report Missing Clips       mencatat slot yang belum berisi klip di Console.
///
/// Aturan nama file (huruf besar/kecil diabaikan; akhiran _01, _02, ... = variasi acak dalam satu slot):
///   SFX        nama ID: door_open.wav, farm_water_01.wav, farm_water_02.wav
///   Musik      music_mainmenu, music_gameplay, music_game_over, music_victory
///   Ambience   ambience_habitat, ambience_outdoor
///   Footstep   footstep_<awalan permukaan>_01 ... (awalan default: ground, marsh), footstep_default, footstep_suit
/// Aman dijalankan berulang kali.
/// </summary>
public static class MarsAudioSetup
{
    private const string AudioFolder = "Assets/Audio";
    private const string ResourcesFolder = "Assets/Resources";
    private const string ConfigPath = "Assets/Resources/AudioConfig.asset";

    [MenuItem("Mars/Audio/Create Audio Config")]
    public static void CreateConfig()
    {
        EnsureFolder(ResourcesFolder);
        foreach (string sub in new[] { "Audio", "Audio/Music", "Audio/Ambience", "Audio/SFX", "Audio/Footsteps" })
            EnsureFolder("Assets/" + sub);

        AudioConfig config = AssetDatabase.LoadAssetAtPath<AudioConfig>(ConfigPath);
        bool created = false;

        if (config == null)
        {
            config = ScriptableObject.CreateInstance<AudioConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            created = true;
        }

        int added = config.EnsureAllSlots();
        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Selection.activeObject = config;
        EditorGUIUtility.PingObject(config);

        Debug.Log("Mars Audio: " + (created ? "AudioConfig dibuat" : "AudioConfig sudah ada") + " di " + ConfigPath +
                  ", " + added + " slot SFX ditambahkan. Taruh klip di " + AudioFolder +
                  " lalu jalankan Mars > Audio > Auto-Assign Clips, atau seret klip langsung ke Inspector.", config);
    }

    [MenuItem("Mars/Audio/Auto-Assign Clips")]
    public static void AutoAssign()
    {
        AudioConfig config = AssetDatabase.LoadAssetAtPath<AudioConfig>(ConfigPath);
        if (config == null)
        {
            Debug.LogError("Mars Audio: jalankan Mars > Audio > Create Audio Config dulu.");
            return;
        }

        if (!AssetDatabase.IsValidFolder(AudioFolder))
        {
            Debug.LogError("Mars Audio: folder " + AudioFolder + " tidak ada. Jalankan Mars > Audio > Create Audio Config.");
            return;
        }

        var clips = new List<AudioClip>();
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder }))
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid));
            if (clip != null) clips.Add(clip);
        }

        config.EnsureAllSlots();
        var report = new StringBuilder();
        int filled = 0;

        foreach (AudioConfig.SfxEntry entry in config.sfx)
        {
            if (entry.cue.HasClips) continue;

            AudioClip[] found = Find(clips, entry.id.ToString());
            if (found.Length == 0) continue;

            entry.cue.clips = found;
            filled++;
            report.AppendLine("  SFX " + entry.id + " <- " + found.Length + " klip");
        }

        foreach (AudioConfig.MusicEntry entry in config.music)
        {
            if (entry.track.clip != null) continue;

            AudioClip[] found = Find(clips, "music_" + entry.id);
            if (found.Length == 0) continue;

            entry.track.clip = found[0];
            filled++;
            report.AppendLine("  Musik " + entry.id + " <- " + found[0].name);
        }

        foreach (AudioConfig.AmbienceEntry entry in config.ambience)
        {
            if (entry.track.clip != null) continue;

            AudioClip[] found = Find(clips, "ambience_" + entry.id);
            if (found.Length == 0) continue;

            entry.track.clip = found[0];
            filled++;
            report.AppendLine("  Ambience " + entry.id + " <- " + found[0].name);
        }

        foreach (AudioConfig.SurfaceSound surface in config.footsteps.surfaces)
        {
            if (surface == null || surface.steps.HasClips || string.IsNullOrWhiteSpace(surface.clipPrefix)) continue;

            AudioClip[] found = Find(clips, "footstep_" + surface.clipPrefix.Trim());
            if (found.Length == 0) continue;

            surface.steps.clips = found;
            filled++;
            report.AppendLine("  Footstep " + surface.label + " <- " + found.Length + " klip");
        }

        if (!config.footsteps.fallback.HasClips)
        {
            AudioClip[] found = Find(clips, "footstep_default");
            if (found.Length > 0)
            {
                config.footsteps.fallback.clips = found;
                filled++;
                report.AppendLine("  Footstep fallback <- " + found.Length + " klip");
            }
        }

        if (!config.footsteps.suitLayer.HasClips)
        {
            AudioClip[] found = Find(clips, "footstep_suit");
            if (found.Length > 0)
            {
                config.footsteps.suitLayer.clips = found;
                filled++;
                report.AppendLine("  Footstep suit <- " + found.Length + " klip");
            }
        }

        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();

        Debug.Log("Mars Audio: " + filled + " slot diisi dari " + clips.Count + " klip di " + AudioFolder + ".\n" +
                  (filled > 0 ? report.ToString() : "  (tidak ada klip baru yang namanya cocok dengan slot kosong)\n") +
                  "Slot yang sudah berisi tidak ditimpa. Jalankan Report Missing Clips untuk melihat sisanya.", config);
    }

    [MenuItem("Mars/Audio/Report Missing Clips")]
    public static void ReportMissing()
    {
        AudioConfig config = AssetDatabase.LoadAssetAtPath<AudioConfig>(ConfigPath);
        if (config == null)
        {
            Debug.LogError("Mars Audio: AudioConfig belum dibuat. Jalankan Mars > Audio > Create Audio Config.");
            return;
        }

        List<string> missing = config.FindMissingClips();
        Debug.Log(missing.Count == 0
            ? "Mars Audio: semua slot sudah berisi klip."
            : "Mars Audio: " + missing.Count + " slot belum berisi klip:\n" + string.Join("\n", missing.ToArray()), config);
    }

    // Klip yang namanya persis prefix, atau prefix + angka (door_open_01, door_open-2, door_open 3).
    private static AudioClip[] Find(List<AudioClip> clips, string prefix)
    {
        string lower = prefix.ToLowerInvariant();
        var pattern = new Regex("^" + Regex.Escape(lower) + @"([ _\-]?\d+)?$");

        return clips
            .Where(c => pattern.IsMatch(c.name.ToLowerInvariant()))
            .OrderBy(c => c.name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string leaf = Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}
#endif
