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

    // Sol alt 3 dairesel gösterge
    private Image clockRingFill;
    private Text clockValueText;
    private Image dayRingFill;
    private Text dayValueText;
    private Image cropRingFill;
    private Text cropValueText;

    // Alt orta 7 slotlu hotbar (4 alet + 3 tohum)
    private class HotbarSlotUI
    {
        public RectTransform rect;
        public Image background;
        public Image border;
        public Image iconImage;
        public Text fallbackLabel;
        public Text cornerBadge;
        public Text countText;
        public Image accentDot;
    }

    private readonly HotbarSlotUI[] toolSlots = new HotbarSlotUI[4];
    private readonly HotbarSlotUI[] seedSlots = new HotbarSlotUI[3];

    // Sol üst minimal görev satırı
    private GameObject objectiveRoot;
    private Text objectiveText;

    // Üst orta bildirim hapı (fade-in / fade-out)
    private CanvasGroup notificationGroup;
    private Text notificationText;
    private float notificationHoldTimer = 0f;
    private float notificationAlpha = 0f;

    // Renk paleti (Cozy Minimalist)
    private static readonly Color InnerCircleColor = new Color(0.08f, 0.09f, 0.13f, 0.80f);
    private static readonly Color RingTrackColor = new Color(1f, 1f, 1f, 0.14f);
    private static readonly Color DayRingColor = new Color(0.98f, 0.72f, 0.30f, 0.96f);
    private static readonly Color CropRingColor = new Color(0.46f, 0.86f, 0.56f, 0.96f);
    private static readonly Color SlotBgInactive = new Color(0.88f, 0.90f, 0.95f, 0.22f);
    private static readonly Color SlotBgActive = new Color(0.98f, 0.96f, 0.90f, 0.44f);
    private static readonly Color SlotBorderInactive = new Color(1f, 1f, 1f, 0.34f);
    private static readonly Color SlotBorderActive = new Color(1f, 0.86f, 0.44f, 0.98f);
    private static readonly Color SlotBorderSubtleSelected = new Color(1f, 0.86f, 0.44f, 0.62f);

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

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this)
            Instance = null;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureSceneEventSystem();
        UpdateVisibility();
    }

    void EnsureSceneEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;

        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<StandaloneInputModule>();
    }

    void LoadUIFont()
    {
        try
        {
            uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Tahoma" }, 24);
        }
        catch
        {
            uiFont = null;
        }

        if (uiFont == null)
        {
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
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
        BuildMinimalObjectiveBar(rootRect);
        BuildNotificationPill(rootRect);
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
        rect.sizeDelta = new Vector2(310f, 104f);

        float gaugeSize = 86f;
        float spacing = 102f;

        CreateCircularGauge(rect, "ClockGauge", new Vector2(0f, 0f), gaugeSize, clockIcon, "Saat", new Color(1f, 0.80f, 0.35f, 0.96f), out clockRingFill, out clockValueText);
        CreateCircularGauge(rect, "DayGauge", new Vector2(spacing, 0f), gaugeSize, dayIcon, "Gün", DayRingColor, out dayRingFill, out dayValueText);
        CreateCircularGauge(rect, "CropGauge", new Vector2(spacing * 2f, 0f), gaugeSize, cropGoalIcon, "Ekin", CropRingColor, out cropRingFill, out cropValueText);
    }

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

        // Koyu yarı saydam iç daire + hafif gölge
        Image innerBg = gaugeObj.AddComponent<Image>();
        innerBg.sprite = circleSprite;
        innerBg.color = InnerCircleColor;
        innerBg.raycastTarget = false;

        Shadow shadow = gaugeObj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
        shadow.effectDistance = new Vector2(0f, -3f);

        // Arka halka izi
        GameObject trackObj = new GameObject("TrackRing");
        trackObj.transform.SetParent(rect, false);
        RectTransform trackRect = trackObj.AddComponent<RectTransform>();
        StretchFill(trackRect);
        Image trackImg = trackObj.AddComponent<Image>();
        trackImg.sprite = ringSprite;
        trackImg.color = RingTrackColor;
        trackImg.raycastTarget = false;

        // Parlak renkli Radial360 dolgu halkası
        GameObject fillObj = new GameObject("FillRing");
        fillObj.transform.SetParent(rect, false);
        RectTransform fillRect = fillObj.AddComponent<RectTransform>();
        StretchFill(fillRect);
        fillRingImage = fillObj.AddComponent<Image>();
        fillRingImage.sprite = ringSprite;
        fillRingImage.color = ringColor;
        fillRingImage.type = Image.Type.Filled;
        fillRingImage.fillMethod = Image.FillMethod.Radial360;
        fillRingImage.fillOrigin = (int)Image.Origin360.Top;
        fillRingImage.fillClockwise = true;
        fillRingImage.fillAmount = 1f;
        fillRingImage.raycastTarget = false;

        // Opsiyonel üst mini ikon
        if (optionalIcon != null)
        {
            GameObject iconObj = new GameObject("Icon");
            iconObj.transform.SetParent(rect, false);
            RectTransform iconRect = iconObj.AddComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0.5f, 0.72f);
            iconRect.anchorMax = new Vector2(0.5f, 0.72f);
            iconRect.sizeDelta = new Vector2(20f, 20f);
            Image iconImg = iconObj.AddComponent<Image>();
            iconImg.sprite = optionalIcon;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
        }

        // Ortadaki ana değer
        GameObject valObj = new GameObject("Value");
        valObj.transform.SetParent(rect, false);
        RectTransform valRect = valObj.AddComponent<RectTransform>();
        valRect.anchorMin = new Vector2(0.12f, 0.28f);
        valRect.anchorMax = new Vector2(0.88f, 0.74f);
        valRect.offsetMin = Vector2.zero;
        valRect.offsetMax = Vector2.zero;
        centerText = CreateText(valObj, "", 20, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);

        // Alt küçük etiket
        GameObject subObj = new GameObject("SubLabel");
        subObj.transform.SetParent(rect, false);
        RectTransform subRect = subObj.AddComponent<RectTransform>();
        subRect.anchorMin = new Vector2(0.15f, 0.10f);
        subRect.anchorMax = new Vector2(0.85f, 0.30f);
        subRect.offsetMin = Vector2.zero;
        subRect.offsetMax = Vector2.zero;
        CreateText(subObj, subLabel, 11, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.85f, 0.87f, 0.92f, 0.80f));
    }

    void BuildHotbar(RectTransform parent)
    {
        float slotSize = 76f;
        float gap = 10f;
        float groupGap = 16f;
        float totalWidth = (slotSize * 7f) + (gap * 5f) + groupGap;

        GameObject hotbarObj = new GameObject("Hotbar");
        hotbarObj.transform.SetParent(parent, false);
        RectTransform rect = hotbarObj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 32f);
        rect.sizeDelta = new Vector2(totalWidth, slotSize);

        string[] toolLabels = { "Çapa", "Tohum", "Sulama", "Orak" };
        Sprite[] toolIcons = { hoeIcon, seedIcon, wateringCanIcon, scytheIcon };
        Color[] toolAccents =
        {
            new Color(0.82f, 0.72f, 0.56f, 0.9f),
            new Color(0.60f, 0.88f, 0.52f, 0.9f),
            new Color(0.45f, 0.78f, 0.98f, 0.9f),
            new Color(0.92f, 0.74f, 0.42f, 0.9f)
        };

        float x = 0f;
        for (int i = 0; i < 4; i++)
        {
            int toolIndex = i + 1;
            toolSlots[i] = CreateHotbarSlot(
                rect,
                $"ToolSlot_{toolIndex}",
                x,
                slotSize,
                toolIcons[i],
                toolLabels[i],
                toolIndex.ToString(),
                false,
                toolAccents[i],
                () => OnToolSlotClicked((PlayerToolController.Tool)toolIndex)
            );
            x += slotSize + (i == 3 ? groupGap : gap);
        }

        CropType[] crops = CropUtility.AllCrops;
        string[] seedShortLabels = { "Kabak", "Buğday", "Mısır" };
        Sprite[] seedIcons = { pumpkinIcon, wheatIcon, cornIcon };

        for (int i = 0; i < crops.Length; i++)
        {
            CropType cropType = crops[i];
            seedSlots[i] = CreateHotbarSlot(
                rect,
                $"SeedSlot_{cropType}",
                x,
                slotSize,
                seedIcons[i],
                seedShortLabels[i],
                "",
                true,
                CropUtility.GetDefaultMatureColor(cropType),
                () => OnSeedSlotClicked(cropType)
            );
            x += slotSize + gap;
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

        // Yarı saydam buzlu yuvarlatılmış kare zemin + hafif gölge
        Image bg = slotObj.AddComponent<Image>();
        bg.sprite = roundedSquareSprite;
        bg.type = Image.Type.Sliced;
        bg.color = SlotBgInactive;

        Shadow shadow = slotObj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.30f);
        shadow.effectDistance = new Vector2(0f, -3f);

        Button btn = slotObj.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(onClick);

        // İnce açık çerçeve
        GameObject borderObj = new GameObject("Border");
        borderObj.transform.SetParent(rect, false);
        RectTransform borderRect = borderObj.AddComponent<RectTransform>();
        StretchFill(borderRect);
        Image borderImg = borderObj.AddComponent<Image>();
        borderImg.sprite = roundedFrameSprite;
        borderImg.type = Image.Type.Sliced;
        borderImg.color = SlotBorderInactive;
        borderImg.raycastTarget = false;

        // Opsiyonel 2D Sprite ikon
        GameObject iconObj = new GameObject("Icon");
        iconObj.transform.SetParent(rect, false);
        RectTransform iconRect = iconObj.AddComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0.18f, showCount ? 0.28f : 0.18f);
        iconRect.anchorMax = new Vector2(0.82f, 0.84f);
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
        Text label = CreateText(lblObj, fallbackText, 13, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        label.enabled = iconSprite == null;

        // Sol üst köşe tuş numarası
        GameObject keyObj = new GameObject("KeyBadge");
        keyObj.transform.SetParent(rect, false);
        RectTransform keyRect = keyObj.AddComponent<RectTransform>();
        keyRect.anchorMin = new Vector2(0f, 1f);
        keyRect.anchorMax = new Vector2(0f, 1f);
        keyRect.pivot = new Vector2(0f, 1f);
        keyRect.anchoredPosition = new Vector2(7f, -5f);
        keyRect.sizeDelta = new Vector2(22f, 18f);
        Text cornerBadge = CreateText(keyObj, cornerKeyText, 12, FontStyle.Bold, TextAnchor.UpperLeft, new Color(0.95f, 0.95f, 0.98f, 0.85f));

        // Alt orta adet sayısı (tohum slotları için)
        Text countText = null;
        if (showCount)
        {
            GameObject countObj = new GameObject("Count");
            countObj.transform.SetParent(rect, false);
            RectTransform countRect = countObj.AddComponent<RectTransform>();
            countRect.anchorMin = new Vector2(0.10f, 0.04f);
            countRect.anchorMax = new Vector2(0.90f, 0.28f);
            countRect.offsetMin = Vector2.zero;
            countRect.offsetMax = Vector2.zero;
            countText = CreateText(countObj, "0", 13, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        }

        return new HotbarSlotUI
        {
            rect = rect,
            background = bg,
            border = borderImg,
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
        rect.anchoredPosition = new Vector2(28f, -22f);
        rect.sizeDelta = new Vector2(640f, 36f);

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
        objectiveText = CreateText(txtObj, "", 14, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(0.96f, 0.95f, 0.90f, 0.95f));
    }

    void BuildNotificationPill(RectTransform parent)
    {
        GameObject pillObj = new GameObject("NotificationPill");
        pillObj.transform.SetParent(parent, false);
        RectTransform rect = pillObj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -28f);
        rect.sizeDelta = new Vector2(420f, 44f);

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

        GameObject txtObj = new GameObject("Text");
        txtObj.transform.SetParent(rect, false);
        RectTransform txtRect = txtObj.AddComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = new Vector2(18f, 4f);
        txtRect.offsetMax = new Vector2(-18f, -4f);
        notificationText = CreateText(txtObj, "", 16, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.93f, 0.62f, 1f));
    }

    Text CreateText(GameObject target, string content, int fontSize, FontStyle style, TextAnchor alignment, Color color)
    {
        Text txt = target.AddComponent<Text>();
        txt.font = uiFont;
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.alignment = alignment;
        txt.color = color;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;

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

    void OnToolSlotClicked(PlayerToolController.Tool tool)
    {
        if (PauseMenuManager.isPaused || NPCDialogue.isDialogueActive || PlayerToolController.isInventoryOpen) return;
        if (PlayerToolController.Instance != null)
        {
            PlayerToolController.Instance.currentTool = tool;
        }
    }

    void OnSeedSlotClicked(CropType cropType)
    {
        if (PauseMenuManager.isPaused || NPCDialogue.isDialogueActive || PlayerToolController.isInventoryOpen) return;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetSelectedSeed(cropType);
        }

        if (PlayerToolController.Instance != null)
        {
            PlayerToolController.Instance.currentTool = PlayerToolController.Tool.Seeds;
        }
    }

    public void ShowNotification(string message, float duration = 2.4f)
    {
        if (notificationText == null || string.IsNullOrEmpty(message)) return;
        notificationText.text = message;
        notificationHoldTimer = Mathf.Max(0.5f, duration);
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
        }
    }

    void Update()
    {
        UpdateVisibility();
        if (hudRoot == null || !hudRoot.activeSelf) return;

        // [H] tuşu ile sol üst minimal görev satırını aç/kapa
        if (!PauseMenuManager.isPaused && !PlayerToolController.isInventoryOpen && Input.GetKeyDown(KeyCode.H))
        {
            showObjectiveLine = !showObjectiveLine;
        }

        UpdateGauges();
        UpdateHotbar();
        UpdateObjectiveBar();
        UpdateNotificationFade();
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
            dayValueText.text = $"G{currentDay}";
        }

        // Halka 3: Hasat / O günkü hedef
        int displayCount = 0;
        float fillRatio = 0f;

        if (gm != null)
        {
            if (currentDay == 2 && !gm.hasDeliveredPumpkins)
            {
                displayCount = gm.GetCropCount(CropType.Pumpkin);
                fillRatio = Mathf.Clamp01(displayCount / 3f);
            }
            else if (currentDay == 3 && !gm.hasResolvedFlourArgument)
            {
                displayCount = gm.GetCropCount(CropType.Wheat);
                fillRatio = Mathf.Clamp01(displayCount / 3f);
            }
            else if (currentDay == 4 && !gm.hasStartedCarnival)
            {
                displayCount = gm.GetCropCount(CropType.Corn);
                fillRatio = Mathf.Clamp01(displayCount / 3f);
            }
            else
            {
                displayCount = gm.harvestedCrops;
                fillRatio = Mathf.Clamp01(displayCount / 3f);
            }
        }

        if (cropRingFill != null)
        {
            cropRingFill.fillAmount = fillRatio;
            cropRingFill.color = CropRingColor;
        }
        if (cropValueText != null)
        {
            cropValueText.text = displayCount.ToString();
        }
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
        PlayerToolController ptc = PlayerToolController.Instance;
        GameManager gm = GameManager.Instance;

        PlayerToolController.Tool activeTool = ptc != null ? ptc.currentTool : PlayerToolController.Tool.Hoe;
        CropType activeSeed = gm != null ? gm.selectedSeed : CropType.Pumpkin;

        float dt = Time.unscaledDeltaTime;

        // İlk 4 slot: Aletler
        for (int i = 0; i < toolSlots.Length; i++)
        {
            HotbarSlotUI slot = toolSlots[i];
            if (slot == null) continue;

            bool isActive = (int)activeTool == (i + 1);
            slot.background.color = isActive ? SlotBgActive : SlotBgInactive;
            slot.border.color = isActive ? SlotBorderActive : SlotBorderInactive;

            Vector3 targetScale = isActive ? Vector3.one * activeSlotScale : Vector3.one;
            slot.rect.localScale = Vector3.Lerp(slot.rect.localScale, targetScale, dt * slotScaleSpeed);
        }

        // Sonraki 3 slot: Tohumlar (Balkabağı, Buğday, Mısır)
        CropType[] crops = CropUtility.AllCrops;
        for (int i = 0; i < seedSlots.Length && i < crops.Length; i++)
        {
            HotbarSlotUI slot = seedSlots[i];
            if (slot == null) continue;

            CropType cropType = crops[i];
            int count = gm != null ? gm.GetSeedCount(cropType) : 0;
            bool isSelectedSeed = cropType == activeSeed;
            bool isFullyActive = isSelectedSeed && activeTool == PlayerToolController.Tool.Seeds;

            slot.background.color = isFullyActive ? SlotBgActive : SlotBgInactive;
            slot.border.color = isFullyActive
                ? SlotBorderActive
                : (isSelectedSeed ? SlotBorderSubtleSelected : SlotBorderInactive);

            if (slot.cornerBadge != null)
            {
                slot.cornerBadge.text = isSelectedSeed ? "Q" : "";
            }

            if (slot.countText != null)
            {
                slot.countText.text = count.ToString();
                slot.countText.color = count > 0 ? Color.white : new Color(1f, 0.55f, 0.55f, 0.95f);
            }

            Vector3 targetScale = isFullyActive ? Vector3.one * activeSlotScale : Vector3.one;
            slot.rect.localScale = Vector3.Lerp(slot.rect.localScale, targetScale, dt * slotScaleSpeed);
        }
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
        objectiveText.text = $"•  {singleLine}   [H]";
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
    }
}
