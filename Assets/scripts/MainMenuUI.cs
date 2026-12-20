using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuUI : MonoBehaviour
{
    public Button loadButton;
    public Text saveInfoText;

    private CanvasGroup confirmScreen;
    private bool isConfirmingNewGame = false;

    void Awake()
    {
        BuildConfirmScreen();
        RefreshSaveInfo();
    }

    void Update()
    {
        if (isConfirmingNewGame && Input.GetKeyDown(KeyCode.Escape))
        {
            isConfirmingNewGame = false;
        }

        CozyMenuTheme.UpdateScreen(confirmScreen, isConfirmingNewGame);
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
            SetSaveInfo("");
    }

    void SetSaveInfo(string message)
    {
        if (saveInfoText != null) saveInfoText.text = message;
    }

    void BuildConfirmScreen()
    {
        confirmScreen = CozyMenuTheme.CreateScreen(null, "NewGameConfirmScreen", 140);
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
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ResetGame();
        }
        else
        {
            SceneDoor.lastUsedDoorID = "";
            NPCDialogue.isDialogueActive = false;
            PauseMenuManager.isPaused = false;
            Time.timeScale = 1f;
        }

        SceneManager.LoadScene("IntroScene");
    }

    public void ContinueGame()
    {
        if (!SaveSystem.HasSaveFile())
        {
            RefreshSaveInfo();
        }
        else if (!SaveSystem.LoadGame())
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
