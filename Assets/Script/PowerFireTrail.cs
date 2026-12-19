using UnityEngine;

/// <summary>
/// Owns the burning corridor left by Fire Blast. Refreshes the firewall
/// visuals along the line and ticks damage to enemies standing in the fire.
/// </summary>
[DisallowMultipleComponent]
public class PowerFireTrail : MonoBehaviour
{
    public Vector3 startPoint;
    public Vector3 endPoint;
    public float duration = 2.4f;
    public float firstTickDelay = 0.18f;
    public float tickInterval = 0.5f;
    public int damagePerTick = 14;
    public float radius = 1.35f;
    public float verticalTolerance = 2.6f;

    [Header("Visuals")]
    public float patchSpacing = 1.25f;
    public float patchScale = 0.58f;
    public float refreshInterval = 1.1f;
    public float patchLifetime = 1.8f;

    private float elapsed;
    private float nextTick;
    private float nextWave;
    private int patchCounter;
    private bool started;

    public void Begin()
    {
        started = true;
        elapsed = 0f;
        nextTick = Mathf.Max(0.05f, firstTickDelay);
        nextWave = Mathf.Max(0.3f, refreshInterval);
        SpawnWave();
    }

    void Update()
    {
        if (!started) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        elapsed += dt;

        if (elapsed >= nextWave && elapsed < duration - 0.35f)
        {
            nextWave += Mathf.Max(0.3f, refreshInterval);
            SpawnWave();
        }

        while (elapsed >= nextTick && nextTick <= duration + 0.0001f)
        {
            nextTick += Mathf.Max(0.05f, tickInterval);
            PowerController.DamageEnemiesAlongSegment(
                startPoint, endPoint, radius, damagePerTick, verticalTolerance);
        }

        if (elapsed >= duration) Destroy(gameObject);
    }

    private void SpawnWave()
    {
        Vector3 flat = endPoint - startPoint;
        flat.y = 0f;
        float length = flat.magnitude;
        Vector3 dir = length > 0.001f ? flat / length : Vector3.forward;

        int count = Mathf.Max(2, Mathf.RoundToInt(length / Mathf.Max(0.3f, patchSpacing)) + 1);
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)(count - 1);
            Vector3 p = Vector3.Lerp(startPoint, endPoint, t);
            float yaw = Random.Range(-14f, 14f);
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, yaw, 0f);
            float s = patchScale * Random.Range(0.9f, 1.1f);

            // Only every other firewall patch keeps its point light so a long
            // trail lights the ground without flooding the scene with lights.
            bool lightOn = (patchCounter % 2) == 0;
            patchCounter++;

            PowerVfx.Spawn("PW_FireTrail", p + Vector3.up * 0.02f, rot, s,
                Mathf.Max(0.8f, patchLifetime), 0.4f, lightOn);
        }
    }
}
