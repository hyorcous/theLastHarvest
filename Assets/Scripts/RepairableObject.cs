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

    [Header("Gün Kilidi")]
    [Tooltip("Bu obje kaçıncı günden itibaren tamir edilebilir (1 = hemen, 2 = 2. günden itibaren).")]
    public int minRepairDay = 1;
    public string lockedBeforeDayMessage = "Önce tarlayı toparlayayım, çitlere yarın bakabilirim.";

    private Transform playerTransform;
    private Collider[] cachedColliders;
    private Bounds cachedFallbackBounds;
    private bool hasFallbackBounds = false;
    private bool isRepaired = false;
    private float holdTimer = 0f;
    private bool isShowingPrompt = false;
    private Vector3 repairedBaseScale = Vector3.one;

    // Tamir sırasında her çekiç vuruşuyla doğrulan kırık parçalar
    private struct Piece
    {
        public Transform transform;
        public Vector3 brokenPosition, soundPosition;
        public Quaternion brokenRotation, soundRotation;
    }
    private readonly System.Collections.Generic.List<Piece> pieces = new System.Collections.Generic.List<Piece>();
    private bool isHammering = false;
    private float raise = 0f;
    private float raiseTarget = 0f;

    [Tooltip("0'dan büyükse oyuncu diz çöküp bu kadar kez çekiç vurur; süre buna göre ayarlanır.")]
    public int hammerHits = 0;

    public void AddPiece(Transform piece, Vector3 soundPosition, Quaternion soundRotation)
    {
        pieces.Add(new Piece
        {
            transform = piece,
            brokenPosition = piece.position, brokenRotation = piece.rotation,
            soundPosition = soundPosition, soundRotation = soundRotation
        });
    }

    void SetHammering(bool on)
    {
        if (on == isHammering) return;
        isHammering = on;
        if (!on)
        {
            RepairHammer.End();
            raiseTarget = 0f; // yarıda bırakılırsa parçalar geri devrilir
            return;
        }
        Vector3 closest = GetClosestPoint(playerTransform.position);
        RepairHammer.Begin(playerTransform, closest, () => raiseTarget = Mathf.Min(0.92f, raiseTarget + 0.92f / Mathf.Max(1, hammerHits)));
    }

    Vector3 GetClosestPoint(Vector3 from)
    {
        BoxCollider box = GetComponent<BoxCollider>();
        return box != null ? box.ClosestPoint(from) : transform.position;
    }

    void UpdatePieces()
    {
        if (pieces.Count == 0 || Mathf.Approximately(raise, raiseTarget)) return;
        raise = Mathf.MoveTowards(raise, raiseTarget, Time.deltaTime * 2.6f);
        foreach (Piece p in pieces)
        {
            if (p.transform == null) continue;
            p.transform.SetPositionAndRotation(
                Vector3.Lerp(p.brokenPosition, p.soundPosition, raise),
                Quaternion.Slerp(p.brokenRotation, p.soundRotation, raise));
        }
    }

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
        CacheInteractionBounds();

        if (repairedVisual != null)
        {
            repairedBaseScale = repairedVisual.transform.localScale;
        }

        if (hammerHits > 0) holdDuration = RepairHammer.DurationForHits(hammerHits);

        isRepaired = GameManager.Instance != null && GameManager.Instance.IsObjectRepaired(GetResolvedID());
        ApplyVisualState(isRepaired);
    }

    void CacheInteractionBounds()
    {
        cachedColliders = GetComponentsInChildren<Collider>(true);
        hasFallbackBounds = false;

        Renderer[] rends = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            if (rends[i] == null) continue;
            if (!hasFallbackBounds)
            {
                cachedFallbackBounds = rends[i].bounds;
                hasFallbackBounds = true;
            }
            else
            {
                cachedFallbackBounds.Encapsulate(rends[i].bounds);
            }
        }
    }

    float GetDistanceToPlayer(Vector3 playerPos)
    {
        float bestDist = float.MaxValue;

        if (cachedColliders != null && cachedColliders.Length > 0)
        {
            for (int i = 0; i < cachedColliders.Length; i++)
            {
                Collider col = cachedColliders[i];
                if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;

                Vector3 closest = col.bounds.ClosestPoint(playerPos);
                float d = Vector3.Distance(closest, playerPos);
                if (d < bestDist) bestDist = d;
            }
        }

        if (bestDist < float.MaxValue)
            return bestDist;

        if (hasFallbackBounds)
        {
            Vector3 closest = cachedFallbackBounds.ClosestPoint(playerPos);
            return Vector3.Distance(closest, playerPos);
        }

        return Vector3.Distance(transform.position, playerPos);
    }

    void OnDisable()
    {
        holdTimer = 0f;
        if (isHammering) SetHammering(false);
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
               CozyDialogueUI.IsOpen ||
               PlayerToolController.isInventoryOpen ||
               FlowerBloomCinematic.isCinematicActive ||
               EndingManager.isEndingActive ||
               SceneFader.IsFading ||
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

        UpdateInteraction();
        // Tuş bırakıldı, menü açıldı ya da uzaklaşıldıysa çekiç de dursun
        if (hammerHits > 0 && !isRepaired) SetHammering(holdTimer > 0f);
        UpdatePieces();
    }

    void UpdateInteraction()
    {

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

        float dist = GetDistanceToPlayer(playerTransform.position);
        if (dist > interactRange || !InteractionFocus.Offer(this, transform.position, playerTransform))
        {
            holdTimer = 0f;
            HidePromptIfOwner();
            return;
        }

        int currentDay = GameManager.Instance != null ? GameManager.Instance.currentDay : 1;
        if (currentDay < minRepairDay)
        {
            holdTimer = 0f;
            isShowingPrompt = true;
            if (CozyHUDManager.Instance != null)
            {
                CozyHUDManager.Instance.ShowInteractionPrompt(this, $"[E] {displayName}", -1f);
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                string msg = string.IsNullOrWhiteSpace(lockedBeforeDayMessage)
                    ? $"Bu {displayName.ToLower()} henüz tamir edilemez."
                    : lockedBeforeDayMessage;
                NotifyPlayer(msg);
            }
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
        if (isHammering) SetHammering(false);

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
