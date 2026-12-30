using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class EnemyAI : MonoBehaviour
{
    [Header("Enemy Stats")]
    public int health = 100;

    [Tooltip("Experience awarded to the player when this enemy dies.")]
    public int expReward = 25;

    [Header("Detection Range")]
    public float chaseRange = 15f;
    public float attackRange = 7f;

    [Header("Wander Settings")]
    public float wanderRadius = 10f;
    public float wanderTimer = 4f;
    private float timeSinceLastWander;

    [Header("Combat Settings")]
    public GameObject enemyProjectilePrefab;
    public Transform firePoint;
    public float projectileForce = 15f;
    public float fireRate = 1.5f;
    [Tooltip("How fast the enemy turns to face its target or movement direction.")]
    public float turnSpeed = 8f;
    [Tooltip("Eye height above the enemy pivot used for line-of-sight checks when there is no fire point.")]
    public float eyeHeight = 1.25f;
    [Tooltip("Seconds the enemy keeps chasing after being damaged, even from outside its normal chase range.")]
    public float provokedDuration = 8f;
    [Tooltip("How often the NavMesh destination is refreshed while chasing.")]
    public float repathInterval = 0.25f;

    [Header("Hit Audio")]
    [Tooltip("Sound played when the enemy is hit by the player.")]
    public AudioClip hitSound;
    [Tooltip("Optional AudioSource. One is added automatically when left empty.")]
    public AudioSource hitAudio;
    [Range(0f, 1f)] public float hitVolume = 1f;

    [Header("Door Entry")]
    [Tooltip("Damage dealt to a closed door each hit.")]
    public float doorAttackDamage = 15f;
    [Tooltip("Seconds between hits on a closed door.")]
    public float doorAttackInterval = 0.75f;
    [Tooltip("How close the enemy must get to a door before attacking it.")]
    public float doorAttackRange = 3f;
    [Tooltip("Safety timeout for walking through an open door.")]
    public float doorPassTimeout = 8f;

    private static readonly RaycastHit[] LosHits = new RaycastHit[32];
    private const float ProvokedChaseRange = 80f;

    private float nextFireTime;
    private float nextDoorAttackTime;
    private Transform targetPlayer;
    private PlayerVitals targetVitals;
    private NavMeshAgent agent;

    private float provokedUntil;
    private Vector3 lastDestination;
    private float lastDestinationTime = -999f;
    private bool hasDestination;

    private Door entryDoor;
    private bool doorEntryActive;
    private bool passingDoor;
    private int doorHoldId = -1;
    private float doorEntrySide;
    private float doorPassStartTime;
    private Vector3 doorExitPoint;

    private bool AgentOnNavMesh =>
        agent != null && agent.enabled && agent.isOnNavMesh;

    private bool IsProvoked => Time.time < provokedUntil;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            // Rotation is driven manually so facing the player, steering and
            // door approach cannot fight the NavMeshAgent's own rotation.
            agent.updateRotation = false;
        }

        timeSinceLastWander = wanderTimer;
        AcquirePlayer();
    }

    void Update()
    {
        if (!EnsurePlayer())
        {
            StopAgent();
            return;
        }

        // A dead player is no longer a target. Halt cleanly so enemies do not
        // keep firing at (or shoving into) the corpse / game-over screen.
        if (targetVitals != null && targetVitals.isDead)
        {
            StopAgent();
            if (doorEntryActive)
            {
                doorEntryActive = false;
                ReleaseDoor();
            }
            return;
        }

        // Recover if the agent somehow lost the NavMesh (spawned slightly off
        // it, pushed off a ledge, etc.).
        RecoverNavMesh();

        Vector3 toPlayer = targetPlayer.position - transform.position;
        toPlayer.y = 0f;
        float distanceToPlayer = toPlayer.magnitude;
        float chaseLimit = IsProvoked
            ? Mathf.Max(chaseRange, ProvokedChaseRange)
            : chaseRange;

        // The enemy may only cross between inside and outside through a door.
        // If a door separates it from the player, that door becomes the goal.
        Door separatingDoor = Door.FindDoorBetween(transform.position, targetPlayer.position);

        bool shouldUseDoor = separatingDoor != null &&
            (doorEntryActive ||
             distanceToPlayer <= chaseLimit ||
             separatingDoor.HorizontalDistanceTo(transform.position) <= chaseLimit);

        if (shouldUseDoor)
        {
            doorEntryActive = true;
            UpdateDoorEntry(separatingDoor);
            return;
        }

        if (doorEntryActive)
        {
            doorEntryActive = false;
            ReleaseDoor();
        }

        UpdateCombat(distanceToPlayer, chaseLimit);
    }

    // ------------------------------------------------------------------
    // TARGET TRACKING
    // ------------------------------------------------------------------

    private bool EnsurePlayer()
    {
        if (targetPlayer != null)
        {
            if (targetVitals == null)
                targetVitals = targetPlayer.GetComponentInParent<PlayerVitals>();
            return true;
        }

        return AcquirePlayer();
    }

    private bool AcquirePlayer()
    {
        targetPlayer = null;
        targetVitals = null;

        GameObject playerObj = null;
        try
        {
            playerObj = GameObject.FindGameObjectWithTag("Player");
        }
        catch (UnityException)
        {
            // "Player" tag missing in a test scene; fall back to PlayerVitals.
        }

        if (playerObj != null)
            targetPlayer = playerObj.transform;

        if (targetPlayer == null && PlayerVitals.instance != null)
            targetPlayer = PlayerVitals.instance.transform;

        if (targetPlayer == null)
        {
            PlayerVitals vitals = FindAnyObjectByType<PlayerVitals>();
            if (vitals != null) targetPlayer = vitals.transform;
        }

        if (targetPlayer != null)
            targetVitals = targetPlayer.GetComponentInParent<PlayerVitals>();

        return targetPlayer != null;
    }

    // ------------------------------------------------------------------
    // NAVMESH HELPERS
    // ------------------------------------------------------------------

    private void RecoverNavMesh()
    {
        if (agent == null || !agent.enabled) return;
        if (agent.isOnNavMesh) return;

        NavMeshHit hit;
        if (NavMesh.SamplePosition(transform.position, out hit, 8f, NavMesh.AllAreas))
        {
            if (agent.Warp(hit.position))
            {
                hasDestination = false;
                lastDestinationTime = -999f;
            }
        }
    }

    private void StopAgent()
    {
        if (agent == null || !agent.enabled) return;
        if (agent.isOnNavMesh && !agent.isStopped)
            agent.isStopped = true;
    }

    private void MoveTo(Vector3 destination, bool force = false)
    {
        if (agent == null || !agent.enabled) return;
        if (!agent.isOnNavMesh) RecoverNavMesh();
        if (!agent.isOnNavMesh) return;

        if (agent.isStopped) agent.isStopped = false;

        float now = Time.time;
        bool moved = (destination - lastDestination).sqrMagnitude > 0.1225f; // 0.35 m
        if (!force && hasDestination && !moved &&
            now - lastDestinationTime < Mathf.Max(0.05f, repathInterval))
            return;

        agent.SetDestination(destination);
        lastDestination = destination;
        lastDestinationTime = now;
        hasDestination = true;
    }

    // ------------------------------------------------------------------
    // DOOR ENTRY
    // ------------------------------------------------------------------

    private void UpdateDoorEntry(Door door)
    {
        entryDoor = door;

        if (agent == null) return;

        if (passingDoor)
        {
            ContinuePassingDoor(door);
            return;
        }

        // The player may have opened (or broken) the door already.
        if (door.IsPassable)
        {
            BeginPassingDoor(door);
            return;
        }

        bool inAttackRange = door.HorizontalDistanceTo(transform.position) <= doorAttackRange;

        if (inAttackRange)
        {
            StopAgent();
            FacePoint(door.Center);

            if (Time.time >= nextDoorAttackTime)
            {
                door.TakeDamage(doorAttackDamage);
                nextDoorAttackTime = Time.time + Mathf.Max(0.05f, doorAttackInterval);
            }
        }
        else
        {
            MoveTo(door.GetApproachPoint(transform.position));
            FaceVelocityOr(door.GetApproachPoint(transform.position) - transform.position);
        }
    }

    private void BeginPassingDoor(Door door)
    {
        passingDoor = true;
        doorPassStartTime = Time.time;

        doorEntrySide = Mathf.Sign(door.SignedDistance(transform.position));
        if (doorEntrySide == 0f) doorEntrySide = 1f;

        doorExitPoint = door.GetExitPoint(transform.position);

        // Keep the door from swinging shut while the enemy is in the doorway.
        if (doorHoldId < 0)
            doorHoldId = door.AcquireOpenHold();

        door.EnsureNavLink(agent != null ? agent.agentTypeID : 0);

        MoveTo(doorExitPoint, true);
    }

    private void ContinuePassingDoor(Door door)
    {
        MoveTo(doorExitPoint, true);

        if (Time.time - doorPassStartTime <= doorPassTimeout) return;

        float sideDistance = door.SignedDistance(transform.position);
        bool crossed = sideDistance * doorEntrySide < 0f;

        // Last-resort fallback if the NavMesh link could not be traversed.
        if (!crossed && AgentOnNavMesh &&
            door.HorizontalDistanceTo(transform.position) <= doorAttackRange + 0.5f)
        {
            agent.Warp(doorExitPoint);
            hasDestination = false;
        }

        ReleaseDoor();
    }

    private void ReleaseDoor()
    {
        if (doorHoldId >= 0)
        {
            if (entryDoor != null)
                entryDoor.ReleaseOpenHold(doorHoldId);

            doorHoldId = -1;
        }

        entryDoor = null;
        passingDoor = false;
    }

    void OnDisable()
    {
        ReleaseDoor();
        doorEntryActive = false;
        hasDestination = false;
    }

    // ------------------------------------------------------------------
    // NORMAL COMBAT
    // ------------------------------------------------------------------

    private void UpdateCombat(float distanceToPlayer, float chaseLimit)
    {
        if (agent == null) return;

        Vector3 aimPoint = GetPlayerAimPoint();
        bool hasLineOfSight = HasLineOfSight(aimPoint);
        bool inAttackRange = distanceToPlayer <= attackRange;

        if (inAttackRange && hasLineOfSight)
        {
            // State 1: Attack. Only shoot with a clear line of sight, and aim
            // the projectile from the actual fire point toward the player.
            StopAgent();
            AimAtPlayer(aimPoint);

            if (Time.time >= nextFireTime)
            {
                Shoot(aimPoint);
                nextFireTime = Time.time + (1f / Mathf.Max(0.01f, fireRate));
            }
            return;
        }

        if (inAttackRange || distanceToPlayer <= chaseLimit)
        {
            // State 2: Chase. Also used when the player is inside attack range
            // but a wall blocks the shot: push toward the player until there
            // is a clear line of fire instead of shooting at masonry.
            Vector3 targetPosition = targetPlayer.position;
            MoveTo(targetPosition);

            if (AgentOnNavMesh && agent.velocity.sqrMagnitude > 0.04f)
                FaceDirection(agent.velocity);
            else
                FaceDirection(targetPosition - transform.position);
            return;
        }

        // State 3: Wander randomly.
        timeSinceLastWander += Time.deltaTime;

        if (AgentOnNavMesh && agent.velocity.sqrMagnitude > 0.04f)
            FaceDirection(agent.velocity);

        if (timeSinceLastWander >= wanderTimer)
        {
            timeSinceLastWander = 0f;
            if (AgentOnNavMesh)
            {
                Vector3 newPos = PickWanderPoint();
                if ((newPos - transform.position).sqrMagnitude > 0.5f)
                    MoveTo(newPos, true);
            }
        }
    }

    private Vector3 GetPlayerAimPoint()
    {
        if (targetPlayer == null) return transform.position + transform.forward;

        CharacterController controller = targetPlayer.GetComponent<CharacterController>();
        if (controller != null)
            return controller.bounds.center + Vector3.up * 0.25f;

        Collider collider = targetPlayer.GetComponentInChildren<Collider>();
        if (collider != null)
            return collider.bounds.center;

        return targetPlayer.position + Vector3.up * 1.15f;
    }

    private bool IsPlayerCollider(Collider collider)
    {
        if (collider == null) return false;
        if (targetPlayer != null && collider.transform.IsChildOf(targetPlayer)) return true;
        if (collider.GetComponentInParent<PlayerVitals>() != null) return true;
        if (PlayerInventory.instance != null &&
            collider.transform.IsChildOf(PlayerInventory.instance.transform))
            return true;
        return false;
    }

    /// <summary>
    /// True when nothing solid (walls, closed doors, props) sits between the
    /// fire point and the player. Other enemies never block the shot because
    /// projectiles pass through them.
    /// </summary>
    private bool HasLineOfSight(Vector3 targetPoint)
    {
        Vector3 origin = firePoint != null
            ? firePoint.position
            : transform.position + Vector3.up * eyeHeight;
        Vector3 toTarget = targetPoint - origin;
        float distance = toTarget.magnitude;
        if (distance < 0.05f) return true;

        int count = Physics.RaycastNonAlloc(origin, toTarget / distance, LosHits,
            distance + 0.25f, ~0, QueryTriggerInteraction.Ignore);

        float nearestDistance = float.MaxValue;
        Collider nearestCollider = null;

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = LosHits[i];
            Collider collider = hit.collider;
            if (collider == null) continue;
            if (collider.transform.IsChildOf(transform)) continue;
            if (collider.GetComponentInParent<EnemyAI>() != null) continue;
            if (collider.GetComponentInParent<FlyingEnemy>() != null) continue;

            if (hit.distance < nearestDistance)
            {
                nearestDistance = hit.distance;
                nearestCollider = collider;
            }
        }

        // Nothing in the way (or the player somehow has no collider).
        if (nearestCollider == null) return true;

        return IsPlayerCollider(nearestCollider);
    }

    private void AimAtPlayer(Vector3 aimPoint)
    {
        FacePoint(aimPoint);
    }

    private void FacePoint(Vector3 point)
    {
        FaceDirection(point - transform.position);
    }

    private void FaceVelocityOr(Vector3 fallbackDirection)
    {
        if (AgentOnNavMesh && agent.velocity.sqrMagnitude > 0.04f)
            FaceDirection(agent.velocity);
        else
            FaceDirection(fallbackDirection);
    }

    private void FaceDirection(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0004f) return;

        Quaternion target = Quaternion.LookRotation(direction.normalized, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, target,
            1f - Mathf.Exp(-Mathf.Max(0.1f, turnSpeed) * Time.deltaTime));
    }

    private void Shoot(Vector3 aimPoint)
    {
        if (enemyProjectilePrefab == null) return;

        Vector3 origin = firePoint != null
            ? firePoint.position
            : transform.position + Vector3.up * eyeHeight + transform.forward * 0.35f;

        Vector3 direction = aimPoint - origin;
        if (direction.sqrMagnitude < 0.0001f) return;
        direction.Normalize();

        Quaternion rotation = Quaternion.LookRotation(direction, Vector3.up);
        GameObject bullet = Instantiate(enemyProjectilePrefab, origin, rotation);

        Rigidbody rb = bullet.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
            rb.AddForce(direction * projectileForce, ForceMode.Impulse);
        }
    }

    public void TakeDamage(int damageAmount)
    {
        if (damageAmount <= 0) return;

        health -= damageAmount;
        bool lethal = health <= 0;
        PlayHitSound(lethal);

        // Getting hit pulls the enemy into combat even if the player shot from
        // outside its normal chase range.
        if (!lethal)
        {
            provokedUntil = Time.time + Mathf.Max(0.5f, provokedDuration);
            EnsurePlayer();
            return;
        }

        PlayerExperience.AddKillExp(expReward);
        Destroy(gameObject);
    }

    private void PlayHitSound(bool lethal)
    {
        if (hitSound == null) return;

        // On a killing blow the enemy object is destroyed immediately, so play
        // the clip at its position to let it finish.
        if (lethal)
        {
            AudioSource.PlayClipAtPoint(hitSound, transform.position, hitVolume);
            return;
        }

        if (hitAudio == null)
        {
            hitAudio = GetComponent<AudioSource>();
            if (hitAudio == null) hitAudio = gameObject.AddComponent<AudioSource>();
        }

        hitAudio.playOnAwake = false;
        hitAudio.spatialBlend = 1f;
        hitAudio.PlayOneShot(hitSound, hitVolume);
    }

    private Vector3 PickWanderPoint()
    {
        Vector3 origin = transform.position;

        // Try a few times to find a reachable point at a useful distance so
        // the enemy actually walks somewhere instead of shuffling in place.
        for (int attempt = 0; attempt < 6; attempt++)
        {
            Vector2 offset = Random.insideUnitCircle * Mathf.Max(0.5f, wanderRadius);
            Vector3 candidate = origin + new Vector3(offset.x, 0f, offset.y);

            NavMeshHit hit;
            if (NavMesh.SamplePosition(candidate, out hit, 2.5f, NavMesh.AllAreas) &&
                (hit.position - origin).sqrMagnitude > 2.25f)
            {
                return hit.position;
            }
        }

        Vector3 fallback = Random.insideUnitSphere * wanderRadius + origin;
        NavMeshHit fallbackHit;
        if (NavMesh.SamplePosition(fallback, out fallbackHit, wanderRadius, NavMesh.AllAreas))
            return fallbackHit.position;

        return origin;
    }
}
