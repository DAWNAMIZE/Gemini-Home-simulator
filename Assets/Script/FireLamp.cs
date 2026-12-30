using UnityEngine;

/// <summary>
/// Handheld fire lamp. While lit it drains fuel and burns any fog chunk the
/// player aims at. It is created and equipped through <see cref="FireLampUI"/>.
/// </summary>
public class FireLamp : MonoBehaviour
{
    [Header("Fuel")]
    public float capacity = 120f;
    public float fuel = 120f;
    [Tooltip("Fuel used per second while the light is on.")]
    public float drainPerSecond = 1.6f;

    [Header("Light")]
    public Light spotLight;
    public Light glowLight;
    public GameObject flameRoot;
    public ParticleSystem flameParticles;

    [Header("Beam")]
    public Transform beamRoot;
    [Tooltip("Longest visible beam length in world metres.")]
    public float beamLength = 7f;

    [Tooltip("How far the lamp can burn fog.")]
    public float burnRange = 16f;

    [Tooltip("Seconds of focused light needed to dissolve a full fog chunk.")]
    public float dissolveSeconds = 2f;

    [Header("Fog Contact")]
    [Tooltip("How quickly the beam reacts when it starts or stops hitting fog.")]
    public float contactBlendSpeed = 12f;

    [Tooltip("Extra lamp flicker while the light is burning fog.")]
    public float contactFlicker = 0.25f;

    private float baseIntensity;
    private float baseGlowIntensity;
    private Color baseSpotColor = Color.white;
    private Color baseGlowColor = Color.white;
    private static readonly Color ContactLightColor = new Color(1f, 0.84f, 0.58f, 1f);
    private float flickerSeed;
    private Camera aimCamera;
    private Vector3 aimPoint;
    private Vector3 aimOrigin;
    private Vector3 aimForward = Vector3.forward;
    private float fogContact;
    private float fogContactTarget;
    private MeshRenderer beamRenderer;
    private MaterialPropertyBlock beamBlock;

    private static readonly int FogLampPositionId =
        Shader.PropertyToID("_FogLampPosition");
    private static readonly int FogLampDirectionId =
        Shader.PropertyToID("_FogLampDirection");
    private static readonly int FogLampRangeId =
        Shader.PropertyToID("_FogLampRange");
    private static readonly int FogLampCosInnerId =
        Shader.PropertyToID("_FogLampCosInner");
    private static readonly int FogLampCosOuterId =
        Shader.PropertyToID("_FogLampCosOuter");
    private static readonly int FogLampActiveId =
        Shader.PropertyToID("_FogLampActive");
    private static readonly int FogLampIntensityId =
        Shader.PropertyToID("_FogLampIntensity");
    private static readonly int FogLampColorId =
        Shader.PropertyToID("_FogLampColor");
    private static readonly int FogLampAgitationId =
        Shader.PropertyToID("_FogLampAgitation");
    private static readonly int BeamContactId =
        Shader.PropertyToID("_Contact");

    private const float SafeLampRange = 1f;
    private const float SafeLampCosInner = 0.7f;
    private const float SafeLampCosOuter = 0.5f;

    // The fog shaders read these globals even before the lamp is created or
    // equipped. Publish finite defaults at startup so a cold app launch can
    // never feed a zero direction / zero-width cone into the shaders, which
    // mobile GPUs turn into NaN (visible as black fog patches).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitializeShaderGlobals()
    {
        Shader.SetGlobalVector(FogLampPositionId, Vector4.zero);
        Shader.SetGlobalVector(FogLampDirectionId, Vector3.forward);
        Shader.SetGlobalFloat(FogLampRangeId, SafeLampRange);
        Shader.SetGlobalFloat(FogLampCosInnerId, SafeLampCosInner);
        Shader.SetGlobalFloat(FogLampCosOuterId, SafeLampCosOuter);
        Shader.SetGlobalFloat(FogLampActiveId, 0f);
        Shader.SetGlobalFloat(FogLampIntensityId, 0f);
        Shader.SetGlobalFloat(FogLampAgitationId, 0f);
        Shader.SetGlobalColor(FogLampColorId, Color.white);
    }

    public bool IsEquipped { get; private set; }
    public bool IsLit { get; private set; }
    public float FuelNormalized => capacity > 0f ? Mathf.Clamp01(fuel / capacity) : 0f;

    void Awake()
    {
        spotLight = spotLight != null
            ? spotLight
            : GetComponentInChildren<Light>(true);

        if (spotLight != null)
        {
            baseIntensity = spotLight.intensity;
            baseSpotColor = spotLight.color;
            spotLight.enabled = false;
        }

        baseGlowIntensity = glowLight != null ? glowLight.intensity : 1.4f;
        if (glowLight != null)
        {
            baseGlowColor = glowLight.color;
            glowLight.enabled = false;
        }

        if (beamRoot == null)
        {
            Transform found = transform.Find("Beam");
            if (found != null) beamRoot = found;
        }

        if (beamRoot != null)
        {
            beamRenderer = beamRoot.GetComponent<MeshRenderer>();
            if (beamRenderer == null)
                beamRenderer = beamRoot.GetComponentInChildren<MeshRenderer>(true);
            beamBlock = new MaterialPropertyBlock();
            beamRoot.gameObject.SetActive(false);
        }
        if (flameRoot != null) flameRoot.SetActive(false);
        flickerSeed = Random.value * 100f;

        // The lamp is parented to the camera hand anchor. Aiming through the
        // camera keeps the light, beam and burn point on the crosshair.
        aimCamera = GetComponentInParent<Camera>();

        // Publish sane, non-zero direction/range defaults right away so the
        // fog shaders never read uninitialised global values.
        UpdateShaderGlobals(0f);
    }

    void OnDisable()
    {
        ClearShaderGlobals();
    }

    void OnDestroy()
    {
        ClearShaderGlobals();
    }

    public void SetEquipped(bool equipped)
    {
        IsEquipped = equipped;

        if (!equipped)
        {
            SetLit(false);
            gameObject.SetActive(false);
            return;
        }

        // The lamp is always lit while it is in the player's hand.
        gameObject.SetActive(true);
        if (!IsLit) SetLit(true);
    }

    /// <summary>Returns true when the lamp actually changed state.</summary>
    public bool SetLit(bool lit)
    {
        if (lit)
        {
            if (!IsEquipped) return false;

            if (fuel <= 0.01f)
            {
                ToastUI.Show("The lamp is empty. Refill it at a burn fire.");
                return false;
            }
        }

        IsLit = lit;

        if (!lit)
        {
            fogContact = 0f;
            fogContactTarget = 0f;
            if (spotLight != null)
            {
                spotLight.intensity = baseIntensity;
                spotLight.color = baseSpotColor;
            }
            if (glowLight != null)
            {
                glowLight.intensity = baseGlowIntensity;
                glowLight.color = baseGlowColor;
            }
            if (beamRenderer != null && beamBlock != null)
            {
                beamBlock.SetFloat(BeamContactId, 0f);
                beamRenderer.SetPropertyBlock(beamBlock);
            }
        }

        if (spotLight != null) spotLight.enabled = lit;
        if (glowLight != null) glowLight.enabled = lit;
        if (flameRoot != null) flameRoot.SetActive(lit);

        if (beamRoot != null)
        {
            if (lit)
            {
                UpdateAim();
                UpdateBeam();
                beamRoot.gameObject.SetActive(true);
            }
            else
            {
                beamRoot.gameObject.SetActive(false);
            }
        }

        if (flameParticles != null)
        {
            if (lit) flameParticles.Play();
            else flameParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        UpdateShaderGlobals(lit ? 1f : 0f);
        return true;
    }

    public void Refill()
    {
        fuel = Mathf.Max(0f, capacity);

        // A held lamp that ran dry comes back on as soon as it is refilled.
        if (IsEquipped && !IsLit) SetLit(true);
    }

    void Update()
    {
        if (!IsEquipped || !IsLit) return;

        fuel -= Mathf.Max(0f, drainPerSecond) * Time.deltaTime;

        if (fuel <= 0f)
        {
            fuel = 0f;
            SetLit(false);
            ToastUI.Show("The lamp sputters out. Refill it at a burn fire.");
            return;
        }

        UpdateAim();

        bool burningFog = BurnFog();
        fogContactTarget = burningFog ? 1f : 0f;

        float contactBlend = 1f - Mathf.Exp(
            -Mathf.Max(0.1f, contactBlendSpeed) * Time.deltaTime);
        fogContact = Mathf.Lerp(fogContact, fogContactTarget, contactBlend);
        if (fogContact < 0.001f) fogContact = 0f;

        // Soft candle-like flicker. It only changes the light brightness, not
        // the burn range, so aiming stays predictable. Contact with fog adds
        // a faster, more agitated flutter.
        float flicker = 1f;
        if (spotLight != null)
        {
            float noise = Mathf.PerlinNoise(flickerSeed, Time.time * 7f);
            flicker = Mathf.Lerp(0.90f, 1.06f, noise);

            if (fogContact > 0.001f)
            {
                float agitation = Mathf.PerlinNoise(
                    flickerSeed + 31.7f, Time.time * 26f) - 0.5f;
                flicker += agitation * contactFlicker * fogContact;
            }

            // The emitted light warms and swells a little while it is eating
            // through fog, then settles back to its resting candle colour.
            spotLight.intensity = baseIntensity * flicker *
                (1f + fogContact * fogContact * 0.18f);
            spotLight.color = Color.Lerp(
                baseSpotColor, ContactLightColor, fogContact * 0.45f);
        }

        if (glowLight != null)
        {
            glowLight.intensity = baseGlowIntensity * flicker *
                (1f + fogContact * 0.55f);
            glowLight.color = Color.Lerp(
                baseGlowColor, ContactLightColor, fogContact * 0.4f);
        }

        UpdateBeam();
        UpdateShaderGlobals(flicker);
    }

    /// <summary>
    /// Finds what the camera crosshair is pointing at. The lamp's light and
    /// beam converge on this point so the held lantern aims where the player
    /// is looking even though it sits in the left hand.
    /// </summary>
    private void UpdateAim()
    {
        if (aimCamera == null)
        {
            aimCamera = GetComponentInParent<Camera>();
            if (aimCamera == null) aimCamera = Camera.main;
        }

        aimOrigin = aimCamera != null
            ? aimCamera.transform.position
            : transform.position;
        aimForward = aimCamera != null
            ? aimCamera.transform.forward
            : transform.forward;

        float maxDistance = Mathf.Max(beamLength, burnRange);
        aimPoint = aimOrigin + aimForward * maxDistance;

        if (!Physics.Raycast(aimOrigin, aimForward, out RaycastHit hit,
                maxDistance, ~0, QueryTriggerInteraction.Ignore))
            return;

        // Never aim at the player's own body or the lamp in their hand.
        Transform hitTransform = hit.collider.transform;
        PlayerInventory inventory = PlayerInventory.instance;
        if (inventory != null && hitTransform.IsChildOf(inventory.transform))
            return;
        if (hitTransform.IsChildOf(transform))
            return;

        aimPoint = hit.point;
    }

    private void UpdateShaderGlobals(float intensity)
    {
        float innerHalf = 13f;
        float outerHalf = 27.5f;

        if (spotLight != null)
        {
            outerHalf = Mathf.Max(4f, spotLight.spotAngle * 0.5f);
            innerHalf = spotLight.innerSpotAngle > 0.01f
                ? spotLight.innerSpotAngle * 0.5f
                : outerHalf * 0.45f;
        }

        float innerCos = Mathf.Cos(Mathf.Deg2Rad *
            Mathf.Clamp(innerHalf, 3f, 65f));
        float outerCos = Mathf.Cos(Mathf.Deg2Rad *
            Mathf.Clamp(outerHalf + 2f, innerHalf + 2f, 75f));

        // Use the actual light origin/direction so the fog highlight lines up
        // with the visible beam instead of the lantern's pivot.
        Vector3 lampPosition = spotLight != null
            ? spotLight.transform.position
            : transform.position;
        Vector3 lampDirection = spotLight != null
            ? spotLight.transform.forward
            : aimForward;
        if (lampDirection.sqrMagnitude < 1e-6f)
            lampDirection = transform.forward;
        if (lampDirection.sqrMagnitude < 1e-6f)
            lampDirection = Vector3.forward;
        lampDirection.Normalize();

        Shader.SetGlobalVector(FogLampPositionId, lampPosition);
        Shader.SetGlobalVector(FogLampDirectionId, lampDirection);
        Shader.SetGlobalFloat(FogLampRangeId, Mathf.Max(1f, burnRange));
        Shader.SetGlobalFloat(FogLampCosInnerId, innerCos);
        Shader.SetGlobalFloat(FogLampCosOuterId, outerCos);
        Shader.SetGlobalFloat(FogLampActiveId,
            IsLit && IsEquipped ? 1f : 0f);
        Shader.SetGlobalFloat(FogLampIntensityId, Mathf.Max(0f, intensity));
        Shader.SetGlobalFloat(FogLampAgitationId, fogContact);
        Shader.SetGlobalColor(FogLampColorId,
            spotLight != null ? spotLight.color : new Color(1f, 0.7f, 0.34f));
    }

    private void ClearShaderGlobals()
    {
        Shader.SetGlobalFloat(FogLampActiveId, 0f);
        Shader.SetGlobalFloat(FogLampIntensityId, 0f);
        Shader.SetGlobalFloat(FogLampAgitationId, 0f);
        Shader.SetGlobalVector(FogLampDirectionId, Vector3.forward);
        Shader.SetGlobalFloat(FogLampRangeId, SafeLampRange);
        Shader.SetGlobalFloat(FogLampCosInnerId, SafeLampCosInner);
        Shader.SetGlobalFloat(FogLampCosOuterId, SafeLampCosOuter);
    }

    private float BeamHalfAngle()
    {
        if (spotLight == null) return 9f;

        return spotLight.innerSpotAngle > 0.01f
            ? spotLight.innerSpotAngle * 0.35f
            : spotLight.spotAngle * 0.2f;
    }

    /// <summary>
    /// Keeps the visible beam inside the room: the cone is clamped to the
    /// first solid surface ahead and widened to match the lamp's inner angle.
    /// A centre ray plus four edge rays stop the cone from poking through
    /// walls when the lamp is close to one.
    /// </summary>
    private void UpdateBeam()
    {
        if (beamRoot == null) return;
        if (beamRenderer == null)
            beamRenderer = beamRoot.GetComponent<MeshRenderer>();

        float halfAngle = Mathf.Clamp(BeamHalfAngle(), 4f, 55f);
        float tanHalf = Mathf.Tan(Mathf.Deg2Rad * halfAngle);

        Vector3 origin = spotLight != null
            ? spotLight.transform.position
            : transform.position;
        Vector3 toAim = aimPoint - origin;
        float aimDistance = toAim.magnitude;
        if (aimDistance < 0.01f) return;

        Vector3 forward = toAim / aimDistance;
        Vector3 up = Vector3.ProjectOnPlane(transform.up, forward);
        if (up.sqrMagnitude < 0.001f)
            up = Vector3.ProjectOnPlane(Vector3.forward, forward);
        if (up.sqrMagnitude < 0.001f) up = Vector3.right;
        up.Normalize();

        // Point the real spotlight at the crosshair so the lit surfaces, the
        // fog glow and the visible cone all agree with the burn point.
        if (spotLight != null)
            spotLight.transform.rotation = Quaternion.LookRotation(forward, up);

        float desired = Mathf.Min(Mathf.Max(0.5f, beamLength), aimDistance);
        float length = ClampBeamLength(origin, forward, up, tanHalf, desired);
        float radius = tanHalf * length;

        Vector3 lossy = transform.lossyScale;
        float scaleX = Mathf.Max(0.0001f, Mathf.Abs(lossy.x));
        float scaleY = Mathf.Max(0.0001f, Mathf.Abs(lossy.y));
        float scaleZ = Mathf.Max(0.0001f, Mathf.Abs(lossy.z));

        beamRoot.rotation = Quaternion.LookRotation(forward, up);
        beamRoot.localScale = new Vector3(
            radius / scaleX,
            radius / scaleY,
            length / scaleZ);

        if (beamRenderer != null)
        {
            if (beamBlock == null) beamBlock = new MaterialPropertyBlock();
            beamBlock.SetFloat(BeamContactId, fogContact);
            beamRenderer.SetPropertyBlock(beamBlock);
        }
    }

    private float ClampBeamLength(Vector3 origin, Vector3 forward,
        Vector3 up, float tanHalf, float desired)
    {
        float shortest = CastBeamLength(origin, forward, desired);

        Vector3 right = Vector3.Cross(up, forward).normalized;
        float spread = tanHalf * 0.92f;

        for (int i = 0; i < 4; i++)
        {
            float angle = (45f + i * 90f) * Mathf.Deg2Rad;
            Vector3 direction = (forward +
                (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * spread)
                .normalized;

            float forwardDot = Mathf.Max(0.25f, Vector3.Dot(direction, forward));
            float maxTravel = Mathf.Min(desired, shortest / forwardDot);
            float travel = CastBeamLength(origin, direction, maxTravel);
            float forwardDistance = travel * forwardDot;

            if (forwardDistance < shortest) shortest = forwardDistance;
        }

        return Mathf.Max(0.5f, shortest - 0.08f);
    }

    private float CastBeamLength(Vector3 origin, Vector3 direction, float maxDistance)
    {
        if (!Physics.Raycast(origin, direction, out RaycastHit hit, maxDistance,
                ~0, QueryTriggerInteraction.Ignore))
            return maxDistance;

        PlayerInventory inventory = PlayerInventory.instance;
        if (inventory != null &&
            hit.collider.transform.IsChildOf(inventory.transform))
            return maxDistance;

        return Mathf.Max(0.45f, hit.distance);
    }

    private bool BurnFog()
    {
        Vector3 origin = aimOrigin;
        Vector3 forward = aimForward;
        float range = Mathf.Max(0.5f, burnRange);
        bool burned = false;

        // Iterate backwards because a fully burned chunk removed itself from
        // the static list when it was destroyed.
        for (int i = FogChunk.All.Count - 1; i >= 0; i--)
        {
            FogChunk chunk = FogChunk.All[i];
            if (chunk == null || !chunk.CanBurn) continue;

            if (!chunk.TryGetBurnPoint(origin, forward, range, out Vector3 point))
                continue;

            Vector3 toPoint = point - origin;
            float distance = toPoint.magnitude;

            // If the aim point is across a wall, do not burn the fog behind
            // it. The chunk's own collider is the expected first hit. Once
            // the fog is thin enough to pass through, its collider opens, so
            // skip this test and let the lamp finish the last wisps.
            if (distance > 0.01f && chunk.IsSolid)
            {
                Vector3 direction = toPoint / distance;
                if (Physics.Raycast(origin, direction, out RaycastHit hit,
                        distance + 0.2f, ~0, QueryTriggerInteraction.Ignore) &&
                    !chunk.OwnsCollider(hit.collider))
                {
                    continue;
                }
            }

            float fraction = Time.deltaTime /
                Mathf.Max(0.1f, dissolveSeconds);
            chunk.BurnFraction(fraction, point);
            burned = true;
        }

        return burned;
    }
}
