using UnityEngine;

/// <summary>
/// Procedural sprites (circle, ring, soft glow) used by the power wheel and
/// the accent rings on the HUD buttons. Generated once at runtime so no extra
/// texture assets are needed.
/// </summary>
public static class PowerSprites
{
    private static Sprite circle;
    private static Sprite ring;
    private static Sprite thinRing;
    private static Sprite glow;

    public static Sprite Circle
    {
        get
        {
            if (circle == null) circle = BuildCircle(false, 0.79f, 0.975f);
            return circle;
        }
    }

    public static Sprite Ring
    {
        get
        {
            if (ring == null) ring = BuildCircle(true, 0.79f, 0.975f);
            return ring;
        }
    }

    public static Sprite ThinRing
    {
        get
        {
            if (thinRing == null) thinRing = BuildCircle(true, 0.895f, 0.985f);
            return thinRing;
        }
    }

    public static Sprite Glow
    {
        get
        {
            if (glow == null) glow = BuildGlow();
            return glow;
        }
    }

    private static Sprite BuildCircle(bool hollow, float inner, float outer)
    {
        const int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        string label = !hollow ? "PowerCircle (Runtime)"
            : (inner > 0.85f ? "PowerThinRing (Runtime)" : "PowerRing (Runtime)");
        texture.name = label;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        texture.hideFlags = HideFlags.HideAndDontSave;

        const float feather = 0.025f;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float ny = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(nx * nx + ny * ny);
                float alpha;
                if (hollow)
                {
                    float innerEdge = Mathf.Clamp01((d - (inner - feather)) / (feather * 2f));
                    float outerEdge = 1f - Mathf.Clamp01((d - (outer - feather)) / (feather * 2f));
                    alpha = Mathf.Min(innerEdge, outerEdge);
                }
                else
                {
                    alpha = Mathf.Clamp01((outer - d) / (feather * 1.4f));
                }

                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return MakeSprite(texture);
    }

    private static Sprite BuildGlow()
    {
        const int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "PowerGlow (Runtime)";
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
                float d = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny));
                float alpha = Mathf.Pow(1f - d, 2.1f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return MakeSprite(texture);
    }

    private static Sprite MakeSprite(Texture2D texture)
    {
        Sprite sprite = Sprite.Create(texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        sprite.name = texture.name;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}
