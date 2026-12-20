using UnityEngine;

/// <summary>
/// Fires the equipped weapon automatically while the crosshair rests on an
/// enemy. Pistols shoot, melee weapons swing, and the first solid object in
/// front of the camera still blocks the attack.
/// </summary>
public class AutoShooter : MonoBehaviour
{
    [Header("Aim")]
    [Tooltip("Maximum distance checked from the camera.")]
    public float range = 80f;
    public LayerMask hitMask = ~0;
    [Tooltip("Half-angle of the aim assist cone around the crosshair, in degrees. Pistols only.")]
    public float aimAssistAngle = AimAssist.DefaultAngle;

    [Header("Fire")]
    [Tooltip("Seconds between automatic shots or swings.")]
    public float fireInterval = 0.3f;

    [Tooltip("Damage dealt by one pistol shot. Melee weapons use their own damage.")]
    public int pistolDamage = 20;

    private float nextFireTime;

    void Update()
    {
        if (Time.timeScale <= 0f) return;
        if (Time.time < nextFireTime) return;

        if (PlayerVitals.instance != null && PlayerVitals.instance.isDead) return;

        // Do not shoot while the phone is covering the screen.
        if (PhoneUIManager.instance != null &&
            PhoneUIManager.instance.playerPhonePanel != null &&
            PhoneUIManager.instance.playerPhonePanel.activeInHierarchy)
            return;

        PlayerInventory inventory = PlayerInventory.instance;
        if (inventory == null || inventory.currentlyHeldModel == null) return;

        GameObject held = inventory.currentlyHeldModel;
        WeaponInstance weapon = held.GetComponent<WeaponInstance>();
        MeleeWeapon melee = held.GetComponent<MeleeWeapon>();
        if (weapon == null && melee == null) return;

        if (weapon != null && weapon.isPistol && WeaponInstance.PistolAmmo <= 0)
            return;

        Camera cam = Camera.main;
        if (cam == null) return;

        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        RaycastHit[] hits = Physics.RaycastAll(ray, range, hitMask,
            QueryTriggerInteraction.Ignore);

        Collider targetCollider = null;
        if (hits != null && hits.Length > 0)
        {
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null) continue;

                // Ignore the player's own body and the weapon in their hand.
                if (hit.collider.transform.IsChildOf(inventory.transform)) continue;
                if (hit.collider.transform.IsChildOf(held.transform)) continue;

                // The first real object in front of the crosshair decides whether
                // the direct shot is clear. Walls and props block the attack.
                if (IsEnemy(hit.collider)) targetCollider = hit.collider;
                break;
            }
        }

        bool pistol = weapon != null && weapon.isPistol;

        // Mobile aim assist: when the crosshair is just off an enemy (for
        // example while dragging the look stick), gently snap pistol shots to
        // the closest enemy in a narrow cone with a clear line of sight. Melee
        // still requires a direct hit so swings cannot reach across a room.
        if (targetCollider == null && pistol)
        {
            AimAssist.AssistTarget assist;
            if (!AimAssist.TryFindTarget(cam, aimAssistAngle, range, out assist))
                return;
            targetCollider = assist.collider;
        }

        if (targetCollider == null) return;

        nextFireTime = Time.time + Mathf.Max(0.05f, fireInterval);

        if (pistol)
        {
            int ammoBefore = WeaponInstance.PistolAmmo;
            inventory.FireEquippedWeapon();

            // The pistol's visual bullet is optional, so apply the hit
            // directly once the shot actually consumes a round.
            if (WeaponInstance.PistolAmmo < ammoBefore)
                DamageEnemy(targetCollider, pistolDamage);
        }
        else
        {
            inventory.FireEquippedWeapon();
        }
    }

    private static void DamageEnemy(Collider collider, int damage)
    {
        if (collider == null || damage <= 0) return;

        EnemyAI groundEnemy = collider.GetComponentInParent<EnemyAI>();
        if (groundEnemy != null)
        {
            groundEnemy.TakeDamage(damage);
            return;
        }

        FlyingEnemy flyingEnemy = collider.GetComponentInParent<FlyingEnemy>();
        if (flyingEnemy != null)
            flyingEnemy.TakeDamage(damage);
    }

    private static bool IsEnemy(Collider collider)
    {
        if (collider == null) return false;
        if (collider.CompareTag("Enemy")) return true;
        if (collider.GetComponentInParent<EnemyAI>() != null) return true;
        if (collider.GetComponentInParent<FlyingEnemy>() != null) return true;
        return false;
    }
}
