using UnityEngine;
using UnityEngine.UI;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Runtime pause button and pause menu for the survival house. The panel is
/// built in code so no scene or prefab wiring is required, and it includes a
/// persistent master mute setting plus a direct route back to the main menu.
/// </summary>
public class PauseMenuUI : MonoBehaviour
{
    public static PauseMenuUI instance;

    private const int CanvasSortingOrder = 4900;
    private const string MutePreferenceKey = "AudioMuted";

    private GameObject pauseButton;
    private GameObject pausePanel;
    private TMP_Text muteButtonLabel;
    private bool built;
    private bool paused;
    private bool muted;

    private bool previousCursorVisible;
    private CursorLockMode previousCursorLock;

    public bool IsPaused => paused;
    public bool IsMuted => muted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplySavedMutePreference()
    {
        // AudioListener.volume is global, so the pause-menu setting also holds
        // in the main menu and on the next launch.
        AudioListener.volume = PlayerPrefs.GetInt(MutePreferenceKey, 0) == 1 ? 0f : 1f;
    }

    public static PauseMenuUI GetOrCreate()
    {
        if (instance != null) return instance;

        PauseMenuUI existing = Object.FindFirstObjectByType<PauseMenuUI>(
            FindObjectsInactive.Include);
        if (existing != null)
        {
            instance = existing;
            return existing;
        }

        GameObject go = new GameObject("PauseMenuUI");
        instance = go.AddComponent<PauseMenuUI>();
        return instance;
    }

    void Awake()
    {
        if (instance == null) instance = this;
        else if (instance != this) { Destroy(gameObject); return; }

        muted = PlayerPrefs.GetInt(MutePreferenceKey, 0) == 1;
        ApplyMute();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;

        if (paused)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
    }

    void Start()
    {
        Build();
    }

    void Update()
    {
        if (!built) Build();

        GameManager manager = GameManager.instance;
        bool gameOver = manager != null && manager.isGameOver;

        if (pauseButton != null)
        {
            bool showButton = !paused && !gameOver && !TutorialVisible();
            if (pauseButton.activeSelf != showButton)
                pauseButton.SetActive(showButton);
        }

        if (gameOver && paused)
        {
            // The death screen owns the screen once the player dies.
            paused = false;
            if (pausePanel != null) pausePanel.SetActive(false);
        }

        // The tutorial freezes time itself, so pausing underneath it would
        // wrongly restore the world clock when the tutorial is still open.
        if (!gameOver && !TutorialVisible() && EscapePressed())
            TogglePause();
    }

    public void TogglePause()
    {
        if (paused) ResumeGame();
        else PauseGame();
    }

    public void PauseGame()
    {
        if (paused) return;

        GameManager manager = GameManager.instance;
        if (manager != null && manager.isGameOver) return;

        Build();
        paused = true;

        previousCursorVisible = Cursor.visible;
        previousCursorLock = Cursor.lockState;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        if (manager != null) manager.PauseGame();
        else Time.timeScale = 0f;

        AudioListener.pause = true;

        if (pausePanel != null) pausePanel.SetActive(true);
        if (pauseButton != null) pauseButton.SetActive(false);
    }

    public void ResumeGame()
    {
        if (!paused) return;

        paused = false;
        AudioListener.pause = false;
        Time.timeScale = 1f;

        if (GameManager.instance != null)
            GameManager.instance.ResumeGame();

        if (pausePanel != null) pausePanel.SetActive(false);
        if (pauseButton != null) pauseButton.SetActive(!TutorialVisible());

        Cursor.visible = previousCursorVisible;
        Cursor.lockState = previousCursorLock;
    }

    public void ReturnToMainMenu()
    {
        paused = false;
        AudioListener.pause = false;
        Time.timeScale = 1f;

        if (GameManager.instance != null)
        {
            GameManager.instance.ReturnToMainMenu();
            return;
        }

        UnityEngine.SceneManagement.SceneManager.LoadScene(0);
    }

    public void ToggleMute()
    {
        muted = !muted;
        PlayerPrefs.SetInt(MutePreferenceKey, muted ? 1 : 0);
        PlayerPrefs.Save();
        ApplyMute();
        RefreshMuteLabel();
    }

    private void ApplyMute()
    {
        AudioListener.volume = muted ? 0f : 1f;
    }

    private void RefreshMuteLabel()
    {
        if (muteButtonLabel != null)
            muteButtonLabel.text = muted ? "AUDIO  MUTED" : "AUDIO  ON";
    }

    private bool TutorialVisible()
    {
        PhoneUIManager ui = PhoneUIManager.instance;
        return ui != null && ui.tutorialPanel != null && ui.tutorialPanel.activeInHierarchy;
    }

    private static bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    // ------------------------------------------------------------------
    // BUILD
    // ------------------------------------------------------------------

    private void Build()
    {
        if (built) return;
        built = true;

        Canvas canvas = RuntimeUI.CreateOverlayCanvas("PauseMenuCanvas", CanvasSortingOrder);
        canvas.transform.SetParent(transform, false);

        Button button = RuntimeUI.CreateButton(canvas.transform, "PauseButton", "PAUSE",
            new Vector2(168f, 58f), new Vector2(0f, -46f), new Vector2(0.5f, 1f),
            new Color(0.05f, 0.07f, 0.10f, 0.90f), PauseGame);
        pauseButton = button.gameObject;

        // Invisible full-screen raycast blocker; the card itself stays visible.
        Image dim = RuntimeUI.CreateImage(canvas.transform, "PausePanel",
            new Color(0.008f, 0.012f, 0.018f, 0f));
        pausePanel = dim.gameObject;
        Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        Image card = RuntimeUI.CreateImage(pausePanel.transform, "Card",
            new Color(0.035f, 0.045f, 0.065f, 0.98f));
        RectTransform cardRect = card.rectTransform;
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.anchoredPosition = Vector2.zero;
        cardRect.sizeDelta = new Vector2(820f, 690f);

        Outline outline = card.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.96f, 0.72f, 0.24f, 0.45f);
        outline.effectDistance = new Vector2(2f, -2f);

        Image topAccent = RuntimeUI.CreateImage(card.transform, "TopAccent",
            new Color(0.96f, 0.72f, 0.24f, 0.95f));
        RectTransform topAccentRect = topAccent.rectTransform;
        topAccentRect.anchorMin = new Vector2(0f, 1f);
        topAccentRect.anchorMax = new Vector2(1f, 1f);
        topAccentRect.pivot = new Vector2(0.5f, 1f);
        topAccentRect.offsetMin = new Vector2(32f, -8f);
        topAccentRect.offsetMax = new Vector2(-32f, -3f);

        TMP_Text title = RuntimeUI.CreateText(card.transform, "Title", "PAUSED",
            88f, new Color(0.96f, 0.93f, 0.86f, 1f));
        title.fontStyle = FontStyles.Bold;
        SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -54f),
            new Vector2(680f, 104f), new Vector2(0.5f, 1f));

        TMP_Text subtitle = RuntimeUI.CreateText(card.transform, "Subtitle",
            "Take a breath. The house will wait.", 24f,
            new Color(0.68f, 0.73f, 0.80f, 0.95f));
        SetRect(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -158f),
            new Vector2(680f, 34f), new Vector2(0.5f, 1f));

        TMP_Text settingsTitle = RuntimeUI.CreateText(card.transform, "SettingsTitle",
            "SETTINGS", 22f, new Color(0.95f, 0.74f, 0.30f, 0.95f),
            TextAlignmentOptions.MidlineLeft);
        settingsTitle.fontStyle = FontStyles.Bold;
        settingsTitle.characterSpacing = 3f;
        SetRect(settingsTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -212f),
            new Vector2(640f, 30f), new Vector2(0.5f, 1f));

        Image settingsCard = RuntimeUI.CreateImage(card.transform, "SettingsCard",
            new Color(0.065f, 0.078f, 0.102f, 1f));
        RectTransform settingsRect = settingsCard.rectTransform;
        settingsRect.anchorMin = new Vector2(0.5f, 1f);
        settingsRect.anchorMax = new Vector2(0.5f, 1f);
        settingsRect.pivot = new Vector2(0.5f, 1f);
        settingsRect.anchoredPosition = new Vector2(0f, -252f);
        settingsRect.sizeDelta = new Vector2(640f, 92f);

        TMP_Text audioLabel = RuntimeUI.CreateText(settingsCard.transform, "AudioLabel",
            "MASTER AUDIO", 24f, new Color(0.86f, 0.89f, 0.94f, 1f),
            TextAlignmentOptions.MidlineLeft);
        audioLabel.fontStyle = FontStyles.Bold;
        SetRect(audioLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(26f, 0f),
            new Vector2(250f, 46f), new Vector2(0f, 0.5f));

        Button muteButton = RuntimeUI.CreateButton(settingsCard.transform, "MuteButton",
            "AUDIO  ON", new Vector2(270f, 58f), new Vector2(-159f, 0f),
            new Vector2(1f, 0.5f), new Color(0.16f, 0.33f, 0.22f, 1f), ToggleMute);
        muteButtonLabel = muteButton.GetComponentInChildren<TMP_Text>(true);
        RefreshMuteLabel();

        Button resume = RuntimeUI.CreateButton(card.transform, "ResumeButton", "RESUME",
            new Vector2(640f, 86f), new Vector2(0f, -72f), new Vector2(0.5f, 0.5f),
            new Color(0.15f, 0.46f, 0.26f, 1f), ResumeGame);
        TMP_Text resumeLabel = resume.GetComponentInChildren<TMP_Text>(true);
        if (resumeLabel != null) resumeLabel.fontStyle = FontStyles.Bold;

        Image divider = RuntimeUI.CreateImage(card.transform, "Divider",
            new Color(1f, 1f, 1f, 0.12f));
        SetRect(divider.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -145f),
            new Vector2(640f, 2f), new Vector2(0.5f, 0.5f));

        Button mainMenu = RuntimeUI.CreateButton(card.transform, "MainMenuButton",
            "MAIN MENU", new Vector2(640f, 74f), new Vector2(0f, -198f),
            new Vector2(0.5f, 0.5f), new Color(0.34f, 0.14f, 0.13f, 1f),
            ReturnToMainMenu);
        TMP_Text mainMenuLabel = mainMenu.GetComponentInChildren<TMP_Text>(true);
        if (mainMenuLabel != null) mainMenuLabel.fontStyle = FontStyles.Bold;

        TMP_Text hint = RuntimeUI.CreateText(card.transform, "Hint",
            "ESC  pause / resume", 18f, new Color(1f, 1f, 1f, 0.38f));
        SetRect(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 34f),
            new Vector2(600f, 28f), new Vector2(0.5f, 0f));

        pausePanel.SetActive(false);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetRect(RectTransform rect, Vector2 anchor, Vector2 position,
        Vector2 size, Vector2 pivot)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
