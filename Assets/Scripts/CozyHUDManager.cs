using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class CozyHUDManager : MonoBehaviour
{
    public static CozyHUDManager Instance { get; private set; }

    [Header("Opsiyonel 2D İkonlar (Boşsa Resources/UI_Icons veya temiz metin etiketi kullanılır)")]
    public Sprite hoeIcon;
    public Sprite seedIcon;
    public Sprite wateringCanIcon;
    public Sprite scytheIcon;
    public Sprite pumpkinIcon;
    public Sprite wheatIcon;
    public Sprite cornIcon;
    public Sprite clockIcon;
    public Sprite dayIcon;
    public Sprite cropGoalIcon;
    public Sprite waterIcon;

    [Header("Görünüm Ayarları")]
    public bool showObjectiveLine = true;
    public float activeSlotScale = 1.08f;
    public float slotScaleSpeed = 12f;

    // Prosedürel yumuşak kenarlı sprite'lar
    private Sprite roundedSquareSprite;
    private Sprite roundedFrameSprite;
    private Sprite circleSprite;
    private Sprite ringSprite;

    private Font uiFont;

    // Canvas kökleri
    private Canvas hudCanvas;
    private GameObject hudRoot;
    private CanvasGroup hudCanvasGroup;
    private PlayerToolController activeToolController;

    // Sol alt 4 dairesel gösterge (Saat, Gün, Ekin, Su)
    private Image clockRingFill;
    private Text clockValueText;
    private Image dayRingFill;
    private Text dayValueText;
    private Image cropRingFill;
    private Text cropValueText;
    private Image cropGaugeIcon;
    private Text cropGaugeLabel;
    private Image waterTrackRing;
    private Image waterRingFill;
    private Text waterValueText;
    private float displayedWaterFill = 1f;
    private float targetWaterFill = 1f;
    private GameManager subscribedWaterGM = null;

    // Alt orta 4 temel alet slotu + 2. slot üstünde açılan 3'lü tohum seçici popup
    private class HotbarSlotUI
    {
        public RectTransform rect;
        public Image background;
        public Image iconImage;
        public Text fallbackLabel;
        public Text cornerBadge;
        public Text countText;
        public Image accentDot;
    }

    private class HoverZoneRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public System.Action onEnter;
        public System.Action onExit;

        public void OnPointerEnter(PointerEventData eventData) => onEnter?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => onExit?.Invoke();
    }

    private readonly HotbarSlotUI[] toolSlots = new HotbarSlotUI[4];
    private readonly HotbarSlotUI[] seedPopupSlots = new HotbarSlotUI[3];

    // Tohum hover açılır paneli (2. slot üstünde)
    private RectTransform seedPopupPanel;
    private CanvasGroup seedPopupGroup;
    private Vector2 seedPopupClosedPos;
    private Vector2 seedPopupOpenPos;
    private bool isHoveringSeedToolSlot = false;
    private bool isHoveringSeedPopup = false;
    private bool isSeedPopupOpen = false;
    private float seedPopupGraceTimer = 0f;
    private float seedPopupProgress = 0f;
    private const float SeedPopupCloseGraceSeconds = 0.15f;

    // Sol üst minimal görev satırı
    private GameObject objectiveRoot;
    private Text objectiveText;
    private string lastObjective = "";
    private float objectiveFlash = 0f;

    // Çakışmasız yerleşim sabitleri
    private const float ObjectiveLeftMargin = 24f;
    private const float ObjectiveTopMargin = 20f;
    private const float ObjectiveMaxWidth = 480f;
    private const float NotificationMaxWidth = 760f;
    private const float QuestBannerWidth = 760f;
    private const float QuestBannerHeight = 124f;
    private const float QuestBannerDefaultTop = 30f;

    // Görev tamamlandı kutlaması; diyalog bitip HUD geri gelene kadar bekler
    private CanvasGroup questBanner;
    private Text questBannerDetail;
    private Image questBannerIcon;
    private bool questBannerPending = false;
    private float questBannerTime = -1f;
    private const float QuestBannerSeconds = 3.6f;

    // Üst orta bildirim hapı (fade-in / fade-out)
    private CanvasGroup notificationGroup;
    private Text notificationText;
    private float notificationHoldTimer = 0f;
    private float notificationAlpha = 0f;

    // Alt orta ortak etkileşim etiketi & dolum çubuğu (sahiplik bazlı, raycast engellemez)
    private GameObject interactionPromptRoot;
    private RectTransform interactionPromptRect;
    private CanvasGroup interactionPromptGroup;
    private Text interactionPromptText;
    private GameObject interactionProgressTrack;
    private Image interactionProgressFill;
    private Object interactionPromptOwner;

    // Çekip koparma (hasat) uGUI ilerleme göstergesi (raycastTarget = false, boşta SetActive(false))
    private GameObject harvestPullRoot;
    private CanvasGroup harvestPullGroup;
    private Text harvestPullText;
    private Image harvestPullFill;

    // Ekran ortası nişangâh noktası (yalnızca imleç kilitliyken görünür)
    private GameObject centerReticleRoot;
    private RectTransform centerReticleRect;
    private Image centerReticleOuter;
    private Image centerReticleDot;
    private bool reticleHasTarget = false;

    private static readonly Color ReticleIdleDotColor = new Color(0.98f, 0.96f, 0.91f, 0.90f);
    private static readonly Color ReticleIdleOutlineColor = new Color(0.06f, 0.05f, 0.04f, 0.74f);
    private static readonly Color ReticleTargetDotColor = new Color(0.98f, 0.84f, 0.36f, 0.98f);
    private static readonly Color ReticleTargetOutlineColor = new Color(0.18f, 0.38f, 0.16f, 0.90f);

    // Renk paleti (Cozy Minimalist)
    private static readonly Color RingTrackColor = new Color(0.09f, 0.075f, 0.06f, 0.16f);
    private static readonly Color DayRingColor = new Color(0.98f, 0.72f, 0.30f, 0.96f);
    private static readonly Color CropRingColor = new Color(0.46f, 0.86f, 0.56f, 0.96f);
    private static readonly Color WaterRingColor = new Color(0.32f, 0.76f, 0.96f, 0.96f);
    private static readonly Color WaterEmptyRingColor = new Color(0.92f, 0.42f, 0.32f, 0.92f);
    private static readonly Color WaterEmptyTrackColor = new Color(0.92f, 0.42f, 0.32f, 0.52f);
    // Kâğıt kutu sprite'ı krem renkli: renk çarpıldığı için siyah çizgi aynı kalır, seçiliyken kâğıt altına döner
    private static readonly Color SlotPaper = Color.white;
    private static readonly Color ObjectiveTextColor = new Color(0.96f, 0.95f, 0.90f, 0.95f);
    private static readonly Color SlotPaperActive = new Color(1f, 0.86f, 0.48f, 1f);
    private static readonly Color SlotEmptyCountColor = new Color(0.70f, 0.15f, 0.10f, 1f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInitialize()
    {
        EnsureInstance();
    }

    public static CozyHUDManager EnsureInstance()
    {
        if (Instance != null) return Instance;

        CozyHUDManager existing = FindAnyObjectByType<CozyHUDManager>();
        if (existing != null)
        {
            Instance = existing;
            if (existing.transform.parent != null) existing.transform.SetParent(null);
            DontDestroyOnLoad(existing.gameObject);
            return Instance;
        }

        GameObject host = new GameObject("CozyHUDManager");
        Instance = host.AddComponent<CozyHUDManager>();
        DontDestroyOnLoad(host);
        return Instance;
    }

    public static void Notify(string message, float duration = 2.4f)
    {
        EnsureInstance().ShowNotification(message, duration);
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

        LoadUIFont();
        LoadOptionalIconsFromResources();
        GenerateProceduralSprites();
        BuildHUDCanvas();
        EnsureSceneEventSystem();
        RefreshToolControllerReference();
        EnsureWaterSubscription();

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        UnsubscribeWaterEvent();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this)
            Instance = null;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureSceneEventSystem();
        RefreshToolControllerReference();
        EnsureWaterSubscription();
        CloseSeedPopup(true);
        ForceHideInteractionPrompt();
        HideHarvestPullProgress();
        reticleHasTarget = false;
        if (centerReticleRoot != null) centerReticleRoot.SetActive(false);
        UpdateVisibility();
    }

    void EnsureWaterSubscription()
    {
        GameManager gm = GameManager.Instance;
        if (subscribedWaterGM == gm)
        {
            if (gm != null)
            {
                targetWaterFill = gm.GetWaterNormalized();
            }
            return;
        }

        UnsubscribeWaterEvent();
        subscribedWaterGM = gm;
        if (subscribedWaterGM != null)
        {
            subscribedWaterGM.OnWaterChanged += HandleWaterChanged;
            targetWaterFill = subscribedWaterGM.GetWaterNormalized();
            displayedWaterFill = targetWaterFill;
            ApplyWaterText(subscribedWaterGM.currentWater, Mathf.Max(1, subscribedWaterGM.maxWater));
        }
    }

    void UnsubscribeWaterEvent()
    {
        if (subscribedWaterGM != null)
        {
            subscribedWaterGM.OnWaterChanged -= HandleWaterChanged;
            subscribedWaterGM = null;
        }
    }

    void HandleWaterChanged(int current, int max)
    {
        int safeMax = Mathf.Max(1, max);
        targetWaterFill = Mathf.Clamp01((float)current / safeMax);
        ApplyWaterText(current, safeMax);
    }

    void ApplyWaterText(int current, int max)
    {
        if (waterValueText != null)
        {
            waterValueText.text = $"{current}/{max}";
            waterValueText.color = current <= 0 ? SlotEmptyCountColor : CozyMenuTheme.InkColor;
        }
    }

    PlayerToolController GetActiveToolController()
    {
        if (activeToolController == null || !activeToolController.isActiveAndEnabled)
        {
            RefreshToolControllerReference();
        }
        return activeToolController;
    }

    void RefreshToolControllerReference()
    {
        if (PlayerToolController.Instance != null && PlayerToolController.Instance.isActiveAndEnabled)
        {
            activeToolController = PlayerToolController.Instance;
        }
        else
        {
            activeToolController = FindAnyObjectByType<PlayerToolController>();
            if (activeToolController != null && PlayerToolController.Instance == null)
            {
                PlayerToolController.Instance = activeToolController;
            }
        }
    }

    void EnsureSceneEventSystem()
    {
        EventSystem[] systems = FindObjectsByType<EventSystem>(FindObjectsInactive.Include);

        if (systems == null || systems.Length == 0)
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<StandaloneInputModule>();
            return;
        }

        // Sahnede tam 1 adet aktif EventSystem olmasını garanti et (çiftlenmeleri kapat)
        EventSystem primary = null;
        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i] != null && systems[i].gameObject.activeInHierarchy && systems[i].enabled)
            {
                primary = systems[i];
                break;
            }
        }
        if (primary == null) primary = systems[0];

        if (primary != null)
        {
            if (!primary.gameObject.activeSelf) primary.gameObject.SetActive(true);
            primary.enabled = true;

            BaseInputModule inputModule = primary.GetComponent<BaseInputModule>();
            if (inputModule == null)
            {
                primary.gameObject.AddComponent<StandaloneInputModule>();
            }
            else if (!inputModule.enabled)
            {
                inputModule.enabled = true;
            }
        }

        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i] != null && systems[i] != primary)
            {
                systems[i].gameObject.SetActive(false);
            }
        }
    }

    void LoadUIFont()
    {
        uiFont = CozyMenuTheme.Font;
    }

    void LoadOptionalIconsFromResources()
    {
        if (hoeIcon == null) hoeIcon = LoadIcon("hoeIcon", "hoe");
        if (seedIcon == null) seedIcon = LoadIcon("seedIcon", "seed", "seeds");
        if (wateringCanIcon == null) wateringCanIcon = LoadIcon("wateringCanIcon", "wateringcan", "watering_can");
        if (scytheIcon == null) scytheIcon = LoadIcon("scytheIcon", "scythe");
        if (pumpkinIcon == null) pumpkinIcon = LoadIcon("pumpkinIcon", "pumpkin");
        if (wheatIcon == null) wheatIcon = LoadIcon("wheatIcon", "wheat");
        if (cornIcon == null) cornIcon = LoadIcon("cornIcon", "corn");
        if (clockIcon == null) clockIcon = LoadIcon("clockIcon", "clock");
        if (dayIcon == null) dayIcon = LoadIcon("dayIcon", "day");
        if (cropGoalIcon == null) cropGoalIcon = LoadIcon("cropGoalIcon", "crop", "crop_goal");
        if (waterIcon == null) waterIcon = LoadIcon("waterIcon", "water", "watering_can", "wateringcan");
    }

    Sprite LoadIcon(params string[] names)
    {
        foreach (string n in names)
        {
            Sprite s = Resources.Load<Sprite>("UI_Icons/" + n);
            if (s != null) return s;
        }
        return null;
    }

    void GenerateProceduralSprites()
    {
        roundedSquareSprite = CreateRoundedRectSprite(128, 24f, 0f, false);
        roundedFrameSprite = CreateRoundedRectSprite(128, 24f, 4f, true);
        circleSprite = CreateCircleSprite(128, 0f, 0.48f);
        ringSprite = CreateCircleSprite(128, 0.38f, 0.48f);
    }

    Sprite CreateRoundedRectSprite(int size, float radius, float borderThickness, bool hollow)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color[] pixels = new Color[size * size];
        float half = size * 0.5f;
        float innerHalf = half - radius - 1.5f;
        float aa = 1.35f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = Mathf.Abs((x + 0.5f) - half) - innerHalf;
                float py = Mathf.Abs((y + 0.5f) - half) - innerHalf;
                float qx = Mathf.Max(px, 0f);
                float qy = Mathf.Max(py, 0f);
                float dist = Mathf.Sqrt(qx * qx + qy * qy) + Mathf.Min(Mathf.Max(px, py), 0f) - radius;

                float outerAlpha = 1f - SmoothStep(-aa, aa, dist);
                float alpha = outerAlpha;

                if (hollow)
                {
                    float innerDist = dist + borderThickness;
                    float innerMask = SmoothStep(-aa, aa, innerDist);
                    alpha = outerAlpha * innerMask;
                }

                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        float b = Mathf.Ceil(radius + 2f);
        return Sprite.Create(
            tex,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(b, b, b, b)
        );
    }

    Sprite CreateCircleSprite(int size, float innerRadiusNorm, float outerRadiusNorm)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color[] pixels = new Color[size * size];
        float half = size * 0.5f;
        float outerR = size * outerRadiusNorm;
        float innerR = size * innerRadiusNorm;
        float aa = 1.35f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) - half;
                float dy = (y + 0.5f) - half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                float alpha = 1f - SmoothStep(outerR - aa, outerR + aa, dist);
                if (innerRadiusNorm > 0f)
                {
                    float innerAlpha = SmoothStep(innerR - aa, innerR + aa, dist);
                    alpha *= innerAlpha;
                }

                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    void BuildHUDCanvas()
    {
        GameObject canvasObj = new GameObject("CozyHUDCanvas");
        canvasObj.transform.SetParent(transform, false);

        hudCanvas = canvasObj.AddComponent<Canvas>();
        hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        hudCanvas.sortingOrder = 10;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        hudRoot = new GameObject("HUDRoot");
        hudRoot.transform.SetParent(canvasObj.transform, false);
        RectTransform rootRect = hudRoot.AddComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        hudCanvasGroup = hudRoot.AddComponent<CanvasGroup>();

        BuildCircularGauges(rootRect);
        BuildHotbar(rootRect);
        BuildInteractionPrompt(rootRect);
        BuildHarvestPullUI(rootRect);
        ObjectiveMarker.Create(rootRect).transform.SetAsFirstSibling();
        BuildMinimalObjectiveBar(rootRect);
        BuildQuestBanner(rootRect);
        BuildNotificationPill(rootRect);
        BuildCenterReticle(rootRect);
    }

    void BuildCenterReticle(RectTransform parent)
    {
        centerReticleRoot = new GameObject("CenterReticle");
        centerReticleRoot.transform.SetParent(parent, false);
        centerReticleRect = centerReticleRoot.AddComponent<RectTransform>();
        centerReticleRect.anchorMin = new Vector2(0.5f, 0.5f);
        centerReticleRect.anchorMax = new Vector2(0.5f, 0.5f);
        centerReticleRect.pivot = new Vector2(0.5f, 0.5f);
        centerReticleRect.anchoredPosition = Vector2.zero;
        centerReticleRect.sizeDelta = new Vector2(12f, 12f);

        centerReticleOuter = centerReticleRoot.AddComponent<Image>();
        centerReticleOuter.sprite = circleSprite;
        centerReticleOuter.color = ReticleIdleOutlineColor;
        centerReticleOuter.raycastTarget = false;

        GameObject dotObj = new GameObject("Dot");
        dotObj.transform.SetParent(centerReticleRect, false);
        RectTransform dotRect = dotObj.AddComponent<RectTransform>();
        dotRect.anchorMin = new Vector2(0.5f, 0.5f);
        dotRect.anchorMax = new Vector2(0.5f, 0.5f);
        dotRect.pivot = new Vector2(0.5f, 0.5f);
        dotRect.anchoredPosition = Vector2.zero;
        dotRect.sizeDelta = new Vector2(8f, 8f);

        centerReticleDot = dotObj.AddComponent<Image>();
        centerReticleDot.sprite = circleSprite;
        centerReticleDot.color = ReticleIdleDotColor;
        centerReticleDot.raycastTarget = false;

        CanvasGroup cg = centerReticleRoot.AddComponent<CanvasGroup>();
        cg.interactable = false;
        cg.blocksRaycasts = false;

        centerReticleRoot.SetActive(false);
    }

    public void SetReticleTargetHighlight(bool hasTarget)
    {
        reticleHasTarget = hasTarget;
    }

    void UpdateCenterReticle()
    {
        if (centerReticleRoot == null) return;

        bool show = ShouldShowHUD()
            && !PauseMenuManager.isPaused
            && !PlayerToolController.isInventoryOpen
            && !NoticeBoardUI.IsOpen
            && !QuestJournalUI.IsVisible
            && !CarnivalManager.IsCelebrationScreenOpen
            && !PlayerToolController.IsMinigameActive()
            && Cursor.lockState == CursorLockMode.Locked;

        if (centerReticleRoot.activeSelf != show)
        {
            centerReticleRoot.SetActive(show);
        }

        if (!show) return;

        float dt = Mathf.Clamp01(Time.unscaledDeltaTime * 14f);
        Vector3 targetScale = reticleHasTarget ? Vector3.one * 1.45f : Vector3.one;
        centerReticleRect.localScale = Vector3.Lerp(centerReticleRect.localScale, targetScale, dt);

        if (centerReticleDot != null)
        {
            centerReticleDot.color = Color.Lerp(
                centerReticleDot.color,
                reticleHasTarget ? ReticleTargetDotColor : ReticleIdleDotColor,
                dt
            );
        }
        if (centerReticleOuter != null)
        {
            centerReticleOuter.color = Color.Lerp(
                centerReticleOuter.color,
                reticleHasTarget ? ReticleTargetOutlineColor : ReticleIdleOutlineColor,
                dt
            );
        }
    }

    void BuildHarvestPullUI(RectTransform parent)
    {
        harvestPullRoot = new GameObject("HarvestPullUI");
        harvestPullRoot.transform.SetParent(parent, false);
        RectTransform rect = harvestPullRoot.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 196f);
        rect.sizeDelta = new Vector2(340f, 58f);

        Image bg = harvestPullRoot.AddComponent<Image>();
        bg.sprite = roundedSquareSprite;
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.09f, 0.085f, 0.08f, 0.90f);
        bg.raycastTarget = false;

        Shadow shadow = harvestPullRoot.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
        shadow.effectDistance = new Vector2(0f, -3f);

        GameObject borderObj = new GameObject("Border");
        borderObj.transform.SetParent(rect, false);
        RectTransform borderRect = borderObj.AddComponent<RectTransform>();
        StretchFill(borderRect);
        Image borderImg = borderObj.AddComponent<Image>();
        borderImg.sprite = roundedFrameSprite;
        borderImg.type = Image.Type.Sliced;
        borderImg.color = new Color(0.95f, 0.86f, 0.56f, 0.55f);
        borderImg.raycastTarget = false;

        harvestPullGroup = harvestPullRoot.AddComponent<CanvasGroup>();
        harvestPullGroup.alpha = 1f;
        harvestPullGroup.interactable = false;
        harvestPullGroup.blocksRaycasts = false;

        GameObject labelObj = new GameObject("PullLabel");
        labelObj.transform.SetParent(rect, false);
        RectTransform labelRect = labelObj.AddComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0f, 1f);
        labelRect.anchorMax = new Vector2(1f, 1f);
        labelRect.pivot = new Vector2(0.5f, 1f);
        labelRect.anchoredPosition = new Vector2(0f, -6f);
        labelRect.sizeDelta = new Vector2(-24f, 26f);

        harvestPullText = CreateText(labelObj, "Çekip Koparılıyor...", 18, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.98f, 0.95f, 0.87f, 1f));
        harvestPullText.raycastTarget = false;

        GameObject trackObj = new GameObject("PullBarTrack");
        trackObj.transform.SetParent(rect, false);
        RectTransform trackRect = trackObj.AddComponent<RectTransform>();
        trackRect.anchorMin = new Vector2(0f, 0f);
        trackRect.anchorMax = new Vector2(1f, 0f);
        trackRect.pivot = new Vector2(0.5f, 0f);
        trackRect.anchoredPosition = new Vector2(0f, 10f);
        trackRect.sizeDelta = new Vector2(-36f, 11f);

        Image trackImg = trackObj.AddComponent<Image>();
        trackImg.sprite = roundedSquareSprite;
        trackImg.type = Image.Type.Sliced;
        trackImg.color = new Color(1f, 1f, 1f, 0.16f);
        trackImg.raycastTarget = false;

        GameObject fillObj = new GameObject("PullBarFill");
        fillObj.transform.SetParent(trackRect, false);
        RectTransform fillRect = fillObj.AddComponent<RectTransform>();
        StretchFill(fillRect);

        harvestPullFill = fillObj.AddComponent<Image>();
        harvestPullFill.sprite = roundedSquareSprite;
        harvestPullFill.type = Image.Type.Filled;
        harvestPullFill.fillMethod = Image.FillMethod.Horizontal;
        harvestPullFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        harvestPullFill.fillAmount = 0f;
        harvestPullFill.color = new Color(0.98f, 0.82f, 0.36f, 0.96f);
        harvestPullFill.raycastTarget = false;

        harvestPullRoot.SetActive(false);
    }

    void BuildInteractionPrompt(RectTransform parent)
    {
        interactionPromptRoot = new GameObject("InteractionPrompt");
        interactionPromptRoot.transform.SetParent(parent, false);
        interactionPromptRect = interactionPromptRoot.AddComponent<RectTransform>();
        interactionPromptRect.anchorMin = new Vector2(0.5f, 0f);
        interactionPromptRect.anchorMax = new Vector2(0.5f, 0f);
        interactionPromptRect.pivot = new Vector2(0.5f, 0f);
        interactionPromptRect.anchoredPosition = new Vector2(0f, 126f);
        interactionPromptRect.sizeDelta = new Vector2(480f, 44f);

        Image bg = interactionPromptRoot.AddComponent<Image>();
        bg.sprite = roundedSquareSprite;
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.09f, 0.10f, 0.14f, 0.88f);
        bg.raycastTarget = false;

        Shadow shadow = interactionPromptRoot.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
        shadow.effectDistance = new Vector2(0f, -3f);

        GameObject borderObj = new GameObject("Border");
        borderObj.transform.SetParent(interactionPromptRect, false);
        RectTransform borderRect = borderObj.AddComponent<RectTransform>();
        StretchFill(borderRect);
        Image borderImg = borderObj.AddComponent<Image>();
        borderImg.sprite = roundedFrameSprite;
        borderImg.type = Image.Type.Sliced;
        borderImg.color = new Color(1f, 0.88f, 0.54f, 0.48f);
        borderImg.raycastTarget = false;

        interactionPromptGroup = interactionPromptRoot.AddComponent<CanvasGroup>();
        interactionPromptGroup.alpha = 1f;
        interactionPromptGroup.interactable = false;
        interactionPromptGroup.blocksRaycasts = false;

        // Tek satırlık etiket metni
        GameObject textObj = new GameObject("PromptText");
        textObj.transform.SetParent(interactionPromptRect, false);
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0f, 1f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.pivot = new Vector2(0.5f, 1f);
        textRect.anchoredPosition = new Vector2(0f, -6f);
        textRect.sizeDelta = new Vector2(-32f, 30f);
        interactionPromptText = CreateText(textObj, "", 19, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.98f, 0.96f, 0.90f, 1f));
        interactionPromptText.raycastTarget = false;

        // İnce dolum çubuğu (progress01 >= 0 olduğunda açılır)
        interactionProgressTrack = new GameObject("ProgressTrack");
        interactionProgressTrack.transform.SetParent(interactionPromptRect, false);
        RectTransform trackRect = interactionProgressTrack.AddComponent<RectTransform>();
        trackRect.anchorMin = new Vector2(0f, 0f);
        trackRect.anchorMax = new Vector2(1f, 0f);
        trackRect.pivot = new Vector2(0.5f, 0f);
        trackRect.anchoredPosition = new Vector2(0f, 10f);
        trackRect.sizeDelta = new Vector2(-44f, 10f);

        Image trackImg = interactionProgressTrack.AddComponent<Image>();
        trackImg.sprite = roundedSquareSprite;
        trackImg.type = Image.Type.Sliced;
        trackImg.color = new Color(1f, 1f, 1f, 0.16f);
        trackImg.raycastTarget = false;

        GameObject fillObj = new GameObject("ProgressFill");
        fillObj.transform.SetParent(trackRect, false);
        RectTransform fillRect = fillObj.AddComponent<RectTransform>();
        StretchFill(fillRect);

        interactionProgressFill = fillObj.AddComponent<Image>();
        interactionProgressFill.sprite = roundedSquareSprite;
        interactionProgressFill.type = Image.Type.Filled;
        interactionProgressFill.fillMethod = Image.FillMethod.Horizontal;
        interactionProgressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        interactionProgressFill.fillAmount = 0f;
        interactionProgressFill.color = new Color(1f, 0.82f, 0.36f, 0.96f);
        interactionProgressFill.raycastTarget = false;

        interactionProgressTrack.SetActive(false);
        interactionPromptRoot.SetActive(false);
    }

    void BuildCircularGauges(RectTransform parent)
    {
        GameObject container = new GameObject("CircularGauges");
        container.transform.SetParent(parent, false);
        RectTransform rect = container.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        rect.anchoredPosition = new Vector2(36f, 32f);
        rect.sizeDelta = new Vector2(340f, 76f);

        // Alet slotlarıyla aynı boy ve aralık
        float gaugeSize = 76f;
        float spacing = 88f;

        CreateCircularGauge(rect, "ClockGauge", new Vector2(0f, 0f), gaugeSize, clockIcon, "Saat", new Color(1f, 0.80f, 0.35f, 0.96f), out clockRingFill, out clockValueText);
        CreateCircularGauge(rect, "DayGauge", new Vector2(spacing, 0f), gaugeSize, dayIcon, "Gün", DayRingColor, out dayRingFill, out dayValueText);
        CreateCircularGauge(rect, "CropGauge", new Vector2(spacing * 2f, 0f), gaugeSize, cropGoalIcon != null ? cropGoalIcon : seedIcon, "Hasat", CropRingColor, out cropRingFill, out cropValueText);
        if (cropRingFill != null && cropRingFill.transform.parent != null)
        {
            Transform gaugeTr = cropRingFill.transform.parent;
            Transform iconTr = gaugeTr.Find("Icon");
            if (iconTr != null) cropGaugeIcon = iconTr.GetComponent<Image>();
            Transform labelTr = gaugeTr.Find("SubLabel");
            if (labelTr != null) cropGaugeLabel = labelTr.GetComponent<Text>();
        }

        CreateCircularGauge(rect, "WaterGauge", new Vector2(spacing * 3f, 0f), gaugeSize, waterIcon, "Su", WaterRingColor, out waterRingFill, out waterValueText);
        if (waterRingFill != null && waterRingFill.transform.parent != null)
        {
            Transform trackTr = waterRingFill.transform.parent.Find("TrackRing");
            if (trackTr != null)
                waterTrackRing = trackTr.GetComponent<Image>();
        }
        if (waterValueText != null)
        {
            waterValueText.text = "6/6";
        }
    }

    // Sol alt gösterge kartı: alet slotlarıyla aynı mürekkep çizgili kâğıt kutu,
    // üstte ikon, ortada değer, altta ince ilerleme çubuğu.
    // (Adı ve çıktıları eski dairesel göstergeyle aynı, UpdateGauges değişmeden çalışır.)
    void CreateCircularGauge(
        RectTransform parent,
        string name,
        Vector2 anchoredPos,
        float size,
        Sprite optionalIcon,
        string subLabel,
        Color ringColor,
        out Image fillRingImage,
        out Text centerText)
    {
        GameObject gaugeObj = new GameObject(name);
        gaugeObj.transform.SetParent(parent, false);
        RectTransform rect = gaugeObj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = new Vector2(size, size);

        Image bg = gaugeObj.AddComponent<Image>();
        bg.sprite = Resources.Load<Sprite>("UI/InkSlot");
        bg.color = SlotPaper;
        bg.raycastTarget = false;

        Shadow shadow = gaugeObj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.30f);
        shadow.effectDistance = new Vector2(0f, -3f);

        // İkon
        GameObject iconObj = new GameObject("Icon");
        iconObj.transform.SetParent(rect, false);
        RectTransform iconRect = iconObj.AddComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0.20f, 0.42f);
        iconRect.anchorMax = new Vector2(0.80f, 0.90f);
        iconRect.offsetMin = Vector2.zero;
        iconRect.offsetMax = Vector2.zero;
        Image iconImg = iconObj.AddComponent<Image>();
        iconImg.sprite = optionalIcon;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;
        iconImg.enabled = optionalIcon != null;

        // Değer
        GameObject valObj = new GameObject("Value");
        valObj.transform.SetParent(rect, false);
        RectTransform valRect = valObj.AddComponent<RectTransform>();
        valRect.anchorMin = new Vector2(0.04f, 0.17f);
        valRect.anchorMax = new Vector2(0.96f, 0.45f);
        valRect.offsetMin = Vector2.zero;
        valRect.offsetMax = Vector2.zero;
        centerText = CreateText(valObj, "", 19, FontStyle.Bold, TextAnchor.MiddleCenter, CozyMenuTheme.InkColor);

        // İnce ilerleme çubuğu (iz + dolgu)
        GameObject trackObj = new GameObject("TrackRing");
        trackObj.transform.SetParent(rect, false);
        RectTransform trackRect = trackObj.AddComponent<RectTransform>();
        trackRect.anchorMin = new Vector2(0.20f, 0.12f);
        trackRect.anchorMax = new Vector2(0.80f, 0.12f);
        trackRect.sizeDelta = new Vector2(0f, 5f);
        Image trackImg = trackObj.AddComponent<Image>();
        trackImg.sprite = BarSprite;
        trackImg.color = RingTrackColor;
        trackImg.raycastTarget = false;

        GameObject fillObj = new GameObject("FillRing");
        fillObj.transform.SetParent(trackRect, false);
        RectTransform fillRect = fillObj.AddComponent<RectTransform>();
        StretchFill(fillRect);
        fillRingImage = fillObj.AddComponent<Image>();
        fillRingImage.sprite = BarSprite;
        fillRingImage.color = ringColor;
        fillRingImage.type = Image.Type.Filled;
        fillRingImage.fillMethod = Image.FillMethod.Horizontal;
        fillRingImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        fillRingImage.fillAmount = 1f;
        fillRingImage.raycastTarget = false;
    }

    static Sprite barSprite;
    static Sprite BarSprite
    {
        get
        {
            if (barSprite == null)
                barSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            return barSprite;
        }
    }

    void BuildHotbar(RectTransform parent)
    {
        float slotSize = 76f;
        float gap = 12f;
        float totalWidth = (slotSize * 4f) + (gap * 3f);

        GameObject hotbarObj = new GameObject("Hotbar");
        hotbarObj.transform.SetParent(parent, false);
        RectTransform rect = hotbarObj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 32f);
        rect.sizeDelta = new Vector2(totalWidth, slotSize);

        string[] toolLabels = { "Çapa", "Tohum", "Sulama", "Tırpan" };
        Sprite[] toolIcons = { hoeIcon, seedIcon, wateringCanIcon, scytheIcon };
        Color[] toolAccents =
        {
            new Color(0.82f, 0.72f, 0.56f, 0.9f),
            CropUtility.GetDefaultMatureColor(CropType.Pumpkin),
            new Color(0.45f, 0.78f, 0.98f, 0.9f),
            new Color(0.92f, 0.74f, 0.42f, 0.9f)
        };

        float x = 0f;
        for (int i = 0; i < 4; i++)
        {
            int toolIndex = i + 1;
            bool isSeedToolSlot = (i == 1);
            toolSlots[i] = CreateHotbarSlot(
                rect,
                $"ToolSlot_{toolIndex}",
                x,
                slotSize,
                toolIcons[i],
                toolLabels[i],
                toolIndex.ToString(),
                isSeedToolSlot,
                toolAccents[i],
                () => OnToolSlotClicked((PlayerToolController.Tool)toolIndex)
            );
            x += slotSize + gap;
        }

        // 2. slot (Tohum) üzerine hover dinleyicisi bağla
        HoverZoneRelay seedSlotHover = toolSlots[1].rect.gameObject.AddComponent<HoverZoneRelay>();
        seedSlotHover.onEnter = () =>
        {
            if (CanOpenSeedPopup())
            {
                isHoveringSeedToolSlot = true;
                isSeedPopupOpen = true;
                seedPopupGraceTimer = SeedPopupCloseGraceSeconds;
            }
        };
        seedSlotHover.onExit = () =>
        {
            isHoveringSeedToolSlot = false;
        };

        // 2. slotun tam üstünde yatay 3 tohum seçenekli açılır panel (görünmez alt köprü dahil)
        BuildSeedPopupPanel(rect, toolSlots[1].rect.anchoredPosition.x, slotSize);
    }

    void BuildSeedPopupPanel(RectTransform hotbarRect, float centerOverSlotX, float mainSlotSize)
    {
        float popupSlotSize = 68f;
        float popupGap = 8f;
        float horizontalPadding = 8f;
        float topPadding = 8f;
        float bottomBridgeHeight = 18f; // 2. slot ile popup arasındaki boşluğu kapsayan görünmez köprü

        float panelWidth = (popupSlotSize * 3f) + (popupGap * 2f) + (horizontalPadding * 2f);
        float visualBoxHeight = popupSlotSize + (topPadding * 2f);
        float totalPanelHeight = visualBoxHeight + bottomBridgeHeight;

        GameObject popupObj = new GameObject("SeedPopupPanel");
        popupObj.transform.SetParent(hotbarRect, false);
        seedPopupPanel = popupObj.AddComponent<RectTransform>();
        seedPopupPanel.anchorMin = new Vector2(0f, 0f);
        seedPopupPanel.anchorMax = new Vector2(0f, 0f);
        seedPopupPanel.pivot = new Vector2(0.5f, 0f);

        seedPopupOpenPos = new Vector2(centerOverSlotX, mainSlotSize - 4f);
        seedPopupClosedPos = new Vector2(centerOverSlotX, mainSlotSize - 16f);
        seedPopupPanel.anchoredPosition = seedPopupClosedPos;
        seedPopupPanel.sizeDelta = new Vector2(panelWidth, totalPanelHeight);

        // Görünmez köprü alanı dahil tüm popup üzerinde raycast yakala ki fare geçişinde kapanmasın
        Image bridgeCatcher = popupObj.AddComponent<Image>();
        bridgeCatcher.color = new Color(0f, 0f, 0f, 0f);
        bridgeCatcher.raycastTarget = true;

        HoverZoneRelay popupHover = popupObj.AddComponent<HoverZoneRelay>();
        popupHover.onEnter = () =>
        {
            if (CanOpenSeedPopup())
            {
                isHoveringSeedPopup = true;
                isSeedPopupOpen = true;
                seedPopupGraceTimer = SeedPopupCloseGraceSeconds;
            }
        };
        popupHover.onExit = () =>
        {
            isHoveringSeedPopup = false;
        };

        seedPopupGroup = popupObj.AddComponent<CanvasGroup>();
        seedPopupGroup.alpha = 0f;
        seedPopupGroup.interactable = false;
        seedPopupGroup.blocksRaycasts = false;
        popupObj.SetActive(false);

        // Üstteki 3 buzlu cam slotu saran hafif yarı saydam kutu (alt köprü üstünde)
        GameObject trayObj = new GameObject("SeedPopupTray");
        trayObj.transform.SetParent(seedPopupPanel, false);
        RectTransform trayRect = trayObj.AddComponent<RectTransform>();
        trayRect.anchorMin = new Vector2(0f, 0f);
        trayRect.anchorMax = new Vector2(1f, 0f);
        trayRect.pivot = new Vector2(0.5f, 0f);
        trayRect.anchoredPosition = new Vector2(0f, bottomBridgeHeight);
        trayRect.sizeDelta = new Vector2(0f, visualBoxHeight);

        Image trayBg = trayObj.AddComponent<Image>();
        trayBg.sprite = roundedSquareSprite;
        trayBg.type = Image.Type.Sliced;
        trayBg.color = new Color(0.08f, 0.09f, 0.13f, 0.62f);
        trayBg.raycastTarget = true;

        Shadow trayShadow = trayObj.AddComponent<Shadow>();
        trayShadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
        trayShadow.effectDistance = new Vector2(0f, -3f);

        GameObject trayBorderObj = new GameObject("TrayBorder");
        trayBorderObj.transform.SetParent(trayRect, false);
        RectTransform trayBorderRect = trayBorderObj.AddComponent<RectTransform>();
        StretchFill(trayBorderRect);
        Image trayBorder = trayBorderObj.AddComponent<Image>();
        trayBorder.sprite = roundedFrameSprite;
        trayBorder.type = Image.Type.Sliced;
        trayBorder.color = new Color(1f, 1f, 1f, 0.25f);
        trayBorder.raycastTarget = false;

        CropType[] crops = CropUtility.AllCrops;
        string[] seedShortLabels = { "Kabak", "Buğday", "Mısır" };
        Sprite[] seedIcons = { pumpkinIcon, wheatIcon, cornIcon };

        float sx = horizontalPadding;
        for (int i = 0; i < crops.Length; i++)
        {
            CropType cropType = crops[i];
            seedPopupSlots[i] = CreateHotbarSlot(
                trayRect,
                $"PopupSeed_{cropType}",
                sx,
                popupSlotSize,
                seedIcons[i],
                seedShortLabels[i],
                "",
                true,
                CropUtility.GetDefaultMatureColor(cropType),
                () => OnSeedPopupOptionClicked(cropType)
            );
            sx += popupSlotSize + popupGap;
        }
    }

    HotbarSlotUI CreateHotbarSlot(
        RectTransform parent,
        string name,
        float posX,
        float size,
        Sprite iconSprite,
        string fallbackText,
        string cornerKeyText,
        bool showCount,
        Color accentColor,
        UnityEngine.Events.UnityAction onClick)
    {
        GameObject slotObj = new GameObject(name);
        slotObj.transform.SetParent(parent, false);
        RectTransform rect = slotObj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(posX + size * 0.5f, 0f);
        rect.sizeDelta = new Vector2(size, size);

        // Menü butonlarıyla aynı mürekkep çizgili kâğıt kutu
        Image bg = slotObj.AddComponent<Image>();
        bg.sprite = Resources.Load<Sprite>("UI/InkSlot");
        bg.color = SlotPaper;

        Shadow shadow = slotObj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.30f);
        shadow.effectDistance = new Vector2(0f, -3f);

        Button btn = slotObj.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(onClick);

        // Opsiyonel 2D Sprite ikon
        GameObject iconObj = new GameObject("Icon");
        iconObj.transform.SetParent(rect, false);
        RectTransform iconRect = iconObj.AddComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0.18f, showCount ? 0.31f : 0.20f);
        iconRect.anchorMax = new Vector2(0.82f, showCount ? 0.87f : 0.84f);
        iconRect.offsetMin = Vector2.zero;
        iconRect.offsetMax = Vector2.zero;
        Image iconImg = iconObj.AddComponent<Image>();
        iconImg.sprite = iconSprite;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;
        iconImg.enabled = iconSprite != null;

        // İkon yoksa renkli vurgu noktası + temiz etiket
        GameObject dotObj = new GameObject("AccentDot");
        dotObj.transform.SetParent(rect, false);
        RectTransform dotRect = dotObj.AddComponent<RectTransform>();
        dotRect.anchorMin = new Vector2(0.5f, showCount ? 0.72f : 0.68f);
        dotRect.anchorMax = new Vector2(0.5f, showCount ? 0.72f : 0.68f);
        dotRect.sizeDelta = new Vector2(12f, 12f);
        Image dotImg = dotObj.AddComponent<Image>();
        dotImg.sprite = circleSprite;
        dotImg.color = accentColor;
        dotImg.raycastTarget = false;
        dotImg.enabled = iconSprite == null;

        GameObject lblObj = new GameObject("Label");
        lblObj.transform.SetParent(rect, false);
        RectTransform lblRect = lblObj.AddComponent<RectTransform>();
        lblRect.anchorMin = new Vector2(0.06f, showCount ? 0.28f : 0.16f);
        lblRect.anchorMax = new Vector2(0.94f, showCount ? 0.62f : 0.56f);
        lblRect.offsetMin = Vector2.zero;
        lblRect.offsetMax = Vector2.zero;
        Text label = CreateText(lblObj, fallbackText, 16, FontStyle.Bold, TextAnchor.MiddleCenter, CozyMenuTheme.InkColor);
        label.enabled = iconSprite == null;

        // Sol üst köşe tuş numarası
        GameObject keyObj = new GameObject("KeyBadge");
        keyObj.transform.SetParent(rect, false);
        RectTransform keyRect = keyObj.AddComponent<RectTransform>();
        keyRect.anchorMin = new Vector2(0f, 1f);
        keyRect.anchorMax = new Vector2(0f, 1f);
        keyRect.pivot = new Vector2(0f, 1f);
        keyRect.anchoredPosition = new Vector2(10f, -7f);
        keyRect.sizeDelta = new Vector2(22f, 18f);
        Text cornerBadge = CreateText(keyObj, cornerKeyText, 15, FontStyle.Bold, TextAnchor.UpperLeft, CozyMenuTheme.InkColor);

        // Alt orta adet sayısı (tohum slotları için)
        Text countText = null;
        if (showCount)
        {
            GameObject countObj = new GameObject("Count");
            countObj.transform.SetParent(rect, false);
            RectTransform countRect = countObj.AddComponent<RectTransform>();
            countRect.anchorMin = new Vector2(0.10f, 0.10f);
            countRect.anchorMax = new Vector2(0.90f, 0.34f);
            countRect.offsetMin = Vector2.zero;
            countRect.offsetMax = Vector2.zero;
            countText = CreateText(countObj, "0", 17, FontStyle.Bold, TextAnchor.MiddleCenter, CozyMenuTheme.InkColor);
        }

        return new HotbarSlotUI
        {
            rect = rect,
            background = bg,
            iconImage = iconImg,
            fallbackLabel = label,
            cornerBadge = cornerBadge,
            countText = countText,
            accentDot = dotImg
        };
    }

    void BuildMinimalObjectiveBar(RectTransform parent)
    {
        objectiveRoot = new GameObject("MinimalObjectiveBar");
        objectiveRoot.transform.SetParent(parent, false);
        RectTransform rect = objectiveRoot.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(ObjectiveLeftMargin, -ObjectiveTopMargin);
        rect.sizeDelta = new Vector2(ObjectiveMaxWidth, 42f);

        Image bg = objectiveRoot.AddComponent<Image>();
        bg.sprite = roundedSquareSprite;
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.08f, 0.09f, 0.13f, 0.48f);
        bg.raycastTarget = false;

        GameObject txtObj = new GameObject("ObjectiveText");
        txtObj.transform.SetParent(rect, false);
        RectTransform txtRect = txtObj.AddComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = new Vector2(16f, 2f);
        txtRect.offsetMax = new Vector2(-16f, -2f);
        objectiveText = CreateText(txtObj, "", 19, FontStyle.Normal, TextAnchor.MiddleLeft, ObjectiveTextColor);
        objectiveText.horizontalOverflow = HorizontalWrapMode.Wrap;
        objectiveText.verticalOverflow = VerticalWrapMode.Overflow;
        objectiveText.lineSpacing = 1.08f;
    }

    void BuildQuestBanner(RectTransform parent)
    {
        Image paper = CozyMenuTheme.CreateImage(parent, "QuestBanner", Resources.Load<Sprite>("UI/InkPanel"), Color.white);
        RectTransform rect = paper.rectTransform;
        CozyMenuTheme.Place(rect, 0f, QuestBannerDefaultTop, QuestBannerWidth, QuestBannerHeight);

        questBanner = paper.gameObject.AddComponent<CanvasGroup>();
        questBanner.alpha = 0f;
        questBanner.interactable = false;
        questBanner.blocksRaycasts = false;

        questBannerIcon = CozyMenuTheme.CreateImage(rect, "Icon", null, Color.white);
        questBannerIcon.preserveAspect = true;
        CozyMenuTheme.Place(questBannerIcon.rectTransform, -295f, 20f, 84f, 84f);

        Text title = CozyMenuTheme.CreateText(rect, "GÖREV TAMAMLANDI", 33, TextAnchor.MiddleCenter, CozyMenuTheme.InkColor);
        title.fontStyle = FontStyle.Bold;
        CozyMenuTheme.Place(title.rectTransform, 32f, 16f, 560f, 46f);

        questBannerDetail = CozyMenuTheme.CreateText(rect, "", 23, TextAnchor.MiddleCenter, CozyMenuTheme.InkColor);
        CozyMenuTheme.Place(questBannerDetail.rectTransform, 32f, 66f, 560f, 38f);

        paper.gameObject.SetActive(false);
    }

    public static void CelebrateQuest(string detail, CropType crop)
    {
        CozyHUDManager hud = EnsureInstance();
        if (hud.questBanner == null) return;
        hud.questBannerDetail.text = detail;
        hud.questBannerIcon.sprite = hud.GetCropIcon(crop);
        hud.questBannerPending = true;
    }

    void UpdateQuestBanner()
    {
        if (questBanner == null) return;

        if (questBannerPending)
        {
            questBannerPending = false;
            questBannerTime = 0f;
            questBanner.gameObject.SetActive(true);
            FarmAudioManager.EnsureInstance().PlayQuestComplete();
        }
        if (questBannerTime < 0f) return;

        questBannerTime += Time.deltaTime;
        if (questBannerTime >= QuestBannerSeconds)
        {
            questBannerTime = -1f;
            questBanner.gameObject.SetActive(false);
            return;
        }

        // Dar ekranlarda sol üst görev paneliyle çakışmayı önle
        RectTransform bannerRect = (RectTransform)questBanner.transform;
        float targetTop = QuestBannerDefaultTop;
        if (objectiveRoot != null && objectiveRoot.activeSelf && hudCanvas != null)
        {
            RectTransform canvasRect = (RectTransform)hudCanvas.transform;
            RectTransform objRect = (RectTransform)objectiveRoot.transform;
            float canvasWidth = canvasRect != null ? canvasRect.rect.width : 1920f;
            float objRight = ObjectiveLeftMargin + objRect.sizeDelta.x;
            float bannerLeft = (canvasWidth - QuestBannerWidth) * 0.5f;
            if (objRight + 24f > bannerLeft)
            {
                targetTop = ObjectiveTopMargin + objRect.sizeDelta.y + 20f;
            }
        }
        CozyMenuTheme.Place(bannerRect, 0f, targetTop, QuestBannerWidth, QuestBannerHeight);

        questBanner.alpha = Mathf.Clamp01(Mathf.Min(questBannerTime * 5f, (QuestBannerSeconds - questBannerTime) * 2.5f));
        questBanner.transform.localScale = Vector3.one * PopScale(questBannerTime / 0.45f);
        questBannerIcon.transform.localScale = Vector3.one * PopScale((questBannerTime - 0.2f) / 0.45f);
    }

    // Hedef boyu biraz aşıp geri oturan açılma
    static float PopScale(float t)
    {
        t = Mathf.Clamp01(t) - 1f;
        return 1f + 2.7f * t * t * t + 1.7f * t * t;
    }

    void BuildNotificationPill(RectTransform parent)
    {
        GameObject pillObj = new GameObject("NotificationPill");
        pillObj.transform.SetParent(parent, false);
        RectTransform rect = pillObj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 204f);
        rect.sizeDelta = new Vector2(460f, 44f);

        Image bg = pillObj.AddComponent<Image>();
        bg.sprite = roundedSquareSprite;
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.09f, 0.10f, 0.15f, 0.88f);
        bg.raycastTarget = false;

        Shadow shadow = pillObj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.32f);
        shadow.effectDistance = new Vector2(0f, -3f);

        GameObject borderObj = new GameObject("Border");
        borderObj.transform.SetParent(rect, false);
        RectTransform borderRect = borderObj.AddComponent<RectTransform>();
        StretchFill(borderRect);
        Image borderImg = borderObj.AddComponent<Image>();
        borderImg.sprite = roundedFrameSprite;
        borderImg.type = Image.Type.Sliced;
        borderImg.color = new Color(1f, 0.86f, 0.46f, 0.55f);
        borderImg.raycastTarget = false;

        notificationGroup = pillObj.AddComponent<CanvasGroup>();
        notificationGroup.alpha = 0f;
        notificationGroup.interactable = false;
        notificationGroup.blocksRaycasts = false;
        pillObj.SetActive(false);

        GameObject txtObj = new GameObject("Text");
        txtObj.transform.SetParent(rect, false);
        RectTransform txtRect = txtObj.AddComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = new Vector2(18f, 4f);
        txtRect.offsetMax = new Vector2(-18f, -4f);
        notificationText = CreateText(txtObj, "", 20, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.93f, 0.62f, 1f));
        notificationText.horizontalOverflow = HorizontalWrapMode.Wrap;
        notificationText.verticalOverflow = VerticalWrapMode.Overflow;
    }

    Text CreateText(GameObject target, string content, int fontSize, FontStyle style, TextAnchor alignment, Color color)
    {
        Text txt = target.AddComponent<Text>();
        txt.font = uiFont;
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = CozyMenuTheme.Style(style);
        txt.alignment = alignment;
        txt.color = color;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;

        // Kâğıt üstündeki koyu yazı gölgeyle bulanıklaşır, ek kalınlıkla daha iyi okunur
        if (color == CozyMenuTheme.InkColor)
        {
            txt.fontStyle = style;
            return txt;
        }

        Shadow shadow = target.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
        shadow.effectDistance = new Vector2(1f, -1f);
        return txt;
    }

    static void StretchFill(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    bool CanOpenSeedPopup()
    {
        return ShouldShowHUD() && !PauseMenuManager.isPaused && !PlayerToolController.isInventoryOpen && Cursor.lockState != CursorLockMode.Locked;
    }

    void CloseSeedPopup(bool instant = false)
    {
        isHoveringSeedToolSlot = false;
        isHoveringSeedPopup = false;
        isSeedPopupOpen = false;
        seedPopupGraceTimer = 0f;

        if (seedPopupGroup != null)
        {
            seedPopupGroup.interactable = false;
            seedPopupGroup.blocksRaycasts = false;
            if (instant)
            {
                seedPopupProgress = 0f;
                seedPopupGroup.alpha = 0f;
                if (seedPopupPanel != null) seedPopupPanel.gameObject.SetActive(false);
            }
        }

        if (instant && seedPopupPanel != null)
        {
            seedPopupPanel.anchoredPosition = seedPopupClosedPos;
        }
    }

    public Sprite GetCropIcon(CropType cropType)
    {
        switch (cropType)
        {
            case CropType.Pumpkin: return pumpkinIcon != null ? pumpkinIcon : seedIcon;
            case CropType.Wheat: return wheatIcon != null ? wheatIcon : seedIcon;
            case CropType.Corn: return cornIcon != null ? cornIcon : seedIcon;
            default: return seedIcon;
        }
    }

    string GetSeedShortLabel(CropType cropType)
    {
        switch (cropType)
        {
            case CropType.Pumpkin: return "Kabak";
            case CropType.Wheat: return "Buğday";
            case CropType.Corn: return "Mısır";
            default: return "Tohum";
        }
    }

    void OnToolSlotClicked(PlayerToolController.Tool tool)
    {
        if (PauseMenuManager.isPaused || NPCDialogue.isDialogueActive || PlayerToolController.isInventoryOpen) return;
        PlayerToolController ptc = GetActiveToolController();
        if (ptc != null && !ptc.IsMovementLocked)
        {
            ptc.SetTool(ptc.currentTool == tool ? PlayerToolController.Tool.None : tool);
        }
    }

    void OnSeedPopupOptionClicked(CropType cropType)
    {
        if (PauseMenuManager.isPaused || NPCDialogue.isDialogueActive || PlayerToolController.isInventoryOpen) return;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetSelectedSeed(cropType);
        }

        PlayerToolController ptc = GetActiveToolController();
        if (ptc != null && !ptc.IsMovementLocked)
        {
            ptc.currentTool = PlayerToolController.Tool.Seeds;
        }

        UpdateHotbar();
        CloseSeedPopup(false);
    }

    public void ShowNotification(string message, float duration = 2.4f)
    {
        if (notificationText == null || string.IsNullOrEmpty(message)) return;
        notificationText.text = message;
        float rawW = notificationText.preferredWidth + 44f;
        float pillWidth = Mathf.Clamp(rawW, 360f, NotificationMaxWidth);
        TextGenerationSettings gen = notificationText.GetGenerationSettings(new Vector2(pillWidth - 36f, 0f));
        float textH = notificationText.cachedTextGeneratorForLayout.GetPreferredHeight(message, gen) / Mathf.Max(0.01f, notificationText.pixelsPerUnit);
        float pillHeight = Mathf.Max(44f, textH + 16f);
        ((RectTransform)notificationGroup.transform).sizeDelta = new Vector2(pillWidth, pillHeight);
        notificationHoldTimer = Mathf.Max(0.5f, duration);
        if (notificationGroup != null && !notificationGroup.gameObject.activeSelf)
        {
            notificationGroup.gameObject.SetActive(true);
        }
    }

    public void ShowInteractionPrompt(Object owner, string text, float progress01 = -1f)
    {
        if (interactionPromptRoot == null || interactionPromptText == null) return;

        if (!ShouldShowHUD() || PauseMenuManager.isPaused || PlayerToolController.isInventoryOpen)
        {
            ForceHideInteractionPrompt();
            return;
        }

        interactionPromptOwner = owner;
        interactionPromptText.text = text ?? "";

        bool showBar = progress01 >= 0f;
        if (interactionProgressTrack != null)
        {
            if (interactionProgressTrack.activeSelf != showBar)
                interactionProgressTrack.SetActive(showBar);
        }

        if (showBar && interactionProgressFill != null)
        {
            interactionProgressFill.fillAmount = Mathf.Clamp01(progress01);
        }

        if (interactionPromptRect != null)
        {
            float targetHeight = showBar ? 62f : 42f;
            float targetWidth = Mathf.Max(interactionPromptText.preferredWidth + 64f, 340f);
            interactionPromptRect.sizeDelta = new Vector2(targetWidth, targetHeight);
        }

        if (interactionPromptGroup != null)
        {
            interactionPromptGroup.interactable = false;
            interactionPromptGroup.blocksRaycasts = false;
        }

        if (!interactionPromptRoot.activeSelf)
        {
            interactionPromptRoot.SetActive(true);
        }
    }

    public void HideInteractionPrompt(Object owner)
    {
        if (interactionPromptRoot == null) return;

        if (owner == null || interactionPromptOwner == null || interactionPromptOwner == owner)
        {
            ForceHideInteractionPrompt();
        }
    }

    public void ForceHideInteractionPrompt()
    {
        interactionPromptOwner = null;
        if (interactionProgressTrack != null)
            interactionProgressTrack.SetActive(false);
        if (interactionPromptRoot != null && interactionPromptRoot.activeSelf)
            interactionPromptRoot.SetActive(false);
    }

    public void ShowHarvestPullProgress(float progress01, string label = "Çekip Koparılıyor...")
    {
        if (harvestPullRoot == null) return;

        if (!ShouldShowHUD() || PauseMenuManager.isPaused || PlayerToolController.isInventoryOpen)
        {
            HideHarvestPullProgress();
            return;
        }

        float p = Mathf.Clamp01(progress01);

        if (harvestPullText != null && !string.IsNullOrEmpty(label))
            harvestPullText.text = label;

        if (harvestPullFill != null)
        {
            harvestPullFill.fillAmount = p;
            harvestPullFill.color = Color.Lerp(
                new Color(0.98f, 0.80f, 0.34f, 0.96f),
                new Color(0.48f, 0.86f, 0.44f, 0.98f),
                p
            );
        }

        if (harvestPullGroup != null)
        {
            harvestPullGroup.interactable = false;
            harvestPullGroup.blocksRaycasts = false;
        }

        if (!harvestPullRoot.activeSelf)
            harvestPullRoot.SetActive(true);
    }

    public void HideHarvestPullProgress()
    {
        if (harvestPullFill != null)
            harvestPullFill.fillAmount = 0f;

        if (harvestPullRoot != null && harvestPullRoot.activeSelf)
            harvestPullRoot.SetActive(false);
    }

    bool ShouldShowHUD()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if (string.IsNullOrEmpty(sceneName) || sceneName == "MainMenu" || sceneName == "IntroScene")
            return false;

        if (NPCDialogue.isDialogueActive)
            return false;

        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping)
            return false;

        if (FlowerBloomCinematic.isCinematicActive)
            return false;

        if (EndingManager.isEndingActive)
            return false;

        return true;
    }

    void UpdateVisibility()
    {
        if (hudRoot == null) return;

        bool visible = ShouldShowHUD();
        if (hudRoot.activeSelf != visible)
            hudRoot.SetActive(visible);

        if (hudCanvasGroup != null)
        {
            bool interactive = visible && !PauseMenuManager.isPaused && !PlayerToolController.isInventoryOpen;
            hudCanvasGroup.interactable = interactive;
            hudCanvasGroup.blocksRaycasts = interactive;

            if (!interactive)
            {
                if (isSeedPopupOpen || seedPopupProgress > 0f)
                {
                    CloseSeedPopup(true);
                }
                ForceHideInteractionPrompt();
                HideHarvestPullProgress();
                reticleHasTarget = false;
                if (centerReticleRoot != null && centerReticleRoot.activeSelf)
                    centerReticleRoot.SetActive(false);
            }
        }
    }

    void Update()
    {
        UpdateVisibility();
        if (hudRoot == null || !hudRoot.activeSelf) return;

        if (interactionPromptRoot != null && interactionPromptRoot.activeSelf && interactionPromptOwner == null)
        {
            ForceHideInteractionPrompt();
        }

        // [H] tuşu ile sol üst minimal görev satırını aç/kapa
        if (!PauseMenuManager.isPaused && !PlayerToolController.isInventoryOpen && Input.GetKeyDown(KeyCode.H))
        {
            showObjectiveLine = !showObjectiveLine;
        }

        UpdateGauges();
        UpdateHotbar();
        UpdateSeedPopup();
        UpdateObjectiveBar();
        UpdateNotificationFade();
        UpdateQuestBanner();
        UpdateCenterReticle();
    }

    public void RefreshClockNow()
    {
        UpdateGauges();
    }

    void UpdateGauges()
    {
        GameManager gm = GameManager.Instance;
        float timeOfDay = gm != null ? gm.timeOfDay : 0.25f;
        int currentDay = gm != null ? gm.currentDay : 1;
        string timeStr = gm != null ? gm.GetTimeString() : "06:00";

        // Halka 1: Saat (gündüz sıcak sarı/turuncu, akşam serin mavi)
        if (clockRingFill != null)
        {
            clockRingFill.fillAmount = Mathf.Clamp01(timeOfDay);
            clockRingFill.color = EvaluateTimeRingColor(timeOfDay);
        }
        if (clockValueText != null)
        {
            clockValueText.text = timeStr;
        }

        // Halka 2: Gün (currentDay / 4f)
        if (dayRingFill != null)
        {
            dayRingFill.fillAmount = Mathf.Clamp01(currentDay / 4f);
            dayRingFill.color = DayRingColor;
        }
        if (dayValueText != null)
        {
            dayValueText.text = $"Gün {currentDay}";
        }

        // Halka 3: O günün hasat hedefi (ekin ikonu + "2/3"); hedef yoksa toplam hasat
        if (gm != null && gm.TryGetCropGoal(out CropType goalCrop, out int goalRequired))
        {
            int have = gm.GetCropCount(goalCrop);
            Color goalColor = CropUtility.GetDefaultMatureColor(goalCrop);
            if (cropRingFill != null)
            {
                cropRingFill.fillAmount = Mathf.Clamp01((float)have / goalRequired);
                cropRingFill.color = have >= goalRequired ? CropRingColor : goalColor;
            }
            if (cropValueText != null)
            {
                cropValueText.text = $"{Mathf.Min(have, goalRequired)}/{goalRequired}";
            }
            if (cropGaugeLabel != null) cropGaugeLabel.text = gm.GetCropDisplayName(goalCrop);
            if (cropGaugeIcon != null)
            {
                Sprite icon = GetCropIcon(goalCrop);
                if (icon != null) cropGaugeIcon.sprite = icon;
            }
        }
        else
        {
            if (cropRingFill != null)
            {
                cropRingFill.fillAmount = 0f;
                cropRingFill.color = CropRingColor;
            }
            if (cropValueText != null)
            {
                cropValueText.text = (gm != null ? gm.harvestedCrops : 0).ToString();
            }
            if (cropGaugeLabel != null) cropGaugeLabel.text = "Hasat";
            if (cropGaugeIcon != null)
            {
                Sprite icon = cropGoalIcon != null ? cropGoalIcon : seedIcon;
                if (icon != null) cropGaugeIcon.sprite = icon;
            }
        }

        // Halka 4: Su seviyesi (yumuşak Radial360 dolum + 0'da uyarı tonu)
        EnsureWaterSubscription();
        int curWater = gm != null ? gm.currentWater : 6;
        int maxWater = gm != null ? Mathf.Max(1, gm.maxWater) : 6;
        targetWaterFill = gm != null ? gm.GetWaterNormalized() : 1f;

        float lerpT = Mathf.Clamp01(Time.unscaledDeltaTime * 10f);
        displayedWaterFill = Mathf.Lerp(displayedWaterFill, targetWaterFill, lerpT);
        if (Mathf.Abs(displayedWaterFill - targetWaterFill) < 0.002f)
            displayedWaterFill = targetWaterFill;

        bool isEmpty = curWater <= 0;
        if (waterRingFill != null)
        {
            waterRingFill.fillAmount = displayedWaterFill;
            Color targetFillColor = isEmpty ? WaterEmptyRingColor : WaterRingColor;
            waterRingFill.color = Color.Lerp(waterRingFill.color, targetFillColor, lerpT);
        }

        if (waterTrackRing != null)
        {
            Color targetTrackColor = isEmpty ? WaterEmptyTrackColor : RingTrackColor;
            waterTrackRing.color = Color.Lerp(waterTrackRing.color, targetTrackColor, lerpT);
        }

        ApplyWaterText(curWater, maxWater);
    }

    Color EvaluateTimeRingColor(float timeOfDay)
    {
        float t = Mathf.Repeat(Mathf.Max(0f, timeOfDay), 1f);
        Color warmDay = new Color(1f, 0.80f, 0.32f, 0.96f);      // Sıcak sarı
        Color sunsetOrange = new Color(1f, 0.56f, 0.28f, 0.96f); // Akşamüstü turuncu
        Color coolNight = new Color(0.42f, 0.72f, 0.98f, 0.96f); // Serin gece mavisi

        // 06:00 (0.25) - 16:00 (0.67): sıcak sarı; 16:00 - 19:00 (0.79): turuncu -> serin mavi
        if (t >= 0.25f && t < 0.62f)
            return warmDay;
        if (t >= 0.62f && t < 0.74f)
            return Color.Lerp(warmDay, sunsetOrange, (t - 0.62f) / 0.12f);
        if (t >= 0.74f && t < 0.84f)
            return Color.Lerp(sunsetOrange, coolNight, (t - 0.74f) / 0.10f);
        if (t >= 0.18f && t < 0.25f)
            return Color.Lerp(coolNight, warmDay, (t - 0.18f) / 0.07f);

        return coolNight;
    }

    void UpdateHotbar()
    {
        PlayerToolController ptc = GetActiveToolController();
        GameManager gm = GameManager.Instance;

        PlayerToolController.Tool activeTool = ptc != null ? ptc.currentTool : PlayerToolController.Tool.None;
        CropType activeSeed = gm != null ? gm.selectedSeed : CropType.Pumpkin;
        if (activeSeed == CropType.None) activeSeed = CropType.Pumpkin;

        float dt = Time.unscaledDeltaTime;

        // Ana 4 temel alet slotu
        for (int i = 0; i < toolSlots.Length; i++)
        {
            HotbarSlotUI slot = toolSlots[i];
            if (slot == null) continue;

            bool isActive = activeTool != PlayerToolController.Tool.None && (int)activeTool == (i + 1);
            slot.background.color = isActive ? SlotPaperActive : SlotPaper;

            // 2. slot (Tohum): aktif seçili tohumun ikonu/rengi/kısaltması ve kalan adedi
            if (i == 1)
            {
                Sprite activeSeedSprite = GetCropIcon(activeSeed);
                bool hasIcon = activeSeedSprite != null;

                if (slot.iconImage != null)
                {
                    slot.iconImage.sprite = activeSeedSprite;
                    slot.iconImage.enabled = hasIcon;
                }
                if (slot.accentDot != null)
                {
                    slot.accentDot.color = CropUtility.GetDefaultMatureColor(activeSeed);
                    slot.accentDot.enabled = !hasIcon;
                }
                if (slot.fallbackLabel != null)
                {
                    slot.fallbackLabel.text = GetSeedShortLabel(activeSeed);
                    slot.fallbackLabel.enabled = !hasIcon;
                }
                if (slot.countText != null)
                {
                    int activeSeedCount = gm != null ? gm.GetSeedCount(activeSeed) : 0;
                    slot.countText.text = activeSeedCount.ToString();
                    slot.countText.color = activeSeedCount > 0 ? CozyMenuTheme.InkColor : SlotEmptyCountColor;
                }
            }

            Vector3 targetScale = isActive ? Vector3.one * activeSlotScale : Vector3.one;
            slot.rect.localScale = Vector3.Lerp(slot.rect.localScale, targetScale, dt * slotScaleSpeed);
        }

        // Üst açılır paneldeki 3 tohum seçeneği
        CropType[] crops = CropUtility.AllCrops;
        for (int i = 0; i < seedPopupSlots.Length && i < crops.Length; i++)
        {
            HotbarSlotUI slot = seedPopupSlots[i];
            if (slot == null) continue;

            CropType cropType = crops[i];
            int count = gm != null ? gm.GetSeedCount(cropType) : 0;
            bool isSelectedSeed = cropType == activeSeed;

            slot.background.color = isSelectedSeed ? SlotPaperActive : SlotPaper;

            if (slot.countText != null)
            {
                slot.countText.text = count.ToString();
                slot.countText.color = count > 0 ? CozyMenuTheme.InkColor : SlotEmptyCountColor;
            }

            Vector3 targetScale = isSelectedSeed ? Vector3.one * 1.06f : Vector3.one;
            slot.rect.localScale = Vector3.Lerp(slot.rect.localScale, targetScale, dt * slotScaleSpeed);
        }
    }

    void UpdateSeedPopup()
    {
        if (seedPopupGroup == null || seedPopupPanel == null) return;

        if (!CanOpenSeedPopup())
        {
            CloseSeedPopup(true);
            return;
        }

        float dt = Time.unscaledDeltaTime;

        if (isHoveringSeedToolSlot || isHoveringSeedPopup)
        {
            isSeedPopupOpen = true;
            seedPopupGraceTimer = SeedPopupCloseGraceSeconds;
        }
        else if (isSeedPopupOpen)
        {
            seedPopupGraceTimer -= dt;
            if (seedPopupGraceTimer <= 0f)
            {
                isSeedPopupOpen = false;
                seedPopupGraceTimer = 0f;
            }
        }

        float targetProgress = isSeedPopupOpen ? 1f : 0f;
        float speed = isSeedPopupOpen ? 10f : 8f;
        seedPopupProgress = Mathf.MoveTowards(seedPopupProgress, targetProgress, dt * speed);

        bool shouldShowPopupObject = isSeedPopupOpen || seedPopupProgress > 0.001f;
        if (seedPopupPanel.gameObject.activeSelf != shouldShowPopupObject)
        {
            seedPopupPanel.gameObject.SetActive(shouldShowPopupObject);
        }

        seedPopupGroup.alpha = seedPopupProgress;
        seedPopupGroup.interactable = isSeedPopupOpen;
        seedPopupGroup.blocksRaycasts = isSeedPopupOpen;

        // Yumuşak yukarı açılma efekti (ease-out)
        float eased = 1f - (1f - seedPopupProgress) * (1f - seedPopupProgress);
        seedPopupPanel.anchoredPosition = Vector2.Lerp(seedPopupClosedPos, seedPopupOpenPos, eased);
    }

    void UpdateObjectiveBar()
    {
        if (objectiveRoot == null) return;

        if (objectiveRoot.activeSelf != showObjectiveLine)
            objectiveRoot.SetActive(showObjectiveLine);

        if (!showObjectiveLine || objectiveText == null) return;

        string obj = GameManager.Instance != null
            ? GameManager.Instance.GetCurrentObjective()
            : "Çiftlikle ilgilen ve kasabayı keşfet.";

        string singleLine = obj.Replace("\r\n", " — ").Replace("\n", " — ");

        // Aktif yan görevler ana görevin altında kısa satırlar olarak
        string sideLines = "";
        int sideCount = 0;
        foreach (QuestJournal.SideQuest q in QuestJournal.GetSideQuests())
        {
            if (!q.unlocked || q.done) continue;
            if (q.id == "evening_town_walk") continue; // Aşağıda her zaman görünür şekilde eklenir
            if (++sideCount > 3) break; // hepsi günlükte [J]
            sideLines += $"\n<size=18><color=#E6DDCBF2>    ·  {q.shortTitle}  {q.progress}/{q.target}</color></size>";
        }
        if (NightTownGuideController.IsGuideActive)
        {
            sideLines += $"\n<size=18><color=#FFD888F2>    ·  {NightTownGuideController.OptionalObjectiveText}</color></size>";
        }
        string hint = sideLines.Length > 0 ? "   [H]  ·  Günlük [J]" : "   [H]";
        objectiveText.text = $"•  {singleLine}{hint}{sideLines}";

        // Görev değişince veya sayaç ilerleyince satır kısa süre altın renginde parlar
        if (lastObjective != singleLine)
        {
            if (lastObjective.Length > 0) objectiveFlash = 1f;
            lastObjective = singleLine;
        }
        objectiveFlash = Mathf.MoveTowards(objectiveFlash, 0f, Time.deltaTime / 1.8f);
        objectiveText.color = Color.Lerp(ObjectiveTextColor, CozyMenuTheme.AccentColor, objectiveFlash);
        objectiveRoot.transform.localScale = Vector3.one * (1f + 0.03f * objectiveFlash * objectiveFlash);

        float singleLineWidth = objectiveText.preferredWidth + 32f;
        float panelWidth = Mathf.Clamp(singleLineWidth, 260f, ObjectiveMaxWidth);
        float textWidth = Mathf.Max(120f, panelWidth - 32f);
        TextGenerationSettings gen = objectiveText.GetGenerationSettings(new Vector2(textWidth, 0f));
        float wrappedHeight = objectiveText.cachedTextGeneratorForLayout.GetPreferredHeight(objectiveText.text, gen) / Mathf.Max(0.01f, objectiveText.pixelsPerUnit);
        float panelHeight = Mathf.Max(42f, wrappedHeight + 18f);
        ((RectTransform)objectiveRoot.transform).sizeDelta = new Vector2(panelWidth, panelHeight);
    }

    void UpdateNotificationFade()
    {
        if (notificationGroup == null) return;

        float dt = Time.deltaTime;
        if (notificationHoldTimer > 0f)
        {
            notificationHoldTimer -= dt;
            notificationAlpha = Mathf.MoveTowards(notificationAlpha, 1f, dt * 5f);
        }
        else
        {
            notificationAlpha = Mathf.MoveTowards(notificationAlpha, 0f, dt * 2.4f);
        }

        notificationGroup.alpha = notificationAlpha;
        notificationGroup.interactable = false;
        notificationGroup.blocksRaycasts = false;

        bool pillVisible = notificationAlpha > 0.001f;
        if (notificationGroup.gameObject.activeSelf != pillVisible)
        {
            notificationGroup.gameObject.SetActive(pillVisible);
        }

        if (pillVisible)
        {
            float targetY = 132f;
            if (harvestPullRoot != null && harvestPullRoot.activeSelf)
                targetY = 268f;
            else if ((interactionPromptRoot != null && interactionPromptRoot.activeSelf) || isSeedPopupOpen)
                targetY = 204f;

            RectTransform pillRect = (RectTransform)notificationGroup.transform;
            Vector2 pos = pillRect.anchoredPosition;
            pos.x = 0f;
            pos.y = Mathf.Lerp(pos.y, targetY, Mathf.Clamp01(Time.unscaledDeltaTime * 14f));
            pillRect.anchoredPosition = pos;
        }
    }
}
