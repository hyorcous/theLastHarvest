using UnityEngine;
using UnityEngine.UI;

// Kasaba İlan Panosu okuma ekranı (Gün 1–4 progresyonlu).
// CozyMenuTheme ile sıcak parşömen/ahşap görünümünde kurulur.
// Açıkken hareket, kamera dönüşü, oyun saati ve Pause [ESC] güvenli biçimde durur;
// kapandığında fare kilidi (Left Alt dahil) ve kamera akışı PlayerToolController tarafından eksiksiz geri yüklenir.
public class NoticeBoardUI : MonoBehaviour
{
    private static NoticeBoardUI instance;

    public static bool IsOpen => instance != null && instance.isOpen;
    public static bool ConsumedEscapeThisFrame => instance != null && instance.consumedEscapeFrame == Time.frameCount;
    public static bool ConsumedInteractThisFrame => instance != null && instance.consumedInteractFrame == Time.frameCount;

    private const float InputGuardSeconds = 0.15f;

    private static readonly Color ParchmentBg = new Color(0.94f, 0.89f, 0.77f, 0.98f);
    private static readonly Color ParchmentCardBg = new Color(0.98f, 0.95f, 0.86f, 0.98f);
    private static readonly Color WoodFrameColor = new Color(0.26f, 0.17f, 0.11f, 0.97f);
    private static readonly Color WoodBorderColor = new Color(0.60f, 0.43f, 0.25f, 0.88f);
    private static readonly Color InkTitleColor = new Color(0.22f, 0.14f, 0.08f, 1f);
    private static readonly Color InkBodyColor = new Color(0.26f, 0.19f, 0.13f, 1f);
    private static readonly Color AccentRibbonColor = new Color(0.62f, 0.22f, 0.16f, 0.95f);

    private bool isOpen;
    private int openedFrame = -1;
    private float openedUnscaledTime = -10f;
    private int consumedEscapeFrame = -1;
    private int consumedInteractFrame = -1;
    private int displayedDay = -1;

    private CanvasGroup screen;
    private Text headerText;
    private Text note1TitleText;
    private Text note1BodyText;
    private Text note2TitleText;
    private Text note2BodyText;
    private Image headerRibbon;

    private AudioSource uiAudio;
    private AudioClip openClip;
    private AudioClip closeClip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
    }

    public static NoticeBoardUI EnsureInstance()
    {
        if (instance != null) return instance;

        NoticeBoardUI existing = FindAnyObjectByType<NoticeBoardUI>();
        if (existing != null)
        {
            instance = existing;
            if (existing.transform.parent != null) existing.transform.SetParent(null);
            DontDestroyOnLoad(existing.gameObject);
            return instance;
        }

        GameObject host = new GameObject("NoticeBoardUI");
        instance = host.AddComponent<NoticeBoardUI>();
        DontDestroyOnLoad(host);
        return instance;
    }

    public static void OpenForDay(int day)
    {
        EnsureInstance().OpenInternal(day);
    }

    public static void Close()
    {
        if (instance != null) instance.CloseInternal(playSound: true);
    }

    public static void ForceCloseSilent()
    {
        if (instance != null) instance.CloseInternal(playSound: false);
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        if (transform.parent != null) transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        uiAudio = gameObject.AddComponent<AudioSource>();
        uiAudio.playOnAwake = false;
        uiAudio.spatialBlend = 0f;
        openClip = Resources.Load<AudioClip>("Audio/UI/dialogue_01");
        closeClip = Resources.Load<AudioClip>("Audio/UI/close_01");

        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;

        BuildUI();
    }

    void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        CloseInternal(playSound: false);
    }

    void OnDestroy()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instance == this) instance = null;
    }

    void BuildUI()
    {
        screen = CozyMenuTheme.CreateScreen(transform, "NoticeBoardScreen", 118);

        // Dış ahşap çerçeve
        Image woodOuter = CozyMenuTheme.CreateImage(screen.transform, "WoodFrame", CozyMenuTheme.RoundedSprite, WoodFrameColor);
        woodOuter.type = Image.Type.Sliced;
        RectTransform outerRect = woodOuter.rectTransform;
        outerRect.anchorMin = outerRect.anchorMax = new Vector2(0.5f, 0.5f);
        outerRect.sizeDelta = new Vector2(980f, 650f);

        // Sıcak parşömen iç zemin
        Image parchment = CozyMenuTheme.CreateImage(woodOuter.transform, "Parchment", CozyMenuTheme.RoundedSprite, ParchmentBg);
        parchment.type = Image.Type.Sliced;
        CozyMenuTheme.Stretch(parchment.rectTransform, 14f);

        // Üst başlık şeridi
        headerRibbon = CozyMenuTheme.CreateImage(parchment.transform, "HeaderRibbon", CozyMenuTheme.RoundedSprite, WoodFrameColor);
        headerRibbon.type = Image.Type.Sliced;
        CozyMenuTheme.Place(headerRibbon.rectTransform, 0f, 24f, 880f, 66f);

        headerText = CozyMenuTheme.CreateText(headerRibbon.transform, "KASABA İLAN PANOSU — GÜN 1", 28, TextAnchor.MiddleCenter, CozyMenuTheme.TitleColor, FontStyle.Bold);
        CozyMenuTheme.Stretch(headerText.rectTransform, 8f);

        // Not 1 kartı
        BuildNoteCard(parchment.transform, "NoteCard_1", 118f, out note1TitleText, out note1BodyText);

        // Not 2 kartı
        BuildNoteCard(parchment.transform, "NoteCard_2", 322f, out note2TitleText, out note2BodyText);

        // Kapat butonu
        Button closeBtn = CozyMenuTheme.CreateButton(parchment.transform, "Kapat  [E / ESC]", 64f, () => CloseInternal(playSound: true));
        CozyMenuTheme.Place((RectTransform)closeBtn.transform, 0f, 534f, 340f, 64f);

        CozyMenuTheme.UpdateScreen(screen, false);
    }

    static void BuildNoteCard(Transform parent, string name, float top, out Text titleText, out Text bodyText)
    {
        Image border = CozyMenuTheme.CreateImage(parent, name + "_Border", CozyMenuTheme.RoundedSprite, WoodBorderColor);
        border.type = Image.Type.Sliced;
        CozyMenuTheme.Place(border.rectTransform, 0f, top, 860f, 180f);

        Image fill = CozyMenuTheme.CreateImage(border.transform, name + "_Fill", CozyMenuTheme.RoundedSprite, ParchmentCardBg);
        fill.type = Image.Type.Sliced;
        CozyMenuTheme.Stretch(fill.rectTransform, 3f);

        // Üstte küçük kırmızı raptiye noktası
        Image pin = CozyMenuTheme.CreateImage(fill.transform, "Pin", CozyMenuTheme.RoundedSprite, AccentRibbonColor);
        pin.type = Image.Type.Sliced;
        CozyMenuTheme.Place(pin.rectTransform, 0f, 10f, 14f, 14f);

        titleText = CozyMenuTheme.CreateText(fill.transform, "", 24, TextAnchor.MiddleLeft, InkTitleColor, FontStyle.Bold);
        CozyMenuTheme.Place(titleText.rectTransform, 0f, 26f, 800f, 34f);

        Image divider = CozyMenuTheme.CreateImage(fill.transform, "Rule", null, new Color(0.45f, 0.32f, 0.19f, 0.35f));
        CozyMenuTheme.Place(divider.rectTransform, 0f, 64f, 800f, 2f);

        bodyText = CozyMenuTheme.CreateText(fill.transform, "", 22, TextAnchor.UpperLeft, InkBodyColor, FontStyle.Normal);
        bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        bodyText.verticalOverflow = VerticalWrapMode.Overflow;
        bodyText.lineSpacing = 1.22f;
        CozyMenuTheme.Place(bodyText.rectTransform, 0f, 76f, 800f, 92f);
    }

    void OpenInternal(int day)
    {
        int clampedDay = Mathf.Clamp(day, 1, 4);
        ApplyDayContent(clampedDay);

        isOpen = true;
        openedFrame = Time.frameCount;
        openedUnscaledTime = Time.unscaledTime;
        PlayerToolController.RefreshCursorLockState();

        if (uiAudio != null && openClip != null)
            uiAudio.PlayOneShot(openClip, 0.65f);
    }

    void CloseInternal(bool playSound)
    {
        if (!isOpen) return;
        isOpen = false;
        PlayerToolController.RefreshCursorLockState();

        if (playSound && uiAudio != null && closeClip != null)
            uiAudio.PlayOneShot(closeClip, 0.6f);
    }

    void ApplyDayContent(int day)
    {
        displayedDay = day;
        bool isCarnivalDays = day >= 3;
        if (headerRibbon != null)
            headerRibbon.color = isCarnivalDays ? AccentRibbonColor : WoodFrameColor;

        switch (day)
        {
            case 1:
                headerText.text = "KASABA İLAN PANOSU — GÜN 1";
                note1TitleText.text = "Kuraklık Uyarısı";
                note1BodyText.text = "Toprak uzun süredir susuz. Kuyuyu idareli kullanalım; bu yıl Hasat Karnavalı ne yazık ki ertelendi.";
                note2TitleText.text = "Kasabalı Notu";
                note2BodyText.text = "Mavi evdeki küçük kızın öksürüğü hâlâ geçmedi. Ziyaret edeceklere sessiz olmaları rica olunur.";
                break;

            case 2:
                headerText.text = "KASABA İLAN PANOSU — GÜN 2";
                note1TitleText.text = "Beklenmedik Filiz";
                note1BodyText.text = "Çiftlik tarafında toprağın yeniden yeşerdiğini görenler var! Umutlarımız tazelendi.";
                note2TitleText.text = "Akşam Notu";
                note2BodyText.text = "Hava kararınca sokak fenerleri yeniden yakılacak. Köprüden geçip kasabaya uğramayı unutmayın.";
                break;

            case 3:
                headerText.text = "HASAT KARNAVALI DUYURUSU — GÜN 3";
                note1TitleText.text = "Yarın Şenlik Var!";
                note1BodyText.text = "Ada yeniden nefes alıyor! Yarın meydanda Hasat Karnavalı kuruluyor. Fenerler asıldı, stantlar hazırlanıyor.";
                note2TitleText.text = "Küçük Bir Teşekkür";
                note2BodyText.text = "Emeği geçen sessiz dostumuza teşekkürler… Çiçekler pencere kenarlarına kadar ulaştı.";
                break;

            default:
                headerText.text = "HASAT KARNAVALI BAŞLADI! — GÜN 4";
                note1TitleText.text = "Şenliğe Hoş Geldiniz";
                note1BodyText.text = "Meydandaki tüm oyun stantları açık! Ödülleri kazanmayı ve komşularla sohbet etmeyi unutmayın.";
                note2TitleText.text = "Günün Notu";
                note2BodyText.text = "Bazen en kurak toprak bile doğru el değdiğinde yeniden filizlenir. İyi eğlenceler!";
                break;
        }
    }

    void Update()
    {
        if (!isOpen) return;

        // DevDebugPanel ile gün değişirse açıkken de içeriği güncelle
        if (GameManager.Instance != null)
        {
            int curDay = Mathf.Clamp(GameManager.Instance.currentDay, 1, 4);
            if (curDay != displayedDay) ApplyDayContent(curDay);
        }

        // Acil durumlarda (uyku, final, sinematik) otomatik kapat
        if ((SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) ||
            EndingManager.isEndingActive ||
            FlowerBloomCinematic.isCinematicActive ||
            PauseMenuManager.isPaused)
        {
            CloseInternal(playSound: false);
            return;
        }

        // Açıldığı karede ve ilk 0.15 sn içinde yanlışlıkla hemen kapanmasın
        if (Time.frameCount <= openedFrame || (Time.unscaledTime - openedUnscaledTime) < InputGuardSeconds)
            return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            consumedEscapeFrame = Time.frameCount;
            CloseInternal(playSound: true);
            return;
        }

        if (Input.GetKeyDown(KeyCode.E))
        {
            consumedInteractFrame = Time.frameCount;
            CloseInternal(playSound: true);
        }
    }

    void LateUpdate()
    {
        if (screen != null)
            CozyMenuTheme.UpdateScreen(screen, isOpen && !PauseMenuManager.isPaused);
    }
}
