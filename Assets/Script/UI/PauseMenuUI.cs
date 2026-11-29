using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menu jeda di scene game. Dibuka dengan Esc atau ikon gear di kiri atas panel resource. Tampilannya sama dengan Main Menu
/// (MainMenuUI), tetapi tombol PLAY diganti RESUME; SETTINGS dan CREDITS tetap ada. Esc di Settings/Credits kembali
/// ke menu, Esc di menu melanjutkan game.
/// Selama terbuka: Time.timeScale = 0, TimeManager.ExternalPause aktif, dan gerakan Player dikunci. Scene tidak
/// dimuat ulang, jadi stok dan keadaan dunia tidak berubah.
/// Menu tidak bisa dibuka saat panel storage/mesin terbuka (Esc menutup panelnya), saat minigame kabel, transisi
/// tidur, atau Game Over, dan tidak pernah tampil selama Main Menu ada.
/// Dibuat otomatis di setiap scene yang memiliki TimeManager, jadi scene tidak perlu diedit.
/// </summary>
[DefaultExecutionOrder(-1000)] // membaca Esc sebelum panel lain menutup dirinya di frame yang sama
public class PauseMenuUI : MonoBehaviour
{
    private const int IconSortingOrder = 40;   // di atas HUD
    private const int MenuSortingOrder = 900;  // di atas semua UI game, di bawah layar Game Over
    private const float IconSize = 64f;

    private enum Page { Main, Settings, Credits }

    /// <summary>True selama menu jeda tampil. Sistem yang membaca input harus diam saat ini true.</summary>
    public static bool IsOpen { get; private set; }

    private static PauseMenuUI instance;

    private TimeManager time;
    private PlayerMovement player;

    private RectTransform icon;
    private GameObject menuRoot;
    private GameObject mainPage;
    private GameObject creditsPage;
    private SettingsPanelUI settings;
    private Page page;

    private float previousTimeScale = 1f;
    private bool previousExternalPause;
    private bool previousMovementEnabled;

    // ---------- Pembuatan otomatis ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsOpen = false;
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Hanya scene game (punya TimeManager); Main Menu tidak memerlukan menu jeda.
        if (instance != null || FindFirstObjectByType<TimeManager>() == null) return;

        new GameObject("PauseMenu").AddComponent<PauseMenuUI>();
    }

    private void Awake()
    {
        instance = this;
        GameSettings.EnsureInitialized();
        BuildIcon();
        BuildMenu();
    }

    private void Start()
    {
        time = TimeManager.Instance;
        player = FindFirstObjectByType<PlayerMovement>();
    }

    private void OnDestroy()
    {
        if (instance != this) return;

        if (IsOpen) Time.timeScale = 1f; // jangan tinggalkan game membeku
        IsOpen = false;
        instance = null;
    }

    private void Update()
    {
        if (IsOpen)
        {
            if (!Input.GetKeyDown(KeyCode.Escape)) return;

            if (page == Page.Main) Resume();
            else GoBack();
            return;
        }

        bool canPause = CanPause();
        if (icon.gameObject.activeSelf != canPause) icon.gameObject.SetActive(canPause);

        if (canPause && Input.GetKeyDown(KeyCode.Escape)) Open();
    }

    /// <summary>True bila posisi layar berada di atas ikon gear (agar klik ikon tidak ikut melanjutkan dialog).</summary>
    public static bool IsPointerOverIcon(Vector2 screenPosition)
    {
        return instance != null && instance.icon != null && instance.icon.gameObject.activeInHierarchy &&
               RectTransformUtility.RectangleContainsScreenPoint(instance.icon, screenPosition, null);
    }

    // ---------- Jeda ----------

    private bool CanPause()
    {
        if (MainMenuUI.IsShown) return false;
        if (StorageUI.IsOpen || MachinePanelUI.IsOpen) return false;
        if (time != null && time.ExternalPause) return false; // tidur, minigame kabel, atau Game Over

        GameOverManager gameOver = GameOverManager.Instance;
        return gameOver == null || !gameOver.IsGameOver;
    }

    private void Open()
    {
        if (IsOpen || !CanPause()) return;

        IsOpen = true;
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;

        if (time != null)
        {
            previousExternalPause = time.ExternalPause;
            time.ExternalPause = true;
        }

        if (player != null)
        {
            previousMovementEnabled = player.MovementEnabled;
            player.MovementEnabled = false;
        }

        icon.gameObject.SetActive(false);
        menuRoot.SetActive(true);
        ShowPage(Page.Main);
        ClearSelection();
        AudioManager.Play(SfxId.Ui_Click);
    }

    private void Resume()
    {
        if (!IsOpen) return;

        menuRoot.SetActive(false);
        ClearSelection();

        Time.timeScale = previousTimeScale;
        if (time != null) time.ExternalPause = previousExternalPause;
        if (player != null) player.MovementEnabled = previousMovementEnabled;

        IsOpen = false;
        AudioManager.Play(SfxId.Ui_Panel_Close);
    }

    // Tombol yang masih "terpilih" akan ikut tertekan oleh Spasi/Enter, jadi pilihan dikosongkan.
    private static void ClearSelection()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    // ---------- Navigasi ----------

    private void ShowPage(Page target)
    {
        page = target;
        mainPage.SetActive(target == Page.Main);
        settings.Root.SetActive(target == Page.Settings);
        creditsPage.SetActive(target == Page.Credits);

        if (target == Page.Settings) settings.RefreshAll();
    }

    private void GoBack()
    {
        if (page == Page.Settings) GameSettings.Save();
        ShowPage(Page.Main);
    }

    private void PlayClick()
    {
        AudioManager.Play(SfxId.Ui_Click);
    }

    // ---------- Pembuatan UI ----------

    private void BuildIcon()
    {
        Canvas canvas = MarsUITheme.CreateOverlayCanvas("PauseIconCanvas", transform, IconSortingOrder, true);

        Sprite gear = MarsUISkin.Gear;
        Button button = MarsMenuUi.CreateButton("PauseButton", canvas.transform, gear != null ? string.Empty : "MENU", 20, Open);
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        // Bagian atas, tepat di samping kiri panel resource (lebar panel 340 dengan margin 20), sejajar tepi atasnya.
        icon = button.GetComponent<RectTransform>();
        icon.anchorMin = Vector2.one;
        icon.anchorMax = Vector2.one;
        icon.pivot = Vector2.one;
        icon.anchoredPosition = new Vector2(-372f, -20f);
        icon.sizeDelta = new Vector2(IconSize, IconSize);

        if (gear != null) MarsUISkin.AddIcon(icon, "Icon", gear, Vector2.zero, 44f, MarsUITheme.TextPrimary);

        icon.gameObject.SetActive(false); // baru ditampilkan Update bila menu jeda memang boleh dibuka
    }

    private void BuildMenu()
    {
        Canvas canvas = MarsUITheme.CreateOverlayCanvas("PauseMenuCanvas", transform, MenuSortingOrder, true);
        menuRoot = canvas.gameObject;
        RectTransform canvasRect = canvas.GetComponent<RectTransform>();

        // Menutup layar game sekaligus menahan klik agar tidak tembus ke UI di belakang.
        Image blocker = MarsMenuUi.CreateImage("Blocker", canvasRect, MarsUITheme.PanelDeep);
        MarsMenuUi.Stretch(blocker.rectTransform);
        blocker.raycastTarget = true;

        MainMenuUI.BuildMenuBackground(canvasRect);

        Button resume;
        mainPage = MainMenuUI.BuildMainPage(canvasRect, MainMenuUI.TitleMain, MainMenuUI.TitleSub, MainMenuUI.Tagline,
            "RESUME", Resume,
            () => { PlayClick(); ShowPage(Page.Settings); },
            () => { PlayClick(); ShowPage(Page.Credits); },
            out resume);
        settings = new SettingsPanelUI(canvasRect, GoBack, PlayClick);
        creditsPage = MainMenuUI.BuildCreditsPage(canvasRect, GoBack);

        menuRoot.SetActive(false);
    }
}
