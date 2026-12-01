using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BackpackUIManager : MonoBehaviour
{
    public static BackpackUIManager instance;

    [Header("Hotbar Slots")]
    [Tooltip("The Image on each of the four hotbar slots. These four slots are styled at runtime.")]
    public Image[] slotIcons = new Image[4];

    [Header("Custom Icons (Optional)")]
    [Tooltip("Optional icon for each hotbar slot. When assigned, it is shown in that slot instead of the item's own icon.")]
    public Sprite[] slotCustomIcons = new Sprite[4];

    [Tooltip("Optional icons matched by item name. These take priority over everything else, so you can give any item a custom icon without editing its prefab.")]
    public List<ItemIconOverride> itemIconOverrides = new List<ItemIconOverride>();

    [Tooltip("Icon shown for items that have no icon of their own and no override. Leave empty to show the item's initials instead.")]
    public Sprite fallbackItemIcon;

    [Header("Slot Style")]
    [Tooltip("Border color of an idle slot.")]
    public Color frameColor = new Color(0.12f, 0.12f, 0.15f, 1f);

    [Tooltip("Border color of the selected / equipped slot.")]
    public Color selectedFrameColor = new Color(1f, 0.78f, 0.25f, 1f);

    [Tooltip("Inner color of every slot.")]
    public Color backgroundColor = new Color(0.22f, 0.22f, 0.26f, 1f);

    [Tooltip("Tint applied to item icons.")]
    public Color iconTint = Color.white;

    [Tooltip("Color of the initials shown for items without an icon.")]
    public Color initialsColor = new Color(0.92f, 0.92f, 0.95f, 1f);

    [Tooltip("Color of the small slot number in the corner.")]
    public Color slotNumberColor = new Color(1f, 1f, 1f, 0.35f);

    [Min(0f)]
    [Tooltip("How thick the border is, in slot pixels.")]
    public float frameInset = 4f;

    [Min(0f)]
    [Tooltip("Space between the slot edge and the item icon, in slot pixels.")]
    public float iconPadding = 12f;

    [Tooltip("Show a small 1-4 label in the corner of each slot.")]
    public bool showSlotNumbers = true;

    [Tooltip("Show the item's initials when it has no icon.")]
    public bool showInitialsWhenNoIcon = true;

    [Header("Runtime Hotbar")]
    [Tooltip("Rebuilds the four hotbar slots at runtime so they are always visible on the main HUD.")]
    public bool buildRuntimeHotbar = true;

    [Tooltip("Background color of the hotbar strip.")]
    public Color hotbarPanelColor = new Color(0.04f, 0.05f, 0.07f, 0.78f);

    [Tooltip("Background color of the STASH button shown while an inventory item is in the hand.")]
    public Color stashButtonColor = new Color(1f, 0.78f, 0.25f, 1f);

    private const int VisibleSlotCount = 4;
    private const float HotbarSlotSize = 132f;
    private const float HotbarSlotSpacing = 10f;
    private const float HotbarPadding = 10f;
    private const float HotbarBottomOffset = 30f;
    private const float StashButtonWidth = 420f;
    private const float StashButtonHeight = 66f;
    private const float StashButtonGap = 12f;

    private RectTransform hotbarRoot;
    private Button stashButton;
    private TMP_Text stashButtonLabel;
    private bool runtimeHotbarBuilt;
    private Sprite roundedSprite;

    /// <summary>
    /// One optional icon that replaces the icon of a named item.
    /// The name is matched against PlayerInventory.GetItemIdentifier.
    /// </summary>
    [Serializable]
    public class ItemIconOverride
    {
        [Tooltip("Item name, for example 'Apple' or 'Wooden Sword'.")]
        public string itemName;

        [Tooltip("Icon shown whenever this item is in the hotbar.")]
        public Sprite icon;
    }

    private sealed class SlotVisual
    {
        public Image Frame;
        public Image Background;
        public Image Icon;
        public TMP_Text Initials;
        public TMP_Text SlotNumber;
    }

    private readonly Dictionary<int, SlotVisual> slotVisuals = new Dictionary<int, SlotVisual>();
    private readonly GameObject[] lastItems = new GameObject[VisibleSlotCount];
    private bool hasItemsSnapshot;
    private int lastSelectedSlot = int.MinValue;

    void Awake()
    {
        if (instance == null) instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }

        EnsureSlotIcons();
        BuildRuntimeHotbar();
        EnsureSlotVisuals();
    }

    void Start()
    {
        RefreshUI();
        RefreshStashButton();
    }

    void Update()
    {
        RefreshSelectionHighlight();
        RefreshStashButton();

        if (PlayerInventory.instance == null) return;

        // Keep the hotbar in sync even if a pickup / drop forgets to call
        // RefreshUI directly.
        if (!hasItemsSnapshot || ItemsChanged())
            RefreshUI();
    }

    /// <summary>
    /// Finds the four slot Images from the InventorySlot components when the
    /// inspector array was not filled in.
    /// </summary>
    private void EnsureSlotIcons()
    {
        slotIcons = EnsureArraySize(slotIcons, VisibleSlotCount);
        slotCustomIcons = EnsureArraySize(slotCustomIcons, VisibleSlotCount);

        InventorySlot[] slots = GetComponentsInChildren<InventorySlot>(true);
        foreach (InventorySlot slot in slots)
        {
            if (slot == null) continue;

            int index = slot.slotIndex;
            if (index < 0 || index >= VisibleSlotCount) continue;
            if (slotIcons[index] != null) continue;

            Image icon = slot.GetComponent<Image>();
            if (icon == null) icon = slot.GetComponentInChildren<Image>(true);
            if (icon != null) slotIcons[index] = icon;
        }
    }

    private void EnsureSlotVisuals()
    {
        for (int i = 0; i < VisibleSlotCount && i < slotIcons.Length; i++)
        {
            Image frame = slotIcons[i];
            if (frame == null) continue;

            if (!slotVisuals.TryGetValue(i, out SlotVisual visual) ||
                visual == null ||
                visual.Frame != frame)
            {
                visual = BuildSlotVisual(i, frame);
                slotVisuals[i] = visual;
            }
        }
    }

    /// <summary>
    /// Builds a readable four-slot hotbar on the main HUD. The old scene
    /// slots were scaled and positioned off the bottom-left corner, which made
    /// them effectively invisible, so this runtime strip replaces them while
    /// keeping the same InventorySlot click behaviour.
    /// </summary>
    private void BuildRuntimeHotbar()
    {
        if (!buildRuntimeHotbar || runtimeHotbarBuilt) return;

        Transform mobile = transform.Find("MobileControls");
        if (mobile == null) return;

        runtimeHotbarBuilt = true;

        Transform legacy = mobile.Find("Inventory");
        if (legacy != null) legacy.gameObject.SetActive(false);

        Sprite sprite = GetRoundedSprite();

        float totalWidth = VisibleSlotCount * HotbarSlotSize +
                           (VisibleSlotCount - 1) * HotbarSlotSpacing;
        float barWidth = totalWidth + HotbarPadding * 2f;
        float barHeight = HotbarSlotSize + HotbarPadding * 2f;

        GameObject rootGo = new GameObject("Hotbar",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        rootGo.transform.SetParent(mobile, false);

        hotbarRoot = rootGo.GetComponent<RectTransform>();
        hotbarRoot.anchorMin = new Vector2(0.5f, 0f);
        hotbarRoot.anchorMax = new Vector2(0.5f, 0f);
        hotbarRoot.pivot = new Vector2(0.5f, 0f);
        hotbarRoot.anchoredPosition = new Vector2(-56f, HotbarBottomOffset);
        hotbarRoot.sizeDelta = new Vector2(barWidth, barHeight);

        Image background = rootGo.GetComponent<Image>();
        background.sprite = sprite;
        background.type = Image.Type.Sliced;
        background.color = hotbarPanelColor;
        background.raycastTarget = false;

        Image[] icons = new Image[VisibleSlotCount];
        for (int i = 0; i < VisibleSlotCount; i++)
        {
            GameObject slotGo = new GameObject("HotbarSlot_" + (i + 1),
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                typeof(Button), typeof(InventorySlot));
            slotGo.transform.SetParent(hotbarRoot, false);

            RectTransform slotRect = slotGo.GetComponent<RectTransform>();
            slotRect.anchorMin = new Vector2(0f, 0.5f);
            slotRect.anchorMax = new Vector2(0f, 0.5f);
            slotRect.pivot = new Vector2(0f, 0.5f);
            slotRect.anchoredPosition = new Vector2(
                HotbarPadding + i * (HotbarSlotSize + HotbarSlotSpacing), 0f);
            slotRect.sizeDelta = new Vector2(HotbarSlotSize, HotbarSlotSize);

            Image frame = slotGo.GetComponent<Image>();
            frame.sprite = sprite;
            frame.type = Image.Type.Sliced;
            frame.color = frameColor;
            frame.raycastTarget = true;

            Button button = slotGo.GetComponent<Button>();
            button.targetGraphic = frame;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;

            InventorySlot slot = slotGo.GetComponent<InventorySlot>();
            slot.slotIndex = i;
            icons[i] = frame;
        }

        slotIcons = icons;
        slotCustomIcons = EnsureArraySize(slotCustomIcons, VisibleSlotCount);

        BuildStashButton(mobile, sprite);
    }

    private void BuildStashButton(Transform mobile, Sprite sprite)
    {
        GameObject buttonGo = new GameObject("StashButton",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonGo.transform.SetParent(mobile, false);

        RectTransform rt = buttonGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(-56f,
            HotbarBottomOffset + HotbarSlotSize + HotbarPadding * 2f + StashButtonGap);
        rt.sizeDelta = new Vector2(StashButtonWidth, StashButtonHeight);

        Image image = buttonGo.GetComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.color = stashButtonColor;
        image.raycastTarget = true;

        stashButton = buttonGo.GetComponent<Button>();
        stashButton.targetGraphic = image;
        Navigation navigation = stashButton.navigation;
        navigation.mode = Navigation.Mode.None;
        stashButton.navigation = navigation;
        stashButton.onClick.AddListener(OnStashClicked);

        stashButtonLabel = RuntimeUI.CreateText(buttonGo.transform, "Label", "STASH ITEM",
            26f, new Color(0.06f, 0.05f, 0.03f, 1f));
        stashButtonLabel.enableAutoSizing = true;
        stashButtonLabel.fontSizeMin = 12f;
        stashButtonLabel.fontSizeMax = 26f;
        stashButtonLabel.overflowMode = TextOverflowModes.Ellipsis;
        RectTransform labelRect = stashButtonLabel.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        buttonGo.SetActive(false);
    }

    private void RefreshStashButton()
    {
        if (stashButton == null) return;

        PlayerInventory inventory = PlayerInventory.instance;
        bool show = inventory != null && inventory.HasStashableHeldItem;

        if (stashButton.gameObject.activeSelf != show)
            stashButton.gameObject.SetActive(show);

        if (show && stashButtonLabel != null)
        {
            string itemName = inventory.GetItemIdentifier(inventory.currentlyHeldModel);
            stashButtonLabel.text = string.IsNullOrEmpty(itemName)
                ? "STASH ITEM"
                : "STASH " + itemName.ToUpperInvariant();
        }
    }

    private void OnStashClicked()
    {
        if (PlayerInventory.instance != null)
            PlayerInventory.instance.StashHeldItem();

        RefreshStashButton();
        RefreshUI();
    }

    private Sprite GetRoundedSprite()
    {
        if (roundedSprite != null) return roundedSprite;

        const int size = 64;
        const int radius = 14;

        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "HotbarRounded";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[size * size];
        float half = size * 0.5f;
        float straightHalf = half - radius;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - half) - straightHalf;
                float dy = Mathf.Abs(y + 0.5f - half) - straightHalf;
                float outsideX = Mathf.Max(dx, 0f);
                float outsideY = Mathf.Max(dy, 0f);
                float outside = Mathf.Sqrt(outsideX * outsideX + outsideY * outsideY) - radius;
                float inside = Mathf.Min(Mathf.Max(dx, dy), 0f);
                float distance = outside + inside;
                byte alpha = (byte)Mathf.Clamp(
                    Mathf.RoundToInt((0.5f - distance) * 255f), 0, 255);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();

        roundedSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(radius, radius, radius, radius));
        roundedSprite.name = "HotbarRounded";
        return roundedSprite;
    }

    /// <summary>
    /// Builds a clean dark frame, an inset background and a centered icon
    /// layer under each existing hotbar slot. Everything is created at runtime
    /// so the scene and prefab stay untouched.
    /// </summary>
    private SlotVisual BuildSlotVisual(int index, Image frame)
    {
        SlotVisual visual = new SlotVisual();
        visual.Frame = frame;
        frame.type = Image.Type.Sliced;

        visual.Background = EnsureImageChild(frame.transform, "Slot Background");
        Stretch(visual.Background.rectTransform);
        visual.Background.sprite = frame.sprite;
        visual.Background.type = Image.Type.Sliced;
        visual.Background.color = backgroundColor;
        visual.Background.raycastTarget = false;

        visual.Icon = EnsureImageChild(frame.transform, "Slot Icon");
        Stretch(visual.Icon.rectTransform);
        visual.Icon.preserveAspect = true;
        visual.Icon.raycastTarget = false;

        visual.Initials = EnsureTextChild(frame.transform, "Slot Initials");
        Stretch(visual.Initials.rectTransform);

        // The prefab already has an empty "Text (TMP)" child. Reuse it as the
        // slot number instead of adding another label.
        TMP_Text slotNumber = FindTextChild(frame.transform, "Text (TMP)");
        if (slotNumber == null)
            slotNumber = EnsureTextChild(frame.transform, "Slot Number");

        visual.SlotNumber = slotNumber;
        TMP_FontAsset font = slotNumber.font;
        if (font != null)
        {
            visual.Initials.font = font;
        }
        else
        {
            TMP_FontAsset defaultFont = TMP_Settings.defaultFontAsset;
            if (defaultFont != null)
            {
                visual.Initials.font = defaultFont;
                slotNumber.font = defaultFont;
            }
        }

        StyleSlotNumber(visual.SlotNumber, index);
        StyleInitials(visual.Initials);

        // Keep the drawing order: frame, background, icon, initials, number.
        visual.Background.transform.SetSiblingIndex(0);
        visual.Icon.transform.SetSiblingIndex(1);
        visual.Initials.transform.SetSiblingIndex(2);
        visual.SlotNumber.transform.SetSiblingIndex(3);

        // Press feedback should tint the inner background, not the frame, so
        // the selected-slot border stays visible.
        Button button = frame.GetComponent<Button>();
        if (button != null) button.targetGraphic = visual.Background;

        return visual;
    }

    public void RefreshUI()
    {
        EnsureSlotIcons();
        EnsureSlotVisuals();

        PlayerInventory inventory = PlayerInventory.instance;

        for (int i = 0; i < VisibleSlotCount; i++)
        {
            GameObject item = null;
            if (inventory != null && i < inventory.backpackItems.Count)
                item = inventory.backpackItems[i];
            lastItems[i] = item;

            if (!slotVisuals.TryGetValue(i, out SlotVisual visual) || visual == null)
                continue;
            if (visual.Frame == null) continue;

            ApplySlotContents(i, visual, item, inventory);
        }

        RefreshSelectionHighlight(true);
        RefreshStashButton();
        hasItemsSnapshot = true;
    }

    private void ApplySlotContents(int index, SlotVisual visual, GameObject item, PlayerInventory inventory)
    {
        visual.Background.rectTransform.offsetMin = new Vector2(frameInset, frameInset);
        visual.Background.rectTransform.offsetMax = new Vector2(-frameInset, -frameInset);
        visual.Background.sprite = visual.Frame.sprite;
        visual.Background.type = Image.Type.Sliced;
        visual.Background.color = backgroundColor;
        visual.Background.raycastTarget = false;

        visual.Icon.rectTransform.offsetMin = new Vector2(iconPadding, iconPadding);
        visual.Icon.rectTransform.offsetMax = new Vector2(-iconPadding, -iconPadding);
        visual.Icon.color = iconTint;
        visual.Icon.raycastTarget = false;

        visual.Initials.rectTransform.offsetMin = new Vector2(frameInset + 2f, frameInset + 2f);
        visual.Initials.rectTransform.offsetMax = new Vector2(-frameInset - 2f, -frameInset - 2f);
        visual.Initials.color = initialsColor;

        visual.SlotNumber.text = (index + 1).ToString();
        visual.SlotNumber.color = slotNumberColor;
        visual.SlotNumber.gameObject.SetActive(showSlotNumbers);

        if (item == null)
        {
            visual.Icon.sprite = null;
            visual.Icon.enabled = false;
            visual.Initials.text = string.Empty;
            visual.Initials.enabled = false;
            return;
        }

        string displayName = GetDisplayName(item, inventory);
        Sprite icon = ResolveItemIcon(index, item, displayName);

        if (icon != null)
        {
            visual.Icon.sprite = icon;
            visual.Icon.enabled = true;
            visual.Icon.preserveAspect = true;
            visual.Initials.text = string.Empty;
            visual.Initials.enabled = false;
            return;
        }

        visual.Icon.sprite = null;
        visual.Icon.enabled = false;

        string initials = showInitialsWhenNoIcon ? GetInitials(displayName) : string.Empty;
        visual.Initials.text = initials;
        visual.Initials.enabled = !string.IsNullOrEmpty(initials);
    }

    private void RefreshSelectionHighlight(bool force = false)
    {
        int selected = PlayerInventory.instance != null
            ? PlayerInventory.instance.selectedSlotIndex
            : -1;

        if (!force && selected == lastSelectedSlot) return;
        lastSelectedSlot = selected;

        foreach (KeyValuePair<int, SlotVisual> pair in slotVisuals)
        {
            SlotVisual visual = pair.Value;
            if (visual == null || visual.Frame == null) continue;

            visual.Frame.color = pair.Key == selected ? selectedFrameColor : frameColor;
        }
    }

    /// <summary>
    /// Priority: name override -> per-slot custom icon -> item's ItemReference
    /// icon -> fallback icon -> initials.
    /// </summary>
    private Sprite ResolveItemIcon(int slotIndex, GameObject item, string displayName)
    {
        if (itemIconOverrides != null)
        {
            foreach (ItemIconOverride entry in itemIconOverrides)
            {
                if (entry == null || entry.icon == null) continue;
                if (string.IsNullOrEmpty(entry.itemName)) continue;

                if (string.Equals(entry.itemName, displayName, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(entry.itemName, item.name, StringComparison.OrdinalIgnoreCase))
                {
                    return entry.icon;
                }
            }
        }

        if (slotCustomIcons != null &&
            slotIndex >= 0 &&
            slotIndex < slotCustomIcons.Length &&
            slotCustomIcons[slotIndex] != null)
        {
            return slotCustomIcons[slotIndex];
        }

        ItemDetails details = item.GetComponent<ItemDetails>();
        if (details == null) details = item.GetComponentInChildren<ItemDetails>(true);
        if (details != null && details.itemIcon != null) return details.itemIcon;

        return fallbackItemIcon;
    }

    private static string GetDisplayName(GameObject item, PlayerInventory inventory)
    {
        if (item == null) return string.Empty;

        if (inventory != null)
        {
            string identifier = inventory.GetItemIdentifier(item);
            if (!string.IsNullOrEmpty(identifier)) return identifier;
        }

        ItemDetails details = item.GetComponent<ItemDetails>();
        if (details == null) details = item.GetComponentInChildren<ItemDetails>(true);
        if (details != null && !string.IsNullOrEmpty(details.itemName)) return details.itemName;

        WeaponInstance weapon = item.GetComponent<WeaponInstance>();
        if (weapon != null && !string.IsNullOrEmpty(weapon.weaponName)) return weapon.weaponName;

        return item.name;
    }

    private static string GetInitials(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName)) return string.Empty;

        string[] words = displayName.Trim().Split(
            new[] { ' ', '_', '-' },
            StringSplitOptions.RemoveEmptyEntries);

        if (words.Length == 0) return string.Empty;

        if (words.Length == 1)
        {
            string word = words[0];
            return word.Length == 1
                ? word.ToUpperInvariant()
                : word.Substring(0, 2).ToUpperInvariant();
        }

        return (words[0][0].ToString() + words[1][0]).ToUpperInvariant();
    }

    private bool ItemsChanged()
    {
        PlayerInventory inventory = PlayerInventory.instance;
        if (inventory == null) return true;

        for (int i = 0; i < VisibleSlotCount; i++)
        {
            GameObject item = null;
            if (i < inventory.backpackItems.Count)
                item = inventory.backpackItems[i];

            if (lastItems[i] != item) return true;
        }

        return false;
    }

    private static void StyleSlotNumber(TMP_Text label, int index)
    {
        RectTransform rect = label.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(5f, -3f);
        rect.sizeDelta = new Vector2(30f, 20f);

        label.text = (index + 1).ToString();
        label.alignment = TextAlignmentOptions.TopLeft;
        label.enableAutoSizing = false;
        label.fontSize = 13f;
        label.fontStyle = FontStyles.Bold;
        label.color = new Color(1f, 1f, 1f, 0.35f);
        label.raycastTarget = false;
        label.richText = false;
    }

    private static void StyleInitials(TMP_Text initials)
    {
        initials.text = string.Empty;
        initials.alignment = TextAlignmentOptions.Center;
        initials.enableAutoSizing = true;
        initials.fontSizeMin = 6f;
        initials.fontSizeMax = 40f;
        initials.fontStyle = FontStyles.Bold;
        initials.color = new Color(0.92f, 0.92f, 0.95f, 1f);
        initials.raycastTarget = false;
        initials.richText = false;
        initials.enabled = false;
    }

    private static Image EnsureImageChild(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        if (existing != null)
        {
            Image image = existing.GetComponent<Image>();
            if (image != null) return image;
        }

        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        return go.GetComponent<Image>();
    }

    private static TMP_Text EnsureTextChild(Transform parent, string name)
    {
        TMP_Text existing = FindTextChild(parent, name);
        if (existing != null) return existing;

        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        return go.GetComponent<TMP_Text>();
    }

    private static TMP_Text FindTextChild(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        if (existing == null) return null;
        return existing.GetComponent<TMP_Text>();
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
    }

    private static T[] EnsureArraySize<T>(T[] array, int size) where T : class
    {
        if (array != null && array.Length >= size) return array;

        T[] resized = new T[size];
        if (array != null) Array.Copy(array, resized, array.Length);
        return resized;
    }
}
