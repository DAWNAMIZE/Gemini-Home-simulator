using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A burning fire where the player refills the fire lamp. Stand close and tap
/// the lamp panel on the HUD (or press Q on the desktop PC scheme);
/// <see cref="FireLampUI"/> handles the refill.
/// </summary>
public class BurnFire : MonoBehaviour
{
    public static readonly List<BurnFire> All = new List<BurnFire>();

    [Header("Refuel")]
    [Tooltip("The player can refill the lamp within this distance of the fire.")]
    public float refuelRange = 4.5f;

    [Header("Fire")]
    public Light fireLight;
    public ParticleSystem[] fireParticles;

    private float baseIntensity;
    private float flickerSeed;

    void Awake()
    {
        if (fireLight != null) baseIntensity = fireLight.intensity;
        flickerSeed = Random.value * 100f;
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
        if (fireLight == null) return;

        float noise = Mathf.PerlinNoise(flickerSeed, Time.time * 8f);
        fireLight.intensity = baseIntensity * Mathf.Lerp(0.82f, 1.12f, noise);
    }

    public bool IsPlayerInRange(Vector3 playerPosition)
    {
        Collider volume = GetComponent<Collider>();
        float range = Mathf.Max(0f, refuelRange);

        if (volume != null)
        {
            Vector3 closest = volume.ClosestPoint(playerPosition);
            return (closest - playerPosition).sqrMagnitude <= range * range;
        }

        return (transform.position - playerPosition).sqrMagnitude <= range * range;
    }

    public static BurnFire FindNearest(Vector3 playerPosition)
    {
        BurnFire nearest = null;
        float best = float.PositiveInfinity;

        for (int i = 0; i < All.Count; i++)
        {
            BurnFire fire = All[i];
            if (fire == null || !fire.isActiveAndEnabled) continue;
            if (!fire.IsPlayerInRange(playerPosition)) continue;

            float distance = (fire.transform.position - playerPosition).sqrMagnitude;
            if (distance < best)
            {
                best = distance;
                nearest = fire;
            }
        }

        return nearest;
    }
}
