using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    [System.Serializable]
    public class SoilTileState
    {
        public bool isPlowed;
        public bool isPlanted;
        public bool isWatered;
        public int growthStage; // 0: Tohum, 1: Olgun
        public CropType plantedCrop = CropType.None;
        public bool isMature => isPlanted && growthStage >= 1;
    }

    public static GameManager Instance;

    public const float DefaultDaySpeedMultiplier = 1.2f;
    public const float ActiveDayNormalizedSpan = 0.75f; // 06:00 (0.25) -> 24:00 (1.00) = 18 aktif oyun saati

    [Header("Genel İlerleme")]
    public int currentDay = 1;
    [Range(0f, 1f)] public float timeOfDay = 0.25f; // Sabah 06:00
    [Tooltip("Sabah 06:00'dan gece 24:00'e kadar 1 aktif oyun gününün temel gerçek dakika süresi (sahnede 12 dk = 720 sn olarak kayıtlıdır; efektif süre daySpeedMultiplier ile bölünür).")]
    [Range(1f, 30f)] public float realMinutesPerGameDay = 12f;
    [Tooltip("Efektif tam 24 saatlik döngü süresi (saniye). realMinutesPerGameDay ve daySpeedMultiplier değerlerinden otomatik hesaplanır.")]
    public float dayDurationInSeconds = 800f;
    [Tooltip("Gün akış hızı çarpanı. Sahnedeki mevcut 12 dk (720 sn) aktif gün süresini bölerek efektif gün süresini belirler (1.2 => 720 / 1.2 = 600 sn / 10 dk).")]
    [Min(0.1f)] [SerializeField] private float daySpeedMultiplier = 1.2f;
    public int harvestedCrops = 0;

    [Header("Hikaye Aşamaları")]
    public bool hasTalkedToKeeperDay1 = false;        // 1. Gün giriş diyaloğu bitti mi?
    public bool hasReceivedDeliveryQuestDay2 = false; // 2. Gün Bekçi kasaba görevini verdi mi?
    public bool hasDeliveredPumpkins = false;         // 2. Gün balkabakları Anneye verildi mi?
    public bool hasReceivedWheatQuestDay3 = false;    // 3. Gün Bekçi buğday görevini verdi mi?
    public bool hasResolvedFlourArgument = false;     // 3. Gün un tartışması çözüldü mü?
    public bool hasStartedCarnival = false;           // 4. Gün mısırlar karnavala verildi mi?

    [Header("Rüya İlerlemesi")]
    public bool hasSeenNight1Dream = false;           // 1. Gece kabus rüyası görüldü mü?
    public bool hasSeenGirlSmileDream = false;        // Balkabağı teslimatı sonrası küçük kız rüyası görüldü mü?
    public bool hasSeenFlowerBloomCinematic = false;  // İlk görev sonrası çiçek açma sinematiği oynadı mı?

    [Header("Yan Görevler")]
    public int lastCatPetDay = 0;      // Kara kedi en son hangi gün sevildi (günde bir kez)
    public bool weedQuestDone = false; // Kuru ot temizliği ödülü verildi mi?
    public bool fenceQuestDone = false; // Çit tamiri ödülü verildi mi?
    public List<string> pettedAnimals = new List<string>(); // Sevilen çiftlik hayvanları
    public List<string> metVillagers = new List<string>();  // Tanışılan kasabalılar
    public bool animalQuestDone = false;
    public bool villagerQuestDone = false;
    public List<string> sideSteps = new List<string>();      // Yeni yan görevlerde yapılan adımlar ("trees:0" gibi)
    public List<string> sideQuestsDone = new List<string>(); // Ödülü verilmiş yeni yan görevler
    public List<string> completedCarnivalSpots = new List<string>(); // Karnaval meydanı kurulum noktaları (Gün 1-3)
    public List<string> earnedCarnivalRewards = new List<string>();  // 4. gün mini-oyunlarından kazanılan ödüller
    public List<string> giftedCarnivalRewards = new List<string>();  // Küçük Kız'a hediye edilen karnaval ödülleri
    public List<SaveSystem.AnimalCareSaveEntry> animalCareRecords = new List<SaveSystem.AnimalCareSaveEntry>();

    [Header("Kayıt Ayarları")]
    public bool autoSaveOnNewDay = true;

    [Header("Ekin Görsel Ayarları")]
    public CropVisualData[] cropVisuals;

    [Header("Varsayılan Diyalog Portreleri")]
    public Sprite motherPortrait;
    public Sprite girlPortrait;
    public Sprite deathPortrait;

    [Header("Envanter & Başlangıç Tohumları")]
    public int startingPumpkinSeeds = 6;
    public int startingWheatSeeds = 7;
    public int startingCornSeeds = 8;
    public CropType selectedSeed = CropType.Pumpkin;
    [Tooltip("Her sabah her tohum türü en az bu sayıya tamamlanır (tohumlar tükenip oyun kilitlenmesin).")]
    public int dailySeedMinimum = 3;
    [Tooltip("Her hasatta aynı türden geri kazanılan tohum sayısı.")]
    public int seedsPerHarvest = 1;

    [Header("Görev Ekin Kotaları")]
    [Min(1)] public int pumpkinGoal = DefaultPumpkinGoal;
    [Min(1)] public int wheatGoal = DefaultWheatGoal;
    [Min(1)] public int cornGoal = DefaultCornGoal;

    public const int DefaultPumpkinGoal = 6;
    public const int DefaultWheatGoal = 7;
    public const int DefaultCornGoal = 8;

    [Header("Temizlik ve Tamir İlerlemesi")]
    public int repairMaterials = 0;
    public List<string> clearedWeedIDs = new List<string>();
    public List<string> repairedObjectIDs = new List<string>();

    [Header("Su Sistemi")]
    public int maxWater = 6;
    public int currentWater = 6;
    public event System.Action<int, int> OnWaterChanged;

    private readonly Dictionary<CropType, int> seeds = new Dictionary<CropType, int>();
    private readonly Dictionary<CropType, int> harvested = new Dictionary<CropType, int>();
    private bool inventoryInitialized = false;
    private bool isPassingOut = false;
    private bool pendingSameDayMorningReset = false;

    public const string PlayerHomeSceneName = "PlayerRoomScene";
    public const string PassOutNoticeText = "Çok geç oldu, bitkin düşüp kendi evine döndün...";

    // Sahne geçişlerinde tarla karelerinin durumunu koruyan kalıcı veri tablosu
    private readonly Dictionary<string, SoilTileState> soilTileStates = new Dictionary<string, SoilTileState>();
    public IReadOnlyDictionary<string, SoilTileState> SoilTileStates => soilTileStates;

    public static GameManager EnsureInstance()
    {
        if (Instance != null) return Instance;

        GameManager existing = FindAnyObjectByType<GameManager>();
        if (existing != null)
        {
            Instance = existing;
            if (existing.transform.parent != null) existing.transform.SetParent(null);
            DontDestroyOnLoad(existing.gameObject);
            return Instance;
        }

        GameObject host = new GameObject("GameManager");
        Instance = host.AddComponent<GameManager>();
        DontDestroyOnLoad(host);
        return Instance;
    }

    void OnValidate()
    {
        SyncDayDurationFromMinutes();
        EnsureDefaultCropVisuals();
        if (selectedSeed == CropType.None)
            selectedSeed = CropType.Pumpkin;

        maxWater = Mathf.Max(1, maxWater);
        currentWater = Mathf.Clamp(currentWater, 0, maxWater);

        pumpkinGoal = Mathf.Max(1, pumpkinGoal);
        wheatGoal = Mathf.Max(1, wheatGoal);
        cornGoal = Mathf.Max(1, cornGoal);

        startingPumpkinSeeds = Mathf.Max(startingPumpkinSeeds, pumpkinGoal);
        startingWheatSeeds = Mathf.Max(startingWheatSeeds, wheatGoal);
        startingCornSeeds = Mathf.Max(startingCornSeeds, cornGoal);
    }

    float GetBaseFullCycleDurationSeconds()
    {
        float safeMinutes = Mathf.Clamp(realMinutesPerGameDay, 1f, 60f);
        return (safeMinutes * 60f) / ActiveDayNormalizedSpan;
    }

    public float GetFullCycleDurationSeconds()
    {
        float safeMultiplier = Mathf.Max(0.1f, daySpeedMultiplier);
        float fullCycle = GetBaseFullCycleDurationSeconds() / safeMultiplier;
        dayDurationInSeconds = fullCycle;
        return fullCycle;
    }

    void SyncDayDurationFromMinutes()
    {
        realMinutesPerGameDay = Mathf.Clamp(realMinutesPerGameDay, 1f, 60f);
        daySpeedMultiplier = Mathf.Max(0.1f, daySpeedMultiplier);
        dayDurationInSeconds = GetFullCycleDurationSeconds();
    }

    void Awake()
    {
        SyncDayDurationFromMinutes();
        EnsureDefaultCropVisuals();

        if (Instance == null)
        {
            Instance = this;
            if (transform.parent != null) transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
            maxWater = Mathf.Max(1, maxWater);
            currentWater = Mathf.Clamp(currentWater, 0, maxWater);
            InitializeInventory(false);
            FarmAudioManager.EnsureInstance();
            WorldProgressionManager.EnsureInstance();
            StoryAmbienceManager.EnsureInstance();

            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        else if (Instance != this)
        {
            Instance.AdoptCustomCropVisualsFrom(this);
            Instance.AdoptDefaultPortraitsFrom(this);
            Destroy(gameObject);
        }
    }

    void AdoptDefaultPortraitsFrom(GameManager other)
    {
        if (other == null) return;
        if (motherPortrait == null && other.motherPortrait != null) motherPortrait = other.motherPortrait;
        if (girlPortrait == null && other.girlPortrait != null) girlPortrait = other.girlPortrait;
        if (deathPortrait == null && other.deathPortrait != null) deathPortrait = other.deathPortrait;
    }

    void AdoptCustomCropVisualsFrom(GameManager other)
    {
        if (other == null || other.cropVisuals == null || other.cropVisuals.Length == 0) return;

        bool otherHasCustomPrefab = false;
        foreach (CropVisualData v in other.cropVisuals)
        {
            if (v != null && (v.sproutPrefab != null || v.maturePrefab != null))
            {
                otherHasCustomPrefab = true;
                break;
            }
        }

        if (!otherHasCustomPrefab) return;

        bool selfHasCustomPrefab = false;
        if (cropVisuals != null)
        {
            foreach (CropVisualData v in cropVisuals)
            {
                if (v != null && (v.sproutPrefab != null || v.maturePrefab != null))
                {
                    selfHasCustomPrefab = true;
                    break;
                }
            }
        }

        if (!selfHasCustomPrefab)
        {
            cropVisuals = other.cropVisuals;
            EnsureDefaultCropVisuals();
        }
    }

    void EnsureDefaultCropVisuals()
    {
        if (cropVisuals == null || cropVisuals.Length == 0)
        {
            cropVisuals = CropUtility.CreateDefaultVisuals();
            return;
        }

        List<CropVisualData> list = new List<CropVisualData>(cropVisuals);
        bool changed = false;

        foreach (CropType type in CropUtility.AllCrops)
        {
            CropVisualData existing = list.Find(v => v != null && v.cropType == type);
            if (existing == null)
            {
                list.Add(CropUtility.CreateDefaultVisual(type));
                changed = true;
            }
            else
            {
                if (string.IsNullOrEmpty(existing.displayName))
                {
                    existing.displayName = CropUtility.GetDefaultDisplayName(type);
                    changed = true;
                }
                if (existing.modelScale == Vector3.zero)
                {
                    existing.modelScale = Vector3.one;
                    changed = true;
                }
            }
        }

        if (changed)
        {
            cropVisuals = list.ToArray();
        }
    }

    public CropVisualData GetCropVisualData(CropType cropType)
    {
        EnsureDefaultCropVisuals();

        if (cropVisuals != null)
        {
            foreach (CropVisualData data in cropVisuals)
            {
                if (data != null && data.cropType == cropType)
                    return data;
            }
        }

        return CropUtility.CreateDefaultVisual(cropType);
    }

    public string GetCropDisplayName(CropType cropType)
    {
        CropVisualData data = GetCropVisualData(cropType);
        if (data != null && !string.IsNullOrEmpty(data.displayName))
            return data.displayName;
        return CropUtility.GetDefaultDisplayName(cropType);
    }

    public void InitializeInventory(bool forceReset)
    {
        if (inventoryInitialized && !forceReset) return;

        seeds[CropType.Pumpkin] = Mathf.Max(startingPumpkinSeeds, GetCropGoal(CropType.Pumpkin));
        seeds[CropType.Wheat] = Mathf.Max(startingWheatSeeds, GetCropGoal(CropType.Wheat));
        seeds[CropType.Corn] = Mathf.Max(startingCornSeeds, GetCropGoal(CropType.Corn));

        harvested[CropType.Pumpkin] = 0;
        harvested[CropType.Wheat] = 0;
        harvested[CropType.Corn] = 0;

        if (selectedSeed == CropType.None || forceReset)
            selectedSeed = CropType.Pumpkin;

        inventoryInitialized = true;
        SyncTotalHarvestedCrops();
    }

    public int GetSeedCount(CropType type)
    {
        InitializeInventory(false);
        if (type == CropType.None) return 0;
        return seeds.TryGetValue(type, out int count) ? count : 0;
    }

    public void AddSeeds(CropType type, int amount)
    {
        InitializeInventory(false);
        if (type == CropType.None || amount <= 0) return;
        seeds[type] = GetSeedCount(type) + amount;
    }

    public void SetSeedCount(CropType type, int amount)
    {
        InitializeInventory(false);
        if (type == CropType.None) return;
        seeds[type] = Mathf.Max(0, amount);
    }

    // Yeni günde tohumları en az dailySeedMinimum'a ve kilitlenmeyecek kota tabanına tamamlar; eklenen toplamı döner
    public int RefillDailySeeds()
    {
        InitializeInventory(false);
        int added = 0;
        foreach (CropType type in CropUtility.AllCrops)
        {
            int current = GetSeedCount(type);
            int inGround = CountPlantedCrops(type);
            int inBag = GetCropCount(type);
            int neededForGoal = Mathf.Max(0, GetCropGoal(type) - inGround - inBag);
            int targetMinimum = Mathf.Max(dailySeedMinimum, neededForGoal);
            if (current < targetMinimum)
            {
                added += targetMinimum - current;
                seeds[type] = targetMinimum;
            }
        }
        return added;
    }

    public bool ConsumeSeed(CropType type)
    {
        InitializeInventory(false);
        if (type == CropType.None) return false;

        int current = GetSeedCount(type);
        if (current <= 0) return false;

        seeds[type] = current - 1;
        return true;
    }

    public int GetCropCount(CropType type)
    {
        InitializeInventory(false);
        if (type == CropType.None) return 0;
        return harvested.TryGetValue(type, out int count) ? count : 0;
    }

    public void SetCropCount(CropType type, int amount)
    {
        InitializeInventory(false);
        if (type == CropType.None) return;
        harvested[type] = Mathf.Max(0, amount);
        SyncTotalHarvestedCrops();
    }

    public void AddCrop(CropType type, int amount = 1)
    {
        InitializeInventory(false);
        if (amount <= 0) return;
        if (type == CropType.None) type = CropType.Pumpkin;

        harvested[type] = GetCropCount(type) + amount;
        SyncTotalHarvestedCrops();
    }

    public bool UseCrop(CropType type, int amount)
    {
        InitializeInventory(false);
        if (type == CropType.None || amount <= 0) return false;

        int current = GetCropCount(type);
        if (current < amount) return false;

        harvested[type] = current - amount;
        SyncTotalHarvestedCrops();
        return true;
    }

    public void CycleSelectedSeed()
    {
        InitializeInventory(false);
        CropType[] all = CropUtility.AllCrops;
        int idx = 0;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == selectedSeed)
            {
                idx = i;
                break;
            }
        }
        selectedSeed = all[(idx + 1) % all.Length];
    }

    public void SetSelectedSeed(CropType type)
    {
        InitializeInventory(false);
        if (type == CropType.None) return;
        selectedSeed = type;
    }

    void SyncTotalHarvestedCrops()
    {
        int total = 0;
        foreach (CropType type in CropUtility.AllCrops)
        {
            if (harvested.TryGetValue(type, out int count))
                total += count;
        }
        harvestedCrops = total;

        if (PlayerToolController.Instance != null)
        {
            PlayerToolController.Instance.harvestedCrops = harvestedCrops;
        }
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        isPassingOut = false;
        pendingSameDayMorningReset = false;
        if (Instance == this)
            Instance = null;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (pendingSameDayMorningReset && scene.name == PlayerHomeSceneName)
        {
            pendingSameDayMorningReset = false;
            isPassingOut = false;
            SetHour(6.0f);
        }

        bool sleeping = SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping;
        if (!sleeping && !PauseMenuManager.isPaused)
        {
            NoticeBoardUI.ForceCloseSilent();
            NPCDialogue.isDialogueActive = false;
            PauseMenuManager.isPaused = false;
            PlayerToolController.isInventoryOpen = false;
            Time.timeScale = 1f;
        }
        PlayerToolController.RefreshCursorLockState();
    }

    void Update()
    {
        if (!ShouldAdvanceTime()) return;

        float baseFullCycleSeconds = GetBaseFullCycleDurationSeconds();
        if (baseFullCycleSeconds > 0f)
        {
            float speedMultiplier = Mathf.Max(0.1f, daySpeedMultiplier);
            dayDurationInSeconds = baseFullCycleSeconds / speedMultiplier;
            timeOfDay += (Time.deltaTime * speedMultiplier) / baseFullCycleSeconds;
        }

        if (timeOfDay >= 1f)
        {
            timeOfDay = 1f;
            TriggerMidnightSleep();
        }
    }

    void LateUpdate()
    {
        if (PlayerToolController.Instance == null)
        {
            PlayerToolController.RefreshCursorLockState();
        }
    }

    public bool ShouldAdvanceTime()
    {
        if (Time.timeScale <= 0.0001f)
            return false;

        string activeScene = SceneManager.GetActiveScene().name;
        if (activeScene == "MainMenu" || activeScene == "IntroScene")
            return false;

        if (PauseMenuManager.isPaused)
            return false;

        if (NPCDialogue.isDialogueActive || CozyDialogueUI.IsOpen || NoticeBoardUI.IsOpen)
            return false;

        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping)
            return false;

        if (FlowerBloomCinematic.isCinematicActive)
            return false;

        if (EndingManager.isEndingActive)
            return false;

        if (SceneFader.IsFading)
            return false;

        if (isPassingOut || InteriorCurfewController.IsEscorting)
            return false;

        return true;
    }

    void TriggerMidnightSleep()
    {
        if (isPassingOut) return;
        isPassingOut = true;

        if (PlayerToolController.Instance != null)
            PlayerToolController.Instance.ShowNotification(PassOutNoticeText);
        else
            CozyHUDManager.Notify(PassOutNoticeText);

        // Bayılma sonrası daima kendi evinde (varsayılan yatak/doğma noktasında) uyan
        SceneDoor.lastUsedDoorID = "";
        string targetScene = Application.CanStreamedLevelBeLoaded(PlayerHomeSceneName)
            ? PlayerHomeSceneName
            : SceneManager.GetActiveScene().name;

        bool workDone = IsTodaysWorkDone();

        if (workDone)
        {
            if (SleepDreamManager.Instance != null)
            {
                if (!SleepDreamManager.Instance.IsSleeping)
                {
                    SleepDreamManager.Instance.StartSleepSequence(
                        currentDay,
                        NextDay,
                        () => { isPassingOut = false; },
                        targetScene);
                }
                else
                {
                    isPassingOut = false;
                }
            }
            else
            {
                NextDay();
                isPassingOut = false;
                if (SceneManager.GetActiveScene().name != targetScene)
                    SceneFader.FadeAndLoadScene(targetScene, 0.9f, 0.45f);
            }
        }
        else
        {
            // Görevler bitmediyse günü atlama; aynı gün sabah 06:00'da kendi evinde uyan
            StartCoroutine(PassOutSameDayRoutine(targetScene));
        }
    }

    System.Collections.IEnumerator PassOutSameDayRoutine(string targetScene)
    {
        float wait = 0.7f;
        float elapsed = 0f;
        while (elapsed < wait)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        NPCDialogue.isDialogueActive = false;
        PauseMenuManager.isPaused = false;
        PlayerToolController.isInventoryOpen = false;
        Time.timeScale = 1f;
        SceneDoor.lastUsedDoorID = "";

        if (SceneManager.GetActiveScene().name != targetScene || Application.CanStreamedLevelBeLoaded(targetScene))
        {
            pendingSameDayMorningReset = true;
            SceneFader.FadeAndLoadScene(targetScene, 0.9f, 0.45f);

            while (SceneFader.IsFading)
                yield return null;

            // Güvenlik temizliği (OnSceneLoaded zaten temizlediyse zararsız)
            if (pendingSameDayMorningReset)
            {
                pendingSameDayMorningReset = false;
                SetHour(6.0f);
            }
            isPassingOut = false;
        }
        else
        {
            SetHour(6.0f);
            isPassingOut = false;
        }
    }

    public void NextDay()
    {
        currentDay++;
        timeOfDay = 0.25f;

        // Dış mekân sahnesi kapalı olsa bile kayıtlı tüm tarla karelerini yeni güne geçir
        AdvanceSavedSoilTilesForNewDay();
        RefillDailySeeds();

        if (DayNightCycle.Instance != null)
        {
            DayNightCycle.Instance.SyncFromGameManager();
        }

        if (WorldProgressionManager.Instance != null)
        {
            WorldProgressionManager.Instance.ApplyDayAtmosphere(currentDay);
        }

        CarnivalConstructionManager.RefreshActiveInstance(snapLights: true);

        if (SoilTile.allTiles != null)
        {
            foreach (SoilTile tile in SoilTile.allTiles)
            {
                if (tile != null) tile.OnNewDay();
            }
        }

        Debug.Log($"Gün {currentDay} başladı! Sulanmış ekinler büyüdü.");

        if (autoSaveOnNewDay)
        {
            SaveSystem.SaveGame();
        }
    }

    public void ResetGame()
    {
        currentDay = 1;
        timeOfDay = 0.25f;
        harvestedCrops = 0;

        hasTalkedToKeeperDay1 = false;
        hasReceivedDeliveryQuestDay2 = false;
        hasDeliveredPumpkins = false;
        hasReceivedWheatQuestDay3 = false;
        hasResolvedFlourArgument = false;
        hasStartedCarnival = false;

        hasSeenNight1Dream = false;
        hasSeenGirlSmileDream = false;
        hasSeenFlowerBloomCinematic = false;

        lastCatPetDay = 0;
        weedQuestDone = false;
        fenceQuestDone = false;
        pettedAnimals = new List<string>();
        metVillagers = new List<string>();
        animalQuestDone = false;
        villagerQuestDone = false;
        sideSteps = new List<string>();
        sideQuestsDone = new List<string>();
        completedCarnivalSpots = new List<string>();
        earnedCarnivalRewards = new List<string>();
        giftedCarnivalRewards = new List<string>();
        animalCareRecords = new List<SaveSystem.AnimalCareSaveEntry>();

        soilTileStates.Clear();
        InitializeInventory(true);

        repairMaterials = 0;
        if (clearedWeedIDs == null) clearedWeedIDs = new List<string>();
        else clearedWeedIDs.Clear();
        if (repairedObjectIDs == null) repairedObjectIDs = new List<string>();
        else repairedObjectIDs.Clear();

        maxWater = Mathf.Max(1, maxWater);
        currentWater = maxWater;
        OnWaterChanged?.Invoke(currentWater, maxWater);

        SceneDoor.lastUsedDoorID = "";
        isPassingOut = false;
        pendingSameDayMorningReset = false;
        NightTownGuideController.ResetProgress();
        NPCDialogue.isDialogueActive = false;
        PauseMenuManager.isPaused = false;
        Time.timeScale = 1f;

        if (PlayerToolController.Instance != null)
        {
            PlayerToolController.Instance.SetTool(PlayerToolController.Tool.None);
        }

        if (WorldProgressionManager.Instance != null)
        {
            WorldProgressionManager.Instance.ApplyDayAtmosphere(currentDay);
        }

        CarnivalConstructionManager.RefreshActiveInstance(snapLights: true);
    }

    public void ClearSoilTileStates()
    {
        soilTileStates.Clear();
    }

    public bool IsWeedCleared(string id)
    {
        if (string.IsNullOrEmpty(id) || clearedWeedIDs == null) return false;
        return clearedWeedIDs.Contains(id);
    }

    public void MarkWeedCleared(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        if (clearedWeedIDs == null) clearedWeedIDs = new List<string>();
        if (!clearedWeedIDs.Contains(id))
            clearedWeedIDs.Add(id);
    }

    public bool IsObjectRepaired(string id)
    {
        if (string.IsNullOrEmpty(id) || repairedObjectIDs == null) return false;
        return repairedObjectIDs.Contains(id);
    }

    public void MarkObjectRepaired(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        if (repairedObjectIDs == null) repairedObjectIDs = new List<string>();
        if (!repairedObjectIDs.Contains(id))
            repairedObjectIDs.Add(id);
    }

    public void AddRepairMaterial(int amount)
    {
        if (amount <= 0) return;
        repairMaterials += amount;
    }

    public bool ConsumeRepairMaterial(int amount)
    {
        if (amount <= 0) return true;
        if (repairMaterials < amount) return false;
        repairMaterials -= amount;
        return true;
    }

    public bool HasWater()
    {
        return currentWater > 0;
    }

    public bool UseWater(int amount = 1)
    {
        if (amount <= 0) return true;
        int safeMax = Mathf.Max(1, maxWater);
        if (currentWater < amount) return false;

        currentWater = Mathf.Clamp(currentWater - amount, 0, safeMax);
        OnWaterChanged?.Invoke(currentWater, safeMax);
        return true;
    }

    public void RefillWater()
    {
        int safeMax = Mathf.Max(1, maxWater);
        currentWater = safeMax;
        OnWaterChanged?.Invoke(currentWater, safeMax);
    }

    public void SetWater(int amount)
    {
        int safeMax = Mathf.Max(1, maxWater);
        currentWater = Mathf.Clamp(amount, 0, safeMax);
        OnWaterChanged?.Invoke(currentWater, safeMax);
    }

    public float GetWaterNormalized()
    {
        int safeMax = Mathf.Max(1, maxWater);
        return Mathf.Clamp01((float)currentWater / safeMax);
    }

    public void SaveSoilTileState(string tileKey, bool isPlowed, bool isPlanted, bool isWatered, int growthStage, CropType plantedCrop = CropType.None)
    {
        if (string.IsNullOrEmpty(tileKey)) return;

        if (!soilTileStates.TryGetValue(tileKey, out SoilTileState state))
        {
            state = new SoilTileState();
            soilTileStates[tileKey] = state;
        }

        state.isPlowed = isPlowed;
        state.isPlanted = isPlanted;
        state.isWatered = isWatered;
        state.growthStage = growthStage;
        state.plantedCrop = isPlanted ? (plantedCrop != CropType.None ? plantedCrop : CropType.Pumpkin) : CropType.None;
    }

    public bool TryGetSoilTileState(string tileKey, out SoilTileState state)
    {
        if (string.IsNullOrEmpty(tileKey))
        {
            state = null;
            return false;
        }

        return soilTileStates.TryGetValue(tileKey, out state);
    }

    void AdvanceSavedSoilTilesForNewDay()
    {
        foreach (SoilTileState state in soilTileStates.Values)
        {
            if (state.isPlanted)
            {
                if (state.plantedCrop == CropType.None)
                    state.plantedCrop = CropType.Pumpkin;

                if (state.isWatered && state.growthStage < 1)
                {
                    state.growthStage = 1; // 1 günde tam olgunlaşır
                }
            }

            state.isWatered = false;
        }
    }

    public string GetTimeString()
    {
        float normalized = Mathf.Repeat(Mathf.Max(0f, timeOfDay), 1f);
        float hoursFloat = normalized * 24f;
        int totalHours = Mathf.FloorToInt(hoursFloat);
        int minutes = Mathf.FloorToInt((hoursFloat - totalHours) * 60f);
        return string.Format("{0:00}:{1:00}", totalHours, minutes);
    }

    public void SetTimeOfDay(int hour, int minute)
    {
        float clampedHour = Mathf.Clamp(hour, 0, 23);
        float clampedMinute = Mathf.Clamp(minute, 0, 59);
        SetHour(clampedHour + (clampedMinute / 60f));
    }

    public void SetHour(float hour)
    {
        float safeHour = Mathf.Clamp(hour, 0f, 23.98f);
        timeOfDay = Mathf.Clamp(safeHour / 24f, 0f, 0.999f);

        if (DayNightCycle.Instance != null)
            DayNightCycle.Instance.SyncFromGameManager();

        CozySkyboxController cozySky = FindAnyObjectByType<CozySkyboxController>();
        if (cozySky != null) cozySky.ApplyNow(forceGIUpdate: false);

        SkyboxController stdSky = FindAnyObjectByType<SkyboxController>();
        if (stdSky != null) stdSky.ApplyNow(forceGIUpdate: false);

        FarmDayOneFogController fogCtrl = FindAnyObjectByType<FarmDayOneFogController>();
        if (fogCtrl != null) fogCtrl.ApplyImmediateState(currentDay == 1);

        CozySkyboxController.SyncActiveSkyboxHorizonFog();
        SkyboxController.SyncActiveSkyboxHorizonFog();

        IslandNightLightingController nightCtrl = IslandNightLightingController.Instance != null
            ? IslandNightLightingController.Instance
            : FindAnyObjectByType<IslandNightLightingController>();
        if (nightCtrl != null)
            nightCtrl.ApplyAllNow(snapImmediate: true);

        NightTownGuideController.RefreshActiveInstance(snapImmediate: true);

        if (CozyHUDManager.Instance != null)
            CozyHUDManager.Instance.RefreshClockNow();
    }

    public void AddCrop(int amount = 1)
    {
        CropType fallbackType = selectedSeed != CropType.None ? selectedSeed : CropType.Pumpkin;
        AddCrop(fallbackType, amount);
    }

    public bool UseCrops(int amount)
    {
        InitializeInventory(false);
        if (amount <= 0) return true;
        if (harvestedCrops < amount) return false;

        // Mevcut güne uygun ekin türünden öncelikli düş, yetmezse diğerlerinden tamamla
        CropType preferred = currentDay == 2 ? CropType.Pumpkin
            : (currentDay == 3 ? CropType.Wheat : CropType.Corn);

        int remaining = amount;
        remaining = DeductCropUpTo(preferred, remaining);

        foreach (CropType type in CropUtility.AllCrops)
        {
            if (remaining <= 0) break;
            if (type == preferred) continue;
            remaining = DeductCropUpTo(type, remaining);
        }

        SyncTotalHarvestedCrops();
        return true;
    }

    int DeductCropUpTo(CropType type, int amountNeeded)
    {
        if (amountNeeded <= 0) return 0;
        int available = GetCropCount(type);
        int taken = Mathf.Min(available, amountNeeded);
        harvested[type] = available - taken;
        return amountNeeded - taken;
    }

    public int GetCropGoal(CropType crop)
    {
        switch (crop)
        {
            case CropType.Pumpkin: return Mathf.Max(1, pumpkinGoal);
            case CropType.Wheat: return Mathf.Max(1, wheatGoal);
            case CropType.Corn: return Mathf.Max(1, cornGoal);
            default: return DefaultPumpkinGoal;
        }
    }

    public int GetCropGoalForDay(int day)
    {
        switch (day)
        {
            case 1:
            case 2: return GetCropGoal(CropType.Pumpkin);
            case 3: return GetCropGoal(CropType.Wheat);
            case 4: return GetCropGoal(CropType.Corn);
            default: return DefaultPumpkinGoal;
        }
    }

    // O günün hasat hedefi (varsa): hangi ekin ve kaç tane gerekiyor
    public bool TryGetCropGoal(out CropType crop, out int required)
    {
        crop = CropType.None;
        if (currentDay == 2 && !hasDeliveredPumpkins) crop = CropType.Pumpkin;
        else if (currentDay == 3 && !hasResolvedFlourArgument) crop = CropType.Wheat;
        else if (currentDay >= 4 && !hasStartedCarnival) crop = CropType.Corn;
        required = crop != CropType.None ? GetCropGoal(crop) : 0;
        return crop != CropType.None;
    }

    // Kayıtlı tarla karelerinde ekili (sulanmış veya sulanmamış) belirli ekin sayısı
    public int CountPlantedCrops(CropType crop)
    {
        int count = 0;
        foreach (SoilTileState state in soilTileStates.Values)
        {
            if (state.isPlanted && state.plantedCrop == crop)
                count++;
        }
        return count;
    }

    // Kayıtlı tarla karelerinde ekilip sulanmış (ya da olgunlaşmış) belirli ekin sayısı
    public int CountPreparedCrops(CropType crop)
    {
        int count = 0;
        foreach (SoilTileState state in soilTileStates.Values)
        {
            if (state.isPlanted && state.plantedCrop == crop && (state.isWatered || state.growthStage >= 1))
                count++;
        }
        return count;
    }

    // Ertesi günün görevi için gereken ekin bugünden ekilmediyse oyuncuya hatırlat
    public bool NeedsPlantingForTomorrow(out CropType crop)
    {
        crop = CropType.None;
        if (currentDay == 1 && hasTalkedToKeeperDay1) crop = CropType.Pumpkin;
        else if (currentDay == 2 && hasDeliveredPumpkins) crop = CropType.Wheat;
        else if (currentDay == 3 && hasResolvedFlourArgument) crop = CropType.Corn;
        if (crop == CropType.None) return false;
        return CountPreparedCrops(crop) + GetCropCount(crop) < GetCropGoal(crop);
    }

    // Bugünün ana görevleri ve yarının ekimi tamam mı? (erken uyku uyarısı kullanır)
    public bool IsTodaysWorkDone()
    {
        if (CarnivalConstructionManager.RequireForSleep && currentDay <= 3 && !IsCarnivalDayConstructionComplete(currentDay))
            return false;

        if (NeedsPlantingForTomorrow(out _)) return false;
        switch (Mathf.Min(currentDay, 4))
        {
            case 1: return hasTalkedToKeeperDay1;
            case 2: return hasDeliveredPumpkins;
            case 3: return hasResolvedFlourArgument;
            default: return hasStartedCarnival;
        }
    }

    public bool IsCarnivalSpotDone(string spotId)
    {
        if (string.IsNullOrEmpty(spotId) || completedCarnivalSpots == null) return false;
        return completedCarnivalSpots.Contains(spotId);
    }

    public void MarkCarnivalSpotDone(string spotId)
    {
        if (string.IsNullOrEmpty(spotId)) return;
        if (completedCarnivalSpots == null) completedCarnivalSpots = new List<string>();
        if (!completedCarnivalSpots.Contains(spotId))
            completedCarnivalSpots.Add(spotId);
    }

    public int GetCarnivalConstructionCountForDay(int stage)
    {
        // Aşama 1 (temizlik) ve Aşama 2 (stant iskeleti) Gün 2'de sıralı yapılır; Gün 3+'ta otomatik tamamlanmış sayılır.
        // Aşama 3 (fener/süsleme) Gün 3'te yapılır; Gün 4+'ta otomatik tamamlanmış sayılır.
        int autoCompleteFromDay = stage <= 2 ? 3 : (stage + 1);
        if (currentDay >= autoCompleteFromDay) return 3;
        if (completedCarnivalSpots == null) return 0;
        string prefix = "day" + stage + "_spot";
        int count = 0;
        for (int i = 0; i < completedCarnivalSpots.Count; i++)
        {
            string id = completedCarnivalSpots[i];
            if (!string.IsNullOrEmpty(id) && id.StartsWith(prefix))
                count++;
        }
        return Mathf.Clamp(count, 0, 3);
    }

    public bool IsCarnivalDayConstructionComplete(int day)
    {
        if (day <= 1) return true; // 1. günde köprü kapalı — karnaval görevi yok
        if (day == 2) return GetCarnivalConstructionCountForDay(1) >= 3 && GetCarnivalConstructionCountForDay(2) >= 3;
        if (day == 3) return GetCarnivalConstructionCountForDay(3) >= 3;
        return true;
    }

    string PlantForTomorrowObjective(string prefix, CropType crop)
    {
        int goal = GetCropGoal(crop);
        int ready = CountPreparedCrops(crop);
        if (ready + GetCropCount(crop) >= goal)
            return prefix + "\nHazır olduğunda odandaki yatakta uyu.";
        string name = GetCropDisplayName(crop).ToLower(new System.Globalization.CultureInfo("tr-TR"));
        return $"{prefix} Yarın için tarlaya {name} ek ve sula.\nEkilen: {ready} / {goal}";
    }

    public string GetCurrentObjective()
    {
        // 1. GÜN
        if (currentDay == 1)
        {
            if (!hasTalkedToKeeperDay1)
                return "Eski Fener Bekçisi ile konuş.";

            int pumpkinTarget = GetCropGoal(CropType.Pumpkin);
            int pumpkinReady = CountPreparedCrops(CropType.Pumpkin);
            if (pumpkinReady < pumpkinTarget)
                return $"Tarlayı çapala (1), balkabağı tohumu ek (2) ve sula (3).\nYarın için ekilen: {pumpkinReady} / {pumpkinTarget}";
            return "Balkabakları yarına hazır.\nHazır olduğunda odandaki yatakta uyu.";
        }

        // 2. GÜN (Hasat -> Bekçi -> Kasaba / Anne)
        if (currentDay == 2)
        {
            int pumpkinTarget = GetCropGoal(CropType.Pumpkin);
            int pumpkinCount = GetCropCount(CropType.Pumpkin);
            if (!hasReceivedDeliveryQuestDay2)
            {
                if (pumpkinCount < pumpkinTarget)
                    return $"Olgunlaşan balkabaklarını hasat et (4).\nHedef: {pumpkinCount} / {pumpkinTarget}";
                else
                    return "Balkabaklarını topladın. Çiftlik sahibinin yanına git [E].";
            }

            if (!hasDeliveredPumpkins)
                return "Kasabaya git ve balkabaklarını tarif edilen eve (Anneye) teslim et.";

            return PlantForTomorrowObjective("Ekinleri teslim ettin.", CropType.Wheat);
        }

        // 3. GÜN (Hasat -> Bekçi -> Kasaba / Un Tartışması)
        if (currentDay == 3)
        {
            int wheatTarget = GetCropGoal(CropType.Wheat);
            int wheatCount = GetCropCount(CropType.Wheat);
            if (!hasReceivedWheatQuestDay3)
            {
                if (wheatCount < wheatTarget)
                    return $"Buğdayları yetiştirip hasat et (4).\nHedef: {wheatCount} / {wheatTarget}";
                else
                    return "Buğdayları topladın. Çiftlik sahibinin yanına git [E].";
            }

            if (!hasResolvedFlourArgument)
                return "Kasabaya git ve un için tartışan kasabalılara buğdayları götür.";

            return PlantForTomorrowObjective("Tartışmayı çözdün.", CropType.Corn);
        }

        // 4. GÜN (karnaval yapılmadan uyunursa hedef sonraki günlerde de sürer)
        if (currentDay >= 4)
        {
            int cornTarget = GetCropGoal(CropType.Corn);
            int cornCount = GetCropCount(CropType.Corn);
            if (!hasStartedCarnival)
            {
                if (cornCount < cornTarget)
                    return $"Mısırları yetiştirip hasat et (4).\nHedef: {cornCount} / {cornTarget}";
                else
                    return "Mısırları topladın. Kasaba meydanındaki karnaval için götür.";
            }
            return "Tüm görevler tamamlandı!";
        }

        return "Çiftlikle ilgilen ve kasabayı keşfet.";
    }

    // GetCurrentObjective() metnindeki adımın gidilecek yeri (yön işareti kullanır)
    public ObjectiveTarget GetCurrentObjectiveTarget()
    {
        // Yarının ekini henüz ekilmediyse önce tarla
        if (NeedsPlantingForTomorrow(out _)) return ObjectiveTarget.Field;

        switch (Mathf.Min(currentDay, 4))
        {
            case 1:
                if (!hasTalkedToKeeperDay1) return ObjectiveTarget.Keeper;
                return ObjectiveTarget.Bed;
            case 2:
                if (hasDeliveredPumpkins) return ObjectiveTarget.Bed;
                if (hasReceivedDeliveryQuestDay2) return ObjectiveTarget.Mother;
                return GetCropCount(CropType.Pumpkin) < GetCropGoal(CropType.Pumpkin) ? ObjectiveTarget.Field : ObjectiveTarget.Keeper;
            case 3:
                if (hasResolvedFlourArgument) return ObjectiveTarget.Bed;
                if (hasReceivedWheatQuestDay3) return ObjectiveTarget.FlourArgument;
                return GetCropCount(CropType.Wheat) < GetCropGoal(CropType.Wheat) ? ObjectiveTarget.Field : ObjectiveTarget.Keeper;
            case 4:
                if (hasStartedCarnival) return ObjectiveTarget.None;
                return GetCropCount(CropType.Corn) < GetCropGoal(CropType.Corn) ? ObjectiveTarget.Field : ObjectiveTarget.Carnival;
            default:
                return ObjectiveTarget.None;
        }
    }
}

public enum ObjectiveTarget { None, Field, Keeper, Mother, FlourArgument, Carnival, Bed }
