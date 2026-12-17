using System.Collections.Generic;
using UnityEngine;

public class SoilTile : MonoBehaviour
{
    public static List<SoilTile> allTiles = new List<SoilTile>();

    public GameObject plantPrefab;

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
    private int growthStage = 0; // 0: Tohum, 1: Olgun (1 günde büyür)

    private static Transform playerTransform;
    private static Animator playerAnimator;
    public float interactDistance = 3.5f; // Stardew tarzı yakınlık sınırı

    void OnEnable() { allTiles.Add(this); }
    void OnDisable() { allTiles.Remove(this); }

    void Start()
    {
        tileRenderer = GetComponent<Renderer>();

        if (playerTransform == null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");

            if (player != null)
            {
                playerTransform = player.transform;
                playerAnimator = player.GetComponent<Animator>();
            }
        }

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

    public void ExportState(out bool plowed, out bool planted, out bool watered, out int stage)
    {
        plowed = isPlowed;
        planted = isPlanted;
        watered = isWatered;
        stage = growthStage;
    }

    void SaveStateToGameManager()
    {
        if (GameManager.Instance == null) return;

        GameManager.Instance.SaveSoilTileState(
            GetTileKey(),
            isPlowed,
            isPlanted,
            isWatered,
            growthStage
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
        }
    }

    void UpdatePlantVisual()
    {
        if (isPlanted)
        {
            if (currentPlant == null && plantPrefab != null)
            {
                Vector3 spawnPosition = transform.position + new Vector3(0, 0.2f, 0);
                currentPlant = Instantiate(plantPrefab, spawnPosition, Quaternion.identity);
            }

            if (currentPlant != null)
            {
                currentPlant.transform.localScale = growthStage >= 1
                    ? new Vector3(0.4f, 1.1f, 0.4f)
                    : new Vector3(0.3f, 0.3f, 0.3f);
            }
        }
        else if (currentPlant != null)
        {
            Destroy(currentPlant);
            currentPlant = null;
        }
    }

    void OnMouseEnter()
    {
        if (PauseMenuManager.isPaused) return;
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
        // Diyalog açıksa veya oyun duraklatıldıysa işlem yapma
        if (NPCDialogue.isDialogueActive || PauseMenuManager.isPaused) return;

        // Karakter toprağa yeterince yakın mı?
        if (playerTransform != null && Vector3.Distance(playerTransform.position, transform.position) > interactDistance)
        {
            Debug.Log("Çok uzaktasın! Toprağa yaklaş.");
            return;
        }

        // Stardew Valley tarzı seçili alete göre aksiyon
        if (PlayerToolController.Instance != null)
        {
            PlayerToolController.Tool currentTool = PlayerToolController.Instance.currentTool;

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
    }

    public void PlowTile()
    {
        if (!isPlowed)
        {
            isPlowed = true;
            SaveStateToGameManager();
            UpdateColor();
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

        if (!isPlanted && plantPrefab != null)
        {
            isPlanted = true;
            growthStage = 0;

            UpdatePlantVisual();
            SaveStateToGameManager();

            Debug.Log("Tohum ekildi! Büyümesi için sulamalısın (Tuş 3).");
        }
    }

    public void WaterTile()
    {
        if (isPlowed && !isWatered)
        {
            isWatered = true;
            SaveStateToGameManager();
            UpdateColor();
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

            isPlanted = false;
            isWatered = false;
            growthStage = 0;

            UpdatePlantVisual();
            SaveStateToGameManager();

            if (PlayerToolController.Instance != null)
            {
                PlayerToolController.Instance.AddHarvestedCrop();
            }

            UpdateColor();
            Debug.Log("Bitki hasat edildi!");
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