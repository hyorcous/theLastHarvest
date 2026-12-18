using System.Collections;
using UnityEngine;

public class RepairableObject : MonoBehaviour
{
    [Header("Tamir Edilebilir Obje Ayarları")]
    [Tooltip("Boş bırakılırsa sahne adı + yuvarlanmış pozisyondan benzersiz ID otomatik üretilir.")]
    public string repairID = "";
    public string displayName = "Kırık Çit";
    public GameObject brokenVisual;
    public GameObject repairedVisual;

    [Header("Tamir Koşulları")]
    [Tooltip("0 yapılırsa malzeme istemeden doğrudan basılı tutarak tamir edilebilir.")]
    public int requiredMaterials = 2;
    public float holdDuration = 1.5f;
    public float interactRange = 3.0f;

    private Transform playerTransform;
    private bool isRepaired = false;
    private float holdTimer = 0f;
    private bool isShowingPrompt = false;
    private Vector3 repairedBaseScale = Vector3.one;

    public string GetResolvedID()
    {
        if (!string.IsNullOrEmpty(repairID))
            return repairID;

        Vector3 pos = transform.position;
        int rx = Mathf.RoundToInt(pos.x * 100f);
        int ry = Mathf.RoundToInt(pos.y * 100f);
        int rz = Mathf.RoundToInt(pos.z * 100f);
        return $"{gameObject.scene.name}_repair_{rx}_{ry}_{rz}";
    }

    void Start()
    {
        EnsurePlayerReference();

        if (repairedVisual != null)
        {
            repairedBaseScale = repairedVisual.transform.localScale;
        }

        isRepaired = GameManager.Instance != null && GameManager.Instance.IsObjectRepaired(GetResolvedID());
        ApplyVisualState(isRepaired);
    }

    void OnDisable()
    {
        holdTimer = 0f;
        HidePromptIfOwner();
    }

    void OnDestroy()
    {
        HidePromptIfOwner();
    }

    void ApplyVisualState(bool repaired)
    {
        if (brokenVisual != null) brokenVisual.SetActive(!repaired);
        if (repairedVisual != null) repairedVisual.SetActive(repaired);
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

    void Update()
    {
        if (isRepaired) return;

        if (IsBlockedByGameState())
        {
            holdTimer = 0f;
            HidePromptIfOwner();
            return;
        }

        EnsurePlayerReference();
        if (playerTransform == null)
        {
            holdTimer = 0f;
            HidePromptIfOwner();
            return;
        }

        float dist = Vector3.Distance(transform.position, playerTransform.position);
        if (dist > interactRange)
        {
            holdTimer = 0f;
            HidePromptIfOwner();
            return;
        }

        int currentMaterials = GameManager.Instance != null ? GameManager.Instance.repairMaterials : 0;
        bool hasEnough = requiredMaterials <= 0 || currentMaterials >= requiredMaterials;

        if (hasEnough)
        {
            string prompt = requiredMaterials > 0
                ? $"[E] Basılı Tut — {displayName} Tamir Et ({requiredMaterials} Malzeme)"
                : $"[E] Basılı Tut — {displayName} Tamir Et";

            if (Input.GetKey(KeyCode.E))
            {
                float safeDuration = Mathf.Max(0.1f, holdDuration);
                holdTimer += Time.deltaTime;
                float progress = Mathf.Clamp01(holdTimer / safeDuration);

                isShowingPrompt = true;
                if (CozyHUDManager.Instance != null)
                {
                    CozyHUDManager.Instance.ShowInteractionPrompt(this, prompt, progress);
                }

                if (holdTimer >= safeDuration)
                {
                    CompleteRepair();
                }
            }
            else
            {
                holdTimer = 0f;
                isShowingPrompt = true;
                if (CozyHUDManager.Instance != null)
                {
                    CozyHUDManager.Instance.ShowInteractionPrompt(this, prompt, -1f);
                }
            }
        }
        else
        {
            holdTimer = 0f;
            isShowingPrompt = true;
            if (CozyHUDManager.Instance != null)
            {
                CozyHUDManager.Instance.ShowInteractionPrompt(
                    this,
                    $"{displayName} — {requiredMaterials} Malzeme Gerekli (Mevcut: {currentMaterials})",
                    -1f
                );
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                int missing = requiredMaterials - currentMaterials;
                NotifyPlayer($"{displayName} için {missing} malzeme daha gerekli ({currentMaterials}/{requiredMaterials})");
            }
        }
    }

    void CompleteRepair()
    {
        if (isRepaired) return;

        if (requiredMaterials > 0 && GameManager.Instance != null)
        {
            if (!GameManager.Instance.ConsumeRepairMaterial(requiredMaterials))
            {
                holdTimer = 0f;
                return;
            }
        }

        isRepaired = true;
        holdTimer = 0f;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.MarkObjectRepaired(GetResolvedID());
        }

        HidePromptIfOwner();

        if (brokenVisual != null) brokenVisual.SetActive(false);
        if (repairedVisual != null)
        {
            repairedVisual.SetActive(true);
            StartCoroutine(PlayScalePunch(repairedVisual.transform, repairedBaseScale));
        }

        if (FarmAudioManager.Instance != null)
        {
            FarmAudioManager.Instance.PlayRepair();
        }
        else
        {
            FarmAudioManager.EnsureInstance().PlayRepair();
        }

        NotifyPlayer($"{displayName} tamir edildi!");
    }

    IEnumerator PlayScalePunch(Transform target, Vector3 baseScale)
    {
        if (target == null) yield break;

        Vector3 startScale = baseScale * 0.85f;
        Vector3 peakScale = baseScale * 1.12f;

        float upTime = 0.10f;
        float t = 0f;
        while (t < upTime)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / upTime);
            target.localScale = Vector3.Lerp(startScale, peakScale, p);
            yield return null;
        }

        float settleTime = 0.14f;
        t = 0f;
        while (t < settleTime)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / settleTime);
            float ease = 1f - (1f - p) * (1f - p);
            target.localScale = Vector3.Lerp(peakScale, baseScale, ease);
            yield return null;
        }

        target.localScale = baseScale;
    }

    static void NotifyPlayer(string msg)
    {
        if (PlayerToolController.Instance != null)
            PlayerToolController.Instance.ShowNotification(msg);
        else
            CozyHUDManager.Notify(msg);
    }
}
