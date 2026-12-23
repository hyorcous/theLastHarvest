using UnityEngine;
using UnityEngine.SceneManagement;

public class NPCDialogue : MonoBehaviour
{
    public static bool isDialogueActive = false;
    public static bool hasIntroPlayed = false;

    [Header("Konuşmacı 2D Portreleri")]
    public Texture2D keeperPortrait; // Eski Fener Bekçisi (Solda)
    public Texture2D deathPortrait;  // Ölüm (Sağda)

    [Range(0.25f, 0.85f)]
    public float portraitHeightRatio = 0.55f; // Ekran yüksekliğine göre boyut

    [Range(-200f, 150f)]
    public float keeperOffsetX = -30f; // Küçülttükçe Bekçi daha sola gider
    [Range(-200f, 150f)]
    public float deathOffsetX = 10f;   // Küçülttükçe Ölüm daha sağa gider

    [Header("1. Gün Açılış Diyaloğu")]
    [TextArea(2, 5)]
    public string[] dialogueLines = new string[]
    {
        "<b>Eski Fener Bekçisi:</b>\n\n— İş için gelmedin herhalde...\n<i>(Hüzünlü bir gülümsemeyle sana bakar)</i>",
        "<b>Ölüm:</b>\n\n— Aslında... iş için geldim.",
        "<b>Eski Fener Bekçisi:</b>\n\n— ...",
        "<b>Ölüm:</b>\n\n— ...",
        "<b>Eski Fener Bekçisi:</b>\n\n— Her gün ekim yapıp tarlayı sulaman lazım. Kalan çevre düzenlemelerinde de bana yardım etmeni istiyorum.",
        "<b>Ölüm:</b>\n\n— Tamam..",
        "<b>Eski Fener Bekçisi:</b>\n\n— Burası hayvanlar için bir sığınak, genelde hasta ve yaşlı hayvanlardan oluşuyor. Onlarla ben ilgileniyorum. Şu anlık bu söylediklerimi yapsan yeterli.",
        "<b>Eski Fener Bekçisi:</b>\n\n— İleride başka isteklerim de olabilir. Gün sonunda yardımının karşılığında sana sıcak bir kap yemek veririm. Boş bir odam var, oraya da istediğin gibi yerleş.",
        "<b>Ölüm:</b>\n\n— Teşekkür ederim...",
        "<b>Eski Fener Bekçisi:</b>\n\n— Al, bunlar tohumların. İstediğin zaman ekmeye başla. Su kovası da evin yanında duruyor, benim hayvanlarla ilgilenmem lazım. Bir şey olursa ahırda olacağım.\n\n<color=#FFD700><i>[İpucu: 1-Çapa | 2-Tohum | 3-Sulama | 4-Hasat (Sol Tık) | U-Uyu (Ertesi Gün)]</i></color>"
    };

    [Header("2. Gün Hasat Sonrası Diyaloğu")]
    [TextArea(2, 5)]
    public string[] day2QuestLines = new string[]
    {
        "<b>Ölüm:</b>\n\n— Ekinler oldu.",
        "<b>Eski Fener Bekçisi:</b>\n\n— Eline sağlık. Bunları bizim için değil, kasabadaki bir aile için yetiştirdik. Evleri kasaba meydanının hemen ilerisinde. Bunları onlara götürür müsün?",
        "<b>Ölüm:</b>\n\n— Götürürüm."
    };

    [Header("3. Gün Buğday Görevi Diyaloğu")]
    [TextArea(2, 5)]
    public string[] day3QuestLines = new string[]
    {
        "<b>Eski Fener Bekçisi:</b>\n\n— Kasabadan haber geldi. Son kalan un yüzünden fırıncıyla bir kasabalı birbirine girmiş.",
        "<b>Eski Fener Bekçisi:</b>\n\n— Tarladan topladığın buğdayları onlara götürürsen kavga büyümeden biter.",
        "<b>Ölüm:</b>\n\n— Hemen gidiyorum."
    };

    [Header("4. Gün Karnaval Diyalogları")]
    [TextArea(2, 5)]
    public string[] day4BeforeCarnivalLines = new string[]
    {
        "<b>Eski Fener Bekçisi:</b>\n\n— Kasaba meydanında hasat karnavalı hazırlanıyormuş. Son 8 mısırı toplayıp onlara götür, bugün senin günün."
    };

    [TextArea(2, 5)]
    public string[] day4AfterCarnivalLines = new string[]
    {
        "<b>Eski Fener Bekçisi:</b>\n\n— Kasaba sonunda yeniden gülümsüyor. Her şey için teşekkürler dostum."
    };

    [Header("Etkileşim Menzili")]
    [Range(1.5f, 4.0f)]
    public float interactionDistance = 2.5f;

    public bool triggerOnGameStart = true;

    public bool IsTalkingToThisNPC { get; private set; }
    public System.Action onDialogueStarted;
    public System.Action onDialogueEnded;

    private Transform playerTransform;
    private bool isPlayerNear = false;
    private bool isShowingPrompt = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        isDialogueActive = false;
        hasIntroPlayed = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void InitSceneReset()
    {
        isDialogueActive = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        isDialogueActive = false;
    }

    void Awake()
    {
        isDialogueActive = false;
        NPCInteractionProximity.NormalizeTriggerColliders(transform, interactionDistance);
    }

    void OnValidate()
    {
        interactionDistance = Mathf.Clamp(interactionDistance, 1.5f, 4.0f);
        NPCInteractionProximity.NormalizeTriggerColliders(transform, interactionDistance);
    }

    void OnEnable()
    {
        NPCInteractionProximity.Register(
            this,
            () => !IsInteractionBlocked(),
            () => NPCInteractionProximity.GetVisualWorldAnchor(transform),
            () => interactionDistance
        );
    }

    void Start()
    {
        EnsurePlayerReference();

        if (triggerOnGameStart)
        {
            if (GameManager.Instance != null)
            {
                if (GameManager.Instance.currentDay == 1 && !GameManager.Instance.hasTalkedToKeeperDay1)
                {
                    hasIntroPlayed = true;
                    StartDialogue(dialogueLines, 0);
                }
            }
            else if (!hasIntroPlayed)
            {
                hasIntroPlayed = true;
                StartDialogue(dialogueLines, 0);
            }
        }
    }

    void OnDisable()
    {
        NPCInteractionProximity.Unregister(this);
        HidePrompt();
        EndDialogueState();
    }

    void OnDestroy()
    {
        NPCInteractionProximity.Unregister(this);
        HidePrompt();
        EndDialogueState();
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
        if (isDialogueActive) return true;
        if (PlayerToolController.isInventoryOpen) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        if (SceneFader.IsFading) return true;
        return false;
    }

    void Update()
    {
        // Diyalog dışarıdan zorla kapatıldıysa (sahne geçişi, final vb.) konuşma durumunu güvenle kapat
        if (IsTalkingToThisNPC && !CozyDialogueUI.IsOpen && !isDialogueActive)
        {
            EndDialogueState();
        }

        if (IsInteractionBlocked())
        {
            isPlayerNear = false;
            HidePrompt();
            return;
        }

        EnsurePlayerReference();

        if (playerTransform != null)
        {
            isPlayerNear = NPCInteractionProximity.IsClosestInteractiveNPC(this, playerTransform);

            if (isPlayerNear)
            {
                ShowPrompt();

                if (Input.GetKeyDown(KeyCode.E))
                {
                    HidePrompt();
                    HandleInteract();
                }
            }
            else
            {
                HidePrompt();
            }
        }
        else
        {
            isPlayerNear = false;
            HidePrompt();
        }
    }

    void ShowPrompt()
    {
        if (CozyHUDManager.Instance != null)
        {
            CozyHUDManager.Instance.ShowInteractionPrompt(this, "[E] Eski Fener Bekçisi");
            isShowingPrompt = true;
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

    void HandleInteract()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
        {
            StartDialogue(dialogueLines, 0);
            return;
        }

        int pumpkinCount = gm.GetCropCount(CropType.Pumpkin);
        int wheatCount = gm.GetCropCount(CropType.Wheat);
        int cornCount = gm.GetCropCount(CropType.Corn);
        int pumpkinGoal = gm.GetCropGoal(CropType.Pumpkin);
        int wheatGoal = gm.GetCropGoal(CropType.Wheat);
        int cornGoal = gm.GetCropGoal(CropType.Corn);

        Debug.Log($"[NPCDialogue/Bekçi] Etkileşim | Gün={gm.currentDay}, Balkabağı={pumpkinCount}/{pumpkinGoal}, Buğday={wheatCount}/{wheatGoal}, Mısır={cornCount}/{cornGoal}, hasTalkedDay1={gm.hasTalkedToKeeperDay1}, hasQuestDay2={gm.hasReceivedDeliveryQuestDay2}, hasDeliveredPumpkins={gm.hasDeliveredPumpkins}, hasQuestDay3={gm.hasReceivedWheatQuestDay3}, hasResolvedFlour={gm.hasResolvedFlourArgument}");

        // Teslimat doğrudan Anne'ye yapıldıysa görev bayraklarını senkron tut (eski teslimat görevini tekrar verme)
        if (gm.hasDeliveredPumpkins && !gm.hasReceivedDeliveryQuestDay2)
        {
            gm.hasTalkedToKeeperDay1 = true;
            gm.hasReceivedDeliveryQuestDay2 = true;
        }

        // 2. Gün: Yeterli balkabağı varsa (1. gün açılışı atlanmış olsa bile) görevi kilitlemeden ver
        if (gm.currentDay >= 2 &&
            !gm.hasDeliveredPumpkins &&
            !gm.hasReceivedDeliveryQuestDay2 &&
            pumpkinCount >= pumpkinGoal)
        {
            gm.hasTalkedToKeeperDay1 = true;
            StartDialogue(day2QuestLines, 2);
        }
        // 1. Gün açılışı henüz yapılmadıysa (1. günde)
        else if (gm.currentDay == 1 && !gm.hasTalkedToKeeperDay1)
        {
            StartDialogue(dialogueLines, 0);
        }
        // 4. Gün: Karnaval yönlendirmesi ve final sonrası
        else if (gm.currentDay >= 4)
        {
            if (!gm.hasStartedCarnival)
            {
                string[] lines = day4BeforeCarnivalLines != null && day4BeforeCarnivalLines.Length > 0
                    ? (string[])day4BeforeCarnivalLines.Clone()
                    : new string[] { $"<b>Eski Fener Bekçisi:</b>\n\n— Kasaba meydanında hasat karnavalı hazırlanıyormuş. Son {cornGoal} mısırı toplayıp onlara götür, bugün senin günün." };
                for (int i = 0; i < lines.Length; i++)
                {
                    if (!string.IsNullOrEmpty(lines[i]))
                        lines[i] = lines[i].Replace("Son 3 mısırı", $"Son {cornGoal} mısırı");
                }
                StartDialogue(lines, 0);
            }
            else
                StartDialogue(day4AfterCarnivalLines, 0);
        }
        // 2. Gün: Balkabağı eksikse kaç tane daha gerektiğini net söyle
        else if (gm.currentDay == 2 &&
                 !gm.hasDeliveredPumpkins &&
                 !gm.hasReceivedDeliveryQuestDay2 &&
                 pumpkinCount > 0 && pumpkinCount < pumpkinGoal)
        {
            int missing = pumpkinGoal - pumpkinCount;
            StartDialogue(new string[] {
                $"<b>Eski Fener Bekçisi:</b>\n\n— Şu ana kadar {pumpkinCount} balkabağı toplamışsın. Kasabadaki aile için {missing} balkabağı daha hasat etmelisin ({pumpkinCount}/{pumpkinGoal})."
            }, 0);
        }
        // 2. Gün: Görev alındı ama henüz teslim edilmediyse
        else if (gm.hasReceivedDeliveryQuestDay2 &&
                 !gm.hasDeliveredPumpkins)
        {
            StartDialogue(new string[] {
                "<b>Eski Fener Bekçisi:</b>\n\n— Balkabaklarını kasaba meydanının hemen ilerisindeki eve götürmeyi unutma."
            }, 0);
        }
        // 3. Gün: Buğday görevini ver
        else if (gm.currentDay >= 3 &&
                 gm.hasDeliveredPumpkins &&
                 wheatCount >= wheatGoal &&
                 !gm.hasReceivedWheatQuestDay3)
        {
            StartDialogue(day3QuestLines, 3);
        }
        // 3. Gün: Buğday eksikse kaç tane daha gerektiğini net söyle
        else if (gm.currentDay == 3 &&
                 gm.hasDeliveredPumpkins &&
                 !gm.hasReceivedWheatQuestDay3 &&
                 wheatCount > 0 && wheatCount < wheatGoal)
        {
            int missing = wheatGoal - wheatCount;
            StartDialogue(new string[] {
                $"<b>Eski Fener Bekçisi:</b>\n\n— Şu ana kadar {wheatCount} buğday toplamışsın. Kasabadaki fırın için {missing} buğday daha hasat etmelisin ({wheatCount}/{wheatGoal})."
            }, 0);
        }
        // 3. Gün: Buğday görevi alındı ama henüz teslim edilmediyse
        else if (gm.hasReceivedWheatQuestDay3 &&
                 !gm.hasResolvedFlourArgument)
        {
            StartDialogue(new string[] {
                "<b>Eski Fener Bekçisi:</b>\n\n— Buğdayları kasaba meydanında tartışan fırıncı ile kasabalıya götür."
            }, 0);
        }
        // 3. Gün: Tartışma çözüldüyse
        else if (gm.hasResolvedFlourArgument)
        {
            StartDialogue(new string[] {
                "<b>Eski Fener Bekçisi:</b>\n\n— Eline sağlık, kasabada uzun zamandır ilk kez kavga yerine ekmek kokusu var. Dinlenebilirsin."
            }, 0);
        }
        // 2. Gün: Teslimat yapıldıysa
        else if (gm.hasDeliveredPumpkins && gm.currentDay == 2)
        {
            StartDialogue(new string[] {
                "<b>Eski Fener Bekçisi:</b>\n\n— Eline sağlık, aile çok sevinmiştir. Bugünlük işimiz bitti, istersen dinlenebilirsin."
            }, 0);
        }
        // Diğer durumlar
        else
        {
            StartDialogue(new string[] {
                "<b>Eski Fener Bekçisi:</b>\n\n— İşler nasıl gidiyor? Tarlayı sulamayı unutma."
            }, 0);
        }
    }

    public void StartDialogue()
    {
        StartDialogue(dialogueLines, 0);
    }

    public void StartDialogue(string[] lines, int questFlag)
    {
        if (lines == null || lines.Length == 0)
            return;

        HidePrompt();

        IsTalkingToThisNPC = true;
        onDialogueStarted?.Invoke();

        int capturedQuestFlag = questFlag;
        CozyDialogueUI.Show(
            lines,
            onComplete: () =>
            {
                if (GameManager.Instance != null)
                {
                    if (capturedQuestFlag == 2)
                        GameManager.Instance.hasReceivedDeliveryQuestDay2 = true;
                    else if (capturedQuestFlag == 3)
                        GameManager.Instance.hasReceivedWheatQuestDay3 = true;
                    else if (triggerOnGameStart)
                        GameManager.Instance.hasTalkedToKeeperDay1 = true;
                }

                EndDialogueState();
            },
            leftPortrait: keeperPortrait,
            rightPortrait: deathPortrait,
            leftSpeakerKey: "Eski Fener Bekçisi",
            rightSpeakerKey: "Ölüm",
            portraitHeightRatio: portraitHeightRatio,
            leftOffsetX: keeperOffsetX,
            rightOffsetX: deathOffsetX
        );
    }

    void EndDialogueState()
    {
        if (!IsTalkingToThisNPC)
            return;

        IsTalkingToThisNPC = false;
        onDialogueEnded?.Invoke();
    }
}
