using UnityEngine;
using UnityEngine.AI;

public class FarmerAI : MonoBehaviour
{
    private enum FarmerState
    {
        IdleWaiting,
        Moving,
        Talking,
        PostDialogueWait
    }

    [Header("Hikâye Akışı Koruması")]
    [Tooltip("1. gün ilk konuşma tamamlanana kadar başlangıç noktasında Idle bekler.")]
    public bool waitForFirstTalkOnDay1 = true;

    [Header("Hareket & Devriye Ayarları")]
    [Tooltip("Doluysa çiftçi bu noktalar arasında sırayla devriye gezer; boşsa wanderCenter (yoksa başlangıç konumu) etrafında serbest dolaşır.")]
    public Transform[] patrolPoints;
    public bool randomPatrolOrder = false;
    [Tooltip("patrolPoints boşsa serbest gezinme merkezi olarak kullanılır. Boş bırakılırsa başlangıç pozisyonu alınır.")]
    public Transform wanderCenter;
    public float wanderRadius = 9f;
    public float walkSpeed = 1.6f;
    [Tooltip("Yürüme animasyonunun 1x hızda, ölçek 1 iken ayak kaydırmadan karşıladığı hız (m/sn). Mixamo yürüyüşü ≈ 0.78 (ölçüldü).")]
    public float walkAnimSpeedAtScale1 = 0.78f;
    [Tooltip("Animasyon en fazla bu kadar hızlandırılır; yürüme hızı da buna göre sınırlanır (ayaklar kaymasın).")]
    public float maxWalkAnimSpeedup = 1.3f;
    public float minWaitTime = 3f;
    public float maxWaitTime = 7f;
    public float turnSpeed = 6f;
    [Tooltip("Hedefe ulaşamazsa takılmayı önlemek için maksimum yürüme süresi (saniye).")]
    public float maxTravelTime = 18f;

    [Header("Diyalog Sonrası Bekleme")]
    public float resumeDelayAfterDialogue = 1.0f;

    [Header("Animator Parametre Adları")]
    public string isWalkingParam = "IsWalking";
    public string isTalkingParam = "IsTalking";
    public string speedParam = "Speed";

    private NavMeshAgent agent;
    private NPCDialogue npcDialogue;
    private Animator animator;
    private Transform playerTransform;

    private Vector3 homePosition;
    private Vector3 lastPosition;
    private FarmerState currentState = FarmerState.IdleWaiting;
    private bool wasPausedByWorldState = false;

    private float waitTimer = 0f;
    private float travelTimer = 0f;
    private float stuckTimer = 0f;
    private float playerYieldTimer = 0f;
    private float postDialogueTimer = 0f;
    private int currentPatrolIndex = -1;

    // Animator parametre önbelleği (yalnızca tanımlı parametreler set edilir)
    private bool animatorParamsCached = false;
    private bool hasIsWalkingParam = false;
    private bool hasIsTalkingParam = false;
    private bool hasSpeedParam = false;
    private int isWalkingParamHash;
    private int isTalkingParamHash;
    private int speedParamHash;

    void Awake()
    {
        homePosition = transform.position;
        lastPosition = transform.position;

        agent = GetComponent<NavMeshAgent>();
        npcDialogue = GetComponent<NPCDialogue>();
        if (npcDialogue == null)
            npcDialogue = GetComponentInParent<NPCDialogue>();

        animator = GetComponentInChildren<Animator>();

        if (npcDialogue != null)
        {
            npcDialogue.onDialogueStarted += HandleDialogueStarted;
            npcDialogue.onDialogueEnded += HandleDialogueEnded;
        }
    }

    void Start()
    {
        EnsurePlayerReference();
        CacheAnimatorParameters();
        ConfigureAgentDefaults();
        TrySnapAgentToNearbyNavMesh();

        if (npcDialogue != null && npcDialogue.IsTalkingToThisNPC)
        {
            HandleDialogueStarted();
        }
        else
        {
            currentState = FarmerState.IdleWaiting;
            waitTimer = Random.Range(Mathf.Max(0.8f, minWaitTime * 0.5f), Mathf.Max(1.2f, minWaitTime));
            UpdateAnimator(0f, false, false);
        }
    }

    void OnDestroy()
    {
        if (npcDialogue != null)
        {
            npcDialogue.onDialogueStarted -= HandleDialogueStarted;
            npcDialogue.onDialogueEnded -= HandleDialogueEnded;
        }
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

    void TrySnapAgentToNearbyNavMesh()
    {
        if (agent == null || !agent.enabled || !agent.gameObject.activeInHierarchy)
            return;

        if (agent.isOnNavMesh)
            return;

        // Çiftçi NavMesh kenarında hafif dışarıda kaldıysa yakındaki geçerli yüzeye güvenle oturt
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2.0f, NavMesh.AllAreas))
        {
            agent.Warp(hit.position);
            homePosition = transform.position;
            lastPosition = transform.position;
        }
    }

    void CacheAnimatorParameters()
    {
        hasIsWalkingParam = false;
        hasIsTalkingParam = false;
        hasSpeedParam = false;

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        AnimatorControllerParameter[] parameters = animator.parameters;
        if (parameters == null) return;

        for (int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter p = parameters[i];
            if (!string.IsNullOrEmpty(isWalkingParam) && p.name == isWalkingParam && p.type == AnimatorControllerParameterType.Bool)
            {
                hasIsWalkingParam = true;
                isWalkingParamHash = Animator.StringToHash(isWalkingParam);
            }
            else if (!string.IsNullOrEmpty(isTalkingParam) && p.name == isTalkingParam && p.type == AnimatorControllerParameterType.Bool)
            {
                hasIsTalkingParam = true;
                isTalkingParamHash = Animator.StringToHash(isTalkingParam);
            }
            else if (!string.IsNullOrEmpty(speedParam) && p.name == speedParam && p.type == AnimatorControllerParameterType.Float)
            {
                hasSpeedParam = true;
                speedParamHash = Animator.StringToHash(speedParam);
            }
        }

        animatorParamsCached = true;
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

    bool IsAgentReadyOnNavMesh()
    {
        return agent != null && agent.enabled && agent.gameObject.activeInHierarchy && agent.isOnNavMesh;
    }

    bool IsWorldPaused()
    {
        if (PauseMenuManager.isPaused) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        if (EndingManager.isEndingActive) return true;
        if (SceneFader.IsFading) return true;
        return false;
    }

    bool ShouldWaitForDay1Talk()
    {
        if (!waitForFirstTalkOnDay1)
            return false;

        return GameManager.Instance != null &&
               GameManager.Instance.currentDay == 1 &&
               !GameManager.Instance.hasTalkedToKeeperDay1;
    }

    void HandleDialogueStarted()
    {
        EnsurePlayerReference();
        if (!animatorParamsCached)
            CacheAnimatorParameters();

        StopAgentCleanly();

        currentState = FarmerState.Talking;
        postDialogueTimer = 0f;
        UpdateAnimator(0f, false, false); // konuşma animasyonunu sırası gelince UpdateTalking açar
    }

    void HandleDialogueEnded()
    {
        if (currentState != FarmerState.Talking)
            return;

        currentState = FarmerState.PostDialogueWait;
        postDialogueTimer = Mathf.Max(0f, resumeDelayAfterDialogue);
        UpdateAnimator(0f, false, false);
    }

    void StopAgentCleanly()
    {
        if (!IsAgentReadyOnNavMesh())
            return;

        agent.isStopped = true;
        if (agent.hasPath)
        {
            agent.ResetPath();
        }
    }

    Vector3 GetWanderCenterPosition()
    {
        return wanderCenter != null ? wanderCenter.position : homePosition;
    }

    void Update()
    {
        if (IsWorldPaused())
        {
            if (IsAgentReadyOnNavMesh() && !agent.isStopped)
            {
                agent.isStopped = true;
                wasPausedByWorldState = true;
            }

            UpdateAnimator(0f, false, currentState == FarmerState.Talking && CozyDialogueUI.IsNpcSpeaking());
            return;
        }

        if (wasPausedByWorldState)
        {
            wasPausedByWorldState = false;
            if (IsAgentReadyOnNavMesh() && currentState == FarmerState.Moving)
            {
                agent.isStopped = false;
            }
        }

        switch (currentState)
        {
            case FarmerState.Talking:
                UpdateTalking();
                break;

            case FarmerState.PostDialogueWait:
                UpdatePostDialogueWait();
                break;

            case FarmerState.Moving:
                UpdateMoving();
                break;

            case FarmerState.IdleWaiting:
            default:
                UpdateIdleWaiting();
                break;
        }

        lastPosition = transform.position;
    }

    void UpdateTalking()
    {
        RotateTowardPlayer();
        UpdateAnimator(0f, false, CozyDialogueUI.IsNpcSpeaking());

        // Güvenlik: Diyalog dışarıdan zorla kapatıldıysa konuşma kilidinden çık
        if (npcDialogue != null && !npcDialogue.IsTalkingToThisNPC && !CozyDialogueUI.IsOpen && !NPCDialogue.isDialogueActive)
        {
            HandleDialogueEnded();
        }
    }

    void UpdatePostDialogueWait()
    {
        UpdateAnimator(0f, false, false);

        postDialogueTimer -= Time.deltaTime;
        if (postDialogueTimer <= 0f)
        {
            currentState = FarmerState.IdleWaiting;
            // Diyalog bitiminde kısa bekleme sonrası doğrudan yürüyüşe geçebilsin
            waitTimer = 0f;
        }
    }

    void UpdateIdleWaiting()
    {
        UpdateAnimator(0f, false, false);

        // 1. Gün ilk konuşma bitmeden başlangıç noktasında oyuncuyu bekle
        if (ShouldWaitForDay1Talk())
            return;

        // NavMesh bake edilmemişse veya ajan dışarıdaysa hata vermeden Idle kal
        if (!IsAgentReadyOnNavMesh())
            return;

        waitTimer -= Time.deltaTime;
        if (waitTimer <= 0f)
        {
            if (TryStartNextDestination())
            {
                currentState = FarmerState.Moving;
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
        if (ShouldWaitForDay1Talk())
        {
            StopAgentCleanly();
            currentState = FarmerState.IdleWaiting;
            UpdateAnimator(0f, false, false);
            return;
        }

        if (!IsAgentReadyOnNavMesh())
        {
            currentState = FarmerState.IdleWaiting;
            waitTimer = Random.Range(Mathf.Max(0.5f, minWaitTime), Mathf.Max(minWaitTime, maxWaitTime));
            UpdateAnimator(0f, false, false);
            return;
        }

        // Oyuncu tam önümüzde duruyorsa içinden geçmemek için nazikçe bekle, uzun sürerse yeni hedef seç
        EnsurePlayerReference();
        if (playerTransform != null)
        {
            Vector3 toPlayer = playerTransform.position - transform.position;
            toPlayer.y = 0f;
            float distToPlayer = toPlayer.magnitude;
            Vector3 moveDir = agent.desiredVelocity;
            moveDir.y = 0f;
            if (moveDir.sqrMagnitude < 0.001f) moveDir = agent.velocity;
            moveDir.y = 0f;
            bool playerAhead = moveDir.sqrMagnitude > 0.001f && Vector3.Dot(toPlayer.normalized, moveDir.normalized) > 0.25f;

            if (distToPlayer < 0.95f && playerAhead)
            {
                agent.isStopped = true;
                UpdateAnimator(0f, false, false);
                playerYieldTimer += Time.deltaTime;
                if (playerYieldTimer >= 1.5f)
                {
                    playerYieldTimer = 0f;
                    StopAgentCleanly();
                    currentState = FarmerState.IdleWaiting;
                    waitTimer = 0.6f;
                }
                return;
            }
            else
            {
                playerYieldTimer = 0f;
                if (agent.isStopped) agent.isStopped = false;
            }
        }

        agent.speed = EffectiveWalkSpeed();
        travelTimer += Time.deltaTime;

        float velocitySqr = agent.velocity.sqrMagnitude;
        float currentSpeed = Mathf.Sqrt(velocitySqr);
        float movedThisFrame = Vector3.Distance(transform.position, lastPosition);

        if (!agent.pathPending)
        {
            float arriveThreshold = Mathf.Max(agent.stoppingDistance, 0.35f);
            bool arrived = !agent.hasPath ||
                           agent.pathStatus == NavMeshPathStatus.PathInvalid ||
                           agent.remainingDistance <= arriveThreshold;

            if (movedThisFrame < 0.002f && velocitySqr < 0.0025f)
                stuckTimer += Time.deltaTime;
            else
                stuckTimer = 0f;

            bool timedOut = travelTimer >= Mathf.Max(4f, maxTravelTime) || stuckTimer >= 2.5f;

            if (arrived || timedOut)
            {
                StopAgentCleanly();
                currentState = FarmerState.IdleWaiting;
                waitTimer = Random.Range(Mathf.Max(0.5f, minWaitTime), Mathf.Max(minWaitTime, maxWaitTime));
                UpdateAnimator(0f, false, false);
                return;
            }
        }

        bool isWalking = velocitySqr > 0.04f;
        UpdateAnimator(currentSpeed, isWalking, false);
    }

    bool TryStartNextDestination()
    {
        if (!IsAgentReadyOnNavMesh())
            return false;

        // 1. Devriye noktaları tanımlıysa noktalar arasında sakin sakin yürü
        if (HasValidPatrolPoints())
        {
            Transform targetPoint = PickNextPatrolPoint();
            if (targetPoint != null)
            {
                Vector3 dest = targetPoint.position;
                if (NavMesh.SamplePosition(dest, out NavMeshHit wpHit, 3.0f, NavMesh.AllAreas))
                {
                    dest = wpHit.position;
                }

                agent.isStopped = false;
                if (agent.SetDestination(dest))
                    return true;
            }
        }

        // 2. Devriye noktası yoksa merkez etrafında serbest çiftlik gezinmesi yap
        Vector3 center = GetWanderCenterPosition();
        float safeRadius = Mathf.Max(1.5f, wanderRadius);

        for (int attempt = 0; attempt < 8; attempt++)
        {
            Vector2 randomCircle = Random.insideUnitCircle * safeRadius;
            Vector3 candidate = new Vector3(center.x + randomCircle.x, center.y, center.z + randomCircle.y);

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 3.5f, NavMesh.AllAreas))
            {
                if (attempt < 5 && Vector3.Distance(transform.position, hit.position) < 1.8f)
                    continue;

                agent.isStopped = false;
                if (agent.SetDestination(hit.position))
                    return true;
            }
        }

        return false;
    }

    bool HasValidPatrolPoints()
    {
        if (patrolPoints == null || patrolPoints.Length == 0)
            return false;

        for (int i = 0; i < patrolPoints.Length; i++)
        {
            if (patrolPoints[i] != null)
                return true;
        }
        return false;
    }

    Transform PickNextPatrolPoint()
    {
        if (patrolPoints == null || patrolPoints.Length == 0)
            return null;

        int validCount = 0;
        for (int i = 0; i < patrolPoints.Length; i++)
        {
            if (patrolPoints[i] != null)
                validCount++;
        }

        if (validCount == 0)
            return null;

        if (randomPatrolOrder && validCount > 1)
        {
            for (int tries = 0; tries < 8; tries++)
            {
                int idx = Random.Range(0, patrolPoints.Length);
                if (patrolPoints[idx] != null && idx != currentPatrolIndex)
                {
                    currentPatrolIndex = idx;
                    return patrolPoints[idx];
                }
            }
        }

        for (int step = 1; step <= patrolPoints.Length; step++)
        {
            int nextIdx = (currentPatrolIndex + step) % patrolPoints.Length;
            if (patrolPoints[nextIdx] != null)
            {
                currentPatrolIndex = nextIdx;
                return patrolPoints[nextIdx];
            }
        }

        return null;
    }

    void RotateTowardPlayer()
    {
        EnsurePlayerReference();
        if (playerTransform == null) return;

        Vector3 dir = playerTransform.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;

        Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRot,
            Mathf.Clamp01(Time.deltaTime * Mathf.Max(1f, turnSpeed))
        );
    }

    void UpdateAnimator(float speed, bool isWalking, bool isTalking)
    {
        if (!animatorParamsCached)
            CacheAnimatorParameters();

        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        if (hasIsWalkingParam)
            animator.SetBool(isWalkingParamHash, isWalking);

        if (hasIsTalkingParam)
            animator.SetBool(isTalkingParamHash, isTalking);

        if (hasSpeedParam)
            animator.SetFloat(speedParamHash, speed);

        // Adım temposunu gerçek hıza eşitle (yerde kayma olmasın); konuşma/bekleme normal hızda
        animator.speed = isWalking && !isTalking ? Mathf.Clamp(speed / NaturalWalkSpeed(), 0.6f, maxWalkAnimSpeedup) : 1f;
    }
}
