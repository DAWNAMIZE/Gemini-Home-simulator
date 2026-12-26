using UnityEngine;

/// <summary>
/// Spawns the Hovl Buff / Debuff aura prefabs when the player's health
/// changes. The game camera is first-person, so each aura is placed just in
/// front of the camera (parented to the player so it follows them) instead of
/// at the feet where the player could never see it. Damage that ticks every
/// frame (hazards, fog, low survival stats) is throttled so the aura pulses
/// instead of stacking an instance per frame.
/// </summary>
public static class PlayerStatusVfx
{
    private const string HealPrefab = "PW_Buff";
    private const string HarmPrefab = "PW_Debuff";

    private const float HealScale = 0.85f;
    private const float HarmScale = 0.9f;
    private const float HealLifetime = 1.35f;
    private const float HarmLifetime = 1.15f;
    private const float HealForward = 0.95f;
    private const float HarmForward = 0.9f;
    private const float HealDrop = 1.05f;
    private const float HarmDrop = 0.85f;
    private const float DefaultEyeHeight = 1.6f;
    private const float HealLightFade = 0.25f;
    private const float HarmLightFade = 0.25f;

    private static GameObject activeHeal;
    private static GameObject activeHarm;
    private static float lastHealTime = -999f;
    private static float lastHarmTime = -999f;

    public static void NotifyHealed(PlayerVitals vitals)
    {
        if (vitals == null || vitals.isDead) return;
        if (activeHeal != null) return;
        if (Time.time - lastHealTime < 0.35f) return;

        lastHealTime = Time.time;
        activeHeal = Spawn(HealPrefab, vitals, HealScale, HealLifetime, HealForward, HealDrop, HealLightFade);
    }

    public static void NotifyDamaged(PlayerVitals vitals)
    {
        if (vitals == null) return;
        if (activeHarm != null) return;
        if (Time.time - lastHarmTime < 0.2f) return;

        lastHarmTime = Time.time;
        activeHarm = Spawn(HarmPrefab, vitals, HarmScale, HarmLifetime, HarmForward, HarmDrop, HarmLightFade);
    }

    private static GameObject Spawn(string prefab, PlayerVitals vitals, float scale, float lifetime,
        float forwardOffset, float drop, float lightFade)
    {
        Transform root = vitals.transform;
        Vector3 origin = GetAuraOrigin(root, forwardOffset, drop);

        // Parent under the player so the aura keeps following the camera.
        GameObject go = PowerVfx.Spawn(prefab, origin, Quaternion.identity, scale, lifetime, lightFade, true, root);
        if (go == null) return null;

        go.transform.localPosition = root.InverseTransformPoint(origin);
        go.transform.localRotation = Quaternion.identity;
        return go;
    }

    private static Vector3 GetAuraOrigin(Transform root, float forwardOffset, float drop)
    {
        Vector3 flatForward = root.forward;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude < 0.0001f) flatForward = Vector3.forward;
        flatForward.Normalize();

        MobilePlayerController controller = MobilePlayerController.instance;
        Vector3 eye = controller != null && controller.cameraHolder != null
            ? controller.cameraHolder.position
            : root.position + Vector3.up * DefaultEyeHeight;

        return eye + flatForward * forwardOffset - Vector3.up * drop;
    }
}
