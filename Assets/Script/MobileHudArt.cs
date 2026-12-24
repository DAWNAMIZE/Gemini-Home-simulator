using UnityEngine;

/// <summary>
/// UI sprite set for the mobile Jump and Dash buttons and the runtime HUD.
/// Every sprite comes from the Raw and SpriteSheets pack via RawUiLibrary so
/// runtime-generated UI matches the scene-authored UI.
/// </summary>
public static class MobileHudArt
{
    public static Sprite Circle => RawUiLibrary.Circle;
    public static Sprite Ring => RawUiLibrary.Ring;
    public static Sprite SoftGlow => RawUiLibrary.DiscLarge;
    public static Sprite JumpIcon => RawUiLibrary.ArrowUp;
    public static Sprite DashIcon => RawUiLibrary.PlayRight;
    public static Sprite RoundedPanel => RawUiLibrary.Panel;
}
