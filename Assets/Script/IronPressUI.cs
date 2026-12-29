using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Compact control panel for the IronPress. Shows the scrap iron and iron
/// ingot counts in the backpack, the press status and a single Process button.
/// </summary>
public class IronPressUI : MonoBehaviour
{
    public static IronPressUI instance;

    public bool IsOpen => panel != null && panel.activeInHierarchy;

    private const float PanelWidth = 560f;
    private const float PanelHeight = 460f;

    private static readonly Color PanelColor = new Color(0.075f, 0.080f, 0.090f, 0.985f);
    private static readonly Color BoxColor = new Color(0.125f, 0.135f, 0.150f, 1f);
    private static readonly Color AccentColor = new Color(0.86f, 0.48f, 0.18f, 1f);
    private static readonly Color MutedText = new Color(0.64f, 0.68f, 0.73f, 1f);
    private static readonly Color ReadyColor = new Color(0.58f, 0.86f, 0.64f, 1f);
    private static readonly Color BusyColor = new Color(1f, 0.72f, 0.32f, 1f);
    private static readonly Color RefuseColor = new Color(0.90f, 0.58f, 0.48f, 1f);

    private Canvas canvas;
    private GameObject panel;
    private IronPress press;
    private TMP_Text scrapCount;
    private TMP_Text ingotCount;
    private TMP_Text status;
    private Image progressFill;
    private RectTransform progressFillRect;
    private Button processButton;
    private TMP_Text processLabel;
    private bool built;

    public static IronPressUI GetOrCreate()
    {
        if (instance != null) return instance;

        IronPressUI existing = Object.FindFirstObjectByType<IronPressUI>(
            FindObjectsInactive.Include);
        if (existing != null)
        {
            instance = existing;
            return existing;
        }

        GameObject go = new GameObject("IronPressUI");
        instance = go.AddComponent<IronPressUI>();
        return instance;
    }

    public static void Show(IronPress ironPress)
    {
        GetOrCreate().ShowInternal(ironPress);
    }

    public static void Hide()
    {
        if (instance != null) instance.HideInternal();
    }

    void Awake()
    {
        if (instance == null) instance = this;
        else if (instance != this)
        {
            Destroy(gameObject);
            return;
        }
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Update()
    {
        if (panel == null || !panel.activeSelf || press == null) return;
        Refresh();
    }

    private void ShowInternal(IronPress ironPress)
    {
        press = ironPress;
        Build();

        if (canvas != null) canvas.gameObject.SetActive(true);
        if (panel != null) panel.SetActive(true);
        Refresh();
    }

    private void HideInternal()
    {
        if (panel != null) panel.SetActive(false);
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------
    // BUILD
    // ------------------------------------------------------------------

    private void Build()
    {
        if (built) return;
        built = true;

        canvas = RuntimeUI.CreateOverlayCanvas("IronPressCanvas", 970);
        canvas.transform.SetParent(transform, false);

        // Keep the backdrop invisible so it never shows as a black panel,
        // while still blocking raycasts behind the panel.
        Image backdrop = RuntimeUI.CreateImage(canvas.transform, "Backdrop",
            new Color(0f, 0f, 0f, 0f));
        backdrop.raycastTarget = true;
        Stretch(backdrop.rectTransform);

        Image panelImage = RuntimeUI.CreateImage(backdrop.transform,
            "IronPressPanel", PanelColor);
        panel = panelImage.gameObject;

        RectTransform panelRect = panelImage.rectTransform;
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = new Vector2(PanelWidth, PanelHeight);

        Image topStrip = RuntimeUI.CreateImage(panel.transform, "TopStrip",
            AccentColor);
        RectTransform stripRect = topStrip.rectTransform;
        stripRect.anchorMin = new Vector2(0f, 1f);
        stripRect.anchorMax = new Vector2(1f, 1f);
        stripRect.pivot = new Vector2(0.5f, 1f);
        stripRect.anchoredPosition = Vector2.zero;
        stripRect.sizeDelta = new Vector2(0f, 6f);

        TMP_Text title = RuntimeUI.CreateText(panel.transform, "Title",
            "IRON PRESS", 34f, new Color(1f, 0.78f, 0.52f),
            TextAlignmentOptions.Left);
        title.fontStyle = FontStyles.Bold;
        SetRect(title.rectTransform, new Vector2(0f, 1f),
            new Vector2(28f, -18f), new Vector2(420f, 42f),
            new Vector2(0f, 1f));

        TMP_Text subtitle = RuntimeUI.CreateText(panel.transform, "Subtitle",
            "Recycle scrap iron into sellable iron ingots", 16f, MutedText,
            TextAlignmentOptions.Left);
        SetRect(subtitle.rectTransform, new Vector2(0f, 1f),
            new Vector2(30f, -60f), new Vector2(480f, 24f),
            new Vector2(0f, 1f));

        RuntimeUI.CreateButton(panel.transform, "CloseButton", "X",
            new Vector2(48f, 48f), new Vector2(-32f, -32f),
            new Vector2(1f, 1f), new Color(0.22f, 0.22f, 0.24f, 1f),
            HideInternal);

        scrapCount = BuildCountBox(panel.transform, "ScrapBox", "SCRAP IRON",
            new Vector2(-118f, -96f));
        ingotCount = BuildCountBox(panel.transform, "IngotBox", "IRON INGOT",
            new Vector2(118f, -96f));

        status = RuntimeUI.CreateText(panel.transform, "Status",
            "Ready to press.", 18f, ReadyColor, TextAlignmentOptions.Center);
        SetRect(status.rectTransform, new Vector2(0.5f, 1f),
            new Vector2(0f, -192f), new Vector2(500f, 26f),
            new Vector2(0.5f, 1f));

        Image track = RuntimeUI.CreateImage(panel.transform, "ProgressTrack",
            new Color(0.16f, 0.17f, 0.19f, 1f));
        SetRect(track.rectTransform, new Vector2(0.5f, 1f),
            new Vector2(0f, -226f), new Vector2(440f, 10f),
            new Vector2(0.5f, 1f));

        progressFill = RuntimeUI.CreateImage(track.transform, "ProgressFill",
            AccentColor);
        progressFillRect = progressFill.rectTransform;
        progressFillRect.anchorMin = new Vector2(0f, 0f);
        progressFillRect.anchorMax = new Vector2(0f, 1f);
        progressFillRect.pivot = new Vector2(0f, 0.5f);
        progressFillRect.anchoredPosition = Vector2.zero;
        progressFillRect.sizeDelta = Vector2.zero;

        TMP_Text recipe = RuntimeUI.CreateText(panel.transform, "Recipe",
            "1 Scrap Iron  ->  1 Iron Ingot", 16f, MutedText,
            TextAlignmentOptions.Center);
        SetRect(recipe.rectTransform, new Vector2(0.5f, 1f),
            new Vector2(0f, -268f), new Vector2(480f, 22f),
            new Vector2(0.5f, 1f));

        processButton = RuntimeUI.CreateButton(panel.transform, "ProcessButton",
            "PROCESS", new Vector2(230f, 58f), new Vector2(-125f, 60f),
            new Vector2(0.5f, 0f), new Color(0.55f, 0.27f, 0.08f, 1f),
            OnProcessClicked);
        processLabel = processButton.GetComponentInChildren<TMP_Text>(true);

        RuntimeUI.CreateButton(panel.transform, "CloseBottom", "CLOSE",
            new Vector2(150f, 58f), new Vector2(145f, 60f),
            new Vector2(0.5f, 0f), new Color(0.20f, 0.21f, 0.23f, 1f),
            HideInternal);

        TMP_Text note = RuntimeUI.CreateText(panel.transform, "Note",
            "Accepts scrap iron only. Plastic and bottles are not accepted.",
            12f, MutedText, TextAlignmentOptions.Center);
        SetRect(note.rectTransform, new Vector2(0.5f, 0f),
            new Vector2(0f, 14f), new Vector2(520f, 18f),
            new Vector2(0.5f, 0f));

        HideInternal();
    }

    private TMP_Text BuildCountBox(Transform parent, string name, string caption,
        Vector2 position)
    {
        Image box = RuntimeUI.CreateImage(parent, name, BoxColor);
        SetRect(box.rectTransform, new Vector2(0.5f, 1f), position,
            new Vector2(210f, 82f), new Vector2(0.5f, 1f));

        TMP_Text cap = RuntimeUI.CreateText(box.transform, "Caption", caption,
            14f, MutedText, TextAlignmentOptions.Center);
        SetRect(cap.rectTransform, new Vector2(0.5f, 1f),
            new Vector2(0f, -8f), new Vector2(190f, 18f),
            new Vector2(0.5f, 1f));

        TMP_Text count = RuntimeUI.CreateText(box.transform, "Count", "0",
            32f, Color.white, TextAlignmentOptions.Center);
        count.fontStyle = FontStyles.Bold;
        SetRect(count.rectTransform, new Vector2(0.5f, 1f),
            new Vector2(0f, -26f), new Vector2(190f, 38f),
            new Vector2(0.5f, 1f));

        TMP_Text hint = RuntimeUI.CreateText(box.transform, "Hint",
            "in backpack", 12f, MutedText, TextAlignmentOptions.Center);
        SetRect(hint.rectTransform, new Vector2(0.5f, 0f),
            new Vector2(0f, 6f), new Vector2(190f, 16f),
            new Vector2(0.5f, 0f));

        return count;
    }

    // ------------------------------------------------------------------
    // DISPLAY
    // ------------------------------------------------------------------

    private void Refresh()
    {
        if (press == null) return;

        if (scrapCount != null) scrapCount.text = press.ScrapCount.ToString();
        if (ingotCount != null) ingotCount.text = press.IngotCount.ToString();

        bool ready = press.ScrapCount > 0 && !press.BackpackFull &&
                     !press.IsProcessing && !press.HasPendingOutput;

        if (status != null)
        {
            status.text = press.StatusMessage;
            status.color = press.IsProcessing || press.HasPendingOutput
                ? BusyColor
                : ready ? ReadyColor : RefuseColor;
        }

        if (progressFill != null)
            progressFill.enabled = press.IsProcessing;

        if (progressFillRect != null)
            progressFillRect.anchorMax = new Vector2(
                Mathf.Clamp01(press.Progress), 1f);

        if (processButton != null)
            processButton.interactable =
                !press.IsProcessing && !press.HasPendingOutput;

        if (processLabel != null)
            processLabel.text = press.IsProcessing ? "PRESSING..." : "PROCESS";
    }

    private void OnProcessClicked()
    {
        if (press == null) return;
        press.TryStartProcess();
        Refresh();
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetRect(RectTransform rect, Vector2 anchor,
        Vector2 position, Vector2 size, Vector2 pivot)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
