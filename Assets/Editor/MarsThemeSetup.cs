#if UNITY_EDITOR
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menu Editor: menerapkan palet standar UI (MarsUITheme) ke objek UI yang SUDAH tersimpan di scene dan tidak dibangun
/// lewat kode: kotak dialog biasa (termasuk tombol Tutup), prompt interaksi, serta teks Day dan timer. Lalu menjalankan
/// ulang Mars > Apply HUD Skin supaya panel dan bar HUD memakai sprite Mars di Assets/UI/MarsUI/.
/// UI yang dibangun lewat kode (kartu tutorial, panel mesin, storage, minigame, hotbar, popup) otomatis mengikuti
/// MarsUITheme saat game dijalankan dan tidak perlu menu ini. Aman dijalankan berulang kali; mendukung Undo.
/// Mars > Apply UI Theme (Mars Farm)
/// </summary>
public static class MarsThemeSetup
{
    [MenuItem("Mars/Apply UI Theme (Mars Farm)")]
    public static void Apply()
    {
        // 1. Panel dan bar HUD (sprite). Menampilkan dialognya sendiri bila HudUI tidak ditemukan.
        MarsHudSkinSetup.Apply();

        StringBuilder report = new StringBuilder();
        UnityEngine.SceneManagement.Scene scene = default;
        bool sceneFound = false;

        // 2. Kotak dialog biasa.
        DialogueUI dialogue = Object.FindFirstObjectByType<DialogueUI>();
        if (dialogue != null)
        {
            scene = dialogue.gameObject.scene;
            sceneFound = true;

            StylePanel(GetRef<GameObject>(dialogue, "dialogueRoot"), 4f);
            StyleText(GetRef<Text>(dialogue, "speakerText"), MarsUITheme.Accent);
            StyleText(GetRef<Text>(dialogue, "lineText"), MarsUITheme.TextPrimary);

            Button close = GetRef<Button>(dialogue, "closeButton");
            if (close != null)
            {
                Image closeImage = close.GetComponent<Image>();
                if (closeImage != null)
                {
                    Undo.RecordObject(closeImage, "Theme close button");
                    Undo.RecordObject(close, "Theme close button");
                    MarsUITheme.StyleButton(close, closeImage);
                }
                StyleText(close.GetComponentInChildren<Text>(), MarsUITheme.TextPrimary);
            }
            report.AppendLine("- Kotak dialog biasa diberi tema.");
        }
        else
        {
            report.AppendLine("- DialogueUI tidak ditemukan; dilewati.");
        }

        // 3. Prompt interaksi.
        InteractionPromptUI prompt = Object.FindFirstObjectByType<InteractionPromptUI>();
        if (prompt != null)
        {
            if (!sceneFound) { scene = prompt.gameObject.scene; sceneFound = true; }

            StylePanel(GetRef<GameObject>(prompt, "promptRoot"), 3f);
            StyleText(GetRef<Text>(prompt, "promptText"), MarsUITheme.TextPrimary);
            report.AppendLine("- Prompt interaksi diberi tema.");
        }
        else
        {
            report.AppendLine("- InteractionPromptUI tidak ditemukan; dilewati.");
        }

        // 4. Teks Day dan timer (panelnya sudah diberi sprite oleh langkah 1).
        HudUI hud = Object.FindFirstObjectByType<HudUI>();
        if (hud != null)
        {
            if (!sceneFound) { scene = hud.gameObject.scene; sceneFound = true; }

            StyleText(GetRef<Text>(hud, "dayText"), MarsUITheme.Accent);
            StyleText(GetRef<Text>(hud, "timerText"), MarsUITheme.TextPrimary);
            report.AppendLine("- Teks Day dan timer diberi tema.");
        }
        else
        {
            report.AppendLine("- HudUI tidak ditemukan; dilewati.");
        }

        if (sceneFound) EditorSceneManager.MarkSceneDirty(scene);

        report.AppendLine();
        report.AppendLine("UI yang dibangun lewat kode otomatis memakai MarsUITheme saat game dijalankan.");
        report.Append("Tekan Ctrl+S untuk menyimpan scene.");
        Debug.Log("MarsThemeSetup:\n" + report);
        EditorUtility.DisplayDialog("Mars Setup", report.ToString(), "OK");
    }

    // Warna panel standar + garis tepi karat pada objek yang punya Image.
    private static void StylePanel(GameObject go, float borderThickness)
    {
        if (go == null) return;
        Image image = go.GetComponent<Image>();
        if (image == null) return;

        Undo.RecordObject(image, "Theme panel");
        image.color = MarsUITheme.Panel;

        Outline outline = go.GetComponent<Outline>();
        if (outline == null) outline = Undo.AddComponent<Outline>(go);
        else Undo.RecordObject(outline, "Theme panel");
        outline.effectColor = MarsUITheme.Border;
        outline.effectDistance = new Vector2(borderThickness, -borderThickness);
        outline.useGraphicAlpha = false;
    }

    private static void StyleText(Text text, Color color)
    {
        if (text == null) return;
        Undo.RecordObject(text, "Theme text");
        text.color = color;
    }

    private static T GetRef<T>(Object target, string fieldName) where T : Object
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty prop = so.FindProperty(fieldName);
        return prop == null ? null : prop.objectReferenceValue as T;
    }
}
#endif
