using UnityEngine;

public class FlourArgumentNPC : MonoBehaviour
{
    [Header("Görünme Günü Ayarı")]
    public int appearOnDay = 3;
    [Tooltip("4. gün karnaval için bu karakterleri farklı yere koyacaksan işaretle")]
    public bool hideOnDay4 = false;

    [Header("Etkileşim Ayarları")]
    public string npcGroupName = "Tartışan Kasabalılar";
    [Range(1.5f, 4.0f)]
    public float interactDistance = 2.5f;
    public int requiredWheatCount = 7;

    [Header("Görev Öncesi (Tartışma)")]
    [TextArea(2, 4)]
    public string[] arguingLines = new string[]
    {
        "<b>Fırıncı:</b>\n\n— O çuvaldaki son un! Çarşıda tek parça ekmek kalmadı, bana bırakmak zorundasın.",
        "<b>Kasabalı:</b>\n\n— Benim evde üç boğaz bekliyor! Parasını verdim, o unu bırakmam.",
        "<b>Fırıncı:</b>\n\n— Bencil olma, fırını yakamazsam yarın herkes aç kalacak!"
    };

    [Header("Buğday Teslimatı (Çözüm)")]
    [TextArea(2, 4)]
    public string[] resolveLines = new string[]
    {
        "<b>Fırıncı:</b>\n\n— Elindeki... taze buğday mı? Bu kuraklıkta bunu nereden buldun?",
        "<b>Ölüm:</b>\n\n— Çiftlikten. İkinize de yetecek kadar var.",
        "<b>Kasabalı:</b>\n\n— <i>(Çuvalı bırakıp derin bir nefes alır)</i> ...Kusura bakma dostum. Kıtlık hepimizin aklını başından aldı.",
        "<b>Fırıncı:</b>\n\n— Önemli değil. Gel, bu buğdayı birlikte öğütelim. Akşama tüm sokağa yetecek ekmek çıkar.",
        "<b>Kasabalı:</b>\n\n— Sana ne kadar teşekkür etsek az, yabancı."
    };

    [Header("Çözüm Sonrası (Barışmış Hal)")]
    [TextArea(2, 4)]
    public string[] afterResolvedLines = new string[]
    {
        "<b>Fırıncı:</b>\n\n— Hamuru yoğurmaya başladık bile. Uzun zamandır ilk kez fırından sıcak ekmek kokusu gelecek."
    };

    private Transform playerTransform;
    private bool isPlayerNear = false;
    private bool isShowingPrompt = false;
    private bool isCurrentlyVisible = true;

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
            () => isCurrentlyVisible && !IsInteractionBlocked(),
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
                CozyHUDManager.Instance.ShowInteractionPrompt(this, $"[E] {npcGroupName}");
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

    static readonly int IsTalkingHash = Animator.StringToHash("IsTalking");
    private Animator[] bodies;
    private bool isInConversation = false;

    // Satır kimdeyse o karakter konuşur, diğeri dinler
    void LateUpdate()
    {
        if (!isInConversation) return;
        if (!CozyDialogueUI.IsOpen) isInConversation = false;

        foreach (Animator body in bodies)
        {
            if (body == null || !body.isActiveAndEnabled || body.runtimeAnimatorController == null) continue;
            string speaker = body.name.Contains("Baker") ? "Fırıncı" : "Kasabalı";
            bool speaking = CozyDialogueUI.IsNpcSpeaking(speaker);
            body.SetBool(IsTalkingHash, speaking);
            if (speaking) NPCInteractionProximity.TurnToward(body.transform, playerTransform);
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

        int day = GameManager.Instance.currentDay;
        if (day < appearOnDay) return false;
        if (hideOnDay4 && day >= 4) return false;
        return true;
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

        Renderer rootRenderer = GetComponent<Renderer>();
        if (rootRenderer != null) rootRenderer.enabled = targetVisible;

        Collider rootCollider = GetComponent<Collider>();
        if (rootCollider != null) rootCollider.enabled = targetVisible;
    }

    void StartInteraction()
    {
        string[] chosenLines;
        bool resolvingNow = false;

        if (GameManager.Instance != null && GameManager.Instance.hasResolvedFlourArgument)
        {
            chosenLines = afterResolvedLines;
        }
        else if (GameManager.Instance != null &&
                 GameManager.Instance.hasReceivedWheatQuestDay3 &&
                 GameManager.Instance.GetCropCount(CropType.Wheat) >= requiredWheatCount)
        {
            chosenLines = resolveLines;
            resolvingNow = true;
        }
        else
        {
            chosenLines = arguingLines;
        }

        if (bodies == null) bodies = GetComponentsInChildren<Animator>(true);
        isInConversation = true;
        CozyDialogueUI.Show(chosenLines, onComplete: () =>
        {
            if (resolvingNow && GameManager.Instance != null)
            {
                if (GameManager.Instance.UseCrop(CropType.Wheat, requiredWheatCount))
                {
                    GameManager.Instance.hasResolvedFlourArgument = true;
                    CozyHUDManager.CelebrateQuest("Kasabalılar barıştı, fırın yeniden yanıyor.", CropType.Wheat);
                }
            }
        });
    }
}
