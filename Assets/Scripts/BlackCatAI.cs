using UnityEngine;
using UnityEngine.AI;

public class BlackCatAI : MonoBehaviour
{
    private enum CatState
    {
        IdleWaiting,
        Wandering,
        InteractingSit,
        PostDialogueSit
    }

    [Header("Serbest Dolaşım (Wander) Ayarları")]
    [Tooltip("Boş bırakılırsa kedinin başlangıç pozisyonu (homePosition) merkez alınır.")]
    public Transform wanderCenter;
    public float wanderRadius = 8f;
    public float walkSpeed = 1.4f;
    public float minWaitTime = 2.5f;
    public float maxWaitTime = 6f;
    public float turnSpeed = 6f;
    [Tooltip("Hedefe ulaşamazsa takılmayı önlemek için maksimum yürüme süresi (saniye).")]
    public float maxTravelTime = 14f;

    [Header("Etkileşim & Oturma Ayarları")]
    public float resumeDelayAfterDialogue = 1.2f;
    public AudioClip meowOrPurrClip;
    [Range(0f, 1f)] public float meowVolume = 0.8f;

    [Header("Animator Parametre Adları (Opsiyonel)")]
    public string speedParam = "Speed";
    public string isWalkingParam = "IsWalking";
    public string isSittingParam = "IsSitting";

    public bool IsSitting => isSitting;

    private NavMeshAgent agent;
    private InspectableObject inspectable;
    private Animator animator;
    private AudioSource catAudioSource;
    private Transform playerTransform;

    private Vector3 homePosition;
    private CatState currentState = CatState.IdleWaiting;
    private bool isSitting = false;
    private bool wasPausedByWorldState = false;

    private float waitTimer = 0f;
    private float travelTimer = 0f;
    private float stuckTimer = 0f;
    private float postDialogueTimer = 0f;
    private Vector3 lastPosition;

    // Animator parametre varlık önbelleği (tanımsız parametre uyarısını önler)
    private bool hasSpeedParam = false;
    private bool hasIsWalkingParam = false;
    private bool hasIsSittingParam = false;
    private int speedParamHash;
    private int isWalkingParamHash;
    private int isSittingParamHash;

    void Awake()
    {
        homePosition = transform.position;
        lastPosition = transform.position;

        agent = GetComponent<NavMeshAgent>();
        inspectable = GetComponent<InspectableObject>();
        if (inspectable == null) inspectable = GetComponentInParent<InspectableObject>();
        animator = GetComponentInChildren<Animator>();

        if (inspectable != null)
        {
            inspectable.canInteract = QuestJournal.CanPetCatToday;
            inspectable.onInspectStarted += HandleInspectStarted;
            inspectable.onInspectEnded += HandleInspectEnded;
        }
    }

    void Start()
    {
        EnsurePlayerReference();
        CacheAnimatorParameters();
        SetupAudioSourceIfNeeded();
        ConfigureAgentDefaults();

        waitTimer = Random.Range(0.8f, Mathf.Max(1f, minWaitTime));
        currentState = CatState.IdleWaiting;
        isSitting = false;
        UpdateAnimator(0f, false, false);
    }

    void OnDestroy()
    {
        if (inspectable != null)
        {
            inspectable.onInspectStarted -= HandleInspectStarted;
            inspectable.onInspectEnded -= HandleInspectEnded;
        }
    }

    void SetupAudioSourceIfNeeded()
    {
        catAudioSource = GetComponent<AudioSource>();
        if (catAudioSource == null && meowOrPurrClip != null)
        {
            catAudioSource = gameObject.AddComponent<AudioSource>();
            catAudioSource.playOnAwake = false;
            catAudioSource.loop = false;
            catAudioSource.spatialBlend = 0.7f;
            catAudioSource.maxDistance = 12f;
        }
    }

    void ConfigureAgentDefaults()
    {
        if (agent == null) return;
        agent.speed = Mathf.Max(0.1f, walkSpeed);
        agent.angularSpeed = Mathf.Max(120f, turnSpeed * 45f);
        agent.stoppingDistance = Mathf.Max(agent.stoppingDistance, 0.25f);
    }

    void CacheAnimatorParameters()
    {
        hasSpeedParam = false;
        hasIsWalkingParam = false;
        hasIsSittingParam = false;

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
            else if (!string.IsNullOrEmpty(isSittingParam) && p.name == isSittingParam && p.type == AnimatorControllerParameterType.Bool)
            {
                hasIsSittingParam = true;
                isSittingParamHash = Animator.StringToHash(isSittingParam);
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

    bool IsAgentReadyOnNavMesh()
    {
        return agent != null && agent.enabled && agent.gameObject.activeInHierarchy && agent.isOnNavMesh;
    }

    bool IsWorldPaused()
    {
        if (PauseMenuManager.isPaused) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        if (EndingManager.isEndingActive) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        if (SceneFader.IsFading) return true;
        return false;
    }

    void HandleInspectStarted()
    {
        // Kedi günde bir kez sevilebilir; her gün farklı bir an
        string[] lines = QuestJournal.OnCatPetted();
        if (lines != null && inspectable != null) inspectable.inspectLines = lines;

        EnsurePlayerReference();
        StopAgentCleanly();

        currentState = CatState.InteractingSit;
        isSitting = true;
        postDialogueTimer = 0f;

        PlayMeowOrPurr();
        UpdateAnimator(0f, false, true);
    }

    void HandleInspectEnded()
    {
        if (currentState != CatState.InteractingSit)
            return;

        currentState = CatState.PostDialogueSit;
        isSitting = true;
        postDialogueTimer = Mathf.Max(0f, resumeDelayAfterDialogue);
        UpdateAnimator(0f, false, true);
    }

    void PlayMeowOrPurr()
    {
        if (meowOrPurrClip == null) return;
        SetupAudioSourceIfNeeded();
        if (catAudioSource == null) return;

        catAudioSource.pitch = Random.Range(0.95f, 1.05f);
        catAudioSource.PlayOneShot(meowOrPurrClip, meowVolume);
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
            UpdateAnimator(0f, false, isSitting);
            return;
        }

        if (wasPausedByWorldState)
        {
            wasPausedByWorldState = false;
            if (IsAgentReadyOnNavMesh() && currentState == CatState.Wandering)
            {
                agent.isStopped = false;
            }
        }

        switch (currentState)
        {
            case CatState.InteractingSit:
                UpdateInteractingSit();
                break;

            case CatState.PostDialogueSit:
                UpdatePostDialogueSit();
                break;

            case CatState.Wandering:
                UpdateWandering();
                break;

            case CatState.IdleWaiting:
            default:
                UpdateIdleWaiting();
                break;
        }

        lastPosition = transform.position;
    }

    void UpdateInteractingSit()
    {
        isSitting = true;
        RotateTowardPlayer();
        UpdateAnimator(0f, false, true);

        // Güvenlik: InspectableObject diyaloğu beklenmedik şekilde kapandıysa oturma bitişine geç
        if (inspectable != null && !inspectable.IsInspecting && !CozyDialogueUI.IsOpen)
        {
            HandleInspectEnded();
        }
    }

    void UpdatePostDialogueSit()
    {
        isSitting = true;
        RotateTowardPlayer();
        UpdateAnimator(0f, false, true);

        postDialogueTimer -= Time.deltaTime;
        if (postDialogueTimer <= 0f)
        {
            isSitting = false;
            currentState = CatState.IdleWaiting;
            waitTimer = Random.Range(0.6f, Mathf.Max(0.8f, minWaitTime * 0.6f));
            UpdateAnimator(0f, false, false);
        }
    }

    void UpdateIdleWaiting()
    {
        isSitting = false;
        UpdateAnimator(0f, false, false);

        // NavMesh henüz bake edilmemişse hata vermeden sakinçe bekle
        if (!IsAgentReadyOnNavMesh())
            return;

        waitTimer -= Time.deltaTime;
        if (waitTimer <= 0f)
        {
            if (TryStartNewWanderDestination())
            {
                currentState = CatState.Wandering;
                travelTimer = 0f;
                stuckTimer = 0f;
            }
            else
            {
                waitTimer = Random.Range(1.5f, 3f);
            }
        }
    }

    void UpdateWandering()
    {
        isSitting = false;

        if (!IsAgentReadyOnNavMesh())
        {
            currentState = CatState.IdleWaiting;
            waitTimer = Random.Range(minWaitTime, Mathf.Max(minWaitTime, maxWaitTime));
            UpdateAnimator(0f, false, false);
            return;
        }

        agent.speed = Mathf.Max(0.1f, walkSpeed);
        travelTimer += Time.deltaTime;

        float currentSpeed = agent.velocity.magnitude;
        float movedThisFrame = Vector3.Distance(transform.position, lastPosition);

        if (!agent.pathPending)
        {
            float arriveThreshold = Mathf.Max(agent.stoppingDistance, 0.35f);
            bool arrived = !agent.hasPath ||
                           agent.pathStatus == NavMeshPathStatus.PathInvalid ||
                           agent.remainingDistance <= arriveThreshold;

            if (movedThisFrame < 0.002f && currentSpeed < 0.05f)
                stuckTimer += Time.deltaTime;
            else
                stuckTimer = 0f;

            bool timedOut = travelTimer >= Mathf.Max(3f, maxTravelTime) || stuckTimer >= 2.5f;

            if (arrived || timedOut)
            {
                StopAgentCleanly();
                currentState = CatState.IdleWaiting;
                waitTimer = Random.Range(Mathf.Max(0.5f, minWaitTime), Mathf.Max(minWaitTime, maxWaitTime));
                UpdateAnimator(0f, false, false);
                return;
            }
        }

        bool walking = currentSpeed > 0.08f;
        UpdateAnimator(currentSpeed, walking, false);
    }

    bool TryStartNewWanderDestination()
    {
        if (!IsAgentReadyOnNavMesh()) return false;

        Vector3 center = GetWanderCenterPosition();
        float safeRadius = Mathf.Max(1.5f, wanderRadius);

        for (int attempt = 0; attempt < 8; attempt++)
        {
            Vector2 randomCircle = Random.insideUnitCircle * safeRadius;
            Vector3 candidate = new Vector3(center.x + randomCircle.x, center.y, center.z + randomCircle.y);

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 3.5f, NavMesh.AllAreas))
            {
                // Çok yakın bir noktaysa (ilk denemelerde) biraz daha uzağı dene
                if (attempt < 5 && Vector3.Distance(transform.position, hit.position) < 1.5f)
                    continue;

                agent.isStopped = false;
                if (agent.SetDestination(hit.position))
                {
                    return true;
                }
            }
        }

        return false;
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

    void UpdateAnimator(float speed, bool walking, bool sitting)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        if (hasSpeedParam)
            animator.SetFloat(speedParamHash, speed);

        if (hasIsWalkingParam)
            animator.SetBool(isWalkingParamHash, walking);

        if (hasIsSittingParam)
            animator.SetBool(isSittingParamHash, sitting);
    }
}
