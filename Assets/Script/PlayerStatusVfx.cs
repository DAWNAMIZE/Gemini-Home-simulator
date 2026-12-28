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

    private const float HealScale = 0.6f;
    private const float HarmScale = 0.6f;
    private const float HealLifetime = 1.35f;
    private const float HarmLifetime = 1.15f;
    private const float HealForward = 1.7f;
    private const float HarmForward = 1.7f;
    private const float HealDrop = 1.3f;
    private const float HarmDrop = 1.3f;
    private const float DefaultEyeHeight = 1.6f;
    private const float HealLightFade = 0.25f;
    private const float HarmLightFade = 0.25f;
    private const float HealFade = 0.35f;
    private const float HarmFade = 0.35f;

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
        activeHeal = Spawn(HealPrefab, vitals, HealScale, HealLifetime, HealForward, HealDrop,
            HealLightFade, HealFade);
    }

    public static void NotifyDamaged(PlayerVitals vitals)
    {
        if (vitals == null) return;
        if (activeHarm != null) return;
        if (Time.time - lastHarmTime < 0.2f) return;

        lastHarmTime = Time.time;
        activeHarm = Spawn(HarmPrefab, vitals, HarmScale, HarmLifetime, HarmForward, HarmDrop,
            HarmLightFade, HarmFade);
    }

    private static GameObject Spawn(string prefab, PlayerVitals vitals, float scale, float lifetime,
        float forwardOffset, float drop, float lightFade, float fadeTime)
    {
        Transform root = vitals.transform;
        Vector3 origin = GetAuraOrigin(root, forwardOffset, drop);

        // Parent under the player so the aura keeps following the camera.
        GameObject go = PowerVfx.Spawn(prefab, origin, Quaternion.identity, scale, lifetime, lightFade, true, root);
        if (go == null) return null;

        go.transform.localPosition = root.InverseTransformPoint(origin);
        go.transform.localRotation = Quaternion.identity;

        StatusAuraFade fade = go.AddComponent<StatusAuraFade>();
        fade.Configure(scale, lifetime, fadeTime);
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

/// <summary>
/// Stops emission and gently shrinks the looping Hovl aura over its last few
/// tenths of a second so TransientVfx removes it without a visible pop.
/// </summary>
[DisallowMultipleComponent]
public class StatusAuraFade : MonoBehaviour
{
    private ParticleSystem[] systems;
    private float baseScale = 1f;
    private float totalTime = 1f;
    private float fadeTime = 0.35f;
    private float elapsed;
    private bool stopping;

    public void Configure(float scale, float lifetime, float fade)
    {
        baseScale = Mathf.Max(0.01f, scale);
        totalTime = Mathf.Max(0.1f, lifetime);
        fadeTime = Mathf.Clamp(fade, 0.05f, totalTime * 0.9f);
        systems = GetComponentsInChildren<ParticleSystem>(true);
    }

    void Update()
    {
        elapsed += Time.deltaTime;
        float remaining = totalTime - elapsed;

        if (!stopping && remaining <= fadeTime)
        {
            stopping = true;
            if (systems != null)
            {
                for (int i = 0; i < systems.Length; i++)
                {
                    ParticleSystem ps = systems[i];
                    if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }

        if (stopping)
        {
            float k = Mathf.Clamp01(remaining / fadeTime);
            transform.localScale = Vector3.one * (baseScale * Mathf.Lerp(0.6f, 1f, k));
        }
    }
}
