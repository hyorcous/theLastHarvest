using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuUI : MonoBehaviour
{
    private string infoMessage = "";
    private float infoTimer = 0f;

    void Update()
    {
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
        StartNewGame();
    }

    public void OnLoadClicked()
    {
        ContinueGame();
    }

    public void OnSettingsClicked()
    {
        // Ayarlar paneli eklendiğinde burada açılacak
        Debug.Log("Ayarlar açılıyor... (Yakında)");
    }

    public void OnQuitClicked()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OnGUI()
    {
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
