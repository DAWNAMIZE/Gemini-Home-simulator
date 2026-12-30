using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Runtime companion for ControlScheme. Lives across scenes, handles the L
/// hotkey on desktop platforms and keeps the desktop cursor captured while
/// the PC control scheme is in active gameplay. Android builds skip all of
/// this so they keep pure touch controls.
/// </summary>
[DefaultExecutionOrder(-200)]
public class ControlSchemeController : MonoBehaviour
{
    private static ControlSchemeController runner;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        // Android/iOS builds are touch-only; no runner or cursor management.
        if (ControlScheme.IsMobilePlatform) return;
        if (runner != null) return;

        GameObject go = new GameObject("ControlSchemeController");
        DontDestroyOnLoad(go);
        runner = go.AddComponent<ControlSchemeController>();
    }

    private void OnDestroy()
    {
        if (runner == this) runner = null;
    }

    private void Update()
    {
        if (!ControlScheme.CanToggleOnThisDevice) return;

        if (TogglePressed() && CanToggleNow())
        {
            ControlScheme.Toggle();
            HandleSchemeChanged();
        }
    }

    private void LateUpdate()
    {
        // Android/iOS builds have no desktop cursor to manage.
        if (ControlScheme.IsMobilePlatform) return;

        bool inGameplay = MobilePlayerController.instance != null;
        bool lockCursor = inGameplay && ControlScheme.IsPcMode &&
                          !ControlScheme.IsPcInputBlocked();

        CursorLockMode targetLock = lockCursor
            ? CursorLockMode.Locked
            : CursorLockMode.None;
        bool targetVisible = !lockCursor;

        if (Cursor.lockState != targetLock) Cursor.lockState = targetLock;
        if (Cursor.visible != targetVisible) Cursor.visible = targetVisible;
    }

    private static bool CanToggleNow()
    {
        if (MobilePlayerController.instance == null) return false;
        if (ControlScheme.IsTyping()) return false;
        if (PlayerVitals.instance != null && PlayerVitals.instance.isDead) return false;
        if (ControlScheme.IsBlockingUiOpen()) return false;
        if (PowerWheelUI.instance != null && PowerWheelUI.instance.IsOpen) return false;
        return true;
    }

    private static void HandleSchemeChanged()
    {
        if (ControlScheme.IsPcMode)
        {
            // The touch Eat/Drop/Place popup cannot be clicked with a locked
            // cursor; PC mode uses left-click serving instead.
            FoodActionUI.Hide();
            ToastUI.Show("Controls: PC  -  WASD move, mouse look, LMB action, E powers, Q lamp");
            return;
        }

        // Leaving PC mode: drop any held desktop click-grapple and close the
        // power wheel so touch controls take over cleanly.
        PCInputController pc = Object.FindAnyObjectByType<PCInputController>();
        if (pc != null) pc.CancelHeldInput();
        if (PowerWheelUI.instance != null && PowerWheelUI.instance.IsOpen)
            PowerWheelUI.instance.CloseWheel();

        // Restore the touch food popup if the player is still carrying a dish.
        PlayerInventory inventory = PlayerInventory.instance;
        if (inventory != null && inventory.HeldFood != null)
            FoodActionUI.Show(inventory.HeldFood);

        ToastUI.Show("Controls: Mobile  -  touch controls (L to return to PC)");
    }

    private static bool TogglePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.lKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.L);
#endif
    }
}
