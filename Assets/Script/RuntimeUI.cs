using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Small helpers for the runtime-built UI used by the phone HUD, inventory
/// actions, sleep prompt and repair prompt. Building these in code keeps the
/// scene wiring minimal and avoids breaking existing prefab instances.
/// </summary>
public static class RuntimeUI
{
    public static Canvas CreateOverlayCanvas(string name, int sortingOrder)
    {
        GameObject canvasGo = new GameObject(name,
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform root = canvasGo.GetComponent<RectTransform>();
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = Vector2.zero;
        root.sizeDelta = Vector2.zero;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        root.localPosition = Vector3.zero;
        root.localScale = Vector3.one;

        EnsureEventSystem();
        AdaptiveCanvas.Attach(canvasGo);
        return canvas;
    }

    public static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>() != null) return;

        GameObject go = new GameObject("EventSystem",
            typeof(EventSystem), typeof(StandaloneInputModule));
        Object.DontDestroyOnLoad(go);
    }

    public static RectTransform CreateRect(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    public static Image CreateImage(Transform parent, string name, Color color)
    {
        return CreateImage(parent, name, color, RawUiLibrary.Panel);
    }

    public static Image CreateImage(Transform parent, string name, Color color, Sprite sprite)
    {
        GameObject go = new GameObject(name,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.color = color;
        ApplyRawSprite(image, sprite);
        return image;
    }

    /// <summary>
    /// Assigns a sprite from the Raw and SpriteSheets library and picks the
    /// matching Image draw mode (Sliced for bordered shapes, Simple otherwise).
    /// </summary>
    public static void ApplyRawSprite(Image image, Sprite sprite)
    {
        if (image == null) return;
        if (sprite == null) sprite = RawUiLibrary.Panel;
        image.sprite = sprite;
        image.type = sprite != null && sprite.border.sqrMagnitude > 0f
            ? Image.Type.Sliced
            : Image.Type.Simple;
    }

    public static Transform FindDeepChild(Transform parent, string childName)
    {
        if (parent == null) return null;
        if (parent.name == childName) return parent;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindDeepChild(parent.GetChild(i), childName);
            if (found != null) return found;
        }

        return null;
    }

    /// <summary>
    /// Returns the MobileControls HUD root, wherever it currently lives in the
    /// canvas hierarchy (directly under the canvas or inside its SafeArea).
    /// </summary>
    public static Transform FindMainHudRoot()
    {
        GameObject hud = GameObject.Find("MobileControls");
        if (hud != null) return hud.transform;

        Canvas[] canvases = Object.FindObjectsByType<Canvas>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < canvases.Length; i++)
        {
            if (canvases[i] == null || canvases[i].name != "Canvas") continue;
            Transform found = FindDeepChild(canvases[i].transform, "MobileControls");
            if (found != null) return found;
        }

        return null;
    }

    public static T FindComponentByName<T>(Transform parent, string childName)
        where T : Component
    {
        Transform child = FindDeepChild(parent, childName);
        return child != null ? child.GetComponent<T>() : null;
    }

    public static TMP_Text CreateText(Transform parent, string name, string text,
        float fontSize, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        GameObject go = new GameObject(name,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI label = go.GetComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = fontSize;
        label.color = color;
        label.alignment = alignment;
        label.raycastTarget = false;

        TMP_FontAsset font = GetDefaultFont();
        if (font != null) label.font = font;

        return label;
    }

    public static Button CreateButton(Transform parent, string name, string labelText,
        Vector2 size, Vector2 anchoredPosition, Vector2 anchor, Color color, UnityAction onClick)
    {
        GameObject go = new GameObject(name,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPosition;
        rt.sizeDelta = size;

        Image image = go.GetComponent<Image>();
        image.color = color;
        ApplyRawSprite(image, RawUiLibrary.Pill);

        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        Navigation navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;
        if (onClick != null) button.onClick.AddListener(onClick);

        TMP_Text label = CreateText(go.transform, "Label", labelText,
            Mathf.Clamp(size.y * 0.36f, 18f, 42f), Color.white);
        RectTransform labelRt = label.rectTransform;
        labelRt.anchorMin = Vector2.zero;
        labelRt.anchorMax = Vector2.one;
        labelRt.offsetMin = Vector2.zero;
        labelRt.offsetMax = Vector2.zero;

        return button;
    }

    public static TMP_FontAsset GetDefaultFont()
    {
        if (TMP_Settings.defaultFontAsset != null) return TMP_Settings.defaultFontAsset;

        TMP_Text[] texts = Object.FindObjectsByType<TMP_Text>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (TMP_Text text in texts)
        {
            if (text != null && text.font != null) return text.font;
        }

        return null;
    }

    public static void SetLabel(Button button, string text)
    {
        if (button == null) return;
        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = text;
    }
}
