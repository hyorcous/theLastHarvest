using UnityEngine;

public class DeliveryNPC : MonoBehaviour
{
    [Header("NPC ve Görev Ayarları")]
    public string npcName = "Anne";
    public int requiredCrops = 6;
    [Range(1.5f, 4.0f)]
    public float interactDistance = 2.5f;

    [Header("Konuşmacı Portreleri")]
    public Sprite motherPortrait;
    public Sprite girlPortrait;
    public Sprite deathPortrait;

    [Header("Teslimat Diyaloğu")]
    [TextArea(2, 4)]
    public string[] deliveryDialogue = new string[]
    {
        "<b>Anne:</b>\n\n— Buyurun, kimsiniz?",
        "<b>Ölüm:</b>\n\n— Çiftlikten geliyorum. Bunları gönderdiler.\n<i>(Balkabaklarını masaya bırakır. Annenin gözleri dolar.)</i>",
        "<b>Anne:</b>\n\n— Bunlar... Uzun zamandır böyle taze bir şey görmemiştik. Kızım olanlardan dolayı yataktan kalkamıyor. Küçükken ona hep balkabağı turtası yapardım. Kokusunu çok severdi."
    };

    [Header("Diğer Durumlar")]
    [TextArea(2, 4)] public string needCropsText = "<b>Anne:</b>\n\n— Merhaba... Kızım çok hasta, şu an kimseyle konuşacak halim yok.";
    [TextArea(2, 4)] public string alreadyDoneText = "<b>Anne:</b>\n\n— Balkabakları için tekrar çok teşekkür ederim... Kokusu bile kızımın yüzünü güldürecek.";

    private Transform playerTransform;
    private Animator animator;
    private bool hasIsTalkingParam = false;
    private int isTalkingParamHash;
    private bool isPlayerNear = false;
    private bool isShowingPrompt = false;

    void Awake()
    {
        NPCInteractionProximity.NormalizeTriggerColliders(transform, interactDistance);
    }

    void OnValidate()
    {
        interactDistance = Mathf.Clamp(interactDistance, 1.5f, 4.0f);
        NPCInteractionProximity.NormalizeTriggerColliders(transform, interactDistance);
    }

    void OnEnable()
    {
        NPCInteractionProximity.Register(
            this,
            () => !IsInteractionBlocked(),
            () => NPCInteractionProximity.GetVisualWorldAnchor(transform),
            () => interactDistance
        );
    }

    void Start()
    {
        EnsurePlayerReference();
        CacheAnimator();
    }

    void CacheAnimator()
    {
        animator = GetComponentInChildren<Animator>();
        hasIsTalkingParam = false;
        if (animator == null || animator.runtimeAnimatorController == null) return;

        animator.applyRootMotion = false;
        AnimatorControllerParameter[] parameters = animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].name == "IsTalking" && parameters[i].type == AnimatorControllerParameterType.Bool)
            {
                hasIsTalkingParam = true;
                isTalkingParamHash = Animator.StringToHash("IsTalking");
                break;
            }
        }
    }

    void SetTalking(bool talking)
    {
        if (animator == null) CacheAnimator();
        if (animator != null && hasIsTalkingParam)
        {
            animator.SetBool(isTalkingParamHash, talking);
        }
    }

    private bool isInConversation = false;

    // Konuşma animasyonu yalnızca annenin kendi satırlarında oynar
    void LateUpdate()
    {
        if (!isInConversation) return;
        if (!CozyDialogueUI.IsOpen) isInConversation = false;
        SetTalking(CozyDialogueUI.IsNpcSpeaking());
        NPCInteractionProximity.TurnToward(transform, playerTransform);
    }

    void OnDisable()
    {
        NPCInteractionProximity.Unregister(this);
        HidePrompt();
    }

    void OnDestroy()
    {
        NPCInteractionProximity.Unregister(this);
        HidePrompt();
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
        return false;
    }

    void Update()
    {
        if (IsInteractionBlocked())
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
            ShowPrompt();

            if (Input.GetKeyDown(KeyCode.E))
            {
                HidePrompt();
                TryDeliver();
            }
        }
        else
        {
            HidePrompt();
        }
    }

    void ShowPrompt()
    {
        if (CozyHUDManager.Instance != null)
        {
            CozyHUDManager.Instance.ShowInteractionPrompt(this, $"[E] {npcName} ile Konuş");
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

    void TryDeliver()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
        {
            Debug.LogWarning("[DeliveryNPC/Anne] GameManager.Instance == null, teslimat yapılamıyor.");
            StartLines(new string[] { needCropsText });
            return;
        }

        int pumpkinCount = gm.GetCropCount(CropType.Pumpkin);
        Debug.Log($"[DeliveryNPC/Anne] Etkileşim | Gün={gm.currentDay}, Balkabağı={pumpkinCount}/{requiredCrops}, hasTalkedDay1={gm.hasTalkedToKeeperDay1}, hasQuestDay2={gm.hasReceivedDeliveryQuestDay2}, hasDeliveredPumpkins={gm.hasDeliveredPumpkins}");

        if (gm.hasDeliveredPumpkins)
        {
            StartLines(new string[] { alreadyDoneText });
            return;
        }

        // Yeterli Balkabağı varsa 1. gün/Bekçi konuşması atlanmış olsa bile teslimatı kilitlemeden tamamla
        if (pumpkinCount >= requiredCrops && gm.UseCrop(CropType.Pumpkin, requiredCrops))
        {
            gm.hasTalkedToKeeperDay1 = true;
            gm.hasReceivedDeliveryQuestDay2 = true;
            gm.hasDeliveredPumpkins = true;

            if (PlayerToolController.Instance != null)
            {
                PlayerToolController.Instance.ShowNotification($"-{requiredCrops} Balkabağı Anneye teslim edildi!");
            }

            CozyHUDManager.CelebrateQuest("Balkabakları Anneye ulaştı.", CropType.Pumpkin);
            StartLines(deliveryDialogue);
        }
        else if (pumpkinCount > 0)
        {
            int missing = requiredCrops - pumpkinCount;
            if (PlayerToolController.Instance != null)
            {
                PlayerToolController.Instance.ShowNotification($"Teslim için {missing} Balkabağı daha gerekiyor ({pumpkinCount}/{requiredCrops})");
            }
            StartLines(new string[] {
                $"{needCropsText}\n\n<color=#FFD740><i>(Elinde {pumpkinCount}/{requiredCrops} Balkabağı var — teslim için {missing} adet daha gerekli.)</i></color>"
            });
        }
        else
        {
            StartLines(new string[] {
                $"{needCropsText}\n\n<color=#FFD740><i>(Teslim için {requiredCrops} Balkabağı gerekiyor — 0/{requiredCrops})</i></color>"
            });
        }
    }

    void StartLines(string[] lines)
    {
        isInConversation = true;
        GirlCoughAudio.TryPlayActiveCoughOnce(0.95f);
        CozyDialogueUI.ShowWithPortraits(
            lines,
            onComplete: null,
            motherPortrait: motherPortrait,
            girlPortrait: girlPortrait,
            deathPortrait: deathPortrait,
            defaultLeftSprite: motherPortrait,
            leftSpeakerKey: "Anne",
            rightSpeakerKey: "Ölüm"
        );
    }
}
