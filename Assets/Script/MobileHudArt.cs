using UnityEngine;

/// <summary>
/// Procedurally generated, anti-aliased UI sprites for the mobile Jump and
/// Dash buttons. Keeping the art as code means the scene and existing fonts
/// stay untouched while both buttons read clearly on any screen size.
/// </summary>
public static class MobileHudArt
{
    private static Sprite circleSprite;
    private static Sprite ringSprite;
    private static Sprite softGlowSprite;
    private static Sprite jumpIconSprite;
    private static Sprite dashIconSprite;
    private static Sprite roundedPanelSprite;

    public static Sprite Circle => circleSprite != null ? circleSprite : (circleSprite = BuildCircle(128, 0f, 2.5f));
    public static Sprite Ring => ringSprite != null ? ringSprite : (ringSprite = BuildRing(128, 6.5f, 4.6f));
    public static Sprite SoftGlow => softGlowSprite != null ? softGlowSprite : (softGlowSprite = BuildSoftGlow(128));
    public static Sprite JumpIcon => jumpIconSprite != null ? jumpIconSprite : (jumpIconSprite = BuildJumpIcon(128));
    public static Sprite DashIcon => dashIconSprite != null ? dashIconSprite : (dashIconSprite = BuildDashIcon(128));
    public static Sprite RoundedPanel => roundedPanelSprite != null ? roundedPanelSprite : (roundedPanelSprite = BuildRoundedPanel(64, 28f));

    private static Sprite BuildCircle(int size, float inset, float feather)
    {
        float radius = size * 0.5f - inset;
        return Build(size, (px, py) =>
        {
            float d = Mathf.Sqrt(px * px + py * py) - radius;
            return Mathf.Clamp01(0.5f - d / feather);
        });
    }

    private static Sprite BuildRing(int size, float inset, float thickness)
    {
        float radius = size * 0.5f - inset;
        float halfThickness = thickness * 0.5f;
        return Build(size, (px, py) =>
        {
            float d = Mathf.Abs(Mathf.Sqrt(px * px + py * py) - radius) - halfThickness;
            return Mathf.Clamp01(0.5f - d / 1.4f);
        });
    }

    private static Sprite BuildSoftGlow(int size)
    {
        float radius = size * 0.5f - 2f;
        return Build(size, (px, py) =>
        {
            float t = Mathf.Clamp01(Mathf.Sqrt(px * px + py * py) / radius);
            return t >= 1f ? 0f : Mathf.Pow(1f - t * t, 2.2f);
        });
    }

    private static Sprite BuildRoundedPanel(int size, float cornerRadius)
    {
        // Size is used for a rounded square mask; the panel sprite itself is a
        // 9-slice friendly shape rendered at a fixed resolution.
        float half = size * 0.5f - 2f;
        float r = Mathf.Min(cornerRadius, half);
        return Build(size, (px, py) =>
        {
            float qx = Mathf.Abs(px) - (half - r);
            float qy = Mathf.Abs(py) - (half - r);
            float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) +
                                       Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
            float d = outside + inside - r;
            return Mathf.Clamp01(0.5f - d / 1.4f);
        });
    }

    private static Sprite BuildJumpIcon(int size)
    {
        return Build(size, (px, py) =>
        {
            // Up arrow: chunky shaft + triangular head + landing bar beneath.
            float shaft = Segment(px, py, 0f, 8f, 0f, 46f) - 8.5f;
            float head = Triangle(px, py, 0f, 58f, -29f, 21f, 29f, 21f);
            float arrow = Mathf.Min(shaft, head);
            float ground = Segment(px, py, -30f, -34f, 30f, -34f) - 5.5f;
            float d = Mathf.Min(arrow, ground);
            return Mathf.Clamp01(0.5f - d / 1.6f);
        });
    }

    private static Sprite BuildDashIcon(int size)
    {
        return Build(size, (px, py) =>
        {
            // Double forward chevron: instantly readable as a burst/dash.
            float halfWidth = 8.5f;

            float c1a = Segment(px, py, -31f, -29f, -2f, 0f) - halfWidth;
            float c1b = Segment(px, py, -2f, 0f, -31f, 29f) - halfWidth;
            float c2a = Segment(px, py, 4f, -29f, 33f, 0f) - halfWidth;
            float c2b = Segment(px, py, 33f, 0f, 4f, 29f) - halfWidth;

            float d = Mathf.Min(Mathf.Min(c1a, c1b), Mathf.Min(c2a, c2b));
            return Mathf.Clamp01(0.5f - d / 1.6f);
        });
    }

    /// <summary>Creates a white mask sprite. Coverage is evaluated in pixels.</summary>
    private static Sprite Build(int size, System.Func<float, float, float> coverage)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
        tex.name = "HudSprite_" + size;
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.hideFlags = HideFlags.HideAndDontSave;

        Color[] pixels = new Color[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            float py = y + 0.5f - half;
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f - half;
                float a = coverage(px, py);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false, false);

        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        sprite.name = "HudSprite";
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    private static float Segment(float px, float py, float ax, float ay, float bx, float by)
    {
        float pax = px - ax;
        float pay = py - ay;
        float bax = bx - ax;
        float bay = by - ay;
        float denom = bax * bax + bay * bay;
        float h = denom > 1e-5f ? Mathf.Clamp01((pax * bax + pay * bay) / denom) : 0f;
        float dx = pax - bax * h;
        float dy = pay - bay * h;
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    private static float Triangle(float px, float py, float ax, float ay,
        float bx, float by, float cx, float cy)
    {
        // Exact signed distance to a triangle (negative inside).
        float e0x = bx - ax, e0y = by - ay;
        float e1x = cx - bx, e1y = cy - by;
        float e2x = ax - cx, e2y = ay - cy;

        float v0x = px - ax, v0y = py - ay;
        float v1x = px - bx, v1y = py - by;
        float v2x = px - cx, v2y = py - cy;

        float t0 = Mathf.Clamp01((v0x * e0x + v0y * e0y) / (e0x * e0x + e0y * e0y));
        float t1 = Mathf.Clamp01((v1x * e1x + v1y * e1y) / (e1x * e1x + e1y * e1y));
        float t2 = Mathf.Clamp01((v2x * e2x + v2y * e2y) / (e2x * e2x + e2y * e2y));

        float q0x = v0x - e0x * t0, q0y = v0y - e0y * t0;
        float q1x = v1x - e1x * t1, q1y = v1y - e1y * t1;
        float q2x = v2x - e2x * t2, q2y = v2y - e2y * t2;

        float s = Mathf.Sign(e0x * e2y - e0y * e2x);
        float d0 = q0x * q0x + q0y * q0y;
        float d1 = q1x * q1x + q1y * q1y;
        float d2 = q2x * q2x + q2y * q2y;

        float s0 = s * (v0x * e0y - v0y * e0x);
        float s1 = s * (v1x * e1y - v1y * e1x);
        float s2 = s * (v2x * e2y - v2y * e2x);

        float minD = d0;
        float minS = s0;
        if (d1 < minD) { minD = d1; minS = s1; }
        if (d2 < minD) { minD = d2; minS = s2; }

        return -Mathf.Sqrt(minD) * Mathf.Sign(minS);
    }
}
