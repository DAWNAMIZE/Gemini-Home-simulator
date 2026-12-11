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
        {
            GameObject dashObject = Instantiate(
                jumpButton.gameObject, jumpButton.transform.parent);
            dashObject.name = "DashButton";
            dashObject.SetActive(true);
            dashButton = dashObject.GetComponent<Button>();

            RectTransform jumpRect = jumpButton.transform as RectTransform;
            RectTransform dashRect = dashObject.transform as RectTransform;
            if (jumpRect != null && dashRect != null)
            {
                dashRect.anchoredPosition =
                    jumpRect.anchoredPosition - new Vector2(jumpRect.sizeDelta.x + 10f, 0f);
            }

            TMP_Text label = dashObject.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = "Dash";
        }

        if (dashButton != null)
        {
            dashButton.onClick.RemoveListener(OnDashClicked);
            dashButton.onClick.AddListener(OnDashClicked);
        }
    }

    void Update()
    {
        if (screenTouch != null)
            MoveInput = screenTouch.MoveInput;
        else if (moveJoystick)
            MoveInput = new Vector2(moveJoystick.Horizontal(), moveJoystick.Vertical());

        if (screenTouchLook != null)
            LookInput = screenTouchLook.LookInput;
        else if (lookJoystick)
            LookInput = new Vector2(lookJoystick.Horizontal(), lookJoystick.Vertical());

        if (holdButton)
            InteractHeld = holdButton.IsHeld;

        HandleKeyboardInput();
        UpdateDashButtonState();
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