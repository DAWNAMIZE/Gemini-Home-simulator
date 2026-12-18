using UnityEngine;

/// <summary>
/// Small cleanup helper for runtime-built VFX. Fades an optional light and
/// destroys the whole effect root once it has finished playing, so no light or
/// particle object is ever left behind in the world.
/// </summary>
[DisallowMultipleComponent]
public class TransientVfx : MonoBehaviour
{
    [Tooltip("Seconds before the effect root is destroyed.")]
    public float lifetime = 0.5f;

    [Tooltip("Optional light to fade out before the effect is destroyed.")]
    public Light fadeLight;

    [Tooltip("Seconds the light takes to fade to zero.")]
    public float lightFadeTime = 0.1f;

    private float startIntensity;
    private float elapsed;
    private bool lightCaptured;

    void Awake()
    {
        CaptureLight();
    }

    private void CaptureLight()
    {
        if (lightCaptured || fadeLight == null) return;
        lightCaptured = true;
        startIntensity = fadeLight.intensity;
        lightFadeTime = Mathf.Max(0.01f, lightFadeTime);
    }

    void Update()
    {
        elapsed += Time.deltaTime;
        CaptureLight();

        if (fadeLight != null)
        {
            float t = Mathf.Clamp01(elapsed / lightFadeTime);
            float falloff = 1f - t;
            fadeLight.intensity = startIntensity * falloff * falloff;
        }

        if (elapsed >= Mathf.Max(0.02f, lifetime))
        {
            if (fadeLight != null) fadeLight.enabled = false;
            Destroy(gameObject);
        }
    }
}
