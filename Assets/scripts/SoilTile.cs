using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class SoilTile : MonoBehaviour
{
    public static List<SoilTile> allTiles = new List<SoilTile>();

    public GameObject plantPrefab;
    public CropType plantedCrop = CropType.None;

    public Color unplowedColor = new Color(0.45f, 0.38f, 0.28f); // Çapalanmamış ham toprak
    public Color dryColor = new Color(0.55f, 0.32f, 0.16f);      // Çapalanmış kuru toprak
    public Color wetColor = new Color(0.30f, 0.16f, 0.08f);      // Sulanmış toprak
    public Color highlightColor = new Color(0.75f, 0.55f, 0.35f);// Mouse üzerindeyken

    [Header("Tarla Zemin Görselleri (Field 1 / Field 2)")]
    public GameObject untilledVisual;
    public GameObject tilledVisual;
    public Transform cropSpawnPoint;
    public Color wetTintMultiplier = new Color(0.52f, 0.47f, 0.42f, 1f);
    [Range(0f, 1f)] public float wetSmoothness = 0.58f;
    public float hoverBrightnessMultiplier = 1.18f;

    [Header("Opsiyonel Vuruş / Etki Partikülleri")]
    public ParticleSystem plowParticles;
    public ParticleSystem plantParticles;
    public ParticleSystem waterParticles;

    private Renderer tileRenderer;
    private Renderer[] untilledRenderers;
    private Renderer[] tilledRenderers;
    private MaterialPropertyBlock soilPropBlock;

    private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorPropId = Shader.PropertyToID("_Color");
    private static readonly int SmoothnessPropId = Shader.PropertyToID("_Smoothness");

    private bool isPlowed = false;
    private bool isPlanted = false;
    private bool isWatered = false;
    private bool isHovered = false;
    private bool hasPendingAction = false;

    private GameObject currentPlant;
    private GameObject customCropModel;
    private GameObject activeCustomPrefab;
    private int growthStage = 0; // 0: Tohum, 1: Olgun (1 günde büyür)
    private int lastInteractFrame = -1;

    public bool isMature => isPlanted && growthStage >= 1;

    public Transform GetActiveCropVisualTransform()
    {
        if (customCropModel != null && customCropModel.activeInHierarchy)
            return customCropModel.transform;
        if (currentPlant != null && currentPlant.activeInHierarchy)
            return currentPlant.transform;
        return null;
    }

    public string GetPlantedCropDisplayName()
    {
        CropType crop = plantedCrop != CropType.None ? plantedCrop : CropType.Pumpkin;
        return GameManager.Instance != null
            ? GameManager.Instance.GetCropDisplayName(crop)
            : CropUtility.GetDefaultDisplayName(crop);
    }

    private static Transform playerTransform;
    private static Animator playerAnimator;
    public float interactDistance = 3.5f; // Stardew tarzı yakınlık sınırı

    void OnEnable() { allTiles.Add(this); }
    void OnDisable()
    {
        hasPendingAction = false;
        allTiles.Remove(this);
    }

    void Start()
    {
        tileRenderer = GetComponent<Renderer>();
        CacheSoilVisualRenderers();

        // Tarla karesi oyuncunun yürüyüşünü engellememeli; etkileşim raycast/trigger ile çalışır
        Collider[] ownCols = GetComponents<Collider>();
        for (int i = 0; i < ownCols.Length; i++)
        {
            if (ownCols[i] != null && !(ownCols[i] is MeshCollider mc && !mc.convex))
                ownCols[i].isTrigger = true;
        }

        // Görsel alt objelerde (Field 1 / Field 2) yanlışlıkla collider kalmışsa devre dışı bırak
        DisableCollidersOnVisual(untilledVisual);
        DisableCollidersOnVisual(tilledVisual);

        EnsurePlayerReference();

        LoadStateFromGameManager();
        UpdatePlantVisual();
        RefreshVisuals();
    }

    void CacheSoilVisualRenderers()
    {
        if (soilPropBlock == null)
            soilPropBlock = new MaterialPropertyBlock();

        if (untilledVisual != null && (untilledRenderers == null || untilledRenderers.Length == 0))
            untilledRenderers = untilledVisual.GetComponentsInChildren<Renderer>(true);

        if (tilledVisual != null && (tilledRenderers == null || tilledRenderers.Length == 0))
            tilledRenderers = tilledVisual.GetComponentsInChildren<Renderer>(true);
    }

    bool HasFieldMeshVisuals()
    {
        return untilledVisual != null || tilledVisual != null;
    }

    Vector3 GetCropBasePosition(float fallbackYOffset)
    {
        if (cropSpawnPoint != null)
            return cropSpawnPoint.position;
        return transform.position + new Vector3(0f, fallbackYOffset, 0f);
    }

    static void SnapVisualBottomToY(GameObject visualObj, float targetBottomY, float sinkOffset = 0.004f)
    {
        if (visualObj == null) return;
        Renderer[] rends = visualObj.GetComponentsInChildren<Renderer>(true);
        if (rends == null || rends.Length == 0) return;

        bool hasBounds = false;
        Bounds combined = default;
        for (int i = 0; i < rends.Length; i++)
        {
            if (rends[i] == null) continue;
            if (!hasBounds)
            {
                combined = rends[i].bounds;
                hasBounds = true;
            }
            else
            {
                combined.Encapsulate(rends[i].bounds);
            }
        }

        if (!hasBounds) return;
        float deltaY = (targetBottomY - sinkOffset) - combined.min.y;
        visualObj.transform.position += new Vector3(0f, deltaY, 0f);
    }

    public string GetTileKey()
    {
        Vector3 pos = transform.position;
        int rx = Mathf.RoundToInt(pos.x * 100f);
        int ry = Mathf.RoundToInt(pos.y * 100f);
        int rz = Mathf.RoundToInt(pos.z * 100f);
        return $"{gameObject.scene.name}_{rx}_{ry}_{rz}";
    }

    public void ExportState(out bool plowed, out bool planted, out bool watered, out int stage, out CropType crop)
    {
        plowed = isPlowed;
        planted = isPlanted;
        watered = isWatered;
        stage = growthStage;
        crop = plantedCrop;
    }

    void SaveStateToGameManager()
    {
        if (GameManager.Instance == null) return;

        GameManager.Instance.SaveSoilTileState(
            GetTileKey(),
            isPlowed,
            isPlanted,
            isWatered,
            growthStage,
            plantedCrop
        );
    }

    void LoadStateFromGameManager()
    {
        if (GameManager.Instance == null) return;

        if (GameManager.Instance.TryGetSoilTileState(GetTileKey(), out GameManager.SoilTileState saved))
        {
            isPlowed = saved.isPlowed;
            isPlanted = saved.isPlanted;
            isWatered = saved.isWatered;
            growthStage = saved.growthStage;
            plantedCrop = isPlanted
                ? (saved.plantedCrop != CropType.None ? saved.plantedCrop : CropType.Pumpkin)
                : CropType.None;
        }
    }

    private bool currentPlantIsSprout = false;
    private CropType sproutCropType = CropType.None;

    void UpdatePlantVisual()
    {
        if (!isPlanted)
        {
            if (customCropModel != null)
            {
                Destroy(customCropModel);
                customCropModel = null;
                activeCustomPrefab = null;
            }

            if (currentPlant != null)
            {
                Destroy(currentPlant);
                currentPlant = null;
            }
            return;
        }

        if (plantedCrop == CropType.None)
            plantedCrop = CropType.Pumpkin;

        CropVisualData visual = GameManager.Instance != null
            ? GameManager.Instance.GetCropVisualData(plantedCrop)
            : CropUtility.CreateDefaultVisual(plantedCrop);

        bool isMature = growthStage >= 1;
        GameObject desiredCustomPrefab = isMature ? visual.maturePrefab : visual.sproutPrefab;

        if (desiredCustomPrefab != null)
        {
            // Özel 3D model atanmışsa mevcut yedek küre/silindiri gizle
            if (currentPlant != null)
                currentPlant.SetActive(false);

            if (customCropModel == null || activeCustomPrefab != desiredCustomPrefab)
            {
                if (customCropModel != null)
                    Destroy(customCropModel);

                Vector3 spawnPos = cropSpawnPoint != null
                    ? cropSpawnPoint.position + new Vector3(visual.modelOffset.x, 0f, visual.modelOffset.z)
                    : transform.position + visual.modelOffset;
                customCropModel = Instantiate(desiredCustomPrefab, spawnPos, Quaternion.identity);
                customCropModel.transform.localScale = visual.modelScale == Vector3.zero ? Vector3.one : visual.modelScale;
                if (cropSpawnPoint != null)
                {
                    SnapVisualBottomToY(customCropModel, cropSpawnPoint.position.y);
                }
                customCropModel.transform.SetParent(transform, true);
                DisableCollidersOnVisual(customCropModel);
                activeCustomPrefab = desiredCustomPrefab;
            }
            return;
        }

        // Özel prefab yoksa mevcut küre/silindir görselini kullan
        if (customCropModel != null)
        {
            Destroy(customCropModel);
            customCropModel = null;
            activeCustomPrefab = null;
        }

        // Filiz evresinde her ekin kendi renginde görünsün (tohumlar birbirine karışmasın)
        if (!isMature)
        {
            if (currentPlant != null && (!currentPlantIsSprout || sproutCropType != plantedCrop))
            {
                Destroy(currentPlant);
                currentPlant = null;
            }

            if (currentPlant == null)
            {
                currentPlant = BuildColoredSprout(plantedCrop, visual);
                currentPlantIsSprout = true;
                sproutCropType = plantedCrop;
            }

            currentPlant.SetActive(true);
            return;
        }

        if (currentPlant != null && currentPlantIsSprout)
        {
            Destroy(currentPlant);
            currentPlant = null;
        }
        currentPlantIsSprout = false;

        if (currentPlant == null)
        {
            Vector3 spawnPosition = GetCropBasePosition(0.2f);
            if (plantPrefab != null)
            {
                currentPlant = Instantiate(plantPrefab, spawnPosition, Quaternion.identity);
            }
            else
            {
                currentPlant = GameObject.CreatePrimitive(isMature ? PrimitiveType.Cylinder : PrimitiveType.Sphere);
                currentPlant.transform.position = spawnPosition;
            }
            DisableCollidersOnVisual(currentPlant);
        }

        if (currentPlant != null)
        {
            DisableCollidersOnVisual(currentPlant);
            currentPlant.SetActive(true);
            currentPlant.transform.localScale = isMature
                ? new Vector3(0.4f, 1.1f, 0.4f)
                : new Vector3(0.3f, 0.3f, 0.3f);

            if (isMature)
            {
                Color matureColor = visual != null
                    ? visual.fallbackMatureColor
                    : CropUtility.GetDefaultMatureColor(plantedCrop);

                Renderer[] renderers = currentPlant.GetComponentsInChildren<Renderer>();
                foreach (Renderer r in renderers)
                {
                    if (r != null) r.material.color = matureColor;
                }
            }
        }
    }

    // Basit filiz: ekin renginde tohum tümseği + yeşil sap ve iki yaprak
    GameObject BuildColoredSprout(CropType crop, CropVisualData visual)
    {
        Color cropColor = CropUtility.GetSeedColor(crop);
        Color leafColor = new Color(0.34f, 0.58f, 0.22f);

        GameObject root = new GameObject("Sprout_" + crop);
        root.transform.position = GetCropBasePosition(0.05f);
        root.transform.SetParent(transform, true);

        AddSproutPart(root.transform, PrimitiveType.Sphere, new Vector3(0f, 0.06f, 0f), Vector3.zero, new Vector3(0.42f, 0.2f, 0.42f), cropColor);
        AddSproutPart(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.2f, 0f), Vector3.zero, new Vector3(0.05f, 0.13f, 0.05f), leafColor);
        AddSproutPart(root.transform, PrimitiveType.Sphere, new Vector3(0.09f, 0.33f, 0f), new Vector3(0f, 0f, -35f), new Vector3(0.2f, 0.06f, 0.11f), leafColor);
        AddSproutPart(root.transform, PrimitiveType.Sphere, new Vector3(-0.09f, 0.33f, 0f), new Vector3(0f, 0f, 35f), new Vector3(0.2f, 0.06f, 0.11f), leafColor);

        DisableCollidersOnVisual(root);
        return root;
    }

    static void AddSproutPart(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 localEuler, Vector3 localScale, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        Collider col = part.GetComponent<Collider>();
        if (col != null) Destroy(col);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPos;
        part.transform.localEulerAngles = localEuler;
        part.transform.localScale = localScale;
        Renderer r = part.GetComponent<Renderer>();
        if (r != null)
        {
            r.material.color = color;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    static void DisableCollidersOnVisual(GameObject visualRoot)
    {
        if (visualRoot == null) return;

        Collider[] cols3D = visualRoot.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols3D.Length; i++)
        {
            if (cols3D[i] != null) cols3D[i].enabled = false;
        }

        Collider2D[] cols2D = visualRoot.GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < cols2D.Length; i++)
        {
            if (cols2D[i] != null) cols2D[i].enabled = false;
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
                playerAnimator = player.GetComponent<Animator>();
            }
        }
    }

    public bool IsWithinInteractRange(Transform player)
    {
        if (player == null) return true;
        return Vector3.Distance(player.position, transform.position) <= interactDistance;
    }

    public void SetExternalHover(bool hovered)
    {
        if (isHovered == hovered) return;
        isHovered = hovered;
        UpdateColor();
    }

    void OnMouseEnter()
    {
        if (PlayerToolController.Instance != null && PlayerToolController.Instance.isActiveAndEnabled) return;
        if (PauseMenuManager.isPaused || PlayerToolController.isInventoryOpen) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
        isHovered = true;
        UpdateColor();
    }

    void OnMouseExit()
    {
        if (PlayerToolController.Instance != null && PlayerToolController.Instance.isActiveAndEnabled) return;
        isHovered = false;
        UpdateColor();
    }

    void OnMouseDown()
    {
        // Diyalog, envanter, duraklatma, sinematik veya UI üzerindeyken işlem yapma
        if (NPCDialogue.isDialogueActive || PauseMenuManager.isPaused || PlayerToolController.isInventoryOpen) return;
        if (FlowerBloomCinematic.isCinematicActive || EndingManager.isEndingActive || SceneFader.IsFading) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        InteractWithActiveTool();
    }

    public void InteractWithActiveTool()
    {
        if (lastInteractFrame == Time.frameCount) return;
        lastInteractFrame = Time.frameCount;

        if (NPCDialogue.isDialogueActive || PauseMenuManager.isPaused || PlayerToolController.isInventoryOpen) return;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return;
        if (FlowerBloomCinematic.isCinematicActive || EndingManager.isEndingActive || SceneFader.IsFading) return;

        EnsurePlayerReference();

        // Karakter toprağa yeterince yakın mı?
        if (playerTransform != null)
        {
            float dist = Vector3.Distance(playerTransform.position, transform.position);
            if (dist > interactDistance)
            {
                Debug.LogWarning($"[SoilTile] Çok uzaktasın ({dist:0.0}m > {interactDistance:0.0}m)! Toprağa yaklaş.");
                return;
            }
        }

        PlayerToolController ptc = PlayerToolController.Instance != null
            ? PlayerToolController.Instance
            : FindAnyObjectByType<PlayerToolController>();

        if (ptc == null)
        {
            Debug.LogWarning("[SoilTile] PlayerToolController bulunamadı!");
            return;
        }

        if (ptc.IsMovementLocked || hasPendingAction)
        {
            return;
        }

        PlayerToolController.Tool currentTool = ptc.currentTool;

        // Olgun ekin hasadı tırpan gerektirmez; herhangi bir aletle tıklanınca eller boş çekip koparma başlar
        if (isMature)
        {
            ptc.BeginHarvestPull(this);
            return;
        }

        switch (currentTool)
        {
            case PlayerToolController.Tool.None:
                break;
            case PlayerToolController.Tool.Hoe:
                if (CanPlow())
                {
                    hasPendingAction = true;
                    bool started = ptc.StartTimedFarmAction(
                        PlayerToolController.FarmActionType.Hoe,
                        transform.position,
                        onImpact: () =>
                        {
                            hasPendingAction = false;
                            ExecutePlowImpact();
                        },
                        onCancelled: () =>
                        {
                            hasPendingAction = false;
                        }
                    );
                    if (!started) hasPendingAction = false;
                }
                break;
            case PlayerToolController.Tool.Seeds:
                if (CanPlantSeed(out CropType seedToPlant))
                {
                    hasPendingAction = true;
                    bool started = ptc.StartTimedFarmAction(
                        PlayerToolController.FarmActionType.Plant,
                        transform.position,
                        onImpact: () =>
                        {
                            hasPendingAction = false;
                            ExecutePlantImpact(seedToPlant);
                        },
                        onCancelled: () =>
                        {
                            hasPendingAction = false;
                        }
                    );
                    if (!started) hasPendingAction = false;
                }
                break;
            case PlayerToolController.Tool.WateringCan:
                if (CanWater())
                {
                    hasPendingAction = true;
                    bool started = ptc.StartTimedFarmAction(
                        PlayerToolController.FarmActionType.Water,
                        transform.position,
                        onImpact: () =>
                        {
                            hasPendingAction = false;
                            ExecuteWaterImpact();
                        },
                        onCancelled: () =>
                        {
                            hasPendingAction = false;
                        }
                    );
                    if (!started) hasPendingAction = false;
                }
                break;
            case PlayerToolController.Tool.Scythe:
                if (isPlanted)
                {
                    CozyHUDManager.Notify("Tırpan kuru otlar içindir; ekin olgunlaşınca elle çekebilirsin.");
                }
                else
                {
                    CozyHUDManager.Notify("Tırpan tarla için değil, kuru otları biçmek için kullanılır.");
                }
                break;
        }
    }

    public bool CanPlow()
    {
        return !isPlowed;
    }

    void ExecutePlowImpact()
    {
        if (isPlowed) return;

        isPlowed = true;
        SaveStateToGameManager();
        UpdateColor();
        FarmAudioManager.EnsureInstance().PlayHoe();
        PlayOptionalParticles(plowParticles);
        Debug.Log("Toprak çapalandı, ekime hazır!");
    }

    public bool PlowTile()
    {
        if (!CanPlow()) return false;
        ExecutePlowImpact();
        return true;
    }

    public bool CanPlantSeed(out CropType seedToPlant)
    {
        seedToPlant = CropType.Pumpkin;

        if (!isPlowed)
        {
            Debug.Log("Önce toprağı çapalamalısın (Tuş 1)!");
            return false;
        }

        if (isPlanted) return false;

        if (GameManager.Instance != null)
        {
            seedToPlant = GameManager.Instance.selectedSeed != CropType.None
                ? GameManager.Instance.selectedSeed
                : CropType.Pumpkin;

            if (GameManager.Instance.GetSeedCount(seedToPlant) <= 0)
            {
                if (PlayerToolController.Instance != null)
                {
                    PlayerToolController.Instance.ShowNotification("Seçili tohumdan kalmadı!");
                }
                Debug.Log("Seçili tohumdan kalmadı!");
                return false;
            }
        }

        return true;
    }

    void ExecutePlantImpact(CropType seedToPlant)
    {
        if (!isPlowed || isPlanted) return;

        if (GameManager.Instance != null)
        {
            if (!GameManager.Instance.ConsumeSeed(seedToPlant))
            {
                if (PlayerToolController.Instance != null)
                {
                    PlayerToolController.Instance.ShowNotification("Seçili tohumdan kalmadı!");
                }
                Debug.Log("Seçili tohumdan kalmadı!");
                return;
            }
        }

        isPlanted = true;
        plantedCrop = seedToPlant;
        growthStage = 0;

        UpdatePlantVisual();
        SaveStateToGameManager();
        RefreshVisuals();
        FarmAudioManager.EnsureInstance().PlaySeed();
        PlayOptionalParticles(plantParticles);

        string cropName = GameManager.Instance != null
            ? GameManager.Instance.GetCropDisplayName(plantedCrop)
            : CropUtility.GetDefaultDisplayName(plantedCrop);
        Debug.Log($"{cropName} tohumu ekildi! Büyümesi için sulamalısın (Tuş 3).");
    }

    public bool PlantSeed()
    {
        if (!CanPlantSeed(out CropType seedToPlant)) return false;
        ExecutePlantImpact(seedToPlant);
        return isPlanted;
    }

    public bool CanWater()
    {
        if (!isPlowed || isWatered) return false;

        if (GameManager.Instance != null && !GameManager.Instance.HasWater())
        {
            CozyHUDManager.Notify("Su bitti! Kuyudan su doldur.");
            Debug.Log("Su bitti! Kuyudan su doldur.");
            return false;
        }

        return true;
    }

    void ExecuteWaterImpact()
    {
        if (!isPlowed || isWatered) return;

        if (GameManager.Instance != null)
        {
            if (!GameManager.Instance.HasWater() || !GameManager.Instance.UseWater(1))
            {
                CozyHUDManager.Notify("Su bitti! Kuyudan su doldur.");
                Debug.Log("Su bitti! Kuyudan su doldur.");
                return;
            }
        }

        isWatered = true;
        SaveStateToGameManager();
        UpdateColor();
        FarmAudioManager.EnsureInstance().PlayWater();
        PlayOptionalParticles(waterParticles);
        Debug.Log("Toprak sulandı! Ertesi sabah büyüyecek.");
    }

    public bool WaterTile()
    {
        if (!CanWater()) return false;
        ExecuteWaterImpact();
        return isWatered;
    }

    static void PlayOptionalParticles(ParticleSystem particles)
    {
        if (particles == null) return;
        if (!particles.gameObject.activeSelf)
            particles.gameObject.SetActive(true);
        particles.Play(true);
    }

    // Gece-Gündüz döngüsünde yeni gün başladığında çağrılır
    public void OnNewDay()
    {
        if (GameManager.Instance != null &&
            GameManager.Instance.TryGetSoilTileState(GetTileKey(), out GameManager.SoilTileState saved))
        {
            bool grew = saved.growthStage > growthStage;
            isPlowed = saved.isPlowed;
            isPlanted = saved.isPlanted;
            isWatered = saved.isWatered;
            growthStage = saved.growthStage;
            plantedCrop = isPlanted
                ? (saved.plantedCrop != CropType.None ? saved.plantedCrop : CropType.Pumpkin)
                : CropType.None;

            UpdatePlantVisual();
            UpdateColor();

            if (grew)
            {
                Debug.Log("Yeni gün: Ekinler olgunlaştı, hasat edebilirsin!");
            }
            return;
        }

        if (isPlanted && isWatered && growthStage < 1)
        {
            growthStage = 1; // 1 Günde tam olgunlaşır
            UpdatePlantVisual();
            Debug.Log("Yeni gün: Ekinler olgunlaştı, hasat edebilirsin!");
        }

        // Yeni günde toprak kurur
        isWatered = false;
        SaveStateToGameManager();
        UpdateColor();
    }

    public void Harvest()
    {
        CompleteHarvestWithPopEffect(triggerAnimationFromTile: true);
    }

    public void CompleteHarvestWithPopEffect(bool triggerAnimationFromTile = false)
    {
        if (isPlanted && growthStage >= 1)
        {
            if (triggerAnimationFromTile && PlayerToolController.Instance != null)
            {
                PlayerToolController.Instance.TriggerPullCompleteAnimation();
            }

            CropType harvestedType = plantedCrop != CropType.None ? plantedCrop : CropType.Pumpkin;

            // Kısa kopma/zıplama efekti için mevcut olgun görseli ayır ve kareyi hemen temizle
            GameObject poppedVisual = null;
            if (customCropModel != null)
            {
                poppedVisual = customCropModel;
                customCropModel = null;
                activeCustomPrefab = null;
                if (currentPlant != null)
                {
                    Destroy(currentPlant);
                    currentPlant = null;
                }
            }
            else if (currentPlant != null)
            {
                poppedVisual = currentPlant;
                currentPlant = null;
            }

            isPlanted = false;
            isWatered = false;
            growthStage = 0;
            plantedCrop = CropType.None;

            UpdatePlantVisual();
            SaveStateToGameManager();
            FarmAudioManager.Instance?.PlayHarvest();

            if (PlayerToolController.Instance != null)
            {
                PlayerToolController.Instance.AddHarvestedCrop(harvestedType);
            }
            else if (GameManager.Instance != null)
            {
                GameManager.Instance.AddCrop(harvestedType, 1);
            }

            UpdateColor();

            if (poppedVisual != null)
            {
                poppedVisual.transform.SetParent(null, true);
                StartCoroutine(PlayCropPopEffectRoutine(poppedVisual));
            }

            Debug.Log($"{CropUtility.GetDefaultDisplayName(harvestedType)} hasat edildi!");
        }
        else if (isPlanted)
        {
            Debug.Log("Bu ekin henüz olgunlaşmadı! Sulayıp ertesi günü bekle.");
        }
    }

    IEnumerator PlayCropPopEffectRoutine(GameObject visualObj)
    {
        if (visualObj == null) yield break;

        Vector3 startPos = visualObj.transform.position;
        Vector3 startScale = visualObj.transform.localScale;
        float duration = 0.34f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (visualObj == null) yield break;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            // Kısa yukarı zıplama + hafif esneme + küçülerek toplanma
            float jumpY = Mathf.Sin(t * Mathf.PI * 0.85f) * 0.42f;
            visualObj.transform.position = startPos + Vector3.up * jumpY;

            float scaleFactor = t < 0.35f
                ? Mathf.Lerp(1f, 1.18f, t / 0.35f)
                : Mathf.Lerp(1.18f, 0f, (t - 0.35f) / 0.65f);
            visualObj.transform.localScale = startScale * Mathf.Max(0f, scaleFactor);

            yield return null;
        }

        if (visualObj != null)
        {
            Destroy(visualObj);
        }
    }

    public void RefreshVisuals()
    {
        if (HasFieldMeshVisuals())
        {
            CacheSoilVisualRenderers();

            if (tileRenderer != null && tileRenderer.enabled)
                tileRenderer.enabled = false;

            bool showTilled = isPlowed || isPlanted;

            if (untilledVisual != null && untilledVisual.activeSelf == showTilled)
                untilledVisual.SetActive(!showTilled);

            if (tilledVisual != null && tilledVisual.activeSelf != showTilled)
                tilledVisual.SetActive(showTilled);

            Renderer[] activeRenderers = showTilled ? tilledRenderers : untilledRenderers;
            bool applyWet = showTilled && isWatered;
            ApplySoilPropertyBlock(activeRenderers, applyWet, isHovered);
            return;
        }

        if (tileRenderer == null) return;

        if (isHovered)
        {
            tileRenderer.material.color = highlightColor;
        }
        else if (!isPlowed)
        {
            tileRenderer.material.color = unplowedColor;
        }
        else if (isWatered)
        {
            tileRenderer.material.color = wetColor;
        }
        else
        {
            tileRenderer.material.color = dryColor;
        }
    }

    void ApplySoilPropertyBlock(Renderer[] renderers, bool wet, bool hovered)
    {
        if (renderers == null || renderers.Length == 0) return;
        if (soilPropBlock == null) soilPropBlock = new MaterialPropertyBlock();

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;

            Material sharedMat = r.sharedMaterial;
            Color baseColor = Color.white;
            bool hasBaseColor = false;
            bool hasLegacyColor = false;
            float baseSmoothness = 0.25f;
            bool hasSmoothness = false;

            if (sharedMat != null)
            {
                if (sharedMat.HasProperty(BaseColorPropId))
                {
                    baseColor = sharedMat.GetColor(BaseColorPropId);
                    hasBaseColor = true;
                }
                else if (sharedMat.HasProperty(LegacyColorPropId))
                {
                    baseColor = sharedMat.GetColor(LegacyColorPropId);
                    hasLegacyColor = true;
                }

                if (sharedMat.HasProperty(SmoothnessPropId))
                {
                    baseSmoothness = sharedMat.GetFloat(SmoothnessPropId);
                    hasSmoothness = true;
                }
            }

            Color finalColor = baseColor;
            if (wet)
            {
                finalColor = new Color(
                    baseColor.r * wetTintMultiplier.r,
                    baseColor.g * wetTintMultiplier.g,
                    baseColor.b * wetTintMultiplier.b,
                    baseColor.a
                );
            }

            if (hovered)
            {
                float boost = Mathf.Max(hoverBrightnessMultiplier, 1.34f);
                finalColor = new Color(
                    Mathf.Clamp01(finalColor.r * boost),
                    Mathf.Clamp01(finalColor.g * boost),
                    Mathf.Clamp01(finalColor.b * boost),
                    finalColor.a
                );
                finalColor = Color.Lerp(finalColor, new Color(1f, 0.90f, 0.56f, finalColor.a), 0.24f);
            }

            r.GetPropertyBlock(soilPropBlock);
            if (!wet && !hovered)
            {
                soilPropBlock.Clear();
            }
            else
            {
                if (hasBaseColor)
                    soilPropBlock.SetColor(BaseColorPropId, finalColor);
                else if (hasLegacyColor)
                    soilPropBlock.SetColor(LegacyColorPropId, finalColor);

                if (hasSmoothness)
                    soilPropBlock.SetFloat(SmoothnessPropId, wet ? wetSmoothness : baseSmoothness);
            }
            r.SetPropertyBlock(soilPropBlock);
        }
    }

    void UpdateColor()
    {
        RefreshVisuals();
    }
}