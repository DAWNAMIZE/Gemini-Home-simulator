using UnityEngine;

/// <summary>
/// A burning patch left on the ground by an exploding enemy projectile.
/// Uses the authored VFX_GroundFire_Circle effect, damages the player while
/// they stand in it, then removes itself (and its light) after a short burn.
/// </summary>
[DisallowMultipleComponent]
public class GroundFireHazard : MonoBehaviour
{
    [Header("Burn")]
    [Tooltip("Seconds the patch keeps burning before disappearing.")]
    public float burnDuration = 4.5f;

    [Tooltip("Horizontal radius in metres that burns the player.")]
    public float burnRadius = 1.75f;

    [Tooltip("Health lost per second while standing in the fire.")]
    public float damagePerSecond = 12f;

    [Tooltip("Feet can be this far above the fire and still burn.")]
    public float verticalRange = 1.1f;

    [Header("Visuals")]
    [Tooltip("Scale applied to the authored ground-fire particle prefab.")]
    public float visualScale = 1.3f;

    [Tooltip("Warm point light added to the patch so it lights the floor.")]
    public Color lightColor = new Color(1f, 0.48f, 0.14f, 1f);
    public float lightRange = 4.2f;
    public float lightIntensity = 1.6f;
    public float lightHeight = 0.6f;

    private Light fireLight;
    private float elapsed;
    private float baseIntensity;
    private float flickerSeed;
    private bool warnedPlayer;
    private bool configured;

    /// <summary>
    /// Spawns a burning ground patch at a ground hit point. The returned
    /// component owns its visuals and cleans up automatically after burning.
    /// </summary>
    public static GroundFireHazard Spawn(
        GameObject firePrefab,
        Vector3 point,
        Vector3 normal,
        float radius,
        float duration,
        float damagePerSecond,
        float scale = 1.3f)
    {
        if (firePrefab == null) return null;

        Vector3 up = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
        Quaternion rotation = Quaternion.FromToRotation(Vector3.up, up) *
                              firePrefab.transform.rotation;

        // Spawn inactive so Awake doesn't configure defaults before the
        // caller-supplied burn settings and scale are assigned.
        GameObject instance = Instantiate(firePrefab, point + up * 0.03f, rotation);
        instance.name = "GroundFireHazard";
        instance.SetActive(false);

        GroundFireHazard hazard = instance.AddComponent<GroundFireHazard>();
        hazard.burnRadius = Mathf.Max(0.2f, radius);
        hazard.burnDuration = Mathf.Max(0.2f, duration);
        hazard.damagePerSecond = Mathf.Max(0f, damagePerSecond);
        hazard.visualScale = Mathf.Max(0.1f, scale);
        instance.SetActive(true);
        return hazard;
    }

    void Awake()
    {
        if (!configured) Configure();
    }

    private void Configure()
    {
        if (configured) return;
        configured = true;

        flickerSeed = Random.value * 100f;
        transform.localScale = Vector3.one * Mathf.Max(0.1f, visualScale);

        ParticleSystem[] systems = GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i] == null) continue;
            ParticleSystem.MainModule main = systems[i].main;
            main.playOnAwake = true;
            main.loop = true;
            systems[i].Play(true);
        }

        if (GetComponentInChildren<Light>(true) == null)
        {
            GameObject lightGo = new GameObject("FireLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition =
                new Vector3(0f, Mathf.Max(0f, lightHeight) / Mathf.Max(0.1f, visualScale), 0f);

            fireLight = lightGo.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = lightColor;
            fireLight.range = Mathf.Max(0.5f, lightRange);
            fireLight.intensity = Mathf.Max(0f, lightIntensity);
            fireLight.shadows = LightShadows.None;
        }
        else
        {
            fireLight = GetComponentInChildren<Light>(true);
        }

        baseIntensity = fireLight != null ? fireLight.intensity : 0f;
    }

    void Update()
    {
        elapsed += Time.deltaTime;

        float remaining = burnDuration - elapsed;
        if (remaining <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        // Fade the light just before the patch dies so it doesn't pop out.
        if (fireLight != null)
        {
            float fade = remaining < 0.45f ? Mathf.Clamp01(remaining / 0.45f) : 1f;
            float flicker = Mathf.Lerp(0.82f, 1.14f,
                Mathf.PerlinNoise(flickerSeed, Time.time * 7.5f));
            fireLight.intensity = baseIntensity * fade * flicker;
        }

        if (damagePerSecond <= 0f) return;

        PlayerVitals vitals = PlayerVitals.instance;
        if (vitals == null || vitals.isDead) return;

        if (!ContainsPlayer(vitals)) return;

        vitals.TakeDamage(damagePerSecond * Time.deltaTime);

        if (!warnedPlayer)
        {
            warnedPlayer = true;
            ToastUI.Show("Burning! Move off the fire.");
        }
    }

    public bool ContainsPlayer(PlayerVitals vitals)
    {
        if (vitals == null) return false;

        Vector3 feet = vitals.transform.position;
        CharacterController characterController = vitals.GetComponent<CharacterController>();
        if (characterController == null)
            characterController = vitals.GetComponentInParent<CharacterController>();
        if (characterController != null)
            feet.y = characterController.bounds.min.y;

        float altitude = feet.y - transform.position.y;
        if (altitude < -0.6f || altitude > Mathf.Max(0.2f, verticalRange)) return false;

        Vector3 flat = feet - transform.position;
        flat.y = 0f;
        float radius = Mathf.Max(0.1f, burnRadius);
        return flat.sqrMagnitude <= radius * radius;
    }
}
