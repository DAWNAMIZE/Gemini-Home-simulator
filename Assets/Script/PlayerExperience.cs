using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Tracks player experience and draws the level / EXP bar in the top centre of
/// the screen. The manager survives scene loads so progress carries between the
/// house and future challenge scenes. XP is awarded by enemy kills and by food
/// sales, but any system can call <see cref="AddExp"/>.
/// </summary>
public class PlayerExperience : MonoBehaviour
{
    public static PlayerExperience instance;

    [Header("Progress")]
    [Tooltip("XP needed to move from level 1 to level 2.")]
    public int baseExpToNextLevel = 100;

    [Tooltip("Multiplier applied to the requirement for every level gained.")]
    public float levelGrowth = 1.35f;

    public int level = 1;
    public int exp;
    public int totalExp;

    [Header("Food Sales")]
    [Tooltip("XP granted per dollar a customer pays for a dish.")]
    public float expPerDollar = 0.5f;

    public event Action<int, int, int> ExperienceChanged; // level, exp, required
    public event Action<int> LeveledUp;

    private Canvas canvas;
    private Image fillImage;
    private Image accentImage;
    private TMP_Text levelLabel;
    private TMP_Text expLabel;
    private TMP_Text gainLabel;

    private bool built;
    private bool hudVisible = true;
    private float targetFill;
    private float displayedFill;
    private float gainAlpha;
    private float gainTimer;
    private float levelFlash;

    private static readonly Color AccentColor = new Color(0.62f, 0.24f, 1f, 1f);
    private static readonly Color FillColor = new Color(0.55f, 0.18f, 1f, 1f);
    private static readonly Color FillFlashColor = new Color(0.78f, 0.62f, 1f, 1f);

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Start()
    {
        Build();
        RefreshHUD();
    }

    void Update()
    {
        if (!built) return;

        float step = Time.unscaledDeltaTime;

        displayedFill = Mathf.MoveTowards(displayedFill, targetFill, step * 0.9f);
        if (fillImage != null) fillImage.fillAmount = displayedFill;

        if (levelFlash > 0f)
        {
            levelFlash = Mathf.Max(0f, levelFlash - step * 0.75f);
            float glow = Mathf.Clamp01(levelFlash);
            if (fillImage != null)
                fillImage.color = Color.Lerp(FillColor, FillFlashColor, glow);
            if (accentImage != null)
                accentImage.color = Color.Lerp(AccentColor, Color.white, glow);
        }

        if (gainLabel != null && gainAlpha > 0f)
        {
            gainTimer += step;
            gainAlpha = Mathf.Clamp01(1f - (gainTimer - 0.55f) / 0.9f);

            Color color = gainLabel.color;
            color.a = gainAlpha;
            gainLabel.color = color;
        }
    }

    // ------------------------------------------------------------------
    // PUBLIC API
    // ------------------------------------------------------------------

    public static PlayerExperience GetOrCreate()
    {
        if (instance != null) return instance;

        PlayerExperience existing = UnityEngine.Object.FindAnyObjectByType<PlayerExperience>(
            FindObjectsInactive.Include);
        if (existing != null)
        {
            instance = existing;
            return existing;
        }

        GameObject go = new GameObject("PlayerExperience");
        instance = go.AddComponent<PlayerExperience>();
        DontDestroyOnLoad(go);
        return instance;
    }

    /// <summary>Adds raw XP. Use this for any future reward source.</summary>
    public static void AddExp(int amount, string source = null)
    {
        GetOrCreate().AddExperience(amount, source);
    }

    /// <summary>XP for killing a ground or flying enemy.</summary>
    public static void AddKillExp(int amount)
    {
        if (amount <= 0) return;
        AddExp(amount, "enemy kill");
    }

    /// <summary>
    /// XP for serving food. Scales with the customer's payment so expensive
    /// dishes are worth more, with a minimum of 1 XP.
    /// </summary>
    public static void AddFoodSaleExp(int paid)
    {
        if (paid <= 0) return;

        PlayerExperience manager = GetOrCreate();
        int xp = Mathf.Max(1, Mathf.RoundToInt(paid * manager.expPerDollar));
        manager.AddExperience(xp, "food sale");
    }

    public int ExpToNextLevel
    {
        get
        {
            int required = Mathf.RoundToInt(
                Mathf.Max(1, baseExpToNextLevel) *
                Mathf.Pow(Mathf.Max(1.01f, levelGrowth), Mathf.Max(0, level - 1)));
            return Mathf.Max(1, required);
        }
    }

    public void AddExperience(int amount, string source = null)
    {
        if (amount <= 0) return;

        Build();

        exp += amount;
        totalExp += amount;
        levelFlash = 1f;

        int safety = 0;
        while (exp >= ExpToNextLevel && safety++ < 100)
        {
            exp -= ExpToNextLevel;
            level++;

            LeveledUp?.Invoke(level);
            ToastUI.Show("LEVEL UP!  You reached level " + level + ".", 3f);
        }

        RefreshHUD();
        ShowGain(amount);

        ExperienceChanged?.Invoke(level, exp, ExpToNextLevel);

        Debug.Log("PlayerExperience: +" + amount + " XP" +
                  (string.IsNullOrEmpty(source) ? "" : " (" + source + ")") +
                  " | level " + level + " " + exp + "/" + ExpToNextLevel);
    }

    /// <summary>Shows or hides the EXP bar without changing progress.</summary>
    public void SetHudVisible(bool visible)
    {
        hudVisible = visible;
        ApplyHudVisibility();
    }

    /// <summary>Wipes progress. Useful for starting a brand new run.</summary>
    public void ResetProgress()
    {
        level = 1;
        exp = 0;
        totalExp = 0;
        targetFill = 0f;
        displayedFill = 0f;
        RefreshHUD();
        ExperienceChanged?.Invoke(level, exp, ExpToNextLevel);
    }

    // ------------------------------------------------------------------
    // HUD
    // ------------------------------------------------------------------

    private void ShowGain(int amount)
    {
        Build();
        if (gainLabel == null) return;

        gainLabel.text = "+" + amount + " XP";
        gainAlpha = 1f;
        gainTimer = 0f;

        Color color = gainLabel.color;
        color.a = 1f;
        gainLabel.color = color;
    }

    private void RefreshHUD()
    {
        Build();

        if (levelLabel != null) levelLabel.text = "LEVEL " + level;
        if (expLabel != null) expLabel.text = exp + " / " + ExpToNextLevel + " XP";

        int required = ExpToNextLevel;
        targetFill = required > 0 ? Mathf.Clamp01((float)exp / required) : 0f;

        ApplyHudVisibility();
    }

    private void ApplyHudVisibility()
    {
        if (canvas != null) canvas.gameObject.SetActive(hudVisible);
    }

    private void Build()
    {
        if (built) return;
        built = true;

        canvas = RuntimeUI.CreateOverlayCanvas("ExperienceCanvas", 1001);
        canvas.transform.SetParent(transform, false);

        // Soft glow behind the panel.
        Image glow = RuntimeUI.CreateImage(canvas.transform, "ExperienceGlow",
            new Color(0.48f, 0.12f, 1f, 0.10f));
        RectTransform glowRt = glow.rectTransform;
        glowRt.anchorMin = new Vector2(0.5f, 1f);
        glowRt.anchorMax = new Vector2(0.5f, 1f);
        glowRt.pivot = new Vector2(0.5f, 1f);
        glowRt.anchoredPosition = new Vector2(0f, -84f);
        glowRt.sizeDelta = new Vector2(692f, 92f);

        Image panel = RuntimeUI.CreateImage(canvas.transform, "ExperiencePanel",
            new Color(0.025f, 0.018f, 0.045f, 0.92f));
        RectTransform panelRt = panel.rectTransform;
        panelRt.anchorMin = new Vector2(0.5f, 1f);
        panelRt.anchorMax = new Vector2(0.5f, 1f);
        panelRt.pivot = new Vector2(0.5f, 1f);
        panelRt.anchoredPosition = new Vector2(0f, -92f);
        panelRt.sizeDelta = new Vector2(660f, 76f);

        accentImage = RuntimeUI.CreateImage(panel.transform, "Accent", AccentColor);
        RectTransform accentRt = accentImage.rectTransform;
        accentRt.anchorMin = new Vector2(0f, 1f);
        accentRt.anchorMax = new Vector2(1f, 1f);
        accentRt.pivot = new Vector2(0.5f, 1f);
        accentRt.anchoredPosition = Vector2.zero;
        accentRt.sizeDelta = new Vector2(0f, 3f);

        levelLabel = RuntimeUI.CreateText(panel.transform, "Level", "LEVEL 1",
            22f, new Color(0.84f, 0.76f, 1f), TextAlignmentOptions.Left);
        levelLabel.fontStyle = FontStyles.Bold;

        RectTransform levelRt = levelLabel.rectTransform;
        levelRt.anchorMin = new Vector2(0f, 1f);
        levelRt.anchorMax = new Vector2(0f, 1f);
        levelRt.pivot = new Vector2(0f, 1f);
        levelRt.anchoredPosition = new Vector2(18f, -9f);
        levelRt.sizeDelta = new Vector2(180f, 28f);

        expLabel = RuntimeUI.CreateText(panel.transform, "Exp", "0 / 100 XP",
            16f, new Color(0.66f, 0.60f, 0.80f), TextAlignmentOptions.Right);
        RectTransform expRt = expLabel.rectTransform;
        expRt.anchorMin = new Vector2(1f, 1f);
        expRt.anchorMax = new Vector2(1f, 1f);
        expRt.pivot = new Vector2(1f, 1f);
        expRt.anchoredPosition = new Vector2(-18f, -12f);
        expRt.sizeDelta = new Vector2(260f, 24f);

        Image track = RuntimeUI.CreateImage(panel.transform, "Track",
            new Color(0.075f, 0.045f, 0.12f, 1f));
        RectTransform trackRt = track.rectTransform;
        trackRt.anchorMin = new Vector2(0f, 0f);
        trackRt.anchorMax = new Vector2(1f, 0f);
        trackRt.pivot = new Vector2(0.5f, 0f);
        trackRt.anchoredPosition = new Vector2(0f, 12f);
        trackRt.sizeDelta = new Vector2(-36f, 17f);

        fillImage = RuntimeUI.CreateImage(track.transform, "Fill", FillColor);
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        fillImage.fillAmount = 0f;

        RectTransform fillRt = fillImage.rectTransform;
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = new Vector2(1.5f, 1.5f);
        fillRt.offsetMax = new Vector2(-1.5f, -1.5f);

        // Thin highlight along the top of the fill.
        Image shine = RuntimeUI.CreateImage(fillImage.transform, "Shine",
            new Color(0.92f, 0.86f, 1f, 0.55f));
        RectTransform shineRt = shine.rectTransform;
        shineRt.anchorMin = new Vector2(0f, 1f);
        shineRt.anchorMax = new Vector2(1f, 1f);
        shineRt.pivot = new Vector2(0.5f, 1f);
        shineRt.anchoredPosition = Vector2.zero;
        shineRt.sizeDelta = new Vector2(0f, 2f);

        gainLabel = RuntimeUI.CreateText(canvas.transform, "Gain", "+0 XP",
            20f, new Color(0.72f, 1f, 0.80f, 0f), TextAlignmentOptions.Center);
        gainLabel.fontStyle = FontStyles.Bold;

        RectTransform gainRt = gainLabel.rectTransform;
        gainRt.anchorMin = new Vector2(0.5f, 1f);
        gainRt.anchorMax = new Vector2(0.5f, 1f);
        gainRt.pivot = new Vector2(0.5f, 1f);
        gainRt.anchoredPosition = new Vector2(0f, -174f);
        gainRt.sizeDelta = new Vector2(300f, 30f);

        ApplyHudVisibility();
    }
}
