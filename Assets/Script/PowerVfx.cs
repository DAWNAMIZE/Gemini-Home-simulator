using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Runtime handle for the ground targeting marker: a soft accent disc, a
/// crisp radius ring and the Plexus prefab for the arcing ground cracks.
/// </summary>
public class PowerIndicator
{
    public GameObject root;
    public Transform area;
    public LineRenderer ring;
    public MeshRenderer disc;
    public GameObject plexus;
    public Color accent = Color.white;
    public float radius = 2.8f;

    private MaterialPropertyBlock block;
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    public void Configure(Color color, float newRadius, float plexusScale)
    {
        accent = color;
        radius = Mathf.Max(0.2f, newRadius);

        if (area != null)
            area.localScale = new Vector3(radius, 1f, radius);

        if (plexus != null)
            plexus.transform.localScale = Vector3.one * Mathf.Max(0.1f, plexusScale);

        ApplyDiscColor(accent, 0.18f);
    }

    public void Pulse(float unscaledTime, bool inRange)
    {
        float pulse = 0.5f + 0.5f * Mathf.Sin(unscaledTime * 4.8f);
        Color c = inRange
            ? accent
            : Color.Lerp(accent, new Color(1f, 0.56f, 0.22f, 1f), 0.8f);

        if (ring != null)
        {
            float alpha = Mathf.Lerp(0.62f, 1f, pulse);
            Color rc = new Color(c.r, c.g, c.b, alpha);
            ring.startColor = rc;
            ring.endColor = rc;
        }

        ApplyDiscColor(c, Mathf.Lerp(0.13f, 0.23f, pulse));
    }

    private void ApplyDiscColor(Color color, float alpha)
    {
        if (disc == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        Color tint = new Color(color.r, color.g, color.b, alpha);
        block.SetColor(ColorId, tint);
        block.SetColor(BaseColorId, tint);
        disc.SetPropertyBlock(block);
    }

    public void Destroy()
    {
        if (root != null) Object.Destroy(root);
        root = null;
        area = null;
        ring = null;
        disc = null;
        plexus = null;
    }
}

/// <summary>
/// Spawns the tweaked power prefabs from Resources/Powers and builds the
/// runtime ground targeting indicator.
/// </summary>
public static class PowerVfx
{
    private static readonly Dictionary<string, GameObject> PrefabCache =
        new Dictionary<string, GameObject>();

    private static Mesh discMesh;
    private static Material discMaterial;
    private static Texture2D discTexture;

    public static GameObject GetPrefab(string resourceName)
    {
        if (string.IsNullOrEmpty(resourceName)) return null;

        GameObject prefab;
        if (PrefabCache.TryGetValue(resourceName, out prefab) && prefab != null)
            return prefab;

        prefab = Resources.Load<GameObject>("Powers/" + resourceName);
        PrefabCache[resourceName] = prefab;
        if (prefab == null)
            Debug.LogWarning("[Powers] Missing prefab in Resources/Powers: " + resourceName);
        return prefab;
    }

    /// <summary>
    /// Instantiates a VFX prefab with uniform scale, starts its particle
    /// systems and adds a TransientVfx cleanup that also fades its first
    /// enabled light. Pass enableLight=false to switch all lights off.
    /// </summary>
    public static GameObject Spawn(string resourceName, Vector3 position, Quaternion rotation,
        float scale, float lifetime, float lightFade = 0.3f, bool enableLight = true,
        Transform parent = null)
    {
        GameObject prefab = GetPrefab(resourceName);
        if (prefab == null) return null;

        GameObject go = Object.Instantiate(prefab, position, rotation, parent);
        go.name = resourceName;
        go.transform.localScale = Vector3.one * Mathf.Max(0.01f, scale);

        Light fadeLight = null;
        Light[] lights = go.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < lights.Length; i++)
        {
            Light l = lights[i];
            if (l == null) continue;
            if (!enableLight)
            {
                l.enabled = false;
                continue;
            }
            if (fadeLight == null && l.enabled) fadeLight = l;
        }

        ParticleSystem[] systems = go.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < systems.Length; i++)
        {
            ParticleSystem ps = systems[i];
            if (ps == null) continue;
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = true;
            if (!ps.isPlaying) ps.Play(false);
        }

        TransientVfx cleanup = go.AddComponent<TransientVfx>();
        cleanup.lifetime = Mathf.Max(0.1f, lifetime);
        if (fadeLight != null)
        {
            cleanup.fadeLight = fadeLight;
            cleanup.lightFadeTime = Mathf.Clamp(lightFade, 0.04f, Mathf.Max(0.05f, lifetime));
        }

        return go;
    }

    public static PowerIndicator CreateIndicator(PowerDefinition def)
    {
        PowerIndicator indicator = new PowerIndicator();
        indicator.root = new GameObject("PowerTargetIndicator");

        Transform area = new GameObject("Area").transform;
        area.SetParent(indicator.root.transform, false);
        indicator.area = area;

        // Soft filled disc so the area of effect reads at a glance.
        GameObject discGo = new GameObject("Disc");
        discGo.transform.SetParent(area, false);
        discGo.transform.localPosition = new Vector3(0f, 0.035f, 0f);
        MeshFilter filter = discGo.AddComponent<MeshFilter>();
        filter.sharedMesh = GetDiscMesh();
        MeshRenderer renderer = discGo.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = GetDiscMaterial();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        indicator.disc = renderer;

        // Crisp additive ring at the exact effect radius.
        GameObject ringGo = new GameObject("Ring");
        ringGo.transform.SetParent(area, false);
        ringGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        LineRenderer line = ringGo.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = 64;
        line.startWidth = 0.042f;
        line.endWidth = 0.042f;
        line.numCornerVertices = 2;
        line.alignment = LineAlignment.View;
        line.textureMode = LineTextureMode.Stretch;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sharedMaterial = CombatVfx.AdditiveFlatMaterial;
        for (int i = 0; i < 64; i++)
        {
            float a = (i / 64f) * Mathf.PI * 2f;
            line.SetPosition(i, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
        }
        indicator.ring = line;

        // Plexus ground cracks under the crosshair.
        GameObject plexusPrefab = GetPrefab("PW_PlexusTarget");
        if (plexusPrefab != null)
        {
            GameObject plexus = Object.Instantiate(plexusPrefab, indicator.root.transform);
            plexus.name = "PlexusMarker";
            plexus.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            plexus.transform.localRotation = Quaternion.identity;
            indicator.plexus = plexus;
        }

        if (def != null)
            indicator.Configure(def.accent, def.radius, def.previewScale);

        return indicator;
    }

    private static Mesh GetDiscMesh()
    {
        if (discMesh != null) return discMesh;

        const int segments = 56;
        Vector3[] vertices = new Vector3[segments + 1];
        Vector2[] uvs = new Vector2[segments + 1];
        int[] triangles = new int[segments * 3];

        vertices[0] = Vector3.zero;
        uvs[0] = new Vector2(0.5f, 0.5f);
        for (int i = 0; i < segments; i++)
        {
            float a = (i / (float)segments) * Mathf.PI * 2f;
            float x = Mathf.Cos(a);
            float z = Mathf.Sin(a);
            vertices[i + 1] = new Vector3(x, 0f, z);
            uvs[i + 1] = new Vector2(x * 0.5f + 0.5f, z * 0.5f + 0.5f);

            int tri = i * 3;
            triangles[tri] = 0;
            triangles[tri + 1] = i + 1;
            triangles[tri + 2] = ((i + 1) % segments) + 1;
        }

        Mesh mesh = new Mesh();
        mesh.name = "PowerIndicatorDisc (Runtime)";
        mesh.hideFlags = HideFlags.HideAndDontSave;
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        discMesh = mesh;
        return discMesh;
    }

    private static Material GetDiscMaterial()
    {
        if (discMaterial != null) return discMaterial;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Transparent");

        discTexture = BuildDiscTexture();
        Material material = shader != null ? new Material(shader) : null;
        if (material != null)
        {
            material.name = "PowerIndicatorDisc (Runtime)";
            material.hideFlags = HideFlags.HideAndDontSave;
            material.mainTexture = discTexture;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", discTexture);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        }
        discMaterial = material;
        return discMaterial;
    }

    private static Texture2D BuildDiscTexture()
    {
        const int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "PowerIndicatorDisc (Runtime)";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        texture.hideFlags = HideFlags.HideAndDontSave;

        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float ny = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(nx * nx + ny * ny);
                float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.94f, d));
                float edge = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.955f, 1f, d));
                float alpha = (0.13f + 0.87f * rim) * edge;
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
