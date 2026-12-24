using UnityEngine;

/// <summary>
/// Sprite set (circle, ring, soft glow) used by the power wheel and the
/// accent rings on the HUD buttons, sourced from the Raw and SpriteSheets
/// pack via RawUiLibrary.
/// </summary>
public static class PowerSprites
{
    public static Sprite Circle => RawUiLibrary.Circle;
    public static Sprite Ring => RawUiLibrary.RingThick;
    public static Sprite ThinRing => RawUiLibrary.RingMedium;
    public static Sprite Glow => RawUiLibrary.DiscLarge;
}
