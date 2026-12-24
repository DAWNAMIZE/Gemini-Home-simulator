using UnityEngine;

/// <summary>
/// Runtime access to the VFXPACK_FIRE_WALLCOEUR materials used by every
/// smoke, fog and fire effect built at runtime. The asset lives in Resources
/// so scene/prefab references stay on the same pack materials.
/// </summary>
public class VfxPackLibrary : ScriptableObject
{
    public Material smokeAdd;
    public Material smokeAlpha1;
    public Material smokeAlpha2;
    public Material flameAdd;

    private static VfxPackLibrary cached;

    public static VfxPackLibrary Instance
    {
        get
        {
            if (cached == null) cached = Resources.Load<VfxPackLibrary>("VfxPackLibrary");
            return cached;
        }
    }

    public static Material SmokeAdd { get { VfxPackLibrary l = Instance; return l != null ? l.smokeAdd : null; } }
    public static Material SmokeAlpha1 { get { VfxPackLibrary l = Instance; return l != null ? l.smokeAlpha1 : null; } }
    public static Material SmokeAlpha2 { get { VfxPackLibrary l = Instance; return l != null ? l.smokeAlpha2 : null; } }
    public static Material FlameAdd { get { VfxPackLibrary l = Instance; return l != null ? l.flameAdd : null; } }
}
