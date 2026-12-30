using UnityEngine;
using UnityEngine.UI;

public class CarnivalManager : MonoBehaviour
{
    public static bool IsCelebrationScreenOpen { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        IsCelebrationScreenOpen = false;
    }

    [Header("Gün ve Etkileşim Ayarları")]
    public int appearOnDay = 4;
    public string promptName = "Karnaval Hazırlıkları";
    [Range(1.5f, 4.5f)]
    public float interactDistance = 3.2f;
    public int requiredCornCount = 8;
    public string mainMenuSceneName = "MainMenu";

    [Header("Konuşmacı Portreleri")]
    public Sprite motherPortrait;
    public Sprite girlPortrait;
    public Sprite deathPortrait;

    [Header("Karnaval Başlayınca Açılacak Efektler (İsteğe Bağlı)")]
    [Tooltip("Mısırlar teslim edilince açılacak ışıklar, flamalar veya partiküller")]
    public GameObject celebrationEffects;

    [Header("Mısır Eksikken (Hazırlık Diyaloğu)")]
    [TextArea(2, 4)]
    public string[] needCornLines = new string[]
    {
        "<b>İyileşen Küçük Kız:</b>\n\n— Bak, artık tamamen iyileştim! Meydanda hasat karnavalı kuruyoruz!",
        "<b>Fırıncı:</b>\n\n— Masalar neredeyse hazır ama fırında közlemek için taze mısırlara ihtiyacımız var. Çiftlikten 8 mısır getirebilir misin?"
    };

    [Header("Mısır Teslimatı (Final Diyaloğu)")]
    [TextArea(2, 4)]
    public string[] finaleLines = new string[]
    {
        "<b>Fırıncı:</b>\n\n— İşte geldiler! Altın gibi taze mısırlar!",
        "<b>Anne:</b>\n\n— Kızım koşuyor, fırından ekmek kokusu geliyor... Kasaba yıllar sonra ilk kez yeniden yaşıyor.",
        "<b>İyileşen Küçük Kız:</b>\n\n— <i>(Elinde küçük bir çiçekle sana yaklaşır)</i> Her şey senin sayende! Bizimle karnavalda kalacak mısın?",
        "<b>Ölüm:</b>\n\n— <i>(İlk kez hafifçe gülümser)</i> Bir süreliğine... evet."
    };

    [Header("Karnaval Başladıktan Sonra")]
    [TextArea(2, 4)]
    public string[] afterCarnivalLines = new string[]
    {
        "<b>Kasabalılar:</b>\n\n— Hasat karnavalına hoş geldin! Bu masa senin için kuruldu."
    };

    private Transform playerTransform;
    private bool isPlayerNear = false;
    private bool isShowingPrompt = false;
    private bool showEndingScreen = false;
    private int celebrationOpenedFrame = -1;
    private float celebrationPanelDelay = 0f; // panel açılmadan önce kutlamayı izleme süresi
    private CanvasGroup celebrationScreen;
    private bool isCurrentlyVisible = true;

    public static void HideAllCelebrationScreens()
    {
        CarnivalManager[] managers = FindObjectsByType<CarnivalManager>(FindObjectsInactive.Include);
        if (managers == null) return;

        for (int i = 0; i < managers.Length; i++)
        {
            if (managers[i] != null)
            {
                managers[i].HideCelebrationScreen();
            }
        }
    }

    public void HideCelebrationScreen()
    {
        showEndingScreen = false;
        IsCelebrationScreenOpen = false;
        celebrationPanelDelay = 0f;
    }

    void Awake()
    {
        NPCInteractionProximity.NormalizeTriggerColliders(transform, interactDistance);
    }

    void OnValidate()
    {
        interactDistance = Mathf.Clamp(interactDistance, 1.5f, 4.5f);
        NPCInteractionProximity.NormalizeTriggerColliders(transform, interactDistance);
    }

    void OnEnable()
    {
        NPCInteractionProximity.Register(
            this,
            () => isCurrentlyVisible && !showEndingScreen && !IsInteractionBlocked(),
            () => NPCInteractionProximity.GetVisualWorldAnchor(transform),
            () => interactDistance
        );
    }

    void Start()
    {
        EnsurePlayerReference();
        UpdateVisibility(true);
    }

    void OnDisable()
    {
        NPCInteractionProximity.Unregister(this);
        HidePrompt();
        if (showEndingScreen) IsCelebrationScreenOpen = false;
        if (celebrationScreen != null) celebrationScreen.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        NPCInteractionProximity.Unregister(this);
        HidePrompt();
        if (showEndingScreen) IsCelebrationScreenOpen = false;
        if (celebrationScreen != null) Destroy(celebrationScreen.gameObject);
    }

    void EnsurePlayerReference()
    {
        if (playerTransform == null || !playerTransform.gameObject.activeInHierarchy)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
            if (player != null) playerTransform = player.transform;
        }
    }

    bool IsInteractionBlocked()
    {
        if (PauseMenuManager.isPaused) return true;
        if (NPCDialogue.isDialogueActive) return true;
        if (PlayerToolController.isInventoryOpen) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        if (SceneFader.IsFading) return true;
        if (EndingManager.isEndingActive) return true;
        return false;
    }

    void Update()
    {
        if (celebrationPanelDelay > 0f)
        {
            HidePrompt();
            celebrationPanelDelay -= Time.deltaTime;
            if (celebrationPanelDelay > 0f) return;

            celebrationOpenedFrame = Time.frameCount;
            showEndingScreen = true;
            IsCelebrationScreenOpen = true;
            return;
        }

        if (showEndingScreen)
        {
            HidePrompt();

            if (EndingManager.isEndingActive)
            {
                showEndingScreen = false;
                IsCelebrationScreenOpen = false;
                return;
            }

            if (Time.frameCount <= celebrationOpenedFrame) return;

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))
            {
                ContinueExploring();
            }
            else if (Input.GetKeyDown(KeyCode.F))
            {
                WatchEnding();
            }
            return;
        }

        if (!NPCDialogue.isDialogueActive)
        {
            UpdateVisibility(false);
        }

        if (!isCurrentlyVisible || IsInteractionBlocked())
        {
            isPlayerNear = false;
            HidePrompt();
            return;
        }

        EnsurePlayerReference();
        if (playerTransform == null)
        {
            isPlayerNear = false;
            HidePrompt();
            return;
        }

        isPlayerNear = NPCInteractionProximity.IsClosestInteractiveNPC(this, playerTransform);

        if (isPlayerNear)
        {
            if (CozyHUDManager.Instance != null)
            {
                string activePrompt = GetActivePromptLabel();
                CozyHUDManager.Instance.ShowInteractionPrompt(this, $"[E] {activePrompt}");
                isShowingPrompt = true;
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                HidePrompt();
                StartInteraction();
            }
        }
        else
        {
            HidePrompt();
        }
    }

    void HidePrompt()
    {
        if (isShowingPrompt)
        {
            if (CozyHUDManager.Instance != null)
                CozyHUDManager.Instance.HideInteractionPrompt(this);
            isShowingPrompt = false;
        }
    }

    bool ShouldBeVisible()
    {
        if (GameManager.Instance == null) return true;
        return GameManager.Instance.currentDay >= appearOnDay;
    }

    void UpdateVisibility(bool force)
    {
        bool targetVisible = ShouldBeVisible();
        if (!force && isCurrentlyVisible == targetVisible) return;

        isCurrentlyVisible = targetVisible;

        foreach (Transform child in transform)
        {
            child.gameObject.SetActive(targetVisible);
        }

        UpdateCelebrationEffects();
    }

    void UpdateCelebrationEffects()
    {
        if (celebrationEffects != null)
        {
            bool started = GameManager.Instance != null && GameManager.Instance.hasStartedCarnival;
            celebrationEffects.SetActive(isCurrentlyVisible && started);
        }
    }

    bool IsReadyForCornDelivery()
    {
        return GameManager.Instance != null
            && !GameManager.Instance.hasStartedCarnival
            && GameManager.Instance.GetCropCount(CropType.Corn) >= requiredCornCount;
    }

    string GetActivePromptLabel()
    {
        if (!IsReadyForCornDelivery())
        {
            CarnivalRewardManager.RewardDefinition nextGift = CarnivalRewardManager.GetNextUngiftedReward();
            if (nextGift != null)
            {
                return $"Küçük Kız'a Hediye Ver ({nextGift.displayName})";
            }
        }
        return promptName;
    }

    void StartInteraction()
    {
        string[] chosenLines;
        bool startingCarnivalNow = false;
        CarnivalRewardManager.RewardDefinition giftToGive = null;

        if (IsReadyForCornDelivery())
        {
            chosenLines = finaleLines;
            startingCarnivalNow = true;
        }
        else if (CarnivalRewardManager.HasUngiftedRewards())
        {
            giftToGive = CarnivalRewardManager.GetNextUngiftedReward();
            chosenLines = CarnivalRewardManager.BuildGiftDialogueLines(giftToGive, out _);
        }
        else if (GameManager.Instance != null && GameManager.Instance.hasStartedCarnival)
        {
            chosenLines = afterCarnivalLines;
        }
        else
        {
            chosenLines = needCornLines;
        }

        CozyDialogueUI.ShowWithPortraits(
            chosenLines,
            onComplete: () =>
            {
                if (startingCarnivalNow && GameManager.Instance != null)
                {
                    if (GameManager.Instance.UseCrop(CropType.Corn, requiredCornCount))
                    {
                        GameManager.Instance.hasStartedCarnival = true;
                        UpdateCelebrationEffects();
                        celebrationPanelDelay = CarnivalCelebration.ShowDuration;
                        NPCDialogue.isDialogueActive = true;
                    }
                }
                else if (giftToGive != null)
                {
                    CarnivalRewardManager.MarkRewardGifted(giftToGive.id, CarnivalFamily.GetGirlWorldPosition());
                    CarnivalFamily.TriggerGiftJoy(2.8f);
                }
            },
            motherPortrait: motherPortrait,
            girlPortrait: girlPortrait,
            deathPortrait: deathPortrait,
            defaultLeftSprite: null,
            leftSpeakerKey: giftToGive != null ? "İyileşen Küçük Kız" : "Anne",
            rightSpeakerKey: "Ölüm"
        );
    }

    void LateUpdate()
    {
        if (celebrationScreen == null)
        {
            if (!showEndingScreen) return;
            BuildCelebrationScreen();
        }

        CozyMenuTheme.UpdateScreen(celebrationScreen, showEndingScreen && !EndingManager.isEndingActive);
    }

    // Bu objenin çocukları güne göre açılıp kapandığı için ekran sahne kökünde durur
    void BuildCelebrationScreen()
    {
        celebrationScreen = CozyMenuTheme.CreateScreen(null, "CarnivalCelebrationScreen", 130);
        RectTransform panel = CozyMenuTheme.CreatePanel(celebrationScreen.transform, "THE LAST HARVEST", 920f, 420f);

        Text body = CozyMenuTheme.CreateText(panel,
            "Kıtlık bitti. Kasaba yeniden nefes alıyor.\nÖlüm, ilk kez bir şeyleri almak yerine\nyaşatmanın tadını çıkardı.",
            28, TextAnchor.MiddleCenter, CozyMenuTheme.TextColor);
        body.lineSpacing = 1.15f;
        CozyMenuTheme.Place(body.rectTransform, 0f, 108f, 820f, 130f);

        AddCelebrationButton(panel, "Gezmeye Devam Et", "[Boşluk / Enter]", -205f, ContinueExploring);
        AddCelebrationButton(panel, "Finali İzle", "[F]", 205f, WatchEnding);
    }

    static void AddCelebrationButton(RectTransform panel, string label, string keyHint, float x, UnityEngine.Events.UnityAction onClick)
    {
        Button button = CozyMenuTheme.CreateButton(panel, label, 72f, onClick);
        CozyMenuTheme.Place((RectTransform)button.transform, x, 268f, 370f, 72f);

        Text hint = CozyMenuTheme.CreateText(panel, keyHint, 20, TextAnchor.MiddleCenter, CozyMenuTheme.MutedTextColor);
        CozyMenuTheme.Place(hint.rectTransform, x, 350f, 370f, 28f);
    }

    void ContinueExploring()
    {
        showEndingScreen = false;
        IsCelebrationScreenOpen = false;
        NPCDialogue.isDialogueActive = false;
    }

    void WatchEnding()
    {
        ContinueExploring();
        EndingManager.TriggerEnding();
    }
}
