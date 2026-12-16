using UnityEngine;

/// <summary>
/// Runtime wrapper added to every pickable weapon. Keeps the weapon's display
/// name, tells the HUD whether it is a pistol, and owns the shared pistol ammo
/// pool (15 rounds maximum).
/// </summary>
public class WeaponInstance : MonoBehaviour
{
    public const int PistolMaxAmmo = 15;

    /// <summary>Shared by all pistols so ammo survives switching weapons.</summary>
    public static int PistolAmmo = PistolMaxAmmo;

    [Header("Weapon")]
    public string weaponName = "Weapon";
    public bool isPistol;

    [Header("Pistol")]
    public Handgun handgun;

    [Header("Held Pose")]
    [Tooltip("Local position while parented to the player's HoldPosition.")]
    public Vector3 heldLocalPosition = Vector3.zero;
    [Tooltip("Local Euler angles while parented to the player's HoldPosition.")]
    public Vector3 heldLocalEuler = new Vector3(90f, 0f, 0f);
    [Tooltip("Multiplier on the weapon's original world size. 1 keeps it exactly the size it had on the floor.")]
    public Vector3 heldScaleMultiplier = Vector3.one;

    [Header("Grip / Handle")]
    [Tooltip("Optional grip transform. Auto-finds a child named 'Handle' on melee weapons.")]
    public Transform gripTransform;
    [Tooltip("Where the grip point should sit in the hand's local space.")]
    public Vector3 handGripOffset = new Vector3(0f, 0f, 0.04f);
    [Tooltip("Snap the handle/grip point into the hand instead of using heldLocalPosition.")]
    public bool alignGripToHand = true;

    [Header("Recoil Kick (Visual)")]
    [Tooltip("Local offset the weapon snaps back by when fired.")]
    public Vector3 fireKickOffset = new Vector3(0f, 0.015f, -0.09f);
    [Tooltip("How quickly the weapon settles back into the hand.")]
    public float fireKickRecovery = 16f;

    [Header("Window Repair Swing")]
    [Tooltip("Local Z rotation the hammer reaches while fixing a window barricade.")]
    public float repairSwingZ = -59.743f;
    [Tooltip("Seconds for the hammer to swing to the repair angle.")]
    public float repairSwingDuration = 0.35f;
    [Tooltip("Seconds the hammer holds at the repair angle.")]
    public float repairSwingHold = 0.15f;
    [Tooltip("Seconds for the hammer to settle back into its held pose.")]
    public float repairSwingReturn = 0.4f;

    [Header("Tree Chop Swing")]
    [Tooltip("Local X rotation the axe raises to before chopping.")]
    public float chopWindupX = 22f;
    [Tooltip("Local X rotation the axe reaches at the end of the chop.")]
    public float chopStrikeX = 128f;
    [Tooltip("Seconds for the axe to lift into the wind-up pose.")]
    public float chopWindupDuration = 0.2f;
    [Tooltip("Seconds for the axe to chop down.")]
    public float chopStrikeDuration = 0.11f;
    [Tooltip("Seconds the axe stays buried in the trunk after the chop.")]
    public float chopHoldDuration = 0.05f;
    [Tooltip("Seconds for the axe to settle back into its held pose.")]
    public float chopReturnDuration = 0.32f;

    private Vector3 originalLocalScale = Vector3.one;
    private Vector3 originalWorldScale = Vector3.one;
    private float originalWorldMaxDimension = 1f;
    private Quaternion originalLocalRotation = Quaternion.identity;
    private bool capturedOriginalPose;
    private Vector3 kickOffset;

    private bool repairSwingActive;
    private float repairSwingElapsed;

    private bool chopSwingActive;
    private float chopSwingElapsed;

    private Vector3 gripPointLocal;
    private bool gripResolved;
    private bool gripPointResolved;
    private Vector3 resolvedHeldLocalPosition;

    private static GameObject cachedBulletPrefab;

    public static WeaponInstance Attach(GameObject weapon)
    {
        if (weapon == null) return null;

        WeaponInstance instance = weapon.GetComponent<WeaponInstance>();
        if (instance == null) instance = weapon.AddComponent<WeaponInstance>();
        instance.Configure();
        return instance;
    }

    void Awake()
    {
        CaptureOriginalPose();
        Configure();
    }

    /// <summary>
    /// Remembers how the weapon sat in the world so dropping / unequipping can
    /// restore its size and rotation exactly.
    /// </summary>
    private void CaptureOriginalPose()
    {
        if (capturedOriginalPose) return;

        originalLocalScale = transform.localScale;
        originalWorldScale = transform.lossyScale;
        originalWorldMaxDimension = CalculateOriginalWorldMaxDimension();
        originalLocalRotation = transform.localRotation;
        capturedOriginalPose = true;

        ConfigureHeldPose();
    }

    /// <summary>
    /// Measures the model itself (not its transform scale) so the hold clamp
    /// can normalize very differently authored armory and scene weapons.
    /// </summary>
    private float CalculateOriginalWorldMaxDimension()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return Mathf.Max(Mathf.Abs(originalWorldScale.x),
                Mathf.Abs(originalWorldScale.y), Mathf.Abs(originalWorldScale.z));

        Matrix4x4 worldToRoot = transform.worldToLocalMatrix;
        Vector3 min = Vector3.positiveInfinity;
        Vector3 max = Vector3.negativeInfinity;
        bool hasBounds = false;

        foreach (Renderer renderer in renderers)
        {
            if (renderer == null) continue;

            Bounds local = renderer.localBounds;
            Matrix4x4 rendererToRoot = worldToRoot * renderer.transform.localToWorldMatrix;

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = local.center + new Vector3(
                    ((i & 1) == 0 ? -0.5f : 0.5f) * local.size.x,
                    ((i & 2) == 0 ? -0.5f : 0.5f) * local.size.y,
                    ((i & 4) == 0 ? -0.5f : 0.5f) * local.size.z);
                Vector3 rootPoint = rendererToRoot.MultiplyPoint3x4(corner);
                min = Vector3.Min(min, rootPoint);
                max = Vector3.Max(max, rootPoint);
                hasBounds = true;
            }
        }

        if (!hasBounds) return 1f;

        Vector3 rootSize = max - min;
        Vector3 worldSize = Vector3.Scale(rootSize, new Vector3(
            Mathf.Abs(originalWorldScale.x),
            Mathf.Abs(originalWorldScale.y),
            Mathf.Abs(originalWorldScale.z)));
        return Mathf.Max(worldSize.x, worldSize.y, worldSize.z);
    }

    /// <summary>
    /// Sensible defaults per weapon family. The meshes are modelled with their
    /// long axis on +Y, so a 90° X rotation points blades/hammers forward.
    /// </summary>
    private void ConfigureHeldPose()
    {
        string cleanName = gameObject.name.Replace("(Clone)", string.Empty).Trim();
        string lower = cleanName.ToLowerInvariant();

        if (lower.StartsWith("pistol"))
        {
            heldLocalPosition = new Vector3(0f, -0.02f, 0.08f);
            heldLocalEuler = new Vector3(0f, 0f, 0f);
            heldScaleMultiplier = Vector3.one;
        }
        else if (lower.StartsWith("sword"))
        {
            heldLocalPosition = new Vector3(0f, -0.05f, 0.12f);
            heldLocalEuler = new Vector3(82f, 0f, 0f);
            heldScaleMultiplier = Vector3.one;
        }
        else if (lower.StartsWith("hammer"))
        {
            // The held hammer rests with a slight roll so the head sits in
            // view; the window-repair swing animates this Z angle.
            heldLocalPosition = new Vector3(0f, 0f, 0.12f);
            heldLocalEuler = new Vector3(88f, 0f, -15f);
            heldScaleMultiplier = Vector3.one;
        }
        else if (lower.StartsWith("ax"))
        {
            heldLocalPosition = new Vector3(0f, -0.02f, 0.12f);
            heldLocalEuler = new Vector3(84f, 0f, 0f);
            heldScaleMultiplier = Vector3.one;
        }
        else if (lower.StartsWith("dagger"))
        {
            heldLocalPosition = new Vector3(0f, -0.02f, 0.1f);
            heldLocalEuler = new Vector3(85f, 0f, 0f);
            heldScaleMultiplier = Vector3.one;
        }
    }

    void Update()
    {
        // Only animate the kick while this exact weapon is equipped in the hand.
        PlayerInventory inventory = PlayerInventory.instance;
        if (inventory == null || inventory.currentlyHeldModel != gameObject)
        {
            kickOffset = Vector3.zero;
            ResetRepairSwing();
            ResetChopSwing();
            return;
        }

        transform.localPosition = Vector3.Lerp(transform.localPosition,
            resolvedHeldLocalPosition + kickOffset, Time.deltaTime * 24f);
        kickOffset = Vector3.Lerp(kickOffset, Vector3.zero,
            Time.deltaTime * fireKickRecovery);
        AnimateRepairSwing();
        AnimateChopSwing();
    }

    public void ApplyFireKick()
    {
        kickOffset = Vector3.ClampMagnitude(kickOffset + fireKickOffset, 0.2f);
    }

    /// <summary>
    /// Starts the hammer swing used while boarding up a window. The hammer
    /// moves from its held Z roll (-15 degrees) to the repair angle
    /// (-59.743 degrees), then settles back into the hand.
    /// </summary>
    public void PlayWindowRepairSwing()
    {
        if (!weaponName.StartsWith("Hammer", System.StringComparison.OrdinalIgnoreCase))
            return;

        repairSwingActive = true;
        repairSwingElapsed = 0f;
    }

    private void AnimateRepairSwing()
    {
        if (!repairSwingActive) return;

        // Let a regular melee swing own the rotation while it plays.
        MeleeWeapon melee = GetComponent<MeleeWeapon>();
        if (melee != null && melee.IsSwinging) return;

        repairSwingElapsed += Time.deltaTime;

        float strike = Mathf.Max(0.0001f, repairSwingDuration);
        float hold = Mathf.Max(0f, repairSwingHold);
        float back = Mathf.Max(0.0001f, repairSwingReturn);
        float heldZ = heldLocalEuler.z;
        float angle;

        if (repairSwingElapsed <= strike)
        {
            float t = Mathf.Clamp01(repairSwingElapsed / strike);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            angle = Mathf.LerpAngle(heldZ, repairSwingZ, eased);
        }
        else if (repairSwingElapsed <= strike + hold)
        {
            angle = repairSwingZ;
        }
        else if (repairSwingElapsed < strike + hold + back)
        {
            float t = Mathf.Clamp01((repairSwingElapsed - strike - hold) / back);
            float eased = t * t * (3f - 2f * t);
            angle = Mathf.LerpAngle(repairSwingZ, heldZ, eased);
        }
        else
        {
            ResetRepairSwing();
            return;
        }

        transform.localRotation = Quaternion.Euler(
            heldLocalEuler.x, heldLocalEuler.y, angle);
    }

    private void ResetRepairSwing()
    {
        if (!repairSwingActive) return;

        repairSwingActive = false;
        repairSwingElapsed = 0f;
        transform.localRotation = Quaternion.Euler(heldLocalEuler);
    }

    /// <summary>
    /// Starts an axe chop while felling a tree: the axe lifts overhead, strikes
    /// down in front of the player, holds briefly, then settles back to its
    /// held pose.
    /// </summary>
    public void PlayTreeChopSwing()
    {
        if (!IsAxeWeapon()) return;

        chopSwingActive = true;
        chopSwingElapsed = 0f;
    }

    private bool IsAxeWeapon()
    {
        if (string.IsNullOrEmpty(weaponName)) return false;

        return weaponName.StartsWith("ax", System.StringComparison.OrdinalIgnoreCase) ||
               weaponName.IndexOf("axe", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void AnimateChopSwing()
    {
        if (!chopSwingActive) return;

        // Let a regular melee swing own the rotation while it plays.
        MeleeWeapon melee = GetComponent<MeleeWeapon>();
        if (melee != null && melee.IsSwinging) return;

        chopSwingElapsed += Time.deltaTime;

        float windup = Mathf.Max(0.0001f, chopWindupDuration);
        float strike = Mathf.Max(0.0001f, chopStrikeDuration);
        float hold = Mathf.Max(0f, chopHoldDuration);
        float back = Mathf.Max(0.0001f, chopReturnDuration);
        float heldX = heldLocalEuler.x;
        float angleX;

        if (chopSwingElapsed <= windup)
        {
            float t = Mathf.Clamp01(chopSwingElapsed / windup);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            angleX = Mathf.LerpAngle(heldX, chopWindupX, eased);
        }
        else if (chopSwingElapsed <= windup + strike)
        {
            float t = Mathf.Clamp01((chopSwingElapsed - windup) / strike);
            float eased = t * t * t;
            angleX = Mathf.LerpAngle(chopWindupX, chopStrikeX, eased);
        }
        else if (chopSwingElapsed <= windup + strike + hold)
        {
            angleX = chopStrikeX;
        }
        else if (chopSwingElapsed < windup + strike + hold + back)
        {
            float t = Mathf.Clamp01((chopSwingElapsed - windup - strike - hold) / back);
            float eased = t * t * (3f - 2f * t);
            angleX = Mathf.LerpAngle(chopStrikeX, heldX, eased);
        }
        else
        {
            ResetChopSwing();
            return;
        }

        transform.localRotation = Quaternion.Euler(
            angleX, heldLocalEuler.y, heldLocalEuler.z);
    }

    private void ResetChopSwing()
    {
        if (!chopSwingActive) return;

        chopSwingActive = false;
        chopSwingElapsed = 0f;
        transform.localRotation = Quaternion.Euler(heldLocalEuler);
    }

    public void ApplyHeldPose(Transform target = null)
    {
        CaptureOriginalPose();
        ResolveGrip();

        Transform t = target != null ? target : transform;
        Quaternion heldRotation = Quaternion.Euler(heldLocalEuler);

        t.localRotation = heldRotation;
        t.localScale = CalculateHeldLocalScale(t.parent);

        if (alignGripToHand && (gripTransform != null || gripPointResolved))
        {
            // Put the handle's collider center exactly on the hand instead of
            // leaving the weapon floating a fixed distance in front of it.
            Vector3 gripOffset = Vector3.Scale(gripPointLocal, t.localScale);
            resolvedHeldLocalPosition = handGripOffset - heldRotation * gripOffset;
        }
        else
        {
            resolvedHeldLocalPosition = heldLocalPosition;
        }

        t.localPosition = resolvedHeldLocalPosition;
        kickOffset = Vector3.zero;
        repairSwingActive = false;
        repairSwingElapsed = 0f;
        chopSwingActive = false;
        chopSwingElapsed = 0f;

        MeleeWeapon melee = GetComponent<MeleeWeapon>();
        if (melee != null) melee.OnEquipped();
    }

    /// <summary>
    /// Resolves the handle and the point inside it that should touch the hand.
    /// For the hammer the Handle child carries a capsule collider, so its
    /// center is the natural grip point.
    /// </summary>
    private void ResolveGrip()
    {
        if (!gripResolved)
        {
            gripResolved = true;
            if (!isPistol && gripTransform == null)
                gripTransform = FindDeepChild(transform, "Handle");
        }

        if (gripPointResolved) return;

        if (gripTransform != null)
        {
            CapsuleCollider capsule = gripTransform.GetComponent<CapsuleCollider>();
            gripPointLocal = capsule != null
                ? transform.InverseTransformPoint(gripTransform.TransformPoint(capsule.center))
                : gripTransform.localPosition;
            gripPointResolved = true;
            return;
        }

        // Armory weapons are single meshes with no Handle child. Anchor the
        // base of the model to the hand instead of its center, otherwise most
        // of the blade sits on the wrong side of the palm and fills the view.
        if (!isPistol)
        {
            MeshFilter meshFilter = GetComponentInChildren<MeshFilter>(true);
            if (meshFilter != null && meshFilter.sharedMesh != null)
            {
                Bounds meshBounds = meshFilter.sharedMesh.bounds;
                Vector3 basePoint = meshBounds.center -
                                    Vector3.up * meshBounds.extents.y;
                gripPointLocal = transform.InverseTransformPoint(
                    meshFilter.transform.TransformPoint(basePoint));
                gripPointResolved = true;
            }
        }
    }

    /// <summary>
    /// Converts the weapon's original world size into a local scale under the
    /// hand. This is what keeps a 2.2x scene pistol from shrinking to 1x when
    /// it is picked up.
    /// </summary>
    private Vector3 CalculateHeldLocalScale(Transform parent)
    {
        Vector3 targetWorld = Vector3.Scale(originalWorldScale, heldScaleMultiplier);

        // Scene and armory weapons are authored at world-prop sizes, which is
        // far too large 0.6 m from the camera. Clamp the rendered model size so
        // the held weapon reads as a weapon instead of filling the screen.
        float multiplier = Mathf.Max(Mathf.Abs(heldScaleMultiplier.x),
            Mathf.Abs(heldScaleMultiplier.y), Mathf.Abs(heldScaleMultiplier.z));
        float largest = originalWorldMaxDimension * multiplier;
        float maxSize = HeldMaxWorldSize();
        if (largest > maxSize && largest > 0.0001f)
            targetWorld *= maxSize / largest;

        if (parent == null) return targetWorld;

        Vector3 parentScale = parent.lossyScale;
        return new Vector3(
            SafeDivide(targetWorld.x, parentScale.x),
            SafeDivide(targetWorld.y, parentScale.y),
            SafeDivide(targetWorld.z, parentScale.z));
    }

    private float HeldMaxWorldSize()
    {
        if (isPistol) return 0.38f;

        string lower = weaponName.ToLowerInvariant();
        if (lower.StartsWith("dagger")) return 0.45f;
        if (lower.StartsWith("hammer")) return 0.55f;
        if (lower.StartsWith("ax")) return 0.6f;
        return 0.65f;
    }

    private static float SafeDivide(float value, float divisor)
    {
        return Mathf.Abs(divisor) > 0.0001f ? value / divisor : value;
    }

    public void RestoreOriginalPose(Transform target = null)
    {
        Transform t = target != null ? target : transform;
        t.localRotation = originalLocalRotation;
        t.localScale = originalLocalScale;
        kickOffset = Vector3.zero;
        repairSwingActive = false;
        repairSwingElapsed = 0f;
        chopSwingActive = false;
        chopSwingElapsed = 0f;
    }

    private void Configure()
    {
        string cleanName = gameObject.name.Replace("(Clone)", string.Empty).Trim();
        weaponName = string.IsNullOrEmpty(cleanName) ? "Weapon" : cleanName;
        isPistol = weaponName.StartsWith("Pistol", System.StringComparison.OrdinalIgnoreCase);

        handgun = GetComponent<Handgun>();

        if (isPistol)
        {
            if (handgun == null) handgun = gameObject.AddComponent<Handgun>();

            if (handgun.bulletPrefab == null) handgun.bulletPrefab = ResolveBulletPrefab();
            if (handgun.muzzlePoint == null) handgun.muzzlePoint = ResolveMuzzle(transform);

            if (handgun.slideModel == null)
                handgun.slideModel = FindDeepChild(transform, "Pistol_I_BarrelGuard");

            if (handgun.bulletForce <= 0f) handgun.bulletForce = 50f;
        }

        if (GetComponentInChildren<Collider>(true) == null)
        {
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            Bounds bounds = CalculateBounds(gameObject);
            box.center = transform.InverseTransformPoint(bounds.center);
            Vector3 scale = transform.lossyScale;
            box.size = new Vector3(
                Mathf.Abs(scale.x) > 0.0001f ? bounds.size.x / Mathf.Abs(scale.x) : bounds.size.x,
                Mathf.Abs(scale.y) > 0.0001f ? bounds.size.y / Mathf.Abs(scale.y) : bounds.size.y,
                Mathf.Abs(scale.z) > 0.0001f ? bounds.size.z / Mathf.Abs(scale.z) : bounds.size.z);
        }

        EnsureMeleeWeapon();
        ResolveGrip();
    }

    /// <summary>
    /// Older weapon prefabs only carry a visual mesh. Give every melee weapon
    /// a MeleeWeapon driver so armory-bought copies can actually attack.
    /// </summary>
    private void EnsureMeleeWeapon()
    {
        if (isPistol) return;

        string lower = weaponName.ToLowerInvariant();
        bool isMelee = lower.StartsWith("sword") ||
                       lower.StartsWith("ax") ||
                       lower.StartsWith("dagger") ||
                       lower.StartsWith("hammer");
        if (!isMelee) return;

        MeleeWeapon melee = GetComponent<MeleeWeapon>();
        bool added = false;

        if (melee == null)
        {
            melee = gameObject.AddComponent<MeleeWeapon>();
            added = true;
        }

        if (added)
        {
            if (lower.StartsWith("dagger")) melee.damage = 30;
            else if (lower.StartsWith("hammer")) melee.damage = 50;
            else if (lower.StartsWith("ax")) melee.damage = 60;
            else melee.damage = 55;
        }
    }

    public bool TryFire()
    {
        if (!isPistol)
        {
            ToastUI.Show(weaponName + " is a melee weapon.");
            return false;
        }

        if (PistolAmmo <= 0)
        {
            ToastUI.Show("Out of ammo - find bullets.");
            return false;
        }

        if (handgun == null)
        {
            Debug.LogWarning("WeaponInstance: " + weaponName + " has no Handgun component.");
            return false;
        }

        if (handgun.muzzlePoint == null) handgun.muzzlePoint = ResolveMuzzle(transform);
        if (handgun.bulletPrefab == null) handgun.bulletPrefab = ResolveBulletPrefab();

        handgun.FireWeapon();
        ApplyFireKick();
        PistolAmmo = Mathf.Max(0, PistolAmmo - 1);

        if (WeaponHUD.instance != null) WeaponHUD.instance.Refresh();

        return true;
    }

    public static void AddAmmo(int amount)
    {
        if (amount <= 0) return;

        int before = PistolAmmo;
        PistolAmmo = Mathf.Clamp(PistolAmmo + amount, 0, PistolMaxAmmo);
        int gained = PistolAmmo - before;

        if (gained > 0)
            ToastUI.Show("+" + gained + " bullets  (" + PistolAmmo + "/" + PistolMaxAmmo + ")");
        else
            ToastUI.Show("Ammo is already full (" + PistolMaxAmmo + ")");

        if (WeaponHUD.instance != null) WeaponHUD.instance.Refresh();
    }

    private static GameObject ResolveBulletPrefab()
    {
        if (cachedBulletPrefab != null) return cachedBulletPrefab;

        Handgun[] handguns = Object.FindObjectsByType<Handgun>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (Handgun other in handguns)
        {
            if (other != null && other.bulletPrefab != null)
            {
                cachedBulletPrefab = other.bulletPrefab;
                return cachedBulletPrefab;
            }
        }

        cachedBulletPrefab = Resources.Load<GameObject>("Bullet_Pistol_A");
        return cachedBulletPrefab;
    }

    private static Transform ResolveMuzzle(Transform root)
    {
        Transform found = FindDeepChild(root, "MuzzlePoint");
        if (found != null) return found;

        GameObject muzzle = new GameObject("MuzzlePoint");
        muzzle.transform.SetParent(root, false);
        muzzle.transform.localPosition = new Vector3(0f, 0.04f, 0.26f);
        return muzzle.transform;
    }

    private static Transform FindDeepChild(Transform parent, string name)
    {
        if (parent == null) return null;
        if (parent.name == name) return parent;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindDeepChild(parent.GetChild(i), name);
            if (found != null) return found;
        }

        return null;
    }

    private static Bounds CalculateBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        bool found = false;
        Bounds bounds = new Bounds(root.transform.position, Vector3.one * 0.25f);

        foreach (Renderer renderer in renderers)
        {
            if (renderer == null || !renderer.enabled) continue;

            if (!found)
            {
                bounds = renderer.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return bounds;
    }
}
