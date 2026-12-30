using UnityEngine;

[RequireComponent(typeof(CharacterController))]
[DefaultExecutionOrder(50)]
public class MobilePlayerController : MonoBehaviour
{
    public static MobilePlayerController instance;

    [Header("Movement")]
    public float maxMoveSpeed = 4.5f;
    [Tooltip("How quickly the player reaches the target speed.")]
    public float acceleration = 10f;
    [Tooltip("How quickly the player slides to a stop.")]
    public float deceleration = 14f;
    [Tooltip("Extra easing time for starts and stops. Higher feels smoother.")]
    [Range(0f, 0.25f)] public float movementSmoothTime = 0.06f;
    [Tooltip("Horizontal control while airborne. 1 = full control.")]
    [Range(0f, 1f)] public float airControl = 0.65f;
    public float gravity = -20f;

    [Header("Jump")]
    [Tooltip("Peak height of a jump in metres.")]
    public float jumpHeight = 1.35f;
    [Tooltip("Grace period after leaving a ledge during which a jump still works.")]
    public float coyoteTime = 0.12f;
    [Tooltip("How early a jump press is remembered before landing.")]
    public float jumpBufferTime = 0.12f;
    [Tooltip("Extra downward gravity for a snappier arc.")]
    public float fallGravityMultiplier = 1.7f;
    public float terminalVelocity = -30f;

    [Header("Dash")]
    [Tooltip("Initial dash speed in metres per second. 26 x 0.2s covers about 3.6 m.")]
    public float dashSpeed = 26f;
    [Tooltip("How long the dash burst lasts, in seconds.")]
    public float dashDuration = 0.2f;
    public float dashCooldown = 0.85f;
    [Tooltip("Fraction of dash speed kept at the end so it blends into running.")]
    [Range(0f, 1f)] public float dashEndSpeed = 0.4f;
    [Tooltip("Camera field-of-view punch while dashing, in degrees.")]
    public float dashFovKick = 8f;
    public float dashFovReturnSpeed = 7f;
    [Tooltip("Camera roll while dashing sideways, in degrees. Leans into the dash.")]
    public float dashTilt = 7f;
    [Tooltip("How quickly the camera rolls into a dash.")]
    public float dashTiltAttackSpeed = 28f;
    [Tooltip("How quickly the dash roll settles back to level.")]
    public float dashTiltReturnSpeed = 7f;
    [Tooltip("Downward camera dip at the start of a dash, in degrees.")]
    public float dashPitchKick = 2.2f;
    [Tooltip("How quickly the dash dip springs back.")]
    public float dashPitchReturnSpeed = 9f;
    [Tooltip("Camera shake angle during the dash, in degrees.")]
    public float dashShakeAngle = 0.45f;
    public float dashShakeFrequency = 32f;

    [Header("Grapple Momentum")]
    [Tooltip("How quickly extra slingshot speed bleeds off in the air when not steering.")]
    public float grappleCarryDrag = 0.8f;
    [Tooltip("How fast the movement stick can steer a slingshot glide.")]
    public float grappleCarrySteer = 2.6f;
    [Tooltip("How quickly slingshot speed settles back to run speed after landing.")]
    public float grappleCarryLandSettle = 8f;

    [Header("Landing Impact")]
    [Tooltip("Downward landing speed needed to trigger impact dust and shake. Normal jumps stay below this.")]
    public float landingImpactMinSpeed = 11.5f;
    [Tooltip("Landing speed at which the shake and dust reach full strength.")]
    public float landingImpactMaxSpeed = 24f;
    [Tooltip("Maximum camera shake rotation in degrees on the hardest landings.")]
    public float landingShakeAngle = 2.2f;
    public float landingShakeFrequency = 24f;
    [Tooltip("How long the landing camera shake lasts, in seconds.")]
    public float landingShakeDuration = 0.38f;
    [Tooltip("How much of the landing shake goes into camera roll.")]
    [Range(0f, 1f)] public float landingShakeRollRatio = 0.55f;
    [Tooltip("VFX pack smoke prefab (VFX_Smoke) spawned where the player hits the ground. " +
             "Leave empty to use the built-in dust effect.")]
    public GameObject landingImpactPrefab;
    [Tooltip("Base scale of the landing smoke effect. Full-strength high falls scale it up by 2.6x.")]
    public float landingImpactEffectScale = 1.6f;
    [Tooltip("Seconds before the landing smoke effect is removed.")]
    public float landingImpactEffectLifetime = 2.6f;

    [Header("Landing Audio (Ground Smash)")]
    [Tooltip("Sound played when a hard landing triggers the ground smash impact.")]
    public AudioClip landingImpactSound;
    [Tooltip("Optional AudioSource. One is added automatically when left empty.")]
    public AudioSource landingImpactAudio;
    [Range(0f, 1f)] public float landingImpactVolume = 0.9f;

    [Header("Power Audio")]
    [Tooltip("Optional AudioSource for power strikes. One is added automatically when left empty.")]
    public AudioSource powerAudio;
    [Tooltip("Default sound played when any power strikes. Used when a power-specific clip is empty.")]
    public AudioClip powerSound;
    [Tooltip("Optional override played when Thunder Lightning strikes.")]
    public AudioClip thunderPowerSound;
    [Tooltip("Optional override played when Fire Blast strikes.")]
    public AudioClip fireBlastPowerSound;
    [Tooltip("Optional override played when Sword Rain strikes.")]
    public AudioClip swordRainPowerSound;
    [Tooltip("Optional override played when Smoke Drain strikes.")]
    public AudioClip smokeDrainPowerSound;
    [Tooltip("Optional override played when Arrow Spikes strikes.")]
    public AudioClip arrowSpikesPowerSound;
    [Range(0f, 1f)] public float powerVolume = 1f;

    [Header("Rain Audio")]
    [Tooltip("Optional looping rain clip played by the weather system. Leave empty to use the built-in generated rain loop.")]
    public AudioClip rainSound;

    [Header("Grapple Audio")]
    [Tooltip("Optional AudioSource for grapple sounds. One is added automatically when left empty.")]
    public AudioSource grappleAudio;
    [Tooltip("Sound played when the grapple rope fires out.")]
    public AudioClip grappleFireSound;
    [Tooltip("Optional looping sound played while the grapple rope is pulling the player. Leave empty for no loop.")]
    public AudioClip grappleLoopSound;
    [Tooltip("Sound played when the grapple lets go.")]
    public AudioClip grappleReleaseSound;
    [Range(0f, 1f)] public float grappleVolume = 1f;

    [Header("Drinking Water Audio")]
    [Tooltip("Optional AudioSource for drinking water. One is added automatically when left empty.")]
    public AudioSource drinkWaterAudio;
    [Tooltip("Sound played when drinking water from the bottle (and at the well when the well has no clip).")]
    public AudioClip drinkWaterSound;
    [Range(0f, 1f)] public float drinkWaterVolume = 0.85f;

    [Header("Look")]
    public float lookSensitivity = 120f;
    [Tooltip("Input smoothing. Lower values make the look respond immediately.")]
    public float lookSmoothTime = 0.014f;
    [Tooltip("Extra smoothing on camera pitch and body yaw. Lower values feel sharper.")]
    [Range(0f, 0.2f)] public float rotationSmoothTime = 0.02f;
    public float maxLookAngle = 80f;

    [Header("Recoil")]
    [Tooltip("How quickly the camera settles back after a shot.")]
    public float recoilReturnSpeed = 11f;
    [Tooltip("Maximum accumulated upward recoil in degrees.")]
    public float maxRecoilPitch = 12f;
    [Tooltip("Maximum accumulated sideways recoil in degrees.")]
    public float maxRecoilYaw = 5f;
    [Tooltip("Field-of-view punch added per shot, in degrees.")]
    public float recoilFovPunch = 2.2f;
    [Tooltip("How quickly the FOV punch settles back.")]
    public float recoilFovReturnSpeed = 9f;

    [Header("References")]
    public Transform cameraHolder;
    public MobileInputManager inputManager;

    [Header("Interaction")]
    public float interactDistance = 3f;

    private CharacterController controller;
    private Camera playerCamera;
    private float baseFieldOfView = 60f;
    private const float ReferenceAspect = 16f / 9f;
    private float recoilPitch;
    private float recoilYaw;
    private float recoilFov;

    // Movement Variables
    private Vector3 currentVelocity;
    private float verticalVelocity;
    private float coyoteTimer;
    private float jumpBufferTimer;
    private float dashTimer;
    private float dashCooldownTimer;
    private Vector3 dashDirection;
    private float dashFov;

    // Grapple support: PlayerGrapple drives externalVelocity while the rope is
    // attached, and AddImpulse hands slingshot momentum back to normal movement.
    private bool externalMotionActive;
    private Vector3 externalVelocity;
    private bool carryMomentum;
    private bool skipJumpDashInput;

    // Dash camera feel. The FOV punch already existed; these add a short roll
    // and dip so a dash reads as a physical burst, not just a speed change.
    private float dashEffectTimer;
    private float dashRoll;
    private float dashRollTarget;
    private float dashPitchOffset;
    private float dashShakeRoll;
    private float dashShakePitch;
    private float dashShakeYaw;

    // Landing impact feel. Triggered only on hard falls (faster than a normal
    // jump) and applied on top of look/dash/recoil in HandleLook().
    private bool wasGrounded;
    private float landingShakeTime;
    private float landingShakeStrength;
    private float landingShakePitch;
    private float landingShakeYaw;
    private float landingShakeRoll;

    // Look Variables
    private float xRotation;
    private Vector2 lookVelocity;
    private Vector2 currentLookDelta;
    private float smoothedPitch;
    private float pitchVelocity;
    private float targetYaw;
    private float smoothedYaw;
    private float yawVelocity;

    void Awake()
    {
        if (instance == null) instance = this;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Start()
    {
        controller = GetComponent<CharacterController>();
        wasGrounded = controller != null && controller.isGrounded;
        
        if (inputManager == null)
        {
            inputManager = Object.FindFirstObjectByType<MobileInputManager>();
        }

        if (playerCamera == null)
            playerCamera = cameraHolder != null ? cameraHolder.GetComponent<Camera>() : GetComponentInChildren<Camera>();

        if (playerCamera != null)
        {
            baseFieldOfView = playerCamera.fieldOfView;
            playerCamera.fieldOfView = GetAdaptedBaseFieldOfView();
        }

        targetYaw = smoothedYaw = transform.eulerAngles.y;
        smoothedPitch = xRotation;
    }

    void Update()
    {
        // The game-over screen freezes time, but keep the controller quiet too.
        if (PlayerVitals.instance != null && PlayerVitals.instance.isDead) return;
        if (Time.timeScale <= 0f) return;

        float deltaTime = Time.deltaTime;

        // Look first so movement follows this frame's facing direction.
        HandleLook();
        HandleJumpAndDashInput(deltaTime);
        HandleMovement(deltaTime);
        UpdateRecoil(deltaTime);
        UpdateDashCameraEffect(deltaTime);
        UpdateLandingShake(deltaTime);
        UpdateCameraFov(deltaTime);
    }

    private void HandleJumpAndDashInput(float deltaTime)
    {
        dashCooldownTimer = Mathf.Max(0f, dashCooldownTimer - deltaTime);
        jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - deltaTime);

        if (skipJumpDashInput)
        {
            // The grapple consumed this frame's jump/dash press as a slingshot
            // release; don't also start a dash or buffer a normal jump.
            skipJumpDashInput = false;
            jumpBufferTimer = 0f;
            return;
        }

        if (inputManager == null) return;

        if (inputManager.JumpPressed)
            jumpBufferTimer = jumpBufferTime;

        if (inputManager.DashPressed)
            TryStartDash();
    }

    private void TryStartDash()
    {
        if (dashTimer > 0f || dashCooldownTimer > 0f) return;

        // Dash toward the stick if it is pushed, otherwise straight ahead.
        Vector2 input = inputManager != null ? inputManager.MoveInput : Vector2.zero;
        Vector3 direction = transform.right * input.x + transform.forward * input.y;
        if (direction.sqrMagnitude < 0.01f)
            direction = transform.forward;

        dashDirection = direction.normalized;
        dashTimer = dashDuration;
        dashCooldownTimer = dashCooldown;
        dashFov = dashFovKick;

        // Lean into a sideways dash and add a quick dip at the start.
        dashRollTarget = -input.x * dashTilt;
        dashPitchOffset = dashPitchKick;
        dashEffectTimer = dashDuration;
    }

    void HandleMovement(float deltaTime)
    {
        if (externalMotionActive)
        {
            // The rope owns movement while attached. Ease the stored run speed
            // out so letting go does not snap back to old ground input.
            float settle = 1f - Mathf.Exp(-12f * deltaTime);
            currentVelocity = Vector3.Lerp(currentVelocity, Vector3.zero, settle);
            verticalVelocity = 0f;
            coyoteTimer = 0f;
            dashTimer = Mathf.Max(0f, dashTimer - deltaTime);
            controller.Move(externalVelocity * deltaTime);
            wasGrounded = controller.isGrounded;
            return;
        }

        // Reads ONLY from the Left UI Joystick
        Vector2 input = Vector2.zero;
        if (inputManager != null)
        {
            input = inputManager.MoveInput;
        }

        // Calculate movement relative to player orientation
        Vector3 moveDirection = transform.right * input.x + transform.forward * input.y;
        if (moveDirection.sqrMagnitude > 1f)
            moveDirection.Normalize();

        bool hasInput = input.sqrMagnitude > 0.01f;
        bool grounded = controller.isGrounded;

        if (dashTimer > 0f)
        {
            // Full speed on the first frame, then ease out so the burst blends
            // into the player's normal run instead of stopping dead.
            float progress = 1f - Mathf.Clamp01(dashTimer / Mathf.Max(0.0001f, dashDuration));
            float eased = progress * progress * (3f - 2f * progress);
            float speed = Mathf.Lerp(dashSpeed, dashSpeed * dashEndSpeed, eased);
            currentVelocity = dashDirection * speed;
            dashTimer = Mathf.Max(0f, dashTimer - deltaTime);
        }
        else if (carryMomentum)
        {
            // Slingshot coasting: keep the launch momentum while airborne and
            // let the stick steer it gently. Landing hands control back to
            // normal running; a buffered jump still launches at full speed.
            float speed = currentVelocity.magnitude;
            Vector3 direction = speed > 0.01f ? currentVelocity / speed : transform.forward;
            bool aboutToJump = grounded && jumpBufferTimer > 0f && coyoteTimer > 0f;

            if (hasInput && moveDirection.sqrMagnitude > 0.0001f)
            {
                direction = Vector3.Slerp(direction, moveDirection.normalized,
                    1f - Mathf.Exp(-grappleCarrySteer * deltaTime));
            }

            if (grounded && !aboutToJump)
            {
                speed = Mathf.Lerp(speed, maxMoveSpeed,
                    1f - Mathf.Exp(-grappleCarryLandSettle * deltaTime));
                if (speed <= maxMoveSpeed * 1.05f) carryMomentum = false;
            }
            else if (!hasInput)
            {
                // Ease toward run speed instead of zero, so the glide keeps
                // carrying across the whole jump without holding the stick.
                speed = Mathf.Lerp(speed, maxMoveSpeed,
                    1f - Mathf.Exp(-grappleCarryDrag * deltaTime));
            }

            currentVelocity = direction * speed;
        }
        else
        {
            // Exponential smoothing is frame-rate independent and never
            // overshoots, so starts, stops and direction changes stay smooth.
            Vector3 targetVelocity = moveDirection * maxMoveSpeed;
            float response = hasInput ? acceleration : deceleration;
            if (!grounded) response *= airControl;

            float smoothTime = 1f / Mathf.Max(0.01f, response) + movementSmoothTime;
            float blend = 1f - Mathf.Exp(-deltaTime / Mathf.Max(0.0001f, smoothTime));
            currentVelocity = Vector3.Lerp(currentVelocity, targetVelocity, blend);
        }

        // Ground stick and jump timing. Coyote time and a jump buffer make
        // taps near ledges and landings feel reliable instead of eaten.
        if (grounded)
        {
            if (verticalVelocity < 0f) verticalVelocity = -2f;
            coyoteTimer = coyoteTime;
        }
        else
        {
            coyoteTimer = Mathf.Max(0f, coyoteTimer - deltaTime);
        }

        if (jumpBufferTimer > 0f && coyoteTimer > 0f)
        {
            verticalVelocity = Mathf.Sqrt(
                2f * Mathf.Abs(gravity) * Mathf.Max(0.1f, jumpHeight));
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
        }

        // Falling gets extra gravity for a snappier, less floaty arc.
        float appliedGravity = verticalVelocity < 0f
            ? gravity * fallGravityMultiplier
            : gravity;
        verticalVelocity = Mathf.Max(terminalVelocity, verticalVelocity + appliedGravity * deltaTime);

        Vector3 finalVelocity = currentVelocity + (Vector3.up * verticalVelocity);
        Vector3 positionBeforeMove = transform.position;
        float attemptedSpeed = finalVelocity.magnitude;
        controller.Move(finalVelocity * deltaTime);
        HandleLanding(positionBeforeMove, attemptedSpeed, deltaTime);
    }

    private void HandleLanding(Vector3 positionBeforeMove, float attemptedSpeed, float deltaTime)
    {
        if (controller == null) return;

        if (!controller.isGrounded)
        {
            wasGrounded = false;
            return;
        }

        bool justLanded = !wasGrounded;
        wasGrounded = true;
        if (!justLanded) return;

        // Ignore teleports / respawns where the player jumps far in one frame.
        float moved = (transform.position - positionBeforeMove).magnitude;
        float expected = attemptedSpeed * Mathf.Max(0f, deltaTime);
        if (moved > Mathf.Max(2.5f, expected * 3f + 0.5f)) return;

        float impactSpeed = Mathf.Max(0f, -verticalVelocity);
        float minSpeed = Mathf.Max(0.1f, landingImpactMinSpeed);
        if (impactSpeed < minSpeed) return;

        float maxSpeed = Mathf.Max(minSpeed + 0.1f, landingImpactMaxSpeed);
        float strength = Mathf.Clamp01(Mathf.InverseLerp(minSpeed, maxSpeed, impactSpeed));
        TriggerLandingImpact(strength);
    }

    private void TriggerLandingImpact(float strength)
    {
        if (controller != null)
        {
            Vector3 feet = new Vector3(transform.position.x,
                controller.bounds.min.y + 0.03f, transform.position.z);

            if (landingImpactPrefab != null)
                SpawnLandingSmoke(feet, strength);
            else
                CombatVfx.SpawnLandingImpact(feet, strength);
        }

        PlayLandingImpactSound(strength);

        landingShakeStrength = Mathf.Lerp(0.6f, 1f, strength);
        float duration = Mathf.Max(0.05f, landingShakeDuration);
        landingShakeTime = duration * Mathf.Lerp(0.75f, 1.15f, strength);
    }

    private void PlayLandingImpactSound(float strength)
    {
        if (landingImpactSound == null) return;

        if (landingImpactAudio == null)
        {
            landingImpactAudio = GetComponent<AudioSource>();
            if (landingImpactAudio == null)
                landingImpactAudio = gameObject.AddComponent<AudioSource>();
        }

        float t = Mathf.Clamp01(strength);
        landingImpactAudio.playOnAwake = false;
        landingImpactAudio.spatialBlend = 1f;
        landingImpactAudio.pitch = Mathf.Lerp(1.05f, 0.9f, t);
        landingImpactAudio.PlayOneShot(landingImpactSound,
            landingImpactVolume * Mathf.Lerp(0.65f, 1f, t));
    }

    /// <summary>
    /// Plays the strike sound for a power. Uses the power-specific clip when
    /// assigned, otherwise falls back to the shared powerSound.
    /// </summary>
    public void PlayPowerSound(PowerType type)
    {
        AudioClip clip = GetPowerSound(type);
        if (clip == null) clip = powerSound;
        if (clip == null) return;

        if (powerAudio == null)
        {
            powerAudio = GetComponent<AudioSource>();
            if (powerAudio == null) powerAudio = gameObject.AddComponent<AudioSource>();
        }

        powerAudio.playOnAwake = false;
        powerAudio.spatialBlend = 1f;
        powerAudio.PlayOneShot(clip, powerVolume);
    }

    private AudioClip GetPowerSound(PowerType type)
    {
        switch (type)
        {
            case PowerType.ThunderLightning: return thunderPowerSound;
            case PowerType.FireBlast: return fireBlastPowerSound;
            case PowerType.SwordRain: return swordRainPowerSound;
            case PowerType.SmokeDrain: return smokeDrainPowerSound;
            case PowerType.ArrowSpikes: return arrowSpikesPowerSound;
            default: return null;
        }
    }

    private void EnsureGrappleAudio()
    {
        if (grappleAudio == null)
        {
            grappleAudio = GetComponent<AudioSource>();
            if (grappleAudio == null) grappleAudio = gameObject.AddComponent<AudioSource>();
        }
        grappleAudio.playOnAwake = false;
        grappleAudio.spatialBlend = 1f;
    }

    /// <summary>Plays the one-shot sound for firing the grapple rope.</summary>
    public void PlayGrappleFireSound()
    {
        if (grappleFireSound == null) return;
        EnsureGrappleAudio();
        grappleAudio.PlayOneShot(grappleFireSound, grappleVolume);
    }

    /// <summary>Starts the looping grapple rope sound, if one is assigned.</summary>
    public void StartGrappleLoop()
    {
        if (grappleLoopSound == null) return;
        EnsureGrappleAudio();
        grappleAudio.loop = true;
        grappleAudio.clip = grappleLoopSound;
        grappleAudio.volume = grappleVolume;
        grappleAudio.Play();
    }

    /// <summary>Stops the looping grapple rope sound.</summary>
    public void StopGrappleLoop()
    {
        if (grappleAudio == null || !grappleAudio.loop) return;
        grappleAudio.loop = false;
        grappleAudio.Stop();
        grappleAudio.clip = null;
    }

    /// <summary>Plays the one-shot sound for letting go of the grapple.</summary>
    public void PlayGrappleReleaseSound()
    {
        if (grappleReleaseSound == null) return;
        EnsureGrappleAudio();
        grappleAudio.PlayOneShot(grappleReleaseSound, grappleVolume);
    }

    /// <summary>Plays the drinking-water sound in 2D since it comes from the player.</summary>
    public void PlayDrinkWaterSound()
    {
        if (drinkWaterSound == null) return;

        if (drinkWaterAudio == null)
        {
            drinkWaterAudio = GetComponent<AudioSource>();
            if (drinkWaterAudio == null)
                drinkWaterAudio = gameObject.AddComponent<AudioSource>();
        }

        drinkWaterAudio.playOnAwake = false;
        drinkWaterAudio.spatialBlend = 0f;
        drinkWaterAudio.PlayOneShot(drinkWaterSound, drinkWaterVolume);
    }

    /// <summary>
    /// Spawns the authored smoke explosion at the player's feet as a one-shot
    /// effect. The prefab loops by default, so every system is switched to a
    /// single burst and cleaned up after its particles have faded.
    /// </summary>
    private void SpawnLandingSmoke(Vector3 feet, float strength)
    {
        GameObject effect = Instantiate(landingImpactPrefab,
            feet + Vector3.up * 0.02f, Quaternion.identity);
        effect.name = "LandingSmokeAOE";

        // Scale the whole effect so the shockwave radius grows strongly with
        // fall height: a medium drop stays tidy, high falls fill the floor.
        float fall = Mathf.Clamp01(strength);
        float radiusMultiplier = Mathf.Lerp(0.9f, 2.6f, Mathf.Pow(fall, 1.15f));
        float scale = Mathf.Max(0.01f, landingImpactEffectScale) * radiusMultiplier;
        effect.transform.localScale = Vector3.one * scale;

        ParticleSystem[] systems =
            effect.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < systems.Length; i++)
        {
            ParticleSystem system = systems[i];
            if (system == null) continue;

            ParticleSystem.MainModule main = system.main;
            main.loop = false;
            main.playOnAwake = true;
            system.Play();
        }

        TransientVfx cleanup = effect.AddComponent<TransientVfx>();
        cleanup.lifetime = Mathf.Max(0.5f, landingImpactEffectLifetime);
    }

    private void UpdateLandingShake(float deltaTime)
    {
        if (landingShakeTime <= 0f)
        {
            landingShakePitch = 0f;
            landingShakeYaw = 0f;
            landingShakeRoll = 0f;
            return;
        }

        landingShakeTime = Mathf.Max(0f, landingShakeTime - deltaTime);
        float duration = Mathf.Max(0.05f, landingShakeDuration);
        float falloff = Mathf.Clamp01(landingShakeTime / duration);
        float amplitude = landingShakeAngle * landingShakeStrength * falloff * falloff;

        float phase = Time.time * Mathf.Max(1f, landingShakeFrequency) * Mathf.PI * 2f;
        landingShakePitch = Mathf.Sin(phase) * amplitude;
        landingShakeYaw = Mathf.Sin(phase * 0.63f + 0.9f) * amplitude * 0.55f;
        landingShakeRoll = Mathf.Cos(phase * 0.81f + 0.35f) * amplitude * landingShakeRollRatio;

        if (landingShakeTime <= 0f)
        {
            landingShakePitch = 0f;
            landingShakeYaw = 0f;
            landingShakeRoll = 0f;
        }
    }

    /// <summary>True when a dash can be started (used to dim the UI button).</summary>
    public bool CanDash => dashTimer <= 0f && dashCooldownTimer <= 0f;

    /// <summary>True while the character controller is touching the ground.</summary>
    public bool IsGrounded => controller != null && controller.isGrounded;

    /// <summary>Cooldown remaining as 0..1 for the dash button ring/fill.</summary>
    public float DashCooldownFraction =>
        dashCooldown > 0.0001f ? Mathf.Clamp01(dashCooldownTimer / dashCooldown) : 0f;

    /// <summary>
    /// Used by PlayerGrapple while a rope is attached. Replaces normal
    /// locomotion (including gravity and dashing) with the supplied velocity.
    /// </summary>
    public void SetExternalMotion(Vector3 velocity)
    {
        externalMotionActive = true;
        externalVelocity = velocity;
        carryMomentum = false;
    }

    /// <summary>Hands movement back to the normal controller.</summary>
    public void ClearExternalMotion()
    {
        if (externalMotionActive) skipJumpDashInput = true;
        externalMotionActive = false;
        externalVelocity = Vector3.zero;
    }

    /// <summary>
    /// Adds a burst of velocity, e.g. the slingshot kick when releasing a
    /// grapple rope. Horizontal speed above run speed is carried through the
    /// air instead of being bled off by normal ground acceleration.
    /// </summary>
    public void AddImpulse(Vector3 impulse)
    {
        currentVelocity += new Vector3(impulse.x, 0f, impulse.z);
        verticalVelocity = Mathf.Clamp(verticalVelocity + impulse.y, terminalVelocity, 26f);
        if (currentVelocity.magnitude > maxMoveSpeed * 1.05f)
            carryMomentum = true;
    }

    void HandleLook()
    {
        if (cameraHolder == null) return;

        // Touch drags / virtual stick come in as a sustained rate; PC mouse
        // look arrives as an already-scaled per-frame rotation in degrees.
        Vector2 lookInput = Vector2.zero;
        Vector2 lookDelta = Vector2.zero;
        if (inputManager != null)
        {
            lookInput = inputManager.LookInput;
            lookDelta = inputManager.LookDeltaInput;
        }

        // Smooth joystick look input
        currentLookDelta = Vector2.SmoothDamp(
            currentLookDelta, lookInput, ref lookVelocity, lookSmoothTime);

        float deltaTime = Time.deltaTime;

        // Vertical look (Camera pitch)
        xRotation -= currentLookDelta.y * lookSensitivity * deltaTime + lookDelta.y;
        xRotation = Mathf.Clamp(xRotation, -maxLookAngle, maxLookAngle);

        // Horizontal look (Player body yaw). Keep a target yaw and ease the
        // body toward it so quick drags do not snap the whole character.
        targetYaw += currentLookDelta.x * lookSensitivity * deltaTime + lookDelta.x;

        // Snap back if another system teleported or turned the player.
        float bodyYaw = transform.eulerAngles.y;
        if (Mathf.Abs(Mathf.DeltaAngle(bodyYaw, smoothedYaw)) > 15f)
        {
            targetYaw = bodyYaw;
            smoothedYaw = bodyYaw;
            yawVelocity = 0f;
        }

        float smoothTime = Mathf.Max(0.001f, rotationSmoothTime);
        // PC mouse look should track the hand directly instead of trailing.
        if (ControlScheme.IsPcMode)
            smoothTime = Mathf.Min(smoothTime, 0.004f);
        smoothedPitch = Mathf.SmoothDampAngle(
            smoothedPitch, xRotation, ref pitchVelocity,
            smoothTime, Mathf.Infinity, Time.deltaTime);
        smoothedYaw = Mathf.SmoothDampAngle(
            smoothedYaw, targetYaw, ref yawVelocity,
            smoothTime, Mathf.Infinity, Time.deltaTime);

        cameraHolder.localRotation = Quaternion.Euler(
            smoothedPitch + recoilPitch + dashPitchOffset + dashShakePitch + landingShakePitch,
            recoilYaw + dashShakeYaw + landingShakeYaw,
            dashRoll + dashShakeRoll + landingShakeRoll);
        transform.rotation = Quaternion.Euler(0f, smoothedYaw, 0f);
    }

    /// <summary>
    /// Adds a camera kick. The pitch kicks up immediately and springs back, so
    /// each shot is felt without permanently stealing the player's aim.
    /// </summary>
    public void AddRecoil(float pitchKick, float yawKick)
    {
        recoilPitch = Mathf.Clamp(recoilPitch + pitchKick, -maxRecoilPitch, maxRecoilPitch);
        recoilYaw = Mathf.Clamp(recoilYaw + yawKick, -maxRecoilYaw, maxRecoilYaw);
        recoilFov = Mathf.Clamp(recoilFov + recoilFovPunch, 0f, 8f);
    }

    private void UpdateRecoil(float deltaTime)
    {
        if (deltaTime <= 0f) return;

        float returnLerp = 1f - Mathf.Exp(-recoilReturnSpeed * deltaTime);
        recoilPitch = Mathf.Lerp(recoilPitch, 0f, returnLerp);
        recoilYaw = Mathf.Lerp(recoilYaw, 0f, returnLerp);

        float fovLerp = 1f - Mathf.Exp(-recoilFovReturnSpeed * deltaTime);
        recoilFov = Mathf.Lerp(recoilFov, 0f, fovLerp);
    }

    private void UpdateDashCameraEffect(float deltaTime)
    {
        if (deltaTime <= 0f) return;

        dashEffectTimer = Mathf.Max(0f, dashEffectTimer - deltaTime);
        bool active = dashEffectTimer > 0f;

        // Roll into the dash quickly, then settle back once it ends.
        float rollSpeed = active ? dashTiltAttackSpeed : dashTiltReturnSpeed;
        float targetRoll = active ? dashRollTarget : 0f;
        dashRoll = Mathf.Lerp(
            dashRoll, targetRoll, 1f - Mathf.Exp(-rollSpeed * deltaTime));

        // The dip springs back immediately so the camera keeps a clean aim.
        dashPitchOffset = Mathf.Lerp(
            dashPitchOffset, 0f,
            1f - Mathf.Exp(-dashPitchReturnSpeed * deltaTime));

        // A short, fading shake sells the speed of the burst.
        float strength = dashShakeAngle * Mathf.Clamp01(
            dashEffectTimer / Mathf.Max(0.0001f, dashDuration));
        float phase = Time.time * dashShakeFrequency * Mathf.PI * 2f;
        dashShakeRoll = Mathf.Sin(phase) * strength;
        dashShakePitch = Mathf.Cos(phase * 0.7f) * strength * 0.35f;
        dashShakeYaw = Mathf.Sin(phase * 0.55f + 1.3f) * strength * 0.25f;
    }

    /// <summary>
    /// Keeps the horizontal view consistent on screens narrower than 16:9
    /// (16:10, 3:2 and 4:3 tablets). Unity's fieldOfView is vertical, so on
    /// narrower aspect ratios the vertical FOV is widened just enough to
    /// preserve the 16:9 horizontal coverage. Wider screens keep the authored
    /// vertical FOV and simply reveal more to the sides.
    /// </summary>
    private float GetAdaptedBaseFieldOfView()
    {
        float aspect = Screen.width / (float)Mathf.Max(1, Screen.height);
        if (aspect <= 0.01f || aspect >= ReferenceAspect - 0.001f)
            return baseFieldOfView;

        float halfHorizontal = Mathf.Atan(Mathf.Tan(baseFieldOfView * 0.5f * Mathf.Deg2Rad) * ReferenceAspect);
        float adapted = Mathf.Atan(Mathf.Tan(halfHorizontal) / aspect) * 2f * Mathf.Rad2Deg;
        return Mathf.Clamp(adapted, baseFieldOfView, 100f);
    }

    private void UpdateCameraFov(float deltaTime)
    {
        if (playerCamera == null) return;

        dashFov = Mathf.Lerp(
            dashFov, 0f, 1f - Mathf.Exp(-dashFovReturnSpeed * deltaTime));
        playerCamera.fieldOfView = GetAdaptedBaseFieldOfView() + dashFov - recoilFov;
    }

    public void Interact()
    {
        // While a power is armed this HUD button is STRIKE, not Interact.
        PowerController power = PowerController.instance;
        if (power != null && power.HandleInteractButton()) return;

        DoInteract();
    }

    void DoInteract()
    {
        if (cameraHolder == null) return;

        Ray ray = new Ray(cameraHolder.position, cameraHolder.forward);
        RaycastHit hit;

        if (!Physics.Raycast(ray, out hit, interactDistance)) return;

        GameObject interactedObject = hit.collider.gameObject;

        // Aiming at a child collider (handle, shelf, etc.) should still interact
        // with the object that actually owns the behaviour.
        OvenFuel oven = hit.collider.GetComponentInParent<OvenFuel>();
        if (oven != null && oven.TryInsertHeldWood()) return;

        Door door = hit.collider.GetComponentInParent<Door>();
        if (door != null)
        {
            door.Interact();
            return;
        }

        IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();
        if (interactable != null)
            interactable.Interact();
        else
            interactedObject.SendMessage("Interact", SendMessageOptions.DontRequireReceiver);

        // Weapons are equipped by their own pickup component; treating them as
        // generic holdables would immediately report "hands are full".
        // Interactables such as the pot and cooked dishes already put
        // themselves in the hand, so only run the generic hold for objects
        // that did not claim the hand during Interact().
        if (interactedObject.CompareTag("Holdable") &&
            interactedObject.GetComponent<WeaponPickup>() == null &&
            PlayerInventory.instance != null &&
            PlayerInventory.instance.currentlyHeldModel != interactedObject)
        {
            PlayerInventory.instance.HoldPhysicalItem(interactedObject);
            Debug.Log("Physically holding the item: " + interactedObject.name);
        }
    }
}