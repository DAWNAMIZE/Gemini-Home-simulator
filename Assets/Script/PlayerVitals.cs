using UnityEngine;
using UnityEngine.UI; // Required for the Screen Overlay

public class PlayerVitals : MonoBehaviour
{
    public static PlayerVitals instance;

    [Header("Health (The Master Stat)")]
    public float maxHealth = 100f;
    public float currentHealth;
    public bool isDead = false;

    [Header("Survival Stats (0 to 100)")]
    public float hunger = 100f;   
    public float thirst = 100f;   
    public float hygiene = 100f;  
    public float stress = 0f;     

    [Header("Decay Rates")]
    public float hungerRate = 0.3f;   
    public float thirstRate = 0.5f;   
    public float hygieneRate = 0.1f;
    public float stressRatePassive = 0.1f; 

    [Header("Low-Stat Health Penalty")]
    [Tooltip("Below this fraction (0-1) a survival stat starts draining health.")]
    [Range(0f, 1f)] public float lowStatThreshold = 0.5f;
    [Tooltip("Health lost per second for each survival stat at zero. Stats below the threshold drain faster as they fall.")]
    public float lowStatHealthDrain = 0.25f;

    [Header("Screen Effects (The Feedback)")] // NEW SECTION
    public Image bloodOverlay;       // Drag a Red Panel here
    public AudioSource heartbeatSFX; // Drag a Heartbeat loop here
    public AudioSource coughSFX;     // Drag a Cough sound here
    public AudioSource stomachSFX;   // Drag a Growl sound here

    [Header("Hit Audio")]
    [Tooltip("Sound played when the player takes a hit from an enemy or hazard.")]
    public AudioClip hitSound;
    [Tooltip("Optional AudioSource. One is added automatically when left empty.")]
    public AudioSource hitAudio;
    [Range(0f, 1f)] public float hitVolume = 1f;

    // Private timers for sounds
    private float nextCoughTime = 0f;
    private float nextGrowlTime = 0f;
    private float nextHitSoundTime = 0f;
    private DayNightCycle sunSystem;

    void Awake()
    {
        if (instance == null) instance = this;
    }

    void Start()
    {
        currentHealth = maxHealth;
        sunSystem = DayNightCycle.instance;
        
        // Ensure overlay starts invisible
        if (bloodOverlay != null) 
            bloodOverlay.color = new Color(1, 0, 0, 0);
    }

    void Update()
    {
        if (isDead) return;

        HandleDecay();
        CheckHealthImpact();
        UpdateScreenEffects(); // NEW: Handle the visuals/audio
    }

    void HandleDecay()
    {
        hunger -= hungerRate * Time.deltaTime;
        thirst -= thirstRate * Time.deltaTime;
        hygiene -= hygieneRate * Time.deltaTime;

        // Stress Logic
        if (sunSystem != null && !sunSystem.IsDaytime)
            stress += (stressRatePassive * 2f) * Time.deltaTime; 
        else
            stress -= stressRatePassive * Time.deltaTime; 

        // Clamp values
        hunger = Mathf.Clamp(hunger, 0, 100);
        thirst = Mathf.Clamp(thirst, 0, 100);
        hygiene = Mathf.Clamp(hygiene, 0, 100);
        stress = Mathf.Clamp(stress, 0, 100);
    }

    void CheckHealthImpact()
    {
        // Critical damage at zero.
        float drain = 0f;
        if (hunger <= 0) drain += 1f * Time.deltaTime;
        if (thirst <= 0) drain += 3f * Time.deltaTime;
        if (stress >= 100) drain += 0.5f * Time.deltaTime;

        // Once a survival level drops below the threshold, health starts
        // draining even before the stat bottoms out. Each low stat adds its
        // own penalty, so neglecting several needs is much more dangerous.
        float penalty = LowStatPenalty(hunger) +
                        LowStatPenalty(thirst) +
                        LowStatPenalty(hygiene) +
                        LowStatPenalty(Sanity);

        drain += penalty * Time.deltaTime;

        // Route the drain through TakeDamage so the health-reduction VFX and
        // death handling stay consistent with hostile damage.
        if (drain > 0f) TakeDamage(drain);
    }

    private float LowStatPenalty(float value)
    {
        float threshold = Mathf.Clamp01(lowStatThreshold) * 100f;
        if (threshold <= 0f || value >= threshold) return 0f;

        float severity = Mathf.Clamp01((threshold - value) / threshold);

        // Start at half strength right below the threshold and climb to the
        // full per-second drain at zero.
        return lowStatHealthDrain * Mathf.Lerp(0.5f, 1f, severity);
    }

    // --- NEW: THE SCREEN EFFECTS ---
    void UpdateScreenEffects()
    {
        // 1. BLOOD OVERLAY (Visual)
        // Only show if Health is below 40%
        if (bloodOverlay != null)
        {
            float alpha = 0f;
            if (currentHealth < 40f)
            {
                // The lower the health, the redder the screen (0 to 1)
                alpha = 1f - (currentHealth / 40f); 
            }
            
            // Apply the alpha
            bloodOverlay.color = new Color(1f, 0f, 0f, alpha);
        }

        // 2. HEARTBEAT (Audio)
        // Volume gets louder as you die
        if (heartbeatSFX != null)
        {
            if (currentHealth < 40f)
            {
                if (!heartbeatSFX.isPlaying) heartbeatSFX.Play();
                // Volume goes from 0.0 to 1.0 based on health
                heartbeatSFX.volume = 1f - (currentHealth / 40f);
            }
            else
            {
                if (heartbeatSFX.isPlaying) heartbeatSFX.Stop();
            }
        }

        // 3. THIRST COUGH (Audio)
        if (thirst < 15f && coughSFX != null && Time.time > nextCoughTime)
        {
            coughSFX.Play();
            nextCoughTime = Time.time + Random.Range(5f, 15f); // Cough every 5-15 seconds
        }

        // 4. HUNGER GROWL (Audio)
        if (hunger < 15f && stomachSFX != null && Time.time > nextGrowlTime)
        {
            stomachSFX.Play();
            nextGrowlTime = Time.time + Random.Range(10f, 20f); // Growl every 10-20 seconds
        }
    }

    public void Eat(float amount) => hunger = Mathf.Clamp(hunger + amount, 0, 100);
    public void Drink(float amount) => thirst = Mathf.Clamp(thirst + amount, 0, 100);
    public void Clean(float amount) => hygiene = Mathf.Clamp(hygiene + amount, 0, 100);
    public void RestoreSanity(float amount) => stress = Mathf.Clamp(stress - amount, 0, 100);

    /// <summary>Sanity is the inverse of stress: 0 stress = 100 sanity.</summary>
    public float Sanity => Mathf.Clamp(100f - stress, 0f, 100f);

    /// <summary>Restores health (used when eating a finished dish).</summary>
    public void Heal(float amount)
    {
        if (isDead || amount <= 0f) return;

        float before = currentHealth;
        currentHealth = Mathf.Clamp(currentHealth + amount, 0f, maxHealth);
        if (currentHealth > before) PlayerStatusVfx.NotifyHealed(this);
    }

    /// <summary>Applies hostile damage (enemy projectile hits).</summary>
    public void TakeDamage(float amount)
    {
        if (isDead || amount <= 0f) return;

        float before = currentHealth;
        currentHealth = Mathf.Clamp(currentHealth - amount, 0f, maxHealth);
        if (currentHealth < before)
        {
            PlayerStatusVfx.NotifyDamaged(this);
            // Ignore tiny per-frame survival/fog drain ticks; real hits are >= 1.
            if (amount >= 1f) PlayHitSound();
        }
        if (currentHealth <= 0f) Die();
    }

    private void PlayHitSound()
    {
        if (hitSound == null || Time.time < nextHitSoundTime) return;
        nextHitSoundTime = Time.time + 0.15f;

        if (hitAudio == null)
        {
            hitAudio = GetComponent<AudioSource>();
            if (hitAudio == null) hitAudio = gameObject.AddComponent<AudioSource>();
        }

        hitAudio.playOnAwake = false;
        hitAudio.spatialBlend = 0f;
        hitAudio.PlayOneShot(hitSound, hitVolume);
    }

    /// <summary>Lowers hygiene when the player gets dirty.</summary>
    public void AddDirt(float amount)
    {
        hygiene = Mathf.Clamp(hygiene - amount, 0f, 100f);
    }

    void Die()
    {
        if (isDead) return;

        isDead = true;
        currentHealth = 0f;

        // Optional: Make screen fully black or red here
        if (bloodOverlay != null) bloodOverlay.color = Color.black; 

        if (GameManager.instance != null)
            GameManager.instance.TriggerGameOver();

        Debug.Log("PLAYER DIED");
    }
}