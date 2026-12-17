#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the reusable glowing grapple-orb prefab (core, energy shell, gyro
/// rings, point light, aura &amp; spark particles) and drops a handful of
/// instances into the open scene. Run from
/// Tools &gt; Gemini Home &gt; Grapple &gt; Build Prefab &amp; Place Points.
/// The scene is deliberately left dirty and unsaved.
/// </summary>
public static class GrapplePointBuilder
{
    private const string FolderRoot = "Assets/Prefabs/GrapplePoint";
    private const string MaterialFolder = FolderRoot + "/Materials";
    private const string MeshFolder = FolderRoot + "/Meshes";
    private const string PrefabPath = "Assets/Prefabs/GrapplePoint.prefab";
    private const string CoreMaterialPath = MaterialFolder + "/GrappleCore.mat";
    private const string ShellMaterialPath = MaterialFolder + "/GrappleShell.mat";
    private const string RingMaterialPath = MaterialFolder + "/GrappleRing.mat";
    private const string ParticleMaterialPath = MaterialFolder + "/GrappleParticle.mat";
    private const string RingMeshPath = MeshFolder + "/GrappleRingMesh.asset";

    private static readonly Color GlowColor = new Color(0.22f, 0.95f, 1f, 1f);

    private struct GrapplePlacement
    {
        public string name;
        public Vector3 position;

        public GrapplePlacement(string name, Vector3 position)
        {
            this.name = name;
            this.position = position;
        }
    }

    // Chosen in open air above landmarks: the house roof, the front yard,
    // the well, the outhouse and the trail toward the challenge portal.
    private static readonly GrapplePlacement[] Placements =
    {
        new GrapplePlacement("GrapplePoint_Roof", new Vector3(86f, 10f, 45f)),
        new GrapplePlacement("GrapplePoint_FrontYard", new Vector3(92f, 10f, 70f)),
        new GrapplePlacement("GrapplePoint_Well", new Vector3(102f, 8.5f, 62f)),
        new GrapplePlacement("GrapplePoint_Outhouse", new Vector3(130f, 10.5f, 88.5f)),
        new GrapplePlacement("GrapplePoint_PortalTrail", new Vector3(16f, 9.5f, 108f))
    };

    [MenuItem("Tools/Gemini Home/Grapple/Build Prefab & Place Points")]
    public static void BuildAll()
    {
        Shader glowShader = Shader.Find("Custom/GrappleGlow");
        Shader coreShader = Shader.Find("Custom/GrappleCore");
        if (glowShader == null || coreShader == null)
        {
            Debug.LogError("GrapplePointBuilder: required shaders are missing. " +
                "glow=" + (glowShader != null) + " core=" + (coreShader != null));
            return;
        }

        EnsureFolder(FolderRoot);
        EnsureFolder(MaterialFolder);
        EnsureFolder(MeshFolder);

        Material coreMaterial = BuildCoreMaterial(coreShader);
        Material shellMaterial = BuildGlowMaterial(ShellMaterialPath, glowShader,
            new Color(GlowColor.r, GlowColor.g, GlowColor.b, 0.82f), 1.45f, 2.2f, 2.6f);
        Material ringMaterial = BuildGlowMaterial(RingMaterialPath, glowShader,
            new Color(0.3f, 0.96f, 1f, 0.95f), 2.4f, 1f, 0f);
        Material particleMaterial = BuildGlowMaterial(ParticleMaterialPath, glowShader,
            new Color(0.85f, 0.99f, 1f, 1f), 2.1f, 1f, 0f);

        Mesh ringMesh = LoadOrCreateRingMesh();
        GameObject prefabAsset = BuildPrefab(coreMaterial, shellMaterial, ringMaterial, particleMaterial, ringMesh);

        Scene scene = SceneManager.GetActiveScene();
        int placed = 0;
        foreach (GrapplePlacement placement in Placements)
        {
            GameObject existing = GameObject.Find(placement.name);
            if (existing != null)
            {
                if (existing.GetComponent<GrapplePoint>() != null)
                    Object.DestroyImmediate(existing);
                else
                {
                    Debug.LogWarning("GrapplePointBuilder: '" + placement.name +
                        "' already exists and is not a grapple point; skipped.");
                    continue;
                }
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset, scene);
            instance.name = placement.name;
            instance.transform.position = placement.position;
            instance.transform.rotation = Quaternion.identity;
            placed++;
        }

        Debug.Log("GrapplePoint prefab built at " + PrefabPath + "; " + placed +
            " instances placed in '" + scene.name + "' (scene left unsaved).");
    }

    private static Material BuildCoreMaterial(Shader coreShader)
    {
        Material material = LoadOrCreateMaterial(CoreMaterialPath, coreShader);
        material.SetColor("_GlowColor", GlowColor);
        material.SetFloat("_Intensity", 2.6f);
        material.SetFloat("_RimPower", 1.6f);
        material.SetFloat("_RimBoost", 1.6f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material BuildGlowMaterial(string path, Shader shader,
        Color color, float intensity, float rimPower, float rimBoost)
    {
        Material material = LoadOrCreateMaterial(path, shader);
        material.SetColor("_Color", color);
        material.SetFloat("_Intensity", intensity);
        material.SetFloat("_RimPower", rimPower);
        material.SetFloat("_RimBoost", rimBoost);
        material.SetFloat("_Alpha", 1f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material LoadOrCreateMaterial(string path, Shader shader)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            material.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(material, path);
        }
        else if (material.shader != shader)
        {
            material.shader = shader;
        }
        return material;
    }

    private static Mesh LoadOrCreateRingMesh()
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(RingMeshPath);
        if (existing != null) return existing;

        Mesh mesh = BuildRingMesh(0.72f, 0.024f, 48, 8);
        AssetDatabase.CreateAsset(mesh, RingMeshPath);
        return mesh;
    }

    private static Mesh BuildRingMesh(float majorRadius, float tubeRadius,
        int majorSegments, int minorSegments)
    {
        int vertexCount = majorSegments * minorSegments;
        Vector3[] vertices = new Vector3[vertexCount];
        Vector3[] normals = new Vector3[vertexCount];
        Vector2[] uvs = new Vector2[vertexCount];
        int[] triangles = new int[majorSegments * minorSegments * 6];

        int v = 0;
        for (int i = 0; i < majorSegments; i++)
        {
            float u = (float)i / majorSegments;
            float theta = u * Mathf.PI * 2f;
            Vector3 outward = new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta));
            Vector3 center = outward * majorRadius;

            for (int j = 0; j < minorSegments; j++)
            {
                float vv = (float)j / minorSegments;
                float phi = vv * Mathf.PI * 2f;
                Vector3 normal = outward * Mathf.Cos(phi) + Vector3.up * Mathf.Sin(phi);

                vertices[v] = center + normal * tubeRadius;
                normals[v] = normal;
                uvs[v] = new Vector2(u, vv);
                v++;
            }
        }

        int t = 0;
        for (int i = 0; i < majorSegments; i++)
        {
            int nextI = (i + 1) % majorSegments;
            for (int j = 0; j < minorSegments; j++)
            {
                int nextJ = (j + 1) % minorSegments;

                int a = i * minorSegments + j;
                int b = nextI * minorSegments + j;
                int c = nextI * minorSegments + nextJ;
                int d = i * minorSegments + nextJ;

                triangles[t++] = a;
                triangles[t++] = b;
                triangles[t++] = c;
                triangles[t++] = a;
                triangles[t++] = c;
                triangles[t++] = d;
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = "GrappleRingMesh";
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    private static GameObject BuildPrefab(Material coreMaterial, Material shellMaterial,
        Material ringMaterial, Material particleMaterial, Mesh ringMesh)
    {
        GameObject root = new GameObject("GrapplePoint");

        // Trigger sphere: only the grapple raycast reads it, so bullets and
        // other queries pass through unaffected.
        SphereCollider trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.95f;
        trigger.center = Vector3.zero;

        GrapplePoint point = root.AddComponent<GrapplePoint>();
        point.glowColor = GlowColor;
        point.grappleRange = 60f;

        GameObject core = CreatePrimitiveObject("OrbCore", root.transform, PrimitiveType.Sphere, coreMaterial);
        core.transform.localPosition = Vector3.zero;
        core.transform.localScale = Vector3.one * 0.72f;
        point.orbRenderer = core.GetComponent<MeshRenderer>();

        GameObject shell = CreatePrimitiveObject("OrbShell", root.transform, PrimitiveType.Sphere, shellMaterial);
        shell.transform.localPosition = Vector3.zero;
        shell.transform.localScale = Vector3.one * 1.18f;
        point.orbShell = shell.transform;

        GameObject ringA = CreateRingObject("RingA", root.transform, ringMesh, ringMaterial,
            new Vector3(24f, 0f, 18f), 1f);
        GameObject ringB = CreateRingObject("RingB", root.transform, ringMesh, ringMaterial,
            new Vector3(-32f, 38f, -22f), 0.82f);
        point.orbitRings = new[] { ringA.transform, ringB.transform };

        GameObject lightGo = new GameObject("GlowLight");
        lightGo.transform.SetParent(root.transform, false);
        Light glowLight = lightGo.AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.color = GlowColor;
        glowLight.range = 7.5f;
        glowLight.intensity = 2.4f;
        glowLight.shadows = LightShadows.None;
        glowLight.renderMode = LightRenderMode.Auto;
        point.glowLight = glowLight;

        point.aura = CreateAura(root.transform, particleMaterial, GlowColor);
        point.sparks = CreateSparks(root.transform, particleMaterial, GlowColor);

        GameObject prefabAsset = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefabAsset;
    }

    private static GameObject CreatePrimitiveObject(string name, Transform parent,
        PrimitiveType primitiveType, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(primitiveType);
        go.name = name;

        Collider collider = go.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);

        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return go;
    }

    private static GameObject CreateRingObject(string name, Transform parent, Mesh mesh,
        Material material, Vector3 euler, float scale)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = Vector3.one * scale;

        MeshFilter filter = go.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;

        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        return go;
    }

    private static ParticleSystem CreateAura(Transform parent, Material particleMaterial, Color glowColor)
    {
        GameObject go = new GameObject("Aura");
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.duration = 5f;
        main.startDelay = 0f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 2.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.22f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.97f, 1f, 0.9f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 60;
        main.gravityModifier = 0f;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 12f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.55f;
        shape.radiusThickness = 0.35f;

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.22f;
        noise.frequency = 0.45f;
        noise.scrollSpeed = 0.2f;

        Gradient fade = new Gradient();
        fade.SetKeys(
            new[]
            {
                new GradientColorKey(glowColor, 0f),
                new GradientColorKey(Color.white, 0.5f),
                new GradientColorKey(glowColor, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.85f, 0.25f),
                new GradientAlphaKey(0f, 1f)
            });

        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(fade);

        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0f, 0.35f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.1f));
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        ConfigureParticleRenderer(go, particleMaterial);
        return ps;
    }

    private static ParticleSystem CreateSparks(Transform parent, Material particleMaterial, Color glowColor)
    {
        GameObject go = new GameObject("Sparks");
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.35f;
        main.startDelay = 0f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.98f, 1f, 1f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 60;
        main.gravityModifier = 0.4f;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.rateOverDistance = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)26) });

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.35f;
        shape.radiusThickness = 0.5f;

        Gradient fade = new Gradient();
        fade.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(glowColor, 0.4f),
                new GradientColorKey(glowColor, 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.9f, 0.35f),
                new GradientAlphaKey(0f, 1f)
            });

        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(fade);

        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(0.5f, 0.75f), new Keyframe(1f, 0.05f));
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        ConfigureParticleRenderer(go, particleMaterial);
        return ps;
    }

    private static void ConfigureParticleRenderer(GameObject go, Material particleMaterial)
    {
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = particleMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.alignment = ParticleSystemRenderSpace.View;
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;

        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        string leaf = Path.GetFileName(folder);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}
#endif
