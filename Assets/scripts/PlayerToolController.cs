using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class PlayerToolController : MonoBehaviour
{
    public static PlayerToolController Instance;
    public static bool isInventoryOpen = false;

    // FarmScene referans kamera değerleri (tüm sahneler için tek standart)
    private const float DefaultCameraDistance = 3f;
    private const float DefaultMouseSensitivity = 3.5f;
    private const float DefaultCameraSmoothness = 5f;
    private const float DefaultTargetHeightOffset = 1.2f;
    private const float DefaultFieldOfView = 40f;
    private const float DefaultYaw = 0f;
    private const float DefaultPitch = 22f; // Playtest: biraz daha alçaktan, ufka yakın bakış
    private const float MinPitch = 8f;
    private const float MaxPitch = 60f;

    private static bool hasReferenceProfile = false;
    private static float sharedCameraDistance = DefaultCameraDistance;
    private static float sharedMouseSensitivity = DefaultMouseSensitivity;
    private static float sharedCameraSmoothness = DefaultCameraSmoothness;
    private static float sharedTargetHeightOffset = DefaultTargetHeightOffset;
    private static float sharedFieldOfView = DefaultFieldOfView;
    private static float sharedYaw = DefaultYaw;
    private static float sharedPitch = DefaultPitch;
    private static bool hasSavedOrbitAngle = false;
    private static bool hasInitializedStartingTool = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSharedCameraState()
    {
        isInventoryOpen = false;
        hasReferenceProfile = false;
        sharedCameraDistance = DefaultCameraDistance;
        sharedMouseSensitivity = DefaultMouseSensitivity;
        sharedCameraSmoothness = DefaultCameraSmoothness;
        sharedTargetHeightOffset = DefaultTargetHeightOffset;
        sharedFieldOfView = DefaultFieldOfView;
        sharedYaw = DefaultYaw;
        sharedPitch = DefaultPitch;
        hasSavedOrbitAngle = false;
        hasInitializedStartingTool = false;
    }

    public static void SetSharedMouseSensitivity(float sensitivity)
    {
        float clamped = Mathf.Clamp(sensitivity, PauseMenuManager.MinMouseSensitivity, PauseMenuManager.MaxMouseSensitivity);
        sharedMouseSensitivity = clamped;
        if (Instance != null)
        {
            Instance.mouseSensitivity = clamped;
        }
    }

    public enum Tool { None = 0, Hoe = 1, Seeds = 2, WateringCan = 3, Scythe = 4 }
    public Tool currentTool = Tool.None;

    public enum FarmActionType
    {
        Hoe,
        Plant,
        Water,
        Scythe
    }

    [Serializable]
    public class FarmActionTimingProfile
    {
        [Tooltip("Toplam aksiyon ve hareket kilidi süresi (sn). Azrail.controller içindeki efektif klip süresine (clip.length / state.speed) otomatik eşitlenir.")]
        public float actionDuration = 1f;

        [Range(0.05f, 0.95f)]
        [Tooltip("Vuruş/etki anı (0-1 normalize). Gerçek tarla değişikliği, ses ve partikül actionDuration * impactNormalizedTime anında tetiklenir.")]
        public float impactNormalizedTime = 0.45f;

        public float ImpactDelay => Mathf.Max(0f, actionDuration) * Mathf.Clamp01(impactNormalizedTime);
    }

    public int harvestedCrops = 0;

    [Header("Mouse Orbit Kamera Ayarları")]
    public Transform playerTransform;
    public float cameraDistance = 3f;
    public float mouseSensitivity = 3.5f;
    public float cameraSmoothness = 5f;
    public float targetHeightOffset = 1.2f;
    [Tooltip("Açıkken sahneye her girişte sabit FarmScene başlangıç açısı kullanılır; kapalıyken oyuncunun döndürdüğü açı korunur.")]
    public bool useFixedAngleOnSceneEnter = false;

    [Header("Duvar / Engel Koruması")]
    public bool enableWallProtection = true;
    public LayerMask collisionLayers = ~0;
    public float pivotHeightOffset = 1.35f;
    public float sphereRadius = 0.25f;
    public float wallBuffer = 0.20f;
    public float minCameraDistance = 0.75f;
    public float pullInSpeed = 22f;
    public float pullOutSpeed = 7f;

    [Header("Arayüz Ayarları")]
    [Tooltip("Kapalıyken yeni uGUI CozyHUDManager kullanılır; açılırsa eski OnGUI HUD çizilir.")]
    public bool useLegacyOnGUI = false;

    [Header("Tarım Animasyon Parametreleri")]
    public string hoeTrigger = "Hoe";
    public string plantTrigger = "Plant";
    public string waterTrigger = "Water";
    public string pullBool = "IsPulling";
    public string pullSpeedParam = "PullSpeed";
    public string pullCompleteTrigger = "HarvestPull";
    public string cutWeedTrigger = "CutWeed";
    public string fallbackPickupTrigger = "Pickup";
    public float farmTurnSpeed = 14f;

    [Header("Tarım Eylemi Zamanlama Profilleri (Animasyon Senkronu)")]
    [Tooltip("Çapa (Hoe): StandingMeleeAttackDownward (2.2667s / 1.3 = 1.7436s)")]
    public FarmActionTimingProfile hoeTiming = new FarmActionTimingProfile
    {
        actionDuration = 1.7436f,
        impactNormalizedTime = 0.45f
    };
    [Tooltip("Tohum Ekme (Plant): plant a plant (7.4667s / 1.4 = 5.3333s)")]
    public FarmActionTimingProfile plantTiming = new FarmActionTimingProfile
    {
        actionDuration = 5.3333f,
        impactNormalizedTime = 0.45f
    };
    [Tooltip("Sulama (Water): watering (5.6000s / 1.35 = 4.1481s)")]
    public FarmActionTimingProfile waterTiming = new FarmActionTimingProfile
    {
        actionDuration = 4.1481f,
        impactNormalizedTime = 0.45f
    };
    [Tooltip("Kuru Ot Biçme (Scythe): HeavyWeaponSwing (5.2000s / 1.35 = 3.8519s)")]
    public FarmActionTimingProfile scytheTiming = new FarmActionTimingProfile
    {
        actionDuration = 3.8519f,
        impactNormalizedTime = 0.42f
    };

    [Header("Çekip Koparma (Hasat) Ayarları")]
    public float harvestPullDuration = 2.1f;
    [SerializeField, HideInInspector]
    private float pullBaseDuration = 2.1212f;

    public float HarvestHoldDuration => harvestPullDuration;
    public bool IsPullingHarvest => activePullTile != null;
    public bool IsActionLocked => activeActionRoutine != null;
    public bool IsMovementLocked => IsActionLocked || IsPullingHarvest || RepairHammer.IsActive;

    [Header("Ekim Yaparken Yürüme")]
    [Tooltip("Çapalama, ekme, sulama ve biçme sırasında yürüme hızı çarpanı")]
    [Range(0f, 1f)] public float actionMoveMultiplier = 0.4f;
    [Tooltip("Vuruş anından önce bu kadar uzaklaşılırsa iş hemen tamamlanır (tohum boşa gitmez)")]
    public float actionLeashDistance = 2.5f;

    const float UpperBodyFollowThrough = 0.35f; // yürürken, vuruştan sonra kolların inme süresi
    const float WalkAnimSpeedDuringAction = 0.7f;

    // Animator'da "UpperBody" katmanı varsa iş sırasında yürünebilir; yoksa eski kilit geçerlidir
    public bool CanWalkDuringAction => IsActionLocked && !RepairHammer.IsActive && !IsPullingHarvest && upperBodyLayer > 0;
    public float ActionMoveMultiplier => CanWalkDuringAction ? actionMoveMultiplier : 1f;

    private float yaw = DefaultYaw;
    private float pitch = DefaultPitch;
    private Camera mainCam;
    private bool needsFirstFrameSnap = true;
    private float currentDistance = DefaultCameraDistance;
    private bool hasInitializedCurrentDistance = false;

    // SceneView Gizmo hata ayıklama verileri
    private Vector3 lastGizmoPivot;
    private Vector3 lastGizmoDesiredPos;
    private Vector3 lastGizmoFinalPos;
    private bool lastGizmoHitWall = false;
    private bool hasGizmoData = false;

    private Animator playerAnimator;
    private PlayerToolVisuals cachedToolVisuals;
    private bool hasHoeTrigger = false;
    private bool hasPlantTrigger = false;
    private bool hasWaterTrigger = false;
    private bool hasPullBool = false;
    private bool hasPullSpeedParam = false;
    private bool hasPullCompleteTrigger = false;
    private bool hasCutWeedTrigger = false;
    private bool hasPickupTrigger = false;
    private bool hasUpperIsWalkingParam = false;
    private bool hasLowerIsWalkingParam = false;
    private bool hasSpeedParam = false;
    private int hoeTriggerHash;
    private int plantTriggerHash;
    private int waterTriggerHash;
    private int pullBoolHash;
    private int pullSpeedParamHash;
    private int pullCompleteTriggerHash;
    private int cutWeedTriggerHash;
    private int pickupTriggerHash;
    private int upperIsWalkingHash;
    private int lowerIsWalkingHash;
    private int speedParamHash;

    // Aktif tek seferlik tarım aksiyonu (hareket kilidi + vuruş anı senkronu)
    private Coroutine activeActionRoutine = null;
    private Action activeActionCancelCallback = null;

    // Yürürken işi yalnızca üst gövde sürdürür
    private int upperBodyLayer = -1;
    private bool hasWalkSpeedParam = false;
    private bool isUpperBodyAction = false;
    private float upperBodyWeight = 0f;
    private float actionElapsed = 0f;
    private float actionDurationNow = 1f;
    private FarmActionType activeActionType;
    private Vector3 actionStartPos;
    static readonly int WalkSpeedHash = Animator.StringToHash("WalkSpeed");
    static readonly int WalkingStateHash = Animator.StringToHash("Walking");

    // Yumuşak Y ekseni dönüş hedefi
    private Vector3 smoothTurnDirection = Vector3.zero;
    private float smoothTurnTimer = 0f;

    // Aktif çekip koparma durumu
    private SoilTile activePullTile = null;
    private Transform activePullVisual = null;
    private Vector3 pullVisualOrigLocalPos = Vector3.zero;
    private Vector3 pullVisualOrigLocalScale = Vector3.one;
    private float pullProgress = 0f;
    private SoilTile hoveredSoilTile = null;

    private string notificationText = "";
    private float notificationTimer = 0f;

    void Awake()
    {
        Instance = this;
        isInventoryOpen = false;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        ClearAimHoverAndReticle();
        CancelActiveFarmAction();
        CancelHarvestPull();
        if (Cursor.lockState != CursorLockMode.None)
            Cursor.lockState = CursorLockMode.None;
        if (!DuckShootingManager.IsAnyPlaying)
            Cursor.visible = true;
    }

    void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
        {
            UpdateCursorLockState();
        }
    }

    void OnDestroy()
    {
        ClearAimHoverAndReticle();
        CancelActiveFarmAction();
        CancelHarvestPull();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this)
        {
            isInventoryOpen = false;
            Instance = null;
            // Sahneyle gelen kopya GameManager silinirken asıl kontrolcü sahipsiz kalmasın
            foreach (PlayerToolController other in FindObjectsByType<PlayerToolController>(FindObjectsInactive.Exclude))
                if (other != this) { Instance = other; break; }
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ClearAimHoverAndReticle();
        CancelActiveFarmAction();
        CancelHarvestPull();
        isInventoryOpen = false;
        NoticeBoardUI.ForceCloseSilent();
        RebindPlayerAndCamera();
        UpdateCursorLockState();
    }

    void Start()
    {
        RebindPlayerAndCamera(playerTransform);

        if (!hasInitializedStartingTool)
        {
            currentTool = Tool.None;
            hasInitializedStartingTool = true;
        }

        // IslandScene veya FarmScene açıldığında o sahnedeki kamera ayarlarını tek referans olarak kilitle
        string activeScene = SceneManager.GetActiveScene().name;
        if (!hasReferenceProfile && (activeScene == "IslandScene" || activeScene == "FarmScene"))
        {
            sharedCameraDistance = cameraDistance;
            sharedMouseSensitivity = mouseSensitivity;
            sharedCameraSmoothness = cameraSmoothness;
            sharedTargetHeightOffset = targetHeightOffset;
            if (mainCam != null)
            {
                sharedFieldOfView = mainCam.fieldOfView;
            }
            hasReferenceProfile = true;
        }

        // Diğer sahnelerdeki farklı Inspector değerlerini standart FarmScene değerleriyle ez
        cameraDistance = sharedCameraDistance;
        mouseSensitivity = sharedMouseSensitivity;
        cameraSmoothness = sharedCameraSmoothness;
        targetHeightOffset = sharedTargetHeightOffset;

        // PlayerPrefs'te kaydedilmiş kamera hassasiyeti varsa onu uygula
        if (PlayerPrefs.HasKey(PauseMenuManager.PrefMouseSensitivity))
        {
            float savedSensitivity = Mathf.Clamp(
                PlayerPrefs.GetFloat(PauseMenuManager.PrefMouseSensitivity, mouseSensitivity),
                PauseMenuManager.MinMouseSensitivity,
                PauseMenuManager.MaxMouseSensitivity
            );
            mouseSensitivity = savedSensitivity;
            sharedMouseSensitivity = savedSensitivity;
        }

        if (mainCam != null)
        {
            mainCam.orthographic = false;
            mainCam.fieldOfView = sharedFieldOfView;
        }

        if (useFixedAngleOnSceneEnter || !hasSavedOrbitAngle)
        {
            yaw = DefaultYaw;
            pitch = DefaultPitch;
            sharedYaw = yaw;
            sharedPitch = pitch;
            hasSavedOrbitAngle = true;
        }
        else
        {
            yaw = sharedYaw;
            pitch = sharedPitch;
        }

        // Sahne açılışında Lerp kayması olmaması için kamerayı anında hedefe oturt
        SnapCameraToTarget();
        needsFirstFrameSnap = true;

        if (GameManager.Instance != null)
        {
            harvestedCrops = GameManager.Instance.harvestedCrops;
        }

        CachePlayerAnimator();
        RefreshToolVisualsNow();
        UpdateCursorLockState();
    }

    public void RebindPlayerAndCamera(Transform explicitPlayer = null)
    {
        if (explicitPlayer != null)
        {
            playerTransform = explicitPlayer;
        }
        else if (playerTransform == null || !playerTransform.gameObject.activeInHierarchy)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
            if (player != null) playerTransform = player.transform;
        }

        if (mainCam == null || !mainCam.gameObject.activeInHierarchy)
        {
            mainCam = Camera.main;
            if (mainCam == null) mainCam = FindAnyObjectByType<Camera>();
        }

        if (mainCam != null && mainCam.transform.parent != null)
        {
            mainCam.transform.SetParent(null);
        }

        CachePlayerAnimator();
        SnapCameraToTarget();
        needsFirstFrameSnap = true;
    }

    void CachePlayerAnimator()
    {
        hasHoeTrigger = false;
        hasPlantTrigger = false;
        hasWaterTrigger = false;
        hasPullBool = false;
        hasPullSpeedParam = false;
        hasPullCompleteTrigger = false;
        hasCutWeedTrigger = false;
        hasPickupTrigger = false;
        hasUpperIsWalkingParam = false;
        hasLowerIsWalkingParam = false;
        hasSpeedParam = false;
        hasWalkSpeedParam = false;
        upperBodyLayer = -1;

        playerAnimator = null;
        cachedToolVisuals = null;
        if (playerTransform != null)
        {
            cachedToolVisuals = playerTransform.GetComponentInChildren<PlayerToolVisuals>(true);

            Animator rootAnim = playerTransform.GetComponent<Animator>();
            if (rootAnim != null && rootAnim.enabled && rootAnim.runtimeAnimatorController != null)
            {
                playerAnimator = rootAnim;
            }
            else
            {
                Animator[] childAnims = playerTransform.GetComponentsInChildren<Animator>(false);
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

        if (playerAnimator == null || playerAnimator.runtimeAnimatorController == null)
            return;

        upperBodyLayer = playerAnimator.GetLayerIndex("UpperBody");

        AnimatorControllerParameter[] parameters = playerAnimator.parameters;
        if (parameters == null) return;

        for (int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter p = parameters[i];
            if (p.type == AnimatorControllerParameterType.Trigger)
            {
                if (!string.IsNullOrEmpty(hoeTrigger) && p.name == hoeTrigger)
                {
                    hasHoeTrigger = true;
                    hoeTriggerHash = Animator.StringToHash(hoeTrigger);
                }
                if (!string.IsNullOrEmpty(plantTrigger) && p.name == plantTrigger)
                {
                    hasPlantTrigger = true;
                    plantTriggerHash = Animator.StringToHash(plantTrigger);
                }
                if (!string.IsNullOrEmpty(waterTrigger) && p.name == waterTrigger)
                {
                    hasWaterTrigger = true;
                    waterTriggerHash = Animator.StringToHash(waterTrigger);
                }
                if (!string.IsNullOrEmpty(pullCompleteTrigger) && p.name == pullCompleteTrigger)
                {
                    hasPullCompleteTrigger = true;
                    pullCompleteTriggerHash = Animator.StringToHash(pullCompleteTrigger);
                }
                if (!string.IsNullOrEmpty(cutWeedTrigger) && p.name == cutWeedTrigger)
                {
                    hasCutWeedTrigger = true;
                    cutWeedTriggerHash = Animator.StringToHash(cutWeedTrigger);
                }
                if (!string.IsNullOrEmpty(fallbackPickupTrigger) && p.name == fallbackPickupTrigger)
                {
                    hasPickupTrigger = true;
                    pickupTriggerHash = Animator.StringToHash(fallbackPickupTrigger);
                }
            }
            else if (p.type == AnimatorControllerParameterType.Bool)
            {
                if (!string.IsNullOrEmpty(pullBool) && p.name == pullBool)
                {
                    hasPullBool = true;
                    pullBoolHash = Animator.StringToHash(pullBool);
                }
                else if (p.name == "IsWalking")
                {
                    hasUpperIsWalkingParam = true;
                    upperIsWalkingHash = Animator.StringToHash("IsWalking");
                }
                else if (p.name == "isWalking")
                {
                    hasLowerIsWalkingParam = true;
                    lowerIsWalkingHash = Animator.StringToHash("isWalking");
                }
            }
            else if (p.type == AnimatorControllerParameterType.Float)
            {
                if (!string.IsNullOrEmpty(pullSpeedParam) && p.name == pullSpeedParam)
                {
                    hasPullSpeedParam = true;
                    pullSpeedParamHash = Animator.StringToHash(pullSpeedParam);
                }
                else if (p.name == "WalkSpeed")
                {
                    hasWalkSpeedParam = true;
                }
                else if (p.name == "Speed")
                {
                    hasSpeedParam = true;
                    speedParamHash = Animator.StringToHash("Speed");
                }
            }
        }
    }

    void ClearWalkingAnimatorState()
    {
        if (playerAnimator == null || playerAnimator.runtimeAnimatorController == null) return;
        if (hasUpperIsWalkingParam) playerAnimator.SetBool(upperIsWalkingHash, false);
        if (hasLowerIsWalkingParam) playerAnimator.SetBool(lowerIsWalkingHash, false);
        if (hasSpeedParam) playerAnimator.SetFloat(speedParamHash, 0f);
    }

    // Kuyu gibi dış etkileşimler aynı "Pull" animasyonunu kendi hızında oynatabilsin
    public void SetPullAnimationSpeed(float multiplier)
    {
        if (playerAnimator == null || playerAnimator.runtimeAnimatorController == null)
            CachePlayerAnimator();
        SetPullSpeedMultiplier(multiplier);
    }

    void SetPullSpeedMultiplier(float multiplier)
    {
        if (playerAnimator == null || playerAnimator.runtimeAnimatorController == null) return;
        if (hasPullSpeedParam)
        {
            playerAnimator.SetFloat(pullSpeedParamHash, Mathf.Clamp(multiplier, 0.1f, 10f));
        }
    }

    public void RefreshToolVisualsNow()
    {
        if (cachedToolVisuals == null && playerTransform != null)
        {
            cachedToolVisuals = playerTransform.GetComponentInChildren<PlayerToolVisuals>(true);
        }
        if (cachedToolVisuals != null)
        {
            cachedToolVisuals.RefreshVisualsNow();
        }
    }

    public void SetTool(Tool tool)
    {
        currentTool = tool;
        RefreshToolVisualsNow();
    }

    void ToggleOrSelectTool(Tool tool)
    {
        currentTool = (currentTool == tool) ? Tool.None : tool;
        RefreshToolVisualsNow();
    }

    public static bool IsMinigameActive()
    {
        if (DuckShootingManager.IsAnyActive || RingTossManager.IsAnyActive || WhackAMoleManager.IsAnyActive)
            return true;

        string active = SceneManager.GetActiveScene().name;
        if (active == "DuckShootingScene" || active == "DuckShootingBlockout" ||
            active == "RingTossScene" || active == "WhackAMoleScene")
            return true;

        return SceneManager.GetSceneByName("DuckShootingScene").isLoaded ||
               SceneManager.GetSceneByName("DuckShootingBlockout").isLoaded ||
               SceneManager.GetSceneByName("RingTossScene").isLoaded ||
               SceneManager.GetSceneByName("WhackAMoleScene").isLoaded;
    }

    public static bool IsFreeCursorHoldActive => !IsGameplayBlockedForCursor() && Input.GetKey(KeyCode.LeftAlt);

    public static bool IsGameplayBlockedForCursor()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if (string.IsNullOrEmpty(sceneName) || sceneName == "MainMenu" || sceneName == "IntroScene")
            return true;

        if (PauseMenuManager.isPaused) return true;
        if (NPCDialogue.isDialogueActive) return true;
        if (CozyDialogueUI.IsOpen) return true;
        if (isInventoryOpen) return true;
        if (NoticeBoardUI.IsOpen) return true;
        if (QuestJournalUI.IsVisible || QuestJournalUI.ShowJournal) return true;
        if (EndingManager.isEndingActive) return true;
        if (CarnivalManager.IsCelebrationScreenOpen) return true;
        if (IsMinigameActive()) return true;
        if (InteriorCurfewController.IsEscorting) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        if (SceneFader.IsFading) return true;
        if (Time.timeScale <= 0.0001f) return true;
#if UNITY_EDITOR
        if (DevDebugPanel.IsOpen) return true;
#endif
        return false;
    }

    public static bool ShouldUnlockCursor()
    {
        return IsGameplayBlockedForCursor() || Input.GetKey(KeyCode.LeftAlt);
    }

    public static void RefreshCursorLockState()
    {
        if (Instance != null)
        {
            Instance.UpdateCursorLockState();
            return;
        }

        if (ShouldUnlockCursor())
        {
            if (Cursor.lockState != CursorLockMode.None)
                Cursor.lockState = CursorLockMode.None;
            if (!IsDuckShootingAimingOnly() && !Cursor.visible)
                Cursor.visible = true;
        }
    }

    static bool IsDuckShootingAimingOnly()
    {
        if (!DuckShootingManager.IsAnyPlaying) return false;
        if (PauseMenuManager.isPaused) return false;
#if UNITY_EDITOR
        if (DevDebugPanel.IsOpen) return false;
#endif
        return true;
    }

    void UpdateCursorLockState()
    {
        if (ShouldUnlockCursor())
        {
            if (Cursor.lockState != CursorLockMode.None)
                Cursor.lockState = CursorLockMode.None;
            if (!IsDuckShootingAimingOnly() && !Cursor.visible)
                Cursor.visible = true;
        }
        else
        {
            if (Cursor.lockState != CursorLockMode.Locked)
                Cursor.lockState = CursorLockMode.Locked;
            if (Cursor.visible)
                Cursor.visible = false;
        }
    }

    public FarmActionTimingProfile GetTimingProfile(FarmActionType actionType)
    {
        switch (actionType)
        {
            case FarmActionType.Hoe: return hoeTiming;
            case FarmActionType.Plant: return plantTiming;
            case FarmActionType.Water: return waterTiming;
            case FarmActionType.Scythe: return scytheTiming;
            default: return hoeTiming;
        }
    }

    public bool StartTimedFarmAction(
        FarmActionType actionType,
        Vector3 targetWorldPos,
        Action onImpact,
        Action onCancelled = null)
    {
        if (IsActionLocked || IsPullingHarvest)
            return false;

        if (playerAnimator == null || playerAnimator.runtimeAnimatorController == null)
        {
            CachePlayerAnimator();
        }

        FaceTargetSmoothly(targetWorldPos);
        ClearWalkingAnimatorState();

        switch (actionType)
        {
            case FarmActionType.Hoe:
                TriggerHoeAnimation();
                break;
            case FarmActionType.Plant:
                TriggerPlantAnimation();
                break;
            case FarmActionType.Water:
                TriggerWaterAnimation();
                break;
            case FarmActionType.Scythe:
                TriggerScytheCutAnimation();
                break;
        }

        FarmActionTimingProfile profile = GetTimingProfile(actionType);
        activeActionCancelCallback = onCancelled;
        activeActionType = actionType;
        activeActionTarget = targetWorldPos;
        actionElapsed = 0f;
        actionDurationNow = Mathf.Max(0.05f, profile != null ? profile.actionDuration : 1f);
        actionStartPos = playerTransform != null ? playerTransform.position : Vector3.zero;
        isUpperBodyAction = false;
        activeActionRoutine = StartCoroutine(RunTimedFarmActionRoutine(profile, onImpact));
        return true;
    }

    private Vector3 activeActionTarget;

    // Sulama sürüyorsa hedef toprak ve animasyonun ilerlemesi (0-1)
    public bool TryGetWatering(out Vector3 target, out float progress)
    {
        target = activeActionTarget;
        progress = Mathf.Clamp01(actionElapsed / Mathf.Max(0.05f, actionDurationNow));
        return activeActionRoutine != null && activeActionType == FarmActionType.Water;
    }

    IEnumerator RunTimedFarmActionRoutine(FarmActionTimingProfile profile, Action onImpact)
    {
        float totalDuration = profile != null ? Mathf.Max(0.05f, profile.actionDuration) : 1f;
        float impactNorm = profile != null ? Mathf.Clamp01(profile.impactNormalizedTime) : 0.45f;
        float impactDelay = Mathf.Clamp(totalDuration * impactNorm, 0f, totalDuration);

        while (actionElapsed < impactDelay && !WalkedOutOfReach())
        {
            yield return null;
            actionElapsed += Time.deltaTime;
        }

        // Vuruş/etki anı gerçekleşti; iptal geri çağrısı artık geçersiz
        activeActionCancelCallback = null;
        onImpact?.Invoke();

        // Yürüyorsa animasyonun kalanını bekletme; duruyorsa sonuna kadar oynasın
        float afterImpact = 0f;
        while (actionElapsed < totalDuration && !(isUpperBodyAction && afterImpact >= UpperBodyFollowThrough))
        {
            yield return null;
            actionElapsed += Time.deltaTime;
            afterImpact += Time.deltaTime;
        }

        activeActionRoutine = null;
        isUpperBodyAction = false;
    }

    bool WalkedOutOfReach()
    {
        if (!isUpperBodyAction || playerTransform == null) return false;
        Vector3 d = playerTransform.position - actionStartPos;
        d.y = 0f;
        return d.magnitude > actionLeashDistance;
    }

    // Oyuncu iş sırasında yürümeye başlayınca: bacaklar yürüyüşe geçer, kollar işe kaldığı yerden devam eder
    public void WalkDuringAction()
    {
        if (isUpperBodyAction || !CanWalkDuringAction || playerAnimator == null) return;

        isUpperBodyAction = true;
        smoothTurnTimer = 0f; // artık yürüdüğü yöne dönsün

        int trigger = ActionTriggerHash(activeActionType);
        if (trigger != 0) playerAnimator.ResetTrigger(trigger);
        if (hasPickupTrigger) playerAnimator.ResetTrigger(pickupTriggerHash);

        int stateHash = Animator.StringToHash(ActionStateName(activeActionType));
        bool inAction = playerAnimator.GetCurrentAnimatorStateInfo(0).shortNameHash == stateHash ||
                        (playerAnimator.IsInTransition(0) && playerAnimator.GetNextAnimatorStateInfo(0).shortNameHash == stateHash);
        if (inAction) playerAnimator.CrossFadeInFixedTime(WalkingStateHash, 0.2f, 0);

        playerAnimator.Play(stateHash, upperBodyLayer, Mathf.Clamp01(actionElapsed / actionDurationNow));
    }

    int ActionTriggerHash(FarmActionType type)
    {
        switch (type)
        {
            case FarmActionType.Plant: return hasPlantTrigger ? plantTriggerHash : 0;
            case FarmActionType.Water: return hasWaterTrigger ? waterTriggerHash : 0;
            case FarmActionType.Scythe: return hasCutWeedTrigger ? cutWeedTriggerHash : 0;
            default: return hasHoeTrigger ? hoeTriggerHash : 0;
        }
    }

    static string ActionStateName(FarmActionType type)
    {
        switch (type)
        {
            case FarmActionType.Plant: return "Plant";
            case FarmActionType.Water: return "Water";
            case FarmActionType.Scythe: return "CutWeed";
            default: return "Hoe";
        }
    }

    void UpdateUpperBodyLayer()
    {
        if (playerAnimator == null || upperBodyLayer <= 0 || playerAnimator.runtimeAnimatorController == null) return;
        bool active = isUpperBodyAction && IsActionLocked;
        float target = active ? 1f : 0f;
        if (!Mathf.Approximately(upperBodyWeight, target))
            upperBodyWeight = Mathf.MoveTowards(upperBodyWeight, target, Time.deltaTime * 5f);
        playerAnimator.SetLayerWeight(upperBodyLayer, Mathf.SmoothStep(0f, 1f, upperBodyWeight));
        if (hasWalkSpeedParam) playerAnimator.SetFloat(WalkSpeedHash, active ? WalkAnimSpeedDuringAction : 1f);
    }

    public void CancelActiveFarmAction()
    {
        if (activeActionRoutine != null)
        {
            StopCoroutine(activeActionRoutine);
            activeActionRoutine = null;
        }
        isUpperBodyAction = false;

        if (activeActionCancelCallback != null)
        {
            Action cb = activeActionCancelCallback;
            activeActionCancelCallback = null;
            cb.Invoke();
        }
    }

#if UNITY_EDITOR
    void Reset()
    {
        SyncTimingsFromAnimatorController();
    }

    [ContextMenu("Azrail.controller Sürelerini Otomatik Eşitle")]
    public void SyncTimingsFromAnimatorController()
    {
        var ctrl = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(
            "Assets/Animations/Azrail/Azrail.controller");
        if (ctrl == null || ctrl.layers == null || ctrl.layers.Length == 0)
            return;

        var sm = ctrl.layers[0].stateMachine;
        if (sm == null) return;

        foreach (var childState in sm.states)
        {
            var state = childState.state;
            var clip = state != null ? state.motion as AnimationClip : null;
            if (clip == null || clip.length <= 0.001f || Mathf.Abs(state.speed) <= 0.001f)
                continue;

            float effectiveDuration = (float)Math.Round(clip.length / Mathf.Abs(state.speed), 4);
            if (state.name == "Hoe" && hoeTiming != null)
                hoeTiming.actionDuration = effectiveDuration;
            else if (state.name == "Plant" && plantTiming != null)
                plantTiming.actionDuration = effectiveDuration;
            else if (state.name == "Water" && waterTiming != null)
                waterTiming.actionDuration = effectiveDuration;
            else if (state.name == "CutWeed" && scytheTiming != null)
                scytheTiming.actionDuration = effectiveDuration;
            else if (state.name == "Pull")
                pullBaseDuration = effectiveDuration;
        }

        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif

    public void FaceTargetSmoothly(Vector3 worldTargetPos)
    {
        if (playerTransform == null) return;
        Vector3 dir = worldTargetPos - playerTransform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;

        smoothTurnDirection = dir.normalized;
        smoothTurnTimer = 0.28f;
    }

    void UpdateSmoothFarmTurn()
    {
        if (playerTransform == null) return;

        if (activePullTile != null)
        {
            Vector3 dir = activePullTile.transform.position - playerTransform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                playerTransform.rotation = Quaternion.Slerp(playerTransform.rotation, targetRot, Mathf.Clamp01(Time.deltaTime * farmTurnSpeed));
            }
            return;
        }

        if (smoothTurnTimer > 0f && smoothTurnDirection.sqrMagnitude > 0.0001f)
        {
            smoothTurnTimer -= Time.deltaTime;
            Quaternion targetRot = Quaternion.LookRotation(smoothTurnDirection, Vector3.up);
            playerTransform.rotation = Quaternion.Slerp(playerTransform.rotation, targetRot, Mathf.Clamp01(Time.deltaTime * farmTurnSpeed));
        }
    }

    public void TriggerHoeAnimation()
    {
        TriggerOrFallback(hasHoeTrigger, hoeTriggerHash);
    }

    public void TriggerPlantAnimation()
    {
        TriggerOrFallback(hasPlantTrigger, plantTriggerHash);
    }

    public void TriggerWaterAnimation()
    {
        TriggerOrFallback(hasWaterTrigger, waterTriggerHash);
    }

    public void SetPullingAnimation(bool pulling)
    {
        if (playerAnimator == null || playerAnimator.runtimeAnimatorController == null) return;
        if (hasPullBool)
        {
            playerAnimator.SetBool(pullBoolHash, pulling);
        }
    }

    public void TriggerPullCompleteAnimation()
    {
        TriggerOrFallback(hasPullCompleteTrigger, pullCompleteTriggerHash);
    }

    public void TriggerScytheCutAnimation()
    {
        TriggerOrFallback(hasCutWeedTrigger, cutWeedTriggerHash);
    }

    void TriggerOrFallback(bool hasPrimary, int primaryHash)
    {
        if (playerAnimator == null || playerAnimator.runtimeAnimatorController == null) return;

        if (hasPrimary)
        {
            playerAnimator.SetTrigger(primaryHash);
        }
        else if (hasPickupTrigger)
        {
            playerAnimator.SetTrigger(pickupTriggerHash);
        }
    }

    public void BeginHarvestPull(SoilTile tile)
    {
        // Olgun ekin hasadı tırpan gerektirmez; eller boş çekip koparılır
        if (tile == null || !tile.isMature) return;
        if (IsActionLocked) return;

        CancelHarvestPull();

        if (playerAnimator == null || playerAnimator.runtimeAnimatorController == null)
        {
            CachePlayerAnimator();
        }

        activePullTile = tile;
        activePullVisual = tile.GetActiveCropVisualTransform();
        if (activePullVisual != null)
        {
            pullVisualOrigLocalPos = activePullVisual.localPosition;
            pullVisualOrigLocalScale = activePullVisual.localScale;
        }
        pullProgress = 0f;

        float safeDuration = Mathf.Max(0.15f, harvestPullDuration);
        float baseDur = Mathf.Max(0.15f, pullBaseDuration);
        SetPullSpeedMultiplier(baseDur / safeDuration);

        ClearWalkingAnimatorState();
        FaceTargetSmoothly(tile.transform.position);
        SetPullingAnimation(true);
        RefreshToolVisualsNow();

        if (CozyHUDManager.Instance != null)
        {
            CozyHUDManager.Instance.ShowHarvestPullProgress(0f, "Çekip Koparılıyor...");
        }
    }

    void UpdateHarvestPull()
    {
        if (activePullTile == null) return;

        // Erken bırakma, menzil dışına çıkma veya ekinin geçersiz olması -> temiz iptal
        if (!Input.GetMouseButton(0) || !activePullTile.isMature)
        {
            CancelHarvestPull();
            return;
        }

        if (playerTransform != null)
        {
            float dist = Vector3.Distance(playerTransform.position, activePullTile.transform.position);
            if (dist > activePullTile.interactDistance + 0.35f)
            {
                CancelHarvestPull();
                return;
            }
        }

        SetPullingAnimation(true);

        float safeDuration = Mathf.Max(0.15f, harvestPullDuration);
        pullProgress = Mathf.Clamp01(pullProgress + (Time.deltaTime / safeDuration));

        // Olgun ekin 3D görseline gerilim / çekme hissi uygula
        if (activePullVisual != null)
        {
            float wobbleAmp = 0.022f * (0.35f + 0.65f * pullProgress);
            float wobbleX = Mathf.Sin(Time.time * 22f) * wobbleAmp;
            float wobbleZ = Mathf.Cos(Time.time * 19f) * wobbleAmp * 0.6f;
            float liftY = 0.10f * pullProgress;

            activePullVisual.localPosition = pullVisualOrigLocalPos + new Vector3(wobbleX, liftY, wobbleZ);
            activePullVisual.localScale = new Vector3(
                pullVisualOrigLocalScale.x * (1f - 0.05f * pullProgress),
                pullVisualOrigLocalScale.y * (1f + 0.14f * pullProgress),
                pullVisualOrigLocalScale.z * (1f - 0.05f * pullProgress)
            );
        }

        if (CozyHUDManager.Instance != null)
        {
            CozyHUDManager.Instance.ShowHarvestPullProgress(pullProgress, "Çekip Koparılıyor...");
        }

        // Tamamlandı!
        if (pullProgress >= 1f)
        {
            SoilTile completedTile = activePullTile;
            activePullTile = null;
            activePullVisual = null;
            pullProgress = 0f;

            SetPullSpeedMultiplier(1f);
            SetPullingAnimation(false);
            TriggerPullCompleteAnimation();
            RefreshToolVisualsNow();

            if (CozyHUDManager.Instance != null)
            {
                CozyHUDManager.Instance.HideHarvestPullProgress();
            }

            if (completedTile != null)
            {
                completedTile.CompleteHarvestWithPopEffect(triggerAnimationFromTile: false);
            }
        }
    }

    public void CancelHarvestPull()
    {
        if (activePullVisual != null)
        {
            activePullVisual.localPosition = pullVisualOrigLocalPos;
            activePullVisual.localScale = pullVisualOrigLocalScale;
        }

        bool wasPulling = activePullTile != null;
        activePullTile = null;
        activePullVisual = null;
        pullProgress = 0f;

        if (wasPulling)
        {
            SetPullSpeedMultiplier(1f);
            SetPullingAnimation(false);
            RefreshToolVisualsNow();
            if (CozyHUDManager.Instance != null)
            {
                CozyHUDManager.Instance.HideHarvestPullProgress();
            }
        }
    }

    void Update()
    {
        UpdateCursorLockState();

        bool leftClicked = Input.GetMouseButtonDown(0);

        if (PauseMenuManager.isPaused)
        {
            ClearAimHoverAndReticle();
            CancelHarvestPull();
            isInventoryOpen = false;
            if (leftClicked)
                Debug.LogWarning("[PlayerToolController] Sol tık engellendi: PauseMenuManager.isPaused = true");
            return;
        }

        if (notificationTimer > 0) notificationTimer -= Time.deltaTime;

        bool isSleeping = SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping;
        if (NPCDialogue.isDialogueActive || isSleeping || FlowerBloomCinematic.isCinematicActive || SceneFader.IsFading || EndingManager.isEndingActive)
        {
            ClearAimHoverAndReticle();
            CancelActiveFarmAction();
            CancelHarvestPull();
            isInventoryOpen = false;
            if (leftClicked)
                Debug.LogWarning($"[PlayerToolController] Sol tık engellendi: isDialogueActive={NPCDialogue.isDialogueActive}, isSleeping={isSleeping}, isCinematic={FlowerBloomCinematic.isCinematicActive}, isFading={SceneFader.IsFading}, isEnding={EndingManager.isEndingActive}");
            return;
        }

        if (Time.timeScale <= 0f)
        {
            ClearAimHoverAndReticle();
            CancelHarvestPull();
            if (leftClicked)
                Debug.LogWarning($"[PlayerToolController] Sol tık engellendi: Time.timeScale={Time.timeScale}");
            return;
        }

        // [J] ile Görev Günlüğünü aç/kapa (envanterle aynı menü durumunu paylaşır)
        if (Input.GetKeyDown(KeyCode.J))
        {
            ClearAimHoverAndReticle();
            CancelActiveFarmAction();
            CancelHarvestPull();
            QuestJournalUI.Toggle();
            UpdateCursorLockState();
            return;
        }

        // [I] veya [Tab] ile Envanter panelini aç/kapa (günlük açıksa envantere geç)
        if (Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.Tab))
        {
            ClearAimHoverAndReticle();
            CancelActiveFarmAction();
            CancelHarvestPull();
            if (isInventoryOpen && QuestJournalUI.ShowJournal)
            {
                QuestJournalUI.ShowJournal = false;
                UpdateCursorLockState();
                return;
            }
            QuestJournalUI.ShowJournal = false;
            isInventoryOpen = !isInventoryOpen;
            UpdateCursorLockState();
            return;
        }

        if (isInventoryOpen || NoticeBoardUI.IsOpen)
        {
            ClearAimHoverAndReticle();
            CancelActiveFarmAction();
            CancelHarvestPull();
            if (leftClicked && isInventoryOpen)
                Debug.LogWarning("[PlayerToolController] Sol tık engellendi: PlayerToolController.isInventoryOpen = true");
            return;
        }

        // [Q] ile aktif tohum türünü değiştir
        if (Input.GetKeyDown(KeyCode.Q) && GameManager.Instance != null)
        {
            GameManager.Instance.CycleSelectedSeed();
            CropType activeSeed = GameManager.Instance.selectedSeed;
            string seedName = GameManager.Instance.GetCropDisplayName(activeSeed);
            int seedCount = GameManager.Instance.GetSeedCount(activeSeed);
            ShowNotification($"Aktif Tohum: {seedName} ({seedCount})");
        }

        if (!ShouldUnlockCursor() && Cursor.lockState == CursorLockMode.Locked)
        {
            float mouseX = Input.GetAxis("Mouse X");
            float mouseY = Input.GetAxis("Mouse Y");
            if (Mathf.Abs(mouseX) > 0.0001f || Mathf.Abs(mouseY) > 0.0001f)
            {
                yaw += mouseX * mouseSensitivity;
                pitch -= mouseY * mouseSensitivity;
                pitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);

                sharedYaw = yaw;
                sharedPitch = pitch;
                hasSavedOrbitAngle = true;
            }
        }

        if (!IsMovementLocked)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) ToggleOrSelectTool(Tool.Hoe);
            if (Input.GetKeyDown(KeyCode.Alpha2)) ToggleOrSelectTool(Tool.Seeds);
            if (Input.GetKeyDown(KeyCode.Alpha3)) ToggleOrSelectTool(Tool.WateringCan);
            if (Input.GetKeyDown(KeyCode.Alpha4)) ToggleOrSelectTool(Tool.Scythe);

            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (scroll != 0f)
            {
                int toolIndex;
                if (currentTool == Tool.None)
                {
                    toolIndex = scroll > 0f ? 4 : 1;
                }
                else
                {
                    toolIndex = (int)currentTool + (scroll > 0f ? -1 : 1);
                    if (toolIndex < 1) toolIndex = 4;
                    if (toolIndex > 4) toolIndex = 1;
                }
                currentTool = (Tool)toolIndex;
                RefreshToolVisualsNow();
            }

            if (leftClicked)
            {
                TryUseActiveToolWithRaycast();
            }
        }

        UpdateAimHoverAndReticle();
        UpdateHarvestPull();
        UpdateSmoothFarmTurn();
    }

    void ClearAimHoverAndReticle()
    {
        if (hoveredSoilTile != null)
        {
            hoveredSoilTile.SetExternalHover(false);
            hoveredSoilTile = null;
        }
        if (CozyHUDManager.Instance != null)
        {
            CozyHUDManager.Instance.SetReticleTargetHighlight(false);
        }
    }

    Vector3 GetCurrentAimScreenPoint()
    {
        return Cursor.lockState == CursorLockMode.Locked
            ? new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f)
            : Input.mousePosition;
    }

    bool TryRaycastFarmTarget(out SoilTile targetTile, out ClearableWeed targetWeed, bool requireWithinRange)
    {
        targetTile = null;
        targetWeed = null;

        if (Cursor.lockState != CursorLockMode.Locked &&
            EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject())
        {
            return false;
        }

        if (mainCam == null || !mainCam.gameObject.activeInHierarchy)
        {
            RebindPlayerAndCamera();
        }
        if (mainCam == null) return false;

        Ray ray = mainCam.ScreenPointToRay(GetCurrentAimScreenPoint());
        RaycastHit[] allHits = Physics.RaycastAll(ray, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        if (allHits == null || allHits.Length == 0) return false;

        System.Array.Sort(allHits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < allHits.Length; i++)
        {
            Collider col = allHits[i].collider;
            if (col == null) continue;

            SoilTile tile = col.GetComponentInParent<SoilTile>();
            if (tile != null)
            {
                if (!requireWithinRange || tile.IsWithinInteractRange(playerTransform))
                {
                    targetTile = tile;
                    return true;
                }
                continue;
            }

            ClearableWeed weed = col.GetComponentInParent<ClearableWeed>();
            if (weed != null && weed.IsInteractableNow)
            {
                if (!requireWithinRange || weed.IsWithinInteractRange(playerTransform))
                {
                    targetWeed = weed;
                    return true;
                }
            }
        }

        return false;
    }

    void UpdateAimHoverAndReticle()
    {
        bool found = TryRaycastFarmTarget(out SoilTile targetTile, out ClearableWeed targetWeed, requireWithinRange: true);

        if (hoveredSoilTile != targetTile)
        {
            if (hoveredSoilTile != null) hoveredSoilTile.SetExternalHover(false);
            hoveredSoilTile = targetTile;
            if (hoveredSoilTile != null) hoveredSoilTile.SetExternalHover(true);
        }

        if (CozyHUDManager.Instance != null)
        {
            CozyHUDManager.Instance.SetReticleTargetHighlight(found && (targetTile != null || targetWeed != null));
        }
    }

    void TryUseActiveToolWithRaycast()
    {
        if (Cursor.lockState != CursorLockMode.Locked &&
            EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject())
        {
            string blockingUI = GetPointerBlockingUIName();
            Debug.LogWarning($"[PlayerToolController] Sol tık UI tarafından engellendi: {blockingUI}");
            return;
        }

        if (mainCam == null || !mainCam.gameObject.activeInHierarchy)
        {
            RebindPlayerAndCamera();
        }

        if (mainCam == null)
        {
            Debug.LogWarning("[PlayerToolController] Sol tık engellendi: mainCam == null (aktif kamera bulunamadı)");
            return;
        }

        if (TryRaycastFarmTarget(out SoilTile tile, out ClearableWeed weed, requireWithinRange: false))
        {
            if (tile != null)
            {
                tile.InteractWithActiveTool();
                return;
            }
            if (weed != null)
            {
                weed.TryClearWithScythe();
                return;
            }
        }

        Ray ray = mainCam.ScreenPointToRay(GetCurrentAimScreenPoint());
        if (Physics.Raycast(ray, out RaycastHit hit, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
        {
            Debug.LogWarning($"[PlayerToolController] Sol tık SoilTile'a çarpmadı (Alet={currentTool}). Çarpan obje: '{hit.collider.name}' (Layer: {LayerMask.LayerToName(hit.collider.gameObject.layer)})");
        }
        else
        {
            Debug.LogWarning($"[PlayerToolController] Sol tık raycast hiçbir collider'a çarpmadı (Alet={currentTool}, Kamera={mainCam.name}).");
        }
    }

    string GetPointerBlockingUIName()
    {
        if (EventSystem.current == null) return "Bilinmeyen UI";

        PointerEventData pointerData = new PointerEventData(EventSystem.current)
        {
            position = Input.mousePosition
        };

        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointerData, results);
        if (results.Count > 0 && results[0].gameObject != null)
        {
            GameObject go = results[0].gameObject;
            string parentName = go.transform.parent != null ? go.transform.parent.name + "/" : "";
            return parentName + go.name;
        }
        return "EventSystem.IsPointerOverGameObject()=true (hedef yok)";
    }

    void LateUpdate()
    {
        UpdateCursorLockState();
        UpdateUpperBodyLayer();

        if (PauseMenuManager.isPaused || FlowerBloomCinematic.isCinematicActive || EndingManager.isEndingActive) return;
        if (playerTransform == null || mainCam == null)
        {
            RebindPlayerAndCamera();
            if (playerTransform == null || mainCam == null) return;
        }

        Vector3 lookTarget = GetCameraLookTarget();
        Vector3 desiredPos = GetDesiredCameraPosition();
        Vector3 targetPos = desiredPos;
        bool wallBlocking = false;

        if (enableWallProtection)
        {
            Vector3 pivot = GetCameraWallPivot();
            Vector3 toDesired = desiredPos - pivot;
            float maxDist = toDesired.magnitude;

            if (maxDist > 0.001f)
            {
                Vector3 castDir = toDesired / maxDist;
                float safeDist = ComputeSafeCameraDistance(pivot, castDir, maxDist, out wallBlocking);

                if (needsFirstFrameSnap || !hasInitializedCurrentDistance)
                {
                    currentDistance = safeDist;
                    hasInitializedCurrentDistance = true;
                }
                else if (safeDist < currentDistance)
                {
                    float pullT = 1f - Mathf.Exp(-Mathf.Max(1f, pullInSpeed) * Time.deltaTime);
                    currentDistance = Mathf.Lerp(currentDistance, safeDist, pullT);
                    // Duvar arkasına 1 kare bile geçmemesi için hedef güvenli mesafeyi aşma
                    if (wallBlocking && currentDistance > safeDist + 0.02f)
                    {
                        currentDistance = Mathf.MoveTowards(currentDistance, safeDist, Mathf.Max(1f, pullInSpeed) * Time.deltaTime);
                    }
                }
                else
                {
                    float releaseT = 1f - Mathf.Exp(-Mathf.Max(0.5f, pullOutSpeed) * Time.deltaTime);
                    currentDistance = Mathf.Lerp(currentDistance, safeDist, releaseT);
                }

                targetPos = pivot + castDir * currentDistance;

                lastGizmoPivot = pivot;
                lastGizmoDesiredPos = desiredPos;
                lastGizmoFinalPos = targetPos;
                lastGizmoHitWall = wallBlocking;
                hasGizmoData = true;
            }
        }
        else
        {
            currentDistance = cameraDistance;
            hasInitializedCurrentDistance = true;
            hasGizmoData = false;
        }

        if (needsFirstFrameSnap)
        {
            mainCam.transform.position = targetPos;
            needsFirstFrameSnap = false;
        }
        else if (wallBlocking)
        {
            // Duvara çarpıldığında yumuşak dış mekân Lerp'i kamerayı duvarın arkasında bırakmasın
            float fastT = 1f - Mathf.Exp(-Mathf.Max(cameraSmoothness, pullInSpeed) * Time.deltaTime);
            mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, targetPos, fastT);
        }
        else
        {
            mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, targetPos, Time.deltaTime * cameraSmoothness);
        }

        mainCam.transform.LookAt(lookTarget);
    }

    Vector3 GetCameraLookTarget()
    {
        return playerTransform.position + Vector3.up * targetHeightOffset;
    }

    Vector3 GetCameraWallPivot()
    {
        return playerTransform.position + Vector3.up * pivotHeightOffset;
    }

    Vector3 GetDesiredCameraPosition()
    {
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        return GetCameraLookTarget() - (rotation * Vector3.forward * cameraDistance);
    }

    float ComputeSafeCameraDistance(Vector3 pivot, Vector3 castDir, float maxDistance, out bool hitWall)
    {
        hitWall = false;
        float safeRadius = Mathf.Max(0.05f, sphereRadius);
        float nearClipBuffer = mainCam != null ? (mainCam.nearClipPlane + 0.04f) : 0.14f;
        float effectiveBuffer = Mathf.Max(wallBuffer, nearClipBuffer);
        float safeMinDist = Mathf.Clamp(minCameraDistance, 0.2f, maxDistance);

        RaycastHit[] hits = Physics.SphereCastAll(
            pivot,
            safeRadius,
            castDir,
            maxDistance,
            collisionLayers,
            QueryTriggerInteraction.Ignore
        );

        if (hits == null || hits.Length == 0)
            return maxDistance;

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (ShouldIgnoreCameraCollider(col))
                continue;

            hitWall = true;
            return Mathf.Clamp(hits[i].distance - effectiveBuffer, safeMinDist, maxDistance);
        }

        return maxDistance;
    }

    bool ShouldIgnoreCameraCollider(Collider col)
    {
        if (col == null || col.isTrigger) return true;
        // 1. gün sis duvarı görünmez; kamera ona takılmasın
        FarmDayOneFogController fog = FarmDayOneFogController.Instance;
        if (fog != null && fog.townFogBarrier != null && col.gameObject == fog.townFogBarrier) return true;

        Transform t = col.transform;
        if (playerTransform != null)
        {
            if (t == playerTransform || t.IsChildOf(playerTransform) || playerTransform.IsChildOf(t))
                return true;
        }

        // Hareketli NPC, kedi ve küçük etkileşim objeleri kamerayı zıplatmasın
        if (col.GetComponentInParent<NPCDialogue>() != null) return true;
        if (col.GetComponentInParent<DeliveryNPC>() != null) return true;
        if (col.GetComponentInParent<MotherHouseNPC>() != null) return true;
        if (col.GetComponentInParent<FlourArgumentNPC>() != null) return true;
        if (col.GetComponentInParent<BlackCatAI>() != null) return true;
        if (col.GetComponentInParent<TownVillagerAI>() != null) return true;
        if (col.GetComponentInParent<ClearableWeed>() != null) return true;
        if (col.GetComponentInParent<InspectableObject>() != null) return true;

        return false;
    }

    public void SnapCameraToTarget()
    {
        if (playerTransform == null || mainCam == null) return;

        Vector3 lookTarget = GetCameraLookTarget();
        Vector3 desiredPos = GetDesiredCameraPosition();
        Vector3 finalPos = desiredPos;

        if (enableWallProtection)
        {
            Vector3 pivot = GetCameraWallPivot();
            Vector3 toDesired = desiredPos - pivot;
            float maxDist = toDesired.magnitude;
            if (maxDist > 0.001f)
            {
                Vector3 castDir = toDesired / maxDist;
                float safeDist = ComputeSafeCameraDistance(pivot, castDir, maxDist, out bool hitWall);
                currentDistance = safeDist;
                hasInitializedCurrentDistance = true;
                finalPos = pivot + castDir * safeDist;

                lastGizmoPivot = pivot;
                lastGizmoDesiredPos = desiredPos;
                lastGizmoFinalPos = finalPos;
                lastGizmoHitWall = hitWall;
                hasGizmoData = true;
            }
        }
        else
        {
            currentDistance = cameraDistance;
            hasInitializedCurrentDistance = true;
        }

        mainCam.transform.position = finalPos;
        mainCam.transform.LookAt(lookTarget);
    }

    void OnDrawGizmosSelected()
    {
        if (!enableWallProtection) return;

        Vector3 pivot;
        Vector3 desiredPos;
        Vector3 finalPos;
        bool hitWall;

        if (Application.isPlaying && hasGizmoData)
        {
            pivot = lastGizmoPivot;
            desiredPos = lastGizmoDesiredPos;
            finalPos = lastGizmoFinalPos;
            hitWall = lastGizmoHitWall;
        }
        else if (playerTransform != null)
        {
            pivot = GetCameraWallPivot();
            desiredPos = GetDesiredCameraPosition();
            finalPos = desiredPos;
            hitWall = false;
        }
        else
        {
            return;
        }

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(pivot, 0.12f);

        Gizmos.color = hitWall ? new Color(1f, 0.45f, 0.25f, 0.9f) : new Color(0.35f, 0.95f, 0.55f, 0.85f);
        Gizmos.DrawLine(pivot, finalPos);
        Gizmos.DrawWireSphere(finalPos, Mathf.Max(0.05f, sphereRadius));

        if (hitWall)
        {
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.45f);
            Gizmos.DrawLine(finalPos, desiredPos);
        }
    }

    public void AddHarvestedCrop()
    {
        AddHarvestedCrop(CropType.Pumpkin);
    }

    public void AddHarvestedCrop(CropType cropType)
    {
        if (cropType == CropType.None) cropType = CropType.Pumpkin;

        string cropName = CropUtility.GetDefaultDisplayName(cropType);
        if (GameManager.Instance != null)
        {
            GameManager.Instance.AddCrop(cropType, 1);
            harvestedCrops = GameManager.Instance.harvestedCrops;
            cropName = GameManager.Instance.GetCropDisplayName(cropType);
            int seedBack = GameManager.Instance.seedsPerHarvest;
            if (seedBack > 0)
            {
                GameManager.Instance.AddSeeds(cropType, seedBack);
                ShowNotification($"+1 {cropName} Hasat Edildi!  (+{seedBack} tohum)");
                return;
            }
        }
        else
        {
            harvestedCrops++;
        }

        ShowNotification($"+1 {cropName} Hasat Edildi!");
    }

    public void ShowNotification(string message)
    {
        if (CozyHUDManager.Instance != null)
        {
            CozyHUDManager.Instance.ShowNotification(message);
        }
        else if (!useLegacyOnGUI)
        {
            CozyHUDManager.Notify(message);
        }

        if (useLegacyOnGUI)
        {
            notificationText = message;
            notificationTimer = 2.5f;
        }
    }

    void OnGUI()
    {
        if (NPCDialogue.isDialogueActive) return;

        GameManager gm = GameManager.Instance;

        if (useLegacyOnGUI)
        {
            DrawLegacyOnGUIHUD(gm);
        }

        GUI.backgroundColor = Color.white;
    }

    void DrawLegacyOnGUIHUD(GameManager gm)
    {
        int displayDay = gm != null ? gm.currentDay : 1;
        string displayTime = gm != null ? gm.GetTimeString() : "06:00";
        int pumpkinCount = gm != null ? gm.GetCropCount(CropType.Pumpkin) : 0;
        int wheatCount = gm != null ? gm.GetCropCount(CropType.Wheat) : 0;
        int cornCount = gm != null ? gm.GetCropCount(CropType.Corn) : 0;

        GUIStyle boxStyle = new GUIStyle(GUI.skin.box);
        boxStyle.fontSize = 15;
        boxStyle.richText = true;
        boxStyle.normal.textColor = Color.white;

        GUIStyle labelStyle = new GUIStyle(GUI.skin.label);
        labelStyle.fontSize = 14;
        labelStyle.richText = true;
        labelStyle.normal.textColor = Color.white;

        // Sol Üst Bilgi Paneli (3 ekin özeti dahil)
        GUI.backgroundColor = new Color(0.1f, 0.1f, 0.15f, 0.9f);
        GUI.Box(new Rect(15, 15, 390, 120), "", boxStyle);
        GUI.Label(new Rect(25, 22, 370, 24), $"<b>Gün:</b> {displayDay}   |   <b>Saat:</b> {displayTime}", labelStyle);
        GUI.Label(
            new Rect(25, 47, 370, 24),
            $"<b>Ekinler:</b> <color=#FFA040>Balkabağı:</color> {pumpkinCount}  <color=#FFD740>Buğday:</color> {wheatCount}  <color=#B8E640>Mısır:</color> {cornCount}",
            labelStyle
        );
        GUI.Label(new Rect(25, 73, 370, 22), "<size=13><color=#CCCCCC><i>[U]: Uyu | [Fare]: Kamera | [I / Tab]: Envanter</i></color></size>", labelStyle);
        GUI.Label(new Rect(25, 95, 370, 22), "<size=13><color=#CCCCCC><i>[Sol Tık]: Seçili Aleti Kullan | [Q]: Tohum Değiştir</i></color></size>", labelStyle);

        if (notificationTimer > 0 && !isInventoryOpen)
        {
            GUIStyle notifStyle = new GUIStyle(GUI.skin.box);
            notifStyle.fontSize = 17;
            notifStyle.fontStyle = FontStyle.Bold;
            notifStyle.alignment = TextAnchor.MiddleCenter;
            notifStyle.normal.textColor = new Color(1f, 0.9f, 0.4f);

            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Box(new Rect((Screen.width - 380) / 2f, 80, 380, 40), notificationText, notifStyle);
        }

        string[] toolNames = { "1: Çapa", "2: Tohum", "3: Sulama Kabı", "4: Orak (Hasat)" };
        float totalWidth = 520;
        float startX = (Screen.width - totalWidth) / 2f;
        float startY = Screen.height - 70;

        // 2. alet (Tohum) seçiliyken alt barın hemen üstünde aktif tohum bilgisi
        if (currentTool == Tool.Seeds && !isInventoryOpen && !PauseMenuManager.isPaused)
        {
            CropType activeSeed = gm != null ? gm.selectedSeed : CropType.Pumpkin;
            string seedName = gm != null ? gm.GetCropDisplayName(activeSeed) : CropUtility.GetDefaultDisplayName(activeSeed);
            int seedCount = gm != null ? gm.GetSeedCount(activeSeed) : 0;

            GUIStyle seedBarStyle = new GUIStyle(GUI.skin.box);
            seedBarStyle.fontSize = 15;
            seedBarStyle.richText = true;
            seedBarStyle.alignment = TextAnchor.MiddleCenter;
            seedBarStyle.normal.textColor = Color.white;

            string countColor = seedCount > 0 ? "#90EE90" : "#FF7070";
            GUI.backgroundColor = new Color(0.08f, 0.08f, 0.12f, 0.92f);
            GUI.Box(
                new Rect(startX, startY - 40f, totalWidth - 10f, 34f),
                $"<b>Aktif Tohum:</b> <color=#FFD740>{seedName}</color> (<color={countColor}>{seedCount}</color>)  —  <b>[Q]</b> Değiştir",
                seedBarStyle
            );
        }

        for (int i = 0; i < 4; i++)
        {
            bool isSelected = ((int)currentTool == i + 1);
            GUI.backgroundColor = isSelected ? new Color(1f, 0.85f, 0.2f, 1f) : new Color(0.2f, 0.2f, 0.2f, 0.85f);
            GUI.Box(new Rect(startX + (i * 130), startY, 120, 50), $"<b>{toolNames[i]}</b>", boxStyle);
        }
    }
}
