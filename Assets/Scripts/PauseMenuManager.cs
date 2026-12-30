using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PauseMenuManager : MonoBehaviour
{
    public static PauseMenuManager Instance { get; private set; }
    public static bool isPaused { get; set; } = false;
    public static event System.Action<float> OnMasterVolumeChanged;

    public const string PrefMasterVolume = "Settings_MasterVolume";
    public const string PrefMouseSensitivity = "Settings_MouseSensitivity";
    public const string PrefFullscreen = "Settings_Fullscreen";

    public const float DefaultMasterVolume = 1f;
    public const float DefaultMouseSensitivity = 3.5f;
    public const float MinMouseSensitivity = 1f;
    public const float MaxMouseSensitivity = 8f;

    private bool isSettingsOpen = false;

    // Ana menüden açılan ayarlar paneli (oyun duraklatılmadan gösterilir)
    private bool isMenuSettingsOpen = false;

    // Duraklatma menüsünün veya ayarların üstünde açılır, kapanınca geldiği ekrana döner
    private bool isControlsOpen = false;

    private float masterVolume = DefaultMasterVolume;
    private float mouseSensitivity = DefaultMouseSensitivity;
    private bool isFullscreen = true;

    private bool cachedHasSave = false;
    private string cachedSaveSummary = "";
    private string feedbackMessage = "";
    private float feedbackTimer = 0f;

    private CanvasGroup pauseScreen;
    private Button loadButton;
    private Text saveSummaryText;
    private Text feedbackText;

    private CanvasGroup settingsScreen;
    private Slider volumeSlider;
    private Text volumeValueText;
    private Slider sensitivitySlider;
    private Text sensitivityValueText;
    private Image fullscreenTrack;
    private RectTransform fullscreenKnob;
    private Text fullscreenValueText;

    private CanvasGroup controlsScreen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
        isPaused = false;
        OnMasterVolumeChanged = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInitialize()
    {
        EnsureInstance();
    }

    public static PauseMenuManager EnsureInstance()
    {
        if (Instance != null) return Instance;

        PauseMenuManager existing = FindAnyObjectByType<PauseMenuManager>();
        if (existing != null)
        {
            Instance = existing;
            if (existing.transform.parent != null) existing.transform.SetParent(null);
            DontDestroyOnLoad(existing.gameObject);
            return Instance;
        }

        GameObject host = new GameObject("PauseMenuManager");
        Instance = host.AddComponent<PauseMenuManager>();
        DontDestroyOnLoad(host);
        return Instance;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (transform.parent != null) transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        LoadAndApplySettings();
        BuildPauseScreen();
        BuildSettingsScreen();
        BuildControlsScreen();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this)
        {
            isPaused = false;
            Time.timeScale = 1f;
            Instance = null;
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        isMenuSettingsOpen = false;
        isControlsOpen = false;

        if (isPaused)
        {
            ResumeGame();
        }
        else
        {
            isSettingsOpen = false;
            Time.timeScale = 1f;
        }

        AudioListener.volume = masterVolume;
        PlayerToolController.SetSharedMouseSensitivity(mouseSensitivity);
    }

    void LoadAndApplySettings()
    {
        masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMasterVolume, DefaultMasterVolume));
        mouseSensitivity = Mathf.Clamp(
            PlayerPrefs.GetFloat(PrefMouseSensitivity, DefaultMouseSensitivity),
            MinMouseSensitivity,
            MaxMouseSensitivity
        );
        isFullscreen = PlayerPrefs.GetInt(PrefFullscreen, Screen.fullScreen ? 1 : 0) == 1;

        AudioListener.volume = masterVolume;
        Screen.fullScreen = isFullscreen;
        PlayerToolController.SetSharedMouseSensitivity(mouseSensitivity);
        OnMasterVolumeChanged?.Invoke(masterVolume);
    }

    bool CanOpenPauseMenu()
    {
        string activeScene = SceneManager.GetActiveScene().name;
        if (activeScene == "MainMenu" || activeScene == "IntroScene")
            return false;

        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping)
            return false;

        if (FlowerBloomCinematic.isCinematicActive)
            return false;

        if (EndingManager.isEndingActive)
            return false;

        if (NoticeBoardUI.IsOpen || NoticeBoardUI.ConsumedEscapeThisFrame)
            return false;

        return true;
    }

    void Update()
    {
        if (feedbackTimer > 0f)
        {
            feedbackTimer -= Time.unscaledDeltaTime;
            if (feedbackTimer <= 0f)
            {
                feedbackTimer = 0f;
                feedbackMessage = "";
            }
        }

        if (!Input.GetKeyDown(KeyCode.Escape)) return;

        if (isControlsOpen)
        {
            isControlsOpen = false;
            return;
        }

        if (isMenuSettingsOpen)
        {
            CloseSettings();
            return;
        }

        if (isPaused)
        {
            if (isSettingsOpen)
            {
                isSettingsOpen = false;
                PlayerPrefs.Save();
            }
            else
            {
                ResumeGame();
            }
        }
        else if (CanOpenPauseMenu())
        {
            PauseGame();
        }
    }

    public void OpenSettingsFromMainMenu()
    {
        masterVolume = Mathf.Clamp01(AudioListener.volume);
        isFullscreen = Screen.fullScreen;
        isMenuSettingsOpen = true;
    }

    void CloseSettings()
    {
        PlayerPrefs.Save();
        isSettingsOpen = false;
        isMenuSettingsOpen = false;
    }

    public void PauseGame()
    {
        isPaused = true;
        isSettingsOpen = false;
        isControlsOpen = false;
        Time.timeScale = 0f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        // Mevcut canlı değerlerle senkronize kal
        masterVolume = Mathf.Clamp01(AudioListener.volume);
        if (PlayerToolController.Instance != null)
        {
            mouseSensitivity = Mathf.Clamp(
                PlayerToolController.Instance.mouseSensitivity,
                MinMouseSensitivity,
                MaxMouseSensitivity
            );
        }
        isFullscreen = Screen.fullScreen;
        RefreshSaveInfoCache();
    }

    void RefreshSaveInfoCache()
    {
        cachedHasSave = SaveSystem.HasSaveFile();
        if (cachedHasSave && SaveSystem.TryGetSaveSummary(out string summary))
        {
            cachedSaveSummary = summary;
        }
        else
        {
            cachedSaveSummary = "";
        }
    }

    void ShowFeedback(string message, float duration = 2f)
    {
        feedbackMessage = message;
        feedbackTimer = duration;
    }

    public void ResumeGame()
    {
        isSettingsOpen = false;
        isControlsOpen = false;
        isPaused = false;
        feedbackMessage = "";
        feedbackTimer = 0f;
        Time.timeScale = 1f;
        PlayerToolController.RefreshCursorLockState();
    }

    public void ReturnToMainMenu()
    {
        PlayerPrefs.Save();
        isSettingsOpen = false;
        isPaused = false;
        Time.timeScale = 1f;
        NPCDialogue.isDialogueActive = false;
        PlayerToolController.isInventoryOpen = false;
        QuestJournalUI.ShowJournal = false;
        NoticeBoardUI.ForceCloseSilent();
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        SceneManager.LoadScene("MainMenu");
    }

    public void QuitGame()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        Debug.Log("[PauseMenuManager] Oyundan Çık tıklandı (Unity Editor'da Application.Quit() test modunda).");
#endif
        Application.Quit();
    }

    // Durum başka sınıflardan da değişebildiği için görünürlük her karede durumdan türetilir
    void LateUpdate()
    {
        bool showControls = isControlsOpen && (isPaused || isMenuSettingsOpen);
        bool showSettings = !showControls && (isMenuSettingsOpen || (isPaused && isSettingsOpen));
        bool showPause = isPaused && !showSettings && !showControls;

        if (showSettings && !settingsScreen.gameObject.activeSelf) RefreshSettingsWidgets();

        CozyMenuTheme.UpdateScreen(settingsScreen, showSettings);
        CozyMenuTheme.UpdateScreen(controlsScreen, showControls);
        CozyMenuTheme.UpdateScreen(pauseScreen, showPause);

        if (showPause)
        {
            loadButton.interactable = cachedHasSave;
            saveSummaryText.text = !cachedHasSave
                ? "Henüz kayıt yok"
                : (string.IsNullOrEmpty(cachedSaveSummary) ? "" : $"Son kayıt: {cachedSaveSummary}");
            feedbackText.text = feedbackMessage;
        }
    }

    void BuildPauseScreen()
    {
        pauseScreen = CozyMenuTheme.CreateScreen(transform, "PauseScreen", 150);
        RectTransform panel = CozyMenuTheme.CreatePanel(pauseScreen.transform, "DURAKLATILDI", 560f, 804f);

        AddPauseButton(panel, "Devam Et", 112f, ResumeGame);
        AddPauseButton(panel, "Kaydet", 196f, SaveFromMenu);
        loadButton = AddPauseButton(panel, "Yükle", 280f, LoadFromMenu);

        saveSummaryText = CozyMenuTheme.CreateText(panel, "", 18, TextAnchor.MiddleCenter, CozyMenuTheme.MutedTextColor, FontStyle.Normal);
        CozyMenuTheme.Place(saveSummaryText.rectTransform, 0f, 354f, 440f, 24f);

        AddPauseButton(panel, "Ayarlar", 394f, () => isSettingsOpen = true);
        AddPauseButton(panel, "Kontroller", 478f, () => isControlsOpen = true);
        AddPauseButton(panel, "Ana Menüye Dön", 562f, ReturnToMainMenu);
        AddPauseButton(panel, "Oyundan Çık", 646f, QuitGame);

        feedbackText = CozyMenuTheme.CreateText(panel, "", 22, TextAnchor.MiddleCenter, CozyMenuTheme.SuccessColor);
        CozyMenuTheme.Place(feedbackText.rectTransform, 0f, 738f, 500f, 36f);
    }

    static Button AddPauseButton(RectTransform panel, string label, float top, UnityEngine.Events.UnityAction onClick)
    {
        Button button = CozyMenuTheme.CreateButton(panel, label, 72f, onClick);
        CozyMenuTheme.Place((RectTransform)button.transform, 0f, top, 400f, 72f);
        return button;
    }

    void SaveFromMenu()
    {
        if (SaveSystem.SaveGame())
        {
            RefreshSaveInfoCache();
            feedbackText.color = CozyMenuTheme.SuccessColor;
            ShowFeedback("Oyun kaydedildi!");
        }
        else
        {
            feedbackText.color = CozyMenuTheme.EmptyColor;
            ShowFeedback("Kayıt alınamadı!");
        }
    }

    void LoadFromMenu()
    {
        if (SaveSystem.HasSaveFile())
        {
            SaveSystem.LoadGame();
            return;
        }

        RefreshSaveInfoCache();
        feedbackText.color = CozyMenuTheme.EmptyColor;
        ShowFeedback("Kayıtlı oyun bulunamadı.");
    }

    void BuildSettingsScreen()
    {
        settingsScreen = CozyMenuTheme.CreateScreen(transform, "SettingsScreen", 151);
        RectTransform panel = CozyMenuTheme.CreatePanel(settingsScreen.transform, "AYARLAR", 680f, 520f);

        volumeValueText = AddSettingLabel(panel, "Genel Ses", 116f);
        volumeSlider = CozyMenuTheme.CreateSlider(panel, "VolumeSlider", 0f, 1f, SetVolume);
        CozyMenuTheme.Place((RectTransform)volumeSlider.transform, 0f, 156f, 560f, 36f);

        sensitivityValueText = AddSettingLabel(panel, "Kamera Hassasiyeti", 216f);
        sensitivitySlider = CozyMenuTheme.CreateSlider(panel, "SensitivitySlider", MinMouseSensitivity, MaxMouseSensitivity, SetSensitivity);
        CozyMenuTheme.Place((RectTransform)sensitivitySlider.transform, 0f, 256f, 560f, 36f);

        Text fullscreenLabel = CozyMenuTheme.CreateText(panel, "Tam Ekran", 24, TextAnchor.MiddleLeft, CozyMenuTheme.TextColor);
        CozyMenuTheme.Place(fullscreenLabel.rectTransform, -130f, 324f, 300f, 40f);

        fullscreenValueText = CozyMenuTheme.CreateText(panel, "", 20, TextAnchor.MiddleRight, CozyMenuTheme.MutedTextColor);
        CozyMenuTheme.Place(fullscreenValueText.rectTransform, 110f, 324f, 160f, 40f);

        fullscreenTrack = CozyMenuTheme.CreateImage(panel, "FullscreenToggle", CozyMenuTheme.RoundedSprite, CozyMenuTheme.InsetColor);
        fullscreenTrack.raycastTarget = true;
        CozyMenuTheme.Place(fullscreenTrack.rectTransform, 242f, 324f, 76f, 40f);

        Image knob = CozyMenuTheme.CreateImage(fullscreenTrack.transform, "Knob", CozyMenuTheme.CircleSprite, CozyMenuTheme.TextColor);
        fullscreenKnob = knob.rectTransform;
        fullscreenKnob.sizeDelta = new Vector2(30f, 30f);

        Button toggle = fullscreenTrack.gameObject.AddComponent<Button>();
        toggle.transition = Selectable.Transition.None;
        CozyMenuTheme.SetupClick(toggle, ToggleFullscreen);

        Button controls = CozyMenuTheme.CreateButton(panel, "Kontroller", 72f, () => isControlsOpen = true);
        CozyMenuTheme.Place((RectTransform)controls.transform, -145f, 410f, 270f, 72f);

        Button back = CozyMenuTheme.CreateButton(panel, "Geri Dön", 72f, CloseSettings);
        CozyMenuTheme.Place((RectTransform)back.transform, 145f, 410f, 270f, 72f);
    }

    void BuildControlsScreen()
    {
        controlsScreen = CozyMenuTheme.CreateScreen(transform, "ControlsScreen", 152);
        RectTransform panel = CozyMenuTheme.CreatePanel(controlsScreen.transform, "KONTROLLER", 1240f, 660f);

        AddControlRow(panel, 0, 0, "Yürü", "W", "A", "S", "D");
        AddControlRow(panel, 0, 1, "Etrafa bak", "Fare");
        AddControlRow(panel, 0, 2, "Alet seç", "1 - 4", "Tekerlek");
        AddControlRow(panel, 0, 3, "Aleti kullan\n(hasatta basılı tut)", "Sol Tık");
        AddControlRow(panel, 0, 4, "Tohum değiştir", "Q");

        AddControlRow(panel, 1, 0, "Konuş, kullan\n(kuyu ve tamirde basılı tut)", "E");
        AddControlRow(panel, 1, 1, "Envanter  /  Görev günlüğü", "I", "J");
        AddControlRow(panel, 1, 2, "Görevi göster / gizle", "H");
        AddControlRow(panel, 1, 3, "Konuşmayı ilerlet", "Boşluk");
        AddControlRow(panel, 1, 4, "Duraklat / geri dön", "Esc");

        Button back = CozyMenuTheme.CreateButton(panel, "Geri Dön", 72f, () => isControlsOpen = false);
        CozyMenuTheme.Place((RectTransform)back.transform, 0f, 550f, 300f, 72f);
    }

    static void AddControlRow(RectTransform panel, int column, int row, string action, params string[] keys)
    {
        float left = column == 0 ? -560f : 50f;
        float top = 122f + row * 82f;

        float keyX = left;
        foreach (string key in keys)
        {
            keyX += CozyMenuTheme.CreateKeyCap(panel, key, keyX, top) + 8f;
        }

        // Açıklamalar sütun içinde aynı hizadan başlar
        float labelX = left + (column == 0 ? 262f : 180f);
        float labelWidth = column == 0 ? 300f : 340f;
        Text label = CozyMenuTheme.CreateText(panel, action, 24, TextAnchor.MiddleLeft, CozyMenuTheme.TextColor);
        CozyMenuTheme.Place(label.rectTransform, labelX + labelWidth * 0.5f, top, labelWidth, 54f);
    }

    static Text AddSettingLabel(RectTransform panel, string label, float top)
    {
        Text nameText = CozyMenuTheme.CreateText(panel, label, 24, TextAnchor.MiddleLeft, CozyMenuTheme.TextColor);
        CozyMenuTheme.Place(nameText.rectTransform, -100f, top, 360f, 36f);

        Text valueText = CozyMenuTheme.CreateText(panel, "", 24, TextAnchor.MiddleRight, CozyMenuTheme.TitleColor);
        CozyMenuTheme.Place(valueText.rectTransform, 200f, top, 160f, 36f);
        return valueText;
    }

    void RefreshSettingsWidgets()
    {
        volumeSlider.SetValueWithoutNotify(masterVolume);
        sensitivitySlider.SetValueWithoutNotify(mouseSensitivity);
        RefreshSettingsTexts();
    }

    void RefreshSettingsTexts()
    {
        volumeValueText.text = $"%{Mathf.RoundToInt(masterVolume * 100f)}";
        sensitivityValueText.text = mouseSensitivity.ToString("0.0");
        fullscreenValueText.text = isFullscreen ? "Açık" : "Kapalı";
        fullscreenTrack.color = isFullscreen ? CozyMenuTheme.AccentColor : CozyMenuTheme.InsetColor;
        fullscreenKnob.anchoredPosition = new Vector2(isFullscreen ? 18f : -18f, 0f);
    }

    void SetVolume(float value)
    {
        masterVolume = Mathf.Clamp01(value);
        AudioListener.volume = masterVolume;
        PlayerPrefs.SetFloat(PrefMasterVolume, masterVolume);
        OnMasterVolumeChanged?.Invoke(masterVolume);
        RefreshSettingsTexts();
    }

    void SetSensitivity(float value)
    {
        mouseSensitivity = Mathf.Clamp(value, MinMouseSensitivity, MaxMouseSensitivity);
        PlayerToolController.SetSharedMouseSensitivity(mouseSensitivity);
        PlayerPrefs.SetFloat(PrefMouseSensitivity, mouseSensitivity);
        RefreshSettingsTexts();
    }

    void ToggleFullscreen()
    {
        isFullscreen = !isFullscreen;
        Screen.fullScreen = isFullscreen;
        PlayerPrefs.SetInt(PrefFullscreen, isFullscreen ? 1 : 0);
        RefreshSettingsTexts();
    }
}
