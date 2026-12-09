using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Fire lamp panel on the HUD, directly under the water bottle. Tapping the
/// panel equips or puts away the lamp. While the lamp is held, ON and OFF
/// buttons control the flame. Standing next to a <see cref="BurnFire"/> turns
/// the next tap into a refill.
/// </summary>
public class FireLampUI : MonoBehaviour
{
    public static FireLampUI instance;

    [Header("Lamp")]
    public string lampResourceName = "FireLamp";

    [Header("Hand Pose")]
    public Vector3 handOffset = new Vector3(-0.28f, -0.26f, 0.60f);
    public Vector3 handEuler = new Vector3(2f, -6f, 4f);
    public float handScale = 0.45f;

    private const float PanelWidth = 104f;
    private const float PanelHeight = 140f;
    private const float PanelGap = 8f;
    private const float FuelWidth = 88f;
    private const float FuelHeight = 12f;
    private const float FuelPadding = 2f;
    private const float UseCooldown = 0.35f;

    private bool built;
    private GameObject root;
    private Image panelImage;
    private Image accentImage;
    private Image fuelFill;
    private RectTransform fuelFillRect;
    private TMP_Text amountLabel;
    private TMP_Text hintLabel;
    private GameObject controlsRow;
    private Button onButton;
    private Button offButton;

    private FireLamp lamp;
    private bool equipped;
    private Transform lampHand;
    private float nextRefreshTime;
    private float nextUseTime;
    private BurnFire nearbyFire;

    public FireLamp Lamp => lamp;
    public bool IsEquipped => equipped;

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

    public static FireLampUI GetOrCreate(GameObject hud)
    {
        if (instance != null)
        {
            instance.EnsureBuilt();
            return instance;
        }

        FireLampUI existing = Object.FindAnyObjectByType<FireLampUI>(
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
            GameObject found = GameObject.Find("Canvas/MobileControls");
            if (found != null) hud = found;
        }

        if (hud == null) return null;

        FireLampUI panel = hud.AddComponent<FireLampUI>();
        panel.EnsureBuilt();
        return panel;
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

        nextRefreshTime = Time.unscaledTime + 0.15f;
        NearbyFireRefresh();
        RefreshVisuals();
    }

    // ------------------------------------------------------------------
    // BUILD
    // ------------------------------------------------------------------

    private void Build(Transform parent)
    {
        Image panel = RuntimeUI.CreateImage(parent, "FireLampPanel",
            new Color(0.04f, 0.05f, 0.07f, 0.72f));
        panelImage = panel;
        root = panel.gameObject;

        RectTransform panelRect = panel.rectTransform;
        panelRect.anchorMin = new Vector2(0f, 0.5f);
        panelRect.anchorMax = new Vector2(0f, 0.5f);
        panelRect.pivot = new Vector2(0f, 0.5f);
        panelRect.anchoredPosition = new Vector2(24f, GetPanelCenterY(parent));
        panelRect.sizeDelta = new Vector2(PanelWidth, PanelHeight);

        Button button = root.AddComponent<Button>();
        button.targetGraphic = panel;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.92f, 0.78f);
        colors.pressedColor = new Color(1f, 0.82f, 0.58f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.onClick.AddListener(OnPanelClicked);

        accentImage = RuntimeUI.CreateImage(root.transform, "Accent",
            new Color(0.95f, 0.55f, 0.18f, 0.9f));
        RectTransform accentRect = accentImage.rectTransform;
        accentRect.anchorMin = new Vector2(0f, 1f);
        accentRect.anchorMax = new Vector2(1f, 1f);
        accentRect.pivot = new Vector2(0.5f, 1f);
        accentRect.anchoredPosition = Vector2.zero;
        accentRect.sizeDelta = new Vector2(0f, 3f);
        accentImage.raycastTarget = false;

        TMP_Text title = RuntimeUI.CreateText(root.transform, "Title", "LAMP",
            12f, new Color(1f, 0.85f, 0.62f), TextAlignmentOptions.Center);
        RectTransform titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 1f);
        titleRect.anchorMax = new Vector2(0.5f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(0f, -7f);
        titleRect.sizeDelta = new Vector2(94f, 16f);

        TMP_Text fuelCaption = RuntimeUI.CreateText(root.transform, "FuelCaption",
            "FUEL", 9f, new Color(0.78f, 0.74f, 0.66f),
            TextAlignmentOptions.Left);
        RectTransform fuelCaptionRect = fuelCaption.rectTransform;
        fuelCaptionRect.anchorMin = new Vector2(0f, 1f);
        fuelCaptionRect.anchorMax = new Vector2(0f, 1f);
        fuelCaptionRect.pivot = new Vector2(0f, 1f);
        fuelCaptionRect.anchoredPosition = new Vector2(7f, -27f);
        fuelCaptionRect.sizeDelta = new Vector2(50f, 12f);

        amountLabel = RuntimeUI.CreateText(root.transform, "Amount", "100%",
            10f, new Color(1f, 0.86f, 0.62f), TextAlignmentOptions.Right);
        RectTransform amountRect = amountLabel.rectTransform;
        amountRect.anchorMin = new Vector2(1f, 1f);
        amountRect.anchorMax = new Vector2(1f, 1f);
        amountRect.pivot = new Vector2(1f, 1f);
        amountRect.anchoredPosition = new Vector2(-7f, -27f);
        amountRect.sizeDelta = new Vector2(52f, 12f);

        Image fuelTrack = RuntimeUI.CreateImage(root.transform, "FuelTrack",
            new Color(0.10f, 0.09f, 0.08f, 0.95f));
        RectTransform trackRect = fuelTrack.rectTransform;
        trackRect.anchorMin = new Vector2(0.5f, 1f);
        trackRect.anchorMax = new Vector2(0.5f, 1f);
        trackRect.pivot = new Vector2(0.5f, 1f);
        trackRect.anchoredPosition = new Vector2(0f, -42f);
        trackRect.sizeDelta = new Vector2(FuelWidth, FuelHeight);
        fuelTrack.raycastTarget = false;

        fuelFill = RuntimeUI.CreateImage(fuelTrack.transform, "Fill",
            new Color(1f, 0.58f, 0.16f, 0.98f));
        fuelFillRect = fuelFill.rectTransform;
        fuelFillRect.anchorMin = new Vector2(0f, 0f);
        fuelFillRect.anchorMax = new Vector2(0f, 1f);
        fuelFillRect.pivot = new Vector2(0f, 0.5f);
        fuelFillRect.anchoredPosition = new Vector2(FuelPadding, 0f);
        fuelFillRect.sizeDelta = new Vector2(
            FuelWidth - FuelPadding * 2f,
            -(FuelPadding * 2f));
        fuelFill.raycastTarget = false;

        hintLabel = RuntimeUI.CreateText(root.transform, "Hint", "Tap to equip",
            9f, new Color(0.70f, 0.68f, 0.64f), TextAlignmentOptions.Center);
        RectTransform hintRect = hintLabel.rectTransform;
        hintRect.anchorMin = new Vector2(0.5f, 1f);
        hintRect.anchorMax = new Vector2(0.5f, 1f);
        hintRect.pivot = new Vector2(0.5f, 1f);
        hintRect.anchoredPosition = new Vector2(0f, -62f);
        hintRect.sizeDelta = new Vector2(96f, 28f);

        RectTransform controls = RuntimeUI.CreateRect(root.transform, "Controls");
        controlsRow = controls.gameObject;
        controls.anchorMin = new Vector2(0.5f, 1f);
        controls.anchorMax = new Vector2(0.5f, 1f);
        controls.pivot = new Vector2(0.5f, 1f);
        controls.anchoredPosition = new Vector2(0f, -96f);
        controls.sizeDelta = new Vector2(92f, 26f);

        onButton = RuntimeUI.CreateButton(controls, "OnButton", "ON",
            new Vector2(42f, 24f), new Vector2(-23f, 0f),
            new Vector2(0.5f, 0.5f),
            new Color(1f, 0.58f, 0.16f, 0.95f), OnOnClicked);
        offButton = RuntimeUI.CreateButton(controls, "OffButton", "OFF",
            new Vector2(42f, 24f), new Vector2(23f, 0f),
            new Vector2(0.5f, 0.5f),
            new Color(0.25f, 0.26f, 0.30f, 0.95f), OnOffClicked);

        controlsRow.SetActive(false);
    }

    private static float GetPanelCenterY(Transform parent)
    {
        // Sit directly below the bottle panel. Both panels share the same
        // parent, so the bottle's anchored position is a reliable reference.
        Transform bottle = RuntimeUI.FindDeepChild(parent, "WaterBottlePanel");
        if (bottle is RectTransform bottleRect)
        {
            float bottom = bottleRect.anchoredPosition.y -
                           bottleRect.rect.height * bottleRect.pivot.y;
            return bottom - PanelGap - PanelHeight * 0.5f;
        }

        return -136f;
    }

    // ------------------------------------------------------------------
    // USE
    // ------------------------------------------------------------------

    private void OnPanelClicked()
    {
        if (Time.unscaledTime < nextUseTime) return;
        nextUseTime = Time.unscaledTime + UseCooldown;

        NearbyFireRefresh();

        if (nearbyFire != null)
        {
            if (lamp == null && !EquipLamp()) return;

            lamp.Refill();
            ToastUI.Show("Lamp refilled.");
            RefreshVisuals();
            return;
        }

        if (equipped) UnequipLamp();
        else EquipLamp();

        RefreshVisuals();
    }

    private void OnOnClicked()
    {
        if (lamp == null || !equipped) return;

        lamp.SetLit(true);
        RefreshVisuals();
    }

    private void OnOffClicked()
    {
        if (lamp == null) return;

        lamp.SetLit(false);
        RefreshVisuals();
    }

    public bool EquipLamp()
    {
        if (equipped && lamp != null) return true;
        if (lamp == null && !CreateLampInstance()) return false;
        if (lamp == null) return false;

        equipped = true;
        lamp.SetEquipped(true);
        lamp.SetLit(false);
        RefreshVisuals();
        return true;
    }

    public void UnequipLamp()
    {
        equipped = false;
        if (lamp != null) lamp.SetEquipped(false);
        RefreshVisuals();
    }

    private bool CreateLampInstance()
    {
        Camera viewCamera = Camera.main;
        if (viewCamera == null)
        {
            ToastUI.Show("The lamp cannot be held right now.");
            return false;
        }

        GameObject prefab = Resources.Load<GameObject>(lampResourceName);
        if (prefab == null)
        {
            Debug.LogError("FireLampUI: no Resources/" + lampResourceName + " prefab found.");
            ToastUI.Show("The fire lamp is missing.");
            return false;
        }

        lampHand = new GameObject("FireLampHand").transform;
        lampHand.SetParent(viewCamera.transform, false);
        lampHand.localPosition = handOffset;
        lampHand.localRotation = Quaternion.Euler(handEuler);
        lampHand.localScale = Vector3.one * Mathf.Max(0.1f, handScale);

        GameObject instance = Instantiate(prefab, lampHand);
        instance.name = "FireLamp (Held)";
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;

        lamp = instance.GetComponent<FireLamp>();
        if (lamp == null)
        {
            Destroy(instance);
            ToastUI.Show("The fire lamp is missing its controller.");
            return false;
        }

        // The held lamp must never bump the player or block interaction rays.
        foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;

        foreach (Transform part in instance.GetComponentsInChildren<Transform>(true))
            part.gameObject.layer = 2; // Ignore Raycast

        instance.SetActive(false);
        return true;
    }

    // ------------------------------------------------------------------
    // DISPLAY
    // ------------------------------------------------------------------

    private void NearbyFireRefresh()
    {
        nearbyFire = BurnFire.FindNearest(GetPlayerPosition());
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
        float fraction = lamp != null ? lamp.FuelNormalized : 1f;
        bool lit = lamp != null && lamp.IsLit;

        if (fuelFillRect != null)
        {
            fuelFillRect.sizeDelta = new Vector2(
                Mathf.Max(0f, (FuelWidth - FuelPadding * 2f) * fraction),
                -(FuelPadding * 2f));
        }

        if (fuelFill != null)
        {
            fuelFill.enabled = fraction > 0.001f;
            fuelFill.color = fraction <= 0.25f
                ? new Color(0.95f, 0.26f, 0.18f, 1f)
                : new Color(1f, 0.58f, 0.16f, 0.98f);
        }

        if (amountLabel != null)
        {
            amountLabel.text = lamp != null
                ? Mathf.RoundToInt(fraction * 100f) + "%"
                : "--";
            amountLabel.color = fraction <= 0.25f && lamp != null
                ? new Color(1f, 0.48f, 0.40f)
                : new Color(1f, 0.86f, 0.62f);
        }

        if (hintLabel != null)
        {
            if (nearbyFire != null)
            {
                hintLabel.text = lamp != null && fraction >= 0.999f
                    ? "Lamp full"
                    : "Tap to refuel";
            }
            else if (!equipped)
            {
                hintLabel.text = "Tap to equip";
            }
            else if (lit)
            {
                hintLabel.text = "Light is on";
            }
            else
            {
                hintLabel.text = "Tap ON to light";
            }
        }

        if (controlsRow != null)
            controlsRow.SetActive(equipped);

        if (onButton != null)
        {
            onButton.interactable = equipped && lamp != null && !lit &&
                                    fraction > 0.001f;
        }

        if (offButton != null)
            offButton.interactable = equipped && lamp != null && lit;

        if (accentImage != null)
        {
            Color accent;
            if (nearbyFire != null)
                accent = new Color(1f, 0.62f, 0.20f, 1f);
            else if (lit)
                accent = new Color(1f, 0.78f, 0.32f, 1f);
            else if (equipped)
                accent = new Color(0.80f, 0.48f, 0.18f, 0.95f);
            else
                accent = new Color(0.52f, 0.38f, 0.22f, 0.9f);
            accentImage.color = accent;
        }

        if (panelImage != null)
        {
            if (nearbyFire != null)
                panelImage.color = new Color(0.10f, 0.07f, 0.04f, 0.88f);
            else if (equipped)
                panelImage.color = new Color(0.07f, 0.06f, 0.05f, 0.82f);
            else
                panelImage.color = new Color(0.04f, 0.05f, 0.07f, 0.72f);
        }
    }
}
