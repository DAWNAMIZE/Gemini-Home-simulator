using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Procedural rain for the survival house. Builds its own streak particles,
/// splash particles and looping rain ambience so no imported assets are
/// required, follows the player, and fades out when the player is under a roof.
/// </summary>
public class RainController : MonoBehaviour
{
    public static RainController instance;

    [Header("Weather Cycle")]
    [Tooltip("Automatically alternate between clear weather and rain.")]
    public bool autoWeather = true;
    [Tooltip("Seconds after the game starts before the first rain.")]
    public float firstRainDelay = 8f;
    public float minClearDuration = 45f;
    public float maxClearDuration = 90f;
    public float minRainDuration = 40f;
    public float maxRainDuration = 80f;
    [Tooltip("How quickly the rain fades in and out.")]
    public float transitionSpeed = 0.55f;

    [Header("Rain Particles")]
    public float rainHeight = 18f;
    public float rainArea = 40f;
    public float maxEmissionRate = 1500f;
    public bool hideUnderRoofs = true;
    public float roofProbeDistance = 12f;

    [Header("Audio")]
    public bool enableAudio = true;
    [Range(0f, 1f)] public float maxAudioVolume = 0.28f;

    public bool IsRaining => intensity > 0.05f;

    /// <summary>Sun brightness multiplier used by DayNightCycle.</summary>
    public float SunIntensityMultiplier => Mathf.Lerp(1f, 0.55f, intensity);

    private ParticleSystem rainParticles;
    private ParticleSystem splashParticles;
    private ParticleSystemRenderer rainRenderer;
    private ParticleSystemRenderer splashRenderer;
    private Material rainMaterial;
    private Texture2D rainTexture;
    private AudioSource rainAudio;

    private Transform player;
    private float intensity;
    private float targetIntensity;
    private float cycleTimer;
    private float indoorFactor = 1f;
    private bool raining;
    private float playerSearchTimer;
    private readonly RaycastHit[] coverHits = new RaycastHit[8];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        GetOrCreate();
    }

    public static RainController GetOrCreate()
    {
        if (instance != null) return instance;

        RainController existing = Object.FindFirstObjectByType<RainController>(
            FindObjectsInactive.Include);
        if (existing != null)
        {
            instance = existing;
            return existing;
        }

        GameObject go = new GameObject("RainController");
        instance = go.AddComponent<RainController>();
        return instance;
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        BuildRain();
        BuildAudio();

        raining = false;
        targetIntensity = 0f;
        intensity = 0f;
        cycleTimer = Mathf.Max(0.1f, firstRainDelay);
    }

    public void StartRain()
    {
        raining = true;
        targetIntensity = 1f;
        cycleTimer = Random.Range(
            Mathf.Min(minRainDuration, maxRainDuration),
            Mathf.Max(minRainDuration, maxRainDuration));
    }

    public void StopRain()
    {
        raining = false;
        targetIntensity = 0f;
        cycleTimer = Random.Range(
            Mathf.Min(minClearDuration, maxClearDuration),
            Mathf.Max(minClearDuration, maxClearDuration));
    }

    public void ToggleRain()
    {
        if (raining) StopRain();
        else StartRain();
    }

    void Update()
    {
        ResolvePlayer();
        AdvanceWeather();
        UpdateCover();
        UpdateIntensity();
        UpdateEmitter();
        UpdateAudio();
    }

    private void ResolvePlayer()
    {
        if (player != null && player.gameObject.activeInHierarchy) return;

        player = null;
        if (PlayerInventory.instance != null)
        {
            player = PlayerInventory.instance.transform;
            return;
        }

        playerSearchTimer -= Time.unscaledDeltaTime;
        if (playerSearchTimer > 0f) return;

        playerSearchTimer = 1f;

        PlayerInventory inventory = Object.FindFirstObjectByType<PlayerInventory>(
            FindObjectsInactive.Include);
        if (inventory != null)
        {
            player = inventory.transform;
            return;
        }

        GameObject tagged = GameObject.FindGameObjectWithTag("Player");
        if (tagged != null) player = tagged.transform;
    }

    private void AdvanceWeather()
    {
        if (!autoWeather) return;

        cycleTimer -= Time.deltaTime;
        if (cycleTimer > 0f) return;

        if (raining) StopRain();
        else StartRain();
    }

    private void UpdateCover()
    {
        bool covered = false;

        if (hideUnderRoofs && player != null)
        {
            Vector3 origin = player.position + Vector3.up * 0.25f;
            int count = Physics.RaycastNonAlloc(origin, Vector3.up, coverHits,
                roofProbeDistance, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = coverHits[i];
                if (hit.collider == null) continue;
                if (hit.collider.transform.IsChildOf(player)) continue;
                covered = true;
                break;
            }
        }

        float target = covered ? 0f : 1f;
        indoorFactor = Mathf.MoveTowards(indoorFactor, target, Time.deltaTime * 2.5f);
    }

    private void UpdateIntensity()
    {
        if (rainParticles == null || splashParticles == null) return;

        intensity = Mathf.MoveTowards(intensity, targetIntensity,
            Time.deltaTime * Mathf.Max(0.01f, transitionSpeed));

        float emission = maxEmissionRate * intensity * indoorFactor;

        // Modules are lightweight structs that point at their ParticleSystem.
        // Fetch them fresh instead of caching them so a domain reload or a
        // destroyed system can never leave a stale module behind.
        ParticleSystem.EmissionModule rainEmission = rainParticles.emission;
        rainEmission.rateOverTime = emission;

        ParticleSystem.EmissionModule splashEmission = splashParticles.emission;
        if (splashEmission.enabled)
            splashEmission.rateOverTime = emission * 0.22f;
    }

    private void UpdateEmitter()
    {
        if (rainParticles == null || splashParticles == null) return;

        if (player == null)
        {
            rainParticles.transform.position = Vector3.zero;
            splashParticles.transform.position = Vector3.zero;
            return;
        }

        Vector3 position = player.position;
        rainParticles.transform.position = new Vector3(
            position.x, position.y + rainHeight, position.z);

        float groundY = ResolveGroundY(position);
        splashParticles.transform.position = new Vector3(
            position.x, groundY + 0.03f, position.z);
    }

    private float ResolveGroundY(Vector3 position)
    {
        Vector3 origin = position + Vector3.up * 1.5f;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 30f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }

        return position.y;
    }

    private void UpdateAudio()
    {
        if (rainAudio == null) return;

        float volume = maxAudioVolume * intensity *
                       Mathf.Lerp(0.35f, 1f, indoorFactor);

        rainAudio.volume = Mathf.Clamp01(volume);

        if (volume > 0.001f && !rainAudio.isPlaying)
            rainAudio.Play();
        else if (volume <= 0.001f && rainAudio.isPlaying &&
                 targetIntensity <= 0.001f)
            rainAudio.Pause();
    }

    // ------------------------------------------------------------------
    // BUILD
    // ------------------------------------------------------------------

    private void BuildRain()
    {
        rainTexture = BuildStreakTexture();
        rainMaterial = BuildRainMaterial(rainTexture);

        GameObject rainGo = new GameObject("RainParticles",
            typeof(ParticleSystem));
        rainGo.transform.SetParent(transform, false);

        rainParticles = rainGo.GetComponent<ParticleSystem>();
        rainParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = rainParticles.main;
        main.loop = true;
        main.duration = 1f;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.05f, 1.35f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.72f, 0.80f, 0.92f, 0.55f),
            new Color(0.58f, 0.67f, 0.82f, 0.38f));
        main.gravityModifier = 2.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 6000;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

        ParticleSystem.ShapeModule shape = rainParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(rainArea, 0.5f, rainArea);

        ParticleSystem.EmissionModule rainEmission = rainParticles.emission;
        rainEmission.enabled = true;
        rainEmission.rateOverTime = 0f;

        rainRenderer = rainGo.GetComponent<ParticleSystemRenderer>();
        rainRenderer.renderMode = ParticleSystemRenderMode.Stretch;
        rainRenderer.velocityScale = 0.02f;
        rainRenderer.lengthScale = 1.8f;
        rainRenderer.minParticleSize = 0.005f;
        rainRenderer.maxParticleSize = 0.2f;
        rainRenderer.material = rainMaterial;
        rainRenderer.alignment = ParticleSystemRenderSpace.View;
        rainRenderer.shadowCastingMode = ShadowCastingMode.Off;
        rainRenderer.receiveShadows = false;

        BuildSplashes();

        rainParticles.Play();
    }

    private void BuildSplashes()
    {
        GameObject splashGo = new GameObject("RainSplashes",
            typeof(ParticleSystem));
        splashGo.transform.SetParent(transform, false);

        splashParticles = splashGo.GetComponent<ParticleSystem>();
        splashParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = splashParticles.main;
        main.loop = true;
        main.duration = 1f;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.78f, 0.86f, 0.95f, 0.55f),
            new Color(0.62f, 0.72f, 0.85f, 0.30f));
        main.gravityModifier = 1.4f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 900;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

        ParticleSystem.ShapeModule shape = splashParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(rainArea * 0.75f, 0.02f, rainArea * 0.75f);

        ParticleSystem.EmissionModule splashEmission = splashParticles.emission;
        splashEmission.enabled = true;
        splashEmission.rateOverTime = 0f;

        splashRenderer = splashGo.GetComponent<ParticleSystemRenderer>();
        splashRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        splashRenderer.material = rainMaterial;
        splashRenderer.alignment = ParticleSystemRenderSpace.View;
        splashRenderer.shadowCastingMode = ShadowCastingMode.Off;
        splashRenderer.receiveShadows = false;

        splashParticles.Play();
    }

    private void BuildAudio()
    {
        if (!enableAudio) return;

        AudioClip clip = ResolveRainClip();
        if (clip == null) clip = BuildRainClip();
        if (clip == null) return;

        rainAudio = gameObject.AddComponent<AudioSource>();
        rainAudio.clip = clip;
        rainAudio.loop = true;
        rainAudio.playOnAwake = false;
        rainAudio.spatialBlend = 0f;
        rainAudio.volume = 0f;
        rainAudio.priority = 32;
        rainAudio.bypassEffects = true;
        rainAudio.bypassListenerEffects = true;
    }

    private static AudioClip ResolveRainClip()
    {
        MobilePlayerController playerController = MobilePlayerController.instance;
        if (playerController == null)
            playerController = Object.FindFirstObjectByType<MobilePlayerController>();
        return playerController != null ? playerController.rainSound : null;
    }

    private static Texture2D BuildStreakTexture()
    {
        const int width = 8;
        const int height = 64;

        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.name = "RainStreak";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            float v = y / (float)(height - 1);
            float vertical = Mathf.Sin(v * Mathf.PI);
            vertical *= vertical;

            for (int x = 0; x < width; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - width * 0.5f) / (width * 0.5f);
                float horizontal = Mathf.Clamp01(1f - dx * dx);
                float alpha = vertical * horizontal;
                pixels[y * width + x] = new Color32(255, 255, 255,
                    (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    private static Material BuildRainMaterial(Texture2D texture)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Unlit/Transparent");
        if (shader == null) shader = Shader.Find("Standard");

        Material material = new Material(shader);
        material.name = "RuntimeRain";
        if (material.HasProperty("_MainTex")) material.mainTexture = texture;
        if (material.HasProperty("_Color")) material.color = Color.white;
        return material;
    }

    private static AudioClip BuildRainClip()
    {
        const int sampleRate = 44100;
        const int seconds = 4;
        int sampleCount = sampleRate * seconds;

        float[] data = new float[sampleCount];
        System.Random random = new System.Random(90210);

        float low = 0f;
        float mid = 0f;
        float previousInput = 0f;
        float previousHigh = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float white = (float)(random.NextDouble() * 2.0 - 1.0);

            low += (white - low) * 0.035f;
            mid += (white - mid) * 0.22f;

            float mixed = low * 0.9f + mid * 0.2f + white * 0.02f;

            // One-pole high pass removes DC drift from the filtered noise.
            float high = 0.995f * (previousHigh + mixed - previousInput);
            previousInput = mixed;
            previousHigh = high;

            data[i] = Mathf.Clamp(high * 0.55f, -0.95f, 0.95f);
        }

        // Cross-fade the tail into the head so the loop point is inaudible.
        int fade = sampleRate / 2;
        for (int i = 0; i < fade; i++)
        {
            float t = i / (float)fade;
            data[i] = Mathf.Lerp(data[sampleCount - fade + i], data[i], t);
        }

        AudioClip clip = AudioClip.Create("RainLoop", sampleCount, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
