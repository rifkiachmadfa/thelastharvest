using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hotbar tas di bawah tengah layar: tiga slot (1 Kentang, 2 Es, 3 Bibit) dengan jumlah di tas. Slot yang
/// dipilih (tombol 1 sampai 3) menyala. Seluruh tampilan dibuat lewat kode saat Awake di bawah Canvas, jadi hanya
/// perlu dipasang pada objek Canvas (menu Mars > Setup Inventory and Storage). Hanya tampilan: membaca InventorySystem.
/// </summary>
public class InventoryHotbarUI : MonoBehaviour
{
    [SerializeField] private Canvas canvas;

    private static readonly ItemType[] Items = { ItemType.Potato, ItemType.Ice, ItemType.Seed };
    private static readonly Color NormalColor = MarsUITheme.Panel;
    private static readonly Color SelectedColor = MarsUITheme.Accent;

    // Slot yang tidak dipilih diredupkan saat memakai skin sprite (USULAN).
    private static readonly Color UnselectedTint = new Color(0.6f, 0.6f, 0.6f, 1f);

    private readonly Image[] slotImages = new Image[3];
    private readonly Image[] slotIcons = new Image[3];
    private readonly Text[] slotTexts = new Text[3];
    private bool useIcons;
    private InventorySystem inventory;

    private void Awake()
    {
        if (canvas == null) canvas = GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("InventoryHotbarUI: Canvas tidak ditemukan. Pasang komponen ini pada Canvas.", this);
            enabled = false;
            return;
        }

        BuildUI();
    }

    private void Start()
    {
        inventory = InventorySystem.Instance;
        if (inventory == null)
        {
            Debug.LogError("InventoryHotbarUI: InventorySystem tidak ada di scene. Jalankan menu Mars > Setup Inventory and Storage.", this);
            enabled = false;
            return;
        }

        inventory.OnChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (inventory != null) inventory.OnChanged -= Refresh;
    }

    private void Refresh()
    {
        for (int i = 0; i < Items.Length; i++)
        {
            ItemType item = Items[i];
            bool selected = inventory.HasSelection && inventory.Selected == item;

            if (useIcons)
            {
                // Mode ikon: latar slot bergaya tombol Setting (polos + garis tepi); slot terpilih memakai warna sorot,
                // slot lain warna normal dan ikonnya diredupkan. Isi slot = ikon dan jumlah di tas.
                Color tint = selected ? Color.white : UnselectedTint;
                slotImages[i].color = selected ? MarsUITheme.ButtonHover : MarsUITheme.ButtonNormal;
                slotIcons[i].color = tint;
                slotTexts[i].color = selected ? MarsUITheme.TextPrimary : MarsUITheme.TextMuted;
                slotTexts[i].text = inventory.GetBag(item).ToString();
                continue;
            }

            slotImages[i].color = selected ? SelectedColor : NormalColor;
            slotTexts[i].color = selected ? MarsUITheme.TextOnAccent : MarsUITheme.TextPrimary;
            slotTexts[i].text = (i + 1) + "  " + InventorySystem.NameOf(item) + "\n" + inventory.GetBag(item);
        }
    }

    private void BuildUI()
    {
        useIcons = MarsUISkin.IsReady;

        GameObject root = new GameObject("InventoryHotbar", typeof(RectTransform));
        root.transform.SetParent(canvas.transform, false);
        root.transform.SetAsFirstSibling(); // di belakang dialog dan fade
        RectTransform rootRect = (RectTransform)root.transform;
        rootRect.anchorMin = new Vector2(0.5f, 0f);
        rootRect.anchorMax = new Vector2(0.5f, 0f);
        rootRect.pivot = new Vector2(0.5f, 0f);
        rootRect.anchoredPosition = new Vector2(0f, 20f);
        rootRect.sizeDelta = new Vector2(480f, 80f);

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        for (int i = 0; i < Items.Length; i++)
        {
            GameObject slot = new GameObject("Slot" + (i + 1), typeof(RectTransform), typeof(Image));
            slot.transform.SetParent(root.transform, false);
            RectTransform r = (RectTransform)slot.transform;
            r.anchorMin = new Vector2(0.5f, 0.5f);
            r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2((i - 1) * 160f, 0f);
            r.sizeDelta = new Vector2(150f, 80f);

            Image image = slot.GetComponent<Image>();
            image.raycastTarget = false;
            if (useIcons) MarsUITheme.StyleIconBackground(image);
            else MarsUITheme.AddBorder(slot, 3f);
            slotImages[i] = image;

            if (useIcons)
            {
                // Ikon item dari Assets (kentang, es, bibit) di kiri, nomor tombol kecil di pojok kiri atas.
                slotIcons[i] = MarsUISkin.AddIcon(slot.transform, "Icon", MarsUISkin.ItemIcon(Items[i]),
                    new Vector2(-42f, -4f), 44f, Color.white);

                GameObject keyGO = new GameObject("Key", typeof(RectTransform), typeof(Text));
                keyGO.transform.SetParent(slot.transform, false);
                Text keyText = keyGO.GetComponent<Text>();
                keyText.font = font;
                keyText.fontSize = 16;
                keyText.fontStyle = FontStyle.Bold;
                keyText.alignment = TextAnchor.UpperRight;
                keyText.color = MarsUITheme.TextPrimary;
                keyText.text = (i + 1).ToString();
                keyText.raycastTarget = false;
                RectTransform kr = keyText.rectTransform;
                kr.anchorMin = new Vector2(1f, 1f);
                kr.anchorMax = new Vector2(1f, 1f);
                kr.pivot = new Vector2(1f, 1f);
                kr.anchoredPosition = new Vector2(-8f, -6f);
                kr.sizeDelta = new Vector2(20f, 18f);
            }

            GameObject textGO = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGO.transform.SetParent(slot.transform, false);
            Text text = textGO.GetComponent<Text>();
            text.font = font;
            text.fontSize = 24;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            RectTransform tr = text.rectTransform;
            if (useIcons)
            {
                // Jumlah di sisi kanan, ikon di sisi kiri.
                text.fontSize = 22;
                tr.anchorMin = new Vector2(0.38f, 0f);
                tr.anchorMax = new Vector2(1f, 1f);
                tr.offsetMin = new Vector2(0f, 8f);
                tr.offsetMax = new Vector2(-8f, -8f);
            }
            else
            {
                tr.anchorMin = Vector2.zero;
                tr.anchorMax = Vector2.one;
                tr.offsetMin = new Vector2(5f, 5f);
                tr.offsetMax = new Vector2(-5f, -5f);
            }
            slotTexts[i] = text;
        }
    }
}
