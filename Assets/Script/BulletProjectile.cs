using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Drives a fired pistol bullet: flies straight, draws a glowing light trail,
/// and spawns a surface impact effect when it hits geometry. The trail and
/// point light live on the bullet and disappear with it.
/// </summary>
[DisallowMultipleComponent]
public class BulletProjectile : MonoBehaviour
{
    [Header("Light Trail")]
    public float trailTime = 0.15f;
    public float trailStartWidth = 0.09f;
    public Color trailStartColor = new Color(1f, 0.86f, 0.5f, 0.95f);
    public Color trailEndColor = new Color(1f, 0.38f, 0.08f, 0f);

    [Header("Bullet Light")]
    public Color lightColor = new Color(1f, 0.8f, 0.45f, 1f);
    public float lightRange = 3f;
    public float lightIntensity = 1.8f;

    [Header("Impact")]
    public float impactScale = 1f;

    [Header("Lifetime")]
    public float maxLifetime = 5f;

    private Rigidbody body;
    private Transform owner;
    private TrailRenderer lightTrail;
    private Light bulletLight;
    private bool launched;
    private bool spent;
    private Vector3 previousPosition;

    private static readonly RaycastHit[] SweepHits = new RaycastHit[16];

    public void Launch(Transform ownerTransform, Vector3 direction, float launchSpeed)
    {
        owner = ownerTransform;

        if (direction.sqrMagnitude < 0.0001f) direction = transform.forward;
        direction.Normalize();

        if (body == null) body = GetComponent<Rigidbody>();
        if (body == null) body = gameObject.AddComponent<Rigidbody>();

        body.useGravity = false;
        body.isKinematic = false;
        body.linearDamping = 0f;
        body.angularDamping = 0f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.constraints = RigidbodyConstraints.FreezeRotation;

        Vector3 up = Mathf.Abs(Vector3.Dot(direction, Vector3.up)) > 0.99f
            ? Vector3.forward
            : Vector3.up;
        transform.rotation = Quaternion.LookRotation(direction, up);
        body.linearVelocity = direction * Mathf.Max(1f, launchSpeed);
        previousPosition = transform.position;
        launched = true;

        AttachVisuals();
        Destroy(gameObject, Mathf.Max(0.5f, maxLifetime));
    }

    private void AttachVisuals()
    {
        if (GetComponent<TrailRenderer>() == null)
        {
            TrailRenderer trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = Mathf.Max(0.02f, trailTime);
            trail.startWidth = trailStartWidth;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.04f;
            trail.numCapVertices = 2;
            trail.numCornerVertices = 2;
            trail.alignment = LineAlignment.View;
            trail.textureMode = LineTextureMode.Stretch;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.sharedMaterial = CombatVfx.TrailMaterial;
            trail.startColor = trailStartColor;
            trail.endColor = trailEndColor;
            trail.emitting = true;
            lightTrail = trail;
        }
        else
        {
            lightTrail = GetComponent<TrailRenderer>();
        }

        if (GetComponentInChildren<Light>(true) == null)
        {
            GameObject lightGo = new GameObject("BulletLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = Vector3.zero;

            bulletLight = lightGo.AddComponent<Light>();
            bulletLight.type = LightType.Point;
            bulletLight.color = lightColor;
            bulletLight.range = Mathf.Max(0.5f, lightRange);
            bulletLight.intensity = Mathf.Max(0f, lightIntensity);
            bulletLight.shadows = LightShadows.None;
        }
    }

    private void FixedUpdate()
    {
        if (!launched || spent) return;

        Vector3 current = transform.position;
        Vector3 delta = current - previousPosition;
        float distance = delta.magnitude;
        if (distance < 0.0001f) return;

        Vector3 direction = delta / distance;

        // Sweep the traveled segment so a very fast bullet cannot tunnel
        // through a thin collider without leaving an impact.
        int count = Physics.RaycastNonAlloc(previousPosition, direction,
            SweepHits, distance, ~0, QueryTriggerInteraction.Ignore);

        int best = -1;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = SweepHits[i];
            if (hit.collider == null) continue;
            if (IsIgnored(hit.collider)) continue;
            if (hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                best = i;
            }
        }

        if (best >= 0)
        {
            RaycastHit hit = SweepHits[best];
            Impact(hit.point, hit.normal);
            return;
        }

        previousPosition = current;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (spent || collision == null || collision.collider == null) return;
        if (IsIgnored(collision.collider)) return;

        if (collision.contactCount > 0)
        {
            ContactPoint contact = collision.GetContact(0);
            Impact(contact.point, contact.normal);
            return;
        }

        Vector3 normal = body != null && body.linearVelocity.sqrMagnitude > 0.0001f
            ? -body.linearVelocity.normalized
            : Vector3.up;
        Impact(transform.position, normal);
    }

    private bool IsIgnored(Collider col)
    {
        if (col == null || col.isTrigger) return true;
        if (col.transform.IsChildOf(transform)) return true;
        if (owner != null && col.transform.IsChildOf(owner)) return true;
        if (col.GetComponent<BulletProjectile>() != null) return true;
        return false;
    }

    private void Impact(Vector3 point, Vector3 normal)
    {
        if (spent) return;
        spent = true;

        CombatVfx.SpawnBulletImpact(point, normal, Mathf.Max(0.2f, impactScale));

        if (lightTrail != null) lightTrail.emitting = false;
        if (bulletLight != null) bulletLight.enabled = false;
        Destroy(gameObject);
    }
}
