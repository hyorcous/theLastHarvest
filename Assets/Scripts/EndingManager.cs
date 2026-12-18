using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class EndingManager : MonoBehaviour
{
    public static EndingManager Instance { get; private set; }
    public static bool isEndingActive = false;

    [Header("Sahne Ayarı")]
    public string mainMenuSceneName = "MainMenu";

    [Header("1. Aşama — Kapanış Metinleri")]
    [TextArea(2, 4)]
    public string[] endingLines = new string[]
    {
        "Kıtlık bitti. Kasaba yeniden nefes alıyor.\nÖlüm, ilk kez bir şeyleri almak yerine yaşatmanın tadını çıkardı.",
        "Bir zamanlar yalnızca sessizliği ve sonu getiren eller, bu kez toprağa yeniden can verdi.",
        "Fırından yükselen sıcak ekmek kokusu, iyileşen bir çocuğun gülüşü ve açan ilk çiçekler...",
        "Ada, uzun yıllar sonra ilk kez huzurla yarına uyanıyor."
    };

    [Header("2. Aşama — Jenerik")]
    public string gameTitle = "THE LAST HARVEST";
    [TextArea(2, 4)]
    public string[] creditLines = new string[]
    {
        "OYUN TASARIMI\nThe Last Harvest Ekibi",
        "HİKÂYE & DİYALOG\nThe Last Harvest Ekibi",
        "PROGRAMLAMA & SİSTEMLER\nThe Last Harvest Ekibi",
        "3D MODELLEME & GÖRSEL SANAT\nThe Last Harvest Ekibi",
        "SES TASARIMI & MÜZİK\nThe Last Harvest Ekibi",
        "TEŞEKKÜRLER\nOynadığınız için teşekkür ederiz."
    };

    [Header("Zamanlama Ayarları")]
    public float fadeToBlackDuration = 1.4f;
    public float lineFadeDuration = 0.7f;
    public float lineHoldDuration = 3.2f;
    public float creditsScrollSpeed = 80f;
    public float creditsFastMultiplier = 3.5f;

    private static readonly Color BackdropColor = new Color(0.042f, 0.036f, 0.032f, 1f);
    private static readonly Color TitleGoldColor = new Color(0.98f, 0.86f, 0.54f, 1f);
    private static readonly Color TextIvoryColor = new Color(0.96f, 0.94f, 0.90f, 1f);
    private static readonly Color HintColor = new Color(0.76f, 0.73f, 0.67f, 0.85f);
    private static readonly Color ButtonBgColor = new Color(0.16f, 0.14f, 0.12f, 0.92f);
    private static readonly Color ButtonBorderColor = new Color(0.95f, 0.86f, 0.65f, 0.55f);

    private GameObject endingRoot;
    private CanvasGroup rootCanvasGroup;
    private CanvasGroup backdropGroup;

    private GameObject closingLinesContainer;
    private Text closingLineText;
    private CanvasGroup closingLineGroup;
    private Text skipHintText;

    private GameObject creditsContainer;
    private RectTransform creditsScrollRect;
    private Text creditsContentText;
    private CanvasGroup creditsGroup;

    private GameObject returnButtonObj;
    private CanvasGroup returnButtonGroup;

    private Coroutine activeEndingCoroutine;
    private bool isReturningToMenu = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
        isEndingActive = false;
    }

    public static EndingManager EnsureInstance()
    {
        if (Instance != null) return Instance;

        EndingManager existing = FindAnyObjectByType<EndingManager>();
        if (existing != null)
        {
            Instance = existing;
            if (existing.transform.parent != null) existing.transform.SetParent(null);
            DontDestroyOnLoad(existing.gameObject);
            return Instance;
        }

        GameObject host = new GameObject("EndingManager");
        Instance = host.AddComponent<EndingManager>();
        DontDestroyOnLoad(host);
        return Instance;
    }

    public static void TriggerEnding()
    {
        if (isEndingActive) return;
        EnsureInstance().StartEndingSequence();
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

        BuildEndingCanvas();
        HideAllInactive();

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this)
        {
            isEndingActive = false;
            Instance = null;
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (isReturningToMenu || scene.name == mainMenuSceneName)
        {
            StopSequenceInternal();
            HideAllInactive();
            isReturningToMenu = false;
            isEndingActive = false;
        }
    }

    public void StartEndingSequence()
    {
        if (isEndingActive) return;

        isEndingActive = true;
        isReturningToMenu = false;

        BuildEndingCanvas();
        EnsureEventSystemExists();

        Time.timeScale = 1f;
        PauseMenuManager.isPaused = false;
        PlayerToolController.isInventoryOpen = false;
        NPCDialogue.isDialogueActive = false;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        if (CozyHUDManager.Instance != null)
        {
            CozyHUDManager.Instance.ForceHideInteractionPrompt();
        }

        if (CozyDialogueUI.Instance != null)
        {
            CozyDialogueUI.Instance.ForceClose();
        }

        CarnivalManager.HideAllCelebrationScreens();

        activeEndingCoroutine = StartCoroutine(EndingFlowRoutine());
    }

    IEnumerator EndingFlowRoutine()
    {
        endingRoot.SetActive(true);
        rootCanvasGroup.alpha = 1f;
        rootCanvasGroup.interactable = true;
        rootCanvasGroup.blocksRaycasts = true;

        backdropGroup.alpha = 0f;
        closingLinesContainer.SetActive(true);
        closingLineGroup.alpha = 0f;
        creditsContainer.SetActive(false);
        creditsGroup.alpha = 0f;
        returnButtonObj.SetActive(false);
        returnButtonGroup.alpha = 0f;
        returnButtonGroup.interactable = false;
        returnButtonGroup.blocksRaycasts = false;

        // 1. Ekranı sıcak koyu siyaha karart
        float safeFadeIn = Mathf.Max(0.2f, fadeToBlackDuration);
        float elapsed = 0f;
        while (elapsed < safeFadeIn)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeFadeIn);
            backdropGroup.alpha = t * t * (3f - 2f * t);
            yield return null;
        }
        backdropGroup.alpha = 1f;

        yield return WaitUnscaled(0.35f);

        // 2. Kapanış Metinleri (Fade-In / Hold / Fade-Out, Space veya Sol Tık ile geçilebilir)
        if (endingLines != null && endingLines.Length > 0)
        {
            if (skipHintText != null)
            {
                skipHintText.text = "[Boşluk / Sol Tık] İlerle";
                skipHintText.gameObject.SetActive(true);
            }

            float safeLineFade = Mathf.Max(0.15f, lineFadeDuration);
            float safeLineHold = Mathf.Max(0.5f, lineHoldDuration);

            for (int i = 0; i < endingLines.Length; i++)
            {
                if (isReturningToMenu) yield break;

                string line = endingLines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;

                closingLineText.text = line;
                closingLineGroup.alpha = 0f;

                bool skipped = false;

                // Fade In
                elapsed = 0f;
                while (elapsed < safeLineFade)
                {
                    if (PressedAdvance()) { skipped = true; break; }
                    elapsed += Time.unscaledDeltaTime;
                    closingLineGroup.alpha = Mathf.Clamp01(elapsed / safeLineFade);
                    yield return null;
                }
                closingLineGroup.alpha = 1f;

                // Hold (eğer fade-in sırasında geçilmediyse)
                if (!skipped)
                {
                    elapsed = 0f;
                    while (elapsed < safeLineHold)
                    {
                        if (PressedAdvance()) break;
                        elapsed += Time.unscaledDeltaTime;
                        yield return null;
                    }
                }

                // Fade Out
                elapsed = 0f;
                float outDuration = skipped ? 0.2f : safeLineFade;
                float startAlpha = closingLineGroup.alpha;
                while (elapsed < outDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    closingLineGroup.alpha = Mathf.Lerp(startAlpha, 0f, Mathf.Clamp01(elapsed / outDuration));
                    yield return null;
                }
                closingLineGroup.alpha = 0f;

                yield return WaitUnscaled(0.25f);
            }
        }

        closingLinesContainer.SetActive(false);

        if (isReturningToMenu) yield break;

        // 3. Jenerik Akışı (THE LAST HARVEST + Credit Lines yukarı kayar)
        PrepareCreditsContent();
        creditsContainer.SetActive(true);
        creditsGroup.alpha = 1f;

        if (skipHintText != null)
        {
            skipHintText.text = "[Boşluk Basılı Tut] Hızlandır";
            skipHintText.gameObject.SetActive(true);
        }

        // Sağ altta "Ana Menüye Dön" butonunu yumuşakça göster
        returnButtonObj.SetActive(true);
        returnButtonGroup.alpha = 0f;
        returnButtonGroup.interactable = true;
        returnButtonGroup.blocksRaycasts = true;

        float viewportHeight = 1080f;
        Canvas.ForceUpdateCanvases();
        float contentHeight = Mathf.Max(900f, LayoutUtility.GetPreferredHeight(creditsScrollRect));
        creditsScrollRect.sizeDelta = new Vector2(1280f, contentHeight);

        float startY = -viewportHeight * 0.55f;
        float endY = contentHeight + viewportHeight * 0.65f;
        float currentY = startY;
        creditsScrollRect.anchoredPosition = new Vector2(0f, currentY);

        float buttonFadeElapsed = 0f;
        while (currentY < endY)
        {
            if (isReturningToMenu) yield break;

            if (buttonFadeElapsed < 1.2f)
            {
                buttonFadeElapsed += Time.unscaledDeltaTime;
                returnButtonGroup.alpha = Mathf.Clamp01(buttonFadeElapsed / 1.2f);
            }

            float speedMult = Input.GetKey(KeyCode.Space) ? Mathf.Max(1f, creditsFastMultiplier) : 1f;
            currentY += Time.unscaledDeltaTime * Mathf.Max(20f, creditsScrollSpeed) * speedMult;
            creditsScrollRect.anchoredPosition = new Vector2(0f, currentY);
            yield return null;
        }

        yield return WaitUnscaled(0.8f);

        // 4. Jenerik bitiminde Ana Menüye temiz dönüş
        ReturnToMainMenu();
    }

    public void ReturnToMainMenu()
    {
        if (isReturningToMenu) return;
        isReturningToMenu = true;

        StopSequenceInternal();

        // Tüm static kilitleri ve oyun durumunu temizle
        Time.timeScale = 1f;
        isEndingActive = false;
        NPCDialogue.isDialogueActive = false;
        PauseMenuManager.isPaused = false;
        PlayerToolController.isInventoryOpen = false;
        FlowerBloomCinematic.isCinematicActive = false;

        if (CozyDialogueUI.Instance != null)
        {
            CozyDialogueUI.Instance.ForceClose();
        }

        if (CozyHUDManager.Instance != null)
        {
            CozyHUDManager.Instance.ForceHideInteractionPrompt();
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.ResetGame();
        }

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        string targetMenu = string.IsNullOrEmpty(mainMenuSceneName) ? "MainMenu" : mainMenuSceneName;
        SceneFader.FadeAndLoadScene(targetMenu, 0.45f, 0.45f);
    }

    void StopSequenceInternal()
    {
        if (activeEndingCoroutine != null)
        {
            StopCoroutine(activeEndingCoroutine);
            activeEndingCoroutine = null;
        }
    }

    void HideAllInactive()
    {
        if (rootCanvasGroup != null)
        {
            rootCanvasGroup.alpha = 0f;
            rootCanvasGroup.interactable = false;
            rootCanvasGroup.blocksRaycasts = false;
        }

        if (endingRoot != null && endingRoot.activeSelf)
        {
            endingRoot.SetActive(false);
        }
    }

    void PrepareCreditsContent()
    {
        StringBuilder sb = new StringBuilder();
        string title = string.IsNullOrWhiteSpace(gameTitle) ? "THE LAST HARVEST" : gameTitle;
        sb.AppendLine($"<size=58><color=#FAD88A><b>{title}</b></color></size>");
        sb.AppendLine("<size=22><color=#8F8473>────────────────────────</color></size>");
        sb.AppendLine();
        sb.AppendLine();

        if (creditLines != null)
        {
            for (int i = 0; i < creditLines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(creditLines[i])) continue;

                string[] parts = creditLines[i].Split('\n');
                if (parts.Length >= 2)
                {
                    sb.AppendLine($"<size=20><color=#D8BC84><b>{parts[0].Trim()}</b></color></size>");
                    for (int p = 1; p < parts.Length; p++)
                    {
                        sb.AppendLine($"<size=30><color=#F5F0E6>{parts[p].Trim()}</color></size>");
                    }
                }
                else
                {
                    sb.AppendLine($"<size=28><color=#F5F0E6>{creditLines[i].Trim()}</color></size>");
                }

                sb.AppendLine();
                sb.AppendLine();
            }
        }

        creditsContentText.text = sb.ToString();
    }

    static bool PressedAdvance()
    {
        return Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0);
    }

    static IEnumerator WaitUnscaled(float seconds)
    {
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    void BuildEndingCanvas()
    {
        if (endingRoot != null) return;

        Font font = GetDefaultFont();

        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        gameObject.AddComponent<GraphicRaycaster>();

        endingRoot = new GameObject("EndingOverlayRoot");
        endingRoot.transform.SetParent(transform, false);
        RectTransform rootRect = endingRoot.AddComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        rootCanvasGroup = endingRoot.AddComponent<CanvasGroup>();
        rootCanvasGroup.alpha = 0f;
        rootCanvasGroup.interactable = false;
        rootCanvasGroup.blocksRaycasts = false;

        // Koyu sıcak siyah arka plan
        GameObject backdropObj = new GameObject("EndingBackdrop");
        backdropObj.transform.SetParent(endingRoot.transform, false);
        RectTransform backdropRect = backdropObj.AddComponent<RectTransform>();
        backdropRect.anchorMin = Vector2.zero;
        backdropRect.anchorMax = Vector2.one;
        backdropRect.offsetMin = Vector2.zero;
        backdropRect.offsetMax = Vector2.zero;

        Image backdropImg = backdropObj.AddComponent<Image>();
        backdropImg.color = BackdropColor;
        backdropImg.raycastTarget = true;

        backdropGroup = backdropObj.AddComponent<CanvasGroup>();
        backdropGroup.alpha = 0f;

        // 1. Aşama: Kapanış Metinleri
        closingLinesContainer = new GameObject("ClosingLinesContainer");
        closingLinesContainer.transform.SetParent(endingRoot.transform, false);
        RectTransform closingRect = closingLinesContainer.AddComponent<RectTransform>();
        closingRect.anchorMin = Vector2.zero;
        closingRect.anchorMax = Vector2.one;
        closingRect.offsetMin = new Vector2(220f, 180f);
        closingRect.offsetMax = new Vector2(-220f, -180f);

        closingLineGroup = closingLinesContainer.AddComponent<CanvasGroup>();
        closingLineGroup.alpha = 0f;
        closingLineGroup.interactable = false;
        closingLineGroup.blocksRaycasts = false;

        closingLineText = closingLinesContainer.AddComponent<Text>();
        closingLineText.font = font;
        closingLineText.fontSize = 36;
        closingLineText.lineSpacing = 1.3f;
        closingLineText.fontStyle = FontStyle.Italic;
        closingLineText.alignment = TextAnchor.MiddleCenter;
        closingLineText.color = TextIvoryColor;
        closingLineText.supportRichText = true;
        closingLineText.raycastTarget = false;

        Shadow lineShadow = closingLinesContainer.AddComponent<Shadow>();
        lineShadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
        lineShadow.effectDistance = new Vector2(1.5f, -1.5f);

        // 2. Aşama: Yukarı Kayan Jenerik
        creditsContainer = new GameObject("CreditsContainer");
        creditsContainer.transform.SetParent(endingRoot.transform, false);
        RectTransform creditsMaskRect = creditsContainer.AddComponent<RectTransform>();
        creditsMaskRect.anchorMin = Vector2.zero;
        creditsMaskRect.anchorMax = Vector2.one;
        creditsMaskRect.offsetMin = Vector2.zero;
        creditsMaskRect.offsetMax = Vector2.zero;

        creditsGroup = creditsContainer.AddComponent<CanvasGroup>();
        creditsGroup.alpha = 0f;
        creditsGroup.interactable = false;
        creditsGroup.blocksRaycasts = false;

        GameObject scrollContentObj = new GameObject("CreditsScrollContent");
        scrollContentObj.transform.SetParent(creditsContainer.transform, false);
        creditsScrollRect = scrollContentObj.AddComponent<RectTransform>();
        creditsScrollRect.anchorMin = new Vector2(0.5f, 0.5f);
        creditsScrollRect.anchorMax = new Vector2(0.5f, 0.5f);
        creditsScrollRect.pivot = new Vector2(0.5f, 1f);
        creditsScrollRect.sizeDelta = new Vector2(1280f, 1400f);

        creditsContentText = scrollContentObj.AddComponent<Text>();
        creditsContentText.font = font;
        creditsContentText.fontSize = 28;
        creditsContentText.lineSpacing = 1.32f;
        creditsContentText.alignment = TextAnchor.UpperCenter;
        creditsContentText.color = TextIvoryColor;
        creditsContentText.supportRichText = true;
        creditsContentText.horizontalOverflow = HorizontalWrapMode.Wrap;
        creditsContentText.verticalOverflow = VerticalWrapMode.Overflow;
        creditsContentText.raycastTarget = false;

        // Sol Alt İpucu
        GameObject hintObj = new GameObject("EndingHint");
        hintObj.transform.SetParent(endingRoot.transform, false);
        RectTransform hintRect = hintObj.AddComponent<RectTransform>();
        hintRect.anchorMin = new Vector2(0f, 0f);
        hintRect.anchorMax = new Vector2(0f, 0f);
        hintRect.pivot = new Vector2(0f, 0f);
        hintRect.anchoredPosition = new Vector2(44f, 36f);
        hintRect.sizeDelta = new Vector2(420f, 34f);

        skipHintText = hintObj.AddComponent<Text>();
        skipHintText.font = font;
        skipHintText.fontSize = 18;
        skipHintText.fontStyle = FontStyle.Italic;
        skipHintText.alignment = TextAnchor.MiddleLeft;
        skipHintText.color = HintColor;
        skipHintText.raycastTarget = false;

        // Sağ Alt "Ana Menüye Dön" Butonu
        returnButtonObj = new GameObject("ReturnToMainMenuButton");
        returnButtonObj.transform.SetParent(endingRoot.transform, false);
        RectTransform btnRect = returnButtonObj.AddComponent<RectTransform>();
        btnRect.anchorMin = new Vector2(1f, 0f);
        btnRect.anchorMax = new Vector2(1f, 0f);
        btnRect.pivot = new Vector2(1f, 0f);
        btnRect.anchoredPosition = new Vector2(-44f, 34f);
        btnRect.sizeDelta = new Vector2(236f, 48f);

        returnButtonGroup = returnButtonObj.AddComponent<CanvasGroup>();
        returnButtonGroup.alpha = 0f;
        returnButtonGroup.interactable = false;
        returnButtonGroup.blocksRaycasts = false;

        Image btnBorder = returnButtonObj.AddComponent<Image>();
        btnBorder.color = ButtonBorderColor;
        btnBorder.raycastTarget = true;

        GameObject btnFillObj = new GameObject("ButtonFill");
        btnFillObj.transform.SetParent(returnButtonObj.transform, false);
        RectTransform btnFillRect = btnFillObj.AddComponent<RectTransform>();
        btnFillRect.anchorMin = Vector2.zero;
        btnFillRect.anchorMax = Vector2.one;
        btnFillRect.offsetMin = new Vector2(2f, 2f);
        btnFillRect.offsetMax = new Vector2(-2f, -2f);

        Image btnFillImg = btnFillObj.AddComponent<Image>();
        btnFillImg.color = ButtonBgColor;
        btnFillImg.raycastTarget = false;

        Button btn = returnButtonObj.AddComponent<Button>();
        btn.targetGraphic = btnBorder;
        ColorBlock colors = btn.colors;
        colors.normalColor = ButtonBorderColor;
        colors.highlightedColor = TitleGoldColor;
        colors.pressedColor = new Color(0.85f, 0.72f, 0.42f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(ReturnToMainMenu);

        GameObject btnTextObj = new GameObject("ButtonLabel");
        btnTextObj.transform.SetParent(btnFillObj.transform, false);
        RectTransform btnTextRect = btnTextObj.AddComponent<RectTransform>();
        btnTextRect.anchorMin = Vector2.zero;
        btnTextRect.anchorMax = Vector2.one;
        btnTextRect.offsetMin = Vector2.zero;
        btnTextRect.offsetMax = Vector2.zero;

        Text btnText = btnTextObj.AddComponent<Text>();
        btnText.font = font;
        btnText.fontSize = 20;
        btnText.fontStyle = FontStyle.Bold;
        btnText.alignment = TextAnchor.MiddleCenter;
        btnText.color = TextIvoryColor;
        btnText.text = "Ana Menüye Dön";
        btnText.raycastTarget = false;
    }

    static void EnsureEventSystemExists()
    {
        if (EventSystem.current != null) return;

        EventSystem existing = FindAnyObjectByType<EventSystem>();
        if (existing != null) return;

        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<StandaloneInputModule>();
    }

    static Font GetDefaultFont()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return font;
    }
}
