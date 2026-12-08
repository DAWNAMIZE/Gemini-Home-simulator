using UnityEngine;

[RequireComponent(typeof(CharacterController))]
[DefaultExecutionOrder(50)]
public class MobilePlayerController : MonoBehaviour
{
    public static MobilePlayerController instance;

    [Header("Movement")]
    public float maxMoveSpeed = 4.5f;
    [Tooltip("How quickly the player reaches the target speed.")]
    public float acceleration = 10f;
    [Tooltip("How quickly the player slides to a stop.")]
    public float deceleration = 14f;
    [Tooltip("Extra easing time for starts and stops. Higher feels smoother.")]
    [Range(0f, 0.25f)] public float movementSmoothTime = 0.06f;
    public float gravity = -20f;

    [Header("Look")]
    public float lookSensitivity = 120f;
    public float lookSmoothTime = 0.04f;
    [Tooltip("Extra smoothing on camera pitch and body yaw. Higher feels steadier.")]
    [Range(0f, 0.2f)] public float rotationSmoothTime = 0.045f;
    public float maxLookAngle = 80f;

    [Header("Recoil")]
    [Tooltip("How quickly the camera settles back after a shot.")]
    public float recoilReturnSpeed = 11f;
    [Tooltip("Maximum accumulated upward recoil in degrees.")]
    public float maxRecoilPitch = 12f;
    [Tooltip("Maximum accumulated sideways recoil in degrees.")]
    public float maxRecoilYaw = 5f;
    [Tooltip("Field-of-view punch added per shot, in degrees.")]
    public float recoilFovPunch = 2.2f;
    [Tooltip("How quickly the FOV punch settles back.")]
    public float recoilFovReturnSpeed = 9f;

    [Header("References")]
    public Transform cameraHolder;
    public MobileInputManager inputManager;

    [Header("Interaction")]
    public float interactDistance = 3f;

    private CharacterController controller;
    private Camera playerCamera;
    private float baseFieldOfView = 60f;
    private float recoilPitch;
    private float recoilYaw;
    private float recoilFov;

    // Movement Variables
    private Vector3 currentVelocity;
    private Vector3 velocitySmooth;
    private float verticalVelocity;

    // Look Variables
    private float xRotation;
    private Vector2 lookVelocity;
    private Vector2 currentLookDelta;
    private float smoothedPitch;
    private float pitchVelocity;
    private float targetYaw;
    private float smoothedYaw;
    private float yawVelocity;

    void Awake()
    {
        if (instance == null) instance = this;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Start()
    {
        controller = GetComponent<CharacterController>();
        
        if (inputManager == null)
        {
            inputManager = Object.FindFirstObjectByType<MobileInputManager>();
        }

        if (playerCamera == null)
            playerCamera = cameraHolder != null ? cameraHolder.GetComponent<Camera>() : GetComponentInChildren<Camera>();

        if (playerCamera != null)
            baseFieldOfView = playerCamera.fieldOfView;

        targetYaw = smoothedYaw = transform.eulerAngles.y;
        smoothedPitch = xRotation;
    }

    void Update()
    {
        // The game-over screen freezes time, but keep the controller quiet too.
        if (PlayerVitals.instance != null && PlayerVitals.instance.isDead) return;

        // Look first so movement follows this frame's facing direction.
        HandleLook();
        HandleMovement();
        UpdateRecoil(Time.deltaTime);
    }

    void HandleMovement()
    {
        // Reads ONLY from the Left UI Joystick
        Vector2 input = Vector2.zero;
        if (inputManager != null)
        {
            input = inputManager.MoveInput;
        }

        // Calculate movement relative to player orientation
        Vector3 moveDirection = transform.right * input.x + transform.forward * input.y;
        Vector3 targetVelocity = moveDirection * maxMoveSpeed;

        // Smooth the velocity with a frame-rate independent easing time. The
        // extra smoothing keeps starts and stops from snapping on touch input.
        float currentAccel = (input.sqrMagnitude > 0.01f) ? acceleration : deceleration;
        float smoothTime = 1f / Mathf.Max(0.01f, currentAccel) + movementSmoothTime;
        currentVelocity = Vector3.SmoothDamp(
            currentVelocity, targetVelocity, ref velocitySmooth,
            smoothTime, Mathf.Infinity, Time.deltaTime);

        // Apply Gravity
        if (controller.isGrounded)
        {
            verticalVelocity = -2f;
        }
        else
        {
            verticalVelocity += gravity * Time.deltaTime;
        }

        Vector3 finalVelocity = currentVelocity + (Vector3.up * verticalVelocity);
        controller.Move(finalVelocity * Time.deltaTime);
    }

    void HandleLook()
    {
        if (cameraHolder == null) return;

        // Reads ONLY from the Right UI Joystick
        Vector2 lookInput = Vector2.zero;
        if (inputManager != null)
        {
            lookInput = inputManager.LookInput;
        }

        // Smooth joystick look input
        currentLookDelta = Vector2.SmoothDamp(
            currentLookDelta, lookInput, ref lookVelocity, lookSmoothTime);

        // Vertical look (Camera pitch)
        xRotation -= currentLookDelta.y * lookSensitivity * Time.deltaTime;
        xRotation = Mathf.Clamp(xRotation, -maxLookAngle, maxLookAngle);

        // Horizontal look (Player body yaw). Keep a target yaw and ease the
        // body toward it so quick drags do not snap the whole character.
        targetYaw += currentLookDelta.x * lookSensitivity * Time.deltaTime;

        // Snap back if another system teleported or turned the player.
        float bodyYaw = transform.eulerAngles.y;
        if (Mathf.Abs(Mathf.DeltaAngle(bodyYaw, smoothedYaw)) > 15f)
        {
            targetYaw = bodyYaw;
            smoothedYaw = bodyYaw;
            yawVelocity = 0f;
        }

        float smoothTime = Mathf.Max(0.001f, rotationSmoothTime);
        smoothedPitch = Mathf.SmoothDampAngle(
            smoothedPitch, xRotation, ref pitchVelocity,
            smoothTime, Mathf.Infinity, Time.deltaTime);
        smoothedYaw = Mathf.SmoothDampAngle(
            smoothedYaw, targetYaw, ref yawVelocity,
            smoothTime, Mathf.Infinity, Time.deltaTime);

        cameraHolder.localRotation = Quaternion.Euler(
            smoothedPitch + recoilPitch, recoilYaw, 0f);
        transform.rotation = Quaternion.Euler(0f, smoothedYaw, 0f);
    }

    /// <summary>
    /// Adds a camera kick. The pitch kicks up immediately and springs back, so
    /// each shot is felt without permanently stealing the player's aim.
    /// </summary>
    public void AddRecoil(float pitchKick, float yawKick)
    {
        recoilPitch = Mathf.Clamp(recoilPitch + pitchKick, -maxRecoilPitch, maxRecoilPitch);
        recoilYaw = Mathf.Clamp(recoilYaw + yawKick, -maxRecoilYaw, maxRecoilYaw);
        recoilFov = Mathf.Clamp(recoilFov + recoilFovPunch, 0f, 8f);
    }

    private void UpdateRecoil(float deltaTime)
    {
        if (deltaTime <= 0f) return;

        float returnLerp = 1f - Mathf.Exp(-recoilReturnSpeed * deltaTime);
        recoilPitch = Mathf.Lerp(recoilPitch, 0f, returnLerp);
        recoilYaw = Mathf.Lerp(recoilYaw, 0f, returnLerp);

        float fovLerp = 1f - Mathf.Exp(-recoilFovReturnSpeed * deltaTime);
        recoilFov = Mathf.Lerp(recoilFov, 0f, fovLerp);

        if (playerCamera != null)
            playerCamera.fieldOfView = baseFieldOfView - recoilFov;
    }

    public void Interact()
    {
        DoInteract();
    }

    void DoInteract()
    {
        if (cameraHolder == null) return;

        Ray ray = new Ray(cameraHolder.position, cameraHolder.forward);
        RaycastHit hit;

        if (!Physics.Raycast(ray, out hit, interactDistance)) return;

        GameObject interactedObject = hit.collider.gameObject;

        // Aiming at a child collider (handle, shelf, etc.) should still interact
        // with the object that actually owns the behaviour.
        OvenFuel oven = hit.collider.GetComponentInParent<OvenFuel>();
        if (oven != null && oven.TryInsertHeldWood()) return;

        Door door = hit.collider.GetComponentInParent<Door>();
        if (door != null)
        {
            door.Interact();
            return;
        }

        IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();
        if (interactable != null)
            interactable.Interact();
        else
            interactedObject.SendMessage("Interact", SendMessageOptions.DontRequireReceiver);

        // Weapons are equipped by their own pickup component; treating them as
        // generic holdables would immediately report "hands are full".
        // Interactables such as the pot and cooked dishes already put
        // themselves in the hand, so only run the generic hold for objects
        // that did not claim the hand during Interact().
        if (interactedObject.CompareTag("Holdable") &&
            interactedObject.GetComponent<WeaponPickup>() == null &&
            PlayerInventory.instance != null &&
            PlayerInventory.instance.currentlyHeldModel != interactedObject)
        {
            PlayerInventory.instance.HoldPhysicalItem(interactedObject);
            Debug.Log("Physically holding the item: " + interactedObject.name);
        }
    }
}