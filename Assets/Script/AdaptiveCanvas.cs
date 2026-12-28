using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Makes a Screen Space Overlay canvas fit any display size, aspect ratio and
/// cutout layout:
///  - CanvasScaler uses an "expand" policy around the 1920x1080 design size.
///    The full design rectangle is always visible; wide screens (19.5:9,
///    20:9, 21:9) get extra width and narrow screens (16:10, 3:2, 4:3
///    tablets) get extra height instead of cropping the layout.
///  - Content is kept inside Screen.safeArea (notches, rounded corners,
///    gesture bars) through a "SafeArea" RectTransform inserted under the
///    canvas. Full-bleed leaf graphics such as dim backdrops stay on the raw
///    canvas so they still cover the whole display.
/// </summary>
[DefaultExecutionOrder(10000)]
[DisallowMultipleComponent]
public class AdaptiveCanvas : MonoBehaviour
{
    public const float ReferenceWidth = 1920f;
    public const float ReferenceHeight = 1080f;
    public const float ReferenceAspect = ReferenceWidth / ReferenceHeight;
    private const string SafeAreaObjectName = "SafeArea";

    private Canvas canvas;
    private CanvasScaler scaler;
    private RectTransform safeAreaRoot;
    private readonly System.Collections.Generic.List<RectTransform> fullBleedChildren =
        new System.Collections.Generic.List<RectTransform>();
    private readonly System.Collections.Generic.List<RectTransform> pendingWrap =
        new System.Collections.Generic.List<RectTransform>();
    private int lastScreenWidth = -1;
    private int lastScreenHeight = -1;
    private Rect lastSafeArea;
    private bool initialized;

    // ------------------------------------------------------------------
    // INSTALLATION
    // ------------------------------------------------------------------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        AdaptiveUIRunner.EnsureExists();
        InstallInAllScenes();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        InstallInScene(scene);
    }

    public static void InstallInAllScenes()
    {
        Canvas[] canvases = Object.FindObjectsByType<Canvas>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < canvases.Length; i++)
            Attach(canvases[i]);
    }

    public static void InstallInScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            Canvas[] canvases = roots[i].GetComponentsInChildren<Canvas>(true);
            for (int j = 0; j < canvases.Length; j++)
                Attach(canvases[j]);
        }
    }

    /// <summary>
    /// Attaches the responsive behaviour to an overlay canvas. Safe to call
    /// before the canvas children are built; new children are wrapped on the
    /// following LateUpdate.
    /// </summary>
    public static AdaptiveCanvas Attach(Canvas target)
    {
        if (target == null || target.renderMode != RenderMode.ScreenSpaceOverlay) return null;

        AdaptiveCanvas adapter = target.GetComponent<AdaptiveCanvas>();
        if (adapter == null)
        {
            adapter = target.gameObject.AddComponent<AdaptiveCanvas>();
            adapter.EnsureInitialized();
        }
        return adapter;
    }

    public static AdaptiveCanvas Attach(GameObject canvasObject)
    {
        return canvasObject != null ? Attach(canvasObject.GetComponent<Canvas>()) : null;
    }

    // ------------------------------------------------------------------
    // LIFECYCLE
    // ------------------------------------------------------------------

    void OnEnable()
    {
        EnsureInitialized();
    }

    void LateUpdate()
    {
        if (!initialized) EnsureInitialized();
        if (canvas == null || canvas.renderMode != RenderMode.ScreenSpaceOverlay) return;

        RefreshIfDisplayChanged();
        WrapLooseChildren();
    }

    private void EnsureInitialized()
    {
        if (initialized && canvas != null && safeAreaRoot != null) return;
        if (canvas == null) canvas = GetComponent<Canvas>();
        if (canvas == null || canvas.renderMode != RenderMode.ScreenSpaceOverlay) return;

        if (scaler == null) scaler = GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();

        EnsureSafeAreaRoot();
        ApplyScaler();
        ApplySafeArea();
        WrapLooseChildren();
        initialized = true;
    }

    // ------------------------------------------------------------------
    // SCALING
    // ------------------------------------------------------------------

    /// <summary>
    /// Returns the CanvasScaler match value for the expand policy: anchor to
    /// height on 16:9 and wider, to width on narrower screens.
    /// </summary>
    public static float MatchForAspect(float aspect)
    {
        return aspect >= ReferenceAspect ? 1f : 0f;
    }

    private void ApplyScaler()
    {
        if (scaler == null) return;

        float width = Mathf.Max(1, Screen.width);
        float height = Mathf.Max(1, Screen.height);

        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = MatchForAspect(width / height);
    }

    // ------------------------------------------------------------------
    // SAFE AREA
    // ------------------------------------------------------------------

    private void EnsureSafeAreaRoot()
    {
        if (safeAreaRoot != null) return;

        Transform existing = transform.Find(SafeAreaObjectName);
        if (existing is RectTransform existingRect)
        {
            safeAreaRoot = existingRect;
        }
        else
        {
            GameObject go = new GameObject(SafeAreaObjectName, typeof(RectTransform));
            go.layer = gameObject.layer;
            safeAreaRoot = go.GetComponent<RectTransform>();
            safeAreaRoot.SetParent(transform, false);
        }

        safeAreaRoot.anchorMin = Vector2.zero;
        safeAreaRoot.anchorMax = Vector2.one;
        safeAreaRoot.pivot = new Vector2(0.5f, 0.5f);
        safeAreaRoot.offsetMin = Vector2.zero;
        safeAreaRoot.offsetMax = Vector2.zero;
        safeAreaRoot.localRotation = Quaternion.identity;
        safeAreaRoot.localScale = Vector3.one;
    }

    /// <summary>
    /// Converts a pixel safe area into normalized anchors (xMin, yMin, xMax,
    /// yMax) for a full-screen overlay canvas. Falls back to the full screen
    /// when the platform reports an invalid rectangle.
    /// </summary>
    public static Vector4 ComputeSafeAreaAnchors(Rect safeArea, float screenWidth, float screenHeight)
    {
        if (screenWidth <= 0f || screenHeight <= 0f ||
            safeArea.width <= 0f || safeArea.height <= 0f ||
            float.IsNaN(safeArea.x) || float.IsNaN(safeArea.y))
        {
            return new Vector4(0f, 0f, 1f, 1f);
        }

        float xMin = Mathf.Clamp01(safeArea.xMin / screenWidth);
        float xMax = Mathf.Clamp01(safeArea.xMax / screenWidth);
        float yMin = Mathf.Clamp01(safeArea.yMin / screenHeight);
        float yMax = Mathf.Clamp01(safeArea.yMax / screenHeight);

        // Ignore implausible rectangles instead of collapsing the UI.
        if (xMax - xMin < 0.2f || yMax - yMin < 0.2f)
            return new Vector4(0f, 0f, 1f, 1f);

        return new Vector4(xMin, yMin, xMax, yMax);
    }

    private void ApplySafeArea()
    {
        if (safeAreaRoot == null) return;

        float width = Mathf.Max(1, Screen.width);
        float height = Mathf.Max(1, Screen.height);
        Vector4 anchors = ComputeSafeAreaAnchors(Screen.safeArea, width, height);

        safeAreaRoot.anchorMin = new Vector2(anchors.x, anchors.y);
        safeAreaRoot.anchorMax = new Vector2(anchors.z, anchors.w);
        safeAreaRoot.offsetMin = Vector2.zero;
        safeAreaRoot.offsetMax = Vector2.zero;

        for (int i = fullBleedChildren.Count - 1; i >= 0; i--)
        {
            RectTransform leaf = fullBleedChildren[i];
            if (leaf == null)
            {
                fullBleedChildren.RemoveAt(i);
                continue;
            }
            if (leaf.parent != safeAreaRoot)
            {
                fullBleedChildren.RemoveAt(i);
                continue;
            }
            StretchToFullCanvas(leaf, anchors);
        }
    }

    /// <summary>
    /// Gives a full-bleed leaf inverse anchors inside the safe area so it
    /// still covers the complete canvas (including notch / cutout strips).
    /// </summary>
    private static void StretchToFullCanvas(RectTransform leaf, Vector4 safeAnchors)
    {
        float w = Mathf.Max(0.0001f, safeAnchors.z - safeAnchors.x);
        float h = Mathf.Max(0.0001f, safeAnchors.w - safeAnchors.y);
        leaf.anchorMin = new Vector2(-safeAnchors.x / w, -safeAnchors.y / h);
        leaf.anchorMax = new Vector2((1f - safeAnchors.x) / w, (1f - safeAnchors.y) / h);
        leaf.offsetMin = Vector2.zero;
        leaf.offsetMax = Vector2.zero;
    }

    private void RefreshIfDisplayChanged()
    {
        int width = Screen.width;
        int height = Screen.height;
        Rect safeArea = Screen.safeArea;

        if (width == lastScreenWidth && height == lastScreenHeight && safeArea == lastSafeArea)
            return;

        lastScreenWidth = width;
        lastScreenHeight = height;
        lastSafeArea = safeArea;

        ApplyScaler();
        ApplySafeArea();
    }

    // ------------------------------------------------------------------
    // CONTENT WRAPPING
    // ------------------------------------------------------------------

    private void WrapLooseChildren()
    {
        if (safeAreaRoot == null) return;

        // Collect direct canvas children in sibling order, then re-parent them
        // in that same order so draw order is preserved. New children appended
        // later end up on top, exactly as they would on the raw canvas.
        pendingWrap.Clear();
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child == safeAreaRoot) continue;
            if (child is RectTransform rect) pendingWrap.Add(rect);
        }

        if (pendingWrap.Count == 0) return;

        Vector4 safeAnchors = GetSafeAreaAnchors();
        for (int i = 0; i < pendingWrap.Count; i++)
        {
            RectTransform rect = pendingWrap[i];
            bool fullBleed = IsFullBleedLeaf(rect);
            WrapChild(rect);
            if (fullBleed)
            {
                fullBleedChildren.Add(rect);
                StretchToFullCanvas(rect, safeAnchors);
            }
        }
        pendingWrap.Clear();
    }

    private static Vector4 GetSafeAreaAnchors()
    {
        return ComputeSafeAreaAnchors(Screen.safeArea,
            Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
    }

    /// <summary>
    /// Leaf graphics stretched over the full canvas (dim overlays, screen
    /// fades, background fills) stay attached to the raw canvas so cutout
    /// strips are still covered.
    /// </summary>
    private static bool IsFullBleedLeaf(RectTransform rect)
    {
        if (rect == null || rect.childCount > 0) return false;
        if (rect.anchorMin.x > 0.001f || rect.anchorMin.y > 0.001f) return false;
        if (rect.anchorMax.x < 0.999f || rect.anchorMax.y < 0.999f) return false;
        if (rect.offsetMin.sqrMagnitude > 0.01f || rect.offsetMax.sqrMagnitude > 0.01f) return false;
        if (rect.localScale != Vector3.one) return false;
        return rect.GetComponent<Graphic>() != null;
    }

    private void WrapChild(RectTransform rect)
    {
        // Preserve the authored layout definition (anchors, position, size,
        // rotation, scale) so anchors now measure against the safe area.
        Vector2 anchorMin = rect.anchorMin;
        Vector2 anchorMax = rect.anchorMax;
        Vector2 pivot = rect.pivot;
        Vector2 anchoredPosition = rect.anchoredPosition;
        Vector2 sizeDelta = rect.sizeDelta;
        Vector3 localRotation = rect.localEulerAngles;
        Vector3 localScale = rect.localScale;

        rect.SetParent(safeAreaRoot, false);

        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.sizeDelta = sizeDelta;
        rect.anchoredPosition = anchoredPosition;
        rect.localEulerAngles = localRotation;
        rect.localScale = localScale;
    }
}

/// <summary>
/// Watches for overlay canvases created after startup (or switched from
/// world space to overlay at runtime) and attaches <see cref="AdaptiveCanvas"/>
/// to them. Scans at a low frequency, so cost is negligible.
/// </summary>
public class AdaptiveUIRunner : MonoBehaviour
{
    private const float ScanInterval = 0.5f;
    private float nextScanTime;

    public static void EnsureExists()
    {
        if (FindFirstObjectByType<AdaptiveUIRunner>(FindObjectsInactive.Include) != null) return;

        GameObject go = new GameObject("AdaptiveUIRunner");
        DontDestroyOnLoad(go);
        go.AddComponent<AdaptiveUIRunner>();
    }

    void Update()
    {
        if (Time.unscaledTime < nextScanTime) return;
        nextScanTime = Time.unscaledTime + ScanInterval;
        AdaptiveCanvas.InstallInAllScenes();
    }
}
