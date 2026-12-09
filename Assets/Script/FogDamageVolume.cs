using UnityEngine;

/// <summary>
/// A dark fog volume that drains the player's health while they stand inside.
/// Place it on a scene collider (usually a large box trigger) wherever the fog
/// should be dangerous. The fog chunk prefab uses its own version of this
/// damage so it can be burned away.
/// </summary>
[RequireComponent(typeof(Collider))]
public class FogDamageVolume : MonoBehaviour
{
    [Header("Damage")]
    [Tooltip("Health lost per second while the player is inside the fog.")]
    public float damagePerSecond = 3.5f;

    [Tooltip("Seconds between warning messages.")]
    public float warningInterval = 6f;

    [Tooltip("Extra margin outside the collider that still counts as fog.")]
    public float edgeMargin = 0.35f;

    private Collider volume;
    private float nextWarningTime;

    public bool Contains(Vector3 worldPosition)
    {
        if (volume == null) return false;

        Vector3 closest = volume.ClosestPoint(worldPosition);
        float margin = Mathf.Max(0f, edgeMargin);
        return (closest - worldPosition).sqrMagnitude <= margin * margin;
    }

    void Awake()
    {
        volume = GetComponent<Collider>();
    }

    void Update()
    {
        if (volume == null) return;

        PlayerVitals vitals = PlayerVitals.instance;
        if (vitals == null || vitals.isDead) return;
        if (!Contains(vitals.transform.position)) return;

        vitals.TakeDamage(Mathf.Max(0f, damagePerSecond) * Time.deltaTime);

        if (Time.time >= nextWarningTime)
        {
            nextWarningTime = Time.time + Mathf.Max(1f, warningInterval);
            ToastUI.Show("The dark fog sears your lungs.");
        }
    }

    void OnDrawGizmosSelected()
    {
        Collider col = GetComponent<Collider>();
        if (col == null) return;

        Gizmos.color = new Color(0.10f, 0.20f, 0.55f, 0.35f);
        Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);
    }
}
