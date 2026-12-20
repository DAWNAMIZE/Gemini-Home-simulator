using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Runtime horror grade for the survival house. The authored profile in
/// Assets/Settings/SampleSceneProfile.asset supplies the base look; this
/// component adds a higher-priority global volume that slowly intensifies
/// the vignette, grain, desaturation and chromatic aberration at night, when
/// stress is high, or when the player is close to death.
///
/// The volume is disabled while no player exists, so menus keep their own
/// look. It lives on a DontDestroyOnLoad object, so the grade survives scene
/// changes without touching any scene YAML.
/// </summary>
[DefaultExecutionOrder(1000)]
public class HorrorPostFX : MonoBehaviour
{
    public static HorrorPostFX instance;

    [Header("Response")]
    [Tooltip("How quickly the grade reacts to night, stress and low health.")]
    public float responseSpeed = 0.35f;
    [Tooltip("Extra vignette darkness at maximum dread.")]
    public float vignetteBoost = 0.10f;
    [Tooltip("Extra film grain at maximum dread. Kept low so the image stays crisp.")]
    public float grainBoost = 0.04f;
    [Tooltip("Extra desaturation (negative saturation) at maximum dread.")]
    public float desaturationBoost = 10f;
    [Tooltip("Extra contrast at maximum dread.")]
    public float contrastBoost = 4f;
    [Tooltip("Extra chromatic aberration at maximum dread. Kept subtle to avoid smearing the crosshair.")]
    public float aberrationBoost = 0.025f;

    private Volume volume;
    private VolumeProfile profile;
    private Vignette vignette;
    private FilmGrain filmGrain;
    private ColorAdjustments colorAdjustments;
    private ChromaticAberration chromaticAberration;

    private PlayerVitals vitals;
    private DayNightCycle dayNight;
    private float dread;

    private static readonly Color NightVignette = new Color(0.01f, 0.015f, 0.025f, 1f);
    private static readonly Color HurtVignette = new Color(0.22f, 0.005f, 0.005f, 1f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;

        GameObject go = new GameObject("HorrorPostFX");
        DontDestroyOnLoad(go);
        go.AddComponent<HorrorPostFX>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        BuildVolume();
    }

    void Update()
    {
        if (vitals == null) vitals = PlayerVitals.instance;
        if (dayNight == null) dayNight = DayNightCycle.instance;

        if (vitals == null)
        {
            // Main menu or a scene without the survival player.
            if (volume != null) volume.weight = 0f;
            return;
        }

        if (volume != null) volume.weight = 1f;

        float night = dayNight != null && !dayNight.IsDaytime ? 1f : 0f;
        float stress = Mathf.Clamp01(vitals.stress / 100f);
        float hurt = Mathf.Clamp01(1f - vitals.currentHealth / 40f);

        float target = Mathf.Clamp01(Mathf.Max(night * 0.55f,
            Mathf.Max(stress * 0.85f, hurt)));

        dread = Mathf.MoveTowards(dread, target,
            Time.unscaledDeltaTime * Mathf.Max(0.01f, responseSpeed));

        Apply();
    }

    private void BuildVolume()
    {
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "HorrorRuntimeProfile";
        profile.hideFlags = HideFlags.HideAndDontSave;

        vignette = profile.Add<Vignette>(true);
        vignette.intensity.overrideState = true;
        vignette.smoothness.overrideState = true;
        vignette.color.overrideState = true;
        vignette.center.overrideState = false;
        vignette.rounded.overrideState = false;

        filmGrain = profile.Add<FilmGrain>(true);
        filmGrain.type.overrideState = false;
        filmGrain.texture.overrideState = false;
        filmGrain.intensity.overrideState = true;
        filmGrain.response.overrideState = true;

        colorAdjustments = profile.Add<ColorAdjustments>(true);
        colorAdjustments.postExposure.overrideState = false;
        colorAdjustments.colorFilter.overrideState = false;
        colorAdjustments.hueShift.overrideState = false;
        colorAdjustments.saturation.overrideState = true;
        colorAdjustments.contrast.overrideState = true;

        chromaticAberration = profile.Add<ChromaticAberration>(true);
        chromaticAberration.intensity.overrideState = true;

        GameObject go = new GameObject("Horror Post FX Volume");
        go.transform.SetParent(transform, false);
        go.layer = gameObject.layer;

        volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f;
        volume.weight = 0f;
        volume.sharedProfile = profile;

        Apply();
    }

    private void Apply()
    {
        if (vignette == null || filmGrain == null ||
            colorAdjustments == null || chromaticAberration == null)
            return;

        float hurt = vitals != null
            ? Mathf.Clamp01(1f - vitals.currentHealth / 40f)
            : 0f;

        // A slow breathing pulse only becomes noticeable once things are bad.
        float pulse = Mathf.Sin(Time.unscaledTime * 1.5f) * 0.01f * dread;

        // Keep the base grade clean: the sharpening pass runs after post FX,
        // so baseline grain and chromatic aberration would only soften it.
        vignette.intensity.value = 0.24f + vignetteBoost * dread + pulse;
        vignette.smoothness.value = 0.36f + 0.10f * dread;
        vignette.color.value = Color.Lerp(NightVignette, HurtVignette, hurt * 0.9f);

        filmGrain.intensity.value = 0.03f + grainBoost * dread;
        filmGrain.response.value = 0.75f + 0.15f * dread;

        colorAdjustments.saturation.value = -10f - desaturationBoost * dread;
        colorAdjustments.contrast.value = 8f + contrastBoost * dread;

        chromaticAberration.intensity.value = aberrationBoost * dread;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;

        if (profile != null)
        {
            Destroy(profile);
            profile = null;
        }
    }
}
