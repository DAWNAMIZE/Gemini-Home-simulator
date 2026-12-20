using UnityEngine;
using System.Collections;

public class Handgun : MonoBehaviour
{
    [Header("Shooting Setup")]
    [Tooltip("Empty GameObject at the tip of the barrel")]
    public Transform muzzlePoint;

    [Tooltip("The bullet prefab to shoot")]
    public GameObject bulletPrefab;

    [Tooltip("How fast the bullet travels")]
    public float bulletForce = 50f;

    [Header("Muzzle Flash")]
    [Tooltip("Particle system / light object at the barrel tip (inactive by default)")]
    public GameObject muzzleFlash;

    [Header("Sound")]
    public AudioSource audioSource;
    public AudioClip fireSound;
    [Range(0f, 1f)] public float fireVolume = 0.8f;

    [Header("Bullet Tracer")]
    [Tooltip("Optional line or trail prefab that follows the bullet for a short time")]
    public GameObject tracerPrefab;
    [Tooltip("How long the tracer stays visible")]
    public float tracerLifetime = 0.15f;

    [Header("Slide Animation")]
    public Transform slideModel;
    public float slideKickbackDistance = 0.05f;
    public float slideSpeed = 20f;

    [Header("Aim Assist")]
    [Tooltip("Allow fired bullets to bend toward an enemy close to the crosshair.")]
    public bool useAimAssist = true;
    [Tooltip("Half-angle of the aim assist cone around the crosshair, in degrees.")]
    public float aimAssistAngle = AimAssist.DefaultAngle;
    [Tooltip("Maximum distance at which aim assist will pick an enemy.")]
    public float aimAssistRange = AimAssist.DefaultRange;

    [Header("Camera Recoil")]
    [Tooltip("Degrees the camera kicks upward per shot.")]
    public float cameraRecoilPitch = 2.6f;
    [Tooltip("Maximum random left/right camera kick per shot.")]
    public float cameraRecoilYaw = 0.45f;

    private Vector3 originalSlidePosition;
    private Vector3 targetSlidePosition;

    void Start()
    {
        if (slideModel != null)
        {
            originalSlidePosition = slideModel.localPosition;
            targetSlidePosition = originalSlidePosition;
        }

        // Create an AudioSource if one wasn't assigned
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f; // 3D sound
    }

    void Update()
    {
        if (slideModel != null)
        {
            slideModel.localPosition = Vector3.Lerp(slideModel.localPosition, targetSlidePosition, Time.deltaTime * slideSpeed);
            targetSlidePosition = Vector3.Lerp(targetSlidePosition, originalSlidePosition, Time.deltaTime * slideSpeed);
        }
    }

    public void FireWeapon()
    {
        // 1. Spawn bullet
        if (bulletPrefab != null && muzzlePoint != null)
        {
            Transform owner = ResolveOwner();
            Vector3 direction = ResolveShotDirection(muzzlePoint);
            Vector3 spawnPosition = muzzlePoint.position + direction * 0.1f;

            GameObject bullet = Instantiate(bulletPrefab, spawnPosition, Quaternion.LookRotation(direction, muzzlePoint.up));
            Rigidbody rb = bullet.GetComponent<Rigidbody>();
            if (rb == null) rb = bullet.AddComponent<Rigidbody>();

            rb.useGravity = false;
            rb.mass = 0.05f;
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.constraints = RigidbodyConstraints.FreezeRotation;

            if (bullet.GetComponent<Collider>() == null)
            {
                SphereCollider sphere = bullet.AddComponent<SphereCollider>();
                sphere.radius = 0.035f;
            }

            // The bullet must not collide with the player or the weapon in hand.
            if (owner != null)
            {
                Collider[] bulletColliders = bullet.GetComponentsInChildren<Collider>(true);
                Collider[] ownerColliders = owner.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < bulletColliders.Length; i++)
                {
                    if (bulletColliders[i] == null) continue;
                    for (int j = 0; j < ownerColliders.Length; j++)
                    {
                        if (ownerColliders[j] == null) continue;
                        Physics.IgnoreCollision(bulletColliders[i], ownerColliders[j], true);
                    }
                }
            }

            BulletProjectile projectile = bullet.GetComponent<BulletProjectile>();
            if (projectile == null) projectile = bullet.AddComponent<BulletProjectile>();
            projectile.Launch(owner, direction, bulletForce);

            // 2. Optional authored tracer parented to the bullet so it follows it.
            if (tracerPrefab != null)
            {
                GameObject tracer = Instantiate(tracerPrefab, bullet.transform.position, bullet.transform.rotation);
                tracer.transform.SetParent(bullet.transform, true);
                Destroy(tracer, tracerLifetime);
            }
        }

        // 3. Muzzle flash: use the authored object if present, otherwise build
        //    a short-lived procedural flash with its own warm light.
        if (muzzleFlash != null)
            StartCoroutine(PlayMuzzleFlash());
        else if (muzzlePoint != null)
            CombatVfx.SpawnMuzzleFlash(muzzlePoint);

        // 4. Fire sound
        if (fireSound != null && audioSource != null)
            audioSource.PlayOneShot(fireSound, fireVolume);

        // 5. Slide recoil
        if (slideModel != null)
            targetSlidePosition = originalSlidePosition - new Vector3(0, 0, slideKickbackDistance);

        // 6. Camera recoil kick
        MobilePlayerController player = MobilePlayerController.instance;
        if (player == null) player = FindFirstObjectByType<MobilePlayerController>();
        if (player != null)
        {
            player.AddRecoil(cameraRecoilPitch,
                Random.Range(-cameraRecoilYaw, cameraRecoilYaw));
        }
    }

    private Vector3 ResolveShotDirection(Transform muzzle)
    {
        Vector3 direction = muzzle.forward;

        if (useAimAssist && aimAssistAngle > 0f)
        {
            Camera cam = Camera.main;
            if (cam == null && MobilePlayerController.instance != null &&
                MobilePlayerController.instance.cameraHolder != null)
            {
                cam = MobilePlayerController.instance.cameraHolder.GetComponent<Camera>();
            }

            AimAssist.AssistTarget assist;
            if (AimAssist.TryFindTarget(cam, aimAssistAngle, aimAssistRange, out assist))
            {
                Vector3 toTarget = assist.aimPoint - muzzle.position;
                if (toTarget.sqrMagnitude > 0.01f)
                    direction = toTarget.normalized;
            }
        }

        return direction;
    }

    private static Transform ResolveOwner()
    {
        if (PlayerInventory.instance != null) return PlayerInventory.instance.transform;
        if (MobilePlayerController.instance != null) return MobilePlayerController.instance.transform;
        return null;
    }

    private IEnumerator PlayMuzzleFlash()
    {
        muzzleFlash.SetActive(true);

        ParticleSystem ps = muzzleFlash.GetComponent<ParticleSystem>();
        if (ps != null) ps.Play();

        Light flashLight = muzzleFlash.GetComponentInChildren<Light>();
        if (flashLight != null) flashLight.enabled = true;

        yield return new WaitForSeconds(0.05f);

        if (ps != null) ps.Stop();
        if (flashLight != null) flashLight.enabled = false;

        muzzleFlash.SetActive(false);
    }
}