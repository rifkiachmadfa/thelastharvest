#if UNITY_EDITOR
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menu Mars > Setup UI Skin (Assets Sprites): membuat Assets/Resources/MarsUISkin.asset dan mengisinya dengan sprite dari
/// Assets (bingkai, bar, ikon). Hanya mengisi slot yang MASIH KOSONG, jadi aman dijalankan berulang dan tidak menimpa
/// sprite yang Anda ganti sendiri di Inspector. Tidak mengubah scene, prefab, atau pengaturan import sprite (hanya
/// melaporkan bila ada yang janggal). Setelah dijalankan, tekan Play: semua UI memakai sprite.
/// Ikon Es belum ada di Assets: taruh PNG-nya di Assets/UI/MarsUI/icons/icon_ice.png lalu jalankan menu ini lagi
/// (atau seret sprite ke slot Ice Icon di asetnya). Selama kosong, Es memakai ikon pixel 8x8 bawaan popup.
/// </summary>
public static class MarsUISkinSetup
{
    private const string ResourcesFolder = "Assets/Resources";
    private const string SkinPath = "Assets/Resources/MarsUISkin.asset";

    private const string Frame = "Assets/UI/MarsUI/frame/";
    private const string Bars = "Assets/UI/MarsUI/bars/";
    private const string Icons = "Assets/UI/PixelUISciFi/icons/";

    [MenuItem("Mars/Setup UI Skin (Assets Sprites)")]
    public static void Apply()
    {
        StringBuilder report = new StringBuilder();

        if (!AssetDatabase.IsValidFolder(ResourcesFolder)) AssetDatabase.CreateFolder("Assets", "Resources");

        MarsUISkin skin = AssetDatabase.LoadAssetAtPath<MarsUISkin>(SkinPath);
        bool created = false;
        if (skin == null)
        {
            skin = ScriptableObject.CreateInstance<MarsUISkin>();
            AssetDatabase.CreateAsset(skin, SkinPath);
            created = true;
        }

        SerializedObject so = new SerializedObject(skin);
        int missing = 0;

        // Bingkai 9-slice dan bar isi (border dipasang oleh Mars > Apply HUD Skin; di sini hanya diperiksa).
        missing += Fill(so, "panelFrame", Frame + "panel.png", true, report);
        missing += Fill(so, "insetFrame", Frame + "progress_bg.png", true, report);
        missing += Fill(so, "barGood", Bars + "bar_green.png", true, report);
        missing += Fill(so, "barWarn", Bars + "bar_energy.png", true, report);
        missing += Fill(so, "barBad", Bars + "bar_red.png", true, report);

        // Ikon item: kentang dan bibit memakai sprite yang sama dengan popup. Es belum punya aset (opsional).
        missing += Fill(so, "potatoIcon", "Assets/object/potato (3).png", false, report);
        missing += Fill(so, "seedIcon", "Assets/object/bibit.png", false, report);
        missing += Fill(so, "iceIcon", "Assets/UI/MarsUI/icons/icon_ice.png", false, report, true);

        // Ikon resource dan tombol dari pack Pixel UI Sci-Fi.
        missing += Fill(so, "waterIcon", Icons + "fuel.png", false, report);
        missing += Fill(so, "oxygenIcon", Icons + "shield.png", false, report);
        missing += Fill(so, "energyIcon", Icons + "energy.png", false, report);
        missing += Fill(so, "playIcon", Icons + "play.png", false, report);
        missing += Fill(so, "pauseIcon", Icons + "pause.png", false, report);
        missing += Fill(so, "gearIcon", Icons + "gear.png", false, report);
        missing += Fill(so, "lockIcon", Icons + "lock.png", false, report);
        missing += Fill(so, "closeIcon", Icons + "cross.png", false, report);
        missing += Fill(so, "arrowIcon", Icons + "arrow_right.png", false, report);

        // Potret astronot untuk dialog ending (mulut terbuka dan tertutup).
        missing += Fill(so, "playerPortraitOpen", "Assets/object/1.png", false, report);
        missing += Fill(so, "playerPortraitClosed", "Assets/object/2.png", false, report);

        // Latar Main Menu (percikan api digambar lewat kode, jadi hanya satu gambar).
        missing += Fill(so, "menuBackground1", "Assets/object/mainmenu1.png", false, report);

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(skin);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorGUIUtility.PingObject(skin);

        string header = (created ? "MarsUISkin.asset dibuat di " : "MarsUISkin.asset diperbarui di ") + SkinPath + ".\n" +
            "Slot yang sudah terisi tidak ditimpa.\n\n";
        string footer = missing == 0
            ? "Semua slot terisi. Tekan Play untuk melihat hasilnya."
            : "Ada slot yang belum terisi (lihat daftar). UI tetap jalan: slot kosong memakai pengganti atau tampilan polos.";

        Debug.Log("[Mars UI Skin]\n" + header + report + footer);
        EditorUtility.DisplayDialog("Mars UI Skin", header + report + footer, "OK");
    }

    // Mengisi satu slot bila masih kosong. Mengembalikan 1 bila slot tetap kosong (sprite tidak ditemukan), selain itu 0.
    private static int Fill(SerializedObject so, string field, string path, bool checkBorder, StringBuilder report, bool optional = false)
    {
        SerializedProperty prop = so.FindProperty(field);
        if (prop == null)
        {
            report.AppendLine("- KESALAHAN: field '" + field + "' tidak ada di MarsUISkin.");
            return 1;
        }

        if (prop.objectReferenceValue != null) return 0; // jangan timpa pilihan developer

        Sprite sprite = LoadSprite(path);
        if (sprite == null)
        {
            report.AppendLine(optional
                ? "- Belum ada: " + path + " (opsional; sementara memakai ikon bawaan popup)"
                : "- PERINGATAN: sprite tidak ditemukan: " + path);
            return 1;
        }

        prop.objectReferenceValue = sprite;

        if (checkBorder && sprite.border == Vector4.zero)
            report.AppendLine("- Catatan: " + path + " belum punya border 9-slice. Jalankan Mars > Apply HUD Skin dulu agar bingkai tidak melar.");

        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && importer.filterMode != FilterMode.Point)
            report.AppendLine("- Catatan: " + path + " memakai filter " + importer.filterMode + " (pixel art biasanya Point agar tajam). Tidak diubah otomatis.");

        return 0;
    }

    // Sprite Single maupun Multiple (potato dan bibit berupa Multiple): ambil sprite pertama dari aset.
    private static Sprite LoadSprite(string path)
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            Sprite sprite = asset as Sprite;
            if (sprite != null) return sprite;
        }
        return null;
    }
}
#endif
