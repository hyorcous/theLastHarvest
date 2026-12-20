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
    private const float DefaultPitch = 35f;

    private static bool hasReferenceProfile = false;
    private static float sharedCameraDistance = DefaultCameraDistance;
    private static float sharedMouseSensitivity = DefaultMouseSensitivity;
    private static float sharedCameraSmoothness = DefaultCameraSmoothness;
    private static float sharedTargetHeightOffset = DefaultTargetHeightOffset;
    private static float sharedFieldOfView = DefaultFieldOfView;
    private static float sharedYaw = DefaultYaw;
    private static float sharedPitch = DefaultPitch;
    private static bool hasSavedOrbitAngle = false;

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

    public enum Tool { Hoe = 1, Seeds = 2, WateringCan = 3, Scythe = 4 }
    public Tool currentTool = Tool.Hoe;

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
    public string pullCompleteTrigger = "HarvestPull";
    public string cutWeedTrigger = "CutWeed";
    public string fallbackPickupTrigger = "Pickup";
    public float farmTurnSpeed = 14f;

    [Header("Çekip Koparma (Hasat) Ayarları")]
    public float harvestPullDuration = 0.85f;

    public bool IsPullingHarvest => activePullTile != null;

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
    private bool hasHoeTrigger = false;
    private bool hasPlantTrigger = false;
    private bool hasWaterTrigger = false;
    private bool hasPullBool = false;
    private bool hasPullCompleteTrigger = false;
    private bool hasCutWeedTrigger = false;
    private bool hasPickupTrigger = false;
    private int hoeTriggerHash;
    private int plantTriggerHash;
    private int waterTriggerHash;
    private int pullBoolHash;
    private int pullCompleteTriggerHash;
    private int cutWeedTriggerHash;
    private int pickupTriggerHash;

    // Yumuşak Y ekseni dönüş hedefi
    private Vector3 smoothTurnDirection = Vector3.zero;
    private float smoothTurnTimer = 0f;

    // Aktif çekip koparma durumu
    private SoilTile activePullTile = null;
    private Transform activePullVisual = null;
    private Vector3 pullVisualOrigLocalPos = Vector3.zero;
    private Vector3 pullVisualOrigLocalScale = Vector3.one;
    private float pullProgress = 0f;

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
        CancelHarvestPull();
    }

    void OnDestroy()
    {
        CancelHarvestPull();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this)
        {
            isInventoryOpen = false;
            Instance = null;
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CancelHarvestPull();
        isInventoryOpen = false;
        RebindPlayerAndCamera();
    }

    void Start()
    {
        RebindPlayerAndCamera(playerTransform);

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
        hasPullCompleteTrigger = false;
        hasCutWeedTrigger = false;
        hasPickupTrigger = false;

        playerAnimator = null;
        if (playerTransform != null)
        {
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
            }
        }
    }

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

        CancelHarvestPull();

        activePullTile = tile;
        activePullVisual = tile.GetActiveCropVisualTransform();
        if (activePullVisual != null)
        {
            pullVisualOrigLocalPos = activePullVisual.localPosition;
            pullVisualOrigLocalScale = activePullVisual.localScale;
        }
        pullProgress = 0f;

        FaceTargetSmoothly(tile.transform.position);
        SetPullingAnimation(true);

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
            float wobbleAmp = 0.024f * (0.35f + 0.65f * pullProgress);
            float wobbleX = Mathf.Sin(Time.time * 42f) * wobbleAmp;
            float wobbleZ = Mathf.Cos(Time.time * 36f) * wobbleAmp * 0.6f;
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

            SetPullingAnimation(false);
            TriggerPullCompleteAnimation();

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
            SetPullingAnimation(false);
            if (CozyHUDManager.Instance != null)
            {
                CozyHUDManager.Instance.HideHarvestPullProgress();
            }
        }
    }

    void Update()
    {
        bool leftClicked = Input.GetMouseButtonDown(0);

        if (PauseMenuManager.isPaused)
        {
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
            CancelHarvestPull();
            isInventoryOpen = false;
            if (leftClicked)
                Debug.LogWarning($"[PlayerToolController] Sol tık engellendi: isDialogueActive={NPCDialogue.isDialogueActive}, isSleeping={isSleeping}, isCinematic={FlowerBloomCinematic.isCinematicActive}, isFading={SceneFader.IsFading}, isEnding={EndingManager.isEndingActive}");
            return;
        }

        if (Time.timeScale <= 0f)
        {
            CancelHarvestPull();
            if (leftClicked)
                Debug.LogWarning($"[PlayerToolController] Sol tık engellendi: Time.timeScale={Time.timeScale}");
            return;
        }

        // [I] veya [Tab] ile Envanter panelini aç/kapa
        if (Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.Tab))
        {
            CancelHarvestPull();
            isInventoryOpen = !isInventoryOpen;
            if (isInventoryOpen)
            {
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
            return;
        }

        if (isInventoryOpen)
        {
            CancelHarvestPull();
            if (leftClicked)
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

        if (Input.GetMouseButton(1))
        {
            yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
            pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
            pitch = Mathf.Clamp(pitch, 15f, 65f);

            sharedYaw = yaw;
            sharedPitch = pitch;
            hasSavedOrbitAngle = true;
        }

        if (Input.GetKeyDown(KeyCode.Alpha1)) currentTool = Tool.Hoe;
        if (Input.GetKeyDown(KeyCode.Alpha2)) currentTool = Tool.Seeds;
        if (Input.GetKeyDown(KeyCode.Alpha3)) currentTool = Tool.WateringCan;
        if (Input.GetKeyDown(KeyCode.Alpha4)) currentTool = Tool.Scythe;

        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (scroll != 0f)
        {
            int toolIndex = (int)currentTool + (scroll > 0 ? -1 : 1);
            if (toolIndex < 1) toolIndex = 4;
            if (toolIndex > 4) toolIndex = 1;
            currentTool = (Tool)toolIndex;
        }

        if (leftClicked)
        {
            TryUseActiveToolWithRaycast();
        }

        UpdateHarvestPull();
        UpdateSmoothFarmTurn();
    }

    void TryUseActiveToolWithRaycast()
    {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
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

        Ray ray = mainCam.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit, 100f))
        {
            SoilTile tile = hit.collider.GetComponentInParent<SoilTile>();
            if (tile != null)
            {
                tile.InteractWithActiveTool();
                return;
            }

            ClearableWeed weed = hit.collider.GetComponentInParent<ClearableWeed>();
            if (weed != null)
            {
                weed.TryClearWithScythe();
                return;
            }

            // Üstteki başka bir collider'ın arkasında SoilTile veya ClearableWeed varsa ikincil tarama ile yakala
            RaycastHit[] allHits = Physics.RaycastAll(ray, 100f);
            for (int i = 0; i < allHits.Length; i++)
            {
                SoilTile fallbackTile = allHits[i].collider.GetComponentInParent<SoilTile>();
                if (fallbackTile != null)
                {
                    fallbackTile.InteractWithActiveTool();
                    return;
                }

                ClearableWeed fallbackWeed = allHits[i].collider.GetComponentInParent<ClearableWeed>();
                if (fallbackWeed != null)
                {
                    fallbackWeed.TryClearWithScythe();
                    return;
                }
            }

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

        if (isInventoryOpen && !PauseMenuManager.isPaused)
        {
            DrawInventoryPanel(gm);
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
        GUI.Label(new Rect(25, 73, 370, 22), "<size=13><color=#CCCCCC><i>[U]: Uyu | [Sağ Tık]: Kamera | [I / Tab]: Envanter</i></color></size>", labelStyle);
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

    void DrawInventoryPanel(GameManager gm)
    {
        Color prevColor = GUI.color;
        Color prevBg = GUI.backgroundColor;

        // Hafif arka plan karartması
        GUI.color = new Color(0f, 0f, 0f, 0.45f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        float panelWidth = 540f;
        float panelHeight = 310f;
        float panelX = (Screen.width - panelWidth) / 2f;
        float panelY = (Screen.height - panelHeight) / 2f;

        GUIStyle panelStyle = new GUIStyle(GUI.skin.box);
        panelStyle.normal.textColor = Color.white;

        GUIStyle titleStyle = new GUIStyle(GUI.skin.label);
        titleStyle.fontSize = 20;
        titleStyle.fontStyle = FontStyle.Bold;
        titleStyle.alignment = TextAnchor.MiddleCenter;
        titleStyle.normal.textColor = new Color(0.96f, 0.92f, 0.8f, 1f);

        GUIStyle sectionStyle = new GUIStyle(GUI.skin.label);
        sectionStyle.fontSize = 15;
        sectionStyle.fontStyle = FontStyle.Bold;
        sectionStyle.alignment = TextAnchor.MiddleCenter;
        sectionStyle.normal.textColor = new Color(0.9f, 0.9f, 0.95f, 1f);

        GUIStyle itemButtonStyle = new GUIStyle(GUI.skin.button);
        itemButtonStyle.fontSize = 14;
        itemButtonStyle.richText = true;
        itemButtonStyle.alignment = TextAnchor.MiddleLeft;
        itemButtonStyle.padding = new RectOffset(14, 12, 6, 6);
        itemButtonStyle.normal.textColor = Color.white;

        GUIStyle itemBoxStyle = new GUIStyle(GUI.skin.box);
        itemBoxStyle.fontSize = 14;
        itemBoxStyle.richText = true;
        itemBoxStyle.alignment = TextAnchor.MiddleLeft;
        itemBoxStyle.padding = new RectOffset(14, 12, 8, 8);
        itemBoxStyle.normal.textColor = Color.white;

        GUIStyle closeBtnStyle = new GUIStyle(GUI.skin.button);
        closeBtnStyle.fontSize = 15;
        closeBtnStyle.fontStyle = FontStyle.Bold;
        closeBtnStyle.normal.textColor = Color.white;

        GUI.backgroundColor = new Color(0.08f, 0.08f, 0.12f, 0.95f);
        GUI.Box(new Rect(panelX, panelY, panelWidth, panelHeight), "", panelStyle);

        GUI.Label(new Rect(panelX, panelY + 14f, panelWidth, 30f), "ENVANTER", titleStyle);

        float colWidth = 235f;
        float leftX = panelX + 24f;
        float rightX = panelX + panelWidth - colWidth - 24f;
        float headerY = panelY + 54f;
        float rowStartY = headerY + 32f;
        float rowHeight = 42f;
        float rowGap = 48f;

        // Sol Bölüm: Tohumlar (Tıklanarak aktif tohum seçilir)
        GUI.Label(new Rect(leftX, headerY, colWidth, 24f), "Tohumlar (Seçmek İçin Tıkla)", sectionStyle);

        CropType currentSelected = gm != null ? gm.selectedSeed : CropType.Pumpkin;
        for (int i = 0; i < CropUtility.AllCrops.Length; i++)
        {
            CropType type = CropUtility.AllCrops[i];
            string name = gm != null ? gm.GetCropDisplayName(type) : CropUtility.GetDefaultDisplayName(type);
            int seedCount = gm != null ? gm.GetSeedCount(type) : 0;
            bool isSelected = type == currentSelected;

            GUI.backgroundColor = isSelected
                ? new Color(0.85f, 0.68f, 0.18f, 0.95f)
                : new Color(0.2f, 0.22f, 0.28f, 0.92f);

            string badge = isSelected ? " <color=#FFF2A0><b>(Seçili)</b></color>" : "";
            string countColor = seedCount > 0 ? "#90EE90" : "#FF7070";
            string text = $"<b>{name}</b>: <color={countColor}>{seedCount}</color>{badge}";

            if (GUI.Button(new Rect(leftX, rowStartY + i * rowGap, colWidth, rowHeight), text, itemButtonStyle))
            {
                if (gm != null)
                {
                    gm.SetSelectedSeed(type);
                }
            }
        }

        // Sağ Bölüm: Hasat Edilen Ekinler
        GUI.Label(new Rect(rightX, headerY, colWidth, 24f), "Hasat Edilen Ekinler", sectionStyle);

        for (int i = 0; i < CropUtility.AllCrops.Length; i++)
        {
            CropType type = CropUtility.AllCrops[i];
            string name = gm != null ? gm.GetCropDisplayName(type) : CropUtility.GetDefaultDisplayName(type);
            int cropCount = gm != null ? gm.GetCropCount(type) : 0;

            GUI.backgroundColor = new Color(0.16f, 0.18f, 0.24f, 0.92f);
            GUI.Box(
                new Rect(rightX, rowStartY + i * rowGap, colWidth, rowHeight),
                $"<b>{name}</b>: <color=#90EE90>{cropCount}</color>",
                itemBoxStyle
            );
        }

        // Alt Kapat Butonu
        GUI.backgroundColor = new Color(0.24f, 0.26f, 0.34f, 0.95f);
        if (GUI.Button(new Rect(panelX + (panelWidth - 180f) / 2f, panelY + panelHeight - 52f, 180f, 36f), "Kapat [I / Tab]", closeBtnStyle))
        {
            isInventoryOpen = false;
        }

        GUI.color = prevColor;
        GUI.backgroundColor = prevBg;
    }
}