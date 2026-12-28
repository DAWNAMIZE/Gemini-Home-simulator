using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(-50)]
public class MobileInputManager : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("Legacy movement joystick. Leave empty when using ScreenTouchMovement.")]
    public MobileJoystick moveJoystick;
    [Tooltip("Legacy look joystick. Leave empty when using ScreenTouchLook.")]
    public MobileJoystick lookJoystick;
    [Tooltip("Drag-anywhere screen touch movement. Replaces moveJoystick.")]
    public ScreenTouchMovement screenTouch;
    [Tooltip("Drag-anywhere screen touch look. Replaces lookJoystick.")]
    public ScreenTouchLook screenTouchLook;
    public Button interactButton;
    public HoldButton holdButton;
    public Button phoneButton;
    public Button jumpButton;
    public Button dashButton;
    public Button crouchButton;

    [Header("System Connections")]
    public PhoneUIManager phoneUIManager; // DRAG YOUR PHONE MANAGER HERE!

    [Header("Runtime Values")]
    [HideInInspector] public Vector2 MoveInput;
    [HideInInspector] public Vector2 LookInput;
    [HideInInspector] public bool InteractPressed;
    [HideInInspector] public bool InteractHeld;
    [HideInInspector] public bool JumpPressed;
    [HideInInspector] public bool DashPressed;
    [HideInInspector] public bool CrouchToggled;

    private bool isCrouching = false;

    // Dash/Jump HUD styling built at runtime so the saved scene stays untouched.
    private Image dashCooldownFill;
    private Image dashRingImage;
    private Image dashIconImage;
    private TMP_Text dashLabelText;

    private static readonly Color JumpAccent = new Color(0.55f, 0.87f, 1f, 0.95f);
    private static readonly Color DashAccent = new Color(1f, 0.72f, 0.36f, 0.95f);
    private const float ActionButtonGap = 14f;
    // Bottom-right thumb row, kept clear of the order ticket above it.
    private const float ActionRowY = -258f;

    void Start()
    {
        if (screenTouch == null)
            screenTouch = Object.FindFirstObjectByType<ScreenTouchMovement>(FindObjectsInactive.Include);
        if (screenTouchLook == null)
            screenTouchLook = Object.FindFirstObjectByType<ScreenTouchLook>(FindObjectsInactive.Include);

        SetupActionButtons();

        // The interact button in the scene may already be wired to
        // MobilePlayerController.Interact. Only add the legacy polled listener
        // when nothing else handles the click, otherwise one tap interacts twice.
        if (interactButton && interactButton.onClick.GetPersistentEventCount() == 0)
            interactButton.onClick.AddListener(OnInteractClicked);
        if (phoneButton) phoneButton.onClick.AddListener(OnPhoneClicked);
        if (jumpButton) jumpButton.onClick.AddListener(OnJumpClicked);
        if (crouchButton) crouchButton.onClick.AddListener(OnCrouchClicked);
    }

    /// <summary>
    /// Jump already exists in the mobile HUD but ships disabled. Enable it and
    /// build a matching Dash button next to it at runtime, keeping the scene
    /// layout untouched.
    /// </summary>
    private void SetupActionButtons()
    {
        if (jumpButton != null && !jumpButton.gameObject.activeSelf)
            jumpButton.gameObject.SetActive(true);

        if (dashButton == null && jumpButton != null)
            dashButton = CreateDashButton(jumpButton);

        if (jumpButton != null)
        {
            StyleActionButton(jumpButton, MobileHudArt.JumpIcon, "JUMP", JumpAccent,
                new Color(0.07f, 0.11f, 0.16f, 0.84f), false,
                out _, out _, out _, out _);
        }

        if (dashButton != null)
        {
            StyleActionButton(dashButton, MobileHudArt.DashIcon, "DASH", DashAccent,
                new Color(0.15f, 0.10f, 0.06f, 0.84f), true,
                out dashRingImage, out dashIconImage, out dashLabelText, out dashCooldownFill);

            dashButton.onClick.RemoveListener(OnDashClicked);
            dashButton.onClick.AddListener(OnDashClicked);
        }

        LayoutActionButtons();
        UpdateDashButtonState();
    }

    /// <summary>
    /// The saved JumpButton sits at the vertical middle of the right edge,
    /// where the customer order ticket (ServeCanvas, order 950) draws on top
    /// of it. Move the row down into the free bottom-right thumb zone and
    /// tuck Dash beside it.
    /// </summary>
    private void LayoutActionButtons()
    {
        if (jumpButton == null) return;
        RectTransform jumpRect = jumpButton.transform as RectTransform;
        if (jumpRect == null) return;

        Vector2 target = new Vector2(jumpRect.anchoredPosition.x, ActionRowY);
        jumpRect.anchoredPosition = target;

        if (dashButton != null)
        {
            RectTransform dashRect = dashButton.transform as RectTransform;
            if (dashRect != null)
            {
                dashRect.anchoredPosition = target -
                    new Vector2(Mathf.Max(0f, jumpRect.sizeDelta.x) + ActionButtonGap, 0f);
            }
        }
    }

    private Button CreateDashButton(Button template)
    {
        Transform parent = template.transform.parent;
        GameObject dashObject = new GameObject("DashButton",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        dashObject.layer = template.gameObject.layer;
        dashObject.transform.SetParent(parent, false);

        RectTransform jumpRect = template.transform as RectTransform;
        RectTransform dashRect = dashObject.transform as RectTransform;
        if (jumpRect != null && dashRect != null)
        {
            dashRect.anchorMin = jumpRect.anchorMin;
            dashRect.anchorMax = jumpRect.anchorMax;
            dashRect.pivot = jumpRect.pivot;
            dashRect.localRotation = jumpRect.localRotation;
            dashRect.localScale = jumpRect.localScale;
            dashRect.sizeDelta = jumpRect.sizeDelta;
            dashRect.anchoredPosition = jumpRect.anchoredPosition -
                new Vector2(Mathf.Max(0f, jumpRect.sizeDelta.x) + ActionButtonGap, 0f);
            dashRect.SetAsLastSibling();
        }

        dashObject.SetActive(true);
        return dashObject.GetComponent<Button>();
    }

    /// <summary>
    /// Turns a plain Button into a round glassy action button with an accent
    /// ring, a crisp vector icon, a small caption and an optional radial
    /// cooldown sweep. The Button itself keeps handling clicks as before.
    /// </summary>
    private static void StyleActionButton(Button button, Sprite iconSprite, string labelText,
        Color accent, Color backgroundTint, bool withCooldown,
        out Image ringImage, out Image iconImage, out TMP_Text labelComponent,
        out Image cooldownImage)
    {
        ringImage = null;
        iconImage = null;
        labelComponent = null;
        cooldownImage = null;
        if (button == null) return;

        button.transition = Selectable.Transition.ColorTint;

        Image background = button.GetComponent<Image>();
        if (background == null) background = button.gameObject.AddComponent<Image>();
        RuntimeUI.ApplyRawSprite(background, MobileHudArt.Circle);
        background.preserveAspect = true;
        background.raycastTarget = true;
        // Base is slightly dimmed so ColorTint's white/highlight can brighten
        // it and pressed can clearly darken it.
        background.color = new Color(backgroundTint.r * 0.86f,
            backgroundTint.g * 0.86f, backgroundTint.b * 0.86f, backgroundTint.a);
        button.targetGraphic = background;

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.70f, 0.70f, 0.70f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.62f, 0.62f, 0.62f, 0.92f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.07f;
        button.colors = colors;

        // Reuse the existing caption if the template shipped with one.
        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        if (label == null)
        {
            GameObject labelObject = new GameObject("Label",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            labelObject.layer = button.gameObject.layer;
            labelObject.transform.SetParent(button.transform, false);
            label = labelObject.GetComponent<TMP_Text>();
        }

        Image glow = CreateChildImage(button.transform, "Glow",
            MobileHudArt.SoftGlow, new Color(accent.r, accent.g, accent.b, 0.22f));
        StretchRect(glow.rectTransform, 6f, 6f, 6f, 6f);

        ringImage = CreateChildImage(button.transform, "Ring", MobileHudArt.Ring, accent);
        StretchRect(ringImage.rectTransform, 0f, 0f, 0f, 0f);

        iconImage = CreateChildImage(button.transform, "Icon", iconSprite,
            new Color(0.96f, 0.98f, 1f, 0.97f));
        iconImage.preserveAspect = true;
        RectTransform iconRect = iconImage.rectTransform;
        iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.sizeDelta = new Vector2(60f, 60f);
        iconRect.anchoredPosition = new Vector2(0f, 9f);

        labelComponent = label;
        labelComponent.text = labelText;
        labelComponent.fontSize = 14f;
        labelComponent.fontStyle = FontStyles.Bold;
        labelComponent.characterSpacing = 6f;
        labelComponent.alignment = TextAlignmentOptions.Center;
        labelComponent.enableAutoSizing = false;
        labelComponent.color = accent;
        labelComponent.raycastTarget = false;
        RectTransform labelRect = labelComponent.rectTransform;
        labelRect.SetParent(button.transform, false);
        labelRect.anchorMin = labelRect.anchorMax = labelRect.pivot = new Vector2(0.5f, 0.5f);
        labelRect.localScale = Vector3.one;
        labelRect.localRotation = Quaternion.identity;
        labelRect.sizeDelta = new Vector2(96f, 20f);
        labelRect.anchoredPosition = new Vector2(0f, -33f);
        labelRect.SetAsLastSibling();

        if (withCooldown)
        {
            cooldownImage = CreateChildImage(button.transform, "Cooldown",
                MobileHudArt.Circle, new Color(0.02f, 0.03f, 0.05f, 0.74f));
            cooldownImage.type = Image.Type.Filled;
            cooldownImage.fillMethod = Image.FillMethod.Radial360;
            cooldownImage.fillOrigin = (int)Image.Origin360.Top;
            cooldownImage.fillClockwise = true;
            cooldownImage.fillAmount = 0f;
            cooldownImage.raycastTarget = false;
            StretchRect(cooldownImage.rectTransform, 0f, 0f, 0f, 0f);
            cooldownImage.gameObject.SetActive(false);
        }

        if (button.GetComponent<HudPressBounce>() == null)
            button.gameObject.AddComponent<HudPressBounce>();
    }

    private static Image CreateChildImage(Transform parent, string name, Sprite sprite, Color color)
    {
        GameObject child = new GameObject(name,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        child.layer = parent.gameObject.layer;
        child.transform.SetParent(parent, false);
        Image image = child.GetComponent<Image>();
        RuntimeUI.ApplyRawSprite(image, sprite);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void StretchRect(RectTransform rect, float left, float bottom, float right, float top)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    void Update()
    {
        Vector2 touchMove = Vector2.zero;
        if (screenTouch != null)
            touchMove = screenTouch.MoveInput;
        else if (moveJoystick)
            touchMove = new Vector2(moveJoystick.Horizontal(), moveJoystick.Vertical());

        // Desktop testing: WASD adds to (or overrides) the touch stick without
        // changing how the on-screen controls behave on mobile.
        Vector2 keyboardMove = ReadKeyboardMoveInput();
        MoveInput = Vector2.ClampMagnitude(touchMove + keyboardMove, 1f);

        if (screenTouchLook != null)
            LookInput = screenTouchLook.LookInput;
        else if (lookJoystick)
            LookInput = new Vector2(lookJoystick.Horizontal(), lookJoystick.Vertical());

        if (holdButton)
            InteractHeld = holdButton.IsHeld;

        HandleKeyboardInput();
        UpdateDashButtonState();
    }

    /// <summary>W/A/S/D movement for testing on desktop keyboards.</summary>
    private Vector2 ReadKeyboardMoveInput()
    {
        if (IsTyping()) return Vector2.zero;

        // The phone panel and tutorial overlay hide the HUD and cover the
        // touch controls; pause WASD while either is open for the same
        // behavior on desktop.
        PhoneUIManager ui = phoneUIManager != null ? phoneUIManager : PhoneUIManager.instance;
        if (ui != null)
        {
            if (ui.playerPhonePanel != null && ui.playerPhonePanel.activeInHierarchy)
                return Vector2.zero;
            if (ui.tutorialPanel != null && ui.tutorialPanel.activeInHierarchy)
                return Vector2.zero;
        }

#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return Vector2.zero;

        float x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
        float y = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
#else
        float x = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
        float y = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
        return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
#endif
    }

    void LateUpdate()
    {
        InteractPressed = false;
        JumpPressed = false;
        DashPressed = false;
    }

    private void HandleKeyboardInput()
    {
        if (IsTyping()) return;

#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.spaceKey.wasPressedThisFrame) JumpPressed = true;
            if (keyboard.leftShiftKey.wasPressedThisFrame ||
                keyboard.rightShiftKey.wasPressedThisFrame)
                DashPressed = true;
        }

        Gamepad gamepad = Gamepad.current;
        if (gamepad != null)
        {
            if (gamepad.buttonSouth.wasPressedThisFrame) JumpPressed = true;
            if (gamepad.buttonEast.wasPressedThisFrame ||
                gamepad.rightShoulder.wasPressedThisFrame)
                DashPressed = true;
        }
#else
        if (Input.GetKeyDown(KeyCode.Space)) JumpPressed = true;
        if (Input.GetKeyDown(KeyCode.LeftShift) ||
            Input.GetKeyDown(KeyCode.RightShift))
            DashPressed = true;
#endif
    }

    private bool IsTyping()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null || eventSystem.currentSelectedGameObject == null)
            return false;

        GameObject selected = eventSystem.currentSelectedGameObject;
        return selected.GetComponent<TMP_InputField>() != null ||
               selected.GetComponent<InputField>() != null;
    }

    private void UpdateDashButtonState()
    {
        if (dashButton == null) return;

        MobilePlayerController controller = MobilePlayerController.instance;
        bool ready = controller == null || controller.CanDash;
        if (dashButton.interactable != ready)
            dashButton.interactable = ready;

        float cooldown = controller != null ? controller.DashCooldownFraction : 0f;
        float readyBlend = 1f - Mathf.Clamp01(cooldown);

        if (dashCooldownFill != null)
        {
            bool showSweep = cooldown > 0.001f;
            if (dashCooldownFill.gameObject.activeSelf != showSweep)
                dashCooldownFill.gameObject.SetActive(showSweep);
            if (showSweep) dashCooldownFill.fillAmount = cooldown;
        }

        if (dashRingImage != null)
        {
            dashRingImage.color = Color.Lerp(
                new Color(0.72f, 0.52f, 0.34f, 0.32f), DashAccent, readyBlend);
        }
        if (dashIconImage != null)
        {
            dashIconImage.color = Color.Lerp(
                new Color(0.95f, 0.92f, 0.86f, 0.32f),
                new Color(1f, 0.97f, 0.9f, 0.98f), readyBlend);
        }
        if (dashLabelText != null)
        {
            dashLabelText.color = Color.Lerp(
                new Color(0.78f, 0.62f, 0.42f, 0.38f), DashAccent, readyBlend);
        }
    }

    void OnInteractClicked() => InteractPressed = true;

    // THIS IS THE FIX: It now calls the Toggle function!
    void OnPhoneClicked()
    {
        if (phoneUIManager == null) phoneUIManager = PhoneUIManager.instance;
        if (phoneUIManager == null) phoneUIManager = Object.FindFirstObjectByType<PhoneUIManager>();

        if (phoneUIManager != null)
        {
            phoneUIManager.TogglePlayerPhone();
        }
        else
        {
            Debug.LogError("Phone UI Manager is not assigned in the Inspector!");
        }
    }

    void OnJumpClicked() => JumpPressed = true;

    void OnDashClicked() => DashPressed = true;

    void OnCrouchClicked()
    {
        isCrouching = !isCrouching;
        CrouchToggled = isCrouching;
    }
}