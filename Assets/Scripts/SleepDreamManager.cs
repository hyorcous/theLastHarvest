using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SleepDreamManager : MonoBehaviour
{
    public static SleepDreamManager Instance;

    [Header("Geçiş ve Alt Yazı Ayarları")]
    public float fadeSpeed = 1.5f;
    public float secondsPerLine = 3.5f; // Her alt yazının ekranda kalma süresi

    [Header("1. Gece Rüyası (Kabus)")]
    [TextArea(2, 4)]
    public string[] night1Dream = new string[]
    {
        "<i>[Rüzgâr uğultusu ve derin bir sessizlik...]</i>",
        "<i>Varoluşundan beri ilk kez gözlerini kapatıyorsun.</i>",
        "<i>[Uzaklardan demir çarpışmaları, çığlıklar ve atların nal sesleri yükselir]</i>",
        "<i>Kıtlıktan kavrulan insanların fısıltıları karanlığı dolduruyor...</i>",
        "<i>[Ani bir sessizlik ve derin, kesik bir nefes sesi]</i>",
        "<b>Ölüm:</b> ...Bu da neydi?"
    };

    [Header("2. Gece Rüyası (Küçük Kız)")]
    [TextArea(2, 4)]
    public string[] night2Dream = new string[]
    {
        "<i>[Karanlıkta hafif, sıcak bir meltem sesi]</i>",
        "<i>Bu kez çığlıklar yok...</i>",
        "<i>[Uzakta, güneşli bir parkta yankılanan küçük bir kızın gülüşü]</i>",
        "<i>Taze pişmiş balkabağı turtası kokusu rüzgârla yayılıyor.</i>",
        "<b>Ölüm:</b> İlk kez karanlık bu kadar sessizdi."
    };

    [Header("Diğer Geceler (Varsayılan)")]
    [TextArea(2, 4)]
    public string[] defaultDream = new string[]
    {
        "<i>[Gece rüzgârı ve cırcır böcekleri...]</i>",
        "<i>Derin ve sessiz bir uykuya daldın.</i>"
    };

    [Header("Normal Uyku (Hikâye Rüyası Tetiklenmediğinde)")]
    [TextArea(1, 3)]
    public string normalSleepText = "<i>Gece sessizce geçti...</i>";
    public float normalSleepHoldSeconds = 1.6f;

    [Header("Gün Geçiş Kartı")]
    public float dayCardSeconds = 2.6f;

    [Header("İsteğe Bağlı Ses Efektleri")]
    public AudioSource audioSource;
    public AudioClip night1Sound;
    public AudioClip night2Sound;

    private bool isSleeping = false;
    private float fadeAlpha = 0f;
    private string[] currentLines;
    private int currentLineIndex = 0;
    private bool showingText = false;
    private Coroutine activeSleepCoroutine;
    private bool suppressNextSceneLoadReset = false;

    private static readonly Color NightPaperColor = new Color(0.80f, 0.77f, 0.74f, 1f);
    private CanvasGroup dreamScreen;
    private Image dreamStrip;
    private Text dreamText;
    private float dreamTextAlpha = 0f;

    private bool showingDayCard = false;
    private CanvasGroup dayCard;
    private Text dayCardTitle;
    private Text dayCardObjective;

    public bool IsSleeping => isSleeping;

    void Awake()
    {
        bool isSharedOrNonRoot = IsSharedOrNonRootObject();

        // Zaten kalıcı bir örnek varsa: Player veya ortak objeyi asla silme, sadece bu bileşeni kaldır
        if (Instance != null && Instance != this)
        {
            if (isSharedOrNonRoot)
                Destroy(this);
            else
                Destroy(gameObject);
            return;
        }

        // Player objesine, bir alt objeye veya başka bileşenlerin bulunduğu ortak objeye bağlıysa
        // o objeyi taşımadan/silmeden bağımsız bir kalıcı obje oluştur
        if (isSharedOrNonRoot)
        {
            GameObject persistentHost = new GameObject("SleepDreamManager");
            SleepDreamManager persistentManager = persistentHost.AddComponent<SleepDreamManager>();
            persistentManager.CopySettingsFrom(this);
            Destroy(this);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        if (Instance == this && isSleeping)
        {
            ForceResetSleepState();
        }
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this)
        {
            ForceResetSleepState();
            Instance = null;
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (suppressNextSceneLoadReset)
        {
            suppressNextSceneLoadReset = false;
            return;
        }

        // Sahne geçişi sırasında yarım kalmış uyku sekansı varsa tüm kilitleri temizle
        if (isSleeping || fadeAlpha > 0f || showingText)
        {
            ForceResetSleepState();
        }
    }

    public void ForceResetSleepState()
    {
        suppressNextSceneLoadReset = false;
        if (activeSleepCoroutine != null)
        {
            StopCoroutine(activeSleepCoroutine);
            activeSleepCoroutine = null;
        }

        if (audioSource != null && audioSource.isPlaying)
            audioSource.Stop();

        showingText = false;
        showingDayCard = false;
        currentLines = null;
        currentLineIndex = 0;
        fadeAlpha = 0f;
        isSleeping = false;
        NPCDialogue.isDialogueActive = false;
        PlayerToolController.isInventoryOpen = false;
        if (!PauseMenuManager.isPaused)
        {
            Time.timeScale = 1f;
        }

        CanvasGroup cg = GetComponentInChildren<CanvasGroup>();
        if (cg != null)
        {
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;
        }
    }

    bool IsAttachedToPlayer()
    {
        if (CompareTag("Player") || transform.root.CompareTag("Player"))
            return true;

        if (gameObject.name == "Mobile_FreeSample_male_1")
            return true;

        if (GetComponent<CharacterMovement>() != null || GetComponentInParent<CharacterMovement>() != null)
            return true;

        if (GetComponent<CharacterController>() != null || GetComponentInParent<CharacterController>() != null)
            return true;

        return false;
    }

    bool IsSharedOrNonRootObject()
    {
        if (IsAttachedToPlayer())
            return true;

        if (transform.parent != null || transform.childCount > 0)
            return true;

        Component[] components = GetComponents<Component>();
        foreach (Component comp in components)
        {
            if (comp == null) continue;
            if (comp is Transform || comp is SleepDreamManager || comp is AudioSource)
                continue;

            return true;
        }

        return false;
    }

    void CopySettingsFrom(SleepDreamManager source)
    {
        fadeSpeed = source.fadeSpeed;
        secondsPerLine = source.secondsPerLine;
        night1Dream = source.night1Dream != null ? (string[])source.night1Dream.Clone() : null;
        night2Dream = source.night2Dream != null ? (string[])source.night2Dream.Clone() : null;
        defaultDream = source.defaultDream != null ? (string[])source.defaultDream.Clone() : null;
        normalSleepText = source.normalSleepText;
        normalSleepHoldSeconds = source.normalSleepHoldSeconds;
        dayCardSeconds = source.dayCardSeconds;
        night1Sound = source.night1Sound;
        night2Sound = source.night2Sound;

        if (source.audioSource != null || night1Sound != null || night2Sound != null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            audioSource.playOnAwake = false;
            if (source.audioSource != null)
            {
                audioSource.volume = source.audioSource.volume;
                audioSource.pitch = source.audioSource.pitch;
                audioSource.spatialBlend = 0f;
                audioSource.outputAudioMixerGroup = source.audioSource.outputAudioMixerGroup;
            }
        }
    }

    public void StartSleepSequence(int completedDay, Action onMidnightReached, Action onWakeUp = null, string wakeSceneName = null)
    {
        if (isSleeping || EndingManager.isEndingActive) return;

        // 4. gün karnavalı tamamlandıktan sonra uyunduğunda yeni güne geçmek yerine final & jenerik başlat
        if (GameManager.Instance != null && GameManager.Instance.hasStartedCarnival)
        {
            Debug.Log("[SleepDreamManager] 4. gün karnavalı tamamlandı — uyku yerine Final & Jenerik başlatılıyor.");
            NPCDialogue.isDialogueActive = false;
            EndingManager.TriggerEnding();
            return;
        }

        activeSleepCoroutine = StartCoroutine(SleepRoutine(completedDay, onMidnightReached, onWakeUp, wakeSceneName));
    }

    IEnumerator SleepRoutine(int completedDay, Action onMidnightReached, Action onWakeUp, string wakeSceneName)
    {
        isSleeping = true;
        NPCDialogue.isDialogueActive = true; // Hareketi ve zamanı durdur

        float safeFadeSpeed = Mathf.Max(0.1f, fadeSpeed);
        bool wokeUpNormally = false;

        try
        {
            // 1. Ekranı karart (Time.timeScale=0 olsa bile takılmaması için unscaledDeltaTime kullan)
            while (fadeAlpha < 1f)
            {
                fadeAlpha += Time.unscaledDeltaTime * safeFadeSpeed;
                yield return null;
            }
            fadeAlpha = 1f;

            // 1b. Farklı bir sahnede uyanılması gerekiyorsa ekran siyahken o sahneyi yükle
            if (!string.IsNullOrEmpty(wakeSceneName) && SceneManager.GetActiveScene().name != wakeSceneName)
            {
                if (Application.CanStreamedLevelBeLoaded(wakeSceneName))
                {
                    suppressNextSceneLoadReset = true;
                    AsyncOperation loadOp = SceneManager.LoadSceneAsync(wakeSceneName);
                    if (loadOp != null)
                    {
                        while (!loadOp.isDone)
                            yield return null;
                    }
                    suppressNextSceneLoadReset = false;
                    yield return null; // Start() yerleşimleri için 1 kare bekle
                }
                else
                {
                    Debug.LogError($"[SleepDreamManager] '{wakeSceneName}' sahnesi Build Settings'te bulunamadı.");
                }
            }

            // 2. O geceye ait hikâye rüyasını görev koşuluna göre seç ve görüldü bayrağını
            //    NextDay() içindeki otomatik kayıttan hemen önce işaretle
            GameManager gm = GameManager.Instance;
            AudioClip selectedDreamSound = null;
            float lineDisplayDuration = Mathf.Max(0.4f, secondsPerLine);

            bool canPlayGirlSmileDream = gm != null && gm.hasDeliveredPumpkins && !gm.hasSeenGirlSmileDream;
            bool canPlayNight1Dream = completedDay == 1 && (gm == null || !gm.hasSeenNight1Dream);

            if (canPlayGirlSmileDream)
            {
                currentLines = night2Dream;
                selectedDreamSound = night2Sound;
                gm.hasSeenGirlSmileDream = true;
                Debug.Log("[SleepDreamManager] Küçük kızın güldüğü rüya oynatılıyor (hasDeliveredPumpkins=true, hasSeenGirlSmileDream -> true).");
            }
            else if (canPlayNight1Dream)
            {
                currentLines = night1Dream;
                selectedDreamSound = night1Sound;
                if (gm != null) gm.hasSeenNight1Dream = true;
                Debug.Log("[SleepDreamManager] 1. Gece kabus rüyası oynatılıyor (completedDay=1, hasSeenNight1Dream -> true).");
            }
            else
            {
                string quietText = !string.IsNullOrWhiteSpace(normalSleepText)
                    ? normalSleepText
                    : "<i>Gece sessizce geçti...</i>";
                currentLines = new string[] { quietText };
                lineDisplayDuration = Mathf.Max(0.4f, normalSleepHoldSeconds);
            }

            // 3. Arka planda yeni güne geç (hata olsa bile sekans kilitli kalmasın)
            try
            {
                onMidnightReached?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SleepDreamManager] onMidnightReached hatası: {ex}");
            }

            if (selectedDreamSound != null)
            {
                PlayDreamSound(selectedDreamSound);
            }

            // 4. Alt yazıları otomatik akıt (Test ederken Space ile hızlı geçilebilir)
            if (currentLines != null && currentLines.Length > 0)
            {
                showingText = true;
                for (currentLineIndex = 0; currentLineIndex < currentLines.Length; currentLineIndex++)
                {
                    float timer = 0f;
                    while (timer < lineDisplayDuration)
                    {
                        timer += Time.unscaledDeltaTime;
                        if (Input.GetKeyDown(KeyCode.Space)) break;
                        yield return null;
                    }
                }
                showingText = false;
            }

            if (audioSource != null && audioSource.isPlaying) audioSource.Stop();

            // 5. Yeni günün kartını göster; ekran açılırken kart da onunla birlikte kaybolur
            if (GameManager.Instance != null && dayCardSeconds > 0f)
            {
                showingDayCard = true;
                yield return null; // Son yazıyı geçen Boşluk basışı kartı da kapatmasın

                float cardTimer = 0f;
                while (cardTimer < dayCardSeconds && !Input.GetKeyDown(KeyCode.Space))
                {
                    cardTimer += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            // 6. Ekranı tekrar aç (Sabah oldu)
            while (fadeAlpha > 0f)
            {
                fadeAlpha -= Time.unscaledDeltaTime * safeFadeSpeed;
                yield return null;
            }
            fadeAlpha = 0f;
            wokeUpNormally = true;
        }
        finally
        {
            if (audioSource != null && audioSource.isPlaying) audioSource.Stop();
            showingText = false;
            showingDayCard = false;
            currentLines = null;
            currentLineIndex = 0;
            fadeAlpha = 0f;
            NPCDialogue.isDialogueActive = false;
            PlayerToolController.isInventoryOpen = false;
            isSleeping = false;
            activeSleepCoroutine = null;

            if (!PauseMenuManager.isPaused)
            {
                Time.timeScale = 1f;
            }

            CanvasGroup cg = GetComponentInChildren<CanvasGroup>();
            if (cg != null)
            {
                cg.alpha = 0f;
                cg.interactable = false;
                cg.blocksRaycasts = false;
            }
        }

        if (wokeUpNormally)
        {
            try
            {
                onWakeUp?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SleepDreamManager] onWakeUp hatası: {ex}");
            }
        }
    }

    void PlayDreamSound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.clip = clip;
            audioSource.Play();
        }
    }

    // Uyku sekansı fadeAlpha ve currentLines'ı günceller, ekran her kare sonunda onlara göre çizilir
    void LateUpdate()
    {
        if (dreamScreen == null)
        {
            if (fadeAlpha <= 0f) return;
            BuildDreamScreen();
        }

        bool visible = fadeAlpha > 0f;
        if (dreamScreen.gameObject.activeSelf != visible) dreamScreen.gameObject.SetActive(visible);
        if (!visible) return;

        dreamScreen.alpha = Mathf.Clamp01(fadeAlpha);

        UpdateDayCard();

        bool hasLine = showingText && currentLines != null && currentLineIndex < currentLines.Length;
        if (dreamStrip.gameObject.activeSelf != hasLine) dreamStrip.gameObject.SetActive(hasLine);
        if (!hasLine) return;

        // Her yeni satır yumuşakça belirir
        // (konuşan adından sonraki boş satır kâğıda sığmadığı için atılır)
        string line = currentLines[currentLineIndex].Replace("\n\n", "\n");
        if (dreamText.text != line)
        {
            CozyMenuTheme.SetSubtitle(dreamText, line);
            dreamTextAlpha = 0f;
        }
        dreamTextAlpha = Mathf.MoveTowards(dreamTextAlpha, 1f, Time.unscaledDeltaTime * 2.5f);

        Color ink = CozyMenuTheme.InkColor;
        ink.a = dreamTextAlpha;
        dreamText.color = ink;
    }

    void UpdateDayCard()
    {
        if (dayCard.gameObject.activeSelf != showingDayCard)
        {
            dayCard.alpha = 0f;
            dayCard.gameObject.SetActive(showingDayCard);

            if (showingDayCard && GameManager.Instance != null)
            {
                dayCardTitle.text = $"GÜN {GameManager.Instance.currentDay}";
                dayCardObjective.text = GameManager.Instance.GetCurrentObjective().Split('\n')[0];
            }
        }
        if (showingDayCard) dayCard.alpha = Mathf.MoveTowards(dayCard.alpha, 1f, Time.unscaledDeltaTime * 2f);
    }

    void BuildDayCard()
    {
        GameObject obj = new GameObject("DayCard", typeof(RectTransform));
        obj.transform.SetParent(dreamScreen.transform, false);
        ((RectTransform)obj.transform).sizeDelta = new Vector2(1400f, 300f);
        dayCard = obj.AddComponent<CanvasGroup>();

        dayCardTitle = CozyMenuTheme.CreateText(obj.transform, "", 120, TextAnchor.MiddleCenter, CozyMenuTheme.TitleColor);
        CozyMenuTheme.Place(dayCardTitle.rectTransform, 0f, 20f, 1400f, 150f);

        Image divider = CozyMenuTheme.CreateImage(obj.transform, "Divider", null, CozyMenuTheme.PanelBorderColor);
        CozyMenuTheme.Place(divider.rectTransform, 0f, 184f, 260f, 3f);

        dayCardObjective = CozyMenuTheme.CreateText(obj.transform, "", 34, TextAnchor.MiddleCenter, CozyMenuTheme.TextColor);
        CozyMenuTheme.Place(dayCardObjective.rectTransform, 0f, 212f, 1400f, 50f);

        obj.SetActive(false);
    }

    void BuildDreamScreen()
    {
        dreamScreen = CozyMenuTheme.CreateScreen(transform, "DreamScreen", 160);
        dreamScreen.transform.Find("Dim").GetComponent<Image>().color = Color.black;
        dreamStrip = CozyMenuTheme.CreateSubtitleStrip(dreamScreen.transform, NightPaperColor, out dreamText);
        BuildDayCard();
    }
}
