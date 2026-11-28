using System;
using UnityEngine;

/// <summary>
/// Menyambungkan audio ke event yang SUDAH ada di sistem game (resource, hari, suit, kesehatan, Game Over, tutorial,
/// Solar Panel), sehingga skrip-skrip itu tidak perlu diubah. Dibuat dan dipanggil oleh AudioManager; dipasang ulang
/// setiap scene dimuat. Suara yang tergantung pada objek tertentu (pintu, mesin, petak tanam) dipanggil langsung dari objeknya.
/// </summary>
internal sealed class AudioEventBinder
{
    private AudioManager manager;

    private ResourceManager resources;
    private TimeManager time;
    private SuitSystem suit;
    private HealthSystem health;
    private GameOverManager gameOver;
    private TutorialManager tutorial;
    private bool solarBound;

    // Tingkat peringatan terakhir per resource: 0 normal, 1 menipis, 2 kritis, -1 belum diketahui.
    private readonly int[] alertLevels = new int[Enum.GetValues(typeof(ResourceType)).Length];
    private float lastHealth = -1f;

    public void Bind(AudioManager owner)
    {
        Unbind();
        manager = owner;

        // Scene tanpa SuitSystem (Main Menu) tidak boleh mewarisi suara napas dari scene game.
        AudioManager.StopLoop(SfxId.Suit_Breath_Loop, manager);

        for (int i = 0; i < alertLevels.Length; i++) alertLevels[i] = -1;
        lastHealth = -1f;

        resources = ResourceManager.Instance;
        if (resources != null) resources.OnResourceChanged += HandleResourceChanged;

        time = TimeManager.Instance;
        if (time != null)
        {
            time.OnDayStarted += HandleDayStarted;
            time.OnDayTimeEnded += HandleDayEnded;
        }

        suit = SuitSystem.Instance;
        if (suit != null)
        {
            suit.OnEquippedChanged += HandleSuitEquipped;
            suit.OnOutdoorChanged += HandleOutdoorChanged;
            suit.OnSuitOxygenEmpty += HandleSuitOxygenEmpty;
            ApplyOutdoorState(suit.IsOutdoors);
        }

        health = HealthSystem.Instance;
        if (health != null) health.OnHealthChanged += HandleHealthChanged;

        gameOver = GameOverManager.Instance;
        if (gameOver != null) gameOver.OnGameOver += HandleGameOver;

        tutorial = TutorialManager.Instance;
        if (tutorial != null)
        {
            tutorial.OnStepCompleted += HandleTutorialStep;
            tutorial.OnTutorialFinished += HandleTutorialFinished;
        }

        SolarPanel.OnArrayDamagedChanged += HandleSolarDamaged;
        solarBound = true;
    }

    public void Unbind()
    {
        if (resources != null) resources.OnResourceChanged -= HandleResourceChanged;

        if (time != null)
        {
            time.OnDayStarted -= HandleDayStarted;
            time.OnDayTimeEnded -= HandleDayEnded;
        }

        if (suit != null)
        {
            suit.OnEquippedChanged -= HandleSuitEquipped;
            suit.OnOutdoorChanged -= HandleOutdoorChanged;
            suit.OnSuitOxygenEmpty -= HandleSuitOxygenEmpty;
        }

        if (health != null) health.OnHealthChanged -= HandleHealthChanged;
        if (gameOver != null) gameOver.OnGameOver -= HandleGameOver;

        if (tutorial != null)
        {
            tutorial.OnStepCompleted -= HandleTutorialStep;
            tutorial.OnTutorialFinished -= HandleTutorialFinished;
        }

        if (solarBound)
        {
            SolarPanel.OnArrayDamagedChanged -= HandleSolarDamaged;
            solarBound = false;
        }

        resources = null;
        time = null;
        suit = null;
        health = null;
        gameOver = null;
        tutorial = null;
    }

    // ---------- Resource: bunyi saat memburuk melewati batas menipis atau kritis ----------

    private void HandleResourceChanged(ResourceType type, float amount, float max)
    {
        if (type == ResourceType.Ice || max <= 0f) return;

        AudioConfig config = AudioConfig.Active;
        if (config == null || !config.general.resourceAlerts) return;

        GameConfig game = GameConfig.Active;
        float warn = game != null ? game.warnings.warnFraction : 0.3f;
        float danger = game != null ? game.warnings.dangerFraction : 0.1f;

        float fraction = amount / max;
        int level = fraction <= danger ? 2 : fraction <= warn ? 1 : 0;

        int index = (int)type;
        int previous = alertLevels[index];
        alertLevels[index] = level;

        // Hanya saat keadaan memburuk, dan bukan pembacaan pertama.
        if (previous < 0 || level <= previous) return;

        if (type == ResourceType.SuitOxygen)
            AudioManager.Play(level == 2 ? SfxId.Suit_Oxygen_Critical : SfxId.Suit_Oxygen_Low);
        else
            AudioManager.Play(level == 2 ? SfxId.Alert_Critical : SfxId.Alert_Warning);
    }

    // ---------- Hari ----------

    private void HandleDayStarted(int day) => AudioManager.Play(SfxId.Day_Start);

    private void HandleDayEnded() => AudioManager.Play(SfxId.Day_End);

    // ---------- Suit dan Outdoor ----------

    private void HandleSuitEquipped(bool equipped) =>
        AudioManager.Play(equipped ? SfxId.Suit_Equip : SfxId.Suit_Unequip);

    private void HandleOutdoorChanged(bool outdoors)
    {
        AudioManager.Play(outdoors ? SfxId.Airlock_Exit : SfxId.Airlock_Enter);
        ApplyOutdoorState(outdoors);
    }

    private void ApplyOutdoorState(bool outdoors)
    {
        AudioManager.SetAmbience(outdoors ? AmbienceId.Outdoor : AmbienceId.Habitat);

        if (outdoors) AudioManager.StartLoop(SfxId.Suit_Breath_Loop, manager);
        else AudioManager.StopLoop(SfxId.Suit_Breath_Loop, manager);
    }

    private void HandleSuitOxygenEmpty() => AudioManager.Play(SfxId.Suit_Oxygen_Empty);

    // ---------- Survival ----------

    private void HandleHealthChanged(float current, float max)
    {
        if (lastHealth >= 0f && current < lastHealth - 0.001f) AudioManager.Play(SfxId.Survival_Hurt);
        lastHealth = current;
    }

    private void HandleGameOver(GameOverReason reason) => AudioManager.GameOver();

    // ---------- Solar Panel ----------

    private void HandleSolarDamaged(bool damaged) =>
        AudioManager.Play(damaged ? SfxId.Solar_Damaged : SfxId.Solar_Repaired);

    // ---------- Tutorial ----------

    private void HandleTutorialStep(TutorialStepData step, int index) => AudioManager.Play(SfxId.Tutorial_Step_Done);

    private void HandleTutorialFinished(bool completed) => AudioManager.Play(SfxId.Tutorial_Complete);
}
