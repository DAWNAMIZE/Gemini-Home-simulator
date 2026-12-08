using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds a lightweight, self-contained steam/smoke particle effect so the pot
/// works even when no authored VFX prefab is assigned to it.
/// </summary>
public static class CookingSmokeEffect
{
    private static Material puffMaterial;

    /// <summary>
    /// Creates an inactive "CookingSmoke" child. The caller toggles it on while
    /// the pot is cooking.
    /// </summary>
    public static GameObject Create(
        Transform parent, Vector3 localPosition, float emissionRate, float puffScale)
    {
        if (parent == null) return null;

        // Build the object inactive so adding the ParticleSystem cannot
        // auto-play before its duration and modules are configured.
        GameObject smoke = new GameObject("CookingSmoke");
        smoke.SetActive(false);
        smoke.transform.SetParent(parent, false);
        smoke.transform.localPosition = localPosition;
        smoke.transform.localRotation = Quaternion.identity;
        smoke.transform.localScale = Vector3.one;

        ParticleSystem system = smoke.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = system.main;
        main.duration = 2f;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 2.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
        main.startSize = new ParticleSystem.MinMaxCurve(
            0.07f * puffScale, 0.14f * puffScale);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.90f, 0.91f, 0.93f, 0.55f),
            new Color(0.97f, 0.97f, 0.96f, 0.65f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 100;
        main.gravityModifier = -0.01f;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = true;
        emission.rateOverTime = new ParticleSystem.MinMaxCurve(
            Mathf.Max(1f, emissionRate));

        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.06f;
        shape.radiusThickness = 1f;

        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);

        ParticleSystem.NoiseModule noise = system.noise;
        noise.enabled = true;
        noise.strength = 0.06f;
        noise.frequency = 0.7f;
        noise.scrollSpeed = 0.15f;
        noise.damping = true;
        noise.octaveCount = 2;

        ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.18f),
                new GradientAlphaKey(0.5f, 0.55f),
                new GradientAlphaKey(0f, 1f)
            });
        color.color = new ParticleSystem.MinMaxGradient(gradient);

        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        AnimationCurve grow = new AnimationCurve(
            new Keyframe(0f, 0.55f),
            new Keyframe(0.4f, 1f),
            new Keyframe(1f, 1.8f));
        size.size = new ParticleSystem.MinMaxCurve(1f, grow);

        ParticleSystem.RotationOverLifetimeModule spin = system.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);

        ParticleSystemRenderer renderer = smoke.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.alignment = ParticleSystemRenderSpace.View;
        renderer.sharedMaterial = GetPuffMaterial();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        smoke.SetActive(false);
        return smoke;
    }

    private static Material GetPuffMaterial()
    {
        if (puffMaterial != null) return puffMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return null;

        puffMaterial = new Material(shader);
        puffMaterial.name = "Cooking Smoke Puff (Runtime)";

        Texture2D texture = BuildPuffTexture();
        if (puffMaterial.HasProperty("_BaseMap"))
            puffMaterial.SetTexture("_BaseMap", texture);
        if (puffMaterial.HasProperty("_MainTex"))
            puffMaterial.SetTexture("_MainTex", texture);
        if (puffMaterial.HasProperty("_BaseColor"))
            puffMaterial.SetColor("_BaseColor", Color.white);
        if (puffMaterial.HasProperty("_Color"))
            puffMaterial.color = Color.white;

        // URP particle shaders default to the opaque pass. Switch the runtime
        // material to alpha blending so the puffs stay soft and see-through.
        if (puffMaterial.HasProperty("_Surface"))
            puffMaterial.SetFloat("_Surface", 1f);
        if (puffMaterial.HasProperty("_Blend"))
            puffMaterial.SetFloat("_Blend", 0f);
        if (puffMaterial.HasProperty("_SrcBlend"))
            puffMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        if (puffMaterial.HasProperty("_DstBlend"))
            puffMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        if (puffMaterial.HasProperty("_ZWrite"))
            puffMaterial.SetInt("_ZWrite", 0);
        if (puffMaterial.HasProperty("_AlphaClip"))
            puffMaterial.SetFloat("_AlphaClip", 0f);

        puffMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        puffMaterial.DisableKeyword("_ALPHATEST_ON");
        puffMaterial.SetOverrideTag("RenderType", "Transparent");
        puffMaterial.renderQueue = (int)RenderQueue.Transparent;
        return puffMaterial;
    }

    private static Texture2D BuildPuffTexture()
    {
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Cooking Smoke Puff (Runtime)";
        texture.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float ny = (y + 0.5f) / size * 2f - 1f;
                float distance = Mathf.Sqrt(nx * nx + ny * ny);
                float alpha = Mathf.SmoothStep(1f, 0f, distance);
                alpha *= 0.85f + 0.15f * Mathf.PerlinNoise(x * 0.22f, y * 0.22f);
                pixels[y * size + x] =
                    new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }
}
