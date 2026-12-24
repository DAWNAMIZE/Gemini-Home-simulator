using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Small world-space gauge mounted on the survival oven. It shows how much of
/// the current wood load is left (one wood = four plates) and pulses when fresh
/// wood is added. Built in code so the oven prefab does not need extra wiring.
/// </summary>
[DisallowMultipleComponent]
public class OvenFuelIndicator : MonoBehaviour
{
    private static readonly Color FrameColor = new Color(0.33f, 0.22f, 0.13f, 0.98f);
    private static readonly Color PanelColor = new Color(0.105f, 0.073f, 0.048f, 0.97f);
    private static readonly Color AccentColor = new Color(0.88f, 0.51f, 0.20f, 1f);
    private static readonly Color TitleColor = new Color(0.88f, 0.72f, 0.50f, 1f);
    private static readonly Color TitleEmptyColor = new Color(0.62f, 0.52f, 0.43f, 1f);
    private static readonly Color ValueColor = new Color(1f, 0.87f, 0.62f, 1f);
    private static readonly Color ValueLowColor = new Color(1f, 0.62f, 0.32f, 1f);
    private static readonly Color ValueEmptyColor = new Color(1f, 0.44f, 0.35f, 1f);
    private static readonly Color PipColor = new Color(0.96f, 0.61f, 0.22f, 1f);
    private static readonly Color PipLowColor = new Color(1f, 0.43f, 0.25f, 1f);
    private static readonly Color PipEmptyColor = new Color(0.24f, 0.18f, 0.14f, 1f);
    private static readonly Color BarkColor = new Color(0.46f, 0.29f, 0.16f, 1f);
    private static readonly Color BarkEndColor = new Color(0.72f, 0.51f, 0.30f, 1f);

    [Header("Placement")]
    [Tooltip("Local offset from the oven root. The default hovers above the pot, " +
             "offset to the right so cooking smoke stays clear of the text.")]
    public Vector3 localOffset = new Vector3(0.70f, 1.45f, 1.02f);

    [Tooltip("World size of one canvas pixel.")]
    public float worldScale = 0.0032f;

    [Header("References")]
    public OvenFuel fuel;

    private Canvas canvas;
    private RectTransform canvasRect;
    private RectTransform pipRow;
    private TMP_Text titleLabel;
    private TMP_Text valueLabel;
    private readonly List<Image> pips = new List<Image>();
    private readonly List<Image> logBarks = new List<Image>();
    private readonly List<Image> logEnds = new List<Image>();
    private int builtPipCount = -1;
    private int displayedPlates = -1;
    private int displayedLoad = -1;
    private bool built;
    private float pulseStartedAt = -10f;
    private Camera billboardCamera;

    public static OvenFuelIndicator Attach(OvenFuel owner)
    {
        if (owner == null) return null;

        OvenFuelIndicator indicator = owner.GetComponentInChildren<OvenFuelIndicator>(true);
        if (indicator == null)
        {
            GameObject go = new GameObject("OvenWoodIndicator");
            go.transform.SetParent(owner.transform, false);
            indicator = go.AddComponent<OvenFuelIndicator>();
        }

        indicator.fuel = owner;
        return indicator;
    }

    void Awake()
    {
        if (fuel == null) fuel = GetComponentInParent<OvenFuel>();
    }

    void Start()
    {
        transform.localPosition = localOffset;
        transform.localRotation = Quaternion.identity;
        Build();
        Refresh(true);
    }

    void LateUpdate()
    {
        if (fuel == null) fuel = GetComponentInParent<OvenFuel>();
        if (fuel == null) return;

        if (billboardCamera == null) billboardCamera = Camera.main;
        if (billboardCamera != null)
            transform.rotation = billboardCamera.transform.rotation;

        Refresh(false);

        // Quick pop when a fresh log goes in. Starts from rest, expands, and
        // settles back to the normal size.
        const float pulseDuration = 0.42f;
        float elapsed = Time.unscaledTime - pulseStartedAt;
        float pulse = 1f;
        if (elapsed >= 0f && elapsed < pulseDuration)
        {
            float k = 1f - elapsed / pulseDuration;
            pulse = 1f + 0.11f * Mathf.Sin(k * Mathf.PI);
        }

        if (canvasRect != null)
            canvasRect.localScale = Vector3.one * (worldScale * pulse);
    }

    // ------------------------------------------------------------------
    // BUILD
    // ------------------------------------------------------------------

    private void Build()
    {
        if (built) return;
        built = true;

        GameObject canvasGo = new GameObject("WoodGaugeCanvas",
            typeof(RectTransform), typeof(Canvas));
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 18;

        canvasRect = canvasGo.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(240f, 100f);
        canvasRect.localScale = Vector3.one * worldScale;

        // Soft dark backing so the gauge separates from the stone.
        Image shadow = RuntimeUI.CreateImage(canvasRect, "Shadow",
            new Color(0f, 0f, 0f, 0.38f));
        RectTransform shadowRt = shadow.rectTransform;
        Stretch(shadowRt);
        shadowRt.offsetMin = new Vector2(-4f, -6f);
        shadowRt.offsetMax = new Vector2(4f, 2f);

        Image frame = RuntimeUI.CreateImage(canvasRect, "Frame", FrameColor);
        Stretch(frame.rectTransform);

        Image panel = RuntimeUI.CreateImage(frame.transform, "Panel", PanelColor);
        RectTransform panelRt = panel.rectTransform;
        Stretch(panelRt);
        panelRt.offsetMin = new Vector2(4f, 4f);
        panelRt.offsetMax = new Vector2(-4f, -4f);

        Image accent = RuntimeUI.CreateImage(panel.transform, "Accent", AccentColor);
        RectTransform accentRt = accent.rectTransform;
        accentRt.anchorMin = new Vector2(0f, 1f);
        accentRt.anchorMax = new Vector2(1f, 1f);
        accentRt.pivot = new Vector2(0.5f, 1f);
        accentRt.anchoredPosition = Vector2.zero;
        accentRt.sizeDelta = new Vector2(0f, 3f);

        BuildWoodIcon(panel.transform);

        titleLabel = RuntimeUI.CreateText(panel.transform, "Title", "WOOD",
            17f, TitleColor, TextAlignmentOptions.Left);
        titleLabel.fontStyle = FontStyles.Bold;
        RectTransform titleRt = titleLabel.rectTransform;
        titleRt.anchorMin = new Vector2(0f, 1f);
        titleRt.anchorMax = new Vector2(0f, 1f);
        titleRt.pivot = new Vector2(0f, 1f);
        titleRt.anchoredPosition = new Vector2(64f, -12f);
        titleRt.sizeDelta = new Vector2(100f, 22f);

        valueLabel = RuntimeUI.CreateText(panel.transform, "Value", "4 / 4",
            25f, ValueColor, TextAlignmentOptions.Right);
        valueLabel.fontStyle = FontStyles.Bold;
        RectTransform valueRt = valueLabel.rectTransform;
        valueRt.anchorMin = new Vector2(1f, 1f);
        valueRt.anchorMax = new Vector2(1f, 1f);
        valueRt.pivot = new Vector2(1f, 1f);
        valueRt.anchoredPosition = new Vector2(-12f, -8f);
        valueRt.sizeDelta = new Vector2(140f, 30f);

        GameObject row = new GameObject("Pips", typeof(RectTransform));
        row.transform.SetParent(panel.transform, false);
        pipRow = row.GetComponent<RectTransform>();
        pipRow.anchorMin = new Vector2(0f, 0f);
        pipRow.anchorMax = new Vector2(0f, 0f);
        pipRow.pivot = new Vector2(0f, 0f);
        pipRow.anchoredPosition = new Vector2(64f, 13f);
        pipRow.sizeDelta = new Vector2(164f, 12f);

        BuildPips(Mathf.Max(1, fuel != null ? fuel.platesPerLoad : 4));
    }

    private void BuildWoodIcon(Transform parent)
    {
        // Three stacked logs read as a woodpile even at small scale.
        CreateLog(parent, new Vector2(10f, 23f), 2f);
        CreateLog(parent, new Vector2(17f, 38f), -2f);
        CreateLog(parent, new Vector2(10f, 53f), 1.5f);
    }

    private void CreateLog(Transform parent, Vector2 position, float tilt)
    {
        GameObject logGo = new GameObject("Log",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        logGo.transform.SetParent(parent, false);

        RectTransform rt = logGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0f, 0f);
        rt.anchoredPosition = position;
        rt.sizeDelta = new Vector2(42f, 10f);
        rt.localRotation = Quaternion.Euler(0f, 0f, tilt);

        Image bark = logGo.GetComponent<Image>();
        bark.color = BarkColor;
        RuntimeUI.ApplyRawSprite(bark, RawUiLibrary.Pill);
        bark.raycastTarget = false;
        logBarks.Add(bark);

        Image end = RuntimeUI.CreateImage(logGo.transform, "End", BarkEndColor);
        RectTransform endRt = end.rectTransform;
        endRt.anchorMin = new Vector2(1f, 0f);
        endRt.anchorMax = new Vector2(1f, 1f);
        endRt.pivot = new Vector2(1f, 0.5f);
        endRt.anchoredPosition = Vector2.zero;
        endRt.sizeDelta = new Vector2(6f, 0f);
        end.raycastTarget = false;
        logEnds.Add(end);
    }

    private void BuildPips(int count)
    {
        if (pipRow == null || count == builtPipCount) return;
        builtPipCount = count;

        for (int i = pipRow.childCount - 1; i >= 0; i--)
            Destroy(pipRow.GetChild(i).gameObject);
        pips.Clear();

        const float gap = 5f;
        float width = pipRow.sizeDelta.x;
        float pipWidth = Mathf.Max(8f, (width - gap * (count - 1)) / count);

        for (int i = 0; i < count; i++)
        {
            Image pip = RuntimeUI.CreateImage(pipRow, "Pip_" + (i + 1), PipEmptyColor);
            RectTransform rt = pip.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(i * (pipWidth + gap), 0f);
            rt.sizeDelta = new Vector2(pipWidth, 0f);
            pip.raycastTarget = false;
            pips.Add(pip);
        }
    }

    // ------------------------------------------------------------------
    // STATE
    // ------------------------------------------------------------------

    private void Refresh(bool force)
    {
        if (!built) return;

        int load = Mathf.Max(1, fuel != null ? fuel.platesPerLoad : 4);
        if (load != builtPipCount) BuildPips(load);

        int plates = Mathf.Clamp(fuel != null ? fuel.PlatesRemaining : 0, 0, load);
        if (!force && plates == displayedPlates && load == displayedLoad) return;

        bool refilled = displayedPlates >= 0 && plates > displayedPlates;
        displayedPlates = plates;
        displayedLoad = load;

        if (titleLabel != null)
            titleLabel.color = plates > 0 ? TitleColor : TitleEmptyColor;

        for (int i = 0; i < logBarks.Count; i++)
        {
            if (logBarks[i] != null)
                logBarks[i].color = plates > 0 ? BarkColor : Dim(BarkColor, 0.58f);
        }

        for (int i = 0; i < logEnds.Count; i++)
        {
            if (logEnds[i] != null)
                logEnds[i].color = plates > 0 ? BarkEndColor : Dim(BarkEndColor, 0.58f);
        }

        if (valueLabel != null)
        {
            valueLabel.text = plates + " / " + load;
            valueLabel.color = plates == 0
                ? ValueEmptyColor
                : (plates == 1 ? ValueLowColor : ValueColor);
        }

        for (int i = 0; i < pips.Count; i++)
        {
            if (pips[i] == null) continue;

            bool filled = i < plates;
            pips[i].color = !filled
                ? PipEmptyColor
                : (plates == 1 ? PipLowColor : PipColor);
        }

        if (refilled)
            pulseStartedAt = Time.unscaledTime;

        // Keep the pulse anchored to the current size even when a refill
        // arrives while the previous pop is still running.
        if (canvasRect != null && Time.unscaledTime - pulseStartedAt >= 0.42f)
            canvasRect.localScale = Vector3.one * worldScale;
    }

    private static Color Dim(Color color, float amount)
    {
        return new Color(color.r * amount, color.g * amount, color.b * amount, color.a);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
