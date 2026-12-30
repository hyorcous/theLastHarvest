using UnityEngine;

public class WellInteractable : MonoBehaviour
{
    [Header("Kuyu Basılı Tutma & Etkileşim Ayarları")]
    public float interactRange = 3f;
    public float holdDuration = 3f;
    [Tooltip("Kuyudan su çekerken 'Pull' animasyonunun hız çarpanı (Pull durumu 2.2x hızda; 0.75 ≈ sakin kova çekme).")]
    [Range(0.1f, 1f)] public float pullAnimationSpeed = 0.75f;
    public float verticalTolerance = 3.5f;

    [Header("Opsiyonel Ses & Efekt")]
    [Tooltip("Opsiyonel: Atanırsa kuyudan su çekerken özel ses klibi de çalınır.")]
    public AudioClip refillClip;
    [Range(0f, 1f)] public float refillVolume = 0.9f;
    [Tooltip("Opsiyonel: Atanırsa su doldurma anında su sıçrama partikülü oynatılır.")]
    public ParticleSystem refillParticles;

    [Header("Animator Parametresi")]
    public string pullingBoolParam = "IsPulling";

    private Transform playerTransform;
    private Animator cachedPlayerAnimator;
    private bool hasPullingBoolParam = false;
    private int pullingBoolHash;

    private AudioSource localAudioSource;
    private bool isShowingPrompt = false;
    private bool isDrawingWater = false;
    private float holdTimer = 0f;
    private float fullNoticeCooldown = 0f;

    void Start()
    {
        EnsurePlayerReference();
        if (refillClip != null)
        {
            SetupAudioSourceIfNeeded();
        }
    }

    void OnDisable()
    {
        CancelDrawingWater();
        HidePrompt();
    }

    void OnDestroy()
    {
        CancelDrawingWater();
        HidePrompt();
    }

    void SetupAudioSourceIfNeeded()
    {
        if (localAudioSource != null) return;

        localAudioSource = GetComponent<AudioSource>();
        if (localAudioSource == null)
        {
            localAudioSource = gameObject.AddComponent<AudioSource>();
            localAudioSource.playOnAwake = false;
            localAudioSource.loop = false;
            localAudioSource.spatialBlend = 0.6f;
            localAudioSource.maxDistance = 14f;
        }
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
                CachePlayerPullAnimator();
            }
        }
        else if (cachedPlayerAnimator == null || !cachedPlayerAnimator.enabled)
        {
            CachePlayerPullAnimator();
        }
    }

    void CachePlayerPullAnimator()
    {
        cachedPlayerAnimator = null;
        hasPullingBoolParam = false;

        if (playerTransform == null) return;

        Animator rootAnim = playerTransform.GetComponent<Animator>();
        if (rootAnim != null && rootAnim.enabled && rootAnim.runtimeAnimatorController != null)
        {
            cachedPlayerAnimator = rootAnim;
        }
        else
        {
            Animator[] childAnims = playerTransform.GetComponentsInChildren<Animator>(false);
            for (int i = 0; i < childAnims.Length; i++)
            {
                if (childAnims[i] != null && childAnims[i].enabled && childAnims[i].runtimeAnimatorController != null)
                {
                    cachedPlayerAnimator = childAnims[i];
                    break;
                }
            }
        }

        if (cachedPlayerAnimator == null || cachedPlayerAnimator.runtimeAnimatorController == null)
            return;

        AnimatorControllerParameter[] parameters = cachedPlayerAnimator.parameters;
        if (parameters == null) return;

        for (int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter p = parameters[i];
            if (p.type == AnimatorControllerParameterType.Bool &&
                !string.IsNullOrEmpty(pullingBoolParam) &&
                p.name == pullingBoolParam)
            {
                hasPullingBoolParam = true;
                pullingBoolHash = Animator.StringToHash(pullingBoolParam);
                break;
            }
        }
    }

    void SetPlayerPullingAnimation(bool pulling)
    {
        if (PlayerToolController.Instance != null)
        {
            PlayerToolController.Instance.SetPullAnimationSpeed(pulling ? pullAnimationSpeed : 1f);
            PlayerToolController.Instance.SetPullingAnimation(pulling);
        }

        if (cachedPlayerAnimator != null && cachedPlayerAnimator.enabled && hasPullingBoolParam)
        {
            cachedPlayerAnimator.SetBool(pullingBoolHash, pulling);
        }
    }

    bool IsInteractionBlocked()
    {
        if (PauseMenuManager.isPaused) return true;
        if (NPCDialogue.isDialogueActive) return true;
        if (PlayerToolController.isInventoryOpen) return true;
        if (NoticeBoardUI.IsOpen) return true;
        if (PlayerToolController.IsMinigameActive()) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        if (EndingManager.isEndingActive) return true;
        if (SceneFader.IsFading) return true;
        return false;
    }

    bool IsPlayerInRange()
    {
        if (playerTransform == null) return false;

        Vector3 diff = playerTransform.position - transform.position;
        if (Mathf.Abs(diff.y) > Mathf.Max(1.5f, verticalTolerance))
            return false;

        float horizontalDist = new Vector2(diff.x, diff.z).magnitude;
        return horizontalDist <= Mathf.Max(0.5f, interactRange);
    }

    void Update()
    {
        if (fullNoticeCooldown > 0f)
            fullNoticeCooldown -= Time.deltaTime;

        if (IsInteractionBlocked())
        {
            CancelDrawingWater();
            HidePrompt();
            return;
        }

        EnsurePlayerReference();
        if (!IsPlayerInRange() || !InteractionFocus.Offer(this, transform.position, playerTransform))
        {
            CancelDrawingWater();
            HidePrompt();
            return;
        }

        GameManager gm = GameManager.Instance;
        int maxWater = gm != null ? Mathf.Max(1, gm.maxWater) : 6;
        int curWater = gm != null ? gm.currentWater : maxWater;
        bool isFull = curWater >= maxWater;

        if (isFull)
        {
            CancelDrawingWater();
            ShowPrompt("Su Kabı Dolu", -1f);

            if (Input.GetKeyDown(KeyCode.E) && fullNoticeCooldown <= 0f)
            {
                fullNoticeCooldown = 1.2f;
                CozyHUDManager.Notify("Su kabı zaten dolu.");
            }
            return;
        }

        const string drawPrompt = "[E] Basılı Tut — Su Çek";

        if (Input.GetKey(KeyCode.E))
        {
            float safeDuration = Mathf.Max(0.1f, holdDuration);
            holdTimer += Time.deltaTime;
            float progress = Mathf.Clamp01(holdTimer / safeDuration);

            if (!isDrawingWater)
            {
                isDrawingWater = true;
                SetPlayerPullingAnimation(true);
            }
            else
            {
                SetPlayerPullingAnimation(true);
            }

            if (PlayerToolController.Instance != null)
            {
                PlayerToolController.Instance.FaceTargetSmoothly(transform.position);
            }

            ShowPrompt(drawPrompt, progress);

            if (holdTimer >= safeDuration)
            {
                CompleteRefillFromWell(gm);
            }
        }
        else
        {
            CancelDrawingWater();
            ShowPrompt(drawPrompt, -1f);
        }
    }

    void CancelDrawingWater()
    {
        holdTimer = 0f;
        if (isDrawingWater)
        {
            isDrawingWater = false;
            SetPlayerPullingAnimation(false);
        }
    }

    void CompleteRefillFromWell(GameManager gm)
    {
        holdTimer = 0f;
        if (isDrawingWater)
        {
            isDrawingWater = false;
            SetPlayerPullingAnimation(false);
        }

        if (gm != null)
        {
            gm.RefillWater();
        }

        // FarmAudioManager su doldurma sesi + opsiyonel özel klip ve partikül
        if (FarmAudioManager.Instance != null)
        {
            FarmAudioManager.Instance.PlayWater();
        }
        else
        {
            FarmAudioManager.EnsureInstance().PlayWater();
        }

        if (refillClip != null)
        {
            SetupAudioSourceIfNeeded();
            if (localAudioSource != null)
            {
                localAudioSource.pitch = Random.Range(0.95f, 1.05f);
                localAudioSource.PlayOneShot(refillClip, refillVolume);
            }
        }

        if (refillParticles != null)
        {
            if (!refillParticles.gameObject.activeSelf)
                refillParticles.gameObject.SetActive(true);
            refillParticles.Play(true);
        }

        ShowPrompt("Su Kabı Dolu", -1f);
        CozyHUDManager.Notify("Su kabı doldu!");
    }

    void ShowPrompt(string message, float progress01)
    {
        if (CozyHUDManager.Instance != null)
        {
            CozyHUDManager.Instance.ShowInteractionPrompt(this, message, progress01);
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
}
