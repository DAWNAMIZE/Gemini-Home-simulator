using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Builds the runtime HUD "Powers" button and the radial power wheel overlay.
/// Purely code-driven so no scene or prefab wiring is needed.
/// </summary>
[DefaultExecutionOrder(110)]
public class PowerWheelUI : MonoBehaviour
{
    private const int WheelCanvasSortingOrder = 960;
    private const float WheelRadius = 250f;
    private const float SlotSize = 168f;
    private const float WheelCenterY = -26f;
    private const float OpenAnimDuration = 0.16f;
    private const string IdleInfo =
        "Choose a power  -  aim with the crosshair  -  tap STRIKE";

    private class SlotView
    {
        public PowerType type;
        public PowerDefinition definition;
        public RectTransform rect;
        public Image background;
        public Image glow;
        public Image ring;
        public Image armedRing;
        public TMP_Text nameLabel;
        public TMP_Text cooldownLabel;
    }

    private PowerController controller;
    private PhoneUIManager phoneUI;

    // HUD button.
    private GameObject hudButtonGo;
    private Image hudRing;

    // Wheel.
    private readonly SlotView[] slots = new SlotView[5];
    private GameObject canvasGo;
    private CanvasGroup canvasGroup;
    private RectTransform wheelRoot;
    private Button hubButton;
    private TMP_Text hubLabel;
    private TMP_Text infoText;
    private bool wheelOpen;
    private float openTime;
    private bool initialized;

    public bool IsOpen { get { return wheelOpen; } }

    public void Initialize(PowerController powerController, PhoneUIManager ui)
    {
        if (initialized) return;
        initialized = true;
        controller = powerController;
        phoneUI = ui;

        BuildHudButton();
        BuildWheel();
    }

    public void Shutdown()
    {
        CloseWheelImmediate();
        if (hudButtonGo != null)
        {
            hudButtonGo.SetActive(false);
            Destroy(hudButtonGo);
            hudButtonGo = null;
            hudRing = null;
        }
        if (canvasGo != null)
        {
            canvasGo.SetActive(false);
            Destroy(canvasGo);
            canvasGo = null;
        }
    }

    void OnDestroy()
    {
        Shutdown();
    }

    // ------------------------------------------------------------------
    // HUD BUTTON
    // ------------------------------------------------------------------

    private void BuildHudButton()
    {
        if (phoneUI == null || phoneUI.mobileHUD == null) return;

        Transform hud = phoneUI.mobileHUD.transform;
        RectTransform sourceRect = null;
        Image sourceImage = null;
        TMP_Text sourceLabel = null;
        if (phoneUI.interactButton != null)
        {
            sourceRect = phoneUI.interactButton.transform as RectTransform;
            sourceImage = phoneUI.interactButton.GetComponent<Image>();
            sourceLabel = phoneUI.interactButton.GetComponentInChildren<TMP_Text>(true);
        }

        GameObject go = new GameObject("PowersButton",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(hud, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        if (sourceRect != null)
        {
            rt.anchorMin = sourceRect.anchorMin;
            rt.anchorMax = sourceRect.anchorMax;
            rt.pivot = sourceRect.pivot;
            rt.localScale = sourceRect.localScale;
            rt.anchoredPosition = sourceRect.anchoredPosition + new Vector2(0f, 162f);
        }
        else
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = new Vector3(0.81f, 0.81f, 1f);
            rt.anchoredPosition = new Vector2(343f, 15f);
        }
        rt.sizeDelta = new Vector2(124f, 124f);

        Image image = go.GetComponent<Image>();
        RuntimeUI.ApplyRawSprite(image, sourceImage != null && sourceImage.sprite != null ? sourceImage.sprite : RawUiLibrary.Circle);
        image.color = Color.white;
        image.raycastTarget = true;

        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.95f, 0.97f, 1f, 1f);
        colors.pressedColor = new Color(0.78f, 0.80f, 0.86f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.7f, 0.7f, 0.7f, 0.6f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        Navigation nav = button.navigation;
        nav.mode = Navigation.Mode.None;
        button.navigation = nav;
        button.onClick.AddListener(OnHudButtonClicked);

        // Accent ring that glows when a power is armed.
        Image ring = RuntimeUI.CreateImage(go.transform, "AccentRing", new Color(1f, 1f, 1f, 0f));
        RuntimeUI.ApplyRawSprite(ring, PowerSprites.Ring);
        ring.type = Image.Type.Simple;
        ring.raycastTarget = false;
        RectTransform ringRect = ring.rectTransform;
        ringRect.anchorMin = Vector2.zero;
        ringRect.anchorMax = Vector2.one;
        ringRect.offsetMin = new Vector2(-10f, -10f);
        ringRect.offsetMax = new Vector2(10f, 10f);
        ring.gameObject.SetActive(false);

        Color labelColor = sourceLabel != null
            ? sourceLabel.color
            : new Color(0.196f, 0.196f, 0.196f, 1f);
        TMP_Text label = RuntimeUI.CreateText(go.transform, "Label", "Powers", 23f, labelColor);
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;
        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        hudButtonGo = go;
        hudRing = ring;
    }

    private void OnHudButtonClicked()
    {
        ToggleWheel();
    }

    // ------------------------------------------------------------------
    // WHEEL CONSTRUCTION
    // ------------------------------------------------------------------

    private void BuildWheel()
    {
        Canvas canvas = RuntimeUI.CreateOverlayCanvas("PowerWheelCanvas", WheelCanvasSortingOrder);
        canvasGo = canvas.gameObject;

        RectTransform content = RuntimeUI.CreateRect(canvas.transform, "Content");
        content.anchorMin = Vector2.zero;
        content.anchorMax = Vector2.one;
        content.offsetMin = Vector2.zero;
        content.offsetMax = Vector2.zero;

        canvasGroup = content.gameObject.AddComponent<CanvasGroup>();
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;
        canvasGroup.alpha = 1f;

        // Invisible dim backdrop; tapping it still closes the wheel without disarming.
        Image backdrop = RuntimeUI.CreateImage(content, "Backdrop", new Color(0.012f, 0.018f, 0.035f, 0f));
        Stretch(backdrop.rectTransform);
        backdrop.raycastTarget = true;
        Button backButton = backdrop.gameObject.AddComponent<Button>();
        backButton.targetGraphic = backdrop;
        backButton.transition = Selectable.Transition.None;
        Navigation backNav = backButton.navigation;
        backNav.mode = Navigation.Mode.None;
        backButton.navigation = backNav;
        backButton.onClick.AddListener(OnBackdropClicked);

        Image backGlow = RuntimeUI.CreateImage(content, "BackGlow", new Color(0.3f, 0.48f, 0.95f, 0.085f));
        RuntimeUI.ApplyRawSprite(backGlow, PowerSprites.Glow);
        backGlow.type = Image.Type.Simple;
        backGlow.raycastTarget = false;
        SetCentered(backGlow.rectTransform, new Vector2(0f, -26f), new Vector2(1180f, 1180f));

        wheelRoot = RuntimeUI.CreateRect(content, "Wheel");
        wheelRoot.anchorMin = new Vector2(0.5f, 0.5f);
        wheelRoot.anchorMax = new Vector2(0.5f, 0.5f);
        wheelRoot.pivot = new Vector2(0.5f, 0.5f);
        wheelRoot.sizeDelta = new Vector2(900f, 900f);
        wheelRoot.anchoredPosition = new Vector2(0f, WheelCenterY);

        // Wheel body: soft dark disc with two faint concentric rings.
        Image wheelDisc = RuntimeUI.CreateImage(wheelRoot, "WheelDisc", new Color(0.035f, 0.045f, 0.075f, 0.8f));
        RuntimeUI.ApplyRawSprite(wheelDisc, PowerSprites.Circle);
        wheelDisc.raycastTarget = false;
        SetCentered(wheelDisc.rectTransform, Vector2.zero, new Vector2(672f, 672f));

        Image wheelRingOuter = RuntimeUI.CreateImage(wheelRoot, "WheelRingOuter", new Color(0.78f, 0.86f, 1f, 0.14f));
        RuntimeUI.ApplyRawSprite(wheelRingOuter, PowerSprites.ThinRing);
        wheelRingOuter.raycastTarget = false;
        SetCentered(wheelRingOuter.rectTransform, Vector2.zero, new Vector2(672f, 672f));

        Image wheelRingInner = RuntimeUI.CreateImage(wheelRoot, "WheelRingInner", new Color(0.78f, 0.86f, 1f, 0.16f));
        RuntimeUI.ApplyRawSprite(wheelRingInner, PowerSprites.ThinRing);
        wheelRingInner.raycastTarget = false;
        SetCentered(wheelRingInner.rectTransform, Vector2.zero, new Vector2(292f, 292f));

        // Pentagon spokes between the five slots.
        for (int i = 0; i < 5; i++)
        {
            Vector2 a = SlotPosition(i);
            Vector2 b = SlotPosition((i + 1) % 5);
            Image spoke = RuntimeUI.CreateImage(wheelRoot, "Spoke" + i, new Color(0.8f, 0.87f, 1f, 0.12f));
            spoke.raycastTarget = false;
            RectTransform sr = spoke.rectTransform;
            sr.anchorMin = new Vector2(0.5f, 0.5f);
            sr.anchorMax = new Vector2(0.5f, 0.5f);
            sr.pivot = new Vector2(0.5f, 0.5f);
            Vector2 delta = b - a;
            sr.anchoredPosition = (a + b) * 0.5f;
            sr.sizeDelta = new Vector2(delta.magnitude, 3f);
            sr.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        // Slots.
        for (int i = 0; i < PowerCatalog.All.Length && i < slots.Length; i++)
            slots[i] = BuildSlot(PowerCatalog.All[i], i);

        BuildHub();
        BuildHeader(content);

        canvasGo.SetActive(false);
        wheelOpen = false;
    }

    private SlotView BuildSlot(PowerDefinition def, int index)
    {
        SlotView slot = new SlotView();
        slot.type = def.type;
        slot.definition = def;

        GameObject go = new GameObject("Slot_" + def.type,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(wheelRoot, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = SlotPosition(index);
        rect.sizeDelta = new Vector2(SlotSize, SlotSize);
        slot.rect = rect;

        Image bg = go.GetComponent<Image>();
        RuntimeUI.ApplyRawSprite(bg, PowerSprites.Circle);
        bg.type = Image.Type.Simple;
        bg.color = Color.Lerp(new Color(0.07f, 0.085f, 0.125f, 0.97f), def.accent, 0.2f);
        bg.raycastTarget = true;
        slot.background = bg;

        Button button = go.GetComponent<Button>();
        button.targetGraphic = bg;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.92f, 0.94f, 1f, 1f);
        colors.pressedColor = new Color(0.72f, 0.75f, 0.82f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        Navigation nav = button.navigation;
        nav.mode = Navigation.Mode.None;
        button.navigation = nav;
        PowerType captured = def.type;
        button.onClick.AddListener(delegate { OnSlotClicked(captured); });

        Image glow = RuntimeUI.CreateImage(go.transform, "Glow",
            new Color(def.accent.r, def.accent.g, def.accent.b, 0.22f));
        RuntimeUI.ApplyRawSprite(glow, PowerSprites.Glow);
        glow.raycastTarget = false;
        Stretch(glow.rectTransform, 8f);
        slot.glow = glow;

        Image ring = RuntimeUI.CreateImage(go.transform, "Ring",
            new Color(def.accent.r, def.accent.g, def.accent.b, 0.86f));
        RuntimeUI.ApplyRawSprite(ring, PowerSprites.Ring);
        ring.raycastTarget = false;
        Stretch(ring.rectTransform, 3f);
        slot.ring = ring;

        TMP_Text nameLabel = RuntimeUI.CreateText(go.transform, "Name", def.slotLabel, 23f,
            new Color(0.97f, 0.98f, 1f, 0.98f));
        nameLabel.fontStyle = FontStyles.Bold;
        nameLabel.alignment = TextAlignmentOptions.Center;
        nameLabel.enableAutoSizing = true;
        nameLabel.fontSizeMin = 17f;
        nameLabel.fontSizeMax = 24f;
        nameLabel.lineSpacing = -10f;
        SetCentered(nameLabel.rectTransform, new Vector2(0f, 6f), new Vector2(128f, 72f));
        slot.nameLabel = nameLabel;

        TMP_Text cooldownLabel = RuntimeUI.CreateText(go.transform, "Cooldown",
            def.cooldown.ToString("0.#") + "s", 14f,
            new Color(def.accent.r, def.accent.g, def.accent.b, 0.9f));
        cooldownLabel.fontStyle = FontStyles.Bold;
        cooldownLabel.alignment = TextAlignmentOptions.Center;
        SetCentered(cooldownLabel.rectTransform, new Vector2(0f, -47f), new Vector2(114f, 22f));
        slot.cooldownLabel = cooldownLabel;

        Image armedRing = RuntimeUI.CreateImage(go.transform, "ArmedRing", def.accent);
        RuntimeUI.ApplyRawSprite(armedRing, PowerSprites.Ring);
        armedRing.raycastTarget = false;
        Stretch(armedRing.rectTransform, -13f);
        armedRing.gameObject.SetActive(false);
        slot.armedRing = armedRing;

        return slot;
    }

    private void BuildHub()
    {
        GameObject go = new GameObject("HubButton",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(wheelRoot, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(158f, 158f);

        Image bg = go.GetComponent<Image>();
        RuntimeUI.ApplyRawSprite(bg, PowerSprites.Circle);
        bg.type = Image.Type.Simple;
        bg.color = new Color(0.07f, 0.085f, 0.13f, 0.98f);
        bg.raycastTarget = true;

        Button button = go.GetComponent<Button>();
        button.targetGraphic = bg;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.84f, 0.87f, 0.94f, 1f);
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.66f, 0.69f, 0.78f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        Navigation nav = button.navigation;
        nav.mode = Navigation.Mode.None;
        button.navigation = nav;
        button.onClick.AddListener(OnHubClicked);

        Image ring = RuntimeUI.CreateImage(go.transform, "HubRing", new Color(0.82f, 0.88f, 1f, 0.62f));
        RuntimeUI.ApplyRawSprite(ring, PowerSprites.ThinRing);
        ring.raycastTarget = false;
        Stretch(ring.rectTransform, 2f);

        hubLabel = RuntimeUI.CreateText(go.transform, "HubLabel", "CLOSE", 26f,
            new Color(0.96f, 0.97f, 1f, 0.96f));
        hubLabel.fontStyle = FontStyles.Bold;
        hubLabel.alignment = TextAlignmentOptions.Center;
        hubLabel.characterSpacing = 4f;
        Stretch(hubLabel.rectTransform);

        hubButton = button;
    }

    private void BuildHeader(RectTransform content)
    {
        TMP_Text header = RuntimeUI.CreateText(content, "Header", "POWERS", 34f,
            new Color(0.95f, 0.97f, 1f, 0.96f));
        header.fontStyle = FontStyles.Bold;
        header.alignment = TextAlignmentOptions.Center;
        header.characterSpacing = 14f;
        SetCentered(header.rectTransform, new Vector2(0f, 336f), new Vector2(760f, 46f));

        infoText = RuntimeUI.CreateText(content, "Info",
            IdleInfo, 24f,
            new Color(0.95f, 0.97f, 1f, 0.9f));
        infoText.alignment = TextAlignmentOptions.Center;
        SetCentered(infoText.rectTransform, new Vector2(0f, -424f), new Vector2(1280f, 44f));
    }

    private static Vector2 SlotPosition(int index)
    {
        float angle = (90f - index * 72f) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * WheelRadius;
    }

    private static void Stretch(RectTransform rect, float inset = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    private static void SetCentered(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    // ------------------------------------------------------------------
    // WHEEL STATE
    // ------------------------------------------------------------------

    public void ToggleWheel()
    {
        if (wheelOpen) CloseWheel();
        else OpenWheel();
    }

    public void OpenWheel()
    {
        if (wheelOpen || controller == null) return;
        if (!CanOpenWheel()) return;

        wheelOpen = true;
        openTime = Time.unscaledTime;
        if (canvasGo != null) canvasGo.SetActive(true);
        if (canvasGroup != null) canvasGroup.alpha = 0.12f;
        if (wheelRoot != null) wheelRoot.localScale = Vector3.one * 0.86f;

        RefreshWheelLabels();
        UpdateWheelVisuals();
    }

    public void CloseWheel()
    {
        if (!wheelOpen) return;
        wheelOpen = false;
        if (canvasGo != null) canvasGo.SetActive(false);
    }

    private void CloseWheelImmediate()
    {
        wheelOpen = false;
        if (canvasGo != null) canvasGo.SetActive(false);
    }

    private bool CanOpenWheel()
    {
        if (controller == null) return false;
        if (PlayerVitals.instance != null && PlayerVitals.instance.isDead) return false;
        if (PauseMenuUI.instance != null && PauseMenuUI.instance.IsPaused) return false;
        if (phoneUI == null) return false;
        if (phoneUI.mobileHUD == null || !phoneUI.mobileHUD.activeInHierarchy) return false;
        if (phoneUI.playerPhonePanel != null && phoneUI.playerPhonePanel.activeInHierarchy) return false;
        return true;
    }

    public void OnArmedChanged()
    {
        if (controller == null) return;
        RefreshWheelLabels();
        if (wheelOpen) UpdateWheelVisuals();
        UpdateHudButtonVisuals();
    }

    private void OnBackdropClicked()
    {
        CloseWheel();
    }

    private void OnHubClicked()
    {
        if (controller != null && controller.IsArmed)
            controller.Disarm(true);
        CloseWheel();
    }

    private void OnSlotClicked(PowerType type)
    {
        if (controller != null) controller.TogglePower(type);
        CloseWheel();
    }

    private void RefreshWheelLabels()
    {
        if (controller == null) return;

        PowerDefinition def = controller.ArmedDefinition;
        if (hubLabel != null) hubLabel.text = def != null ? "CANCEL" : "CLOSE";
        if (infoText != null)
        {
            infoText.text = def != null
                ? "<b>" + def.displayName + "</b>  -  " + def.description
                : IdleInfo;
        }
    }

    private void UpdateWheelVisuals()
    {
        if (controller == null) return;

        PowerType armed = controller.ArmedPower;
        float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 5.2f);

        for (int i = 0; i < slots.Length; i++)
        {
            SlotView slot = slots[i];
            if (slot == null) continue;

            PowerDefinition def = slot.definition;
            bool isArmed = slot.type == armed;

            if (slot.armedRing != null)
            {
                if (slot.armedRing.gameObject.activeSelf != isArmed)
                    slot.armedRing.gameObject.SetActive(isArmed);
                if (isArmed)
                {
                    Color rc = def.accent;
                    rc.a = Mathf.Lerp(0.6f, 1f, pulse);
                    slot.armedRing.color = rc;
                    float s = Mathf.Lerp(1f, 1.045f, pulse);
                    slot.armedRing.rectTransform.localScale = new Vector3(s, s, 1f);
                }
            }

            float remaining = controller.GetCooldownRemaining(slot.type);
            bool cooling = remaining > 0.01f;
            if (slot.cooldownLabel != null)
            {
                if (cooling)
                {
                    slot.cooldownLabel.text = "Wait " + remaining.ToString("0.0") + "s";
                    slot.cooldownLabel.color = new Color(1f, 0.72f, 0.42f, 0.96f);
                }
                else
                {
                    slot.cooldownLabel.text = def.cooldown.ToString("0.#") + "s";
                    slot.cooldownLabel.color = new Color(def.accent.r, def.accent.g, def.accent.b, 0.9f);
                }
            }

            if (slot.glow != null)
            {
                float alpha = cooling ? 0.1f : (isArmed ? 0.3f : 0.2f);
                slot.glow.color = new Color(def.accent.r, def.accent.g, def.accent.b, alpha);
            }

            if (slot.background != null)
            {
                Color baseColor = Color.Lerp(new Color(0.07f, 0.085f, 0.125f, 0.97f), def.accent, 0.2f);
                if (cooling) baseColor = Color.Lerp(baseColor, new Color(0.1f, 0.1f, 0.12f, 0.97f), 0.35f);
                slot.background.color = baseColor;
            }
        }
    }

    private void UpdateHudButtonVisuals()
    {
        if (hudRing == null || controller == null) return;

        PowerDefinition def = controller.ArmedDefinition;
        bool armed = def != null;
        if (hudRing.gameObject.activeSelf != armed)
            hudRing.gameObject.SetActive(armed);

        if (!armed) return;

        float pulse = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 5f);
        Color c = def.accent;
        c.a = Mathf.Lerp(0.55f, 1f, pulse);
        hudRing.color = c;
        float s = Mathf.Lerp(0.97f, 1.045f, pulse);
        hudRing.rectTransform.localScale = new Vector3(s, s, 1f);
    }

    // ------------------------------------------------------------------
    // DESKTOP HOTKEYS
    // ------------------------------------------------------------------

    /// <summary>
    /// E opens/closes the wheel and 1-5 select a power directly. Touch and
    /// mouse clicks on the existing buttons keep working unchanged.
    /// </summary>
    private void HandlePowerHotkeys()
    {
        if (IsTyping()) return;

#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.eKey.wasPressedThisFrame) ToggleWheel();

        if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame)
            SelectPowerSlot(0);
        else if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame)
            SelectPowerSlot(1);
        else if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame)
            SelectPowerSlot(2);
        else if (keyboard.digit4Key.wasPressedThisFrame || keyboard.numpad4Key.wasPressedThisFrame)
            SelectPowerSlot(3);
        else if (keyboard.digit5Key.wasPressedThisFrame || keyboard.numpad5Key.wasPressedThisFrame)
            SelectPowerSlot(4);
#else
        if (Input.GetKeyDown(KeyCode.E)) ToggleWheel();

        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
            SelectPowerSlot(0);
        else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
            SelectPowerSlot(1);
        else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
            SelectPowerSlot(2);
        else if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4))
            SelectPowerSlot(3);
        else if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5))
            SelectPowerSlot(4);
#endif
    }

    private void SelectPowerSlot(int index)
    {
        if (controller == null || index < 0 || index >= PowerCatalog.All.Length) return;
        if (!CanOpenWheel()) return;

        controller.TogglePower(PowerCatalog.All[index].type);
        CloseWheel();
    }

    private static bool IsTyping()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null || eventSystem.currentSelectedGameObject == null)
            return false;

        GameObject selected = eventSystem.currentSelectedGameObject;
        return selected.GetComponent<TMP_InputField>() != null ||
               selected.GetComponent<InputField>() != null;
    }

    // ------------------------------------------------------------------
    // UPDATE
    // ------------------------------------------------------------------

    void Update()
    {
        if (controller == null) return;

        HandlePowerHotkeys();

        if (wheelOpen)
        {
            if (!CanOpenWheel())
            {
                CloseWheel();
            }
            else
            {
                float t = Mathf.Clamp01((Time.unscaledTime - openTime) / OpenAnimDuration);
                float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                if (canvasGroup != null) canvasGroup.alpha = Mathf.Lerp(0.12f, 1f, eased);
                if (wheelRoot != null) wheelRoot.localScale = Vector3.one * Mathf.Lerp(0.86f, 1f, eased);
                UpdateWheelVisuals();
            }
        }

        UpdateHudButtonVisuals();
    }
}
