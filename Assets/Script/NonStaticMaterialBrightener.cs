using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Brightens the base colours of materials on non-static scene objects so they
/// do not read as dark silhouettes next to the baked static environment.
/// Works on runtime copies: static renderers keep their original materials and
/// the scene, prefab and material assets are never modified.
/// </summary>
[DisallowMultipleComponent]
public class NonStaticMaterialBrightener : MonoBehaviour
{
    public const string BrightSuffix = " [Bright]";
    private const string LitShaderName = "Universal Render Pipeline/Lit";
    private const string LiftShaderName = "Hidden/GeminiHome/AlbedoLift";
    private const string LiftMaterialResource = "AlbedoLift";

    private static NonStaticMaterialBrightener instance;

    [Header("Brightening")]
    [Tooltip("How far base colours are lifted towards white (0 keeps them, 1 makes them white).")]
    [Range(0f, 1f)] public float colorLift = 0.9f;
    [Tooltip("How much colour saturation survives the lift. Lower values look pastel instead of neon.")]
    [Range(0f, 1f)] public float saturationKeep = 0.75f;
    [Tooltip("Gamma applied to textured albedo maps. Lower values brighten dark textures more.")]
    [Range(0.2f, 1f)] public float textureGamma = 0.4f;
    [Tooltip("Flat brightness added after the gamma lift.")]
    [Range(0f, 0.3f)] public float textureLift = 0.1f;
    [Tooltip("Longest side of a runtime brightened texture copy.")]
    public int maxTextureSize = 1024;

    [Header("Scanning")]
    [Tooltip("Seconds between scans for newly spawned non-static renderers.")]
    public float rescanInterval = 0.75f;

    private readonly Dictionary<Material, Material> materialLookup = new Dictionary<Material, Material>();
    private readonly HashSet<Material> brightMaterials = new HashSet<Material>();
    private readonly Dictionary<Texture, Texture2D> textureLookup = new Dictionary<Texture, Texture2D>();
    private Material liftMaterial;
    private float nextScanTime;

    public static NonStaticMaterialBrightener GetOrCreate()
    {
        if (instance != null) return instance;

        GameObject go = new GameObject("NonStaticMaterialBrightener");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<NonStaticMaterialBrightener>();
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
        PrepareLiftMaterial();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;

        foreach (KeyValuePair<Material, Material> pair in materialLookup)
        {
            if (pair.Value != null) Destroy(pair.Value);
        }

        foreach (KeyValuePair<Texture, Texture2D> pair in textureLookup)
        {
            if (pair.Value != null) Destroy(pair.Value);
        }

        if (liftMaterial != null) Destroy(liftMaterial);

        materialLookup.Clear();
        brightMaterials.Clear();
        textureLookup.Clear();
    }

    void Update()
    {
        if (Time.unscaledTime < nextScanTime) return;

        nextScanTime = Time.unscaledTime + Mathf.Max(0.1f, rescanInterval);
        BrightenScene();
    }

    /// <summary>
    /// Scans every scene renderer and swaps non-static ones to bright runtime
    /// copies of their materials. Dynamic spawns are picked up on later scans.
    /// </summary>
    public void BrightenScene()
    {
        if (liftMaterial == null) PrepareLiftMaterial();

        Renderer[] renderers = Object.FindObjectsByType<Renderer>(
            FindObjectsInactive.Include);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null) continue;
            if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;
            if (renderer.gameObject.isStatic) continue;
            if (!renderer.gameObject.scene.IsValid()) continue;

            Material[] shared = renderer.sharedMaterials;
            bool changed = false;

            for (int slot = 0; slot < shared.Length; slot++)
            {
                Material source = shared[slot];
                if (source == null) continue;

                Material bright = ResolveBrightMaterial(source);
                if (bright != null && !ReferenceEquals(bright, source))
                {
                    shared[slot] = bright;
                    changed = true;
                }
            }

            if (changed) renderer.sharedMaterials = shared;
        }
    }

    /// <summary>Number of distinct source materials that have been given a bright copy.</summary>
    public int BrightMaterialCount => brightMaterials.Count;

    /// <summary>Number of distinct albedo textures that have been lifted.</summary>
    public int BrightTextureCount => textureLookup.Count;

    private Material ResolveBrightMaterial(Material source)
    {
        if (source == null) return null;

        if (brightMaterials.Contains(source)) return source;
        if (source.name.EndsWith(BrightSuffix, System.StringComparison.Ordinal)) return source;

        Material cached;
        if (materialLookup.TryGetValue(source, out cached))
            return cached;

        Material bright = BuildBrightMaterial(source);
        materialLookup[source] = bright;
        return bright;
    }

    private Material BuildBrightMaterial(Material source)
    {
        if (source.shader == null || source.shader.name != LitShaderName) return null;

        // Self-lit materials (portal runes, eyes, glowing props, fire) keep
        // their authored look so their glow still reads against a brighter base.
        if (source.IsKeywordEnabled("_EMISSION")) return null;

        Material bright = new Material(source);
        bright.name = source.name + BrightSuffix;
        bright.hideFlags = HideFlags.HideAndDontSave;

        if (bright.HasProperty("_BaseColor"))
        {
            Color baseColor = bright.GetColor("_BaseColor");
            bright.SetColor("_BaseColor", LiftColor(baseColor));
        }

        if (bright.HasProperty("_BaseMap"))
        {
            Texture baseMap = bright.GetTexture("_BaseMap");
            if (baseMap is Texture2D)
            {
                Texture2D brightMap = GetBrightTexture(baseMap);
                if (brightMap != null) bright.SetTexture("_BaseMap", brightMap);
            }
        }

        brightMaterials.Add(bright);
        return bright;
    }

    private Color LiftColor(Color color)
    {
        // Pure black is usually deliberate (pupils, outlines, slits); keep it.
        if (color.maxColorComponent <= 0.001f) return color;

        float hue, saturation, value;
        Color.RGBToHSV(color, out hue, out saturation, out value);

        value = Mathf.Lerp(value, 1f, Mathf.Clamp01(colorLift));
        saturation = Mathf.Clamp01(saturation * Mathf.Clamp01(saturationKeep));

        Color lifted = Color.HSVToRGB(hue, saturation, value, true);
        lifted.a = color.a;
        return lifted;
    }

    private void PrepareLiftMaterial()
    {
        if (liftMaterial == null)
        {
            Material template = Resources.Load<Material>(LiftMaterialResource);
            Shader shader = template != null ? template.shader : Shader.Find(LiftShaderName);
            if (shader == null) return;

            liftMaterial = new Material(shader);
            liftMaterial.hideFlags = HideFlags.HideAndDontSave;
        }

        liftMaterial.SetFloat("_Gamma", Mathf.Clamp(textureGamma, 0.05f, 2f));
        liftMaterial.SetFloat("_Lift", Mathf.Clamp01(textureLift));
    }

    private Texture2D GetBrightTexture(Texture source)
    {
        Texture2D cached;
        if (textureLookup.TryGetValue(source, out cached)) return cached;

        Texture2D source2D = source as Texture2D;
        if (source2D == null || source2D.width < 1 || source2D.height < 1 || liftMaterial == null)
            return null;

        int width = source2D.width;
        int height = source2D.height;
        int cap = Mathf.Max(64, maxTextureSize);
        int longest = Mathf.Max(width, height);

        if (longest > cap)
        {
            float scale = (float)cap / longest;
            width = Mathf.Max(4, Mathf.RoundToInt(width * scale));
            height = Mathf.Max(4, Mathf.RoundToInt(height * scale));
        }

        RenderTexture rt = RenderTexture.GetTemporary(width, height, 0,
            RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        rt.filterMode = FilterMode.Bilinear;
        rt.wrapMode = TextureWrapMode.Clamp;

        Graphics.Blit(source2D, rt, liftMaterial);

        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;

        Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, true, false);
        result.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
        result.Apply(true, false);

        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        result.name = source.name + BrightSuffix;
        result.wrapMode = source.wrapMode;
        result.filterMode = source.filterMode;
        result.anisoLevel = source.anisoLevel;
        result.mipMapBias = source.mipMapBias;
        result.hideFlags = HideFlags.HideAndDontSave;

        textureLookup[source] = result;
        return result;
    }
}
