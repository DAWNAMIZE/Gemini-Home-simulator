using System;
using UnityEngine;
using UnityEngine.AI;

public enum CustomerState
{
    Entering,
    Seating,
    WaitingForFood,
    Eating,
    Leaving,
    Gone
}

/// <summary>
/// A single restaurant customer. The manager spawns it at the spawn point, it
/// walks to Customer-Seat-01, shows its order, waits for the correct dish,
/// eats, pays and then walks back out of the restaurant.
/// </summary>
public class CustomerAI : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 3.2f;
    public float leaveSpeed = 4.2f;
    public float turnSpeed = 8f;
    public float groundProbeHeight = 4f;
    public float groundProbeDistance = 14f;
    public float maxStepUp = 0.85f;
    public float verticalFollowSpeed = 6f;

    [Header("Ground Detection")]
    [Tooltip("Layers treated as walkable ground. Leave empty to prefer the project's 'Ground' layer, then fall back to any collider.")]
    public LayerMask groundLayers;

    [Header("Door Access")]
    [Tooltip("How close the customer must stand to the doorway before waiting for it to open.")]
    public float doorApproachDistance = 0.7f;
    [Tooltip("How close the customer must get to the far side of an open doorway before continuing.")]
    public float doorPassDistance = 0.8f;

    [Header("Order")]
    public string requestedDish = "";
    public float eatDuration = 9f;
    public int payment = 25;

    [Header("Audio")]
    [Tooltip("Sound played when the customer talks / places their order at the seat.")]
    public AudioClip talkSound;
    [Tooltip("Optional AudioSource. One is added automatically when left empty.")]
    public AudioSource talkAudio;
    [Range(0f, 1f)] public float talkVolume = 1f;

    [Header("References")]
    public Transform seat;
    public Transform exitPoint;
    public CustomerTray tray;

    [Header("NavMesh")]
    [Tooltip("How far off the direct walking line the agent may look for a reachable NavMesh hand-off point.")]
    public float navMeshSearchDistance = 4f;
    public float navArriveDistance = 0.45f;

    public CustomerState State { get; private set; } = CustomerState.Entering;
    public bool IsEating => State == CustomerState.Eating;

    public event Action<CustomerAI> Finished;

    private CustomerOrderBubble bubble;
    private CapsuleCollider bodyCollider;
    private float capsuleHalfHeight = 1f;
    private Vector3 seatedPosition;
    private Quaternion seatedRotation;
    private float groundY;
    private bool hasGroundY;
    private Vector3 seatingStart;
    private float seatingTimer;
    private float eatTimer;
    private FoodDish eatingDish;
    private float leaveTimer;
    private float enteringTimer;
    private bool initialized;
    private bool finished;

    private NavMeshAgent agent;
    private bool navReady;
    private bool usingAgent;
    private Vector3 navSeatPoint;
    private Vector3 navEntryPoint;
    private int preferredGroundMask;
    private int wallMask;

    private Door entryDoor;
    private bool doorCleared;
    private Vector3 doorApproachPoint;
    private Vector3 doorExitPoint;

    void Awake()
    {
        bodyCollider = GetComponent<CapsuleCollider>();
        if (bodyCollider != null)
            capsuleHalfHeight = Mathf.Max(0.2f, bodyCollider.bounds.extents.y);

        if (capsuleHalfHeight <= 0.21f)
            capsuleHalfHeight = 1f;

        ResolveGroundLayers();
        EnsureAgent();
    }

    private void ResolveGroundLayers()
    {
        if (groundLayers.value != 0)
        {
            preferredGroundMask = groundLayers.value;
            return;
        }

        int groundLayer = LayerMask.NameToLayer("Ground");
        preferredGroundMask = groundLayer >= 0 ? 1 << groundLayer : 0;

        int wallLayer = LayerMask.NameToLayer("Wall");
        wallMask = wallLayer >= 0 ? 1 << wallLayer : 0;
    }

    void OnDestroy()
    {
        if (tray != null)
            tray.ClearCustomer(this);

        if (!finished)
        {
            finished = true;
            Finished?.Invoke(this);
        }
    }

    public void Initialize(Transform seatPoint, Transform exit, CustomerTray customerTray,
        string dishName, Vector3 spawnPosition)
    {
        seat = seatPoint;
        exitPoint = exit;
        tray = customerTray;
        requestedDish = dishName;

        if (bodyCollider == null) bodyCollider = GetComponent<CapsuleCollider>();
        if (bodyCollider != null)
            capsuleHalfHeight = Mathf.Max(0.2f, bodyCollider.bounds.extents.y);
        if (capsuleHalfHeight <= 0.21f) capsuleHalfHeight = 1f;

        ResolveGroundLayers();

        Vector3 start = GroundedCenter(spawnPosition, spawnPosition.y + capsuleHalfHeight);
        transform.position = start;
        hasGroundY = TryGetGroundY(start, out groundY);

        if (seat != null)
            transform.rotation = FlatLookRotation(seat.position - start);

        seatedPosition = CalculateSeatedPosition();
        seatedRotation = CalculateSeatedRotation();

        PrepareNavMesh(start);
        PrepareDoorAccess(start);

        if (bubble == null) bubble = CustomerOrderBubble.Attach(transform);
        if (bubble != null) bubble.ShowOrder(requestedDish);

        if (tray != null) tray.AssignCustomer(this);

        State = CustomerState.Entering;
        enteringTimer = 0f;
        initialized = true;

        Debug.Log("CustomerAI: spawned at " + start + ", wants " + requestedDish +
                  (navReady ? ", NavMesh hand-off at " + navEntryPoint : ", no NavMesh") + ".");
    }

    void Update()
    {
        if (!initialized || State == CustomerState.Gone) return;

        switch (State)
        {
            case CustomerState.Entering:
                UpdateEntering();
                break;

            case CustomerState.Seating:
                UpdateSeating();
                break;

            case CustomerState.WaitingForFood:
                UpdateWaiting();
                break;

            case CustomerState.Eating:
                UpdateEating();
                break;

            case CustomerState.Leaving:
                UpdateLeaving();
                break;
        }
    }

    // ------------------------------------------------------------------
    // STATES
    // ------------------------------------------------------------------

    private void UpdateEntering()
    {
        if (seat == null)
        {
            BeginSeating();
            return;
        }

        enteringTimer += Time.deltaTime;

        // The entrance door owns the movement until the customer is through
        // it. A closed door means waiting outside, not clipping through the
        // fence.
        if (UpdateDoorTransit(moveSpeed)) return;

        if (navReady)
        {
            if (usingAgent)
            {
                if (agent == null || !agent.enabled || !agent.isOnNavMesh)
                {
                    usingAgent = false;
                }
                else if (!agent.pathPending)
                {
                    if (agent.pathStatus == NavMeshPathStatus.PathInvalid ||
                        enteringTimer >= 45f)
                    {
                        StopAgent();
                        navReady = false;
                    }
                    else if (HorizontalDistance(transform.position, navSeatPoint) <= 0.6f)
                    {
                        StopAgent();
                        BeginSeating();
                        return;
                    }
                }

                if (usingAgent) return; // The agent drives the transform.
            }

            // The street outside the restaurant is a separate NavMesh island
            // from the raised restaurant floor, so the customer walks the last
            // outdoor stretch on foot and then hands over to the agent.
            if (HorizontalDistance(transform.position, navEntryPoint) <= 1.15f)
            {
                BeginAgentApproach();
                return;
            }

            MoveTowards(navEntryPoint, moveSpeed);
            return;
        }

        Vector3 target = new Vector3(navSeatPoint.x, transform.position.y, navSeatPoint.z);

        if (HorizontalDistance(transform.position, target) <= 0.6f)
        {
            BeginSeating();
            return;
        }

        MoveTowards(target, moveSpeed);
    }

    /// <summary>
    /// Hands the remaining walk to the chair over to the NavMeshAgent. If the
    /// agent cannot be placed on the mesh the customer keeps the manual path.
    /// </summary>
    private void BeginAgentApproach()
    {
        if (!navReady || agent == null)
        {
            navReady = false;
            return;
        }

        Vector3 warp = new Vector3(transform.position.x, navEntryPoint.y, transform.position.z);
        if (!TryWarpAgent(warp) && !TryWarpAgent(navEntryPoint))
        {
            usingAgent = false;
            navReady = false;
            return;
        }

        agent.isStopped = false;
        agent.speed = Mathf.Max(0.2f, moveSpeed);
        agent.SetDestination(navSeatPoint);

        usingAgent = true;
        enteringTimer = 0f;
    }

    private void BeginSeating()
    {
        StopAgent();

        State = CustomerState.Seating;
        seatingTimer = 0f;
        seatingStart = transform.position;

        // The customer walks right up to the seat, then settles onto it.
        // Keeping the visual root slightly above the seat top reads as sitting.
        seatedPosition = CalculateSeatedPosition();
        seatedRotation = CalculateSeatedRotation();

        Debug.Log("CustomerAI: seating at " +
                  (seat != null ? seat.name : "<none>") +
                  ", navSeatPoint " + navSeatPoint +
                  ", seatedPosition " + seatedPosition + ".");
    }

    private void UpdateSeating()
    {
        seatingTimer += Time.deltaTime;
        float t = Mathf.Clamp01(seatingTimer / 0.6f);
        float smooth = t * t * (3f - 2f * t);

        transform.position = Vector3.Lerp(seatingStart, seatedPosition, smooth);
        transform.rotation = Quaternion.Slerp(transform.rotation, seatedRotation,
            Mathf.Clamp01(Time.deltaTime * turnSpeed));

        if (t >= 1f)
        {
            transform.position = seatedPosition;
            transform.rotation = seatedRotation;
            State = CustomerState.WaitingForFood;

            if (bubble != null) bubble.ShowOrder(requestedDish);
            PlayTalkSound();
        }
    }

    private void PlayTalkSound()
    {
        if (talkSound == null) return;

        if (talkAudio == null)
        {
            talkAudio = GetComponent<AudioSource>();
            if (talkAudio == null) talkAudio = gameObject.AddComponent<AudioSource>();
        }

        talkAudio.playOnAwake = false;
        talkAudio.spatialBlend = 1f;
        talkAudio.minDistance = 2f;
        talkAudio.maxDistance = 25f;
        talkAudio.PlayOneShot(talkSound, talkVolume);
    }

    private void UpdateWaiting()
    {
        if (tray != null && tray.currentFood != null &&
            DishMatches(tray.currentFood) && State == CustomerState.WaitingForFood)
        {
            BeginEating(tray.currentFood);
        }
    }

    private void UpdateEating()
    {
        if (eatingDish == null)
        {
            State = CustomerState.WaitingForFood;
            if (bubble != null) bubble.ShowOrder(requestedDish);
            return;
        }

        eatTimer += Time.deltaTime;
        float progress = Mathf.Clamp01(eatTimer / Mathf.Max(0.5f, eatDuration));
        if (bubble != null) bubble.ShowEating(progress);

        if (eatTimer >= Mathf.Max(0.5f, eatDuration))
            FinishEating();
    }

    private void UpdateLeaving()
    {
        leaveTimer += Time.deltaTime;

        // The same doorway gates the way out: if the player closed it while
        // the customer was eating, the customer waits inside instead of
        // walking through the fence.
        if (UpdateDoorTransit(leaveSpeed)) return;

        if (usingAgent)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh)
            {
                usingAgent = false;
            }
            else if (!agent.pathPending &&
                     (agent.remainingDistance <= navArriveDistance + 0.25f ||
                      agent.pathStatus != NavMeshPathStatus.PathComplete ||
                      leaveTimer >= 30f))
            {
                StopAgent();
            }
            else
            {
                return; // The agent walks the customer back toward the entry.
            }
        }

        if (exitPoint != null)
        {
            Vector3 target = new Vector3(exitPoint.position.x, transform.position.y,
                exitPoint.position.z);

            if (HorizontalDistance(transform.position, target) <= 0.8f ||
                leaveTimer >= 70f)
            {
                FinishAndDestroy();
                return;
            }

            MoveTowards(target, leaveSpeed);
        }
        else
        {
            if (seat == null || leaveTimer >= 70f)
            {
                FinishAndDestroy();
                return;
            }

            Vector3 away = transform.position - seat.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -transform.forward;
            away.Normalize();

            Vector3 target = transform.position + away * 30f;
            if (Vector3.Distance(transform.position, seat.position) >= 35f)
            {
                FinishAndDestroy();
                return;
            }

            MoveTowards(target, leaveSpeed);
        }
    }

    // ------------------------------------------------------------------
    // ORDER / EATING
    // ------------------------------------------------------------------

    public bool AcceptsDish(FoodDish dish)
    {
        return dish != null && DishMatches(dish);
    }

    public void OnDishPlaced(FoodDish dish)
    {
        if (State != CustomerState.WaitingForFood || dish == null) return;

        if (!DishMatches(dish))
        {
            ToastUI.Show("The customer ordered " + requestedDish + ", not " + dish.dishName + ".");
            if (bubble != null) bubble.ShowOrder(requestedDish);
            return;
        }

        BeginEating(dish);
    }

    private bool DishMatches(FoodDish dish)
    {
        if (dish == null) return false;

        return string.Equals(dish.dishName, requestedDish,
            StringComparison.OrdinalIgnoreCase);
    }

    private void BeginEating(FoodDish dish)
    {
        if (State != CustomerState.WaitingForFood) return;

        State = CustomerState.Eating;
        eatingDish = dish;
        eatTimer = 0f;

        if (bubble != null) bubble.ShowEating(0f);
        Debug.Log("CustomerAI: eating " + requestedDish + ".");
    }

    private void FinishEating()
    {
        int paid = Mathf.Max(0, payment);

        if (tray != null) tray.ClearCustomer(this);

        if (eatingDish != null)
        {
            eatingDish.ConsumeByCustomer();
            eatingDish = null;
        }

        MoneyManager.GetOrCreate().AddMoney(paid);
        PlayerExperience.AddFoodSaleExp(paid);

        if (bubble != null) bubble.ShowPaid(paid);

        ToastUI.Show("Customer paid $" + paid + ".");

        // Stand up before walking back to the exit. When the chair sits on the
        // NavMesh, hand the return trip to the agent so it follows the baked
        // walkways instead of sliding through furniture.
        bool agentLeaving = false;

        if (entryDoor != null)
        {
            // Keep the customer on foot so it can wait at the doorway if the
            // door was closed again while it was eating.
            StopAgent();
            doorCleared = false;
            doorApproachPoint = entryDoor.GetApproachPoint(transform.position);
            doorExitPoint = entryDoor.GetExitPoint(transform.position);
        }
        else if (navReady && agent != null && TryWarpAgent(navSeatPoint))
        {
            agent.isStopped = false;
            agent.speed = Mathf.Max(0.2f, leaveSpeed);
            agent.SetDestination(navEntryPoint);
            usingAgent = true;
            agentLeaving = true;
        }

        if (!agentLeaving)
        {
            if (TryGetGroundY(transform.position, out groundY))
            {
                hasGroundY = true;
                transform.position = new Vector3(transform.position.x,
                    groundY + capsuleHalfHeight, transform.position.z);
            }

            usingAgent = false;
        }

        State = CustomerState.Leaving;
        leaveTimer = 0f;
    }

    private void FinishAndDestroy()
    {
        if (finished) return;

        State = CustomerState.Gone;
        finished = true;
        Finished?.Invoke(this);
        Destroy(gameObject);
    }

    // ------------------------------------------------------------------
    // MOVEMENT
    // ------------------------------------------------------------------

    private void MoveTowards(Vector3 target, float speed)
    {
        Vector3 flatTarget = new Vector3(target.x, transform.position.y, target.z);
        Vector3 next = Vector3.MoveTowards(transform.position, flatTarget,
            Mathf.Max(0.1f, speed) * Time.deltaTime);

        if (TryGetGroundY(next, out float foundGround))
        {
            groundY = foundGround;
            hasGroundY = true;

            float desiredY = groundY + capsuleHalfHeight;
            next.y = Mathf.MoveTowards(transform.position.y, desiredY,
                verticalFollowSpeed * Time.deltaTime);
        }

        transform.position = next;

        FaceTowards(target);
    }

    private void FaceTowards(Vector3 target)
    {
        Vector3 direction = target - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.0001f)
        {
            Quaternion look = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, look,
                Mathf.Clamp01(Time.deltaTime * turnSpeed));
        }
    }

    // ------------------------------------------------------------------
    // NAVMESH
    // ------------------------------------------------------------------

    private NavMeshAgent EnsureAgent()
    {
        if (agent == null) agent = GetComponent<NavMeshAgent>();
        if (agent == null) agent = gameObject.AddComponent<NavMeshAgent>();

        float height = Mathf.Max(1f, capsuleHalfHeight * 2f);

        agent.radius = Mathf.Clamp(capsuleHalfHeight * 0.22f, 0.22f, 0.45f);
        agent.height = height;
        // The customer root is the center of its capsule, not its feet.
        // NavMeshAgent applies baseOffset in the scaled local space, so lift
        // it by half the capsule measured against the prefab's vertical scale.
        // This keeps the feet on the NavMesh instead of sinking through it.
        float verticalScale = Mathf.Abs(transform.lossyScale.y);
        agent.baseOffset = capsuleHalfHeight / Mathf.Max(0.0001f, verticalScale);
        agent.speed = Mathf.Max(0.2f, moveSpeed);
        agent.angularSpeed = 520f;
        agent.acceleration = 24f;
        agent.stoppingDistance = 0.3f;
        agent.autoBraking = true;
        agent.autoRepath = true;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;

        // Keep the agent dormant while the customer walks on foot. An enabled
        // agent clamps its transform to the NavMesh and would pin the customer
        // to the edge of the street island before the hand-off point.
        agent.enabled = false;
        return agent;
    }

    /// <summary>
    /// Finds the nearest point on a complete NavMesh path to the chair. The
    /// customer walks there on foot, then the NavMeshAgent takes over. This
    /// keeps working even when the outside street and the restaurant floor are
    /// separate NavMesh islands.
    /// </summary>
    private void PrepareNavMesh(Vector3 start)
    {
        navReady = false;
        usingAgent = false;

        if (seat == null) return;

        // Fallback for scenes without a NavMesh under the chair: walk to the
        // seat pad itself. The collider is not needed.
        navSeatPoint = seat.position;

        agent = EnsureAgent();
        if (agent == null) return;

        NavMeshHit seatHit;
        // Sample just below the chair rather than from its pivot. Overhangs
        // (the restaurant awning) are directly above the seat and win the
        // nearest-point search otherwise, which makes customers walk on the
        // roof instead of the restaurant floor.
        Vector3 seatProbe = seat.position + Vector3.down * 0.5f;
        if (!NavMesh.SamplePosition(seatProbe, out seatHit, 2.5f, NavMesh.AllAreas))
            return;

        // Only accept a point close to the chair on roughly the same level.
        // This rejects matches across the room, on the roof, or on another
        // floor of the house.
        if (HorizontalDistance(seatHit.position, seat.position) > 1.5f)
            return;
        if (Mathf.Abs(seatHit.position.y - seat.position.y) > 2f)
            return;

        navSeatPoint = seatHit.position;

        Vector3 seatTarget = new Vector3(seat.position.x, navSeatPoint.y, seat.position.z);
        Vector3 direction = seatTarget - start;
        direction.y = 0f;
        Vector3 side = Vector3.Cross(Vector3.up, direction.normalized);

        bool found = false;
        Vector3 bestEntry = start;

        // Prefer the earliest point along the walked line that can already
        // reach the chair. Offsets catch cases where the straight line clips a
        // wall while a nearby lane is clear.
        for (float t = 0.05f; t <= 1.001f; t += 0.04f)
        {
            Vector3 probe = Vector3.Lerp(start, seatTarget, t);

            for (int s = 0; s < 5; s++)
            {
                Vector3 candidate = probe;
                if (s == 1) candidate += side * navMeshSearchDistance;
                if (s == 2) candidate -= side * navMeshSearchDistance;
                if (s == 3) candidate += side * (navMeshSearchDistance * 0.5f);
                if (s == 4) candidate -= side * (navMeshSearchDistance * 0.5f);

                NavMeshHit hit;
                if (!NavMesh.SamplePosition(candidate, out hit, 4f, NavMesh.AllAreas))
                    continue;

                if (Mathf.Abs(hit.position.y - navSeatPoint.y) > 2.6f)
                    continue;

                NavMeshPath path = new NavMeshPath();
                if (!NavMesh.CalculatePath(hit.position, navSeatPoint,
                        NavMesh.AllAreas, path))
                    continue;
                if (path.status != NavMeshPathStatus.PathComplete) continue;

                bestEntry = hit.position;
                found = true;
                break;
            }

            if (found) break;
        }

        if (!found) return;

        navEntryPoint = bestEntry;
        navReady = true;

        // Already standing on the connected island: hand over immediately.
        if (HorizontalDistance(transform.position, navEntryPoint) <= 1.15f)
            BeginAgentApproach();
    }

    /// <summary>
    /// Finds the doorway that separates the customer from its seat. The
    /// customer walks to the near side on foot and waits there until the door
    /// is passable, then crosses to the far side.
    /// </summary>
    private void PrepareDoorAccess(Vector3 start)
    {
        entryDoor = null;
        doorCleared = false;

        if (seat == null) return;

        entryDoor = Door.FindDoorBetween(start, seat.position);
        if (entryDoor == null) return;

        doorApproachPoint = entryDoor.GetApproachPoint(start);
        doorExitPoint = entryDoor.GetExitPoint(start);

        // Keep the doorway's NavMesh link in sync with the door state. It is
        // inactive while the door is closed, so agent paths cannot sneak
        // through the fence.
        entryDoor.EnsureNavLink(agent != null ? agent.agentTypeID : 0);
    }

    /// <summary>
    /// Walks the customer to the door, waits outside while it is closed, and
    /// crosses once it is passable. Returns true while the doorway is still
    /// controlling movement.
    /// </summary>
    private bool UpdateDoorTransit(float speed)
    {
        if (entryDoor == null || doorCleared) return false;

        Vector3 here = transform.position;

        if (entryDoor.Separates(here, doorApproachPoint) ||
            HorizontalDistance(here, doorExitPoint) <= doorPassDistance)
        {
            doorCleared = true;
            return false;
        }

        if (!entryDoor.IsPassable)
        {
            if (HorizontalDistance(here, doorApproachPoint) > doorApproachDistance)
                MoveTowards(doorApproachPoint, speed);
            else
                FaceTowards(entryDoor.Center);

            return true;
        }

        MoveTowards(doorExitPoint, speed);
        return true;
    }

    private bool TryWarpAgent(Vector3 point)
    {
        if (agent == null) return false;

        NavMeshHit hit;
        if (!NavMesh.SamplePosition(point, out hit, 3f, NavMesh.AllAreas)) return false;

        agent.enabled = true;
        agent.isStopped = false;

        if (!agent.Warp(hit.position))
        {
            agent.enabled = false;
            return false;
        }

        return agent.isOnNavMesh;
    }

    private void StopAgent()
    {
        usingAgent = false;

        if (agent == null) return;

        if (agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }

        agent.enabled = false;
    }

    private Vector3 CalculateSeatedPosition()
    {
        if (seat == null) return transform.position;
        return seat.position + Vector3.up * 0.15f;
    }

    private Quaternion CalculateSeatedRotation()
    {
        if (tray != null)
        {
            Vector3 direction = tray.transform.position - seatedPosition;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
                return Quaternion.LookRotation(direction.normalized, Vector3.up);
        }

        if (seat != null)
        {
            Vector3 direction = seat.forward;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
                return Quaternion.LookRotation(direction.normalized, Vector3.up);
        }

        return transform.rotation;
    }

    private Vector3 GroundedCenter(Vector3 position, float fallbackY)
    {
        if (TryGetGroundY(position, out float foundGround))
            return new Vector3(position.x, foundGround + capsuleHalfHeight, position.z);

        return new Vector3(position.x, fallbackY, position.z);
    }

    /// <summary>
    /// Finds the walkable surface below the customer. Hits on the Ground layer
    /// are always used, even when they sit above a normal step, so a raised
    /// restaurant floor/ramp is never ignored in favour of the dirt below it.
    /// Other props (table tops, the seat block) still respect the step limit.
    /// </summary>
    private bool TryGetGroundY(Vector3 position, out float result)
    {
        float baseY = hasGroundY ? groundY : position.y;
        Vector3 origin = new Vector3(position.x, baseY + groundProbeHeight, position.z);

        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down,
            groundProbeDistance, ~0, QueryTriggerInteraction.Ignore);

        float bestGround = float.NegativeInfinity;
        float bestOther = float.NegativeInfinity;

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;
            if (hit.collider.transform.IsChildOf(transform)) continue;

            // Fence tops and door panels are vertical obstacles, never the
            // walking surface.
            if (wallMask != 0 &&
                (wallMask & (1 << hit.collider.gameObject.layer)) != 0)
                continue;
            if (hit.collider.GetComponentInParent<Door>() != null) continue;

            float hitY = hit.point.y;
            bool onGroundLayer = preferredGroundMask != 0 &&
                (preferredGroundMask & (1 << hit.collider.gameObject.layer)) != 0;

            if (onGroundLayer)
            {
                // A real walkable surface is always valid, even when it sits
                // above the normal step limit. Customers often start below a
                // raised restaurant floor, and rejecting that floor would make
                // them walk underneath it. Ignore walls and undersides so only
                // the top of a floor counts.
                if (hit.normal.y <= 0.1f) continue;

                if (hitY > bestGround) bestGround = hitY;
                continue;
            }

            // Props (rocks, tables, the seat) still obey the step limit so
            // they never lift the customer off the floor.
            if (hasGroundY && hitY > groundY + maxStepUp) continue;

            if (hitY > bestOther) bestOther = hitY;
        }

        // If the probe touched a real floor at all, use it instead of whatever
        // prop happened to sit closer. Only fall back to non-Ground hits when
        // there is no floor underneath.
        float chosen = bestGround > float.NegativeInfinity ? bestGround : bestOther;

        if (chosen == float.NegativeInfinity)
        {
            result = groundY;
            return hasGroundY;
        }

        result = chosen;
        return true;
    }

    private static Quaternion FlatLookRotation(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return Quaternion.identity;
        return Quaternion.LookRotation(direction.normalized, Vector3.up);
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
