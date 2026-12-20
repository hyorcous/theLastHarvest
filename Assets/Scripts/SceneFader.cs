using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneFader : MonoBehaviour
{
    public static SceneFader Instance { get; private set; }
    public static bool IsFading => Instance != null && Instance.isFading;

    private static readonly Color FadeColor = new Color(0.04f, 0.035f, 0.03f, 1f);

    private GameObject fadePanelObj;
    private Image fadeImage;
    private CanvasGroup fadeCanvasGroup;
    private bool isFading = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
    }

    public static SceneFader EnsureInstance()
    {
        if (Instance != null) return Instance;

        SceneFader existing = FindAnyObjectByType<SceneFader>();
        if (existing != null)
        {
            Instance = existing;
            if (existing.transform.parent != null) existing.transform.SetParent(null);
            DontDestroyOnLoad(existing.gameObject);
            return Instance;
        }

        GameObject host = new GameObject("SceneFader");
        Instance = host.AddComponent<SceneFader>();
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

        BuildOverlayCanvas();
        SetClearInactive();
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    void BuildOverlayCanvas()
    {
        if (fadePanelObj != null) return;

        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 250;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        fadePanelObj = new GameObject("FadeOverlayPanel");
        fadePanelObj.transform.SetParent(transform, false);

        RectTransform rect = fadePanelObj.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        fadeImage = fadePanelObj.AddComponent<Image>();
        fadeImage.color = FadeColor;
        fadeImage.raycastTarget = false;

        fadeCanvasGroup = fadePanelObj.AddComponent<CanvasGroup>();
        fadeCanvasGroup.alpha = 0f;
        fadeCanvasGroup.interactable = false;
        fadeCanvasGroup.blocksRaycasts = false;
    }

    void SetClearInactive()
    {
        if (fadeCanvasGroup != null)
        {
            fadeCanvasGroup.alpha = 0f;
            fadeCanvasGroup.interactable = false;
            fadeCanvasGroup.blocksRaycasts = false;
        }

        if (fadeImage != null)
        {
            fadeImage.raycastTarget = false;
        }

        if (fadePanelObj != null && fadePanelObj.activeSelf)
        {
            fadePanelObj.SetActive(false);
        }
    }

    public static void ForceClear()
    {
        if (Instance != null && !Instance.isFading)
        {
            Instance.SetClearInactive();
        }
    }

    public static void FadeAndLoadScene(string sceneName, float fadeOut = 0.3f, float fadeIn = 0.35f)
    {
        if (string.IsNullOrEmpty(sceneName)) return;

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"[SceneFader] '{sceneName}' sahnesi Build Settings'te bulunamadı, geçiş iptal edildi.");
            return;
        }

        SceneFader fader = EnsureInstance();
        if (fader.isFading) return;

        fader.StartCoroutine(fader.FadeAndLoadRoutine(sceneName, fadeOut, fadeIn));
    }

    IEnumerator FadeAndLoadRoutine(string sceneName, float fadeOut, float fadeIn)
    {
        if (isFading) yield break;
        isFading = true;

        try
        {
            BuildOverlayCanvas();

            if (CozyHUDManager.Instance != null)
            {
                CozyHUDManager.Instance.ForceHideInteractionPrompt();
            }

            if (CozyDialogueUI.Instance != null)
            {
                CozyDialogueUI.Instance.ForceClose();
            }

            fadePanelObj.SetActive(true);
            fadeImage.raycastTarget = true;
            fadeCanvasGroup.blocksRaycasts = true;
            fadeCanvasGroup.interactable = false;

            // 1. Yumuşak kararma (Fade Out)
            float safeFadeOut = Mathf.Max(0.05f, fadeOut);
            float elapsed = 0f;
            while (elapsed < safeFadeOut)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / safeFadeOut);
                fadeCanvasGroup.alpha = t * t * (3f - 2f * t);
                yield return null;
            }
            fadeCanvasGroup.alpha = 1f;

            // 2. Sahneyi yükle
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(sceneName);
            if (loadOp != null)
            {
                while (!loadOp.isDone)
                {
                    yield return null;
                }
            }
            else
            {
                SceneManager.LoadScene(sceneName);
            }

            // Yeni sahnedeki Start() ve kapı ışınlaması + kamera oturtması için 1 kare bekle
            yield return null;

            // 3. Yumuşak aydınlanma (Fade In)
            float safeFadeIn = Mathf.Max(0.05f, fadeIn);
            elapsed = 0f;
            while (elapsed < safeFadeIn)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / safeFadeIn);
                fadeCanvasGroup.alpha = 1f - (t * t * (3f - 2f * t));
                yield return null;
            }
        }
        finally
        {
            SetClearInactive();
            isFading = false;
        }
    }
}
