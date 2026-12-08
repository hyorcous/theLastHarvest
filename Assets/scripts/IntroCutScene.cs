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
    public string[] subtitles; // Her kareye denk gelen alt yazý

    public string nextSceneName = "FarmScene";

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
            SceneManager.LoadScene(nextSceneName);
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
            SceneManager.LoadScene(nextSceneName);
        }
    }

    void ShowPanel(int index)
    {
        if (panelImage != null && index < storyPanels.Length)
        {
            panelImage.sprite = storyPanels[index];
        }

        if (subtitleText != null)
        {
            // Eðer bu kare için alt yazý girildiyse göster, girilmediyse boþ býrak
            if (index < subtitles.Length)
                subtitleText.text = subtitles[index];
            else
                subtitleText.text = "";
        }
    }
}