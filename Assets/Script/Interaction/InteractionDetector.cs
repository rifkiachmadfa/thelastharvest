using UnityEngine;

/// <summary>
/// Dipasang di Player. Mencari objek IInteractable terdekat dan memanggilnya saat tombol E ditekan.
/// Bila pemain memilih slot tas (tombol 1 sampai 3, InventorySystem), E memakai item: lebih dulu pada objek
/// penerima di dekatnya (IItemReceiver, misalnya tanam bibit), lalu aksi bawaan item (makan kentang saat lapar);
/// bila tidak ada yang cocok, E tetap berinteraksi biasa. Panel storage atau panel mesin terbuka = tidak ada aksi.
/// Setelah waktu hari habis (TimeManager.IsDayOver) hanya Bed yang bisa diinteraksi; interaksi lain ditolak dan
/// TARS meminta pemain tidur.
/// </summary>
public class InteractionDetector : MonoBehaviour
{
    [Header("Detection")]
    [SerializeField] private float interactionRadius = 1f;
    [SerializeField] private Vector2 detectionOffset = Vector2.zero;
    [SerializeField] private LayerMask interactableLayer;

    [Header("Input")]
    [SerializeField] private KeyCode interactKey = KeyCode.E;

    [Header("Waktu habis (hanya Bed yang bisa dipakai)")]
    [Tooltip("Opsional. Bila kosong dicari otomatis di scene.")]
    [SerializeField] private DialogueUI dialogueUI;
    [SerializeField] private string mustSleepSpeaker = "TARS";
    [SerializeField, TextArea] private string mustSleepMessage =
        "Hari sudah berakhir. Anda harus tidur dulu sebelum melakukan hal lain. Kembalilah ke tempat tidur di Control Room.";
    [SerializeField] private string mustSleepPrompt = "Harus tidur dulu";
    [SerializeField, Min(0f)] private float mustSleepCooldown = 0.3f;

    private readonly Collider2D[] hitBuffer = new Collider2D[8];
    private float nextMustSleepTime;
    private ContactFilter2D filter;

    /// <summary>Objek interaktif terdekat saat ini (null jika tidak ada).</summary>
    public IInteractable CurrentTarget { get; private set; }

    /// <summary>Teks prompt aksi yang akan terjadi bila E ditekan sekarang (null jika tidak ada aksi).</summary>
    public string CurrentPrompt { get; private set; }

    private enum ActionKind { None, ItemOnTarget, DefaultItem, Interact }

    // Menimpa nilai Inspector dengan GameConfig. Tanpa asset config, nilai Inspector tetap dipakai.
    private void ApplyConfig()
    {
        GameConfig config = GameConfig.Active;
        if (config == null) return;

        interactionRadius = config.player.interactionRadius;
        mustSleepCooldown = config.player.reinteractCooldown;
    }

    private void Awake()
    {
        ApplyConfig();
        filter = new ContactFilter2D();
        filter.SetLayerMask(interactableLayer);
        filter.useTriggers = true;
    }

    private void Start()
    {
        if (dialogueUI == null) dialogueUI = FindFirstObjectByType<DialogueUI>();
    }

    private void Update()
    {
        bool dayOver = TimeManager.Instance != null && TimeManager.Instance.IsDayOver;

        CurrentTarget = FindClosestInteractable(dayOver);
        CurrentPrompt = null;

        if (StorageUI.IsOpen || MachinePanelUI.IsOpen || PauseMenuUI.IsOpen) return;

        InventorySystem inventory = InventorySystem.Instance;
        ActionKind kind = ActionKind.None;
        ItemType item = default;
        IItemReceiver receiver = null;

        if (inventory != null && inventory.HasSelection && inventory.CanAcceptInput)
        {
            item = inventory.Selected;
            receiver = CurrentTarget as IItemReceiver;

            if (receiver != null && CurrentTarget.CanInteract(gameObject) && receiver.CanUseItem(item))
            {
                kind = ActionKind.ItemOnTarget;
                CurrentPrompt = receiver.GetItemPrompt(item);
            }
            else if (inventory.CanUseDefault(item))
            {
                kind = ActionKind.DefaultItem;
                CurrentPrompt = inventory.GetDefaultPrompt(item);
            }
        }

        if (kind == ActionKind.None && CurrentTarget != null && CurrentTarget.CanInteract(gameObject))
        {
            kind = ActionKind.Interact;
            CurrentPrompt = CurrentTarget.InteractionPrompt;
        }

        // Waktu hari habis: hanya Bed yang boleh dipakai. Objek lain dan aksi item (makan, tanam, dsb.) ditolak.
        if (dayOver)
        {
            if (CurrentTarget is Bed && CurrentTarget.CanInteract(gameObject))
            {
                kind = ActionKind.Interact;
                CurrentPrompt = CurrentTarget.InteractionPrompt;
            }
            else if (kind != ActionKind.None)
            {
                CurrentPrompt = mustSleepPrompt;
                if (Input.GetKeyDown(interactKey)) ShowMustSleepMessage();
                return;
            }
        }

        if (kind == ActionKind.None || !Input.GetKeyDown(interactKey)) return;

        switch (kind)
        {
            case ActionKind.ItemOnTarget: receiver.UseItem(gameObject, item); break;
            case ActionKind.DefaultItem: inventory.UseDefault(item); break;
            default: CurrentTarget.Interact(gameObject); break;
        }
    }

    private void ShowMustSleepMessage()
    {
        if (Time.time < nextMustSleepTime) return;

        AudioManager.Play(SfxId.Ui_Denied);

        if (dialogueUI == null)
        {
            Debug.Log("InteractionDetector: " + mustSleepMessage);
            return;
        }

        if (dialogueUI.IsOpen) return;

        dialogueUI.Show(mustSleepSpeaker, new[] { mustSleepMessage },
            () => nextMustSleepTime = Time.time + mustSleepCooldown);
    }

    // preferBed: saat waktu habis, Bed di jangkauan dipilih lebih dulu walau ada objek lain yang lebih dekat.
    private IInteractable FindClosestInteractable(bool preferBed)
    {
        Vector2 center = (Vector2)transform.position + detectionOffset;
        int count = Physics2D.OverlapCircle(center, interactionRadius, filter, hitBuffer);

        IInteractable closest = null;
        float closestDistance = float.MaxValue;
        IInteractable closestBed = null;
        float closestBedDistance = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            IInteractable candidate = hitBuffer[i].GetComponentInParent<IInteractable>();
            if (candidate == null) continue;

            float distance = ((Vector2)hitBuffer[i].transform.position - center).sqrMagnitude;
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = candidate;
            }

            if (candidate is Bed && distance < closestBedDistance)
            {
                closestBedDistance = distance;
                closestBed = candidate;
            }
        }

        return preferBed && closestBed != null ? closestBed : closest;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere((Vector2)transform.position + detectionOffset, interactionRadius);
    }
}
