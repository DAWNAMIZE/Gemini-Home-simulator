using UnityEngine;

/// <summary>
/// Timeline-driven lingering area effect used by Smoke Drain. Applies damage
/// to enemies inside the radius on every tick and heals the caster for a
/// fraction of the damage dealt.
/// </summary>
[DisallowMultipleComponent]
public class PowerAreaHazard : MonoBehaviour
{
    public Vector3 center;
    public float radius = 3f;
    public float duration = 2.8f;
    public float firstTickDelay = 0.25f;
    public float tickInterval = 0.5f;
    public int damagePerTick = 22;
    public float healFraction = 0.35f;
    public float verticalTolerance = 3.2f;

    [Header("Optional periodic VFX")]
    public string pulseVfx;
    public float pulseVfxScale = 1.1f;
    public float pulseInterval = 1.3f;
    public float pulseVfxLifetime = 2.6f;

    private float elapsed;
    private float nextTick;
    private float nextPulse;
    private bool started;

    public void Begin()
    {
        started = true;
        elapsed = 0f;
        nextTick = Mathf.Max(0f, firstTickDelay);
        // The controller spawns the opening cloud; pulses refresh it after that.
        nextPulse = Mathf.Max(0.4f, pulseInterval);
    }

    void Update()
    {
        if (!started) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        elapsed += dt;

        if (!string.IsNullOrEmpty(pulseVfx) && elapsed >= nextPulse && elapsed < duration - 0.15f)
        {
            nextPulse += Mathf.Max(0.2f, pulseInterval);
            PowerVfx.Spawn(pulseVfx, center + Vector3.up * 0.08f,
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f),
                pulseVfxScale, pulseVfxLifetime);
        }

        while (elapsed >= nextTick && nextTick <= duration + 0.0001f)
        {
            nextTick += Mathf.Max(0.05f, tickInterval);
            ApplyTick();
        }

        if (elapsed >= duration) Destroy(gameObject);
    }

    private void ApplyTick()
    {
        int dealt = PowerController.DamageEnemiesInSphere(
            center + Vector3.up * 0.5f, radius, damagePerTick, verticalTolerance);

        if (dealt <= 0 || healFraction <= 0f) return;

        PlayerVitals vitals = PlayerVitals.instance;
        if (vitals != null && !vitals.isDead)
            vitals.Heal(dealt * healFraction);
    }
}
