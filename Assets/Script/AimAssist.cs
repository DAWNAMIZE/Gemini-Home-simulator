using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared aim assist for mobile play. Finds the enemy closest to the camera
/// crosshair inside a narrow cone, but only when there is a clear line of
/// sight. Walls, props and other enemies still block the assist.
///
/// Used by AutoShooter (pistol auto-fire), Handgun (bullet direction) and
/// PowerController (snapping the ground target under an enemy).
/// </summary>
public static class AimAssist
{
    public const float DefaultAngle = 5f;
    public const float DefaultRange = 70f;

    public struct AssistTarget
    {
        public bool valid;
        public Collider collider;
        public Transform root;
        public Vector3 aimPoint;
        public float angle;
        public float distance;
    }

    private static readonly List<Collider> CandidateColliders = new List<Collider>(32);
    private static readonly RaycastHit[] LosHits = new RaycastHit[64];
    private static float nextRefreshTime;
    private const float RefreshInterval = 0.12f;

    public static bool TryFindTarget(Camera cam, float maxAngleDegrees,
        float maxDistance, out AssistTarget target)
    {
        target = default(AssistTarget);
        if (cam == null) return false;

        return TryFindTarget(cam.transform.position, cam.transform.forward,
            maxAngleDegrees, maxDistance, out target);
    }

    public static bool TryFindTarget(Vector3 origin, Vector3 forward,
        float maxAngleDegrees, float maxDistance, out AssistTarget target)
    {
        target = default(AssistTarget);
        if (maxAngleDegrees <= 0f || maxDistance <= 0f) return false;
        if (forward.sqrMagnitude < 0.0001f) return false;
        forward.Normalize();

        RefreshCandidates();

        Transform playerRoot = ResolvePlayerRoot();
        float bestAngle = float.MaxValue;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < CandidateColliders.Count; i++)
        {
            Collider candidate = CandidateColliders[i];
            if (candidate == null || !candidate.enabled ||
                !candidate.gameObject.activeInHierarchy)
                continue;

            Transform enemyRoot = ResolveEnemyRoot(candidate);
            if (enemyRoot == null) continue;

            Vector3 aimPoint = candidate.bounds.center;
            Vector3 toTarget = aimPoint - origin;
            float distance = toTarget.magnitude;
            if (distance < 0.05f || distance > maxDistance) continue;

            float angle = Vector3.Angle(forward, toTarget);
            if (angle > maxAngleDegrees) continue;

            // Closest to the crosshair wins; distance breaks ties.
            if (angle > bestAngle + 0.01f) continue;
            if (angle > bestAngle - 0.01f && distance >= bestDistance) continue;

            if (!HasLineOfSight(origin, aimPoint, enemyRoot, playerRoot))
                continue;

            bestAngle = angle;
            bestDistance = distance;
            target.valid = true;
            target.collider = candidate;
            target.root = enemyRoot;
            target.aimPoint = aimPoint;
            target.angle = angle;
            target.distance = distance;
        }

        return target.valid;
    }

    /// <summary>True when the collider belongs to a living enemy.</summary>
    public static bool IsEnemyCollider(Collider collider)
    {
        if (collider == null) return false;
        return ResolveEnemyRoot(collider) != null;
    }

    public static Transform ResolveEnemyRoot(Collider collider)
    {
        if (collider == null) return null;

        EnemyAI groundEnemy = collider.GetComponentInParent<EnemyAI>();
        if (groundEnemy != null) return groundEnemy.transform;

        FlyingEnemy flyingEnemy = collider.GetComponentInParent<FlyingEnemy>();
        if (flyingEnemy != null) return flyingEnemy.transform;

        return null;
    }

    private static void RefreshCandidates()
    {
        if (Time.unscaledTime < nextRefreshTime && CandidateColliders.Count > 0)
            return;

        nextRefreshTime = Time.unscaledTime + RefreshInterval;
        CandidateColliders.Clear();

        EnemyAI[] enemies = Object.FindObjectsByType<EnemyAI>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < enemies.Length; i++)
        {
            if (enemies[i] != null) AddColliders(enemies[i].GetComponentsInChildren<Collider>(true));
        }

        FlyingEnemy[] flyers = Object.FindObjectsByType<FlyingEnemy>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < flyers.Length; i++)
        {
            if (flyers[i] != null) AddColliders(flyers[i].GetComponentsInChildren<Collider>(true));
        }
    }

    private static void AddColliders(Collider[] colliders)
    {
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider collider = colliders[i];
            if (collider == null || collider.isTrigger) continue;
            if (!CandidateColliders.Contains(collider))
                CandidateColliders.Add(collider);
        }
    }

    private static Transform ResolvePlayerRoot()
    {
        if (MobilePlayerController.instance != null)
            return MobilePlayerController.instance.transform;
        if (PlayerVitals.instance != null)
            return PlayerVitals.instance.transform;
        return null;
    }

    private static bool IsPlayerOwned(Collider collider, Transform playerRoot)
    {
        if (collider == null) return false;
        if (collider.CompareTag("Player")) return true;
        if (playerRoot != null && collider.transform.IsChildOf(playerRoot)) return true;
        if (PlayerInventory.instance != null &&
            collider.transform.IsChildOf(PlayerInventory.instance.transform))
            return true;
        if (PlayerVitals.instance != null &&
            collider.transform.IsChildOf(PlayerVitals.instance.transform))
            return true;
        return false;
    }

    private static bool HasLineOfSight(Vector3 origin, Vector3 aimPoint,
        Transform targetRoot, Transform playerRoot)
    {
        Vector3 toTarget = aimPoint - origin;
        float distance = toTarget.magnitude;
        if (distance < 0.05f) return true;

        Vector3 direction = toTarget / distance;
        int count = Physics.RaycastNonAlloc(origin, direction, LosHits,
            distance + 0.25f, ~0, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = LosHits[i];
            Collider collider = hit.collider;
            if (collider == null) continue;

            // The target itself is expected to be hit on the way to its centre.
            if (targetRoot != null && collider.transform.IsChildOf(targetRoot))
                continue;

            // The camera sits inside the player's own capsule / held weapon.
            if (IsPlayerOwned(collider, playerRoot)) continue;

            // Anything else in front of the aim point blocks the shot.
            if (hit.distance < distance + 0.15f)
                return false;
        }

        return true;
    }
}
