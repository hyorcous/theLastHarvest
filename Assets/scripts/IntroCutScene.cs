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
        if (subtitleText != null) subtitleText.font = TMP_FontAsset.CreateFontAsset(CozyMenuTheme.Font);
        CreateControlsHint();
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

    // Sağ üst köşede kontrol ipucu
    void CreateControlsHint()
    {
        if (panelImage == null) return;

        GameObject hintObj = new GameObject("ControlsHint", typeof(RectTransform));
        RectTransform hintRect = (RectTransform)hintObj.transform;
        hintRect.SetParent(panelImage.canvas.transform, false);
        hintRect.anchorMin = Vector2.one;
        hintRect.anchorMax = Vector2.one;
        hintRect.pivot = Vector2.one;
        hintRect.anchoredPosition = new Vector2(-24f, -24f);

        Image background = hintObj.AddComponent<Image>();
        background.color = new Color(0f, 0f, 0f, 0.55f);
        background.raycastTarget = false;

        GameObject textObj = new GameObject("Text", typeof(RectTransform));
        RectTransform textRect = (RectTransform)textObj.transform;
        textRect.SetParent(hintRect, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI hintText = textObj.AddComponent<TextMeshProUGUI>();
        if (subtitleText != null) hintText.font = subtitleText.font;
        hintText.fontSize = 22f;
        hintText.alignment = TextAlignmentOptions.Center;
        hintText.textWrappingMode = TextWrappingModes.NoWrap;
        hintText.color = new Color(1f, 1f, 1f, 0.9f);
        hintText.raycastTarget = false;
        hintText.text = "[Boşluk / Sol Tık] Devam et     [Esc] Geç";

        hintRect.sizeDelta = hintText.GetPreferredValues(hintText.text) + new Vector2(32f, 16f);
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

            // Altyazısı olmayan karelerde boş yazı kutusunu gizle
            Transform subtitleBox = subtitleText.transform.parent;
            if (subtitleBox != null && subtitleBox != transform)
                subtitleBox.gameObject.SetActive(!string.IsNullOrWhiteSpace(subtitleText.text));
        }
    }
}