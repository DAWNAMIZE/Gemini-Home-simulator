using UnityEngine;
using UnityEngine.UI;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class PhoneUIManager : MonoBehaviour
{
    public static PhoneUIManager instance;

    [Header("Core UI Panels")]
    public GameObject mobileHUD;       
    public GameObject backpackPanel;   
    public GameObject prepStationUI;   
    public GameObject tutorialPanel; 
    public GameObject playerPhonePanel;

    [Header("Survival Vitals")]
    public Slider healthSlider;
    public Slider hungerSlider;
    public Slider thirstSlider;
    public Slider hygieneSlider;
    public Slider sanitySlider;
    public Slider solarPowerSlider;

    [Header("Systems")]
    public PlayerVitals playerVitals;
    public SolarSystem solarSystem;
    public MobilePhoneSystem phoneSystem;

    [Header("Battery Sliders & Labels")]
    public Slider phoneBatterySlider;
    public TMP_Text solarValueLabel;
    public TMP_Text phoneBatteryValueLabel;

    [Header("World Clock")]
    public TMP_Text worldClockLabel;

    [Header("Survival Bar Colors")]
    public Color healthBarColor = new Color(0.91f, 0.25f, 0.29f, 1f);
    public Color hungerBarColor = new Color(0.98f, 0.66f, 0.24f, 1f);
    public Color thirstBarColor = new Color(0.24f, 0.78f, 0.98f, 1f);
    public Color hygieneBarColor = new Color(0.35f, 0.86f, 0.60f, 1f);
    public Color sanityBarColor = new Color(0.68f, 0.50f, 0.98f, 1f);
    public Color vitalsTrackColor = new Color(0.10f, 0.11f, 0.14f, 0.92f);

    [Header("Main HUD Vitals")]
    [Tooltip("Shows health, hunger, thirst, hygiene and sanity on the main HUD.")]
    public bool showHudVitals = true;

    [Tooltip("Removes the health bar from the phone; health is shown on the main HUD instead.")]
    public bool hidePhoneHealthBar = true;

    [Tooltip("Top-left anchored position. Sits below the money panel by default.")]
    public Vector2 hudVitalsPosition = new Vector2(24f, -116f);
    public Color hudVitalsPanelColor = new Color(0.04f, 0.05f, 0.07f, 0.55f);

    private const float HudPadding = 12f;
    private const float HudRowHeight = 20f;
    private const float HudRowSpacing = 6f;
    private const float HudLabelWidth = 70f;
    private const float HudBarWidth = 132f;
    private const float HudBarHeight = 10f;
    private const float HudValueWidth = 44f;
    private const float HudGap = 8f;

    [Header("Mobile Action Buttons")]
    public GameObject interactButton;  
    public GameObject dropButton;      

    [Header("Phone Sections")]
    public GameObject taskButton;
    public GameObject taskPanel;
    public RectTransform taskListContainer;
    private bool taskSectionWired;

    [Header("Idle HUD Auto-Hide")]
    public bool autoHideHud = true;
    [Tooltip("Seconds of no player input before the HUD fades out of the way.")]
    public float idleHideSeconds = 120f;
    public GameObject crosshair;

    private float lastActivityTime;
    private bool hudHiddenByIdle;
    private Vector3 lastMousePosition;

    private TMP_Text healthValueLabel;
    private TMP_Text hungerValueLabel;
    private TMP_Text thirstValueLabel;
    private TMP_Text hygieneValueLabel;
    private TMP_Text sanityValueLabel;
    private int lastToggleFrame = -1;

    private RectTransform hudVitalsRoot;
    private Slider hudHealthSlider;
    private Slider hudHungerSlider;
    private Slider hudThirstSlider;
    private Slider hudHygieneSlider;
    private Slider hudSanitySlider;
    private TMP_Text hudHealthValueLabel;
    private TMP_Text hudHungerValueLabel;
    private TMP_Text hudThirstValueLabel;
    private TMP_Text hudHygieneValueLabel;
    private TMP_Text hudSanityValueLabel;
    private float nextHudVitalsRefreshTime;

    void Awake()
    {
        if (instance == null) instance = this;
        else Destroy(gameObject);

        // Follow the device's landscape orientation (both sides allowed in
        // Player Settings) so tablets and phones with either natural
        // orientation stay upright, while portrait stays locked out.
        Screen.orientation = ScreenOrientation.AutoRotation;
        Screen.autorotateToPortrait = false;
        Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;

        CacheSurvivalUI();
        CacheSceneSystems();
        EnsureWorldClockLabel();
    }

    void Start()
    {
        CloseAllMenus();
        CacheSurvivalUI();
        CacheSceneSystems();
        EnsureDropButton();
        EnsureVitalsBars();
        EnsureHudVitals();
        WaterBottleUI.GetOrCreate(mobileHUD);
        FireLampUI.GetOrCreate(mobileHUD);
        EnsureTaskSection(false);
        HideTaskSection();

        if (crosshair == null)
        {
            Transform found = transform.Find("Crosshair");
            if (found == null) found = RuntimeUI.FindDeepChild(transform, "Crosshair");
            if (found != null) crosshair = found.gameObject;
        }

        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(true);
            Time.timeScale = 0f; 
            SetTutorialHudVisible(false);
        }
        else
        {
            SetTutorialHudVisible(true);
        }
        
        if (interactButton != null) interactButton.SetActive(true); 
        if (dropButton != null) dropButton.SetActive(false);

        lastActivityTime = Time.unscaledTime;
        lastMousePosition = GetPointerPosition();
    }

    void Update()
    {
        // Keep the phone's vitals in sync while it is on screen.
        if (playerPhonePanel != null && playerPhonePanel.activeInHierarchy)
        {
            RefreshFromVitals();
            UpdateWorldClock();
        }

        // The main HUD keeps the five survival bars current without needing
        // the phone to be open. Ten updates a second is plenty for slow stats.
        if (hudVitalsRoot != null && hudVitalsRoot.gameObject.activeInHierarchy &&
            Time.unscaledTime >= nextHudVitalsRefreshTime)
        {
            nextHudVitalsRefreshTime = Time.unscaledTime + 0.1f;
            RefreshHudVitals();
        }

        TrackIdleHud();
    }

    // ------------------------------------------------------------------
    // IDLE HUD
    // ------------------------------------------------------------------

    /// <summary>
    /// Hides the mobile HUD, crosshair, weapon HUD and phone after a few
    /// minutes without input. Any touch, key, mouse movement or joystick push
    /// brings the HUD straight back.
    /// </summary>
    private void TrackIdleHud()
    {
        if (!autoHideHud) return;
        if (tutorialPanel != null && tutorialPanel.activeInHierarchy) return;

        bool active = PlayerIsActive();

        if (active)
        {
            lastActivityTime = Time.unscaledTime;
            if (hudHiddenByIdle) RestoreHudFromIdle();
            return;
        }

        if (!hudHiddenByIdle &&
            Time.unscaledTime - lastActivityTime >= Mathf.Max(5f, idleHideSeconds))
        {
            HideHudForIdle();
        }
    }

    private bool PlayerIsActive()
    {
        if (AnyTouchActive()) return true;
        if (AnyButtonActivity()) return true;

        Vector3 mouse = GetPointerPosition();
        if ((mouse - lastMousePosition).sqrMagnitude > 1f)
        {
            lastMousePosition = mouse;
            return true;
        }

        MobileInputManager input = Object.FindFirstObjectByType<MobileInputManager>();
        if (input != null)
        {
            if (input.MoveInput.sqrMagnitude > 0.01f) return true;
            if (input.LookInput.sqrMagnitude > 0.01f) return true;
            if (input.LookDeltaInput.sqrMagnitude > 0.01f) return true;
            if (input.InteractPressed || input.InteractHeld ||
                input.JumpPressed || input.CrouchToggled)
                return true;
        }

        return false;
    }

#if ENABLE_INPUT_SYSTEM
    private static bool AnyTouchActive()
    {
        Touchscreen touchscreen = Touchscreen.current;
        if (touchscreen == null) return false;

        foreach (var touch in touchscreen.touches)
        {
            if (touch.phase.ReadValue() != UnityEngine.InputSystem.TouchPhase.None)
                return true;
        }

        return false;
    }

    private static bool AnyButtonActivity()
    {
        if (Keyboard.current != null && Keyboard.current.anyKey.isPressed) return true;

        Mouse mouse = Mouse.current;
        return mouse != null &&
               (mouse.leftButton.isPressed ||
                mouse.rightButton.isPressed ||
                mouse.middleButton.isPressed);
    }

    private static Vector3 GetPointerPosition()
    {
        Mouse mouse = Mouse.current;
        return mouse != null ? (Vector3)mouse.position.ReadValue() : Vector3.zero;
    }
#else
    private static bool AnyTouchActive() => Input.touchCount > 0;

    private static bool AnyButtonActivity()
    {
        return Input.anyKey || Input.GetMouseButton(0) ||
               Input.GetMouseButton(1) || Input.GetMouseButton(2);
    }

    private static Vector3 GetPointerPosition() => Input.mousePosition;
#endif

    private void HideHudForIdle()
    {
        hudHiddenByIdle = true;

        if (mobileHUD != null) mobileHUD.SetActive(false);
        if (crosshair != null) crosshair.SetActive(false);
        if (playerPhonePanel != null && playerPhonePanel.activeSelf)
            playerPhonePanel.SetActive(false);

        if (WeaponHUD.instance != null)
            WeaponHUD.instance.gameObject.SetActive(false);
    }

    private void RestoreHudFromIdle()
    {
        hudHiddenByIdle = false;

        if (mobileHUD != null) mobileHUD.SetActive(true);
        if (crosshair != null) crosshair.SetActive(true);

        if (WeaponHUD.instance != null)
            WeaponHUD.instance.gameObject.SetActive(true);
    }

    // ------------------------------------------------------------------
    // SCENE SYSTEM REFERENCES
    // ------------------------------------------------------------------

    private void CacheSceneSystems()
    {
        if (playerVitals == null) playerVitals = PlayerVitals.instance;
        if (playerVitals == null) playerVitals = Object.FindFirstObjectByType<PlayerVitals>();

        if (phoneSystem == null)
            phoneSystem = Object.FindFirstObjectByType<MobilePhoneSystem>(FindObjectsInactive.Include);

        if (solarSystem == null)
            solarSystem = FindChargingSolarSystem();

        if (playerPhonePanel != null)
        {
            if (solarValueLabel == null)
            {
                Transform solar = playerPhonePanel.transform.Find("SolarLabel");
                if (solar != null) solarValueLabel = solar.GetComponent<TMP_Text>();
            }

            if (phoneBatteryValueLabel == null)
            {
                Transform battery = playerPhonePanel.transform.Find("PhoneBatteryValueText");
                if (battery != null) phoneBatteryValueLabel = battery.GetComponent<TMP_Text>();
            }
        }
    }

    private static SolarSystem FindChargingSolarSystem()
    {
        SolarSystem[] systems = Object.FindObjectsByType<SolarSystem>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);

        SolarSystem fallback = null;
        foreach (SolarSystem system in systems)
        {
            if (system == null) continue;
            fallback = system;

            if (system.timeSystem != null) return system;
            if (system.gameObject.name.IndexOf("Inverter", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return system;
        }

        return fallback;
    }

    private void EnsureDropButton()
    {
        if (dropButton == null && mobileHUD != null)
        {
            Transform[] children = mobileHUD.GetComponentsInChildren<Transform>(true);
            foreach (Transform child in children)
            {
                if (child != null && child.name == "DropButton")
                {
                    dropButton = child.gameObject;
                    break;
                }
            }
        }

        if (dropButton == null) return;

        Button button = dropButton.GetComponent<Button>();
        if (button == null) button = dropButton.GetComponentInChildren<Button>(true);
        if (button == null) return;

        button.onClick.RemoveListener(OnDropButtonClicked);
        button.onClick.AddListener(OnDropButtonClicked);
    }

    private void OnDropButtonClicked()
    {
        PlayerInventory inventory = PlayerInventory.instance;
        if (inventory == null)
            inventory = Object.FindFirstObjectByType<PlayerInventory>();

        if (inventory != null) inventory.DropSelectedItem();
    }

    // ------------------------------------------------------------------
    // WORLD CLOCK
    // ------------------------------------------------------------------

    /// <summary>
    /// Mirrors the SolarSystem clock: 12-hour time with a size-tagged AM/PM.
    /// </summary>
    public void UpdateWorldClock()
    {
        if (worldClockLabel == null) return;

        DayNightCycle clock = DayNightCycle.instance;
        if (clock == null) clock = Object.FindFirstObjectByType<DayNightCycle>();
        if (clock == null) return;

        float hours24 = clock.timeOfDay * 24f;
        int hours = Mathf.FloorToInt(hours24);
        int minutes = Mathf.FloorToInt((hours24 - hours) * 60f);
        string suffix = hours >= 12 ? "PM" : "AM";
        int hours12 = hours % 12;
        if (hours12 == 0) hours12 = 12;

        worldClockLabel.text = $"{hours12:00}:{minutes:00} <size=60%>{suffix}</size>";
    }

    private void EnsureWorldClockLabel()
    {
        if (worldClockLabel != null) return;

        if (playerPhonePanel == null)
        {
            GameObject panel = GameObject.Find("PhonePanel");
            if (panel != null) playerPhonePanel = panel;
        }

        if (playerPhonePanel == null &&
            gameObject.name.IndexOf("Phone", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            playerPhonePanel = gameObject;
        }

        if (playerPhonePanel == null) return;

        TMP_Text existing = playerPhonePanel.transform.Find("WorldClock") != null
            ? playerPhonePanel.transform.Find("WorldClock").GetComponent<TMP_Text>()
            : null;

        if (existing != null)
        {
            worldClockLabel = existing;
            return;
        }

        worldClockLabel = RuntimeUI.CreateText(playerPhonePanel.transform, "WorldClock",
            "12:00 <size=60%>AM</size>", 52f, new Color(1f, 0.95f, 0.82f));

        RectTransform rt = worldClockLabel.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(440f, 80f);
        rt.anchoredPosition = new Vector2(0f, -16f);

        UpdateWorldClock();
    }

    // ------------------------------------------------------------------
    // VITALS
    // ------------------------------------------------------------------

    public void UpdateVitals(float health, float hunger, float solar)
    {
        if (healthSlider != null) healthSlider.value = health;
        if (hungerSlider != null) hungerSlider.value = hunger;
        if (solarPowerSlider != null) solarPowerSlider.value = solar;
    }

    public void RefreshFromVitals()
    {
        if (playerVitals == null) playerVitals = PlayerVitals.instance;
        if (playerVitals == null) return;

        SetSlider(healthSlider, playerVitals.currentHealth, playerVitals.maxHealth);
        SetSlider(hungerSlider, playerVitals.hunger, 100f);
        SetSlider(thirstSlider, playerVitals.thirst, 100f);
        SetSlider(hygieneSlider, playerVitals.hygiene, 100f);
        SetSlider(sanitySlider, playerVitals.Sanity, 100f);

        UpdateBarValue(healthValueLabel, playerVitals.currentHealth, playerVitals.maxHealth);
        UpdateBarValue(hungerValueLabel, playerVitals.hunger, 100f);
        UpdateBarValue(thirstValueLabel, playerVitals.thirst, 100f);
        UpdateBarValue(hygieneValueLabel, playerVitals.hygiene, 100f);
        UpdateBarValue(sanityValueLabel, playerVitals.Sanity, 100f);

        if (solarSystem == null) solarSystem = FindChargingSolarSystem();
        if (solarSystem != null)
        {
            SetSlider(solarPowerSlider, solarSystem.CurrentCharge, solarSystem.MaxCharge);
            UpdateValueLabel(solarValueLabel, solarSystem.CurrentCharge, solarSystem.MaxCharge);
        }

        if (phoneSystem == null)
            phoneSystem = Object.FindFirstObjectByType<MobilePhoneSystem>(FindObjectsInactive.Include);
        if (phoneSystem != null)
        {
            SetSlider(phoneBatterySlider, phoneSystem.CurrentBattery, phoneSystem.MaxBattery);
            UpdateValueLabel(phoneBatteryValueLabel,
                phoneSystem.CurrentBattery, phoneSystem.MaxBattery);
        }
    }

    private static void SetSlider(Slider slider, float value, float maxValue)
    {
        if (slider == null) return;

        slider.minValue = 0f;
        slider.maxValue = Mathf.Max(1f, maxValue);
        slider.value = Mathf.Clamp(value, 0f, slider.maxValue);
    }

    private static void UpdateValueLabel(TMP_Text label, float value, float maxValue)
    {
        if (label == null) return;

        float safeMax = Mathf.Max(1f, maxValue);
        int percent = Mathf.RoundToInt(Mathf.Clamp01(value / safeMax) * 100f);
        label.text = percent + "%";
    }

    private void EnsureVitalsBars()
    {
        if (playerPhonePanel == null)
        {
            GameObject panel = GameObject.Find("PhonePanel");
            if (panel != null) playerPhonePanel = panel;
        }

        if (playerPhonePanel == null) return;

        CacheSurvivalUI();

        if (healthSlider == null) healthSlider = FindBarSlider("Health Slider");
        if (hungerSlider == null) hungerSlider = FindBarSlider("Hunger Slider");
        if (thirstSlider == null) thirstSlider = FindBarSlider("Thirst Slider");
        if (hygieneSlider == null) hygieneSlider = FindBarSlider("Hygiene Slider");
        if (sanitySlider == null) sanitySlider = FindBarSlider("Stress Slider");

        StyleVitalsBar(healthSlider, healthBarColor, "HEALTH", ref healthValueLabel);
        StyleVitalsBar(hungerSlider, hungerBarColor, "HUNGER", ref hungerValueLabel);
        StyleVitalsBar(thirstSlider, thirstBarColor, "THIRST", ref thirstValueLabel);
        StyleVitalsBar(hygieneSlider, hygieneBarColor, "HYGIENE", ref hygieneValueLabel);
        StyleVitalsBar(sanitySlider, sanityBarColor, "SANITY", ref sanityValueLabel);

        EnsureVitalsHeader();
        ApplyPhoneHealthVisibility();
    }

    /// <summary>
    /// Hides the phone's health bar (and its icon/labels) when health is moved
    /// to the main HUD. Other vitals stay in the phone for detailed viewing.
    /// </summary>
    private void ApplyPhoneHealthVisibility()
    {
        if (playerPhonePanel == null) return;

        bool visible = !hidePhoneHealthBar;

        if (healthSlider != null)
            healthSlider.gameObject.SetActive(visible);

        SetPhoneChildActive("Health", visible);
        SetPhoneChildActive("VitalsHEALTHName", visible);
        SetPhoneChildActive("VitalsHEALTHValue", visible);
    }

    private void SetPhoneChildActive(string childName, bool active)
    {
        if (playerPhonePanel == null) return;

        Transform child = playerPhonePanel.transform.Find(childName);
        if (child != null) child.gameObject.SetActive(active);
    }

    /// <summary>
    /// Builds the compact five-bar status panel that sits in the top-left of
    /// the main HUD. This replaces the need to open the phone to check vitals.
    /// </summary>
    private void EnsureHudVitals()
    {
        if (!showHudVitals || hudVitalsRoot != null) return;

        if (mobileHUD == null)
            mobileHUD = GameObject.Find("MobileControls");

        if (mobileHUD == null) return;

        CacheSurvivalUI();

        float width = HudPadding * 2f + HudLabelWidth + HudGap + HudBarWidth +
                      HudGap + HudValueWidth;
        float height = HudPadding * 2f + HudRowHeight * 5f + HudRowSpacing * 4f;

        GameObject rootGo = new GameObject("HUDVitals",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        rootGo.transform.SetParent(mobileHUD.transform, false);

        Image background = rootGo.GetComponent<Image>();
        background.color = hudVitalsPanelColor;
        RuntimeUI.ApplyRawSprite(background, RawUiLibrary.Panel);
        background.raycastTarget = false;

        RectTransform root = rootGo.GetComponent<RectTransform>();
        root.anchorMin = new Vector2(0f, 1f);
        root.anchorMax = new Vector2(0f, 1f);
        root.pivot = new Vector2(0f, 1f);
        root.anchoredPosition = hudVitalsPosition;
        root.sizeDelta = new Vector2(width, height);
        hudVitalsRoot = root;

        hudHealthSlider = CreateHudVitalsBar(root, "HEALTH", healthBarColor, 0,
            out hudHealthValueLabel);
        hudHungerSlider = CreateHudVitalsBar(root, "HUNGER", hungerBarColor, 1,
            out hudHungerValueLabel);
        hudThirstSlider = CreateHudVitalsBar(root, "THIRST", thirstBarColor, 2,
            out hudThirstValueLabel);
        hudHygieneSlider = CreateHudVitalsBar(root, "HYGIENE", hygieneBarColor, 3,
            out hudHygieneValueLabel);
        hudSanitySlider = CreateHudVitalsBar(root, "SANITY", sanityBarColor, 4,
            out hudSanityValueLabel);

        RefreshHudVitals();
    }

    private Slider CreateHudVitalsBar(RectTransform root, string labelText, Color color,
        int index, out TMP_Text valueLabel)
    {
        float rowY = HudPadding + index * (HudRowHeight + HudRowSpacing);
        float barY = rowY + (HudRowHeight - HudBarHeight) * 0.5f;

        TMP_Text label = RuntimeUI.CreateText(root, "HUD" + labelText + "Name", labelText,
            13f, new Color(1f, 1f, 1f, 0.78f), TextAlignmentOptions.MidlineLeft);
        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = new Vector2(0f, 1f);
        labelRect.anchorMax = new Vector2(0f, 1f);
        labelRect.pivot = new Vector2(0f, 1f);
        labelRect.anchoredPosition = new Vector2(HudPadding, -rowY);
        labelRect.sizeDelta = new Vector2(HudLabelWidth, HudRowHeight);

        GameObject barGo = new GameObject(labelText + " Bar",
            typeof(RectTransform), typeof(Slider));
        barGo.transform.SetParent(root, false);

        RectTransform barRect = barGo.GetComponent<RectTransform>();
        barRect.anchorMin = new Vector2(0f, 1f);
        barRect.anchorMax = new Vector2(0f, 1f);
        barRect.pivot = new Vector2(0f, 1f);
        barRect.anchoredPosition = new Vector2(
            HudPadding + HudLabelWidth + HudGap, -barY);
        barRect.sizeDelta = new Vector2(HudBarWidth, HudBarHeight);

        Image track = RuntimeUI.CreateImage(barGo.transform, "Background", vitalsTrackColor, RawUiLibrary.Pill);
        Stretch(track.rectTransform);
        track.raycastTarget = false;

        Image fill = RuntimeUI.CreateImage(barGo.transform, "Fill", color, RawUiLibrary.Pill);
        Stretch(fill.rectTransform);
        fill.raycastTarget = false;

        Slider slider = barGo.GetComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.targetGraphic = fill;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 100f;
        slider.value = 100f;
        slider.interactable = false;
        slider.transition = Selectable.Transition.None;

        valueLabel = RuntimeUI.CreateText(root, "HUD" + labelText + "Value", "100%",
            13f, color, TextAlignmentOptions.MidlineRight);
        RectTransform valueRect = valueLabel.rectTransform;
        valueRect.anchorMin = new Vector2(0f, 1f);
        valueRect.anchorMax = new Vector2(0f, 1f);
        valueRect.pivot = new Vector2(0f, 1f);
        valueRect.anchoredPosition = new Vector2(
            HudPadding + HudLabelWidth + HudGap + HudBarWidth + HudGap, -rowY);
        valueRect.sizeDelta = new Vector2(HudValueWidth, HudRowHeight);

        return slider;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void RefreshHudVitals()
    {
        if (playerVitals == null) playerVitals = PlayerVitals.instance;
        if (playerVitals == null) return;

        SetSlider(hudHealthSlider, playerVitals.currentHealth, playerVitals.maxHealth);
        SetSlider(hudHungerSlider, playerVitals.hunger, 100f);
        SetSlider(hudThirstSlider, playerVitals.thirst, 100f);
        SetSlider(hudHygieneSlider, playerVitals.hygiene, 100f);
        SetSlider(hudSanitySlider, playerVitals.Sanity, 100f);

        UpdateBarValue(hudHealthValueLabel, playerVitals.currentHealth, playerVitals.maxHealth);
        UpdateBarValue(hudHungerValueLabel, playerVitals.hunger, 100f);
        UpdateBarValue(hudThirstValueLabel, playerVitals.thirst, 100f);
        UpdateBarValue(hudHygieneValueLabel, playerVitals.hygiene, 100f);
        UpdateBarValue(hudSanityValueLabel, playerVitals.Sanity, 100f);
    }

    private Slider FindBarSlider(string childName)
    {
        if (playerPhonePanel == null) return null;

        Transform child = playerPhonePanel.transform.Find(childName);
        return child != null ? child.GetComponent<Slider>() : null;
    }

    private void StyleVitalsBar(Slider slider, Color fillColor, string labelText,
        ref TMP_Text valueLabel)
    {
        if (slider == null) return;

        // The bars are read-only: no dragging, no handle knob.
        slider.interactable = false;
        slider.transition = Selectable.Transition.None;

        if (slider.handleRect != null)
            slider.handleRect.gameObject.SetActive(false);

        Transform background = slider.transform.Find("Background");
        if (background != null)
        {
            Image track = background.GetComponent<Image>();
            if (track != null)
            {
                track.color = vitalsTrackColor;
                track.raycastTarget = false;
            }
        }

        if (slider.fillRect != null)
        {
            Image fill = slider.fillRect.GetComponent<Image>();
            if (fill != null)
            {
                fill.color = fillColor;
                fill.raycastTarget = false;
            }
        }

        RectTransform barRect = slider.GetComponent<RectTransform>();
        if (barRect == null) return;

        Vector2 barPosition = barRect.anchoredPosition;
        float halfWidth = barRect.sizeDelta.x * 0.5f;

        TMP_Text nameLabel = EnsurePhoneLabel("Vitals" + labelText + "Name", labelText, 16f);
        RectTransform nameRect = nameLabel.rectTransform;
        nameRect.anchorMin = new Vector2(0.5f, 0.5f);
        nameRect.anchorMax = new Vector2(0.5f, 0.5f);
        nameRect.pivot = new Vector2(0f, 0f);
        nameRect.anchoredPosition = new Vector2(barPosition.x - halfWidth, barPosition.y + 11f);
        nameRect.sizeDelta = new Vector2(barRect.sizeDelta.x, 17f);
        nameLabel.alignment = TextAlignmentOptions.BottomLeft;
        nameLabel.color = new Color(1f, 1f, 1f, 0.72f);

        valueLabel = EnsurePhoneLabel("Vitals" + labelText + "Value", "100%", 18f);
        RectTransform valueRect = valueLabel.rectTransform;
        valueRect.anchorMin = new Vector2(0.5f, 0.5f);
        valueRect.anchorMax = new Vector2(0.5f, 0.5f);
        valueRect.pivot = new Vector2(0f, 0.5f);
        valueRect.anchoredPosition = new Vector2(barPosition.x + halfWidth + 10f, barPosition.y);
        valueRect.sizeDelta = new Vector2(64f, 24f);
        valueLabel.alignment = TextAlignmentOptions.MidlineLeft;
        valueLabel.color = fillColor;
        valueLabel.fontStyle = FontStyles.Bold;
    }

    private TMP_Text EnsurePhoneLabel(string name, string text, float fontSize)
    {
        if (playerPhonePanel == null) return null;

        Transform existing = playerPhonePanel.transform.Find(name);
        if (existing != null)
        {
            TMP_Text label = existing.GetComponent<TMP_Text>();
            if (label != null) return label;
        }

        return RuntimeUI.CreateText(playerPhonePanel.transform, name, text, fontSize,
            Color.white, TextAlignmentOptions.MidlineLeft);
    }

    private void EnsureVitalsHeader()
    {
        if (playerPhonePanel == null) return;
        if (playerPhonePanel.transform.Find("VitalsHeader") != null) return;

        TMP_Text header = RuntimeUI.CreateText(playerPhonePanel.transform, "VitalsHeader",
            "VITALS", 20f, new Color(1f, 1f, 1f, 0.55f),
            TextAlignmentOptions.MidlineLeft);

        RectTransform headerRect = header.rectTransform;
        headerRect.anchorMin = new Vector2(0.5f, 0.5f);
        headerRect.anchorMax = new Vector2(0.5f, 0.5f);
        headerRect.pivot = new Vector2(0f, 0.5f);
        headerRect.anchoredPosition = new Vector2(-80f, -30f);
        headerRect.sizeDelta = new Vector2(260f, 24f);
    }

    private static void UpdateBarValue(TMP_Text label, float value, float maxValue)
    {
        if (label == null) return;

        float safeMax = Mathf.Max(1f, maxValue);
        label.text = Mathf.RoundToInt(Mathf.Clamp01(value / safeMax) * 100f) + "%";
    }

    private void CacheSurvivalUI()
    {
        if (playerVitals == null) playerVitals = PlayerVitals.instance;
        if (playerVitals == null) playerVitals = Object.FindFirstObjectByType<PlayerVitals>();

        Slider[] sliders = GetComponentsInChildren<Slider>(true);
        foreach (Slider slider in sliders)
        {
            // The main HUD bars are not phone vitals.
            if (hudVitalsRoot != null && slider.transform.IsChildOf(hudVitalsRoot))
                continue;

            string n = slider.gameObject.name.ToLowerInvariant().Replace(" ", string.Empty);

            if (healthSlider == null && n.Contains("health")) healthSlider = slider;
            if (hungerSlider == null && n.Contains("hunger")) hungerSlider = slider;
            if (thirstSlider == null && n.Contains("thirst")) thirstSlider = slider;
            if (hygieneSlider == null && n.Contains("hygiene")) hygieneSlider = slider;
            if (sanitySlider == null && n.Contains("stress")) sanitySlider = slider;
            if (sanitySlider == null && n.Contains("sanity")) sanitySlider = slider;
            if (solarPowerSlider == null && n.Contains("solar")) solarPowerSlider = slider;
            if (phoneBatterySlider == null && n.Contains("phonebattery")) phoneBatterySlider = slider;
        }

        PrepareSlider(healthSlider);
        PrepareSlider(hungerSlider);
        PrepareSlider(thirstSlider);
        PrepareSlider(hygieneSlider);
        PrepareSlider(sanitySlider);
        PrepareSlider(solarPowerSlider);
        PrepareSlider(phoneBatterySlider);

        RenameStressLabels();
    }

    private static void PrepareSlider(Slider slider)
    {
        if (slider == null) return;
        slider.minValue = 0f;
        slider.maxValue = 100f;
    }

    private void RenameStressLabels()
    {
        TMP_Text[] texts = GetComponentsInChildren<TMP_Text>(true);
        foreach (TMP_Text text in texts)
        {
            if (text == null || string.IsNullOrEmpty(text.text)) continue;

            string trimmed = text.text.Trim().TrimEnd(':').Trim();
            if (string.Equals(trimmed, "Stress", System.StringComparison.OrdinalIgnoreCase))
                text.text = "Sanity";
        }
    }

    // ------------------------------------------------------------------
    // PHONE SECTIONS
    // ------------------------------------------------------------------

    /// <summary>
    /// Adds the empty TASKS section to the phone. The panel is built once and
    /// kept as a child of PhonePanel so future task UI can fill TaskList.
    /// </summary>
    public void EnsureTaskSection(bool showForEditing = false)
    {
        if (playerPhonePanel == null)
        {
            GameObject panelGo = GameObject.Find("PhonePanel");
            if (panelGo != null) playerPhonePanel = panelGo;
        }

        if (playerPhonePanel == null) return;
        Transform root = playerPhonePanel.transform;

        if (taskButton == null)
        {
            Transform existing = root.Find("TaskButton");
            if (existing != null) taskButton = existing.gameObject;
        }

        if (taskPanel == null)
        {
            Transform existing = root.Find("TaskPanel");
            if (existing != null) taskPanel = existing.gameObject;
        }

        if (taskListContainer == null && taskPanel != null)
            taskListContainer = taskPanel.transform.Find("TaskList") as RectTransform;

        if (taskPanel == null)
        {
            Image panelImage = RuntimeUI.CreateImage(root, "TaskPanel",
                new Color(0.055f, 0.060f, 0.075f, 0.985f));
            taskPanel = panelImage.gameObject;

            RectTransform panelRect = panelImage.rectTransform;
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = new Vector2(0f, -5f);
            panelRect.sizeDelta = new Vector2(540f, 650f);

            Image accent = RuntimeUI.CreateImage(taskPanel.transform, "TaskAccent",
                new Color(0.34f, 0.68f, 0.90f, 1f));
            RectTransform accentRect = accent.rectTransform;
            accentRect.anchorMin = new Vector2(0f, 1f);
            accentRect.anchorMax = new Vector2(1f, 1f);
            accentRect.pivot = new Vector2(0.5f, 1f);
            accentRect.anchoredPosition = Vector2.zero;
            accentRect.sizeDelta = new Vector2(0f, 5f);

            TMP_Text header = RuntimeUI.CreateText(taskPanel.transform, "TaskHeader",
                "TASKS", 38f, new Color(0.74f, 0.92f, 1f));
            header.fontStyle = FontStyles.Bold;
            header.alignment = TextAlignmentOptions.Center;
            RectTransform headerRect = header.rectTransform;
            headerRect.anchorMin = new Vector2(0.5f, 1f);
            headerRect.anchorMax = new Vector2(0.5f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = new Vector2(0f, -18f);
            headerRect.sizeDelta = new Vector2(260f, 50f);

            RectTransform list = RuntimeUI.CreateRect(taskPanel.transform, "TaskList");
            taskListContainer = list;
            list.anchorMin = new Vector2(0f, 0f);
            list.anchorMax = new Vector2(1f, 1f);
            list.offsetMin = new Vector2(28f, 82f);
            list.offsetMax = new Vector2(-28f, -86f);

            Image listBackground = RuntimeUI.CreateImage(list, "EmptyState",
                new Color(0.085f, 0.095f, 0.12f, 1f));
            RectTransform emptyRect = listBackground.rectTransform;
            emptyRect.anchorMin = Vector2.zero;
            emptyRect.anchorMax = Vector2.one;
            emptyRect.offsetMin = Vector2.zero;
            emptyRect.offsetMax = Vector2.zero;

            TMP_Text empty = RuntimeUI.CreateText(listBackground.transform, "EmptyTaskText",
                "No tasks yet.\nNew tasks will appear here.", 27f,
                new Color(0.62f, 0.68f, 0.76f));
            RectTransform emptyTextRect = empty.rectTransform;
            emptyTextRect.anchorMin = Vector2.zero;
            emptyTextRect.anchorMax = Vector2.one;
            emptyTextRect.offsetMin = new Vector2(18f, 18f);
            emptyTextRect.offsetMax = new Vector2(-18f, -18f);

            CreatePhoneSectionButton(taskPanel.transform, "TaskBackButton", "BACK",
                new Vector2(100f, 42f), new Vector2(20f, -18f),
                new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Color(0.22f, 0.28f, 0.36f, 1f), HideTaskSection);

            CreatePhoneSectionButton(taskPanel.transform, "TaskCloseButton", "X",
                new Vector2(42f, 42f), new Vector2(-18f, -18f),
                new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Color(0.24f, 0.22f, 0.22f, 1f), HideTaskSection);

            taskPanel.SetActive(showForEditing);
        }

        if (taskButton == null)
        {
            taskButton = CreatePhoneSectionButton(root, "TaskButton", "TASKS",
                new Vector2(132f, 46f), new Vector2(22f, 18f),
                new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Color(0.20f, 0.42f, 0.58f, 1f), ToggleTaskSection);
        }

        if (!taskSectionWired)
        {
            taskSectionWired = true;

            Button button = taskButton != null ? taskButton.GetComponent<Button>() : null;
            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(ToggleTaskSection);
            }

            if (taskPanel != null)
            {
                Transform back = taskPanel.transform.Find("TaskBackButton");
                Button backButton = back != null ? back.GetComponent<Button>() : null;
                if (backButton != null)
                {
                    backButton.onClick.RemoveAllListeners();
                    backButton.onClick.AddListener(HideTaskSection);
                }

                Transform close = taskPanel.transform.Find("TaskCloseButton");
                Button closeButton = close != null ? close.GetComponent<Button>() : null;
                if (closeButton != null)
                {
                    closeButton.onClick.RemoveAllListeners();
                    closeButton.onClick.AddListener(HideTaskSection);
                }
            }
        }
    }

    public void ToggleTaskSection()
    {
        if (taskPanel == null) EnsureTaskSection(false);
        if (taskPanel == null) return;

        if (taskPanel.activeSelf) HideTaskSection();
        else ShowTaskSection();
    }

    public void ShowTaskSection()
    {
        if (taskPanel == null) EnsureTaskSection(false);
        if (taskPanel == null) return;

        taskPanel.SetActive(true);
        taskPanel.transform.SetAsLastSibling();
    }

    public void HideTaskSection()
    {
        if (taskPanel != null) taskPanel.SetActive(false);
    }

    private static GameObject CreatePhoneSectionButton(Transform parent, string name,
        string labelText, Vector2 size, Vector2 position, Vector2 anchor, Vector2 pivot,
        Color color, UnityEngine.Events.UnityAction onClick)
    {
        Image image = RuntimeUI.CreateImage(parent, name, color, RawUiLibrary.Pill);
        RectTransform rect = image.rectTransform;
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        Navigation navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;
        button.onClick.AddListener(onClick);

        TMP_Text label = RuntimeUI.CreateText(image.transform, "Label", labelText,
            Mathf.Clamp(size.y * 0.42f, 16f, 26f), Color.white);
        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        return image.gameObject;
    }

    // ------------------------------------------------------------------
    // PANELS
    // ------------------------------------------------------------------

    public void ShowInteractButton(bool show)
    {
        if (interactButton != null) interactButton.SetActive(show);
    }

    public void ToggleBackpack()
    {
        // Backpack panel is intentionally disabled in this build.
    }

    public void TogglePlayerPhone()
    {
        // PhoneButton is wired both in the scene and by MobileInputManager.
        // Ignore the duplicate callback so one tap only toggles once.
        if (lastToggleFrame == Time.frameCount) return;
        lastToggleFrame = Time.frameCount;

        lastActivityTime = Time.unscaledTime;
        hudHiddenByIdle = false;

        bool isOpening = (playerPhonePanel != null && !playerPhonePanel.activeSelf);
        CloseAllMenus(); 
        
        if (isOpening) 
        {
            if (playerPhonePanel != null) playerPhonePanel.SetActive(true);
            if (mobileHUD != null) mobileHUD.SetActive(false);

            EnsureVitalsBars();
            EnsureTaskSection(false);
            HideTaskSection();
            GroceryUI.Hide();
            RefreshFromVitals();
        }
        else
        {
            if (mobileHUD != null) mobileHUD.SetActive(true);
        }
    }

    public void CloseAllMenus()
    {
        if (backpackPanel != null) backpackPanel.SetActive(false);
        if (prepStationUI != null) prepStationUI.SetActive(false);
        if (taskPanel != null) taskPanel.SetActive(false);
        GroceryUI.Hide();
        if (playerPhonePanel != null) playerPhonePanel.SetActive(false);
        ArmoryUI.Hide();
    }

    public void CloseTutorial()
    {
        if (tutorialPanel != null) tutorialPanel.SetActive(false);

        // Bring the normal HUD back only after the tutorial overlay is gone.
        SetTutorialHudVisible(true);

        // PlayerInteract owns the interact button visibility so it only shows
        // when the player is actually aiming at something usable.
        Time.timeScale = 1f; 
    }

    /// <summary>
    /// The tutorial is a full-screen overlay, so the mobile HUD, money panel
    /// and backpack button are all hidden together until the player starts.
    /// </summary>
    private void SetTutorialHudVisible(bool visible)
    {
        if (mobileHUD != null) mobileHUD.SetActive(visible);

        MoneyManager wallet = MoneyManager.instance;
        if (wallet == null && !visible) wallet = MoneyManager.GetOrCreate();
        if (wallet != null) wallet.SetHudVisible(visible);

        PlayerExperience experience = PlayerExperience.instance;
        if (experience == null && !visible) experience = PlayerExperience.GetOrCreate();
        if (experience != null) experience.SetHudVisible(visible);

        IngredientBagUI bag = IngredientBagUI.instance;
        if (bag == null && !visible) bag = IngredientBagUI.GetOrCreate();
        if (bag != null) bag.SetHudVisible(visible);
    }
}
