using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Reusable gateway prefab for challenge scenes. The portal idles with a
/// swirling rift, pulsing light and a low drone. Interacting with it loads
/// <see cref="destinationSceneName"/> when that scene is in Build Settings;
/// until a destination is assigned it stays dormant and tells the player so.
/// </summary>
[DisallowMultipleComponent]
public class ChallengePortal : MonoBehaviour, IInteractable
{
    [Header("Gateway")]
    [Tooltip("Scene name from Build Settings. Leave empty while the challenge scene does not exist yet.")]
    public string destinationSceneName = "";

    public string portalName = "THE HOLLOW GATE";
    public string dormantMessage = "The portal is dormant. Its destination has not been bound yet.";
    public bool gatewayEnabled = true;

    [Header("Visual References")]
    public Transform riftSurface;
    public Transform runeRing;
    public Light portalLight;
    public Light rimLight;
    public ParticleSystem vortex;
    public ParticleSystem embers;

    [Header("Animation")]
    [Tooltip("Point-light intensity at the centre of the rift.")]
    public float lightBaseIntensity = 3.8f;
    public float rimBaseIntensity = 1.8f;
    public float pulseSpeed = 0.65f;
    public float flickerAmount = 0.30f;
    public float runeSpinSpeed = 14f;
    public float proximityRadius = 8f;

    [Header("Audio")]
    [Range(0f, 1f)] public float droneVolume = 0.32f;

    private AudioSource droneSource;
    private AudioClip generatedDrone;
    private Transform player;
    private float noiseSeed;

    void Awake()
    {
        noiseSeed = Random.value * 100f;

        if (portalLight != null && portalLight.intensity > 0.01f)
            lightBaseIntensity = portalLight.intensity;

        if (rimLight != null && rimLight.intensity > 0.01f)
            rimBaseIntensity = rimLight.intensity;

        BuildDrone();
    }

    void Start()
    {
        AcquirePlayer();
    }

    void Update()
    {
        float time = Time.time;
        float pulse = 0.78f + Mathf.PerlinNoise(noiseSeed, time * pulseSpeed) * 0.44f;
        float flicker = 1f + (Mathf.PerlinNoise(noiseSeed + 7.3f, time * 9f) - 0.5f) * flickerAmount;
        float proximity = ProximityGlow();

        if (portalLight != null)
            portalLight.intensity = lightBaseIntensity * pulse * flicker * proximity;

        if (rimLight != null)
            rimLight.intensity = rimBaseIntensity * (0.8f + pulse * 0.4f) * proximity;

        if (runeRing != null)
            runeRing.Rotate(0f, 0f, runeSpinSpeed * Time.deltaTime, Space.Self);
    }

    private float ProximityGlow()
    {
        if (player == null)
        {
            AcquirePlayer();
            if (player == null) return 0.85f;
        }

        float distance = Vector3.Distance(player.position, transform.position);
        float closeness = Mathf.Clamp01(1f - (distance - 2f) / Mathf.Max(1f, proximityRadius));
        return Mathf.Lerp(0.72f, 1.35f, closeness);
    }

    private void AcquirePlayer()
    {
        if (PlayerVitals.instance != null)
        {
            player = PlayerVitals.instance.transform;
            return;
        }

        GameObject tagged = GameObject.FindGameObjectWithTag("Player");
        if (tagged != null) player = tagged.transform;
    }

    // ------------------------------------------------------------------
    // INTERACTION
    // ------------------------------------------------------------------

    public void Interact()
    {
        if (!gatewayEnabled)
        {
            ToastUI.Show(dormantMessage);
            return;
        }

        if (string.IsNullOrWhiteSpace(destinationSceneName))
        {
            ToastUI.Show(dormantMessage);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(destinationSceneName))
        {
            ToastUI.Show("The way is sealed. \"" + destinationSceneName +
                         "\" is not in Build Settings.");
            return;
        }

        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(destinationSceneName);
    }

    /// <summary>
    /// Binds the portal to a challenge scene. Call this from a future scene
    /// manager, or set the field in the prefab instance.
    /// </summary>
    public void SetDestination(string sceneName)
    {
        destinationSceneName = string.IsNullOrWhiteSpace(sceneName) ? "" : sceneName.Trim();
        gatewayEnabled = !string.IsNullOrEmpty(destinationSceneName);
    }

    // ------------------------------------------------------------------
    // AUDIO
    // ------------------------------------------------------------------

    private void BuildDrone()
    {
        droneSource = GetComponent<AudioSource>();
        if (droneSource == null) droneSource = gameObject.AddComponent<AudioSource>();

        droneSource.playOnAwake = false;
        droneSource.loop = true;
        droneSource.spatialBlend = 1f;
        droneSource.rolloffMode = AudioRolloffMode.Linear;
        droneSource.minDistance = 2.5f;
        droneSource.maxDistance = 24f;
        droneSource.volume = droneVolume;

        if (droneSource.clip != null)
        {
            droneSource.Play();
            return;
        }

        // An eight-second loop built from low, inharmonic partials. Every
        // partial completes a whole number of cycles in the loop, so the seam
        // is silent instead of clicking.
        const int sampleRate = 22050;
        const int seconds = 8;
        int sampleCount = sampleRate * seconds;
        float[] samples = new float[sampleCount];

        float[] frequencies = { 41f, 97f, 103.5f, 137f, 191f, 257f, 331f };
        float[] amplitudes = { 0.18f, 0.06f, 0.05f, 0.04f, 0.03f, 0.02f, 0.015f };
        float[] phases = new float[frequencies.Length];

        for (int i = 0; i < phases.Length; i++)
            phases[i] = (i * 1.37f) % (Mathf.PI * 2f);

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float slowBreath = 0.72f + 0.28f * Mathf.Sin(t * 0.125f * Mathf.PI * 2f);
            float sample = 0f;

            for (int p = 0; p < frequencies.Length; p++)
            {
                sample += Mathf.Sin(t * frequencies[p] * Mathf.PI * 2f + phases[p]) *
                          amplitudes[p];
            }

            samples[i] = sample * slowBreath;
        }

        generatedDrone = AudioClip.Create("PortalDrone", sampleCount, 1, sampleRate, false);
        generatedDrone.SetData(samples, 0);

        droneSource.clip = generatedDrone;
        droneSource.Play();
    }

    void OnDestroy()
    {
        if (generatedDrone != null) Destroy(generatedDrone);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.62f, 0.24f, 1f, 0.35f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 2f, proximityRadius);
    }
}
