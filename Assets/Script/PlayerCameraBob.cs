using UnityEngine;

[DefaultExecutionOrder(100)]
public class PlayerCameraBob : MonoBehaviour
{
    [Header("Bobbing Settings")]
    public float bobSpeed = 12f;
    public float bobAmount = 0.05f;
    [Tooltip("Movement speed where bobbing reaches full strength.")]
    public float referenceSpeed = 4.5f;
    [Tooltip("Overall strength of the bob. Lower values keep the camera calmer.")]
    [Range(0f, 1f)] public float bobStrength = 0.72f;
    [Tooltip("Match the bob reference speed to the player controller's top speed.")]
    public bool scaleWithPlayerSpeed = true;
    public Transform playerBody; // The root object that actually moves

    [Header("Footstep Audio")]
    public AudioSource footstepSource;
    public AudioClip[] footstepSounds; // Array so we can add multiple sounds!
    [Tooltip("Optional walking sound played continuously while moving. When assigned, it is used instead of the per-step one-shots.")]
    public AudioClip walkingLoopSound;
    [Range(0f, 1f)] public float footstepVolume = 0.6f;

    private float defaultY;
    private float timer = 0;
    private float smoothedSpeed;
    private bool hasStepped = false;
    private bool walkingLoopActive = false;
    private Vector3 lastPlayerPos;
    private MobilePlayerController playerController;
    private CharacterController characterController;

    private bool IsGrounded
    {
        get
        {
            if (playerController != null) return playerController.IsGrounded;
            if (characterController != null) return characterController.isGrounded;
            return true;
        }
    }

    void Start()
    {
        // Store the camera's starting height
        defaultY = transform.localPosition.y;
        EnsureFootstepSource();
        
        if (playerBody != null) 
        {
            lastPlayerPos = playerBody.position;
            playerController = playerBody.GetComponent<MobilePlayerController>();
            if (playerController == null)
                characterController = playerBody.GetComponent<CharacterController>();

            // The controller's top speed is usually higher than the old 4.5
            // reference, which pinned the bob at full strength. Match it so
            // walking and sprinting read as different intensities.
            if (scaleWithPlayerSpeed && playerController != null)
                referenceSpeed = Mathf.Max(referenceSpeed, playerController.maxMoveSpeed);
        }
    }

    void Update()
    {
        if (playerBody == null) return;

        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f) return;

        // Calculate actual movement speed (Works with ANY joystick or movement code!)
        float speed = Vector3.Distance(playerBody.position, lastPlayerPos) / deltaTime;
        lastPlayerPos = playerBody.position;

        // Smooth the measured speed so the bob never jumps between frames.
        smoothedSpeed = Mathf.Lerp(
            smoothedSpeed, speed, 1f - Mathf.Exp(-10f * deltaTime));

        // Are we moving fast enough to trigger a step?
        if (smoothedSpeed > 0.1f)
        {
            float speedFactor = Mathf.Clamp(
                smoothedSpeed / Mathf.Max(0.01f, referenceSpeed), 0.65f, 1.35f);
            float intensity = Mathf.Clamp01(
                smoothedSpeed / Mathf.Max(0.01f, referenceSpeed));

            // Move the sine wave forward based on speed
            timer += deltaTime * bobSpeed * speedFactor;

            // Calculate the new Y position of the camera
            float amplitude = bobAmount * bobStrength * Mathf.Lerp(0.45f, 1f, intensity);
            float newY = defaultY + Mathf.Sin(timer) * amplitude;
            transform.localPosition = new Vector3(transform.localPosition.x, newY, transform.localPosition.z);

            // No walking audio while airborne: jumps, falls and grapple
            // flights stay silent until the feet are back on the ground.
            if (!IsGrounded)
            {
                StopWalkingLoop();
                hasStepped = false;
            }
            else if (walkingLoopSound != null)
            {
                UpdateWalkingLoop(intensity);
            }
            else
            {
                StopWalkingLoop();

                // Sync the audio: Play a footstep exactly when the camera bobs to the lowest point!
                if (Mathf.Sin(timer) < -0.9f && !hasStepped)
                {
                    PlayFootstep();
                    hasStepped = true;
                }
                else if (Mathf.Sin(timer) > 0f) // Reset the trigger when the head goes back up
                {
                    hasStepped = false;
                }
            }
        }
        else
        {
            // Smoothly return the camera to the center when standing still
            timer = 0;
            hasStepped = false;
            StopWalkingLoop();
            float reset = 1f - Mathf.Exp(-12f * deltaTime);
            float resetY = Mathf.Lerp(transform.localPosition.y, defaultY, reset);
            transform.localPosition = new Vector3(transform.localPosition.x, resetY, transform.localPosition.z);
        }
    }

    void PlayFootstep()
    {
        // Make sure we actually have sounds loaded
        if (footstepSounds == null || footstepSounds.Length == 0) return;
        EnsureFootstepSource();
        if (footstepSource == null) return;

        // Pick a random footstep sound from the list so it doesn't sound repetitive
        int randomIndex = Random.Range(0, footstepSounds.Length);
        AudioClip clip = footstepSounds[randomIndex];
        if (clip == null) return;

        footstepSource.loop = false;
        // Randomize the pitch slightly to make the steps sound natural and human
        footstepSource.pitch = Random.Range(0.85f, 1.15f);
        footstepSource.PlayOneShot(clip, footstepVolume);
    }

    private void UpdateWalkingLoop(float intensity)
    {
        EnsureFootstepSource();
        if (footstepSource == null || walkingLoopSound == null) return;

        if (!footstepSource.isPlaying || footstepSource.clip != walkingLoopSound || !footstepSource.loop)
        {
            footstepSource.clip = walkingLoopSound;
            footstepSource.loop = true;
            footstepSource.pitch = 1f;
            footstepSource.Play();
        }

        // Louder and slightly fuller while sprinting, quieter at a walk.
        footstepSource.volume = footstepVolume * Mathf.Lerp(0.65f, 1f, Mathf.Clamp01(intensity));
        walkingLoopActive = true;
    }

    private void StopWalkingLoop()
    {
        if (!walkingLoopActive || footstepSource == null) return;

        footstepSource.Stop();
        footstepSource.loop = false;
        footstepSource.clip = null;
        walkingLoopActive = false;
    }

    private void EnsureFootstepSource()
    {
        if (footstepSource == null) footstepSource = GetComponent<AudioSource>();
        if (footstepSource == null) footstepSource = gameObject.AddComponent<AudioSource>();

        // Own footsteps are heard from the player's own ears, so play them in 2D.
        footstepSource.playOnAwake = false;
        footstepSource.spatialBlend = 0f;
    }
}