using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Drives the grapple-orb traversal tool for the player.
/// - Raycasts from the crosshair (with a little aim assist) to find a GrapplePoint in range.
/// - Shows a glowing hook button in the same spot as the mobile Interact button while one is targeted.
/// - Pressing the hook (or pressing E) fires a rope and pulls the player toward the orb.
/// - Keeping the hook held until the pull arrives flings the player straight
///   through the orb and out the other side, like a slingshot. Letting go
///   mid-pull simply finishes the pull.
/// - Jump / Dash while attached lets go early and keeps the built-up momentum for a slingshot launch.
/// </summary>
[DisallowMultipleComponent]
public class PlayerGrapple : MonoBehaviour
{
    [Header("Detection")]
    [Tooltip("Longest distance a grapple point can be targeted from.")]
    public float maxRange = 60f;
    [Tooltip("Radius of the crosshair sphere-cast. Makes small orbs easier to aim at on a touch screen.")]
    public float aimAssistRadius = 0.55f;
    public float minRange = 0.75f;

    [Header("Pull")]
    public float minPullSpeed = 7f;
    public float maxPullSpeed = 24f;
    public float pullAcceleration = 55f;
    [Tooltip("How close the player gets before the rope lets go on its own.")]
    public float arriveDistance = 2.4f;
    [Tooltip("Fraction of rope speed kept when arriving at the orb.")]
    [Range(0f, 1f)] public float arriveMomentumKeep = 0.2f;
    [Tooltip("Seconds of being blocked before the rope detaches.")]
    public float stallReleaseTime = 0.35f;

    [Header("Slingshot Release")]
    [Tooltip("Extra speed multiplier kept when jumping or dashing off the rope.")]
    public float slingshotBoost = 1.12f;
    [Tooltip("Upward kick added when slingshotting off the rope.")]
    public float slingshotUpKick = 4.5f;

    [Header("Held Slingshot")]
    [Tooltip("Speed multiplier of the pass-through throw when the hook is still held as the pull reaches the orb.")]
    public float holdSlingshotBoost = 1.15f;
    [Tooltip("Upward kick added to the held-hook pass-through throw.")]
    public float holdSlingshotUpKick = 3f;
    [Tooltip("Minimum throw speed if the rope was still slow when it arrived.")]
    public float holdSlingshotMinSpeed = 10f;

    [Header("Rope Visuals")]
    public Color ropeColor = new Color(0.25f, 0.95f, 1f, 1f);
    public Color ropeCoreColor = new Color(0.9f, 1f, 1f, 1f);
    public float ropeCoreWidth = 0.034f;
    public float ropeGlowWidth = 0.14f;
    [Range(4, 48)] public int ropeSegments = 18;
    public float ropeRevealTime = 0.07f;
    public float ropeFadeOutTime = 0.14f;

    [Header("Hook Icon")]
    public Color hookAccentColor = new Color(0.25f, 0.95f, 1f, 1f);

    private const int HitBufferSize = 48;
    private static readonly RaycastHit[] HitBuffer = new RaycastHit[HitBufferSize];

    // Cached scene references
    private MobilePlayerController playerController;
    private MobileInputManager inputManager;
    private Transform cameraTransform;

    // Targeting / state
    private GrapplePoint currentTarget;
    private GrapplePoint activePoint;
    private bool isGrappling;
    private bool hookHeld;
    private bool suppressHookUntilRelease;

    // Pull state
    private Vector3 pullVelocity;
    private float pullSpeed;
    private float stallTimer;
    private Vector3 lastStallPosition;

    // Rope visuals
    private GameObject ropeRoot;
    private LineRenderer ropeCore;
    private LineRenderer ropeGlow;
    private Material ropeCoreMaterial;
    private Material ropeGlowMaterial;
    private Texture2D ropeCoreTexture;
    private Texture2D ropeGlowTexture;
    private float ropeTime;
    private float ropeReveal;
    private float ropeAlpha;
    private bool ropeFading;
    private Vector3 ropeEndPoint;

    // Hook button UI
    private GameObject hookButtonObject;
    private Button hookButton;
    private Image hookButtonImage;
    private CanvasGroup hookCanvasGroup;
    private Sprite hookSprite;
    private Texture2D hookTexture;
    private Vector3 hookBaseScale = Vector3.one;
    private bool hookVisible;

    public bool IsGrappling => isGrappling;
    public GrapplePoint ActivePoint => activePoint;
    public GrapplePoint CurrentTarget => currentTarget;
    public bool IsHookIconVisible => hookVisible;

    // ------------------------------------------------------------------
    // LIFECYCLE
    // ------------------------------------------------------------------

    void Awake()
    {
        playerController = GetComponent<MobilePlayerController>();
        if (playerController == null) playerController = MobilePlayerController.instance;
    }

    void Start()
    {
        ResolveReferences();
        EnsureHookButton();
    }

    void OnDisable()
    {
        if (isGrappling) ReleaseGrapple(false, 0f);
        if (playerController != null) playerController.ClearExternalMotion();
        if (hookButtonObject != null) hookButtonObject.SetActive(false);
        hookVisible = false;
        hookHeld = false;
        suppressHookUntilRelease = false;
    }

    void OnDestroy()
    {
        if (ropeRoot != null) Destroy(ropeRoot);
        if (ropeCoreMaterial != null) Destroy(ropeCoreMaterial);
        if (ropeGlowMaterial != null) Destroy(ropeGlowMaterial);
        if (ropeCoreTexture != null) Destroy(ropeCoreTexture);
        if (ropeGlowTexture != null) Destroy(ropeGlowTexture);
        if (hookButtonObject != null) Destroy(hookButtonObject);
        if (hookSprite != null) Destroy(hookSprite);
        if (hookTexture != null) Destroy(hookTexture);
    }

    void Update()
    {
        ResolveReferences();
        EnsureHookButton();

        // If the HUD was hidden mid-hold, the captured pointer-up will never
        // arrive, so forget the hold instead of staying latched forever.
        if (hookHeld && hookButtonObject != null && !hookButtonObject.activeInHierarchy)
        {
            hookHeld = false;
            suppressHookUntilRelease = false;
        }

        if (Time.timeScale <= 0f) return;

        bool dead = PlayerVitals.instance != null && PlayerVitals.instance.isDead;
        if (dead && isGrappling) ReleaseGrapple(false, 0f);

        if (isGrappling)
        {
            UpdateActiveGrapple(Time.deltaTime);
        }
        else
        {
            UpdateTargeting();

            if (GrappleKeyPressed() && currentTarget != null)
                BeginGrapple(currentTarget);
        }

        UpdateHookIcon();
        UpdateRopeVisuals(Time.deltaTime);
    }

    private void ResolveReferences()
    {
        if (playerController == null)
            playerController = GetComponent<MobilePlayerController>();
        if (playerController == null)
            playerController = MobilePlayerController.instance;
        if (inputManager == null)
            inputManager = Object.FindFirstObjectByType<MobileInputManager>(FindObjectsInactive.Include);

        if (playerController != null)
        {
            if (cameraTransform == null && playerController.cameraHolder != null)
                cameraTransform = playerController.cameraHolder;
        }
        if (cameraTransform == null)
        {
            Camera cam = Camera.main;
            if (cam != null) cameraTransform = cam.transform;
        }
        if (cameraTransform == null && playerController != null && playerController.cameraHolder != null)
            cameraTransform = playerController.cameraHolder;
    }

    // ------------------------------------------------------------------
    // TARGETING
    // ------------------------------------------------------------------

    private void UpdateTargeting()
    {
        currentTarget = null;
        if (cameraTransform == null) return;

        Vector3 forward = cameraTransform.forward;
        Vector3 origin = cameraTransform.position + forward * 0.5f;
        Ray ray = new Ray(origin, forward);

        int count = Physics.SphereCastNonAlloc(
            ray, Mathf.Max(0.05f, aimAssistRadius), HitBuffer, maxRange,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);

        float nearestBlocker = float.PositiveInfinity;
        GrapplePoint best = null;
        float bestDistance = float.PositiveInfinity;

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = HitBuffer[i];
            Collider col = hit.collider;
            if (col == null) continue;

            // Zero-distance hits are spheres that already overlapped at the
            // cast origin (fog banks, ground when looking down); ignore them.
            if (hit.distance <= 0.001f) continue;

            Transform colTransform = col.transform;
            // Never let the player's own capsule or held items block the aim.
            if (colTransform == transform || colTransform.IsChildOf(transform)) continue;
            // Ignore Raycast layer.
            if (col.gameObject.layer == 2) continue;

            GrapplePoint point = col.GetComponentInParent<GrapplePoint>();
            if (point != null)
            {
                float distance = Vector3.Distance(cameraTransform.position, point.AnchorPosition);
                if (distance < minRange) continue;
                if (distance > Mathf.Min(maxRange, point.grappleRange)) continue;

                if (hit.distance < bestDistance)
                {
                    bestDistance = hit.distance;
                    best = point;
                }
                continue;
            }

            // Unrelated trigger volumes (prep station, fog damage zones...)
            // and atmospheric fog banks must not block aim.
            if (col.isTrigger) continue;
            if (col.GetComponentInParent<FogChunk>() != null) continue;
            if (hit.distance < nearestBlocker) nearestBlocker = hit.distance;
        }

        if (best != null && bestDistance <= nearestBlocker + 0.15f)
            currentTarget = best;
    }

    // ------------------------------------------------------------------
    // GRAPPLE STATE
    // ------------------------------------------------------------------

    private void BeginGrapple(GrapplePoint point, bool fromHookHold = false)
    {
        if (point == null || playerController == null) return;

        activePoint = point;
        isGrappling = true;
        hookHeld = fromHookHold;
        suppressHookUntilRelease = false;
        pullSpeed = minPullSpeed;
        stallTimer = 0f;
        lastStallPosition = transform.position;
        ropeTime = 0f;
        ropeReveal = 0f;
        ropeAlpha = 0f;
        ropeFading = false;
        ropeEndPoint = point.AnchorPosition;

        Vector3 toAnchor = point.AnchorPosition - (transform.position + Vector3.up * 1.0f);
        pullVelocity = toAnchor.sqrMagnitude > 0.0001f
            ? toAnchor.normalized * pullSpeed
            : Vector3.zero;

        EnsureRope();
        if (ropeRoot != null) ropeRoot.SetActive(true);
        if (ropeCore != null) ropeCore.enabled = true;
        if (ropeGlow != null) ropeGlow.enabled = true;

        point.BeginGrapple();
        playerController.SetExternalMotion(pullVelocity);
        UpdateRopeGeometry();
    }

    private void UpdateActiveGrapple(float deltaTime)
    {
        if (activePoint == null || playerController == null)
        {
            ReleaseGrapple(false, 0f);
            return;
        }

        ropeTime += deltaTime;

        // Release inputs: jump / dash turns the pull into a slingshot launch.
        if (JumpOrDashPressed())
        {
            ReleaseGrapple(true, 1f);
            return;
        }
        if (GrappleKeyPressed())
        {
            ReleaseGrapple(false, 1f);
            return;
        }

        Vector3 anchor = activePoint.AnchorPosition;
        Vector3 chest = transform.position + Vector3.up * 1.0f;
        Vector3 toAnchor = anchor - chest;
        float chestDistance = toAnchor.magnitude;

        if (chestDistance <= arriveDistance)
        {
            // Still holding the hook when the pull lands? Carry the momentum
            // straight through the orb and out the other side instead.
            if (hookHeld || GrappleKeyHeld())
            {
                ReleaseHoldSlingshot();
                return;
            }
            ReleaseGrapple(false, arriveMomentumKeep);
            return;
        }

        Vector3 direction = toAnchor / Mathf.Max(0.0001f, chestDistance);
        pullSpeed = Mathf.Min(maxPullSpeed, pullSpeed + pullAcceleration * deltaTime);
        pullVelocity = direction * pullSpeed;
        playerController.SetExternalMotion(pullVelocity);

        // Let go if the player is wedged against geometry for a moment.
        // Scale the expected step with the pull speed so slow frames (or
        // slowed time) never look like a stall while the player is moving.
        float expectedStep = Mathf.Max(0.0005f, pullSpeed * deltaTime * 0.25f);
        Vector3 moved = transform.position - lastStallPosition;
        if (moved.sqrMagnitude < expectedStep * expectedStep)
        {
            stallTimer += deltaTime;
            if (stallTimer >= stallReleaseTime)
            {
                ReleaseGrapple(false, 0.15f);
                return;
            }
        }
        else
        {
            stallTimer = 0f;
        }
        lastStallPosition = transform.position;
    }

    private void ReleaseGrapple(bool slingshot, float momentumKeep)
    {
        if (!isGrappling) return;

        GrapplePoint point = activePoint;
        Vector3 velocity = pullVelocity;
        float speed = pullSpeed;

        isGrappling = false;
        activePoint = null;

        // If the hook was being held when the rope lets go, keep the badge
        // hidden until the finger lifts so it cannot look like a fresh prompt
        // (or get pressed again) mid-flight.
        if (hookHeld) suppressHookUntilRelease = true;

        if (point != null)
        {
            ropeEndPoint = point.AnchorPosition;
            point.EndGrapple();
        }

        ropeFading = true;

        Vector3 releaseVelocity = Vector3.zero;
        if (slingshot)
        {
            Vector3 direction = velocity.sqrMagnitude > 0.0001f
                ? velocity.normalized
                : (ropeEndPoint - (transform.position + Vector3.up)).normalized;
            releaseVelocity = direction * speed * slingshotBoost;
            releaseVelocity.y += slingshotUpKick;
        }
        else if (momentumKeep > 0f)
        {
            releaseVelocity = velocity * momentumKeep;
        }

        if (playerController != null)
        {
            playerController.ClearExternalMotion();
            if (releaseVelocity.sqrMagnitude > 0.01f)
                playerController.AddImpulse(releaseVelocity);
        }

        pullVelocity = Vector3.zero;
        pullSpeed = minPullSpeed;
        stallTimer = 0f;
    }

    /// <summary>
    /// Held-hook arrival: keeps the pull going straight through the orb and
    /// out the far side, like a slingshot projectile passing through the
    /// point, with the built-up speed plus an up kick.
    /// </summary>
    private void ReleaseHoldSlingshot()
    {
        if (!isGrappling) return;

        Vector3 direction = pullVelocity.sqrMagnitude > 0.0001f
            ? pullVelocity.normalized
            : ropeEndPoint - (transform.position + Vector3.up * 1.0f);
        if (direction.sqrMagnitude < 0.0001f) direction = transform.forward;
        direction.Normalize();

        float launchSpeed = Mathf.Max(holdSlingshotMinSpeed, pullSpeed * holdSlingshotBoost);

        ReleaseGrapple(false, 0f);
        if (playerController != null)
        {
            playerController.AddImpulse(
                direction * launchSpeed + Vector3.up * holdSlingshotUpKick);
        }
    }

    /// <summary>Locks onto the given point immediately.</summary>
    public void AttachTo(GrapplePoint point)
    {
        if (point == null) return;
        if (isGrappling) ReleaseGrapple(false, 0f);
        BeginGrapple(point);
    }

    /// <summary>Lets go of the rope. Pass true to keep the built-up speed as a slingshot.</summary>
    public void Release(bool slingshot)
    {
        if (!isGrappling) return;
        ReleaseGrapple(slingshot, 1f);
    }

    private bool JumpOrDashPressed()
    {
        if (inputManager == null) return false;
        return inputManager.JumpPressed || inputManager.DashPressed;
    }

    private bool GrappleKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        return keyboard != null && keyboard.eKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.E);
#endif
    }

    private bool GrappleKeyHeld()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        return keyboard != null && keyboard.eKey.isPressed;
#else
        return Input.GetKey(KeyCode.E);
#endif
    }

    // ------------------------------------------------------------------
    // HOOK ICON UI
    // ------------------------------------------------------------------

    private void EnsureHookButton()
    {
        if (hookButtonObject != null) return;

        PhoneUIManager ui = PhoneUIManager.instance;
        if (ui == null) ui = Object.FindFirstObjectByType<PhoneUIManager>(FindObjectsInactive.Include);
        if (ui == null) return;

        RectTransform source = ui.interactButton != null
            ? ui.interactButton.transform as RectTransform
            : null;
        if (source == null)
        {
            GameObject interactGo = GameObject.Find("InteractButton");
            if (interactGo != null) source = interactGo.transform as RectTransform;
        }
        if (source == null || source.parent == null) return;

        hookSprite = BuildHookSprite();

        GameObject go = new GameObject("GrappleHookButton",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(source.parent, false);
        rect.anchorMin = source.anchorMin;
        rect.anchorMax = source.anchorMax;
        rect.pivot = source.pivot;
        rect.anchoredPosition = source.anchoredPosition;
        rect.sizeDelta = source.sizeDelta;
        rect.localRotation = source.localRotation;
        rect.localScale = source.localScale;
        hookBaseScale = source.localScale;

        hookButtonImage = go.GetComponent<Image>();
        hookButtonImage.sprite = hookSprite;
        hookButtonImage.color = Color.white;
        hookButtonImage.preserveAspect = true;
        hookButtonImage.raycastTarget = true;

        hookCanvasGroup = go.AddComponent<CanvasGroup>();
        hookCanvasGroup.alpha = 1f;
        hookCanvasGroup.interactable = true;
        hookCanvasGroup.blocksRaycasts = true;

        hookButton = go.GetComponent<Button>();
        hookButton.targetGraphic = hookButtonImage;
        Navigation navigation = hookButton.navigation;
        navigation.mode = Navigation.Mode.None;
        hookButton.navigation = navigation;
        hookButton.transition = Selectable.Transition.ColorTint;

        ColorBlock colors = hookButton.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.82f, 1f, 1f, 1f);
        colors.pressedColor = new Color(0.55f, 0.92f, 1f, 1f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = 0.06f;
        hookButton.colors = colors;

        // Press-and-hold input: pointer down attaches immediately, pointer up
        // ends the hold. Holding through the whole pull triggers the rebound.
        EventTrigger hookTrigger = go.AddComponent<EventTrigger>();
        EventTrigger.Entry pointerDown = new EventTrigger.Entry();
        pointerDown.eventID = EventTriggerType.PointerDown;
        pointerDown.callback.AddListener(delegate { OnHookPointerDown(); });
        hookTrigger.triggers.Add(pointerDown);

        EventTrigger.Entry pointerUp = new EventTrigger.Entry();
        pointerUp.eventID = EventTriggerType.PointerUp;
        pointerUp.callback.AddListener(delegate { OnHookPointerUp(); });
        hookTrigger.triggers.Add(pointerUp);

        go.SetActive(false);
        hookButtonObject = go;
    }

    private void OnHookPointerDown()
    {
        hookHeld = true;
        suppressHookUntilRelease = false;
        if (isGrappling) return;
        if (currentTarget != null) BeginGrapple(currentTarget, true);
    }

    private void OnHookPointerUp()
    {
        hookHeld = false;
        suppressHookUntilRelease = false;
    }

    private void UpdateHookIcon()
    {
        if (hookButtonObject == null)
        {
            hookVisible = false;
            return;
        }

        // Normal targeting shows the badge; while grappling it stays up only
        // under the finger holding it. After a held release it goes invisible
        // but stays active until that finger lifts, so Unity still routes the
        // captured pointer-up to it and the hold can clear.
        bool show = !suppressHookUntilRelease &&
            (isGrappling ? hookHeld : currentTarget != null);
        bool active = show || hookHeld;
        if (hookButtonObject.activeSelf != active)
        {
            hookButtonObject.SetActive(active);
            if (active) hookButtonObject.transform.SetAsLastSibling();
        }
        hookVisible = show;
        if (hookCanvasGroup != null)
        {
            hookCanvasGroup.alpha = show ? 1f : 0f;
            hookCanvasGroup.blocksRaycasts = show;
        }

        if (show)
        {
            float time = Time.unscaledTime;
            if (isGrappling)
            {
                // Charging badge: tightens and brightens as the pull speeds up,
                // so the held slingshot visibly winds up.
                float charge = Mathf.Clamp01(
                    (pullSpeed - minPullSpeed) / Mathf.Max(0.01f, maxPullSpeed - minPullSpeed));
                float pulse = 1f + Mathf.Sin(time * (10f + charge * 12f)) * (0.03f + 0.05f * charge);
                hookButtonObject.transform.localScale =
                    hookBaseScale * (0.9f + charge * 0.08f) * pulse;
                hookButtonImage.color = new Color(
                    0.82f + charge * 0.18f, 1f, 1f, 0.8f + charge * 0.2f);
            }
            else
            {
                float pulse = 1f + Mathf.Sin(time * 7f) * 0.055f;
                hookButtonObject.transform.localScale = hookBaseScale * pulse;

                float alpha = 0.9f + Mathf.Sin(time * 7f + 1.1f) * 0.1f;
                hookButtonImage.color = new Color(1f, 1f, 1f, alpha);
            }
        }
    }

    /// <summary>
    /// Draws the hook badge icon procedurally so no extra sprite asset is needed.
    /// </summary>
    private Sprite BuildHookSprite()
    {
        const int size = 128;
        hookTexture = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
        hookTexture.name = "GrappleHookIcon (Runtime)";
        hookTexture.wrapMode = TextureWrapMode.Clamp;
        hookTexture.filterMode = FilterMode.Bilinear;
        hookTexture.hideFlags = HideFlags.HideAndDontSave;

        Color[] pixels = new Color[size * size];
        float aa = 2.2f / size;

        Vector2 ringCenter = new Vector2(0.5f, 0.795f);
        Vector2 shankTop = new Vector2(0.5f, 0.725f);
        Vector2 shankBottom = new Vector2(0.5f, 0.415f);
        Vector2 arcCenter = new Vector2(0.365f, 0.415f);
        float arcRadius = 0.135f;
        Vector2 arcEndTop = new Vector2(0.23f, 0.415f);
        Vector2 tipEnd = new Vector2(0.16f, 0.495f);

        Color badgeInner = new Color(0.045f, 0.12f, 0.16f, 0.92f);
        Color badgeOuter = new Color(0.015f, 0.04f, 0.065f, 0.92f);
        Color rimColor = hookAccentColor;
        Color glyphColor = new Color(0.94f, 1f, 1f, 1f);
        Color glowColor = new Color(hookAccentColor.r, hookAccentColor.g, hookAccentColor.b, 0.42f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                float dc = Vector2.Distance(p, new Vector2(0.5f, 0.5f));

                // Badge fill
                float fill = 1f - SmoothEdge(0.425f - aa, 0.425f + aa, dc);
                Color fillColor = Color.Lerp(badgeInner, badgeOuter, Mathf.Clamp01(dc / 0.425f));

                // Cyan rim
                float rimHalf = 0.016f;
                float rimDist = Mathf.Abs(dc - 0.425f) - rimHalf;
                float rim = 1f - SmoothEdge(-aa, aa, rimDist);

                // Soft outer glow
                float glowT = Mathf.Clamp01((dc - 0.42f) / 0.07f);
                float glow = dc > 0.42f ? (1f - glowT) * (1f - glowT) : 1f;

                // Hook glyph (ring + shank + J arc + tip)
                float ring = Mathf.Abs(Vector2.Distance(p, ringCenter) - 0.062f) - 0.021f;
                float shank = DistanceToSegment(p, shankTop, shankBottom) - 0.027f;
                float arc;
                if (p.y <= arcCenter.y)
                    arc = Mathf.Abs(Vector2.Distance(p, arcCenter) - arcRadius) - 0.027f;
                else
                    arc = Mathf.Min(Vector2.Distance(p, shankBottom),
                        Vector2.Distance(p, arcEndTop)) - 0.027f;
                float tip = DistanceToSegment(p, arcEndTop, tipEnd) - 0.024f;
                float glyphDist = Mathf.Min(Mathf.Min(ring, shank), Mathf.Min(arc, tip));
                float glyph = 1f - SmoothEdge(-aa, aa, glyphDist);

                Color c = new Color(0f, 0f, 0f, 0f);
                c = Over(c, glowColor, glow);
                c = Over(c, fillColor, fill);
                c = Over(c, rimColor, rim);
                c = Over(c, glyphColor, glyph);
                pixels[y * size + x] = c;
            }
        }

        hookTexture.SetPixels(pixels);
        hookTexture.Apply(false, false);
        hookSprite = Sprite.Create(hookTexture, new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f), 100f);
        hookSprite.name = "GrappleHookIcon";
        return hookSprite;
    }

    /// <summary>GLSL-style smoothstep: 0 below edge0, 1 above edge1, smooth in between.</summary>
    private static float SmoothEdge(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.00001f, edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSq = ab.sqrMagnitude;
        float t = lengthSq > 0.00001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSq) : 0f;
        return Vector2.Distance(p, a + ab * t);
    }

    private static Color Over(Color dst, Color src, float coverage)
    {
        float sa = Mathf.Clamp01(src.a * coverage);
        float outA = sa + dst.a * (1f - sa);
        if (outA <= 0.0001f) return new Color(0f, 0f, 0f, 0f);

        float r = (src.r * sa + dst.r * dst.a * (1f - sa)) / outA;
        float g = (src.g * sa + dst.g * dst.a * (1f - sa)) / outA;
        float b = (src.b * sa + dst.b * dst.a * (1f - sa)) / outA;
        return new Color(r, g, b, outA);
    }

    // ------------------------------------------------------------------
    // ROPE VISUALS
    // ------------------------------------------------------------------

    private void EnsureRope()
    {
        if (ropeRoot != null) return;

        Shader shader = Shader.Find("Custom/GrappleGlow");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) return;

        ropeGlowTexture = BuildRopeProfileTexture("GrappleRopeGlowProfile (Runtime)", 1.5f);
        ropeCoreTexture = BuildRopeProfileTexture("GrappleRopeCoreProfile (Runtime)", 6f);

        ropeGlowMaterial = CreateRopeMaterial(shader, "GrappleRopeGlow (Runtime)", 1.35f, ropeGlowTexture);
        ropeCoreMaterial = CreateRopeMaterial(shader, "GrappleRopeCore (Runtime)", 2.3f, ropeCoreTexture);

        ropeRoot = new GameObject("GrappleRope");
        ropeRoot.transform.SetParent(transform, false);

        ropeGlow = CreateRopeLine("Glow", ropeGlowMaterial, ropeGlowWidth);
        ropeCore = CreateRopeLine("Core", ropeCoreMaterial, ropeCoreWidth);
        ropeRoot.SetActive(false);
    }

    /// <summary>
    /// Soft falloff mask across a LineRenderer ribbon. LineRenderer UVs run
    /// U along the length and V across the width, so the profile varies along
    /// the texture's vertical axis and reads as glowing beams with feathered
    /// edges instead of hard-edged strips. Higher power = tighter, crisper core.
    /// </summary>
    private static Texture2D BuildRopeProfileTexture(string textureName, float power)
    {
        const int width = 4;
        const int height = 64;
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
        texture.name = textureName;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        texture.hideFlags = HideFlags.HideAndDontSave;

        Color[] pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            float v = (y + 0.5f) / height;
            float edge = Mathf.Sin(v * Mathf.PI);
            float profile = Mathf.Pow(Mathf.Clamp01(edge), power);
            Color sample = new Color(1f, 1f, 1f, profile);
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = sample;
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private static Material CreateRopeMaterial(Shader shader, string materialName,
        float intensity, Texture2D profile)
    {
        Material material = new Material(shader);
        material.name = materialName;
        material.hideFlags = HideFlags.HideAndDontSave;

        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", profile);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
        if (material.HasProperty("_Intensity")) material.SetFloat("_Intensity", intensity);
        if (material.HasProperty("_RimPower")) material.SetFloat("_RimPower", 1f);
        if (material.HasProperty("_RimBoost")) material.SetFloat("_RimBoost", 0f);
        if (material.HasProperty("_Alpha")) material.SetFloat("_Alpha", 1f);
        return material;
    }

    private LineRenderer CreateRopeLine(string lineName, Material material, float width)
    {
        GameObject go = new GameObject(lineName);
        go.transform.SetParent(ropeRoot.transform, false);

        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.alignment = LineAlignment.View;
        line.textureMode = LineTextureMode.Stretch;
        line.numCapVertices = 4;
        line.numCornerVertices = 4;
        line.widthMultiplier = width;
        line.sharedMaterial = material;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        line.generateLightingData = false;
        line.positionCount = Mathf.Max(2, ropeSegments);
        line.enabled = false;
        return line;
    }

    private void UpdateRopeVisuals(float deltaTime)
    {
        if (ropeRoot == null) return;

        if (isGrappling)
        {
            ropeFading = false;
            float revealStep = deltaTime / Mathf.Max(0.01f, ropeRevealTime);
            ropeReveal = Mathf.MoveTowards(ropeReveal, 1f, revealStep);
            ropeAlpha = Mathf.MoveTowards(ropeAlpha, 1f, revealStep * 1.6f);
            if (activePoint != null) ropeEndPoint = activePoint.AnchorPosition;
        }
        else if (ropeFading)
        {
            ropeAlpha = Mathf.MoveTowards(ropeAlpha, 0f, deltaTime / Mathf.Max(0.01f, ropeFadeOutTime));
            if (ropeAlpha <= 0.001f)
            {
                ropeFading = false;
                ropeRoot.SetActive(false);
                return;
            }
        }
        else
        {
            if (ropeRoot.activeSelf) ropeRoot.SetActive(false);
            return;
        }

        UpdateRopeGeometry();
    }

    private void UpdateRopeGeometry()
    {
        if (ropeRoot == null || ropeCore == null || ropeGlow == null) return;

        int segments = Mathf.Max(2, ropeSegments);
        if (ropeCore.positionCount != segments) ropeCore.positionCount = segments;
        if (ropeGlow.positionCount != segments) ropeGlow.positionCount = segments;

        Vector3 start = GetRopeStart();
        float reveal = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(ropeReveal));
        Vector3 end = Vector3.Lerp(start, ropeEndPoint, reveal);

        Vector3 ropeVector = end - start;
        float length = ropeVector.magnitude;
        Vector3 direction = length > 0.0001f ? ropeVector / length : Vector3.forward;

        Vector3 side = cameraTransform != null ? cameraTransform.right : Vector3.right;
        Vector3 perpendicular = Vector3.Cross(direction, side);
        if (perpendicular.sqrMagnitude < 0.001f) perpendicular = Vector3.up;
        perpendicular.Normalize();

        // Freshly fired ropes bow a little, then snap taut with a faint hum.
        float sag = 0.22f * Mathf.Clamp01(1f - ropeTime * 2.5f);
        float tautVibration = isGrappling ? 0.022f : 0f;
        float vibrationPhase = ropeTime * 42f;

        for (int i = 0; i < segments; i++)
        {
            float t = i / (float)(segments - 1);
            float arch = Mathf.Sin(Mathf.PI * t);
            float offset = arch * (sag + Mathf.Sin(vibrationPhase + t * 7f) * tautVibration);
            Vector3 point = Vector3.Lerp(start, end, t) + perpendicular * offset;
            ropeCore.SetPosition(i, point);
            ropeGlow.SetPosition(i, point);
        }

        float alpha = Mathf.Clamp01(ropeAlpha);
        ropeGlow.colorGradient = BuildRopeGradient(
            new Color(ropeColor.r, ropeColor.g, ropeColor.b, 1f),
            new Color(ropeColor.r, ropeColor.g, ropeColor.b, 1f),
            0.55f, 0.32f, alpha);
        ropeCore.colorGradient = BuildRopeGradient(
            new Color(ropeCoreColor.r, ropeCoreColor.g, ropeCoreColor.b, 1f),
            new Color(ropeColor.r, ropeColor.g, ropeColor.b, 1f),
            1f, 0.75f, alpha);
    }

    private Vector3 GetRopeStart()
    {
        if (cameraTransform != null)
        {
            // Fired from a wrist launcher held low-right in view, far enough
            // from the lens that the soft ribbon stays a slender beam.
            return cameraTransform.position
                + cameraTransform.forward * 1.45f
                + cameraTransform.right * 0.26f
                - cameraTransform.up * 0.26f;
        }
        return transform.position + Vector3.up * 1.5f;
    }

    private static Gradient BuildRopeGradient(
        Color edgeColor, Color middleColor, float edgeAlpha, float middleAlpha, float alpha)
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(edgeColor, 0f),
                new GradientColorKey(middleColor, 0.5f),
                new GradientColorKey(edgeColor, 1f)
            },
            new[]
            {
                new GradientAlphaKey(edgeAlpha * alpha, 0f),
                new GradientAlphaKey(middleAlpha * alpha, 0.5f),
                new GradientAlphaKey(edgeAlpha * alpha, 1f)
            });
        return gradient;
    }
}
