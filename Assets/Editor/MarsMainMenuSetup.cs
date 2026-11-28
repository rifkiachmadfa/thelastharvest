#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menu Editor: membuat scene Assets/Scenes/MainMenu.unity (berisi satu GameObject dengan MainMenuUI) dan mengatur
/// Build Settings agar MainMenu menjadi scene pertama (index 0) dan SampleScene (scene game) tetap ada di build.
/// Mars > Setup Main Menu
/// Aman dijalankan berulang kali: scene MainMenu yang sudah ada tidak ditimpa, hanya dilengkapi bila MainMenuUI hilang.
/// Seluruh tampilan menu dibuat oleh MainMenuUI saat Play, jadi scene-nya sengaja hampir kosong.
/// </summary>
public static class MarsMainMenuSetup
{
    private const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string GameScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Mars/Setup Main Menu")]
    public static void Setup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Mars Setup", "Hentikan Play Mode dulu, lalu jalankan menu ini lagi.", "OK");
            return;
        }

        // Pindah scene akan menutup scene yang sedang dibuka; beri kesempatan menyimpan perubahannya.
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        StringBuilder report = new StringBuilder();

        // 1. Scene MainMenu
        UnityEngine.SceneManagement.Scene scene;
        if (System.IO.File.Exists(MenuScenePath))
        {
            scene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            report.AppendLine("- Scene MainMenu sudah ada, dibuka.");
        }
        else
        {
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            report.AppendLine("- Scene MainMenu dibuat.");
        }

        // 2. Komponen MainMenuUI
        if (Object.FindFirstObjectByType<MainMenuUI>() == null)
        {
            GameObject go = new GameObject("MainMenu");
            go.AddComponent<MainMenuUI>();
            report.AppendLine("- GameObject MainMenu (MainMenuUI) dibuat.");
        }
        else
        {
            report.AppendLine("- MainMenuUI sudah ada di scene.");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, MenuScenePath))
        {
            EditorUtility.DisplayDialog("Mars Setup", "Gagal menyimpan " + MenuScenePath + ".", "OK");
            return;
        }

        // 3. Build Settings: MainMenu di index 0, scene game tetap ada. Scene lain dipertahankan urutannya.
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        scenes.RemoveAll(s => s.path == MenuScenePath);
        scenes.Insert(0, new EditorBuildSettingsScene(MenuScenePath, true));

        if (!scenes.Exists(s => s.path == GameScenePath))
        {
            scenes.Add(new EditorBuildSettingsScene(GameScenePath, true));
            report.AppendLine("- SampleScene ditambahkan ke Build Settings.");
        }

        EditorBuildSettings.scenes = scenes.ToArray();
        report.AppendLine("- Build Settings: MainMenu di index 0.");

        report.AppendLine();
        report.Append("Buka Assets/Scenes/MainMenu lalu tekan Play untuk mencoba.");
        Debug.Log("MarsMainMenuSetup:\n" + report);
        EditorUtility.DisplayDialog("Mars Setup", report.ToString(), "OK");
    }
}
#endif
