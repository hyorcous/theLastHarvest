using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuUI : MonoBehaviour
{
    private string infoMessage = "";
    private float infoTimer = 0f;
    private bool isConfirmingNewGame = false;
    private GraphicRaycaster menuRaycaster;

    void Awake()
    {
        menuRaycaster = GetComponentInParent<GraphicRaycaster>();
    }

    void Update()
    {
        if (isConfirmingNewGame && Input.GetKeyDown(KeyCode.Escape))
        {
            isConfirmingNewGame = false;
        }

        UpdateMenuInputLock();

        if (infoTimer > 0f)
        {
            infoTimer -= Time.unscaledDeltaTime;
            if (infoTimer <= 0f)
            {
                infoTimer = 0f;
                infoMessage = "";
            }
        }
    }

    // Panel açıkken arkadaki menü butonları fare veya klavyeyle tetiklenmesin
    void UpdateMenuInputLock()
    {
        bool panelOpen = isConfirmingNewGame || PauseMenuManager.IsMenuSettingsOpen;

        if (menuRaycaster != null && menuRaycaster.enabled == panelOpen)
            menuRaycaster.enabled = !panelOpen;

        if (panelOpen && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            EventSystem.current.SetSelectedGameObject(null);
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
        if (SaveSystem.HasSaveFile())
        {
            SaveSystem.LoadGame();
        }
        else
        {
            infoMessage = "Kayıtlı oyun bulunamadı.";
            infoTimer = 2f;
            Debug.Log("[MainMenuUI] Kayıtlı oyun bulunamadı.");
        }
    }

    public void OnNewGameClicked()
    {
        if (SaveSystem.HasSaveFile())
        {
            isConfirmingNewGame = true;
            UpdateMenuInputLock();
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
        UpdateMenuInputLock();
    }

    public void OnQuitClicked()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void DrawNewGameConfirm()
    {
        Color prevColor = GUI.color;
        Color prevBg = GUI.backgroundColor;

        GUI.color = new Color(0f, 0f, 0f, 0.58f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        float panelWidth = 440f;
        float panelHeight = 200f;
        float panelX = (Screen.width - panelWidth) / 2f;
        float panelY = (Screen.height - panelHeight) / 2f;

        GUIStyle textStyle = new GUIStyle(GUI.skin.label);
        textStyle.fontSize = 17;
        textStyle.fontStyle = FontStyle.Bold;
        textStyle.wordWrap = true;
        textStyle.alignment = TextAnchor.MiddleCenter;
        textStyle.normal.textColor = new Color(0.96f, 0.92f, 0.8f, 1f);

        GUIStyle buttonStyle = new GUIStyle(GUI.skin.button);
        buttonStyle.fontSize = 16;
        buttonStyle.fontStyle = FontStyle.Bold;
        buttonStyle.normal.textColor = Color.white;

        GUI.backgroundColor = new Color(0.08f, 0.08f, 0.12f, 0.95f);
        GUI.Box(new Rect(panelX, panelY, panelWidth, panelHeight), "");
        GUI.Label(
            new Rect(panelX + 24f, panelY + 18f, panelWidth - 48f, 90f),
            "Yeni oyunda mevcut kaydının üzerine yazılacak.\nEmin misin?",
            textStyle
        );

        float btnWidth = 180f;
        float btnY = panelY + panelHeight - 64f;

        GUI.backgroundColor = new Color(0.38f, 0.16f, 0.16f, 0.95f);
        bool confirmed = GUI.Button(new Rect(panelX + 28f, btnY, btnWidth, 42f), "Evet", buttonStyle);

        GUI.backgroundColor = new Color(0.22f, 0.24f, 0.32f, 0.95f);
        bool cancelled = GUI.Button(new Rect(panelX + panelWidth - btnWidth - 28f, btnY, btnWidth, 42f), "Vazgeç", buttonStyle);

        GUI.color = prevColor;
        GUI.backgroundColor = prevBg;

        if (confirmed || cancelled) isConfirmingNewGame = false;
        if (confirmed) StartNewGame();
    }

    void OnGUI()
    {
        if (isConfirmingNewGame)
        {
            DrawNewGameConfirm();
            return;
        }

        if (infoTimer <= 0f || string.IsNullOrEmpty(infoMessage)) return;

        GUIStyle msgStyle = new GUIStyle(GUI.skin.box);
        msgStyle.fontSize = 16;
        msgStyle.fontStyle = FontStyle.Bold;
        msgStyle.alignment = TextAnchor.MiddleCenter;
        msgStyle.normal.textColor = new Color(1f, 0.85f, 0.45f, 1f);

        Color prevBg = GUI.backgroundColor;
        GUI.backgroundColor = new Color(0.08f, 0.08f, 0.12f, 0.92f);
        GUI.Box(new Rect((Screen.width - 340f) / 2f, Screen.height - 90f, 340f, 40f), infoMessage, msgStyle);
        GUI.backgroundColor = prevBg;
    }
}
