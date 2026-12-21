using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the survival fog/lamp prefabs once so they are real assets the
/// designer can drag into a scene. Kept as an editor utility for regeneration.
/// NOTE: the shipped FogChunk/DarkFogZone prefabs have since been hand-tuned
/// (Hovl smoke body, violet dark fog). Running BuildAll again replaces those
/// prefabs with the simpler generated layout, so only do it deliberately.
/// </summary>
public static class FogFeatureBuilder
{
    private const string ResourceFolder = "Assets/Resources";
    private const string MaterialFolder = "Assets/Materials/Survival";
    private const string SmokeMaterialPath =
        "Assets/VFX/VFXPACK_FIRE_WALLCOEUR/Material/A_SmokeAlpha_2.mat";
    private const string SmokeAddMaterialPath =
        "Assets/VFX/VFXPACK_FIRE_WALLCOEUR/Material/A_SmokeAdd.mat";
    private const string FireCirclePath =
        "Assets/VFX/VFXPACK_FIRE_WALLCOEUR/Prefab/VFX_GroundFire_Circle.prefab";
    private const string FlameMaterialPath =
        "Assets/VFX/VFXPACK_FIRE_WALLCOEUR/Material/A_FlameAdd 1.mat";
    private const string SmokeTexturePath =
        "Assets/VFX/VFXPACK_FIRE_WALLCOEUR/Texture/A_Smoke.png";
    private const string SmokeFreeTexturePath =
        "Assets/Hovl Studio/Magic effects pack/Textures/SmokeFree1.png";
    private const string BeamMeshPath = "Assets/Meshes/LampBeamCone.asset";

    [MenuItem("Tools/Build Survival Fog Prefabs")]
    public static void BuildAll()
    {
        EnsureFolder("Assets", "Materials");
        EnsureFolder("Assets/Materials", "Survival");

        Material metal = CreateLitMaterial(MaterialFolder + "/LampMetal.mat",
            new Color(0.10f, 0.10f, 0.12f), 0.75f, 0.58f);
        Material glow = CreateUnlitMaterial(MaterialFolder + "/LampGlow.mat",
            new Color(1f, 0.72f, 0.30f));
        Material wood = CreateLitMaterial(MaterialFolder + "/BurnFireWood.mat",
            new Color(0.24f, 0.14f, 0.08f), 0f, 0.18f);
        Material stone = CreateLitMaterial(MaterialFolder + "/BurnFireStone.mat",
            new Color(0.24f, 0.24f, 0.25f), 0.05f, 0.22f);
        Material fogDissolve = CreateDissolveFogMaterial();
        Material fogDark = CreateDarkFogMaterial();
        Material beam = CreateBeamMaterial();

        BuildLamp(metal, glow, beam);
        BuildFogChunk(fogDissolve);
        BuildFogZone(fogDark);
        BuildBurnFire(wood, stone);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Survival fog prefabs rebuilt in Assets/Resources.");
    }

    // ------------------------------------------------------------------
    // LAMP
    // ------------------------------------------------------------------

    private static void BuildLamp(Material metal, Material glow, Material beamMaterial)
    {
        GameObject root = new GameObject("FireLamp");
        FireLamp lamp = root.AddComponent<FireLamp>();

        Part(root.transform, "Base", PrimitiveType.Cylinder,
            new Vector3(0f, 0.035f, 0f),
            new Vector3(0.13f, 0.025f, 0.13f), metal);
        Part(root.transform, "LowerRing", PrimitiveType.Cylinder,
            new Vector3(0f, 0.075f, 0f),
            new Vector3(0.105f, 0.012f, 0.105f), metal);

        float[] offsets = { -0.075f, 0.075f };
        foreach (float x in offsets)
        {
            foreach (float z in offsets)
            {
                Part(root.transform, "CageBar", PrimitiveType.Cylinder,
                    new Vector3(x, 0.185f, z),
                    new Vector3(0.010f, 0.110f, 0.010f), metal);
            }
        }

        Part(root.transform, "Top", PrimitiveType.Cylinder,
            new Vector3(0f, 0.296f, 0f),
            new Vector3(0.125f, 0.018f, 0.125f), metal);
        Part(root.transform, "Cap", PrimitiveType.Sphere,
            new Vector3(0f, 0.318f, 0f),
            new Vector3(0.09f, 0.035f, 0.09f), metal);

        // Simple carry handle over the cap.
        Part(root.transform, "HandleLeft", PrimitiveType.Cylinder,
            new Vector3(-0.075f, 0.365f, 0f),
            new Vector3(0.009f, 0.055f, 0.009f), metal);
        Part(root.transform, "HandleRight", PrimitiveType.Cylinder,
            new Vector3(0.075f, 0.365f, 0f),
            new Vector3(0.009f, 0.055f, 0.009f), metal);
        Part(root.transform, "HandleTop", PrimitiveType.Cylinder,
            new Vector3(0f, 0.418f, 0f),
            new Vector3(0.008f, 0.078f, 0.008f), metal,
            new Vector3(0f, 0f, 90f));

        GameObject glowOrb = Part(root.transform, "GlowOrb", PrimitiveType.Sphere,
            new Vector3(0f, 0.185f, 0f),
            new Vector3(0.055f, 0.075f, 0.055f), glow);
        glowOrb.GetComponent<Renderer>().shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;

        ParticleSystem flame = CreateFlame(root.transform);
        flame.transform.localPosition = new Vector3(0f, 0.105f, 0f);

        GameObject spotGo = new GameObject("SpotLight");
        spotGo.transform.SetParent(root.transform, false);
        spotGo.transform.localPosition = new Vector3(0f, 0.205f, 0.02f);
        Light spot = spotGo.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = new Color(1f, 0.73f, 0.38f);
        spot.intensity = 5.2f;
        spot.range = 18f;
        spot.spotAngle = 55f;
        spot.innerSpotAngle = 26f;
        spot.shadows = LightShadows.None;
        spot.renderMode = LightRenderMode.ForcePixel;

        GameObject pointGo = new GameObject("LampGlowLight");
        pointGo.transform.SetParent(root.transform, false);
        pointGo.transform.localPosition = new Vector3(0f, 0.19f, 0f);
        Light point = pointGo.AddComponent<Light>();
        point.type = LightType.Point;
        point.color = new Color(1f, 0.68f, 0.34f);
        point.intensity = 1.4f;
        point.range = 4f;
        point.shadows = LightShadows.None;
        point.renderMode = LightRenderMode.ForceVertex;

        point.enabled = false;
        spot.enabled = false;
        flame.gameObject.SetActive(false);

        // Visible volumetric-looking cone. It is scaled every frame by
        // FireLamp to match the spot light and stop at the nearest wall.
        if (beamMaterial != null)
        {
            GameObject beamGo = new GameObject("Beam");
            beamGo.transform.SetParent(root.transform, false);
            beamGo.transform.localPosition = spotGo.transform.localPosition;
            beamGo.transform.localRotation = Quaternion.identity;
            MeshFilter beamFilter = beamGo.AddComponent<MeshFilter>();
            beamFilter.sharedMesh = CreateBeamMesh();
            MeshRenderer beamRenderer = beamGo.AddComponent<MeshRenderer>();
            beamRenderer.sharedMaterial = beamMaterial;
            beamRenderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            beamRenderer.receiveShadows = false;
            beamRenderer.lightProbeUsage =
                UnityEngine.Rendering.LightProbeUsage.Off;
            beamRenderer.reflectionProbeUsage =
                UnityEngine.Rendering.ReflectionProbeUsage.Off;
            beamGo.SetActive(false);
            lamp.beamRoot = beamGo.transform;
        }

        lamp.spotLight = spot;
        lamp.glowLight = point;
        lamp.flameRoot = flame.gameObject;
        lamp.flameParticles = flame;
        lamp.beamLength = 7f;
        lamp.burnRange = 16f;
        lamp.dissolveSeconds = 2f;
        lamp.fuel = lamp.capacity;

        SavePrefab(root, ResourceFolder + "/FireLamp.prefab");
    }

    // ------------------------------------------------------------------
    // FOG CHUNK
    // ------------------------------------------------------------------

    private static void BuildFogChunk(Material fogMaterial)
    {
        GameObject root = new GameObject("FogChunk");

        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 2f, 0f);
        box.size = new Vector3(8f, 4f, 8f);

        FogChunk chunk = root.AddComponent<FogChunk>();
        chunk.density = 1f;
        chunk.passableBelow = 0.35f;
        chunk.damagePerSecond = 4.5f;
        chunk.damageRadius = 1.4f;

        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        chunk.visualRoot = visual.transform;

        Material smoke = fogMaterial != null
            ? fogMaterial
            : AssetDatabase.LoadAssetAtPath<Material>(SmokeMaterialPath);

        ParticleSystem body = CreateFogParticles(visual.transform, "FogBody",
            new Vector3(7f, 2.6f, 7f), new Vector3(0f, 2.0f, 0f),
            7f, 4.5f, 7.5f, 10f, 16f,
            new Color(0.055f, 0.10f, 0.24f, 0.34f), 90, smoke);
        ParticleSystem low = CreateFogParticles(visual.transform, "FogLow",
            new Vector3(7.4f, 0.5f, 7.4f), new Vector3(0f, 0.55f, 0f),
            5f, 3.5f, 5.5f, 8f, 13f,
            new Color(0.07f, 0.13f, 0.30f, 0.26f), 70, smoke);

        chunk.fogParticles = new[] { body, low };

        Material smokeAdd = AssetDatabase.LoadAssetAtPath<Material>(SmokeAddMaterialPath);
        Material flameMaterial = AssetDatabase.LoadAssetAtPath<Material>(FlameMaterialPath);
        ParticleSystem burn = CreateParticles(visual.transform, "BurnSparks",
            new Vector3(3.5f, 1.2f, 3.5f), Vector3.zero,
            28f, 0.25f, 0.55f, 0.25f, 0.55f,
            new Color(1f, 0.50f, 0.12f, 0.9f), 50,
            flameMaterial != null ? flameMaterial : smokeAdd,
            ParticleSystemShapeType.Cone, 18f, 0.15f, 0.45f, true);
        ParticleSystem.ShapeModule burnShape = burn.shape;
        burnShape.rotation = new Vector3(-90f, 0f, 0f);
        burn.gameObject.SetActive(false);
        chunk.burnEffect = burn.gameObject;

        SavePrefab(root, ResourceFolder + "/FogChunk.prefab");
    }

    // ------------------------------------------------------------------
    // FOG ZONE
    // ------------------------------------------------------------------

    private static void BuildFogZone(Material fogMaterial)
    {
        GameObject root = new GameObject("DarkFogZone");

        BoxCollider box = root.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, 4f, 0f);
        box.size = new Vector3(28f, 8f, 28f);

        FogDamageVolume damage = root.AddComponent<FogDamageVolume>();
        damage.damagePerSecond = 3.5f;
        damage.warningInterval = 6f;
        damage.edgeMargin = 0.35f;

        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);

        Material smoke = fogMaterial != null
            ? fogMaterial
            : AssetDatabase.LoadAssetAtPath<Material>(SmokeMaterialPath);

        CreateFogParticles(visual.transform, "FogHigh",
            new Vector3(26f, 5.5f, 26f), new Vector3(0f, 4.4f, 0f),
            9f, 6f, 10f, 12f, 18f,
            new Color(0.05f, 0.09f, 0.22f, 0.24f), 110, smoke);
        CreateFogParticles(visual.transform, "FogMid",
            new Vector3(27f, 2.2f, 27f), new Vector3(0f, 1.7f, 0f),
            7f, 4.5f, 7.5f, 9f, 14f,
            new Color(0.065f, 0.12f, 0.28f, 0.28f), 90, smoke);
        CreateFogParticles(visual.transform, "FogGround",
            new Vector3(27.5f, 0.6f, 27.5f), new Vector3(0f, 0.6f, 0f),
            6f, 3.5f, 6f, 8f, 12f,
            new Color(0.08f, 0.14f, 0.32f, 0.22f), 80, smoke);

        SavePrefab(root, ResourceFolder + "/DarkFogZone.prefab");
    }

    // ------------------------------------------------------------------
    // BURN FIRE
    // ------------------------------------------------------------------

    private static void BuildBurnFire(Material wood, Material stone)
    {
        GameObject root = new GameObject("BurnFire");

        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.32f, 0f);
        box.size = new Vector3(1.3f, 0.64f, 1.3f);

        BurnFire fire = root.AddComponent<BurnFire>();
        fire.refuelRange = 4.5f;

        for (int i = 0; i < 4; i++)
        {
            float angle = i * 45f;
            Part(root.transform, "Log" + (i + 1), PrimitiveType.Cylinder,
                new Vector3(0f, 0.13f + i * 0.015f, 0f),
                new Vector3(0.085f, 0.52f, 0.085f), wood,
                new Vector3(0f, angle, 90f));
        }

        for (int i = 0; i < 9; i++)
        {
            float angle = i * 40f * Mathf.Deg2Rad;
            Part(root.transform, "Stone" + (i + 1), PrimitiveType.Sphere,
                new Vector3(Mathf.Cos(angle) * 0.82f, 0.07f,
                    Mathf.Sin(angle) * 0.82f),
                new Vector3(0.26f, 0.19f, 0.24f), stone,
                new Vector3(0f, angle * Mathf.Rad2Deg, 0f));
        }

        GameObject vfxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FireCirclePath);
        if (vfxPrefab != null)
        {
            GameObject vfx = Object.Instantiate(vfxPrefab, root.transform);
            vfx.name = "Fire";
            vfx.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            vfx.transform.localRotation = Quaternion.identity;
            vfx.transform.localScale = Vector3.one * 0.85f;
            fire.fireParticles = vfx.GetComponentsInChildren<ParticleSystem>(true);
        }

        GameObject lightGo = new GameObject("FireLight");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.63f, 0.28f);
        light.intensity = 4.2f;
        light.range = 9f;
        light.shadows = LightShadows.None;
        light.renderMode = LightRenderMode.ForcePixel;
        fire.fireLight = light;

        SavePrefab(root, ResourceFolder + "/BurnFire.prefab");
    }

    // ------------------------------------------------------------------
    // PARTICLES
    // ------------------------------------------------------------------

    private static ParticleSystem CreateFogParticles(Transform parent, string name,
        Vector3 shapeScale, Vector3 shapePosition, float rate,
        float sizeMin, float sizeMax, float lifetimeMin, float lifetimeMax,
        Color color, int maxParticles, Material material)
    {
        ParticleSystem ps = CreateParticles(parent, name, shapeScale, shapePosition,
            rate, sizeMin, sizeMax, lifetimeMin, lifetimeMax, color, maxParticles,
            material, ParticleSystemShapeType.Box, 25f, 0.05f, 0.22f, false);

        ParticleSystem.MainModule main = ps.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.28f;
        noise.frequency = 0.12f;
        noise.scrollSpeed = 0.04f;
        noise.damping = true;
        noise.quality = ParticleSystemNoiseQuality.Low;

        return ps;
    }

    private static ParticleSystem CreateParticles(Transform parent, string name,
        Vector3 shapeScale, Vector3 shapePosition, float rate,
        float sizeMin, float sizeMax, float lifetimeMin, float lifetimeMax,
        Color color, int maxParticles, Material material,
        ParticleSystemShapeType shapeType, float coneAngle,
        float speedMin, float speedMax, bool localSpace)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 5f;
        main.loop = true;
        main.prewarm = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetimeMin, lifetimeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startColor = new ParticleSystem.MinMaxGradient(color);
        main.maxParticles = maxParticles;
        main.gravityModifier = 0f;
        main.simulationSpace = localSpace
            ? ParticleSystemSimulationSpace.Local
            : ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = rate;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = shapeType;
        shape.scale = shapeScale;
        shape.position = shapePosition;
        if (shapeType == ParticleSystemShapeType.Cone)
        {
            shape.angle = coneAngle;
            shape.radius = 0.04f;
        }

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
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
                new GradientAlphaKey(0.75f, 0.7f),
                new GradientAlphaKey(0f, 1f)
            });
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve();
        sizeCurve.AddKey(0f, 0.35f);
        sizeCurve.AddKey(0.25f, 0.85f);
        sizeCurve.AddKey(1f, 0.55f);
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sortMode = ParticleSystemSortMode.Distance;
        renderer.maxParticleSize = 1f;
        if (material != null) renderer.sharedMaterial = material;

        ps.Play();
        return ps;
    }

    private static ParticleSystem CreateFlame(Transform parent)
    {
        Material flameMaterial =
            AssetDatabase.LoadAssetAtPath<Material>(FlameMaterialPath);
        if (flameMaterial == null)
            flameMaterial = AssetDatabase.LoadAssetAtPath<Material>(SmokeAddMaterialPath);

        ParticleSystem ps = CreateParticles(parent, "Flame",
            new Vector3(0.03f, 0.02f, 0.03f), Vector3.zero,
            24f, 0.02f, 0.045f, 0.18f, 0.36f,
            new Color(1f, 0.62f, 0.20f, 0.95f), 32, flameMaterial,
            ParticleSystemShapeType.Cone, 10f, 0.05f, 0.14f, true);

        ParticleSystem.MainModule main = ps.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.02f;
        noise.frequency = 1.2f;

        return ps;
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------

    private static GameObject Part(Transform parent, string name,
        PrimitiveType type, Vector3 localPosition, Vector3 localScale,
        Material material, Vector3 localEuler = default)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localRotation = Quaternion.Euler(localEuler);
        part.transform.localScale = localScale;

        Renderer renderer = part.GetComponent<Renderer>();
        if (renderer != null && material != null)
            renderer.sharedMaterial = material;

        return part;
    }

    private static Material CreateLitMaterial(string path, Color color,
        float metallic, float smoothness)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        else if (shader != null)
        {
            material.shader = shader;
        }

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color"))
            material.SetColor("_Color", color);
        if (material.HasProperty("_Metallic"))
            material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness"))
            material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_Glossiness"))
            material.SetFloat("_Glossiness", smoothness);

        material.color = color;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material CreateUnlitMaterial(string path, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");

        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        else if (shader != null)
        {
            material.shader = shader;
        }

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color"))
            material.SetColor("_Color", color);

        material.color = color;
        EditorUtility.SetDirty(material);
        return material;
    }

    // ------------------------------------------------------------------
    // SURVIVAL SHADER MATERIALS
    // ------------------------------------------------------------------

    private static Material CreateDissolveFogMaterial()
    {
        Shader shader = Shader.Find("Survival/FogParticles");
        if (shader == null)
        {
            Debug.LogWarning(
                "Survival/FogParticles shader not found. Fog keeps the " +
                "plain smoke material and will not react to the lamp.");
            return AssetDatabase.LoadAssetAtPath<Material>(SmokeMaterialPath);
        }

        string path = MaterialFolder + "/FogDissolveSmoke.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            material.shader = shader;
        }

        Texture smoke = AssetDatabase.LoadAssetAtPath<Texture>(SmokeFreeTexturePath);
        if (smoke != null) material.SetTexture("_MainTex", smoke);

        material.SetColor("_Color", new Color(1.45f, 1.95f, 2.15f, 1.12f));
        material.SetColor("_WispColor", new Color(0.6f, 0.92f, 1f, 1f));
        material.SetFloat("_WispStrength", 0.22f);
        material.SetFloat("_WispScale", 0.13f);
        material.SetFloat("_WispSpeed", 0.045f);
        material.SetColor("_LampColor", new Color(1f, 0.78f, 0.5f, 1f));
        material.SetFloat("_LampBoost", 1f);
        material.SetFloat("_LampAlphaBoost", 0.3f);
        material.SetFloat("_NoiseScale", 0.18f);
        material.SetFloat("_NoiseSpeed", 0.06f);
        material.SetColor("_BurnColor", new Color(1f, 0.38f, 0.07f, 1f));
        material.SetFloat("_BurnRadius", 2.4f);
        material.SetFloat("_BurnStrength", 0f);

        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>
    /// Heavy, inky violet fog for the permanent dark zones. It shares the
    /// smoke vocabulary of the dissolvable chunks but never opens a burn hole,
    /// so the player can tell the two apart at a glance.
    /// </summary>
    private static Material CreateDarkFogMaterial()
    {
        Shader shader = Shader.Find("Survival/DarkFogParticles");
        if (shader == null)
        {
            Debug.LogWarning(
                "Survival/DarkFogParticles shader not found. Dark fog keeps " +
                "the plain smoke material.");
            return AssetDatabase.LoadAssetAtPath<Material>(SmokeMaterialPath);
        }

        string path = MaterialFolder + "/DarkFogSmoke.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            material.shader = shader;
        }

        Texture smoke = AssetDatabase.LoadAssetAtPath<Texture>(SmokeTexturePath);
        if (smoke != null) material.SetTexture("_MainTex", smoke);

        material.SetColor("_Color", new Color(0.9f, 0.62f, 1.15f, 1.2f));
        material.SetColor("_MistColor", new Color(0.34f, 0.2f, 0.62f, 1f));
        material.SetFloat("_MistLift", 0.5f);
        material.SetFloat("_Opacity", 1.25f);
        material.SetColor("_VeinColor", new Color(0.42f, 0.22f, 0.78f, 1f));
        material.SetFloat("_VeinStrength", 0.42f);
        material.SetFloat("_VeinScale", 0.15f);
        material.SetFloat("_VeinSpeed", 0.03f);
        material.SetFloat("_VeinThreshold", 0.45f);
        material.SetColor("_LampScatterColor", new Color(0.65f, 0.42f, 0.95f, 1f));
        material.SetFloat("_LampBoost", 0.4f);
        material.SetFloat("_LampAlphaBoost", 0.1f);

        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material CreateBeamMaterial()
    {
        Shader shader = Shader.Find("Survival/LampBeam");
        if (shader == null)
        {
            Debug.LogWarning(
                "Survival/LampBeam shader not found. The lamp will not " +
                "draw a visible beam.");
            return null;
        }

        string path = MaterialFolder + "/LampBeam.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            material.shader = shader;
        }

        Texture smoke = AssetDatabase.LoadAssetAtPath<Texture>(SmokeTexturePath);
        if (smoke != null) material.SetTexture("_MainTex", smoke);

        material.SetColor("_Color", new Color(1f, 0.62f, 0.28f, 1f));
        material.SetFloat("_Intensity", 0.5f);
        material.SetFloat("_NoiseScale", 1.3f);
        material.SetFloat("_ScrollSpeed", 0.2f);
        material.SetFloat("_Pulse", 0.15f);
        material.SetFloat("_Contact", 0f);

        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>
    /// Unit cone: apex at the origin, base at local z = 1 with radius 1.
    /// FireLamp scales it to the light angle and to the first wall.
    /// </summary>
    private static Mesh CreateBeamMesh()
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(BeamMeshPath);
        if (mesh != null) return mesh;

        EnsureFolder("Assets", "Meshes");

        const int segments = 32;
        Vector3[] vertices = new Vector3[segments + 2];
        Vector2[] uvs = new Vector2[segments + 2];
        int[] triangles = new int[segments * 3];

        vertices[0] = Vector3.zero;
        uvs[0] = new Vector2(0.5f, 0f);

        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float angle = t * Mathf.PI * 2f;
            vertices[i + 1] = new Vector3(
                Mathf.Cos(angle), Mathf.Sin(angle), 1f);
            uvs[i + 1] = new Vector2(t, 1f);
        }

        for (int i = 0; i < segments; i++)
        {
            int t = i * 3;
            triangles[t] = 0;
            triangles[t + 1] = i + 2;
            triangles[t + 2] = i + 1;
        }

        mesh = new Mesh();
        mesh.name = "LampBeamCone";
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        AssetDatabase.CreateAsset(mesh, BeamMeshPath);
        return mesh;
    }

    private static void SavePrefab(GameObject root, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
        Object.DestroyImmediate(root);

        if (!success)
            Debug.LogError("Failed to save prefab: " + path);
    }

    private static void EnsureFolder(string parent, string child)
    {
        string path = parent + "/" + child;
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, child);
    }
}
