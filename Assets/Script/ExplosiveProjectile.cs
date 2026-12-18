using System;
using UnityEngine;

public class ExplosiveProjectile : MonoBehaviour
{
    [Header("Timer Settings")]
    [Tooltip("How many seconds before it explodes in the air")]
    public float explosionTimer = 3f;

    [Header("Effects")]
    [Tooltip("Drag a particle system prefab here (Optional)")]
    public GameObject explosionVFX;

    [Tooltip("Looping fire effect carried by the projectile while it flies.")]
    public GameObject projectileFireVFX;

    [Tooltip("Ground fire effect (VFX_GroundFire_Circle) spawned on explosion.")]
    public GameObject groundFireVFX;

    [Header("Explosion Cleanup")]
    [Tooltip("Fallback lifetime for the explosion effect so its lights can never linger.")]
    public float explosionVfxLifetime = 6f;

    [Header("Ground Fire")]
    [Tooltip("How long the burning ground patch stays before disappearing.")]
    public float burnDuration = 4.5f;

    [Tooltip("Radius of the burning ground patch that hurts the player.")]
    public float burnRadius = 1.75f;

    [Tooltip("Health lost per second while standing in the burning patch.")]
    public float burnDamagePerSecond = 12f;

    [Tooltip("Visual scale for the ground fire particle prefab.")]
    public float groundFireScale = 1.3f;

    [Tooltip("How far below the explosion point to look for floor.")]
    public float groundSearchDistance = 15f;

    [Header("Damage")]
    [Tooltip("Damage dealt when the projectile hits the player directly.")]
    public float directHitDamage = 10f;

    [Header("Projectile Glow")]
    public Color fireLightColor = new Color(1f, 0.55f, 0.22f, 1f);
    public float fireLightRange = 4.2f;
    public float fireLightIntensity = 1.8f;

    private bool exploded;
    private Light fireLight;
    private float baseFireLightIntensity;
    private float flickerSeed;
    private bool visualsConfigured;

    void Awake()
    {
        SetupProjectileVisuals();
    }

    void Start()
    {
        // This tells Unity to run the "Explode" function exactly N seconds from now
        Invoke(nameof(Explode), Mathf.Max(0.05f, explosionTimer));
    }

    void Update()
    {
        if (exploded || fireLight == null) return;

        float flicker = Mathf.Lerp(0.82f, 1.14f,
            Mathf.PerlinNoise(flickerSeed, Time.time * 9f));
        fireLight.intensity = baseFireLightIntensity * flicker;
    }

    // This triggers if the bullet hits a wall or the player before the timer ends
    void OnCollisionEnter(Collision collision)
    {
        if (exploded || collision == null) return;

        // If the bullet hits the enemy that shot it, ignore it and keep flying!
        if (collision.gameObject.CompareTag("Enemy")) return;
        if (collision.collider != null && collision.collider.CompareTag("Enemy")) return;

        if (collision.collider != null && directHitDamage > 0f)
        {
            PlayerVitals vitals = collision.collider.GetComponentInParent<PlayerVitals>();
            if (vitals != null) vitals.TakeDamage(directHitDamage);
        }

        // Cancel the timer since it hit something and explode right away.
        CancelInvoke(nameof(Explode));
        Explode();
    }

    private void SetupProjectileVisuals()
    {
        if (visualsConfigured) return;
        visualsConfigured = true;
        flickerSeed = UnityEngine.Random.value * 100f;

        // Bright fiery trail so the projectile reads as a ball of fire in flight.
        if (GetComponent<TrailRenderer>() == null)
        {
            TrailRenderer trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.24f;
            trail.startWidth = 0.42f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.06f;
            trail.numCapVertices = 2;
            trail.numCornerVertices = 2;
            trail.alignment = LineAlignment.View;
            trail.textureMode = LineTextureMode.Stretch;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.sharedMaterial = CombatVfx.TrailMaterial;
            trail.startColor = new Color(1f, 0.62f, 0.2f, 0.95f);
            trail.endColor = new Color(0.6f, 0.13f, 0.02f, 0f);
        }

        // Authored looping fire prefab attached to the projectile. If none is
        // assigned, build a compact procedural flame so it always carries fire.
        if (GetComponentInChildren<ParticleSystem>(true) == null)
        {
            if (projectileFireVFX != null)
            {
                GameObject fire = Instantiate(projectileFireVFX, transform, false);
                fire.name = "ProjectileFire";
                fire.transform.localPosition = Vector3.zero;
                fire.transform.localRotation = Quaternion.identity;
                fire.transform.localScale = Vector3.one * 0.75f;

                ParticleSystem[] systems = fire.GetComponentsInChildren<ParticleSystem>(true);
                for (int i = 0; i < systems.Length; i++)
                {
                    if (systems[i] == null) continue;
                    ParticleSystem.MainModule main = systems[i].main;
                    main.playOnAwake = true;
                    systems[i].Play(true);
                }
            }
            else
            {
                CombatVfx.CreateFlameChild(transform, 1f);
            }
        }

        // Warm light carried by the projectile. It is a child of the projectile,
        // so it is destroyed automatically when the projectile explodes.
        Light existingLight = GetComponentInChildren<Light>(true);
        if (existingLight != null)
        {
            fireLight = existingLight;
        }
        else
        {
            GameObject lightGo = new GameObject("ProjectileFireLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = Vector3.zero;

            fireLight = lightGo.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = fireLightColor;
            fireLight.range = Mathf.Max(0.5f, fireLightRange);
            fireLight.intensity = Mathf.Max(0f, fireLightIntensity);
            fireLight.shadows = LightShadows.None;
        }

        baseFireLightIntensity = fireLight != null ? fireLight.intensity : 0f;
    }

    private void Explode()
    {
        if (exploded) return;
        exploded = true;

        Vector3 position = transform.position;

        // 1. Spawn a visual explosion effect if one is assigned. Its own
        //    CFXR_Effect is switched to Destroy so animated lights and particle
        //    systems are cleaned up instead of staying in the world.
        if (explosionVFX != null)
        {
            GameObject effect = Instantiate(explosionVFX, position, transform.rotation);
            effect.name = "EnemyProjectileExplosion";

            CartoonFX.CFXR_Effect[] cfxrEffects =
                effect.GetComponentsInChildren<CartoonFX.CFXR_Effect>(true);
            for (int i = 0; i < cfxrEffects.Length; i++)
            {
                if (cfxrEffects[i] != null)
                    cfxrEffects[i].clearBehavior = CartoonFX.CFXR_Effect.ClearBehavior.Destroy;
            }

            // Extra safety net: even if a child particle system keeps reporting
            // alive, the whole effect root (and its Point Light) is removed.
            Destroy(effect, Mathf.Max(0.5f, explosionVfxLifetime));
        }

        // 2. Leave the floor burning for a while at the nearest ground below.
        if (groundFireVFX != null)
        {
            Vector3 groundPoint;
            Vector3 groundNormal;
            if (TryFindGround(position, out groundPoint, out groundNormal))
            {
                GroundFireHazard.Spawn(groundFireVFX, groundPoint, groundNormal,
                    burnRadius, burnDuration, burnDamagePerSecond, groundFireScale);
            }
        }

        // 3. Destroy the bullet itself (also removes its fire VFX and light).
        Destroy(gameObject);
    }

    private bool TryFindGround(Vector3 origin, out Vector3 point, out Vector3 normal)
    {
        point = origin;
        normal = Vector3.up;

        float distance = Mathf.Max(1f, groundSearchDistance);
        if (TryRaycastDown(origin + Vector3.up * 0.8f, distance + 0.8f, out point, out normal))
            return true;

        return TryRaycastDown(origin, distance, out point, out normal);
    }

    private bool TryRaycastDown(Vector3 start, float maxDistance, out Vector3 point, out Vector3 normal)
    {
        point = start;
        normal = Vector3.up;

        RaycastHit[] hits = Physics.RaycastAll(start, Vector3.down, maxDistance,
            ~0, QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Length == 0) return false;

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null || col.isTrigger) continue;
            if (hits[i].normal.y < 0.55f) continue;
            if (col.transform.IsChildOf(transform)) continue;
            if (col.GetComponentInParent<PlayerVitals>() != null) continue;
            if (col.GetComponentInParent<EnemyAI>() != null) continue;
            if (col.GetComponentInParent<FlyingEnemy>() != null) continue;
            if (col.GetComponentInParent<ExplosiveProjectile>() != null) continue;
            if (col.GetComponentInParent<SporeProjectile>() != null) continue;

            point = hits[i].point;
            normal = hits[i].normal;
            return true;
        }

        return false;
    }
}
