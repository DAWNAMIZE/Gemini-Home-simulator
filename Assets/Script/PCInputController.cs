using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Desktop (PC scheme) controls layered on top of the mobile/touch controls.
/// Only runs while ControlScheme.IsPcMode; pressing L on PC switches back to
/// the mobile touch controls, and Android builds never enter this mode.
/// - W/A/S/D move (MobileInputManager)
/// - Mouse movement turns the camera (ScreenTouchLook)
/// - Left click is context sensitive, matching the mobile buttons:
///     armed power -> STRIKE, targeted grapple orb -> grapple,
///     otherwise -> interact
/// - E opens the power wheel and 1-5 arm a power (PowerWheelUI)
/// - Q puts the fire lamp in hand (lit automatically) or away again (FireLampUI)
/// Touch joysticks and on-screen buttons keep working unchanged.
/// </summary>
[DefaultExecutionOrder(90)]
[DisallowMultipleComponent]
public class PCInputController : MonoBehaviour
{
    private PlayerGrapple grapple;
    private bool holdingGrapple;

    private EventSystem pointerEventSystem;
    private PointerEventData pointerData;
    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();

    private void Start()
    {
        ResolveReferences();
    }

    private void Update()
    {
        if (!ControlScheme.IsPcMode)
        {
            CancelHeldInput();
            return;
        }

        bool held = PrimaryHeld();
        if (holdingGrapple && (!held || ControlScheme.IsPcInputBlocked()))
            CancelHeldInput();

        if (!ControlScheme.IsPcInputBlocked() && LampHotkeyPressedThisFrame())
            ToggleLamp();

        if (!PrimaryPressedThisFrame()) return;

        ResolveReferences();
        if (ControlScheme.IsPcInputBlocked()) return;
        if (IsPointerOverUI()) return;

        // 1. A power is armed: left click is STRIKE (same as the HUD button).
        PowerController power = PowerController.instance;
        if (power != null && power.IsArmed)
        {
            TriggerInteract();
            return;
        }

        // 2. Holding the dish a nearby customer ordered: left click serves it,
        //    matching the on-screen SERVE prompt without needing to aim at
        //    the tray or free the cursor.
        ServeUI serve = ServeUI.instance;
        if (serve != null && serve.CanServeHeldDish && serve.TryServeHeldDish())
            return;

        // 3. Aiming at a grapple orb: left click fires the hook. Holding the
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

        // 4. Otherwise left click interacts with whatever the crosshair hits.
        TriggerInteract();
    }

    /// <summary>Releases any desktop click-hold, e.g. when switching to mobile mode.</summary>
    public void CancelHeldInput()
    {
        if (!holdingGrapple) return;

        holdingGrapple = false;
        if (grapple == null) ResolveReferences();
        if (grapple != null) grapple.ReleaseClickHold();
    }

    private void ResolveReferences()
    {
        if (grapple == null) grapple = GetComponent<PlayerGrapple>();
        if (grapple == null)
            grapple = Object.FindFirstObjectByType<PlayerGrapple>(FindObjectsInactive.Include);
    }

    private void TriggerInteract()
    {
        MobilePlayerController player = MobilePlayerController.instance;
        if (player == null)
            player = Object.FindFirstObjectByType<MobilePlayerController>();
        if (player != null) player.Interact();
    }

    private static void ToggleLamp()
    {
        FireLampUI lampUi = FireLampUI.instance;
        if (lampUi == null) lampUi = FireLampUI.GetOrCreate(null);
        if (lampUi != null) lampUi.ToggleLamp();
    }

    private bool IsPointerOverUI()
    {
        // While the cursor is captured there is no free pointer to click UI.
        if (Cursor.lockState == CursorLockMode.Locked) return false;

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

    private static bool LampHotkeyPressedThisFrame()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null && keyboard.qKey.wasPressedThisFrame;
    }

    private static Vector2 PointerPosition()
    {
        Mouse mouse = Mouse.current;
        return mouse != null ? mouse.position.ReadValue() : Vector2.zero;
    }
#else
    private static bool PrimaryPressedThisFrame() => Input.GetMouseButtonDown(0);
    private static bool PrimaryHeld() => Input.GetMouseButton(0);
    private static bool LampHotkeyPressedThisFrame() => Input.GetKeyDown(KeyCode.Q);
    private static Vector2 PointerPosition() => Input.mousePosition;
#endif
}
