using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuUI : MonoBehaviour
{
    public GameObject storyboardPanel;
    private bool isShowingStoryboard = false;

    void Start()
    {
        if (storyboardPanel != null)
            storyboardPanel.SetActive(false);
    }

    void Update()
    {
        if (isShowingStoryboard && (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)))
        {
            StartFarmScene();
        }
    }

    public void OnNewGameClicked()
    {
        NPCDialogue.hasIntroPlayed = false;

        if (storyboardPanel != null)
        {
            storyboardPanel.SetActive(true);
            isShowingStoryboard = true;
        }
        else
        {
            StartFarmScene();
        }
    }

    public void StartFarmScene()
    {
        SceneManager.LoadScene("FarmScene");
    }

    public void OnLoadClicked()
    {
        Debug.Log("Kayıtlı oyun yükleniyor... (Yakında)");
    }

    public void OnSettingsClicked()
    {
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
}