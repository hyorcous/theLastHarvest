using UnityEngine;
using UnityEngine.SceneManagement;

public class PauseMenuManager : MonoBehaviour
{
    public static PauseMenuManager Instance { get; private set; }
    public static bool isPaused { get; set; } = false;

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
    public static bool IsMenuSettingsOpen => Instance != null && Instance.isMenuSettingsOpen;

    private float masterVolume = DefaultMasterVolume;
    private float mouseSensitivity = DefaultMouseSensitivity;
    private bool isFullscreen = true;

    private bool cachedHasSave = false;
    private string cachedSaveSummary = "";
    private string feedbackMessage = "";
    private float feedbackTimer = 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
        isPaused = false;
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
        isPaused = false;
        feedbackMessage = "";
        feedbackTimer = 0f;
        Time.timeScale = 1f;
    }

    public void ReturnToMainMenu()
    {
        PlayerPrefs.Save();
        isSettingsOpen = false;
        isPaused = false;
        Time.timeScale = 1f;
        NPCDialogue.isDialogueActive = false;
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

    void OnGUI()
    {
        if (!isPaused && !isMenuSettingsOpen) return;

        GUI.depth = -50;

        Color prevColor = GUI.color;
        Color prevBgColor = GUI.backgroundColor;

        // Arka planı hafif karart
        GUI.color = new Color(0f, 0f, 0f, 0.58f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        if (isSettingsOpen || isMenuSettingsOpen)
        {
            DrawSettingsPanel();
        }
        else
        {
            DrawPauseMainPanel();
        }

        GUI.color = prevColor;
        GUI.backgroundColor = prevBgColor;
    }

    void DrawPauseMainPanel()
    {
        float panelWidth = 370f;
        float panelHeight = 425f;
        float panelX = (Screen.width - panelWidth) / 2f;
        float panelY = (Screen.height - panelHeight) / 2f;

        GUIStyle panelStyle = CreatePanelStyle();
        GUIStyle titleStyle = CreateTitleStyle();
        GUIStyle buttonStyle = CreateButtonStyle();

        GUI.backgroundColor = new Color(0.08f, 0.08f, 0.12f, 0.95f);
        GUI.Box(new Rect(panelX, panelY, panelWidth, panelHeight), "", panelStyle);

        GUI.Label(new Rect(panelX, panelY + 18f, panelWidth, 34f), "DURAKLATILDI", titleStyle);

        float btnWidth = 290f;
        float btnHeight = 42f;
        float btnX = panelX + (panelWidth - btnWidth) / 2f;
        float startY = panelY + 68f;
        float gap = 50f;

        // 1. Devam Et
        GUI.backgroundColor = new Color(0.22f, 0.24f, 0.32f, 0.95f);
        if (GUI.Button(new Rect(btnX, startY, btnWidth, btnHeight), "Devam Et", buttonStyle))
        {
            ResumeGame();
        }

        // 2. Kaydet
        string activeScene = SceneManager.GetActiveScene().name;
        bool canSaveHere = activeScene != "MainMenu" && activeScene != "IntroScene";
        bool prevEnabled = GUI.enabled;
        GUI.enabled = canSaveHere;
        GUI.backgroundColor = new Color(0.18f, 0.32f, 0.22f, 0.95f);
        if (GUI.Button(new Rect(btnX, startY + gap, btnWidth, btnHeight), "Kaydet", buttonStyle))
        {
            if (SaveSystem.SaveGame())
            {
                RefreshSaveInfoCache();
                ShowFeedback("Oyun Kaydedildi!", 2f);
            }
            else
            {
                ShowFeedback("Kayıt alınamadı!", 2f);
            }
        }
        GUI.enabled = prevEnabled;

        // 3. Yükle
        string loadLabel = cachedHasSave && !string.IsNullOrEmpty(cachedSaveSummary)
            ? $"Yükle ({cachedSaveSummary})"
            : "Yükle";

        GUI.enabled = cachedHasSave;
        GUI.backgroundColor = cachedHasSave
            ? new Color(0.20f, 0.28f, 0.36f, 0.95f)
            : new Color(0.18f, 0.18f, 0.20f, 0.65f);

        if (GUI.Button(new Rect(btnX, startY + gap * 2f, btnWidth, btnHeight), loadLabel, buttonStyle))
        {
            if (SaveSystem.HasSaveFile())
            {
                SaveSystem.LoadGame();
            }
            else
            {
                RefreshSaveInfoCache();
                ShowFeedback("Kayıtlı oyun bulunamadı.", 2f);
            }
        }
        GUI.enabled = prevEnabled;

        // 4. Ayarlar
        GUI.backgroundColor = new Color(0.22f, 0.24f, 0.32f, 0.95f);
        if (GUI.Button(new Rect(btnX, startY + gap * 3f, btnWidth, btnHeight), "Ayarlar", buttonStyle))
        {
            isSettingsOpen = true;
        }

        // 5. Ana Menüye Dön
        if (GUI.Button(new Rect(btnX, startY + gap * 4f, btnWidth, btnHeight), "Ana Menüye Dön", buttonStyle))
        {
            ReturnToMainMenu();
        }

        // 6. Oyundan Çık
        GUI.backgroundColor = new Color(0.38f, 0.16f, 0.16f, 0.95f);
        if (GUI.Button(new Rect(btnX, startY + gap * 5f, btnWidth, btnHeight), "Oyundan Çık", buttonStyle))
        {
            QuitGame();
        }

        // 2 saniyelik geri bildirim mesajı (Time.unscaledDeltaTime ile)
        if (feedbackTimer > 0f && !string.IsNullOrEmpty(feedbackMessage))
        {
            GUIStyle feedbackStyle = new GUIStyle(GUI.skin.label);
            feedbackStyle.fontSize = 15;
            feedbackStyle.fontStyle = FontStyle.Bold;
            feedbackStyle.alignment = TextAnchor.MiddleCenter;
            feedbackStyle.normal.textColor = new Color(0.65f, 0.95f, 0.65f, 1f);

            GUI.Label(new Rect(panelX + 15f, panelY + panelHeight - 40f, panelWidth - 30f, 28f), feedbackMessage, feedbackStyle);
        }
    }

    void DrawSettingsPanel()
    {
        float panelWidth = 420f;
        float panelHeight = 340f;
        float panelX = (Screen.width - panelWidth) / 2f;
        float panelY = (Screen.height - panelHeight) / 2f;

        GUIStyle panelStyle = CreatePanelStyle();
        GUIStyle titleStyle = CreateTitleStyle();
        GUIStyle labelStyle = CreateLabelStyle();
        GUIStyle buttonStyle = CreateButtonStyle();
        GUIStyle toggleStyle = CreateToggleStyle();

        GUI.backgroundColor = new Color(0.08f, 0.08f, 0.12f, 0.95f);
        GUI.Box(new Rect(panelX, panelY, panelWidth, panelHeight), "", panelStyle);

        GUI.Label(new Rect(panelX, panelY + 20f, panelWidth, 36f), "AYARLAR", titleStyle);

        float contentX = panelX + 35f;
        float contentWidth = panelWidth - 70f;
        float curY = panelY + 74f;

        // 1. Genel Ses (Master Volume)
        int volumePercent = Mathf.RoundToInt(masterVolume * 100f);
        GUI.Label(new Rect(contentX, curY, contentWidth, 24f), $"Genel Ses: %{volumePercent}", labelStyle);
        curY += 28f;

        GUI.backgroundColor = new Color(0.3f, 0.32f, 0.4f, 1f);
        float newVolume = GUI.HorizontalSlider(new Rect(contentX, curY, contentWidth, 20f), masterVolume, 0f, 1f);
        if (!Mathf.Approximately(newVolume, masterVolume))
        {
            masterVolume = Mathf.Clamp01(newVolume);
            AudioListener.volume = masterVolume;
            PlayerPrefs.SetFloat(PrefMasterVolume, masterVolume);
            PlayerPrefs.Save();
        }
        curY += 38f;

        // 2. Kamera Hassasiyeti
        GUI.Label(new Rect(contentX, curY, contentWidth, 24f), $"Kamera Hassasiyeti: {mouseSensitivity:0.0}", labelStyle);
        curY += 28f;

        float newSensitivity = GUI.HorizontalSlider(
            new Rect(contentX, curY, contentWidth, 20f),
            mouseSensitivity,
            MinMouseSensitivity,
            MaxMouseSensitivity
        );
        if (!Mathf.Approximately(newSensitivity, mouseSensitivity))
        {
            mouseSensitivity = Mathf.Clamp(newSensitivity, MinMouseSensitivity, MaxMouseSensitivity);
            PlayerToolController.SetSharedMouseSensitivity(mouseSensitivity);
            PlayerPrefs.SetFloat(PrefMouseSensitivity, mouseSensitivity);
            PlayerPrefs.Save();
        }
        curY += 40f;

        // 3. Tam Ekran Toggle
        string fullscreenText = isFullscreen ? "Tam Ekran: Açık" : "Tam Ekran: Kapalı";
        bool newFullscreen = GUI.Toggle(new Rect(contentX, curY, contentWidth, 28f), isFullscreen, "  " + fullscreenText, toggleStyle);
        if (newFullscreen != isFullscreen)
        {
            isFullscreen = newFullscreen;
            Screen.fullScreen = isFullscreen;
            PlayerPrefs.SetInt(PrefFullscreen, isFullscreen ? 1 : 0);
            PlayerPrefs.Save();
        }
        curY += 54f;

        // Geri Dön Butonu
        float btnWidth = 220f;
        float btnHeight = 42f;
        float btnX = panelX + (panelWidth - btnWidth) / 2f;

        GUI.backgroundColor = new Color(0.22f, 0.24f, 0.32f, 0.95f);
        if (GUI.Button(new Rect(btnX, curY, btnWidth, btnHeight), "Geri Dön", buttonStyle))
        {
            CloseSettings();
        }
    }

    GUIStyle CreatePanelStyle()
    {
        GUIStyle style = new GUIStyle(GUI.skin.box);
        style.normal.textColor = Color.white;
        return style;
    }

    GUIStyle CreateTitleStyle()
    {
        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = 22;
        style.fontStyle = FontStyle.Bold;
        style.alignment = TextAnchor.MiddleCenter;
        style.normal.textColor = new Color(0.96f, 0.92f, 0.8f, 1f);
        return style;
    }

    GUIStyle CreateLabelStyle()
    {
        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = 15;
        style.fontStyle = FontStyle.Bold;
        style.alignment = TextAnchor.MiddleLeft;
        style.normal.textColor = Color.white;
        return style;
    }

    GUIStyle CreateButtonStyle()
    {
        GUIStyle style = new GUIStyle(GUI.skin.button);
        style.fontSize = 16;
        style.fontStyle = FontStyle.Bold;
        style.alignment = TextAnchor.MiddleCenter;
        style.normal.textColor = Color.white;
        style.hover.textColor = new Color(1f, 0.9f, 0.55f, 1f);
        return style;
    }

    GUIStyle CreateToggleStyle()
    {
        GUIStyle style = new GUIStyle(GUI.skin.toggle);
        style.fontSize = 15;
        style.fontStyle = FontStyle.Bold;
        style.alignment = TextAnchor.MiddleLeft;
        style.normal.textColor = Color.white;
        style.onNormal.textColor = new Color(0.75f, 0.95f, 0.75f, 1f);
        style.hover.textColor = new Color(1f, 0.9f, 0.55f, 1f);
        style.onHover.textColor = new Color(0.85f, 1f, 0.85f, 1f);
        return style;
    }
}
