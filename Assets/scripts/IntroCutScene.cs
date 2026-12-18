using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro; // TextMeshPro için gerekli

public class IntroCutscene : MonoBehaviour
{
    public Image panelImage;
    public TextMeshProUGUI subtitleText;

    public Sprite[] storyPanels;
    [TextArea(2, 4)]
    public string[] subtitles; // Her kareye denk gelen alt yazı

    public string nextSceneName = "IslandScene";

    private int currentIndex = 0;

    void Start()
    {
        ShowPanel(0);
    }

    void Update()
    {
        if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space))
        {
            NextPanel();
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            LoadNextScene();
        }
    }

    void NextPanel()
    {
        currentIndex++;

        if (currentIndex < storyPanels.Length)
        {
            ShowPanel(currentIndex);
        }
        else
        {
            LoadNextScene();
        }
    }

    void LoadNextScene()
    {
        // IslandScene Build Settings'te varsa birincil hedef olarak onu yükle; yoksa eski nextSceneName (FarmScene) yedek kalır
        if ((string.IsNullOrEmpty(nextSceneName) || nextSceneName == "FarmScene") &&
            Application.CanStreamedLevelBeLoaded("IslandScene"))
        {
            SceneManager.LoadScene("IslandScene");
            return;
        }

        if (!string.IsNullOrEmpty(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            SceneManager.LoadScene(nextSceneName);
            return;
        }

        SceneManager.LoadScene("FarmScene");
    }

    void ShowPanel(int index)
    {
        if (panelImage != null && index < storyPanels.Length)
        {
            panelImage.sprite = storyPanels[index];
        }

        if (subtitleText != null)
        {
            // Eğer bu kare için alt yazı girildiyse göster, girilmediyse boş bırak
            if (index < subtitles.Length)
                subtitleText.text = subtitles[index];
            else
                subtitleText.text = "";
        }
    }
}