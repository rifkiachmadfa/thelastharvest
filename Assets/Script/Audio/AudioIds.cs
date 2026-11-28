/// <summary>
/// Daftar semua efek suara (SFX) game. Satu ID = satu slot di AudioConfig (Assets/Resources/AudioConfig.asset).
/// Nama file klip untuk tombol Mars > Audio > Auto-Assign Clips mengikuti nama ID dalam huruf kecil,
/// misalnya Door_Open -> door_open.wav, door_open_01.wav, door_open_02.wav.
/// PENTING: tambahkan ID baru di AKHIR daftar. Mengubah urutan membuat isi AudioConfig yang sudah ada bergeser.
/// </summary>
public enum SfxId
{
    // ---- UI ----
    Ui_Click,
    Ui_Hover,
    Ui_Back,
    Ui_Denied,
    Ui_Select,
    Ui_Panel_Open,
    Ui_Panel_Close,

    // ---- Pintu dan airlock ----
    Door_Open,
    Door_Close,
    Door_Denied,
    Airlock_Exit,
    Airlock_Enter,

    // ---- Astronaut Suit ----
    Suit_Equip,
    Suit_Unequip,
    Suit_Refill,
    Suit_Breath_Loop,
    Suit_Oxygen_Low,
    Suit_Oxygen_Critical,
    Suit_Oxygen_Empty,

    // ---- Water Purifier ----
    Purifier_Open,
    Purifier_Start,
    Purifier_Loop,
    Purifier_Done,

    // ---- Oxygen Generator ----
    Generator_Open,
    Generator_On,
    Generator_Off,
    Generator_Loop,

    // ---- Solar Panel ----
    Solar_Panel_Open,
    Solar_Damaged,
    Solar_Repaired,

    // ---- Storage ----
    Storage_Open,
    Storage_Close,
    Storage_Store,
    Storage_Take,

    // ---- Farming ----
    Farm_Plant,
    Farm_Water,
    Farm_Grow,
    Farm_Ready,
    Farm_Harvest,
    Farm_Denied,

    // ---- Es dan item ----
    Ice_Gather_Loop,
    Ice_Gather_Done,
    Item_Eat,

    // ---- Minigame kabel ----
    Wiring_Open,
    Wiring_Grab,
    Wiring_Connect,
    Wiring_Wrong,
    Wiring_Success,

    // ---- Dialog ----
    Dialogue_Open,
    Dialogue_Next,
    Dialogue_Close,
    Dialogue_Blip,
    Dialogue_Tars_Open,
    Dialogue_Tars_Blip,

    // ---- TARS ----
    Tars_Notify,
    Tars_Warning,
    Tars_Critical,

    // ---- Survival ----
    Alert_Warning,
    Alert_Critical,
    Survival_Heartbeat,
    Survival_Hurt,
    Survival_Game_Over,

    // ---- Hari dan tidur ----
    Day_Start,
    Day_End,
    Sleep_Start,
    Sleep_Wake_Up,

    // ---- Tutorial dan ending ----
    Tutorial_Step_Done,
    Tutorial_Complete,
    Ending_Victory
}

/// <summary>Musik latar. Nama file untuk Auto-Assign: music_mainmenu, music_gameplay, music_game_over, music_victory.</summary>
public enum MusicId
{
    None = 0,
    MainMenu = 1,
    Gameplay = 2,
    Game_Over = 3,
    Victory = 4
}

/// <summary>Suara lingkungan berlapis di bawah musik. Nama file: ambience_habitat, ambience_outdoor.</summary>
public enum AmbienceId
{
    None = 0,
    Habitat = 1,
    Outdoor = 2
}
