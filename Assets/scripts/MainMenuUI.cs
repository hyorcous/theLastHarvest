using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuUI : MonoBehaviour
{
    public const string IntroSceneName = "IntroScene";
    public const string FallbackGameplaySceneName = "IslandScene";

    public Button loadButton;
    public Text saveInfoText;

    private CanvasGroup confirmScreen;
    private bool isConfirmingNewGame = false;

    void Awake()
    {
        ResetMenuRuntimeState();
        EnsureMenuEventSystem();
        BuildConfirmScreen();
        RefreshSaveInfo();
    }

    void Start()
    {
        ResetMenuRuntimeState();
        EnsureMenuEventSystem();
        RefreshSaveInfo();
    }

    void ResetMenuRuntimeState()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        PauseMenuManager.isPaused = false;
        NPCDialogue.isDialogueActive = false;
        PlayerToolController.isInventoryOpen = false;
        QuestJournalUI.ShowJournal = false;
        NoticeBoardUI.ForceCloseSilent();
        EndingManager.isEndingActive = false;
        FlowerBloomCinematic.isCinematicActive = false;
        SceneDoor.lastUsedDoorID = "";

        if (!SceneFader.IsFading)
        {
            SceneFader.ForceClear();
        }
    }

    void EnsureMenuEventSystem()
    {
        EventSystem[] systems = FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        EventSystem primary = null;

        if (systems != null)
        {
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] != null && systems[i].gameObject.activeInHierarchy && systems[i].enabled)
                {
                    primary = systems[i];
                    break;
                }
            }

            if (primary == null && systems.Length > 0)
            {
                primary = systems[0];
            }
        }

        if (primary == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            primary = esObj.AddComponent<EventSystem>();
        }
        else
        {
            if (!primary.gameObject.activeSelf) primary.gameObject.SetActive(true);
            primary.enabled = true;
        }

        BaseInputModule existingModule = primary.GetComponent<BaseInputModule>();
        if (existingModule == null)
        {
            primary.gameObject.AddComponent<StandaloneInputModule>();
        }
        else if (!existingModule.enabled)
        {
            existingModule.enabled = true;
        }

        if (systems != null)
        {
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] != null && systems[i] != primary)
                {
                    systems[i].gameObject.SetActive(false);
                }
            }
        }
    }

    void Update()
    {
        if (isConfirmingNewGame && Input.GetKeyDown(KeyCode.Escape))
        {
            isConfirmingNewGame = false;
        }

        if (confirmScreen != null)
        {
            CozyMenuTheme.UpdateScreen(confirmScreen, isConfirmingNewGame);
        }
    }

    void RefreshSaveInfo()
    {
        bool hasSave = SaveSystem.HasSaveFile();
        if (loadButton != null) loadButton.interactable = hasSave;

        if (!hasSave)
            SetSaveInfo("Henüz kayıt yok");
        else if (SaveSystem.TryGetSaveSummary(out string summary) && !string.IsNullOrEmpty(summary))
            SetSaveInfo($"Son kayıt: {summary}");
        else
            SetSaveInfo("Kayıtlı oyun hazır");
    }

    void SetSaveInfo(string message)
    {
        if (saveInfoText != null) saveInfoText.text = message;
    }

    void BuildConfirmScreen()
    {
        confirmScreen = CozyMenuTheme.CreateScreen(null, "NewGameConfirmScreen", 140);
        confirmScreen.interactable = false;
        confirmScreen.blocksRaycasts = false;
        RectTransform panel = CozyMenuTheme.CreatePanel(confirmScreen.transform, "YENİ OYUN", 680f, 350f);

        Text message = CozyMenuTheme.CreateText(
            panel,
            "Yeni oyunda mevcut kaydının üzerine yazılacak.\nEmin misin?",
            24,
            TextAnchor.MiddleCenter,
            CozyMenuTheme.TextColor
        );
        CozyMenuTheme.Place(message.rectTransform, 0f, 112f, 600f, 90f);

        Button yes = CozyMenuTheme.CreateButton(panel, "Evet", 72f, StartNewGame);
        CozyMenuTheme.Place((RectTransform)yes.transform, -145f, 238f, 260f, 72f);

        Button no = CozyMenuTheme.CreateButton(panel, "Vazgeç", 72f, () => isConfirmingNewGame = false);
        CozyMenuTheme.Place((RectTransform)no.transform, 145f, 238f, 260f, 72f);
    }

    public void StartNewGame()
    {
        isConfirmingNewGame = false;

        SaveSystem.DeleteSave();

        if (GameManager.Instance != null)
        {
            GameManager.Instance.ResetGame();
        }

        ResetMenuRuntimeState();

        string targetScene = Application.CanStreamedLevelBeLoaded(IntroSceneName)
            ? IntroSceneName
            : FallbackGameplaySceneName;

        if (!Application.CanStreamedLevelBeLoaded(targetScene))
        {
            Debug.LogError($"[MainMenuUI] '{IntroSceneName}' veya '{FallbackGameplaySceneName}' sahnesi Build Settings listesinde bulunamadı!");
            SetSaveInfo("Hata: IntroScene / IslandScene Build Settings'te yok.");
            return;
        }

        SceneFader.FadeAndLoadScene(targetScene);
    }

    public void ContinueGame()
    {
        isConfirmingNewGame = false;

        if (!SaveSystem.HasSaveFile())
        {
            RefreshSaveInfo();
            SetSaveInfo("Kayıtlı oyun bulunamadı.");
            return;
        }

        if (!SaveSystem.LoadGame())
        {
            SetSaveInfo("Kayıt açılamadı.");
        }
    }

    public void OnNewGameClicked()
    {
        if (SaveSystem.HasSaveFile())
        {
            isConfirmingNewGame = true;
            return;
        }

        StartNewGame();
    }

    public void OnLoadClicked()
    {
        ContinueGame();
    }

    public void OnSettingsClicked()
    {
        PauseMenuManager.EnsureInstance().OpenSettingsFromMainMenu();
    }

    public void OnQuitClicked()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
