using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A hand-placed block of dense fog. It blocks the way and hurts the player
/// while they are close to it. Aiming the lit fire lamp at the chunk burns the
/// fog away; once it thins out, the collider opens so the player can pass.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class FogChunk : MonoBehaviour
{
    public static readonly List<FogChunk> All = new List<FogChunk>();

    [Header("Density")]
    [Tooltip("Starting density. The lamp removes this at its burn rate.")]
    public float density = 1f;

    [Tooltip("Density fraction at which the solid collider opens.")]
    [Range(0f, 1f)] public float passableBelow = 0.35f;

    [Header("Damage")]
    public float damagePerSecond = 4.5f;
    public float damageRadius = 1.4f;
    public float warningInterval = 4f;

    [Header("Visuals")]
    public Transform visualRoot;
    public ParticleSystem[] fogParticles;
    public GameObject burnEffect;
    [Tooltip("World-space radius of the shader glow at the lamp focus point.")]
    public float impactRadius = 2.4f;

    private BoxCollider solid;
    private Bounds cachedBounds;
    private ParticleSystemRenderer[] fogRenderers;
    private float[] fogBaseRates;
    private MaterialPropertyBlock burnBlock;
    private Vector3 lastBurnPoint;
    private Vector3 appliedBurnPoint;
    private float appliedBurnStrength = -1f;
    private float burnEffectBaseScale = 1f;
    private float maxDensity;
    private float lastBurnTime = -100f;
    private float nextWarningTime;
    private bool cleared;

    private static readonly int BurnPointId = Shader.PropertyToID("_BurnPoint");
    private static readonly int BurnRadiusId = Shader.PropertyToID("_BurnRadius");
    private static readonly int BurnStrengthId = Shader.PropertyToID("_BurnStrength");

    public bool CanBurn => !cleared && density > 0.001f;

    void Awake()
    {
        solid = GetComponent<BoxCollider>();
        maxDensity = Mathf.Max(0.01f, density);
        if (solid != null) cachedBounds = solid.bounds;
        lastBurnPoint = transform.position;
        ResolveBurnEffect();
        CacheFogRenderers();
    }

    /// <summary>
    /// Makes sure the burn sparks belong to this chunk. Some scene overrides
    /// point the field at a stripped object from another prefab instance,
    /// which would otherwise flicker or move the wrong effect; those fall
    /// back to the authored BurnSparks child.
    /// </summary>
    private void ResolveBurnEffect()
    {
        if (burnEffect != null && !burnEffect.transform.IsChildOf(transform))
            burnEffect = null;

        if (burnEffect == null)
        {
            Transform found = null;
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child != null && child.name == "BurnSparks")
                {
                    found = child;
                    break;
                }
            }
            if (found != null) burnEffect = found.gameObject;
        }

        if (burnEffect != null)
        {
            Vector3 authored = burnEffect.transform.localScale;
            burnEffectBaseScale = Mathf.Abs(authored.x) > 0.0001f
                ? Mathf.Abs(authored.x)
                : 1f;
        }
    }

    private void CacheFogRenderers()
    {
        if (fogParticles == null)
        {
            fogRenderers = new ParticleSystemRenderer[0];
            fogBaseRates = new float[0];
            return;
        }

        fogRenderers = new ParticleSystemRenderer[fogParticles.Length];
        fogBaseRates = new float[fogParticles.Length];
        for (int i = 0; i < fogParticles.Length; i++)
        {
            if (fogParticles[i] == null) continue;
            fogRenderers[i] =
                fogParticles[i].GetComponent<ParticleSystemRenderer>();
            // Remember the authored emission rate so burning can thin the
            // smoke proportionally instead of dropping straight to zero.
            fogBaseRates[i] = Mathf.Max(0f,
                fogParticles[i].emission.rateOverTimeMultiplier);
        }
    }

    void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    void OnDisable()
    {
        All.Remove(this);
    }

    void Update()
    {
        if (cleared) return;

        ApplyDamage();

        float sinceBurn = Time.time - lastBurnTime;
        bool burning = sinceBurn < 0.35f;

        if (burnEffect != null)
        {
            if (burning)
            {
                burnEffect.transform.position = lastBurnPoint;

                // Keep the sparks at a steady world size even while the
                // visual root is shrinking with density. The effect grows
                // with impactRadius and pulses while the beam is latched on.
                float desiredWorld = burnEffectBaseScale *
                    Mathf.Max(0.25f, impactRadius / 2.4f) *
                    (0.94f + 0.10f * Mathf.Sin(Time.time * 19f));
                Transform effectParent = burnEffect.transform.parent;
                float parentScale = 1f;
                if (effectParent != null)
                {
                    Vector3 lossy = effectParent.lossyScale;
                    parentScale = Mathf.Max(0.0001f, Mathf.Abs(lossy.x));
                }
                burnEffect.transform.localScale =
                    Vector3.one * (desiredWorld / parentScale);
            }
            if (burnEffect.activeSelf != burning)
                burnEffect.SetActive(burning);
        }

        float burnGlow = Mathf.Clamp01(1f - sinceBurn / 0.7f);
        ApplyBurnShader(lastBurnPoint, burnGlow);
    }

    /// <summary>
    /// Pushes the current focus point into the fog particle material so the
    /// shader can draw a hot, flickering impact patch exactly where the lamp
    /// beam strikes the fog.
    /// </summary>
    private void ApplyBurnShader(Vector3 point, float strength)
    {
        if (fogRenderers == null) CacheFogRenderers();
        if (fogRenderers == null || fogRenderers.Length == 0) return;

        bool pointMoved = (point - appliedBurnPoint).sqrMagnitude > 0.0001f;
        if (Mathf.Abs(strength - appliedBurnStrength) < 0.001f &&
            (strength <= 0.001f || !pointMoved))
            return;

        appliedBurnStrength = strength;
        appliedBurnPoint = point;

        if (burnBlock == null) burnBlock = new MaterialPropertyBlock();
        burnBlock.SetVector(BurnPointId, point);
        burnBlock.SetFloat(BurnRadiusId, Mathf.Max(0.1f, impactRadius));
        burnBlock.SetFloat(BurnStrengthId, strength);

        for (int i = 0; i < fogRenderers.Length; i++)
        {
            if (fogRenderers[i] != null)
                fogRenderers[i].SetPropertyBlock(burnBlock);
        }
    }

    private void ApplyDamage()
    {
        PlayerVitals vitals = PlayerVitals.instance;
        if (vitals == null || vitals.isDead || solid == null) return;

        // Once the fog has thinned enough for the player to pass, it should
        // no longer hurt them even if a few particles are still fading.
        if (!solid.enabled) return;

        Vector3 playerPosition = vitals.transform.position;
        Vector3 closest = solid.ClosestPoint(playerPosition);
        float range = Mathf.Max(0f, damageRadius);

        if ((closest - playerPosition).sqrMagnitude > range * range) return;

        vitals.TakeDamage(Mathf.Max(0f, damagePerSecond) * Time.deltaTime);

        if (Time.time >= nextWarningTime)
        {
            nextWarningTime = Time.time + Mathf.Max(1f, warningInterval);
            ToastUI.Show("The fog clings to you and burns.");
        }
    }

    /// <summary>
    /// True when the lamp ray enters this chunk before its burn range. The
    /// returned point is on the front face of the fog and is used for the
    /// line-of-sight check in <see cref="FireLamp"/>.
    /// </summary>
    public bool TryGetBurnPoint(Vector3 origin, Vector3 direction,
        float range, out Vector3 point)
    {
        point = Vector3.zero;
        if (!CanBurn || solid == null) return false;

        // Disabled colliders can report an empty bounds in some Unity
        // versions, so keep the last valid box around after the fog opens.
        // While the collider is active, refresh it in case the chunk was moved.
        if (solid.enabled) cachedBounds = solid.bounds;
        Bounds bounds = solid.enabled ? solid.bounds : cachedBounds;

        // The lamp can end up just inside the fog when the player stands
        // right against it. In that case the light is clearly focused on the
        // chunk, so let it burn without a front-face intersection.
        if (bounds.Contains(origin))
        {
            point = origin + direction.normalized * 0.6f;
            return true;
        }

        Ray ray = new Ray(origin, direction);
        if (!bounds.IntersectRay(ray, out float distance)) return false;
        if (distance > range) return false;

        point = ray.GetPoint(Mathf.Max(0f, distance));
        return true;
    }

    public bool OwnsCollider(Collider collider)
    {
        if (collider == null) return false;
        return collider == solid || collider.transform.IsChildOf(transform);
    }

    /// <summary>False once the fog has thinned enough to walk through.</summary>
    public bool IsSolid => solid != null && solid.enabled;

    /// <summary>Remaining density as a fraction of the starting density.</summary>
    public float DensityNormalized =>
        maxDensity > 0f ? Mathf.Clamp01(density / maxDensity) : 0f;

    /// <summary>
    /// Burns a fraction of the chunk's starting density. The lamp uses this
    /// so a full chunk always dissolves in the same amount of time even if a
    /// designer changes the starting density.
    /// </summary>
    public void BurnFraction(float fractionOfMax, Vector3 impactPoint)
    {
        if (fractionOfMax <= 0f) return;
        Burn(maxDensity * fractionOfMax, impactPoint);
    }

    /// <summary>Called every frame by a lit lamp that is focused on the fog.</summary>
    public void Burn(float amount, Vector3 impactPoint)
    {
        if (!CanBurn || amount <= 0f) return;

        lastBurnPoint = impactPoint;
        density = Mathf.Max(0f, density - amount);
        lastBurnTime = Time.time;

        float fraction = Mathf.Clamp01(density / maxDensity);

        if (visualRoot != null)
        {
            visualRoot.localScale = Vector3.one *
                Mathf.Lerp(0.08f, 1f, fraction);
        }

        if (fogParticles != null)
        {
            if (fogBaseRates == null || fogBaseRates.Length != fogParticles.Length)
                CacheFogRenderers();

            for (int i = 0; i < fogParticles.Length; i++)
            {
                ParticleSystem particles = fogParticles[i];
                if (particles == null) continue;
                ParticleSystem.EmissionModule emission = particles.emission;
                float baseRate = fogBaseRates != null && i < fogBaseRates.Length
                    ? fogBaseRates[i]
                    : 0f;
                emission.rateOverTimeMultiplier = baseRate * fraction;
            }
        }

        // Once the fog has thinned enough, stop blocking the path. A little
        // haze may still be visible while the last particles fade out.
        if (solid != null && fraction <= passableBelow)
            solid.enabled = false;

        if (density <= 0.001f)
            Clear();
    }

    private void Clear()
    {
        cleared = true;
        density = 0f;

        if (solid != null) solid.enabled = false;

        if (fogParticles != null)
        {
            foreach (ParticleSystem particles in fogParticles)
            {
                if (particles == null) continue;
                particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        if (burnEffect != null) burnEffect.SetActive(false);

        // The fog is already scaled down to a wisp at zero density, so a short
        // grace period is enough to hide the last particles without making
        // the dissolve feel slow.
        Destroy(gameObject, 0.2f);
    }
}
