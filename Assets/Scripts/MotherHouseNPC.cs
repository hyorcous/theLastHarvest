using UnityEngine;

public class MotherHouseNPC : MonoBehaviour
{
    [Header("Etkileşim Ayarları")]
    public string npcName = "Anne";
    public float interactDistance = 3f;
    public int requiredPumpkins = 6;

    [Header("Konuşmacı Portreleri")]
    public Sprite motherPortrait;
    public Sprite girlPortrait;
    public Sprite deathPortrait;

    [Header("Yataktaki Kız Objesi")]
    [Tooltip("4. günde kız iyileşip karnavala katıldığında otomatik gizlenir")]
    public GameObject sickGirlInBed;

    [Header("1. Balkabağı Yokken / Görev Öncesi")]
    [TextArea(2, 4)]
    public string[] worriedLines = new string[]
    {
        "<b>Anne:</b>\n\n— Lütfen sessiz ol... Kızım günlerdir ateşler içinde yatıyor.",
        "<b>Anne:</b>\n\n— Kıtlıktan beri boğazından sıcak bir lokma geçmedi. Elimizde hiçbir şey kalmadı..."
    };

    [Header("2. Balkabağı Teslimatı (2. Gün)")]
    [TextArea(2, 4)]
    public string[] deliveryLines = new string[]
    {
        "<b>Anne:</b>\n\n— Bu... bunlar taze balkabağı mı? Eski fener bekçisi mi gönderdi?",
        "<b>Ölüm:</b>\n\n— Evet. Kızın için.",
        "<b>Anne:</b>\n\n— <i>(Gözleri dolarak balkabaklarını alır)</i> Sana nasıl teşekkür edeceğimi bilmiyorum... Hemen sıcak bir çorba yapacağım.",
        "<b>Küçük Kız:</b>\n\n— <i>(Yataktan kısık bir sesle)</i> Anne... çok güzel kokuyor..."
    };

    [Header("3. Teslimat Sonrası (2. ve 3. Gün)")]
    [TextArea(2, 4)]
    public string[] afterDeliveryLines = new string[]
    {
        "<b>Anne:</b>\n\n— Çorbayı içtikten sonra ateşi düştü. Şimdi huzurla uyuyor. Bunu sana borçluyuz."
    };

    [Header("4. Gün (Karnaval Günü)")]
    [TextArea(2, 4)]
    public string[] day4CarnivalLines = new string[]
    {
        "<b>Anne:</b>\n\n— Baksana, yatak boş! Kızım tamamen iyileşti, sabah erkenden meydandaki karnaval hazırlıklarına koştu."
    };

    private Transform playerTransform;
    private Animator animator;
    private bool hasIsTalkingParam = false;
    private int isTalkingParamHash;
    private bool isPlayerNear = false;
    private bool isShowingPrompt = false;

    void Start()
    {
        EnsurePlayerReference();
        CacheAnimator();

        // 4. günde kız iyileştiği için yataktaki hasta halini gizle
        if (sickGirlInBed != null && GameManager.Instance != null && GameManager.Instance.currentDay >= 4)
        {
            sickGirlInBed.SetActive(false);
        }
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
        HidePrompt();
    }

    void OnDestroy()
    {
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

        isPlayerNear = Vector3.Distance(transform.position, playerTransform.position) <= interactDistance
            && InteractionFocus.Offer(this, transform.position, playerTransform);

        if (isPlayerNear)
        {
            if (CozyHUDManager.Instance != null)
            {
                CozyHUDManager.Instance.ShowInteractionPrompt(this, $"[E] {npcName}");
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

    void StartInteraction()
    {
        GameManager gm = GameManager.Instance;
        int day = gm != null ? gm.currentDay : 1;
        int pumpkinCount = gm != null ? gm.GetCropCount(CropType.Pumpkin) : 0;

        Debug.Log($"[MotherHouseNPC/Anne] Etkileşim | Gün={day}, Balkabağı={pumpkinCount}/{requiredPumpkins}, hasTalkedDay1={(gm != null && gm.hasTalkedToKeeperDay1)}, hasQuestDay2={(gm != null && gm.hasReceivedDeliveryQuestDay2)}, hasDeliveredPumpkins={(gm != null && gm.hasDeliveredPumpkins)}");

        string[] chosenLines;
        bool deliveringNow = false;

        if (gm != null && gm.hasDeliveredPumpkins)
        {
            chosenLines = day >= 4 ? day4CarnivalLines : afterDeliveryLines;
        }
        else if (gm != null && pumpkinCount >= requiredPumpkins)
        {
            // Yeterli balkabağı varsa görev konuşması atlanmış olsa bile teslimata izin ver
            chosenLines = deliveryLines;
            deliveringNow = true;
        }
        else if (day >= 4)
        {
            chosenLines = day4CarnivalLines;
        }
        else if (pumpkinCount > 0)
        {
            int missing = requiredPumpkins - pumpkinCount;
            if (PlayerToolController.Instance != null)
            {
                PlayerToolController.Instance.ShowNotification($"Teslim için {missing} Balkabağı daha gerekiyor ({pumpkinCount}/{requiredPumpkins})");
            }
            string[] linesWithHint = new string[worriedLines.Length];
            for (int i = 0; i < worriedLines.Length; i++) linesWithHint[i] = worriedLines[i];
            if (linesWithHint.Length > 0)
            {
                linesWithHint[linesWithHint.Length - 1] += $"\n\n<color=#FFD740><i>(Elinde {pumpkinCount}/{requiredPumpkins} Balkabağı var — teslim için {missing} adet daha gerekli.)</i></color>";
            }
            chosenLines = linesWithHint;
        }
        else
        {
            chosenLines = worriedLines;
        }

        isInConversation = true;
        if (day < 4)
        {
            GirlCoughAudio.TryPlayActiveCoughOnce(0.95f);
        }
        CozyDialogueUI.ShowWithPortraits(
            chosenLines,
            onComplete: () =>
            {
                if (deliveringNow && GameManager.Instance != null)
                {
                    if (GameManager.Instance.UseCrop(CropType.Pumpkin, requiredPumpkins))
                    {
                        GameManager.Instance.hasTalkedToKeeperDay1 = true;
                        GameManager.Instance.hasReceivedDeliveryQuestDay2 = true;
                        GameManager.Instance.hasDeliveredPumpkins = true;
                        CozyHUDManager.CelebrateQuest("Balkabakları Anneye ulaştı.", CropType.Pumpkin);

                        if (PlayerToolController.Instance != null)
                        {
                            PlayerToolController.Instance.ShowNotification($"-{requiredPumpkins} Balkabağı Anneye teslim edildi!");
                        }
                    }
                }
            },
            motherPortrait: motherPortrait,
            girlPortrait: girlPortrait,
            deathPortrait: deathPortrait,
            defaultLeftSprite: motherPortrait,
            leftSpeakerKey: "Anne",
            rightSpeakerKey: "Ölüm"
        );
    }
}
