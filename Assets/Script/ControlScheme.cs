using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Which control scheme is currently active.
/// Desktop platforms start in Pc mode and can switch to Mobile with L to
/// test/use the touch controls; Android/iOS builds always run in Mobile mode.
/// </summary>
public enum ControlSchemeMode
{
    Pc,
    Mobile
}

/// <summary>
/// Platform-aware switch between the desktop (keyboard + mouse) controls and
/// the mobile touch controls. Every input script reads this instead of
/// checking the platform itself, so the two schemes never fight on Android.
/// </summary>
public static class ControlScheme
{
    private static bool initialized;
    private static ControlSchemeMode mode;

    /// <summary>
    /// True on Android/iOS device builds. Always false in the desktop editor,
    /// so PC testing still works while Android builds stay touch-only.
    /// </summary>
    public static bool IsMobilePlatform
    {
        get
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return true;
#else
            return Application.isMobilePlatform;
#endif
        }
    }

    /// <summary>PC/editor only: L switches between Pc and Mobile control schemes.</summary>
    public static bool CanToggleOnThisDevice => !IsMobilePlatform;

    public static ControlSchemeMode Mode
    {
        get
        {
            EnsureInitialized();
            return mode;
        }
    }

    public static bool IsPcMode => !IsMobilePlatform && Mode == ControlSchemeMode.Pc;

    public static bool IsMobileMode => !IsPcMode;

    /// <summary>
    /// Desktop PC in Mobile mode: the left mouse button emulates a finger so
    /// the touch controls (drag move, drag look, HUD buttons) can be tested
    /// without a touchscreen. Never used on Android builds.
    /// </summary>
    public static bool UsesDesktopTouchSimulation =>
        !IsMobilePlatform && Mode == ControlSchemeMode.Mobile;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        // Also handles Enter Play Mode with domain reload disabled.
        initialized = true;
        mode = IsMobilePlatform ? ControlSchemeMode.Mobile : ControlSchemeMode.Pc;
    }

    private static void EnsureInitialized()
    {
        if (initialized) return;
        ResetState();
    }

    public static void Toggle()
    {
        if (!CanToggleOnThisDevice) return;
        SetMode(Mode == ControlSchemeMode.Pc ? ControlSchemeMode.Mobile : ControlSchemeMode.Pc);
    }

    public static void SetMode(ControlSchemeMode newMode)
    {
        if (IsMobilePlatform) newMode = ControlSchemeMode.Mobile;
        EnsureInitialized();
        mode = newMode;
    }

    /// <summary>
    /// True while time is frozen (tutorial/pause), game over, or a modal UI
    /// panel (phone, prep, shop, bag, slot actions, ...) is open. Does not
    /// include the power wheel or the small non-modal food action popup.
    /// </summary>
    public static bool IsBlockingUiOpen()
    {
        if (Time.timeScale <= 0f) return true;
        if (PauseMenuUI.instance != null && PauseMenuUI.instance.IsPaused) return true;
        if (GameManager.instance != null && GameManager.instance.isGameOver) return true;

        PhoneUIManager phone = PhoneUIManager.instance;
        if (phone != null)
        {
            if (phone.playerPhonePanel != null && phone.playerPhonePanel.activeInHierarchy) return true;
            if (phone.tutorialPanel != null && phone.tutorialPanel.activeInHierarchy) return true;
            if (phone.prepStationUI != null && phone.prepStationUI.activeInHierarchy) return true;
        }

        if (PrepStationUI.instance != null && PrepStationUI.instance.IsOpen) return true;
        if (MarketUI.instance != null && MarketUI.instance.IsOpen) return true;
        if (ArmoryUI.instance != null && ArmoryUI.instance.IsOpen) return true;
        if (PotCookUI.instance != null && PotCookUI.instance.IsOpen) return true;
        if (GroceryUI.instance != null && GroceryUI.instance.IsOpen) return true;
        if (SleepUI.instance != null && SleepUI.instance.IsOpen) return true;
        if (RepairUI.instance != null && RepairUI.instance.IsOpen) return true;
        if (IronPressUI.instance != null && IronPressUI.instance.IsOpen) return true;
        if (SlotActionUI.instance != null && SlotActionUI.instance.IsOpen) return true;
        if (IngredientBagUI.instance != null && IngredientBagUI.instance.IsOpen) return true;
        return false;
    }

    /// <summary>
    /// True when the desktop PC controls should stay silent: wrong platform
    /// or scheme, text field focused, paused/frozen, dead, or a UI panel is up.
    /// </summary>
    public static bool IsPcInputBlocked()
    {
        if (!IsPcMode) return true;
        if (IsTyping()) return true;
        if (Time.timeScale <= 0f) return true;
        if (PlayerVitals.instance != null && PlayerVitals.instance.isDead) return true;
        if (IsBlockingUiOpen()) return true;
        if (PowerWheelUI.instance != null && PowerWheelUI.instance.IsOpen) return true;
        return false;
    }

    /// <summary>True while a text input field has keyboard focus.</summary>
    public static bool IsTyping()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null || eventSystem.currentSelectedGameObject == null)
            return false;

        GameObject selected = eventSystem.currentSelectedGameObject;
        return selected.GetComponent<TMP_InputField>() != null ||
               selected.GetComponent<InputField>() != null;
    }
}
