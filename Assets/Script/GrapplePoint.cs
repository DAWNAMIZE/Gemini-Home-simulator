using UnityEngine;

/// <summary>
/// A floating grapple anchor. The glowing orb is the visual; PlayerGrapple
/// raycasts the trigger collider on the root to decide whether the hook icon
/// should appear. The orb bobs, spins its energy rings and flashes when the
/// rope attaches or lets go.
/// </summary>
[DisallowMultipleComponent]
public class GrapplePoint : MonoBehaviour
{
    [Header("Glow")]
    public Color glowColor = new Color(0.22f, 0.95f, 1f, 1f);
    [Tooltip("Maximum distance the player can hook this point from.")]
    public float grappleRange = 60f;

    [Header("Idle Motion")]
    public float bobAmplitude = 0.14f;
    public float bobSpeed = 1.35f;
    public float ringSpinSpeed = 34f;
    public float pulseSpeed = 2.1f;
    [Range(0f, 0.6f)] public float pulseAmount = 0.22f;

    [Header("Grapple Feedback")]
    public float grabbedLightBoost = 1.9f;
    public float grabbedSpinBoost = 3.2f;
    public float grabbedPulseSpeed = 6.5f;
    public float attachFlash = 3.2f;
    public float releaseFlash = 1.6f;

    [Header("References")]
    public Light glowLight;
    public Renderer orbRenderer;
    public Transform orbShell;
    public Transform[] orbitRings;
    public ParticleSystem aura;
    public ParticleSystem sparks;

    private Vector3 baseLocalPosition;
    private Vector3 baseOrbScale = Vector3.one;
    private Vector3 baseShellScale = Vector3.one;
    private float baseLightIntensity;
    private Material orbMaterial;
    private string orbGlowProperty = "_EmissionColor";
    private Color baseEmissionColor = Color.black;
    private float baseAuraRate = 12f;
    private float seed;
    private float flash;
    private bool grabbed;

    public bool IsGrabbed => grabbed;
    public Vector3 AnchorPosition => transform.position;

    void Awake()
    {
        baseLocalPosition = transform.localPosition;
        seed = Random.value * 10f;

        if (glowLight != null)
        {
            glowLight.color = glowColor;
            baseLightIntensity = glowLight.intensity;
        }

        if (orbRenderer != null)
        {
            baseOrbScale = orbRenderer.transform.localScale;
            // Runtime instance so each orb can pulse its own glow.
            orbMaterial = orbRenderer.material;
            if (orbMaterial != null)
            {
                if (orbMaterial.HasProperty("_GlowColor"))
                {
                    orbGlowProperty = "_GlowColor";
                    baseEmissionColor = orbMaterial.GetColor("_GlowColor");
                }
                else if (orbMaterial.HasProperty("_EmissionColor"))
                {
                    orbGlowProperty = "_EmissionColor";
                    baseEmissionColor = orbMaterial.GetColor("_EmissionColor");
                }
            }
        }

        if (orbShell != null)
            baseShellScale = orbShell.localScale;

        if (aura != null)
        {
            ParticleSystem.MainModule main = aura.main;
            main.startColor = new ParticleSystem.MinMaxGradient(glowColor);
            baseAuraRate = aura.emission.rateOverTime.constant;
        }

        if (sparks != null)
        {
            ParticleSystem.MainModule main = sparks.main;
            main.startColor = new ParticleSystem.MinMaxGradient(glowColor);
        }
    }

    void OnEnable()
    {
        grabbed = false;
        flash = 0f;
    }

    void Update()
    {
        float time = Time.time + seed;

        // Gentle float so the orb reads as an energy object, not a prop.
        transform.localPosition = baseLocalPosition +
            Vector3.up * Mathf.Sin(time * bobSpeed) * bobAmplitude;

        float spin = ringSpinSpeed * (grabbed ? grabbedSpinBoost : 1f);
        if (orbitRings != null)
        {
            for (int i = 0; i < orbitRings.Length; i++)
            {
                Transform ring = orbitRings[i];
                if (ring == null) continue;

                Vector3 axis = i % 2 == 0
                    ? new Vector3(0.25f, 1f, 0.15f)
                    : new Vector3(-0.2f, 0.35f, 1f);
                ring.Rotate(axis * spin * Time.deltaTime * (i % 2 == 0 ? 1f : -1f),
                    Space.Self);
            }
        }

        float pulseSpeedNow = grabbed ? grabbedPulseSpeed : pulseSpeed;
        float pulse = 1f + Mathf.Sin(time * pulseSpeedNow) * pulseAmount;
        float boost = grabbed ? grabbedLightBoost : 1f;
        float energy = pulse * boost + flash * 0.22f;

        if (glowLight != null)
        {
            glowLight.color = glowColor;
            glowLight.intensity = baseLightIntensity * energy;
        }

        if (orbMaterial != null && baseEmissionColor.maxColorComponent > 0.001f)
        {
            orbMaterial.SetColor(orbGlowProperty, baseEmissionColor * energy);
        }

        if (orbRenderer != null)
        {
            float punch = 1f + flash * 0.045f;
            orbRenderer.transform.localScale = baseOrbScale * punch;
        }

        if (orbShell != null)
        {
            float shellPulse = 1f + Mathf.Sin(time * pulseSpeed * 0.7f) * 0.05f;
            orbShell.localScale = baseShellScale * shellPulse;
        }

        if (aura != null)
        {
            ParticleSystem.EmissionModule emission = aura.emission;
            emission.rateOverTime = baseAuraRate * (grabbed ? 2.4f : 1f);
        }

        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 10f);
    }

    /// <summary>Called by PlayerGrapple when the rope locks on.</summary>
    public void BeginGrapple()
    {
        grabbed = true;
        flash = attachFlash;
        PlaySparks();
    }

    /// <summary>Called by PlayerGrapple when the rope detaches.</summary>
    public void EndGrapple()
    {
        grabbed = false;
        flash = releaseFlash;
        PlaySparks();
    }

    private void PlaySparks()
    {
        if (sparks == null) return;
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        sparks.Play();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = glowColor;
        Gizmos.DrawWireSphere(transform.position, 0.55f);
        Gizmos.color = new Color(glowColor.r, glowColor.g, glowColor.b, 0.25f);
        Gizmos.DrawWireSphere(transform.position, Mathf.Max(1f, grappleRange));
    }
}
