using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds lightweight, self-contained combat effects at runtime: muzzle flash,
/// bullet surface impacts and hard-landing dust. Every effect carries its own
/// light and destroys itself after playing so no lights are left in the world.
/// </summary>
public static class CombatVfx
{
    private static Material additiveFlatMaterial;
    private static Material glowMaterial;
    private static Material starMaterial;
    private static Material sparkMaterial;
    private static Material dustMaterial;
    private static Texture2D glowTexture;
    private static Texture2D starTexture;
    private static Texture2D puffTexture;

    /// <summary>Plain white additive material, used by bullet and projectile trails.</summary>
    public static Material AdditiveFlatMaterial
    {
        get
        {
            if (additiveFlatMaterial == null)
                additiveFlatMaterial = BuildAdditiveMaterial("CombatVfx Additive Flat", null, 1.6f);
            return additiveFlatMaterial;
        }
    }

    public static Material TrailMaterial
    {
        get { return AdditiveFlatMaterial; }
    }

    public static Material GlowMaterial
    {
        get
        {
            if (glowMaterial == null)
            {
                if (glowTexture == null) glowTexture = BuildGlowTexture();
                glowMaterial = BuildAdditiveMaterial("CombatVfx Glow", glowTexture, 1.8f);
            }
            return glowMaterial;
        }
    }

    public static Material StarMaterial
    {
        get
        {
            if (starMaterial == null)
            {
                if (starTexture == null) starTexture = BuildStarTexture();
                starMaterial = BuildAdditiveMaterial("CombatVfx Star", starTexture, 2.0f);
            }
            return starMaterial;
        }
    }

    public static Material SparkMaterial
    {
        get
        {
            if (sparkMaterial == null)
            {
                if (glowTexture == null) glowTexture = BuildGlowTexture();
                sparkMaterial = BuildAdditiveMaterial("CombatVfx Spark", glowTexture, 2.2f);
            }
            return sparkMaterial;
        }
    }

    public static Material DustMaterial
    {
        get
        {
            if (dustMaterial == null)
            {
                if (puffTexture == null) puffTexture = BuildPuffTexture();

                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Unlit/Transparent");

                dustMaterial = shader != null ? new Material(shader) : null;
                if (dustMaterial != null)
                {
                    dustMaterial.name = "CombatVfx Dust";
                    dustMaterial.mainTexture = puffTexture;
                    if (dustMaterial.HasProperty("_Color"))
                        dustMaterial.SetColor("_Color", Color.white);
                }
            }
            return dustMaterial;
        }
    }

    // ------------------------------------------------------------------
    // MUZZLE FLASH
    // ------------------------------------------------------------------

    public static void SpawnMuzzleFlash(Transform muzzle, float scale = 1f)
    {
        if (muzzle == null) return;

        float s = Mathf.Max(0.1f, scale);
        Vector3 position = muzzle.position + muzzle.forward * 0.06f * s;

        GameObject root = new GameObject("MuzzleFlashVfx");
        root.transform.position = position;
        root.transform.rotation = muzzle.rotation;

        TransientVfx cleanup = root.AddComponent<TransientVfx>();
        cleanup.lifetime = 0.45f;

        Light flashLight = CreateLight(root.transform, new Vector3(0f, 0f, 0.05f * s),
            new Color(1f, 0.72f, 0.34f), 3.2f * s, 3.8f, 0.07f);
        cleanup.fadeLight = flashLight;
        cleanup.lightFadeTime = 0.07f;

        // Bright star-shaped flash at the barrel tip.
        ParticleSystem flash = CreateParticleSystem(root.transform, "MuzzleFlash", StarMaterial);
        ParticleSystem.MainModule fm = flash.main;
        fm.startLifetime = new ParticleSystem.MinMaxCurve(0.055f, 0.085f);
        fm.startSpeed = 0f;
        fm.startSize = new ParticleSystem.MinMaxCurve(0.78f * s, 1.08f * s);
        fm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        fm.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.94f, 0.72f, 1f),
            new Color(1f, 0.7f, 0.32f, 1f));
        fm.maxParticles = 4;
        Burst(flash, 1);
        FadeColor(flash, 1f, 1f, 0f);
        GrowSize(flash, 0.72f, 1.25f);
        Activate(flash);

        // Short cone of hot sparks thrown down the barrel line.
        ParticleSystem sparks = CreateParticleSystem(root.transform, "MuzzleSparks", SparkMaterial);
        ParticleSystem.MainModule sm = sparks.main;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.06f, 0.15f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(3.2f * s, 7.5f * s);
        sm.startSize = new ParticleSystem.MinMaxCurve(0.035f * s, 0.065f * s);
        sm.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.88f, 0.55f, 0.95f),
            new Color(1f, 0.56f, 0.22f, 0.9f));
        sm.gravityModifier = 0.35f;
        sm.maxParticles = 24;
        ConeShape(sparks, 14f, 0.015f * s);
        Burst(sparks, Random.Range(5, 9));
        FadeColor(sparks, 1f, 0.4f, 0f);
        ParticleSystemRenderer sparkRenderer = sparks.GetComponent<ParticleSystemRenderer>();
        sparkRenderer.renderMode = ParticleSystemRenderMode.Stretch;
        sparkRenderer.lengthScale = 2.2f;
        sparkRenderer.velocityScale = 0.05f;
        Activate(sparks);

        // Thin wisp of smoke that drifts forward.
        ParticleSystem smoke = CreateParticleSystem(root.transform, "MuzzleSmoke", DustMaterial);
        ParticleSystem.MainModule mm = smoke.main;
        mm.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.42f);
        mm.startSpeed = new ParticleSystem.MinMaxCurve(0.35f * s, 0.9f * s);
        mm.startSize = new ParticleSystem.MinMaxCurve(0.12f * s, 0.2f * s);
        mm.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.68f, 0.66f, 0.62f, 0.26f),
            new Color(0.55f, 0.53f, 0.5f, 0.34f));
        mm.gravityModifier = -0.03f;
        mm.maxParticles = 6;
        ConeShape(smoke, 11f, 0.02f * s);
        Burst(smoke, 2);
        GrowSize(smoke, 0.75f, 2f);
        FadeColorInOut(smoke, 0.85f, 1f, 0f);
        Activate(smoke);
    }

    // ------------------------------------------------------------------
    // BULLET SURFACE IMPACT
    // ------------------------------------------------------------------

    public static void SpawnBulletImpact(Vector3 point, Vector3 normal, float scale = 1f)
    {
        Vector3 n = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
        Vector3 up = Mathf.Abs(Vector3.Dot(n, Vector3.up)) > 0.95f
            ? Vector3.forward
            : Vector3.up;

        float s = Mathf.Max(0.1f, scale);
        GameObject root = new GameObject("BulletImpactVfx");
        root.transform.position = point + n * 0.02f;
        root.transform.rotation = Quaternion.LookRotation(n, up);

        TransientVfx cleanup = root.AddComponent<TransientVfx>();
        cleanup.lifetime = 0.85f;

        Light flashLight = CreateLight(root.transform, new Vector3(0f, 0f, 0.14f),
            new Color(1f, 0.78f, 0.42f), 2.2f, 3.0f, 0.09f);
        cleanup.fadeLight = flashLight;
        cleanup.lightFadeTime = 0.09f;

        // Warm impact flash hugging the surface.
        ParticleSystem flash = CreateParticleSystem(root.transform, "ImpactFlash", StarMaterial);
        ParticleSystem.MainModule fm = flash.main;
        fm.startLifetime = new ParticleSystem.MinMaxCurve(0.05f, 0.075f);
        fm.startSpeed = 0f;
        fm.startSize = new ParticleSystem.MinMaxCurve(0.42f * s, 0.6f * s);
        fm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        fm.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.95f, 0.72f, 1f),
            new Color(1f, 0.68f, 0.28f, 1f));
        fm.maxParticles = 4;
        Burst(flash, 1);
        FadeColor(flash, 1f, 1f, 0f);
        GrowSize(flash, 0.85f, 1.3f);
        Activate(flash);

        // Sparks bouncing off the surface along the hit normal.
        ParticleSystem sparks = CreateParticleSystem(root.transform, "ImpactSparks", SparkMaterial);
        ParticleSystem.MainModule sm = sparks.main;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.13f, 0.32f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(2.6f * s, 7.4f * s);
        sm.startSize = new ParticleSystem.MinMaxCurve(0.028f * s, 0.055f * s);
        sm.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.9f, 0.56f, 1f),
            new Color(1f, 0.5f, 0.16f, 0.92f));
        sm.gravityModifier = 1.4f;
        sm.maxParticles = 32;
        ConeShape(sparks, 38f, 0.02f * s);
        Burst(sparks, Random.Range(10, 15));
        FadeColor(sparks, 1f, 0.45f, 0f);
        ParticleSystemRenderer sparkRenderer = sparks.GetComponent<ParticleSystemRenderer>();
        sparkRenderer.renderMode = ParticleSystemRenderMode.Stretch;
        sparkRenderer.lengthScale = 2.4f;
        sparkRenderer.velocityScale = 0.05f;
        Activate(sparks);

        // Small puff of dust kicked off the surface.
        ParticleSystem dust = CreateParticleSystem(root.transform, "ImpactDust", DustMaterial);
        ParticleSystem.MainModule dm = dust.main;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
        dm.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 1.15f);
        dm.startSize = new ParticleSystem.MinMaxCurve(0.11f * s, 0.22f * s);
        dm.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.66f, 0.62f, 0.56f, 0.46f),
            new Color(0.52f, 0.49f, 0.44f, 0.34f));
        dm.gravityModifier = -0.04f;
        dm.maxParticles = 12;
        ConeShape(dust, 42f, 0.02f * s);
        Burst(dust, Random.Range(3, 5));
        GrowSize(dust, 0.7f, 1.9f);
        FadeColorInOut(dust, 0.9f, 1f, 0f);
        Activate(dust);
    }

    // ------------------------------------------------------------------
    // HARD LANDING
    // ------------------------------------------------------------------

    public static void SpawnLandingImpact(Vector3 feetPoint, float strength = 1f)
    {
        float s = Mathf.Clamp01(strength);
        float dustScale = Mathf.Lerp(1.0f, 2.5f, Mathf.Pow(s, 1.15f));
        float spread = Mathf.Lerp(1.0f, 1.9f, s);

        GameObject root = new GameObject("LandingImpactVfx");
        root.transform.position = feetPoint + Vector3.up * 0.025f;
        root.transform.rotation = Quaternion.identity;

        TransientVfx cleanup = root.AddComponent<TransientVfx>();
        cleanup.lifetime = 1.05f;

        // Ring of dust blowing outwards along the floor.
        ParticleSystem ring = CreateParticleSystem(root.transform, "LandingDustRing", DustMaterial);
        ParticleSystem.MainModule rm = ring.main;
        rm.duration = 0.12f;
        rm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
        rm.startSpeed = new ParticleSystem.MinMaxCurve(
            Mathf.Lerp(1.8f, 3.1f, s), Mathf.Lerp(3.4f, 5.8f, s));
        rm.startSize = new ParticleSystem.MinMaxCurve(0.24f * dustScale, 0.42f * dustScale);
        rm.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.55f, 0.51f, 0.44f, 0.65f),
            new Color(0.44f, 0.41f, 0.35f, 0.5f));
        rm.gravityModifier = -0.02f;
        rm.maxParticles = 80;
        ParticleSystem.ShapeModule rshape = ring.shape;
        rshape.enabled = true;
        rshape.shapeType = ParticleSystemShapeType.Circle;
        rshape.radius = 0.32f * spread;
        rshape.radiusThickness = 0.65f;
        rshape.rotation = new Vector3(90f, 0f, 0f);
        rshape.arc = 360f;
        Burst(ring, Mathf.RoundToInt(Mathf.Lerp(16f, 34f, s)));
        GrowSize(ring, 0.7f, 2.1f);
        FadeColorInOut(ring, 0.9f, 1f, 0f);
        Activate(ring);

        // Low puff rising around the player's feet.
        ParticleSystem puff = CreateParticleSystem(root.transform, "LandingDustPuff", DustMaterial);
        ParticleSystem.MainModule pm = puff.main;
        pm.duration = 0.12f;
        pm.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
        pm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.7f);
        pm.startSize = new ParticleSystem.MinMaxCurve(0.22f * dustScale, 0.4f * dustScale);
        pm.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.58f, 0.54f, 0.46f, 0.6f),
            new Color(0.47f, 0.43f, 0.37f, 0.46f));
        pm.gravityModifier = -0.03f;
        pm.maxParticles = 32;
        ParticleSystem.ShapeModule pshape = puff.shape;
        pshape.enabled = true;
        pshape.shapeType = ParticleSystemShapeType.Cone;
        pshape.angle = 58f;
        pshape.radius = 0.26f * spread;
        pshape.rotation = new Vector3(-90f, 0f, 0f);
        Burst(puff, Mathf.RoundToInt(Mathf.Lerp(8f, 18f, s)));
        GrowSize(puff, 0.75f, 1.9f);
        FadeColorInOut(puff, 0.9f, 1f, 0f);
        Activate(puff);

        // Flat soft wave skimming across the floor.
        ParticleSystem wave = CreateParticleSystem(root.transform, "LandingDustWave", DustMaterial);
        ParticleSystem.MainModule wm = wave.main;
        wm.duration = 0.1f;
        wm.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.42f);
        wm.startSpeed = 0f;
        wm.startSize = new ParticleSystem.MinMaxCurve(
            Mathf.Lerp(0.9f, 2.0f, s) * spread, Mathf.Lerp(1.1f, 2.4f, s) * spread);
        wm.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.58f, 0.54f, 0.47f, 0.4f),
            new Color(0.48f, 0.44f, 0.38f, 0.32f));
        wm.maxParticles = 4;
        Burst(wave, 1);
        GrowSize(wave, 0.65f, 2.4f);
        FadeColorInOut(wave, 0.35f, 1f, 0f);
        ParticleSystemRenderer waveRenderer = wave.GetComponent<ParticleSystemRenderer>();
        waveRenderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        Activate(wave);

        // A few heavier pebbles kicked up on stronger impacts.
        if (s > 0.55f)
        {
            ParticleSystem pebbles = CreateParticleSystem(root.transform, "LandingPebbles", DustMaterial);
            ParticleSystem.MainModule bm = pebbles.main;
            bm.duration = 0.12f;
            bm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.5f);
            bm.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 4.6f);
            bm.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.08f);
            bm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.38f, 0.35f, 0.3f, 0.95f),
                new Color(0.3f, 0.28f, 0.24f, 0.9f));
            bm.gravityModifier = 1.8f;
            bm.maxParticles = 16;
            ParticleSystem.ShapeModule bshape = pebbles.shape;
            bshape.enabled = true;
            bshape.shapeType = ParticleSystemShapeType.Cone;
            bshape.angle = 62f;
            bshape.radius = 0.24f;
            bshape.rotation = new Vector3(-90f, 0f, 0f);
            Burst(pebbles, Mathf.RoundToInt(Mathf.Lerp(8f, 14f, s)));
            FadeColor(pebbles, 1f, 1f, 0f);
            Activate(pebbles);
        }
    }

    // ------------------------------------------------------------------
    // ENEMY PROJECTILE FLAMES (FALLBACK)
    // ------------------------------------------------------------------

    /// <summary>
    /// Builds a compact looping flame for a moving projectile. Used when no
    /// authored fire prefab is assigned to the projectile.
    /// </summary>
    public static GameObject CreateFlameChild(Transform parent, float scale = 1f)
    {
        if (parent == null) return null;

        float s = Mathf.Max(0.1f, scale);
        GameObject go = new GameObject("ProjectileFlames");
        go.SetActive(false);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f * s, 0.45f * s);
        main.startSize = new ParticleSystem.MinMaxCurve(0.34f * s, 0.58f * s);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.74f, 0.28f, 0.9f),
            new Color(1f, 0.38f, 0.08f, 0.85f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 48;
        main.gravityModifier = -0.18f;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 26f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.1f * s;
        shape.radiusThickness = 1f;

        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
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
                new GradientAlphaKey(0.9f, 0f),
                new GradientAlphaKey(0.7f, 0.4f),
                new GradientAlphaKey(0f, 1f)
            });
        color.color = new ParticleSystem.MinMaxGradient(gradient);

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.55f),
            new Keyframe(0.35f, 1f),
            new Keyframe(1f, 0.25f)));

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.alignment = ParticleSystemRenderSpace.View;
        renderer.sharedMaterial = GlowMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        go.SetActive(true);
        ps.Play(true);
        return go;
    }

    // ------------------------------------------------------------------
    // BUILD HELPERS
    // ------------------------------------------------------------------

    private static ParticleSystem CreateParticleSystem(Transform parent, string name, Material material)
    {
        GameObject go = new GameObject(name);
        go.SetActive(false);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.12f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 64;
        main.stopAction = ParticleSystemStopAction.None;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.rateOverDistance = 0f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.alignment = ParticleSystemRenderSpace.View;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        return ps;
    }

    private static void Activate(ParticleSystem ps)
    {
        if (ps == null) return;
        ps.gameObject.SetActive(true);
        ps.Play(true);
    }

    private static void Burst(ParticleSystem ps, int count)
    {
        if (ps == null) return;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.rateOverDistance = 0f;
        emission.SetBursts(new ParticleSystem.Burst[]
        {
            new ParticleSystem.Burst(0f, (short)Mathf.Max(1, count))
        });
    }

    private static void ConeShape(ParticleSystem ps, float angle, float radius)
    {
        if (ps == null) return;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = Mathf.Clamp(angle, 0f, 89f);
        shape.radius = Mathf.Max(0f, radius);
        shape.rotation = Vector3.zero;
        shape.position = Vector3.zero;
    }

    private static void FadeColor(ParticleSystem ps, float startAlpha, float holdFraction, float endAlpha)
    {
        if (ps == null) return;
        float hold = Mathf.Clamp01(holdFraction);
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(startAlpha, 0f),
                new GradientAlphaKey(Mathf.Lerp(startAlpha, endAlpha, hold), hold),
                new GradientAlphaKey(endAlpha, 1f)
            });
        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(gradient);
    }

    private static void FadeColorInOut(ParticleSystem ps, float peakAlpha, float fadeInFraction, float endAlpha)
    {
        if (ps == null) return;
        float fadeIn = Mathf.Clamp(fadeInFraction, 0.02f, 0.5f);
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
                new GradientAlphaKey(peakAlpha, fadeIn),
                new GradientAlphaKey(Mathf.Lerp(peakAlpha, endAlpha, 0.5f), 0.55f),
                new GradientAlphaKey(endAlpha, 1f)
            });
        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(gradient);
    }

    private static void GrowSize(ParticleSystem ps, float startScale, float endScale)
    {
        if (ps == null) return;
        AnimationCurve curve = new AnimationCurve(
            new Keyframe(0f, startScale),
            new Keyframe(1f, endScale));
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, curve);
    }

    private static Light CreateLight(Transform parent, Vector3 localPosition, Color color,
        float range, float intensity, float fadeTime)
    {
        GameObject lightGo = new GameObject("FlashLight");
        lightGo.transform.SetParent(parent, false);
        lightGo.transform.localPosition = localPosition;

        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = Mathf.Max(0.1f, range);
        light.intensity = Mathf.Max(0f, intensity);
        light.shadows = LightShadows.None;
        return light;
    }

    // ------------------------------------------------------------------
    // MATERIALS & TEXTURES
    // ------------------------------------------------------------------

    private static Material BuildAdditiveMaterial(string name, Texture2D texture, float intensity)
    {
        Shader shader = Shader.Find("Survival/VfxAdditive");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) return null;

        Material material = new Material(shader);
        material.name = name;
        if (texture != null)
        {
            material.mainTexture = texture;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        }
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Intensity")) material.SetFloat("_Intensity", intensity);
        return material;
    }

    private static Texture2D BuildGlowTexture()
    {
        const int size = 72;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "CombatVfx Glow (Runtime)";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float ny = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float falloff = Mathf.Clamp01(1f - r);
                float alpha = Mathf.Pow(falloff, 2.2f) * 1.1f +
                              Mathf.Pow(falloff, 6f) * 0.55f;
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    private static Texture2D BuildStarTexture()
    {
        const int size = 96;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "CombatVfx Star (Runtime)";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float ny = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);

                float core = Mathf.Pow(Mathf.Clamp01(1f - r), 2.4f) * 1.2f;
                float horizontal = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(nx)), 18f) *
                                   Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(ny) * 1.15f), 1.4f);
                float vertical = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(ny)), 18f) *
                                 Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(nx) * 1.15f), 1.4f);
                float diagonal = 0f;
                // Two softer diagonal spikes keep the flash from looking like a cross.
                float d1 = Mathf.Abs(nx - ny) * 0.7071f;
                float d2 = Mathf.Abs(nx + ny) * 0.7071f;
                float along1 = Mathf.Clamp01(1f - d1 * 4.5f);
                float along2 = Mathf.Clamp01(1f - d2 * 4.5f);
                float reach = Mathf.Clamp01(1f - r);
                diagonal = (along1 + along2) * Mathf.Pow(reach, 3f) * 0.45f;

                float alpha = Mathf.Clamp01(core + Mathf.Max(horizontal, vertical) * 0.9f + diagonal);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    private static Texture2D BuildPuffTexture()
    {
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "CombatVfx Puff (Runtime)";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float ny = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float soft = Mathf.SmoothStep(1f, 0.15f, r);
                float noise = 0.7f + 0.3f * Mathf.PerlinNoise(
                    (nx + 1f) * 3.1f + 5.3f, (ny + 1f) * 3.1f + 1.7f);
                float alpha = Mathf.Clamp01(soft * soft * noise);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }
}
