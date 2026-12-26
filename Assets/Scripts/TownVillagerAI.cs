using UnityEngine;
using UnityEngine.AI;

public class TownVillagerAI : MonoBehaviour
{
    private enum VillagerState
    {
        IdleWaiting,
        Moving,
        Talking,
        PostDialogueWait
    }

    [Header("Kimlik & Etkileşim")]
    public string villagerName = "Kasabalı";
    public string interactVerb = "Konuş";
    [Range(1.5f, 4.0f)]
    public float interactRange = 2.5f;
    [Tooltip("Opsiyonel: Atanırsa CozyDialogueUI içinde sol portre olarak gösterilir.")]
    public Sprite villagerPortrait;

    [Header("Ortaya Çıkma Koşulları (Dinamik Canlanma)")]
    public int minDayToAppear = 1;
    public bool requirePumpkinsDelivered = false;
    public bool requireFlourResolved = false;
    public bool requireCarnivalStarted = false;
    public bool hideUntilConditionMet = true;

    [Header("NavMesh Dolaşma / Devriye Ayarları")]
    [Tooltip("Doluysa bu noktalar arasında gezer; boşsa başlangıç konumu etrafında wanderRadius içinde serbest dolaşır.")]
    public Transform[] waypoints;
    public bool randomWaypointOrder = false;
    public float wanderRadius = 7f;
    public float walkSpeed = 1.5f;
    [Tooltip("Yürüme animasyonunun 1x hızda, ölçek 1 iken ayak kaydırmadan karşıladığı hız (m/sn). Mixamo yürüyüşü ≈ 0.78 (ölçüldü).")]
    public float walkAnimSpeedAtScale1 = 0.78f;
    [Tooltip("Animasyon en fazla bu kadar hızlandırılır; yürüme hızı da buna göre sınırlanır (ayaklar kaymasın).")]
    public float maxWalkAnimSpeedup = 1.3f;
    public float minWaitTime = 2f;
    public float maxWaitTime = 5.5f;
    public float turnSpeed = 6f;
    public float maxTravelTime = 16f;
    public float resumeDelayAfterDialogue = 0.9f;

    [Header("Animator Parametre Adları (Opsiyonel)")]
    public string speedParam = "Speed";
    public string isWalkingParam = "IsWalking";

    [Header("İlerlemeye Göre Kısa Diyaloglar")]
    [Tooltip("Açıkken her konuşmada o aşamadan rastgele 1 kısa cümle seçer; kapalıyken tüm diziyi sırayla oynatır.")]
    public bool pickSingleRandomLine = true;

    [TextArea(2, 4)]
    public string[] stage1Lines = new string[]
    {
        "Toprak kupkuru... İnsanların yüzünde nefes alacak hâl kalmadı.",
        "Eskiden bu meydan çocuk sesleriyle dolardı. Şimdi sadece rüzgâr esiyor.",
        "Fırın günlerdir yanmıyor. Kıtlık hepimizi susturdu..."
    };

    [TextArea(2, 4)]
    public string[] stage2Lines = new string[]
    {
        "Duydun mu? Hasta kıza çiftlikten taze balkabağı gelmiş. Uzun zamandır ilk güzel haber bu.",
        "Rüzgâr bile bugün biraz daha yumuşak esiyor sanki. Çiftlikte bir şeyler değişiyor.",
        "İnsanlar yeniden kapı önlerine çıkmaya başladı. Belki ada tamamen ölmemiştir..."
    };

    [TextArea(2, 4)]
    public string[] stage3Lines = new string[]
    {
        "Fırından taze ekmek kokusu geliyor! Uzun zamandır ilk kez sokağımız böyle kokuyor.",
        "Fırıncıyla kasabalı az önce barıştı, birlikte hamur yoğuruyorlar. Sağ olasın yabancı.",
        "Sıcak bir somun ekmek bile herkesin omuzlarından yükü aldı."
    };

    [TextArea(2, 4)]
    public string[] stage4Lines = new string[]
    {
        "Meydan yeniden cıvıl cıvıl! Bu karnavalı yıllardır bekliyorduk.",
        "Her şey senin emeğinle canlandı. Adanın en güzel gününü yaşıyoruz!",
        "Çocuklar gülüyor, masalar doluyor... Bize yeniden umut verdiğin için teşekkürler!"
    };

    private NavMeshAgent agent;
    private Animator animator;
    private Renderer[] cachedRenderers;
    private Collider[] cachedColliders;
    private Transform playerTransform;

    private Vector3 homePosition;
    private Vector3 lastPosition;
    private VillagerState currentState = VillagerState.IdleWaiting;
    private bool isVisible = true;
    private bool isShowingPrompt = false;
    private bool wasPausedByWorldState = false;

    private float visibilityCheckTimer = 0f;
    private float waitTimer = 0f;
    private float travelTimer = 0f;
    private float stuckTimer = 0f;
    private float postDialogueTimer = 0f;
    private int currentWaypointIndex = -1;
    private int lastRandomLineIndex = -1;

    // Animator parametre önbelleği (tanımsız parametre uyarısını önler)
    private bool hasSpeedParam = false;
    private bool hasIsWalkingParam = false;
    private int speedParamHash;
    private int isWalkingParamHash;
    private bool hasIsTalkingParam = false;
    static readonly int IsTalkingHash = Animator.StringToHash("IsTalking");

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        AlignRootToVisual();

        homePosition = transform.position;
        lastPosition = transform.position;

        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        cachedColliders = GetComponentsInChildren<Collider>(true);
        NPCInteractionProximity.NormalizeTriggerColliders(transform, interactRange);
    }

    // Sahnede model, NavMesh'te yürüyen kökten metrelerce uzağa yerleştirilmiş olabiliyor; bu durumda
    // köylü duvarların içinden geçer. Görünen yer korunur, kök modelin altına taşınır.
    void AlignRootToVisual()
    {
        if (animator == null || animator.transform == transform) return;

        Transform visual = animator.transform;
        Vector3 offset = visual.position - transform.position;
        offset.y = 0f;
        if (offset.magnitude < 0.3f) return;

        bool agentWasEnabled = agent != null && agent.enabled;
        if (agentWasEnabled) agent.enabled = false;

        Vector3 target = transform.position + offset;
        if (NavMesh.SamplePosition(target, out NavMeshHit hit, 4f, NavMesh.AllAreas))
        {
            target.x = hit.position.x;
            target.z = hit.position.z;
        }
        transform.position = target;
        visual.position = new Vector3(target.x, visual.position.y, target.z);

        if (agentWasEnabled) agent.enabled = true;
    }

    void OnValidate()
    {
        interactRange = Mathf.Clamp(interactRange, 1.5f, 4.0f);
        NPCInteractionProximity.NormalizeTriggerColliders(transform, interactRange);
    }

    void OnEnable()
    {
        NPCInteractionProximity.Register(
            this,
            () => isVisible && !IsInteractionBlocked() && NPCInteractionProximity.HasActiveVisualRenderer(transform, cachedRenderers),
            () => NPCInteractionProximity.GetVisualWorldAnchor(transform, cachedRenderers),
            () => interactRange
        );
    }

    void Start()
    {
        EnsurePlayerReference();
        CacheAnimatorParameters();
        ConfigureAgentDefaults();

        ApplyVisibilityState(EvaluateVisibility(), force: true);

        waitTimer = Random.Range(0.8f, Mathf.Max(1f, minWaitTime));
        currentState = VillagerState.IdleWaiting;
        UpdateAnimator(0f, false);

        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            if (animator.runtimeAnimatorController != null)
            {
                int idleStateHash = Animator.StringToHash("Idle");
                if (animator.HasState(0, idleStateHash))
                {
                    animator.Play(idleStateHash, 0, Random.value);
                }
            }
        }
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

    float NaturalWalkSpeed()
    {
        float scale = animator != null ? Mathf.Abs(animator.transform.lossyScale.y) : 1f;
        return Mathf.Max(0.1f, walkAnimSpeedAtScale1 * Mathf.Max(0.1f, scale));
    }

    // Ayak kaymasını önlemek için yürüme hızı animasyonun taşıyabileceğiyle sınırlı
    float EffectiveWalkSpeed()
    {
        return Mathf.Max(0.1f, Mathf.Min(walkSpeed, NaturalWalkSpeed() * maxWalkAnimSpeedup));
    }

    void ConfigureAgentDefaults()
    {
        if (agent == null) return;
        agent.speed = EffectiveWalkSpeed();
        agent.angularSpeed = Mathf.Max(120f, turnSpeed * 45f);
        agent.stoppingDistance = Mathf.Max(agent.stoppingDistance, 0.3f);
    }

    void CacheAnimatorParameters()
    {
        hasSpeedParam = false;
        hasIsWalkingParam = false;
        hasIsTalkingParam = false;

        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        AnimatorControllerParameter[] parameters = animator.parameters;
        if (parameters == null) return;

        for (int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter p = parameters[i];
            if (!string.IsNullOrEmpty(speedParam) && p.name == speedParam && p.type == AnimatorControllerParameterType.Float)
            {
                hasSpeedParam = true;
                speedParamHash = Animator.StringToHash(speedParam);
            }
            else if (!string.IsNullOrEmpty(isWalkingParam) && p.name == isWalkingParam && p.type == AnimatorControllerParameterType.Bool)
            {
                hasIsWalkingParam = true;
                isWalkingParamHash = Animator.StringToHash(isWalkingParam);
            }
            else if (p.name == "IsTalking" && p.type == AnimatorControllerParameterType.Bool)
            {
                hasIsTalkingParam = true;
            }
        }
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

    bool IsConditionMet()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
        {
            return minDayToAppear <= 1 &&
                   !requirePumpkinsDelivered &&
                   !requireFlourResolved &&
                   !requireCarnivalStarted;
        }

        if (gm.currentDay < minDayToAppear) return false;
        if (requirePumpkinsDelivered && !gm.hasDeliveredPumpkins) return false;
        if (requireFlourResolved && !gm.hasResolvedFlourArgument) return false;
        if (requireCarnivalStarted && !gm.hasStartedCarnival) return false;

        return true;
    }

    // Hikâye: ilk gün kasaba bomboş, köylüler en erken 2. gün görünür (Inspector ayarından bağımsız)
    private const int FirstVillagerDay = 2;

    bool EvaluateVisibility()
    {
        if (GameManager.Instance != null && GameManager.Instance.currentDay < FirstVillagerDay) return false;
        return !hideUntilConditionMet || IsConditionMet();
    }

    void ApplyVisibilityState(bool targetVisible, bool force)
    {
        if (!force && isVisible == targetVisible) return;

        isVisible = targetVisible;

        if (cachedRenderers != null)
        {
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                if (cachedRenderers[i] != null)
                    cachedRenderers[i].enabled = targetVisible;
            }
        }

        if (cachedColliders != null)
        {
            for (int i = 0; i < cachedColliders.Length; i++)
            {
                if (cachedColliders[i] != null)
                    cachedColliders[i].enabled = targetVisible;
            }
        }

        if (agent != null)
        {
            if (!targetVisible && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                if (agent.hasPath) agent.ResetPath();
            }
            agent.enabled = targetVisible;
        }

        if (!targetVisible)
        {
            HidePrompt();
            currentState = VillagerState.IdleWaiting;
            UpdateAnimator(0f, false);
        }
        else
        {
            ConfigureAgentDefaults();
            waitTimer = Random.Range(0.5f, Mathf.Max(0.8f, minWaitTime));
            currentState = VillagerState.IdleWaiting;
        }
    }

    bool IsAgentReadyOnNavMesh()
    {
        return agent != null && agent.enabled && agent.gameObject.activeInHierarchy && agent.isOnNavMesh;
    }

    bool IsMovementPaused()
    {
        if (PauseMenuManager.isPaused) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        if (EndingManager.isEndingActive) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        if (SceneFader.IsFading) return true;
        return false;
    }

    bool IsInteractionBlocked()
    {
        if (IsMovementPaused()) return true;
        if (NPCDialogue.isDialogueActive) return true;
        if (PlayerToolController.isInventoryOpen) return true;
        if (currentState == VillagerState.Talking) return true;
        return false;
    }

    void Update()
    {
        // Hafif aralıklarla ortaya çıkma koşulunu kontrol et (görev tamamlanınca veya F1 ile değişince anında belirir)
        if (currentState != VillagerState.Talking)
        {
            visibilityCheckTimer -= Time.unscaledDeltaTime;
            if (visibilityCheckTimer <= 0f)
            {
                visibilityCheckTimer = 0.35f;
                ApplyVisibilityState(EvaluateVisibility(), force: false);
            }
        }

        if (!isVisible)
        {
            HidePrompt();
            return;
        }

        // Oyun durumu kilitliyken hareketi ve prompt'u güvenle duraklat
        if (IsMovementPaused())
        {
            HidePrompt();
            if (IsAgentReadyOnNavMesh() && !agent.isStopped)
            {
                agent.isStopped = true;
                wasPausedByWorldState = true;
            }
            UpdateAnimator(0f, false);
            return;
        }

        if (wasPausedByWorldState)
        {
            wasPausedByWorldState = false;
            if (IsAgentReadyOnNavMesh() && currentState == VillagerState.Moving)
            {
                agent.isStopped = false;
            }
        }

        // Etkileşim & [E] Prompt kontrolü
        UpdatePlayerInteraction();

        // Hareket / Konuşma durum makinesi
        switch (currentState)
        {
            case VillagerState.Talking:
                UpdateTalking();
                break;

            case VillagerState.PostDialogueWait:
                UpdatePostDialogueWait();
                break;

            case VillagerState.Moving:
                UpdateMoving();
                break;

            case VillagerState.IdleWaiting:
            default:
                UpdateIdleWaiting();
                break;
        }

        lastPosition = transform.position;
    }

    void UpdatePlayerInteraction()
    {
        if (IsInteractionBlocked())
        {
            HidePrompt();
            return;
        }

        EnsurePlayerReference();
        if (playerTransform == null)
        {
            HidePrompt();
            return;
        }

        if (!NPCInteractionProximity.HasActiveVisualRenderer(transform, cachedRenderers))
        {
            HidePrompt();
            return;
        }

        if (NPCInteractionProximity.IsClosestInteractiveNPC(this, playerTransform))
        {
            ShowPrompt();

            if (Input.GetKeyDown(KeyCode.E))
            {
                StartVillagerDialogue();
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
            string label = string.IsNullOrWhiteSpace(interactVerb)
                ? $"[E] {villagerName}"
                : $"[E] {villagerName} ({interactVerb})";
            CozyHUDManager.Instance.ShowInteractionPrompt(this, label);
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

    void StartVillagerDialogue()
    {
        HidePrompt();
        StopAgentCleanly();

        currentState = VillagerState.Talking;
        UpdateAnimator(0f, false);

        string[] linesToPlay = BuildDialogueLinesForCurrentStage();
        if (linesToPlay == null || linesToPlay.Length == 0)
        {
            OnDialogueFinished();
            return;
        }

        CozyDialogueUI.EnsureInstance().StartDialogue(
            linesToPlay,
            onComplete: OnDialogueFinished,
            leftPortraitSprite: villagerPortrait,
            rightPortraitSprite: null,
            leftSpeakerKey: villagerName,
            rightSpeakerKey: "Ölüm"
        );
        QuestJournal.OnVillagerMet(gameObject.name);
    }

    void OnDialogueFinished()
    {
        if (currentState != VillagerState.Talking) return;

        currentState = VillagerState.PostDialogueWait;
        postDialogueTimer = Mathf.Max(0.2f, resumeDelayAfterDialogue);
        UpdateAnimator(0f, false);
    }

    string[] BuildDialogueLinesForCurrentStage()
    {
        string[] source = ResolveActiveStageLines();
        if (source == null || source.Length == 0)
            return null;

        if (pickSingleRandomLine)
        {
            int chosenIndex = PickRandomLineIndex(source.Length);
            return new string[] { FormatVillagerLine(source[chosenIndex]) };
        }

        string[] formatted = new string[source.Length];
        for (int i = 0; i < source.Length; i++)
        {
            formatted[i] = FormatVillagerLine(source[i]);
        }
        return formatted;
    }

    int PickRandomLineIndex(int count)
    {
        if (count <= 1) return 0;

        int idx = Random.Range(0, count);
        if (idx == lastRandomLineIndex)
        {
            idx = (idx + 1 + Random.Range(0, count - 1)) % count;
        }
        lastRandomLineIndex = idx;
        return idx;
    }

    string FormatVillagerLine(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";

        string trimmed = raw.Trim();
        // Zaten konuşmacı başlığı veya italik anlatım içeriyorsa dokunma
        if (trimmed.StartsWith("<b>") || trimmed.StartsWith("<i>") || trimmed.Contains(":\n"))
            return trimmed;

        string speaker = string.IsNullOrWhiteSpace(villagerName) ? "Kasabalı" : villagerName.Trim();
        return $"<b>{speaker}:</b>\n\n— {trimmed}";
    }

    string[] ResolveActiveStageLines()
    {
        GameManager gm = GameManager.Instance;

        if (gm != null)
        {
            if ((gm.hasStartedCarnival || gm.currentDay >= 4) && HasNonEmptyLines(stage4Lines))
                return stage4Lines;

            if (gm.hasResolvedFlourArgument && HasNonEmptyLines(stage3Lines))
                return stage3Lines;

            if (gm.hasDeliveredPumpkins && HasNonEmptyLines(stage2Lines))
                return stage2Lines;
        }

        if (HasNonEmptyLines(stage1Lines)) return stage1Lines;
        if (HasNonEmptyLines(stage2Lines)) return stage2Lines;
        if (HasNonEmptyLines(stage3Lines)) return stage3Lines;
        if (HasNonEmptyLines(stage4Lines)) return stage4Lines;
        return null;
    }

    static bool HasNonEmptyLines(string[] lines)
    {
        if (lines == null || lines.Length == 0) return false;
        for (int i = 0; i < lines.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(lines[i])) return true;
        }
        return false;
    }

    void UpdateTalking()
    {
        RotateTowardPlayer();
        UpdateAnimator(0f, false);

        // Diyalog dışarıdan zorla kapatıldıysa (sahne geçişi vb.) konuşma kilidinden çık
        if (!CozyDialogueUI.IsOpen && !NPCDialogue.isDialogueActive)
        {
            OnDialogueFinished();
        }
    }

    void UpdatePostDialogueWait()
    {
        RotateTowardPlayer();
        UpdateAnimator(0f, false);

        postDialogueTimer -= Time.deltaTime;
        if (postDialogueTimer <= 0f)
        {
            currentState = VillagerState.IdleWaiting;
            waitTimer = Random.Range(0.6f, Mathf.Max(0.9f, minWaitTime * 0.6f));
        }
    }

    void UpdateIdleWaiting()
    {
        UpdateAnimator(0f, false);

        // NavMesh henüz bake edilmemişse hata vermeden olduğu yerde sakinçe bekle
        if (!IsAgentReadyOnNavMesh())
            return;

        waitTimer -= Time.deltaTime;
        if (waitTimer <= 0f)
        {
            if (TryStartNextDestination())
            {
                currentState = VillagerState.Moving;
                travelTimer = 0f;
                stuckTimer = 0f;
            }
            else
            {
                waitTimer = Random.Range(1.5f, 3f);
            }
        }
    }

    void UpdateMoving()
    {
        if (!IsAgentReadyOnNavMesh())
        {
            currentState = VillagerState.IdleWaiting;
            waitTimer = Random.Range(minWaitTime, Mathf.Max(minWaitTime, maxWaitTime));
            UpdateAnimator(0f, false);
            return;
        }

        agent.speed = EffectiveWalkSpeed();
        travelTimer += Time.deltaTime;

        float currentSpeed = agent.velocity.magnitude;
        float movedThisFrame = Vector3.Distance(transform.position, lastPosition);

        if (!agent.pathPending)
        {
            float arriveThreshold = Mathf.Max(agent.stoppingDistance, 0.4f);
            bool arrived = !agent.hasPath ||
                           agent.pathStatus == NavMeshPathStatus.PathInvalid ||
                           agent.remainingDistance <= arriveThreshold;

            if (movedThisFrame < 0.002f && currentSpeed < 0.05f)
                stuckTimer += Time.deltaTime;
            else
                stuckTimer = 0f;

            bool timedOut = travelTimer >= Mathf.Max(4f, maxTravelTime) || stuckTimer >= 2.5f;

            if (arrived || timedOut)
            {
                StopAgentCleanly();
                currentState = VillagerState.IdleWaiting;
                waitTimer = Random.Range(Mathf.Max(0.5f, minWaitTime), Mathf.Max(minWaitTime, maxWaitTime));
                UpdateAnimator(0f, false);
                return;
            }
        }

        bool walking = agent.velocity.sqrMagnitude > 0.04f;
        UpdateAnimator(currentSpeed, walking);
    }

    bool TryStartNextDestination()
    {
        if (!IsAgentReadyOnNavMesh()) return false;

        // 1. Waypoint listesi atanmışsa noktalar arasında devriye gez
        if (HasValidWaypoints())
        {
            Transform wp = PickNextWaypoint();
            if (wp != null)
            {
                Vector3 targetPos = wp.position;
                if (NavMesh.SamplePosition(targetPos, out NavMeshHit wpHit, 3.0f, NavMesh.AllAreas))
                {
                    targetPos = wpHit.position;
                }

                agent.isStopped = false;
                if (agent.SetDestination(targetPos))
                    return true;
            }
        }

        // 2. Waypoint yoksa başlangıç konumu etrafında serbest dolaş
        float safeRadius = Mathf.Max(1.5f, wanderRadius);
        for (int attempt = 0; attempt < 8; attempt++)
        {
            Vector2 randomCircle = Random.insideUnitCircle * safeRadius;
            Vector3 candidate = new Vector3(homePosition.x + randomCircle.x, homePosition.y, homePosition.z + randomCircle.y);

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 3.5f, NavMesh.AllAreas))
            {
                if (attempt < 5 && Vector3.Distance(transform.position, hit.position) < 1.5f)
                    continue;

                agent.isStopped = false;
                if (agent.SetDestination(hit.position))
                    return true;
            }
        }

        return false;
    }

    // Köylüyü verilen noktaya çağırır; vardıktan sonra oranın çevresinde dolaşır (karnaval kutlaması)
    public void GatherAt(Vector3 position, float radius, bool instant)
    {
        homePosition = position;
        wanderRadius = radius;
        waypoints = null;

        if (!IsAgentReadyOnNavMesh() || currentState == VillagerState.Talking) return;
        if (!NavMesh.SamplePosition(position, out NavMeshHit hit, 2f, NavMesh.AllAreas)) return;

        if (instant)
        {
            agent.Warp(hit.position);
            return;
        }

        agent.isStopped = false;
        if (agent.SetDestination(hit.position))
        {
            currentState = VillagerState.Moving;
            travelTimer = 0f;
            stuckTimer = 0f;
        }
    }

    bool HasValidWaypoints()
    {
        if (waypoints == null || waypoints.Length == 0) return false;
        for (int i = 0; i < waypoints.Length; i++)
        {
            if (waypoints[i] != null) return true;
        }
        return false;
    }

    Transform PickNextWaypoint()
    {
        if (waypoints == null || waypoints.Length == 0) return null;

        int validCount = 0;
        for (int i = 0; i < waypoints.Length; i++)
            if (waypoints[i] != null) validCount++;
        if (validCount == 0) return null;

        if (randomWaypointOrder && validCount > 1)
        {
            for (int tries = 0; tries < 8; tries++)
            {
                int idx = Random.Range(0, waypoints.Length);
                if (waypoints[idx] != null && idx != currentWaypointIndex)
                {
                    currentWaypointIndex = idx;
                    return waypoints[idx];
                }
            }
        }

        for (int step = 1; step <= waypoints.Length; step++)
        {
            int nextIdx = (currentWaypointIndex + step) % waypoints.Length;
            if (waypoints[nextIdx] != null)
            {
                currentWaypointIndex = nextIdx;
                return waypoints[nextIdx];
            }
        }

        return null;
    }

    void StopAgentCleanly()
    {
        if (!IsAgentReadyOnNavMesh()) return;

        agent.isStopped = true;
        if (agent.hasPath)
        {
            agent.ResetPath();
        }
    }

    void RotateTowardPlayer()
    {
        EnsurePlayerReference();
        if (playerTransform == null) return;

        Vector3 dir = playerTransform.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;

        Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(Time.deltaTime * Mathf.Max(1f, turnSpeed)));
    }

    void UpdateAnimator(float speed, bool walking)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        if (hasSpeedParam)
            animator.SetFloat(speedParamHash, speed);

        if (hasIsWalkingParam)
            animator.SetBool(isWalkingParamHash, walking);

        if (hasIsTalkingParam)
            animator.SetBool(IsTalkingHash, currentState == VillagerState.Talking && CozyDialogueUI.IsNpcSpeaking());

        // Adım temposunu gerçek hıza eşitle (yerde kayma / koşar adım görünümü olmasın)
        animator.speed = walking ? Mathf.Clamp(speed / NaturalWalkSpeed(), 0.6f, maxWalkAnimSpeedup) : 1f;
    }
}
