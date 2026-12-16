#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the reusable horror portal prefab (frame, swirling rift, rune ring,
/// skull, particles, lights and drone audio) and drops one instance into the
/// open scene. Run from Tools > Gemini Home > Challenge > Build Portal.
/// </summary>
public static class ChallengePortalBuilder
{
    private const string PrefabFolder = "Assets/Prefabs/ChallengePortal";
    private const string MaterialFolder = PrefabFolder + "/Materials";
    private const string TextureFolder = PrefabFolder + "/Textures";
    private const string MeshFolder = PrefabFolder + "/Meshes";
    private const string PrefabPath = "Assets/Prefabs/ChallengePortal.prefab";

    private static readonly Vector3 PlacementPosition = new Vector3(84.5f, -1.718f, 59f);

    [MenuItem("Tools/Gemini Home/Challenge/Build Portal")]
    public static void BuildPortal()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Challenge Portal",
                "Exit play mode before building the portal.", "OK");
            return;
        }

        EnsureFolder("Assets/Prefabs");
        EnsureFolder(PrefabFolder);
        EnsureFolder(MaterialFolder);
        EnsureFolder(TextureFolder);
        EnsureFolder(MeshFolder);

        Shader riftShader = Shader.Find("Custom/PortalSwirl");
        if (riftShader == null)
        {
            Debug.LogError("[ChallengePortalBuilder] Custom/PortalSwirl shader was not found. " +
                           "Let Unity finish importing Assets/Shaders/PortalSwirl.shader and run again.");
            return;
        }

        Material obsidian = CreateLitMaterial("Portal_Obsidian",
            new Color(0.022f, 0.018f, 0.032f), 0.88f, 0.25f,
            new Color(0.03f, 0.008f, 0.055f));
        Material bone = CreateLitMaterial("Portal_Bone",
            new Color(0.62f, 0.57f, 0.46f), 0.28f, 0f, Color.black);
        Material rune = CreateLitMaterial("Portal_Rune",
            new Color(0.10f, 0.03f, 0.16f), 0.72f, 0f,
            new Color(0.62f, 0.12f, 1f) * 5f);
        Material eye = CreateLitMaterial("Portal_Eye",
            new Color(0.05f, 0.01f, 0.08f), 0.90f, 0f,
            new Color(0.72f, 0.20f, 1f) * 8f);

        Texture2D softCircle = CreateSoftCircleTexture();
        Material vortexMaterial = CreateParticleMaterial("Portal_Vortex", softCircle,
            new Color(0.72f, 0.38f, 1f, 0.95f), true);
        Material emberMaterial = CreateParticleMaterial("Portal_Embers", softCircle,
            new Color(0.35f, 1f, 0.78f, 0.95f), true);
        Material mistMaterial = CreateParticleMaterial("Portal_Mist", softCircle,
            new Color(0.34f, 0.10f, 0.48f, 0.11f), false);

        Material rift = CreateRiftMaterial("Portal_Rift", riftShader,
            new Color(0.035f, 0.006f, 0.10f), new Color(0.46f, 0.05f, 0.82f),
            new Color(0.10f, 0.95f, 0.68f), 0.30f, 2.2f, 2.7f, 1.7f, 1f);
        Material riftGlow = CreateRiftMaterial("Portal_RiftGlow", riftShader,
            new Color(0.02f, 0.003f, 0.06f), new Color(0.32f, 0.03f, 0.62f),
            new Color(0.05f, 0.62f, 0.46f), 0.18f, 1.5f, 3.4f, 0.9f, 0.28f);

        Mesh frameTorus = CreateTorusMesh("PortalFrameTorus", 1.95f, 0.30f, 72, 14);
        Mesh runeTorus = CreateTorusMesh("PortalRuneTorus", 1.52f, 0.045f, 96, 8);
        Mesh spikeMesh = CreateConeMesh("PortalSpike", 0.24f, 1f, 8);
        Mesh hornMesh = CreateConeMesh("PortalHorn", 0.11f, 0.55f, 7);

        GameObject root = new GameObject("ChallengePortal");
        root.transform.position = PlacementPosition;
        root.transform.rotation = Quaternion.identity;

        BoxCollider blocker = root.AddComponent<BoxCollider>();
        blocker.center = new Vector3(0f, 2.3f, 0f);
        blocker.size = new Vector3(4.6f, 4.8f, 0.9f);

        AudioSource audio = root.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.loop = true;
        audio.spatialBlend = 1f;
        audio.rolloffMode = AudioRolloffMode.Linear;
        audio.minDistance = 2.5f;
        audio.maxDistance = 24f;
        audio.volume = 0.32f;

        ChallengePortal portal = root.AddComponent<ChallengePortal>();
        portal.portalName = "THE HOLLOW GATE";
        portal.destinationSceneName = "";
        portal.gatewayEnabled = true;

        BuildBase(root.transform, obsidian, rune);
        BuildFrame(root.transform, obsidian, frameTorus);
        Transform runeRing = BuildRuneRing(root.transform, rune, runeTorus);
        Transform riftSurface = BuildRift(root.transform, rift, riftGlow);
        BuildSpikes(root.transform, obsidian, bone, spikeMesh, hornMesh);
        BuildSkull(root.transform, bone, eye, hornMesh);

        ParticleSystem vortex = BuildVortex(root.transform, vortexMaterial);
        ParticleSystem embers = BuildEmbers(root.transform, emberMaterial);
        BuildMist(root.transform, mistMaterial);

        Light portalLight = BuildPointLight(root.transform, "PortalLight",
            new Vector3(0f, 2.35f, -0.75f), new Color(0.62f, 0.16f, 1f),
            3.8f, 11f, LightShadows.Soft);
        Light rimLight = BuildPointLight(root.transform, "RimLight",
            new Vector3(0f, 0.55f, -1.15f), new Color(0.12f, 0.95f, 0.68f),
            1.8f, 7f, LightShadows.None);
        BuildPointLight(root.transform, "SkullGlow",
            new Vector3(0f, 4.55f, -0.48f), new Color(0.72f, 0.20f, 1f),
            0.85f, 2.6f, LightShadows.None);

        portal.riftSurface = riftSurface;
        portal.runeRing = runeRing;
        portal.portalLight = portalLight;
        portal.rimLight = rimLight;
        portal.vortex = vortex;
        portal.embers = embers;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
        Object.DestroyImmediate(root);

        if (!saved || prefab == null)
        {
            Debug.LogError("[ChallengePortalBuilder] Failed to save " + PrefabPath);
            return;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // Replace any previous placement so re-running the builder refreshes
        // the scene instance from the rebuilt prefab.
        GameObject existing = GameObject.Find("ChallengePortal");
        if (existing != null) Object.DestroyImmediate(existing);

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.name = "ChallengePortal";
        instance.transform.position = PlacementPosition;
        instance.transform.rotation = Quaternion.identity;
        Undo.RegisterCreatedObjectUndo(instance, "Place Challenge Portal");
        Selection.activeGameObject = instance;
        EditorGUIUtility.PingObject(instance);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        Debug.Log("[ChallengePortalBuilder] Built " + PrefabPath +
                  " and placed it at " + PlacementPosition +
                  ". The scene was left unsaved.");
    }

    // ------------------------------------------------------------------
    // STRUCTURE
    // ------------------------------------------------------------------

    private static void BuildBase(Transform parent, Material obsidian, Material rune)
    {
        AddPart(parent, "Base", PrimitiveType.Cylinder,
            new Vector3(0f, 0.08f, 0f), new Vector3(4.4f, 0.08f, 3.4f), obsidian);

        for (int i = 0; i < 12; i++)
        {
            float angle = i * 30f;
            float radians = angle * Mathf.Deg2Rad;
            float x = Mathf.Cos(radians) * 1.72f;
            float z = Mathf.Sin(radians) * 1.18f;

            AddPart(parent, "Rune_" + i, PrimitiveType.Cube,
                new Vector3(x, 0.18f, z), new Vector3(0.22f, 0.02f, 0.06f),
                rune, new Vector3(0f, -angle, 0f));
        }
    }

    private static void BuildFrame(Transform parent, Material obsidian, Mesh frameTorus)
    {
        AddMeshPart(parent, "Frame", frameTorus, obsidian,
            new Vector3(0f, 2.35f, 0f), Vector3.zero, Vector3.one, true);
    }

    private static Transform BuildRuneRing(Transform parent, Material rune, Mesh runeTorus)
    {
        GameObject ring = AddMeshPart(parent, "RuneRing", runeTorus, rune,
            new Vector3(0f, 2.35f, -0.02f), Vector3.zero, Vector3.one, false);

        // A second, smaller ring gives the runes some depth.
        AddMeshPart(ring.transform, "RuneRingInner", runeTorus, rune,
            new Vector3(0f, 0f, 0.05f), new Vector3(0f, 0f, 22.5f),
            new Vector3(0.82f, 0.82f, 0.82f), false);

        return ring.transform;
    }

    private static Transform BuildRift(Transform parent, Material rift, Material glow)
    {
        GameObject surface = GameObject.CreatePrimitive(PrimitiveType.Quad);
        surface.name = "Rift";
        surface.transform.SetParent(parent, false);
        surface.transform.localPosition = new Vector3(0f, 2.35f, 0.03f);
        surface.transform.localRotation = Quaternion.identity;
        surface.transform.localScale = new Vector3(3.15f, 3.35f, 1f);

        Object.DestroyImmediate(surface.GetComponent<Collider>());
        MeshRenderer renderer = surface.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = rift;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        GameObject halo = GameObject.CreatePrimitive(PrimitiveType.Quad);
        halo.name = "RiftHalo";
        halo.transform.SetParent(parent, false);
        halo.transform.localPosition = new Vector3(0f, 2.35f, 0.10f);
        halo.transform.localRotation = Quaternion.identity;
        halo.transform.localScale = new Vector3(3.65f, 3.85f, 1f);

        Object.DestroyImmediate(halo.GetComponent<Collider>());
        MeshRenderer haloRenderer = halo.GetComponent<MeshRenderer>();
        haloRenderer.sharedMaterial = glow;
        haloRenderer.shadowCastingMode = ShadowCastingMode.Off;
        haloRenderer.receiveShadows = false;

        return surface.transform;
    }

    private static void BuildSpikes(Transform parent, Material obsidian, Material bone,
        Mesh spikeMesh, Mesh hornMesh)
    {
        for (int i = 0; i < 12; i++)
        {
            float angle = i * 30f;
            float radians = angle * Mathf.Deg2Rad;
            if (Mathf.Sin(radians) < -0.72f) continue; // no spikes through the floor

            float length = 0.75f + (i % 3) * 0.35f;
            float radius = 2.22f + length * 0.5f;

            AddMeshPart(parent, "Spike_" + i, spikeMesh,
                i % 4 == 0 ? bone : obsidian,
                new Vector3(Mathf.Cos(radians) * radius,
                            2.35f + Mathf.Sin(radians) * radius, 0f),
                new Vector3(0f, 0f, angle - 90f),
                new Vector3(1f, length, 1f), true);
        }

        // Two larger horns framing the skull.
        AddMeshPart(parent, "SkullHornLeft", hornMesh, bone,
            new Vector3(-0.28f, 4.82f, -0.12f),
            new Vector3(0f, 0f, 32f), new Vector3(1.4f, 1.2f, 1.4f), true);
        AddMeshPart(parent, "SkullHornRight", hornMesh, bone,
            new Vector3(0.28f, 4.82f, -0.12f),
            new Vector3(0f, 0f, -32f), new Vector3(1.4f, 1.2f, 1.4f), true);
    }

    private static void BuildSkull(Transform parent, Material bone, Material eye,
        Mesh hornMesh)
    {
        GameObject skull = new GameObject("Skull");
        skull.transform.SetParent(parent, false);
        skull.transform.localPosition = new Vector3(0f, 4.58f, -0.22f);

        AddPart(skull.transform, "Cranium", PrimitiveType.Sphere,
            Vector3.zero, new Vector3(0.62f, 0.64f, 0.54f), bone);
        AddPart(skull.transform, "Jaw", PrimitiveType.Cube,
            new Vector3(0f, -0.34f, -0.06f), new Vector3(0.42f, 0.18f, 0.32f), bone);

        AddPart(skull.transform, "EyeLeft", PrimitiveType.Sphere,
            new Vector3(-0.16f, 0.04f, -0.24f), new Vector3(0.14f, 0.17f, 0.10f), eye);
        AddPart(skull.transform, "EyeRight", PrimitiveType.Sphere,
            new Vector3(0.16f, 0.04f, -0.24f), new Vector3(0.14f, 0.17f, 0.10f), eye);

        for (int i = 0; i < 4; i++)
        {
            AddPart(skull.transform, "Tooth_" + i, PrimitiveType.Cube,
                new Vector3(-0.135f + i * 0.09f, -0.23f, -0.24f),
                new Vector3(0.055f, 0.12f, 0.05f), bone);
        }

        AddMeshPart(skull.transform, "HornLeft", hornMesh, bone,
            new Vector3(-0.34f, 0.28f, 0.02f),
            new Vector3(0f, 0f, 42f), new Vector3(1.1f, 1f, 1.1f), true);
        AddMeshPart(skull.transform, "HornRight", hornMesh, bone,
            new Vector3(0.34f, 0.28f, 0.02f),
            new Vector3(0f, 0f, -42f), new Vector3(1.1f, 1f, 1.1f), true);
    }

    // ------------------------------------------------------------------
    // PARTICLES / LIGHTS
    // ------------------------------------------------------------------

    private static ParticleSystem BuildVortex(Transform parent, Material material)
    {
        ParticleSystem ps = CreateParticleSystem(parent, "Vortex", material,
            new Vector3(0f, 2.35f, 0f));

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.duration = 4f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.7f, 2.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.16f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.88f, 0.72f, 1f, 1f));
        main.maxParticles = 520;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 82f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Donut;
        shape.radius = 1.55f;
        shape.donutRadius = 0.20f;
        shape.radiusThickness = 1f;
        shape.arc = 360f;
        shape.arcMode = ParticleSystemShapeMultiModeValue.Random;

        ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        // Every curve in this module must share one mode (two constants).
        velocity.x = Range(0f, 0f);
        velocity.y = Range(0.02f, 0.12f);
        velocity.z = Range(0f, 0f);
        velocity.radial = Range(-0.85f, -0.55f);
        velocity.orbitalX = Range(0f, 0f);
        velocity.orbitalY = Range(0f, 0f);
        velocity.orbitalZ = Range(-0.22f, 0.22f);
        velocity.speedModifier = Range(1f, 1f);

        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = BuildGradient(
            new Color(0.86f, 0.70f, 1f), new Color(0.58f, 0.14f, 1f),
            new Color(0.16f, 1f, 0.76f));

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, BuildSizeCurve(0.2f, 1f, 0.1f));

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.14f;
        noise.frequency = 0.55f;
        noise.scrollSpeed = 0.45f;
        noise.damping = true;

        ps.Play();
        return ps;
    }

    private static ParticleSystem BuildEmbers(Transform parent, Material material)
    {
        ParticleSystem ps = CreateParticleSystem(parent, "Embers", material,
            new Vector3(0f, 0.22f, 0f));

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.duration = 5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.34f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.55f, 1f, 0.82f, 1f));
        main.maxParticles = 160;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 11f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 1.85f;
        shape.radiusThickness = 0.15f;
        shape.arc = 360f;

        ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = Range(0f, 0f);
        velocity.y = Range(0.25f, 0.55f);
        velocity.z = Range(0f, 0f);
        velocity.radial = Range(-0.05f, 0.03f);
        velocity.orbitalX = Range(0f, 0f);
        velocity.orbitalY = Range(0f, 0f);
        velocity.orbitalZ = Range(0f, 0f);
        velocity.speedModifier = Range(1f, 1f);

        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = BuildGradient(
            new Color(0.60f, 1f, 0.84f), new Color(0.58f, 0.28f, 1f),
            new Color(0.88f, 0.30f, 1f));

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, BuildSizeCurve(0.4f, 1f, 0.15f));

        ps.Play();
        return ps;
    }

    private static void BuildMist(Transform parent, Material material)
    {
        ParticleSystem ps = CreateParticleSystem(parent, "Mist", material,
            new Vector3(0f, 0.20f, 0f));

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.duration = 7f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 3.1f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.55f, 0.28f, 0.75f, 1f));
        main.maxParticles = 70;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 3.2f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(4.2f, 0.05f, 3.0f);

        ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = Range(0f, 0f);
        velocity.y = Range(0.03f, 0.08f);
        velocity.z = Range(0f, 0f);
        velocity.radial = Range(0f, 0f);
        velocity.orbitalX = Range(0f, 0f);
        velocity.orbitalY = Range(0f, 0f);
        velocity.orbitalZ = Range(0f, 0f);
        velocity.speedModifier = Range(1f, 1f);

        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = BuildGradient(
            new Color(0.42f, 0.18f, 0.62f), new Color(0.30f, 0.10f, 0.45f),
            new Color(0.18f, 0.06f, 0.28f));

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, BuildSizeCurve(0.7f, 1.25f, 0.4f));

        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sortingFudge = 20f;

        ps.Play();
    }

    private static ParticleSystem CreateParticleSystem(Transform parent, string name,
        Material material, Vector3 localPosition)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.alignment = ParticleSystemRenderSpace.View;
        renderer.sortMode = ParticleSystemSortMode.Distance;
        renderer.minParticleSize = 0f;
        renderer.maxParticleSize = 0.6f;

        return ps;
    }

    private static Light BuildPointLight(Transform parent, string name,
        Vector3 localPosition, Color color, float intensity, float range,
        LightShadows shadows)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;

        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = shadows;
        light.shadowStrength = 0.8f;
        light.renderMode = LightRenderMode.Auto;

        return light;
    }

    // ------------------------------------------------------------------
    // MATERIALS / TEXTURES / MESHES
    // ------------------------------------------------------------------

    private static Material CreateLitMaterial(string name, Color color,
        float smoothness, float metallic, Color emission)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material material = GetOrCreateMaterial(name, shader);

        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);

        if (emission.maxColorComponent > 0.001f)
        {
            material.EnableKeyword("_EMISSION");
            if (material.HasProperty("_EmissionColor"))
                material.SetColor("_EmissionColor", emission);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            material.DisableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        }

        material.color = color;
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material CreateRiftMaterial(string name, Shader shader,
        Color colorA, Color colorB, Color colorC, float speed, float twist,
        float noiseScale, float intensity, float alpha)
    {
        Material material = GetOrCreateMaterial(name, shader);

        if (material.HasProperty("_ColorA")) material.SetColor("_ColorA", colorA);
        if (material.HasProperty("_ColorB")) material.SetColor("_ColorB", colorB);
        if (material.HasProperty("_ColorC")) material.SetColor("_ColorC", colorC);
        if (material.HasProperty("_Speed")) material.SetFloat("_Speed", speed);
        if (material.HasProperty("_Twist")) material.SetFloat("_Twist", twist);
        if (material.HasProperty("_NoiseScale")) material.SetFloat("_NoiseScale", noiseScale);
        if (material.HasProperty("_Intensity")) material.SetFloat("_Intensity", intensity);
        if (material.HasProperty("_Alpha")) material.SetFloat("_Alpha", alpha);

        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetOverrideTag("RenderType", "Transparent");
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material CreateParticleMaterial(string name, Texture2D texture,
        Color color, bool additive)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Legacy Shaders/Particles/Additive");

        Material material = GetOrCreateMaterial(name, shader);

        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);

        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_Blend")) material.SetFloat("_Blend", additive ? 2f : 0f);
        if (material.HasProperty("_SrcBlend"))
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (material.HasProperty("_DstBlend"))
            material.SetFloat("_DstBlend", additive
                ? (float)BlendMode.One
                : (float)BlendMode.OneMinusSrcAlpha);
        if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);

        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.DisableKeyword("_ALPHATEST_ON");
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.color = color;

        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material GetOrCreateMaterial(string name, Shader shader)
    {
        string path = MaterialFolder + "/" + name + ".mat";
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

        return material;
    }

    private static Texture2D CreateSoftCircleTexture()
    {
        string path = TextureFolder + "/SoftCircle.png";
        const int size = 64;

        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size - 0.5f;
                float dy = (y + 0.5f) / size - 0.5f;
                float distance = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) * 2f);
                float alpha = 1f - distance;
                alpha = alpha * alpha * (3f - 2f * alpha);

                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();

        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Default;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Mesh CreateTorusMesh(string name, float majorRadius,
        float minorRadius, int majorSegments, int minorSegments)
    {
        string path = MeshFolder + "/" + name + ".asset";
        AssetDatabase.DeleteAsset(path);

        Vector3[] vertices = new Vector3[(majorSegments + 1) * (minorSegments + 1)];
        Vector3[] normals = new Vector3[vertices.Length];
        Vector2[] uvs = new Vector2[vertices.Length];
        int[] triangles = new int[majorSegments * minorSegments * 6];

        for (int i = 0; i <= majorSegments; i++)
        {
            float u = (float)i / majorSegments;
            float majorAngle = u * Mathf.PI * 2f;
            Vector3 center = new Vector3(Mathf.Cos(majorAngle) * majorRadius,
                Mathf.Sin(majorAngle) * majorRadius, 0f);
            Vector3 outward = new Vector3(Mathf.Cos(majorAngle),
                Mathf.Sin(majorAngle), 0f);

            for (int j = 0; j <= minorSegments; j++)
            {
                float v = (float)j / minorSegments;
                float minorAngle = v * Mathf.PI * 2f;
                Vector3 normal = outward * Mathf.Cos(minorAngle) +
                                 Vector3.forward * Mathf.Sin(minorAngle);

                int index = i * (minorSegments + 1) + j;
                vertices[index] = center + normal * minorRadius;
                normals[index] = normal;
                uvs[index] = new Vector2(u, v);
            }
        }

        int triangle = 0;
        for (int i = 0; i < majorSegments; i++)
        {
            for (int j = 0; j < minorSegments; j++)
            {
                int a = i * (minorSegments + 1) + j;
                int b = a + minorSegments + 1;
                int c = a + 1;
                int d = b + 1;

                triangles[triangle++] = a;
                triangles[triangle++] = b;
                triangles[triangle++] = c;

                triangles[triangle++] = c;
                triangles[triangle++] = b;
                triangles[triangle++] = d;
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = name;
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();

        AssetDatabase.CreateAsset(mesh, path);
        return AssetDatabase.LoadAssetAtPath<Mesh>(path);
    }

    private static Mesh CreateConeMesh(string name, float radius, float height,
        int segments)
    {
        string path = MeshFolder + "/" + name + ".asset";
        AssetDatabase.DeleteAsset(path);

        Vector3[] vertices = new Vector3[segments + 2];
        Vector3[] normals = new Vector3[vertices.Length];
        Vector2[] uvs = new Vector2[vertices.Length];
        int[] triangles = new int[segments * 6];

        vertices[0] = new Vector3(0f, height * 0.5f, 0f);
        normals[0] = Vector3.up;
        uvs[0] = new Vector2(0.5f, 1f);

        for (int i = 0; i < segments; i++)
        {
            float angle = (float)i / segments * Mathf.PI * 2f;
            float x = Mathf.Cos(angle) * radius;
            float z = Mathf.Sin(angle) * radius;

            vertices[i + 1] = new Vector3(x, -height * 0.5f, z);
            normals[i + 1] = new Vector3(x, radius * 0.5f, z).normalized;
            uvs[i + 1] = new Vector2((float)i / segments, 0f);
        }

        int center = segments + 1;
        vertices[center] = new Vector3(0f, -height * 0.5f, 0f);
        normals[center] = Vector3.down;
        uvs[center] = new Vector2(0.5f, 0f);

        int triangle = 0;
        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % segments;

            triangles[triangle++] = 0;
            triangles[triangle++] = i + 1;
            triangles[triangle++] = next + 1;

            triangles[triangle++] = center;
            triangles[triangle++] = next + 1;
            triangles[triangle++] = i + 1;
        }

        Mesh mesh = new Mesh();
        mesh.name = name;
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();

        AssetDatabase.CreateAsset(mesh, path);
        return AssetDatabase.LoadAssetAtPath<Mesh>(path);
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------

    private static GameObject AddPart(Transform parent, string name, PrimitiveType type,
        Vector3 localPosition, Vector3 localScale, Material material,
        Vector3 localEuler = default, bool keepCollider = false)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localRotation = Quaternion.Euler(localEuler);
        part.transform.localScale = localScale;

        if (!keepCollider)
        {
            Collider collider = part.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
        }

        MeshRenderer renderer = part.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }

        return part;
    }

    private static GameObject AddMeshPart(Transform parent, string name, Mesh mesh,
        Material material, Vector3 localPosition, Vector3 localEuler,
        Vector3 localScale, bool castShadows)
    {
        GameObject part = new GameObject(name);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localRotation = Quaternion.Euler(localEuler);
        part.transform.localScale = localScale;

        MeshFilter filter = part.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;

        MeshRenderer renderer = part.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = castShadows
            ? ShadowCastingMode.On
            : ShadowCastingMode.Off;
        renderer.receiveShadows = castShadows;

        return part;
    }

    private static Gradient BuildGradient(Color start, Color middle, Color end)
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(start, 0f),
                new GradientColorKey(middle, 0.45f),
                new GradientColorKey(end, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.16f),
                new GradientAlphaKey(1f, 0.72f),
                new GradientAlphaKey(0f, 1f)
            });

        return gradient;
    }

    private static AnimationCurve BuildSizeCurve(float start, float peak, float end)
    {
        AnimationCurve curve = new AnimationCurve();
        curve.AddKey(0f, start);
        curve.AddKey(0.3f, peak);
        curve.AddKey(1f, end);
        return curve;
    }

    private static ParticleSystem.MinMaxCurve Range(float min, float max)
    {
        return new ParticleSystem.MinMaxCurve(min, max);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path);
        string leaf = Path.GetFileName(path);
        if (string.IsNullOrEmpty(parent) || string.IsNullOrEmpty(leaf)) return;

        EnsureFolder(parent.Replace('\\', '/'));
        AssetDatabase.CreateFolder(parent.Replace('\\', '/'), leaf);
    }
}
#endif
