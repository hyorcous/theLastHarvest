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

    private Renderer tileRenderer;

    private bool isPlowed = false;
    private bool isPlanted = false;
    private bool isWatered = false;
    private bool isHovered = false;

    private GameObject currentPlant;
    private GameObject customCropModel;
    private GameObject activeCustomPrefab;
    private int growthStage = 0; // 0: Tohum, 1: Olgun (1 günde büyür)
    private int lastInteractFrame = -1;

    public bool isMature => isPlanted && growthStage >= 1;

    private static Transform playerTransform;
    private static Animator playerAnimator;
    public float interactDistance = 3.5f; // Stardew tarzı yakınlık sınırı

    void OnEnable() { allTiles.Add(this); }
    void OnDisable() { allTiles.Remove(this); }

    void Start()
    {
        tileRenderer = GetComponent<Renderer>();

        EnsurePlayerReference();

        LoadStateFromGameManager();
        UpdatePlantVisual();
        UpdateColor();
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

                Vector3 spawnPos = transform.position + visual.modelOffset;
                customCropModel = Instantiate(desiredCustomPrefab, spawnPos, Quaternion.identity);
                customCropModel.transform.localScale = visual.modelScale == Vector3.zero ? Vector3.one : visual.modelScale;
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

        if (currentPlant == null)
        {
            Vector3 spawnPosition = transform.position + new Vector3(0f, 0.2f, 0f);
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

    void OnMouseEnter()
    {
        if (PauseMenuManager.isPaused || PlayerToolController.isInventoryOpen) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
        isHovered = true;
        UpdateColor();
    }

    void OnMouseExit()
    {
        isHovered = false;
        UpdateColor();
    }

    void OnMouseDown()
    {
        // Diyalog, envanter, duraklatma veya UI üzerindeyken işlem yapma
        if (NPCDialogue.isDialogueActive || PauseMenuManager.isPaused || PlayerToolController.isInventoryOpen) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        InteractWithActiveTool();
    }

    public void InteractWithActiveTool()
    {
        if (lastInteractFrame == Time.frameCount) return;
        lastInteractFrame = Time.frameCount;

        if (NPCDialogue.isDialogueActive || PauseMenuManager.isPaused || PlayerToolController.isInventoryOpen) return;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return;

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

        PlayerToolController.Tool currentTool = ptc.currentTool;

        // Karakteri tıklanan toprağa doğru döndür
        if (playerTransform != null)
        {
            Vector3 lookDir = transform.position - playerTransform.position;
            lookDir.y = 0;
            if (lookDir != Vector3.zero) playerTransform.rotation = Quaternion.LookRotation(lookDir);
        }

        switch (currentTool)
        {
            case PlayerToolController.Tool.Hoe:
                PlowTile();
                break;
            case PlayerToolController.Tool.Seeds:
                PlantSeed();
                break;
            case PlayerToolController.Tool.WateringCan:
                WaterTile();
                break;
            case PlayerToolController.Tool.Scythe:
                Harvest();
                break;
        }
    }

    public void PlowTile()
    {
        if (!isPlowed)
        {
            isPlowed = true;
            SaveStateToGameManager();
            UpdateColor();
            FarmAudioManager.Instance?.PlayHoe();
            Debug.Log("Toprak çapalandı, ekime hazır!");
        }
    }

    public void PlantSeed()
    {
        if (!isPlowed)
        {
            Debug.Log("Önce toprağı çapalamalısın (Tuş 1)!");
            return;
        }

        if (isPlanted) return;

        CropType seedToPlant = CropType.Pumpkin;
        if (GameManager.Instance != null)
        {
            seedToPlant = GameManager.Instance.selectedSeed != CropType.None
                ? GameManager.Instance.selectedSeed
                : CropType.Pumpkin;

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
        FarmAudioManager.Instance?.PlaySeed();

        string cropName = GameManager.Instance != null
            ? GameManager.Instance.GetCropDisplayName(plantedCrop)
            : CropUtility.GetDefaultDisplayName(plantedCrop);
        Debug.Log($"{cropName} tohumu ekildi! Büyümesi için sulamalısın (Tuş 3).");
    }

    public void WaterTile()
    {
        if (isPlowed && !isWatered)
        {
            isWatered = true;
            SaveStateToGameManager();
            UpdateColor();
            FarmAudioManager.Instance?.PlayWater();
            Debug.Log("Toprak sulandı! Ertesi sabah büyüyecek.");
        }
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
        if (isPlanted && growthStage >= 1)
        {
            if (playerAnimator != null)
            {
                playerAnimator.SetTrigger("Pickup");
            }

            CropType harvestedType = plantedCrop != CropType.None ? plantedCrop : CropType.Pumpkin;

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
            Debug.Log($"{CropUtility.GetDefaultDisplayName(harvestedType)} hasat edildi!");
        }
        else if (isPlanted)
        {
            Debug.Log("Bu ekin henüz olgunlaşmadı! Sulayıp ertesi günü bekle.");
        }
    }

    void UpdateColor()
    {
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
}