using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Refillable water bottle shown at the left side of the HUD.
/// Tapping it while standing next to a well fills it; tapping it anywhere
/// else drinks from it. The well's normal Interact drink is untouched.
/// </summary>
public class WaterBottleUI : MonoBehaviour
{
    public static WaterBottleUI instance;

    [Header("Bottle")]
    public float capacity = 100f;
    public float currentWater = 100f;
    public float drinkAmount = 30f;
    public float refillRange = 5f;
    public float useCooldown = 0.4f;

    private const float BodyWidth = 44f;
    private const float BodyHeight = 72f;
    private const float FillPadding = 3f;
    private const float PanelWidth = 104f;
    private const float PanelHeight = 176f;

    private bool built;
    private GameObject root;
    private Image panelImage;
    private Image accentImage;
    private Image fillImage;
    private RectTransform fillRect;
    private TMP_Text amountLabel;
    private TMP_Text hintLabel;

    private float nextUseTime;
    private float nextRefreshTime;
    private bool nearWell;
    private WaterWell[] wells;

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }

        instance = this;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Start()
    {
        EnsureBuilt();
    }

    public static WaterBottleUI GetOrCreate(GameObject hud)
    {
        if (instance != null)
        {
            instance.EnsureBuilt();
            return instance;
        }

        WaterBottleUI existing = Object.FindAnyObjectByType<WaterBottleUI>(
            FindObjectsInactive.Include);
        if (existing != null)
        {
            instance = existing;
            existing.EnsureBuilt();
            return existing;
        }

        if (hud == null)
        {
            PhoneUIManager ui = PhoneUIManager.instance;
            if (ui != null) hud = ui.mobileHUD;
        }

        if (hud == null)
        {
            Transform found = RuntimeUI.FindMainHudRoot();
            if (found != null) hud = found.gameObject;
        }

        if (hud == null) return null;

        WaterBottleUI bottle = hud.AddComponent<WaterBottleUI>();
        bottle.EnsureBuilt();
        return bottle;
    }

    public void EnsureBuilt()
    {
        if (built) return;
        if (transform == null) return;

        built = true;
        instance = this;
        Build(transform);
        RefreshVisuals();
    }

    void Update()
    {
        if (!built || root == null) return;
        if (Time.unscaledTime < nextRefreshTime) return;

        nextRefreshTime = Time.unscaledTime + 0.2f;
        RefreshNearWell();
        RefreshVisuals();
    }

    // ------------------------------------------------------------------
    // BUILD
    // ------------------------------------------------------------------

    private void Build(Transform parent)
    {
        Image panel = RuntimeUI.CreateImage(parent, "WaterBottlePanel",
            new Color(0.04f, 0.05f, 0.07f, 0.72f));
        panelImage = panel;
        root = panel.gameObject;

        RectTransform panelRect = panel.rectTransform;
        panelRect.anchorMin = new Vector2(0f, 0.5f);
        panelRect.anchorMax = new Vector2(0f, 0.5f);
        panelRect.pivot = new Vector2(0f, 0.5f);
        panelRect.anchoredPosition = new Vector2(24f, 30f);
        panelRect.sizeDelta = new Vector2(PanelWidth, PanelHeight);

        Button button = root.AddComponent<Button>();
        button.targetGraphic = panel;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.88f, 0.94f, 1f);
        colors.pressedColor = new Color(0.72f, 0.84f, 1f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.onClick.AddListener(OnBottleClicked);

        accentImage = RuntimeUI.CreateImage(root.transform, "Accent",
            new Color(0.25f, 0.55f, 0.8f, 0.9f));
        RectTransform accentRect = accentImage.rectTransform;
        accentRect.anchorMin = new Vector2(0f, 1f);
        accentRect.anchorMax = new Vector2(1f, 1f);
        accentRect.pivot = new Vector2(0.5f, 1f);
        accentRect.anchoredPosition = Vector2.zero;
        accentRect.sizeDelta = new Vector2(0f, 3f);
        accentImage.raycastTarget = false;

        TMP_Text title = RuntimeUI.CreateText(root.transform, "Title", "WATER",
            12f, new Color(0.70f, 0.85f, 1f), TextAlignmentOptions.Center);
        RectTransform titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 1f);
        titleRect.anchorMax = new Vector2(0.5f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(0f, -8f);
        titleRect.sizeDelta = new Vector2(94f, 16f);

        Image cap = RuntimeUI.CreateImage(root.transform, "Cap",
            new Color(0.18f, 0.35f, 0.50f, 1f));
        RectTransform capRect = cap.rectTransform;
        capRect.anchorMin = new Vector2(0.5f, 1f);
        capRect.anchorMax = new Vector2(0.5f, 1f);
        capRect.pivot = new Vector2(0.5f, 1f);
        capRect.anchoredPosition = new Vector2(0f, -28f);
        capRect.sizeDelta = new Vector2(22f, 8f);
        cap.raycastTarget = false;

        Image neck = RuntimeUI.CreateImage(root.transform, "Neck",
            new Color(0.55f, 0.75f, 0.90f, 0.28f));
        RectTransform neckRect = neck.rectTransform;
        neckRect.anchorMin = new Vector2(0.5f, 1f);
        neckRect.anchorMax = new Vector2(0.5f, 1f);
        neckRect.pivot = new Vector2(0.5f, 1f);
        neckRect.anchoredPosition = new Vector2(0f, -36f);
        neckRect.sizeDelta = new Vector2(16f, 10f);
        neck.raycastTarget = false;

        Image body = RuntimeUI.CreateImage(root.transform, "Body",
            new Color(0.55f, 0.75f, 0.90f, 0.20f));
        RectTransform bodyRect = body.rectTransform;
        bodyRect.anchorMin = new Vector2(0.5f, 1f);
        bodyRect.anchorMax = new Vector2(0.5f, 1f);
        bodyRect.pivot = new Vector2(0.5f, 1f);
        bodyRect.anchoredPosition = new Vector2(0f, -46f);
        bodyRect.sizeDelta = new Vector2(BodyWidth, BodyHeight);
        body.raycastTarget = false;

        fillImage = RuntimeUI.CreateImage(body.transform, "Fill",
            new Color(0.20f, 0.62f, 0.95f, 0.95f));
        fillRect = fillImage.rectTransform;
        fillRect.anchorMin = new Vector2(0f, 0f);
        fillRect.anchorMax = new Vector2(1f, 0f);
        fillRect.pivot = new Vector2(0.5f, 0f);
        fillRect.anchoredPosition = new Vector2(0f, FillPadding);
        fillRect.sizeDelta = new Vector2(-FillPadding * 2f,
            BodyHeight - FillPadding * 2f);
        fillImage.raycastTarget = false;

        Image shine = RuntimeUI.CreateImage(body.transform, "Shine",
            new Color(1f, 1f, 1f, 0.18f));
        RectTransform shineRect = shine.rectTransform;
        shineRect.anchorMin = new Vector2(0f, 0f);
        shineRect.anchorMax = new Vector2(0f, 1f);
        shineRect.pivot = new Vector2(0f, 0.5f);
        shineRect.anchoredPosition = new Vector2(7f, 0f);
        shineRect.sizeDelta = new Vector2(4f, -12f);
        shine.raycastTarget = false;

        amountLabel = RuntimeUI.CreateText(root.transform, "Amount", "100%",
            14f, new Color(0.72f, 0.90f, 1f), TextAlignmentOptions.Center);
        RectTransform amountRect = amountLabel.rectTransform;
        amountRect.anchorMin = new Vector2(0.5f, 1f);
        amountRect.anchorMax = new Vector2(0.5f, 1f);
        amountRect.pivot = new Vector2(0.5f, 1f);
        amountRect.anchoredPosition = new Vector2(0f, -124f);
        amountRect.sizeDelta = new Vector2(94f, 18f);

        hintLabel = RuntimeUI.CreateText(root.transform, "Hint", "Tap to drink",
            10f, new Color(0.60f, 0.68f, 0.76f), TextAlignmentOptions.Center);
        RectTransform hintRect = hintLabel.rectTransform;
        hintRect.anchorMin = new Vector2(0.5f, 1f);
        hintRect.anchorMax = new Vector2(0.5f, 1f);
        hintRect.pivot = new Vector2(0.5f, 1f);
        hintRect.anchoredPosition = new Vector2(0f, -146f);
        hintRect.sizeDelta = new Vector2(98f, 16f);
    }

    // ------------------------------------------------------------------
    // USE
    // ------------------------------------------------------------------

    private void OnBottleClicked()
    {
        if (Time.unscaledTime < nextUseTime) return;
        nextUseTime = Time.unscaledTime + Mathf.Max(0f, useCooldown);

        RefreshNearWell();

        if (nearWell)
            RefillBottle();
        else
            DrinkFromBottle();

        RefreshVisuals();
    }

    private void RefillBottle()
    {
        if (capacity <= 0f) return;

        if (currentWater >= capacity - 0.01f)
        {
            ToastUI.Show("Your water bottle is already full.");
            return;
        }

        currentWater = capacity;
        ToastUI.Show("Water bottle refilled.");
    }

    private void DrinkFromBottle()
    {
        PlayerVitals vitals = PlayerVitals.instance;
        if (vitals == null)
        {
            ToastUI.Show("You cannot drink right now.");
            return;
        }

        if (currentWater <= 0.01f)
        {
            ToastUI.Show("Your water bottle is empty. Refill it at the well.");
            return;
        }

        float needed = Mathf.Max(0f, 100f - vitals.thirst);
        if (needed <= 0.01f)
        {
            ToastUI.Show("You are not thirsty right now.");
            return;
        }

        float amount = Mathf.Min(Mathf.Min(drinkAmount, currentWater), needed);
        if (amount <= 0.01f) return;

        vitals.Drink(amount);
        currentWater = Mathf.Max(0f, currentWater - amount);
        if (MobilePlayerController.instance != null)
            MobilePlayerController.instance.PlayDrinkWaterSound();
        ToastUI.Show("Drank from your bottle. Thirst +" +
                     Mathf.RoundToInt(amount) + ".");
    }

    // ------------------------------------------------------------------
    // DISPLAY
    // ------------------------------------------------------------------

    private void RefreshNearWell()
    {
        if (wells == null || wells.Length == 0)
        {
            wells = Object.FindObjectsByType<WaterWell>(
                FindObjectsInactive.Exclude);
        }

        nearWell = false;
        Vector3 playerPosition = GetPlayerPosition();

        foreach (WaterWell well in wells)
        {
            if (well == null || !well.gameObject.activeInHierarchy) continue;

            Collider collider = well.GetComponentInChildren<Collider>();
            float distance = collider != null
                ? Vector3.Distance(playerPosition, collider.ClosestPoint(playerPosition))
                : Vector3.Distance(playerPosition, well.transform.position);

            if (distance <= refillRange)
            {
                nearWell = true;
                return;
            }
        }
    }

    private Vector3 GetPlayerPosition()
    {
        PlayerInventory inventory = PlayerInventory.instance;
        if (inventory != null) return inventory.transform.position;

        Camera mainCamera = Camera.main;
        return mainCamera != null ? mainCamera.transform.position : transform.position;
    }

    private void RefreshVisuals()
    {
        if (capacity <= 0f) capacity = 1f;

        float fraction = Mathf.Clamp01(currentWater / capacity);

        if (fillRect != null)
        {
            fillRect.sizeDelta = new Vector2(
                -FillPadding * 2f,
                (BodyHeight - FillPadding * 2f) * fraction);
        }

        if (fillImage != null)
            fillImage.enabled = fraction > 0.001f;

        if (amountLabel != null)
            amountLabel.text = Mathf.RoundToInt(fraction * 100f) + "%";

        if (hintLabel != null)
        {
            if (nearWell)
                hintLabel.text = fraction >= 0.999f ? "Bottle full" : "Tap to refill";
            else
                hintLabel.text = fraction <= 0.001f ? "Empty" : "Tap to drink";
        }

        if (accentImage != null)
        {
            accentImage.color = nearWell
                ? new Color(0.30f, 0.85f, 1f, 1f)
                : new Color(0.25f, 0.55f, 0.80f, 0.90f);
        }

        if (panelImage != null)
        {
            panelImage.color = nearWell
                ? new Color(0.05f, 0.09f, 0.13f, 0.86f)
                : new Color(0.04f, 0.05f, 0.07f, 0.72f);
        }
    }
}
