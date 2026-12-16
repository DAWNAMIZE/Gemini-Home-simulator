using UnityEngine;

/// <summary>
/// Tree that can be chopped down while the player holds <c>Ax_01</c> nearby.
/// It mirrors the hammer/window loop: as soon as the axe is held within
/// <see cref="interactionRange"/> the axe starts swinging on its own, once every
/// <see cref="swingInterval"/> seconds. After <see cref="requiredSwings"/>
/// swings the tree is destroyed and <see cref="woodCount"/> Fire-wood bundles
/// appear at the canopy and fall to the ground as normal wood pickups.
/// </summary>
[DisallowMultipleComponent]
public class ChoppableTree : MonoBehaviour
{
    [Header("Tree")]
    [Tooltip("Name used in feedback messages.")]
    public string treeName = "Birch";

    [Header("Chopping")]
    [Tooltip("How close the player must stand while holding the axe.")]
    public float interactionRange = 3.2f;
    [Tooltip("Axe swings needed before the tree falls.")]
    public int requiredSwings = 5;
    [Tooltip("Seconds after entering range before the first swing starts.")]
    public float firstSwingDelay = 0.35f;
    [Tooltip("Seconds between swings. Matches the full axe swing cycle.")]
    public float swingInterval = 0.9f;
    [Tooltip("Peak wobble of the trunk after each non-final hit, in degrees.")]
    public float hitWobbleAngle = 1.8f;
    [Tooltip("Seconds the trunk wobble lasts after a hit.")]
    public float hitWobbleDuration = 0.28f;

    [Header("Drops")]
    [Tooltip("Wood prefab dropped when the tree falls. Defaults to Fire-wood.")]
    public GameObject woodPrefab;
    [Tooltip("Resources fallback used when woodPrefab is not assigned.")]
    public string woodResourceName = "Fire-wood";
    [Tooltip("How many Fire-wood bundles appear when the tree falls.")]
    public int woodCount = 2;
    [Tooltip("Height above the tree base where the firewood appears.")]
    public float dropHeight = 2.6f;
    [Tooltip("Maximum horizontal scatter around the trunk.")]
    public float dropSpread = 0.35f;

    private Collider trunkCollider;
    private Vector3 basePosition;
    private Quaternion originalLocalRotation;

    private int swingsDone;
    private float timeInRange;
    private float nextSwingTimer;
    private float wobbleTimer;
    private bool chopping;
    private bool felled;

    /// <summary>Number of axe swings landed on this tree so far.</summary>
    public int SwingsDone => swingsDone;

    /// <summary>Swings still needed before the tree falls.</summary>
    public int SwingsRemaining => Mathf.Max(0, requiredSwings - swingsDone);

    /// <summary>True while the player is in range with the axe and the tree is alive.</summary>
    public bool IsBeingChopped => chopping;

    /// <summary>True once the tree has been felled.</summary>
    public bool IsFelled => felled;

    void Awake()
    {
        originalLocalRotation = transform.localRotation;
        CacheBasePosition();
    }

    void Update()
    {
        UpdateWobble();

        if (felled) return;

        PlayerInventory inventory = PlayerInventory.instance;
        bool canChop = inventory != null && HasAxe(inventory) && IsPlayerInRange(inventory);

        if (!canChop)
        {
            chopping = false;
            timeInRange = 0f;
            nextSwingTimer = 0f;
            return;
        }

        if (!chopping)
        {
            chopping = true;
            timeInRange = 0f;
            nextSwingTimer = 0f;
        }

        timeInRange += Time.deltaTime;
        if (timeInRange < Mathf.Max(0f, firstSwingDelay)) return;

        nextSwingTimer -= Time.deltaTime;
        if (nextSwingTimer > 0f) return;

        DoSwing(inventory);
    }

    // ------------------------------------------------------------------
    // AXE CHECKS
    // ------------------------------------------------------------------

    /// <summary>True when the held object is an axe (for example Ax_01).</summary>
    public static bool IsAxe(GameObject held)
    {
        if (held == null) return false;

        string name = held.name;
        WeaponInstance weapon = held.GetComponent<WeaponInstance>();
        if (weapon != null && !string.IsNullOrEmpty(weapon.weaponName))
            name = weapon.weaponName;

        if (string.IsNullOrEmpty(name)) return false;

        return name.StartsWith("ax", System.StringComparison.OrdinalIgnoreCase) ||
               name.IndexOf("axe", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool HasAxe(PlayerInventory inventory)
    {
        return inventory != null && IsAxe(inventory.currentlyHeldModel);
    }

    private bool IsPlayerInRange(PlayerInventory inventory)
    {
        Vector3 delta = inventory.transform.position - basePosition;
        delta.y = 0f;
        float range = Mathf.Max(0.5f, interactionRange);
        return delta.sqrMagnitude <= range * range;
    }

    private void CacheBasePosition()
    {
        if (trunkCollider == null) trunkCollider = GetComponentInChildren<Collider>();

        // The trunk collider sits on the visible trunk, which can be offset a
        // little from the prefab root. Use its horizontal centre for range and
        // drops but keep the root height so wood always spawns above the ground.
        if (trunkCollider != null)
        {
            Vector3 center = trunkCollider.bounds.center;
            basePosition = new Vector3(center.x, transform.position.y, center.z);
        }
        else
        {
            basePosition = transform.position;
        }
    }

    // ------------------------------------------------------------------
    // CHOPPING
    // ------------------------------------------------------------------

    private void DoSwing(PlayerInventory inventory)
    {
        GameObject held = inventory != null ? inventory.currentlyHeldModel : null;
        WeaponInstance weapon = held != null ? held.GetComponent<WeaponInstance>() : null;
        if (weapon != null) weapon.PlayTreeChopSwing();

        swingsDone++;
        nextSwingTimer = Mathf.Max(0.05f, swingInterval);

        if (swingsDone >= Mathf.Max(1, requiredSwings))
            FellTree();
        else
            StartWobble();
    }

    private void FellTree()
    {
        if (felled) return;

        felled = true;
        chopping = false;
        wobbleTimer = 0f;

        Vector3 dropOrigin = new Vector3(basePosition.x, transform.position.y, basePosition.z);
        int count = Mathf.Max(0, woodCount);

        // Disable the tree first so its trunk collider is gone before the wood
        // starts falling and the logs land on the ground instead of the trunk.
        gameObject.SetActive(false);

        if (count > 0) SpawnWood(dropOrigin, count);

        ToastUI.Show(count > 0
            ? treeName + " felled - " + count + " Fire-wood dropped."
            : treeName + " felled.");

        Destroy(gameObject);
    }

    private void SpawnWood(Vector3 origin, int count)
    {
        GameObject prefab = ResolveWoodPrefab();
        if (prefab == null)
        {
            Debug.LogWarning("ChoppableTree: no wood prefab assigned to " + name + ".");
            return;
        }

        float startAngle = Random.Range(0f, 360f);
        float spread = Mathf.Max(0.05f, dropSpread);

        for (int i = 0; i < count; i++)
        {
            float angle = (startAngle + i * (360f / count) + Random.Range(-18f, 18f)) * Mathf.Deg2Rad;
            float radius = Random.Range(0.08f, spread);

            Vector3 position = origin + Vector3.up * Mathf.Max(0.5f, dropHeight) +
                               new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;

            // Tip the bundle over so it tumbles down instead of dropping flat.
            Quaternion rotation = Quaternion.Euler(
                Random.Range(55f, 125f),
                startAngle + i * 90f + Random.Range(-25f, 25f),
                Random.Range(-35f, 35f));

            GameObject log = Instantiate(prefab, position, rotation);
            log.name = "Fire-wood";

            Rigidbody body = log.GetComponent<Rigidbody>();
            if (body == null) body = log.AddComponent<Rigidbody>();

            body.mass = 2.5f;
            body.useGravity = true;
            body.isKinematic = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            Vector3 velocity = new Vector3(
                Random.Range(-0.45f, 0.45f),
                Random.Range(0.1f, 0.35f),
                Random.Range(-0.45f, 0.45f));

#if UNITY_6000_0_OR_NEWER
            body.linearVelocity = velocity;
#else
            body.velocity = velocity;
#endif
            body.angularVelocity = Random.insideUnitSphere * 2.2f;
        }
    }

    private GameObject ResolveWoodPrefab()
    {
        if (woodPrefab != null) return woodPrefab;

        if (!string.IsNullOrEmpty(woodResourceName))
            woodPrefab = Resources.Load<GameObject>(woodResourceName);

        return woodPrefab;
    }

    // ------------------------------------------------------------------
    // HIT FEEDBACK
    // ------------------------------------------------------------------

    private void StartWobble()
    {
        if (hitWobbleDuration <= 0.001f || hitWobbleAngle <= 0.001f) return;
        wobbleTimer = hitWobbleDuration;
    }

    private void UpdateWobble()
    {
        if (wobbleTimer <= 0f) return;

        wobbleTimer -= Time.deltaTime;
        if (wobbleTimer <= 0f)
        {
            wobbleTimer = 0f;
            transform.localRotation = originalLocalRotation;
            return;
        }

        float elapsed = hitWobbleDuration - wobbleTimer;
        float decay = wobbleTimer / hitWobbleDuration;
        float amplitude = hitWobbleAngle * decay;

        float sway = Mathf.Sin(elapsed * 46f) * amplitude;
        float nod = Mathf.Sin(elapsed * 37f + 0.6f) * amplitude * 0.55f;

        transform.localRotation = originalLocalRotation * Quaternion.Euler(nod, 0f, sway);
    }
}
