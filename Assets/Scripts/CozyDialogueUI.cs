using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class CozyDialogueUI : MonoBehaviour
{
    public static CozyDialogueUI Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.isOpen;

    [Serializable]
    public class PortraitFramingOverride
    {
        public string textureNameContains;
        [Range(1f, 3f)] public float zoom = 1.85f;
        [Range(-0.5f, 0.5f)]
        [Tooltip("Maske yüksekliğine oranla dikey kaydırma. Pozitif değer görseli yukarı kaydırır (üst boşluğu azaltır).")]
        public float offsetY = 0f;
    }

    [Header("Daktilo Ayarları")]
    public float charactersPerSecond = 52f;

    [Header("Portre Kadraj Ayarları (Tam Boy -> Belden Yukarı)")]
    public List<PortraitFramingOverride> portraitFramingOverrides = new List<PortraitFramingOverride>
    {
        new PortraitFramingOverride { textureNameContains = "anne", zoom = 1.85f, offsetY = 0.03f },
        new PortraitFramingOverride { textureNameContains = "mother", zoom = 1.85f, offsetY = 0.03f },
        new PortraitFramingOverride { textureNameContains = "küçük kız", zoom = 1.90f, offsetY = 0.18f },
        new PortraitFramingOverride { textureNameContains = "kucuk kiz", zoom = 1.90f, offsetY = 0.18f },
        new PortraitFramingOverride { textureNameContains = "kız", zoom = 1.90f, offsetY = 0.18f },
        new PortraitFramingOverride { textureNameContains = "kiz", zoom = 1.90f, offsetY = 0.18f },
        new PortraitFramingOverride { textureNameContains = "daughter", zoom = 1.90f, offsetY = 0.18f },
        new PortraitFramingOverride { textureNameContains = "girl", zoom = 1.90f, offsetY = 0.18f },
        new PortraitFramingOverride { textureNameContains = "npc_kırmızı", zoom = 1.85f, offsetY = 0.02f },
        new PortraitFramingOverride { textureNameContains = "npc_kirmizi", zoom = 1.85f, offsetY = 0.02f },
        new PortraitFramingOverride { textureNameContains = "npc_sarı", zoom = 1.85f, offsetY = 0.02f },
        new PortraitFramingOverride { textureNameContains = "npc_sari", zoom = 1.85f, offsetY = 0.02f },
        new PortraitFramingOverride { textureNameContains = "npc_siyah", zoom = 1.85f, offsetY = 0.02f }
    };

    private static readonly Color PanelBgColor = new Color(0.085f, 0.076f, 0.068f, 0.92f);
    private static readonly Color PanelBorderColor = new Color(0.95f, 0.88f, 0.74f, 0.46f);
    private static readonly Color BadgeBgColor = new Color(0.155f, 0.130f, 0.105f, 0.96f);
    private static readonly Color BadgeBorderColor = new Color(0.97f, 0.84f, 0.56f, 0.65f);
    private static readonly Color SpeakerTextColor = new Color(0.99f, 0.87f, 0.57f, 1f);
    private static readonly Color BodyTextColor = new Color(0.96f, 0.94f, 0.90f, 1f);
    private static readonly Color HintTextColor = new Color(0.84f, 0.80f, 0.72f, 0.9f);
    private static readonly Color ActivePortraitColor = Color.white;
    private static readonly Color DimPortraitColor = new Color(0.52f, 0.49f, 0.46f, 0.86f);
    private static readonly Color NeutralPortraitColor = new Color(0.75f, 0.72f, 0.68f, 0.92f);

    private static readonly Regex SpeakerHeaderRegex = new Regex(
        @"^\s*(?:<b>)?\s*([^<\r\n:]{1,42}):\s*(?:</b>)?\s*(?:\r?\n|\s)+",
        RegexOptions.Compiled
    );

    private GameObject dialogueRoot;
    private CanvasGroup rootCanvasGroup;
    private Sprite roundedPanelSprite;

    // Portre yuvaları (RectMask2D çerçeve içinde Texture2D için RawImage, Sprite için Image)
    private RectTransform leftPortraitRect;
    private RawImage leftPortraitRaw;
    private Image leftPortraitImg;
    private RectTransform rightPortraitRect;
    private RawImage rightPortraitRaw;
    private Image rightPortraitImg;

    private const float DefaultPortraitHeightRatio = 0.55f;
    private const float PortraitFrameWidth = 410f;
    private const float PortraitFrameHeight = 590f;
    private const float PortraitCornerMarginX = 16f;
    private const float ActivePortraitScale = 1.03f;
    private const float DimPortraitScale = 0.97f;

    // Diyalog kutusu bileşenleri
    private GameObject speakerBadgeObj;
    private RectTransform speakerBadgeRect;
    private Text speakerNameText;
    private Text bodyText;
    private Text continueHintText;
    private RectTransform panelRect;

    private const float PanelWidth = 1320f;
    private const float PanelMinHeight = 212f;
    private const float PanelMaxHeight = 330f;
    private const float PanelBottom = 40f;
    private const float BodyMarginX = 80f; // gövde metninin iki yan boşluğu + çerçeve
    private const float BodyMarginY = 78f; // rozet ve devam ipucu payı + çerçeve
    private const int BodyFontSize = 26;
    private const int BodyMinFontSize = 20;
    private const float OpenDuration = 0.16f;
    private float openProgress = 1f;

    // Çalışma anı durumları
    private bool isOpen = false;
    private string currentSpeaker = "";
    private bool currentLineHasWords = false;
    private float lineCompletedAt = 0f;

    // Karşıdaki karakter şu an konuşuyor mu? Ölüm'ün sırasında, "..." satırlarında ve satır bitince susar.
    // speaker verilirse yalnızca o kişinin satırlarında true döner.
    public static bool IsNpcSpeaking(string speaker = null)
    {
        if (!IsOpen || !Instance.currentLineHasWords) return false;
        string current = NormalizeTurkish((Instance.currentSpeaker ?? "").ToLowerInvariant());
        if (current.Contains("olum") || current.Contains("azrail") || current.Contains("death")) return false;
        if (!string.IsNullOrEmpty(speaker))
        {
            string target = NormalizeTurkish(speaker.ToLowerInvariant());
            if (!current.Contains(target)) return false;
        }
        return !Instance.isCurrentLineComplete || Time.unscaledTime - Instance.lineCompletedAt < 1.2f;
    }
    private string[] currentLines;
    private int currentLineIndex = 0;
    private Action onCompleteCallback;
    private int openedFrameCount = -1;

    private string activeLeftKey = "Eski Fener Bekçisi";
    private string activeRightKey = "Ölüm";
    private bool hasLeftPortrait = false;
    private bool hasRightPortrait = false;

    private Sprite dialogueMotherPortrait;
    private Sprite dialogueGirlPortrait;
    private Sprite dialogueDeathPortrait;
    private Texture2D baseLeftTexture;
    private Texture2D baseRightTexture;
    private Sprite baseLeftSprite;
    private Sprite baseRightSprite;
    private float currentPortraitHeightRatio = DefaultPortraitHeightRatio;
    private float currentLeftOffsetX = 0f;
    private float currentRightOffsetX = 0f;

    private Color targetLeftPortraitColor = Color.white;
    private Color targetRightPortraitColor = Color.white;
    private Vector3 targetLeftPortraitScale = Vector3.one;
    private Vector3 targetRightPortraitScale = Vector3.one;

    // Daktilo durumu
    private string currentFullBody = "";
    private int totalVisibleChars = 0;
    private float revealedCharsFloat = 0f;
    private int lastRenderedChars = -1;
    private bool isCurrentLineComplete = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
    }

    public static CozyDialogueUI EnsureInstance()
    {
        if (Instance != null) return Instance;

        CozyDialogueUI existing = FindAnyObjectByType<CozyDialogueUI>();
        if (existing != null)
        {
            Instance = existing;
            if (existing.transform.parent != null) existing.transform.SetParent(null);
            DontDestroyOnLoad(existing.gameObject);
            return Instance;
        }

        GameObject host = new GameObject("CozyDialogueUI");
        Instance = host.AddComponent<CozyDialogueUI>();
        DontDestroyOnLoad(host);
        return Instance;
    }

    public static void Show(
        string[] lines,
        Action onComplete = null,
        Texture2D leftPortrait = null,
        Texture2D rightPortrait = null,
        string leftSpeakerKey = "Eski Fener Bekçisi",
        string rightSpeakerKey = "Ölüm",
        float portraitHeightRatio = DefaultPortraitHeightRatio,
        float leftOffsetX = 0f,
        float rightOffsetX = 0f)
    {
        CozyDialogueUI ui = EnsureInstance();
        ui.dialogueMotherPortrait = null;
        ui.dialogueGirlPortrait = null;
        ui.dialogueDeathPortrait = null;
        ui.StartDialogue(
            lines,
            onComplete,
            leftPortrait,
            rightPortrait,
            leftSpeakerKey,
            rightSpeakerKey,
            portraitHeightRatio,
            leftOffsetX,
            rightOffsetX
        );
    }

    public static void ShowWithPortraits(
        string[] lines,
        Action onComplete = null,
        Sprite motherPortrait = null,
        Sprite girlPortrait = null,
        Sprite deathPortrait = null,
        Sprite defaultLeftSprite = null,
        string leftSpeakerKey = "Anne",
        string rightSpeakerKey = "Ölüm",
        float portraitHeightRatio = DefaultPortraitHeightRatio,
        float leftOffsetX = 0f,
        float rightOffsetX = 0f)
    {
        CozyDialogueUI ui = EnsureInstance();
        ui.dialogueMotherPortrait = motherPortrait;
        ui.dialogueGirlPortrait = girlPortrait;
        ui.dialogueDeathPortrait = deathPortrait;
        Sprite rightSprite = deathPortrait != null ? deathPortrait : (GameManager.Instance != null ? GameManager.Instance.deathPortrait : null);
        ui.StartDialogue(
            lines,
            onComplete,
            defaultLeftSprite,
            rightSprite,
            leftSpeakerKey,
            rightSpeakerKey,
            portraitHeightRatio,
            leftOffsetX,
            rightOffsetX
        );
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

        BuildDialogueCanvas();
        ForceClose();

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this)
        {
            Instance = null;
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ForceClose();
    }

    public void StartDialogue(
        string[] lines,
        Action onComplete = null,
        Texture2D leftPortrait = null,
        Texture2D rightPortrait = null,
        string leftSpeakerKey = "Eski Fener Bekçisi",
        string rightSpeakerKey = "Ölüm",
        float portraitHeightRatio = 0.55f,
        float leftOffsetX = -30f,
        float rightOffsetX = 10f)
    {
        if (lines == null || lines.Length == 0)
        {
            onComplete?.Invoke();
            return;
        }

        BuildDialogueCanvas();

        currentLines = lines;
        currentLineIndex = 0;
        onCompleteCallback = onComplete;
        activeLeftKey = string.IsNullOrEmpty(leftSpeakerKey) ? "Eski Fener Bekçisi" : leftSpeakerKey;
        activeRightKey = string.IsNullOrEmpty(rightSpeakerKey) ? "Ölüm" : rightSpeakerKey;
        baseLeftTexture = leftPortrait;
        baseRightTexture = rightPortrait;
        baseLeftSprite = null;
        baseRightSprite = null;
        currentPortraitHeightRatio = portraitHeightRatio;
        currentLeftOffsetX = leftOffsetX;
        currentRightOffsetX = rightOffsetX;

        ConfigureTexturePortraits(leftPortrait, rightPortrait, portraitHeightRatio, leftOffsetX, rightOffsetX);
        OpenPanelInternal();
        BeginCurrentLine();
    }

    public void StartDialogue(
        string[] lines,
        Action onComplete,
        Sprite leftPortraitSprite,
        Sprite rightPortraitSprite,
        string leftSpeakerKey = "Eski Fener Bekçisi",
        string rightSpeakerKey = "Ölüm",
        float portraitHeightRatio = 0.55f,
        float leftOffsetX = -30f,
        float rightOffsetX = 10f)
    {
        if (lines == null || lines.Length == 0)
        {
            onComplete?.Invoke();
            return;
        }

        BuildDialogueCanvas();

        currentLines = lines;
        currentLineIndex = 0;
        onCompleteCallback = onComplete;
        activeLeftKey = string.IsNullOrEmpty(leftSpeakerKey) ? "Eski Fener Bekçisi" : leftSpeakerKey;
        activeRightKey = string.IsNullOrEmpty(rightSpeakerKey) ? "Ölüm" : rightSpeakerKey;
        baseLeftTexture = null;
        baseRightTexture = null;
        baseLeftSprite = leftPortraitSprite;
        baseRightSprite = rightPortraitSprite;
        currentPortraitHeightRatio = portraitHeightRatio;
        currentLeftOffsetX = leftOffsetX;
        currentRightOffsetX = rightOffsetX;

        ConfigureSpritePortraits(leftPortraitSprite, rightPortraitSprite, portraitHeightRatio, leftOffsetX, rightOffsetX);
        OpenPanelInternal();
        BeginCurrentLine();
    }

    void OpenPanelInternal()
    {
        isOpen = true;
        openedFrameCount = Time.frameCount;
        NPCDialogue.isDialogueActive = true;
        PlayerToolController.isInventoryOpen = false;

        if (CozyHUDManager.Instance != null)
        {
            CozyHUDManager.Instance.ForceHideInteractionPrompt();
        }

        if (dialogueRoot != null && !dialogueRoot.activeSelf)
        {
            dialogueRoot.SetActive(true);
        }

        FitPanelToLines();
        openProgress = 0f;
        ApplyOpenProgress();

        if (rootCanvasGroup != null)
        {
            rootCanvasGroup.interactable = false;
            rootCanvasGroup.blocksRaycasts = false;
        }
    }

    // Kutu, konuşmadaki en uzun satıra göre bir kez boyutlanır (satırlar arasında zıplamaz).
    // En büyük yükseklikte de sığmıyorsa yazı küçülür; metin asla kutudan taşmaz.
    void FitPanelToLines()
    {
        if (panelRect == null || bodyText == null || currentLines == null) return;

        float width = PanelWidth - BodyMarginX;
        float available = PanelMaxHeight - BodyMarginY;
        int size = BodyFontSize;
        float needed = MeasureTallestLine(width, size);
        while (needed > available && size > BodyMinFontSize)
            needed = MeasureTallestLine(width, --size);

        bodyText.fontSize = size;
        panelRect.sizeDelta = new Vector2(PanelWidth, Mathf.Clamp(needed + BodyMarginY, PanelMinHeight, PanelMaxHeight));
    }

    float MeasureTallestLine(float width, int fontSize)
    {
        bodyText.fontSize = fontSize;
        TextGenerationSettings settings = bodyText.GetGenerationSettings(new Vector2(width, 0f));
        float tallest = 0f;
        foreach (string line in currentLines)
        {
            ParseSpeakerAndBody(line ?? "", out _, out string body);
            tallest = Mathf.Max(tallest, bodyText.cachedTextGeneratorForLayout.GetPreferredHeight(body, settings) / bodyText.pixelsPerUnit);
        }
        return tallest;
    }

    // Kutu açılırken kısa bir belirme ve yukarı kayma
    void ApplyOpenProgress()
    {
        float eased = 1f - (1f - openProgress) * (1f - openProgress);
        if (rootCanvasGroup != null) rootCanvasGroup.alpha = eased;
        if (panelRect != null) panelRect.anchoredPosition = new Vector2(0f, PanelBottom - 22f * (1f - eased));
    }

    public void ForceClose()
    {
        isOpen = false;
        currentLines = null;
        currentLineIndex = 0;
        onCompleteCallback = null;
        currentFullBody = "";
        totalVisibleChars = 0;
        revealedCharsFloat = 0f;
        lastRenderedChars = -1;
        isCurrentLineComplete = false;
        dialogueMotherPortrait = null;
        dialogueGirlPortrait = null;
        dialogueDeathPortrait = null;
        baseLeftTexture = null;
        baseRightTexture = null;
        baseLeftSprite = null;
        baseRightSprite = null;

        if (dialogueRoot != null && dialogueRoot.activeSelf)
        {
            dialogueRoot.SetActive(false);
        }

        if (rootCanvasGroup != null)
        {
            rootCanvasGroup.alpha = 0f;
            rootCanvasGroup.interactable = false;
            rootCanvasGroup.blocksRaycasts = false;
        }
    }

    void FinishDialogue()
    {
        Action callback = onCompleteCallback;
        ForceClose();
        NPCDialogue.isDialogueActive = false;
        callback?.Invoke();
    }

    void Update()
    {
        if (!isOpen) return;
        if (openProgress < 1f)
        {
            openProgress = Mathf.Min(1f, openProgress + Time.unscaledDeltaTime / OpenDuration);
            ApplyOpenProgress();
        }
        if (PauseMenuManager.isPaused) return;
        if (SceneFader.IsFading) return;

        // Daktilo akışı
        if (!isCurrentLineComplete)
        {
            revealedCharsFloat += Time.unscaledDeltaTime * Mathf.Max(10f, charactersPerSecond);
            int targetChars = Mathf.Min(totalVisibleChars, Mathf.FloorToInt(revealedCharsFloat));

            if (targetChars != lastRenderedChars)
            {
                lastRenderedChars = targetChars;
                bodyText.text = BuildVisibleRichText(currentFullBody, targetChars);
            }

            if (targetChars >= totalVisibleChars)
            {
                CompleteCurrentLineImmediately();
            }
        }
        else if (continueHintText != null)
        {
            float pulse = 0.58f + 0.42f * Mathf.Sin(Time.unscaledTime * 3.8f);
            Color c = HintTextColor;
            c.a = pulse;
            continueHintText.color = c;
        }

        // Portre yumuşak parlaklık ve ölçek geçişi
        UpdatePortraitVisualLerp();

        // Diyalogun açıldığı aynı karede gelen E / tık girdisini atla
        if (Time.frameCount <= openedFrameCount) return;

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0))
        {
            if (!isCurrentLineComplete)
            {
                CompleteCurrentLineImmediately();
            }
            else
            {
                currentLineIndex++;
                if (currentLines == null || currentLineIndex >= currentLines.Length)
                {
                    FinishDialogue();
                }
                else
                {
                    BeginCurrentLine();
                }
            }
        }
    }

    void BeginCurrentLine()
    {
        if (currentLines == null || currentLineIndex < 0 || currentLineIndex >= currentLines.Length)
        {
            FinishDialogue();
            return;
        }

        // Her yeni satırda yumuşak bir "sayfa" sesi
        UIFeedback.Play(UIFeedback.Sound.Dialogue);

        string rawLine = currentLines[currentLineIndex] ?? "";
        ParseSpeakerAndBody(rawLine, out string speakerName, out string body);

        // Konuşmacı rozeti
        if (!string.IsNullOrEmpty(speakerName))
        {
            speakerBadgeObj.SetActive(true);
            speakerNameText.text = speakerName;
            float badgeWidth = Mathf.Clamp(speakerName.Length * 13.5f + 56f, 150f, 440f);
            speakerBadgeRect.sizeDelta = new Vector2(badgeWidth, 44f);
        }
        else
        {
            speakerBadgeObj.SetActive(false);
        }

        currentSpeaker = speakerName ?? "";
        currentLineHasWords = HasSpokenWords(body);

        // Hasta küçük kız konuşurken veya satırda öksürük geçiyorsa anlık öksürük çal (4. gün kilitli)
        if ((!string.IsNullOrEmpty(body) &&
                (body.IndexOf("öksür", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                 body.IndexOf("cough", System.StringComparison.OrdinalIgnoreCase) >= 0)) ||
            (!string.IsNullOrEmpty(speakerName) &&
                (speakerName.IndexOf("Kız", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                 speakerName.IndexOf("Girl", System.StringComparison.OrdinalIgnoreCase) >= 0)))
        {
            GirlCoughAudio.TryPlayActiveCoughOnce(0.90f);
        }

        // Konuşmacı etiketine göre Anne / Küçük Kız / Ölüm portrelerini otomatik eşleştir
        ApplyAutoPortraitsForSpeaker(speakerName);

        // Aktif konuşmacıya göre portre parlaklığını ayarla
        UpdatePortraitTargetsForSpeaker(rawLine, speakerName);

        // Daktilo sıfırlama
        currentFullBody = body;
        totalVisibleChars = CountVisibleChars(currentFullBody);
        revealedCharsFloat = 0f;
        lastRenderedChars = -1;
        isCurrentLineComplete = totalVisibleChars == 0;

        if (isCurrentLineComplete)
        {
            bodyText.text = currentFullBody;
            SetContinueHintVisible(true);
        }
        else
        {
            bodyText.text = "";
            SetContinueHintVisible(false);
        }
    }

    // Etiketler ve (parantez içi) anlatım çıkarılınca geriye söz kalıyor mu?
    static bool HasSpokenWords(string body)
    {
        string spoken = Regex.Replace(body ?? "", @"<[^>]*>|\([^)]*\)", "");
        foreach (char c in spoken)
            if (char.IsLetter(c)) return true;
        return false;
    }

    void CompleteCurrentLineImmediately()
    {
        lineCompletedAt = Time.unscaledTime;
        isCurrentLineComplete = true;
        revealedCharsFloat = totalVisibleChars;
        lastRenderedChars = totalVisibleChars;
        if (bodyText != null)
        {
            bodyText.text = currentFullBody;
        }
        SetContinueHintVisible(true);
    }

    void SetContinueHintVisible(bool visible)
    {
        if (continueHintText == null) return;
        continueHintText.gameObject.SetActive(visible);
        if (visible)
        {
            continueHintText.color = HintTextColor;
        }
    }

    Sprite ResolveMotherPortrait()
    {
        if (dialogueMotherPortrait != null) return dialogueMotherPortrait;
        return GameManager.Instance != null ? GameManager.Instance.motherPortrait : null;
    }

    Sprite ResolveGirlPortrait()
    {
        if (dialogueGirlPortrait != null) return dialogueGirlPortrait;
        return GameManager.Instance != null ? GameManager.Instance.girlPortrait : null;
    }

    Sprite ResolveDeathPortrait()
    {
        if (dialogueDeathPortrait != null) return dialogueDeathPortrait;
        return GameManager.Instance != null ? GameManager.Instance.deathPortrait : null;
    }

    static bool ContainsSpeaker(string speaker, string token)
    {
        if (string.IsNullOrEmpty(speaker) || string.IsNullOrEmpty(token)) return false;
        return speaker.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    void ApplyAutoPortraitsForSpeaker(string speakerName)
    {
        if (string.IsNullOrEmpty(speakerName)) return;

        // Yalnızca satır başındaki konuşmacı rozetini kontrol et (diyalog gövdesindeki "Kızım..." / "Anne..." kelimeleri asla eşleşmez)
        string norm = NormalizeTurkish(speakerName.ToLowerInvariant());
        bool isDeathSpeaker = norm.Contains("olum") || norm.Contains("azrail") || norm.Contains("death");
        bool isMotherSpeaker = norm.Contains("anne") || norm.Contains("mother");
        bool isGirlSpeaker = norm.Contains("kucuk kiz") || norm.Contains("kiz") || norm.Contains("daughter") || norm.Contains("girl");

        if (isMotherSpeaker)
        {
            Sprite s = ResolveMotherPortrait();
            if (s != null)
            {
                SetLeftSpritePortrait(s);
                activeLeftKey = speakerName;
                EnsureRightDeathPortrait();
            }
        }
        else if (isGirlSpeaker)
        {
            Sprite s = ResolveGirlPortrait();
            if (s != null)
            {
                SetLeftSpritePortrait(s);
                activeLeftKey = speakerName;
                EnsureRightDeathPortrait();
            }
        }
        else if (isDeathSpeaker)
        {
            EnsureRightDeathPortrait();
            activeRightKey = speakerName;
        }
        else if (baseLeftSprite == null && baseLeftTexture == null)
        {
            SetLeftPortraitVisible(false);
        }
    }

    static string NormalizeTurkish(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Replace('ı', 'i')
                .Replace('İ', 'i')
                .Replace('ü', 'u')
                .Replace('ö', 'o')
                .Replace('ç', 'c')
                .Replace('ş', 's')
                .Replace('ğ', 'g');
    }

    void ResolvePortraitFraming(string assetName, float rawWidth, float rawHeight, out float zoom, out float offsetY)
    {
        zoom = 1f;
        offsetY = 0f;
        if (string.IsNullOrEmpty(assetName)) return;

        string lower = assetName.ToLowerInvariant();
        string ascii = NormalizeTurkish(lower);

        // Zaten belden yukarı kadrajlı portreleri 1.0x koru
        if (ascii.Contains("death") || ascii.Contains("keeper"))
            return;

        if (portraitFramingOverrides != null)
        {
            for (int i = 0; i < portraitFramingOverrides.Count; i++)
            {
                PortraitFramingOverride ov = portraitFramingOverrides[i];
                if (ov == null || string.IsNullOrEmpty(ov.textureNameContains)) continue;

                string keyLower = ov.textureNameContains.ToLowerInvariant();
                string keyAscii = NormalizeTurkish(keyLower);
                if (lower.Contains(keyLower) || ascii.Contains(keyAscii))
                {
                    zoom = Mathf.Clamp(ov.zoom, 1f, 3f);
                    offsetY = Mathf.Clamp(ov.offsetY, -0.5f, 0.5f);
                    return;
                }
            }
        }
    }

    void SetLeftSpritePortrait(Sprite sprite)
    {
        if (sprite == null || sprite.rect.height <= 0f) return;
        hasLeftPortrait = true;
        leftPortraitRect.gameObject.SetActive(true);
        leftPortraitRaw.gameObject.SetActive(false);
        leftPortraitImg.gameObject.SetActive(true);
        leftPortraitImg.sprite = sprite;
        string assetName = sprite.texture != null ? sprite.texture.name : sprite.name;
        ApplyPortraitFramingLayout(leftPortraitRect, leftPortraitImg.rectTransform, assetName, sprite.rect.width, sprite.rect.height, currentLeftOffsetX, isRight: false);
    }

    void SetLeftPortraitVisible(bool visible)
    {
        hasLeftPortrait = visible;
        if (leftPortraitRect != null) leftPortraitRect.gameObject.SetActive(visible);
    }

    void EnsureRightDeathPortrait()
    {
        if (hasRightPortrait && rightPortraitRect != null && rightPortraitRect.gameObject.activeSelf)
            return;

        Sprite death = ResolveDeathPortrait();
        if (death == null || death.rect.height <= 0f) return;

        hasRightPortrait = true;
        rightPortraitRect.gameObject.SetActive(true);
        rightPortraitRaw.gameObject.SetActive(false);
        rightPortraitImg.gameObject.SetActive(true);
        rightPortraitImg.sprite = death;
        rightPortraitImg.color = NeutralPortraitColor;
        string assetName = death.texture != null ? death.texture.name : death.name;
        ApplyPortraitFramingLayout(rightPortraitRect, rightPortraitImg.rectTransform, assetName, death.rect.width, death.rect.height, currentRightOffsetX, isRight: true);
    }

    void ApplyPortraitFramingLayout(
        RectTransform slotRect,
        RectTransform contentRect,
        string assetName,
        float rawWidth,
        float rawHeight,
        float offsetX,
        bool isRight)
    {
        float aspect = (rawWidth > 0f && rawHeight > 0f) ? Mathf.Clamp(rawWidth / rawHeight, 0.35f, 2.0f) : 0.695f;
        ResolvePortraitFraming(assetName, rawWidth, rawHeight, out float zoom, out float offsetY);

        // Maske çerçevesi ekranın tam alt köşesine (y = 0) sabit boyutta oturur
        slotRect.anchorMin = isRight ? new Vector2(1f, 0f) : new Vector2(0f, 0f);
        slotRect.anchorMax = isRight ? new Vector2(1f, 0f) : new Vector2(0f, 0f);
        slotRect.pivot = new Vector2(0.5f, 0f);
        slotRect.sizeDelta = new Vector2(PortraitFrameWidth, PortraitFrameHeight);

        float clampedOffsetX = Mathf.Clamp(offsetX, -12f, 40f);
        float cornerCenterX = PortraitCornerMarginX + PortraitFrameWidth * 0.5f + clampedOffsetX;
        slotRect.anchoredPosition = new Vector2(isRight ? -cornerCenterX : cornerCenterX, 0f);
        slotRect.localScale = Vector3.one;

        // İç portre görseli en-boy oranını koruyarak maske içinde üstten hizalanır (tam boy -> belden yukarı kırpılır)
        if (contentRect != null)
        {
            float contentHeight = PortraitFrameHeight * zoom;
            float contentWidth = contentHeight * aspect;
            if (zoom <= 1.01f && contentWidth > PortraitFrameWidth)
            {
                float fit = PortraitFrameWidth / contentWidth;
                contentWidth = PortraitFrameWidth;
                contentHeight *= fit;
            }

            contentRect.anchorMin = new Vector2(0.5f, 1f);
            contentRect.anchorMax = new Vector2(0.5f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.sizeDelta = new Vector2(contentWidth, contentHeight);
            contentRect.anchoredPosition = new Vector2(0f, offsetY * PortraitFrameHeight);
            contentRect.localScale = Vector3.one;
        }
    }

    void ConfigureTexturePortraits(Texture2D leftTex, Texture2D rightTex, float heightRatio, float leftOffsetX, float rightOffsetX)
    {
        hasLeftPortrait = leftTex != null && leftTex.height > 0;
        leftPortraitRect.gameObject.SetActive(hasLeftPortrait);
        if (hasLeftPortrait)
        {
            leftPortraitRaw.gameObject.SetActive(true);
            leftPortraitImg.gameObject.SetActive(false);
            leftPortraitRaw.texture = leftTex;
            leftPortraitRaw.color = NeutralPortraitColor;
            ApplyPortraitFramingLayout(leftPortraitRect, leftPortraitRaw.rectTransform, leftTex.name, leftTex.width, leftTex.height, leftOffsetX, isRight: false);
        }

        hasRightPortrait = rightTex != null && rightTex.height > 0;
        rightPortraitRect.gameObject.SetActive(hasRightPortrait);
        if (hasRightPortrait)
        {
            rightPortraitRaw.gameObject.SetActive(true);
            rightPortraitImg.gameObject.SetActive(false);
            rightPortraitRaw.texture = rightTex;
            rightPortraitRaw.color = NeutralPortraitColor;
            ApplyPortraitFramingLayout(rightPortraitRect, rightPortraitRaw.rectTransform, rightTex.name, rightTex.width, rightTex.height, rightOffsetX, isRight: true);
        }
        else
        {
            EnsureRightDeathPortrait();
        }
    }

    void ConfigureSpritePortraits(Sprite leftSprite, Sprite rightSprite, float heightRatio, float leftOffsetX, float rightOffsetX)
    {
        hasLeftPortrait = leftSprite != null && leftSprite.rect.height > 0f;
        leftPortraitRect.gameObject.SetActive(hasLeftPortrait);
        if (hasLeftPortrait)
        {
            leftPortraitRaw.gameObject.SetActive(false);
            leftPortraitImg.gameObject.SetActive(true);
            leftPortraitImg.sprite = leftSprite;
            leftPortraitImg.color = NeutralPortraitColor;
            string leftName = leftSprite.texture != null ? leftSprite.texture.name : leftSprite.name;
            ApplyPortraitFramingLayout(leftPortraitRect, leftPortraitImg.rectTransform, leftName, leftSprite.rect.width, leftSprite.rect.height, leftOffsetX, isRight: false);
        }

        hasRightPortrait = rightSprite != null && rightSprite.rect.height > 0f;
        rightPortraitRect.gameObject.SetActive(hasRightPortrait);
        if (hasRightPortrait)
        {
            rightPortraitRaw.gameObject.SetActive(false);
            rightPortraitImg.gameObject.SetActive(true);
            rightPortraitImg.sprite = rightSprite;
            rightPortraitImg.color = NeutralPortraitColor;
            string rightName = rightSprite.texture != null ? rightSprite.texture.name : rightSprite.name;
            ApplyPortraitFramingLayout(rightPortraitRect, rightPortraitImg.rectTransform, rightName, rightSprite.rect.width, rightSprite.rect.height, rightOffsetX, isRight: true);
        }
        else
        {
            EnsureRightDeathPortrait();
        }
    }

    void UpdatePortraitTargetsForSpeaker(string rawLine, string parsedSpeaker)
    {
        if (!hasLeftPortrait && !hasRightPortrait) return;

        bool leftSpeaking = MatchesSpeaker(parsedSpeaker, rawLine, activeLeftKey);
        bool rightSpeaking = MatchesSpeaker(parsedSpeaker, rawLine, activeRightKey);

        if (leftSpeaking && !rightSpeaking)
        {
            targetLeftPortraitColor = ActivePortraitColor;
            targetLeftPortraitScale = Vector3.one * ActivePortraitScale;
            targetRightPortraitColor = DimPortraitColor;
            targetRightPortraitScale = Vector3.one * DimPortraitScale;
        }
        else if (rightSpeaking && !leftSpeaking)
        {
            targetLeftPortraitColor = DimPortraitColor;
            targetLeftPortraitScale = Vector3.one * DimPortraitScale;
            targetRightPortraitColor = ActivePortraitColor;
            targetRightPortraitScale = Vector3.one * ActivePortraitScale;
        }
        else
        {
            targetLeftPortraitColor = NeutralPortraitColor;
            targetLeftPortraitScale = Vector3.one;
            targetRightPortraitColor = NeutralPortraitColor;
            targetRightPortraitScale = Vector3.one;
        }
    }

    void UpdatePortraitVisualLerp()
    {
        float t = Mathf.Clamp01(Time.unscaledDeltaTime * 10f);

        if (hasLeftPortrait && leftPortraitRect != null)
        {
            leftPortraitRect.localScale = Vector3.Lerp(leftPortraitRect.localScale, targetLeftPortraitScale, t);
            if (leftPortraitRaw.gameObject.activeSelf)
                leftPortraitRaw.color = Color.Lerp(leftPortraitRaw.color, targetLeftPortraitColor, t);
            if (leftPortraitImg.gameObject.activeSelf)
                leftPortraitImg.color = Color.Lerp(leftPortraitImg.color, targetLeftPortraitColor, t);
        }

        if (hasRightPortrait && rightPortraitRect != null)
        {
            rightPortraitRect.localScale = Vector3.Lerp(rightPortraitRect.localScale, targetRightPortraitScale, t);
            if (rightPortraitRaw.gameObject.activeSelf)
                rightPortraitRaw.color = Color.Lerp(rightPortraitRaw.color, targetRightPortraitColor, t);
            if (rightPortraitImg.gameObject.activeSelf)
                rightPortraitImg.color = Color.Lerp(rightPortraitImg.color, targetRightPortraitColor, t);
        }
    }

    static bool MatchesSpeaker(string parsedSpeaker, string rawLine, string key)
    {
        if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(parsedSpeaker)) return false;

        string speakerNorm = NormalizeTurkish(parsedSpeaker.ToLowerInvariant());
        string keyNorm = NormalizeTurkish(key.ToLowerInvariant());

        bool keyIsDeath = keyNorm.Contains("olum") || keyNorm.Contains("azrail") || keyNorm.Contains("death");
        if (keyIsDeath && (speakerNorm.Contains("olum") || speakerNorm.Contains("azrail") || speakerNorm.Contains("death")))
        {
            return true;
        }

        return speakerNorm.Contains(keyNorm);
    }

    static void ParseSpeakerAndBody(string rawLine, out string speaker, out string body)
    {
        speaker = "";
        body = rawLine ?? "";

        Match match = SpeakerHeaderRegex.Match(body);
        if (match.Success)
        {
            speaker = match.Groups[1].Value.Trim();
            body = body.Substring(match.Length).TrimStart();
        }
    }

    static int CountVisibleChars(string richText)
    {
        if (string.IsNullOrEmpty(richText)) return 0;

        int count = 0;
        int i = 0;
        while (i < richText.Length)
        {
            if (richText[i] == '<')
            {
                int close = richText.IndexOf('>', i);
                if (close > i)
                {
                    i = close + 1;
                    continue;
                }
            }
            count++;
            i++;
        }
        return count;
    }

    static string BuildVisibleRichText(string richText, int visibleCount)
    {
        if (string.IsNullOrEmpty(richText) || visibleCount <= 0) return "";

        StringBuilder sb = new StringBuilder(richText.Length + 32);
        Stack<string> openTags = new Stack<string>();

        int seenVisible = 0;
        int i = 0;
        while (i < richText.Length && seenVisible < visibleCount)
        {
            if (richText[i] == '<')
            {
                int close = richText.IndexOf('>', i);
                if (close > i)
                {
                    string tag = richText.Substring(i, close - i + 1);
                    sb.Append(tag);

                    if (tag.StartsWith("</"))
                    {
                        if (openTags.Count > 0) openTags.Pop();
                    }
                    else
                    {
                        string inner = tag.Substring(1, tag.Length - 2).Trim();
                        int eqIdx = inner.IndexOf('=');
                        string tagName = eqIdx >= 0 ? inner.Substring(0, eqIdx).Trim() : inner;
                        if (!string.IsNullOrEmpty(tagName))
                        {
                            openTags.Push(tagName);
                        }
                    }

                    i = close + 1;
                    continue;
                }
            }

            sb.Append(richText[i]);
            seenVisible++;
            i++;
        }

        // Açık kalan rich-text etiketlerini güvenli biçimde kapat
        while (openTags.Count > 0)
        {
            sb.Append("</").Append(openTags.Pop()).Append('>');
        }

        return sb.ToString();
    }

    void BuildDialogueCanvas()
    {
        if (dialogueRoot != null) return;

        roundedPanelSprite = CreateRoundedRectSprite(96, 96, 20f);
        Font font = CozyMenuTheme.Font;

        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        dialogueRoot = new GameObject("CozyDialogueRoot");
        dialogueRoot.transform.SetParent(transform, false);
        RectTransform rootRect = dialogueRoot.AddComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        rootCanvasGroup = dialogueRoot.AddComponent<CanvasGroup>();
        rootCanvasGroup.alpha = 0f;
        rootCanvasGroup.interactable = false;
        rootCanvasGroup.blocksRaycasts = false;

        // 1. Portre Yuvaları (Diyalog kutusunun arkasında durur)
        CreatePortraitSlot(dialogueRoot.transform, "LeftPortrait", isRight: false, out leftPortraitRect, out leftPortraitRaw, out leftPortraitImg);
        CreatePortraitSlot(dialogueRoot.transform, "RightPortrait", isRight: true, out rightPortraitRect, out rightPortraitRaw, out rightPortraitImg);

        // 2. Ana Cozy Diyalog Paneli (Alt-Orta)
        GameObject panelBorderObj = new GameObject("DialoguePanelBorder");
        panelBorderObj.transform.SetParent(dialogueRoot.transform, false);
        RectTransform borderRect = panelBorderObj.AddComponent<RectTransform>();
        borderRect.anchorMin = new Vector2(0.5f, 0f);
        borderRect.anchorMax = new Vector2(0.5f, 0f);
        borderRect.pivot = new Vector2(0.5f, 0f);
        borderRect.anchoredPosition = new Vector2(0f, PanelBottom);
        borderRect.sizeDelta = new Vector2(PanelWidth, PanelMinHeight);
        panelRect = borderRect;

        Image borderImg = panelBorderObj.AddComponent<Image>();
        borderImg.sprite = roundedPanelSprite;
        borderImg.type = Image.Type.Sliced;
        borderImg.color = PanelBorderColor;
        borderImg.raycastTarget = false;

        Shadow panelShadow = panelBorderObj.AddComponent<Shadow>();
        panelShadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
        panelShadow.effectDistance = new Vector2(0f, -6f);

        GameObject panelFillObj = new GameObject("DialoguePanelFill");
        panelFillObj.transform.SetParent(panelBorderObj.transform, false);
        RectTransform fillRect = panelFillObj.AddComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(2f, 2f);
        fillRect.offsetMax = new Vector2(-2f, -2f);

        Image fillImg = panelFillObj.AddComponent<Image>();
        fillImg.sprite = roundedPanelSprite;
        fillImg.type = Image.Type.Sliced;
        fillImg.color = PanelBgColor;
        fillImg.raycastTarget = false;

        // 3. Konuşmacı İsim Rozeti (Sol Üst Köşe)
        speakerBadgeObj = new GameObject("SpeakerNameBadge");
        speakerBadgeObj.transform.SetParent(panelBorderObj.transform, false);
        speakerBadgeRect = speakerBadgeObj.AddComponent<RectTransform>();
        speakerBadgeRect.anchorMin = new Vector2(0f, 1f);
        speakerBadgeRect.anchorMax = new Vector2(0f, 1f);
        speakerBadgeRect.pivot = new Vector2(0f, 0.5f);
        speakerBadgeRect.anchoredPosition = new Vector2(30f, 2f);
        speakerBadgeRect.sizeDelta = new Vector2(240f, 44f);

        Image badgeBorder = speakerBadgeObj.AddComponent<Image>();
        badgeBorder.sprite = roundedPanelSprite;
        badgeBorder.type = Image.Type.Sliced;
        badgeBorder.color = BadgeBorderColor;
        badgeBorder.raycastTarget = false;

        GameObject badgeFillObj = new GameObject("SpeakerBadgeFill");
        badgeFillObj.transform.SetParent(speakerBadgeObj.transform, false);
        RectTransform badgeFillRect = badgeFillObj.AddComponent<RectTransform>();
        badgeFillRect.anchorMin = Vector2.zero;
        badgeFillRect.anchorMax = Vector2.one;
        badgeFillRect.offsetMin = new Vector2(2f, 2f);
        badgeFillRect.offsetMax = new Vector2(-2f, -2f);

        Image badgeFill = badgeFillObj.AddComponent<Image>();
        badgeFill.sprite = roundedPanelSprite;
        badgeFill.type = Image.Type.Sliced;
        badgeFill.color = BadgeBgColor;
        badgeFill.raycastTarget = false;

        GameObject speakerTextObj = new GameObject("SpeakerNameText");
        speakerTextObj.transform.SetParent(badgeFillObj.transform, false);
        RectTransform speakerTextRect = speakerTextObj.AddComponent<RectTransform>();
        speakerTextRect.anchorMin = Vector2.zero;
        speakerTextRect.anchorMax = Vector2.one;
        speakerTextRect.offsetMin = new Vector2(18f, 2f);
        speakerTextRect.offsetMax = new Vector2(-18f, -2f);

        speakerNameText = speakerTextObj.AddComponent<Text>();
        speakerNameText.font = font;
        speakerNameText.fontSize = 23;
        speakerNameText.fontStyle = CozyMenuTheme.Style(FontStyle.Bold);
        speakerNameText.alignment = TextAnchor.MiddleCenter;
        speakerNameText.color = SpeakerTextColor;
        speakerNameText.raycastTarget = false;

        // 4. Diyalog Gövde Metni
        GameObject bodyObj = new GameObject("DialogueBodyText");
        bodyObj.transform.SetParent(panelFillObj.transform, false);
        RectTransform bodyRect = bodyObj.AddComponent<RectTransform>();
        bodyRect.anchorMin = Vector2.zero;
        bodyRect.anchorMax = Vector2.one;
        bodyRect.offsetMin = new Vector2(38f, 42f);
        bodyRect.offsetMax = new Vector2(-38f, -32f);

        bodyText = bodyObj.AddComponent<Text>();
        bodyText.font = font;
        bodyText.fontSize = BodyFontSize;
        bodyText.lineSpacing = 1.18f;
        bodyText.supportRichText = true;
        bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        bodyText.verticalOverflow = VerticalWrapMode.Overflow;
        bodyText.alignment = TextAnchor.UpperLeft;
        bodyText.color = BodyTextColor;
        bodyText.raycastTarget = false;

        Shadow bodyShadow = bodyObj.AddComponent<Shadow>();
        bodyShadow.effectColor = new Color(0f, 0f, 0f, 0.5f);
        bodyShadow.effectDistance = new Vector2(1f, -1f);

        // 5. Devam İpucu (Sağ Alt)
        GameObject hintObj = new GameObject("ContinueHint");
        hintObj.transform.SetParent(panelFillObj.transform, false);
        RectTransform hintRect = hintObj.AddComponent<RectTransform>();
        hintRect.anchorMin = new Vector2(1f, 0f);
        hintRect.anchorMax = new Vector2(1f, 0f);
        hintRect.pivot = new Vector2(1f, 0f);
        hintRect.anchoredPosition = new Vector2(-28f, 12f);
        hintRect.sizeDelta = new Vector2(420f, 28f);

        continueHintText = hintObj.AddComponent<Text>();
        continueHintText.font = font;
        continueHintText.fontSize = 17;
        continueHintText.fontStyle = CozyMenuTheme.Style(FontStyle.Italic);
        continueHintText.alignment = TextAnchor.MiddleRight;
        continueHintText.color = HintTextColor;
        continueHintText.text = "[Boşluk / Sol Tık] Devam et »";
        continueHintText.raycastTarget = false;
    }

    void CreatePortraitSlot(
        Transform parent,
        string name,
        bool isRight,
        out RectTransform slotRect,
        out RawImage rawImg,
        out Image spriteImg)
    {
        GameObject slotObj = new GameObject(name);
        slotObj.transform.SetParent(parent, false);
        slotRect = slotObj.AddComponent<RectTransform>();
        slotRect.anchorMin = isRight ? new Vector2(1f, 0f) : new Vector2(0f, 0f);
        slotRect.anchorMax = isRight ? new Vector2(1f, 0f) : new Vector2(0f, 0f);
        slotRect.pivot = new Vector2(0.5f, 0f);
        slotRect.sizeDelta = new Vector2(PortraitFrameWidth, PortraitFrameHeight);
        float cornerCenterX = PortraitCornerMarginX + PortraitFrameWidth * 0.5f;
        slotRect.anchoredPosition = new Vector2(isRight ? -cornerCenterX : cornerCenterX, 0f);

        GameObject maskObj = new GameObject("PortraitMaskFrame");
        maskObj.transform.SetParent(slotObj.transform, false);
        RectTransform maskRect = maskObj.AddComponent<RectTransform>();
        maskRect.anchorMin = Vector2.zero;
        maskRect.anchorMax = Vector2.one;
        maskRect.offsetMin = Vector2.zero;
        maskRect.offsetMax = Vector2.zero;
        maskObj.AddComponent<RectMask2D>();

        GameObject rawObj = new GameObject("TexturePortrait");
        rawObj.transform.SetParent(maskObj.transform, false);
        RectTransform rawRect = rawObj.AddComponent<RectTransform>();
        rawRect.anchorMin = new Vector2(0.5f, 1f);
        rawRect.anchorMax = new Vector2(0.5f, 1f);
        rawRect.pivot = new Vector2(0.5f, 1f);
        rawRect.anchoredPosition = Vector2.zero;
        rawRect.sizeDelta = new Vector2(PortraitFrameWidth, PortraitFrameHeight);

        rawImg = rawObj.AddComponent<RawImage>();
        rawImg.raycastTarget = false;
        rawObj.SetActive(false);

        GameObject imgObj = new GameObject("SpritePortrait");
        imgObj.transform.SetParent(maskObj.transform, false);
        RectTransform imgRect = imgObj.AddComponent<RectTransform>();
        imgRect.anchorMin = new Vector2(0.5f, 1f);
        imgRect.anchorMax = new Vector2(0.5f, 1f);
        imgRect.pivot = new Vector2(0.5f, 1f);
        imgRect.anchoredPosition = Vector2.zero;
        imgRect.sizeDelta = new Vector2(PortraitFrameWidth, PortraitFrameHeight);

        spriteImg = imgObj.AddComponent<Image>();
        spriteImg.preserveAspect = true;
        spriteImg.raycastTarget = false;
        imgObj.SetActive(false);

        slotObj.SetActive(false);
    }

    static Sprite CreateRoundedRectSprite(int width, int height, float radius)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color[] pixels = new Color[width * height];
        float halfW = width * 0.5f;
        float halfH = height * 0.5f;
        float innerW = halfW - radius;
        float innerH = halfH - radius;

        for (int y = 0; y < height; y++)
        {
            float py = Mathf.Abs((y + 0.5f) - halfH);
            for (int x = 0; x < width; x++)
            {
                float px = Mathf.Abs((x + 0.5f) - halfW);
                float dx = Mathf.Max(px - innerW, 0f);
                float dy = Mathf.Max(py - innerH, 0f);
                float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                float alpha = Mathf.Clamp01(0.5f - dist);
                pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        int border = Mathf.RoundToInt(radius) + 2;
        return Sprite.Create(
            tex,
            new Rect(0f, 0f, width, height),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(border, border, border, border)
        );
    }
}
