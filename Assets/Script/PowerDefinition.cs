using UnityEngine;

/// <summary>The five powers available from the power wheel.</summary>
public enum PowerType
{
    None = 0,
    ThunderLightning = 1,
    FireBlast = 2,
    SwordRain = 3,
    SmokeDrain = 4,
    ArrowSpikes = 5
}

/// <summary>Static tuning and presentation data for one power.</summary>
public class PowerDefinition
{
    public PowerType type;
    public string displayName;
    public string slotLabel;
    public string description;
    public Color accent;
    public float range;
    public float radius;
    public float cooldown;
    public float previewScale;
}

/// <summary>Catalog of every power in wheel order.</summary>
public static class PowerCatalog
{
    public static readonly PowerDefinition[] All;
    private static readonly PowerDefinition[] byType;

    static PowerCatalog()
    {
        All = new PowerDefinition[]
        {
            new PowerDefinition
            {
                type = PowerType.ThunderLightning,
                displayName = "Thunder Lightning",
                slotLabel = "Thunder\nLightning",
                description = "Calls down a lightning burst on the marked area.",
                accent = new Color(0.42f, 0.78f, 1f, 1f),
                range = 15f,
                radius = 4.5f,
                cooldown = 3f,
                previewScale = 0.85f
            },
            new PowerDefinition
            {
                type = PowerType.FireBlast,
                displayName = "Fire Blast",
                slotLabel = "Fire\nBlast",
                description = "Calls down a fiery blast from the sky that erupts on impact.",
                accent = new Color(1f, 0.56f, 0.22f, 1f),
                range = 11f,
                radius = 3.0f,
                cooldown = 3.5f,
                previewScale = 0.58f
            },
            new PowerDefinition
            {
                type = PowerType.SwordRain,
                displayName = "Sword Rain",
                slotLabel = "Sword\nRain",
                description = "Rains blades that crash down onto the area.",
                accent = new Color(0.82f, 0.9f, 1f, 1f),
                range = 14f,
                radius = 4.5f,
                cooldown = 5f,
                previewScale = 0.9f
            },
            new PowerDefinition
            {
                type = PowerType.SmokeDrain,
                displayName = "Smoke Drain",
                slotLabel = "Smoke\nDrain",
                description = "Drains foes in the cloud and heals you.",
                accent = new Color(0.74f, 0.5f, 1f, 1f),
                range = 12f,
                radius = 4.5f,
                cooldown = 6f,
                previewScale = 0.9f
            },
            new PowerDefinition
            {
                type = PowerType.ArrowSpikes,
                displayName = "Arrow Spikes",
                slotLabel = "Arrow\nSpikes",
                description = "Arrows fall and spike traps erupt across the area.",
                accent = new Color(0.64f, 0.92f, 0.46f, 1f),
                range = 16f,
                radius = 4.5f,
                cooldown = 4f,
                previewScale = 0.92f
            }
        };

        byType = new PowerDefinition[6];
        for (int i = 0; i < All.Length; i++)
            byType[(int)All[i].type] = All[i];
    }

    public static PowerDefinition Get(PowerType type)
    {
        int index = (int)type;
        if (index <= 0 || index >= byType.Length) return null;
        return byType[index];
    }
}
