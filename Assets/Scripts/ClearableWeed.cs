using System.Collections;
using UnityEngine;

public class ClearableWeed : MonoBehaviour
{
    [Header("Temizlenebilir Ot / Dal Ayarları")]
    [Tooltip("Boş bırakılırsa sahne adı + yuvarlanmış pozisyondan benzersiz ID otomatik üretilir.")]
    public string weedID = "";
    public string displayName = "Kuru Ot";
    public int materialReward = 1;
    public float interactRange = 2.6f;
    [Tooltip("Açıkken kuru ot yalnızca 4. slot (Tırpan) seçiliyken biçilebilir; kapalıyken [E] basıldığında otomatik Tırpan seçilip biçilir.")]
    public bool requireScytheEquipped = true;
    [Tooltip("Opsiyonel: Tırpan temas anında oynatılacak partikül efekti.")]
    public ParticleSystem clearParticles;

    private Transform playerTransform;
    private Animator playerAnimator;
    private bool isCleared = false;
    private bool isClearing = false;
    private bool isShowingPrompt = false;
    private float warningCooldown = 0f;

    public bool IsInteractableNow => !isCleared && !isClearing && gameObject.activeInHierarchy;

    public bool IsWithinInteractRange(Transform player)
    {
        if (player == null) return true;
        return Vector3.Distance(player.position, transform.position) <= interactRange;
    }

    public string GetResolvedID()
    {
        if (!string.IsNullOrEmpty(weedID))
            return weedID;

        Vector3 pos = transform.position;
        int rx = Mathf.RoundToInt(pos.x * 100f);
        int ry = Mathf.RoundToInt(pos.y * 100f);
        int rz = Mathf.RoundToInt(pos.z * 100f);
        return $"{gameObject.scene.name}_weed_{rx}_{ry}_{rz}";
    }

    void Start()
    {
        EnsurePlayerReference();

        if (GameManager.Instance != null && GameManager.Instance.IsWeedCleared(GetResolvedID()))
        {
            isCleared = true;
            gameObject.SetActive(false);
        }
    }

    void OnDisable()
    {
        HidePromptIfOwner();
    }

    void OnDestroy()
    {
        HidePromptIfOwner();
    }

    void EnsurePlayerReference()
    {
        if (playerTransform == null || !playerTransform.gameObject.activeInHierarchy)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
            if (player != null)
            {
                playerTransform = player.transform;
                playerAnimator = player.GetComponent<Animator>();
                if (playerAnimator == null || !playerAnimator.enabled || playerAnimator.runtimeAnimatorController == null)
                {
                    Animator[] childAnims = player.GetComponentsInChildren<Animator>(false);
                    playerAnimator = null;
                    for (int i = 0; i < childAnims.Length; i++)
                    {
                        if (childAnims[i] != null && childAnims[i].enabled && childAnims[i].runtimeAnimatorController != null)
                        {
                            playerAnimator = childAnims[i];
                            break;
                        }
                    }
                }
            }
        }
    }

    bool IsBlockedByGameState()
    {
        bool isSleeping = SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping;
        return PauseMenuManager.isPaused ||
               NPCDialogue.isDialogueActive ||
               PlayerToolController.isInventoryOpen ||
               isSleeping ||
               Time.timeScale <= 0f;
    }

    void HidePromptIfOwner()
    {
        if (isShowingPrompt)
        {
            isShowingPrompt = false;
            if (CozyHUDManager.Instance != null)
            {
                CozyHUDManager.Instance.HideInteractionPrompt(this);
            }
        }
    }

    bool IsScytheEquipped()
    {
        PlayerToolController ptc = PlayerToolController.Instance != null
            ? PlayerToolController.Instance
            : FindAnyObjectByType<PlayerToolController>();
        return ptc != null && ptc.currentTool == PlayerToolController.Tool.Scythe;
    }

    void EnsureScytheIfAutoSwitchAllowed()
    {
        if (requireScytheEquipped) return;
        PlayerToolController ptc = PlayerToolController.Instance != null
            ? PlayerToolController.Instance
            : FindAnyObjectByType<PlayerToolController>();
        if (ptc != null && ptc.currentTool != PlayerToolController.Tool.Scythe)
        {
            ptc.currentTool = PlayerToolController.Tool.Scythe;
        }
    }

    void ShowScytheRequiredWarning()
    {
        if (warningCooldown > 0f) return;
        warningCooldown = 1.2f;
        NotifyPlayer("Kuru otu biçmek için [4] Tırpanı seç!");
    }

    void Update()
    {
        if (warningCooldown > 0f)
            warningCooldown -= Time.deltaTime;

        if (isCleared || isClearing) return;

        if (IsBlockedByGameState())
        {
            HidePromptIfOwner();
            return;
        }

        EnsurePlayerReference();
        if (playerTransform == null)
        {
            HidePromptIfOwner();
            return;
        }

        float dist = Vector3.Distance(transform.position, playerTransform.position);
        if (dist <= interactRange && InteractionFocus.Offer(this, transform.position, playerTransform))
        {
            bool hasScythe = IsScytheEquipped();
            bool canCutNow = !requireScytheEquipped || hasScythe;

            isShowingPrompt = true;
            if (CozyHUDManager.Instance != null)
            {
                string prompt = canCutNow ? "[E] Kuru Otu Biç" : "[4] Tırpan ile Biç";
                CozyHUDManager.Instance.ShowInteractionPrompt(this, prompt);
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                if (PlayerToolController.Instance != null && PlayerToolController.Instance.IsMovementLocked)
                    return;

                if (canCutNow)
                {
                    EnsureScytheIfAutoSwitchAllowed();
                    FaceWeed();
                    ClearNow();
                }
                else
                {
                    ShowScytheRequiredWarning();
                }
            }
        }
        else
        {
            HidePromptIfOwner();
        }
    }

    void FaceWeed()
    {
        if (playerTransform == null) return;
        if (PlayerToolController.Instance != null)
        {
            PlayerToolController.Instance.FaceTargetSmoothly(transform.position);
        }
        else
        {
            Vector3 lookDir = transform.position - playerTransform.position;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.001f)
            {
                playerTransform.rotation = Quaternion.LookRotation(lookDir);
            }
        }
    }

    public bool TryClearWithScythe()
    {
        if (isCleared || isClearing || IsBlockedByGameState())
            return false;

        if (PlayerToolController.Instance != null && PlayerToolController.Instance.IsMovementLocked)
            return false;

        EnsurePlayerReference();
        if (playerTransform != null)
        {
            float dist = Vector3.Distance(transform.position, playerTransform.position);
            if (dist > interactRange)
            {
                NotifyPlayer("Çok uzaktasın! Temizlemek için biraz yaklaş.");
                return false;
            }
        }

        if (requireScytheEquipped && !IsScytheEquipped())
        {
            ShowScytheRequiredWarning();
            return false;
        }

        EnsureScytheIfAutoSwitchAllowed();
        FaceWeed();
        return ClearNow();
    }

    bool ClearNow()
    {
        if (isCleared || isClearing) return false;

        isClearing = true;
        HidePromptIfOwner();

        PlayerToolController ptc = PlayerToolController.Instance != null
            ? PlayerToolController.Instance
            : FindAnyObjectByType<PlayerToolController>();

        if (ptc != null)
        {
            bool started = ptc.StartTimedFarmAction(
                PlayerToolController.FarmActionType.Scythe,
                transform.position,
                onImpact: ExecuteClearImpact,
                onCancelled: CancelPendingClear
            );

            if (!started)
            {
                isClearing = false;
                return false;
            }

            return true;
        }

        if (playerAnimator != null)
        {
            playerAnimator.SetTrigger("Pickup");
        }

        ExecuteClearImpact();
        return true;
    }

    void CancelPendingClear()
    {
        if (!isCleared)
        {
            isClearing = false;
        }
    }

    void ExecuteClearImpact()
    {
        if (this == null || !gameObject.activeInHierarchy || isCleared)
            return;

        isCleared = true;

        // Collider'ları vuruş anında kapat
        Collider[] cols3D = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols3D.Length; i++)
        {
            if (cols3D[i] != null) cols3D[i].enabled = false;
        }

        Collider2D[] cols2D = GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < cols2D.Length; i++)
        {
            if (cols2D[i] != null) cols2D[i].enabled = false;
        }

        HidePromptIfOwner();

        int totalMaterials = materialReward;
        if (GameManager.Instance != null)
        {
            GameManager.Instance.MarkWeedCleared(GetResolvedID());
            GameManager.Instance.AddRepairMaterial(materialReward);
            totalMaterials = GameManager.Instance.repairMaterials;
        }

        if (FarmAudioManager.Instance != null)
        {
            FarmAudioManager.Instance.PlayWeedClear();
        }
        else
        {
            FarmAudioManager.EnsureInstance().PlayWeedClear();
        }

        if (clearParticles != null)
        {
            clearParticles.transform.SetParent(null, true);
            if (!clearParticles.gameObject.activeSelf)
                clearParticles.gameObject.SetActive(true);
            clearParticles.Play(true);
        }

        NotifyPlayer($"{displayName} temizlendi (+{materialReward} Malzeme | Toplam: {totalMaterials})");
        StartCoroutine(ScaleDownAndDeactivate());
    }

    IEnumerator ScaleDownAndDeactivate()
    {
        Vector3 startScale = transform.localScale;
        Vector3 popScale = startScale * 1.12f;

        float popDuration = 0.045f;
        float t = 0f;
        while (t < popDuration)
        {
            t += Time.deltaTime;
            transform.localScale = Vector3.Lerp(startScale, popScale, Mathf.Clamp01(t / popDuration));
            yield return null;
        }

        float shrinkDuration = 0.16f;
        t = 0f;
        while (t < shrinkDuration)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / shrinkDuration);
            transform.localScale = Vector3.Lerp(popScale, Vector3.zero, p * p);
            yield return null;
        }

        transform.localScale = Vector3.zero;
        gameObject.SetActive(false);
    }

    static void NotifyPlayer(string msg)
    {
        if (PlayerToolController.Instance != null)
            PlayerToolController.Instance.ShowNotification(msg);
        else
            CozyHUDManager.Notify(msg);
    }
}
