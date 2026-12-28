using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Desktop testing controls layered on top of the mobile/touch controls.
/// - W/A/S/D move (read by MobileInputManager)
/// - Hold right mouse button + drag anywhere off the UI to look around
/// - Left click is context sensitive, matching the mobile buttons:
///     armed power -> STRIKE, targeted grapple orb -> grapple,
///     otherwise -> interact
/// - E opens the power wheel and 1-5 arm a power (PowerWheelUI)
/// Touch joysticks and on-screen buttons keep working unchanged.
/// </summary>
[DefaultExecutionOrder(90)]
[DisallowMultipleComponent]
public class PCInputController : MonoBehaviour
{
    private PhoneUIManager phoneUI;
    private PowerWheelUI wheelUI;
    private PlayerGrapple grapple;
    private bool holdingGrapple;

    private EventSystem pointerEventSystem;
    private PointerEventData pointerData;
    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    public static int DebugUpdateCount;
    public static string DebugLog = "";

    private void Start()
    {
        ResolveReferences();
    }

    private void Update()
    {
        DebugUpdateCount++;
        bool held = PrimaryHeld();
        if (holdingGrapple && !held)
        {
            holdingGrapple = false;
            if (grapple != null) grapple.ReleaseClickHold();
        }

        if (!PrimaryPressedThisFrame()) return;

        ResolveReferences();
        bool debugBlocked = IsGameplayBlocked();
        PowerController debugPower = PowerController.instance;
        DebugLog = "t=" + Time.frameCount + " held=" + held + " ptr=" + PointerPosition() + " blocked=" + debugBlocked + " armed=" + (debugPower != null && debugPower.IsArmed) + " wheel=" + (wheelUI != null && wheelUI.IsOpen) + " ts=" + Time.timeScale;
        if (debugBlocked) return;

        // 1. A power is armed: left click is STRIKE (same as the HUD button).
        PowerController power = PowerController.instance;
        if (power != null && power.IsArmed)
        {
            TriggerInteract();
            return;
        }

        // 2. Aiming at a grapple orb: left click fires the hook. Holding the
        //    button keeps the hook held for the pass-through slingshot.
        if (grapple != null)
        {
            if (grapple.IsGrappling && !holdingGrapple)
            {
                grapple.Release(false);
                return;
            }

            if (!grapple.IsGrappling && grapple.CurrentTarget != null &&
                grapple.BeginGrappleFromClick())
            {
                holdingGrapple = true;
                return;
            }
        }

        // 3. Otherwise left click interacts with whatever the crosshair hits.
        TriggerInteract();
    }

    private void ResolveReferences()
    {
        if (phoneUI == null) phoneUI = PhoneUIManager.instance;
        if (grapple == null) grapple = GetComponent<PlayerGrapple>();
        if (grapple == null)
            grapple = Object.FindFirstObjectByType<PlayerGrapple>(FindObjectsInactive.Include);
        if (wheelUI == null)
            wheelUI = Object.FindFirstObjectByType<PowerWheelUI>(FindObjectsInactive.Include);
    }

    private void TriggerInteract()
    {
        MobilePlayerController player = MobilePlayerController.instance;
        if (player == null)
            player = Object.FindFirstObjectByType<MobilePlayerController>();
        DebugLog += " | TI player=" + (player != null ? player.name + " active=" + player.gameObject.activeInHierarchy : "null") + " t=" + Time.frameCount;
        if (player != null)
        {
            player.Interact();
            PowerController afterPower = PowerController.instance;
            DebugLog += " | after cd=" + (afterPower != null ? afterPower.GetCooldownRemaining(PowerType.ThunderLightning).ToString("0.00") : "nopower");
        }
    }

    private bool IsGameplayBlocked()
    {
        if (Time.timeScale <= 0f) return true;
        if (PlayerVitals.instance != null && PlayerVitals.instance.isDead) return true;
        if (PauseMenuUI.instance != null && PauseMenuUI.instance.IsPaused) return true;

        if (phoneUI != null)
        {
            if (phoneUI.playerPhonePanel != null && phoneUI.playerPhonePanel.activeInHierarchy)
                return true;
            if (phoneUI.tutorialPanel != null && phoneUI.tutorialPanel.activeInHierarchy)
                return true;
        }

        if (wheelUI != null && wheelUI.IsOpen) return true;
        if (IsPointerOverUI()) return true;
        return false;
    }

    private bool IsPointerOverUI()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null) return false;

        if (pointerData == null || pointerEventSystem != eventSystem)
        {
            pointerEventSystem = eventSystem;
            pointerData = new PointerEventData(eventSystem);
        }

        pointerData.position = PointerPosition();
        uiHits.Clear();
        eventSystem.RaycastAll(pointerData, uiHits);
        return uiHits.Count > 0;
    }

#if ENABLE_INPUT_SYSTEM
    private static bool PrimaryPressedThisFrame()
    {
        Mouse mouse = Mouse.current;
        return mouse != null && mouse.leftButton.wasPressedThisFrame;
    }

    private static bool PrimaryHeld()
    {
        Mouse mouse = Mouse.current;
        return mouse != null && mouse.leftButton.isPressed;
    }

    private static Vector2 PointerPosition()
    {
        Mouse mouse = Mouse.current;
        return mouse != null ? mouse.position.ReadValue() : Vector2.zero;
    }
#else
    private static bool PrimaryPressedThisFrame() => Input.GetMouseButtonDown(0);
    private static bool PrimaryHeld() => Input.GetMouseButton(0);
    private static Vector2 PointerPosition() => Input.mousePosition;
#endif
}
